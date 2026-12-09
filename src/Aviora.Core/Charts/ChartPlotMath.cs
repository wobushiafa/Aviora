namespace Aviora.Core.Charts;

/// <summary>
/// Represents a framework-independent rectangular plot region in device-independent coordinates.
/// </summary>
/// <param name="Left">The X coordinate of the left edge.</param>
/// <param name="Top">The Y coordinate of the top edge.</param>
/// <param name="Width">The horizontal extent of the plot region.</param>
/// <param name="Height">The vertical extent of the plot region.</param>
public readonly record struct ChartPlotBounds(double Left, double Top, double Width, double Height)
{
    /// <summary>Gets the X coordinate of the right edge.</summary>
    public double Right => Left + Width;

    /// <summary>Gets the Y coordinate of the bottom edge.</summary>
    public double Bottom => Top + Height;

    /// <summary>Gets whether the plot region has non-positive width or height.</summary>
    public bool IsEmpty => Width <= 0 || Height <= 0;

    /// <summary>
    /// Returns whether the point (<paramref name="x"/>, <paramref name="y"/>) lies within the inclusive bounds of this plot region.
    /// </summary>
    /// <param name="x">The horizontal coordinate to test.</param>
    /// <param name="y">The vertical coordinate to test.</param>
    /// <returns><see langword="true"/> when inside or on the border of the plot region; otherwise <see langword="false"/>.</returns>
    public bool Contains(double x, double y) =>
        x >= Left && x <= Right && y >= Top && y <= Bottom;
}

/// <summary>
/// Provides framework-independent coordinate mapping, clamping, viewport resolution, and category hit-testing math.
/// </summary>
public static class ChartPlotMath
{
    /// <summary>
    /// Maps a numeric data <paramref name="value"/> linearly to a vertical screen coordinate within [<paramref name="top"/>, <paramref name="top"/> + <paramref name="height"/>].
    /// </summary>
    /// <param name="value">The numeric data value to map.</param>
    /// <param name="minimum">The lower bound of the axis scale.</param>
    /// <param name="maximum">The upper bound of the axis scale.</param>
    /// <param name="top">The top coordinate of the plot area.</param>
    /// <param name="height">The vertical extent of the plot area.</param>
    /// <param name="isInverted">When <see langword="true"/>, larger values map downward toward <c>top + height</c>; otherwise upward toward <c>top</c>.</param>
    /// <returns>The mapped vertical screen coordinate.</returns>
    public static double MapLinear(
        double value,
        double minimum,
        double maximum,
        double top,
        double height,
        bool isInverted = false)
    {
        double bottom = top + height;
        if (height <= 0)
        {
            return bottom;
        }

        double range = maximum - minimum;
        if (range <= 0 || !IsFinite(range))
        {
            return isInverted ? top : bottom;
        }

        double normalized = (value - minimum) / range;
        return isInverted
            ? top + (normalized * height)
            : top + ((1.0 - normalized) * height);
    }

    /// <summary>
    /// Maps a numeric data <paramref name="value"/> linearly to a vertical screen coordinate using <paramref name="scale"/> and <paramref name="bounds"/>.
    /// </summary>
    public static double MapLinear(
        double value,
        ChartAxisScale scale,
        ChartPlotBounds bounds,
        bool isInverted = false) =>
        MapLinear(value, scale.Minimum, scale.Maximum, bounds.Top, bounds.Height, isInverted);

