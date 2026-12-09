using System.Collections;
using Avalonia;
using Avalonia.Media;
using Aviora.Core.Charts;

namespace Aviora.Controls;

internal sealed class CompositeChartRenderer : CartesianChartRenderer<CartesianChart>
{
    protected override int ResolveCategoryCount(CartesianChart chart, IReadOnlyList<IChartDataPoint> items)
    {
        int categoryCount = 0;
        bool hasSeries = false;
        for (int index = 0; index < items.Count; index++)
        {
            if (items[index] is ChartDataPipeline.SeriesDataPoint series)
            {
                hasSeries = true;
                categoryCount = Math.Max(categoryCount, series.PointIndex + 1);
            }
        }

        if (!hasSeries && chart.Series.Count > 0)
        {
            foreach (ChartSeries? series in chart.Series)
            {
                if (series == null)
                {
                    continue;
                }

                hasSeries = true;
                if (series.ItemsSource is ICollection itemsCol)
                {
                    categoryCount = Math.Max(categoryCount, itemsCol.Count);
                }
                else if (series.Values is ICollection valCol)
                {
                    categoryCount = Math.Max(categoryCount, valCol.Count);
                }
            }
        }

        return hasSeries ? categoryCount : base.ResolveCategoryCount(chart, items);
    }

    protected override IReadOnlyList<string> GetDefaultXAxisLabels(IReadOnlyList<IChartDataPoint> items)
    {
        var labels = new SortedDictionary<int, string>();
        for (int index = 0; index < items.Count; index++)
        {
            if (items[index] is ChartDataPipeline.SeriesDataPoint series && !labels.ContainsKey(series.PointIndex))
            {
                labels.Add(series.PointIndex, series.Label ?? string.Empty);
            }
        }

        return labels.Count > 0 ? labels.Values.ToList() : base.GetDefaultXAxisLabels(items);
    }

    protected override double GetItemWidthRatio(CartesianChart chart) =>
        chart is ColumnChart colChart ? colChart.BarWidthRatio : 0.55;

    protected override void DrawSeries(
        DrawingContext context,
        CartesianChart chart,
        ChartRenderState state,
        IReadOnlyList<double> animatedValues)
    {
        if (!state.IsMultiSeries)
        {
            DrawSingleSeriesFallbackLine(context, chart, state, animatedValues);
            return;
        }

        ChartPlotContext basePlotContext = BuildPlotContext(chart, state);

        // Pass 1: ColumnChartSeries in background.
        DrawColumnSeriesPass(context, chart, state, animatedValues);

        // Pass 2: LineChartSeries on top.
        DrawLineSeriesPass(context, chart, state, animatedValues);

        // Pass 3: Custom ChartSeries via RenderSeries hook.
        DrawCustomSeriesPass(context, state, basePlotContext);
    }

    public override int HitTest(CartesianChart chart, IReadOnlyList<IChartDataPoint> items, Point point)
    {
        ChartRenderState state = EnsureState(chart, items);
        if (state.CategoryCount == 0 || state.Layout.Plot.Width <= 0 || state.Layout.Plot.Height <= 0)
        {
            return -1;
        }

        if (!state.IsMultiSeries)
        {
            return base.HitTest(chart, items, point);
        }

        ChartPlotContext basePlotContext = BuildPlotContext(chart, state);

        // 1. Custom ChartSeries (topmost, reverse order).
        for (int mIdx = state.SeriesMeta.Count - 1; mIdx >= 0; mIdx--)
        {
            ChartDataPipeline.ChartSeriesMeta meta = state.SeriesMeta[mIdx];
            if (!meta.IsVisible || meta.Series == null ||
                meta.Series is ColumnChartSeries || meta.Series is LineChartSeries)
            {
                continue;
            }

            (List<IChartDataPoint> seriesPoints, List<int> globalIndices) = ExtractSeriesSlice(state.Items, meta.SeriesIndex);
            if (seriesPoints.Count == 0)
            {
                continue;
            }

            ChartPlotContext seriesContext = basePlotContext.ForYAxis(state.ResolveYAxis(meta.Series.YAxisKey));
            int localHit = meta.Series.HitTestSeries(point, seriesContext, seriesPoints);
            if (localHit >= 0 && localHit < globalIndices.Count)
            {
                return globalIndices[localHit];
            }
        }

        // 2. Check close line hit (within 14px) and exact column bar hit.
        (int nearestLineItem, double nearestLineDistSq) = FindNearestLineHit(state, point);
        if (nearestLineItem >= 0 && nearestLineDistSq <= 14.0 * 14.0)
        {
            return nearestLineItem;
        }

        int columnRectHit = HitTestColumnBars(chart, state, point, exactRectOnly: true);
        if (columnRectHit >= 0)
        {
            return columnRectHit;
        }

        if (nearestLineItem >= 0 && nearestLineDistSq <= 24.0 * 24.0)
        {
            return nearestLineItem;
        }

        return HitTestColumnBars(chart, state, point, exactRectOnly: false);
    }

