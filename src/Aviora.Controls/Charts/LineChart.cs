using Avalonia;
using Avalonia.Media;

namespace Aviora.Controls;

/// <summary>
/// Displays a reusable single-series or multi-series line chart with linear, smooth,
/// monotone-smooth, or step interpolation. Also supports mixed <see cref="ChartSeries"/> combinations
/// inherited from <see cref="CartesianChart"/>.
/// </summary>
public class LineChart : CartesianChart
{
    /// <summary>Defines the <see cref="LineBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush> LineBrushProperty =
        AvaloniaProperty.Register<LineChart, IBrush>(nameof(LineBrush), AvioraControlPalette.Accent);

    /// <summary>Defines the <see cref="StrokeThickness"/> property.</summary>
    public static readonly StyledProperty<double> StrokeThicknessProperty =
        AvaloniaProperty.Register<LineChart, double>(nameof(StrokeThickness), 2.0);

    /// <summary>Defines the <see cref="StrokeDashArray"/> property.</summary>
    public static readonly StyledProperty<IReadOnlyList<double>?> StrokeDashArrayProperty =
        AvaloniaProperty.Register<LineChart, IReadOnlyList<double>?>(nameof(StrokeDashArray));

    /// <summary>Defines the <see cref="LineCap"/> property.</summary>
    public static readonly StyledProperty<PenLineCap> LineCapProperty =
        AvaloniaProperty.Register<LineChart, PenLineCap>(nameof(LineCap), PenLineCap.Round);

    /// <summary>Defines the <see cref="InterpolationMode"/> property.</summary>
    public static readonly StyledProperty<LineInterpolationMode> InterpolationModeProperty =
        AvaloniaProperty.Register<LineChart, LineInterpolationMode>(
            nameof(InterpolationMode), LineInterpolationMode.Smooth);

    /// <summary>Defines the <see cref="LineTension"/> property.</summary>
    public static readonly StyledProperty<double> LineTensionProperty =
        AvaloniaProperty.Register<LineChart, double>(
            nameof(LineTension), 1.0, validate: v => double.IsFinite(v) && v >= 0.0 && v <= 2.0);

    /// <summary>Defines the <see cref="AreaFillBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> AreaFillBrushProperty =
        AvaloniaProperty.Register<LineChart, IBrush?>(nameof(AreaFillBrush));

    /// <summary>Defines the <see cref="ShowPoints"/> property.</summary>
    public static readonly StyledProperty<bool> ShowPointsProperty =
        AvaloniaProperty.Register<LineChart, bool>(nameof(ShowPoints), true);

    /// <summary>Defines the <see cref="PointBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> PointBrushProperty =
        AvaloniaProperty.Register<LineChart, IBrush?>(nameof(PointBrush));

    /// <summary>Defines the <see cref="PointRadius"/> property.</summary>
    public static readonly StyledProperty<double> PointRadiusProperty =
        AvaloniaProperty.Register<LineChart, double>(nameof(PointRadius), 3.0);

    /// <summary>Defines the <see cref="PointShape"/> property.</summary>
    public static readonly StyledProperty<ChartPointShape> PointShapeProperty =
        AvaloniaProperty.Register<LineChart, ChartPointShape>(nameof(PointShape), ChartPointShape.Circle);

    /// <summary>Defines the <see cref="PointStrokeBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> PointStrokeBrushProperty =
        AvaloniaProperty.Register<LineChart, IBrush?>(nameof(PointStrokeBrush));

    /// <summary>Defines the <see cref="PointStrokeThickness"/> property.</summary>
    public static readonly StyledProperty<double> PointStrokeThicknessProperty =
        AvaloniaProperty.Register<LineChart, double>(nameof(PointStrokeThickness));

    /// <summary>Defines the <see cref="SelectedPointBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> SelectedPointBrushProperty =
        AvaloniaProperty.Register<LineChart, IBrush?>(nameof(SelectedPointBrush));

    /// <summary>Defines the <see cref="SelectedPointRadius"/> property.</summary>
    public static readonly StyledProperty<double> SelectedPointRadiusProperty =
        AvaloniaProperty.Register<LineChart, double>(nameof(SelectedPointRadius), double.NaN);

    /// <summary>Defines the <see cref="HoverPointRadius"/> property.</summary>
    public static readonly StyledProperty<double> HoverPointRadiusProperty =
        AvaloniaProperty.Register<LineChart, double>(nameof(HoverPointRadius), double.NaN);

    /// <summary>Defines the <see cref="HoverHaloBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> HoverHaloBrushProperty =
        AvaloniaProperty.Register<LineChart, IBrush?>(nameof(HoverHaloBrush));

