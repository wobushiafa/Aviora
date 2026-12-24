namespace Aviora.Core.Input;

/// <summary>
/// Specifies the built-in character and numeric restriction mode applied to text input.
/// </summary>
public enum TextInputMode
{
    /// <summary>No built-in mode restriction; only custom characters, patterns, casing, or custom filters apply.</summary>
    None,

    /// <summary>Allows only ASCII digits (<c>0-9</c>), preserving leading zeros (for codes, IDs, or phone numbers).</summary>
    DigitsOnly,

    /// <summary>Allows whole integer numbers with optional leading minus sign and min/max clamping.</summary>
    Integer,

    /// <summary>Allows decimal numbers with optional leading minus sign, precision cap, and min/max clamping.</summary>
    Decimal,

    /// <summary>Allows only ASCII English letters (<c>A-Z</c>, <c>a-z</c>), with optional whitespace.</summary>
    LettersOnly,

    /// <summary>Allows ASCII English letters (<c>A-Z</c>, <c>a-z</c>) and digits (<c>0-9</c>), with optional whitespace.</summary>
    AlphaNumeric,

    /// <summary>Allows hexadecimal characters (<c>0-9</c>, <c>A-F</c>, <c>a-f</c>).</summary>
    Hex,
}