    protected override Point? ResolveCrosshairPoint(
        CartesianChart chart,
        ChartRenderState state,
        IReadOnlyList<double> animatedValues,
        int hoveredItemIndex)
    {
        if (hoveredItemIndex < 0 || hoveredItemIndex >= state.Items.Count)
        {
            return null;
        }

        if (state.Items[hoveredItemIndex] is ChartDataPipeline.SeriesDataPoint sp && sp.ColumnSeries != null)
        {
            int categoryIndex = sp.PointIndex;
            if (categoryIndex < state.Layout.ViewportStartIndex ||
                categoryIndex >= state.Layout.ViewportStartIndex + state.Layout.ViewportCount)
            {
                return null;
            }

            List<int> visibleColumnSeries = GetVisibleColumnSeriesIndices(state);
            int ordinal = visibleColumnSeries.IndexOf(sp.SeriesIndex);
            if (ordinal < 0)
            {
                return null;
            }

            double val = hoveredItemIndex < animatedValues.Count && double.IsFinite(animatedValues[hoveredItemIndex])
                ? animatedValues[hoveredItemIndex]
                : sp.Value;
            if (!double.IsFinite(val))
            {
                return null;
            }

            (double subWidth, double gap, double groupWidth) = ComputeGroupedGeometry(chart, state.Layout, visibleColumnSeries.Count);
            double groupLeft = GetItemCenterX(state.Layout, categoryIndex, state.IsXAxisInverted) - (groupWidth / 2.0);
            double x = groupLeft + (ordinal * (subWidth + gap)) + (subWidth / 2.0);
            ResolvedYAxis axis = state.ResolveYAxis(sp.YAxisKey);
            double y = axis.MapY(axis.ClampValue(val), state.Layout.Plot);
            return new Point(x, y);
        }

        return base.ResolveCrosshairPoint(chart, state, animatedValues, hoveredItemIndex);
    }