    /// <summary>Defines the <see cref="ShowDataLabels"/> property.</summary>
    public static readonly StyledProperty<bool> ShowDataLabelsProperty =
        AvaloniaProperty.Register<LineChart, bool>(nameof(ShowDataLabels));

    /// <summary>Defines the <see cref="DataLabelBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> DataLabelBrushProperty =
        AvaloniaProperty.Register<LineChart, IBrush?>(nameof(DataLabelBrush));

    /// <summary>Defines the <see cref="DataLabelFontSize"/> property.</summary>
    public static readonly StyledProperty<double> DataLabelFontSizeProperty =
        AvaloniaProperty.Register<LineChart, double>(nameof(DataLabelFontSize), 10.0);

    /// <summary>Defines the <see cref="DataLabelFormatter"/> property.</summary>
    public static readonly StyledProperty<Func<double, string>?> DataLabelFormatterProperty =
        AvaloniaProperty.Register<LineChart, Func<double, string>?>(nameof(DataLabelFormatter));

    private readonly LineChartRenderer _renderer = new();

    static LineChart()
    {
        AffectsRender<LineChart>(
            LineBrushProperty,
            StrokeThicknessProperty,
            StrokeDashArrayProperty,
            LineCapProperty,
            InterpolationModeProperty,
            LineTensionProperty,
            AreaFillBrushProperty,
            ShowPointsProperty,
            PointBrushProperty,
            PointRadiusProperty,
            PointShapeProperty,
            PointStrokeBrushProperty,
            PointStrokeThicknessProperty,
            SelectedPointBrushProperty,
            SelectedPointRadiusProperty,
            ShowDataLabelsProperty,
            DataLabelBrushProperty,
            DataLabelFontSizeProperty,
            DataLabelFormatterProperty);
    }

    /// <summary>Gets or sets the default stroke brush for rendered line segments.</summary>
    public IBrush LineBrush { get => GetValue(LineBrushProperty); set => SetValue(LineBrushProperty, value); }

    /// <summary>Gets or sets the default line stroke thickness in DIPs.</summary>
    public double StrokeThickness { get => GetValue(StrokeThicknessProperty); set => SetValue(StrokeThicknessProperty, value); }

    /// <summary>Gets or sets an optional dash pattern for rendered line strokes.</summary>
    public IReadOnlyList<double>? StrokeDashArray { get => GetValue(StrokeDashArrayProperty); set => SetValue(StrokeDashArrayProperty, value); }

    /// <summary>Gets or sets the stroke cap style applied to line ends and dashes.</summary>
    public PenLineCap LineCap { get => GetValue(LineCapProperty); set => SetValue(LineCapProperty, value); }

    /// <summary>Gets or sets how adjacent points are connected along each line series.</summary>
    public LineInterpolationMode InterpolationMode { get => GetValue(InterpolationModeProperty); set => SetValue(InterpolationModeProperty, value); }

    /// <summary>Gets or sets the curve tension multiplier in <c>[0, 2]</c> used by <see cref="LineInterpolationMode.Smooth"/>.</summary>
    public double LineTension { get => GetValue(LineTensionProperty); set => SetValue(LineTensionProperty, value); }

    /// <summary>Gets or sets an optional brush used to fill the area between the line and the baseline.</summary>
    public IBrush? AreaFillBrush { get => GetValue(AreaFillBrushProperty); set => SetValue(AreaFillBrushProperty, value); }

    /// <summary>Gets or sets whether data point markers are drawn along the line.</summary>
    public bool ShowPoints { get => GetValue(ShowPointsProperty); set => SetValue(ShowPointsProperty, value); }

    /// <summary>Gets or sets an optional fill brush for data point markers.</summary>
    public IBrush? PointBrush { get => GetValue(PointBrushProperty); set => SetValue(PointBrushProperty, value); }

    /// <summary>Gets or sets the radius of data point markers in DIPs.</summary>
    public double PointRadius { get => GetValue(PointRadiusProperty); set => SetValue(PointRadiusProperty, value); }

    /// <summary>Gets or sets the geometric shape used for data point markers.</summary>
    public ChartPointShape PointShape { get => GetValue(PointShapeProperty); set => SetValue(PointShapeProperty, value); }

    /// <summary>Gets or sets an optional outline stroke brush for data point markers.</summary>
    public IBrush? PointStrokeBrush { get => GetValue(PointStrokeBrushProperty); set => SetValue(PointStrokeBrushProperty, value); }

    /// <summary>Gets or sets the outline stroke thickness for data point markers in DIPs.</summary>
    public double PointStrokeThickness { get => GetValue(PointStrokeThicknessProperty); set => SetValue(PointStrokeThicknessProperty, value); }

    /// <summary>Gets or sets an optional override brush for the currently selected point marker.</summary>
    public IBrush? SelectedPointBrush { get => GetValue(SelectedPointBrushProperty); set => SetValue(SelectedPointBrushProperty, value); }

