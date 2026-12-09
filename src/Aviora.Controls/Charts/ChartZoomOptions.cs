namespace Aviora.Controls;

/// <summary>
/// Groups interactive zoom, pan, and box-zoom configuration options for a <see cref="CartesianChart"/>.
/// </summary>
public sealed class ChartZoomOptions
{
    /// <summary>Gets or sets whether mouse-wheel zooming is enabled.</summary>
    public bool IsZoomEnabled { get; set; }

    /// <summary>Gets or sets whether click-and-drag panning is enabled when zoomed in.</summary>
    public bool IsPanEnabled { get; set; }

    /// <summary>Gets or sets whether drag-to-select box zooming is enabled.</summary>
    public bool IsBoxZoomEnabled { get; set; }

    /// <summary>Gets or sets the minimum number of visible category slots allowed while zooming.</summary>
    public int MinVisiblePoints { get; set; } = 3;
}
