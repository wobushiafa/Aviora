using System.Collections.Specialized;
using System.Globalization;
using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Metadata;

namespace Aviora.Controls;

#pragma warning disable CS1591

/// <summary>Shared value, scale, label, zone, content slot, and needle behavior for gauge controls.</summary>
[TemplatePart(ContentPresenterPartName, typeof(ContentPresenter))]
public abstract class GaugeBase : RangeBase
{
    /// <summary>The name of the optional center content presenter template part.</summary>
    public const string ContentPresenterPartName = "PART_ContentPresenter";

    public static readonly StyledProperty<bool> ShowTicksProperty =
        AvaloniaProperty.Register<GaugeBase, bool>(nameof(ShowTicks), true);
    public static readonly StyledProperty<int> TickCountProperty =
        AvaloniaProperty.Register<GaugeBase, int>(nameof(TickCount), 20);
    public static readonly StyledProperty<IBrush> TickBrushProperty =
        AvaloniaProperty.Register<GaugeBase, IBrush>(nameof(TickBrush), AvioraControlPalette.Accent);
    public static readonly StyledProperty<bool> ShowTickLabelsProperty =
        AvaloniaProperty.Register<GaugeBase, bool>(nameof(ShowTickLabels), true);
    public static readonly StyledProperty<string?> TickLabelFormatProperty =
        AvaloniaProperty.Register<GaugeBase, string?>(nameof(TickLabelFormat), "0.##");
    public static readonly StyledProperty<Func<double, string?>?> TickLabelFormatterProperty =
        AvaloniaProperty.Register<GaugeBase, Func<double, string?>?>(nameof(TickLabelFormatter));
    public static readonly StyledProperty<IBrush> TickLabelBrushProperty =
        AvaloniaProperty.Register<GaugeBase, IBrush>(nameof(TickLabelBrush), AvioraControlPalette.TextMuted);
    public static readonly StyledProperty<double> TickLabelFontSizeProperty =
        AvaloniaProperty.Register<GaugeBase, double>(
            nameof(TickLabelFontSize),
            11.0,
            validate: value => double.IsFinite(value) && value > 0);
    public static readonly StyledProperty<FontFamily> TickLabelFontFamilyProperty =
        AvaloniaProperty.Register<GaugeBase, FontFamily>(nameof(TickLabelFontFamily), FontFamily.Default);
    public static readonly StyledProperty<FontWeight> TickLabelFontWeightProperty =
        AvaloniaProperty.Register<GaugeBase, FontWeight>(nameof(TickLabelFontWeight), FontWeight.Normal);
    public static readonly StyledProperty<IBrush> NeedleBrushProperty =
        AvaloniaProperty.Register<GaugeBase, IBrush>(nameof(NeedleBrush), AvioraControlPalette.AccentStrong);
    public static readonly StyledProperty<IBrush> PivotBrushProperty =
        AvaloniaProperty.Register<GaugeBase, IBrush>(nameof(PivotBrush), AvioraControlPalette.AccentStrong);
    public static readonly StyledProperty<double> StartAngleProperty =
        AvaloniaProperty.Register<GaugeBase, double>(
            nameof(StartAngle),
            0.0,
            validate: double.IsFinite);
    public static readonly StyledProperty<double> SweepAngleProperty =
        AvaloniaProperty.Register<GaugeBase, double>(
            nameof(SweepAngle),
            180.0,
            validate: value => double.IsFinite(value) && value > 0 && value <= 360);
    public static readonly StyledProperty<IBrush?> ActiveArcBrushProperty =
        AvaloniaProperty.Register<GaugeBase, IBrush?>(nameof(ActiveArcBrush));
    public static readonly StyledProperty<double> ActiveArcThicknessProperty =
        AvaloniaProperty.Register<GaugeBase, double>(
            nameof(ActiveArcThickness),
            4.0,
            validate: value => double.IsFinite(value) && value > 0);
    public static readonly StyledProperty<object?> ContentProperty =
        AvaloniaProperty.Register<GaugeBase, object?>(nameof(Content));
    public static readonly StyledProperty<IDataTemplate?> ContentTemplateProperty =
        AvaloniaProperty.Register<GaugeBase, IDataTemplate?>(nameof(ContentTemplate));
    public static readonly StyledProperty<HorizontalAlignment> HorizontalContentAlignmentProperty =
        AvaloniaProperty.Register<GaugeBase, HorizontalAlignment>(nameof(HorizontalContentAlignment), HorizontalAlignment.Center);
    public static readonly StyledProperty<VerticalAlignment> VerticalContentAlignmentProperty =
        AvaloniaProperty.Register<GaugeBase, VerticalAlignment>(nameof(VerticalContentAlignment), VerticalAlignment.Center);

    private readonly AvaloniaList<GaugeZone> _zones = [];