    private void DrawColumnSeriesPass(
        DrawingContext context,
        CartesianChart chart,
        ChartRenderState state,
        IReadOnlyList<double> animatedValues)
    {
        List<int> visibleColumnSeries = GetVisibleColumnSeriesIndices(state);
        if (visibleColumnSeries.Count == 0 || state.Layout.ViewportCount <= 0)
        {
            return;
        }

        (double subWidth, double gap, double groupWidth) = ComputeGroupedGeometry(chart, state.Layout, visibleColumnSeries.Count);
        int start = state.Layout.ViewportStartIndex;
        int end = Math.Min(state.CategoryCount, start + state.Layout.ViewportCount);
        CornerRadius defaultCornerRadius = chart is ColumnChart colChart ? colChart.BarCornerRadius : default;
        IBrush defaultBarBrush = chart is ColumnChart cc ? cc.DefaultBrush : AvioraControlPalette.Accent;
        IBrush? selectedBarBrush = chart is ColumnChart ccSel ? ccSel.SelectedBarBrush : null;

        var seriesOrdinalMap = new Dictionary<int, int>(visibleColumnSeries.Count);
        for (int i = 0; i < visibleColumnSeries.Count; i++)
        {
            seriesOrdinalMap[visibleColumnSeries[i]] = i;
        }

        using (context.PushClip(state.Layout.Plot))
        {
            for (int category = start; category < end; category++)
            {
                ReadOnlySpan<int> catItems = state.GetCategoryItemIndices(category);
                if (catItems.Length == 0)
                {
                    continue;
                }

                double groupLeft = GetItemCenterX(state.Layout, category, state.IsXAxisInverted) - (groupWidth / 2.0);
                for (int i = 0; i < catItems.Length; i++)
                {
                    int itemIndex = catItems[i];
                    if (state.Items[itemIndex] is not ChartDataPipeline.SeriesDataPoint sp ||
                        sp.ColumnSeries == null ||
                        !seriesOrdinalMap.TryGetValue(sp.SeriesIndex, out int ordinal))
                    {
                        continue;
                    }

                    if (!double.IsFinite(sp.Value) || itemIndex >= animatedValues.Count)
                    {
                        continue;
                    }

                    ResolvedYAxis axis = state.ResolveYAxis(sp.YAxisKey);
                    double baselineVal = axis.ScaleMode == ChartAxisScaleMode.Logarithmic
                        ? axis.Scale.Minimum
                        : axis.ClampValue(0);
                    double baselineY = axis.MapY(baselineVal, state.Layout.Plot);
                    double animVal = animatedValues[itemIndex];
                    double valueY = axis.MapY(axis.ClampValue(animVal), state.Layout.Plot);

                    double x = groupLeft + (ordinal * (subWidth + gap));
                    var rect = new Rect(x, Math.Min(valueY, baselineY), subWidth, Math.Abs(valueY - baselineY));
                    if (rect.Width <= 0 || rect.Height <= 0)
                    {
                        continue;
                    }

                    bool isSelected = chart.SelectedIndex == itemIndex || ReferenceEquals(chart.SelectedItem, sp);
                    IBrush baseBrush = sp.Brush ?? sp.ColumnSeries.Brush ?? defaultBarBrush;
                    if (sp.Brush == null && chart.ShowThresholds)
                    {
                        baseBrush = ChartThresholdResolver.Resolve(sp.Value, baseBrush, state.Thresholds, chart.ThresholdDirection);
                    }

                    IBrush fill = isSelected && (sp.ColumnSeries.SelectedBrush != null || selectedBarBrush != null)
                        ? sp.ColumnSeries.SelectedBrush ?? selectedBarBrush!
                        : baseBrush;
                    CornerRadius cornerRadius = sp.ColumnSeries.CornerRadius ?? defaultCornerRadius;
                    DrawRoundedBar(context, fill, rect, cornerRadius, animVal < 0);
                }
            }
        }
    }

