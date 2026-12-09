namespace Aviora.Core.Charts;

/// <summary>
/// Calculates framework-independent chart axis ranges and tick values.
/// </summary>
public static class ChartAxisCalculator
{
    /// <summary>Calculates an automatic or fixed axis scale that includes zero when auto-ranging.</summary>
    public static ChartAxisScale Calculate(
        IEnumerable<double> values,
        bool autoRange,
        double minimum,
        double maximum,
        int desiredTickCount,
        double paddingRatio = 0.08) =>
        Calculate(values, autoRange, minimum, maximum, desiredTickCount, paddingRatio, includeZero: true);

    /// <summary>Calculates an automatic or fixed axis scale with configurable zero inclusion.</summary>
    public static ChartAxisScale Calculate(
        IEnumerable<double> values,
        bool autoRange,
        double minimum,
        double maximum,
        int desiredTickCount,
        double paddingRatio,
        bool includeZero)
    {
        if (values is null)
        {
            throw new ArgumentNullException(nameof(values));
        }

        desiredTickCount = Clamp(desiredTickCount, 2, 20);

        if (!autoRange)
        {
            (minimum, maximum) = NormalizeRange(minimum, maximum);
            return new ChartAxisScale(
                minimum,
                maximum,
                BuildUniformTicks(minimum, maximum, desiredTickCount));
        }

        int finiteCount = 0;
        double minVal = double.PositiveInfinity;
        double maxVal = double.NegativeInfinity;
        foreach (double value in values)
        {
            if (!IsFinite(value))
            {
                continue;
            }

            finiteCount++;
            if (value < minVal)
            {
                minVal = value;
            }

            if (value > maxVal)
            {
                maxVal = value;
            }
        }

        if (finiteCount == 0)
        {
            return new ChartAxisScale(0, 1, BuildUniformTicks(0, 1, desiredTickCount));
        }

        double dataMinimum = includeZero ? Math.Min(0, minVal) : minVal;
        double dataMaximum = includeZero ? Math.Max(0, maxVal) : maxVal;
        double flatEpsilon = 1e-12 * Math.Max(1.0, Math.Max(Math.Abs(dataMinimum), Math.Abs(dataMaximum)));
        if (dataMaximum - dataMinimum <= flatEpsilon)
        {
            if (includeZero)
            {
                dataMaximum += Math.Max(Math.Abs(dataMaximum) * 0.1, 1);
            }
            else
            {
                double halfSpan = Math.Max(Math.Abs(dataMaximum) * 0.05, 0.5);
                dataMinimum -= halfSpan;
                dataMaximum += halfSpan;
            }
        }

        double padding = (dataMaximum - dataMinimum) * Clamp(paddingRatio, 0, 1);
        if (includeZero)
        {
            if (dataMinimum < 0)
            {
                dataMinimum -= padding;
            }

            if (dataMaximum > 0)
            {
                dataMaximum += padding;
            }
        }
        else
        {
            dataMinimum -= padding;
            dataMaximum += padding;
        }

        const int MaxTickCount = 20;
        double step = NiceCeiling((dataMaximum - dataMinimum) / (desiredTickCount - 1));
        double niceMinimum = Math.Floor(dataMinimum / step) * step;
        double niceMaximum = Math.Ceiling(dataMaximum / step) * step;
        (niceMinimum, niceMaximum) = NormalizeRange(niceMinimum, niceMaximum);

        double rawSteps = (niceMaximum - niceMinimum) / step;
        int guard = 0;
        while ((!IsFinite(rawSteps) || Math.Round(rawSteps) + 1 > MaxTickCount) && guard < 8)
        {
            double minRequiredStep = (niceMaximum - niceMinimum) / (MaxTickCount - 1);
            double nextStep = NiceCeiling(Math.Max(minRequiredStep, step * 1.0001));
            if (!IsFinite(nextStep) || nextStep <= step)
            {
                break;
            }

            step = nextStep;
            niceMinimum = Math.Floor(dataMinimum / step) * step;
            niceMaximum = Math.Ceiling(dataMaximum / step) * step;
            (niceMinimum, niceMaximum) = NormalizeRange(niceMinimum, niceMaximum);
            rawSteps = (niceMaximum - niceMinimum) / step;
            guard++;
        }

        int actualTickCount = IsFinite(rawSteps)
            ? Clamp((int)Math.Round(rawSteps) + 1, 2, MaxTickCount)
            : MaxTickCount;

        return new ChartAxisScale(
            niceMinimum,
            niceMaximum,
            BuildUniformTicks(niceMinimum, niceMaximum, actualTickCount));
    }

