using System.Collections;
using Avalonia;
using Avalonia.Media;
using Aviora.Core.Charts;
using SkiaSharp;

namespace Aviora.Controls;

internal sealed class LineChartRenderer : CartesianChartRenderer<LineChart>
{
    private const int MaxMarkerGeometryCacheEntries = 64;
    private const int MaxPointPenCacheEntries = 64;
    internal const int SkiaFastPathPointThreshold = 256;

    private readonly Dictionary<(ChartPointShape Shape, double Radius), StreamGeometry> _markerGeometryCache = [];
    private readonly Dictionary<(IBrush Brush, double Thickness), Pen> _pointPenCache = [];
    private HitSeries[]? _hitSeries;
    private ChartRenderState? _hitState;
    private LineSeriesSegments[]? _cachedSegments;
    private ChartRenderState? _cachedSegmentsState;
    private LineSeriesGeometry[]? _cachedGeometry;
    private ChartRenderState? _cachedGeometryState;
    private SkiaLineBatchSnapshot? _cachedSkiaSnapshot;
    private ChartRenderState? _cachedSkiaSnapshotState;
    private bool _cachedSkiaBatchesMarkers;
    private int _cachedSkiaSelectedIndex = -2;
    private IChartDataPoint? _cachedSkiaSelectedItem;

    // Persistent scratch buffers to eliminate per-frame allocations during animation and curve building.
    private List<(int ItemIndex, int PointIndex, double Value)>[] _scratchRawBySeries = [];
    private bool[] _scratchHasItems = [];
    private double[] _scratchDownsampleValues = [];
    private readonly List<(int ItemIndex, int PointIndex, double Value)> _scratchFiltered = [];
    private LineSeriesSegments[] _scratchAnimSeriesResult = [];
    private List<List<LinePoint>>[] _scratchAnimSegmentsBySeries = [];
    private readonly List<List<LinePoint>> _scratchAnimPointListPool = [];
    private int _scratchAnimPointListPoolCursor;
    private double[] _scratchMonotoneH = [];
    private double[] _scratchMonotoneD = [];
    private double[] _scratchMonotoneM = [];

    internal int MarkerGeometryCacheCount => _markerGeometryCache.Count;

    internal int PointPenCacheCount => _pointPenCache.Count;

    internal int SkiaFastPathRenderCount { get; private set; }

    public override void Invalidate(ChartInvalidationFlags flags)
    {
        base.Invalidate(flags);

        if ((flags & ChartInvalidationFlags.LayoutAndScale) != 0)
        {
            _hitSeries = null;
            _hitState = null;
        }

        if ((flags & (ChartInvalidationFlags.LayoutAndScale | ChartInvalidationFlags.SeriesGeometry)) != 0)
        {
            _cachedSegments = null;
            _cachedSegmentsState = null;
            _cachedGeometry = null;
            _cachedGeometryState = null;
            _cachedSkiaSnapshot = null;
            _cachedSkiaSnapshotState = null;
            _markerGeometryCache.Clear();
        }

        if ((flags & ChartInvalidationFlags.VisualOnly) != 0)
        {
            _cachedSkiaSnapshot = null;
            _cachedSkiaSnapshotState = null;
            _pointPenCache.Clear();
        }
        else if ((flags & ChartInvalidationFlags.SeriesGeometry) != 0 &&
                 (flags & ChartInvalidationFlags.LayoutAndScale) == 0)
        {
            _pointPenCache.Clear();
        }
    }

    protected override int ResolveCategoryCount(LineChart chart, IReadOnlyList<IChartDataPoint> items)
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

    public override int HitTest(LineChart chart, IReadOnlyList<IChartDataPoint> items, Point point)
    {
        ChartRenderState state = EnsureState(chart, items);
        const double hitTolerance = 24;
        Rect plot = state.Layout.Plot;
        var hitBounds = new Rect(
            plot.X - hitTolerance,
            plot.Y - hitTolerance,
            plot.Width + (hitTolerance * 2),
            plot.Height + (hitTolerance * 2));
        if (!hitBounds.Contains(point) || state.CategoryCount == 0)
        {
            return -1;
        }

        EnsureHitSeries(state);
        int nearestIndex = -1;
        double nearestDistanceSquared = double.PositiveInfinity;
        for (int sIdx = 0; sIdx < _hitSeries!.Length; sIdx++)
        {
            HitPoint[] points = _hitSeries[sIdx].Points;
            if (points.Length == 0)
            {
                continue;
            }

            int insertion = LowerBound(points, point.X);
            int start = Math.Max(0, insertion - 1);
            int end = Math.Min(points.Length - 1, insertion + 1);
            for (int index = start; index <= end; index++)
            {
                HitPoint candidate = points[index];
                double candidateDistanceSquared = DistanceToPointSquared(candidate.Position, point);
                Consider(candidate.Index, candidateDistanceSquared);
                if (index > 0)
                {
                    HitPoint previous = points[index - 1];
                    double previousDistanceSquared = DistanceToPointSquared(previous.Position, point);
                    Consider(
                        previousDistanceSquared <= candidateDistanceSquared ? previous.Index : candidate.Index,
                        DistanceToSegmentSquared(point, previous.Position, candidate.Position));
                }
            }
        }

        return nearestIndex;

        void Consider(int index, double distanceSquared)
        {
            if (distanceSquared < nearestDistanceSquared)
            {
                nearestIndex = index;
                nearestDistanceSquared = distanceSquared;
            }
        }
    }

    protected override void DrawInteractionOverlay(
        DrawingContext context,
        LineChart chart,
        ChartRenderState state,
        IReadOnlyList<double> animatedValues)
    {
        DrawHoverPointHighlight(context, chart, state, animatedValues);
        base.DrawInteractionOverlay(context, chart, state, animatedValues);
    }

