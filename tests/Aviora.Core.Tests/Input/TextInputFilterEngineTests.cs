using System.Globalization;
using Aviora.Core.Input;

namespace Aviora.Core.Tests.Input;

public class TextInputFilterEngineTests
{
    [Fact]
    public void DigitsOnly_keeps_only_ascii_digits_preserves_leading_zeros_and_maps_caret()
    {
        var options = new TextInputFilterOptions { Mode = TextInputMode.DigitsOnly };
        var context = new TextInputEditContext("00", "00ab12cd3", 2, 0, 7, isPaste: true);

        TextInputFilterResult result = TextInputFilterEngine.FilterEdit(context, options);

        Assert.Equal("00123", result.Text);
        Assert.Equal(4, result.CaretIndex);
        Assert.True(result.WasModified);
        Assert.Equal("00123", TextInputFilterEngine.CoerceCommit("00123", options));
    }

    [Fact]
    public void Integer_supports_negative_drafts_disallows_negative_when_min_non_negative_and_clamps_on_commit()
    {
        var signedOptions = new TextInputFilterOptions
        {
            Mode = TextInputMode.Integer,
            Minimum = -20m,
            Maximum = 50m,
        };

        // Leading minus draft allowed while editing, cleared on commit if left incomplete.
        TextInputFilterResult draft = TextInputFilterEngine.FilterEdit(
            new TextInputEditContext(string.Empty, "-", 0, 0, 1),
            signedOptions);
        Assert.Equal("-", draft.Text);
        Assert.False(draft.WasModified);
        Assert.Equal(string.Empty, TextInputFilterEngine.CoerceCommit("-", signedOptions));

        // Decimal point and second minus rejected.
        TextInputFilterResult rejected = TextInputFilterEngine.FilterEdit(
            new TextInputEditContext("-12", "-12.5-3", 3, 0, 7, isPaste: true),
            signedOptions);
        Assert.Equal("-1253", rejected.Text);

        // Commit clamps to [Minimum, Maximum].
        Assert.Equal("-20", TextInputFilterEngine.CoerceCommit("-99", signedOptions));
        Assert.Equal("50", TextInputFilterEngine.CoerceCommit("123", signedOptions));
        Assert.Equal("0", TextInputFilterEngine.CoerceCommit("-0", signedOptions));

        // Non-negative minimum automatically disables '-'.
        var unsignedOptions = new TextInputFilterOptions
        {
            Mode = TextInputMode.Integer,
            Minimum = 10m,
            Maximum = 100m,
        };
        TextInputFilterResult minusAttempt = TextInputFilterEngine.FilterEdit(
            new TextInputEditContext(string.Empty, "-5", 0, 0, 2),
            unsignedOptions);
        Assert.Equal("5", minusAttempt.Text);

        // Intermediate "2" (below min 10) is NOT prematurely clamped during editing so "25" can be typed!
        TextInputFilterResult typing2 = TextInputFilterEngine.FilterEdit(
            new TextInputEditContext(string.Empty, "2", 0, 0, 1),
            unsignedOptions);
        Assert.Equal("2", typing2.Text);
        Assert.False(typing2.WasModified);
        Assert.Equal("10", TextInputFilterEngine.CoerceCommit("2", unsignedOptions));
    }

    [Fact]
    public void Decimal_enforces_precision_single_separator_padding_and_clamping()
    {
        var options = new TextInputFilterOptions
        {
            Mode = TextInputMode.Decimal,
            DecimalPlaces = 2,
            Minimum = 0m,
            Maximum = 999.99m,
            PadDecimalPlaces = true,
        };

        // Only first decimal separator and at most 2 fractional digits survive paste.
        TextInputFilterResult pasted = TextInputFilterEngine.FilterEdit(
            new TextInputEditContext(string.Empty, "12.345.67", 0, 0, 9, isPaste: true),
            options);
        Assert.Equal("12.34", pasted.Text);
        Assert.Equal(5, pasted.CaretIndex);

        // Commit pads decimals and normalizes ".5" and "12." and clamps bounds.
        Assert.Equal("12.00", TextInputFilterEngine.CoerceCommit("12", options));
        Assert.Equal("12.00", TextInputFilterEngine.CoerceCommit("12.", options));
        Assert.Equal("0.50", TextInputFilterEngine.CoerceCommit(".5", options));
        Assert.Equal("999.99", TextInputFilterEngine.CoerceCommit("1500.5", options));

        // DecimalPlaces = 0 disallows decimal point.
        var zeroDecimals = new TextInputFilterOptions { Mode = TextInputMode.Decimal, DecimalPlaces = 0 };
        TextInputFilterResult noDot = TextInputFilterEngine.FilterEdit(
            new TextInputEditContext("12", "12.3", 2, 0, 4),
            zeroDecimals);
        Assert.Equal("123", noDot.Text);
    }

    [Fact]
    public void Immediate_coerce_clamps_out_of_range_without_stripping_trailing_decimal_draft()
    {
        var options = new TextInputFilterOptions
        {
            Mode = TextInputMode.Decimal,
            DecimalPlaces = 2,
            Minimum = 0m,
            Maximum = 100m,
            CoerceTrigger = TextInputCoerceTrigger.Immediate,
        };

        // Typing "12." stays "12." because 12 is within [0, 100].
        TextInputFilterResult trailingDot = TextInputFilterEngine.FilterEdit(
            new TextInputEditContext("12", "12.", 2, 0, 3),
            options);
        Assert.Equal("12.", trailingDot.Text);
        Assert.False(trailingDot.WasModified);

        // Typing "150" immediately clamps to "100".
        TextInputFilterResult overflow = TextInputFilterEngine.FilterEdit(
            new TextInputEditContext("15", "150", 2, 0, 3),
            options);
        Assert.Equal("100", overflow.Text);
        Assert.True(overflow.WasModified);
    }

