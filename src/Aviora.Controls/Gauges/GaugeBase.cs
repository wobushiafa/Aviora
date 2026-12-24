using System.Collections.Specialized;
using System.Globalization;
using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Metadata;

namespace Aviora.Controls;

/// <summary>Shared value, scale, label, zone, content slot, and needle behavior for gauge controls.</summary>
[TemplatePart(ContentPresenterPartName, typeof(ContentPresenter))]
public abstract class GaugeBase : RangeBase
{
    /// <summary>The name of the optional center content presenter template part.</summary>
    public const string ContentPresenterPartName = "PART_ContentPresenter";

    /// <summary>Defines the <see cref="ShowTicks"/> property.</summary>
    public static readonly StyledProperty<bool> ShowTicksProperty =
        AvaloniaProperty.Register<GaugeBase, bool>(nameof(ShowTicks), true);

    /// <summary>Defines the <see cref="TickCount"/> property.</summary>
    public static readonly StyledProperty<int> TickCountProperty =
        AvaloniaProperty.Register<GaugeBase, int>(nameof(TickCount), 20);

    /// <summary>Defines the <see cref="TickBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush> TickBrushProperty =
        AvaloniaProperty.Register<GaugeBase, IBrush>(nameof(TickBrush), AvioraControlPalette.Accent);

    /// <summary>Defines the <see cref="ShowTickLabels"/> property.</summary>
    public static readonly StyledProperty<bool> ShowTickLabelsProperty =
        AvaloniaProperty.Register<GaugeBase, bool>(nameof(ShowTickLabels), true);

    /// <summary>Defines the <see cref="TickLabelFormat"/> property.</summary>
    public static readonly StyledProperty<string?> TickLabelFormatProperty =
        AvaloniaProperty.Register<GaugeBase, string?>(nameof(TickLabelFormat), "0.##");

    /// <summary>Defines the <see cref="TickLabelFormatter"/> property.</summary>
    public static readonly StyledProperty<Func<double, string?>?> TickLabelFormatterProperty =
        AvaloniaProperty.Register<GaugeBase, Func<double, string?>?>(nameof(TickLabelFormatter));

    /// <summary>Defines the <see cref="TickLabelBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush> TickLabelBrushProperty =
        AvaloniaProperty.Register<GaugeBase, IBrush>(nameof(TickLabelBrush), AvioraControlPalette.TextMuted);

    /// <summary>Defines the <see cref="TickLabelFontSize"/> property.</summary>
    public static readonly StyledProperty<double> TickLabelFontSizeProperty =
        AvaloniaProperty.Register<GaugeBase, double>(
            nameof(TickLabelFontSize),
            11.0,
            validate: value => double.IsFinite(value) && value > 0);

    /// <summary>Defines the <see cref="TickLabelFontFamily"/> property.</summary>
    public static readonly StyledProperty<FontFamily> TickLabelFontFamilyProperty =
        AvaloniaProperty.Register<GaugeBase, FontFamily>(nameof(TickLabelFontFamily), FontFamily.Default);

    /// <summary>Defines the <see cref="TickLabelFontWeight"/> property.</summary>
    public static readonly StyledProperty<FontWeight> TickLabelFontWeightProperty =
        AvaloniaProperty.Register<GaugeBase, FontWeight>(nameof(TickLabelFontWeight), FontWeight.Normal);

    /// <summary>Defines the <see cref="NeedleBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush> NeedleBrushProperty =
        AvaloniaProperty.Register<GaugeBase, IBrush>(nameof(NeedleBrush), AvioraControlPalette.AccentStrong);

    /// <summary>Defines the <see cref="PivotBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush> PivotBrushProperty =
        AvaloniaProperty.Register<GaugeBase, IBrush>(nameof(PivotBrush), AvioraControlPalette.AccentStrong);

