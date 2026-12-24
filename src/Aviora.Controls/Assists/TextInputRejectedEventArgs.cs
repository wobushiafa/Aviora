using Avalonia.Interactivity;

namespace Aviora.Controls;

/// <summary>
/// Provides event data when <see cref="TextInputAssist"/> rejects or sanitizes candidate text input.
/// </summary>
public sealed class TextInputRejectedEventArgs : RoutedEventArgs
{
    /// <summary>Initializes a new instance of the <see cref="TextInputRejectedEventArgs"/> class.</summary>
    /// <param name="routedEvent">The routed event identifier.</param>
    /// <param name="source">The source <see cref="Avalonia.Controls.TextBox"/>.</param>
    /// <param name="proposedText">The candidate text before filtering.</param>
    /// <param name="acceptedText">The resulting accepted text after filtering.</param>
    public TextInputRejectedEventArgs(
        RoutedEvent routedEvent,
        object? source,
        string proposedText,
        string acceptedText)
        : base(routedEvent, source)
    {
        ProposedText = proposedText;
        AcceptedText = acceptedText;
    }

    /// <summary>Gets the candidate text before filtering was applied.</summary>
    public string ProposedText { get; }

    /// <summary>Gets the resulting accepted text after filtering.</summary>
    public string AcceptedText { get; }
}
