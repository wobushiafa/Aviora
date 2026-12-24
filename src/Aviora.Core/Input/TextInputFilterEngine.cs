using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Aviora.Core.Input;

/// <summary>
/// Framework-independent engine that sanitizes live edits (preserving caret index) and normalizes
/// committed text according to <see cref="TextInputFilterOptions"/>.
/// </summary>
public static class TextInputFilterEngine
{
    private const int MaxCachedPatterns = 64;
    private static readonly TimeSpan RegexMatchTimeout = TimeSpan.FromMilliseconds(100);
    private static readonly ConcurrentDictionary<string, Regex?> PatternCache = new(StringComparer.Ordinal);

    /// <summary>
    /// Filters a proposed text edit according to <paramref name="options"/>, mapping the caret index
    /// accurately to the resulting text.
    /// </summary>
    public static TextInputFilterResult FilterEdit(
        in TextInputEditContext context,
        TextInputFilterOptions options)
    {
        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        if (!options.HasActiveRules)
        {
            return new TextInputFilterResult(context.ProposedText, context.ProposedCaretIndex, wasModified: false);
        }

        CultureInfo culture = options.Culture ?? CultureInfo.InvariantCulture;
        string proposed = context.ProposedText;
        int proposedCaret = context.ProposedCaretIndex;

        (string sanitized, int caret) = SanitizeCharacters(proposed, proposedCaret, options, culture);

        if (options.CoerceTrigger == TextInputCoerceTrigger.Immediate &&
            (options.Mode == TextInputMode.Integer || options.Mode == TextInputMode.Decimal) &&
            sanitized.Length > 0 &&
            !IsIncompleteNumericDraft(sanitized, culture))
        {
            string immediateClamped = ClampNumericIfValid(
                sanitized,
                options,
                culture,
                padDecimals: false,
                onlyWhenOutOfRange: true);
            if (!string.Equals(immediateClamped, sanitized, StringComparison.Ordinal))
            {
                sanitized = immediateClamped;
                caret = Math.Min(caret, sanitized.Length);
            }
        }

        if (!string.IsNullOrEmpty(options.Pattern) && sanitized.Length > 0)
        {
            Regex? regex = GetOrCreateRegex(options.Pattern!);
            if (regex is not null && !SafeIsMatch(regex, sanitized))
            {
                string fallback = context.CurrentText;
                int fallbackCaret = Math.Min(context.SelectionStart, fallback.Length);
                return new TextInputFilterResult(
                    fallback,
                    fallbackCaret,
                    wasModified: !string.Equals(fallback, proposed, StringComparison.Ordinal));
            }
        }

        if (options.CustomFilter is { } customFilter)
        {
            var customContext = new TextInputEditContext(
                context.CurrentText,
                sanitized,
                context.SelectionStart,
                context.SelectionLength,
                caret,
                context.IsPaste);
            TextInputFilterResult customResult = customFilter.FilterEdit(customContext);
            sanitized = customResult.Text;
            caret = customResult.CaretIndex;
        }

        bool modified = !string.Equals(sanitized, proposed, StringComparison.Ordinal);
        return new TextInputFilterResult(sanitized, caret, modified);
    }

    /// <summary>
    /// Applies commit-time normalization (trimming, numeric parsing, range clamping, and decimal padding)
    /// according to <paramref name="options"/>.
    /// </summary>
    public static string CoerceCommit(string? text, TextInputFilterOptions options)
    {
        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        string current = text ?? string.Empty;
        if (!options.HasActiveRules || options.CoerceTrigger == TextInputCoerceTrigger.None)
        {
            return current;
        }

        CultureInfo culture = options.Culture ?? CultureInfo.InvariantCulture;
        if (options.TrimOnCommit)
        {
            current = current.Trim();
        }

        if (current.Length == 0)
        {
            return options.CustomFilter is { } emptyCustomFilter
                ? emptyCustomFilter.CoerceCommit(string.Empty) ?? string.Empty
                : string.Empty;
        }

        (string sanitized, _) = SanitizeCharacters(current, current.Length, options, culture);
        string result = sanitized;

        if (options.Mode == TextInputMode.Integer || options.Mode == TextInputMode.Decimal)
        {
            if (IsIncompleteNumericDraft(result, culture))
            {
                result = string.Empty;
            }
            else
            {
                result = ClampNumericIfValid(
                    result,
                    options,
                    culture,
                    padDecimals: options.PadDecimalPlaces,
                    onlyWhenOutOfRange: false);
            }
        }

        if (options.CustomFilter is { } customFilter)
        {
            result = customFilter.CoerceCommit(result) ?? string.Empty;
        }

        return result;
    }