    /// <summary>
    /// Defines the <see cref="StartAngle"/> property in standard screen degrees
    /// (<c>0°</c> = 3 o'clock, <c>90°</c> = 6 o'clock, <c>180°</c> = 9 o'clock, <c>-90°</c>/<c>270°</c> = 12 o'clock, increasing clockwise; matches <see cref="ProgressRing.StartAngle"/>).
    /// </summary>
    public static readonly StyledProperty<double> StartAngleProperty =
        AvaloniaProperty.Register<GaugeBase, double>(
            nameof(StartAngle),
            180.0,
            validate: double.IsFinite);

    /// <summary>Defines the <see cref="SweepAngle"/> property (clockwise angular span in degrees).</summary>
    public static readonly StyledProperty<double> SweepAngleProperty =
        AvaloniaProperty.Register<GaugeBase, double>(
            nameof(SweepAngle),
            180.0,
            validate: value => double.IsFinite(value) && value > 0 && value <= 360);

    /// <summary>Defines the <see cref="ActiveArcBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> ActiveArcBrushProperty =
        AvaloniaProperty.Register<GaugeBase, IBrush?>(nameof(ActiveArcBrush));

    /// <summary>Defines the <see cref="ActiveArcThickness"/> property.</summary>
    public static readonly StyledProperty<double> ActiveArcThicknessProperty =
        AvaloniaProperty.Register<GaugeBase, double>(
            nameof(ActiveArcThickness),
            4.0,
            validate: value => double.IsFinite(value) && value > 0);

    /// <summary>Defines the <see cref="Content"/> property.</summary>
    public static readonly StyledProperty<object?> ContentProperty =
        AvaloniaProperty.Register<GaugeBase, object?>(nameof(Content));

    /// <summary>Defines the <see cref="ContentTemplate"/> property.</summary>
    public static readonly StyledProperty<IDataTemplate?> ContentTemplateProperty =
        AvaloniaProperty.Register<GaugeBase, IDataTemplate?>(nameof(ContentTemplate));

    /// <summary>Defines the <see cref="HorizontalContentAlignment"/> property.</summary>
    public static readonly StyledProperty<HorizontalAlignment> HorizontalContentAlignmentProperty =
        AvaloniaProperty.Register<GaugeBase, HorizontalAlignment>(nameof(HorizontalContentAlignment), HorizontalAlignment.Center);

    /// <summary>Defines the <see cref="VerticalContentAlignment"/> property.</summary>
    public static readonly StyledProperty<VerticalAlignment> VerticalContentAlignmentProperty =
        AvaloniaProperty.Register<GaugeBase, VerticalAlignment>(nameof(VerticalContentAlignment), VerticalAlignment.Center);

    private readonly AvaloniaList<GaugeZone> _zones = [];
    private readonly List<CachedZoneVisual> _cachedZones = [];
    private bool _zoneCacheValid;
    private double _cachedZonesCenterX;
    private double _cachedZonesCenterY;
    private double _cachedZonesRadius;
    private double _cachedZonesDefaultThickness;
    private double _cachedZonesMinimum;
    private double _cachedZonesMaximum;
    private double _cachedZonesStartAngle;
    private double _cachedZonesSweepAngle;

    private Pen? _cachedActiveArcPen;
    private IBrush? _cachedActiveArcPenBrush;
    private double _cachedActiveArcPenThickness;
    private StreamGeometry? _cachedActiveArcGeometry;
    private double _cachedActiveArcCenterX;
    private double _cachedActiveArcCenterY;
    private double _cachedActiveArcRadius;
    private double _cachedActiveArcStartAngle;
    private double _cachedActiveArcSweep;

    static GaugeBase()
    {
        ValueProperty.OverrideMetadata<GaugeBase>(
            new StyledPropertyMetadata<double>(defaultBindingMode: BindingMode.OneWay));
        AffectsRender<GaugeBase>(
            MinimumProperty,
            MaximumProperty,
            ValueProperty,
            ShowTicksProperty,
            TickCountProperty,
            TickBrushProperty,
            ShowTickLabelsProperty,
            TickLabelFormatProperty,
            TickLabelFormatterProperty,
            TickLabelBrushProperty,
            TickLabelFontSizeProperty,
            TickLabelFontFamilyProperty,
            TickLabelFontWeightProperty,
            NeedleBrushProperty,
            PivotBrushProperty,
            StartAngleProperty,
            SweepAngleProperty,
            ActiveArcBrushProperty,
            ActiveArcThicknessProperty);

        ContentProperty.Changed.AddClassHandler<GaugeBase>((gauge, args) => gauge.OnContentChanged(args));
    }

