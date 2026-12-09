using Avalonia;
using Avalonia.Media;
using Aviora.Core.Charts;

namespace Aviora.Controls;

#pragma warning disable CS1591

/// <summary>
/// Displays a reusable single-series or multi-series column chart. Use <see cref="CartesianChart.Values"/>,
/// <see cref="CartesianChart.ItemsSource"/>, <see cref="CartesianChart.DataSource"/>, or <see cref="CartesianChart.Series"/>.
/// </summary>
public class ColumnChart : CartesianChart
{
    public static readonly StyledProperty<ColumnSeriesLayoutMode> SeriesLayoutModeProperty =
        AvaloniaProperty.Register<ColumnChart, ColumnSeriesLayoutMode>(
            nameof(SeriesLayoutMode), ColumnSeriesLayoutMode.Grouped);
    public static readonly StyledProperty<double> BarWidthRatioProperty =
        AvaloniaProperty.Register<ColumnChart, double>(nameof(BarWidthRatio), 0.55);
    public static readonly StyledProperty<CornerRadius> BarCornerRadiusProperty =
        AvaloniaProperty.Register<ColumnChart, CornerRadius>(nameof(BarCornerRadius));
    public static readonly StyledProperty<double> MinBarWidthProperty =
        AvaloniaProperty.Register<ColumnChart, double>(nameof(MinBarWidth), 1.0);
    public static readonly StyledProperty<double> MaxBarWidthProperty =
        AvaloniaProperty.Register<ColumnChart, double>(nameof(MaxBarWidth), double.PositiveInfinity);
    public static readonly StyledProperty<double> BarSpacingRatioProperty =
        AvaloniaProperty.Register<ColumnChart, double>(nameof(BarSpacingRatio), 0.12);
    public static readonly StyledProperty<IBrush?> ColumnBackgroundBrushProperty =
        AvaloniaProperty.Register<ColumnChart, IBrush?>(nameof(ColumnBackgroundBrush));
    public static readonly StyledProperty<IBrush?> HoverSlotBrushProperty =
        AvaloniaProperty.Register<ColumnChart, IBrush?>(nameof(HoverSlotBrush));
    public static readonly StyledProperty<IBrush> DefaultBrushProperty =
        AvaloniaProperty.Register<ColumnChart, IBrush>(nameof(DefaultBrush), AvioraControlPalette.Accent);
    public static readonly StyledProperty<IBrush?> SelectedBarBrushProperty =
        AvaloniaProperty.Register<ColumnChart, IBrush?>(nameof(SelectedBarBrush));
    public static readonly StyledProperty<IBrush?> SelectionOverlayBrushProperty =
        AvaloniaProperty.Register<ColumnChart, IBrush?>(nameof(SelectionOverlayBrush));
    public static readonly StyledProperty<IBrush> SelectionStrokeBrushProperty =
        AvaloniaProperty.Register<ColumnChart, IBrush>(nameof(SelectionStrokeBrush), AvioraControlPalette.AccentStrong);
    public static readonly StyledProperty<double> SelectionStrokeThicknessProperty =
        AvaloniaProperty.Register<ColumnChart, double>(nameof(SelectionStrokeThickness));
    public static readonly StyledProperty<bool> ShowDataLabelsProperty =
        AvaloniaProperty.Register<ColumnChart, bool>(nameof(ShowDataLabels));
    public static readonly StyledProperty<ColumnLabelPosition> DataLabelPositionProperty =
        AvaloniaProperty.Register<ColumnChart, ColumnLabelPosition>(
            nameof(DataLabelPosition), ColumnLabelPosition.Outside);
    public static readonly StyledProperty<IBrush?> DataLabelBrushProperty =
        AvaloniaProperty.Register<ColumnChart, IBrush?>(nameof(DataLabelBrush));
    public static readonly StyledProperty<double> DataLabelFontSizeProperty =
        AvaloniaProperty.Register<ColumnChart, double>(nameof(DataLabelFontSize), 10.0);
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

    public ColumnSeriesLayoutMode SeriesLayoutMode { get => GetValue(SeriesLayoutModeProperty); set => SetValue(SeriesLayoutModeProperty, value); }
    public double BarWidthRatio { get => GetValue(BarWidthRatioProperty); set => SetValue(BarWidthRatioProperty, value); }
    public CornerRadius BarCornerRadius { get => GetValue(BarCornerRadiusProperty); set => SetValue(BarCornerRadiusProperty, value); }
    public double MinBarWidth { get => GetValue(MinBarWidthProperty); set => SetValue(MinBarWidthProperty, value); }
    public double MaxBarWidth { get => GetValue(MaxBarWidthProperty); set => SetValue(MaxBarWidthProperty, value); }
    public double BarSpacingRatio { get => GetValue(BarSpacingRatioProperty); set => SetValue(BarSpacingRatioProperty, value); }
    public IBrush? ColumnBackgroundBrush { get => GetValue(ColumnBackgroundBrushProperty); set => SetValue(ColumnBackgroundBrushProperty, value); }
    public IBrush? HoverSlotBrush { get => GetValue(HoverSlotBrushProperty); set => SetValue(HoverSlotBrushProperty, value); }
    public IBrush DefaultBrush { get => GetValue(DefaultBrushProperty); set => SetValue(DefaultBrushProperty, value); }
    public IBrush? SelectedBarBrush { get => GetValue(SelectedBarBrushProperty); set => SetValue(SelectedBarBrushProperty, value); }
    public IBrush? SelectionOverlayBrush { get => GetValue(SelectionOverlayBrushProperty); set => SetValue(SelectionOverlayBrushProperty, value); }
    public IBrush SelectionStrokeBrush { get => GetValue(SelectionStrokeBrushProperty); set => SetValue(SelectionStrokeBrushProperty, value); }
    public double SelectionStrokeThickness { get => GetValue(SelectionStrokeThicknessProperty); set => SetValue(SelectionStrokeThicknessProperty, value); }
    public bool ShowDataLabels { get => GetValue(ShowDataLabelsProperty); set => SetValue(ShowDataLabelsProperty, value); }
    public ColumnLabelPosition DataLabelPosition { get => GetValue(DataLabelPositionProperty); set => SetValue(DataLabelPositionProperty, value); }
    public IBrush? DataLabelBrush { get => GetValue(DataLabelBrushProperty); set => SetValue(DataLabelBrushProperty, value); }
    public double DataLabelFontSize { get => GetValue(DataLabelFontSizeProperty); set => SetValue(DataLabelFontSizeProperty, value); }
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

    public override ChartPlotContext GetPlotContext() =>
        HasForeignSeries() ? base.GetPlotContext() : _renderer.CreatePlotContext(this, ChartItems);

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

    protected override int HitTestDataPoint(Point point) =>
        HasForeignSeries() ? base.HitTestDataPoint(point) : _renderer.HitTest(this, ChartItems, point);

    protected override int HitTestCategory(Point point) =>
        HasForeignSeries() ? base.HitTestCategory(point) : _renderer.HitTestCategory(this, ChartItems, point);

    protected override Rect GetCurrentPlotBounds() =>
        HasForeignSeries() ? base.GetCurrentPlotBounds() : _renderer.GetPlotBounds(this, ChartItems);

    protected override int GetCurrentCategoryCount() =>
        HasForeignSeries() ? base.GetCurrentCategoryCount() : _renderer.GetCategoryCount(this, ChartItems);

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

#pragma warning restore CS1591
