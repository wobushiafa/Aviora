using Avalonia;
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
using Avalonia.VisualTree;

namespace Aviora.Controls;

/// <summary>
/// Displays determinate progress as a circular arc or an animated ring for indeterminate progress,
/// with customizable stroke styling, sweep direction, pseudo-classes, and an optional center content slot.
/// </summary>
[TemplatePart(ContentPresenterPartName, typeof(ContentPresenter))]
[PseudoClasses(":indeterminate", ":determinate", ":completed")]
public class ProgressRing : RangeBase
{
    /// <summary>The name of the optional center content presenter template part.</summary>
    public const string ContentPresenterPartName = "PART_ContentPresenter";

    /// <summary>Defines the <see cref="IndicatorBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> IndicatorBrushProperty =
        AvaloniaProperty.Register<ProgressRing, IBrush?>(nameof(IndicatorBrush), AvioraControlPalette.Accent);

    /// <summary>Defines the <see cref="TrackBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> TrackBrushProperty =
        AvaloniaProperty.Register<ProgressRing, IBrush?>(nameof(TrackBrush), AvioraControlPalette.Subtle);

    /// <summary>Defines the <see cref="StrokeThickness"/> property.</summary>
    public static readonly StyledProperty<double> StrokeThicknessProperty =
        AvaloniaProperty.Register<ProgressRing, double>(
            nameof(StrokeThickness),
            4,
            validate: value => double.IsFinite(value) && value > 0);

    /// <summary>Defines the <see cref="TrackThickness"/> property.</summary>
    public static readonly StyledProperty<double> TrackThicknessProperty =
        AvaloniaProperty.Register<ProgressRing, double>(
            nameof(TrackThickness),
            double.NaN,
            validate: value => double.IsNaN(value) || (double.IsFinite(value) && value > 0));

    /// <summary>Defines the <see cref="LineCap"/> property.</summary>
    public static readonly StyledProperty<PenLineCap> LineCapProperty =
        AvaloniaProperty.Register<ProgressRing, PenLineCap>(nameof(LineCap), PenLineCap.Round);

    /// <summary>Defines the <see cref="SweepDirection"/> property.</summary>
    public static readonly StyledProperty<SweepDirection> SweepDirectionProperty =
        AvaloniaProperty.Register<ProgressRing, SweepDirection>(nameof(SweepDirection), SweepDirection.Clockwise);

    /// <summary>
    /// Defines the <see cref="StartAngle"/> property in standard screen degrees
    /// (<c>0°</c> = 3 o'clock, <c>-90°</c> = 12 o'clock, increasing clockwise; matches <see cref="GaugeBase.StartAngle"/>).
    /// </summary>
    public static readonly StyledProperty<double> StartAngleProperty =
        AvaloniaProperty.Register<ProgressRing, double>(
            nameof(StartAngle),
            -90,
            validate: double.IsFinite);

    /// <summary>Defines the <see cref="IsIndeterminate"/> property.</summary>
    public static readonly StyledProperty<bool> IsIndeterminateProperty =
        AvaloniaProperty.Register<ProgressRing, bool>(nameof(IsIndeterminate));

    /// <summary>Defines the <see cref="AnimationDuration"/> property.</summary>
    public static readonly StyledProperty<TimeSpan> AnimationDurationProperty =
        AvaloniaProperty.Register<ProgressRing, TimeSpan>(
            nameof(AnimationDuration),
            TimeSpan.FromMilliseconds(900),
            validate: value => value > TimeSpan.Zero);

    /// <summary>Defines the <see cref="Content"/> property.</summary>
    public static readonly StyledProperty<object?> ContentProperty =
        AvaloniaProperty.Register<ProgressRing, object?>(nameof(Content));

    /// <summary>Defines the <see cref="ContentTemplate"/> property.</summary>
    public static readonly StyledProperty<IDataTemplate?> ContentTemplateProperty =
        AvaloniaProperty.Register<ProgressRing, IDataTemplate?>(nameof(ContentTemplate));