    /// <summary>
    /// Calculates a base-10 logarithmic axis scale and descending ticks for positive values.
    /// Non-positive and non-finite values are safely ignored or clamped to a positive floor.
    /// </summary>
    public static ChartAxisScale CalculateLogarithmic(
        IEnumerable<double> values,
        bool autoRange,
        double minimum,
        double maximum,
        int desiredTickCount)
    {
        if (values is null)
        {
            throw new ArgumentNullException(nameof(values));
        }

        desiredTickCount = Clamp(desiredTickCount, 2, 20);

        if (!autoRange)
        {
            double safeMin = IsFinite(minimum) && minimum > 0
                ? minimum
                : IsFinite(maximum) && maximum > 1
                    ? Math.Min(1.0, maximum / 10.0)
                    : 1e-6;
            double safeMax = IsFinite(maximum) && maximum > safeMin
                ? maximum
                : safeMin * 10.0;

            double logMin = Math.Log10(safeMin);
            double logMax = Math.Log10(safeMax);
            return new ChartAxisScale(
                safeMin,
                safeMax,
                BuildLogarithmicTicks(logMin, logMax, desiredTickCount));
        }

        double minPositive = double.PositiveInfinity;
        double maxPositive = double.NegativeInfinity;
        bool hasPositive = false;
        foreach (double value in values)
        {
            if (!IsFinite(value) || value <= 0)
            {
                continue;
            }

            hasPositive = true;
            if (value < minPositive)
            {
                minPositive = value;
            }

            if (value > maxPositive)
            {
                maxPositive = value;
            }
        }

        if (!hasPositive)
        {
            return new ChartAxisScale(1.0, 100.0, [100.0, 10.0, 1.0]);
        }

        double minExp = Math.Floor(Math.Log10(minPositive));
        double maxExp = Math.Ceiling(Math.Log10(maxPositive));
        if (maxExp <= minExp)
        {
            maxExp = minExp + 1.0;
        }

        double scaleMin = Math.Pow(10.0, minExp);
        double scaleMax = Math.Pow(10.0, maxExp);
        return new ChartAxisScale(
            scaleMin,
            scaleMax,
            BuildDecadeTicks((int)minExp, (int)maxExp, maxTickCount: 20));
    }

    /// <summary>
    /// Selects all label indices from <c>0</c> to <c><paramref name="count"/> - 1</c>.
    /// </summary>
    /// <param name="count">The total number of candidate labels.</param>
    /// <returns>An ascending list of all valid label indices, or an empty list when <paramref name="count"/> is not positive.</returns>
    public static IReadOnlyList<int> SelectAllLabelIndices(int count)
    {
        if (count <= 0)
        {
            return [];
        }

        var all = new int[count];
        for (int index = 0; index < count; index++)
        {
            all[index] = index;
        }

        return all;
    }

    /// <summary>
    /// Selects label indices at fixed <paramref name="interval"/> steps while always preserving the first and last indices.
    /// </summary>
    /// <param name="count">The total number of candidate labels.</param>
    /// <param name="interval">The positive step between consecutive selected indices; values less than <c>1</c> are treated as <c>1</c>.</param>
    /// <returns>An ascending list of selected label indices.</returns>
    public static IReadOnlyList<int> SelectIntervalLabelIndices(int count, int interval)
    {
        if (count <= 0)
        {
            return [];
        }

        if (count <= 2 || interval <= 1)
        {
            return SelectAllLabelIndices(count);
        }

        int estimated = ((count - 1) / interval) + 2;
        var intervalIndices = new List<int>(estimated);
        for (int index = 0; index < count; index++)
        {
            if (index == 0 || index == count - 1 || index % interval == 0)
            {
                intervalIndices.Add(index);
            }
        }

        return intervalIndices;
    }

