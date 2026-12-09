namespace Aviora.Core.Charts;

/// <summary>
/// Represents the two cubic Bezier control points for a single curve segment.
/// </summary>
/// <param name="Control1X">The X coordinate of the first control point.</param>
/// <param name="Control1Y">The Y coordinate of the first control point.</param>
/// <param name="Control2X">The X coordinate of the second control point.</param>
/// <param name="Control2Y">The Y coordinate of the second control point.</param>
public readonly record struct CubicBezierControls(
    double Control1X,
    double Control1Y,
    double Control2X,
    double Control2Y);

/// <summary>
/// Provides framework-independent cubic Bezier curve, tangent, and Fritsch-Carlson monotone interpolation math.
/// </summary>
public static class ChartCurveMath
{
    /// <summary>
    /// Computes the Catmull-Rom tension scaling factor for a normalized <paramref name="lineTension"/> value in <c>[0, 2]</c>.
    /// </summary>
    /// <param name="lineTension">The user-facing tension multiplier (<c>1.0</c> produces standard Catmull-Rom tangents).</param>
    /// <returns>The scaled tangent factor in <c>[0, 1/3]</c>.</returns>
    public static double ComputeSmoothTensionFactor(double lineTension) =>
        (1.0 / 6.0) * Clamp(IsFinite(lineTension) ? lineTension : 1.0, 0.0, 2.0);

    /// <summary>
    /// Computes cubic Bezier control points for the segment from
    /// (<paramref name="currentX"/>, <paramref name="currentY"/>) to (<paramref name="nextX"/>, <paramref name="nextY"/>)
    /// using Catmull-Rom tangent estimation.
    /// </summary>
    /// <param name="previousX">The X coordinate of the point preceding the segment start.</param>
    /// <param name="previousY">The Y coordinate of the point preceding the segment start.</param>
    /// <param name="currentX">The X coordinate of the segment start point.</param>
    /// <param name="currentY">The Y coordinate of the segment start point.</param>
    /// <param name="nextX">The X coordinate of the segment end point.</param>
    /// <param name="nextY">The Y coordinate of the segment end point.</param>
    /// <param name="followingX">The X coordinate of the point following the segment end.</param>
    /// <param name="followingY">The Y coordinate of the point following the segment end.</param>
    /// <param name="tensionFactor">The tangent scaling factor (defaults to <c>1.0 / 6.0</c>).</param>
    /// <returns>The computed first and second cubic Bezier control points.</returns>
    public static CubicBezierControls ComputeCatmullRomControls(
        double previousX,
        double previousY,
        double currentX,
        double currentY,
        double nextX,
        double nextY,
        double followingX,
        double followingY,
        double tensionFactor = 1.0 / 6.0) =>
        new(
            currentX + ((nextX - previousX) * tensionFactor),
            currentY + ((nextY - previousY) * tensionFactor),
            nextX - ((followingX - currentX) * tensionFactor),
            nextY - ((followingY - currentY) * tensionFactor));

