using System.Diagnostics;
using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Rendering.Composition;
using Avalonia.VisualTree;
using Aviora.Controls.Presentation;

namespace Aviora.Controls;

/// <summary>
/// A <see cref="ContentControl"/> that smoothly transitions between old and new content,
/// designed to pair with <see cref="HeroHost"/> so non-hero content fades instead of snapping.
/// </summary>
[TemplatePart(OutgoingSnapshotPartName, typeof(Image))]
[TemplatePart(ContentPresenterPartName, typeof(ContentControl))]
[PseudoClasses(":transitioning")]
public class HeroTransitionControl : ContentControl
{
    internal const string OutgoingSnapshotPartName = "PART_OutgoingSnapshot";
    internal const string ContentPresenterPartName = "PART_ContentPresenter";

    private static readonly Easing DefaultEasing = new CubicEaseOut();

    /// <summary>Defines the <see cref="IsAnimationEnabled"/> property.</summary>
    public static readonly StyledProperty<bool> IsAnimationEnabledProperty =
        AvaloniaProperty.Register<HeroTransitionControl, bool>(nameof(IsAnimationEnabled), true);

    /// <summary>Defines the <see cref="TransitionDuration"/> property.</summary>
    public static readonly StyledProperty<TimeSpan> TransitionDurationProperty =
        AvaloniaProperty.Register<HeroTransitionControl, TimeSpan>(
            nameof(TransitionDuration),
            TimeSpan.FromMilliseconds(180),
            validate: value => value >= TimeSpan.Zero);

    /// <summary>Defines the <see cref="TransitionEasing"/> property.</summary>
    public static readonly StyledProperty<Easing?> TransitionEasingProperty =
        AvaloniaProperty.Register<HeroTransitionControl, Easing?>(nameof(TransitionEasing), DefaultEasing);

    /// <summary>Defines the <see cref="TransitionMode"/> property.</summary>
    public static readonly StyledProperty<HeroContentTransitionMode> TransitionModeProperty =
        AvaloniaProperty.Register<HeroTransitionControl, HeroContentTransitionMode>(
            nameof(TransitionMode),
            HeroContentTransitionMode.Fade);

    /// <summary>Defines the <see cref="MaxSnapshotSize"/> property.</summary>
    public static readonly StyledProperty<double> MaxSnapshotSizeProperty =
        AvaloniaProperty.Register<HeroTransitionControl, double>(
            nameof(MaxSnapshotSize),
            1280.0,
            validate: value => double.IsFinite(value) && value >= 0);

    private Image? _outgoingImage;
    private ContentControl? _presenter;
    private readonly ScaleTransform _outScale = new(1, 1);
    private readonly TranslateTransform _outTranslate = new(0, 0);
    private readonly TranslateTransform _inTranslate = new(0, 0);
    private RenderTargetBitmap? _outgoingBitmap;
    private IDisposable? _completionSchedule;
    private bool _isTransitioning;
    private bool _frameRequested;
    private long _startTimestamp;

    /// <summary>Gets or sets whether content transitions are animated.</summary>
    public bool IsAnimationEnabled
    {
        get => GetValue(IsAnimationEnabledProperty);
        set => SetValue(IsAnimationEnabledProperty, value);
    }

    /// <summary>Gets or sets the duration of the content transition.</summary>
    public TimeSpan TransitionDuration
    {
        get => GetValue(TransitionDurationProperty);
        set => SetValue(TransitionDurationProperty, value);
    }

    /// <summary>Gets or sets the easing function used for the content transition.</summary>
    public Easing? TransitionEasing
    {
        get => GetValue(TransitionEasingProperty);
        set => SetValue(TransitionEasingProperty, value);
    }

    /// <summary>Gets or sets the transition style when switching content.</summary>
    public HeroContentTransitionMode TransitionMode
    {
        get => GetValue(TransitionModeProperty);
        set => SetValue(TransitionModeProperty, value);
    }

    /// <summary>
    /// Gets or sets the maximum pixel dimension (width or height) for captured outgoing snapshots.
    /// Set to <c>0</c> to disable dimension capping.
    /// </summary>
    public double MaxSnapshotSize
    {
        get => GetValue(MaxSnapshotSizeProperty);
        set => SetValue(MaxSnapshotSizeProperty, value);
    }

    internal PixelSize? LastSnapshotPixelSize { get; private set; }

    /// <inheritdoc />
    protected override Type StyleKeyOverride => typeof(HeroTransitionControl);