    /// <summary>
    /// Automatically selects a non-overlapping subset of label indices given each label's horizontal bounds
    /// [<paramref name="leftEdges"/>[i], <paramref name="rightEdges"/>[i]] and minimum <paramref name="spacing"/>.
    /// Always preserves the first and last indices when at least two labels are supplied.
    /// </summary>
    /// <param name="leftEdges">The left edge coordinate of each candidate label.</param>
    /// <param name="rightEdges">The right edge coordinate of each candidate label.</param>
    /// <param name="spacing">Minimum horizontal gap required between adjacent kept labels.</param>
    /// <returns>An ascending list of non-overlapping label indices.</returns>
    public static IReadOnlyList<int> SelectLabelIndices(
        IReadOnlyList<double> leftEdges,
        IReadOnlyList<double> rightEdges,
        double spacing = 6)
    {
        if (leftEdges is null)
        {
            throw new ArgumentNullException(nameof(leftEdges));
        }

        if (rightEdges is null)
        {
            throw new ArgumentNullException(nameof(rightEdges));
        }

        int count = Math.Min(leftEdges.Count, rightEdges.Count);
        if (count == 0)
        {
            return [];
        }

        if (count <= 2)
        {
            return SelectAllLabelIndices(count);
        }

        double gap = IsFinite(spacing) ? Math.Max(0, spacing) : 0;
        var selected = new List<int>(Math.Min(count, 16)) { 0 };
        for (int index = 1; index < count - 1; index++)
        {
            if (leftEdges[index] >= rightEdges[selected[selected.Count - 1]] + gap)
            {
                selected.Add(index);
            }
        }

        int lastIndex = count - 1;
        while (selected.Count > 1 && leftEdges[lastIndex] < rightEdges[selected[selected.Count - 1]] + gap)
        {
            selected.RemoveAt(selected.Count - 1);
        }

        if (leftEdges[lastIndex] >= rightEdges[selected[selected.Count - 1]] + gap || selected.Count == 1)
        {
            selected.Add(lastIndex);
        }

        return selected;
    }

    private static IReadOnlyList<double> BuildDecadeTicks(int minExp, int maxExp, int maxTickCount)
    {
        int span = Math.Max(1, maxExp - minExp);
        int step = Math.Max(1, (int)Math.Ceiling((double)span / Math.Max(1, maxTickCount - 1)));
        var ticks = new List<double>();
        for (int exp = maxExp; exp >= minExp; exp -= step)
        {
            ticks.Add(Math.Pow(10.0, exp));
        }

        double minVal = Math.Pow(10.0, minExp);
        if (ticks.Count == 0 || Math.Abs(ticks[ticks.Count - 1] - minVal) > minVal * 1e-9)
        {
            ticks.Add(minVal);
        }

        return ticks;
    }

    private static IReadOnlyList<double> BuildLogarithmicTicks(double logMin, double logMax, int tickCount)
    {
        double roundedMin = Math.Round(logMin);
        double roundedMax = Math.Round(logMax);
        if (Math.Abs(logMin - roundedMin) < 1e-9 &&
            Math.Abs(logMax - roundedMax) < 1e-9 &&
            roundedMax > roundedMin &&
            (roundedMax - roundedMin) + 1 <= 20)
        {
            return BuildDecadeTicks((int)roundedMin, (int)roundedMax, 20);
        }

        var ticks = new double[tickCount];
        for (int index = 0; index < tickCount; index++)
        {
            double exp = logMax - ((logMax - logMin) * index / (tickCount - 1));
            ticks[index] = Math.Pow(10.0, exp);
        }

        return ticks;
    }

    private static (double Minimum, double Maximum) NormalizeRange(double minimum, double maximum)
    {
        if (!IsFinite(minimum))
        {
            minimum = 0;
        }

        if (!IsFinite(maximum) || maximum <= minimum)
        {
            maximum = minimum + 1;
        }

        return (minimum, maximum);
    }

    private static IReadOnlyList<double> BuildUniformTicks(double minimum, double maximum, int tickCount)
    {
        var ticks = new double[tickCount];
        for (int index = 0; index < tickCount; index++)
        {
            ticks[index] = maximum - ((maximum - minimum) * index / (tickCount - 1));
        }

        return ticks;
    }

    private static double NiceCeiling(double value)
    {
        if (!IsFinite(value) || value <= 0)
        {
            return 1;
        }

        double exponent = Math.Floor(Math.Log10(value));
        double fraction = value / Math.Pow(10, exponent);
        double niceFraction = fraction <= 1 ? 1 : fraction <= 2 ? 2 : fraction <= 5 ? 5 : 10;
        return niceFraction * Math.Pow(10, exponent);
    }

    private static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);

    private static int Clamp(int value, int minimum, int maximum) =>
        Math.Min(Math.Max(value, minimum), maximum);

    private static double Clamp(double value, double minimum, double maximum) =>
        Math.Min(Math.Max(value, minimum), maximum);
}
