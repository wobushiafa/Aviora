namespace Aviora.Controls;

/// <summary>
/// Specifies the semantic validation status displayed by <see cref="OtpInput"/>.
/// </summary>
public enum OtpInputStatus
{
    /// <summary>Default neutral appearance.</summary>
    Default,

    /// <summary>Indicates a verified or valid code.</summary>
    Success,

    /// <summary>Indicates a caution or expiring code state.</summary>
    Warning,

    /// <summary>Indicates an invalid or rejected code.</summary>
    Error,
}
