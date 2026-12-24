using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Aviora.Controls;

/// <summary>
/// Renders an expanding pulse wave halo behind a <see cref="Badge"/> when processing is active.
/// </summary>
public sealed class BadgeWave : Control
{
    /// <summary>Defines the <see cref="WaveBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> WaveBrushProperty =
        AvaloniaProperty.Register<BadgeWave, IBrush?>(nameof(WaveBrush));

    /// <summary>Defines the <see cref="CornerRadius"/> property.</summary>
    public static readonly StyledProperty<CornerRadius> CornerRadiusProperty =
        AvaloniaProperty.Register<BadgeWave, CornerRadius>(nameof(CornerRadius));

    /// <summary>Defines the <see cref="IsActive"/> property.</summary>
    public static readonly StyledProperty<bool> IsActiveProperty =
        AvaloniaProperty.Register<BadgeWave, bool>(nameof(IsActive));

    /// <summary>Defines the <see cref="MaxSpread"/> property.</summary>
    public static readonly StyledProperty<double> MaxSpreadProperty =
        AvaloniaProperty.Register<BadgeWave, double>(
            nameof(MaxSpread),
            5.5,
            validate: value => double.IsFinite(value) && value > 0);

    /// <summary>Defines the <see cref="AnimationDuration"/> property.</summary>
    public static readonly StyledProperty<TimeSpan> AnimationDurationProperty =
        AvaloniaProperty.Register<BadgeWave, TimeSpan>(
            nameof(AnimationDuration),
            TimeSpan.FromMilliseconds(1600),
            validate: value => value > TimeSpan.Zero);

    private TopLevel? _topLevel;
    private bool _animationFrameRequested;
    private bool _watchingLayoutForResume;
    private Rect? _lastEffectiveViewport;
    private int _animationGeneration;
    private double _phase;
    private TimeSpan? _lastFrameTimestamp;

    static BadgeWave()
    {
        AffectsRender<BadgeWave>(
            WaveBrushProperty,
            CornerRadiusProperty,
            IsActiveProperty,
            MaxSpreadProperty);
        IsActiveProperty.Changed.AddClassHandler<BadgeWave>((wave, _) => wave.OnAnimationStateChanged());
        IsVisibleProperty.Changed.AddClassHandler<BadgeWave>((wave, _) => wave.OnAnimationStateChanged());
        OpacityProperty.Changed.AddClassHandler<BadgeWave>((wave, _) => wave.OnAnimationStateChanged());
        WaveBrushProperty.Changed.AddClassHandler<BadgeWave>((wave, _) => wave.OnAnimationStateChanged());
        BoundsProperty.Changed.AddClassHandler<BadgeWave>((wave, _) => wave.OnAnimationStateChanged());
    }

    /// <summary>
    /// Initializes a new <see cref="BadgeWave"/>.
    /// </summary>
    public BadgeWave()
    {
        ClipToBounds = false;
        IsHitTestVisible = false;
    }

    /// <summary>
    /// Gets or sets the brush used to paint the expanding wave halo.
    /// </summary>
    public IBrush? WaveBrush
    {
        get => GetValue(WaveBrushProperty);
        set => SetValue(WaveBrushProperty, value);
    }

    /// <summary>
    /// Gets or sets the corner radius of the inner badge shape that the wave expands from.
    /// </summary>
    public CornerRadius CornerRadius
    {
        get => GetValue(CornerRadiusProperty);
        set => SetValue(CornerRadiusProperty, value);
    }

    /// <summary>
    /// Gets or sets whether the pulse animation is currently running.
    /// </summary>
    public bool IsActive
    {
        get => GetValue(IsActiveProperty);
        set => SetValue(IsActiveProperty, value);
    }

    /// <summary>
    /// Gets or sets the maximum outward expansion distance of the wave in DIPs.
    /// </summary>
    public double MaxSpread
    {
        get => GetValue(MaxSpreadProperty);
        set => SetValue(MaxSpreadProperty, value);
    }

    /// <summary>
    /// Gets or sets the duration of one full pulse cycle.
    /// </summary>
    public TimeSpan AnimationDuration
    {
        get => GetValue(AnimationDurationProperty);
        set => SetValue(AnimationDurationProperty, value);
    }

