using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Aviora.Controls;

/// <summary>
/// Displays an angle-like value on an arc gauge with customizable angles, range zones, and content slot.
/// </summary>
public class AngleGauge : GaugeBase
{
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
    private double _cachedStartAngle;
    private double _cachedSweepAngle;
    private int _cachedTickCount = -1;
    private bool _cachedShowTicks;

    private FormattedText? _cachedMinLabel;
    private FormattedText? _cachedMaxLabel;
    private bool _labelCacheValid;

    static AngleGauge()
    {
        MaximumProperty.OverrideDefaultValue<AngleGauge>(180.0);
        StartAngleProperty.OverrideDefaultValue<AngleGauge>(180.0);
        SweepAngleProperty.OverrideDefaultValue<AngleGauge>(180.0);
        TickCountProperty.OverrideDefaultValue<AngleGauge>(6);
        NeedleBrushProperty.OverrideDefaultValue<AngleGauge>(AvioraControlPalette.Danger);
    }

    internal new static double NormalizeValue(double value, double minimum, double maximum) => GaugeBase.NormalizeValue(value, minimum, maximum);

    /// <inheritdoc />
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

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        const double defaultWidth = 240;
        const double defaultHeight = 150;
        base.MeasureOverride(availableSize);
        return new Size(
            double.IsInfinity(availableSize.Width) ? defaultWidth : Math.Min(defaultWidth, Math.Max(0, availableSize.Width)),
            double.IsInfinity(availableSize.Height) ? defaultHeight : Math.Min(defaultHeight, Math.Max(0, availableSize.Height)));
    }

    /// <inheritdoc />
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
        EnsureScaleGeometryCache(centerX, centerY, radius, StartAngle, SweepAngle, ShowTicks, tickCount);

        DrawZones(context, centerX, centerY, Math.Max(1, radius - 6), 6);
        DrawScale(context, centerX, centerY, radius);
        DrawActiveArc(context, centerX, centerY, Math.Max(1, radius - 12));
        DrawNeedle(context, centerX, centerY, radius);
        DrawPivot(context, centerX, centerY, radius);
    }

    /// <summary>Renders the gauge scale arcs, tick marks, and endpoint labels.</summary>
    protected virtual void DrawScale(DrawingContext context, double centerX, double centerY, double radius)
    {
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
            Point startPt = PointOnCircle(centerX, centerY, radius, StartAngle);
            Point endPt = PointOnCircle(centerX, centerY, radius, StartAngle + SweepAngle);
            if (_cachedMinLabel is not null)
            {
                context.DrawText(_cachedMinLabel, new Point(startPt.X, startPt.Y + 3));
            }

            if (_cachedMaxLabel is not null)
            {
                context.DrawText(_cachedMaxLabel, new Point(endPt.X - _cachedMaxLabel.Width, endPt.Y + 3));
            }
        }
    }

    /// <summary>Renders the indicator needle at the current value angle.</summary>
    protected virtual void DrawNeedle(DrawingContext context, double centerX, double centerY, double radius)
    {
        double normalizedValue = NormalizeValue(Value, Minimum, Maximum);
        double angleRadians = (StartAngle + (normalizedValue * SweepAngle)) * Math.PI / 180.0;
        double needleLength = Math.Max(0, radius - 12);
        using (context.PushTransform(Matrix.CreateRotation(angleRadians) * Matrix.CreateTranslation(centerX, centerY)))
        {
            context.DrawLine(GetNeedlePen(NeedleBrush), default, new Point(needleLength, 0));
        }
    }

    /// <summary>Renders the central pivot cap of the needle.</summary>
    protected virtual void DrawPivot(DrawingContext context, double centerX, double centerY, double radius) =>
        context.DrawEllipse(PivotBrush, null, new Point(centerX, centerY), 7.5, 7.5);

    private void EnsureScaleGeometryCache(
        double centerX,
        double centerY,
        double radius,
        double startAngle,
        double sweepAngle,
        bool showTicks,
        int tickCount)
    {
        if (_cachedOuterArc is not null &&
            _cachedCenterX == centerX &&
            _cachedCenterY == centerY &&
            _cachedRadius == radius &&
            _cachedStartAngle == startAngle &&
            _cachedSweepAngle == sweepAngle &&
            _cachedShowTicks == showTicks &&
            _cachedTickCount == tickCount)
        {
            return;
        }

        _cachedCenterX = centerX;
        _cachedCenterY = centerY;
        _cachedRadius = radius;
        _cachedStartAngle = startAngle;
        _cachedSweepAngle = sweepAngle;
        _cachedShowTicks = showTicks;
        _cachedTickCount = tickCount;

        _cachedOuterArc = radius > 0 ? CreateArcGeometry(centerX, centerY, radius, startAngle, sweepAngle) : null;
        _cachedInnerArc = radius > 12 ? CreateArcGeometry(centerX, centerY, radius - 12, startAngle, sweepAngle) : null;

        if (showTicks && tickCount > 0)
        {
            var ticks = new StreamGeometry();
            using (StreamGeometryContext gc = ticks.Open())
            {
                for (int index = 0; index <= tickCount; index++)
                {
                    double angle = startAngle + (sweepAngle * index / tickCount);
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
