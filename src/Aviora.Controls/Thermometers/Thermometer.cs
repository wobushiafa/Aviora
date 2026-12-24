using System.Collections.Specialized;
using System.Globalization;
using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;

namespace Aviora.Controls;

/// <summary>
/// Specifies where tick marks and labels are rendered relative to a <see cref="Thermometer"/> tube.
/// </summary>
public enum ThermometerTickPlacement
{
    /// <summary>Draws ticks on the right (vertical) or bottom (horizontal) side.</summary>
    RightOrBottom,

    /// <summary>Draws ticks on the left (vertical) or top (horizontal) side.</summary>
    LeftOrTop,

    /// <summary>Draws ticks on both sides of the tube.</summary>
    Both,
}

/// <summary>
/// Displays a value within a range as a vertical or horizontal thermometer with optional range zones.
/// </summary>
public class Thermometer : RangeBase
{
    private readonly Dictionary<int, FormattedText> _tickLabelCache = [];
    private double _tickLabelCacheWidth;
    private double _tickLabelCacheHeight;
    private bool _tickLabelCacheValid;
    private readonly AvaloniaList<GaugeZone> _zones = [];
    private readonly List<CachedThermometerZone> _cachedZones = [];
    private bool _zoneCacheValid;
    private Orientation _cachedZoneOrientation;
    private double _cachedZoneAxis;
    private double _cachedZoneStart;
    private double _cachedZoneEnd;
    private double _cachedZoneTubeThickness;
    private double _cachedZoneMinimum;
    private double _cachedZoneMaximum;

    private Pen? _cachedTubePen;
    private IBrush? _cachedTubeBrush;
    private double _cachedTubeThickness;
    private Pen? _cachedTickPen;
    private IBrush? _cachedTickBrush;
    private double _cachedTickPenThickness;

    private StreamGeometry? _cachedTicksGeometry;
    private double _cachedTicksKeyA;
    private double _cachedTicksKeyB;
    private double _cachedTicksKeyC;
    private double _cachedTicksKeyD;
    private int _cachedTicksCount = -1;
    private Orientation _cachedTicksOrientation;
    private ThermometerTickPlacement _cachedTicksPlacement;

    private Geometry? _cachedFullRangeLiquidGeometry;
    private double _cachedFullA;
    private double _cachedFullB;
    private double _cachedFullC;
    private double _cachedFullLiquidThickness;
    private double _cachedFullLiquidRadius;
    private Orientation _cachedFullOrientation;

    private Geometry? _cachedLiquidGeometry;
    private double _cachedLiquidA;
    private double _cachedLiquidB;
    private double _cachedLiquidFill;
    private double _cachedLiquidThickness;
    private double _cachedLiquidRadius;
    private Orientation _cachedLiquidOrientation;

    /// <summary>Defines the <see cref="Orientation"/> property.</summary>
    public static readonly StyledProperty<Orientation> OrientationProperty =
        AvaloniaProperty.Register<Thermometer, Orientation>(nameof(Orientation), Orientation.Vertical);

    /// <summary>Defines the <see cref="TickPlacement"/> property.</summary>
    public static readonly StyledProperty<ThermometerTickPlacement> TickPlacementProperty =
        AvaloniaProperty.Register<Thermometer, ThermometerTickPlacement>(nameof(TickPlacement), ThermometerTickPlacement.RightOrBottom);

    /// <summary>Defines the <see cref="ShowTicks"/> property.</summary>
    public static readonly StyledProperty<bool> ShowTicksProperty =
        AvaloniaProperty.Register<Thermometer, bool>(nameof(ShowTicks), true);

    /// <summary>Defines the <see cref="TickCount"/> property.</summary>
    public static readonly StyledProperty<int> TickCountProperty =
        AvaloniaProperty.Register<Thermometer, int>(nameof(TickCount), 10);

    /// <summary>Defines the <see cref="ShowTickLabels"/> property.</summary>
    public static readonly StyledProperty<bool> ShowTickLabelsProperty =
        AvaloniaProperty.Register<Thermometer, bool>(nameof(ShowTickLabels));

    /// <summary>Defines the <see cref="TickLabelInterval"/> property.</summary>
    public static readonly StyledProperty<int> TickLabelIntervalProperty =
        AvaloniaProperty.Register<Thermometer, int>(nameof(TickLabelInterval), 1);

    /// <summary>Defines the <see cref="TickLabelFormat"/> property.</summary>
    public static readonly StyledProperty<string?> TickLabelFormatProperty =
        AvaloniaProperty.Register<Thermometer, string?>(nameof(TickLabelFormat), "0.##");

    /// <summary>Defines the <see cref="TickLabelFormatter"/> property.</summary>
    public static readonly StyledProperty<Func<double, string?>?> TickLabelFormatterProperty =
        AvaloniaProperty.Register<Thermometer, Func<double, string?>?>(nameof(TickLabelFormatter));

    /// <summary>Defines the <see cref="TickLabelBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush> TickLabelBrushProperty =
        AvaloniaProperty.Register<Thermometer, IBrush>(
            nameof(TickLabelBrush),
            AvioraControlPalette.TextMuted);

    /// <summary>Defines the <see cref="TickLabelFontSize"/> property.</summary>
    public static readonly StyledProperty<double> TickLabelFontSizeProperty =
        AvaloniaProperty.Register<Thermometer, double>(
            nameof(TickLabelFontSize),
            10.0,
            validate: value => double.IsFinite(value) && value > 0);

