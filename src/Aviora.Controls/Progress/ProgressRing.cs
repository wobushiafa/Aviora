using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Aviora.Controls;

/// <summary>
/// Displays determinate progress as a circular arc or an animated ring for indeterminate progress.
/// </summary>
public class ProgressRing : RangeBase
{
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

    /// <summary>Defines the <see cref="StartAngle"/> property.</summary>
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

    private bool _animationFrameRequested;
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
    private StreamGeometry? _cachedDeterminateArc;
    private Point _cachedDeterminateCenter;
    private double _cachedDeterminateRadius;
    private double _cachedDeterminateStartAngle;
    private double _cachedDeterminateSweep;

    static ProgressRing()
    {
        AffectsRender<ProgressRing>(
            ValueProperty,
            MinimumProperty,
            MaximumProperty,
            IndicatorBrushProperty,
            TrackBrushProperty,
            StrokeThicknessProperty,
            StartAngleProperty,
            IsIndeterminateProperty,
            AnimationDurationProperty);
        IsIndeterminateProperty.Changed.AddClassHandler<ProgressRing>((progress, _) => progress.OnAnimationStateChanged());
        IsVisibleProperty.Changed.AddClassHandler<ProgressRing>((progress, _) => progress.RequestAnimationFrame());
        OpacityProperty.Changed.AddClassHandler<ProgressRing>((progress, _) => progress.RequestAnimationFrame());
        BoundsProperty.Changed.AddClassHandler<ProgressRing>((progress, _) => progress.RequestAnimationFrame());
        IndicatorBrushProperty.Changed.AddClassHandler<ProgressRing>((progress, _) => progress.RequestAnimationFrame());
        AnimationDurationProperty.Changed.AddClassHandler<ProgressRing>((progress, _) => progress.RequestAnimationFrame());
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

    /// <summary>Gets or sets the thickness of the track and progress arc.</summary>
    public double StrokeThickness
    {
        get => GetValue(StrokeThicknessProperty);
        set => SetValue(StrokeThicknessProperty, value);
    }

    /// <summary>
    /// Gets or sets the angle, in degrees, where the progress arc starts.
    /// Zero degrees is the rightmost point and positive angles advance clockwise.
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

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        const double defaultSize = 48;
        return new Size(
            double.IsInfinity(availableSize.Width) ? defaultSize : Math.Min(defaultSize, availableSize.Width),
            double.IsInfinity(availableSize.Height) ? defaultSize : Math.Min(defaultSize, availableSize.Height));
    }

    /// <inheritdoc />
    public override void Render(DrawingContext context)
    {
        base.Render(context);

        double thickness = Math.Min(StrokeThickness, Math.Max(1, Math.Min(Bounds.Width, Bounds.Height) / 4));
        double radius = Math.Max(0, (Math.Min(Bounds.Width, Bounds.Height) - thickness) / 2);
        if (radius <= 0)
        {
            return;
        }

        Point center = new(Bounds.Width / 2, Bounds.Height / 2);
        if (TrackBrush is not null)
        {
            context.DrawEllipse(null, GetTrackPen(TrackBrush, thickness), center, radius, radius);
        }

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
            StreamGeometry geometry = GetCachedIndeterminateArc(radius, sweep);
            double rotation = (start + StartAngle + 90) * Math.PI / 180.0;
            using (context.PushTransform(Matrix.CreateRotation(rotation) * Matrix.CreateTranslation(center.X, center.Y)))
            {
                context.DrawGeometry(null, GetIndicatorPen(IndicatorBrush, thickness, PenLineCap.Round), geometry);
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
            DrawDeterminateArc(context, center, radius, thickness, StartAngle, progress * 360);
        }
    }

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _topLevel = TopLevel.GetTopLevel(this);
        EffectiveViewportChanged += OnEffectiveViewportChanged;
        RequestAnimationFrame();
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        EffectiveViewportChanged -= OnEffectiveViewportChanged;
        _topLevel = null;
        _animationGeneration++;
        _animationFrameRequested = false;
        _lastFrameTimestamp = null;
        base.OnDetachedFromVisualTree(e);
    }

    private StreamGeometry GetCachedIndeterminateArc(double radius, double sweep)
    {
        if (_cachedIndeterminateRadius != radius)
        {
            _cachedIndeterminateRadius = radius;
            _indeterminateArcCache.Clear();
        }

        int sweepKey = Math.Clamp((int)Math.Round(sweep * 2), 1, 719);
        if (!_indeterminateArcCache.TryGetValue(sweepKey, out StreamGeometry? geometry))
        {
            geometry = RingDrawing.CreateArcStreamGeometry(default, radius, 0, sweepKey * 0.5);
            _indeterminateArcCache[sweepKey] = geometry;
        }

        return geometry;
    }

    private void DrawDeterminateArc(DrawingContext context, Point center, double radius, double thickness, double start, double sweep)
    {
        if (_cachedDeterminateArc is null ||
            _cachedDeterminateCenter != center ||
            _cachedDeterminateRadius != radius ||
            _cachedDeterminateStartAngle != start ||
            _cachedDeterminateSweep != sweep)
        {
            _cachedDeterminateCenter = center;
            _cachedDeterminateRadius = radius;
            _cachedDeterminateStartAngle = start;
            _cachedDeterminateSweep = sweep;
            _cachedDeterminateArc = RingDrawing.CreateArcStreamGeometry(center, radius, start, sweep);
        }

        context.DrawGeometry(null, GetIndicatorPen(IndicatorBrush, thickness, PenLineCap.Round), _cachedDeterminateArc);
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
        }

        InvalidateVisual();
        RequestAnimationFrame();
    }

    private void OnEffectiveViewportChanged(object? sender, EffectiveViewportChangedEventArgs e)
    {
        if (CanAnimate())
        {
            RequestAnimationFrame();
        }
        else
        {
            _animationGeneration++;
            _animationFrameRequested = false;
            _lastFrameTimestamp = null;
        }
    }

    private bool CanAnimate() =>
        IsIndeterminate &&
        IsEffectivelyVisible &&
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
