using System.Diagnostics;
using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Rendering.Composition;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Aviora.Controls.Presentation;

namespace Aviora.Controls;

/// <summary>
/// Presents modal or fullscreen content over a page with smooth enter/exit transitions
/// coordinated with <see cref="HeroHost"/>.
/// </summary>
[TemplatePart(ContentPresenterPartName, typeof(ContentPresenter))]
[TemplatePart(BackdropPartName, typeof(Border))]
[TemplatePart(PresenterPartName, typeof(ContentControl))]
[PseudoClasses(":open")]
public class HeroOverlay : ContentControl
{
    internal const string ContentPresenterPartName = "PART_ContentPresenter";
    internal const string BackdropPartName = "PART_Backdrop";
    internal const string PresenterPartName = "PART_OverlayPresenter";

    private static readonly Easing DefaultEasing = new CubicEaseInOut();

    /// <summary>Defines the <see cref="IsOpen"/> property.</summary>
    public static readonly StyledProperty<bool> IsOpenProperty =
        AvaloniaProperty.Register<HeroOverlay, bool>(
            nameof(IsOpen),
            defaultBindingMode: BindingMode.TwoWay);

    /// <summary>Defines the <see cref="BackdropBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> BackdropBrushProperty =
        AvaloniaProperty.Register<HeroOverlay, IBrush?>(
            nameof(BackdropBrush),
            new ImmutableSolidColorBrush(Color.FromArgb(165, 8, 12, 20)));

    /// <summary>Defines the <see cref="IsAnimationEnabled"/> property.</summary>
    public static readonly StyledProperty<bool> IsAnimationEnabledProperty =
        AvaloniaProperty.Register<HeroOverlay, bool>(nameof(IsAnimationEnabled), true);

    /// <summary>Defines the <see cref="TransitionDuration"/> property.</summary>
    public static readonly StyledProperty<TimeSpan> TransitionDurationProperty =
        AvaloniaProperty.Register<HeroOverlay, TimeSpan>(
            nameof(TransitionDuration),
            TimeSpan.FromMilliseconds(320),
            validate: value => value >= TimeSpan.Zero);

    /// <summary>Defines the <see cref="TransitionEasing"/> property.</summary>
    public static readonly StyledProperty<Easing?> TransitionEasingProperty =
        AvaloniaProperty.Register<HeroOverlay, Easing?>(nameof(TransitionEasing), DefaultEasing);

    /// <summary>Defines the <see cref="IsLightDismissEnabled"/> property.</summary>
    public static readonly StyledProperty<bool> IsLightDismissEnabledProperty =
        AvaloniaProperty.Register<HeroOverlay, bool>(nameof(IsLightDismissEnabled), true);

    /// <summary>Defines the <see cref="IsEscapeKeyEnabled"/> property.</summary>
    public static readonly StyledProperty<bool> IsEscapeKeyEnabledProperty =
        AvaloniaProperty.Register<HeroOverlay, bool>(nameof(IsEscapeKeyEnabled), true);

    private ContentPresenter? _contentPresenter;
    private Border? _backdrop;
    private ContentControl? _presenter;
    private DispatcherTimer? _completionTimer;
    private IInputElement? _previousFocus;
    private bool _isBackgroundTabNavigationSuppressed;
    private KeyboardNavigationMode _savedBackgroundTabNavigation;
    private bool _isPresenterTabNavigationOverridden;
    private KeyboardNavigationMode _savedPresenterTabNavigation;
    private bool _isAnimating;
    private bool _animatingOpen;
    private bool _frameRequested;
    private long _startTimestamp;
    private double _fromProgress;
    private double _currentProgress;

    static HeroOverlay()
    {
        IsOpenProperty.Changed.AddClassHandler<HeroOverlay>((overlay, _) => overlay.OnIsOpenChanged());
    }

    /// <summary>Occurs when the overlay begins opening.</summary>
    public event EventHandler? Opening;

    /// <summary>Occurs after the overlay has finished closing.</summary>
    public event EventHandler? Closed;

    /// <summary>Gets or sets whether the overlay is currently open.</summary>
    public bool IsOpen
    {
        get => GetValue(IsOpenProperty);
        set => SetValue(IsOpenProperty, value);
    }

    /// <summary>Gets or sets the brush painted behind the overlay content.</summary>
    public IBrush? BackdropBrush
    {
        get => GetValue(BackdropBrushProperty);
        set => SetValue(BackdropBrushProperty, value);
    }

