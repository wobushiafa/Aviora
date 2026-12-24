using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Presenters;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Aviora.Controls;

/// <summary>
/// Displays an animated loading indicator with built-in visuals or custom content.
/// </summary>
[TemplatePart(ContentPresenterPartName, typeof(ContentPresenter))]
[PseudoClasses(":active", ":inactive")]
public class Loading : ContentControl
{
    /// <summary>The name of the optional content presenter template part.</summary>
    public const string ContentPresenterPartName = "PART_ContentPresenter";
    /// <summary>Defines the <see cref="IndicatorStyle"/> property.</summary>
    public static readonly StyledProperty<LoadingIndicatorStyle> IndicatorStyleProperty =
        AvaloniaProperty.Register<Loading, LoadingIndicatorStyle>(nameof(IndicatorStyle));

    /// <summary>Defines the <see cref="IndicatorBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> IndicatorBrushProperty =
        AvaloniaProperty.Register<Loading, IBrush?>(nameof(IndicatorBrush), AvioraControlPalette.Accent);

    /// <summary>Defines the <see cref="TrackBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> TrackBrushProperty =
        AvaloniaProperty.Register<Loading, IBrush?>(nameof(TrackBrush), AvioraControlPalette.Subtle);

    /// <summary>Defines the <see cref="StrokeThickness"/> property.</summary>
    public static readonly StyledProperty<double> StrokeThicknessProperty =
        AvaloniaProperty.Register<Loading, double>(
            nameof(StrokeThickness),
            3,
            validate: value => double.IsFinite(value) && value > 0);

    /// <summary>Defines the <see cref="AnimationDuration"/> property.</summary>
    public static readonly StyledProperty<TimeSpan> AnimationDurationProperty =
        AvaloniaProperty.Register<Loading, TimeSpan>(
            nameof(AnimationDuration),
            TimeSpan.FromMilliseconds(900),
            validate: value => value > TimeSpan.Zero);

    /// <summary>Defines the <see cref="IsActive"/> property.</summary>
    public static readonly StyledProperty<bool> IsActiveProperty =
        AvaloniaProperty.Register<Loading, bool>(nameof(IsActive), true);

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

    private readonly Dictionary<int, StreamGeometry> _ringArcCache = [];
    private double _cachedRingArcRadius;
    private StreamGeometry? _cachedDoubleRingOuterArc;
    private double _cachedDoubleRingOuterRadius;
    private StreamGeometry? _cachedDoubleRingInnerArc;
    private double _cachedDoubleRingInnerRadius;

    static Loading()
    {
        AffectsRender<Loading>(
            IndicatorStyleProperty,
            IndicatorBrushProperty,
            TrackBrushProperty,
            StrokeThicknessProperty,
            AnimationDurationProperty,
            IsActiveProperty,
            ContentProperty);
        IsActiveProperty.Changed.AddClassHandler<Loading>((loading, _) =>
        {
            loading.UpdatePseudoClasses();
            loading.OnAnimationStateChanged();
        });
        IsVisibleProperty.Changed.AddClassHandler<Loading>((loading, _) => loading.RequestAnimationFrame());
        OpacityProperty.Changed.AddClassHandler<Loading>((loading, _) => loading.RequestAnimationFrame());
        BoundsProperty.Changed.AddClassHandler<Loading>((loading, _) => loading.RequestAnimationFrame());
        IndicatorBrushProperty.Changed.AddClassHandler<Loading>((loading, _) => loading.RequestAnimationFrame());
        AnimationDurationProperty.Changed.AddClassHandler<Loading>((loading, _) => loading.RequestAnimationFrame());
        ContentProperty.Changed.AddClassHandler<Loading>((loading, _) => loading.OnAnimationStateChanged());
    }

    /// <summary>Initializes a new <see cref="Loading"/> indicator.</summary>
    public Loading()
    {
        UpdatePseudoClasses();
    }

    private void UpdatePseudoClasses()
    {
        bool active = IsActive;
        PseudoClasses.Set(":active", active);
        PseudoClasses.Set(":inactive", !active);
    }

