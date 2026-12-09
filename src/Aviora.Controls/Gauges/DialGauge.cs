using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Aviora.Controls;

/// <summary>
/// Displays a value within a range on a customizable radial dial with optional zones, active arc, and center content slot.
/// </summary>
public class DialGauge : GaugeBase
{
    private readonly Dictionary<int, FormattedText> _tickLabelCache = [];

    // Cached static scale geometry & pens (rebuilt only on layout/scale/style changes, never on Value change).
    private StreamGeometry? _cachedArcGeometry;
    private readonly StreamGeometry?[] _cachedMajorTicks = new StreamGeometry?[3];
    private readonly StreamGeometry?[] _cachedMinorTicks = new StreamGeometry?[3];
    private StreamGeometry? _cachedNeedleGeometry;
    private double _cachedCenterX;
    private double _cachedCenterY;
    private double _cachedRadius;
    private double _cachedStartAngle;
    private double _cachedSweepAngle;
    private int _cachedTickCount = -1;
    private int _cachedTickLabelInterval = -1;
    private bool _cachedShowTicks;
    private DialGaugeTickColorMode _cachedTickColorMode;

    private Pen? _cachedArcPen;
    private IBrush? _cachedArcBrush;
    private readonly Pen?[] _cachedMajorPens = new Pen?[3];
    private readonly IBrush?[] _cachedMajorBrushes = new IBrush?[3];
    private readonly Pen?[] _cachedMinorPens = new Pen?[3];
    private readonly IBrush?[] _cachedMinorBrushes = new IBrush?[3];

    /// <summary>Defines the <see cref="TickColorMode"/> property.</summary>
    public static readonly StyledProperty<DialGaugeTickColorMode> TickColorModeProperty =
        AvaloniaProperty.Register<DialGauge, DialGaugeTickColorMode>(nameof(TickColorMode));

    /// <summary>Defines the <see cref="LowRangeBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush> LowRangeBrushProperty =
        AvaloniaProperty.Register<DialGauge, IBrush>(
            nameof(LowRangeBrush),
            AvioraControlPalette.Accent);

    /// <summary>Defines the <see cref="MediumRangeBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush> MediumRangeBrushProperty =
        AvaloniaProperty.Register<DialGauge, IBrush>(
            nameof(MediumRangeBrush),
            AvioraControlPalette.Warning);

    /// <summary>Defines the <see cref="HighRangeBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush> HighRangeBrushProperty =
        AvaloniaProperty.Register<DialGauge, IBrush>(
            nameof(HighRangeBrush),
            AvioraControlPalette.Danger);

    /// <summary>Defines the <see cref="TickLabelInterval"/> property.</summary>
    public static readonly StyledProperty<int> TickLabelIntervalProperty =
        AvaloniaProperty.Register<DialGauge, int>(nameof(TickLabelInterval), 5);

    static DialGauge()
    {
        StartAngleProperty.OverrideDefaultValue<DialGauge>(-15.0);
        SweepAngleProperty.OverrideDefaultValue<DialGauge>(210.0);
        AffectsRender<DialGauge>(
            TickColorModeProperty,
            LowRangeBrushProperty,
            MediumRangeBrushProperty,
            HighRangeBrushProperty,
            TickLabelIntervalProperty);
    }

    /// <summary>Gets or sets how ticks are colored along the dial scale.</summary>
    public DialGaugeTickColorMode TickColorMode { get => GetValue(TickColorModeProperty); set => SetValue(TickColorModeProperty, value); }

    /// <summary>Gets or sets the tick brush used for the lower portion of the scale when <see cref="TickColorMode"/> is <see cref="DialGaugeTickColorMode.Range"/>.</summary>
    public IBrush LowRangeBrush { get => GetValue(LowRangeBrushProperty); set => SetValue(LowRangeBrushProperty, value); }

    /// <summary>Gets or sets the tick brush used for the middle portion of the scale when <see cref="TickColorMode"/> is <see cref="DialGaugeTickColorMode.Range"/>.</summary>
    public IBrush MediumRangeBrush { get => GetValue(MediumRangeBrushProperty); set => SetValue(MediumRangeBrushProperty, value); }

    /// <summary>Gets or sets the tick brush used for the upper portion of the scale when <see cref="TickColorMode"/> is <see cref="DialGaugeTickColorMode.Range"/>.</summary>
    public IBrush HighRangeBrush { get => GetValue(HighRangeBrushProperty); set => SetValue(HighRangeBrushProperty, value); }