    private static (string Text, int CaretIndex) SanitizeCharacters(
        string input,
        int inputCaret,
        TextInputFilterOptions options,
        CultureInfo culture)
    {
        if (input.Length == 0)
        {
            return (string.Empty, 0);
        }

        char decimalSeparator = GetDecimalSeparator(culture);
        bool isNumeric = options.Mode == TextInputMode.Integer || options.Mode == TextInputMode.Decimal;
        bool allowNegative = options.AllowNegative ?? !(options.Minimum.HasValue && options.Minimum.Value >= 0m);
        int? decimalPlaces = options.DecimalPlaces.HasValue && options.DecimalPlaces.Value >= 0
            ? options.DecimalPlaces.Value
            : (int?)null;
        bool allowDecimalPoint = options.Mode == TextInputMode.Decimal && (!decimalPlaces.HasValue || decimalPlaces.Value > 0);
        bool hasAllowedWhitelist = !string.IsNullOrEmpty(options.AllowedCharacters);
        bool hasDisallowed = !string.IsNullOrEmpty(options.DisallowedCharacters);

        StringBuilder builder = new(input.Length);
        int newCaret = 0;
        bool hasSign = false;
        bool hasDecimalSeparator = false;
        int fractionDigits = 0;

        for (int i = 0; i < input.Length; i++)
        {
            char raw = input[i];
            char ch = options.NormalizeFullWidth
                ? NormalizeFullWidthChar(raw, decimalSeparator, isNumeric, options.AllowWhitespace)
                : raw;

            if (hasDisallowed && ContainsChar(options.DisallowedCharacters!, ch))
            {
                continue;
            }

            bool accepted = false;
            switch (options.Mode)
            {
                case TextInputMode.DigitsOnly:
                    accepted = IsAsciiDigit(ch) || (hasAllowedWhitelist && ContainsChar(options.AllowedCharacters!, ch));
                    break;

                case TextInputMode.Integer:
                    if (ch == '-' && allowNegative && !hasSign && builder.Length == 0)
                    {
                        hasSign = true;
                        accepted = true;
                    }
                    else if (IsAsciiDigit(ch))
                    {
                        accepted = true;
                    }
                    else if (hasAllowedWhitelist && ContainsChar(options.AllowedCharacters!, ch))
                    {
                        accepted = true;
                    }
                    break;

                case TextInputMode.Decimal:
                    if (ch == '-' && allowNegative && !hasSign && builder.Length == 0)
                    {
                        hasSign = true;
                        accepted = true;
                    }
                    else if (ch == decimalSeparator && allowDecimalPoint && !hasDecimalSeparator)
                    {
                        hasDecimalSeparator = true;
                        accepted = true;
                    }
                    else if (IsAsciiDigit(ch))
                    {
                        if (!hasDecimalSeparator)
                        {
                            accepted = true;
                        }
                        else if (!decimalPlaces.HasValue || fractionDigits < decimalPlaces.Value)
                        {
                            fractionDigits++;
                            accepted = true;
                        }
                    }
                    else if (hasAllowedWhitelist && ContainsChar(options.AllowedCharacters!, ch))
                    {
                        accepted = true;
                    }
                    break;

                case TextInputMode.LettersOnly:
                    accepted = IsAsciiLetter(ch) ||
                        (options.AllowWhitespace && ch == ' ') ||
                        (hasAllowedWhitelist && ContainsChar(options.AllowedCharacters!, ch));
                    break;

                case TextInputMode.AlphaNumeric:
                    accepted = IsAsciiLetter(ch) ||
                        IsAsciiDigit(ch) ||
                        (options.AllowWhitespace && ch == ' ') ||
                        (hasAllowedWhitelist && ContainsChar(options.AllowedCharacters!, ch));
                    break;

                case TextInputMode.Hex:
                    accepted = IsAsciiHexDigit(ch) ||
                        (hasAllowedWhitelist && ContainsChar(options.AllowedCharacters!, ch));
                    break;

                case TextInputMode.None:
                default:
                    accepted = !hasAllowedWhitelist || ContainsChar(options.AllowedCharacters!, ch);
                    break;
            }

            if (!accepted)
            {
                continue;
            }

            ch = ApplyCasing(ch, options.CharacterCasing, culture);
            builder.Append(ch);
            if (i < inputCaret)
            {
                newCaret++;
            }
        }

        return (builder.ToString(), newCaret);
    }

