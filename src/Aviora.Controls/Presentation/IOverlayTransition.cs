using Avalonia;
using Avalonia.Controls;

namespace Aviora.Controls;

/// <summary>
/// Defines a pluggable enter/exit transition strategy for overlay presentation hosts such as
/// <see cref="Dialog"/>, <see cref="Drawer"/>, <see cref="LoadingOverlay"/>, and <see cref="ToastHost"/>.
/// </summary>
public interface IOverlayTransition
{
    /// <summary>Gets the open transition duration for the specified host.</summary>
    TimeSpan GetOpenDuration(Control host);

    /// <summary>Gets the close transition duration for the specified host.</summary>
    TimeSpan GetCloseDuration(Control host);

    /// <summary>Prepares the overlay and surface visuals before the open transition begins.</summary>
    void PrepareOpen(Control host, Visual? overlay, Visual? surface);

    /// <summary>Runs the open transition and invokes <paramref name="onCompleted"/> when finished.</summary>
    void RunOpen(Control host, Visual? overlay, Visual? surface, Action onCompleted);

    /// <summary>Runs the close transition and invokes <paramref name="onCompleted"/> when finished.</summary>
    void RunClose(Control host, Visual? overlay, Visual? surface, Action onCompleted);

    /// <summary>Cancels any active transition on the specified overlay and surface visuals.</summary>
    void Cancel(Control host, Visual? overlay, Visual? surface);
}
