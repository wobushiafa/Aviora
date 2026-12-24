namespace Aviora.Core.Input;

/// <summary>
/// Specifies when commit-time normalization (such as clamping to <c>Minimum</c>/<c>Maximum</c>,
/// trimming, or padding decimal places) is applied.
/// </summary>
public enum TextInputCoerceTrigger
{
    /// <summary>Applies normalization when the control loses focus or when the user presses Enter.</summary>
    LostFocusAndEnter,

    /// <summary>Applies normalization only when the control loses focus.</summary>
    LostFocus,

    /// <summary>Applies normalization immediately after each valid edit in addition to focus loss and Enter.</summary>
    Immediate,

    /// <summary>Disables automatic commit-time normalization; only character/format filtering runs.</summary>
    None,
}