    /// <summary>Initializes a new instance of the <see cref="GaugeBase"/> class.</summary>
    protected GaugeBase()
    {
        _zones.CollectionChanged += OnZonesCollectionChanged;
    }

    /// <summary>Gets or sets whether scale tick marks are drawn.</summary>
    public bool ShowTicks { get => GetValue(ShowTicksProperty); set => SetValue(ShowTicksProperty, value); }

    /// <summary>Gets or sets the number of tick intervals along the scale.</summary>
    public int TickCount { get => GetValue(TickCountProperty); set => SetValue(TickCountProperty, value); }

    /// <summary>Gets or sets the brush used to paint the scale arc and tick marks.</summary>
    public IBrush TickBrush { get => GetValue(TickBrushProperty); set => SetValue(TickBrushProperty, value); }

    /// <summary>Gets or sets whether tick labels are drawn.</summary>
    public bool ShowTickLabels { get => GetValue(ShowTickLabelsProperty); set => SetValue(ShowTickLabelsProperty, value); }

    /// <summary>Gets or sets the format string used to format tick label values.</summary>
    public string? TickLabelFormat { get => GetValue(TickLabelFormatProperty); set => SetValue(TickLabelFormatProperty, value); }

    /// <summary>Gets or sets a custom delegate that formats tick label values.</summary>
    public Func<double, string?>? TickLabelFormatter { get => GetValue(TickLabelFormatterProperty); set => SetValue(TickLabelFormatterProperty, value); }

    /// <summary>Gets or sets the brush used to draw tick labels.</summary>
    public IBrush TickLabelBrush { get => GetValue(TickLabelBrushProperty); set => SetValue(TickLabelBrushProperty, value); }

    /// <summary>Gets or sets the font size of tick labels.</summary>
    public double TickLabelFontSize { get => GetValue(TickLabelFontSizeProperty); set => SetValue(TickLabelFontSizeProperty, value); }

    /// <summary>Gets or sets the font family of tick labels.</summary>
    public FontFamily TickLabelFontFamily { get => GetValue(TickLabelFontFamilyProperty); set => SetValue(TickLabelFontFamilyProperty, value); }

    /// <summary>Gets or sets the font weight of tick labels.</summary>
    public FontWeight TickLabelFontWeight { get => GetValue(TickLabelFontWeightProperty); set => SetValue(TickLabelFontWeightProperty, value); }

    /// <summary>Gets or sets the brush used to paint the indicator needle.</summary>
    public IBrush NeedleBrush { get => GetValue(NeedleBrushProperty); set => SetValue(NeedleBrushProperty, value); }

    /// <summary>Gets or sets the brush used to paint the central needle pivot.</summary>
    public IBrush PivotBrush { get => GetValue(PivotBrushProperty); set => SetValue(PivotBrushProperty, value); }

    /// <summary>
    /// Gets or sets the starting angle of the gauge scale in standard screen degrees
    /// (<c>0°</c> = 3 o'clock, <c>180°</c> = 9 o'clock, <c>-90°</c>/<c>270°</c> = 12 o'clock, increasing clockwise).
    /// </summary>
    public double StartAngle { get => GetValue(StartAngleProperty); set => SetValue(StartAngleProperty, value); }

    /// <summary>Gets or sets the clockwise angular span of the gauge scale in degrees.</summary>
    public double SweepAngle { get => GetValue(SweepAngleProperty); set => SetValue(SweepAngleProperty, value); }

    /// <summary>Gets or sets an optional brush used to draw the filled active arc up to the current value.</summary>
    public IBrush? ActiveArcBrush { get => GetValue(ActiveArcBrushProperty); set => SetValue(ActiveArcBrushProperty, value); }