    private void DrawHoverPointHighlight(
        DrawingContext context,
        LineChart chart,
        ChartRenderState state,
        IReadOnlyList<double> animatedValues)
    {
        int hoveredItemIndex = chart.HoveredItemIndex;
        if (hoveredItemIndex < 0 || hoveredItemIndex >= state.Items.Count)
        {
            return;
        }

        bool hasHoverHalo = chart.HoverHaloBrush != null;
        bool hasHoverRadius = double.IsFinite(chart.HoverPointRadius) && chart.HoverPointRadius > 0;
        if (!hasHoverHalo && !hasHoverRadius)
        {
            return;
        }

        IChartDataPoint item = state.Items[hoveredItemIndex];
        if (!double.IsFinite(item.Value))
        {
            return;
        }

        int pointIndex = GetPointIndex(item, hoveredItemIndex);
        int viewStart = state.Layout.ViewportStartIndex;
        int viewEnd = viewStart + state.Layout.ViewportCount - 1;
        if (pointIndex < viewStart || pointIndex > viewEnd)
        {
            return;
        }

        double val = hoveredItemIndex < animatedValues.Count && double.IsFinite(animatedValues[hoveredItemIndex])
            ? animatedValues[hoveredItemIndex]
            : item.Value;
        if (!double.IsFinite(val))
        {
            return;
        }

        LineChartSeries? seriesDef = (item as ChartDataPipeline.SeriesDataPoint)?.LineSeries;
        ResolvedYAxis axis = state.ResolveYAxis(seriesDef?.YAxisKey);
        var pos = new Point(
            GetItemCenterX(state.Layout, pointIndex, state.IsXAxisInverted),
            axis.MapY(axis.ClampValue(val), state.Layout.Plot));
        if (!state.Layout.Plot.Contains(pos) &&
            (pos.X < state.Layout.Plot.Left - 1 || pos.X > state.Layout.Plot.Right + 1))
        {
            return;
        }

        double basePointRadius = NormalizeNonNegative(seriesDef?.PointRadius ?? chart.PointRadius);
        ChartPointShape pointShape = seriesDef?.PointShape ?? chart.PointShape;
        IBrush? pointStrokeBrush = seriesDef?.PointStrokeBrush ?? chart.PointStrokeBrush;
        double pointStrokeThickness = NormalizeNonNegative(seriesDef?.PointStrokeThickness ?? chart.PointStrokeThickness);
        IBrush lineBrush = seriesDef?.LineBrush ?? seriesDef?.Brush ?? chart.LineBrush;
        IBrush? pointBrush = seriesDef?.PointBrush ?? chart.PointBrush;

        bool isSelected = chart.SelectedIndex == hoveredItemIndex || ReferenceEquals(chart.SelectedItem, item);
        bool hasSelectedRadius = isSelected &&
                                 double.IsFinite(chart.SelectedPointRadius) &&
                                 chart.SelectedPointRadius > 0;
        bool hasSelectedBrush = isSelected && chart.SelectedPointBrush != null;

        double radius = hasSelectedRadius
            ? chart.SelectedPointRadius
            : hasHoverRadius
                ? chart.HoverPointRadius
                : basePointRadius;
        if (radius <= 0)
        {
            return;
        }

        if (hasHoverHalo)
        {
            context.DrawEllipse(chart.HoverHaloBrush!, null, pos, radius * 2.1, radius * 2.1);
        }

        IBrush brush = hasSelectedBrush
            ? chart.SelectedPointBrush!
            : ResolvePointBrush(chart, state, pointBrush, lineBrush, item);
        Pen? pen = GetPointStrokePen(pointStrokeBrush, pointStrokeThickness);
        DrawMarker(context, pointShape, brush, pen, pos, radius);
    }

    protected override void DrawSeries(
        DrawingContext context,
        LineChart chart,
        ChartRenderState state,
        IReadOnlyList<double> animatedValues)
    {
        LineSeriesSegments[] series = GetSegments(chart, state, animatedValues);
        ResolvedYAxis primaryAxis = state.ResolveYAxis(null);
        double primaryBaselineVal = primaryAxis.ScaleMode == ChartAxisScaleMode.Logarithmic
            ? primaryAxis.Scale.Minimum
            : primaryAxis.ClampValue(0);
        double baseline = primaryAxis.MapY(primaryBaselineVal, state.Layout.Plot);

        int totalSegmentPoints = CountSegmentPoints(series);
        if (state.YAxes.Count <= 1 &&
            totalSegmentPoints >= SkiaFastPathPointThreshold &&
            CanUseSkiaFastPath(series))
        {
            bool batchMarkersInSkia = CanBatchMarkersInSkia(chart, state, series);
            SkiaLineBatchSnapshot snapshot = GetOrCreateSkiaSnapshot(
                chart,
                state,
                series,
                baseline,
                batchMarkersInSkia);
            context.Custom(new SkiaLineSeriesDrawOperation(snapshot));
            SkiaFastPathRenderCount++;

            if (batchMarkersInSkia)
            {
                if (chart.ShowDataLabels)
                {
                    DrawDataLabelsOnly(context, chart, state, series);
                }
            }
            else
            {
                DrawPoints(context, chart, state, series);
            }

            return;
        }

        bool needsGeometry = false;
        for (int i = 0; i < series.Length; i++)
        {
            LineSeriesSegments current = series[i];
            if (current.HasItems && (current.LineThickness > 0 || current.AreaFillBrush != null))
            {
                needsGeometry = true;
                break;
            }
        }

        LineSeriesGeometry[]? geometries = needsGeometry
            ? GetGeometries(chart, state, series, baseline)
            : null;

        using (context.PushClip(state.Layout.Plot))
        {
            for (int seriesIndex = 0; seriesIndex < series.Length; seriesIndex++)
            {
                LineSeriesSegments current = series[seriesIndex];
                if (!current.HasItems)
                {
                    continue;
                }

                LineSeriesGeometry? geometry = geometries?[seriesIndex];
                if (current.AreaFillBrush != null && geometry != null)
                {
                    for (int i = 0; i < geometry.Areas.Length; i++)
                    {
                        context.DrawGeometry(current.AreaFillBrush, null, geometry.Areas[i]);
                    }
                }

                if (current.LineThickness > 0 && geometry != null && geometry.LinePen != null)
                {
                    for (int i = 0; i < geometry.Lines.Length; i++)
                    {
                        context.DrawGeometry(null, geometry.LinePen, geometry.Lines[i]);
                    }
                }
            }
        }

        DrawPoints(context, chart, state, series);
    }