    /// <summary>Gets or sets the step interval between labeled major ticks.</summary>
    public int TickLabelInterval { get => GetValue(TickLabelIntervalProperty); set => SetValue(TickLabelIntervalProperty, value); }
    internal new static double NormalizeValue(double value, double minimum, double maximum) => GaugeBase.NormalizeValue(value, minimum, maximum);
    internal new string FormatTickLabel(double value) => base.FormatTickLabel(value);

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == MinimumProperty ||
            change.Property == MaximumProperty ||
            change.Property == TickCountProperty ||
            change.Property == TickLabelIntervalProperty ||
            change.Property == TickLabelFormatProperty ||
            change.Property == TickLabelFormatterProperty ||
            change.Property == TickLabelBrushProperty ||
            change.Property == TickLabelFontSizeProperty ||
            change.Property == TickLabelFontFamilyProperty ||
            change.Property == TickLabelFontWeightProperty ||
            change.Property == FlowDirectionProperty)
        {
            _tickLabelCache.Clear();
        }
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        const double defaultWidth = 240;
        const double defaultHeight = 180;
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

        double centerX = width / 2;
        double centerY = SweepAngle > 240 ? height / 2 : Math.Min(height - 16, height * 0.72);
        double labelSpace = ShowTickLabels ? Math.Max(12, TickLabelFontSize + 5) : 4;
        double maxVerticalRadius = SweepAngle > 240
            ? (height / 2) - labelSpace - 4
            : centerY - labelSpace - 4;
        double radius = Math.Min((width / 2) - labelSpace - 4, maxVerticalRadius);
        if (radius <= 12)
        {
            return;
        }

        int tickCount = Math.Clamp(TickCount, 0, 200);
        EnsureGeometryCache(centerX, centerY, radius, StartAngle, SweepAngle, ShowTicks, tickCount, TickLabelInterval, TickColorMode);

        DrawZones(context, centerX, centerY, Math.Max(1, radius - 3), 6);
        if ((ShowTicks || ShowTickLabels) && tickCount > 0)
        {
            DrawScale(context, centerX, centerY, radius, tickCount);
        }

        DrawActiveArc(context, centerX, centerY, radius);
        DrawNeedle(context, centerX, centerY, radius);
        DrawPivot(context, centerX, centerY, radius);
    }

    internal new static bool ShouldDrawTickLabel(int index, int tickCount, int interval) =>
        GaugeBase.ShouldDrawTickLabel(index, tickCount, interval);

    private void EnsureGeometryCache(
        double centerX,
        double centerY,
        double radius,
        double startAngle,
        double sweepAngle,
        bool showTicks,
        int tickCount,
        int tickLabelInterval,
        DialGaugeTickColorMode tickColorMode)
    {
        if (_cachedRadius != radius || _cachedNeedleGeometry is null)
        {
            double needleLength = Math.Max(8, radius - 14);
            double halfBase = Math.Clamp(radius * 0.025, 1.5, 3.5);
            var needle = new StreamGeometry();
            using (StreamGeometryContext gc = needle.Open())
            {
                gc.BeginFigure(new Point(0, -halfBase), true);
                gc.LineTo(new Point(-needleLength, 0));
                gc.LineTo(new Point(0, halfBase));
                gc.EndFigure(true);
            }

            _cachedNeedleGeometry = needle;
        }

        if (_cachedArcGeometry is not null &&
            _cachedCenterX == centerX &&
            _cachedCenterY == centerY &&
            _cachedRadius == radius &&
            _cachedStartAngle == startAngle &&
            _cachedSweepAngle == sweepAngle &&
            _cachedShowTicks == showTicks &&
            _cachedTickCount == tickCount &&
            _cachedTickLabelInterval == tickLabelInterval &&
            _cachedTickColorMode == tickColorMode)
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
        _cachedTickLabelInterval = tickLabelInterval;
        _cachedTickColorMode = tickColorMode;

        _cachedArcGeometry = CreateArcGeometry(centerX, centerY, radius, startAngle, sweepAngle);

        Array.Clear(_cachedMajorTicks);
        Array.Clear(_cachedMinorTicks);

        if (!showTicks || tickCount <= 0)
        {
            return;
        }

        int bucketCount = tickColorMode == DialGaugeTickColorMode.Range ? 3 : 1;
        var majorContexts = new StreamGeometryContext?[bucketCount];
        var minorContexts = new StreamGeometryContext?[bucketCount];
        try
        {
            for (int index = 0; index <= tickCount; index++)
            {
                double progress = index / (double)tickCount;
                double angle = startAngle + (progress * sweepAngle);
                bool isMajor = ShouldDrawTickLabel(index, tickCount, tickLabelInterval);
                int bucket = tickColorMode == DialGaugeTickColorMode.Range ? ResolveRangeBucket(progress) : 0;
                double tickLength = isMajor ? 9 : 5;

                StreamGeometryContext gc;
                if (isMajor)
                {
                    if (majorContexts[bucket] is null)
                    {
                        var geom = new StreamGeometry();
                        _cachedMajorTicks[bucket] = geom;
                        majorContexts[bucket] = geom.Open();
                    }

                    gc = majorContexts[bucket]!;
                }
                else
                {
                    if (minorContexts[bucket] is null)
                    {
                        var geom = new StreamGeometry();
                        _cachedMinorTicks[bucket] = geom;
                        minorContexts[bucket] = geom.Open();
                    }

                    gc = minorContexts[bucket]!;
                }

                gc.BeginFigure(PointOnCircle(centerX, centerY, radius, angle), false);
                gc.LineTo(PointOnCircle(centerX, centerY, radius - tickLength, angle));
                gc.EndFigure(false);
            }
        }
        finally
        {
            for (int i = 0; i < bucketCount; i++)
            {
                majorContexts[i]?.Dispose();
                minorContexts[i]?.Dispose();
            }
        }
    }

    /// <summary>Renders the dial arc, major and minor tick marks, and tick labels.</summary>
    protected virtual void DrawScale(
        DrawingContext context,
        double centerX,
        double centerY,
        double radius,
        int tickCount)
    {
        if (SweepAngle >= 359.9)
        {
            context.DrawEllipse(null, GetArcPen(TickBrush), new Point(centerX, centerY), radius, radius);
        }
        else if (_cachedArcGeometry is not null)
        {
            context.DrawGeometry(null, GetArcPen(TickBrush), _cachedArcGeometry);
        }

        if (ShowTicks)
        {
            int bucketCount = TickColorMode == DialGaugeTickColorMode.Range ? 3 : 1;
            for (int bucket = 0; bucket < bucketCount; bucket++)
            {
                IBrush brush = ResolveBucketBrush(bucket);
                if (_cachedMinorTicks[bucket] is { } minorGeom)
                {
                    context.DrawGeometry(null, GetTickPen(_cachedMinorPens, _cachedMinorBrushes, bucket, brush, 1), minorGeom);
                }

                if (_cachedMajorTicks[bucket] is { } majorGeom)
                {
                    context.DrawGeometry(null, GetTickPen(_cachedMajorPens, _cachedMajorBrushes, bucket, brush, 2), majorGeom);
                }
            }
        }

        if (ShowTickLabels)
        {
            double labelRadius = radius - Math.Max(15, TickLabelFontSize + 7);
            for (int index = 0; index <= tickCount; index++)
            {
                if (!ShouldDrawTickLabel(index, tickCount, TickLabelInterval))
                {
                    continue;
                }

                double progress = index / (double)tickCount;
                double angle = StartAngle + (progress * SweepAngle);
                DrawTickLabel(context, index, tickCount, centerX, centerY, labelRadius, angle);
            }
        }
    }

    private void DrawTickLabel(
        DrawingContext context,
        int index,
        int tickCount,
        double centerX,
        double centerY,
        double radius,
        double angle)
    {
        if (!_tickLabelCache.TryGetValue(index, out FormattedText? text))
        {
            double progress = index / (double)tickCount;
            double value = Minimum + (progress * (Maximum - Minimum));
            double fontSize = double.IsFinite(TickLabelFontSize) && TickLabelFontSize > 0 ? TickLabelFontSize : 11.0;
            text = new FormattedText(
                FormatTickLabel(value),
                CultureInfo.CurrentCulture,
                FlowDirection,
                new Typeface(TickLabelFontFamily, FontStyle.Normal, TickLabelFontWeight),
                fontSize,
                TickLabelBrush);
            _tickLabelCache[index] = text;
        }

        Point position = PointOnCircle(centerX, centerY, radius, angle);
        context.DrawText(text, new Point(position.X - (text.Width / 2), position.Y - (text.Height / 2)));
    }

    private static int ResolveRangeBucket(double progress) => progress switch
    {
        < 0.6 => 0,
        < 0.8 => 1,
        _ => 2,
    };

    private IBrush ResolveBucketBrush(int bucket)
    {
        if (TickColorMode != DialGaugeTickColorMode.Range)
        {
            return TickBrush;
        }

        return bucket switch
        {
            0 => LowRangeBrush,
            1 => MediumRangeBrush,
            _ => HighRangeBrush,
        };
    }

    private Pen GetArcPen(IBrush? brush)
    {
        if (_cachedArcPen is null || !ReferenceEquals(_cachedArcBrush, brush))
        {
            _cachedArcBrush = brush;
            _cachedArcPen = new Pen(brush, 1);
        }

        return _cachedArcPen;
    }

    private static Pen GetTickPen(Pen?[] pens, IBrush?[] brushes, int bucket, IBrush? brush, double thickness)
    {
        if (pens[bucket] is null || !ReferenceEquals(brushes[bucket], brush))
        {
            brushes[bucket] = brush;
            pens[bucket] = new Pen(brush, thickness, lineCap: PenLineCap.Round);
        }

        return pens[bucket]!;
    }

    /// <summary>Renders the tapered indicator needle rotated to the current value.</summary>
    protected virtual void DrawNeedle(
        DrawingContext context,
        double centerX,
        double centerY,
        double radius)
    {
        if (_cachedNeedleGeometry is not null)
        {
            double angle = StartAngle + (NormalizeValue(Value, Minimum, Maximum) * SweepAngle);
            using (context.PushTransform(Matrix.CreateRotation(angle * Math.PI / 180.0) * Matrix.CreateTranslation(centerX, centerY)))
            {
                context.DrawGeometry(NeedleBrush, null, _cachedNeedleGeometry);
            }
        }
    }

    /// <summary>Renders the central pivot cap of the dial needle.</summary>
    protected virtual void DrawPivot(
        DrawingContext context,
        double centerX,
        double centerY,
        double radius)
    {
        double pivotRadius = Math.Clamp(radius * 0.055, 4, 7);
        context.DrawEllipse(PivotBrush, null, new Point(centerX, centerY), pivotRadius, pivotRadius);
    }
}