    /// <summary>
    /// Computes Fritsch-Carlson monotone cubic tangent slopes from coordinate arrays <paramref name="x"/> and
    /// <paramref name="y"/> into caller-supplied buffers without heap allocations.
    /// </summary>
    /// <param name="x">Monotonically non-decreasing X coordinates of length at least <paramref name="pointCount"/>.</param>
    /// <param name="y">Corresponding Y coordinates of length at least <paramref name="pointCount"/>.</param>
    /// <param name="pointCount">The number of valid points in <paramref name="x"/> and <paramref name="y"/>.</param>
    /// <param name="segmentWidths">Output buffer receiving positive segment widths (<c>h</c>), length at least <c>pointCount - 1</c>.</param>
    /// <param name="secantSlopes">Output buffer receiving segment secant slopes (<c>d</c>), length at least <c>pointCount - 1</c>.</param>
    /// <param name="tangents">Output buffer receiving monotone tangent slopes (<c>m</c>), length at least <paramref name="pointCount"/>.</param>
    public static void ComputeMonotoneSlopes(
        double[] x,
        double[] y,
        int pointCount,
        double[] segmentWidths,
        double[] secantSlopes,
        double[] tangents)
    {
        if (x is null)
        {
            throw new ArgumentNullException(nameof(x));
        }

        if (y is null)
        {
            throw new ArgumentNullException(nameof(y));
        }

        if (segmentWidths is null)
        {
            throw new ArgumentNullException(nameof(segmentWidths));
        }

        if (secantSlopes is null)
        {
            throw new ArgumentNullException(nameof(secantSlopes));
        }

        if (tangents is null)
        {
            throw new ArgumentNullException(nameof(tangents));
        }

        if (pointCount <= 0)
        {
            return;
        }

        if (x.Length < pointCount)
        {
            throw new ArgumentException("X coordinate buffer is shorter than pointCount.", nameof(x));
        }

        if (y.Length < pointCount)
        {
            throw new ArgumentException("Y coordinate buffer is shorter than pointCount.", nameof(y));
        }

        if (pointCount == 1)
        {
            if (tangents.Length < 1)
            {
                throw new ArgumentException("Tangent buffer is shorter than pointCount.", nameof(tangents));
            }

            tangents[0] = 0;
            return;
        }

        int segmentCount = pointCount - 1;
        ValidateMonotoneBuffers(pointCount, segmentWidths, secantSlopes, tangents);

        for (int k = 0; k < segmentCount; k++)
        {
            double width = Math.Max(1e-6, x[k + 1] - x[k]);
            segmentWidths[k] = width;
            secantSlopes[k] = (y[k + 1] - y[k]) / width;
        }

        FinalizeMonotoneSlopesCore(pointCount, segmentWidths, secantSlopes, tangents);
    }

    /// <summary>
    /// Finalizes Fritsch-Carlson monotone cubic tangent slopes in-place from precomputed
    /// <paramref name="segmentWidths"/> (<c>h</c>) and <paramref name="secantSlopes"/> (<c>d</c>).
    /// </summary>
    /// <param name="pointCount">The number of curve points.</param>
    /// <param name="segmentWidths">Precomputed positive horizontal segment widths, length at least <c>pointCount - 1</c>.</param>
    /// <param name="secantSlopes">Precomputed segment secant slopes, length at least <c>pointCount - 1</c>.</param>
    /// <param name="tangents">Output buffer receiving monotone tangent slopes, length at least <paramref name="pointCount"/>.</param>
    public static void FinalizeMonotoneSlopes(
        int pointCount,
        double[] segmentWidths,
        double[] secantSlopes,
        double[] tangents)
    {
        if (segmentWidths is null)
        {
            throw new ArgumentNullException(nameof(segmentWidths));
        }

        if (secantSlopes is null)
        {
            throw new ArgumentNullException(nameof(secantSlopes));
        }

        if (tangents is null)
        {
            throw new ArgumentNullException(nameof(tangents));
        }

        if (pointCount <= 0)
        {
            return;
        }

        if (pointCount == 1)
        {
            if (tangents.Length < 1)
            {
                throw new ArgumentException("Tangent buffer is shorter than pointCount.", nameof(tangents));
            }

            tangents[0] = 0;
            return;
        }

        ValidateMonotoneBuffers(pointCount, segmentWidths, secantSlopes, tangents);
        FinalizeMonotoneSlopesCore(pointCount, segmentWidths, secantSlopes, tangents);
    }

    /// <summary>
    /// Computes Fritsch-Carlson shape-preserving monotone cubic Bezier control points for every segment
    /// connecting (<paramref name="x"/>[k], <paramref name="y"/>[k]) to (<paramref name="x"/>[k + 1], <paramref name="y"/>[k + 1]).
    /// </summary>
    /// <param name="x">Monotonically non-decreasing X coordinates.</param>
    /// <param name="y">Corresponding Y coordinates with the same count as <paramref name="x"/>.</param>
    /// <returns>An array of <c>n - 1</c> cubic Bezier control point pairs, or an empty array when fewer than two points are provided.</returns>
    public static CubicBezierControls[] ComputeMonotoneBezierControls(
        IReadOnlyList<double> x,
        IReadOnlyList<double> y)
    {
        if (x is null)
        {
            throw new ArgumentNullException(nameof(x));
        }

        if (y is null)
        {
            throw new ArgumentNullException(nameof(y));
        }

        if (x.Count != y.Count)
        {
            throw new ArgumentException("X and Y coordinate lists must have the same number of elements.", nameof(y));
        }

        int n = x.Count;
        if (n < 2)
        {
            return [];
        }

        int segmentCount = n - 1;
        var h = new double[segmentCount];
        var d = new double[segmentCount];
        var m = new double[n];

        for (int k = 0; k < segmentCount; k++)
        {
            h[k] = Math.Max(1e-6, x[k + 1] - x[k]);
            d[k] = (y[k + 1] - y[k]) / h[k];
        }

        FinalizeMonotoneSlopesCore(n, h, d, m);

        var controls = new CubicBezierControls[segmentCount];
        for (int k = 0; k < segmentCount; k++)
        {
            double dx3 = h[k] / 3.0;
            controls[k] = new CubicBezierControls(
                x[k] + dx3,
                y[k] + (m[k] * dx3),
                x[k + 1] - dx3,
                y[k + 1] - (m[k + 1] * dx3));
        }

        return controls;
    }