    /// <summary>Defines the <see cref="TickLabelSpacing"/> property.</summary>
    public static readonly StyledProperty<double> TickLabelSpacingProperty =
        AvaloniaProperty.Register<Thermometer, double>(
            nameof(TickLabelSpacing),
            4.0,
            validate: value => double.IsFinite(value) && value >= 0);

    /// <summary>Defines the <see cref="TickLabelFontFamily"/> property.</summary>
    public static readonly StyledProperty<FontFamily> TickLabelFontFamilyProperty =
        AvaloniaProperty.Register<Thermometer, FontFamily>(nameof(TickLabelFontFamily), FontFamily.Default);

    /// <summary>Defines the <see cref="TickLabelFontWeight"/> property.</summary>
    public static readonly StyledProperty<FontWeight> TickLabelFontWeightProperty =
        AvaloniaProperty.Register<Thermometer, FontWeight>(nameof(TickLabelFontWeight), FontWeight.Normal);

    /// <summary>Defines the <see cref="TubeBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush> TubeBrushProperty =
        AvaloniaProperty.Register<Thermometer, IBrush>(
            nameof(TubeBrush),
            AvioraControlPalette.Subtle);

    /// <summary>Defines the <see cref="TickBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush> TickBrushProperty =
        AvaloniaProperty.Register<Thermometer, IBrush>(
            nameof(TickBrush),
            AvioraControlPalette.Muted);

    /// <summary>Defines the <see cref="LiquidBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush> LiquidBrushProperty =
        AvaloniaProperty.Register<Thermometer, IBrush>(
            nameof(LiquidBrush),
            AvioraControlPalette.Accent);

    /// <summary>Defines the <see cref="LiquidBrushMappingMode"/> property.</summary>
    public static readonly StyledProperty<LiquidBrushMappingMode> LiquidBrushMappingModeProperty =
        AvaloniaProperty.Register<Thermometer, LiquidBrushMappingMode>(
            nameof(LiquidBrushMappingMode),
            global::Aviora.Controls.LiquidBrushMappingMode.FilledArea);

    /// <summary>Defines the <see cref="GlareBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush> GlareBrushProperty =
        AvaloniaProperty.Register<Thermometer, IBrush>(
            nameof(GlareBrush),
            AvioraControlPalette.Highlight);

    static Thermometer()
    {
        ValueProperty.OverrideMetadata<Thermometer>(
            new StyledPropertyMetadata<double>(defaultBindingMode: BindingMode.OneWay));
        AffectsRender<Thermometer>(
            MinimumProperty,
            MaximumProperty,
            ValueProperty,
            OrientationProperty,
            TickPlacementProperty,
            ShowTicksProperty,
            TickCountProperty,
            ShowTickLabelsProperty,
            TickLabelIntervalProperty,
            TickLabelFormatProperty,
            TickLabelFormatterProperty,
            TickLabelBrushProperty,
            TickLabelFontSizeProperty,
            TickLabelSpacingProperty,
            TickLabelFontFamilyProperty,
            TickLabelFontWeightProperty,
            TubeBrushProperty,
            TickBrushProperty,
            LiquidBrushProperty,
            LiquidBrushMappingModeProperty,
            GlareBrushProperty);
        AffectsMeasure<Thermometer>(
            MinimumProperty,
            MaximumProperty,
            OrientationProperty,
            TickPlacementProperty,
            ShowTicksProperty,
            ShowTickLabelsProperty,
            TickCountProperty,
            TickLabelIntervalProperty,
            TickLabelFormatProperty,
            TickLabelFormatterProperty,
            TickLabelFontSizeProperty,
            TickLabelSpacingProperty,
            TickLabelFontFamilyProperty,
            TickLabelFontWeightProperty);
    }

    /// <summary>Initializes a new instance of the <see cref="Thermometer"/> class.</summary>
    public Thermometer()
    {
        _zones.CollectionChanged += OnZonesCollectionChanged;
    }

    /// <summary>Gets or sets whether the thermometer is laid out vertically or horizontally.</summary>
    public Orientation Orientation { get => GetValue(OrientationProperty); set => SetValue(OrientationProperty, value); }

    /// <summary>Gets or sets which side of the tube displays tick marks and labels.</summary>
    public ThermometerTickPlacement TickPlacement { get => GetValue(TickPlacementProperty); set => SetValue(TickPlacementProperty, value); }

    /// <summary>Gets or sets whether scale tick marks are rendered.</summary>
    public bool ShowTicks { get => GetValue(ShowTicksProperty); set => SetValue(ShowTicksProperty, value); }

    /// <summary>Gets or sets the number of tick intervals along the thermometer tube.</summary>
    public int TickCount { get => GetValue(TickCountProperty); set => SetValue(TickCountProperty, value); }

    /// <summary>Gets or sets whether scale tick labels are rendered.</summary>
    public bool ShowTickLabels { get => GetValue(ShowTickLabelsProperty); set => SetValue(ShowTickLabelsProperty, value); }

    /// <summary>Gets or sets the step interval between labeled ticks.</summary>
    public int TickLabelInterval { get => GetValue(TickLabelIntervalProperty); set => SetValue(TickLabelIntervalProperty, value); }

    /// <summary>Gets or sets the format string used to format tick label values.</summary>
    public string? TickLabelFormat { get => GetValue(TickLabelFormatProperty); set => SetValue(TickLabelFormatProperty, value); }

    /// <summary>Gets or sets a custom delegate that formats tick label values.</summary>
    public Func<double, string?>? TickLabelFormatter { get => GetValue(TickLabelFormatterProperty); set => SetValue(TickLabelFormatterProperty, value); }

    /// <summary>Gets or sets the brush used to draw tick labels.</summary>
    public IBrush TickLabelBrush { get => GetValue(TickLabelBrushProperty); set => SetValue(TickLabelBrushProperty, value); }

