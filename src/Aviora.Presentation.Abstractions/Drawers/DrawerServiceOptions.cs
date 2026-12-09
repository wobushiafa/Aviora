namespace Aviora.Presentation.Drawers;

/// <summary>Defines application-wide defaults applied by a drawer service.</summary>
public class DrawerServiceOptions
{
    private double? _defaultSize;
    private TimeSpan? _defaultPaneAnimationDuration;
    private TimeSpan? _defaultOverlayAnimationDuration;

    /// <summary>Gets the default edge from which drawers open when a request does not specify placement.</summary>
    public DrawerPlacement DefaultPlacement { get; init; } = DrawerPlacement.Right;

    /// <summary>Gets the default display mode used when a request does not specify one.</summary>
    public DrawerDisplayMode DefaultDisplayMode { get; init; } = DrawerDisplayMode.Overlay;

    /// <summary>Gets an optional default drawer pane size override.</summary>
    public double? DefaultSize
    {
        get => _defaultSize;
        init
        {
            if (value.HasValue && !double.IsNaN(value.Value) && value.Value < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Default drawer size cannot be negative.");
            }

            _defaultSize = value;
        }
    }

    /// <summary>Gets whether interacting with the overlay closes a drawer by default.</summary>
    public bool DefaultLightDismiss { get; init; } = true;

    /// <summary>Gets whether Escape closes a drawer by default.</summary>
    public bool DefaultEscapeKey { get; init; } = true;

    /// <summary>Gets whether the drawer overlay is visible by default.</summary>
    public bool DefaultOverlayVisible { get; init; } = true;

    /// <summary>Gets whether drawer transitions are enabled by default.</summary>
    public bool DefaultAnimationEnabled { get; init; } = true;

    /// <summary>Gets an optional default pane animation duration.</summary>
    public TimeSpan? DefaultPaneAnimationDuration
    {
        get => _defaultPaneAnimationDuration;
        init
        {
            if (value.HasValue && value.Value < TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Animation duration cannot be negative.");
            }

            _defaultPaneAnimationDuration = value;
        }
    }

    /// <summary>Gets an optional default overlay animation duration.</summary>
    public TimeSpan? DefaultOverlayAnimationDuration
    {
        get => _defaultOverlayAnimationDuration;
        init
        {
            if (value.HasValue && value.Value < TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Animation duration cannot be negative.");
            }

            _defaultOverlayAnimationDuration = value;
        }
    }
}