    private void DrawLineSeriesPass(
        DrawingContext context,
        CartesianChart chart,
        ChartRenderState state,
        IReadOnlyList<double> animatedValues)
    {
        LineChart? lineChart = chart as LineChart;
        LineInterpolationMode defaultInterp = lineChart?.InterpolationMode ?? LineInterpolationMode.Smooth;
        double defaultThickness = lineChart?.StrokeThickness ?? 2.0;
        double defaultTension = lineChart?.LineTension ?? 1.0;
        PenLineCap lineCap = lineChart?.LineCap ?? PenLineCap.Round;
        bool defaultShowPoints = lineChart?.ShowPoints ?? true;
        double defaultPointRadius = lineChart?.PointRadius ?? 3.0;
        ChartPointShape defaultPointShape = lineChart?.PointShape ?? ChartPointShape.Circle;
        IBrush defaultLineBrush = lineChart?.LineBrush ?? AvioraControlPalette.Accent;

        int viewStart = state.Layout.ViewportStartIndex;
        int viewEnd = viewStart + state.Layout.ViewportCount - 1;
        bool isZoomed = viewStart > 0 || state.Layout.ViewportCount < state.CategoryCount;
        int sliceMin = isZoomed ? Math.Max(0, viewStart - 1) : 0;
        int sliceMax = isZoomed ? Math.Min(state.CategoryCount - 1, viewEnd + 1) : state.CategoryCount - 1;

        for (int mIdx = 0; mIdx < state.SeriesMeta.Count; mIdx++)
        {
            ChartDataPipeline.ChartSeriesMeta meta = state.SeriesMeta[mIdx];
            if (!meta.IsVisible || meta.LineSeries == null)
            {
                continue;
            }

            LineChartSeries seriesDef = meta.LineSeries;
            ResolvedYAxis axis = state.ResolveYAxis(seriesDef.YAxisKey);
            double baselineVal = axis.ScaleMode == ChartAxisScaleMode.Logarithmic
                ? axis.Scale.Minimum
                : axis.ClampValue(0);
            double baselineY = axis.MapY(baselineVal, state.Layout.Plot);

            var segments = new List<List<(int ItemIndex, Point Position)>>();
            List<(int ItemIndex, Point Position)>? current = null;

            for (int index = 0; index < state.Items.Count; index++)
            {
                if (state.Items[index] is not ChartDataPipeline.SeriesDataPoint sp || sp.SeriesIndex != meta.SeriesIndex)
                {
                    continue;
                }

                if (sp.PointIndex < sliceMin || sp.PointIndex > sliceMax)
                {
                    continue;
                }

                double val = index < animatedValues.Count && double.IsFinite(sp.Value)
                    ? animatedValues[index]
                    : double.NaN;
                if (!double.IsFinite(val))
                {
                    current = null;
                    continue;
                }

                if (current == null)
                {
                    current = [];
                    segments.Add(current);
                }

                var pos = new Point(
                    GetItemCenterX(state.Layout, sp.PointIndex, state.IsXAxisInverted),
                    axis.MapY(axis.ClampValue(val), state.Layout.Plot));
                current.Add((index, pos));
            }

            if (segments.Count == 0)
            {
                continue;
            }

            IBrush lineBrush = seriesDef.LineBrush ?? seriesDef.Brush ?? defaultLineBrush;
            IBrush? areaBrush = seriesDef.AreaFillBrush ?? lineChart?.AreaFillBrush;
            double thickness = Math.Max(0, seriesDef.StrokeThickness ?? defaultThickness);
            IReadOnlyList<double>? dashArray = seriesDef.StrokeDashArray ?? lineChart?.StrokeDashArray;
            LineInterpolationMode interp = seriesDef.InterpolationMode ?? defaultInterp;
            bool showPoints = seriesDef.ShowPoints ?? defaultShowPoints;
            double pointRadius = Math.Max(0, seriesDef.PointRadius ?? defaultPointRadius);
            ChartPointShape pointShape = seriesDef.PointShape ?? defaultPointShape;
            IBrush? pointBrush = seriesDef.PointBrush ?? lineChart?.PointBrush;
            IBrush? pointStrokeBrush = seriesDef.PointStrokeBrush ?? lineChart?.PointStrokeBrush;
            double pointStrokeThickness = Math.Max(0, seriesDef.PointStrokeThickness ?? lineChart?.PointStrokeThickness ?? 0);

            Pen? linePen = thickness > 0
                ? new Pen(
                    lineBrush,
                    thickness,
                    dashArray is { Count: > 0 } ? new DashStyle(dashArray, 0) : null,
                    lineCap)
                : null;

            using (context.PushClip(state.Layout.Plot))
            {
                for (int s = 0; s < segments.Count; s++)
                {
                    List<(int ItemIndex, Point Position)> seg = segments[s];
                    if (areaBrush != null && seg.Count > 0)
                    {
                        context.DrawGeometry(areaBrush, null, BuildPathGeometry(seg, interp, defaultTension, isArea: true, baselineY));
                    }

                    if (linePen != null && seg.Count > 1)
                    {
                        context.DrawGeometry(null, linePen, BuildPathGeometry(seg, interp, defaultTension, isArea: false, baselineY));
                    }
                }
            }

            if (showPoints && pointRadius > 0)
            {
                Pen? markerPen = pointStrokeBrush != null && pointStrokeThickness > 0
                    ? new Pen(pointStrokeBrush, pointStrokeThickness)
                    : null;

                for (int s = 0; s < segments.Count; s++)
                {
                    List<(int ItemIndex, Point Position)> seg = segments[s];
                    for (int p = 0; p < seg.Count; p++)
                    {
                        Point pos = seg[p].Position;
                        if (!state.Layout.Plot.Contains(pos) &&
                            (pos.X < state.Layout.Plot.Left - 1 || pos.X > state.Layout.Plot.Right + 1))
                        {
                            continue;
                        }

                        IChartDataPoint item = state.Items[seg[p].ItemIndex];
                        IBrush fill = item.Brush ?? pointBrush ?? lineBrush;
                        if (item.Brush == null && chart.ShowThresholds)
                        {
                            fill = ChartThresholdResolver.Resolve(item.Value, fill, state.Thresholds, chart.ThresholdDirection);
                        }

                        DrawMarker(context, pointShape, fill, markerPen, pos, pointRadius);
                    }
                }
            }
        }
    }