    /// <summary>Gets or sets whether enter and exit transitions are animated.</summary>
    public bool IsAnimationEnabled
    {
        get => GetValue(IsAnimationEnabledProperty);
        set => SetValue(IsAnimationEnabledProperty, value);
    }

    /// <summary>Gets or sets the duration of the overlay enter and exit transitions.</summary>
    public TimeSpan TransitionDuration
    {
        get => GetValue(TransitionDurationProperty);
        set => SetValue(TransitionDurationProperty, value);
    }

    /// <summary>Gets or sets the easing function used for the overlay transition.</summary>
    public Easing? TransitionEasing
    {
        get => GetValue(TransitionEasingProperty);
        set => SetValue(TransitionEasingProperty, value);
    }

    /// <summary>Gets or sets whether clicking the backdrop closes the overlay.</summary>
    public bool IsLightDismissEnabled
    {
        get => GetValue(IsLightDismissEnabledProperty);
        set => SetValue(IsLightDismissEnabledProperty, value);
    }

    /// <summary>Gets or sets whether pressing Escape closes the overlay.</summary>
    public bool IsEscapeKeyEnabled
    {
        get => GetValue(IsEscapeKeyEnabledProperty);
        set => SetValue(IsEscapeKeyEnabledProperty, value);
    }

    /// <inheritdoc />
    protected override Type StyleKeyOverride => typeof(HeroOverlay);

    /// <summary>Raises the <see cref="Opening"/> event.</summary>
    protected virtual void OnOpening() => Opening?.Invoke(this, EventArgs.Empty);

    /// <summary>Raises the <see cref="Closed"/> event.</summary>
    protected virtual void OnClosed() => Closed?.Invoke(this, EventArgs.Empty);

    /// <inheritdoc />
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        RestoreFocusTrapping();
        if (_backdrop is not null)
        {
            _backdrop.PointerPressed -= OnBackdropPointerPressed;
        }

        base.OnApplyTemplate(e);

        _contentPresenter = e.NameScope.Find<ContentPresenter>(ContentPresenterPartName);
        _backdrop = e.NameScope.Find<Border>(BackdropPartName);
        _presenter = e.NameScope.Find<ContentControl>(PresenterPartName);

        if (_backdrop is not null)
        {
            _backdrop.PointerPressed += OnBackdropPointerPressed;
        }