    private void EnsureHitSeries(ChartRenderState state)
    {
        if (_hitState == state && _hitSeries != null)
        {
            return;
        }

        int viewStart = state.Layout.ViewportStartIndex;
        int viewEnd = viewStart + state.Layout.ViewportCount - 1;

        // O(M) fast path: reuse already-ordered projected/downsampled segments directly without sorting.
        if (_cachedSegmentsState == state && _cachedSegments != null)
        {
            LineSeriesSegments[] cached = _cachedSegments;
            var hitFromSegments = new HitSeries[cached.Length];
            for (int seriesIndex = 0; seriesIndex < cached.Length; seriesIndex++)
            {
                List<List<LinePoint>> segments = cached[seriesIndex].Segments;
                int count = 0;
                for (int segIdx = 0; segIdx < segments.Count; segIdx++)
                {
                    List<LinePoint> seg = segments[segIdx];
                    for (int i = 0; i < seg.Count; i++)
                    {
                        int ptIdx = seg[i].PointIndex;
                        if (ptIdx >= viewStart && ptIdx <= viewEnd)
                        {
                            count++;
                        }
                    }
                }

                if (count == 0)
                {
                    hitFromSegments[seriesIndex] = new HitSeries([]);
                    continue;
                }

                var points = new HitPoint[count];
                int write = 0;
                int lastPointIndex = int.MinValue;
                bool needsSort = false;

                for (int segIdx = 0; segIdx < segments.Count; segIdx++)
                {
                    List<LinePoint> seg = segments[segIdx];
                    for (int i = 0; i < seg.Count; i++)
                    {
                        LinePoint lp = seg[i];
                        if (lp.PointIndex < viewStart || lp.PointIndex > viewEnd)
                        {
                            continue;
                        }

                        if (lp.PointIndex < lastPointIndex)
                        {
                            needsSort = true;
                        }

                        lastPointIndex = lp.PointIndex;
                        points[write++] = new HitPoint(lp.Index, lp.PointIndex, lp.Position);
                    }
                }

                if (needsSort)
                {
                    Array.Sort(points, static (left, right) => left.PointIndex.CompareTo(right.PointIndex));
                }

                hitFromSegments[seriesIndex] = new HitSeries(points);
            }

            _hitSeries = hitFromSegments;
            _hitState = state;
            return;
        }

        // Single-pass O(N) build directly from state.Items; skips O(N log N) sort when already ordered.
        int seriesCount = GetSeriesCount(state.Items);
        var pointsBySeries = new List<HitPoint>?[seriesCount];
        var lastPointIndexBySeries = new int[seriesCount];
        var needsSortBySeries = new bool[seriesCount];
        Array.Fill(lastPointIndexBySeries, int.MinValue);

        for (int index = 0; index < state.Items.Count; index++)
        {
            IChartDataPoint item = state.Items[index];
            if (!double.IsFinite(item.Value))
            {
                continue;
            }

            int pointIndex = GetPointIndex(item, index);
            if (pointIndex < viewStart || pointIndex > viewEnd)
            {
                continue;
            }

            int seriesIndex = GetSeriesIndex(item, seriesCount);
            if (pointIndex < lastPointIndexBySeries[seriesIndex])
            {
                needsSortBySeries[seriesIndex] = true;
            }

            lastPointIndexBySeries[seriesIndex] = pointIndex;
            ResolvedYAxis hitAxis = state.ResolveYAxis((item as ChartDataPipeline.SeriesDataPoint)?.YAxisKey);
            (pointsBySeries[seriesIndex] ??= []).Add(new HitPoint(
                index,
                pointIndex,
                new Point(
                    GetItemCenterX(state.Layout, pointIndex, state.IsXAxisInverted),
                    hitAxis.MapY(hitAxis.ClampValue(item.Value), state.Layout.Plot))));
        }

        var result = new HitSeries[seriesCount];
        for (int index = 0; index < seriesCount; index++)
        {
            List<HitPoint>? points = pointsBySeries[index];
            if (points == null)
            {
                result[index] = new HitSeries([]);
                continue;
            }

            if (needsSortBySeries[index])
            {
                points.Sort(static (left, right) => left.PointIndex.CompareTo(right.PointIndex));
            }

            result[index] = new HitSeries(points.ToArray());
        }

        _hitSeries = result;
        _hitState = state;
    }

    private LineSeriesSegments[] GetSegments(
        LineChart chart,
        ChartRenderState state,
        IReadOnlyList<double> animatedValues)
    {
        bool isAnimating = chart.IsAnimationRunning;
        if (!isAnimating && _cachedSegmentsState == state && _cachedSegments != null)
        {
            return _cachedSegments;
        }

        int seriesCount = Math.Max(GetSeriesCount(state.Items), state.SeriesMeta.Count);
        int viewStart = state.Layout.ViewportStartIndex;
        int viewEnd = viewStart + state.Layout.ViewportCount - 1;
        bool isZoomed = viewStart > 0 || state.Layout.ViewportCount < state.CategoryCount;
        int sliceMin = isZoomed ? Math.Max(0, viewStart - 1) : 0;
        int sliceMax = isZoomed ? Math.Min(state.CategoryCount - 1, viewEnd + 1) : state.CategoryCount - 1;

        EnsureSegmentScratchCapacity(seriesCount);
        for (int i = 0; i < seriesCount; i++)
        {
            _scratchRawBySeries[i].Clear();
            _scratchHasItems[i] = false;
        }

        for (int index = 0; index < state.Items.Count; index++)
        {
            IChartDataPoint item = state.Items[index];
            int seriesIndex = GetSeriesIndex(item, seriesCount);
            _scratchHasItems[seriesIndex] = true;

            int pointIndex = GetPointIndex(item, index);
            if (pointIndex < sliceMin || pointIndex > sliceMax)
            {
                continue;
            }

            double val = index < animatedValues.Count && double.IsFinite(item.Value)
                ? animatedValues[index]
                : double.NaN;
            _scratchRawBySeries[seriesIndex].Add((index, pointIndex, val));
        }

        LineSeriesSegments[] result;
        if (isAnimating)
        {
            EnsureAnimSegmentScratchCapacity(seriesCount);
            _scratchAnimPointListPoolCursor = 0;
            result = _scratchAnimSeriesResult.Length == seriesCount
                ? _scratchAnimSeriesResult
                : _scratchAnimSeriesResult = new LineSeriesSegments[seriesCount];
        }
        else
        {
            result = new LineSeriesSegments[seriesCount];
        }

        for (int seriesIndex = 0; seriesIndex < seriesCount; seriesIndex++)
        {
            LineChartSeries? seriesDef = ResolveSeriesDefinition(state.SeriesMeta, seriesIndex);
            ResolvedYAxis seriesAxis = state.ResolveYAxis(seriesDef?.YAxisKey);
            double seriesBaselineVal = seriesAxis.ScaleMode == ChartAxisScaleMode.Logarithmic
                ? seriesAxis.Scale.Minimum
                : seriesAxis.ClampValue(0);
            double seriesBaseline = seriesAxis.MapY(seriesBaselineVal, state.Layout.Plot);

            IBrush lineBrush = seriesDef?.LineBrush ?? seriesDef?.Brush ?? chart.LineBrush;
            IBrush? areaBrush = seriesDef?.AreaFillBrush ?? chart.AreaFillBrush;
            double lineThickness = NormalizeNonNegative(seriesDef?.LineThickness ?? chart.LineThickness);
            IReadOnlyList<double>? dashArray = seriesDef?.StrokeDashArray ?? chart.LineDashArray;
            LineInterpolationMode interpolation = seriesDef?.InterpolationMode ?? chart.InterpolationMode;
            bool showPoints = seriesDef?.ShowPoints ?? chart.ShowPoints;
            double pointRadius = NormalizeNonNegative(seriesDef?.PointRadius ?? chart.PointRadius);
            ChartPointShape pointShape = seriesDef?.PointShape ?? chart.PointShape;
            IBrush? pointBrush = seriesDef?.PointBrush ?? chart.PointBrush;
            IBrush? pointStrokeBrush = seriesDef?.PointStrokeBrush ?? chart.PointStrokeBrush;
            double pointStrokeThickness = NormalizeNonNegative(seriesDef?.PointStrokeThickness ?? chart.PointStrokeThickness);

            List<(int ItemIndex, int PointIndex, double Value)> raw = _scratchRawBySeries[seriesIndex];
            List<List<LinePoint>> segments;
            if (isAnimating)
            {
                segments = _scratchAnimSegmentsBySeries[seriesIndex];
                segments.Clear();
            }
            else
            {
                segments = [];
            }

            if (raw.Count > 0)
            {
                List<(int ItemIndex, int PointIndex, double Value)> pointsToBuild = raw;

                if (chart.DownsampleMode != ChartDownsampleMode.None &&
                    chart.DownsampleThreshold > 0 &&
                    raw.Count > chart.DownsampleThreshold)
                {
                    int targetCount = chart.MaxDisplayPoints > 0
                        ? Math.Max(3, chart.MaxDisplayPoints)
                        : Math.Max(16, (int)Math.Ceiling(state.Layout.Plot.Width * 2.0));
                    if (ChartDownsampler.NeedsDownsampling(raw.Count, targetCount, chart.DownsampleMode))
                    {
                        if (_scratchDownsampleValues.Length < raw.Count)
                        {
                            _scratchDownsampleValues = new double[raw.Count];
                        }

                        for (int i = 0; i < raw.Count; i++)
                        {
                            _scratchDownsampleValues[i] = raw[i].Value;
                        }

                        int[] picked = ChartDownsampler.SelectIndices(
                            new ArraySegment<double>(_scratchDownsampleValues, 0, raw.Count),
                            targetCount,
                            chart.DownsampleMode);
                        _scratchFiltered.Clear();
                        if (_scratchFiltered.Capacity < picked.Length)
                        {
                            _scratchFiltered.Capacity = picked.Length;
                        }

                        for (int i = 0; i < picked.Length; i++)
                        {
                            _scratchFiltered.Add(raw[picked[i]]);
                        }

                        pointsToBuild = _scratchFiltered;
                    }
                }

                List<LinePoint>? current = null;
                for (int i = 0; i < pointsToBuild.Count; i++)
                {
                    var entry = pointsToBuild[i];
                    if (!double.IsFinite(entry.Value))
                    {
                        current = null;
                        continue;
                    }

                    if (current == null)
                    {
                        current = isAnimating ? RentAnimPointList() : [];
                        segments.Add(current);
                    }

                    double clamped = seriesAxis.ClampValue(entry.Value);
                    current.Add(new LinePoint(
                        entry.ItemIndex,
                        entry.PointIndex,
                        entry.Value,
                        new Point(GetItemCenterX(state.Layout, entry.PointIndex, state.IsXAxisInverted), seriesAxis.MapY(clamped, state.Layout.Plot))));
                }
            }

            result[seriesIndex] = new LineSeriesSegments(
                lineBrush,
                areaBrush,
                lineThickness,
                dashArray,
                interpolation,
                showPoints,
                pointRadius,
                pointShape,
                pointBrush,
                pointStrokeBrush,
                pointStrokeThickness,
                segments,
                _scratchHasItems[seriesIndex],
                seriesBaseline);
        }

        if (!isAnimating)
        {
            _cachedSegments = result;
            _cachedSegmentsState = state;
            // Invalidate any pre-render hit series if downsampling changed the projected point set.
            if (_hitState == state)
            {
                _hitState = null;
                _hitSeries = null;
            }
        }

        return result;
    }