    /// <inheritdoc />
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        StopTransition();

        _outgoingImage = e.NameScope.Find<Image>(OutgoingSnapshotPartName);
        _presenter = e.NameScope.Find<ContentControl>(ContentPresenterPartName);

        if (_presenter is not null)
        {
            _presenter.Content = Content;
            _presenter.SetCurrentValue(Visual.OpacityProperty, 1.0);
            _presenter.RenderTransform = null;
        }

        if (_outgoingImage is not null)
        {
            _outgoingImage.SetCurrentValue(Visual.IsVisibleProperty, false);
            _outgoingImage.SetCurrentValue(Visual.OpacityProperty, 0.0);
            _outgoingImage.Source = null;
        }
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == ContentProperty && _presenter is not null)
        {
            OnContentChanged(change.OldValue, change.NewValue);
        }
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _frameRequested = false;
        StopTransition();
        base.OnDetachedFromVisualTree(e);
    }

    private void OnContentChanged(object? oldContent, object? newContent)
    {
        if (_presenter is null)
        {
            return;
        }

        StopTransition();

        bool canAnimate = IsAnimationEnabled &&
            TransitionDuration > TimeSpan.Zero &&
            _outgoingImage is not null &&
            oldContent is not null &&
            TopLevel.GetTopLevel(this) is not null &&
            _presenter.Bounds.Width >= 1 &&
            _presenter.Bounds.Height >= 1;

        Size outgoingSize = _presenter.Bounds.Size;
        if (canAnimate)
        {
            _outgoingBitmap = CaptureOutgoingSnapshot(_presenter);
        }

        _presenter.Content = newContent;

        if (!canAnimate || _outgoingBitmap is null || _outgoingImage is null)
        {
            _outgoingBitmap?.Dispose();
            _outgoingBitmap = null;
            _presenter.SetCurrentValue(Visual.OpacityProperty, 1.0);
            _presenter.RenderTransform = null;
            return;
        }

        _outgoingImage.Width = outgoingSize.Width;
        _outgoingImage.Height = outgoingSize.Height;
        _outgoingImage.Source = _outgoingBitmap;
        _outgoingImage.SetCurrentValue(Visual.IsVisibleProperty, true);

        _isTransitioning = true;
        PseudoClasses.Set(":transitioning", true);
        _startTimestamp = Stopwatch.GetTimestamp();

        if (OverlayCompositionAnimator.TryGetVisual(_outgoingImage, out CompositionVisual? outgoingVisual) &&
            OverlayCompositionAnimator.TryGetVisual(_presenter, out CompositionVisual? presenterVisual))
        {
            // Match each control's managed Opacity to the animation start value so subsequent
            // Visual.SynchronizeCompositionProperties calls during incoming-content layout
            // short-circuit instead of cancelling the running compositor opacity animation.
            _outgoingImage.SetCurrentValue(Visual.OpacityProperty, 1.0);
            _presenter.SetCurrentValue(Visual.OpacityProperty, newContent is null ? 1.0 : 0.0);
            StartCompositionTransition(outgoingVisual!, presenterVisual!, outgoingSize, newContent is null);
            return;
        }

        _outgoingImage.SetCurrentValue(Visual.OpacityProperty, 1.0);
        _outgoingImage.RenderTransform = null;
        _presenter.SetCurrentValue(Visual.OpacityProperty, newContent is null ? 1.0 : 0.0);
        ApplyTransforms(0);
        RequestNextFrame();
    }

    private void StartCompositionTransition(
        CompositionVisual outgoingVisual,
        CompositionVisual presenterVisual,
        Size outgoingSize,
        bool isNewContentNull)
    {
        TimeSpan duration = TransitionDuration;
        Easing easing = TransitionEasing ?? DefaultEasing;

        outgoingVisual.StopAnimation(OverlayCompositionAnimator.OpacityPropertyName);
        outgoingVisual.StopAnimation(OverlayCompositionAnimator.ScalePropertyName);
        outgoingVisual.StopAnimation(OverlayCompositionAnimator.TranslationPropertyName);
        presenterVisual.StopAnimation(OverlayCompositionAnimator.OpacityPropertyName);
        presenterVisual.StopAnimation(OverlayCompositionAnimator.TranslationPropertyName);

        OverlayCompositionAnimator.AnimateOpacity(outgoingVisual, 1.0f, 0.0f, duration, easing);

        if (!isNewContentNull)
        {
            OverlayCompositionAnimator.AnimateOpacity(presenterVisual, 0.0f, 1.0f, duration, easing);
        }
        else
        {
            OverlayCompositionAnimator.SetOpacityForced(presenterVisual, 1.0f);
        }

        switch (TransitionMode)
        {
            case HeroContentTransitionMode.FadeScale:
            {
                OverlayCompositionAnimator.AnimateScale(
                    outgoingVisual,
                    new Vector3D(1, 1, 1),
                    new Vector3D(0.97, 0.97, 1),
                    new Vector3D(outgoingSize.Width * 0.5, outgoingSize.Height * 0.5, 0),
                    duration,
                    easing);
                break;
            }
            case HeroContentTransitionMode.SlideVertical:
            {
                OverlayCompositionAnimator.AnimateTranslation(
                    outgoingVisual,
                    new Vector3D(0, 0, 0),
                    new Vector3D(0, -14.0, 0),
                    duration,
                    easing);
                OverlayCompositionAnimator.AnimateTranslation(
                    presenterVisual,
                    new Vector3D(0, 18.0, 0),
                    new Vector3D(0, 0, 0),
                    duration,
                    easing);
                break;
            }
            case HeroContentTransitionMode.SlideHorizontal:
            {
                OverlayCompositionAnimator.AnimateTranslation(
                    outgoingVisual,
                    new Vector3D(0, 0, 0),
                    new Vector3D(-20.0, 0, 0),
                    duration,
                    easing);
                OverlayCompositionAnimator.AnimateTranslation(
                    presenterVisual,
                    new Vector3D(24.0, 0, 0),
                    new Vector3D(0, 0, 0),
                    duration,
                    easing);
                break;
            }
        }

        IDisposable? schedule = null;
        schedule = CompositionCompletionClock.Schedule(this, duration, () =>
        {
            if (ReferenceEquals(_completionSchedule, schedule))
            {
                StopTransition();
            }
        });
        _completionSchedule = schedule;
    }

    private void RequestNextFrame()
    {
        if (!_isTransitioning || _frameRequested)
        {
            return;
        }

        TopLevel? topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is null)
        {
            StopTransition();
            return;
        }

        _frameRequested = true;
        topLevel.RequestAnimationFrame(OnAnimationFrame);
    }

    private void OnAnimationFrame(TimeSpan _)
    {
        _frameRequested = false;
        if (!_isTransitioning || _presenter is null || _outgoingImage is null)
        {
            return;
        }

        double elapsedMs = (Stopwatch.GetTimestamp() - _startTimestamp) * 1000.0 / Stopwatch.Frequency;
        double durationMs = Math.Max(1.0, TransitionDuration.TotalMilliseconds);
        double rawT = Math.Clamp(elapsedMs / durationMs, 0.0, 1.0);
        Easing easing = TransitionEasing ?? DefaultEasing;
        double t = easing.Ease(rawT);
        double opacityT = Math.Clamp(t, 0.0, 1.0);

        _outgoingImage.SetCurrentValue(Visual.OpacityProperty, 1.0 - opacityT);
        _presenter.SetCurrentValue(Visual.OpacityProperty, _presenter.Content is null ? 1.0 : opacityT);
        ApplyTransforms(t);

        if (rawT >= 1.0)
        {
            StopTransition();
            return;
        }

        RequestNextFrame();
    }

    private void ApplyTransforms(double t)
    {
        if (_presenter is null || _outgoingImage is null)
        {
            return;
        }

        switch (TransitionMode)
        {
            case HeroContentTransitionMode.FadeScale:
            {
                double outScale = Math.Max(0.01, 1.0 - (0.03 * t));
                _outScale.ScaleX = outScale;
                _outScale.ScaleY = outScale;
                if (!ReferenceEquals(_outgoingImage.RenderTransform, _outScale))
                {
                    _outgoingImage.RenderTransform = _outScale;
                }

                // Keep the incoming presenter unscaled so Hero.TransformToVisual measures exact resting bounds.
                _presenter.RenderTransform = null;
                break;
            }
            case HeroContentTransitionMode.SlideVertical:
            {
                _outTranslate.X = 0;
                _outTranslate.Y = -14.0 * t;
                _inTranslate.X = 0;
                _inTranslate.Y = 18.0 * (1.0 - t);
                if (!ReferenceEquals(_outgoingImage.RenderTransform, _outTranslate))
                {
                    _outgoingImage.RenderTransform = _outTranslate;
                }

                if (!ReferenceEquals(_presenter.RenderTransform, _inTranslate))
                {
                    _presenter.RenderTransform = _inTranslate;
                }

                break;
            }
            case HeroContentTransitionMode.SlideHorizontal:
            {
                _outTranslate.X = -20.0 * t;
                _outTranslate.Y = 0;
                _inTranslate.X = 24.0 * (1.0 - t);
                _inTranslate.Y = 0;
                if (!ReferenceEquals(_outgoingImage.RenderTransform, _outTranslate))
                {
                    _outgoingImage.RenderTransform = _outTranslate;
                }

                if (!ReferenceEquals(_presenter.RenderTransform, _inTranslate))
                {
                    _presenter.RenderTransform = _inTranslate;
                }

                break;
            }
            default:
                _outgoingImage.RenderTransform = null;
                _presenter.RenderTransform = null;
                break;
        }
    }

    private void StopTransition()
    {
        _isTransitioning = false;
        PseudoClasses.Set(":transitioning", false);
        _completionSchedule?.Dispose();
        _completionSchedule = null;

        if (_presenter is not null)
        {
            OverlayCompositionAnimator.StopAll(
                _presenter,
                finalOpacity: 1.0f,
                finalTranslation: new Vector3D(0, 0, 0));
            _presenter.SetCurrentValue(Visual.OpacityProperty, 1.0);
            _presenter.RenderTransform = null;
        }

        if (_outgoingImage is not null)
        {
            OverlayCompositionAnimator.StopAll(
                _outgoingImage,
                finalOpacity: 0.0f,
                finalTranslation: new Vector3D(0, 0, 0),
                finalScale: new Vector3D(1, 1, 1));
            _outgoingImage.SetCurrentValue(Visual.IsVisibleProperty, false);
            _outgoingImage.SetCurrentValue(Visual.OpacityProperty, 0.0);
            _outgoingImage.RenderTransform = null;
            _outgoingImage.Source = null;
        }

        _outgoingBitmap?.Dispose();
        _outgoingBitmap = null;
    }

    private RenderTargetBitmap? CaptureOutgoingSnapshot(Control presenter)
    {
        List<IDisposable>? hideOverrides = null;

        HeroHost? host = this.FindAncestorOfType<HeroHost>();
        if (host is { IsAnimationEnabled: true })
        {
            List<IHeroParticipant> participants = [];
            HeroParticipantHelpers.CollectParticipantsInScope(presenter, host, participants);
            for (int i = 0; i < participants.Count; i++)
            {
                IHeroParticipant participant = participants[i];
                if (participant.IsHeroEnabled &&
                    participant.Control.IsEffectivelyVisible &&
                    participant.EffectiveKey is not null)
                {
                    hideOverrides ??= [];
                    if (participant.Control.SetValue(Visual.OpacityProperty, 0.0, BindingPriority.Animation) is { } hideOverride)
                    {
                        hideOverrides.Add(hideOverride);
                    }
                }
            }
        }

        try
        {
            return CapturePresenterSnapshot(presenter);
        }
        finally
        {
            if (hideOverrides is not null)
            {
                for (int i = 0; i < hideOverrides.Count; i++)
                {
                    hideOverrides[i].Dispose();
                }
            }
        }
    }

    private RenderTargetBitmap? CapturePresenterSnapshot(Control presenter)
    {
        double area = presenter.Bounds.Width * presenter.Bounds.Height;
        double rawScale = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1.0;
        double scale = area > 250_000 ? 1.0 : Math.Min(rawScale, 1.5);
        double maxDimension = MaxSnapshotSize;
        if (maxDimension > 0)
        {
            double longestEdge = Math.Max(presenter.Bounds.Width, presenter.Bounds.Height) * scale;
            if (longestEdge > maxDimension)
            {
                scale *= maxDimension / longestEdge;
            }
        }

        int maxPixels = maxDimension > 0 ? Math.Max(1, (int)Math.Floor(maxDimension)) : int.MaxValue;
        int pixelWidth = Math.Clamp((int)Math.Ceiling(presenter.Bounds.Width * scale), 1, maxPixels);
        int pixelHeight = Math.Clamp((int)Math.Ceiling(presenter.Bounds.Height * scale), 1, maxPixels);

        try
        {
            PixelSize pixelSize = new(pixelWidth, pixelHeight);
            RenderTargetBitmap bitmap = new(pixelSize, new Vector(96 * scale, 96 * scale));
            bitmap.Render(presenter);
            LastSnapshotPixelSize = pixelSize;
            return bitmap;
        }
        catch
        {
            return null;
        }
    }
}
