using System.Collections;
using Avalonia;
using Avalonia.Media;
using Aviora.Core.Charts;

namespace Aviora.Controls;

internal sealed class ColumnChartRenderer : CartesianChartRenderer<ColumnChart>
{
    private Pen? _cachedSelectionPen;
    private double _cachedSelectionThickness;
    private IBrush? _cachedSelectionBrush;
    private double[] _scratchDownsampleValues = [];

    internal int ResolveColumnIndicesComputeCount { get; private set; }

    public override void Invalidate(ChartInvalidationFlags flags)
    {
        base.Invalidate(flags);
        if ((flags & ChartInvalidationFlags.VisualOnly) != 0)
        {
            _cachedSelectionPen = null;
            _cachedSelectionBrush = null;
            _cachedSelectionThickness = 0;
        }
    }

    protected override double GetItemWidthRatio(ColumnChart chart) => chart.BarWidthRatio;

    protected override int ResolveCategoryCount(ColumnChart chart, IReadOnlyList<IChartDataPoint> items)
    {
        if (chart.Series.Count == 0)
        {
            return base.ResolveCategoryCount(chart, items);
        }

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

        if (!hasSeries)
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

    protected override ChartAxisScale ResolveCustomAxisScale(
        ColumnChart chart,
        ChartAxis axis,
        bool isPrimary,
        IEnumerable<double> values,
        IReadOnlyList<IChartDataPoint> items)
    {
        if (isPrimary && HasSeriesDataPoints(items) && axis.AutoRange)
        {
            if (chart.SeriesLayoutMode == ColumnSeriesLayoutMode.Stacked100)
            {
                (double min, double max) = ResolveStacked100Bounds(items);
                return ChartAxisCalculator.Calculate(
                    [min, max],
                    autoRange: false,
                    min,
                    max,
                    axis.TickCount,
                    paddingRatio: 0,
                    includeZero: true);
            }

            if (chart.SeriesLayoutMode == ColumnSeriesLayoutMode.Stacked)
            {
                values = GetScaleValues(chart, items);
            }
        }

        return base.ResolveCustomAxisScale(chart, axis, isPrimary, values, items);
    }

    protected override ChartAxisScale ResolveAxisScale(ColumnChart chart, IReadOnlyList<IChartDataPoint> items)
    {
        bool hasSeries = HasSeriesDataPoints(items);
        if (hasSeries && chart.AutoRange && chart.SeriesLayoutMode == ColumnSeriesLayoutMode.Stacked100)
        {
            (double min, double max) = ResolveStacked100Bounds(items);
            return ChartAxisCalculator.Calculate(
                [min, max],
                autoRange: false,
                min,
                max,
                chart.GridLineCount,
                paddingRatio: 0,
                includeZero: true);
        }

        return base.ResolveAxisScale(chart, items);
    }

    protected override IEnumerable<double> GetScaleValues(ColumnChart chart, IReadOnlyList<IChartDataPoint> items)
    {
        bool hasSeries = HasSeriesDataPoints(items);
        if (!hasSeries || chart.SeriesLayoutMode == ColumnSeriesLayoutMode.Grouped)
        {
            return base.GetScaleValues(chart, items);
        }

        if (chart.SeriesLayoutMode == ColumnSeriesLayoutMode.Stacked100)
        {
            (double min, double max) = ResolveStacked100Bounds(items);
            return [min, max];
        }

        var posSums = new Dictionary<int, double>();
        var negSums = new Dictionary<int, double>();
        for (int index = 0; index < items.Count; index++)
        {
            IChartDataPoint item = items[index];
            if (!double.IsFinite(item.Value))
            {
                continue;
            }

            int category = item is ChartDataPipeline.SeriesDataPoint series ? series.PointIndex : 0;
            if (item.Value >= 0)
            {
                posSums[category] = posSums.GetValueOrDefault(category) + item.Value;
            }
            else
            {
                negSums[category] = negSums.GetValueOrDefault(category) + item.Value;
            }
        }

        var sums = new List<double>(posSums.Count + negSums.Count);
        sums.AddRange(posSums.Values);
        sums.AddRange(negSums.Values);
        return sums;
    }

    public override int HitTest(ColumnChart chart, IReadOnlyList<IChartDataPoint> items, Point point)
    {
        ChartRenderState state = EnsureState(chart, items);
        if (!state.Layout.Plot.Contains(point) || state.CategoryCount == 0 || state.Layout.SlotWidth <= 0)
        {
            return -1;
        }

        int[]? visibleIndices = GetOrResolveColumnIndices(chart, state);
        int categoryIndex = visibleIndices != null
            ? FindNearestRenderedCategory(state.Layout, visibleIndices, point.X, state.IsXAxisInverted)
            : ChartLayoutCalculator.HitTest(state.Layout, point, state.CategoryCount, state.IsXAxisInverted);
        if (categoryIndex < 0)
        {
            return -1;
        }

        if (chart.Series.Count == 0 || !state.IsMultiSeries)
        {
            return categoryIndex < items.Count ? categoryIndex : -1;
        }

        ReadOnlySpan<int> categoryItemIndices = state.GetCategoryItemIndices(categoryIndex);
        if (categoryItemIndices.Length == 0)
        {
            return -1;
        }

        if (chart.SeriesLayoutMode == ColumnSeriesLayoutMode.Grouped)
        {
            int[] visibleSeriesOrder = state.VisibleSeriesOrder;
            int[] seriesToOrdinal = state.SeriesIndexToOrdinal;
            if (visibleSeriesOrder.Length == 0)
            {
                return -1;
            }

            (double subWidth, double gap, double actualGroupWidth) =
                ComputeGroupedGeometryForWidth(
                    chart,
                    state.Layout,
                    visibleIndices?.Length ?? 0,
                    visibleSeriesOrder.Length);
            double groupLeft = GetItemCenterX(state.Layout, categoryIndex, state.IsXAxisInverted) - (actualGroupWidth / 2.0);

            double bestDistance = double.PositiveInfinity;
            int bestItemIndex = categoryItemIndices[0];

            for (int i = 0; i < categoryItemIndices.Length; i++)
            {
                int itemIndex = categoryItemIndices[i];
                if (state.Items[itemIndex] is not ChartDataPipeline.SeriesDataPoint s)
                {
                    continue;
                }

                int ordinal = (uint)s.SeriesIndex < (uint)seriesToOrdinal.Length
                    ? seriesToOrdinal[s.SeriesIndex]
                    : -1;
                if (ordinal < 0)
                {
                    continue;
                }

                double barCenter = groupLeft + (ordinal * (subWidth + gap)) + (subWidth / 2.0);
                double dist = Math.Abs(point.X - barCenter);
                if (dist < bestDistance)
                {
                    bestDistance = dist;
                    bestItemIndex = itemIndex;
                }
            }

            return bestItemIndex;
        }

        // Stacked / Stacked100: O(S) zero-allocation lookup against precomputed stacked intervals.
        double stackWidth = visibleIndices != null
            ? ComputeDownsampledBarWidth(chart, state.Layout, visibleIndices.Length)
            : ClampBarWidth(state.Layout.BarWidth, chart.MinBarWidth, chart.MaxBarWidth);
        double barLeft = GetSlotBarLeft(state.Layout, categoryIndex, stackWidth, state.IsXAxisInverted);
        if (point.X < barLeft || point.X > barLeft + stackWidth)
        {
            return -1;
        }

        bool is100 = chart.SeriesLayoutMode == ColumnSeriesLayoutMode.Stacked100;
        ReadOnlySpan<StackedBarInterval> intervals = state.GetStackedIntervals(categoryIndex, is100);
        for (int i = 0; i < intervals.Length; i++)
        {
            StackedBarInterval interval = intervals[i];
            if (interval.BottomY > interval.TopY && point.Y >= interval.TopY && point.Y <= interval.BottomY)
            {
                return interval.ItemIndex;
            }
        }

        return -1;
    }

    protected override Point? ResolveCrosshairPoint(
        ColumnChart chart,
        ChartRenderState state,
        IReadOnlyList<double> animatedValues,
        int hoveredItemIndex)
    {
        if (hoveredItemIndex < 0 || hoveredItemIndex >= state.Items.Count)
        {
            return null;
        }

        if (state.Items[hoveredItemIndex] is not ChartDataPipeline.SeriesDataPoint seriesPoint)
        {
            return base.ResolveCrosshairPoint(chart, state, animatedValues, hoveredItemIndex);
        }

        int categoryIndex = seriesPoint.PointIndex;
        if (categoryIndex < state.Layout.ViewportStartIndex ||
            categoryIndex >= state.Layout.ViewportStartIndex + state.Layout.ViewportCount)
        {
            return null;
        }

        if (!double.IsFinite(seriesPoint.Value))
        {
            return null;
        }

        if (chart.SeriesLayoutMode == ColumnSeriesLayoutMode.Grouped)
        {
            double val = hoveredItemIndex < animatedValues.Count && double.IsFinite(animatedValues[hoveredItemIndex])
                ? animatedValues[hoveredItemIndex]
                : seriesPoint.Value;
            if (!double.IsFinite(val))
            {
                return null;
            }

            int[] visibleSeries = state.VisibleSeriesOrder;
            int[] seriesToOrdinal = state.SeriesIndexToOrdinal;
            int ordinal = (uint)seriesPoint.SeriesIndex < (uint)seriesToOrdinal.Length
                ? seriesToOrdinal[seriesPoint.SeriesIndex]
                : -1;
            if (ordinal < 0)
            {
                return null;
            }

            int[]? visibleIndices = GetOrResolveColumnIndices(chart, state);
            (double subWidth, double gap, double actualGroupWidth) =
                ComputeGroupedGeometryForWidth(chart, state.Layout, visibleIndices?.Length ?? 0, visibleSeries.Length);
            double groupLeft = GetItemCenterX(state.Layout, categoryIndex, state.IsXAxisInverted) - (actualGroupWidth / 2.0);
            double x = groupLeft + (ordinal * (subWidth + gap)) + (subWidth / 2.0);
            ResolvedYAxis seriesAxis = state.ResolveYAxis(seriesPoint.YAxisKey);
            double y = seriesAxis.MapY(seriesAxis.ClampValue(val), state.Layout.Plot);
            return new Point(x, y);
        }

        bool is100 = chart.SeriesLayoutMode == ColumnSeriesLayoutMode.Stacked100;
        ResolvedYAxis primaryAxis = state.ResolveYAxis(null);
        if (!chart.IsAnimationRunning)
        {
            ReadOnlySpan<StackedBarInterval> intervals = state.GetStackedIntervals(categoryIndex, is100);
            for (int i = 0; i < intervals.Length; i++)
            {
                if (intervals[i].ItemIndex == hoveredItemIndex && double.IsFinite(intervals[i].CumulativeTopValue))
                {
                    double x = GetItemCenterX(state.Layout, categoryIndex, state.IsXAxisInverted);
                    double y = primaryAxis.MapY(primaryAxis.ClampValue(intervals[i].CumulativeTopValue), state.Layout.Plot);
                    return new Point(x, y);
                }
            }

            return null;
        }

        ReadOnlySpan<int> catItems = state.GetCategoryItemIndices(categoryIndex);
        double[]? absTotals = is100 ? state.GetCategoryAbsTotals(isStacked100: true) : null;
        double absTotal = absTotals != null && (uint)categoryIndex < (uint)absTotals.Length ? absTotals[categoryIndex] : 0;

        double posAccum = 0;
        double negAccum = 0;
        for (int i = 0; i < catItems.Length; i++)
        {
            int index = catItems[i];
            IChartDataPoint item = state.Items[index];
            if (!double.IsFinite(item.Value))
            {
                continue;
            }

            double rawVal = index < animatedValues.Count && double.IsFinite(animatedValues[index])
                ? animatedValues[index]
                : item.Value;
            double scaled = is100 && absTotal > 0 ? (rawVal / absTotal) * 100.0 : rawVal;
            double baseVal = scaled >= 0 ? posAccum : negAccum;
            double topVal = baseVal + scaled;
            if (scaled >= 0)
            {
                posAccum = topVal;
            }
            else
            {
                negAccum = topVal;
            }

            if (index == hoveredItemIndex)
            {
                double x = GetItemCenterX(state.Layout, categoryIndex, state.IsXAxisInverted);
                double y = primaryAxis.MapY(primaryAxis.ClampValue(topVal), state.Layout.Plot);
                return new Point(x, y);
            }
        }

        return null;
    }

    protected override void DrawInteractionOverlay(
        DrawingContext context,
        ColumnChart chart,
        ChartRenderState state,
        IReadOnlyList<double> animatedValues)
    {
        int start = state.Layout.ViewportStartIndex;
        int end = Math.Min(state.CategoryCount, start + state.Layout.ViewportCount);

        if (chart.HoverSlotBrush != null &&
            chart.HoveredCategoryIndex >= start &&
            chart.HoveredCategoryIndex < end)
        {
            double hoverLeft = state.IsXAxisInverted
                ? state.Layout.Plot.Right - ((chart.HoveredCategoryIndex - start + 1) * state.Layout.SlotWidth)
                : state.Layout.Plot.Left + ((chart.HoveredCategoryIndex - start) * state.Layout.SlotWidth);
            context.DrawRectangle(
                chart.HoverSlotBrush,
                null,
                new Rect(hoverLeft, state.Layout.Plot.Top, state.Layout.SlotWidth, state.Layout.Plot.Height));
        }

        base.DrawInteractionOverlay(context, chart, state, animatedValues);
    }

    protected override void DrawChartBackground(
        DrawingContext context,
        ColumnChart chart,
        ChartRenderState state)
    {
        int start = state.Layout.ViewportStartIndex;
        int end = Math.Min(state.CategoryCount, start + state.Layout.ViewportCount);
        if (end <= start)
        {
            return;
        }

        int[]? visibleIndices = GetOrResolveColumnIndices(chart, state);

        if (state.IsMultiSeries)
        {
            if (chart.ColumnBackgroundBrush == null)
            {
                return;
            }

            if (visibleIndices != null)
            {
                double downsampledWidth = ComputeDownsampledBarWidth(chart, state.Layout, visibleIndices.Length);
                for (int pos = 0; pos < visibleIndices.Length; pos++)
                {
                    double x = GetSlotBarLeft(state.Layout, visibleIndices[pos], downsampledWidth, state.IsXAxisInverted);
                    context.DrawRectangle(
                        chart.ColumnBackgroundBrush,
                        null,
                        new Rect(x, state.Layout.Plot.Top, downsampledWidth, state.Layout.Plot.Height));
                }

                return;
            }

            double trackWidth = ClampBarWidth(state.Layout.BarWidth, chart.MinBarWidth, chart.MaxBarWidth);
            for (int category = start; category < end; category++)
            {
                double x = GetSlotBarLeft(state.Layout, category, trackWidth, state.IsXAxisInverted);
                context.DrawRectangle(
                    chart.ColumnBackgroundBrush,
                    null,
                    new Rect(x, state.Layout.Plot.Top, trackWidth, state.Layout.Plot.Height));
            }

            return;
        }

        if (visibleIndices != null)
        {
            double downsampledWidth = ComputeDownsampledBarWidth(chart, state.Layout, visibleIndices.Length);
            for (int pos = 0; pos < visibleIndices.Length; pos++)
            {
                int itemIndex = visibleIndices[pos];
                IBrush? brush = state.Items[itemIndex].ColumnBackgroundBrush ?? chart.ColumnBackgroundBrush;
                if (brush == null)
                {
                    continue;
                }

                double x = GetSlotBarLeft(state.Layout, itemIndex, downsampledWidth, state.IsXAxisInverted);
                context.DrawRectangle(brush, null, new Rect(x, state.Layout.Plot.Top, downsampledWidth, state.Layout.Plot.Height));
            }

            return;
        }

        double barWidth = ClampBarWidth(state.Layout.BarWidth, chart.MinBarWidth, chart.MaxBarWidth);
        int singleEnd = Math.Min(end, state.Items.Count);
        for (int index = start; index < singleEnd; index++)
        {
            IBrush? brush = state.Items[index].ColumnBackgroundBrush ?? chart.ColumnBackgroundBrush;
            if (brush == null)
            {
                continue;
            }

            double x = GetSlotBarLeft(state.Layout, index, barWidth, state.IsXAxisInverted);
            context.DrawRectangle(
                brush,
                null,
                new Rect(x, state.Layout.Plot.Top, barWidth, state.Layout.Plot.Height));
        }
    }

    protected override void DrawSeries(
        DrawingContext context,
        ColumnChart chart,
        ChartRenderState state,
        IReadOnlyList<double> animatedValues)
    {
        if (state.IsMultiSeries)
        {
            DrawMultiSeries(context, chart, state, animatedValues);
            return;
        }

        ResolvedYAxis primaryAxis = state.ResolveYAxis(null);
        double primaryBaselineVal = primaryAxis.ScaleMode == ChartAxisScaleMode.Logarithmic
            ? primaryAxis.Scale.Minimum
            : primaryAxis.ClampValue(0);
        double baseline = primaryAxis.MapY(primaryBaselineVal, state.Layout.Plot);
        int[]? visibleIndices = GetOrResolveColumnIndices(chart, state);
        if (visibleIndices != null)
        {
            double dsBarWidth = ComputeDownsampledBarWidth(chart, state.Layout, visibleIndices.Length);
            using (context.PushClip(state.Layout.Plot))
            {
                for (int pos = 0; pos < visibleIndices.Length; pos++)
                {
                    int index = visibleIndices[pos];
                    DrawSingleBar(
                        context,
                        chart,
                        state,
                        animatedValues,
                        index,
                        index,
                        dsBarWidth,
                        baseline,
                        GetSlotBarLeft(state.Layout, index, dsBarWidth, state.IsXAxisInverted));
                }
            }

            return;
        }

        int start = state.Layout.ViewportStartIndex;
        int end = Math.Min(state.Items.Count, start + state.Layout.ViewportCount);
        double barWidth = ClampBarWidth(state.Layout.BarWidth, chart.MinBarWidth, chart.MaxBarWidth);

        using (context.PushClip(state.Layout.Plot))
        {
            for (int index = start; index < end; index++)
            {
                double x = GetSlotBarLeft(state.Layout, index, barWidth, state.IsXAxisInverted);
                DrawSingleBar(context, chart, state, animatedValues, index, index, barWidth, baseline, x);
            }
        }
    }

    private void DrawMultiSeries(
        DrawingContext context,
        ColumnChart chart,
        ChartRenderState state,
        IReadOnlyList<double> animatedValues)
    {
        int start = state.Layout.ViewportStartIndex;
        int end = Math.Min(state.CategoryCount, start + state.Layout.ViewportCount);
        if (end <= start)
        {
            return;
        }

        int[]? visibleIndices = GetOrResolveColumnIndices(chart, state);

        if (chart.SeriesLayoutMode == ColumnSeriesLayoutMode.Grouped)
        {
            int[] visibleSeries = state.VisibleSeriesOrder;
            int[] seriesToOrdinal = state.SeriesIndexToOrdinal;
            if (visibleSeries.Length == 0)
            {
                return;
            }

            (double subWidth, double gap, double actualGroupWidth) =
                ComputeGroupedGeometryForWidth(
                    chart,
                    state.Layout,
                    visibleIndices?.Length ?? 0,
                    visibleSeries.Length);
            double baseline = MapY(Math.Clamp(0, state.Scale.Minimum, state.Scale.Maximum), state);

            using (context.PushClip(state.Layout.Plot))
            {
                if (visibleIndices != null)
                {
                    for (int pos = 0; pos < visibleIndices.Length; pos++)
                    {
                        DrawGroupedCategory(
                            context,
                            chart,
                            state,
                            animatedValues,
                            visibleIndices[pos],
                            seriesToOrdinal,
                            subWidth,
                            gap,
                            actualGroupWidth,
                            baseline);
                    }
                }
                else
                {
                    for (int category = start; category < end; category++)
                    {
                        DrawGroupedCategory(
                            context,
                            chart,
                            state,
                            animatedValues,
                            category,
                            seriesToOrdinal,
                            subWidth,
                            gap,
                            actualGroupWidth,
                            baseline);
                    }
                }
            }

            return;
        }

        // Stacked or Stacked100
        double stackWidth = visibleIndices != null
            ? ComputeDownsampledBarWidth(chart, state.Layout, visibleIndices.Length)
            : ClampBarWidth(state.Layout.BarWidth, chart.MinBarWidth, chart.MaxBarWidth);
        bool is100 = chart.SeriesLayoutMode == ColumnSeriesLayoutMode.Stacked100;
        bool usePrecomputedIntervals = !chart.IsAnimationRunning;
        double[]? absTotals = !usePrecomputedIntervals && is100
            ? state.GetCategoryAbsTotals(isStacked100: true)
            : null;

        using (context.PushClip(state.Layout.Plot))
        {
            if (visibleIndices != null)
            {
                for (int pos = 0; pos < visibleIndices.Length; pos++)
                {
                    DrawStackedCategory(
                        context,
                        chart,
                        state,
                        animatedValues,
                        visibleIndices[pos],
                        stackWidth,
                        is100,
                        usePrecomputedIntervals,
                        absTotals);
                }
            }
            else
            {
                for (int category = start; category < end; category++)
                {
                    DrawStackedCategory(
                        context,
                        chart,
                        state,
                        animatedValues,
                        category,
                        stackWidth,
                        is100,
                        usePrecomputedIntervals,
                        absTotals);
                }
            }
        }
    }

    private void DrawGroupedCategory(
        DrawingContext context,
        ColumnChart chart,
        ChartRenderState state,
        IReadOnlyList<double> animatedValues,
        int category,
        int[] seriesToOrdinal,
        double subWidth,
        double gap,
        double actualGroupWidth,
        double baseline)
    {
        ReadOnlySpan<int> catItems = state.GetCategoryItemIndices(category);
        if (catItems.Length == 0)
        {
            return;
        }

        double groupLeft = GetItemCenterX(state.Layout, category, state.IsXAxisInverted) - (actualGroupWidth / 2.0);
        for (int i = 0; i < catItems.Length; i++)
        {
            int itemIndex = catItems[i];
            if (state.Items[itemIndex] is not ChartDataPipeline.SeriesDataPoint s)
            {
                continue;
            }

            int ordinal = (uint)s.SeriesIndex < (uint)seriesToOrdinal.Length
                ? seriesToOrdinal[s.SeriesIndex]
                : -1;
            if (ordinal < 0)
            {
                continue;
            }

            double x = groupLeft + (ordinal * (subWidth + gap));
            DrawSingleBar(context, chart, state, animatedValues, itemIndex, category, subWidth, baseline, x);
        }
    }

    private void DrawStackedCategory(
        DrawingContext context,
        ColumnChart chart,
        ChartRenderState state,
        IReadOnlyList<double> animatedValues,
        int category,
        double stackWidth,
        bool is100,
        bool usePrecomputedIntervals,
        double[]? absTotals)
    {
        double x = GetSlotBarLeft(state.Layout, category, stackWidth, state.IsXAxisInverted);

        if (usePrecomputedIntervals)
        {
            ReadOnlySpan<StackedBarInterval> intervals = state.GetStackedIntervals(category, is100);
            for (int i = 0; i < intervals.Length; i++)
            {
                StackedBarInterval interval = intervals[i];
                if (!double.IsFinite(interval.DisplayValue) || interval.ItemIndex >= animatedValues.Count)
                {
                    continue;
                }

                var rect = new Rect(x, interval.TopY, stackWidth, Math.Max(0, interval.BottomY - interval.TopY));
                DrawBarShapeAndSelection(
                    context,
                    chart,
                    state,
                    state.Items[interval.ItemIndex],
                    interval.ItemIndex,
                    rect,
                    interval.DisplayValue < 0,
                    interval.DisplayValue);
            }

            return;
        }

        ReadOnlySpan<int> catItems = state.GetCategoryItemIndices(category);
        double absTotal = absTotals != null && (uint)category < (uint)absTotals.Length ? absTotals[category] : 0;
        double posAccum = 0;
        double negAccum = 0;

        for (int i = 0; i < catItems.Length; i++)
        {
            int itemIndex = catItems[i];
            IChartDataPoint item = state.Items[itemIndex];
            if (!double.IsFinite(item.Value) || itemIndex >= animatedValues.Count)
            {
                continue;
            }

            double rawAnim = animatedValues[itemIndex];
            double val = is100 && absTotal > 0 ? (rawAnim / absTotal) * 100.0 : rawAnim;
            double baseVal = val >= 0 ? posAccum : negAccum;
            double topVal = baseVal + val;
            if (val >= 0)
            {
                posAccum = topVal;
            }
            else
            {
                negAccum = topVal;
            }

            ResolvedYAxis stackAxis = state.ResolveYAxis(null);
            double yBase = stackAxis.MapY(stackAxis.ClampValue(baseVal), state.Layout.Plot);
            double yTop = stackAxis.MapY(stackAxis.ClampValue(topVal), state.Layout.Plot);
            var rect = new Rect(x, Math.Min(yTop, yBase), stackWidth, Math.Abs(yTop - yBase));
            DrawBarShapeAndSelection(context, chart, state, item, itemIndex, rect, val < 0, val);
        }
    }

    private void DrawSingleBar(
        DrawingContext context,
        ColumnChart chart,
        ChartRenderState state,
        IReadOnlyList<double> animatedValues,
        int itemIndex,
        int categoryIndex,
        double barWidth,
        double baseline,
        double x)
    {
        IChartDataPoint item = state.Items[itemIndex];
        if (!double.IsFinite(item.Value) || itemIndex >= animatedValues.Count)
        {
            return;
        }

        double animatedVal = animatedValues[itemIndex];
        ResolvedYAxis axis = state.ResolveYAxis((item as ChartDataPipeline.SeriesDataPoint)?.YAxisKey);
        double effectiveBaseline = axis.ScaleMode == ChartAxisScaleMode.Logarithmic
            ? axis.MapY(axis.Scale.Minimum, state.Layout.Plot)
            : ReferenceEquals(axis, state.PrimaryYAxis)
                ? baseline
                : axis.MapY(axis.ClampValue(0), state.Layout.Plot);
        double valueY = axis.MapY(axis.ClampValue(animatedVal), state.Layout.Plot);
        var rect = new Rect(
            x,
            Math.Min(valueY, effectiveBaseline),
            barWidth,
            Math.Abs(valueY - effectiveBaseline));
        DrawBarShapeAndSelection(context, chart, state, item, itemIndex, rect, animatedVal < 0, animatedVal);
        _ = categoryIndex;
    }

    private void DrawBarShapeAndSelection(
        DrawingContext context,
        ColumnChart chart,
        ChartRenderState state,
        IChartDataPoint item,
        int itemIndex,
        Rect rect,
        bool isNegative,
        double displayValue)
    {
        bool isSelected = chart.SelectedIndex == itemIndex || ReferenceEquals(chart.SelectedItem, item);
        IBrush? seriesSelectedBrush = (item as ChartDataPipeline.SeriesDataPoint)?.SelectedBrush;
        IBrush barBrush = isSelected && (seriesSelectedBrush != null || chart.SelectedBarBrush != null)
            ? seriesSelectedBrush ?? chart.SelectedBarBrush!
            : ResolveBarBrush(chart, state, item);

        CornerRadius cornerRadius = (item as ChartDataPipeline.SeriesDataPoint)?.ColumnSeries?.CornerRadius ?? chart.BarCornerRadius;
        DrawRect(context, barBrush, null, rect, cornerRadius, isNegative);

        if (isSelected && chart.SelectionOverlayBrush != null)
        {
            DrawRect(context, chart.SelectionOverlayBrush, null, rect, cornerRadius, isNegative);
        }

        if (isSelected && chart.SelectionStrokeThickness > 0)
        {
            double strokeThickness = Math.Max(0, chart.SelectionStrokeThickness);
            double inset = Math.Min(strokeThickness / 2, Math.Min(rect.Width, rect.Height) / 2);
            Pen pen = GetOrCreateSelectionPen(chart.SelectionStrokeBrush, strokeThickness);
            DrawRect(context, null, pen, rect.Deflate(inset), cornerRadius, isNegative);
        }

        if (chart.ShowDataLabels)
        {
            DrawDataLabel(context, chart, state, rect, isNegative, displayValue);
        }
    }

    private void DrawDataLabel(
        DrawingContext context,
        ColumnChart chart,
        ChartRenderState state,
        Rect rect,
        bool isNegative,
        double value)
    {
        string textStr = chart.DataLabelFormatter?.Invoke(value) ?? ChartValueFormatter.Format(value);
        if (string.IsNullOrWhiteSpace(textStr))
        {
            return;
        }

        IBrush brush = chart.DataLabelBrush ?? chart.XAxisTextBrush;
        FormattedText text = FormatText(chart, textStr, chart.DataLabelFontSize, brush);
        double x = rect.Center.X - (text.Width / 2);
        double y = chart.DataLabelPosition switch
        {
            ColumnLabelPosition.Center => rect.Center.Y - (text.Height / 2),
            ColumnLabelPosition.InsideTop => isNegative
                ? Math.Max(rect.Top + 2, rect.Bottom - text.Height - 4)
                : Math.Min(rect.Bottom - text.Height - 2, rect.Top + 4),
            _ => isNegative
                ? Math.Min(state.Layout.Plot.Bottom - text.Height, rect.Bottom + 3)
                : Math.Max(state.Layout.Plot.Top, rect.Top - text.Height - 3),
        };
        context.DrawText(text, new Point(x, y));
    }

    private static void DrawRect(
        DrawingContext context,
        IBrush? fill,
        Pen? pen,
        Rect rect,
        CornerRadius cornerRadius,
        bool isNegative)
    {
        if (rect.Width <= 0 || rect.Height <= 0)
        {
            return;
        }

        if (cornerRadius == default)
        {
            context.DrawRectangle(fill, pen, rect);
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

        context.DrawRectangle(fill, pen, new RoundedRect(rect, tl, tr, br, bl));
    }

    internal int[]? GetOrResolveColumnIndices(ColumnChart chart, ChartRenderState state)
    {
        if (state.HasCachedColumnIndices)
        {
            return state.CachedColumnIndices;
        }

        int[]? resolved = ResolveColumnIndicesCore(chart, state);
        state.CachedColumnIndices = resolved;
        state.HasCachedColumnIndices = true;
        return resolved;
    }

    private int[]? ResolveColumnIndicesCore(ColumnChart chart, ChartRenderState state)
    {
        if (chart.DownsampleMode == ChartDownsampleMode.None || chart.DownsampleThreshold <= 0)
        {
            return null;
        }

        int start = state.Layout.ViewportStartIndex;
        int totalCategories = state.IsMultiSeries ? state.CategoryCount : state.Items.Count;
        int visibleCount = Math.Min(totalCategories - start, state.Layout.ViewportCount);
        if (visibleCount <= chart.DownsampleThreshold)
        {
            return null;
        }

        int targetCount;
        if (chart.MaxDisplayPoints > 0)
        {
            targetCount = Math.Max(3, chart.MaxDisplayPoints);
        }
        else
        {
            double density = 1.5;
            if (state.IsMultiSeries && chart.SeriesLayoutMode == ColumnSeriesLayoutMode.Grouped)
            {
                int seriesCount = Math.Max(1, state.VisibleSeriesOrder.Length);
                density = 1.5 / seriesCount;
            }

            targetCount = Math.Max(16, (int)Math.Ceiling(state.Layout.Plot.Width * density));
        }

        if (!ChartDownsampler.NeedsDownsampling(visibleCount, targetCount, chart.DownsampleMode))
        {
            return null;
        }

        ResolveColumnIndicesComputeCount++;

        if (_scratchDownsampleValues.Length < visibleCount)
        {
            _scratchDownsampleValues = new double[visibleCount];
        }

        if (!state.IsMultiSeries)
        {
            for (int index = 0; index < visibleCount; index++)
            {
                _scratchDownsampleValues[index] = state.Items[start + index].Value;
            }
        }
        else if (chart.SeriesLayoutMode == ColumnSeriesLayoutMode.Grouped)
        {
            for (int offset = 0; offset < visibleCount; offset++)
            {
                ReadOnlySpan<int> catItems = state.GetCategoryItemIndices(start + offset);
                double dominant = double.NaN;
                double maxAbs = -1;
                for (int i = 0; i < catItems.Length; i++)
                {
                    double val = state.Items[catItems[i]].Value;
                    if (!double.IsFinite(val))
                    {
                        continue;
                    }

                    double abs = Math.Abs(val);
                    if (abs > maxAbs)
                    {
                        maxAbs = abs;
                        dominant = val;
                    }
                }

                _scratchDownsampleValues[offset] = dominant;
            }
        }
        else
        {
            for (int offset = 0; offset < visibleCount; offset++)
            {
                ReadOnlySpan<int> catItems = state.GetCategoryItemIndices(start + offset);
                double posSum = 0;
                double negSum = 0;
                bool hasFinite = false;
                for (int i = 0; i < catItems.Length; i++)
                {
                    double val = state.Items[catItems[i]].Value;
                    if (!double.IsFinite(val))
                    {
                        continue;
                    }

                    hasFinite = true;
                    if (val >= 0)
                    {
                        posSum += val;
                    }
                    else
                    {
                        negSum += val;
                    }
                }

                _scratchDownsampleValues[offset] = hasFinite
                    ? (Math.Abs(negSum) > posSum ? negSum : posSum)
                    : double.NaN;
            }
        }

        int[] localIndices = ChartDownsampler.SelectIndices(
            new ArraySegment<double>(_scratchDownsampleValues, 0, visibleCount),
            targetCount,
            chart.DownsampleMode);
        for (int index = 0; index < localIndices.Length; index++)
        {
            localIndices[index] += start;
        }

        return localIndices;
    }

    private static int FindNearestRenderedCategory(ChartLayout layout, int[] visibleIndices, double targetX, bool isInverted = false)
    {
        int count = visibleIndices.Length;
        if (count == 0)
        {
            return -1;
        }

        int low = 0;
        int high = count;
        while (low < high)
        {
            int mid = low + ((high - low) / 2);
            double centerX = GetItemCenterX(layout, visibleIndices[mid], isInverted);
            bool moveRight = isInverted ? centerX > targetX : centerX < targetX;
            if (moveRight)
            {
                low = mid + 1;
            }
            else
            {
                high = mid;
            }
        }

        int bestIndex = -1;
        double bestDist = double.PositiveInfinity;
        if (low < count)
        {
            double dist = Math.Abs(GetItemCenterX(layout, visibleIndices[low], isInverted) - targetX);
            if (dist < bestDist)
            {
                bestDist = dist;
                bestIndex = visibleIndices[low];
            }
        }

        if (low > 0)
        {
            double dist = Math.Abs(GetItemCenterX(layout, visibleIndices[low - 1], isInverted) - targetX);
            if (dist < bestDist)
            {
                bestIndex = visibleIndices[low - 1];
            }
        }

        return bestIndex;
    }

    private static bool HasSeriesDataPoints(IReadOnlyList<IChartDataPoint> items)
    {
        for (int index = 0; index < items.Count; index++)
        {
            if (items[index] is ChartDataPipeline.SeriesDataPoint)
            {
                return true;
            }
        }

        return false;
    }

    private static (double Min, double Max) ResolveStacked100Bounds(IReadOnlyList<IChartDataPoint> items)
    {
        bool hasPositive = false;
        bool hasNegative = false;
        for (int index = 0; index < items.Count; index++)
        {
            double value = items[index].Value;
            if (!double.IsFinite(value))
            {
                continue;
            }

            if (value > 0)
            {
                hasPositive = true;
            }
            else if (value < 0)
            {
                hasNegative = true;
            }
        }

        double min = hasNegative ? -100.0 : 0.0;
        double max = hasPositive || !hasNegative ? 100.0 : 0.0;
        return (min, max);
    }

    private static double ComputeDownsampledBarWidth(ColumnChart chart, ChartLayout layout, int visibleBars)
    {
        double raw = visibleBars > 0
            ? (layout.Plot.Width / visibleBars) * Math.Clamp(chart.BarWidthRatio, 0.05, 1.0)
            : layout.BarWidth;
        return ClampBarWidth(raw, chart.MinBarWidth, chart.MaxBarWidth);
    }

    private static (double SubWidth, double Gap, double ActualGroupWidth) ComputeGroupedGeometryForWidth(
        ColumnChart chart,
        ChartLayout layout,
        int downsampledCount,
        int seriesCount)
    {
        int count = Math.Max(1, seriesCount);
        double minGroup = Math.Max(1.0, chart.MinBarWidth) * count;
        double maxGroup = double.IsFinite(chart.MaxBarWidth) ? chart.MaxBarWidth * count : double.PositiveInfinity;
        double rawBarWidth = downsampledCount > 0
            ? (layout.Plot.Width / downsampledCount) * Math.Clamp(chart.BarWidthRatio, 0.05, 1.0)
            : layout.BarWidth;
        double groupWidth = ClampBarWidth(rawBarWidth, minGroup, maxGroup);
        double spacingRatio = count > 1 ? Math.Clamp(chart.BarSpacingRatio, 0.0, 0.5) : 0.0;
        double totalGap = count > 1 ? groupWidth * spacingRatio : 0.0;
        double gap = count > 1 ? totalGap / (count - 1) : 0.0;
        double subWidth = Math.Max(0.5, (groupWidth - totalGap) / count);
        double actualGroupWidth = (subWidth * count) + (gap * (count - 1));
        return (subWidth, gap, actualGroupWidth);
    }

    private static double ClampBarWidth(double width, double minWidth, double maxWidth)
    {
        double min = double.IsFinite(minWidth) && minWidth > 0 ? minWidth : 1.0;
        double max = double.IsFinite(maxWidth) && maxWidth >= min ? maxWidth : double.PositiveInfinity;
        return Math.Clamp(width, min, max);
    }

    private static double GetSlotBarLeft(ChartLayout layout, int categoryIndex, double barWidth, bool isInverted = false) =>
        GetItemCenterX(layout, categoryIndex, isInverted) - (barWidth / 2);

    private static IBrush ResolveBarBrush(
        ColumnChart chart,
        ChartRenderState state,
        IChartDataPoint item)
    {
        if (item.Brush != null || !chart.ShowThresholds)
        {
            return item.Brush ?? (item as ChartDataPipeline.SeriesDataPoint)?.LineBrush ?? chart.DefaultBrush;
        }

        return ChartThresholdResolver.Resolve(
            item.Value,
            (item as ChartDataPipeline.SeriesDataPoint)?.LineBrush ?? chart.DefaultBrush,
            state.Thresholds,
            chart.ThresholdDirection);
    }

    private Pen GetOrCreateSelectionPen(IBrush brush, double thickness)
    {
        if (_cachedSelectionPen != null &&
            ReferenceEquals(_cachedSelectionBrush, brush) &&
            _cachedSelectionThickness.Equals(thickness))
        {
            return _cachedSelectionPen;
        }

        _cachedSelectionBrush = brush;
        _cachedSelectionThickness = thickness;
        _cachedSelectionPen = new Pen(brush, thickness);
        return _cachedSelectionPen;
    }
}
