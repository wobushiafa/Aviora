using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Aviora.Controls;

#pragma warning disable CS1591

/// <summary>
/// Displays an angle-like value on a semicircular gauge.
/// </summary>
public class AngleGauge : GaugeBase
{
    private const double SweepAngle = 180;

    private Pen? _cachedThinTickPen;
    private IBrush? _cachedThinTickBrush;
    private Pen? _cachedThickTickPen;
    private IBrush? _cachedThickTickBrush;
    private Pen? _cachedNeedlePen;
    private IBrush? _cachedNeedleBrush;

    private StreamGeometry? _cachedOuterArc;
    private StreamGeometry? _cachedInnerArc;
    private StreamGeometry? _cachedTicksGeometry;
    private double _cachedCenterX;
    private double _cachedCenterY;
    private double _cachedRadius;
    private int _cachedTickCount = -1;
    private bool _cachedShowTicks;

    private FormattedText? _cachedMinLabel;
    private FormattedText? _cachedMaxLabel;
    private bool _labelCacheValid;

    static AngleGauge()
    {
        MaximumProperty.OverrideDefaultValue<AngleGauge>(180.0);
        TickCountProperty.OverrideDefaultValue<AngleGauge>(6);
        NeedleBrushProperty.OverrideDefaultValue<AngleGauge>(AvioraControlPalette.Danger);
    }

