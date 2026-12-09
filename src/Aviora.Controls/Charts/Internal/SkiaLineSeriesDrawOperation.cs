using System.Buffers;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using Aviora.Core.Charts;
using SkiaSharp;

namespace Aviora.Controls;

internal sealed record SkiaSeriesSnapshot(
    SKPoint[][] Segments,
    LineInterpolationMode InterpolationMode,
    bool HasArea,
    SKColor AreaColor,
    Color AreaAvaloniaColor,
    float LineThickness,
    SKColor LineColor,
    Color LineAvaloniaColor,
    float[]? DashArray,
    bool HasMarkers,
    ChartPointShape PointShape,
    float PointRadius,
    bool HasUniformPointColor,
    SKColor UniformPointColor,
    Color UniformPointAvaloniaColor,
    SKColor[][]? PointColors,
    Color[][]? PointAvaloniaColors,
    float[][]? PointRadii,
    bool HasPointStroke,
    SKColor PointStrokeColor,
    Color PointStrokeAvaloniaColor,
    float PointStrokeThickness);

internal sealed record SkiaLineBatchSnapshot(
    Rect PlotBounds,
    Rect RenderBounds,
    float Baseline,
    double LineTension,
    PenLineCap LineCap,
    SkiaSeriesSnapshot[] Series);

internal sealed class SkiaLineSeriesDrawOperation : ICustomDrawOperation
{
    private readonly SkiaLineBatchSnapshot _snapshot;

    public SkiaLineSeriesDrawOperation(SkiaLineBatchSnapshot snapshot)
    {
        _snapshot = snapshot;
    }

    public Rect Bounds => _snapshot.RenderBounds;

    public bool HitTest(Point p) => false;

    public bool Equals(ICustomDrawOperation? other) =>
        other is SkiaLineSeriesDrawOperation op && ReferenceEquals(op._snapshot, _snapshot);

    public void Dispose()
    {
        // All SKPath, SKPaint, and SKPathEffect instances are scoped to Render() with using statements.
    }

    public void Render(ImmediateDrawingContext context)
    {
        if (context.TryGetFeature<ISkiaSharpApiLeaseFeature>() is { } feature)
        {
            RenderWithSkia(feature);
            return;
        }

        RenderFallback(context);
    }

    private void RenderWithSkia(ISkiaSharpApiLeaseFeature feature)
    {
        using ISkiaSharpApiLease lease = feature.Lease();
        if (lease.CurrentOpacity <= 0)
        {
            return;
        }

        SKCanvas canvas = lease.SkCanvas;
        float opacity = (float)Math.Clamp(lease.CurrentOpacity, 0.0, 1.0);
        SKStrokeCap strokeCap = _snapshot.LineCap switch
        {
            PenLineCap.Round => SKStrokeCap.Round,
            PenLineCap.Square => SKStrokeCap.Square,
            _ => SKStrokeCap.Butt,
        };

        using var path = new SKPath();
        using var paint = new SKPaint { IsAntialias = true };

        int saveCount = canvas.Save();
        try
        {
            Rect plot = _snapshot.PlotBounds;
            var clipRect = new SKRect(
                (float)plot.Left,
                (float)plot.Top,
                (float)plot.Right,
                (float)plot.Bottom);
            canvas.ClipRect(clipRect);

            for (int sIdx = 0; sIdx < _snapshot.Series.Length; sIdx++)
            {
                SkiaSeriesSnapshot series = _snapshot.Series[sIdx];
                if (series.Segments.Length == 0)
                {
                    continue;
                }

                if (series.HasArea)
                {
                    paint.Style = SKPaintStyle.Fill;
                    paint.PathEffect = null;
                    paint.Color = ApplyOpacity(series.AreaColor, opacity);

                    for (int segIdx = 0; segIdx < series.Segments.Length; segIdx++)
                    {
                        SKPoint[] segment = series.Segments[segIdx];
                        if (segment.Length == 0)
                        {
                            continue;
                        }

                        path.Rewind();
                        path.MoveTo(segment[0].X, _snapshot.Baseline);
                        path.LineTo(segment[0].X, segment[0].Y);
                        AppendSkPath(path, segment, series.InterpolationMode, _snapshot.LineTension);
                        path.LineTo(segment[^1].X, _snapshot.Baseline);
                        path.Close();
                        canvas.DrawPath(path, paint);
                    }
                }

                if (series.LineThickness > 0)
                {
                    paint.Style = SKPaintStyle.Stroke;
                    paint.StrokeWidth = series.LineThickness;
                    paint.StrokeCap = strokeCap;
                    paint.StrokeJoin = SKStrokeJoin.Miter;
                    paint.Color = ApplyOpacity(series.LineColor, opacity);

                    using SKPathEffect? dashEffect = CreateDashEffect(series.DashArray, series.LineThickness);
                    paint.PathEffect = dashEffect;

                    for (int segIdx = 0; segIdx < series.Segments.Length; segIdx++)
                    {
                        SKPoint[] segment = series.Segments[segIdx];
                        if (segment.Length < 2)
                        {
                            continue;
                        }

                        path.Rewind();
                        path.MoveTo(segment[0].X, segment[0].Y);
                        AppendSkPath(path, segment, series.InterpolationMode, _snapshot.LineTension);
                        canvas.DrawPath(path, paint);
                    }

                    paint.PathEffect = null;
                }
            }
        }
        finally
        {
            canvas.RestoreToCount(saveCount);
        }

        RenderMarkersWithSkia(canvas, path, paint, opacity);
    }