    internal bool IsAnimationFramePending => _animationFrameRequested;

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _topLevel = TopLevel.GetTopLevel(this);
        _lastEffectiveViewport = null;
        EffectiveViewportChanged += OnEffectiveViewportChanged;
        OnAnimationStateChanged();
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        EffectiveViewportChanged -= OnEffectiveViewportChanged;
        SetLayoutResumeWatch(false);
        StopAnimation();
        _lastEffectiveViewport = null;
        _topLevel = null;
        base.OnDetachedFromVisualTree(e);
    }

    /// <inheritdoc />
    public override void Render(DrawingContext context)
    {
        if (!IsActive || WaveBrush is null || Bounds.Width <= 0 || Bounds.Height <= 0)
        {
            return;
        }

        if (!_animationFrameRequested)
        {
            RequestNextFrame();
        }

        double t = Math.Clamp(_phase, 0.0, 1.0);
        double inv = 1.0 - t;
        double eased = 1.0 - (inv * inv * inv);
        double alpha = (1.0 - eased) * 0.58;
        if (alpha <= 0.005)
        {
            return;
        }

        double spread = eased * MaxSpread;
        double maxBaseRadius = Math.Min(Bounds.Width, Bounds.Height) * 0.5;
        CornerRadius baseRadius = CornerRadius;

        double tl = Math.Min(baseRadius.TopLeft, maxBaseRadius) + spread;
        double tr = Math.Min(baseRadius.TopRight, maxBaseRadius) + spread;
        double br = Math.Min(baseRadius.BottomRight, maxBaseRadius) + spread;
        double bl = Math.Min(baseRadius.BottomLeft, maxBaseRadius) + spread;

        Rect inflated = new(
            -spread,
            -spread,
            Bounds.Width + (spread * 2.0),
            Bounds.Height + (spread * 2.0));

        RoundedRect roundedRect = new(inflated, tl, tr, br, bl);
        using (context.PushOpacity(alpha))
        {
            context.DrawRectangle(WaveBrush, null, roundedRect);
        }
    }

    private void OnAnimationStateChanged()
    {
        if (!ShouldAnimate())
        {
            StopAnimation();
            SetLayoutResumeWatch(IsActive && !IsEffectivelyVisible && _topLevel is not null);
            InvalidateVisual();
            return;
        }

        SetLayoutResumeWatch(false);
        RequestNextFrame();
    }

    private void OnEffectiveViewportChanged(object? sender, EffectiveViewportChangedEventArgs e)
    {
        _lastEffectiveViewport = e.EffectiveViewport;
        OnAnimationStateChanged();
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
        if (!IsActive || _topLevel is null)
        {
            SetLayoutResumeWatch(false);
            return;
        }

        if (IsEffectivelyVisible)
        {
            SetLayoutResumeWatch(false);
            OnAnimationStateChanged();
        }
    }

    private bool IsInEffectiveViewport() =>
        _lastEffectiveViewport is not { } viewport ||
        (viewport.Width > 0 &&
         viewport.Height > 0 &&
         viewport.Intersects(new Rect(Bounds.Size).Inflate(MaxSpread)));

    private bool ShouldAnimate() =>
        IsActive
        && IsEffectivelyVisible
        && IsInEffectiveViewport()
        && Opacity > 0
        && WaveBrush is not null
        && Bounds.Width > 0
        && Bounds.Height > 0
        && _topLevel is not null;

    private void StopAnimation()
    {
        _animationGeneration++;
        _animationFrameRequested = false;
        _lastFrameTimestamp = null;
        _phase = 0.0;
    }

    private void RequestNextFrame()
    {
        if (_animationFrameRequested || !ShouldAnimate())
        {
            return;
        }

        _animationFrameRequested = true;
        int generation = _animationGeneration;
        _topLevel!.RequestAnimationFrame(timestamp => OnAnimationFrame(timestamp, generation));
    }

    private void OnAnimationFrame(TimeSpan timestamp, int generation)
    {
        _animationFrameRequested = false;
        if (generation != _animationGeneration || !ShouldAnimate())
        {
            if (IsActive && !IsEffectivelyVisible && _topLevel is not null)
            {
                SetLayoutResumeWatch(true);
            }

            return;
        }

        if (_lastFrameTimestamp is { } previous)
        {
            double elapsedMs = Math.Max(0.0, (timestamp - previous).TotalMilliseconds);
            double durationMs = Math.Max(1.0, AnimationDuration.TotalMilliseconds);
            _phase = (_phase + (elapsedMs / durationMs)) % 1.0;
        }

        _lastFrameTimestamp = timestamp;
        InvalidateVisual();
        RequestNextFrame();
    }
}