    internal new static double NormalizeValue(double value, double minimum, double maximum) => GaugeBase.NormalizeValue(value, minimum, maximum);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == MinimumProperty ||
            change.Property == MaximumProperty ||
            change.Property == TickLabelFormatProperty ||
            change.Property == TickLabelFormatterProperty ||
            change.Property == TickLabelBrushProperty ||
            change.Property == TickLabelFontSizeProperty ||
            change.Property == TickLabelFontFamilyProperty ||
            change.Property == TickLabelFontWeightProperty ||
            change.Property == FlowDirectionProperty)
        {
            _labelCacheValid = false;
            _cachedMinLabel = null;
            _cachedMaxLabel = null;
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        const double defaultWidth = 240;
        const double defaultHeight = 150;
        return new Size(
            double.IsInfinity(availableSize.Width) ? defaultWidth : Math.Min(defaultWidth, Math.Max(0, availableSize.Width)),
            double.IsInfinity(availableSize.Height) ? defaultHeight : Math.Min(defaultHeight, Math.Max(0, availableSize.Height)));
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        double width = Bounds.Width;
        double height = Bounds.Height;
        if (width < 48 || height < 48)
        {
            return;
        }

        double labelSpace = ShowTickLabels ? Math.Max(14, TickLabelFontSize + 6) : 6;
        double centerX = width / 2;
        double centerY = height - labelSpace - 8;
        double radius = Math.Min((width / 2) - labelSpace, centerY - 6);
        if (radius <= 12)
        {
            return;
        }

        int tickCount = Math.Clamp(TickCount, 0, 100);
        EnsureScaleGeometryCache(centerX, centerY, radius, ShowTicks, tickCount);

        Pen thinPen = GetThinTickPen(TickBrush);
        Pen thickPen = GetThickTickPen(TickBrush);
        if (_cachedOuterArc is not null)
        {
            context.DrawGeometry(null, thinPen, _cachedOuterArc);
        }

        if (_cachedInnerArc is not null)
        {
            context.DrawGeometry(null, thickPen, _cachedInnerArc);
        }

        if (_cachedTicksGeometry is not null)
        {
            context.DrawGeometry(null, thinPen, _cachedTicksGeometry);
        }

        if (ShowTickLabels)
        {
            EnsureLabelCache();
            if (_cachedMinLabel is not null)
            {
                context.DrawText(_cachedMinLabel, new Point(centerX - radius, centerY + 3));
            }

            if (_cachedMaxLabel is not null)
            {
                context.DrawText(_cachedMaxLabel, new Point((centerX + radius) - _cachedMaxLabel.Width, centerY + 3));
            }
        }

        double normalizedValue = NormalizeValue(Value, Minimum, Maximum);
        double angleRadians = normalizedValue * SweepAngle * Math.PI / 180.0;
        double needleLength = Math.Max(0, radius - 12);
        using (context.PushTransform(Matrix.CreateRotation(angleRadians) * Matrix.CreateTranslation(centerX, centerY)))
        {
            context.DrawLine(GetNeedlePen(NeedleBrush), default, new Point(-needleLength, 0));
        }

        context.DrawEllipse(PivotBrush, null, new Point(centerX, centerY), 7.5, 7.5);
    }

    private void EnsureScaleGeometryCache(double centerX, double centerY, double radius, bool showTicks, int tickCount)
    {
        if (_cachedOuterArc is not null &&
            _cachedCenterX == centerX &&
            _cachedCenterY == centerY &&
            _cachedRadius == radius &&
            _cachedShowTicks == showTicks &&
            _cachedTickCount == tickCount)
        {
            return;
        }

        _cachedCenterX = centerX;
        _cachedCenterY = centerY;
        _cachedRadius = radius;
        _cachedShowTicks = showTicks;
        _cachedTickCount = tickCount;

        _cachedOuterArc = CreateSemicircleArc(centerX, centerY, radius);
        _cachedInnerArc = radius > 12 ? CreateSemicircleArc(centerX, centerY, radius - 12) : null;

        if (showTicks && tickCount > 0)
        {
            var ticks = new StreamGeometry();
            using (StreamGeometryContext gc = ticks.Open())
            {
                for (int index = 0; index <= tickCount; index++)
                {
                    double angle = SweepAngle * index / tickCount;
                    gc.BeginFigure(PointOnCircle(centerX, centerY, radius, angle), false);
                    gc.LineTo(PointOnCircle(centerX, centerY, radius + 6, angle));
                    gc.EndFigure(false);
                }
            }

            _cachedTicksGeometry = ticks;
        }
        else
        {
            _cachedTicksGeometry = null;
        }
    }

    private static StreamGeometry? CreateSemicircleArc(double centerX, double centerY, double radius)
    {
        if (radius <= 0)
        {
            return null;
        }

        var geometry = new StreamGeometry();
        using (StreamGeometryContext gc = geometry.Open())
        {
            gc.BeginFigure(PointOnCircle(centerX, centerY, radius, 0), false);
            gc.ArcTo(
                PointOnCircle(centerX, centerY, radius, SweepAngle),
                new Size(radius, radius),
                0,
                false,
                SweepDirection.Clockwise);
            gc.EndFigure(false);
        }

        return geometry;
    }

    private void EnsureLabelCache()
    {
        if (_labelCacheValid)
        {
            return;
        }

        _cachedMinLabel = CreateEndpointLabel(Minimum);
        _cachedMaxLabel = CreateEndpointLabel(Maximum);
        _labelCacheValid = true;
    }

    private FormattedText CreateEndpointLabel(double value)
    {
        string labelText = TickLabelFormatter is not null
            ? FormatTickLabel(value)
            : $"{FormatTickLabel(value)}°";
        double fontSize = double.IsFinite(TickLabelFontSize) && TickLabelFontSize > 0 ? TickLabelFontSize : 11.0;
        return new FormattedText(
            labelText,
            CultureInfo.CurrentCulture,
            FlowDirection,
            new Typeface(TickLabelFontFamily, FontStyle.Normal, TickLabelFontWeight),
            fontSize,
            TickLabelBrush);
    }

    private Pen GetThinTickPen(IBrush? brush)
    {
        if (_cachedThinTickPen is null || !ReferenceEquals(_cachedThinTickBrush, brush))
        {
            _cachedThinTickBrush = brush;
            _cachedThinTickPen = new Pen(brush, 1.2);
        }

        return _cachedThinTickPen;
    }

    private Pen GetThickTickPen(IBrush? brush)
    {
        if (_cachedThickTickPen is null || !ReferenceEquals(_cachedThickTickBrush, brush))
        {
            _cachedThickTickBrush = brush;
            _cachedThickTickPen = new Pen(brush, 4, lineCap: PenLineCap.Round);
        }

        return _cachedThickTickPen;
    }

    private Pen GetNeedlePen(IBrush? brush)
    {
        if (_cachedNeedlePen is null || !ReferenceEquals(_cachedNeedleBrush, brush))
        {
            _cachedNeedleBrush = brush;
            _cachedNeedlePen = new Pen(brush, 6, lineCap: PenLineCap.Round);
        }

        return _cachedNeedlePen;
    }
}
