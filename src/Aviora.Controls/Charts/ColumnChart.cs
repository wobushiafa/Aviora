using Avalonia;
using Avalonia.Media;
using Aviora.Core.Charts;

namespace Aviora.Controls;

/// <summary>
/// Displays a reusable single-series or multi-series column chart. Use <see cref="CartesianChart.Values"/>,
/// <see cref="CartesianChart.ItemsSource"/>, <see cref="CartesianChart.DataSource"/>, or <see cref="CartesianChart.Series"/>.
/// </summary>
public class ColumnChart : CartesianChart
{
    /// <summary>Defines the <see cref="SeriesLayoutMode"/> property.</summary>
    public static readonly StyledProperty<ColumnSeriesLayoutMode> SeriesLayoutModeProperty =
        AvaloniaProperty.Register<ColumnChart, ColumnSeriesLayoutMode>(
            nameof(SeriesLayoutMode), ColumnSeriesLayoutMode.Grouped);

    /// <summary>Defines the <see cref="BarWidthRatio"/> property.</summary>
    public static readonly StyledProperty<double> BarWidthRatioProperty =
        AvaloniaProperty.Register<ColumnChart, double>(nameof(BarWidthRatio), 0.55);

    /// <summary>Defines the <see cref="BarCornerRadius"/> property.</summary>
    public static readonly StyledProperty<CornerRadius> BarCornerRadiusProperty =
        AvaloniaProperty.Register<ColumnChart, CornerRadius>(nameof(BarCornerRadius));

    /// <summary>Defines the <see cref="MinBarWidth"/> property.</summary>
    public static readonly StyledProperty<double> MinBarWidthProperty =
        AvaloniaProperty.Register<ColumnChart, double>(nameof(MinBarWidth), 1.0);

    /// <summary>Defines the <see cref="MaxBarWidth"/> property.</summary>
    public static readonly StyledProperty<double> MaxBarWidthProperty =
        AvaloniaProperty.Register<ColumnChart, double>(nameof(MaxBarWidth), double.PositiveInfinity);

    /// <summary>Defines the <see cref="BarSpacingRatio"/> property.</summary>
    public static readonly StyledProperty<double> BarSpacingRatioProperty =
        AvaloniaProperty.Register<ColumnChart, double>(nameof(BarSpacingRatio), 0.12);

    /// <summary>Defines the <see cref="ColumnBackgroundBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> ColumnBackgroundBrushProperty =
        AvaloniaProperty.Register<ColumnChart, IBrush?>(nameof(ColumnBackgroundBrush));

    /// <summary>Defines the <see cref="HoverSlotBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> HoverSlotBrushProperty =
        AvaloniaProperty.Register<ColumnChart, IBrush?>(nameof(HoverSlotBrush));

    /// <summary>Defines the <see cref="DefaultBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush> DefaultBrushProperty =
        AvaloniaProperty.Register<ColumnChart, IBrush>(nameof(DefaultBrush), AvioraControlPalette.Accent);

    /// <summary>Defines the <see cref="SelectedBarBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> SelectedBarBrushProperty =
        AvaloniaProperty.Register<ColumnChart, IBrush?>(nameof(SelectedBarBrush));

    /// <summary>Defines the <see cref="SelectionOverlayBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> SelectionOverlayBrushProperty =
        AvaloniaProperty.Register<ColumnChart, IBrush?>(nameof(SelectionOverlayBrush));

    /// <summary>Defines the <see cref="SelectionStrokeBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush> SelectionStrokeBrushProperty =
        AvaloniaProperty.Register<ColumnChart, IBrush>(nameof(SelectionStrokeBrush), AvioraControlPalette.AccentStrong);

    /// <summary>Defines the <see cref="SelectionStrokeThickness"/> property.</summary>
    public static readonly StyledProperty<double> SelectionStrokeThicknessProperty =
        AvaloniaProperty.Register<ColumnChart, double>(nameof(SelectionStrokeThickness));

    /// <summary>Defines the <see cref="ShowDataLabels"/> property.</summary>
    public static readonly StyledProperty<bool> ShowDataLabelsProperty =
        AvaloniaProperty.Register<ColumnChart, bool>(nameof(ShowDataLabels));

