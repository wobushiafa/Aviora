using Avalonia;
using Aviora.Core.Charts;

namespace Aviora.Controls;

internal readonly record struct ChartLayout(
    Rect Plot,
    double SlotWidth,
    double BarWidth,
    double XAxisTop,
    int ViewportStartIndex = 0,
    int ViewportCount = 0,
    double LeftAxisWidth = 0,
    double RightAxisWidth = 0,
    double TopAxisHeight = 0);

internal readonly record struct ChartLayoutOptions(
    Size Bounds,
    int ItemCount,
    bool ShowXAxis,
    double XAxisHeight,
    bool ShowYAxis,
    double YAxisWidth,
    double BarWidthRatio,
    double MinimumVerticalInset,
    double RequiredYAxisWidth);

internal static class ChartLayoutCalculator
{
    public static ChartLayout Calculate(ChartLayoutOptions options) =>
        Calculate(
            options,
            default,
            legendTopHeight: 0,
            legendBottomHeight: 0,
            zoomStartRatio: 0,
            zoomEndRatio: 1,
            minVisiblePoints: 3);

    public static ChartLayout Calculate(
        ChartLayoutOptions options,
        Thickness plotPadding,
        double legendTopHeight,
        double legendBottomHeight,
        double zoomStartRatio,
        double zoomEndRatio,
        int minVisiblePoints,
        double rightAxisWidth = 0,
        double topAxisHeight = 0)
    {
        double width = Math.Max(0, options.Bounds.Width);
        double height = Math.Max(0, options.Bounds.Height);

        double padLeft = Math.Max(0, plotPadding.Left);
        double padTop = Math.Max(0, plotPadding.Top);
        double padRight = Math.Max(0, plotPadding.Right);
        double padBottom = Math.Max(0, plotPadding.Bottom);

        double topAxisReserved = Math.Max(0, topAxisHeight);
        double topOffset = Math.Max(0, legendTopHeight) + padTop + topAxisReserved;
        double bottomReserved = Math.Max(0, legendBottomHeight) + padBottom;
        double availableHeight = Math.Max(0, height - topOffset - bottomReserved);
        double availableWidth = Math.Max(0, width - padLeft - padRight);

        double xAxisHeight = options.ShowXAxis ? Math.Clamp(options.XAxisHeight, 0, availableHeight) : 0;
        double rawLeftWidth = options.ShowYAxis
            ? Math.Max(0, Math.Max(options.YAxisWidth, options.RequiredYAxisWidth))
            : 0;
        double rawRightWidth = Math.Max(0, rightAxisWidth);

        double maxCombinedAxes = Math.Max(0, availableWidth - 1);
        double leftAxisWidth;
        double clampedRightWidth;
        if (rawLeftWidth + rawRightWidth <= maxCombinedAxes)
        {
            leftAxisWidth = rawLeftWidth;
            clampedRightWidth = rawRightWidth;
        }
        else if (rawLeftWidth + rawRightWidth > 0)
        {
            double ratio = maxCombinedAxes / (rawLeftWidth + rawRightWidth);
            leftAxisWidth = rawLeftWidth * ratio;
            clampedRightWidth = rawRightWidth * ratio;
        }
        else
        {
            leftAxisWidth = 0;
            clampedRightWidth = 0;
        }

        double chartHeight = Math.Max(0, availableHeight - xAxisHeight);
        double verticalInset = Math.Clamp(options.MinimumVerticalInset, 0, chartHeight / 2);
        double plotHeight = Math.Max(0, chartHeight - (verticalInset * 2));
        double plotWidth = Math.Max(0, availableWidth - leftAxisWidth - clampedRightWidth);
        var plot = new Rect(padLeft + leftAxisWidth, topOffset + verticalInset, plotWidth, plotHeight);

        (int viewportStart, int viewportCount) = ResolveViewport(
            options.ItemCount,
            zoomStartRatio,
            zoomEndRatio,
            minVisiblePoints);

        double slotWidth = viewportCount > 0 ? plotWidth / viewportCount : 0;
        double barWidth = Math.Max(0, slotWidth * Math.Clamp(options.BarWidthRatio, 0.05, 1));
        double xAxisTop = topOffset + chartHeight + 4;
        return new ChartLayout(
            plot,
            slotWidth,
            barWidth,
            xAxisTop,
            viewportStart,
            viewportCount,
            leftAxisWidth,
            clampedRightWidth,
            topAxisReserved);
    }

    public static (int StartIndex, int Count) ResolveViewport(
        int categoryCount,
        double zoomStartRatio,
        double zoomEndRatio,
        int minVisiblePoints)
    {
        if (categoryCount <= 0)
        {
            return (0, 0);
        }

        double startRatio = double.IsFinite(zoomStartRatio) ? Math.Clamp(zoomStartRatio, 0, 1) : 0;
        double endRatio = double.IsFinite(zoomEndRatio) ? Math.Clamp(zoomEndRatio, startRatio, 1) : 1;
        if (startRatio <= 1e-6 && endRatio >= 1.0 - 1e-6)
        {
            return (0, categoryCount);
        }

        int minCount = Math.Min(categoryCount, Math.Max(1, minVisiblePoints));
        int startIndex = Math.Clamp((int)Math.Floor(startRatio * categoryCount), 0, Math.Max(0, categoryCount - minCount));
        int endIndex = Math.Clamp((int)Math.Ceiling(endRatio * categoryCount) - 1, startIndex + minCount - 1, categoryCount - 1);
        return (startIndex, endIndex - startIndex + 1);
    }

