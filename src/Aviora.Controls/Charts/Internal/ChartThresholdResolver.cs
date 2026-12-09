using Avalonia.Media;
using Aviora.Core.Charts;

namespace Aviora.Controls;

internal static class ChartThresholdResolver
{
    public static IBrush Resolve(
        double value,
        IBrush defaultBrush,
        IEnumerable<ChartThreshold>? thresholds,
        ThresholdDirection direction)
    {
        if (!double.IsFinite(value) || thresholds == null)
        {
            return defaultBrush;
        }

        ChartThreshold? match = ThresholdResolver.Resolve<ChartThreshold>(
            value,
            thresholds,
            direction);

        return match?.Brush ?? defaultBrush;
    }
}