    /// <summary>Gets or sets the font size of tick labels.</summary>
    public double TickLabelFontSize { get => GetValue(TickLabelFontSizeProperty); set => SetValue(TickLabelFontSizeProperty, value); }

    /// <summary>Gets or sets the gap between tick marks and their labels.</summary>
    public double TickLabelSpacing { get => GetValue(TickLabelSpacingProperty); set => SetValue(TickLabelSpacingProperty, value); }

    /// <summary>Gets or sets the font family of tick labels.</summary>
    public FontFamily TickLabelFontFamily { get => GetValue(TickLabelFontFamilyProperty); set => SetValue(TickLabelFontFamilyProperty, value); }

    /// <summary>Gets or sets the font weight of tick labels.</summary>
    public FontWeight TickLabelFontWeight { get => GetValue(TickLabelFontWeightProperty); set => SetValue(TickLabelFontWeightProperty, value); }

    /// <summary>Gets or sets the brush used to paint the thermometer tube and bulb housing.</summary>
    public IBrush TubeBrush { get => GetValue(TubeBrushProperty); set => SetValue(TubeBrushProperty, value); }

    /// <summary>Gets or sets the brush used to paint scale tick marks.</summary>
    public IBrush TickBrush { get => GetValue(TickBrushProperty); set => SetValue(TickBrushProperty, value); }

    /// <summary>Gets or sets the brush used to fill the liquid column and bulb.</summary>
    public IBrush LiquidBrush { get => GetValue(LiquidBrushProperty); set => SetValue(LiquidBrushProperty, value); }

    /// <summary>Gets or sets how <see cref="LiquidBrush"/> is mapped across the filled column.</summary>
    public LiquidBrushMappingMode LiquidBrushMappingMode { get => GetValue(LiquidBrushMappingModeProperty); set => SetValue(LiquidBrushMappingModeProperty, value); }

    /// <summary>Gets or sets the specular highlight brush drawn on the thermometer bulb.</summary>
    public IBrush GlareBrush { get => GetValue(GlareBrushProperty); set => SetValue(GlareBrushProperty, value); }

    /// <summary>Gets the collection of colored range zones rendered alongside the thermometer tube.</summary>
    public AvaloniaList<GaugeZone> Zones => _zones;

    internal int ZoneCacheBuildCount { get; private set; }