    public static double MapCategoryCenterX(ChartLayout layout, int categoryIndex, bool isInverted = false)
    {
        double offset = ((categoryIndex - layout.ViewportStartIndex) * layout.SlotWidth) + (layout.SlotWidth / 2);
        return isInverted ? layout.Plot.Right - offset : layout.Plot.Left + offset;
    }

    public static double UnmapX(ChartLayout layout, double screenX, bool isInverted = false)
    {
        if (layout.SlotWidth <= 0 || !double.IsFinite(screenX))
        {
            return double.NaN;
        }

        double distance = isInverted ? layout.Plot.Right - screenX : screenX - layout.Plot.Left;
        return layout.ViewportStartIndex + (distance / layout.SlotWidth) - 0.5;
    }

    public static int HitTest(ChartLayout layout, Point point, int itemCount, bool isInverted = false)
    {
        if (itemCount == 0 || !layout.Plot.Contains(point) || layout.SlotWidth <= 0)
        {
            return -1;
        }

        int visibleCount = layout.ViewportCount > 0 ? layout.ViewportCount : itemCount;
        double offsetFromOrigin = isInverted ? layout.Plot.Right - point.X : point.X - layout.Plot.Left;
        int localOffset = Math.Clamp((int)(offsetFromOrigin / layout.SlotWidth), 0, visibleCount - 1);
        return Math.Clamp(layout.ViewportStartIndex + localOffset, 0, itemCount - 1);
    }

    public static double MapY(double value, Rect plot, ChartAxisScale scale) =>
        MapY(value, plot, scale, ChartAxisScaleMode.Linear, isInverted: false);

    public static double MapY(
        double value,
        Rect plot,
        ChartAxisScale scale,
        ChartAxisScaleMode scaleMode,
        bool isInverted)
    {
        if (plot.Height <= 0)
        {
            return plot.Bottom;
        }

        double normalized;
        if (scaleMode == ChartAxisScaleMode.Logarithmic)
        {
            double safeMin = scale.Minimum > 0 && double.IsFinite(scale.Minimum) ? scale.Minimum : 1e-6;
            double safeMax = scale.Maximum > safeMin && double.IsFinite(scale.Maximum) ? scale.Maximum : safeMin * 10.0;
            double logMin = Math.Log10(safeMin);
            double logMax = Math.Log10(safeMax);
            double logRange = logMax - logMin;
            if (logRange <= 0 || !double.IsFinite(logRange))
            {
                return isInverted ? plot.Top : plot.Bottom;
            }

            double safeValue = double.IsFinite(value) && value > safeMin ? value : safeMin;
            normalized = (Math.Log10(safeValue) - logMin) / logRange;
        }
        else
        {
            if (scale.Range <= 0 || !double.IsFinite(scale.Range))
            {
                return isInverted ? plot.Top : plot.Bottom;
            }

            normalized = (value - scale.Minimum) / scale.Range;
        }

        return isInverted
            ? plot.Top + (normalized * plot.Height)
            : plot.Top + ((1.0 - normalized) * plot.Height);
    }

    public static double UnmapY(
        double screenY,
        Rect plot,
        ChartAxisScale scale,
        ChartAxisScaleMode scaleMode = ChartAxisScaleMode.Linear,
        bool isInverted = false)
    {
        if (plot.Height <= 0 || !double.IsFinite(screenY))
        {
            return double.NaN;
        }

        double normalized = isInverted
            ? (screenY - plot.Top) / plot.Height
            : 1.0 - ((screenY - plot.Top) / plot.Height);

        if (scaleMode == ChartAxisScaleMode.Logarithmic)
        {
            double safeMin = scale.Minimum > 0 && double.IsFinite(scale.Minimum) ? scale.Minimum : 1e-6;
            double safeMax = scale.Maximum > safeMin && double.IsFinite(scale.Maximum) ? scale.Maximum : safeMin * 10.0;
            double logMin = Math.Log10(safeMin);
            double logMax = Math.Log10(safeMax);
            return Math.Pow(10.0, logMin + (normalized * (logMax - logMin)));
        }

        return scale.Minimum + (normalized * scale.Range);
    }

    public static double ClampToScale(double value, ChartAxisScale scale, ChartAxisScaleMode scaleMode)
    {
        if (scaleMode == ChartAxisScaleMode.Logarithmic)
        {
            double safeMin = scale.Minimum > 0 && double.IsFinite(scale.Minimum) ? scale.Minimum : 1e-6;
            double safeMax = scale.Maximum > safeMin && double.IsFinite(scale.Maximum) ? scale.Maximum : safeMin * 10.0;
            return Math.Clamp(double.IsFinite(value) ? value : safeMin, safeMin, safeMax);
        }

        return Math.Clamp(value, scale.Minimum, scale.Maximum);
    }
}