    private static void DrawCustomSeriesPass(
        DrawingContext context,
        ChartRenderState state,
        ChartPlotContext basePlotContext)
    {
        for (int mIdx = 0; mIdx < state.SeriesMeta.Count; mIdx++)
        {
            ChartDataPipeline.ChartSeriesMeta meta = state.SeriesMeta[mIdx];
            if (!meta.IsVisible || meta.Series == null ||
                meta.Series is ColumnChartSeries || meta.Series is LineChartSeries)
            {
                continue;
            }

            (List<IChartDataPoint> seriesPoints, _) = ExtractSeriesSlice(state.Items, meta.SeriesIndex);
            ChartPlotContext seriesContext = basePlotContext.ForYAxis(state.ResolveYAxis(meta.Series.YAxisKey));
            using (context.PushClip(state.Layout.Plot))
            {
                meta.Series.RenderSeries(context, seriesContext, seriesPoints);
            }
        }
    }

    private void DrawSingleSeriesFallbackLine(
        DrawingContext context,
        CartesianChart chart,
        ChartRenderState state,
        IReadOnlyList<double> animatedValues)
    {
        ResolvedYAxis axis = state.ResolveYAxis(null);
        int start = state.Layout.ViewportStartIndex;
        int end = Math.Min(state.Items.Count, start + state.Layout.ViewportCount);
        var points = new List<(int ItemIndex, Point Position)>();
        for (int i = start; i < end; i++)
        {
            double val = i < animatedValues.Count ? animatedValues[i] : state.Items[i].Value;
            if (!double.IsFinite(val))
            {
                continue;
            }

            points.Add((i, new Point(
                GetItemCenterX(state.Layout, i, state.IsXAxisInverted),
                axis.MapY(axis.ClampValue(val), state.Layout.Plot))));
        }

        if (points.Count == 0)
        {
            return;
        }

        var pen = new Pen(AvioraControlPalette.Accent, 2.0, null, PenLineCap.Round);
        using (context.PushClip(state.Layout.Plot))
        {
            if (points.Count > 1)
            {
                context.DrawGeometry(null, pen, BuildPathGeometry(points, LineInterpolationMode.Linear, 1.0, false, state.Layout.Plot.Bottom));
            }

            for (int i = 0; i < points.Count; i++)
            {
                context.DrawEllipse(AvioraControlPalette.Accent, null, points[i].Position, 3.0, 3.0);
            }
        }

        _ = chart;
    }