    private LineSeriesGeometry[] GetGeometries(
        LineChart chart,
        ChartRenderState state,
        LineSeriesSegments[] series,
        double baseline)
    {
        if (!chart.IsAnimationRunning && _cachedGeometryState == state && _cachedGeometry != null)
        {
            return _cachedGeometry;
        }

        double tension = chart.LineTension;
        PenLineCap lineCap = chart.LineCap;
        var result = new LineSeriesGeometry[series.Length];
        for (int seriesIndex = 0; seriesIndex < series.Length; seriesIndex++)
        {
            LineSeriesSegments current = series[seriesIndex];
            var lines = new List<StreamGeometry>(current.Segments.Count);
            var areas = new List<StreamGeometry>(current.AreaFillBrush != null ? current.Segments.Count : 0);
            for (int segIdx = 0; segIdx < current.Segments.Count; segIdx++)
            {
                List<LinePoint> segment = current.Segments[segIdx];
                if (segment.Count > 1 && current.LineThickness > 0)
                {
                    lines.Add(BuildGeometry(segment, current.InterpolationMode, tension, isArea: false, baseline));
                }

                if (current.AreaFillBrush != null && segment.Count > 0)
                {
                    areas.Add(BuildGeometry(segment, current.InterpolationMode, tension, isArea: true, current.Baseline));
                }
            }

            Pen? pen = null;
            if (current.LineThickness > 0)
            {
                DashStyle? dash = current.DashArray is { Count: > 0 }
                    ? new DashStyle(current.DashArray, 0)
                    : null;
                pen = new Pen(current.LineBrush, current.LineThickness, dash, lineCap);
            }

            result[seriesIndex] = new LineSeriesGeometry(lines.ToArray(), areas.ToArray(), pen);
        }

        if (!chart.IsAnimationRunning)
        {
            _cachedGeometry = result;
            _cachedGeometryState = state;
        }

        return result;
    }

    private void DrawPoints(
        DrawingContext context,
        LineChart chart,
        ChartRenderState state,
        IReadOnlyList<LineSeriesSegments> series)
    {
        bool anySeriesShowsPoints = false;
        for (int i = 0; i < series.Count; i++)
        {
            if (series[i].ShowPoints)
            {
                anySeriesShowsPoints = true;
                break;
            }
        }

        if (!anySeriesShowsPoints && chart.SelectedIndex < 0 && chart.SelectedItem == null && !chart.ShowDataLabels)
        {
            return;
        }

        for (int seriesIndex = 0; seriesIndex < series.Count; seriesIndex++)
        {
            LineSeriesSegments current = series[seriesIndex];
            Pen? pen = GetPointStrokePen(current.PointStrokeBrush, current.PointStrokeThickness);

            for (int segIdx = 0; segIdx < current.Segments.Count; segIdx++)
            {
                List<LinePoint> segment = current.Segments[segIdx];
                for (int ptIdx = 0; ptIdx < segment.Count; ptIdx++)
                {
                    LinePoint point = segment[ptIdx];
                    if (!state.Layout.Plot.Contains(point.Position) &&
                        (point.Position.X < state.Layout.Plot.Left - 1 || point.Position.X > state.Layout.Plot.Right + 1))
                    {
                        continue;
                    }

                    IChartDataPoint item = state.Items[point.Index];
                    bool isSelected = chart.SelectedIndex == point.Index || ReferenceEquals(chart.SelectedItem, item);

                    bool hasSelectedRadius = isSelected &&
                                             double.IsFinite(chart.SelectedPointRadius) &&
                                             chart.SelectedPointRadius > 0;
                    bool hasSelectedBrush = isSelected && chart.SelectedPointBrush != null;

                    if (current.ShowPoints || hasSelectedRadius || hasSelectedBrush)
                    {
                        double radius = hasSelectedRadius
                            ? chart.SelectedPointRadius
                            : current.PointRadius;

                        if (radius > 0)
                        {
                            IBrush brush = hasSelectedBrush
                                ? chart.SelectedPointBrush!
                                : ResolvePointBrush(chart, state, current.PointBrush, current.LineBrush, item);
                            DrawMarker(context, current.PointShape, brush, pen, point.Position, radius);
                        }
                    }

                    if (chart.ShowDataLabels)
                    {
                        DrawDataLabel(context, chart, state, current.PointRadius, point);
                    }
                }
            }
        }
    }