    /// <summary>Gets or sets an optional override radius for the currently selected point marker (<see cref="double.NaN"/> inherits <see cref="PointRadius"/>).</summary>
    public double SelectedPointRadius { get => GetValue(SelectedPointRadiusProperty); set => SetValue(SelectedPointRadiusProperty, value); }

    /// <summary>Gets or sets an optional override radius for the currently hovered point marker (<see cref="double.NaN"/> inherits <see cref="PointRadius"/>).</summary>
    public double HoverPointRadius { get => GetValue(HoverPointRadiusProperty); set => SetValue(HoverPointRadiusProperty, value); }

    /// <summary>Gets or sets an optional translucent halo brush rendered behind the hovered point marker.</summary>
    public IBrush? HoverHaloBrush { get => GetValue(HoverHaloBrushProperty); set => SetValue(HoverHaloBrushProperty, value); }

    /// <summary>Gets or sets whether numeric value labels are rendered near data points.</summary>
    public bool ShowDataLabels { get => GetValue(ShowDataLabelsProperty); set => SetValue(ShowDataLabelsProperty, value); }

    /// <summary>Gets or sets an optional foreground brush for point data labels.</summary>
    public IBrush? DataLabelBrush { get => GetValue(DataLabelBrushProperty); set => SetValue(DataLabelBrushProperty, value); }

    /// <summary>Gets or sets the font size of point data labels in DIPs.</summary>
    public double DataLabelFontSize { get => GetValue(DataLabelFontSizeProperty); set => SetValue(DataLabelFontSizeProperty, value); }

    /// <summary>Gets or sets an optional custom formatter for point data labels.</summary>
    public Func<double, string>? DataLabelFormatter { get => GetValue(DataLabelFormatterProperty); set => SetValue(DataLabelFormatterProperty, value); }

    internal int RenderStateBuildCount => _renderer.StateBuildCount;

    internal int MarkerGeometryCacheCount => _renderer.MarkerGeometryCacheCount;

    internal int PointPenCacheCount => _renderer.PointPenCacheCount;

    internal int SkiaFastPathRenderCount => _renderer.SkiaFastPathRenderCount;

    internal bool HasCachedGridPen => _renderer.HasCachedGridPen;

    internal bool HasCachedPlotBorderPen => _renderer.HasCachedPlotBorderPen;

    /// <inheritdoc />
    public override ChartPlotContext GetPlotContext() =>
        HasForeignSeries() ? base.GetPlotContext() : _renderer.CreatePlotContext(this, ChartItems);

    /// <inheritdoc />
    protected override IBrush GetDefaultSeriesBrush(ChartSeries series) =>
        series is LineChartSeries ? LineBrush : base.GetDefaultSeriesBrush(series);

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

    internal override bool HasHoverVisuals() =>
        base.HasHoverVisuals() || HasHoverItemVisuals();

    internal override bool HasHoverItemVisuals() =>
        HoverHaloBrush != null || (double.IsFinite(HoverPointRadius) && HoverPointRadius > 0);

    internal override Point? GetCurrentCrosshairSnapPoint(int hoveredItemIndex) =>
        HasForeignSeries()
            ? base.GetCurrentCrosshairSnapPoint(hoveredItemIndex)
            : _renderer.GetCrosshairSnapPoint(this, ChartItems, AnimatedValues, hoveredItemIndex);

    internal override bool IsInteractionOverlayProperty(AvaloniaProperty property) =>
        base.IsInteractionOverlayProperty(property) ||
        property == HoverPointRadiusProperty ||
        property == HoverHaloBrushProperty;

    internal override ChartInvalidationFlags ClassifyPropertyInvalidation(AvaloniaProperty property)
    {
        if (property == InterpolationModeProperty ||
            property == LineTensionProperty ||
            property == LineBrushProperty ||
            property == StrokeThicknessProperty ||
            property == StrokeDashArrayProperty ||
            property == LineCapProperty ||
            property == AreaFillBrushProperty ||
            property == ShowPointsProperty ||
            property == PointBrushProperty ||
            property == PointRadiusProperty ||
            property == PointShapeProperty ||
            property == PointStrokeBrushProperty ||
            property == PointStrokeThicknessProperty)
        {
            return ChartInvalidationFlags.SeriesGeometry;
        }

        if (property == SelectedPointBrushProperty ||
            property == SelectedPointRadiusProperty ||
            property == HoverPointRadiusProperty ||
            property == HoverHaloBrushProperty ||
            property == ShowDataLabelsProperty ||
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
            if (Series[i] is { } s && s is not LineChartSeries)
            {
                return true;
            }
        }

        return false;
    }
}