    /// <summary>Defines the <see cref="HorizontalContentAlignment"/> property.</summary>
    public static readonly StyledProperty<HorizontalAlignment> HorizontalContentAlignmentProperty =
        AvaloniaProperty.Register<ProgressRing, HorizontalAlignment>(nameof(HorizontalContentAlignment), HorizontalAlignment.Center);

    /// <summary>Defines the <see cref="VerticalContentAlignment"/> property.</summary>
    public static readonly StyledProperty<VerticalAlignment> VerticalContentAlignmentProperty =
        AvaloniaProperty.Register<ProgressRing, VerticalAlignment>(nameof(VerticalContentAlignment), VerticalAlignment.Center);

    private bool _animationFrameRequested;
    private bool _watchingLayoutForResume;
    private Rect? _lastEffectiveViewport;
    private int _animationGeneration;
    private double _animationPhase;
    private TimeSpan? _lastFrameTimestamp;
    private TopLevel? _topLevel;
    private Pen? _cachedTrackPen;
    private IBrush? _cachedTrackPenBrush;
    private double _cachedTrackPenThickness;
    private Pen? _cachedIndicatorPen;
    private IBrush? _cachedIndicatorPenBrush;
    private double _cachedIndicatorPenThickness;
    private PenLineCap _cachedIndicatorPenLineCap;

    private readonly Dictionary<int, StreamGeometry> _indeterminateArcCache = [];
    private double _cachedIndeterminateRadius;
    private SweepDirection _cachedIndeterminateSweepDirection = SweepDirection.Clockwise;
    private StreamGeometry? _cachedDeterminateArc;
    private Point _cachedDeterminateCenter;
    private double _cachedDeterminateRadius;
    private double _cachedDeterminateStartAngle;
    private double _cachedDeterminateSweep;
    private SweepDirection _cachedDeterminateDirection;

    static ProgressRing()
    {
        ValueProperty.OverrideMetadata<ProgressRing>(
            new StyledPropertyMetadata<double>(defaultBindingMode: BindingMode.OneWay));
        AffectsRender<ProgressRing>(
            ValueProperty,
            MinimumProperty,
            MaximumProperty,
            IndicatorBrushProperty,
            TrackBrushProperty,
            StrokeThicknessProperty,
            TrackThicknessProperty,
            LineCapProperty,
            SweepDirectionProperty,
            StartAngleProperty,
            IsIndeterminateProperty,
            AnimationDurationProperty);
        IsIndeterminateProperty.Changed.AddClassHandler<ProgressRing>((progress, _) =>
        {
            progress.UpdatePseudoClasses();
            progress.OnAnimationStateChanged();
        });
        ValueProperty.Changed.AddClassHandler<ProgressRing>((progress, _) => progress.UpdatePseudoClasses());
        MinimumProperty.Changed.AddClassHandler<ProgressRing>((progress, _) => progress.UpdatePseudoClasses());
        MaximumProperty.Changed.AddClassHandler<ProgressRing>((progress, _) => progress.UpdatePseudoClasses());
        IsVisibleProperty.Changed.AddClassHandler<ProgressRing>((progress, _) => progress.RequestAnimationFrame());
        OpacityProperty.Changed.AddClassHandler<ProgressRing>((progress, _) => progress.RequestAnimationFrame());
        BoundsProperty.Changed.AddClassHandler<ProgressRing>((progress, _) => progress.RequestAnimationFrame());
        IndicatorBrushProperty.Changed.AddClassHandler<ProgressRing>((progress, _) => progress.RequestAnimationFrame());
        AnimationDurationProperty.Changed.AddClassHandler<ProgressRing>((progress, _) => progress.RequestAnimationFrame());
        ContentProperty.Changed.AddClassHandler<ProgressRing>((progress, args) => progress.OnContentChanged(args));
    }