    /// <summary>Defines the <see cref="DataLabelPosition"/> property.</summary>
    public static readonly StyledProperty<ColumnLabelPosition> DataLabelPositionProperty =
        AvaloniaProperty.Register<ColumnChart, ColumnLabelPosition>(
            nameof(DataLabelPosition), ColumnLabelPosition.Outside);

    /// <summary>Defines the <see cref="DataLabelBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> DataLabelBrushProperty =
        AvaloniaProperty.Register<ColumnChart, IBrush?>(nameof(DataLabelBrush));

    /// <summary>Defines the <see cref="DataLabelFontSize"/> property.</summary>
    public static readonly StyledProperty<double> DataLabelFontSizeProperty =
        AvaloniaProperty.Register<ColumnChart, double>(nameof(DataLabelFontSize), 10.0);

    /// <summary>Defines the <see cref="DataLabelFormatter"/> property.</summary>
    public static readonly StyledProperty<Func<double, string>?> DataLabelFormatterProperty =
        AvaloniaProperty.Register<ColumnChart, Func<double, string>?>(nameof(DataLabelFormatter));

    private readonly ColumnChartRenderer _renderer = new();

    static ColumnChart()
    {
        AffectsRender<ColumnChart>(
            SeriesLayoutModeProperty,
            BarWidthRatioProperty,
            BarCornerRadiusProperty,
            MinBarWidthProperty,
            MaxBarWidthProperty,
            BarSpacingRatioProperty,
            ColumnBackgroundBrushProperty,
            DefaultBrushProperty,
            SelectedBarBrushProperty,
            SelectionOverlayBrushProperty,
            SelectionStrokeBrushProperty,
            SelectionStrokeThicknessProperty,
            ShowDataLabelsProperty,
            DataLabelPositionProperty,
            DataLabelBrushProperty,
            DataLabelFontSizeProperty,
            DataLabelFormatterProperty);
    }

    /// <summary>Gets or sets how multiple column series are laid out within each category slot.</summary>
    public ColumnSeriesLayoutMode SeriesLayoutMode { get => GetValue(SeriesLayoutModeProperty); set => SetValue(SeriesLayoutModeProperty, value); }

    /// <summary>Gets or sets the fraction of each category slot width occupied by bars.</summary>
    public double BarWidthRatio { get => GetValue(BarWidthRatioProperty); set => SetValue(BarWidthRatioProperty, value); }

    /// <summary>Gets or sets the corner radius applied to column bars.</summary>
    public CornerRadius BarCornerRadius { get => GetValue(BarCornerRadiusProperty); set => SetValue(BarCornerRadiusProperty, value); }

    /// <summary>Gets or sets the minimum rendered width of a column bar in DIPs.</summary>
    public double MinBarWidth { get => GetValue(MinBarWidthProperty); set => SetValue(MinBarWidthProperty, value); }

    /// <summary>Gets or sets the maximum rendered width of a column bar in DIPs.</summary>
    public double MaxBarWidth { get => GetValue(MaxBarWidthProperty); set => SetValue(MaxBarWidthProperty, value); }

    /// <summary>Gets or sets the fraction of a grouped column width reserved for spacing between series bars.</summary>
    public double BarSpacingRatio { get => GetValue(BarSpacingRatioProperty); set => SetValue(BarSpacingRatioProperty, value); }

    /// <summary>Gets or sets an optional full-height track background brush drawn behind each column.</summary>
    public IBrush? ColumnBackgroundBrush { get => GetValue(ColumnBackgroundBrushProperty); set => SetValue(ColumnBackgroundBrushProperty, value); }

    /// <summary>Gets or sets an optional highlight brush drawn behind the currently hovered category slot.</summary>
    public IBrush? HoverSlotBrush { get => GetValue(HoverSlotBrushProperty); set => SetValue(HoverSlotBrushProperty, value); }

    /// <summary>Gets or sets the fallback fill brush used for columns without an explicit or threshold brush.</summary>
    public IBrush DefaultBrush { get => GetValue(DefaultBrushProperty); set => SetValue(DefaultBrushProperty, value); }

