using System.Diagnostics;
using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Rendering.Composition;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Aviora.Controls.Presentation;

namespace Aviora.Controls;

/// <summary>
/// Presents modal or fullscreen content over a page with smooth enter/exit transitions
/// coordinated with <see cref="HeroHost"/> via <see cref="HeroDepartureSession"/>.
/// </summary>
[TemplatePart(BackdropPartName, typeof(Border))]
[TemplatePart(PresenterPartName, typeof(ContentControl))]
[PseudoClasses(":open")]
public class HeroOverlay : ContentControl
{
    internal const string BackdropPartName = "PART_Backdrop";
    internal const string PresenterPartName = "PART_OverlayPresenter";

    private static readonly Easing DefaultEasing = new CubicEaseInOut();

    /// <summary>Defines the <see cref="IsOpen"/> property.</summary>
    public static readonly StyledProperty<bool> IsOpenProperty =
        AvaloniaProperty.Register<HeroOverlay, bool>(
            nameof(IsOpen),
            defaultBindingMode: BindingMode.TwoWay);

    /// <summary>Defines the <see cref="OverlayBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> OverlayBrushProperty =
        AvaloniaProperty.Register<HeroOverlay, IBrush?>(
            nameof(OverlayBrush),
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

    private Border? _backdrop;
    private ContentControl? _presenter;
    private IDisposable? _completionSchedule;
    private HeroDepartureSession? _departureSession;
    private readonly List<FadingChromeEntry> _fadingChromeVisuals = [];
    private readonly List<(InputElement Element, KeyboardNavigationMode SavedMode)> _suppressedSiblings = [];
    private TopLevel? _escapeHandlerTopLevel;
    private IInputElement? _previousFocus;
    private bool _isPresenterTabNavigationOverridden;
    private KeyboardNavigationMode _savedPresenterTabNavigation;
    private bool _isAnimating;
    private bool _animatingOpen;
    private bool _frameRequested;
    private bool _keepPresenterOpaque;
    private long _startTimestamp;
    private TimeSpan _activeTransitionDuration;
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
    public IBrush? OverlayBrush
    {
        get => GetValue(OverlayBrushProperty);
        set => SetValue(OverlayBrushProperty, value);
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

        _backdrop = e.NameScope.Find<Border>(BackdropPartName);
        _presenter = e.NameScope.Find<ContentControl>(PresenterPartName);

        if (_backdrop is not null)
        {
            _backdrop.PointerPressed += OnBackdropPointerPressed;
        }

        SyncImmediateState(IsOpen, raiseLifecycle: false);
    }

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (IsOpen)
        {
            AttachEscapeKeyHandler();
        }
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
        _keepPresenterOpaque = false;
        CancelCompletionSchedule();
        DetachEscapeKeyHandler();
        RestoreFocusTrapping();
        _previousFocus = null;
        double target = IsOpen ? 1.0 : 0.0;
        _currentProgress = target;
        StopCompositionAnimations(target);
        ApplyProgress(target);
        RestoreFadingChromeVisuals();
        EndDepartureSession();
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

    private void OnTopLevelKeyDown(object? sender, KeyEventArgs e)
    {
        if (!e.Handled && IsOpen && IsEscapeKeyEnabled && e.Key == Key.Escape)
        {
            SetCurrentValue(IsOpenProperty, false);
            e.Handled = true;
        }
    }

    private void AttachEscapeKeyHandler()
    {
        TopLevel? topLevel = TopLevel.GetTopLevel(this);
        if (ReferenceEquals(_escapeHandlerTopLevel, topLevel))
        {
            return;
        }

        DetachEscapeKeyHandler();
        if (topLevel is not null)
        {
            topLevel.AddHandler(KeyDownEvent, OnTopLevelKeyDown, RoutingStrategies.Bubble, handledEventsToo: false);
            _escapeHandlerTopLevel = topLevel;
        }
    }

    private void DetachEscapeKeyHandler()
    {
        if (_escapeHandlerTopLevel is not null)
        {
            _escapeHandlerTopLevel.RemoveHandler(KeyDownEvent, OnTopLevelKeyDown);
            _escapeHandlerTopLevel = null;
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
            AttachEscapeKeyHandler();
            OnOpening();
            if (!IsOpen)
            {
                return;
            }
        }
        else
        {
            DetachEscapeKeyHandler();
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

        CancelCompletionSchedule();

        bool hasDirectExitHero = false;
        TimeSpan maxDirectFlightDuration = TimeSpan.Zero;
        if (open)
        {
            RestoreFadingChromeVisuals();
            EndDepartureSession();
            SetCurrentValue(IsVisibleProperty, true);
            SetCurrentValue(IsHitTestVisibleProperty, true);
            NotifyOverlayOpenForHeroes();
            FocusOverlayContent();
        }
        else
        {
            SetCurrentValue(IsHitTestVisibleProperty, false);
            _departureSession = HeroDepartureSession.Begin(_presenter);
            hasDirectExitHero = _departureSession.HasDirectFlights;
            maxDirectFlightDuration = _departureSession.MaxDirectFlightDuration;
            if (hasDirectExitHero && _presenter is not null)
            {
                CollectFadingChromeVisuals(_presenter, _departureSession.DirectFlightControls);
            }
        }

        _animatingOpen = open;
        _fromProgress = _currentProgress;
        _startTimestamp = Stopwatch.GetTimestamp();
        _keepPresenterOpaque = !open && hasDirectExitHero;
        _activeTransitionDuration = !open && maxDirectFlightDuration > TransitionDuration
            ? maxDirectFlightDuration
            : TransitionDuration;
        _isAnimating = true;

        if (OverlayCompositionAnimator.TryGetVisual(_backdrop, out CompositionVisual? backdropVisual) &&
            OverlayCompositionAnimator.TryGetVisual(_presenter, out CompositionVisual? presenterVisual))
        {
            StartCompositionFade(
                backdropVisual!,
                presenterVisual!,
                open,
                keepPresenterOpaque: _keepPresenterOpaque,
                completionDuration: _activeTransitionDuration);
            return;
        }

        ApplyProgress(_currentProgress, keepPresenterOpaque: _keepPresenterOpaque);
        RequestNextFrame();
    }

    private void StartCompositionFade(
        CompositionVisual backdropVisual,
        CompositionVisual presenterVisual,
        bool open,
        bool keepPresenterOpaque,
        TimeSpan completionDuration)
    {
        float from = (float)_fromProgress;
        float to = open ? 1.0f : 0.0f;
        Easing easing = TransitionEasing ?? DefaultEasing;
        TimeSpan fadeDuration = TransitionDuration;

        // Keep managed Visual.Opacity aligned with the animation start value so layout-triggered
        // SynchronizeCompositionProperties calls do not overwrite and cancel the GPU fade.
        _backdrop?.SetCurrentValue(Visual.OpacityProperty, (double)from);
        OverlayCompositionAnimator.AnimateOpacity(backdropVisual, from, to, fadeDuration, easing);

        if (keepPresenterOpaque)
        {
            OverlayCompositionAnimator.StopOpacity(_presenter, 1.0f);
            _presenter?.SetCurrentValue(Visual.OpacityProperty, 1.0);
            StartChromeCompositionFade(from, fadeDuration, easing);
        }
        else
        {
            _presenter?.SetCurrentValue(Visual.OpacityProperty, (double)from);
            OverlayCompositionAnimator.AnimateOpacity(presenterVisual, from, to, fadeDuration, easing);
        }

        IDisposable? schedule = null;
        schedule = CompositionCompletionClock.Schedule(this, completionDuration, () =>
        {
            if (!ReferenceEquals(_completionSchedule, schedule))
            {
                return;
            }

            _completionSchedule = null;
            CompleteTransition(open, to);
        });
        _completionSchedule = schedule;
    }

    private void CompleteTransition(bool open, double targetProgress)
    {
        _isAnimating = false;
        _keepPresenterOpaque = false;
        _currentProgress = targetProgress;
        StopCompositionAnimations(targetProgress);
        ApplyProgress(targetProgress);

        if (!open)
        {
            SetCurrentValue(IsVisibleProperty, false);
            RestoreFocusTrapping();
            RestoreFadingChromeVisuals();
            EndDepartureSession();
            RestoreFocus();
            OnClosed();
        }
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
        _keepPresenterOpaque = false;
        CancelCompletionSchedule();
        PseudoClasses.Set(":open", open);
        _currentProgress = open ? 1.0 : 0.0;
        StopCompositionAnimations(_currentProgress);
        ApplyProgress(_currentProgress);
        SetCurrentValue(IsVisibleProperty, open);
        SetCurrentValue(IsHitTestVisibleProperty, open);
        RestoreFadingChromeVisuals();
        if (open)
        {
            EndDepartureSession();
            ApplyFocusTrapping();
            AttachEscapeKeyHandler();
            NotifyOverlayOpenForHeroes();
            if (raiseLifecycle)
            {
                FocusOverlayContent();
            }
        }
        else
        {
            DetachEscapeKeyHandler();
            RestoreFocusTrapping();
            EndDepartureSession();
            if (raiseLifecycle)
            {
                RestoreFocus();
                OnClosed();
            }
        }
    }

    private void CancelCompletionSchedule()
    {
        _completionSchedule?.Dispose();
        _completionSchedule = null;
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
        double fadeDurationMs = Math.Max(1.0, TransitionDuration.TotalMilliseconds);
        double fadeRawT = Math.Clamp(elapsedMs / fadeDurationMs, 0.0, 1.0);
        Easing easing = TransitionEasing ?? DefaultEasing;
        double easedT = easing.Ease(fadeRawT);

        double target = _animatingOpen ? 1.0 : 0.0;
        _currentProgress = Math.Clamp(_fromProgress + ((target - _fromProgress) * easedT), 0.0, 1.0);
        ApplyProgress(_currentProgress, keepPresenterOpaque: _keepPresenterOpaque);

        double completionDurationMs = Math.Max(1.0, _activeTransitionDuration.TotalMilliseconds);
        if (elapsedMs >= completionDurationMs)
        {
            CompleteTransition(_animatingOpen, target);
            return;
        }

        RequestNextFrame();
    }

    private void ApplyProgress(double progress, bool keepPresenterOpaque = false)
    {
        if (_backdrop is not null)
        {
            _backdrop.SetCurrentValue(Visual.OpacityProperty, progress);
        }

        if (_presenter is not null)
        {
            _presenter.SetCurrentValue(Visual.OpacityProperty, keepPresenterOpaque ? 1.0 : progress);
        }

        if (keepPresenterOpaque && _fadingChromeVisuals.Count > 0)
        {
            for (int i = 0; i < _fadingChromeVisuals.Count; i++)
            {
                FadingChromeEntry entry = _fadingChromeVisuals[i];
                entry.OpacityOverride?.Dispose();
                double targetOpacity = Math.Clamp(entry.OriginalOpacity * progress, 0.0, 1.0);
                entry.OpacityOverride = entry.Visual.SetValue(Visual.OpacityProperty, targetOpacity, BindingPriority.Animation);
            }
        }
    }

    private void CollectFadingChromeVisuals(Visual root, IReadOnlyList<Control> directFlightControls)
    {
        RestoreFadingChromeVisuals();
        if (directFlightControls.Count == 0)
        {
            return;
        }

        HashSet<Visual> protectedChain = [];
        HashSet<Visual> directRoots = [];

        for (int i = 0; i < directFlightControls.Count; i++)
        {
            Visual current = directFlightControls[i];
            directRoots.Add(current);

            Visual? walk = current;
            while (walk is not null)
            {
                protectedChain.Add(walk);
                if (ReferenceEquals(walk, root))
                {
                    break;
                }

                walk = walk.GetVisualParent();
            }
        }

        foreach (Visual ancestor in protectedChain)
        {
            if (directRoots.Contains(ancestor))
            {
                continue;
            }

            foreach (Visual child in ancestor.GetVisualChildren())
            {
                if (!protectedChain.Contains(child) && child.IsVisible)
                {
                    _fadingChromeVisuals.Add(new FadingChromeEntry(child, child.Opacity));
                }
            }
        }
    }

    private void StartChromeCompositionFade(float fromProgress, TimeSpan duration, Easing easing)
    {
        for (int i = 0; i < _fadingChromeVisuals.Count; i++)
        {
            FadingChromeEntry entry = _fadingChromeVisuals[i];
            if (OverlayCompositionAnimator.TryGetVisual(entry.Visual, out CompositionVisual? chromeVisual))
            {
                float startOpacity = (float)Math.Clamp(entry.OriginalOpacity * fromProgress, 0.0, 1.0);
                OverlayCompositionAnimator.AnimateOpacity(chromeVisual!, startOpacity, 0.0f, duration, easing);
            }
        }
    }

    private void RestoreFadingChromeVisuals()
    {
        if (_fadingChromeVisuals.Count == 0)
        {
            return;
        }

        for (int i = 0; i < _fadingChromeVisuals.Count; i++)
        {
            FadingChromeEntry entry = _fadingChromeVisuals[i];
            entry.OpacityOverride?.Dispose();
            entry.OpacityOverride = null;
            OverlayCompositionAnimator.StopOpacity(entry.Visual, (float)Math.Clamp(entry.Visual.Opacity, 0.0, 1.0));
        }

        _fadingChromeVisuals.Clear();
    }

    private void EndDepartureSession()
    {
        HeroDepartureSession? session = _departureSession;
        _departureSession = null;
        session?.Complete();
    }

    private void NotifyOverlayOpenForHeroes()
    {
        if (_presenter is null)
        {
            return;
        }

        List<IHeroParticipant> participants = [];
        HeroParticipantHelpers.CollectParticipantsInScope(_presenter, filterHost: null, participants);
        for (int i = 0; i < participants.Count; i++)
        {
            participants[i].NotifyAncestorVisibilityChanged();
        }
    }

    private void ApplyFocusTrapping()
    {
        if (_suppressedSiblings.Count == 0 && this.GetVisualParent() is Visual parent)
        {
            foreach (Visual sibling in parent.GetVisualChildren())
            {
                if (!ReferenceEquals(sibling, this) && sibling is InputElement inputSibling)
                {
                    KeyboardNavigationMode savedMode = KeyboardNavigation.GetTabNavigation(inputSibling);
                    _suppressedSiblings.Add((inputSibling, savedMode));
                    KeyboardNavigation.SetTabNavigation(inputSibling, KeyboardNavigationMode.None);
                }
            }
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
        if (_suppressedSiblings.Count > 0)
        {
            for (int i = 0; i < _suppressedSiblings.Count; i++)
            {
                (InputElement element, KeyboardNavigationMode savedMode) = _suppressedSiblings[i];
                KeyboardNavigation.SetTabNavigation(element, savedMode);
            }

            _suppressedSiblings.Clear();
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

    private sealed class FadingChromeEntry(Visual visual, double originalOpacity)
    {
        public Visual Visual { get; } = visual;

        public double OriginalOpacity { get; } = originalOpacity;

        public IDisposable? OpacityOverride { get; set; }
    }
}