    /// <summary>Initializes a new <see cref="ProgressRing"/>.</summary>
    public ProgressRing()
    {
        UpdatePseudoClasses();
    }

    /// <summary>Gets or sets the brush used to draw the progress arc.</summary>
    public IBrush? IndicatorBrush
    {
        get => GetValue(IndicatorBrushProperty);
        set => SetValue(IndicatorBrushProperty, value);
    }

    /// <summary>Gets or sets the brush used to draw the circular track.</summary>
    public IBrush? TrackBrush
    {
        get => GetValue(TrackBrushProperty);
        set => SetValue(TrackBrushProperty, value);
    }

    /// <summary>Gets or sets the stroke thickness of the progress arc (and track when <see cref="TrackThickness"/> is NaN).</summary>
    public double StrokeThickness
    {
        get => GetValue(StrokeThicknessProperty);
        set => SetValue(StrokeThicknessProperty, value);
    }

    /// <summary>Gets or sets the track stroke thickness, or <see cref="double.NaN"/> to match <see cref="StrokeThickness"/>.</summary>
    public double TrackThickness
    {
        get => GetValue(TrackThicknessProperty);
        set => SetValue(TrackThicknessProperty, value);
    }

    /// <summary>Gets or sets the line cap style used at the ends of the progress arc.</summary>
    public PenLineCap LineCap
    {
        get => GetValue(LineCapProperty);
        set => SetValue(LineCapProperty, value);
    }

    /// <summary>Gets or sets the sweep direction of the progress arc.</summary>
    public SweepDirection SweepDirection
    {
        get => GetValue(SweepDirectionProperty);
        set => SetValue(SweepDirectionProperty, value);
    }

    /// <summary>
    /// Gets or sets the angle, in standard screen degrees, where the progress arc starts
    /// (<c>0°</c> = 3 o'clock, <c>-90°</c> = 12 o'clock, increasing clockwise; matches <see cref="GaugeBase.StartAngle"/>).
    /// </summary>
    public double StartAngle
    {
        get => GetValue(StartAngleProperty);
        set => SetValue(StartAngleProperty, value);
    }

    /// <summary>Gets or sets whether the control displays continuous indeterminate progress.</summary>
    public bool IsIndeterminate
    {
        get => GetValue(IsIndeterminateProperty);
        set => SetValue(IsIndeterminateProperty, value);
    }

    /// <summary>Gets or sets the duration of one indeterminate animation cycle.</summary>
    public TimeSpan AnimationDuration
    {
        get => GetValue(AnimationDurationProperty);
        set => SetValue(AnimationDurationProperty, value);
    }

    /// <summary>Gets or sets the optional content rendered in the center of the ring.</summary>
    [Content]
    public object? Content
    {
        get => GetValue(ContentProperty);
        set => SetValue(ContentProperty, value);
    }

    /// <summary>Gets or sets the data template used to render <see cref="Content"/>.</summary>
    public IDataTemplate? ContentTemplate
    {
        get => GetValue(ContentTemplateProperty);
        set => SetValue(ContentTemplateProperty, value);
    }

    /// <summary>Gets or sets the horizontal alignment of <see cref="Content"/>.</summary>
    public HorizontalAlignment HorizontalContentAlignment
    {
        get => GetValue(HorizontalContentAlignmentProperty);
        set => SetValue(HorizontalContentAlignmentProperty, value);
    }

    /// <summary>Gets or sets the vertical alignment of <see cref="Content"/>.</summary>
    public VerticalAlignment VerticalContentAlignment
    {
        get => GetValue(VerticalContentAlignmentProperty);
        set => SetValue(VerticalContentAlignmentProperty, value);
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        const double defaultSize = 48;
        Size baseSize = base.MeasureOverride(availableSize);
        double desiredWidth = Math.Max(defaultSize, baseSize.Width);
        double desiredHeight = Math.Max(defaultSize, baseSize.Height);
        return new Size(
            double.IsInfinity(availableSize.Width) ? desiredWidth : Math.Min(desiredWidth, Math.Max(0, availableSize.Width)),
            double.IsInfinity(availableSize.Height) ? desiredHeight : Math.Min(desiredHeight, Math.Max(0, availableSize.Height)));
    }