    private void OnZonesCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems is not null)
        {
            foreach (object? item in e.OldItems)
            {
                if (item is GaugeZone zone)
                {
                    zone.Changed -= OnZoneChanged;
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
                    zone.Changed -= OnZoneChanged;
                    LogicalChildren.RemoveAt(i);
                }
            }

            foreach (GaugeZone zone in _zones)
            {
                zone.Changed += OnZoneChanged;
                LogicalChildren.Add(zone);
            }
        }
        else if (e.NewItems is not null)
        {
            foreach (object? item in e.NewItems)
            {
                if (item is GaugeZone zone)
                {
                    zone.Changed += OnZoneChanged;
                    LogicalChildren.Add(zone);
                }
            }
        }

        _zoneCacheValid = false;
        InvalidateVisual();
    }

    private void OnZoneChanged(object? sender, EventArgs e)
    {
        _zoneCacheValid = false;
        InvalidateVisual();
    }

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
            _tickLabelCacheWidth = 0;
            _tickLabelCacheHeight = 0;
            _tickLabelCacheValid = false;
        }
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        if (Orientation == Orientation.Horizontal)
        {
            const double defaultHorizontalWidth = 180;
            const double defaultHorizontalHeight = 48;
            double desiredHeight = defaultHorizontalHeight;
            if (ShowTickLabels)
            {
                EnsureTickLabelCache();
                desiredHeight += Math.Max(0, TickLabelSpacing) + _tickLabelCacheHeight;
            }

            double hWidth = double.IsInfinity(availableSize.Width)
                ? defaultHorizontalWidth
                : Math.Min(defaultHorizontalWidth, Math.Max(0, availableSize.Width));
            double hHeight = double.IsInfinity(availableSize.Height)
                ? desiredHeight
                : Math.Min(desiredHeight, Math.Max(0, availableSize.Height));
            return new Size(hWidth, hHeight);
        }

        const double defaultWidth = 48;
        const double defaultHeight = 180;
        double desiredWidth = defaultWidth;
        if (ShowTickLabels)
        {
            double multiplier = TickPlacement == ThermometerTickPlacement.Both ? 2 : 1;
            desiredWidth += (Math.Max(0, TickLabelSpacing) + MeasureTickLabelWidth()) * multiplier;
        }

        double width = double.IsInfinity(availableSize.Width)
            ? desiredWidth
            : Math.Min(desiredWidth, Math.Max(0, availableSize.Width));
        double height = double.IsInfinity(availableSize.Height)
            ? defaultHeight
            : Math.Min(defaultHeight, Math.Max(0, availableSize.Height));

        return new Size(width, height);
    }

    /// <inheritdoc />
    public override void Render(DrawingContext context)
    {
        base.Render(context);

        if (Orientation == Orientation.Horizontal)
        {
            RenderHorizontal(context);
            return;
        }

        RenderVertical(context);
    }

    private void RenderVertical(DrawingContext context)
    {
        double width = Bounds.Width;
        double height = Bounds.Height;
        if (width < 12 || height < 32)
        {
            return;
        }

        double scale = Math.Min(width / 48.0, height / 180.0);
        double tubeThickness = Math.Clamp(6 * scale, 3, 10);
        double liquidThickness = Math.Max(2, tubeThickness * 0.64);
        double bulbRadius = Math.Clamp(8 * scale, 5, 14);
        double tickGap = Math.Max(3, 3 * scale);
        double tickLength = ShowTicks ? Math.Clamp(7 * scale, 4, 12) : 0;
        double labelWidth = ShowTickLabels ? MeasureTickLabelWidth() : 0;
        double labelSpacing = labelWidth > 0 ? Math.Max(0, TickLabelSpacing) : 0;
        double sideAddon = (tubeThickness / 2) + (ShowTicks || labelWidth > 0 ? tickGap : 0) + tickLength + labelSpacing + labelWidth;

        double leftExtent = TickPlacement is ThermometerTickPlacement.LeftOrTop or ThermometerTickPlacement.Both
            ? Math.Max(bulbRadius, sideAddon)
            : bulbRadius;
        double rightExtent = TickPlacement is ThermometerTickPlacement.RightOrBottom or ThermometerTickPlacement.Both
            ? Math.Max(bulbRadius, sideAddon)
            : bulbRadius;

        double centerX = Math.Clamp(
            (width + leftExtent - rightExtent) / 2,
            leftExtent,
            Math.Max(leftExtent, width - rightExtent));
        double bottomMargin = Math.Max(2, 4 * scale);
        double bulbCenterY = height - bottomMargin - bulbRadius;
        double labelTopPadding = ShowTickLabels ? Math.Ceiling(TickLabelFontSize * 0.75) : 0;
        double tubeTop = Math.Max(Math.Max(tubeThickness / 2, 6 * scale), labelTopPadding);
        double tubeBottom = bulbCenterY - bulbRadius;
        double usableHeight = tubeBottom - tubeTop;
        if (usableHeight <= 0)
        {
            return;
        }

        DrawTube(context, new Point(centerX, tubeTop), new Point(centerX, bulbCenterY), tubeThickness, bulbRadius);
        DrawZonesVertical(context, centerX, tubeTop, tubeBottom, tubeThickness);
        DrawTicksVertical(context, centerX, tubeTop, tubeBottom, tubeThickness, tickGap, tickLength);

        double progress = NormalizeValue(Value, Minimum, Maximum);
        double liquidRadius = Math.Max(2, bulbRadius - Math.Max(1, tubeThickness * 0.2));
        double columnRadius = liquidThickness / 2;
        double shoulderOffset = Math.Sqrt(
            Math.Max(0, (liquidRadius * liquidRadius) - (columnRadius * columnRadius)));
        double shoulderY = bulbCenterY - shoulderOffset;
        double fillTop = progress <= 0
            ? shoulderY
            : tubeBottom - (progress * usableHeight);
        Geometry liquidGeometry = GetCachedLiquidGeometry(
            centerX,
            bulbCenterY,
            fillTop,
            liquidThickness,
            liquidRadius,
            Orientation.Vertical);
        DrawLiquid(
            context,
            liquidGeometry,
            centerX,
            bulbCenterY,
            tubeTop,
            liquidThickness,
            liquidRadius,
            Orientation.Vertical);
        DrawGlare(context, centerX, bulbCenterY, liquidRadius);
    }

    private void RenderHorizontal(DrawingContext context)
    {
        double width = Bounds.Width;
        double height = Bounds.Height;
        if (width < 32 || height < 12)
        {
            return;
        }

        double scale = Math.Min(height / 48.0, width / 180.0);
        double tubeThickness = Math.Clamp(6 * scale, 3, 10);
        double liquidThickness = Math.Max(2, tubeThickness * 0.64);
        double bulbRadius = Math.Clamp(8 * scale, 5, 14);
        double tickGap = Math.Max(3, 3 * scale);
        double tickLength = ShowTicks ? Math.Clamp(7 * scale, 4, 12) : 0;
        if (ShowTickLabels)
        {
            EnsureTickLabelCache();
        }

        double labelHeight = ShowTickLabels ? _tickLabelCacheHeight : 0;
        double labelSpacing = labelHeight > 0 ? Math.Max(0, TickLabelSpacing) : 0;
        double sideAddon = (tubeThickness / 2) + (ShowTicks || labelHeight > 0 ? tickGap : 0) + tickLength + labelSpacing + labelHeight;

        double topExtent = TickPlacement is ThermometerTickPlacement.LeftOrTop or ThermometerTickPlacement.Both
            ? Math.Max(bulbRadius, sideAddon)
            : bulbRadius;
        double bottomExtent = TickPlacement is ThermometerTickPlacement.RightOrBottom or ThermometerTickPlacement.Both
            ? Math.Max(bulbRadius, sideAddon)
            : bulbRadius;

        double centerY = Math.Clamp(
            (height + topExtent - bottomExtent) / 2,
            topExtent,
            Math.Max(topExtent, height - bottomExtent));
        double leftMargin = Math.Max(2, 4 * scale);
        double bulbCenterX = leftMargin + bulbRadius;
        double labelRightPadding = ShowTickLabels ? Math.Ceiling(_tickLabelCacheWidth * 0.5) : 0;
        double tubeRight = width - Math.Max(Math.Max(tubeThickness / 2, 6 * scale), labelRightPadding);
        double tubeLeft = bulbCenterX + bulbRadius;
        double usableLength = tubeRight - tubeLeft;
        if (usableLength <= 0)
        {
            return;
        }

        DrawTube(context, new Point(tubeRight, centerY), new Point(bulbCenterX, centerY), tubeThickness, bulbRadius);
        DrawZonesHorizontal(context, centerY, tubeLeft, tubeRight, tubeThickness);
        DrawTicksHorizontal(context, centerY, tubeLeft, tubeRight, tubeThickness, tickGap, tickLength);

        double progress = NormalizeValue(Value, Minimum, Maximum);
        double liquidRadius = Math.Max(2, bulbRadius - Math.Max(1, tubeThickness * 0.2));
        double columnRadius = liquidThickness / 2;
        double shoulderOffset = Math.Sqrt(
            Math.Max(0, (liquidRadius * liquidRadius) - (columnRadius * columnRadius)));
        double shoulderX = bulbCenterX + shoulderOffset;
        double fillRight = progress <= 0
            ? shoulderX
            : tubeLeft + (progress * usableLength);
        Geometry liquidGeometry = GetCachedLiquidGeometry(
            centerY,
            bulbCenterX,
            fillRight,
            liquidThickness,
            liquidRadius,
            Orientation.Horizontal);
        DrawLiquid(
            context,
            liquidGeometry,
            centerY,
            bulbCenterX,
            tubeRight,
            liquidThickness,
            liquidRadius,
            Orientation.Horizontal);
        DrawGlare(context, bulbCenterX, centerY, liquidRadius);
    }

    /// <summary>Renders the outer thermometer tube stem and bulb.</summary>
    protected virtual void DrawTube(DrawingContext context, Point tubeEnd, Point bulbCenter, double tubeThickness, double bulbRadius)
    {
        Pen tubePen = GetTubePen(TubeBrush, tubeThickness);
        context.DrawLine(tubePen, tubeEnd, bulbCenter);
        context.DrawEllipse(TubeBrush, null, bulbCenter, bulbRadius, bulbRadius);
    }

    /// <summary>Renders the specular highlight dot on the thermometer bulb.</summary>
    protected virtual void DrawGlare(DrawingContext context, double bulbCenterX, double bulbCenterY, double liquidRadius)
    {
        double glareRadius = Math.Max(1.2, liquidRadius * 0.2);
        context.DrawEllipse(
            GlareBrush,
            null,
            new Point(bulbCenterX - (liquidRadius * 0.38), bulbCenterY - (liquidRadius * 0.38)),
            glareRadius,
            glareRadius);
    }

    /// <summary>Renders configured <see cref="Zones"/> alongside a vertical thermometer tube.</summary>
    protected virtual void DrawZonesVertical(DrawingContext context, double centerX, double tubeTop, double tubeBottom, double tubeThickness)
    {
        if (_zones.Count == 0 || Maximum <= Minimum)
        {
            return;
        }

        EnsureZoneCache(Orientation.Vertical, centerX, tubeTop, tubeBottom, tubeThickness);
        RenderCachedZones(context);
    }

    /// <summary>Renders configured <see cref="Zones"/> alongside a horizontal thermometer tube.</summary>
    protected virtual void DrawZonesHorizontal(DrawingContext context, double centerY, double tubeLeft, double tubeRight, double tubeThickness)
    {
        if (_zones.Count == 0 || Maximum <= Minimum)
        {
            return;
        }

        EnsureZoneCache(Orientation.Horizontal, centerY, tubeLeft, tubeRight, tubeThickness);
        RenderCachedZones(context);
    }

    private void EnsureZoneCache(Orientation orientation, double axis, double start, double end, double tubeThickness)
    {
        double minimum = Minimum;
        double maximum = Maximum;

        if (_zoneCacheValid &&
            _cachedZoneOrientation == orientation &&
            _cachedZoneAxis == axis &&
            _cachedZoneStart == start &&
            _cachedZoneEnd == end &&
            _cachedZoneTubeThickness == tubeThickness &&
            _cachedZoneMinimum == minimum &&
            _cachedZoneMaximum == maximum)
        {
            return;
        }

        _cachedZoneOrientation = orientation;
        _cachedZoneAxis = axis;
        _cachedZoneStart = start;
        _cachedZoneEnd = end;
        _cachedZoneTubeThickness = tubeThickness;
        _cachedZoneMinimum = minimum;
        _cachedZoneMaximum = maximum;
        _cachedZones.Clear();
        _zoneCacheValid = true;
        ZoneCacheBuildCount++;

        double span = end - start;
        double offset = axis - (tubeThickness / 2) - 3;
        double defaultThickness = Math.Max(2, tubeThickness * 0.4);

        for (int i = 0; i < _zones.Count; i++)
        {
            GaugeZone zone = _zones[i];
            if (zone.Brush is null || zone.Opacity <= 0)
            {
                continue;
            }

            double from = NormalizeValue(Math.Min(zone.From, zone.To), minimum, maximum);
            double to = NormalizeValue(Math.Max(zone.From, zone.To), minimum, maximum);
            if (to - from <= 0.0001)
            {
                continue;
            }

            double thickness = double.IsFinite(zone.Thickness) && zone.Thickness > 0 ? zone.Thickness : defaultThickness;
            Pen pen = new(zone.Brush, thickness, lineCap: PenLineCap.Flat);

            Point p1;
            Point p2;
            if (orientation == Orientation.Vertical)
            {
                p1 = new Point(offset, end - (from * span));
                p2 = new Point(offset, end - (to * span));
            }
            else
            {
                p1 = new Point(start + (from * span), offset);
                p2 = new Point(start + (to * span), offset);
            }

            _cachedZones.Add(new CachedThermometerZone(pen, p1, p2, zone.Opacity));
        }
    }

    private void RenderCachedZones(DrawingContext context)
    {
        for (int i = 0; i < _cachedZones.Count; i++)
        {
            CachedThermometerZone cached = _cachedZones[i];
            if (cached.Opacity < 1.0)
            {
                using (context.PushOpacity(cached.Opacity))
                {
                    context.DrawLine(cached.Pen, cached.Start, cached.End);
                }
            }
            else
            {
                context.DrawLine(cached.Pen, cached.Start, cached.End);
            }
        }
    }

    private sealed record CachedThermometerZone(Pen Pen, Point Start, Point End, double Opacity);

    internal static double NormalizeValue(double value, double minimum, double maximum)
    {
        if (!double.IsFinite(value) || !double.IsFinite(minimum) ||
            !double.IsFinite(maximum) || maximum <= minimum)
        {
            return 0;
        }

        return Math.Clamp((value - minimum) / (maximum - minimum), 0, 1);
    }

    internal string FormatTickLabel(double value)
    {
        if (TickLabelFormatter != null)
        {
            return TickLabelFormatter(value) ?? string.Empty;
        }

        try
        {
            return value.ToString(TickLabelFormat, CultureInfo.CurrentCulture);
        }
        catch (FormatException)
        {
            return value.ToString(CultureInfo.CurrentCulture);
        }
    }

    internal static bool ShouldDrawTickLabel(int index, int tickCount, int interval)
    {
        interval = Math.Max(1, interval);
        return index == 0 || index == tickCount || index % interval == 0;
    }

    private static Geometry CreateLiquidGeometryVertical(
        double centerX,
        double bulbCenterY,
        double fillTop,
        double liquidThickness,
        double liquidRadius)
    {
        double columnRadius = liquidThickness / 2;
        double shoulderOffset = Math.Sqrt(
            Math.Max(0, (liquidRadius * liquidRadius) - (columnRadius * columnRadius)));
        double shoulderY = bulbCenterY - shoulderOffset;
        var geometry = new StreamGeometry();
        using StreamGeometryContext geometryContext = geometry.Open();
        geometryContext.BeginFigure(new Point(centerX - columnRadius, fillTop), true);
        geometryContext.ArcTo(
            new Point(centerX + columnRadius, fillTop),
            new Size(columnRadius, columnRadius),
            0,
            false,
            SweepDirection.Clockwise,
            true);
        geometryContext.LineTo(new Point(centerX + columnRadius, shoulderY), true);
        geometryContext.ArcTo(
            new Point(centerX - columnRadius, shoulderY),
            new Size(liquidRadius, liquidRadius),
            0,
            true,
            SweepDirection.Clockwise,
            true);
        geometryContext.LineTo(new Point(centerX - columnRadius, fillTop), true);
        geometryContext.EndFigure(true);
        return geometry;
    }

    private static Geometry CreateLiquidGeometryHorizontal(
        double centerY,
        double bulbCenterX,
        double fillRight,
        double liquidThickness,
        double liquidRadius)
    {
        double columnRadius = liquidThickness / 2;
        double shoulderOffset = Math.Sqrt(
            Math.Max(0, (liquidRadius * liquidRadius) - (columnRadius * columnRadius)));
        double shoulderX = bulbCenterX + shoulderOffset;
        var geometry = new StreamGeometry();
        using StreamGeometryContext geometryContext = geometry.Open();
        geometryContext.BeginFigure(new Point(fillRight, centerY - columnRadius), true);
        geometryContext.ArcTo(
            new Point(fillRight, centerY + columnRadius),
            new Size(columnRadius, columnRadius),
            0,
            false,
            SweepDirection.Clockwise,
            true);
        geometryContext.LineTo(new Point(shoulderX, centerY + columnRadius), true);
        geometryContext.ArcTo(
            new Point(shoulderX, centerY - columnRadius),
            new Size(liquidRadius, liquidRadius),
            0,
            true,
            SweepDirection.Clockwise,
            true);
        geometryContext.LineTo(new Point(fillRight, centerY - columnRadius), true);
        geometryContext.EndFigure(true);
        return geometry;
    }

    /// <summary>Renders the filled liquid geometry using the configured <see cref="LiquidBrushMappingMode"/>.</summary>
    protected virtual void DrawLiquid(
        DrawingContext context,
        Geometry liquidGeometry,
        double axisCenter,
        double bulbCenter,
        double tubeEnd,
        double liquidThickness,
        double liquidRadius,
        Orientation orientation)
    {
        if (LiquidBrushMappingMode == LiquidBrushMappingMode.FilledArea)
        {
            context.DrawGeometry(LiquidBrush, null, liquidGeometry);
            return;
        }

        Geometry fullRangeGeometry = GetCachedFullRangeLiquidGeometry(
            axisCenter,
            bulbCenter,
            tubeEnd,
            liquidThickness,
            liquidRadius,
            orientation);
        using (context.PushGeometryClip(liquidGeometry))
        {
            context.DrawGeometry(LiquidBrush, null, fullRangeGeometry);
        }
    }

    private Pen GetTubePen(IBrush? brush, double thickness)
    {
        if (_cachedTubePen is null || !ReferenceEquals(_cachedTubeBrush, brush) || _cachedTubeThickness != thickness)
        {
            _cachedTubeBrush = brush;
            _cachedTubeThickness = thickness;
            _cachedTubePen = new Pen(brush, thickness, lineCap: PenLineCap.Round);
        }

        return _cachedTubePen;
    }

    private Pen GetTickPen(IBrush? brush, double thickness)
    {
        if (_cachedTickPen is null || !ReferenceEquals(_cachedTickBrush, brush) || _cachedTickPenThickness != thickness)
        {
            _cachedTickBrush = brush;
            _cachedTickPenThickness = thickness;
            _cachedTickPen = new Pen(brush, thickness);
        }

        return _cachedTickPen;
    }

    private Geometry GetCachedLiquidGeometry(
        double axisCenter,
        double bulbCenter,
        double fillEnd,
        double liquidThickness,
        double liquidRadius,
        Orientation orientation)
    {
        if (_cachedLiquidGeometry is null ||
            _cachedLiquidA != axisCenter ||
            _cachedLiquidB != bulbCenter ||
            _cachedLiquidFill != fillEnd ||
            _cachedLiquidThickness != liquidThickness ||
            _cachedLiquidRadius != liquidRadius ||
            _cachedLiquidOrientation != orientation)
        {
            _cachedLiquidA = axisCenter;
            _cachedLiquidB = bulbCenter;
            _cachedLiquidFill = fillEnd;
            _cachedLiquidThickness = liquidThickness;
            _cachedLiquidRadius = liquidRadius;
            _cachedLiquidOrientation = orientation;
            _cachedLiquidGeometry = orientation == Orientation.Vertical
                ? CreateLiquidGeometryVertical(axisCenter, bulbCenter, fillEnd, liquidThickness, liquidRadius)
                : CreateLiquidGeometryHorizontal(axisCenter, bulbCenter, fillEnd, liquidThickness, liquidRadius);
        }

        return _cachedLiquidGeometry;
    }

    private Geometry GetCachedFullRangeLiquidGeometry(
        double axisCenter,
        double bulbCenter,
        double tubeEnd,
        double liquidThickness,
        double liquidRadius,
        Orientation orientation)
    {
        if (_cachedFullRangeLiquidGeometry is null ||
            _cachedFullA != axisCenter ||
            _cachedFullB != bulbCenter ||
            _cachedFullC != tubeEnd ||
            _cachedFullLiquidThickness != liquidThickness ||
            _cachedFullLiquidRadius != liquidRadius ||
            _cachedFullOrientation != orientation)
        {
            _cachedFullA = axisCenter;
            _cachedFullB = bulbCenter;
            _cachedFullC = tubeEnd;
            _cachedFullLiquidThickness = liquidThickness;
            _cachedFullLiquidRadius = liquidRadius;
            _cachedFullOrientation = orientation;
            _cachedFullRangeLiquidGeometry = orientation == Orientation.Vertical
                ? CreateLiquidGeometryVertical(axisCenter, bulbCenter, tubeEnd, liquidThickness, liquidRadius)
                : CreateLiquidGeometryHorizontal(axisCenter, bulbCenter, tubeEnd, liquidThickness, liquidRadius);
        }

        return _cachedFullRangeLiquidGeometry;
    }

    private void DrawTicksVertical(
        DrawingContext context,
        double centerX,
        double tubeTop,
        double tubeBottom,
        double tubeThickness,
        double tickGap,
        double tickLength)
    {
        int count = Math.Clamp(TickCount, 0, 100);
        if ((!ShowTicks && !ShowTickLabels) || count == 0)
        {
            return;
        }

        double offset = (tubeThickness / 2) + tickGap;
        bool drawRight = TickPlacement is ThermometerTickPlacement.RightOrBottom or ThermometerTickPlacement.Both;
        bool drawLeft = TickPlacement is ThermometerTickPlacement.LeftOrTop or ThermometerTickPlacement.Both;

        if (ShowTicks)
        {
            EnsureTicksGeometry(centerX, offset, tubeTop, tubeBottom, tickLength, count, Orientation.Vertical, TickPlacement);
            if (_cachedTicksGeometry is not null)
            {
                context.DrawGeometry(null, GetTickPen(TickBrush, Math.Max(1, tubeThickness * 0.16)), _cachedTicksGeometry);
            }
        }

        if (!ShowTickLabels)
        {
            return;
        }

        double spacing = Math.Max(0, TickLabelSpacing);
        double rightLabelX = centerX + offset + tickLength + spacing;
        double leftLabelEdgeX = centerX - offset - tickLength - spacing;
        double span = tubeBottom - tubeTop;
        for (int index = 0; index <= count; index++)
        {
            if (!ShouldDrawTickLabel(index, count, TickLabelInterval))
            {
                continue;
            }

            double progress = index / (double)count;
            double y = tubeBottom - (progress * span);
            double value = Minimum + (progress * (Maximum - Minimum));
            FormattedText label = GetTickLabel(index, value);
            if (drawRight)
            {
                context.DrawText(label, new Point(rightLabelX, y - (label.Height / 2)));
            }

            if (drawLeft)
            {
                context.DrawText(label, new Point(leftLabelEdgeX - label.Width, y - (label.Height / 2)));
            }
        }
    }

    private void DrawTicksHorizontal(
        DrawingContext context,
        double centerY,
        double tubeLeft,
        double tubeRight,
        double tubeThickness,
        double tickGap,
        double tickLength)
    {
        int count = Math.Clamp(TickCount, 0, 100);
        if ((!ShowTicks && !ShowTickLabels) || count == 0)
        {
            return;
        }

        double offset = (tubeThickness / 2) + tickGap;
        bool drawBottom = TickPlacement is ThermometerTickPlacement.RightOrBottom or ThermometerTickPlacement.Both;
        bool drawTop = TickPlacement is ThermometerTickPlacement.LeftOrTop or ThermometerTickPlacement.Both;

        if (ShowTicks)
        {
            EnsureTicksGeometry(centerY, offset, tubeLeft, tubeRight, tickLength, count, Orientation.Horizontal, TickPlacement);
            if (_cachedTicksGeometry is not null)
            {
                context.DrawGeometry(null, GetTickPen(TickBrush, Math.Max(1, tubeThickness * 0.16)), _cachedTicksGeometry);
            }
        }

        if (!ShowTickLabels)
        {
            return;
        }

        double spacing = Math.Max(0, TickLabelSpacing);
        double bottomLabelY = centerY + offset + tickLength + spacing;
        double topLabelEdgeY = centerY - offset - tickLength - spacing;
        double span = tubeRight - tubeLeft;
        for (int index = 0; index <= count; index++)
        {
            if (!ShouldDrawTickLabel(index, count, TickLabelInterval))
            {
                continue;
            }

            double progress = index / (double)count;
            double x = tubeLeft + (progress * span);
            double value = Minimum + (progress * (Maximum - Minimum));
            FormattedText label = GetTickLabel(index, value);
            if (drawBottom)
            {
                context.DrawText(label, new Point(x - (label.Width / 2), bottomLabelY));
            }

            if (drawTop)
            {
                context.DrawText(label, new Point(x - (label.Width / 2), topLabelEdgeY - label.Height));
            }
        }
    }

    private void EnsureTicksGeometry(
        double axisCenter,
        double offset,
        double startCoord,
        double endCoord,
        double tickLength,
        int count,
        Orientation orientation,
        ThermometerTickPlacement placement)
    {
        if (_cachedTicksGeometry is not null &&
            _cachedTicksKeyA == axisCenter &&
            _cachedTicksKeyB == offset &&
            _cachedTicksKeyC == startCoord &&
            _cachedTicksKeyD == endCoord + tickLength &&
            _cachedTicksCount == count &&
            _cachedTicksOrientation == orientation &&
            _cachedTicksPlacement == placement)
        {
            return;
        }

        _cachedTicksKeyA = axisCenter;
        _cachedTicksKeyB = offset;
        _cachedTicksKeyC = startCoord;
        _cachedTicksKeyD = endCoord + tickLength;
        _cachedTicksCount = count;
        _cachedTicksOrientation = orientation;
        _cachedTicksPlacement = placement;

        bool drawPositiveSide = placement is ThermometerTickPlacement.RightOrBottom or ThermometerTickPlacement.Both;
        bool drawNegativeSide = placement is ThermometerTickPlacement.LeftOrTop or ThermometerTickPlacement.Both;
        var geometry = new StreamGeometry();
        using (StreamGeometryContext gc = geometry.Open())
        {
            double span = endCoord - startCoord;
            for (int index = 0; index <= count; index++)
            {
                double progress = index / (double)count;
                double length = index == 0 || index == count ? tickLength : tickLength * 0.72;
                if (orientation == Orientation.Vertical)
                {
                    double y = endCoord - (progress * span);
                    if (drawPositiveSide)
                    {
                        double startX = axisCenter + offset;
                        gc.BeginFigure(new Point(startX, y), false);
                        gc.LineTo(new Point(startX + length, y));
                        gc.EndFigure(false);
                    }

                    if (drawNegativeSide)
                    {
                        double startX = axisCenter - offset;
                        gc.BeginFigure(new Point(startX, y), false);
                        gc.LineTo(new Point(startX - length, y));
                        gc.EndFigure(false);
                    }
                }
                else
                {
                    double x = startCoord + (progress * span);
                    if (drawPositiveSide)
                    {
                        double startY = axisCenter + offset;
                        gc.BeginFigure(new Point(x, startY), false);
                        gc.LineTo(new Point(x, startY + length));
                        gc.EndFigure(false);
                    }

                    if (drawNegativeSide)
                    {
                        double startY = axisCenter - offset;
                        gc.BeginFigure(new Point(x, startY), false);
                        gc.LineTo(new Point(x, startY - length));
                        gc.EndFigure(false);
                    }
                }
            }
        }

        _cachedTicksGeometry = geometry;
    }

    private double MeasureTickLabelWidth()
    {
        EnsureTickLabelCache();
        return _tickLabelCacheWidth;
    }

    private FormattedText GetTickLabel(int index, double value)
    {
        EnsureTickLabelCache();
        return _tickLabelCache.TryGetValue(index, out FormattedText? label)
            ? label
            : CreateTickLabelText(FormatTickLabel(value));
    }

    private void EnsureTickLabelCache()
    {
        if (_tickLabelCacheValid)
        {
            return;
        }

        _tickLabelCache.Clear();
        _tickLabelCacheWidth = 0;
        _tickLabelCacheHeight = 0;
        int count = Math.Clamp(TickCount, 0, 100);
        if (count == 0 || !double.IsFinite(Minimum) || !double.IsFinite(Maximum))
        {
            _tickLabelCacheValid = true;
            return;
        }

        for (int index = 0; index <= count; index++)
        {
            if (!ShouldDrawTickLabel(index, count, TickLabelInterval))
            {
                continue;
            }

            double progress = index / (double)count;
            double value = Minimum + (progress * (Maximum - Minimum));
            FormattedText label = CreateTickLabelText(FormatTickLabel(value));
            _tickLabelCache[index] = label;
            _tickLabelCacheWidth = Math.Max(_tickLabelCacheWidth, label.Width);
            _tickLabelCacheHeight = Math.Max(_tickLabelCacheHeight, label.Height);
        }

        _tickLabelCacheValid = true;
    }

    private FormattedText CreateTickLabelText(string text)
    {
        double fontSize = double.IsFinite(TickLabelFontSize) && TickLabelFontSize > 0 ? TickLabelFontSize : 10.0;
        return new FormattedText(
            text,
            CultureInfo.CurrentCulture,
            FlowDirection,
            new Typeface(TickLabelFontFamily, FontStyle.Normal, TickLabelFontWeight),
            fontSize,
            TickLabelBrush);
    }
}