    private void DrawDataLabelsOnly(
        DrawingContext context,
        LineChart chart,
        ChartRenderState state,
        IReadOnlyList<LineSeriesSegments> series)
    {
        for (int seriesIndex = 0; seriesIndex < series.Count; seriesIndex++)
        {
            LineSeriesSegments current = series[seriesIndex];
            for (int segIdx = 0; segIdx < current.Segments.Count; segIdx++)
            {
                List<LinePoint> segment = current.Segments[segIdx];
                for (int ptIdx = 0; ptIdx < segment.Count; ptIdx++)
                {
                    LinePoint point = segment[ptIdx];
                    if (!state.Layout.Plot.Contains(point.Position) &&
                        (point.Position.X < state.Layout.Plot.Left - 1 || point.Position.X > state.Layout.Plot.Right + 1))
                    {
                        continue;
                    }

                    DrawDataLabel(context, chart, state, current.PointRadius, point);
                }
            }
        }
    }

    private void DrawDataLabel(
        DrawingContext context,
        LineChart chart,
        ChartRenderState state,
        double pointRadius,
        LinePoint point)
    {
        string textStr = chart.DataLabelFormatter?.Invoke(point.Value) ??
                         ChartValueFormatter.Format(point.Value);
        if (string.IsNullOrWhiteSpace(textStr))
        {
            return;
        }

        IBrush labelBrush = chart.DataLabelBrush ?? chart.XAxisTextBrush;
        FormattedText text = FormatText(chart, textStr, chart.DataLabelFontSize, labelBrush);
        double x = Math.Clamp(
            point.Position.X - (text.Width / 2),
            state.Layout.Plot.Left,
            Math.Max(state.Layout.Plot.Left, state.Layout.Plot.Right - text.Width));
        double y = Math.Max(state.Layout.Plot.Top, point.Position.Y - pointRadius - text.Height - 3);
        context.DrawText(text, new Point(x, y));
    }

    private Pen? GetPointStrokePen(IBrush? strokeBrush, double strokeThickness)
    {
        if (strokeBrush == null || !double.IsFinite(strokeThickness) || strokeThickness <= 0)
        {
            return null;
        }

        var key = (strokeBrush, strokeThickness);
        if (_pointPenCache.TryGetValue(key, out Pen? cached))
        {
            return cached;
        }

        if (_pointPenCache.Count >= MaxPointPenCacheEntries)
        {
            _pointPenCache.Clear();
        }

        var pen = new Pen(strokeBrush, strokeThickness);
        _pointPenCache[key] = pen;
        return pen;
    }

    private void DrawMarker(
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
            context.DrawRectangle(
                brush,
                pen,
                new Rect(center.X - radius, center.Y - radius, radius * 2, radius * 2));
            return;
        }