    /// <inheritdoc />
    public override void Render(DrawingContext context)
    {
        base.Render(context);

        double minDimension = Math.Min(Bounds.Width, Bounds.Height);
        double maxAllowedThickness = Math.Max(1, minDimension / 4);
        double indicatorThickness = Math.Min(StrokeThickness, maxAllowedThickness);
        double rawTrackThickness = double.IsFinite(TrackThickness) && TrackThickness > 0 ? TrackThickness : StrokeThickness;
        double trackThickness = Math.Min(rawTrackThickness, maxAllowedThickness);
        double maxStroke = Math.Max(indicatorThickness, trackThickness);
        double radius = Math.Max(0, (minDimension - maxStroke) / 2);
        if (radius <= 0)
        {
            return;
        }

        Point center = new(Bounds.Width / 2, Bounds.Height / 2);
        DrawTrack(context, center, radius, trackThickness);
        DrawIndicator(context, center, radius, indicatorThickness);
    }

    /// <summary>Draws the background circular track.</summary>
    protected virtual void DrawTrack(DrawingContext context, Point center, double radius, double trackThickness)
    {
        if (TrackBrush is not null)
        {
            context.DrawEllipse(null, GetTrackPen(TrackBrush, trackThickness), center, radius, radius);
        }
    }

    /// <summary>Draws either the indeterminate spinning arc or the determinate progress arc.</summary>
    protected virtual void DrawIndicator(DrawingContext context, Point center, double radius, double thickness)
    {
        if (IndicatorBrush is null)
        {
            return;
        }

        if (IsIndeterminate)
        {
            if (!_animationFrameRequested)
            {
                RequestAnimationFrame();
            }

            (double start, double sweep) = RingDrawing.CalculateIndeterminateArc(GetAnimationProgress());
            StreamGeometry geometry = GetCachedIndeterminateArc(radius, sweep, SweepDirection);
            double signedStart = SweepDirection == SweepDirection.Clockwise
                ? start + StartAngle + 90
                : -(start + 90) + StartAngle;
            double rotation = signedStart * Math.PI / 180.0;
            using (context.PushTransform(Matrix.CreateRotation(rotation) * Matrix.CreateTranslation(center.X, center.Y)))
            {
                context.DrawGeometry(null, GetIndicatorPen(IndicatorBrush, thickness, LineCap), geometry);
            }

            return;
        }

        double range = Maximum - Minimum;
        double progress = range <= 0 ? 0 : Math.Clamp((Value - Minimum) / range, 0, 1);
        if (progress >= 0.9999)
        {
            context.DrawEllipse(null, GetIndicatorPen(IndicatorBrush, thickness, PenLineCap.Flat), center, radius, radius);
        }
        else if (progress > 0)
        {
            DrawDeterminateArc(context, center, radius, thickness, StartAngle, progress * 360, SweepDirection);
        }
    }