    private static string ClampNumericIfValid(
        string text,
        TextInputFilterOptions options,
        CultureInfo culture,
        bool padDecimals,
        bool onlyWhenOutOfRange)
    {
        if (text.Length == 0)
        {
            return string.Empty;
        }

        NumberStyles styles = options.Mode == TextInputMode.Integer
            ? NumberStyles.AllowLeadingSign
            : NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;

        if (!decimal.TryParse(text, styles, culture, out decimal value))
        {
            return text;
        }

        decimal originalValue = value;
        if (options.Mode == TextInputMode.Integer)
        {
            value = Math.Truncate(value);
        }
        else if (options.DecimalPlaces is { } places && places >= 0)
        {
            value = Math.Round(value, places, MidpointRounding.AwayFromZero);
        }

        decimal? min = options.Minimum;
        decimal? max = options.Maximum;
        if (min.HasValue && max.HasValue && min.Value > max.Value)
        {
            (min, max) = (max, min);
        }

        bool clamped = false;
        if (min.HasValue && value < min.Value)
        {
            value = min.Value;
            clamped = true;
        }

        if (max.HasValue && value > max.Value)
        {
            value = max.Value;
            clamped = true;
        }

        if (onlyWhenOutOfRange && !clamped && value == originalValue)
        {
            return text;
        }

        // Normalize -0.00 to 0.
        if (value == 0m)
        {
            value = 0m;
        }

        if (options.Mode == TextInputMode.Integer || (options.DecimalPlaces.HasValue && options.DecimalPlaces.Value == 0))
        {
            return value.ToString("0", culture);
        }

        if (padDecimals && options.DecimalPlaces is { } padPlaces && padPlaces > 0)
        {
            string format = "0." + new string('0', padPlaces);
            return value.ToString(format, culture);
        }

        return value.ToString("0.############################", culture);
    }

    private static bool IsIncompleteNumericDraft(string text, CultureInfo culture)
    {
        if (text.Length == 0)
        {
            return true;
        }

        char decSep = GetDecimalSeparator(culture);
        if (text.Length == 1)
        {
            return text[0] == '-' || text[0] == decSep;
        }

        return text.Length == 2 && text[0] == '-' && text[1] == decSep;
    }

    private static char GetDecimalSeparator(CultureInfo culture)
    {
        string sep = culture.NumberFormat.NumberDecimalSeparator;
        return string.IsNullOrEmpty(sep) ? '.' : sep[0];
    }

    private static char NormalizeFullWidthChar(char ch, char decimalSeparator, bool isNumeric, bool allowWhitespace)
    {
        if (ch >= '\uFF10' && ch <= '\uFF19')
        {
            return (char)('0' + (ch - '\uFF10'));
        }

        if (ch >= '\uFF21' && ch <= '\uFF3A')
        {
            return (char)('A' + (ch - '\uFF21'));
        }

        if (ch >= '\uFF41' && ch <= '\uFF5A')
        {
            return (char)('a' + (ch - '\uFF41'));
        }

        if (isNumeric)
        {
            if (ch == '\uFF0D' || ch == '\u2212')
            {
                return '-';
            }

            if (ch == '\uFF0E')
            {
                return decimalSeparator;
            }
        }

        if (allowWhitespace && ch == '\u3000')
        {
            return ' ';
        }

        return ch;
    }

    private static char ApplyCasing(char ch, TextInputCharacterCasing casing, CultureInfo culture) =>
        casing switch
        {
            TextInputCharacterCasing.Upper => char.ToUpper(ch, culture),
            TextInputCharacterCasing.Lower => char.ToLower(ch, culture),
            _ => ch,
        };

    private static bool IsAsciiDigit(char ch) => ch >= '0' && ch <= '9';

    private static bool IsAsciiLetter(char ch) =>
        (ch >= 'A' && ch <= 'Z') || (ch >= 'a' && ch <= 'z');

    private static bool IsAsciiHexDigit(char ch) =>
        IsAsciiDigit(ch) || (ch >= 'A' && ch <= 'F') || (ch >= 'a' && ch <= 'f');

    private static bool ContainsChar(string source, char ch) => source.IndexOf(ch) >= 0;

    private static Regex? GetOrCreateRegex(string pattern)
    {
        if (PatternCache.Count >= MaxCachedPatterns)
        {
            PatternCache.Clear();
        }

        return PatternCache.GetOrAdd(pattern, static p =>
        {
            try
            {
                return new Regex(p, RegexOptions.CultureInvariant, RegexMatchTimeout);
            }
            catch (ArgumentException)
            {
                return null;
            }
        });
    }

    private static bool SafeIsMatch(Regex regex, string value)
    {
        try
        {
            return regex.IsMatch(value);
        }
        catch (RegexMatchTimeoutException)
        {
            return false;
        }
    }
}