    private void RenderMarkersWithSkia(SKCanvas canvas, SKPath path, SKPaint paint, float opacity)
    {
        Rect plot = _snapshot.PlotBounds;
        float minX = (float)(plot.Left - 1.0);
        float maxX = (float)(plot.Right + 1.0);
        float plotLeft = (float)plot.Left;
        float plotTop = (float)plot.Top;
        float plotRight = (float)plot.Right;
        float plotBottom = (float)plot.Bottom;

        paint.PathEffect = null;
        paint.StrokeCap = SKStrokeCap.Butt;
        paint.StrokeJoin = SKStrokeJoin.Miter;

        for (int sIdx = 0; sIdx < _snapshot.Series.Length; sIdx++)
        {
            SkiaSeriesSnapshot series = _snapshot.Series[sIdx];
            if (!series.HasMarkers || series.Segments.Length == 0)
            {
                continue;
            }

            SKColor strokeColor = series.HasPointStroke
                ? ApplyOpacity(series.PointStrokeColor, opacity)
                : SKColors.Transparent;
            SKColor uniformFillColor = ApplyOpacity(series.UniformPointColor, opacity);

            for (int segIdx = 0; segIdx < series.Segments.Length; segIdx++)
            {
                SKPoint[] segment = series.Segments[segIdx];
                SKColor[]? segColors = series.PointColors?[segIdx];
                float[]? segRadii = series.PointRadii?[segIdx];

                for (int pIdx = 0; pIdx < segment.Length; pIdx++)
                {
                    SKPoint pt = segment[pIdx];
                    bool inPlot = pt.X >= plotLeft && pt.X <= plotRight && pt.Y >= plotTop && pt.Y <= plotBottom;
                    if (!inPlot && (pt.X < minX || pt.X > maxX))
                    {
                        continue;
                    }

                    float radius = segRadii != null ? segRadii[pIdx] : series.PointRadius;
                    if (radius <= 0)
                    {
                        continue;
                    }

                    SKColor fillColor = series.HasUniformPointColor
                        ? uniformFillColor
                        : ApplyOpacity(segColors![pIdx], opacity);

                    DrawSkMarker(
                        canvas,
                        path,
                        paint,
                        series.PointShape,
                        pt,
                        radius,
                        fillColor,
                        series.HasPointStroke,
                        strokeColor,
                        series.PointStrokeThickness);
                }
            }
        }
    }

    private static void DrawSkMarker(
        SKCanvas canvas,
        SKPath path,
        SKPaint paint,
        ChartPointShape shape,
        SKPoint center,
        float radius,
        SKColor fillColor,
        bool hasStroke,
        SKColor strokeColor,
        float strokeThickness)
    {
        if (shape == ChartPointShape.Circle)
        {
            paint.Style = SKPaintStyle.Fill;
            paint.Color = fillColor;
            canvas.DrawCircle(center.X, center.Y, radius, paint);
            if (hasStroke)
            {
                paint.Style = SKPaintStyle.Stroke;
                paint.StrokeWidth = strokeThickness;
                paint.Color = strokeColor;
                canvas.DrawCircle(center.X, center.Y, radius, paint);
            }

            return;
        }

        if (shape == ChartPointShape.Square)
        {
            var rect = new SKRect(center.X - radius, center.Y - radius, center.X + radius, center.Y + radius);
            paint.Style = SKPaintStyle.Fill;
            paint.Color = fillColor;
            canvas.DrawRect(rect, paint);
            if (hasStroke)
            {
                paint.Style = SKPaintStyle.Stroke;
                paint.StrokeWidth = strokeThickness;
                paint.Color = strokeColor;
                canvas.DrawRect(rect, paint);
            }

            return;
        }

        path.Rewind();
        if (shape == ChartPointShape.Diamond)
        {
            float d = radius * 1.18f;
            path.MoveTo(center.X, center.Y - d);
            path.LineTo(center.X + d, center.Y);
            path.LineTo(center.X, center.Y + d);
            path.LineTo(center.X - d, center.Y);
            path.Close();
        }
        else
        {
            float h = radius * 1.25f;
            float w = radius * 1.15f;
            path.MoveTo(center.X, center.Y - h);
            path.LineTo(center.X + w, center.Y + (h * 0.8f));
            path.LineTo(center.X - w, center.Y + (h * 0.8f));
            path.Close();
        }

        paint.Style = SKPaintStyle.Fill;
        paint.Color = fillColor;
        canvas.DrawPath(path, paint);
        if (hasStroke)
        {
            paint.Style = SKPaintStyle.Stroke;
            paint.StrokeWidth = strokeThickness;
            paint.Color = strokeColor;
            canvas.DrawPath(path, paint);
        }
    }

