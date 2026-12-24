using System;
using System.Globalization;

namespace Aviora.Core.Input;

/// <summary>
/// Configures character filtering, numeric precision, range clamping, casing, and custom rules
/// for <see cref="TextInputFilterEngine"/>.
/// </summary>
public sealed class TextInputFilterOptions
{
    /// <summary>Gets or sets the built-in restriction mode.</summary>
    public TextInputMode Mode { get; init; } = TextInputMode.None;

    /// <summary>
    /// Gets or sets the maximum number of fractional digits allowed in <see cref="TextInputMode.Decimal"/> mode.
    /// <c>null</c> allows unlimited decimal digits; <c>0</c> disallows decimal separators.
    /// </summary>
    public int? DecimalPlaces { get; init; }

    /// <summary>Gets or sets the inclusive lower bound for numeric modes.</summary>
    public decimal? Minimum { get; init; }

    /// <summary>Gets or sets the inclusive upper bound for numeric modes.</summary>
    public decimal? Maximum { get; init; }

    /// <summary>
    /// Gets or sets whether negative numbers are allowed in numeric modes.
    /// When <c>null</c>, negative input is automatically disallowed if <see cref="Minimum"/> is non-negative.
    /// </summary>
    public bool? AllowNegative { get; init; }

    /// <summary>Gets or sets whether whitespace is allowed in letter and alphanumeric modes.</summary>
    public bool AllowWhitespace { get; init; }

    /// <summary>
    /// Gets or sets whether commit-time normalization pads trailing fractional zeros up to
    /// <see cref="DecimalPlaces"/> in <see cref="TextInputMode.Decimal"/> mode.
    /// </summary>
    public bool PadDecimalPlaces { get; init; }

    /// <summary>
    /// Gets or sets whether full-width digits, ASCII letters, signs, and decimal dots (common with CJK IMEs)
    /// are automatically normalized to standard half-width characters.
    /// </summary>
    public bool NormalizeFullWidth { get; init; } = true;

    /// <summary>Gets or sets whether leading and trailing whitespace is trimmed on commit.</summary>
    public bool TrimOnCommit { get; init; }

    /// <summary>Gets or sets automatic character casing applied to accepted input.</summary>
    public TextInputCharacterCasing CharacterCasing { get; init; } = TextInputCharacterCasing.Normal;

    /// <summary>Gets or sets when commit-time normalization runs.</summary>
    public TextInputCoerceTrigger CoerceTrigger { get; init; } = TextInputCoerceTrigger.LostFocusAndEnter;

    /// <summary>
    /// Gets or sets explicitly permitted characters. When <see cref="Mode"/> is <see cref="TextInputMode.None"/>,
    /// acts as an exclusive whitelist; otherwise extends the characters permitted by <see cref="Mode"/>.
    /// </summary>
    public string? AllowedCharacters { get; init; }

    /// <summary>Gets or sets characters that are always rejected regardless of <see cref="Mode"/>.</summary>
    public string? DisallowedCharacters { get; init; }

    /// <summary>
    /// Gets or sets an optional regular expression that any non-empty candidate text must match.
    /// </summary>
    public string? Pattern { get; init; }

    /// <summary>
    /// Gets or sets the culture used for decimal separator, numeric parsing, and letter casing.
    /// Defaults to <see cref="CultureInfo.InvariantCulture"/> when <c>null</c>.
    /// </summary>
    public CultureInfo? Culture { get; init; }

    /// <summary>Gets or sets an optional custom filter invoked after built-in rules.</summary>
    public ITextInputFilter? CustomFilter { get; init; }

    /// <summary>Gets whether any restriction, transformation, or custom rule is configured.</summary>
    public bool HasActiveRules =>
        Mode != TextInputMode.None ||
        CharacterCasing != TextInputCharacterCasing.Normal ||
        TrimOnCommit ||
        !string.IsNullOrEmpty(AllowedCharacters) ||
        !string.IsNullOrEmpty(DisallowedCharacters) ||
        !string.IsNullOrEmpty(Pattern) ||
        CustomFilter is not null;
}
