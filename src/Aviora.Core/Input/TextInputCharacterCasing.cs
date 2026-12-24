namespace Aviora.Core.Input;

/// <summary>
/// Specifies automatic letter-casing transformation applied to accepted text input.
/// </summary>
public enum TextInputCharacterCasing
{
    /// <summary>Preserves the original character casing.</summary>
    Normal,

    /// <summary>Converts letters to uppercase.</summary>
    Upper,

    /// <summary>Converts letters to lowercase.</summary>
    Lower,
}