    private static void AppendSkPath(
        SKPath path,
        SKPoint[] points,
        LineInterpolationMode interpolationMode,
        double lineTension)
    {
        int n = points.Length;
        if (n < 2)
        {
            return;
        }

        if (interpolationMode == LineInterpolationMode.MonotoneSmooth)
        {
            int segmentCount = n - 1;
            double[] h = ArrayPool<double>.Shared.Rent(segmentCount);
            double[] d = ArrayPool<double>.Shared.Rent(segmentCount);
            double[] m = ArrayPool<double>.Shared.Rent(n);
            try
            {
                LineChartRenderer.ComputeMonotoneSlopes(points, h, d, m);
                for (int k = 0; k < segmentCount; k++)
                {
                    double dx3 = h[k] / 3.0;
                    float c1x = (float)(points[k].X + dx3);
                    float c1y = (float)(points[k].Y + (m[k] * dx3));
                    float c2x = (float)(points[k + 1].X - dx3);
                    float c2y = (float)(points[k + 1].Y - (m[k + 1] * dx3));
                    path.CubicTo(c1x, c1y, c2x, c2y, points[k + 1].X, points[k + 1].Y);
                }
            }
            finally
            {
                ArrayPool<double>.Shared.Return(h);
                ArrayPool<double>.Shared.Return(d);
                ArrayPool<double>.Shared.Return(m);
            }

            return;
        }

        double tensionFactor = ChartCurveMath.ComputeSmoothTensionFactor(lineTension);
        for (int index = 0; index < n - 1; index++)
        {
            SKPoint current = points[index];
            SKPoint next = points[index + 1];

            switch (interpolationMode)
            {
                case LineInterpolationMode.Linear:
                    path.LineTo(next.X, next.Y);
                    break;
                case LineInterpolationMode.StepBefore:
                    path.LineTo(current.X, next.Y);
                    path.LineTo(next.X, next.Y);
                    break;
                case LineInterpolationMode.StepAfter:
                    path.LineTo(next.X, current.Y);
                    path.LineTo(next.X, next.Y);
                    break;
                case LineInterpolationMode.StepMiddle:
                    float midX = (current.X + next.X) * 0.5f;
                    path.LineTo(midX, current.Y);
                    path.LineTo(midX, next.Y);
                    path.LineTo(next.X, next.Y);
                    break;
                default:
                    SKPoint previous = index > 0 ? points[index - 1] : current;
                    SKPoint following = index + 2 < n ? points[index + 2] : next;
                    CubicBezierControls controls = ChartCurveMath.ComputeCatmullRomControls(
                        previous.X,
                        previous.Y,
                        current.X,
                        current.Y,
                        next.X,
                        next.Y,
                        following.X,
                        following.Y,
                        tensionFactor);
                    path.CubicTo(
                        (float)controls.Control1X,
                        (float)controls.Control1Y,
                        (float)controls.Control2X,
                        (float)controls.Control2Y,
                        next.X,
                        next.Y);
                    break;
            }
        }
    }

    private static SKPathEffect? CreateDashEffect(float[]? dashArray, float thickness)
    {
        if (dashArray is not { Length: > 0 })
        {
            return null;
        }

        int rawLen = dashArray.Length;
        int outLen = (rawLen & 1) == 0 ? rawLen : rawLen * 2;
        var scaled = new float[outLen];
        bool anyPositive = false;
        for (int i = 0; i < outLen; i++)
        {
            float v = Math.Max(0f, dashArray[i % rawLen] * thickness);
            scaled[i] = v;
            if (v > 0f)
            {
                anyPositive = true;
            }
        }

        return anyPositive ? SKPathEffect.CreateDash(scaled, 0f) : null;
    }