    /// <summary>
    /// Maps a vertical screen coordinate <paramref name="screenY"/> linearly back to a data value.
    /// Round-trips with <see cref="MapLinear(double, double, double, double, double, bool)"/>.
    /// </summary>
    /// <param name="screenY">The vertical screen coordinate.</param>
    /// <param name="minimum">The lower bound of the axis scale.</param>
    /// <param name="maximum">The upper bound of the axis scale.</param>
    /// <param name="top">The top coordinate of the plot area.</param>
    /// <param name="height">The vertical extent of the plot area.</param>
    /// <param name="isInverted">Whether the vertical axis is inverted.</param>
    /// <returns>The unmapped numeric data value, or <see cref="double.NaN"/> when <paramref name="height"/> is non-positive or <paramref name="screenY"/> is non-finite.</returns>
    public static double UnmapLinear(
        double screenY,
        double minimum,
        double maximum,
        double top,
        double height,
        bool isInverted = false)
    {
        if (height <= 0 || !IsFinite(screenY))
        {
            return double.NaN;
        }

        double normalized = isInverted
            ? (screenY - top) / height
            : 1.0 - ((screenY - top) / height);
        return minimum + (normalized * (maximum - minimum));
    }

    /// <summary>
    /// Maps a vertical screen coordinate <paramref name="screenY"/> linearly back to a data value using <paramref name="scale"/> and <paramref name="bounds"/>.
    /// </summary>
    public static double UnmapLinear(
        double screenY,
        ChartAxisScale scale,
        ChartPlotBounds bounds,
        bool isInverted = false) =>
        UnmapLinear(screenY, scale.Minimum, scale.Maximum, bounds.Top, bounds.Height, isInverted);

    /// <summary>
    /// Maps a positive numeric data <paramref name="value"/> using base-10 logarithmic scaling to a vertical screen coordinate.
    /// Non-positive or non-finite values are clamped to the positive scale floor.
    /// </summary>
    /// <param name="value">The numeric data value to map.</param>
    /// <param name="minimum">The lower bound of the logarithmic scale (clamped to a positive floor if non-positive).</param>
    /// <param name="maximum">The upper bound of the logarithmic scale.</param>
    /// <param name="top">The top coordinate of the plot area.</param>
    /// <param name="height">The vertical extent of the plot area.</param>
    /// <param name="isInverted">Whether the vertical axis is inverted.</param>
    /// <returns>The mapped vertical screen coordinate.</returns>
    public static double MapLogarithmic(
        double value,
        double minimum,
        double maximum,
        double top,
        double height,
        bool isInverted = false)
    {
        double bottom = top + height;
        if (height <= 0)
        {
            return bottom;
        }

        (double safeMin, double safeMax) = NormalizeLogBounds(minimum, maximum);
        double logMin = Math.Log10(safeMin);
        double logMax = Math.Log10(safeMax);
        double logRange = logMax - logMin;
        if (logRange <= 0 || !IsFinite(logRange))
        {
            return isInverted ? top : bottom;
        }

        double safeValue = IsFinite(value) && value > safeMin ? value : safeMin;
        double normalized = (Math.Log10(safeValue) - logMin) / logRange;
        return isInverted
            ? top + (normalized * height)
            : top + ((1.0 - normalized) * height);
    }

    /// <summary>
    /// Maps a numeric data <paramref name="value"/> logarithmically to a vertical screen coordinate using <paramref name="scale"/> and <paramref name="bounds"/>.
    /// </summary>
    public static double MapLogarithmic(
        double value,
        ChartAxisScale scale,
        ChartPlotBounds bounds,
        bool isInverted = false) =>
        MapLogarithmic(value, scale.Minimum, scale.Maximum, bounds.Top, bounds.Height, isInverted);

    /// <summary>
    /// Maps a vertical screen coordinate <paramref name="screenY"/> logarithmically (base-10) back to a positive data value.
    /// Round-trips with <see cref="MapLogarithmic(double, double, double, double, double, bool)"/>.
    /// </summary>
    /// <param name="screenY">The vertical screen coordinate.</param>
    /// <param name="minimum">The lower bound of the logarithmic scale.</param>
    /// <param name="maximum">The upper bound of the logarithmic scale.</param>
    /// <param name="top">The top coordinate of the plot area.</param>
    /// <param name="height">The vertical extent of the plot area.</param>
    /// <param name="isInverted">Whether the vertical axis is inverted.</param>
    /// <returns>The unmapped positive data value, or <see cref="double.NaN"/> when <paramref name="height"/> is non-positive or <paramref name="screenY"/> is non-finite.</returns>
    public static double UnmapLogarithmic(
        double screenY,
        double minimum,
        double maximum,
        double top,
        double height,
        bool isInverted = false)
    {
        if (height <= 0 || !IsFinite(screenY))
        {
            return double.NaN;
        }

        double normalized = isInverted
            ? (screenY - top) / height
            : 1.0 - ((screenY - top) / height);
        (double safeMin, double safeMax) = NormalizeLogBounds(minimum, maximum);
        double logMin = Math.Log10(safeMin);
        double logMax = Math.Log10(safeMax);
        return Math.Pow(10.0, logMin + (normalized * (logMax - logMin)));
    }

