using Avalonia.Interactivity;

namespace Aviora.Controls;

/// <summary>
/// Provides event data when all slots of an <see cref="OtpInput"/> have been filled.
/// </summary>
public sealed class OtpCompletedEventArgs : RoutedEventArgs
{
    /// <summary>Initializes a new instance of the <see cref="OtpCompletedEventArgs"/> class.</summary>
    /// <param name="routedEvent">The routed event identifier.</param>
    /// <param name="source">The source <see cref="OtpInput"/>.</param>
    /// <param name="value">The completed verification code string.</param>
    public OtpCompletedEventArgs(RoutedEvent routedEvent, object? source, string value)
        : base(routedEvent, source)
    {
        Value = value;
    }

    /// <summary>Gets the completed verification code.</summary>
    public string Value { get; }
}