    private (int ItemIndex, double DistanceSquared) FindNearestLineHit(ChartRenderState state, Point point)
    {
        const double hitTolerance = 24;
        Rect plot = state.Layout.Plot;
        var hitBounds = new Rect(
            plot.X - hitTolerance,
            plot.Y - hitTolerance,
            plot.Width + (hitTolerance * 2),
            plot.Height + (hitTolerance * 2));
        if (!hitBounds.Contains(point))
        {
            return (-1, double.PositiveInfinity);
        }

        int viewStart = state.Layout.ViewportStartIndex;
        int viewEnd = viewStart + state.Layout.ViewportCount - 1;
        int bestIndex = -1;
        double bestDistSq = double.PositiveInfinity;

        for (int mIdx = 0; mIdx < state.SeriesMeta.Count; mIdx++)
        {
            ChartDataPipeline.ChartSeriesMeta meta = state.SeriesMeta[mIdx];
            if (!meta.IsVisible || meta.LineSeries == null)
            {
                continue;
            }

            ResolvedYAxis axis = state.ResolveYAxis(meta.LineSeries.YAxisKey);
            Point? prevPos = null;
            int prevItemIndex = -1;

            for (int index = 0; index < state.Items.Count; index++)
            {
                if (state.Items[index] is not ChartDataPipeline.SeriesDataPoint sp ||
                    sp.SeriesIndex != meta.SeriesIndex ||
                    !double.IsFinite(sp.Value) ||
                    sp.PointIndex < viewStart ||
                    sp.PointIndex > viewEnd)
                {
                    continue;
                }

                var pos = new Point(
                    GetItemCenterX(state.Layout, sp.PointIndex, state.IsXAxisInverted),
                    axis.MapY(axis.ClampValue(sp.Value), state.Layout.Plot));
                double distSq = DistanceSquared(pos, point);
                if (distSq < bestDistSq)
                {
                    bestDistSq = distSq;
                    bestIndex = index;
                }

                if (prevPos is { } prev)
                {
                    double segDistSq = DistanceToSegmentSquared(point, prev, pos);
                    if (segDistSq < bestDistSq)
                    {
                        bestDistSq = segDistSq;
                        bestIndex = DistanceSquared(prev, point) <= distSq ? prevItemIndex : index;
                    }
                }

                prevPos = pos;
                prevItemIndex = index;
            }
        }

        return (bestIndex, bestDistSq);
    }

    private int HitTestColumnBars(CartesianChart chart, ChartRenderState state, Point point, bool exactRectOnly)
    {
        if (!state.Layout.Plot.Contains(point))
        {
            return -1;
        }

        List<int> visibleColumnSeries = GetVisibleColumnSeriesIndices(state);
        if (visibleColumnSeries.Count == 0)
        {
            return -1;
        }

        int categoryIndex = ChartLayoutCalculator.HitTest(state.Layout, point, state.CategoryCount, state.IsXAxisInverted);
        if (categoryIndex < 0)
        {
            return -1;
        }

        ReadOnlySpan<int> catItems = state.GetCategoryItemIndices(categoryIndex);
        if (catItems.Length == 0)
        {
            return -1;
        }

        (double subWidth, double gap, double groupWidth) = ComputeGroupedGeometry(chart, state.Layout, visibleColumnSeries.Count);
        double groupLeft = GetItemCenterX(state.Layout, categoryIndex, state.IsXAxisInverted) - (groupWidth / 2.0);

        int bestItem = -1;
        double bestDist = double.PositiveInfinity;

        for (int i = 0; i < catItems.Length; i++)
        {
            int itemIndex = catItems[i];
            if (state.Items[itemIndex] is not ChartDataPipeline.SeriesDataPoint sp || sp.ColumnSeries == null)
            {
                continue;
            }

            int ordinal = visibleColumnSeries.IndexOf(sp.SeriesIndex);
            if (ordinal < 0 || !double.IsFinite(sp.Value))
            {
                continue;
            }

            double barX = groupLeft + (ordinal * (subWidth + gap));
            if (exactRectOnly)
            {
                ResolvedYAxis axis = state.ResolveYAxis(sp.YAxisKey);
                double baselineVal = axis.ScaleMode == ChartAxisScaleMode.Logarithmic
                    ? axis.Scale.Minimum
                    : axis.ClampValue(0);
                double baselineY = axis.MapY(baselineVal, state.Layout.Plot);
                double valueY = axis.MapY(axis.ClampValue(sp.Value), state.Layout.Plot);
                var rect = new Rect(barX, Math.Min(valueY, baselineY), subWidth, Math.Abs(valueY - baselineY));
                if (rect.Contains(point))
                {
                    return itemIndex;
                }
            }
            else
            {
                double dist = Math.Abs(point.X - (barX + (subWidth / 2.0)));
                if (dist < bestDist)
                {
                    bestDist = dist;
                    bestItem = itemIndex;
                }
            }
        }

        return bestItem;
    }

