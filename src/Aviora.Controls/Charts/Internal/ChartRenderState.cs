using Avalonia;
using Avalonia.Media;
using Aviora.Core.Charts;

namespace Aviora.Controls;

internal sealed record ResolvedYAxis(
    ChartAxis? Axis,
    string? Key,
    ChartAxisPosition Position,
    ChartAxisScale Scale,
    ChartAxisScaleMode ScaleMode,
    bool IsInverted,
    bool IsVisible,
    IReadOnlyList<string> Labels,
    double ReservedWidth,
    double LabelAreaWidth,
    double TitleThickness)
{
    public double MapY(double value, Rect plot) =>
        ChartLayoutCalculator.MapY(value, plot, Scale, ScaleMode, IsInverted);

    public double UnmapY(double screenY, Rect plot) =>
        ChartLayoutCalculator.UnmapY(screenY, plot, Scale, ScaleMode, IsInverted);

    public double ClampValue(double value) =>
        ChartLayoutCalculator.ClampToScale(value, Scale, ScaleMode);
}

internal sealed record LegendHitItem(
    int SeriesIndex,
    string Title,
    IBrush Brush,
    bool IsVisible,
    ChartSeries? Series,
    Rect Bounds,
    FormattedText Text,
    Point TextPosition,
    Rect SwatchRect);

internal readonly record struct StackedBarInterval(
    int ItemIndex,
    double TopY,
    double BottomY,
    double DisplayValue,
    double CumulativeTopValue);

internal sealed class ChartRenderState
{
    private bool _categoryIndexBuilt;
    private int[]? _categoryOffsets;
    private int[]? _categoryItemIndices;
    private int[] _visibleSeriesOrder = [];
    private int[] _seriesIndexToOrdinal = [];
    private bool _stackedIntervalsBuilt;
    private bool _stackedIntervalsAre100;
    private StackedBarInterval[]? _stackedIntervals;
    private double[]? _categoryAbsTotals;

    public required IReadOnlyList<IChartDataPoint> Items { get; init; }

    public required int CategoryCount { get; init; }

    public required IReadOnlyList<ChartThreshold> Thresholds { get; init; }

    public required ChartLayout Layout { get; init; }

    public required ChartAxisScale Scale { get; init; }

    public required IReadOnlyList<string> YAxisLabels { get; init; }

    public required IReadOnlyList<string> XAxisLabels { get; init; }

    public IReadOnlyList<string> ExplicitXAxisLabels { get; init; } = [];

    public IReadOnlyList<ResolvedYAxis> YAxes { get; init; } = [];

    public ResolvedYAxis? PrimaryYAxis { get; init; }

    public bool IsXAxisInverted { get; init; }

    public bool IsMultiSeries { get; init; }

    public IReadOnlyList<ChartDataPipeline.ChartSeriesMeta> SeriesMeta { get; init; } = [];

    public IReadOnlyList<LegendHitItem> LegendItems { get; init; } = [];

    public double LegendTopHeight { get; init; }

    public double LegendBottomHeight { get; init; }

    public int GridLineCount => Math.Max(2, YAxisLabels.Count);

    internal bool HasCachedColumnIndices { get; set; }

    internal int[]? CachedColumnIndices { get; set; }

    internal ResolvedYAxis ResolveYAxis(string? yAxisKey)
    {
        if (!string.IsNullOrEmpty(yAxisKey))
        {
            for (int i = 0; i < YAxes.Count; i++)
            {
                if (string.Equals(YAxes[i].Key, yAxisKey, StringComparison.Ordinal))
                {
                    return YAxes[i];
                }
            }
        }

        if (PrimaryYAxis != null)
        {
            return PrimaryYAxis;
        }

        if (YAxes.Count > 0)
        {
            return YAxes[0];
        }

        return new ResolvedYAxis(
            null,
            null,
            ChartAxisPosition.Left,
            Scale,
            ChartAxisScaleMode.Linear,
            IsInverted: false,
            IsVisible: true,
            YAxisLabels,
            Layout.LeftAxisWidth,
            Layout.LeftAxisWidth,
            0);
    }

    internal int[] VisibleSeriesOrder
    {
        get
        {
            EnsureCategoryIndex();
            return _visibleSeriesOrder;
        }
    }

    internal int[] SeriesIndexToOrdinal
    {
        get
        {
            EnsureCategoryIndex();
            return _seriesIndexToOrdinal;
        }
    }

    internal double[]? GetCategoryAbsTotals(bool isStacked100)
    {
        EnsureStackedIntervals(isStacked100);
        return _categoryAbsTotals;
    }

    internal ReadOnlySpan<int> GetCategoryItemIndices(int categoryIndex)
    {
        EnsureCategoryIndex();
        if ((uint)categoryIndex >= (uint)CategoryCount || _categoryOffsets == null || _categoryItemIndices == null)
        {
            return ReadOnlySpan<int>.Empty;
        }

        int start = _categoryOffsets[categoryIndex];
        int count = _categoryOffsets[categoryIndex + 1] - start;
        return count > 0 ? _categoryItemIndices.AsSpan(start, count) : ReadOnlySpan<int>.Empty;
    }

    internal ReadOnlySpan<StackedBarInterval> GetStackedIntervals(int categoryIndex, bool isStacked100)
    {
        EnsureStackedIntervals(isStacked100);
        if ((uint)categoryIndex >= (uint)CategoryCount || _categoryOffsets == null || _stackedIntervals == null)
        {
            return ReadOnlySpan<StackedBarInterval>.Empty;
        }

        int start = _categoryOffsets[categoryIndex];
        int count = _categoryOffsets[categoryIndex + 1] - start;
        return count > 0 ? _stackedIntervals.AsSpan(start, count) : ReadOnlySpan<StackedBarInterval>.Empty;
    }