        StreamGeometry geometry = GetOrCreateMarkerGeometry(shape, radius);
        using (context.PushTransform(Matrix.CreateTranslation(center.X, center.Y)))
        {
            context.DrawGeometry(brush, pen, geometry);
        }
    }

    private StreamGeometry GetOrCreateMarkerGeometry(ChartPointShape shape, double radius)
    {
        var key = (shape, Math.Round(radius, 2));
        if (_markerGeometryCache.TryGetValue(key, out StreamGeometry? cached))
        {
            return cached;
        }

        var geometry = new StreamGeometry();
        using (StreamGeometryContext gc = geometry.Open())
        {
            double r = key.Item2;
            if (shape == ChartPointShape.Diamond)
            {
                double d = r * 1.18;
                gc.BeginFigure(new Point(0, -d), true);
                gc.LineTo(new Point(d, 0));
                gc.LineTo(new Point(0, d));
                gc.LineTo(new Point(-d, 0));
                gc.EndFigure(true);
            }
            else
            {
                double h = r * 1.25;
                double w = r * 1.15;
                gc.BeginFigure(new Point(0, -h), true);
                gc.LineTo(new Point(w, h * 0.8));
                gc.LineTo(new Point(-w, h * 0.8));
                gc.EndFigure(true);
            }
        }

        if (_markerGeometryCache.Count >= MaxMarkerGeometryCacheEntries)
        {
            _markerGeometryCache.Clear();
        }

        _markerGeometryCache[key] = geometry;
        return geometry;
    }

    private static IBrush ResolvePointBrush(
        LineChart chart,
        ChartRenderState state,
        IBrush? seriesPointBrush,
        IBrush seriesLineBrush,
        IChartDataPoint item)
    {
        if (item.Brush != null)
        {
            return item.Brush;
        }

        IBrush defaultBrush = (item as ChartDataPipeline.SeriesDataPoint)?.PointBrush ??
                              seriesPointBrush ??
                              (item as ChartDataPipeline.SeriesDataPoint)?.LineBrush ??
                              seriesLineBrush;
        return chart.ShowThresholds
            ? ChartThresholdResolver.Resolve(
                item.Value,
                defaultBrush,
                state.Thresholds,
                chart.ThresholdDirection)
            : defaultBrush;
    }

    private StreamGeometry BuildGeometry(
        IReadOnlyList<LinePoint> segment,
        LineInterpolationMode interpolationMode,
        double lineTension,
        bool isArea,
        double baseline)
    {
        var geometry = new StreamGeometry();
        using StreamGeometryContext geometryContext = geometry.Open();
        Point first = segment[0].Position;
        if (isArea)
        {
            geometryContext.BeginFigure(new Point(first.X, baseline), true);
            geometryContext.LineTo(first, true);
        }
        else
        {
            geometryContext.BeginFigure(first, false);
        }

        AppendPath(geometryContext, segment, interpolationMode, lineTension);
        if (isArea)
        {
            Point last = segment[^1].Position;
            geometryContext.LineTo(new Point(last.X, baseline), true);
        }

        geometryContext.EndFigure(isArea);
        return geometry;
    }

    private void AppendPath(
        StreamGeometryContext context,
        IReadOnlyList<LinePoint> points,
        LineInterpolationMode interpolationMode,
        double lineTension)
    {
        int n = points.Count;
        if (n < 2)
        {
            return;
        }

        if (interpolationMode == LineInterpolationMode.MonotoneSmooth)
        {
            int segmentCount = n - 1;
            EnsureMonotoneScratchCapacity(n);
            ComputeMonotoneSlopes(points, _scratchMonotoneH, _scratchMonotoneD, _scratchMonotoneM);
            for (int k = 0; k < segmentCount; k++)
            {
                Point p0 = points[k].Position;
                Point p1 = points[k + 1].Position;
                double dx3 = _scratchMonotoneH[k] / 3.0;
                var firstControl = new Point(p0.X + dx3, p0.Y + (_scratchMonotoneM[k] * dx3));
                var secondControl = new Point(p1.X - dx3, p1.Y - (_scratchMonotoneM[k + 1] * dx3));
                context.CubicBezierTo(firstControl, secondControl, p1, true);
            }

            return;
        }

        double tensionFactor = (1.0 / 6.0) * Math.Clamp(lineTension, 0.0, 2.0);
        for (int index = 0; index < n - 1; index++)
        {
            Point current = points[index].Position;
            Point next = points[index + 1].Position;

            switch (interpolationMode)
            {
                case LineInterpolationMode.Linear:
                    context.LineTo(next, true);
                    break;
                case LineInterpolationMode.StepBefore:
                    context.LineTo(new Point(current.X, next.Y), true);
                    context.LineTo(next, true);
                    break;
                case LineInterpolationMode.StepAfter:
                    context.LineTo(new Point(next.X, current.Y), true);
                    context.LineTo(next, true);
                    break;
                case LineInterpolationMode.StepMiddle:
                    double midX = (current.X + next.X) / 2.0;
                    context.LineTo(new Point(midX, current.Y), true);
                    context.LineTo(new Point(midX, next.Y), true);
                    context.LineTo(next, true);
                    break;
                default:
                    Point previous = index > 0 ? points[index - 1].Position : current;
                    Point following = index + 2 < n ? points[index + 2].Position : next;
                    (Point firstControl, Point secondControl) =
                        GetBezierControls(previous, current, next, following, tensionFactor);
                    context.CubicBezierTo(firstControl, secondControl, next, true);
                    break;
            }
        }
    }

    internal static (Point First, Point Second) GetBezierControls(
        Point previous,
        Point current,
        Point next,
        Point following) =>
        GetBezierControls(previous, current, next, following, 1.0 / 6.0);

    internal static (Point First, Point Second) GetBezierControls(
        Point previous,
        Point current,
        Point next,
        Point following,
        double tension)
    {
        var first = new Point(
            current.X + ((next.X - previous.X) * tension),
            current.Y + ((next.Y - previous.Y) * tension));
        var second = new Point(
            next.X - ((following.X - current.X) * tension),
            next.Y - ((following.Y - current.Y) * tension));
        return (first, second);
    }

    internal static (Point First, Point Second)[] ComputeMonotoneBezierControls(IReadOnlyList<Point> points)
    {
        int n = points.Count;
        if (n < 2)
        {
            return [];
        }

        int segmentCount = n - 1;
        var h = new double[segmentCount];
        var d = new double[segmentCount];
        var m = new double[n];
        ComputeMonotoneSlopes(points, h, d, m);

        var controls = new (Point First, Point Second)[segmentCount];
        for (int k = 0; k < segmentCount; k++)
        {
            double dx3 = h[k] / 3.0;
            controls[k] = (
                new Point(points[k].X + dx3, points[k].Y + (m[k] * dx3)),
                new Point(points[k + 1].X - dx3, points[k + 1].Y - (m[k + 1] * dx3)));
        }

        return controls;
    }

    internal static void ComputeMonotoneSlopes(IReadOnlyList<Point> points, double[] h, double[] d, double[] m)
    {
        int n = points.Count;
        int segmentCount = n - 1;
        for (int k = 0; k < segmentCount; k++)
        {
            h[k] = Math.Max(1e-6, points[k + 1].X - points[k].X);
            d[k] = (points[k + 1].Y - points[k].Y) / h[k];
        }

        FinalizeMonotoneSlopes(n, h, d, m);
    }

    internal static void ComputeMonotoneSlopes(SKPoint[] points, double[] h, double[] d, double[] m)
    {
        int n = points.Length;
        int segmentCount = n - 1;
        for (int k = 0; k < segmentCount; k++)
        {
            h[k] = Math.Max(1e-6, points[k + 1].X - points[k].X);
            d[k] = (points[k + 1].Y - points[k].Y) / h[k];
        }

        FinalizeMonotoneSlopes(n, h, d, m);
    }

    private static void ComputeMonotoneSlopes(IReadOnlyList<LinePoint> points, double[] h, double[] d, double[] m)
    {
        int n = points.Count;
        int segmentCount = n - 1;
        for (int k = 0; k < segmentCount; k++)
        {
            Point p0 = points[k].Position;
            Point p1 = points[k + 1].Position;
            h[k] = Math.Max(1e-6, p1.X - p0.X);
            d[k] = (p1.Y - p0.Y) / h[k];
        }

        FinalizeMonotoneSlopes(n, h, d, m);
    }

    private static void FinalizeMonotoneSlopes(int n, double[] h, double[] d, double[] m)
    {
        int segmentCount = n - 1;
        m[0] = d[0];
        m[n - 1] = d[segmentCount - 1];

        for (int k = 1; k < n - 1; k++)
        {
            if (d[k - 1] * d[k] <= 0)
            {
                m[k] = 0;
            }
            else
            {
                double w1 = (2 * h[k]) + h[k - 1];
                double w2 = h[k] + (2 * h[k - 1]);
                m[k] = (w1 + w2) / ((w1 / d[k - 1]) + (w2 / d[k]));
            }
        }

        for (int k = 0; k < segmentCount; k++)
        {
            if (Math.Abs(d[k]) <= 1e-12)
            {
                m[k] = 0;
                m[k + 1] = 0;
                continue;
            }

            double alpha = m[k] / d[k];
            double beta = m[k + 1] / d[k];
            double mag = (alpha * alpha) + (beta * beta);
            if (mag > 9.0)
            {
                double tau = 3.0 / Math.Sqrt(mag);
                m[k] = tau * alpha * d[k];
                m[k + 1] = tau * beta * d[k];
            }
        }
    }

    private SkiaLineBatchSnapshot GetOrCreateSkiaSnapshot(
        LineChart chart,
        ChartRenderState state,
        LineSeriesSegments[] series,
        double baseline,
        bool batchMarkersInSkia)
    {
        if (!chart.IsAnimationRunning &&
            _cachedSkiaSnapshot != null &&
            _cachedSkiaSnapshotState == state &&
            _cachedSkiaBatchesMarkers == batchMarkersInSkia &&
            _cachedSkiaSelectedIndex == chart.SelectedIndex &&
            ReferenceEquals(_cachedSkiaSelectedItem, chart.SelectedItem))
        {
            return _cachedSkiaSnapshot;
        }

        var seriesSnapshots = new SkiaSeriesSnapshot[series.Length];
        double selectedRadius = double.IsFinite(chart.SelectedPointRadius) && chart.SelectedPointRadius > 0
            ? chart.SelectedPointRadius
            : 0;
        bool hasSelection = chart.SelectedIndex >= 0 || chart.SelectedItem != null;

        for (int sIdx = 0; sIdx < series.Length; sIdx++)
        {
            LineSeriesSegments current = series[sIdx];
            if (!current.HasItems || current.Segments.Count == 0)
            {
                seriesSnapshots[sIdx] = new SkiaSeriesSnapshot(
                    [],
                    current.InterpolationMode,
                    false,
                    SKColors.Transparent,
                    Colors.Transparent,
                    0,
                    SKColors.Transparent,
                    Colors.Transparent,
                    null,
                    false,
                    current.PointShape,
                    0,
                    true,
                    SKColors.Transparent,
                    Colors.Transparent,
                    null,
                    null,
                    null,
                    false,
                    SKColors.Transparent,
                    Colors.Transparent,
                    0);
                continue;
            }

            var skSegments = new SKPoint[current.Segments.Count][];
            for (int segIdx = 0; segIdx < current.Segments.Count; segIdx++)
            {
                List<LinePoint> seg = current.Segments[segIdx];
                var pts = new SKPoint[seg.Count];
                for (int i = 0; i < seg.Count; i++)
                {
                    Point p = seg[i].Position;
                    pts[i] = new SKPoint((float)p.X, (float)p.Y);
                }

                skSegments[segIdx] = pts;
            }

            bool hasArea = current.AreaFillBrush is ISolidColorBrush areaSolid;
            (SKColor areaSk, Color areaAv) = hasArea
                ? ToColors((ISolidColorBrush)current.AreaFillBrush!)
                : (SKColors.Transparent, Colors.Transparent);

            float lineThickness = (float)current.LineThickness;
            (SKColor lineSk, Color lineAv) = lineThickness > 0 && current.LineBrush is ISolidColorBrush lineSolid
                ? ToColors(lineSolid)
                : (SKColors.Transparent, Colors.Transparent);

            float[]? dashArray = null;
            if (lineThickness > 0 && current.DashArray is { Count: > 0 } dashes)
            {
                dashArray = new float[dashes.Count];
                for (int i = 0; i < dashes.Count; i++)
                {
                    dashArray[i] = (float)dashes[i];
                }
            }

            bool drawSeriesMarkers = batchMarkersInSkia &&
                                     (current.ShowPoints || (hasSelection && (selectedRadius > 0 || chart.SelectedPointBrush != null)));
            bool hasPointStroke = drawSeriesMarkers &&
                                  current.PointStrokeBrush is ISolidColorBrush strokeSolid &&
                                  current.PointStrokeThickness > 0;
            (SKColor strokeSk, Color strokeAv) = hasPointStroke
                ? ToColors((ISolidColorBrush)current.PointStrokeBrush!)
                : (SKColors.Transparent, Colors.Transparent);
            float strokeThickness = hasPointStroke ? (float)current.PointStrokeThickness : 0f;

            bool uniformColor = true;
            SKColor uniformSk = SKColors.Transparent;
            Color uniformAv = Colors.Transparent;
            SKColor[][]? pointSkColors = null;
            Color[][]? pointAvColors = null;
            float[][]? pointRadii = null;

            if (drawSeriesMarkers)
            {
                bool needsPerPointColors = chart.ShowThresholds || (hasSelection && chart.SelectedPointBrush != null);
                if (!needsPerPointColors)
                {
                    for (int segIdx = 0; segIdx < current.Segments.Count && !needsPerPointColors; segIdx++)
                    {
                        List<LinePoint> seg = current.Segments[segIdx];
                        for (int i = 0; i < seg.Count; i++)
                        {
                            if (state.Items[seg[i].Index].Brush != null)
                            {
                                needsPerPointColors = true;
                                break;
                            }
                        }
                    }
                }

                bool needsPerPointRadii = hasSelection && (selectedRadius > 0 || !current.ShowPoints);
                if (!needsPerPointColors)
                {
                    IBrush baseBrush = current.PointBrush ?? current.LineBrush;
                    (uniformSk, uniformAv) = ToColors((ISolidColorBrush)baseBrush);
                }
                else
                {
                    uniformColor = false;
                    pointSkColors = new SKColor[current.Segments.Count][];
                    pointAvColors = new Color[current.Segments.Count][];
                    for (int segIdx = 0; segIdx < current.Segments.Count; segIdx++)
                    {
                        List<LinePoint> seg = current.Segments[segIdx];
                        var skCols = new SKColor[seg.Count];
                        var avCols = new Color[seg.Count];
                        for (int i = 0; i < seg.Count; i++)
                        {
                            LinePoint lp = seg[i];
                            IChartDataPoint item = state.Items[lp.Index];
                            bool isSelected = chart.SelectedIndex == lp.Index || ReferenceEquals(chart.SelectedItem, item);
                            IBrush b = isSelected && chart.SelectedPointBrush != null
                                ? chart.SelectedPointBrush
                                : ResolvePointBrush(chart, state, current.PointBrush, current.LineBrush, item);
                            (skCols[i], avCols[i]) = ToColors((ISolidColorBrush)b);
                        }

                        pointSkColors[segIdx] = skCols;
                        pointAvColors[segIdx] = avCols;
                    }
                }

                if (needsPerPointRadii)
                {
                    pointRadii = new float[current.Segments.Count][];
                    for (int segIdx = 0; segIdx < current.Segments.Count; segIdx++)
                    {
                        List<LinePoint> seg = current.Segments[segIdx];
                        var radii = new float[seg.Count];
                        for (int i = 0; i < seg.Count; i++)
                        {
                            LinePoint lp = seg[i];
                            IChartDataPoint item = state.Items[lp.Index];
                            bool isSelected = chart.SelectedIndex == lp.Index || ReferenceEquals(chart.SelectedItem, item);
                            if (isSelected && selectedRadius > 0)
                            {
                                radii[i] = (float)selectedRadius;
                            }
                            else if (current.ShowPoints || (isSelected && chart.SelectedPointBrush != null))
                            {
                                radii[i] = (float)current.PointRadius;
                            }
                            else
                            {
                                radii[i] = 0f;
                            }
                        }

                        pointRadii[segIdx] = radii;
                    }
                }
            }

            seriesSnapshots[sIdx] = new SkiaSeriesSnapshot(
                skSegments,
                current.InterpolationMode,
                hasArea,
                areaSk,
                areaAv,
                lineThickness,
                lineSk,
                lineAv,
                dashArray,
                drawSeriesMarkers,
                current.PointShape,
                (float)current.PointRadius,
                uniformColor,
                uniformSk,
                uniformAv,
                pointSkColors,
                pointAvColors,
                pointRadii,
                hasPointStroke,
                strokeSk,
                strokeAv,
                strokeThickness);
        }

        var snapshot = new SkiaLineBatchSnapshot(
            state.Layout.Plot,
            new Rect(chart.Bounds.Size),
            (float)baseline,
            chart.LineTension,
            chart.LineCap,
            seriesSnapshots);

        if (!chart.IsAnimationRunning)
        {
            _cachedSkiaSnapshot = snapshot;
            _cachedSkiaSnapshotState = state;
            _cachedSkiaBatchesMarkers = batchMarkersInSkia;
            _cachedSkiaSelectedIndex = chart.SelectedIndex;
            _cachedSkiaSelectedItem = chart.SelectedItem;
        }

        return snapshot;
    }

    private static int CountSegmentPoints(LineSeriesSegments[] series)
    {
        int total = 0;
        for (int sIdx = 0; sIdx < series.Length; sIdx++)
        {
            List<List<LinePoint>> segments = series[sIdx].Segments;
            for (int segIdx = 0; segIdx < segments.Count; segIdx++)
            {
                total += segments[segIdx].Count;
            }
        }

        return total;
    }

    private static bool CanUseSkiaFastPath(LineSeriesSegments[] series)
    {
        for (int sIdx = 0; sIdx < series.Length; sIdx++)
        {
            LineSeriesSegments current = series[sIdx];
            if (!current.HasItems)
            {
                continue;
            }

            if (current.LineThickness > 0 && !IsSimpleSolidBrush(current.LineBrush))
            {
                return false;
            }

            if (current.AreaFillBrush != null && !IsSimpleSolidBrush(current.AreaFillBrush))
            {
                return false;
            }
        }

        return true;
    }

    private static bool CanBatchMarkersInSkia(
        LineChart chart,
        ChartRenderState state,
        LineSeriesSegments[] series)
    {
        if (chart.SelectedPointBrush != null && !IsSimpleSolidBrush(chart.SelectedPointBrush))
        {
            return false;
        }

        if (chart.ShowThresholds)
        {
            for (int i = 0; i < state.Thresholds.Count; i++)
            {
                if (state.Thresholds[i] is { } t && !IsSimpleSolidBrush(t.Brush))
                {
                    return false;
                }
            }
        }

        for (int sIdx = 0; sIdx < series.Length; sIdx++)
        {
            LineSeriesSegments current = series[sIdx];
            if (!current.HasItems)
            {
                continue;
            }

            if (current.PointStrokeBrush != null && current.PointStrokeThickness > 0 && !IsSimpleSolidBrush(current.PointStrokeBrush))
            {
                return false;
            }

            IBrush defaultBrush = current.PointBrush ?? current.LineBrush;
            if (!IsSimpleSolidBrush(defaultBrush))
            {
                return false;
            }

            for (int segIdx = 0; segIdx < current.Segments.Count; segIdx++)
            {
                List<LinePoint> seg = current.Segments[segIdx];
                for (int i = 0; i < seg.Count; i++)
                {
                    IBrush? itemBrush = state.Items[seg[i].Index].Brush;
                    if (itemBrush != null && !IsSimpleSolidBrush(itemBrush))
                    {
                        return false;
                    }
                }
            }
        }

        return true;
    }

    private static bool IsSimpleSolidBrush(IBrush? brush) =>
        brush is ISolidColorBrush solid && solid.Transform == null;

    private static (SKColor Sk, Color Avalonia) ToColors(ISolidColorBrush brush)
    {
        Color c = brush.Color;
        double opacity = double.IsFinite(brush.Opacity) ? Math.Clamp(brush.Opacity, 0.0, 1.0) : 1.0;
        byte a = (byte)Math.Clamp((int)Math.Round(c.A * opacity), 0, 255);
        return (new SKColor(c.R, c.G, c.B, a), Color.FromArgb(a, c.R, c.G, c.B));
    }

    private void EnsureSegmentScratchCapacity(int seriesCount)
    {
        if (_scratchRawBySeries.Length < seriesCount)
        {
            int oldLen = _scratchRawBySeries.Length;
            Array.Resize(ref _scratchRawBySeries, seriesCount);
            for (int i = oldLen; i < seriesCount; i++)
            {
                _scratchRawBySeries[i] = [];
            }
        }

        if (_scratchHasItems.Length < seriesCount)
        {
            _scratchHasItems = new bool[seriesCount];
        }
    }

    private void EnsureAnimSegmentScratchCapacity(int seriesCount)
    {
        if (_scratchAnimSegmentsBySeries.Length < seriesCount)
        {
            int oldLen = _scratchAnimSegmentsBySeries.Length;
            Array.Resize(ref _scratchAnimSegmentsBySeries, seriesCount);
            for (int i = oldLen; i < seriesCount; i++)
            {
                _scratchAnimSegmentsBySeries[i] = [];
            }
        }
    }

    private List<LinePoint> RentAnimPointList()
    {
        if (_scratchAnimPointListPoolCursor < _scratchAnimPointListPool.Count)
        {
            List<LinePoint> reused = _scratchAnimPointListPool[_scratchAnimPointListPoolCursor++];
            reused.Clear();
            return reused;
        }

        var created = new List<LinePoint>();
        _scratchAnimPointListPool.Add(created);
        _scratchAnimPointListPoolCursor++;
        return created;
    }

    private void EnsureMonotoneScratchCapacity(int pointCount)
    {
        int segmentCount = pointCount - 1;
        if (_scratchMonotoneH.Length < segmentCount)
        {
            _scratchMonotoneH = new double[segmentCount];
            _scratchMonotoneD = new double[segmentCount];
        }

        if (_scratchMonotoneM.Length < pointCount)
        {
            _scratchMonotoneM = new double[pointCount];
        }
    }

    private static LineChartSeries? ResolveSeriesDefinition(
        IReadOnlyList<ChartDataPipeline.ChartSeriesMeta> metas,
        int seriesIndex)
    {
        if (seriesIndex < metas.Count && metas[seriesIndex].SeriesIndex == seriesIndex)
        {
            return metas[seriesIndex].LineSeries;
        }

        for (int i = 0; i < metas.Count; i++)
        {
            if (metas[i].SeriesIndex == seriesIndex)
            {
                return metas[i].LineSeries;
            }
        }

        return null;
    }

    private static double DistanceToPointSquared(Point first, Point second)
    {
        double dx = first.X - second.X;
        double dy = first.Y - second.Y;
        return (dx * dx) + (dy * dy);
    }

    private static double DistanceToSegmentSquared(Point point, Point start, Point end)
    {
        double dx = end.X - start.X;
        double dy = end.Y - start.Y;
        double lengthSquared = (dx * dx) + (dy * dy);
        if (lengthSquared <= double.Epsilon)
        {
            return DistanceToPointSquared(point, start);
        }

        double projection = Math.Clamp((((point.X - start.X) * dx) + ((point.Y - start.Y) * dy)) / lengthSquared, 0, 1);
        double closestX = start.X + (projection * dx);
        double closestY = start.Y + (projection * dy);
        return DistanceToPointSquared(point, new Point(closestX, closestY));
    }

    private static int LowerBound(IReadOnlyList<HitPoint> points, double x)
    {
        int low = 0;
        int high = points.Count;
        while (low < high)
        {
            int middle = low + ((high - low) / 2);
            if (points[middle].Position.X < x)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low;
    }

    private static int GetSeriesCount(IReadOnlyList<IChartDataPoint> items)
    {
        int count = 1;
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i] is ChartDataPipeline.SeriesDataPoint series)
            {
                count = Math.Max(count, series.SeriesIndex + 1);
            }
        }

        return count;
    }

    private static int GetSeriesIndex(IChartDataPoint item, int seriesCount) =>
        item is ChartDataPipeline.SeriesDataPoint series
            ? Math.Clamp(series.SeriesIndex, 0, seriesCount - 1)
            : 0;

    private static int GetPointIndex(IChartDataPoint item, int fallback) =>
        item is ChartDataPipeline.SeriesDataPoint series ? series.PointIndex : fallback;

    private static double NormalizeNonNegative(double value) =>
        double.IsFinite(value) && value > 0 ? value : 0;

    private readonly record struct HitPoint(int Index, int PointIndex, Point Position);
    private readonly record struct HitSeries(HitPoint[] Points);
    private readonly record struct LinePoint(int Index, int PointIndex, double Value, Point Position);

    private sealed record LineSeriesSegments(
        IBrush LineBrush,
        IBrush? AreaFillBrush,
        double LineThickness,
        IReadOnlyList<double>? DashArray,
        LineInterpolationMode InterpolationMode,
        bool ShowPoints,
        double PointRadius,
        ChartPointShape PointShape,
        IBrush? PointBrush,
        IBrush? PointStrokeBrush,
        double PointStrokeThickness,
        List<List<LinePoint>> Segments,
        bool HasItems,
        double Baseline);

    private sealed record LineSeriesGeometry(StreamGeometry[] Lines, StreamGeometry[] Areas, Pen? LinePen);
}