    /// <summary>
    /// Maps a vertical screen coordinate <paramref name="screenY"/> logarithmically back to a data value using <paramref name="scale"/> and <paramref name="bounds"/>.
    /// </summary>
    public static double UnmapLogarithmic(
        double screenY,
        ChartAxisScale scale,
        ChartPlotBounds bounds,
        bool isInverted = false) =>
        UnmapLogarithmic(screenY, scale.Minimum, scale.Maximum, bounds.Top, bounds.Height, isInverted);

    /// <summary>
    /// Clamps <paramref name="value"/> to the inclusive linear range [<paramref name="minimum"/>, <paramref name="maximum"/>].
    /// </summary>
    public static double ClampLinear(double value, double minimum, double maximum)
    {
        if (minimum > maximum)
        {
            (minimum, maximum) = (maximum, minimum);
        }

        return Clamp(value, minimum, maximum);
    }

    /// <summary>
    /// Clamps <paramref name="value"/> to the positive logarithmic scale bounds, replacing non-finite values with the positive floor.
    /// </summary>
    public static double ClampLogarithmic(double value, double minimum, double maximum)
    {
        (double safeMin, double safeMax) = NormalizeLogBounds(minimum, maximum);
        return Clamp(IsFinite(value) ? value : safeMin, safeMin, safeMax);
    }

    /// <summary>
    /// Resolves the visible category index window (<c>StartIndex</c>, <c>Count</c>) for a normalized horizontal zoom window.
    /// </summary>
    /// <param name="categoryCount">The total number of categories in the dataset.</param>
    /// <param name="zoomStartRatio">The normalized start ratio in <c>[0, 1]</c>.</param>
    /// <param name="zoomEndRatio">The normalized end ratio in <c>[0, 1]</c>.</param>
    /// <param name="minVisiblePoints">The minimum number of visible categories allowed while zoomed.</param>
    /// <returns>The first visible category index and number of visible categories.</returns>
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

        double startRatio = IsFinite(zoomStartRatio) ? Clamp(zoomStartRatio, 0, 1) : 0;
        double endRatio = IsFinite(zoomEndRatio) ? Clamp(zoomEndRatio, startRatio, 1) : 1;
        if (startRatio <= 1e-6 && endRatio >= 1.0 - 1e-6)
        {
            return (0, categoryCount);
        }