    internal void EnsureCategoryIndex()
    {
        if (_categoryIndexBuilt)
        {
            return;
        }

        _categoryIndexBuilt = true;
        if (!IsMultiSeries || CategoryCount <= 0 || Items.Count == 0)
        {
            _categoryOffsets = [];
            _categoryItemIndices = [];
            _visibleSeriesOrder = [];
            _seriesIndexToOrdinal = [];
            return;
        }

        var offsets = new int[CategoryCount + 1];
        int totalIndexed = 0;
        int maxSeriesIndex = -1;

        for (int index = 0; index < Items.Count; index++)
        {
            if (Items[index] is not ChartDataPipeline.SeriesDataPoint seriesPoint)
            {
                continue;
            }

            if (seriesPoint.SeriesIndex > maxSeriesIndex)
            {
                maxSeriesIndex = seriesPoint.SeriesIndex;
            }

            if ((uint)seriesPoint.PointIndex < (uint)CategoryCount)
            {
                offsets[seriesPoint.PointIndex + 1]++;
                totalIndexed++;
            }
        }

        for (int category = 1; category <= CategoryCount; category++)
        {
            offsets[category] += offsets[category - 1];
        }

        var writeCursors = new int[CategoryCount];
        Array.Copy(offsets, writeCursors, CategoryCount);
        var itemIndices = new int[totalIndexed];
        bool[]? seriesSeen = maxSeriesIndex >= 0 ? new bool[maxSeriesIndex + 1] : null;

        for (int index = 0; index < Items.Count; index++)
        {
            if (Items[index] is not ChartDataPipeline.SeriesDataPoint seriesPoint)
            {
                continue;
            }

            if (seriesSeen != null && (uint)seriesPoint.SeriesIndex < (uint)seriesSeen.Length)
            {
                seriesSeen[seriesPoint.SeriesIndex] = true;
            }

            if ((uint)seriesPoint.PointIndex < (uint)CategoryCount)
            {
                itemIndices[writeCursors[seriesPoint.PointIndex]++] = index;
            }
        }

        _categoryOffsets = offsets;
        _categoryItemIndices = itemIndices;

        if (seriesSeen == null)
        {
            _visibleSeriesOrder = [];
            _seriesIndexToOrdinal = [];
            return;
        }

        int visibleCount = 0;
        for (int s = 0; s < seriesSeen.Length; s++)
        {
            if (seriesSeen[s])
            {
                visibleCount++;
            }
        }

        var visibleOrder = new int[visibleCount];
        var seriesToOrdinal = new int[seriesSeen.Length];
        int ordinal = 0;
        for (int s = 0; s < seriesSeen.Length; s++)
        {
            if (seriesSeen[s])
            {
                visibleOrder[ordinal] = s;
                seriesToOrdinal[s] = ordinal;
                ordinal++;
            }
            else
            {
                seriesToOrdinal[s] = -1;
            }
        }

        _visibleSeriesOrder = visibleOrder;
        _seriesIndexToOrdinal = seriesToOrdinal;
    }

    internal void EnsureStackedIntervals(bool isStacked100)
    {
        if (_stackedIntervalsBuilt && _stackedIntervalsAre100 == isStacked100)
        {
            return;
        }

        EnsureCategoryIndex();
        _stackedIntervalsBuilt = true;
        _stackedIntervalsAre100 = isStacked100;

        if (_categoryOffsets == null || _categoryItemIndices == null || _categoryItemIndices.Length == 0 || CategoryCount <= 0)
        {
            _stackedIntervals = [];
            _categoryAbsTotals = isStacked100 ? new double[Math.Max(0, CategoryCount)] : null;
            return;
        }

        var intervals = new StackedBarInterval[_categoryItemIndices.Length];
        double[]? absTotals = isStacked100 ? new double[CategoryCount] : null;
        Rect plot = Layout.Plot;
        ResolvedYAxis primaryAxis = ResolveYAxis(null);

        for (int category = 0; category < CategoryCount; category++)
        {
            int start = _categoryOffsets[category];
            int end = _categoryOffsets[category + 1];
            if (start >= end)
            {
                continue;
            }

            double absTotal = 0;
            if (isStacked100)
            {
                for (int pos = start; pos < end; pos++)
                {
                    double raw = Items[_categoryItemIndices[pos]].Value;
                    if (double.IsFinite(raw))
                    {
                        absTotal += Math.Abs(raw);
                    }
                }

                absTotals![category] = absTotal;
            }

            double posAccum = 0;
            double negAccum = 0;

            for (int pos = start; pos < end; pos++)
            {
                int itemIndex = _categoryItemIndices[pos];
                double raw = Items[itemIndex].Value;
                if (!double.IsFinite(raw))
                {
                    intervals[pos] = new StackedBarInterval(itemIndex, double.NaN, double.NaN, double.NaN, double.NaN);
                    continue;
                }

                double val = isStacked100 && absTotal > 0 ? (raw / absTotal) * 100.0 : raw;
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

                double yBase = primaryAxis.MapY(primaryAxis.ClampValue(baseVal), plot);
                double yTop = primaryAxis.MapY(primaryAxis.ClampValue(topVal), plot);
                intervals[pos] = new StackedBarInterval(
                    itemIndex,
                    Math.Min(yTop, yBase),
                    Math.Max(yTop, yBase),
                    val,
                    topVal);
            }
        }

        _stackedIntervals = intervals;
        _categoryAbsTotals = absTotals;
    }
}