        SyncImmediateState(IsOpen, raiseLifecycle: false);
    }

    /// <inheritdoc />
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);

        if (!e.Handled && IsOpen && IsEscapeKeyEnabled && e.Key == Key.Escape)
        {
            SetCurrentValue(IsOpenProperty, false);
            e.Handled = true;
        }
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _frameRequested = false;
        _isAnimating = false;
        StopCompletionTimer();
        RestoreFocusTrapping();
        _previousFocus = null;
        double target = IsOpen ? 1.0 : 0.0;
        _currentProgress = target;
        StopCompositionAnimations(target);
        ApplyProgress(target);
        EndOverlayCloseForHeroes();
        base.OnDetachedFromVisualTree(e);
    }

    private void OnBackdropPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (IsOpen && IsLightDismissEnabled)
        {
            SetCurrentValue(IsOpenProperty, false);
            e.Handled = true;
        }
    }

    private void OnIsOpenChanged()
    {
        bool open = IsOpen;
        PseudoClasses.Set(":open", open);
        if (open)
        {
            _previousFocus = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
            ApplyFocusTrapping();
            OnOpening();
            if (!IsOpen)
            {
                return;
            }
        }

        bool canAnimate = IsAnimationEnabled &&
            TransitionDuration > TimeSpan.Zero &&
            _backdrop is not null &&
            _presenter is not null &&
            TopLevel.GetTopLevel(this) is not null;

        if (!canAnimate)
        {
            SyncImmediateState(open, raiseLifecycle: true);
            return;
        }

        if (_isAnimating)
        {
            _currentProgress = EvaluateCurrentProgress();
        }

        StopCompletionTimer();

        bool hasDirectExitHero = false;
        if (open)
        {
            EndOverlayCloseForHeroes();
            SetCurrentValue(IsVisibleProperty, true);
            SetCurrentValue(IsHitTestVisibleProperty, true);
            NotifyOverlayOpenForHeroes();
            FocusOverlayContent();
        }
        else
        {
            SetCurrentValue(IsHitTestVisibleProperty, false);
            hasDirectExitHero = BeginOverlayCloseForHeroes();
        }

        _animatingOpen = open;
        _fromProgress = _currentProgress;
        _startTimestamp = Stopwatch.GetTimestamp();
        _isAnimating = true;

        if (OverlayCompositionAnimator.TryGetVisual(_backdrop, out CompositionVisual? backdropVisual) &&
            OverlayCompositionAnimator.TryGetVisual(_presenter, out CompositionVisual? presenterVisual))
        {
            StartCompositionFade(backdropVisual!, presenterVisual!, open, keepPresenterOpaque: hasDirectExitHero);
            return;
        }

        ApplyProgress(_currentProgress);
        RequestNextFrame();
    }

    private void StartCompositionFade(
        CompositionVisual backdropVisual,
        CompositionVisual presenterVisual,
        bool open,
        bool keepPresenterOpaque)
    {
        float from = (float)_fromProgress;
        float to = open ? 1.0f : 0.0f;
        Easing easing = TransitionEasing ?? DefaultEasing;
        TimeSpan duration = TransitionDuration;

        OverlayCompositionAnimator.AnimateOpacity(backdropVisual, from, to, duration, easing);

        if (keepPresenterOpaque)
        {
            presenterVisual.StopAnimation(OverlayCompositionAnimator.OpacityPropertyName);
            presenterVisual.Opacity = 1.0f;
            _presenter?.SetCurrentValue(Visual.OpacityProperty, 1.0);
        }
        else
        {
            OverlayCompositionAnimator.AnimateOpacity(presenterVisual, from, to, duration, easing);
        }

        DispatcherTimer timer = new() { Interval = duration };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            if (!ReferenceEquals(_completionTimer, timer))
            {
                return;
            }

            _completionTimer = null;
            _isAnimating = false;
            _currentProgress = to;
            StopCompositionAnimations(to);
            ApplyProgress(to);

            if (!open)
            {
                SetCurrentValue(IsVisibleProperty, false);
                EndOverlayCloseForHeroes();
                RestoreFocusTrapping();
                RestoreFocus();
                OnClosed();
            }
        };
        _completionTimer = timer;
        timer.Start();
    }

    private double EvaluateCurrentProgress()
    {
        double elapsedMs = (Stopwatch.GetTimestamp() - _startTimestamp) * 1000.0 / Stopwatch.Frequency;
        double durationMs = Math.Max(1.0, TransitionDuration.TotalMilliseconds);
        double rawT = Math.Clamp(elapsedMs / durationMs, 0.0, 1.0);
        Easing easing = TransitionEasing ?? DefaultEasing;
        double easedT = easing.Ease(rawT);
        double target = _animatingOpen ? 1.0 : 0.0;
        return Math.Clamp(_fromProgress + ((target - _fromProgress) * easedT), 0.0, 1.0);
    }

    private void SyncImmediateState(bool open, bool raiseLifecycle = false)
    {
        _isAnimating = false;
        _frameRequested = false;
        StopCompletionTimer();
        PseudoClasses.Set(":open", open);
        _currentProgress = open ? 1.0 : 0.0;
        StopCompositionAnimations(_currentProgress);
        EndOverlayCloseForHeroes();
        ApplyProgress(_currentProgress);
        SetCurrentValue(IsVisibleProperty, open);
        SetCurrentValue(IsHitTestVisibleProperty, open);
        if (open)
        {
            ApplyFocusTrapping();
            NotifyOverlayOpenForHeroes();
            if (raiseLifecycle)
            {
                FocusOverlayContent();
            }
        }
        else
        {
            RestoreFocusTrapping();
            if (raiseLifecycle)
            {
                RestoreFocus();
                OnClosed();
            }
        }
    }

    private void StopCompletionTimer()
    {
        _completionTimer?.Stop();
        _completionTimer = null;
    }

    private void StopCompositionAnimations(double targetOpacity)
    {
        float opacity = (float)Math.Clamp(targetOpacity, 0.0, 1.0);
        OverlayCompositionAnimator.StopOpacity(_backdrop, opacity);
        OverlayCompositionAnimator.StopOpacity(_presenter, opacity);
    }

    private void RequestNextFrame()
    {
        if (!_isAnimating || _frameRequested)
        {
            return;
        }

        TopLevel? topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is null)
        {
            SyncImmediateState(IsOpen);
            return;
        }

        _frameRequested = true;
        topLevel.RequestAnimationFrame(OnAnimationFrame);
    }

    private void OnAnimationFrame(TimeSpan _)
    {
        _frameRequested = false;
        if (!_isAnimating)
        {
            return;
        }

        double elapsedMs = (Stopwatch.GetTimestamp() - _startTimestamp) * 1000.0 / Stopwatch.Frequency;
        double durationMs = Math.Max(1.0, TransitionDuration.TotalMilliseconds);
        double rawT = Math.Clamp(elapsedMs / durationMs, 0.0, 1.0);
        Easing easing = TransitionEasing ?? DefaultEasing;
        double easedT = easing.Ease(rawT);

        double target = _animatingOpen ? 1.0 : 0.0;
        _currentProgress = Math.Clamp(_fromProgress + ((target - _fromProgress) * easedT), 0.0, 1.0);
        ApplyProgress(_currentProgress);

        if (rawT >= 1.0)
        {
            _isAnimating = false;
            _currentProgress = target;
            ApplyProgress(target);

            if (!_animatingOpen)
            {
                SetCurrentValue(IsVisibleProperty, false);
                EndOverlayCloseForHeroes();
                RestoreFocusTrapping();
                RestoreFocus();
                OnClosed();
            }

            return;
        }

        RequestNextFrame();
    }

    private void ApplyProgress(double progress)
    {
        if (_backdrop is not null)
        {
            _backdrop.SetCurrentValue(Visual.OpacityProperty, progress);
        }

        if (_presenter is not null)
        {
            _presenter.SetCurrentValue(Visual.OpacityProperty, progress);
        }
    }

    private bool BeginOverlayCloseForHeroes()
    {
        if (_presenter is null)
        {
            return false;
        }

        bool anyDirectExit = false;
        foreach (Hero hero in _presenter.GetVisualDescendants().OfType<Hero>())
        {
            if (hero.BeginOverlayCloseDeparture())
            {
                anyDirectExit = true;
            }
        }

        return anyDirectExit;
    }

    private void EndOverlayCloseForHeroes()
    {
        if (_presenter is null)
        {
            return;
        }

        foreach (Hero hero in _presenter.GetVisualDescendants().OfType<Hero>())
        {
            hero.EndOverlayCloseDeparture();
        }
    }

    private void NotifyOverlayOpenForHeroes()
    {
        if (_presenter is null)
        {
            return;
        }

        foreach (Hero hero in _presenter.GetVisualDescendants().OfType<Hero>())
        {
            hero.NotifyAncestorVisibilityChanged();
        }
    }

    private void ApplyFocusTrapping()
    {
        if (_contentPresenter is not null && !_isBackgroundTabNavigationSuppressed)
        {
            _savedBackgroundTabNavigation = KeyboardNavigation.GetTabNavigation(_contentPresenter);
            KeyboardNavigation.SetTabNavigation(_contentPresenter, KeyboardNavigationMode.None);
            _isBackgroundTabNavigationSuppressed = true;
        }

        if (_presenter is not null && !_isPresenterTabNavigationOverridden)
        {
            _savedPresenterTabNavigation = KeyboardNavigation.GetTabNavigation(_presenter);
            KeyboardNavigation.SetTabNavigation(_presenter, KeyboardNavigationMode.Cycle);
            _isPresenterTabNavigationOverridden = true;
        }
    }

    private void RestoreFocusTrapping()
    {
        if (_isBackgroundTabNavigationSuppressed)
        {
            _isBackgroundTabNavigationSuppressed = false;
            if (_contentPresenter is not null)
            {
                KeyboardNavigation.SetTabNavigation(_contentPresenter, _savedBackgroundTabNavigation);
            }
        }

        if (_isPresenterTabNavigationOverridden)
        {
            _isPresenterTabNavigationOverridden = false;
            if (_presenter is not null)
            {
                KeyboardNavigation.SetTabNavigation(_presenter, _savedPresenterTabNavigation);
            }
        }
    }

    private void FocusOverlayContent()
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (!IsOpen)
            {
                return;
            }

            Control? focusTarget = _presenter?
                .GetVisualDescendants()
                .OfType<Control>()
                .FirstOrDefault(control =>
                    control.Focusable && control.IsEffectivelyEnabled && control.IsEffectivelyVisible);
            focusTarget?.Focus();
        }, DispatcherPriority.Input);
    }

    private void RestoreFocus()
    {
        if (!IsOpen &&
            _previousFocus is Control { Focusable: true, IsEffectivelyEnabled: true, IsEffectivelyVisible: true } previous)
        {
            previous.Focus();
        }

        _previousFocus = null;
    }
}