        int minCount = Math.Min(categoryCount, Math.Max(1, minVisiblePoints));
        int startIndex = Clamp((int)Math.Floor(startRatio * categoryCount), 0, Math.Max(0, categoryCount - minCount));
        int endIndex = Clamp((int)Math.Ceiling(endRatio * categoryCount) - 1, startIndex + minCount - 1, categoryCount - 1);
        return (startIndex, endIndex - startIndex + 1);
    }

    /// <summary>
    /// Maps a discrete <paramref name="categoryIndex"/> to its horizontal center X coordinate inside <paramref name="bounds"/>.
    /// </summary>
    /// <param name="bounds">The plot region bounds.</param>
    /// <param name="viewportStartIndex">The first visible category index in the current viewport.</param>
    /// <param name="slotWidth">The horizontal width of one category slot.</param>
    /// <param name="categoryIndex">The zero-based category index to map.</param>
    /// <param name="isInverted">Whether the horizontal axis runs right-to-left.</param>
    /// <returns>The mapped horizontal center X coordinate.</returns>
    public static double MapCategoryCenterX(
        ChartPlotBounds bounds,
        int viewportStartIndex,
        double slotWidth,
        int categoryIndex,
        bool isInverted = false)
    {
        double offset = ((categoryIndex - viewportStartIndex) * slotWidth) + (slotWidth / 2.0);
        return isInverted ? bounds.Right - offset : bounds.Left + offset;
    }

    /// <summary>
    /// Maps a horizontal screen coordinate <paramref name="screenX"/> back to its continuous category index coordinate.
    /// Round-trips with <see cref="MapCategoryCenterX"/>.
    /// </summary>
    /// <param name="bounds">The plot region bounds.</param>
    /// <param name="viewportStartIndex">The first visible category index in the current viewport.</param>
    /// <param name="slotWidth">The horizontal width of one category slot.</param>
    /// <param name="screenX">The horizontal screen coordinate.</param>
    /// <param name="isInverted">Whether the horizontal axis runs right-to-left.</param>
    /// <returns>The continuous category index, or <see cref="double.NaN"/> when <paramref name="slotWidth"/> is non-positive or <paramref name="screenX"/> is non-finite.</returns>
    public static double UnmapCategoryX(
        ChartPlotBounds bounds,
        int viewportStartIndex,
        double slotWidth,
        double screenX,
        bool isInverted = false)
    {
        if (slotWidth <= 0 || !IsFinite(screenX))
        {
            return double.NaN;
        }

        double distance = isInverted ? bounds.Right - screenX : screenX - bounds.Left;
        return viewportStartIndex + (distance / slotWidth) - 0.5;
    }

    /// <summary>
    /// Resolves the category slot index at screen coordinates (<paramref name="x"/>, <paramref name="y"/>) inside <paramref name="bounds"/>.
    /// </summary>
    /// <param name="bounds">The plot region bounds.</param>
    /// <param name="x">The horizontal pointer coordinate.</param>
    /// <param name="y">The vertical pointer coordinate.</param>
    /// <param name="viewportStartIndex">The first visible category index in the current viewport.</param>
    /// <param name="viewportCount">The number of visible categories in the current viewport.</param>
    /// <param name="slotWidth">The horizontal width of one category slot.</param>
    /// <param name="itemCount">The total number of categories.</param>
    /// <param name="isInverted">Whether the horizontal axis runs right-to-left.</param>
    /// <returns>The zero-based category index when inside the plot region; otherwise <c>-1</c>.</returns>
    public static int HitTestCategory(
        ChartPlotBounds bounds,
        double x,
        double y,
        int viewportStartIndex,
        int viewportCount,
        double slotWidth,
        int itemCount,
        bool isInverted = false)
    {
        if (itemCount <= 0 || !bounds.Contains(x, y) || slotWidth <= 0)
        {
            return -1;
        }

        int visibleCount = viewportCount > 0 ? viewportCount : itemCount;
        double offsetFromOrigin = isInverted ? bounds.Right - x : x - bounds.Left;
        int localOffset = Clamp((int)(offsetFromOrigin / slotWidth), 0, visibleCount - 1);
        return Clamp(viewportStartIndex + localOffset, 0, itemCount - 1);
    }

    private static (double SafeMin, double SafeMax) NormalizeLogBounds(double minimum, double maximum)
    {
        double safeMin = minimum > 0 && IsFinite(minimum) ? minimum : 1e-6;
        double safeMax = maximum > safeMin && IsFinite(maximum) ? maximum : safeMin * 10.0;
        return (safeMin, safeMax);
    }

    private static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);

    private static int Clamp(int value, int minimum, int maximum) =>
        Math.Min(Math.Max(value, minimum), maximum);

    private static double Clamp(double value, double minimum, double maximum) =>
        Math.Min(Math.Max(value, minimum), maximum);
}