    /// <summary>Gets or sets an optional override brush used for the currently selected bar.</summary>
    public IBrush? SelectedBarBrush { get => GetValue(SelectedBarBrushProperty); set => SetValue(SelectedBarBrushProperty, value); }

    /// <summary>Gets or sets an optional translucent overlay brush drawn over the selected bar.</summary>
    public IBrush? SelectionOverlayBrush { get => GetValue(SelectionOverlayBrushProperty); set => SetValue(SelectionOverlayBrushProperty, value); }

    /// <summary>Gets or sets the outline stroke brush drawn around the selected bar.</summary>
    public IBrush SelectionStrokeBrush { get => GetValue(SelectionStrokeBrushProperty); set => SetValue(SelectionStrokeBrushProperty, value); }

    /// <summary>Gets or sets the outline stroke thickness drawn around the selected bar.</summary>
    public double SelectionStrokeThickness { get => GetValue(SelectionStrokeThicknessProperty); set => SetValue(SelectionStrokeThicknessProperty, value); }

    /// <summary>Gets or sets whether numeric value labels are rendered for column bars.</summary>
    public bool ShowDataLabels { get => GetValue(ShowDataLabelsProperty); set => SetValue(ShowDataLabelsProperty, value); }

    /// <summary>Gets or sets where numeric data labels are positioned relative to each column bar.</summary>
    public ColumnLabelPosition DataLabelPosition { get => GetValue(DataLabelPositionProperty); set => SetValue(DataLabelPositionProperty, value); }

    /// <summary>Gets or sets an optional foreground brush for column data labels.</summary>
    public IBrush? DataLabelBrush { get => GetValue(DataLabelBrushProperty); set => SetValue(DataLabelBrushProperty, value); }

    /// <summary>Gets or sets the font size of column data labels in DIPs.</summary>
    public double DataLabelFontSize { get => GetValue(DataLabelFontSizeProperty); set => SetValue(DataLabelFontSizeProperty, value); }

    /// <summary>Gets or sets an optional custom formatter for column data labels.</summary>
    public Func<double, string>? DataLabelFormatter { get => GetValue(DataLabelFormatterProperty); set => SetValue(DataLabelFormatterProperty, value); }

    internal int RenderStateBuildCount => _renderer.StateBuildCount;

    internal int ColumnDownsampleComputeCount => _renderer.ResolveColumnIndicesComputeCount;

    internal bool HasCachedGridPen => _renderer.HasCachedGridPen;

    internal bool HasCachedPlotBorderPen => _renderer.HasCachedPlotBorderPen;

    internal int[]? GetResolvedColumnIndices() =>
        _renderer.GetOrResolveColumnIndices(this, _renderer.GetOrEnsureState(this, ChartItems));

    internal ChartAxisScale GetCurrentScale() => _renderer.GetScale(this, ChartItems);

    internal Point? GetCrosshairSnapPoint(int hoveredItemIndex) =>
        GetCurrentCrosshairSnapPoint(hoveredItemIndex);

    internal int HitTestPoint(Point point) => HitTestDataPoint(point);

    /// <inheritdoc />
    public override ChartPlotContext GetPlotContext() =>
        HasForeignSeries() ? base.GetPlotContext() : _renderer.CreatePlotContext(this, ChartItems);

    /// <inheritdoc />
    protected override IBrush GetDefaultSeriesBrush(ChartSeries series) =>
        series is ColumnChartSeries ? DefaultBrush : base.GetDefaultSeriesBrush(series);

    internal override ChartRenderState? TryGetCurrentRenderState(IReadOnlyList<IChartDataPoint> items)
    {
        if (!ReferenceEquals(items, ChartItems))
        {
            return null;
        }

        return HasForeignSeries()
            ? base.TryGetCurrentRenderState(items)
            : _renderer.GetOrEnsureState(this, items);
    }

    internal override bool HasHoverVisuals() => base.HasHoverVisuals() || HasHoverCategoryVisuals();

