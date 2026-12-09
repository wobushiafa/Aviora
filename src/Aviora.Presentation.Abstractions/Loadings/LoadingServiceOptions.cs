namespace Aviora.Presentation.Loadings;

/// <summary>Defines application-wide defaults applied by a loading service.</summary>
public class LoadingServiceOptions
{
    private TimeSpan? _defaultShowDelay;
    private TimeSpan? _defaultMinimumDisplayDuration;
    private TimeSpan? _defaultCloseDelay;

    /// <summary>Gets an optional default delay before the loading overlay becomes visible.</summary>
    public TimeSpan? DefaultShowDelay
    {
        get => _defaultShowDelay;
        init
        {
            if (value.HasValue && value.Value < TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Show delay cannot be negative.");
            }

            _defaultShowDelay = value;
        }
    }

    /// <summary>Gets an optional default minimum duration an opened loading overlay remains visible.</summary>
    public TimeSpan? DefaultMinimumDisplayDuration
    {
        get => _defaultMinimumDisplayDuration;
        init
        {
            if (value.HasValue && value.Value < TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Minimum display duration cannot be negative.");
            }

            _defaultMinimumDisplayDuration = value;
        }
    }

    /// <summary>Gets an optional default delay before the loading overlay closes after all sessions end.</summary>
    public TimeSpan? DefaultCloseDelay
    {
        get => _defaultCloseDelay;
        init
        {
            if (value.HasValue && value.Value < TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Close delay cannot be negative.");
            }

            _defaultCloseDelay = value;
        }
    }

    /// <summary>Gets an optional default message displayed when a request supplies no content.</summary>
    public string? DefaultMessage { get; init; }

    /// <summary>Gets an optional default content object displayed when a request supplies no content.</summary>
    public object? DefaultContent { get; init; }

    /// <summary>Gets an optional default indicator style name (e.g., <c>"Ring"</c>, <c>"Dots"</c>, <c>"Pulse"</c>).</summary>
    public string? DefaultIndicatorStyle { get; init; }

    /// <summary>Gets an optional default indicating whether the dim overlay backdrop is visible.</summary>
    public bool? DefaultIsOverlayVisible { get; init; }
}