    private static SKColor ApplyOpacity(SKColor color, float opacity)
    {
        if (opacity >= 0.9999f)
        {
            return color;
        }

        byte a = (byte)Math.Clamp((int)Math.Round(color.Alpha * opacity), 0, 255);
        return color.WithAlpha(a);
    }

    private void RenderFallback(ImmediateDrawingContext context)
    {
        Rect plot = _snapshot.PlotBounds;

        using (context.PushClip(plot))
        {
            for (int sIdx = 0; sIdx < _snapshot.Series.Length; sIdx++)
            {
                SkiaSeriesSnapshot series = _snapshot.Series[sIdx];
                if (series.Segments.Length == 0)
                {
                    continue;
                }

                if (series.HasArea)
                {
                    IImmutableBrush areaBrush = new ImmutableSolidColorBrush(series.AreaAvaloniaColor);
                    for (int segIdx = 0; segIdx < series.Segments.Length; segIdx++)
                    {
                        DrawFallbackArea(context, areaBrush, series.Segments[segIdx], _snapshot.Baseline);
                    }
                }

                if (series.LineThickness > 0)
                {
                    IImmutableBrush lineBrush = new ImmutableSolidColorBrush(series.LineAvaloniaColor);
                    ImmutableDashStyle? dashStyle = series.DashArray is { Length: > 0 }
                        ? new ImmutableDashStyle(Array.ConvertAll(series.DashArray, static d => (double)d), 0)
                        : null;
                    var linePen = new ImmutablePen(lineBrush, series.LineThickness, dashStyle, _snapshot.LineCap);

                    for (int segIdx = 0; segIdx < series.Segments.Length; segIdx++)
                    {
                        DrawFallbackLineSegment(
                            context,
                            linePen,
                            series.Segments[segIdx],
                            series.InterpolationMode,
                            _snapshot.LineTension);
                    }
                }
            }
        }

        RenderFallbackMarkers(context, plot);
    }

    private static void DrawFallbackArea(
        ImmediateDrawingContext context,
        IImmutableBrush areaBrush,
        SKPoint[] points,
        double baseline)
    {
        if (points.Length < 2)
        {
            return;
        }

        for (int i = 0; i < points.Length - 1; i++)
        {
            double x0 = points[i].X;
            double x1 = points[i + 1].X;
            double midY = (points[i].Y + points[i + 1].Y) * 0.5;
            double top = Math.Min(midY, baseline);
            double height = Math.Abs(baseline - midY);
            double width = Math.Max(0, x1 - x0);
            if (width > 0 && height > 0)
            {
                context.FillRectangle(areaBrush, new Rect(x0, top, width, height));
            }
        }
    }

    private static void DrawFallbackLineSegment(
        ImmediateDrawingContext context,
        ImmutablePen linePen,
        SKPoint[] points,
        LineInterpolationMode interpolationMode,
        double lineTension)
    {
        int n = points.Length;
        if (n < 2)
        {
            return;
        }

        if (interpolationMode == LineInterpolationMode.MonotoneSmooth)
        {
            int segmentCount = n - 1;
            double[] h = ArrayPool<double>.Shared.Rent(segmentCount);
            double[] d = ArrayPool<double>.Shared.Rent(segmentCount);
            double[] m = ArrayPool<double>.Shared.Rent(n);
            try
            {
                LineChartRenderer.ComputeMonotoneSlopes(points, h, d, m);
                for (int k = 0; k < segmentCount; k++)
                {
                    var p0 = new Point(points[k].X, points[k].Y);
                    var p3 = new Point(points[k + 1].X, points[k + 1].Y);
                    double dx3 = h[k] / 3.0;
                    var p1 = new Point(p0.X + dx3, p0.Y + (m[k] * dx3));
                    var p2 = new Point(p3.X - dx3, p3.Y - (m[k + 1] * dx3));
                    DrawFallbackCubic(context, linePen, p0, p1, p2, p3);
                }
            }
            finally
            {
                ArrayPool<double>.Shared.Return(h);
                ArrayPool<double>.Shared.Return(d);
                ArrayPool<double>.Shared.Return(m);
            }

            return;
        }

        double tensionFactor = ChartCurveMath.ComputeSmoothTensionFactor(lineTension);
        for (int index = 0; index < n - 1; index++)
        {
            var current = new Point(points[index].X, points[index].Y);
            var next = new Point(points[index + 1].X, points[index + 1].Y);
            switch (interpolationMode)
            {
                case LineInterpolationMode.Linear:
                    context.DrawLine(linePen, current, next);
                    break;
                case LineInterpolationMode.StepBefore:
                    var stepBefore = new Point(current.X, next.Y);
                    context.DrawLine(linePen, current, stepBefore);
                    context.DrawLine(linePen, stepBefore, next);
                    break;
                case LineInterpolationMode.StepAfter:
                    var stepAfter = new Point(next.X, current.Y);
                    context.DrawLine(linePen, current, stepAfter);
                    context.DrawLine(linePen, stepAfter, next);
                    break;
                case LineInterpolationMode.StepMiddle:
                    double midX = (current.X + next.X) * 0.5;
                    var mid1 = new Point(midX, current.Y);
                    var mid2 = new Point(midX, next.Y);
                    context.DrawLine(linePen, current, mid1);
                    context.DrawLine(linePen, mid1, mid2);
                    context.DrawLine(linePen, mid2, next);
                    break;
                default:
                    var prev = index > 0 ? new Point(points[index - 1].X, points[index - 1].Y) : current;
                    var foll = index + 2 < n ? new Point(points[index + 2].X, points[index + 2].Y) : next;
                    (Point c1, Point c2) = LineChartRenderer.GetBezierControls(prev, current, next, foll, tensionFactor);
                    DrawFallbackCubic(context, linePen, current, c1, c2, next);
                    break;
            }
        }
    }