    /// <summary>Gets or sets the built-in indicator visual.</summary>
    public LoadingIndicatorStyle IndicatorStyle
    {
        get => GetValue(IndicatorStyleProperty);
        set => SetValue(IndicatorStyleProperty, value);
    }

    /// <summary>Gets or sets the brush used to draw the active indicator.</summary>
    public IBrush? IndicatorBrush
    {
        get => GetValue(IndicatorBrushProperty);
        set => SetValue(IndicatorBrushProperty, value);
    }

    /// <summary>Gets or sets the brush used to draw inactive indicator tracks.</summary>
    public IBrush? TrackBrush
    {
        get => GetValue(TrackBrushProperty);
        set => SetValue(TrackBrushProperty, value);
    }

    /// <summary>Gets or sets the stroke thickness of built-in indicators.</summary>
    public double StrokeThickness
    {
        get => GetValue(StrokeThicknessProperty);
        set => SetValue(StrokeThicknessProperty, value);
    }

    /// <summary>Gets or sets the time required for one animation cycle.</summary>
    public TimeSpan AnimationDuration
    {
        get => GetValue(AnimationDurationProperty);
        set => SetValue(AnimationDurationProperty, value);
    }

    /// <summary>Gets or sets whether the indicator is visible and animating.</summary>
    public bool IsActive
    {
        get => GetValue(IsActiveProperty);
        set => SetValue(IsActiveProperty, value);
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        if (Content is not null)
        {
            return base.MeasureOverride(availableSize);
        }

        const double defaultSize = 32;
        return new Size(
            double.IsInfinity(availableSize.Width) ? defaultSize : Math.Min(defaultSize, availableSize.Width),
            double.IsInfinity(availableSize.Height) ? defaultSize : Math.Min(defaultSize, availableSize.Height));
    }

    /// <inheritdoc />
    public override void Render(DrawingContext context)
    {
        base.Render(context);

        if (!IsActive || Content is not null || IndicatorBrush is null || Bounds.Width <= 0 || Bounds.Height <= 0)
        {
            return;
        }

        if (!_animationFrameRequested)
        {
            RequestAnimationFrame();
        }

        double progress = GetAnimationProgress();
        DrawIndicator(context, IndicatorStyle, progress);
    }

