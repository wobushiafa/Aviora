using CoreCharts = Aviora.Core.Charts;

namespace Aviora.Controls;

internal static class ChartAxisCalculator
{
    public static CoreCharts.ChartAxisScale Calculate(
        IEnumerable<double> values,
        bool autoRange,
        double minimum,
        double maximum,
        int desiredTickCount,
        double paddingRatio = 0.08,
        bool includeZero = true) =>
        CoreCharts.ChartAxisCalculator.Calculate(
            values,
            autoRange,
            minimum,
            maximum,
            desiredTickCount,
            paddingRatio,
            includeZero);

    public static CoreCharts.ChartAxisScale CalculateLogarithmic(
        IEnumerable<double> values,
        bool autoRange,
        double minimum,
        double maximum,
        int desiredTickCount) =>
        CoreCharts.ChartAxisCalculator.CalculateLogarithmic(
            values,
            autoRange,
            minimum,
            maximum,
            desiredTickCount);

    public static IReadOnlyList<int> SelectLabelIndices(
        IReadOnlyList<double> leftEdges,
        IReadOnlyList<double> rightEdges,
        ChartLabelMode mode,
        int interval,
        double spacing = 6)
    {
        int count = Math.Min(leftEdges.Count, rightEdges.Count);
        return mode switch
        {
            ChartLabelMode.All => CoreCharts.ChartAxisCalculator.SelectAllLabelIndices(count),
            ChartLabelMode.Interval => CoreCharts.ChartAxisCalculator.SelectIntervalLabelIndices(count, interval),
            _ => CoreCharts.ChartAxisCalculator.SelectLabelIndices(leftEdges, rightEdges, spacing),
        };
    }
}