    private static void DrawFallbackCubic(
        ImmediateDrawingContext context,
        ImmutablePen pen,
        Point p0,
        Point p1,
        Point p2,
        Point p3)
    {
        const int steps = 6;
        Point prev = p0;
        for (int step = 1; step <= steps; step++)
        {
            double t = (double)step / steps;
            (double x, double y) = ChartCurveMath.EvaluateCubicBezier(
                p0.X,
                p0.Y,
                p1.X,
                p1.Y,
                p2.X,
                p2.Y,
                p3.X,
                p3.Y,
                t);
            var next = new Point(x, y);
            context.DrawLine(pen, prev, next);
            prev = next;
        }
    }

    private void RenderFallbackMarkers(ImmediateDrawingContext context, Rect plot)
    {
        for (int sIdx = 0; sIdx < _snapshot.Series.Length; sIdx++)
        {
            SkiaSeriesSnapshot series = _snapshot.Series[sIdx];
            if (!series.HasMarkers || series.Segments.Length == 0)
            {
                continue;
            }

            IImmutableBrush? uniformFill = series.HasUniformPointColor
                ? new ImmutableSolidColorBrush(series.UniformPointAvaloniaColor)
                : null;
            ImmutablePen? strokePen = series.HasPointStroke
                ? new ImmutablePen(new ImmutableSolidColorBrush(series.PointStrokeAvaloniaColor), series.PointStrokeThickness)
                : null;

            for (int segIdx = 0; segIdx < series.Segments.Length; segIdx++)
            {
                SKPoint[] segment = series.Segments[segIdx];
                Color[]? segColors = series.PointAvaloniaColors?[segIdx];
                float[]? segRadii = series.PointRadii?[segIdx];

                for (int pIdx = 0; pIdx < segment.Length; pIdx++)
                {
                    var pt = new Point(segment[pIdx].X, segment[pIdx].Y);
                    if (!plot.Contains(pt) && (pt.X < plot.Left - 1 || pt.X > plot.Right + 1))
                    {
                        continue;
                    }

                    double r = segRadii != null ? segRadii[pIdx] : series.PointRadius;
                    if (r <= 0)
                    {
                        continue;
                    }

                    IImmutableBrush fill = uniformFill ?? new ImmutableSolidColorBrush(segColors![pIdx]);
                    if (series.PointShape == ChartPointShape.Square)
                    {
                        context.DrawRectangle(fill, strokePen, new Rect(pt.X - r, pt.Y - r, r * 2, r * 2));
                    }
                    else if (series.PointShape == ChartPointShape.Diamond)
                    {
                        double side = r * 1.18 * Math.Sqrt(2.0);
                        Matrix transform = Matrix.CreateRotation(Math.PI / 4.0) * Matrix.CreateTranslation(pt.X, pt.Y);
                        using (context.PushPreTransform(transform))
                        {
                            context.DrawRectangle(fill, strokePen, new Rect(-side / 2, -side / 2, side, side));
                        }
                    }
                    else
                    {
                        context.DrawEllipse(fill, strokePen, pt, r, r);
                    }
                }
            }
        }
    }
}
