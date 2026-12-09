using Avalonia;
using Aviora.Core.Charts;

namespace Aviora.Controls;

/// <summary>
/// Exposes plot geometry, active axis scales, interaction state, series metadata, and bidirectional
/// coordinate helpers to custom chart render callbacks and <see cref="ChartSeries"/> subclasses.
/// </summary>
public readonly struct ChartPlotContext
{
    private readonly ChartAxisScaleMode _scaleMode;
    private readonly bool _isYInverted;
    private readonly bool _isXInverted;
    private readonly IReadOnlyList<ResolvedYAxis>? _yAxes;
    private readonly IReadOnlyList<ChartSeries>? _series;

    internal ChartPlotContext(
        Rect plot,
        ChartAxisScale scale,
        int categoryCount,
        int viewportStartIndex,
        int viewportCount,
        double slotWidth,
        ChartAxisScaleMode scaleMode = ChartAxisScaleMode.Linear,
        bool isYInverted = false,
        bool isXInverted = false,
        IReadOnlyList<ResolvedYAxis>? yAxes = null,
        IChartDataPoint? hoveredItem = null,
        IChartDataPoint? selectedItem = null,
        IReadOnlyList<ChartSeries>? series = null)
    {
        Plot = plot;
        Scale = scale;
        CategoryCount = categoryCount;
        ViewportStartIndex = viewportStartIndex;
        ViewportCount = viewportCount;
        SlotWidth = slotWidth;
        _scaleMode = scaleMode;
        _isYInverted = isYInverted;
        _isXInverted = isXInverted;
        _yAxes = yAxes;
        HoveredItem = hoveredItem;
        SelectedItem = selectedItem;
        _series = series;
    }

    /// <summary>Gets the plot bounding rectangle in control DIPs.</summary>
    public Rect Plot { get; }

    /// <summary>Gets the active Y-axis scale for this context.</summary>
    public ChartAxisScale Scale { get; }

    /// <summary>Gets the total number of categories in the chart.</summary>
    public int CategoryCount { get; }

    /// <summary>Gets the first visible category index in the current zoom viewport.</summary>
    public int ViewportStartIndex { get; }

    /// <summary>Gets the number of visible categories in the current zoom viewport.</summary>
    public int ViewportCount { get; }

    /// <summary>Gets the horizontal width of one visible category slot in DIPs.</summary>
    public double SlotWidth { get; }

    /// <summary>Gets the currently hovered data point, or <see langword="null"/> when none is hovered.</summary>
    public IChartDataPoint? HoveredItem { get; }

    /// <summary>Gets the currently selected data point, or <see langword="null"/> when none is selected.</summary>
    public IChartDataPoint? SelectedItem { get; }

    /// <summary>Gets the number of series configured on the chart.</summary>
    public int SeriesCount => _series?.Count ?? 0;

    /// <summary>Gets the read-only list of series configured on the chart.</summary>
    public IReadOnlyList<ChartSeries> Series => _series ?? [];

    /// <summary>Maps a category index to its horizontal center X coordinate in control DIPs.</summary>
    public double MapCategoryCenterX(int categoryIndex)
    {
        double offset = ((categoryIndex - ViewportStartIndex) * SlotWidth) + (SlotWidth / 2);
        return _isXInverted ? Plot.Right - offset : Plot.Left + offset;
    }

    /// <summary>
    /// Maps a horizontal screen X coordinate in control DIPs back to its continuous category index coordinate.
    /// Round-trips with <see cref="MapCategoryCenterX"/>.
    /// </summary>
    public double UnmapX(double screenX)
    {
        if (SlotWidth <= 0 || !double.IsFinite(screenX))
        {
            return double.NaN;
        }

        double distance = _isXInverted ? Plot.Right - screenX : screenX - Plot.Left;
        return ViewportStartIndex + (distance / SlotWidth) - 0.5;
    }

    /// <summary>Maps a data value to its vertical Y coordinate in control DIPs using the active Y axis.</summary>
    public double MapY(double value) =>
        ChartLayoutCalculator.MapY(value, Plot, Scale, _scaleMode, _isYInverted);

    /// <summary>
    /// Maps a data value to its vertical Y coordinate in control DIPs using the axis identified by <paramref name="yAxisKey"/>.
    /// Falls back to the active Y axis when <paramref name="yAxisKey"/> is <see langword="null"/> or not found.
    /// </summary>
    public double MapY(double value, string? yAxisKey)
    {
        if (TryFindYAxis(yAxisKey, out ResolvedYAxis? axis) && axis != null)
        {
            return axis.MapY(value, Plot);
        }

        return MapY(value);
    }

    /// <summary>
    /// Maps a vertical screen Y coordinate in control DIPs back to a data value on the active Y axis.
    /// Round-trips with <see cref="MapY(double)"/>.
    /// </summary>
    public double UnmapY(double screenY) =>
        ChartLayoutCalculator.UnmapY(screenY, Plot, Scale, _scaleMode, _isYInverted);

    /// <summary>
    /// Maps a vertical screen Y coordinate in control DIPs back to a data value on the axis identified by <paramref name="yAxisKey"/>.
    /// Falls back to the active Y axis when <paramref name="yAxisKey"/> is <see langword="null"/> or not found.
    /// </summary>
    public double UnmapY(double screenY, string? yAxisKey)
    {
        if (TryFindYAxis(yAxisKey, out ResolvedYAxis? axis) && axis != null)
        {
            return axis.UnmapY(screenY, Plot);
        }

        return UnmapY(screenY);
    }

    /// <summary>Gets the resolved <see cref="ChartAxisScale"/> for <paramref name="yAxisKey"/>, or the active scale if omitted.</summary>
    public ChartAxisScale GetYAxisScale(string? yAxisKey) =>
        TryFindYAxis(yAxisKey, out ResolvedYAxis? axis) && axis != null ? axis.Scale : Scale;

    internal ChartPlotContext ForYAxis(ResolvedYAxis axis) =>
        new(
            Plot,
            axis.Scale,
            CategoryCount,
            ViewportStartIndex,
            ViewportCount,
            SlotWidth,
            axis.ScaleMode,
            axis.IsInverted,
            _isXInverted,
            _yAxes,
            HoveredItem,
            SelectedItem,
            _series);

    private bool TryFindYAxis(string? yAxisKey, out ResolvedYAxis? axis)
    {
        if (_yAxes != null && !string.IsNullOrEmpty(yAxisKey))
        {
            for (int i = 0; i < _yAxes.Count; i++)
            {
                if (string.Equals(_yAxes[i].Key, yAxisKey, StringComparison.Ordinal))
                {
                    axis = _yAxes[i];
                    return true;
                }
            }
        }

        axis = null;
        return false;
    }
}