    /// <summary>Gets or sets the stroke thickness of the active value arc.</summary>
    public double ActiveArcThickness { get => GetValue(ActiveArcThicknessProperty); set => SetValue(ActiveArcThicknessProperty, value); }

    /// <summary>Gets or sets the optional content displayed inside the gauge content slot.</summary>
    [Content]
    public object? Content { get => GetValue(ContentProperty); set => SetValue(ContentProperty, value); }

    /// <summary>Gets or sets the data template used to render <see cref="Content"/>.</summary>
    public IDataTemplate? ContentTemplate { get => GetValue(ContentTemplateProperty); set => SetValue(ContentTemplateProperty, value); }

    /// <summary>Gets or sets the horizontal alignment of <see cref="Content"/>.</summary>
    public HorizontalAlignment HorizontalContentAlignment { get => GetValue(HorizontalContentAlignmentProperty); set => SetValue(HorizontalContentAlignmentProperty, value); }

    /// <summary>Gets or sets the vertical alignment of <see cref="Content"/>.</summary>
    public VerticalAlignment VerticalContentAlignment { get => GetValue(VerticalContentAlignmentProperty); set => SetValue(VerticalContentAlignmentProperty, value); }

    /// <summary>Gets the collection of colored range zones rendered along the gauge scale.</summary>
    public AvaloniaList<GaugeZone> Zones => _zones;

    internal int ZoneCacheBuildCount { get; private set; }

    internal int ActiveArcPenBuildCount { get; private set; }

    /// <summary>Called when the <see cref="Zones"/> collection or any zone property changes.</summary>
    protected virtual void OnZonesChanged()
    {
        _zoneCacheValid = false;
        InvalidateVisual();
    }

    private void OnContentChanged(AvaloniaPropertyChangedEventArgs args)
    {
        if (args.OldValue is ILogical oldChild)
        {
            LogicalChildren.Remove(oldChild);
        }

        if (args.NewValue is ILogical newChild)
        {
            LogicalChildren.Add(newChild);
        }
    }