    [Fact]
    public void LettersOnly_AlphaNumeric_Hex_casing_and_allowed_disallowed_characters_work()
    {
        var letters = new TextInputFilterOptions
        {
            Mode = TextInputMode.LettersOnly,
            AllowWhitespace = true,
            CharacterCasing = TextInputCharacterCasing.Upper,
            TrimOnCommit = true,
        };
        TextInputFilterResult letterRes = TextInputFilterEngine.FilterEdit(
            new TextInputEditContext(string.Empty, "  hello 123 world! ", 0, 0, 19, isPaste: true),
            letters);
        Assert.Equal("  HELLO  WORLD ", letterRes.Text);
        Assert.Equal("HELLO  WORLD", TextInputFilterEngine.CoerceCommit(letterRes.Text, letters));

        var alphaNum = new TextInputFilterOptions
        {
            Mode = TextInputMode.AlphaNumeric,
            AllowedCharacters = "_-",
            DisallowedCharacters = "0",
            CharacterCasing = TextInputCharacterCasing.Lower,
        };
        TextInputFilterResult alphaRes = TextInputFilterEngine.FilterEdit(
            new TextInputEditContext(string.Empty, "Card_01-AB!", 0, 0, 11, isPaste: true),
            alphaNum);
        Assert.Equal("card_1-ab", alphaRes.Text);

        var hex = new TextInputFilterOptions
        {
            Mode = TextInputMode.Hex,
            CharacterCasing = TextInputCharacterCasing.Upper,
        };
        TextInputFilterResult hexRes = TextInputFilterEngine.FilterEdit(
            new TextInputEditContext(string.Empty, "#0f76gZ6e", 0, 0, 9, isPaste: true),
            hex);
        Assert.Equal("0F766E", hexRes.Text);

        // Mode.None + AllowedCharacters acts as exclusive whitelist.
        var whitelist = new TextInputFilterOptions
        {
            Mode = TextInputMode.None,
            AllowedCharacters = "ABC123",
        };
        TextInputFilterResult wlRes = TextInputFilterEngine.FilterEdit(
            new TextInputEditContext(string.Empty, "A1B2C3XYZ9", 0, 0, 10, isPaste: true),
            whitelist);
        Assert.Equal("A1B2C3", wlRes.Text);
    }

    [Fact]
    public void FullWidth_normalization_and_custom_culture_decimal_separator_work()
    {
        var numeric = new TextInputFilterOptions
        {
            Mode = TextInputMode.Decimal,
            DecimalPlaces = 2,
            NormalizeFullWidth = true,
        };
        TextInputFilterResult cjk = TextInputFilterEngine.FilterEdit(
            new TextInputEditContext(string.Empty, "－１２３．４５", 0, 0, 7, isPaste: true),
            numeric);
        Assert.Equal("-123.45", cjk.Text);

        var german = new TextInputFilterOptions
        {
            Mode = TextInputMode.Decimal,
            DecimalPlaces = 2,
            PadDecimalPlaces = true,
            Culture = CultureInfo.GetCultureInfo("de-DE"),
        };
        TextInputFilterResult deEdit = TextInputFilterEngine.FilterEdit(
            new TextInputEditContext(string.Empty, "12,5", 0, 0, 4),
            german);
        Assert.Equal("12,5", deEdit.Text);
        Assert.Equal("12,50", TextInputFilterEngine.CoerceCommit("12,5", german));
    }

    [Fact]
    public void Pattern_and_custom_filter_reverts_invalid_edit_and_runs_commit()
    {
        var patternOptions = new TextInputFilterOptions
        {
            Pattern = "^[A-Z]{0,3}$",
            CharacterCasing = TextInputCharacterCasing.Upper,
        };
        TextInputFilterResult ok = TextInputFilterEngine.FilterEdit(
            new TextInputEditContext("AB", "ABc", 2, 0, 3),
            patternOptions);
        Assert.Equal("ABC", ok.Text);

        TextInputFilterResult blocked = TextInputFilterEngine.FilterEdit(
            new TextInputEditContext("ABC", "ABCD", 3, 0, 4),
            patternOptions);
        Assert.Equal("ABC", blocked.Text);
        Assert.True(blocked.WasModified);

        var custom = new PrefixFilter("SKU-");
        var customOptions = new TextInputFilterOptions
        {
            Mode = TextInputMode.DigitsOnly,
            CustomFilter = custom,
        };
        Assert.Equal("SKU-42", TextInputFilterEngine.CoerceCommit("42", customOptions));
    }

    private sealed class PrefixFilter(string prefix) : ITextInputFilter
    {
        public TextInputFilterResult FilterEdit(in TextInputEditContext context) =>
            new(context.ProposedText, context.ProposedCaretIndex, wasModified: false);

        public string CoerceCommit(string text) =>
            string.IsNullOrEmpty(text) || text.StartsWith(prefix, StringComparison.Ordinal)
                ? text
                : prefix + text;
    }
}
