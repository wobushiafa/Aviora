namespace Aviora.Presentation.Loadings;

/// <summary>Describes per-request behavior and visual overrides for a loading presentation.</summary>
public sealed class LoadingRequestOptions
{
    private TimeSpan? _showDelay;
    private TimeSpan? _minimumDisplayDuration;
    private TimeSpan? _closeDelay;

    /// <summary>Gets an optional delay before the loading overlay opens for this request.</summary>
    public TimeSpan? ShowDelay
    {
        get => _showDelay;
        init
        {
            if (value.HasValue && value.Value < TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Show delay cannot be negative.");
            }

            _showDelay = value;
        }
    }

    /// <summary>Gets an optional minimum display duration override for this request.</summary>
    public TimeSpan? MinimumDisplayDuration
    {
        get => _minimumDisplayDuration;
        init
        {
            if (value.HasValue && value.Value < TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Minimum display duration cannot be negative.");
            }

            _minimumDisplayDuration = value;
        }
    }

    /// <summary>Gets an optional close delay override for this request.</summary>
    public TimeSpan? CloseDelay
    {
        get => _closeDelay;
        init
        {
            if (value.HasValue && value.Value < TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Close delay cannot be negative.");
            }

            _closeDelay = value;
        }
    }

    /// <summary>Gets an optional indicator style name override (e.g., <c>"Ring"</c>, <c>"Dots"</c>, <c>"Pulse"</c>).</summary>
    public string? IndicatorStyle { get; init; }

    /// <summary>Gets an optional override controlling whether the dim overlay backdrop is visible.</summary>
    public bool? IsOverlayVisible { get; init; }
}
