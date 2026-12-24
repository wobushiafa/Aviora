using Avalonia;

namespace Aviora.Controls;

/// <summary>
/// Provides data for hero flight lifecycle events.
/// </summary>
public sealed class HeroFlightEventArgs : EventArgs
{
    /// <summary>
    /// Initializes a new instance of the <see cref="HeroFlightEventArgs"/> class.
    /// </summary>
    /// <param name="tag">The shared hero key or tag.</param>
    /// <param name="sourceBounds">The starting bounds in <see cref="HeroHost"/> coordinates.</param>
    /// <param name="destinationBounds">The target bounds in <see cref="HeroHost"/> coordinates.</param>
    /// <param name="duration">The configured flight duration.</param>
    /// <param name="flightMode">The flight interpolation mode.</param>
    public HeroFlightEventArgs(
        object tag,
        Rect sourceBounds,
        Rect destinationBounds,
        TimeSpan duration,
        HeroFlightMode flightMode)
        : this(tag, sourceBounds, destinationBounds, duration, flightMode, HeroShuttleMode.Snapshot, isCancelled: false)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="HeroFlightEventArgs"/> class with shuttle mode
    /// and cancellation details.
    /// </summary>
    /// <param name="tag">The shared hero key or tag.</param>
    /// <param name="sourceBounds">The starting bounds in <see cref="HeroHost"/> coordinates.</param>
    /// <param name="destinationBounds">The target bounds in <see cref="HeroHost"/> coordinates.</param>
    /// <param name="duration">The configured flight duration.</param>
    /// <param name="flightMode">The flight interpolation mode.</param>
    /// <param name="shuttleMode">The shuttle rendering mode used for the flight.</param>
    /// <param name="isCancelled">Whether the flight ended early due to cancellation or interruption.</param>
    public HeroFlightEventArgs(
        object tag,
        Rect sourceBounds,
        Rect destinationBounds,
        TimeSpan duration,
        HeroFlightMode flightMode,
        HeroShuttleMode shuttleMode,
        bool isCancelled)
    {
        Tag = tag;
        SourceBounds = sourceBounds;
        DestinationBounds = destinationBounds;
        Duration = duration;
        FlightMode = flightMode;
        ShuttleMode = shuttleMode;
        IsCancelled = isCancelled;
    }

    /// <summary>Gets the shared hero key or tag.</summary>
    public object Tag { get; }

    /// <summary>Gets the starting bounds in <see cref="HeroHost"/> coordinates.</summary>
    public Rect SourceBounds { get; }

    /// <summary>Gets the target bounds in <see cref="HeroHost"/> coordinates.</summary>
    public Rect DestinationBounds { get; }

    /// <summary>Gets the configured flight duration.</summary>
    public TimeSpan Duration { get; }

    /// <summary>Gets the flight interpolation mode.</summary>
    public HeroFlightMode FlightMode { get; }

    /// <summary>Gets the shuttle rendering mode used for the flight.</summary>
    public HeroShuttleMode ShuttleMode { get; }

    /// <summary>Gets whether the flight ended early because it was cancelled or interrupted.</summary>
    public bool IsCancelled { get; }
}