    static GaugeBase()
    {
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

    protected GaugeBase()
    {
        _zones.CollectionChanged += OnZonesCollectionChanged;
    }

    public bool ShowTicks { get => GetValue(ShowTicksProperty); set => SetValue(ShowTicksProperty, value); }
    public int TickCount { get => GetValue(TickCountProperty); set => SetValue(TickCountProperty, value); }
    public IBrush TickBrush { get => GetValue(TickBrushProperty); set => SetValue(TickBrushProperty, value); }
    public bool ShowTickLabels { get => GetValue(ShowTickLabelsProperty); set => SetValue(ShowTickLabelsProperty, value); }
    public string? TickLabelFormat { get => GetValue(TickLabelFormatProperty); set => SetValue(TickLabelFormatProperty, value); }
    public Func<double, string?>? TickLabelFormatter { get => GetValue(TickLabelFormatterProperty); set => SetValue(TickLabelFormatterProperty, value); }
    public IBrush TickLabelBrush { get => GetValue(TickLabelBrushProperty); set => SetValue(TickLabelBrushProperty, value); }
    public double TickLabelFontSize { get => GetValue(TickLabelFontSizeProperty); set => SetValue(TickLabelFontSizeProperty, value); }
    public FontFamily TickLabelFontFamily { get => GetValue(TickLabelFontFamilyProperty); set => SetValue(TickLabelFontFamilyProperty, value); }
    public FontWeight TickLabelFontWeight { get => GetValue(TickLabelFontWeightProperty); set => SetValue(TickLabelFontWeightProperty, value); }
    public IBrush NeedleBrush { get => GetValue(NeedleBrushProperty); set => SetValue(NeedleBrushProperty, value); }
    public IBrush PivotBrush { get => GetValue(PivotBrushProperty); set => SetValue(PivotBrushProperty, value); }
    public double StartAngle { get => GetValue(StartAngleProperty); set => SetValue(StartAngleProperty, value); }
    public double SweepAngle { get => GetValue(SweepAngleProperty); set => SetValue(SweepAngleProperty, value); }
    public IBrush? ActiveArcBrush { get => GetValue(ActiveArcBrushProperty); set => SetValue(ActiveArcBrushProperty, value); }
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

    protected virtual void OnZonesChanged() => InvalidateVisual();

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

    protected static double NormalizeValue(double value, double minimum, double maximum) =>
        !double.IsFinite(value) || !double.IsFinite(minimum) || !double.IsFinite(maximum) || maximum <= minimum
            ? 0 : Math.Clamp((value - minimum) / (maximum - minimum), 0, 1);

    protected string FormatTickLabel(double value)
    {
        if (TickLabelFormatter != null) return TickLabelFormatter(value) ?? string.Empty;
        try { return value.ToString(TickLabelFormat, CultureInfo.CurrentCulture); }
        catch (FormatException) { return value.ToString(CultureInfo.CurrentCulture); }
    }

    protected static bool ShouldDrawTickLabel(int index, int tickCount, int interval) => index == 0 || index == tickCount || index % Math.Max(1, interval) == 0;

    protected static Point PointOnCircle(double centerX, double centerY, double radius, double angleDegrees)
    {
        double radians = (180 - angleDegrees) * Math.PI / 180;
        return new Point(centerX + radius * Math.Cos(radians), centerY - radius * Math.Sin(radians));
    }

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

    protected virtual void DrawZones(DrawingContext context, double centerX, double centerY, double radius, double defaultThickness)
    {
        if (_zones.Count == 0 || radius <= 0 || Maximum <= Minimum)
        {
            return;
        }

        foreach (GaugeZone zone in _zones)
        {
            if (zone.Brush is null || zone.Opacity <= 0)
            {
                continue;
            }

            double from = NormalizeValue(Math.Min(zone.From, zone.To), Minimum, Maximum);
            double to = NormalizeValue(Math.Max(zone.From, zone.To), Minimum, Maximum);
            double span = to - from;
            if (span <= 0.0001)
            {
                continue;
            }

            double zoneStart = StartAngle + (from * SweepAngle);
            double zoneSweep = span * SweepAngle;
            double thickness = double.IsFinite(zone.Thickness) && zone.Thickness > 0 ? zone.Thickness : defaultThickness;
            var pen = new Pen(zone.Brush, thickness, lineCap: PenLineCap.Flat);

            if (zoneSweep >= 359.9)
            {
                if (zone.Opacity < 1.0)
                {
                    using (context.PushOpacity(zone.Opacity))
                    {
                        context.DrawEllipse(null, pen, new Point(centerX, centerY), radius, radius);
                    }
                }
                else
                {
                    context.DrawEllipse(null, pen, new Point(centerX, centerY), radius, radius);
                }

                continue;
            }

            StreamGeometry arc = CreateArcGeometry(centerX, centerY, radius, zoneStart, zoneSweep);
            if (zone.Opacity < 1.0)
            {
                using (context.PushOpacity(zone.Opacity))
                {
                    context.DrawGeometry(null, pen, arc);
                }
            }
            else
            {
                context.DrawGeometry(null, pen, arc);
            }
        }
    }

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
        var pen = new Pen(ActiveArcBrush, ActiveArcThickness, lineCap: PenLineCap.Round);
        if (sweep >= 359.9)
        {
            context.DrawEllipse(null, pen, new Point(centerX, centerY), radius, radius);
            return;
        }

        StreamGeometry arc = CreateArcGeometry(centerX, centerY, radius, StartAngle, sweep);
        context.DrawGeometry(null, pen, arc);
    }
}