    private void OnZonesCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems is not null)
        {
            foreach (object? item in e.OldItems)
            {
                if (item is GaugeZone zone)
                {
                    zone.Changed -= OnZoneItemChanged;
                    LogicalChildren.Remove(zone);
                }
            }
        }

        if (e.Action == NotifyCollectionChangedAction.Reset)
        {
            for (int i = LogicalChildren.Count - 1; i >= 0; i--)
            {
                if (LogicalChildren[i] is GaugeZone zone)
                {
                    zone.Changed -= OnZoneItemChanged;
                    LogicalChildren.RemoveAt(i);
                }
            }

            foreach (GaugeZone zone in _zones)
            {
                zone.Changed += OnZoneItemChanged;
                LogicalChildren.Add(zone);
            }
        }
        else if (e.NewItems is not null)
        {
            foreach (object? item in e.NewItems)
            {
                if (item is GaugeZone zone)
                {
                    zone.Changed += OnZoneItemChanged;
                    LogicalChildren.Add(zone);
                }
            }
        }

        OnZonesChanged();
    }

    private void OnZoneItemChanged(object? sender, EventArgs e) => OnZonesChanged();

    /// <summary>Normalizes a value into the clamped <c>[0, 1]</c> range between <paramref name="minimum"/> and <paramref name="maximum"/>.</summary>
    protected static double NormalizeValue(double value, double minimum, double maximum) =>
        !double.IsFinite(value) || !double.IsFinite(minimum) || !double.IsFinite(maximum) || maximum <= minimum
            ? 0 : Math.Clamp((value - minimum) / (maximum - minimum), 0, 1);

    /// <summary>Formats a scale value into its display label using <see cref="TickLabelFormatter"/> or <see cref="TickLabelFormat"/>.</summary>
    protected string FormatTickLabel(double value)
    {
        if (TickLabelFormatter != null) return TickLabelFormatter(value) ?? string.Empty;
        try { return value.ToString(TickLabelFormat, CultureInfo.CurrentCulture); }
        catch (FormatException) { return value.ToString(CultureInfo.CurrentCulture); }
    }

    /// <summary>Determines whether a tick label should be drawn for the specified tick index and interval.</summary>
    protected static bool ShouldDrawTickLabel(int index, int tickCount, int interval) => index == 0 || index == tickCount || index % Math.Max(1, interval) == 0;

    /// <summary>
    /// Computes a point on a circle at the specified angle in standard screen degrees
    /// (<c>0°</c> = 3 o'clock, <c>90°</c> = 6 o'clock, <c>180°</c> = 9 o'clock, <c>-90°</c>/<c>270°</c> = 12 o'clock, increasing clockwise).
    /// </summary>
    protected static Point PointOnCircle(double centerX, double centerY, double radius, double angleDegrees)
    {
        double radians = angleDegrees * Math.PI / 180.0;
        return new Point(centerX + (radius * Math.Cos(radians)), centerY + (radius * Math.Sin(radians)));
    }

    /// <summary>Creates an open circular arc <see cref="StreamGeometry"/> for the specified center, radius, and angular sweep.</summary>
    protected static StreamGeometry CreateArcGeometry(
        double centerX,
        double centerY,
        double radius,
        double startAngleDegrees,
        double sweepAngleDegrees)
    {
        double clampedSweep = Math.Clamp(sweepAngleDegrees, 0.001, 359.99);
        var geometry = new StreamGeometry();
        using (StreamGeometryContext gc = geometry.Open())
        {
            gc.BeginFigure(PointOnCircle(centerX, centerY, radius, startAngleDegrees), false);
            gc.ArcTo(
                PointOnCircle(centerX, centerY, radius, startAngleDegrees + clampedSweep),
                new Size(radius, radius),
                0,
                clampedSweep > 180.0,
                SweepDirection.Clockwise);
            gc.EndFigure(false);
        }

        return geometry;
    }

    /// <summary>Renders all configured <see cref="Zones"/> along the gauge arc.</summary>
    protected virtual void DrawZones(DrawingContext context, double centerX, double centerY, double radius, double defaultThickness)
    {
        if (_zones.Count == 0 || radius <= 0 || Maximum <= Minimum)
        {
            return;
        }

        EnsureZoneCache(centerX, centerY, radius, defaultThickness);
        Point center = new(centerX, centerY);

        for (int i = 0; i < _cachedZones.Count; i++)
        {
            CachedZoneVisual cached = _cachedZones[i];
            if (cached.IsFullCircle)
            {
                if (cached.Opacity < 1.0)
                {
                    using (context.PushOpacity(cached.Opacity))
                    {
                        context.DrawEllipse(null, cached.Pen, center, radius, radius);
                    }
                }
                else
                {
                    context.DrawEllipse(null, cached.Pen, center, radius, radius);
                }

                continue;
            }

            if (cached.Geometry is null)
            {
                continue;
            }

            if (cached.Opacity < 1.0)
            {
                using (context.PushOpacity(cached.Opacity))
                {
                    context.DrawGeometry(null, cached.Pen, cached.Geometry);
                }
            }
            else
            {
                context.DrawGeometry(null, cached.Pen, cached.Geometry);
            }
        }
    }

    /// <summary>Renders the active progress arc from <see cref="StartAngle"/> up to the current value.</summary>
    protected virtual void DrawActiveArc(DrawingContext context, double centerX, double centerY, double radius)
    {
        if (ActiveArcBrush is null || radius <= 0)
        {
            return;
        }

        double progress = NormalizeValue(Value, Minimum, Maximum);
        if (progress <= 0.0001)
        {
            return;
        }

        double sweep = progress * SweepAngle;
        Pen pen = GetActiveArcPen(ActiveArcBrush, ActiveArcThickness);
        if (sweep >= 359.9)
        {
            context.DrawEllipse(null, pen, new Point(centerX, centerY), radius, radius);
            return;
        }

        StreamGeometry arc = GetCachedActiveArcGeometry(centerX, centerY, radius, StartAngle, sweep);
        context.DrawGeometry(null, pen, arc);
    }

    private void EnsureZoneCache(double centerX, double centerY, double radius, double defaultThickness)
    {
        double minimum = Minimum;
        double maximum = Maximum;
        double startAngle = StartAngle;
        double sweepAngle = SweepAngle;

        if (_zoneCacheValid &&
            _cachedZonesCenterX == centerX &&
            _cachedZonesCenterY == centerY &&
            _cachedZonesRadius == radius &&
            _cachedZonesDefaultThickness == defaultThickness &&
            _cachedZonesMinimum == minimum &&
            _cachedZonesMaximum == maximum &&
            _cachedZonesStartAngle == startAngle &&
            _cachedZonesSweepAngle == sweepAngle)
        {
            return;
        }

        _cachedZonesCenterX = centerX;
        _cachedZonesCenterY = centerY;
        _cachedZonesRadius = radius;
        _cachedZonesDefaultThickness = defaultThickness;
        _cachedZonesMinimum = minimum;
        _cachedZonesMaximum = maximum;
        _cachedZonesStartAngle = startAngle;
        _cachedZonesSweepAngle = sweepAngle;
        _cachedZones.Clear();
        _zoneCacheValid = true;
        ZoneCacheBuildCount++;

        for (int i = 0; i < _zones.Count; i++)
        {
            GaugeZone zone = _zones[i];
            if (zone.Brush is null || zone.Opacity <= 0)
            {
                continue;
            }

            double from = NormalizeValue(Math.Min(zone.From, zone.To), minimum, maximum);
            double to = NormalizeValue(Math.Max(zone.From, zone.To), minimum, maximum);
            double span = to - from;
            if (span <= 0.0001)
            {
                continue;
            }

            double zoneStart = startAngle + (from * sweepAngle);
            double zoneSweep = span * sweepAngle;
            double thickness = double.IsFinite(zone.Thickness) && zone.Thickness > 0 ? zone.Thickness : defaultThickness;
            Pen pen = new(zone.Brush, thickness, lineCap: PenLineCap.Flat);

            if (zoneSweep >= 359.9)
            {
                _cachedZones.Add(new CachedZoneVisual(pen, null, zone.Opacity, IsFullCircle: true));
            }
            else
            {
                StreamGeometry arc = CreateArcGeometry(centerX, centerY, radius, zoneStart, zoneSweep);
                _cachedZones.Add(new CachedZoneVisual(pen, arc, zone.Opacity, IsFullCircle: false));
            }
        }
    }

    private Pen GetActiveArcPen(IBrush brush, double thickness)
    {
        if (_cachedActiveArcPen is null ||
            !ReferenceEquals(_cachedActiveArcPenBrush, brush) ||
            _cachedActiveArcPenThickness != thickness)
        {
            _cachedActiveArcPenBrush = brush;
            _cachedActiveArcPenThickness = thickness;
            _cachedActiveArcPen = new Pen(brush, thickness, lineCap: PenLineCap.Round);
            ActiveArcPenBuildCount++;
        }

        return _cachedActiveArcPen;
    }

    private StreamGeometry GetCachedActiveArcGeometry(
        double centerX,
        double centerY,
        double radius,
        double startAngle,
        double sweep)
    {
        if (_cachedActiveArcGeometry is null ||
            _cachedActiveArcCenterX != centerX ||
            _cachedActiveArcCenterY != centerY ||
            _cachedActiveArcRadius != radius ||
            _cachedActiveArcStartAngle != startAngle ||
            _cachedActiveArcSweep != sweep)
        {
            _cachedActiveArcCenterX = centerX;
            _cachedActiveArcCenterY = centerY;
            _cachedActiveArcRadius = radius;
            _cachedActiveArcStartAngle = startAngle;
            _cachedActiveArcSweep = sweep;
            _cachedActiveArcGeometry = CreateArcGeometry(centerX, centerY, radius, startAngle, sweep);
        }

        return _cachedActiveArcGeometry;
    }

    private sealed record CachedZoneVisual(
        Pen Pen,
        StreamGeometry? Geometry,
        double Opacity,
        bool IsFullCircle);
}