    /// <summary>
    /// Evaluates a cubic Bezier segment defined by anchor points (<paramref name="p0x"/>, <paramref name="p0y"/>)
    /// and (<paramref name="p3x"/>, <paramref name="p3y"/>) with control points (<paramref name="p1x"/>, <paramref name="p1y"/>)
    /// and (<paramref name="p2x"/>, <paramref name="p2y"/>) at parameter <paramref name="t"/>.
    /// </summary>
    /// <param name="p0x">Start anchor X coordinate.</param>
    /// <param name="p0y">Start anchor Y coordinate.</param>
    /// <param name="p1x">First control point X coordinate.</param>
    /// <param name="p1y">First control point Y coordinate.</param>
    /// <param name="p2x">Second control point X coordinate.</param>
    /// <param name="p2y">Second control point Y coordinate.</param>
    /// <param name="p3x">End anchor X coordinate.</param>
    /// <param name="p3y">End anchor Y coordinate.</param>
    /// <param name="t">Curve parameter typically in <c>[0, 1]</c>.</param>
    /// <returns>The evaluated point coordinates (<c>X</c>, <c>Y</c>).</returns>
    public static (double X, double Y) EvaluateCubicBezier(
        double p0x,
        double p0y,
        double p1x,
        double p1y,
        double p2x,
        double p2y,
        double p3x,
        double p3y,
        double t)
    {
        double mt = 1.0 - t;
        double mt2 = mt * mt;
        double t2 = t * t;
        double x = (mt2 * mt * p0x) + (3.0 * mt2 * t * p1x) + (3.0 * mt * t2 * p2x) + (t2 * t * p3x);
        double y = (mt2 * mt * p0y) + (3.0 * mt2 * t * p1y) + (3.0 * mt * t2 * p2y) + (t2 * t * p3y);
        return (x, y);
    }

    private static void ValidateMonotoneBuffers(
        int pointCount,
        double[] segmentWidths,
        double[] secantSlopes,
        double[] tangents)
    {
        int segmentCount = pointCount - 1;
        if (segmentWidths.Length < segmentCount)
        {
            throw new ArgumentException("Segment width buffer is shorter than pointCount - 1.", nameof(segmentWidths));
        }

        if (secantSlopes.Length < segmentCount)
        {
            throw new ArgumentException("Secant slope buffer is shorter than pointCount - 1.", nameof(secantSlopes));
        }

        if (tangents.Length < pointCount)
        {
            throw new ArgumentException("Tangent buffer is shorter than pointCount.", nameof(tangents));
        }
    }

    private static void FinalizeMonotoneSlopesCore(
        int pointCount,
        double[] h,
        double[] d,
        double[] m)
    {
        int segmentCount = pointCount - 1;
        m[0] = d[0];
        m[pointCount - 1] = d[segmentCount - 1];

        for (int k = 1; k < pointCount - 1; k++)
        {
            if (d[k - 1] * d[k] <= 0)
            {
                m[k] = 0;
            }
            else
            {
                double w1 = (2.0 * h[k]) + h[k - 1];
                double w2 = h[k] + (2.0 * h[k - 1]);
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

    private static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);

    private static double Clamp(double value, double minimum, double maximum) =>
        Math.Min(Math.Max(value, minimum), maximum);
}
