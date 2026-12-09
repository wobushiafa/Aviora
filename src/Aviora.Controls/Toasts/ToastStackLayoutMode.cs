namespace Aviora.Controls;

/// <summary>
/// Specifies how notifications are arranged within each placement panel of a <see cref="ToastHost"/>.
/// </summary>
public enum ToastStackLayoutMode
{
    /// <summary>Displays all active notifications in a standard spaced vertical list.</summary>
    Expanded,

    /// <summary>
    /// Layers notifications in a compact 3D deck with depth scaling, perspective tilt, and vertical peek offsets,
    /// smoothly expanding into a full list on pointer hover or when <see cref="ToastHost.IsStackExpanded"/> is enabled.
    /// </summary>
    Stacked,
}