    internal bool IsAnimationFramePending => _animationFrameRequested;

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _topLevel = TopLevel.GetTopLevel(this);
        _lastEffectiveViewport = null;
        EffectiveViewportChanged += OnEffectiveViewportChanged;
        RequestAnimationFrame();
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        EffectiveViewportChanged -= OnEffectiveViewportChanged;
        SetLayoutResumeWatch(false);
        _topLevel = null;
        _lastEffectiveViewport = null;
        _animationGeneration++;
        _animationFrameRequested = false;
        _lastFrameTimestamp = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void UpdatePseudoClasses()
    {
        bool indeterminate = IsIndeterminate;
        double range = Maximum - Minimum;
        bool completed = !indeterminate && range > 0 && Value >= Maximum;
        PseudoClasses.Set(":indeterminate", indeterminate);
        PseudoClasses.Set(":determinate", !indeterminate);
        PseudoClasses.Set(":completed", completed);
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

    private StreamGeometry GetCachedIndeterminateArc(double radius, double sweep, SweepDirection direction)
    {
        if (_cachedIndeterminateRadius != radius || _cachedIndeterminateSweepDirection != direction)
        {
            _cachedIndeterminateRadius = radius;
            _cachedIndeterminateSweepDirection = direction;
            _indeterminateArcCache.Clear();
        }

        int sweepKey = Math.Clamp((int)Math.Round(sweep * 2), 1, 719);
        if (!_indeterminateArcCache.TryGetValue(sweepKey, out StreamGeometry? geometry))
        {
            geometry = CreateDirectedArcStreamGeometry(default, radius, 0, sweepKey * 0.5, direction);
            _indeterminateArcCache[sweepKey] = geometry;
        }

        return geometry;
    }

    private void DrawDeterminateArc(
        DrawingContext context,
        Point center,
        double radius,
        double thickness,
        double start,
        double sweep,
        SweepDirection direction)
    {
        if (_cachedDeterminateArc is null ||
            _cachedDeterminateCenter != center ||
            _cachedDeterminateRadius != radius ||
            _cachedDeterminateStartAngle != start ||
            _cachedDeterminateSweep != sweep ||
            _cachedDeterminateDirection != direction)
        {
            _cachedDeterminateCenter = center;
            _cachedDeterminateRadius = radius;
            _cachedDeterminateStartAngle = start;
            _cachedDeterminateSweep = sweep;
            _cachedDeterminateDirection = direction;
            _cachedDeterminateArc = CreateDirectedArcStreamGeometry(center, radius, start, sweep, direction);
        }

        context.DrawGeometry(null, GetIndicatorPen(IndicatorBrush, thickness, LineCap), _cachedDeterminateArc);
    }

    private static StreamGeometry CreateDirectedArcStreamGeometry(
        Point center,
        double radius,
        double startAngle,
        double sweep,
        SweepDirection direction)
    {
        if (direction == SweepDirection.Clockwise)
        {
            return RingDrawing.CreateArcStreamGeometry(center, radius, startAngle, sweep);
        }

        double startRad = startAngle * Math.PI / 180.0;
        double endRad = (startAngle - sweep) * Math.PI / 180.0;
        Point startPoint = new(center.X + (Math.Cos(startRad) * radius), center.Y + (Math.Sin(startRad) * radius));
        Point endPoint = new(center.X + (Math.Cos(endRad) * radius), center.Y + (Math.Sin(endRad) * radius));
        StreamGeometry geometry = new();
        using (StreamGeometryContext gc = geometry.Open())
        {
            gc.BeginFigure(startPoint, false);
            gc.ArcTo(endPoint, new Size(radius, radius), 0, sweep > 180, SweepDirection.CounterClockwise);
        }

        return geometry;
    }

    private Pen GetTrackPen(IBrush? brush, double thickness)
    {
        if (_cachedTrackPen is null ||
            !ReferenceEquals(_cachedTrackPenBrush, brush) ||
            _cachedTrackPenThickness != thickness)
        {
            _cachedTrackPenBrush = brush;
            _cachedTrackPenThickness = thickness;
            _cachedTrackPen = new Pen(brush, thickness);
        }

        return _cachedTrackPen;
    }

    private Pen GetIndicatorPen(IBrush? brush, double thickness, PenLineCap lineCap)
    {
        if (_cachedIndicatorPen is null ||
            !ReferenceEquals(_cachedIndicatorPenBrush, brush) ||
            _cachedIndicatorPenThickness != thickness ||
            _cachedIndicatorPenLineCap != lineCap)
        {
            _cachedIndicatorPenBrush = brush;
            _cachedIndicatorPenThickness = thickness;
            _cachedIndicatorPenLineCap = lineCap;
            _cachedIndicatorPen = new Pen(brush, thickness, lineCap: lineCap);
        }

        return _cachedIndicatorPen;
    }

    private double GetAnimationProgress() => _animationPhase;

    private void OnAnimationStateChanged()
    {
        if (!CanAnimate())
        {
            _lastFrameTimestamp = null;
            SetLayoutResumeWatch(IsIndeterminate && !IsEffectivelyVisible && _topLevel is not null);
        }
        else
        {
            SetLayoutResumeWatch(false);
        }

        InvalidateVisual();
        RequestAnimationFrame();
    }

    private void OnEffectiveViewportChanged(object? sender, EffectiveViewportChangedEventArgs e)
    {
        _lastEffectiveViewport = e.EffectiveViewport;
        if (CanAnimate())
        {
            SetLayoutResumeWatch(false);
            RequestAnimationFrame();
        }
        else
        {
            _animationGeneration++;
            _animationFrameRequested = false;
            _lastFrameTimestamp = null;
            SetLayoutResumeWatch(IsIndeterminate && !IsEffectivelyVisible && _topLevel is not null);
        }
    }

    private void SetLayoutResumeWatch(bool watch)
    {
        if (_watchingLayoutForResume == watch)
        {
            return;
        }

        _watchingLayoutForResume = watch;
        if (watch)
        {
            LayoutUpdated += OnLayoutUpdatedForResume;
        }
        else
        {
            LayoutUpdated -= OnLayoutUpdatedForResume;
        }
    }

    private void OnLayoutUpdatedForResume(object? sender, EventArgs e)
    {
        if (!IsIndeterminate || _topLevel is null)
        {
            SetLayoutResumeWatch(false);
            return;
        }

        if (IsEffectivelyVisible)
        {
            SetLayoutResumeWatch(false);
            RequestAnimationFrame();
        }
    }

    private bool IsInEffectiveViewport() =>
        _lastEffectiveViewport is not { } viewport ||
        (viewport.Width > 0 &&
         viewport.Height > 0 &&
         viewport.Intersects(new Rect(Bounds.Size)));

    private bool CanAnimate() =>
        IsIndeterminate &&
        IsEffectivelyVisible &&
        IsInEffectiveViewport() &&
        Opacity > 0 &&
        IndicatorBrush is not null &&
        Bounds.Width > 0 &&
        Bounds.Height > 0;

    private void RequestAnimationFrame()
    {
        TopLevel? topLevel = _topLevel ?? TopLevel.GetTopLevel(this);
        if (!CanAnimate() || _animationFrameRequested || topLevel is null)
        {
            return;
        }

        int generation = _animationGeneration;
        _animationFrameRequested = true;
        topLevel.RequestAnimationFrame(timestamp => OnAnimationFrame(timestamp, generation));
    }

    private void OnAnimationFrame(TimeSpan timestamp, int generation)
    {
        if (generation != _animationGeneration)
        {
            return;
        }

        _animationFrameRequested = false;
        if (!CanAnimate())
        {
            _lastFrameTimestamp = null;
            SetLayoutResumeWatch(IsIndeterminate && !IsEffectivelyVisible && _topLevel is not null);
            return;
        }

        if (_lastFrameTimestamp is { } last)
        {
            double deltaMs = Math.Clamp((timestamp - last).TotalMilliseconds, 0, 100);
            double duration = Math.Max(1, AnimationDuration.TotalMilliseconds);
            _animationPhase = (_animationPhase + (deltaMs / duration)) % 1.0;
        }

        _lastFrameTimestamp = timestamp;
        InvalidateVisual();
        RequestAnimationFrame();
    }
}
