using System.Globalization;
using Avalonia;
using Avalonia.Media;
using Aviora.Core.Charts;

namespace Aviora.Controls;

internal abstract class CartesianChartRenderer<TChart>
    where TChart : CartesianChart
{
    private const double TickLength = 4.0;
    private const double AxisLabelGap = 6.0;
    private const double AxisTitleGap = 6.0;

    private readonly ChartTextLayout _textLayout = new();
    private readonly Dictionary<int, Pen> _thresholdPens = [];
    private ChartRenderState? _state;
    private XAxisLabelCache? _xAxisLabelCache;
    private Pen? _cachedPlotBorderPen;
    private Pen? _cachedGridPen;
    private Pen? _cachedVerticalGridPen;
    private Pen? _cachedAxisPen;
    private Pen? _cachedZeroPen;
    private Pen? _cachedCrosshairPen;

    public int StateBuildCount { get; private set; }

    internal bool HasCachedGridPen => _cachedGridPen != null;

    internal bool HasCachedPlotBorderPen => _cachedPlotBorderPen != null;

    public virtual void Invalidate() => Invalidate(ChartInvalidationFlags.All);

    public virtual void Invalidate(ChartInvalidationFlags flags)
    {
        if ((flags & ChartInvalidationFlags.TextCache) != 0)
        {
            _textLayout.Clear();
            _xAxisLabelCache = null;
        }

        if ((flags & ChartInvalidationFlags.LayoutAndScale) != 0)
        {
            _state = null;
            _xAxisLabelCache = null;
        }

        if ((flags & ChartInvalidationFlags.VisualOnly) != 0)
        {
            _cachedPlotBorderPen = null;
            _cachedGridPen = null;
            _cachedVerticalGridPen = null;
            _cachedAxisPen = null;
            _cachedZeroPen = null;
            _cachedCrosshairPen = null;
            _thresholdPens.Clear();
        }
    }

    internal ChartRenderState GetOrEnsureState(TChart chart, IReadOnlyList<IChartDataPoint> items) =>
        EnsureState(chart, items);

    public Rect GetPlotBounds(TChart chart, IReadOnlyList<IChartDataPoint> items) =>
        EnsureState(chart, items).Layout.Plot;

    public int GetCategoryCount(TChart chart, IReadOnlyList<IChartDataPoint> items) =>
        EnsureState(chart, items).CategoryCount;

    internal ChartAxisScale GetScale(TChart chart, IReadOnlyList<IChartDataPoint> items) =>
        EnsureState(chart, items).Scale;

    internal ChartPlotContext CreatePlotContext(TChart chart, IReadOnlyList<IChartDataPoint> items) =>
        BuildPlotContext(chart, EnsureState(chart, items));

    internal Point? GetCrosshairSnapPoint(
        TChart chart,
        IReadOnlyList<IChartDataPoint> items,
        IReadOnlyList<double> animatedValues,
        int hoveredItemIndex) =>
        ResolveCrosshairPoint(chart, EnsureState(chart, items), animatedValues, hoveredItemIndex);

    public IReadOnlyList<Rect> GetLegendItemBounds(TChart chart, IReadOnlyList<IChartDataPoint> items) =>
        EnsureState(chart, items).LegendItems.Select(item => item.Bounds).ToArray();

    public bool TryToggleLegendAt(TChart chart, IReadOnlyList<IChartDataPoint> items, Point point)
    {
        ChartRenderState state = EnsureState(chart, items);
        foreach (LegendHitItem legendItem in state.LegendItems)
        {
            if (legendItem.Bounds.Contains(point) && legendItem.Series != null)
            {
                legendItem.Series.SetCurrentValue(ChartSeries.IsVisibleProperty, !legendItem.Series.IsVisible);
                return true;
            }
        }

        return false;
    }

    public void Render(
        DrawingContext context,
        TChart chart,
        IReadOnlyList<IChartDataPoint> items,
        IReadOnlyList<double> animatedValues)
    {
        Size renderSize = chart.RenderSurfaceSize;
        if (renderSize.Width > 0 && renderSize.Height > 0)
        {
            IBrush surfaceFill = chart.Template == null && chart.Background != null
                ? chart.Background
                : Brushes.Transparent;
            context.FillRectangle(surfaceFill, new Rect(renderSize));
        }

        ChartRenderState state = EnsureState(chart, items);
        if (chart.LegendItemTemplate == null)
        {
            DrawLegend(context, chart, state);
        }

        if (state.Layout.Plot.Width <= 0 || state.Layout.Plot.Height <= 0)
        {
            return;
        }

        ChartPlotContext plotContext = BuildPlotContext(chart, state);

        DrawPlotSurface(context, chart, state);
        if (chart.PlotBackgroundRenderer != null)
        {
            using (context.PushClip(state.Layout.Plot))
            {
                chart.PlotBackgroundRenderer(context, plotContext);
            }
        }

        DrawChartBackground(context, chart, state);
        DrawThresholdBands(context, chart, state);
        DrawGridLines(context, chart, state);
        DrawYAxes(context, chart, state);

        if (state.Items.Count == 0)
        {
            DrawAxisLines(context, chart, state);
            if (chart.EmptyContentTemplate == null)
            {
                DrawEmptyState(context, chart, state);
            }

            return;
        }

        DrawSeries(context, chart, state, animatedValues);
        DrawThresholdLines(context, chart, state);
        DrawAxisLines(context, chart, state);
        DrawXAxis(context, chart, state);

        if (chart.PlotOverlayRenderer != null)
        {
            using (context.PushClip(state.Layout.Plot))
            {
                chart.PlotOverlayRenderer(context, plotContext);
            }
        }
    }

    public void RenderInteractionOverlay(
        DrawingContext context,
        TChart chart,
        IReadOnlyList<IChartDataPoint> items,
        IReadOnlyList<double> animatedValues)
    {
        if (!chart.HasHoverVisuals() || chart.Bounds.Width <= 0 || chart.Bounds.Height <= 0)
        {
            return;
        }

        ChartRenderState state = EnsureState(chart, items);
        if (state.Layout.Plot.Width <= 0 || state.Layout.Plot.Height <= 0)
        {
            return;
        }

        if (state.Items.Count > 0)
        {
            DrawInteractionOverlay(context, chart, state, animatedValues);
        }

        DrawBoxZoomOverlay(context, chart, state);
    }

    protected virtual void DrawInteractionOverlay(
        DrawingContext context,
        TChart chart,
        ChartRenderState state,
        IReadOnlyList<double> animatedValues)
    {
        DrawCrosshair(context, chart, state, animatedValues);
    }

    public virtual int HitTest(TChart chart, IReadOnlyList<IChartDataPoint> items, Point point)
    {
        ChartRenderState state = EnsureState(chart, items);
        return ChartLayoutCalculator.HitTest(state.Layout, point, state.CategoryCount, state.IsXAxisInverted);
    }

    public virtual int HitTestCategory(TChart chart, IReadOnlyList<IChartDataPoint> items, Point point)
    {
        ChartRenderState state = EnsureState(chart, items);
        return ChartLayoutCalculator.HitTest(state.Layout, point, state.CategoryCount, state.IsXAxisInverted);
    }

    protected abstract void DrawSeries(
        DrawingContext context,
        TChart chart,
        ChartRenderState state,
        IReadOnlyList<double> animatedValues);

    protected virtual void DrawChartBackground(
        DrawingContext context,
        TChart chart,
        ChartRenderState state)
    {
    }

    protected virtual Point? ResolveCrosshairPoint(
        TChart chart,
        ChartRenderState state,
        IReadOnlyList<double> animatedValues,
        int hoveredItemIndex)
    {
        if (hoveredItemIndex < 0 || hoveredItemIndex >= state.Items.Count)
        {
            return null;
        }

        IChartDataPoint item = state.Items[hoveredItemIndex];
        int categoryIndex = item is ChartDataPipeline.SeriesDataPoint seriesPoint
            ? seriesPoint.PointIndex
            : hoveredItemIndex;
        if (categoryIndex < state.Layout.ViewportStartIndex ||
            categoryIndex >= state.Layout.ViewportStartIndex + state.Layout.ViewportCount)
        {
            return null;
        }

        double val = hoveredItemIndex < animatedValues.Count && double.IsFinite(animatedValues[hoveredItemIndex])
            ? animatedValues[hoveredItemIndex]
            : item.Value;
        if (!double.IsFinite(val))
        {
            return null;
        }

        ResolvedYAxis axis = state.ResolveYAxis((item as ChartDataPipeline.SeriesDataPoint)?.YAxisKey);
        double x = GetItemCenterX(state.Layout, categoryIndex, state.IsXAxisInverted);
        double y = axis.MapY(axis.ClampValue(val), state.Layout.Plot);
        return new Point(x, y);
    }

    protected virtual double GetItemWidthRatio(TChart chart) => 1;

    protected virtual int ResolveCategoryCount(TChart chart, IReadOnlyList<IChartDataPoint> items) => items.Count;

    protected virtual IEnumerable<double> GetScaleValues(TChart chart, IReadOnlyList<IChartDataPoint> items) =>
        items.Select(item => item.Value);

    protected virtual ChartAxisScale ResolveAxisScale(TChart chart, IReadOnlyList<IChartDataPoint> items) =>
        ChartAxisCalculator.Calculate(
            GetScaleValues(chart, items),
            chart.AutoRange,
            chart.MinValue,
            chart.MaxValue,
            chart.GridLineCount,
            chart.AutoRangePaddingRatio,
            chart.AutoRangeIncludeZero);

    protected virtual ChartAxisScale ResolveCustomAxisScale(
        TChart chart,
        ChartAxis axis,
        bool isPrimary,
        IEnumerable<double> values,
        IReadOnlyList<IChartDataPoint> items)
    {
        _ = isPrimary;
        _ = items;
        if (axis.ScaleMode == ChartAxisScaleMode.Logarithmic)
        {
            return ChartAxisCalculator.CalculateLogarithmic(
                values,
                axis.AutoRange,
                axis.Minimum,
                axis.Maximum,
                axis.TickCount);
        }

        return ChartAxisCalculator.Calculate(
            values,
            axis.AutoRange,
            axis.Minimum,
            axis.Maximum,
            axis.TickCount,
            chart.AutoRangePaddingRatio,
            axis.IncludeZero);
    }

    protected virtual IReadOnlyList<string> GetDefaultXAxisLabels(IReadOnlyList<IChartDataPoint> items) =>
        items.Select(item => item.Label ?? string.Empty).ToList();

    protected static double GetItemCenterX(ChartLayout layout, int categoryIndex, bool isInverted = false) =>
        ChartLayoutCalculator.MapCategoryCenterX(layout, categoryIndex, isInverted);

    protected static double MapY(double value, ChartRenderState state) =>
        state.ResolveYAxis(null).MapY(value, state.Layout.Plot);

    protected FormattedText FormatText(TChart chart, string value, double fontSize, IBrush brush) =>
        _textLayout.Format(value, fontSize, brush, chart.FontFamily, chart.FontStyle, chart.FontWeight);

    protected ChartPlotContext BuildPlotContext(TChart chart, ChartRenderState state)
    {
        ResolvedYAxis primary = state.ResolveYAxis(null);
        IChartDataPoint? hoveredItem = chart.HoveredItemIndex >= 0 && chart.HoveredItemIndex < state.Items.Count
            ? state.Items[chart.HoveredItemIndex]
            : null;
        return new ChartPlotContext(
            state.Layout.Plot,
            primary.Scale,
            state.CategoryCount,
            state.Layout.ViewportStartIndex,
            state.Layout.ViewportCount,
            state.Layout.SlotWidth,
            primary.ScaleMode,
            primary.IsInverted,
            state.IsXAxisInverted,
            state.YAxes,
            hoveredItem,
            chart.SelectedItem,
            chart.GetActiveSeriesSnapshot());
    }

    protected ChartRenderState EnsureState(TChart chart, IReadOnlyList<IChartDataPoint> items)
    {
        if (_state != null)
        {
            return _state;
        }

        IReadOnlyList<ChartThreshold> thresholds = chart.Thresholds?.Where(item => item != null).ToList() ?? [];
        IReadOnlyList<ChartDataPipeline.ChartSeriesMeta> seriesMeta = chart.GetSeriesMetadata();
        int categoryCount = ResolveCategoryCount(chart, items);

        // 1. Resolve all Y axes & measure formatted labels BEFORE calculating layout margins.
        (ResolvedYAxis[] yAxes, ResolvedYAxis primaryAxis, double requiredLeftYWidth, double requiredRightYWidth) =
            ResolveYAxesAndMeasure(chart, items);

        // 2. Resolve X-axis labels & measure rotated/titled X-axis height.
        List<string> explicitXLabels = ChartDataPipeline.ResolveLabels(chart.XAxisLabelsSource, chart.XAxisLabels);
        IReadOnlyList<string> xLabels = ResolveXAxisLabels(chart, items, explicitXLabels);

        // 3. Measure legend area (either canvas-drawn or templated).
        double legendTopHeight;
        double legendBottomHeight;
        LegendHitItem[] legendItems;
        if (chart.ShowLegend && chart.LegendItemTemplate != null && seriesMeta.Count > 0)
        {
            (legendTopHeight, legendBottomHeight) = chart.MeasureTemplatedLegend(seriesMeta);
            legendItems = [];
        }
        else
        {
            (legendTopHeight, legendBottomHeight, legendItems) = BuildLegendLayout(chart, seriesMeta);
        }

        // 4. Finalize layout using auto-measured Left/Right Y-axis widths and X-axis height.
        ChartLayout layout = CalculateLayout(
            chart,
            categoryCount,
            thresholds,
            yAxes,
            requiredLeftYWidth,
            requiredRightYWidth,
            xLabels,
            legendTopHeight,
            legendBottomHeight);

        bool isMultiSeries = false;
        for (int index = 0; index < items.Count; index++)
        {
            if (items[index] is ChartDataPipeline.SeriesDataPoint)
            {
                isMultiSeries = true;
                break;
            }
        }

        _state = new ChartRenderState
        {
            Items = items,
            CategoryCount = categoryCount,
            Thresholds = thresholds,
            Layout = layout,
            Scale = primaryAxis.Scale,
            YAxisLabels = primaryAxis.Labels,
            XAxisLabels = xLabels,
            ExplicitXAxisLabels = explicitXLabels,
            YAxes = yAxes,
            PrimaryYAxis = primaryAxis,
            IsXAxisInverted = chart.XAxis?.IsInverted == true,
            IsMultiSeries = isMultiSeries,
            SeriesMeta = seriesMeta,
            LegendItems = legendItems,
            LegendTopHeight = legendTopHeight,
            LegendBottomHeight = legendBottomHeight,
        };
        StateBuildCount++;
        return _state;
    }

    private (ResolvedYAxis[] Axes, ResolvedYAxis Primary, double RequiredLeftWidth, double RequiredRightWidth)
        ResolveYAxesAndMeasure(TChart chart, IReadOnlyList<IChartDataPoint> items)
    {
        if (chart.YAxes.Count == 0)
        {
            ChartAxisScale scale = ResolveAxisScale(chart, items);
            List<string> yLabels = ChartDataPipeline.ResolveLabels(chart.YAxisLabelsSource, chart.YAxisLabels);
            if (yLabels.Count == 0)
            {
                Func<double, string> formatter = chart.YAxisLabelFormatter ?? ChartValueFormatter.Format;
                yLabels = scale.Ticks.Select(formatter).ToList();
            }

            double maxLabelWidth = 0;
            if (chart.ShowYAxis)
            {
                foreach (string label in yLabels)
                {
                    if (string.IsNullOrWhiteSpace(label))
                    {
                        continue;
                    }

                    maxLabelWidth = Math.Max(
                        maxLabelWidth,
                        FormatText(chart, label, chart.YAxisFontSize, chart.YAxisTextBrush).Width);
                }
            }

            double measuredWidth = chart.ShowYAxis && maxLabelWidth > 0
                ? Math.Ceiling(maxLabelWidth + AxisLabelGap)
                : 0;
            var legacyAxis = new ResolvedYAxis(
                Axis: null,
                Key: null,
                Position: ChartAxisPosition.Left,
                Scale: scale,
                ScaleMode: ChartAxisScaleMode.Linear,
                IsInverted: false,
                IsVisible: chart.ShowYAxis,
                Labels: yLabels,
                ReservedWidth: measuredWidth,
                LabelAreaWidth: measuredWidth,
                TitleThickness: 0);
            return ([legacyAxis], legacyAxis, measuredWidth, 0);
        }

        // Determine primary Y axis (first Left axis, or first axis in YAxes).
        int primaryIndex = 0;
        for (int i = 0; i < chart.YAxes.Count; i++)
        {
            ChartAxis? candidate = chart.YAxes[i];
            if (candidate != null && candidate.Position == ChartAxisPosition.Left)
            {
                primaryIndex = i;
                break;
            }
        }

        // Partition values by target Y axis index.
        var valuesByAxis = new List<double>[chart.YAxes.Count];
        for (int i = 0; i < valuesByAxis.Length; i++)
        {
            valuesByAxis[i] = [];
        }

        for (int i = 0; i < items.Count; i++)
        {
            IChartDataPoint item = items[i];
            string? key = (item as ChartDataPipeline.SeriesDataPoint)?.YAxisKey;
            int targetIdx = primaryIndex;
            if (!string.IsNullOrEmpty(key))
            {
                for (int a = 0; a < chart.YAxes.Count; a++)
                {
                    if (chart.YAxes[a] != null && string.Equals(chart.YAxes[a]!.Key, key, StringComparison.Ordinal))
                    {
                        targetIdx = a;
                        break;
                    }
                }
            }

            valuesByAxis[targetIdx].Add(item.Value);
        }

        var resolved = new List<ResolvedYAxis>(chart.YAxes.Count);
        double totalLeftWidth = 0;
        double totalRightWidth = 0;
        ResolvedYAxis? primaryResolved = null;

        for (int i = 0; i < chart.YAxes.Count; i++)
        {
            ChartAxis? axis = chart.YAxes[i];
            if (axis == null)
            {
                continue;
            }

            bool isPrimary = i == primaryIndex;
            ChartAxisScale scale = ResolveCustomAxisScale(chart, axis, isPrimary, valuesByAxis[i], items);
            List<string> labels = ResolveYAxisLabels(chart, axis, isPrimary, scale);

            bool visible = chart.ShowYAxis && axis.IsVisible;
            double labelAreaWidth = 0;
            double titleThickness = 0;
            double reservedWidth = 0;

            if (visible)
            {
                IBrush labelBrush = axis.LabelBrush ?? chart.YAxisTextBrush;
                double rotationRad = axis.LabelRotation * Math.PI / 180.0;
                double maxLabelWidth = 0;
                foreach (string label in labels)
                {
                    if (string.IsNullOrWhiteSpace(label))
                    {
                        continue;
                    }

                    FormattedText ft = FormatText(chart, label, chart.YAxisFontSize, labelBrush);
                    double effectiveW = ComputeRotatedWidth(ft.Width, ft.Height, rotationRad);
                    maxLabelWidth = Math.Max(maxLabelWidth, effectiveW);
                }

                double tickExtra = axis.ShowTicks ? TickLength : 0;
                labelAreaWidth = maxLabelWidth > 0 ? Math.Ceiling(maxLabelWidth + AxisLabelGap + tickExtra) : tickExtra;

                if (!string.IsNullOrWhiteSpace(axis.Title))
                {
                    FormattedText titleFt = FormatText(chart, axis.Title!, chart.YAxisFontSize, labelBrush);
                    // Vertical rotated title uses the text's line height as horizontal width,
                    // plus gap from tick labels and a small outer breathing margin.
                    titleThickness = Math.Ceiling(titleFt.Height + AxisTitleGap + 4);
                }

                reservedWidth = labelAreaWidth + titleThickness;
                if (axis.Position == ChartAxisPosition.Right)
                {
                    totalRightWidth += reservedWidth;
                }
                else
                {
                    totalLeftWidth += reservedWidth;
                }
            }

            var entry = new ResolvedYAxis(
                axis,
                axis.Key,
                axis.Position == ChartAxisPosition.Right ? ChartAxisPosition.Right : ChartAxisPosition.Left,
                scale,
                axis.ScaleMode,
                axis.IsInverted,
                visible,
                labels,
                reservedWidth,
                labelAreaWidth,
                titleThickness);
            resolved.Add(entry);
            if (isPrimary)
            {
                primaryResolved = entry;
            }
        }

        if (resolved.Count == 0)
        {
            ChartAxisScale fallbackScale = ResolveAxisScale(chart, items);
            var fallback = new ResolvedYAxis(
                null,
                null,
                ChartAxisPosition.Left,
                fallbackScale,
                ChartAxisScaleMode.Linear,
                false,
                chart.ShowYAxis,
                fallbackScale.Ticks.Select(chart.YAxisLabelFormatter ?? ChartValueFormatter.Format).ToList(),
                0,
                0,
                0);
            return ([fallback], fallback, 0, 0);
        }

        primaryResolved ??= resolved[0];
        return (resolved.ToArray(), primaryResolved, totalLeftWidth, totalRightWidth);
    }

    private static List<string> ResolveYAxisLabels(
        TChart chart,
        ChartAxis axis,
        bool isPrimary,
        ChartAxisScale scale)
    {
        if (axis.LabelFormatter != null)
        {
            return scale.Ticks.Select(axis.LabelFormatter).ToList();
        }

        if (axis.ScaleMode == ChartAxisScaleMode.DateTime)
        {
            string format = string.IsNullOrWhiteSpace(axis.DateTimeFormat) ? "MM-dd" : axis.DateTimeFormat!;
            return scale.Ticks.Select(v => FormatDateTimeNumeric(v, format)).ToList();
        }

        if (isPrimary)
        {
            List<string> explicitLabels = ChartDataPipeline.ResolveLabels(chart.YAxisLabelsSource, chart.YAxisLabels);
            if (explicitLabels.Count > 0)
            {
                return explicitLabels;
            }

            if (chart.YAxisLabelFormatter != null)
            {
                return scale.Ticks.Select(chart.YAxisLabelFormatter).ToList();
            }
        }

        return scale.Ticks.Select(ChartValueFormatter.Format).ToList();
    }

    private IReadOnlyList<string> ResolveXAxisLabels(
        TChart chart,
        IReadOnlyList<IChartDataPoint> items,
        List<string> explicitXLabels)
    {
        IReadOnlyList<string> baseLabels = explicitXLabels.Count > 0
            ? explicitXLabels
            : GetDefaultXAxisLabels(items);

        ChartAxis? xAxis = chart.XAxis;
        if (xAxis == null)
        {
            return baseLabels;
        }

        if (xAxis.LabelFormatter != null)
        {
            var formatted = new List<string>(baseLabels.Count);
            for (int i = 0; i < baseLabels.Count; i++)
            {
                double numeric = TryResolveCategoryNumericValue(items, i, baseLabels[i], out double parsed)
                    ? parsed
                    : i;
                formatted.Add(xAxis.LabelFormatter(numeric));
            }

            return formatted;
        }

        if (xAxis.ScaleMode == ChartAxisScaleMode.DateTime)
        {
            string format = string.IsNullOrWhiteSpace(xAxis.DateTimeFormat) ? "MM-dd" : xAxis.DateTimeFormat!;
            var formatted = new List<string>(baseLabels.Count);
            for (int i = 0; i < baseLabels.Count; i++)
            {
                formatted.Add(FormatXAxisDateTimeLabel(items, i, baseLabels[i], format));
            }

            return formatted;
        }

        return baseLabels;
    }

    private static bool TryResolveCategoryNumericValue(
        IReadOnlyList<IChartDataPoint> items,
        int categoryIndex,
        string fallbackLabel,
        out double value)
    {
        if (categoryIndex >= 0 && categoryIndex < items.Count)
        {
            object? key = items[categoryIndex].Key;
            if (key is DateTime dt)
            {
                value = dt.ToOADate();
                return true;
            }

            if (key is DateTimeOffset dto)
            {
                value = dto.UtcDateTime.ToOADate();
                return true;
            }

            if (key is double d && double.IsFinite(d))
            {
                value = d;
                return true;
            }

            if (key is long ticks)
            {
                value = ticks;
                return true;
            }

            if (key is int intKey)
            {
                value = intKey;
                return true;
            }
        }

        return double.TryParse(fallbackLabel, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }

    private static string FormatXAxisDateTimeLabel(
        IReadOnlyList<IChartDataPoint> items,
        int categoryIndex,
        string fallbackLabel,
        string format)
    {
        object? key = null;
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i] is ChartDataPipeline.SeriesDataPoint sp)
            {
                if (sp.PointIndex == categoryIndex)
                {
                    key = sp.Key;
                    break;
                }
            }
            else if (i == categoryIndex)
            {
                key = items[i].Key;
                break;
            }
        }

        if (key is DateTime dt)
        {
            return dt.ToString(format, CultureInfo.CurrentCulture);
        }

        if (key is DateTimeOffset dto)
        {
            return dto.ToString(format, CultureInfo.CurrentCulture);
        }

        if (key is double oa && double.IsFinite(oa))
        {
            return FormatDateTimeNumeric(oa, format);
        }

        if (key is long ticks && ticks >= DateTime.MinValue.Ticks && ticks <= DateTime.MaxValue.Ticks)
        {
            return new DateTime(ticks).ToString(format, CultureInfo.CurrentCulture);
        }

        if (DateTime.TryParse(fallbackLabel, CultureInfo.CurrentCulture, DateTimeStyles.None, out DateTime parsedDt))
        {
            return parsedDt.ToString(format, CultureInfo.CurrentCulture);
        }

        if (double.TryParse(fallbackLabel, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsedNum))
        {
            return FormatDateTimeNumeric(parsedNum, format);
        }

        return fallbackLabel;
    }

    internal static string FormatDateTimeNumeric(double value, string format)
    {
        if (!double.IsFinite(value))
        {
            return "-";
        }

        if (value >= 1e14 && value <= DateTime.MaxValue.Ticks)
        {
            return new DateTime((long)Math.Round(value)).ToString(format, CultureInfo.CurrentCulture);
        }

        if (value >= -657434.0 && value <= 2958465.999)
        {
            try
            {
                return DateTime.FromOADate(value).ToString(format, CultureInfo.CurrentCulture);
            }
            catch (ArgumentException)
            {
            }
        }

        return ChartValueFormatter.Format(value);
    }

    private (double TopHeight, double BottomHeight, LegendHitItem[] Items) BuildLegendLayout(
        TChart chart,
        IReadOnlyList<ChartDataPipeline.ChartSeriesMeta> seriesMeta)
    {
        Size renderSize = chart.RenderSurfaceSize;
        if (!chart.ShowLegend || seriesMeta.Count == 0 || renderSize.Width <= 0)
        {
            return (0, 0, []);
        }

        const double swatchSize = 10;
        const double swatchGap = 6;
        const double itemGap = 16;
        const double rowGap = 4;

        double maxWidth = Math.Max(40, renderSize.Width - 16);
        var entries = new List<(ChartDataPipeline.ChartSeriesMeta Meta, FormattedText Text, double Width, double Height)>(seriesMeta.Count);
        double rowHeight = 16;

        foreach (ChartDataPipeline.ChartSeriesMeta meta in seriesMeta)
        {
            FormattedText text = FormatText(chart, meta.Title, chart.LegendFontSize, chart.LegendTextBrush);
            double itemWidth = swatchSize + swatchGap + text.Width;
            rowHeight = Math.Max(rowHeight, text.Height + 4);
            entries.Add((meta, text, itemWidth, Math.Max(swatchSize, text.Height)));
        }

        var rows = new List<List<(ChartDataPipeline.ChartSeriesMeta Meta, FormattedText Text, double Width, double Height)>>();
        var currentRow = new List<(ChartDataPipeline.ChartSeriesMeta Meta, FormattedText Text, double Width, double Height)>();
        double currentWidth = 0;

        foreach (var entry in entries)
        {
            double added = currentRow.Count == 0 ? entry.Width : itemGap + entry.Width;
            if (currentRow.Count > 0 && currentWidth + added > maxWidth)
            {
                rows.Add(currentRow);
                currentRow = [entry];
                currentWidth = entry.Width;
            }
            else
            {
                currentRow.Add(entry);
                currentWidth += added;
            }
        }

        if (currentRow.Count > 0)
        {
            rows.Add(currentRow);
        }

        double totalHeight = (rows.Count * rowHeight) + (Math.Max(0, rows.Count - 1) * rowGap);
        double startY = chart.LegendPlacement == ChartLegendPlacement.Bottom
            ? Math.Max(0, renderSize.Height - totalHeight - 2)
            : 2;

        var hitItems = new List<LegendHitItem>(entries.Count);
        double y = startY;
        foreach (var row in rows)
        {
            double rowWidth = row.Sum(r => r.Width) + (Math.Max(0, row.Count - 1) * itemGap);
            double x = Math.Max(8, (renderSize.Width - rowWidth) / 2);

            foreach (var item in row)
            {
                double swatchY = y + ((rowHeight - swatchSize) / 2);
                double textY = y + ((rowHeight - item.Text.Height) / 2);
                var swatchRect = new Rect(x, swatchY, swatchSize, swatchSize);
                var textPos = new Point(x + swatchSize + swatchGap, textY);
                var bounds = new Rect(x - 2, y, item.Width + 4, rowHeight);

                hitItems.Add(new LegendHitItem(
                    item.Meta.SeriesIndex,
                    item.Meta.Title,
                    item.Meta.Brush,
                    item.Meta.IsVisible,
                    item.Meta.Series,
                    bounds,
                    item.Text,
                    textPos,
                    swatchRect));

                x += item.Width + itemGap;
            }

            y += rowHeight + rowGap;
        }

        double reserved = totalHeight + 6;
        return chart.LegendPlacement == ChartLegendPlacement.Bottom
            ? (0, reserved, hitItems.ToArray())
            : (reserved, 0, hitItems.ToArray());
    }

    private ChartLayout CalculateLayout(
        TChart chart,
        int itemCount,
        IReadOnlyList<ChartThreshold> thresholds,
        ResolvedYAxis[] yAxes,
        double requiredLeftYWidth,
        double requiredRightYWidth,
        IReadOnlyList<string> xLabels,
        double legendTopHeight,
        double legendBottomHeight)
    {
        bool anyLeftVisible = false;
        for (int i = 0; i < yAxes.Length; i++)
        {
            if (yAxes[i].IsVisible && yAxes[i].Position == ChartAxisPosition.Left)
            {
                anyLeftVisible = true;
                break;
            }
        }

        bool showLeftAxis = chart.ShowYAxis && anyLeftVisible;
        double requiredThresholdWidth = 0;
        if (showLeftAxis && chart.ShowThresholds && chart.ShowThresholdLabels)
        {
            requiredThresholdWidth = thresholds
                .Where(item => item != null && !string.IsNullOrWhiteSpace(item.Label))
                .Select(item => FormatText(
                    chart,
                    item.Label!,
                    chart.ThresholdLabelFontSize,
                    item.LabelBrush ?? item.Brush).Width + 8)
                .DefaultIfEmpty(0)
                .Max();
        }

        double requiredYAxisWidth = Math.Max(requiredLeftYWidth, requiredThresholdWidth);

        bool hasAnyVisibleYAxis = false;
        for (int i = 0; i < yAxes.Length; i++)
        {
            if (yAxes[i].IsVisible)
            {
                hasAnyVisibleYAxis = true;
                break;
            }
        }

        double verticalInset = 4;
        if (chart.ShowYAxis && hasAnyVisibleYAxis && (Math.Max(chart.YAxisWidth, requiredYAxisWidth) > 0 || requiredRightYWidth > 0))
        {
            double labelHeight = FormatText(chart, "0", chart.YAxisFontSize, chart.YAxisTextBrush).Height;
            if (chart.ShowThresholds && chart.ShowThresholdLabels)
            {
                double thresholdLabelHeight = thresholds
                    .Where(item => item != null && !string.IsNullOrWhiteSpace(item.Label))
                    .Select(item => FormatText(
                        chart,
                        item.Label!,
                        chart.ThresholdLabelFontSize,
                        item.LabelBrush ?? item.Brush).Height)
                    .DefaultIfEmpty(0)
                    .Max();
                labelHeight = Math.Max(labelHeight, thresholdLabelHeight);
            }

            verticalInset = Math.Max(verticalInset, labelHeight / 2);
        }

        ChartAxis? xAxis = chart.XAxis;
        bool showXAxis = chart.ShowXAxis && (xAxis?.IsVisible ?? true);
        double effectiveXAxisHeight = chart.XAxisHeight;
        if (showXAxis && xAxis != null)
        {
            double measuredXHeight = 0;
            IBrush xBrush = xAxis.LabelBrush ?? chart.XAxisTextBrush;
            double rotRad = xAxis.LabelRotation * Math.PI / 180.0;
            if (Math.Abs(xAxis.LabelRotation) > 1e-3 && xLabels.Count > 0)
            {
                int sampleStep = Math.Max(1, xLabels.Count / 24);
                for (int i = 0; i < xLabels.Count; i += sampleStep)
                {
                    if (string.IsNullOrWhiteSpace(xLabels[i]))
                    {
                        continue;
                    }

                    FormattedText ft = FormatText(chart, xLabels[i], chart.XAxisFontSize, xBrush);
                    measuredXHeight = Math.Max(measuredXHeight, ComputeRotatedHeight(ft.Width, ft.Height, rotRad));
                }
            }
            else
            {
                measuredXHeight = FormatText(chart, "0", chart.XAxisFontSize, xBrush).Height;
            }

            double tickExtra = xAxis.ShowTicks ? TickLength : 0;
            double titleExtra = !string.IsNullOrWhiteSpace(xAxis.Title)
                ? FormatText(chart, xAxis.Title!, chart.XAxisFontSize, xBrush).Height + AxisTitleGap
                : 0;
            effectiveXAxisHeight = Math.Max(chart.XAxisHeight, Math.Ceiling(measuredXHeight + tickExtra + titleExtra + 6));
        }

        bool xAxisOnTop = showXAxis && xAxis?.Position == ChartAxisPosition.Top;
        double topAxisHeight = xAxisOnTop ? effectiveXAxisHeight : 0;
        bool bottomXAxis = showXAxis && !xAxisOnTop;

        var layoutOptions = new ChartLayoutOptions(
            chart.RenderSurfaceSize,
            itemCount,
            bottomXAxis,
            effectiveXAxisHeight,
            showLeftAxis,
            showLeftAxis ? chart.YAxisWidth : 0,
            GetItemWidthRatio(chart),
            verticalInset,
            requiredYAxisWidth);

        return ChartLayoutCalculator.Calculate(
            layoutOptions,
            chart.PlotPadding,
            legendTopHeight,
            legendBottomHeight,
            chart.ZoomStartRatio,
            chart.ZoomEndRatio,
            chart.MinVisiblePoints,
            requiredRightYWidth,
            topAxisHeight);
    }

    private static void DrawLegend(DrawingContext context, TChart chart, ChartRenderState state)
    {
        if (!chart.ShowLegend || state.LegendItems.Count == 0)
        {
            return;
        }

        foreach (LegendHitItem item in state.LegendItems)
        {
            using IDisposable? opacity = item.IsVisible ? null : context.PushOpacity(0.38);
            context.DrawRectangle(item.Brush, null, new RoundedRect(item.SwatchRect, 2.5));
            context.DrawText(item.Text, item.TextPosition);
        }
    }

    private void DrawPlotSurface(DrawingContext context, TChart chart, ChartRenderState state)
    {
        bool hasBackground = chart.PlotBackground != null;
        Pen? borderPen = GetOrCreatePlotBorderPen(chart);
        if (!hasBackground && borderPen == null)
        {
            return;
        }

        if (chart.PlotCornerRadius != default)
        {
            context.DrawRectangle(
                chart.PlotBackground,
                borderPen,
                new RoundedRect(state.Layout.Plot, chart.PlotCornerRadius));
        }
        else
        {
            context.DrawRectangle(chart.PlotBackground, borderPen, state.Layout.Plot);
        }
    }

    private static void DrawThresholdBands(DrawingContext context, TChart chart, ChartRenderState state)
    {
        if (!chart.ShowThresholds || state.Thresholds.Count == 0)
        {
            return;
        }

        using (context.PushClip(state.Layout.Plot))
        {
            foreach (ChartThreshold? threshold in state.Thresholds)
            {
                if (threshold == null || !double.IsFinite(threshold.Value))
                {
                    continue;
                }

                IBrush? bandBrush = threshold.BandBrush ?? (threshold.IsBand ? threshold.Brush : null);
                if (bandBrush == null)
                {
                    continue;
                }

                ResolvedYAxis axis = state.ResolveYAxis(threshold.YAxisKey);
                ThresholdDirection direction = threshold.Direction ?? chart.ThresholdDirection;
                double endValue = double.IsFinite(threshold.BandEndValue)
                    ? threshold.BandEndValue
                    : direction == ThresholdDirection.HigherIsMoreSevere
                        ? axis.Scale.Maximum
                        : axis.Scale.Minimum;

                double minVal = Math.Min(threshold.Value, endValue);
                double maxVal = Math.Max(threshold.Value, endValue);
                double clampedMin = axis.ClampValue(minVal);
                double clampedMax = axis.ClampValue(maxVal);
                if (clampedMax <= clampedMin)
                {
                    continue;
                }

                double y1 = axis.MapY(clampedMax, state.Layout.Plot);
                double y2 = axis.MapY(clampedMin, state.Layout.Plot);
                double top = Math.Min(y1, y2);
                double bottom = Math.Max(y1, y2);
                context.DrawRectangle(
                    bandBrush,
                    null,
                    new Rect(state.Layout.Plot.Left, top, state.Layout.Plot.Width, Math.Max(0, bottom - top)));
            }
        }
    }

    private void DrawGridLines(DrawingContext context, TChart chart, ChartRenderState state)
    {
        ResolvedYAxis primaryAxis = state.ResolveYAxis(null);

        if (chart.ShowGridLines && state.GridLineCount >= 2)
        {
            Pen gridPen = primaryAxis.Axis?.GridLineBrush != null
                ? BuildPen(primaryAxis.Axis.GridLineBrush, chart.GridLineThickness, chart.GridLineDashArray)
                : GetOrCreateGridPen(chart);

            if (primaryAxis.Axis != null && primaryAxis.Scale.Ticks.Count >= 2)
            {
                foreach (double tick in primaryAxis.Scale.Ticks)
                {
                    double y = primaryAxis.MapY(tick, state.Layout.Plot);
                    context.DrawLine(
                        gridPen,
                        new Point(state.Layout.Plot.Left, y),
                        new Point(state.Layout.Plot.Right, y));
                }
            }
            else
            {
                for (int index = 0; index < state.GridLineCount; index++)
                {
                    double y = state.Layout.Plot.Top +
                               (index * state.Layout.Plot.Height / (state.GridLineCount - 1));
                    context.DrawLine(
                        gridPen,
                        new Point(state.Layout.Plot.Left, y),
                        new Point(state.Layout.Plot.Right, y));
                }
            }

            if (primaryAxis.Axis?.ShowMinorGridLines == true)
            {
                DrawMinorGridLines(context, chart, state, primaryAxis, gridPen);
            }
        }

        if (chart.ShowVerticalGridLines && state.Layout.ViewportCount > 0)
        {
            Pen vPen = chart.XAxis?.GridLineBrush != null
                ? BuildPen(chart.XAxis.GridLineBrush, chart.GridLineThickness, chart.GridLineDashArray)
                : GetOrCreateVerticalGridPen(chart);
            int visible = state.Layout.ViewportCount;
            int step = Math.Max(1, visible / 24);
            for (int offset = 0; offset < visible; offset += step)
            {
                double x = GetItemCenterX(state.Layout, state.Layout.ViewportStartIndex + offset, state.IsXAxisInverted);
                context.DrawLine(
                    vPen,
                    new Point(x, state.Layout.Plot.Top),
                    new Point(x, state.Layout.Plot.Bottom));
            }
        }

        if (chart.ShowZeroBaseline &&
            primaryAxis.ScaleMode != ChartAxisScaleMode.Logarithmic &&
            primaryAxis.Scale.Minimum <= 0 &&
            primaryAxis.Scale.Maximum >= 0)
        {
            double zeroY = primaryAxis.MapY(0, state.Layout.Plot);
            Pen zeroPen = GetOrCreateZeroPen(chart);
            context.DrawLine(
                zeroPen,
                new Point(state.Layout.Plot.Left, zeroY),
                new Point(state.Layout.Plot.Right, zeroY));
        }
    }

    private static void DrawMinorGridLines(
        DrawingContext context,
        TChart chart,
        ChartRenderState state,
        ResolvedYAxis axis,
        Pen majorPen)
    {
        _ = chart;
        IReadOnlyList<double> ticks = axis.Scale.Ticks;
        if (ticks.Count < 2)
        {
            return;
        }

        using (context.PushOpacity(0.42))
        {
            if (axis.ScaleMode == ChartAxisScaleMode.Logarithmic)
            {
                double minExp = Math.Floor(Math.Log10(Math.Max(1e-12, axis.Scale.Minimum)));
                double maxExp = Math.Ceiling(Math.Log10(Math.Max(1e-12, axis.Scale.Maximum)));
                for (int exp = (int)minExp; exp <= (int)maxExp; exp++)
                {
                    double decadeBase = Math.Pow(10.0, exp);
                    for (int m = 2; m <= 9; m++)
                    {
                        double val = m * decadeBase;
                        if (val <= axis.Scale.Minimum || val >= axis.Scale.Maximum)
                        {
                            continue;
                        }

                        double y = axis.MapY(val, state.Layout.Plot);
                        context.DrawLine(
                            majorPen,
                            new Point(state.Layout.Plot.Left, y),
                            new Point(state.Layout.Plot.Right, y));
                    }
                }
            }
            else
            {
                for (int i = 0; i < ticks.Count - 1; i++)
                {
                    double mid = (ticks[i] + ticks[i + 1]) * 0.5;
                    double y = axis.MapY(mid, state.Layout.Plot);
                    context.DrawLine(
                        majorPen,
                        new Point(state.Layout.Plot.Left, y),
                        new Point(state.Layout.Plot.Right, y));
                }
            }
        }
    }

    private void DrawAxisLines(DrawingContext context, TChart chart, ChartRenderState state)
    {
        bool hasCustomYAxes = chart.YAxes.Count > 0;
        Pen defaultAxisPen = GetOrCreateAxisPen(chart);

        if (chart.ShowAxisLines && !hasCustomYAxes)
        {
            if (chart.ShowYAxis)
            {
                context.DrawLine(
                    defaultAxisPen,
                    new Point(state.Layout.Plot.Left, state.Layout.Plot.Top),
                    new Point(state.Layout.Plot.Left, state.Layout.Plot.Bottom));
            }
        }

        if (chart.ShowXAxis && (chart.XAxis?.IsVisible ?? true))
        {
            bool drawXLine = chart.ShowAxisLines || (chart.XAxis != null && (chart.XAxis.ShowTicks || chart.XAxis.AxisLineBrush != null));
            if (drawXLine)
            {
                Pen xPen = chart.XAxis?.AxisLineBrush != null
                    ? BuildPen(chart.XAxis.AxisLineBrush, chart.AxisLineThickness, null)
                    : defaultAxisPen;
                double lineY = chart.XAxis?.Position == ChartAxisPosition.Top
                    ? state.Layout.Plot.Top
                    : state.Layout.Plot.Bottom;
                context.DrawLine(
                    xPen,
                    new Point(state.Layout.Plot.Left, lineY),
                    new Point(state.Layout.Plot.Right, lineY));
            }
        }
    }

    private void DrawThresholdLines(DrawingContext context, TChart chart, ChartRenderState state)
    {
        if (!chart.ShowThresholds)
        {
            return;
        }

        for (int index = 0; index < state.Thresholds.Count; index++)
        {
            ChartThreshold? threshold = state.Thresholds[index];
            if (threshold == null || !double.IsFinite(threshold.Value))
            {
                continue;
            }

            ResolvedYAxis axis = state.ResolveYAxis(threshold.YAxisKey);
            if (threshold.Value < axis.Scale.Minimum || threshold.Value > axis.Scale.Maximum)
            {
                continue;
            }

            if (!_thresholdPens.TryGetValue(index, out Pen? pen))
            {
                double thickness = double.IsFinite(threshold.StrokeThickness) && threshold.StrokeThickness > 0
                    ? threshold.StrokeThickness
                    : 1.2;
                DashStyle? dashStyle = threshold.DashArray is { Count: > 0 }
                    ? new DashStyle(threshold.DashArray, 0)
                    : null;
                pen = new Pen(threshold.Brush, thickness, dashStyle);
                _thresholdPens[index] = pen;
            }

            double y = axis.MapY(threshold.Value, state.Layout.Plot);
            context.DrawLine(
                pen,
                new Point(state.Layout.Plot.Left, y),
                new Point(state.Layout.Plot.Right, y));
            DrawThresholdLabel(context, chart, state, threshold, y);
        }
    }

    private void DrawThresholdLabel(
        DrawingContext context,
        TChart chart,
        ChartRenderState state,
        ChartThreshold threshold,
        double targetY)
    {
        if (!chart.ShowYAxis || !chart.ShowThresholdLabels || state.Layout.Plot.Left <= 0 ||
            string.IsNullOrWhiteSpace(threshold.Label))
        {
            return;
        }

        IBrush brush = threshold.LabelBrush ?? threshold.Brush;
        FormattedText text = FormatText(chart, threshold.Label, chart.ThresholdLabelFontSize, brush);
        double y = Math.Clamp(
            targetY - (text.Height / 2),
            0,
            Math.Max(0, chart.RenderSurfaceSize.Height - text.Height));
        double x = Math.Max(0, state.Layout.Plot.Left - text.Width - 4);
        context.DrawText(text, new Point(x, y));
    }

    private void DrawYAxes(DrawingContext context, TChart chart, ChartRenderState state)
    {
        if (!chart.ShowYAxis)
        {
            return;
        }

        double leftCursor = state.Layout.Plot.Left;
        double rightCursor = state.Layout.Plot.Right;
        Pen defaultAxisPen = GetOrCreateAxisPen(chart);

        for (int axisIdx = 0; axisIdx < state.YAxes.Count; axisIdx++)
        {
            ResolvedYAxis yAxis = state.YAxes[axisIdx];
            if (!yAxis.IsVisible)
            {
                continue;
            }

            bool isRight = yAxis.Position == ChartAxisPosition.Right;
            if (!isRight && leftCursor <= 0)
            {
                continue;
            }

            if (isRight && rightCursor >= chart.RenderSurfaceSize.Width)
            {
                continue;
            }

            double axisX = isRight ? rightCursor : leftCursor;
            bool isCustomAxis = yAxis.Axis != null;
            bool showTicks = isCustomAxis && yAxis.Axis!.ShowTicks;
            double tickLen = showTicks ? TickLength : 0;

            Pen? axisPen = null;
            if (isCustomAxis && (chart.ShowAxisLines || showTicks || yAxis.Axis!.AxisLineBrush != null || isRight))
            {
                axisPen = yAxis.Axis!.AxisLineBrush != null
                    ? BuildPen(yAxis.Axis.AxisLineBrush, chart.AxisLineThickness, null)
                    : defaultAxisPen;
                context.DrawLine(
                    axisPen,
                    new Point(axisX, state.Layout.Plot.Top),
                    new Point(axisX, state.Layout.Plot.Bottom));
            }

            IBrush labelBrush = yAxis.Axis?.LabelBrush ?? chart.YAxisTextBrush;
            double rotationDeg = yAxis.Axis?.LabelRotation ?? 0.0;
            bool hasRotation = Math.Abs(rotationDeg) > 1e-3;
            double rotationRad = rotationDeg * Math.PI / 180.0;

            bool useTickMapping = yAxis.Labels.Count == yAxis.Scale.Ticks.Count && yAxis.Scale.Ticks.Count > 0;

            for (int index = 0; index < yAxis.Labels.Count; index++)
            {
                double targetY = useTickMapping
                    ? yAxis.MapY(yAxis.Scale.Ticks[index], state.Layout.Plot)
                    : yAxis.Labels.Count == 1
                        ? state.Layout.Plot.Center.Y
                        : state.Layout.Plot.Top +
                          (index * state.Layout.Plot.Height / (yAxis.Labels.Count - 1));

                if (showTicks && axisPen != null)
                {
                    double tickEndX = isRight ? axisX + tickLen : axisX - tickLen;
                    context.DrawLine(axisPen, new Point(axisX, targetY), new Point(tickEndX, targetY));
                }

                string label = yAxis.Labels[index];
                if (string.IsNullOrWhiteSpace(label))
                {
                    continue;
                }

                FormattedText text = FormatText(chart, label, chart.YAxisFontSize, labelBrush);
                if (!isRight && ReferenceEquals(yAxis, state.PrimaryYAxis) &&
                    OverlapsThresholdLabel(chart, state, targetY, text.Height))
                {
                    continue;
                }

                double glyphCenterFromOrigin = text.Height + text.OverhangAfter - (text.Extent / 2);
                double labelX = isRight
                    ? axisX + tickLen + 4
                    : Math.Max(0, axisX - tickLen - text.Width - 4);
                double labelY = Math.Clamp(
                    targetY - glyphCenterFromOrigin,
                    0,
                    Math.Max(0, chart.RenderSurfaceSize.Height - text.Height));

                if (hasRotation)
                {
                    double anchorX = isRight ? axisX + tickLen + 4 : axisX - tickLen - 4;
                    double pivotX = isRight ? 0 : text.Width;
                    double pivotY = glyphCenterFromOrigin;
                    Matrix transform = Matrix.CreateTranslation(-pivotX, -pivotY) *
                                       Matrix.CreateRotation(rotationRad) *
                                       Matrix.CreateTranslation(anchorX, targetY);
                    using (context.PushTransform(transform))
                    {
                        context.DrawText(text, default);
                    }
                }
                else
                {
                    context.DrawText(text, new Point(labelX, labelY));
                }
            }

            if (!string.IsNullOrWhiteSpace(yAxis.Axis?.Title))
            {
                FormattedText titleText = FormatText(chart, yAxis.Axis!.Title!, chart.YAxisFontSize, labelBrush);
                double centerY = state.Layout.Plot.Center.Y;
                double titleCenterX = isRight
                    ? axisX + yAxis.LabelAreaWidth + AxisTitleGap + (titleText.Height / 2)
                    : Math.Max(titleText.Height / 2, axisX - yAxis.LabelAreaWidth - AxisTitleGap - (titleText.Height / 2));
                double angle = isRight ? Math.PI / 2.0 : -Math.PI / 2.0;
                Matrix titleTransform = Matrix.CreateTranslation(-titleText.Width / 2, -titleText.Height / 2) *
                                        Matrix.CreateRotation(angle) *
                                        Matrix.CreateTranslation(titleCenterX, centerY);
                using (context.PushTransform(titleTransform))
                {
                    context.DrawText(titleText, default);
                }
            }

            if (isRight)
            {
                rightCursor += yAxis.ReservedWidth;
            }
            else
            {
                leftCursor = Math.Max(0, leftCursor - Math.Max(yAxis.ReservedWidth, chart.YAxisWidth));
            }
        }
    }

    private bool OverlapsThresholdLabel(
        TChart chart,
        ChartRenderState state,
        double targetY,
        double textHeight)
    {
        if (!chart.ShowThresholds || !chart.ShowThresholdLabels)
        {
            return false;
        }

        foreach (ChartThreshold? threshold in state.Thresholds)
        {
            if (threshold == null ||
                string.IsNullOrWhiteSpace(threshold.Label) ||
                !double.IsFinite(threshold.Value))
            {
                continue;
            }

            ResolvedYAxis axis = state.ResolveYAxis(threshold.YAxisKey);
            if (threshold.Value < axis.Scale.Minimum || threshold.Value > axis.Scale.Maximum)
            {
                continue;
            }

            FormattedText thresholdText = FormatText(
                chart,
                threshold.Label,
                chart.ThresholdLabelFontSize,
                threshold.LabelBrush ?? threshold.Brush);
            double thresholdY = axis.MapY(threshold.Value, state.Layout.Plot);
            if (Math.Abs(thresholdY - targetY) < ((thresholdText.Height + textHeight) / 2) + 2)
            {
                return true;
            }
        }

        return false;
    }

    private void DrawXAxis(DrawingContext context, TChart chart, ChartRenderState state)
    {
        ChartAxis? xAxis = chart.XAxis;
        bool showXAxis = chart.ShowXAxis && (xAxis?.IsVisible ?? true);
        if (!showXAxis || chart.XAxisHeight <= 0 || state.Items.Count == 0 ||
            state.XAxisLabels.Count == 0 || state.Layout.ViewportCount == 0)
        {
            return;
        }

        XAxisLabelCache cache = GetXAxisLabelCache(chart, state);
        bool onTop = xAxis?.Position == ChartAxisPosition.Top;
        bool showTicks = xAxis?.ShowTicks == true;
        double tickLen = showTicks ? TickLength : 0;
        Pen? tickPen = showTicks
            ? xAxis!.AxisLineBrush != null
                ? BuildPen(xAxis.AxisLineBrush, chart.AxisLineThickness, null)
                : GetOrCreateAxisPen(chart)
            : null;
        double rotationDeg = xAxis?.LabelRotation ?? 0.0;
        bool hasRotation = Math.Abs(rotationDeg) > 1e-3;
        double rotationRad = rotationDeg * Math.PI / 180.0;

        double maxLabelBottom = state.Layout.XAxisTop;
        double minLabelTop = state.Layout.Plot.Top;

        foreach (int index in cache.VisibleIndices)
        {
            XAxisLabelPlacement placement = cache.Placements[index];
            if (showTicks && tickPen != null)
            {
                double lineY = onTop ? state.Layout.Plot.Top : state.Layout.Plot.Bottom;
                double endY = onTop ? lineY - tickLen : lineY + tickLen;
                context.DrawLine(tickPen, new Point(placement.CenterX, lineY), new Point(placement.CenterX, endY));
            }

            double labelY = onTop
                ? Math.Max(0, state.Layout.Plot.Top - tickLen - placement.Text.Height - 4)
                : state.Layout.XAxisTop + tickLen;

            if (hasRotation)
            {
                double anchorY = onTop
                    ? state.Layout.Plot.Top - tickLen - 4
                    : state.Layout.XAxisTop + tickLen;
                double pivotX = placement.Text.Width / 2;
                double pivotY = onTop ? placement.Text.Height : 0;
                Matrix transform = Matrix.CreateTranslation(-pivotX, -pivotY) *
                                   Matrix.CreateRotation(rotationRad) *
                                   Matrix.CreateTranslation(placement.CenterX, anchorY);
                using (context.PushTransform(transform))
                {
                    context.DrawText(placement.Text, default);
                }

                double rotatedHeight = ComputeRotatedHeight(placement.Text.Width, placement.Text.Height, rotationRad);
                maxLabelBottom = Math.Max(maxLabelBottom, anchorY + rotatedHeight);
                minLabelTop = Math.Min(minLabelTop, anchorY - rotatedHeight);
            }
            else
            {
                context.DrawText(placement.Text, new Point(placement.Left, labelY));
                maxLabelBottom = Math.Max(maxLabelBottom, labelY + placement.Text.Height);
                minLabelTop = Math.Min(minLabelTop, labelY);
            }
        }

        if (!string.IsNullOrWhiteSpace(xAxis?.Title))
        {
            IBrush titleBrush = xAxis!.LabelBrush ?? chart.XAxisTextBrush;
            FormattedText titleText = FormatText(chart, xAxis.Title!, chart.XAxisFontSize, titleBrush);
            double titleX = Math.Clamp(
                state.Layout.Plot.Center.X - (titleText.Width / 2),
                0,
                Math.Max(0, chart.RenderSurfaceSize.Width - titleText.Width));
            double titleY = onTop
                ? Math.Max(0, minLabelTop - titleText.Height - 2)
                : Math.Min(Math.Max(0, chart.RenderSurfaceSize.Height - titleText.Height), maxLabelBottom + 2);
            context.DrawText(titleText, new Point(titleX, titleY));
        }
    }

    private XAxisLabelCache GetXAxisLabelCache(TChart chart, ChartRenderState state)
    {
        if (_xAxisLabelCache?.State == state)
        {
            return _xAxisLabelCache;
        }

        int labelCount = state.XAxisLabels.Count;
        int categoryCount = state.CategoryCount;
        int viewStart = state.Layout.ViewportStartIndex;
        int viewEnd = viewStart + state.Layout.ViewportCount - 1;

        int startIdx;
        int endIdx;
        if (labelCount == 0 || state.Layout.ViewportCount <= 0)
        {
            startIdx = 0;
            endIdx = -1;
        }
        else if (labelCount == categoryCount)
        {
            startIdx = Math.Clamp(viewStart, 0, labelCount - 1);
            endIdx = Math.Clamp(viewEnd, -1, labelCount - 1);
        }
        else if (labelCount == 1)
        {
            startIdx = 0;
            endIdx = 0;
        }
        else if (categoryCount <= 1)
        {
            startIdx = 0;
            endIdx = labelCount - 1;
        }
        else
        {
            double invScale = (labelCount - 1.0) / (categoryCount - 1.0);
            startIdx = Math.Clamp((int)Math.Floor((viewStart - 0.5) * invScale), 0, labelCount - 1);
            endIdx = Math.Clamp((int)Math.Ceiling((viewEnd + 0.5) * invScale), -1, labelCount - 1);
        }

        int estimatedCapacity = endIdx >= startIdx ? Math.Min(endIdx - startIdx + 1, Math.Max(1, state.Layout.ViewportCount)) : 0;
        var placements = new List<XAxisLabelPlacement>(estimatedCapacity);
        double plotLeft = state.Layout.Plot.Left;
        double plotRight = state.Layout.Plot.Right;
        double slotWidth = state.Layout.SlotWidth;
        double halfSlot = slotWidth / 2;
        IBrush labelBrush = chart.XAxis?.LabelBrush ?? chart.XAxisTextBrush;

        for (int index = startIdx; index <= endIdx; index++)
        {
            double itemIndex = labelCount == categoryCount
                ? index
                : labelCount == 1
                    ? (categoryCount - 1) / 2.0
                    : index * (categoryCount - 1.0) / (labelCount - 1);

            if (itemIndex < viewStart - 0.5 || itemIndex > viewEnd + 0.5)
            {
                continue;
            }

            string label = state.XAxisLabels[index];
            if (string.IsNullOrWhiteSpace(label))
            {
                continue;
            }

            FormattedText text = FormatText(chart, label, chart.XAxisFontSize, labelBrush);
            double offset = ((itemIndex - viewStart) * slotWidth) + halfSlot;
            double center = state.IsXAxisInverted ? plotRight - offset : plotLeft + offset;
            double left = Math.Clamp(
                center - (text.Width / 2),
                plotLeft,
                Math.Max(plotLeft, plotRight - text.Width));
            placements.Add(new XAxisLabelPlacement(text, left, center));
        }

        if (state.IsXAxisInverted && placements.Count > 1)
        {
            placements.Reverse();
        }

        int placementCount = placements.Count;
        XAxisLabelPlacement[] placementArray;
        int[] visibleArray;
        if (placementCount == 0)
        {
            placementArray = [];
            visibleArray = [];
        }
        else
        {
            placementArray = new XAxisLabelPlacement[placementCount];
            var leftEdges = new double[placementCount];
            var rightEdges = new double[placementCount];
            for (int i = 0; i < placementCount; i++)
            {
                XAxisLabelPlacement placement = placements[i];
                placementArray[i] = placement;
                leftEdges[i] = placement.Left;
                rightEdges[i] = placement.Right;
            }

            IReadOnlyList<int> visible = ChartAxisCalculator.SelectLabelIndices(
                leftEdges,
                rightEdges,
                chart.XAxisLabelMode,
                chart.XAxisLabelInterval);
            if (visible is int[] arr)
            {
                visibleArray = arr;
            }
            else
            {
                visibleArray = new int[visible.Count];
                for (int i = 0; i < visible.Count; i++)
                {
                    visibleArray[i] = visible[i];
                }
            }
        }

        _xAxisLabelCache = new XAxisLabelCache(state, placementArray, visibleArray);
        return _xAxisLabelCache;
    }

    private void DrawCrosshair(
        DrawingContext context,
        TChart chart,
        ChartRenderState state,
        IReadOnlyList<double> animatedValues)
    {
        if (chart.CrosshairMode == ChartCrosshairMode.None || chart.HoverPosition is not { } hoverPos)
        {
            return;
        }

        Point crosshairPos = hoverPos;
        if (chart.SnapCrosshairToDataPoint &&
            ResolveCrosshairPoint(chart, state, animatedValues, chart.HoveredItemIndex) is { } snapped)
        {
            crosshairPos = snapped;
        }

        if (!state.Layout.Plot.Contains(crosshairPos))
        {
            return;
        }

        Pen pen = GetOrCreateCrosshairPen(chart);
        if (chart.CrosshairMode is ChartCrosshairMode.Vertical or ChartCrosshairMode.Both)
        {
            context.DrawLine(
                pen,
                new Point(crosshairPos.X, state.Layout.Plot.Top),
                new Point(crosshairPos.X, state.Layout.Plot.Bottom));
        }

        if (chart.CrosshairMode is ChartCrosshairMode.Horizontal or ChartCrosshairMode.Both)
        {
            context.DrawLine(
                pen,
                new Point(state.Layout.Plot.Left, crosshairPos.Y),
                new Point(state.Layout.Plot.Right, crosshairPos.Y));
        }
    }

    private static void DrawBoxZoomOverlay(DrawingContext context, TChart chart, ChartRenderState state)
    {
        if (chart.BoxZoomSelectionRect is not { } selRect || selRect.Width <= 0 || selRect.Height <= 0)
        {
            return;
        }

        Rect clipped = selRect.Intersect(state.Layout.Plot);
        if (clipped.Width <= 0 || clipped.Height <= 0)
        {
            return;
        }

        var borderPen = new Pen(chart.BoxZoomBorderBrush, 1.0);
        context.DrawRectangle(chart.BoxZoomFillBrush, borderPen, clipped);
    }

    private void DrawEmptyState(DrawingContext context, TChart chart, ChartRenderState state)
    {
        if (!chart.ShowEmptyText || string.IsNullOrWhiteSpace(chart.EmptyText))
        {
            return;
        }

        FormattedText text = FormatText(chart, chart.EmptyText, chart.EmptyTextFontSize, chart.EmptyTextBrush);
        context.DrawText(
            text,
            new Point(
                state.Layout.Plot.Center.X - (text.Width / 2),
                state.Layout.Plot.Center.Y - (text.Height / 2)));
    }

    private Pen? GetOrCreatePlotBorderPen(TChart chart)
    {
        if (_cachedPlotBorderPen != null)
        {
            return _cachedPlotBorderPen;
        }

        if (chart.PlotBorderBrush == null || chart.PlotBorderThickness == default)
        {
            return null;
        }

        double thickness = Math.Max(
            Math.Max(chart.PlotBorderThickness.Left, chart.PlotBorderThickness.Top),
            Math.Max(chart.PlotBorderThickness.Right, chart.PlotBorderThickness.Bottom));
        if (!double.IsFinite(thickness) || thickness <= 0)
        {
            return null;
        }

        _cachedPlotBorderPen = new Pen(chart.PlotBorderBrush, thickness);
        return _cachedPlotBorderPen;
    }

    private Pen GetOrCreateGridPen(TChart chart) =>
        _cachedGridPen ??= BuildPen(chart.GridLineBrush, chart.GridLineThickness, chart.GridLineDashArray);

    private Pen GetOrCreateVerticalGridPen(TChart chart) =>
        _cachedVerticalGridPen ??= BuildPen(
            chart.VerticalGridLineBrush ?? chart.GridLineBrush,
            chart.GridLineThickness,
            chart.GridLineDashArray);

    private Pen GetOrCreateAxisPen(TChart chart) =>
        _cachedAxisPen ??= BuildPen(chart.AxisLineBrush, chart.AxisLineThickness, null);

    private Pen GetOrCreateZeroPen(TChart chart) =>
        _cachedZeroPen ??= BuildPen(
            chart.ZeroBaselineBrush ?? chart.AxisLineBrush,
            chart.ZeroBaselineThickness,
            null);

    private Pen GetOrCreateCrosshairPen(TChart chart) =>
        _cachedCrosshairPen ??= BuildPen(chart.CrosshairBrush, chart.CrosshairThickness, chart.CrosshairDashArray);

    private static Pen BuildPen(IBrush brush, double thickness, IReadOnlyList<double>? dashArray)
    {
        double normalizedThickness = double.IsFinite(thickness) && thickness > 0 ? thickness : 1.0;
        DashStyle? dash = dashArray is { Count: > 0 } ? new DashStyle(dashArray, 0) : null;
        return new Pen(brush, normalizedThickness, dash);
    }

    private static double ComputeRotatedWidth(double width, double height, double radians)
    {
        if (Math.Abs(radians) <= 1e-6)
        {
            return width;
        }

        double cos = Math.Abs(Math.Cos(radians));
        double sin = Math.Abs(Math.Sin(radians));
        return (width * cos) + (height * sin);
    }

    private static double ComputeRotatedHeight(double width, double height, double radians)
    {
        if (Math.Abs(radians) <= 1e-6)
        {
            return height;
        }

        double cos = Math.Abs(Math.Cos(radians));
        double sin = Math.Abs(Math.Sin(radians));
        return (width * sin) + (height * cos);
    }

    private readonly record struct XAxisLabelPlacement(FormattedText Text, double Left, double CenterX)
    {
        public double Right => Left + Text.Width;
    }

    private sealed record XAxisLabelCache(
        ChartRenderState State,
        XAxisLabelPlacement[] Placements,
        int[] VisibleIndices);
}