    internal override bool HasHoverCategoryVisuals() => HoverSlotBrush != null;

    internal override Point? GetCurrentCrosshairSnapPoint(int hoveredItemIndex) =>
        HasForeignSeries()
            ? base.GetCurrentCrosshairSnapPoint(hoveredItemIndex)
            : _renderer.GetCrosshairSnapPoint(this, ChartItems, AnimatedValues, hoveredItemIndex);

    internal override bool IsInteractionOverlayProperty(AvaloniaProperty property) =>
        base.IsInteractionOverlayProperty(property) ||
        property == HoverSlotBrushProperty;

    internal override ChartInvalidationFlags ClassifyPropertyInvalidation(AvaloniaProperty property)
    {
        if (property == SeriesLayoutModeProperty ||
            property == BarWidthRatioProperty ||
            property == MinBarWidthProperty ||
            property == MaxBarWidthProperty ||
            property == BarSpacingRatioProperty)
        {
            return ChartInvalidationFlags.LayoutAndScale | ChartInvalidationFlags.SeriesGeometry;
        }

        if (property == BarCornerRadiusProperty ||
            property == ColumnBackgroundBrushProperty ||
            property == HoverSlotBrushProperty ||
            property == DefaultBrushProperty ||
            property == SelectedBarBrushProperty ||
            property == SelectionOverlayBrushProperty ||
            property == SelectionStrokeBrushProperty ||
            property == SelectionStrokeThicknessProperty ||
            property == ShowDataLabelsProperty ||
            property == DataLabelPositionProperty ||
            property == DataLabelBrushProperty ||
            property == DataLabelFontSizeProperty ||
            property == DataLabelFormatterProperty)
        {
            return ChartInvalidationFlags.VisualOnly;
        }

        return base.ClassifyPropertyInvalidation(property);
    }

    /// <inheritdoc />
    protected override void RenderChart(DrawingContext context)
    {
        if (HasForeignSeries())
        {
            base.RenderChart(context);
            return;
        }

        _renderer.Render(
            context,
            this,
            ChartItems,
            AnimatedValues);
    }

    internal override void RenderInteractionOverlay(DrawingContext context)
    {
        if (HasForeignSeries())
        {
            base.RenderInteractionOverlay(context);
            return;
        }

        _renderer.RenderInteractionOverlay(
            context,
            this,
            ChartItems,
            AnimatedValues);
    }

    /// <inheritdoc />
    protected override int HitTestDataPoint(Point point) =>
        HasForeignSeries() ? base.HitTestDataPoint(point) : _renderer.HitTest(this, ChartItems, point);

    /// <inheritdoc />
    protected override int HitTestCategory(Point point) =>
        HasForeignSeries() ? base.HitTestCategory(point) : _renderer.HitTestCategory(this, ChartItems, point);

    /// <inheritdoc />
    protected override Rect GetCurrentPlotBounds() =>
        HasForeignSeries() ? base.GetCurrentPlotBounds() : _renderer.GetPlotBounds(this, ChartItems);

    /// <inheritdoc />
    protected override int GetCurrentCategoryCount() =>
        HasForeignSeries() ? base.GetCurrentCategoryCount() : _renderer.GetCategoryCount(this, ChartItems);

    /// <inheritdoc />
    protected override bool TryToggleLegendAt(Point point) =>
        HasForeignSeries() ? base.TryToggleLegendAt(point) : _renderer.TryToggleLegendAt(this, ChartItems, point);

    internal override IReadOnlyList<Rect> GetLegendItemBounds()
    {
        if (LegendItemTemplate != null || HasForeignSeries())
        {
            return base.GetLegendItemBounds();
        }

        return _renderer.GetLegendItemBounds(this, ChartItems);
    }

    internal override void InvalidateChartState(ChartInvalidationFlags flags)
    {
        base.InvalidateChartState(flags);
        _renderer.Invalidate(flags);
    }

    private bool HasForeignSeries()
    {
        for (int i = 0; i < Series.Count; i++)
        {
            if (Series[i] is { } s && s is not ColumnChartSeries)
            {
                return true;
            }
        }

        return false;
    }
}
