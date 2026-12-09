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
        int minVisiblePoints) =>
        ChartPlotMath.ResolveViewport(categoryCount, zoomStartRatio, zoomEndRatio, minVisiblePoints);

    public static double MapCategoryCenterX(ChartLayout layout, int categoryIndex, bool isInverted = false) =>
        ChartPlotMath.MapCategoryCenterX(
            ToBounds(layout.Plot),
            layout.ViewportStartIndex,
            layout.SlotWidth,
            categoryIndex,
            isInverted);

    public static double UnmapX(ChartLayout layout, double screenX, bool isInverted = false) =>
        ChartPlotMath.UnmapCategoryX(
            ToBounds(layout.Plot),
            layout.ViewportStartIndex,
            layout.SlotWidth,
            screenX,
            isInverted);

    public static int HitTest(ChartLayout layout, Point point, int itemCount, bool isInverted = false) =>
        ChartPlotMath.HitTestCategory(
            ToBounds(layout.Plot),
            point.X,
            point.Y,
            layout.ViewportStartIndex,
            layout.ViewportCount,
            layout.SlotWidth,
            itemCount,
            isInverted);

    public static double MapY(double value, Rect plot, ChartAxisScale scale) =>
        MapY(value, plot, scale, ChartAxisScaleMode.Linear, isInverted: false);

    public static double MapY(
        double value,
        Rect plot,
        ChartAxisScale scale,
        ChartAxisScaleMode scaleMode,
        bool isInverted) =>
        scaleMode == ChartAxisScaleMode.Logarithmic
            ? ChartPlotMath.MapLogarithmic(value, scale.Minimum, scale.Maximum, plot.Top, plot.Height, isInverted)
            : ChartPlotMath.MapLinear(value, scale.Minimum, scale.Maximum, plot.Top, plot.Height, isInverted);

    public static double UnmapY(
        double screenY,
        Rect plot,
        ChartAxisScale scale,
        ChartAxisScaleMode scaleMode = ChartAxisScaleMode.Linear,
        bool isInverted = false) =>
        scaleMode == ChartAxisScaleMode.Logarithmic
            ? ChartPlotMath.UnmapLogarithmic(screenY, scale.Minimum, scale.Maximum, plot.Top, plot.Height, isInverted)
            : ChartPlotMath.UnmapLinear(screenY, scale.Minimum, scale.Maximum, plot.Top, plot.Height, isInverted);

    public static double ClampToScale(double value, ChartAxisScale scale, ChartAxisScaleMode scaleMode) =>
        scaleMode == ChartAxisScaleMode.Logarithmic
            ? ChartPlotMath.ClampLogarithmic(value, scale.Minimum, scale.Maximum)
            : ChartPlotMath.ClampLinear(value, scale.Minimum, scale.Maximum);

    private static ChartPlotBounds ToBounds(Rect plot) =>
        new(plot.X, plot.Y, plot.Width, plot.Height);
}