    private static List<int> GetVisibleColumnSeriesIndices(ChartRenderState state)
    {
        var list = new List<int>();
        for (int i = 0; i < state.SeriesMeta.Count; i++)
        {
            ChartDataPipeline.ChartSeriesMeta meta = state.SeriesMeta[i];
            if (meta.IsVisible && meta.ColumnSeries != null)
            {
                list.Add(meta.SeriesIndex);
            }
        }

        return list;
    }

    private static (List<IChartDataPoint> Points, List<int> GlobalIndices) ExtractSeriesSlice(
        IReadOnlyList<IChartDataPoint> items,
        int seriesIndex)
    {
        var points = new List<IChartDataPoint>();
        var globalIndices = new List<int>();
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i] is ChartDataPipeline.SeriesDataPoint sp && sp.SeriesIndex == seriesIndex)
            {
                points.Add(sp);
                globalIndices.Add(i);
            }
        }

        return (points, globalIndices);
    }

    private static (double SubWidth, double Gap, double ActualGroupWidth) ComputeGroupedGeometry(
        CartesianChart chart,
        ChartLayout layout,
        int columnSeriesCount)
    {
        int count = Math.Max(1, columnSeriesCount);
        double minBar = chart is ColumnChart ccMin && double.IsFinite(ccMin.MinBarWidth) && ccMin.MinBarWidth > 0 ? ccMin.MinBarWidth : 1.0;
        double maxBar = chart is ColumnChart ccMax && double.IsFinite(ccMax.MaxBarWidth) && ccMax.MaxBarWidth >= minBar ? ccMax.MaxBarWidth : double.PositiveInfinity;
        double spacingRatio = chart is ColumnChart ccSpace ? Math.Clamp(ccSpace.BarSpacingRatio, 0.0, 0.5) : 0.12;

        double groupWidth = Math.Clamp(layout.BarWidth, minBar * count, double.IsFinite(maxBar) ? maxBar * count : double.PositiveInfinity);
        double totalGap = count > 1 ? groupWidth * spacingRatio : 0.0;
        double gap = count > 1 ? totalGap / (count - 1) : 0.0;
        double subWidth = Math.Max(0.5, (groupWidth - totalGap) / count);
        double actualGroupWidth = (subWidth * count) + (gap * (count - 1));
        return (subWidth, gap, actualGroupWidth);
    }

    private static void DrawRoundedBar(
        DrawingContext context,
        IBrush fill,
        Rect rect,
        CornerRadius cornerRadius,
        bool isNegative)
    {
        if (cornerRadius == default)
        {
            context.DrawRectangle(fill, null, rect);
            return;
        }

        double maxRadius = Math.Min(rect.Width / 2, rect.Height / 2);
        double tl = Math.Min(Math.Max(0, cornerRadius.TopLeft), maxRadius);
        double tr = Math.Min(Math.Max(0, cornerRadius.TopRight), maxRadius);
        double br = Math.Min(Math.Max(0, cornerRadius.BottomRight), maxRadius);
        double bl = Math.Min(Math.Max(0, cornerRadius.BottomLeft), maxRadius);
        if (isNegative)
        {
            (tl, bl) = (bl, tl);
            (tr, br) = (br, tr);
        }

        context.DrawRectangle(fill, null, new RoundedRect(rect, tl, tr, br, bl));
    }

    private static StreamGeometry BuildPathGeometry(
        IReadOnlyList<(int ItemIndex, Point Position)> segment,
        LineInterpolationMode interpolationMode,
        double lineTension,
        bool isArea,
        double baseline)
    {
        var geometry = new StreamGeometry();
        using StreamGeometryContext gc = geometry.Open();
        Point first = segment[0].Position;
        if (isArea)
        {
            gc.BeginFigure(new Point(first.X, baseline), true);
            gc.LineTo(first, true);
        }
        else
        {
            gc.BeginFigure(first, false);
        }

        int n = segment.Count;
        if (n >= 2)
        {
            if (interpolationMode == LineInterpolationMode.MonotoneSmooth)
            {
                var pts = new Point[n];
                for (int i = 0; i < n; i++)
                {
                    pts[i] = segment[i].Position;
                }

                (Point First, Point Second)[] controls = LineChartRenderer.ComputeMonotoneBezierControls(pts);
                for (int k = 0; k < controls.Length; k++)
                {
                    gc.CubicBezierTo(controls[k].First, controls[k].Second, pts[k + 1], true);
                }
            }
            else
            {
                double tensionFactor = ChartCurveMath.ComputeSmoothTensionFactor(lineTension);
                for (int i = 0; i < n - 1; i++)
                {
                    Point current = segment[i].Position;
                    Point next = segment[i + 1].Position;
                    switch (interpolationMode)
                    {
                        case LineInterpolationMode.Linear:
                            gc.LineTo(next, true);
                            break;
                        case LineInterpolationMode.StepBefore:
                            gc.LineTo(new Point(current.X, next.Y), true);
                            gc.LineTo(next, true);
                            break;
                        case LineInterpolationMode.StepAfter:
                            gc.LineTo(new Point(next.X, current.Y), true);
                            gc.LineTo(next, true);
                            break;
                        case LineInterpolationMode.StepMiddle:
                            double midX = (current.X + next.X) / 2.0;
                            gc.LineTo(new Point(midX, current.Y), true);
                            gc.LineTo(new Point(midX, next.Y), true);
                            gc.LineTo(next, true);
                            break;
                        default:
                            Point prev = i > 0 ? segment[i - 1].Position : current;
                            Point following = i + 2 < n ? segment[i + 2].Position : next;
                            (Point c1, Point c2) = LineChartRenderer.GetBezierControls(prev, current, next, following, tensionFactor);
                            gc.CubicBezierTo(c1, c2, next, true);
                            break;
                    }
                }
            }
        }

        if (isArea)
        {
            gc.LineTo(new Point(segment[^1].Position.X, baseline), true);
        }

        gc.EndFigure(isArea);
        return geometry;
    }

    private static void DrawMarker(
        DrawingContext context,
        ChartPointShape shape,
        IBrush brush,
        Pen? pen,
        Point center,
        double radius)
    {
        if (shape == ChartPointShape.Circle)
        {
            context.DrawEllipse(brush, pen, center, radius, radius);
            return;
        }

        if (shape == ChartPointShape.Square)
        {
            context.DrawRectangle(brush, pen, new Rect(center.X - radius, center.Y - radius, radius * 2, radius * 2));
            return;
        }

        var geometry = new StreamGeometry();
        using (StreamGeometryContext gc = geometry.Open())
        {
            if (shape == ChartPointShape.Diamond)
            {
                double d = radius * 1.18;
                gc.BeginFigure(new Point(center.X, center.Y - d), true);
                gc.LineTo(new Point(center.X + d, center.Y));
                gc.LineTo(new Point(center.X, center.Y + d));
                gc.LineTo(new Point(center.X - d, center.Y));
                gc.EndFigure(true);
            }
            else
            {
                double h = radius * 1.25;
                double w = radius * 1.15;
                gc.BeginFigure(new Point(center.X, center.Y - h), true);
                gc.LineTo(new Point(center.X + w, center.Y + (h * 0.8)));
                gc.LineTo(new Point(center.X - w, center.Y + (h * 0.8)));
                gc.EndFigure(true);
            }
        }

        context.DrawGeometry(brush, pen, geometry);
    }

    private static double DistanceSquared(Point a, Point b)
    {
        double dx = a.X - b.X;
        double dy = a.Y - b.Y;
        return (dx * dx) + (dy * dy);
    }

    private static double DistanceToSegmentSquared(Point p, Point start, Point end)
    {
        double dx = end.X - start.X;
        double dy = end.Y - start.Y;
        double lenSq = (dx * dx) + (dy * dy);
        if (lenSq <= 1e-9)
        {
            return DistanceSquared(p, start);
        }

        double t = Math.Clamp((((p.X - start.X) * dx) + ((p.Y - start.Y) * dy)) / lenSq, 0, 1);
        double projX = start.X + (t * dx);
        double projY = start.Y + (t * dy);
        double px = p.X - projX;
        double py = p.Y - projY;
        return (px * px) + (py * py);
    }
}
