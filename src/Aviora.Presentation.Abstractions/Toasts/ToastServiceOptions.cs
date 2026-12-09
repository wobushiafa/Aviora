namespace Aviora.Presentation.Toasts;

/// <summary>Defines application-wide defaults applied by a toast service.</summary>
public class ToastServiceOptions
{
    private TimeSpan _defaultDuration = TimeSpan.FromSeconds(4);
    private int _maxQueueSize;

    /// <summary>Gets the default placement applied when a request does not specify one.</summary>
    public ToastPlacement DefaultPlacement { get; init; } = ToastPlacement.TopRight;

    /// <summary>Gets the default display duration applied when a request does not specify one.</summary>
    public TimeSpan DefaultDuration
    {
        get => _defaultDuration;
        init
        {
            if (value != Timeout.InfiniteTimeSpan && value <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Toast duration must be positive or infinite.");
            }

            _defaultDuration = value;
        }
    }

    /// <summary>Gets the default semantic severity applied when a request does not specify one.</summary>
    public ToastSeverity DefaultSeverity { get; init; } = ToastSeverity.Information;

    /// <summary>Gets whether toasts are user-dismissible by default.</summary>
    public bool DefaultDismissible { get; init; } = true;

    /// <summary>Gets an optional default for click-to-dismiss behavior.</summary>
    public bool? DefaultClickDismissEnabled { get; init; }

    /// <summary>
    /// Gets the maximum number of active and queued notifications retained per host.
    /// Zero indicates an unbounded queue.
    /// </summary>
    public int MaxQueueSize
    {
        get => _maxQueueSize;
        init
        {
            if (value < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "MaxQueueSize cannot be negative.");
            }

            _maxQueueSize = value;
        }
    }
}