    /// <summary>
    /// Draws the built-in loading indicator for the given <paramref name="style"/> and cycle <paramref name="progress"/>.
    /// Override to customize or replace built-in indicator rendering.
    /// </summary>
    protected virtual void DrawIndicator(DrawingContext context, LoadingIndicatorStyle style, double progress)
    {
        switch (style)
        {
            case LoadingIndicatorStyle.Ring:
                DrawRing(context, progress);
                break;
            case LoadingIndicatorStyle.Dots:
                DrawDots(context, progress);
                break;
            case LoadingIndicatorStyle.Pulse:
                DrawPulse(context, progress);
                break;
            case LoadingIndicatorStyle.Bars:
                DrawBars(context, progress);
                break;
            case LoadingIndicatorStyle.Wave:
                DrawWave(context, progress);
                break;
            case LoadingIndicatorStyle.Orbit:
                DrawOrbit(context, progress);
                break;
            case LoadingIndicatorStyle.DoubleRing:
                DrawDoubleRing(context, progress);
                break;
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

    private double GetAnimationProgress() => _animationPhase;

    private StreamGeometry GetCachedCanonicalRingArc(double radius, double sweep)
    {
        if (_cachedRingArcRadius != radius)
        {
            _cachedRingArcRadius = radius;
            _ringArcCache.Clear();
        }

        int sweepKey = Math.Clamp((int)Math.Round(sweep * 2), 1, 719);
        if (!_ringArcCache.TryGetValue(sweepKey, out StreamGeometry? geometry))
        {
            geometry = RingDrawing.CreateArcStreamGeometry(default, radius, 0, sweepKey * 0.5);
            _ringArcCache[sweepKey] = geometry;
        }

        return geometry;
    }

    private void DrawRing(DrawingContext context, double progress)
    {
        double thickness = GetEffectiveThickness();
        Point center = GetCenter();
        double radius = GetRadius(thickness);
        if (radius <= 0)
        {
            return;
        }

        if (TrackBrush is not null)
        {
            using (context.PushOpacity(0.45))
            {
                context.DrawEllipse(null, GetTrackPen(TrackBrush, thickness), center, radius, radius);
            }
        }

        (double startAngle, double sweep) = CalculateRingArc(progress);
        StreamGeometry geometry = GetCachedCanonicalRingArc(radius, sweep);
        using (context.PushTransform(Matrix.CreateRotation(startAngle * Math.PI / 180.0) * Matrix.CreateTranslation(center.X, center.Y)))
        {
            context.DrawGeometry(null, GetIndicatorPen(IndicatorBrush, thickness, PenLineCap.Round), geometry);
        }
    }

    internal static (double StartAngle, double SweepAngle) CalculateRingArc(double progress) =>
        RingDrawing.CalculateIndeterminateArc(progress);

    private void DrawDots(DrawingContext context, double progress)
    {
        double size = Math.Min(Bounds.Width, Bounds.Height);
        double radius = Math.Max(1, Math.Min(size / 9, StrokeThickness));
        double spacing = radius * 3;
        Point center = GetCenter();

        for (int index = 0; index < 3; index++)
        {
            double phase = (progress - (index * 0.16) + 1) % 1;
            double wave = (Math.Sin(phase * Math.Tau) + 1) / 2;
            double dotRadius = radius * (0.72 + (wave * 0.28));
            double offsetY = -wave * radius * 1.5;
            using (context.PushOpacity(0.4 + (wave * 0.6)))
            {
                context.DrawEllipse(
                    IndicatorBrush,
                    null,
                    new Point(center.X + ((index - 1) * spacing), center.Y + offsetY),
                    dotRadius,
                    dotRadius);
            }
        }
    }

    private void DrawPulse(DrawingContext context, double progress)
    {
        double thickness = GetEffectiveThickness();
        Point center = GetCenter();
        double maximumRadius = GetRadius(thickness);
        if (maximumRadius <= 0)
        {
            return;
        }

        Pen pulsePen = GetIndicatorPen(IndicatorBrush, thickness, PenLineCap.Flat);
        for (int index = 0; index < 2; index++)
        {
            double phase = (progress + (index * 0.5)) % 1;
            double radius = maximumRadius * (0.25 + (phase * 0.75));
            using (context.PushOpacity(1 - phase))
            {
                context.DrawEllipse(null, pulsePen, center, radius, radius);
            }
        }

        context.DrawEllipse(IndicatorBrush, null, center, thickness, thickness);
    }

    private void DrawBars(DrawingContext context, double progress)
    {
        double width = Math.Min(Bounds.Width, Bounds.Height);
        double thickness = Math.Min(GetEffectiveThickness(), Math.Max(1, width / 8));
        double spacing = thickness * 1.65;
        Point center = GetCenter();

        Pen barPen = GetIndicatorPen(IndicatorBrush, thickness, PenLineCap.Round);
        for (int index = 0; index < 5; index++)
        {
            double phase = (progress - (index * 0.1) + 1) % 1;
            double wave = (Math.Sin(phase * Math.Tau) + 1) / 2;
            double halfHeight = Math.Max(thickness, width * (0.16 + (wave * 0.24)));
            double x = center.X + ((index - 2) * spacing);
            context.DrawLine(
                barPen,
                new Point(x, center.Y - halfHeight),
                new Point(x, center.Y + halfHeight));
        }
    }

    private void DrawWave(DrawingContext context, double progress)
    {
        double size = Math.Min(Bounds.Width, Bounds.Height);
        double maxRadius = size / 12.8;
        double radius = Math.Max(0.5, Math.Min(maxRadius, StrokeThickness));
        double spacing = radius * 2.6;
        Point center = GetCenter();

        for (int index = 0; index < 5; index++)
        {
            double phase = (progress - (index * 0.1) + 1) % 1;
            double wave = Math.Sin(phase * Math.Tau);
            double opacity = 0.55 + (((wave + 1) / 2) * 0.45);
            using (context.PushOpacity(opacity))
            {
                context.DrawEllipse(
                    IndicatorBrush,
                    null,
                    new Point(center.X + ((index - 2) * spacing), center.Y - (wave * size * 0.16)),
                    radius,
                    radius);
            }
        }
    }

    private void DrawOrbit(DrawingContext context, double progress)
    {
        double size = Math.Min(Bounds.Width, Bounds.Height);
        double dotRadius = Math.Max(1, Math.Min(StrokeThickness, size / 10));
        double orbitRadius = Math.Max(0, (size / 2) - dotRadius);
        Point center = GetCenter();

        for (int index = 0; index < 3; index++)
        {
            double phase = (progress + (index / 3d)) % 1;
            double angle = phase * Math.Tau;
            using (context.PushOpacity(1 - (index * 0.25)))
            {
                context.DrawEllipse(
                    IndicatorBrush,
                    null,
                    new Point(center.X + (Math.Cos(angle) * orbitRadius), center.Y + (Math.Sin(angle) * orbitRadius)),
                    dotRadius * (1 - (index * 0.12)),
                    dotRadius * (1 - (index * 0.12)));
            }
        }
    }

    private void DrawDoubleRing(DrawingContext context, double progress)
    {
        double thickness = GetEffectiveThickness();
        Point center = GetCenter();
        double outerRadius = GetRadius(thickness);
        double innerRadius = outerRadius - (thickness * 2.2);
        if (innerRadius <= 0)
        {
            DrawRing(context, progress);
            return;
        }

        if (_cachedDoubleRingOuterArc is null || _cachedDoubleRingOuterRadius != outerRadius)
        {
            _cachedDoubleRingOuterRadius = outerRadius;
            _cachedDoubleRingOuterArc = RingDrawing.CreateArcStreamGeometry(default, outerRadius, -90, 135);
        }

        if (_cachedDoubleRingInnerArc is null || _cachedDoubleRingInnerRadius != innerRadius)
        {
            _cachedDoubleRingInnerRadius = innerRadius;
            _cachedDoubleRingInnerArc = RingDrawing.CreateArcStreamGeometry(default, innerRadius, -90, 110);
        }

        Pen pen = GetIndicatorPen(IndicatorBrush, thickness, PenLineCap.Round);
        using (context.PushTransform(Matrix.CreateRotation(progress * Math.Tau) * Matrix.CreateTranslation(center.X, center.Y)))
        {
            context.DrawGeometry(null, pen, _cachedDoubleRingOuterArc);
        }

        using (context.PushOpacity(0.65))
        using (context.PushTransform(Matrix.CreateRotation(-progress * Math.Tau) * Matrix.CreateTranslation(center.X, center.Y)))
        {
            context.DrawGeometry(null, pen, _cachedDoubleRingInnerArc);
        }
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

    private void OnAnimationStateChanged()
    {
        if (!CanAnimate())
        {
            _lastFrameTimestamp = null;
            SetLayoutResumeWatch(IsActive && Content is null && !IsEffectivelyVisible && _topLevel is not null);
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
            SetLayoutResumeWatch(IsActive && Content is null && !IsEffectivelyVisible && _topLevel is not null);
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
        if (!IsActive || Content is not null || _topLevel is null)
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
        IsActive &&
        IsEffectivelyVisible &&
        IsInEffectiveViewport() &&
        Content is null &&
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
            SetLayoutResumeWatch(IsActive && Content is null && !IsEffectivelyVisible && _topLevel is not null);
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

    private Point GetCenter() => new(Bounds.Width / 2, Bounds.Height / 2);

    private double GetEffectiveThickness() =>
        Math.Min(StrokeThickness, Math.Max(1, Math.Min(Bounds.Width, Bounds.Height) / 4));

    private double GetRadius(double thickness) =>
        Math.Max(0, (Math.Min(Bounds.Width, Bounds.Height) - thickness) / 2);

}
