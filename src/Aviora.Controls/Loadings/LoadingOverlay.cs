using System.Diagnostics;
using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Aviora.Controls.Internal;
using Aviora.Controls.Presentation;
using Aviora.Presentation.Loadings;

namespace Aviora.Controls;

/// <summary>Hosts page content and presents a service-controlled loading overlay above it.</summary>
[TemplatePart(OverlayPartName, typeof(Border))]
[TemplatePart(ContentPresenterPartName, typeof(ContentPresenter))]
[PseudoClasses(":open")]
public class LoadingOverlay : ContentControl, ILoadingHost
{
    /// <summary>The default identifier used to match service requests to a host.</summary>
    public const string DefaultHostId = LoadingHost.DefaultId;
    internal const string OverlayPartName = "PART_Overlay";
    internal const string ContentPresenterPartName = "PART_ContentPresenter";

    /// <summary>Defines the <see cref="IsOpen"/> property.</summary>
    public static readonly StyledProperty<bool> IsOpenProperty =
        AvaloniaProperty.Register<LoadingOverlay, bool>(nameof(IsOpen), defaultBindingMode: BindingMode.TwoWay);

    /// <summary>Defines the <see cref="LoadingContent"/> property.</summary>
    public static readonly StyledProperty<object?> LoadingContentProperty =
        AvaloniaProperty.Register<LoadingOverlay, object?>(nameof(LoadingContent));

    /// <summary>Defines the <see cref="LoadingContentTemplate"/> property.</summary>
    public static readonly StyledProperty<IDataTemplate?> LoadingContentTemplateProperty =
        AvaloniaProperty.Register<LoadingOverlay, IDataTemplate?>(nameof(LoadingContentTemplate));

    /// <summary>Defines the <see cref="Service"/> property.</summary>
    public static readonly StyledProperty<ILoadingHostService?> ServiceProperty =
        AvaloniaProperty.Register<LoadingOverlay, ILoadingHostService?>(nameof(Service));

    /// <summary>Defines the <see cref="HostId"/> property.</summary>
    public static readonly StyledProperty<string> HostIdProperty =
        AvaloniaProperty.Register<LoadingOverlay, string>(
            nameof(HostId),
            DefaultHostId,
            validate: value => !string.IsNullOrWhiteSpace(value));

    /// <summary>Defines the <see cref="IsOverlayVisible"/> property.</summary>
    public static readonly StyledProperty<bool> IsOverlayVisibleProperty =
        AvaloniaProperty.Register<LoadingOverlay, bool>(nameof(IsOverlayVisible), true);

    /// <summary>Defines the <see cref="OverlayBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> OverlayBrushProperty =
        AvaloniaProperty.Register<LoadingOverlay, IBrush?>(
            nameof(OverlayBrush),
            new ImmutableSolidColorBrush(Color.FromArgb(112, 15, 23, 42)));

    /// <summary>Defines the <see cref="IndicatorStyle"/> property.</summary>
    public static readonly StyledProperty<LoadingIndicatorStyle> IndicatorStyleProperty =
        AvaloniaProperty.Register<LoadingOverlay, LoadingIndicatorStyle>(nameof(IndicatorStyle));

    /// <summary>Defines the <see cref="IndicatorBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> IndicatorBrushProperty =
        AvaloniaProperty.Register<LoadingOverlay, IBrush?>(nameof(IndicatorBrush), Brushes.White);

    /// <summary>Defines the <see cref="TrackBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> TrackBrushProperty =
        AvaloniaProperty.Register<LoadingOverlay, IBrush?>(nameof(TrackBrush), Brushes.White);

    /// <summary>Defines the <see cref="IndicatorSize"/> property.</summary>
    public static readonly StyledProperty<double> IndicatorSizeProperty =
        AvaloniaProperty.Register<LoadingOverlay, double>(nameof(IndicatorSize), 48, validate: value => value > 0);

    /// <summary>Defines the <see cref="StrokeThickness"/> property.</summary>
    public static readonly StyledProperty<double> StrokeThicknessProperty =
        AvaloniaProperty.Register<LoadingOverlay, double>(nameof(StrokeThickness), 4, validate: value => value > 0);

    /// <summary>Defines the <see cref="IndicatorAnimationDuration"/> property.</summary>
    public static readonly StyledProperty<TimeSpan> IndicatorAnimationDurationProperty =
        AvaloniaProperty.Register<LoadingOverlay, TimeSpan>(
            nameof(IndicatorAnimationDuration),
            TimeSpan.FromMilliseconds(900),
            validate: value => value > TimeSpan.Zero);

    /// <summary>Provides compatibility for the former <c>AnimationDuration</c> styled property.</summary>
    [Obsolete("Use IndicatorAnimationDurationProperty instead.")]
    public static readonly StyledProperty<TimeSpan> AnimationDurationProperty = IndicatorAnimationDurationProperty;

    /// <summary>Defines the <see cref="IsAnimationEnabled"/> property.</summary>
    public static readonly StyledProperty<bool> IsAnimationEnabledProperty =
        AvaloniaProperty.Register<LoadingOverlay, bool>(nameof(IsAnimationEnabled), true);

    /// <summary>Defines the <see cref="OverlayAnimationDuration"/> property.</summary>
    public static readonly StyledProperty<TimeSpan> OverlayAnimationDurationProperty =
        AvaloniaProperty.Register<LoadingOverlay, TimeSpan>(
            nameof(OverlayAnimationDuration),
            TimeSpan.FromMilliseconds(160),
            validate: value => value >= TimeSpan.Zero);

    /// <summary>Defines the <see cref="OverlayAnimationEasing"/> property.</summary>
    public static readonly StyledProperty<Easing> OverlayAnimationEasingProperty =
        AvaloniaProperty.Register<LoadingOverlay, Easing>(nameof(OverlayAnimationEasing), new CubicEaseOut());

    /// <summary>Defines the <see cref="OverlayTransition"/> property.</summary>
    public static readonly StyledProperty<IOverlayTransition?> OverlayTransitionProperty =
        AvaloniaProperty.Register<LoadingOverlay, IOverlayTransition?>(nameof(OverlayTransition));

    /// <summary>Defines the <see cref="ShowDelay"/> property.</summary>
    public static readonly StyledProperty<TimeSpan> ShowDelayProperty =
        AvaloniaProperty.Register<LoadingOverlay, TimeSpan>(
            nameof(ShowDelay),
            TimeSpan.Zero,
            validate: value => value >= TimeSpan.Zero);

    /// <summary>Defines the <see cref="MinimumShowDuration"/> property.</summary>
    public static readonly StyledProperty<TimeSpan> MinimumShowDurationProperty =
        AvaloniaProperty.Register<LoadingOverlay, TimeSpan>(
            nameof(MinimumShowDuration),
            TimeSpan.Zero,
            validate: value => value >= TimeSpan.Zero);

    /// <summary>Defines the <see cref="CloseDelay"/> property.</summary>
    public static readonly StyledProperty<TimeSpan> CloseDelayProperty =
        AvaloniaProperty.Register<LoadingOverlay, TimeSpan>(
            nameof(CloseDelay),
            TimeSpan.Zero,
            validate: value => value >= TimeSpan.Zero);

    private Border? _overlay;
    private ContentPresenter? _contentPresenter;
    private IOverlayTransition? _activeCustomTransition;
    private bool _isBackgroundTabNavigationSuppressed;
    private KeyboardNavigationMode _savedBackgroundTabNavigation;
    private ILoadingHostService? _attachedService;
    private string? _attachedHostId;
    private HostOptions? _hostOptions;
    private TimeSpan? _activeMinimumShowDuration;
    private TimeSpan? _activeCloseDelay;
    private IDisposable? _showTimer;
    private IDisposable? _closeTimer;
    private IDisposable? _fadeTimer;
    private bool _hasPresentations;
    private long _openedTimestamp;
    private int _transitionVersion;
    private int _visualVersion;
    private bool _isOverlayCompositionActive;
    private float _overlayFromOpacity;
    private float _overlayToOpacity;
    private long _overlayAnimStartTimestamp;
    private TimeSpan _overlayAnimDuration;
    private Easing? _overlayAnimEasing;

    static LoadingOverlay()
    {
        ServiceProperty.Changed.AddClassHandler<LoadingOverlay>((overlay, _) => overlay.UpdateServiceRegistration());
        HostIdProperty.Changed.AddClassHandler<LoadingOverlay>((overlay, _) => overlay.UpdateServiceRegistration());
        IsOpenProperty.Changed.AddClassHandler<LoadingOverlay>((overlay, args) => overlay.OnIsOpenChanged(args));
        IsOverlayVisibleProperty.Changed.AddClassHandler<LoadingOverlay>((overlay, _) => overlay.ApplyOverlayBackdropVisibility());
        OverlayTransitionProperty.Changed.AddClassHandler<LoadingOverlay>((overlay, _) => overlay.CancelActiveCustomTransition());
    }

    /// <summary>Gets or sets whether the overlay is visible.</summary>
    public bool IsOpen { get => GetValue(IsOpenProperty); set => SetValue(IsOpenProperty, value); }

    /// <summary>Gets or sets the optional content or ViewModel displayed below the indicator.</summary>
    public object? LoadingContent { get => GetValue(LoadingContentProperty); set => SetValue(LoadingContentProperty, value); }

    /// <summary>Gets or sets the template used to render <see cref="LoadingContent"/>.</summary>
    public IDataTemplate? LoadingContentTemplate
    {
        get => GetValue(LoadingContentTemplateProperty);
        set => SetValue(LoadingContentTemplateProperty, value);
    }

    /// <summary>Gets or sets the service whose requests this overlay hosts.</summary>
    public ILoadingHostService? Service { get => GetValue(ServiceProperty); set => SetValue(ServiceProperty, value); }

    /// <summary>Gets or sets the identifier used to route loading requests.</summary>
    public string HostId { get => GetValue(HostIdProperty); set => SetValue(HostIdProperty, value); }

    /// <summary>Gets or sets whether the dimming backdrop brush is painted behind the indicator.</summary>
    public bool IsOverlayVisible
    {
        get => GetValue(IsOverlayVisibleProperty);
        set => SetValue(IsOverlayVisibleProperty, value);
    }

    /// <summary>Gets or sets the brush that blocks and dims the hosted page.</summary>
    public IBrush? OverlayBrush { get => GetValue(OverlayBrushProperty); set => SetValue(OverlayBrushProperty, value); }

    /// <summary>Gets or sets the built-in loading indicator visual.</summary>
    public LoadingIndicatorStyle IndicatorStyle
    {
        get => GetValue(IndicatorStyleProperty);
        set => SetValue(IndicatorStyleProperty, value);
    }

    /// <summary>Gets or sets the loading indicator brush.</summary>
    public IBrush? IndicatorBrush { get => GetValue(IndicatorBrushProperty); set => SetValue(IndicatorBrushProperty, value); }

    /// <summary>Gets or sets the loading indicator track brush.</summary>
    public IBrush? TrackBrush { get => GetValue(TrackBrushProperty); set => SetValue(TrackBrushProperty, value); }

    /// <summary>Gets or sets the square size of the loading indicator.</summary>
    public double IndicatorSize { get => GetValue(IndicatorSizeProperty); set => SetValue(IndicatorSizeProperty, value); }

    /// <summary>Gets or sets the stroke thickness of the loading indicator.</summary>
    public double StrokeThickness { get => GetValue(StrokeThicknessProperty); set => SetValue(StrokeThicknessProperty, value); }

    /// <summary>Gets or sets the time required for one indicator animation cycle.</summary>
    public TimeSpan IndicatorAnimationDuration
    {
        get => GetValue(IndicatorAnimationDurationProperty);
        set => SetValue(IndicatorAnimationDurationProperty, value);
    }

    /// <summary>Gets or sets the time required for one indicator animation cycle.</summary>
    [Obsolete("Use IndicatorAnimationDuration instead.")]
    public TimeSpan AnimationDuration
    {
        get => IndicatorAnimationDuration;
        set => IndicatorAnimationDuration = value;
    }

    /// <summary>Gets or sets whether overlay fade transitions are enabled.</summary>
    public bool IsAnimationEnabled
    {
        get => GetValue(IsAnimationEnabledProperty);
        set => SetValue(IsAnimationEnabledProperty, value);
    }

    /// <summary>Gets or sets the duration of the overlay fade transition.</summary>
    public TimeSpan OverlayAnimationDuration
    {
        get => GetValue(OverlayAnimationDurationProperty);
        set => SetValue(OverlayAnimationDurationProperty, value);
    }

    /// <summary>Gets or sets the easing curve used by the overlay fade transition.</summary>
    public Easing OverlayAnimationEasing
    {
        get => GetValue(OverlayAnimationEasingProperty);
        set => SetValue(OverlayAnimationEasingProperty, value);
    }

    /// <summary>Gets or sets an optional custom enter/exit transition strategy.</summary>
    public IOverlayTransition? OverlayTransition
    {
        get => GetValue(OverlayTransitionProperty);
        set => SetValue(OverlayTransitionProperty, value);
    }

    /// <summary>Gets or sets how long a service request must remain active before the overlay opens.</summary>
    public TimeSpan ShowDelay { get => GetValue(ShowDelayProperty); set => SetValue(ShowDelayProperty, value); }

    /// <summary>Gets or sets the minimum time an opened overlay remains visible.</summary>
    public TimeSpan MinimumShowDuration
    {
        get => GetValue(MinimumShowDurationProperty);
        set => SetValue(MinimumShowDurationProperty, value);
    }

    /// <summary>Gets or sets how long the overlay remains visible after the final presentation closes.</summary>
    public TimeSpan CloseDelay { get => GetValue(CloseDelayProperty); set => SetValue(CloseDelayProperty, value); }

    /// <summary>Occurs when the overlay begins opening.</summary>
    public event EventHandler? Opening;

    /// <summary>Occurs after the overlay has entered the open state.</summary>
    public event EventHandler? Opened;

    /// <summary>Occurs when the overlay begins closing.</summary>
    public event EventHandler? Closing;

    /// <summary>Occurs after the overlay has finished closing.</summary>
    public event EventHandler? Closed;

    /// <inheritdoc />
    public void Synchronize(IReadOnlyList<LoadingPresentation> presentations)
    {
        ArgumentNullException.ThrowIfNull(presentations);

        _hasPresentations = presentations.Count > 0;
        if (_hasPresentations)
        {
            CancelCloseTimer();
            LoadingPresentation latest = presentations[^1];
            CaptureHostOptionsIfNeeded();
            ApplyRequestOverrides(latest.Request.Options);
            SetCurrentValue(LoadingContentProperty, latest.Content);

            TimeSpan effectiveShowDelay = latest.Request.Options?.ShowDelay ?? _hostOptions?.ShowDelay ?? ShowDelay;
            if (IsOpen)
            {
                CancelShowTimer();
                _transitionVersion++;
                return;
            }

            if (effectiveShowDelay == TimeSpan.Zero)
            {
                CancelShowTimer();
                int version = ++_transitionVersion;
                Open(version);
            }
            else if (_showTimer is null)
            {
                int version = ++_transitionVersion;
                _showTimer = DispatcherTimer.RunOnce(() =>
                {
                    if (version == _transitionVersion)
                    {
                        _showTimer = null;
                    }

                    Open(version);
                }, effectiveShowDelay, DispatcherPriority.Normal);
            }

            return;
        }

        CancelShowTimer();
        int closeVersion = ++_transitionVersion;
        if (!IsOpen)
        {
            CancelCloseTimer();
            SetCurrentValue(LoadingContentProperty, null);
            RestoreHostOptions();
            return;
        }

        CancelCloseTimer();
        TimeSpan elapsed = Stopwatch.GetElapsedTime(_openedTimestamp);
        TimeSpan effectiveMinimum = _activeMinimumShowDuration ?? _hostOptions?.MinimumShowDuration ?? MinimumShowDuration;
        TimeSpan effectiveCloseDelay = _activeCloseDelay ?? _hostOptions?.CloseDelay ?? CloseDelay;
        TimeSpan minimumDurationRemaining = effectiveMinimum - elapsed;
        TimeSpan remaining = effectiveCloseDelay > minimumDurationRemaining ? effectiveCloseDelay : minimumDurationRemaining;
        if (remaining <= TimeSpan.Zero)
        {
            Close(closeVersion);
        }
        else
        {
            _closeTimer = DispatcherTimer.RunOnce(() =>
            {
                if (closeVersion == _transitionVersion)
                {
                    _closeTimer = null;
                }

                Close(closeVersion);
            }, remaining, DispatcherPriority.Normal);
        }
    }

    /// <inheritdoc />
    protected override Type StyleKeyOverride => typeof(LoadingOverlay);

    /// <summary>Raises the <see cref="Opening"/> event.</summary>
    protected virtual void OnOpening() => Opening?.Invoke(this, EventArgs.Empty);

    /// <summary>Raises the <see cref="Opened"/> event.</summary>
    protected virtual void OnOpened() => Opened?.Invoke(this, EventArgs.Empty);

    /// <summary>Raises the <see cref="Closing"/> event.</summary>
    protected virtual void OnClosing() => Closing?.Invoke(this, EventArgs.Empty);

    /// <summary>Raises the <see cref="Closed"/> event.</summary>
    protected virtual void OnClosed() => Closed?.Invoke(this, EventArgs.Empty);

    /// <inheritdoc />
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        CancelFadeTimer();
        CancelActiveCustomTransition();
        StopOverlayComposition();
        RestoreBackgroundTabNavigation();

        base.OnApplyTemplate(e);

        _overlay = e.NameScope.Find<Border>(OverlayPartName);
        _contentPresenter = e.NameScope.Find<ContentPresenter>(ContentPresenterPartName)
            ?? this.GetTemplateDescendants().OfType<ContentPresenter>().FirstOrDefault();

        ApplyOverlayBackdropVisibility();

        if (_overlay is not null)
        {
            _overlay.IsVisible = IsOpen;
            _overlay.IsHitTestVisible = IsOpen;
            if (OverlayTransition is null)
            {
                _overlay.Opacity = IsOpen ? 1.0 : 0.0;
            }
        }

        if (IsOpen)
        {
            SuppressBackgroundTabNavigation();
        }
    }

    /// <inheritdoc />
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!e.Handled && IsOpen && e.Key == Key.Tab)
        {
            e.Handled = true;
        }
    }

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        UpdateServiceRegistration();
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        CancelShowTimer();
        CancelCloseTimer();
        CancelFadeTimer();
        CancelActiveCustomTransition();
        StopOverlayComposition();
        RestoreBackgroundTabNavigation();

        ILoadingHostService? attachedService = _attachedService;
        string? attachedHostId = _attachedHostId;
        _attachedService = null;
        _attachedHostId = null;
        if (attachedService is not null && attachedHostId is not null)
        {
            attachedService.Detach(this, attachedHostId);
        }

        _hasPresentations = false;
        _transitionVersion++;
        _visualVersion++;
        SetCurrentValue(IsOpenProperty, false);
        SetCurrentValue(LoadingContentProperty, null);
        RestoreHostOptions();
        base.OnDetachedFromVisualTree(e);
    }

    private void CancelShowTimer()
    {
        _showTimer?.Dispose();
        _showTimer = null;
    }

    private void CancelCloseTimer()
    {
        _closeTimer?.Dispose();
        _closeTimer = null;
    }

    private void CancelFadeTimer()
    {
        _fadeTimer?.Dispose();
        _fadeTimer = null;
    }

    private void UpdateServiceRegistration()
    {
        if (VisualRoot is null)
        {
            return;
        }

        ILoadingHostService? service = Service;
        string hostId = HostId;
        if (ReferenceEquals(service, _attachedService) && string.Equals(hostId, _attachedHostId, StringComparison.Ordinal))
        {
            return;
        }

        if (_attachedService is not null && _attachedHostId is not null)
        {
            ILoadingHostService previousService = _attachedService;
            string previousHostId = _attachedHostId;
            _attachedService = null;
            _attachedHostId = null;
            previousService.Detach(this, previousHostId);
        }

        if (service is not null)
        {
            _attachedService = service;
            _attachedHostId = hostId;
            try
            {
                service.Attach(this, hostId);
            }
            catch
            {
                _attachedService = null;
                _attachedHostId = null;
                throw;
            }
        }
    }

    private void Open(int version)
    {
        if (version != _transitionVersion || !_hasPresentations)
        {
            return;
        }

        SetCurrentValue(IsOpenProperty, true);
    }

    private void Close(int version)
    {
        if (version != _transitionVersion || _hasPresentations)
        {
            return;
        }

        SetCurrentValue(IsOpenProperty, false);
        SetCurrentValue(LoadingContentProperty, null);
        RestoreHostOptions();
    }

    private void OnIsOpenChanged(AvaloniaPropertyChangedEventArgs args)
    {
        bool isOpen = args.GetNewValue<bool>();
        PseudoClasses.Set(":open", isOpen);
        int visualVersion = ++_visualVersion;
        CancelFadeTimer();
        CancelActiveCustomTransition();

        if (isOpen)
        {
            CancelShowTimer();
            _openedTimestamp = Stopwatch.GetTimestamp();
            SuppressBackgroundTabNavigation();
            OnOpening();
            if (!IsOpen || visualVersion != _visualVersion)
            {
                return;
            }

            BeginOpenVisual(visualVersion);
        }
        else
        {
            CancelCloseTimer();
            OnClosing();
            if (IsOpen || visualVersion != _visualVersion)
            {
                return;
            }

            BeginCloseVisual(visualVersion);
        }
    }

    private void BeginOpenVisual(int visualVersion)
    {
        if (OverlayTransition is { } customTransition)
        {
            if (_overlay is not null)
            {
                _overlay.IsVisible = true;
                _overlay.IsHitTestVisible = true;
            }

            Visual? surface = _overlay?.Child;
            customTransition.PrepareOpen(this, _overlay, surface);
            if (!IsAnimationEnabled)
            {
                OnOpened();
                return;
            }

            _activeCustomTransition = customTransition;
            TimeSpan customDuration = customTransition.GetOpenDuration(this);
            if (customDuration <= TimeSpan.Zero)
            {
                customTransition.RunOpen(this, _overlay, surface, () => OnCustomOpenCompleted(visualVersion, customTransition));
                return;
            }

            PresentationFrameScheduler.ScheduleAfterFirstFrame(this, () =>
            {
                if (!IsOpen || visualVersion != _visualVersion)
                {
                    return;
                }

                customTransition.RunOpen(this, _overlay, _overlay?.Child, () => OnCustomOpenCompleted(visualVersion, customTransition));
            });
            return;
        }

        if (_overlay is null)
        {
            OnOpened();
            return;
        }

        _overlay.IsVisible = true;
        _overlay.IsHitTestVisible = true;

        TimeSpan duration = IsAnimationEnabled ? OverlayAnimationDuration : TimeSpan.Zero;
        if (duration <= TimeSpan.Zero)
        {
            StopOverlayComposition(1.0f);
            OverlayCompositionAnimator.SetOpacityWithoutTransition(_overlay, 1.0);
            OnOpened();
            return;
        }

        float fromOpacity = GetCurrentOverlayOpacity();
        if (Math.Abs(1.0f - fromOpacity) <= 0.001f)
        {
            StopOverlayComposition(1.0f);
            OverlayCompositionAnimator.SetOpacityWithoutTransition(_overlay, 1.0);
            OnOpened();
            return;
        }

        if (OverlayCompositionAnimator.TryAnimateOpacity(_overlay, fromOpacity, 1.0f, duration, OverlayAnimationEasing))
        {
            _isOverlayCompositionActive = true;
            _overlayFromOpacity = fromOpacity;
            _overlayToOpacity = 1.0f;
            _overlayAnimStartTimestamp = Stopwatch.GetTimestamp();
            _overlayAnimDuration = duration;
            _overlayAnimEasing = OverlayAnimationEasing;
            _fadeTimer = DispatcherTimer.RunOnce(() =>
            {
                if (visualVersion != _visualVersion)
                {
                    return;
                }

                _fadeTimer = null;
                StopOverlayComposition(1.0f);
                if (_overlay is not null)
                {
                    OverlayCompositionAnimator.SetOpacityWithoutTransition(_overlay, 1.0);
                }

                if (IsOpen)
                {
                    OnOpened();
                }
            }, duration, DispatcherPriority.Render);
            return;
        }

        StopOverlayComposition(1.0f);
        OverlayCompositionAnimator.SetOpacityWithoutTransition(_overlay, 1.0);
        OnOpened();
    }

    private void BeginCloseVisual(int visualVersion)
    {
        if (OverlayTransition is { } customTransition)
        {
            if (_overlay is not null)
            {
                _overlay.IsHitTestVisible = false;
            }

            if (!IsAnimationEnabled || _overlay is null)
            {
                if (_overlay is not null)
                {
                    _overlay.IsVisible = false;
                }

                RestoreBackgroundTabNavigation();
                OnClosed();
                return;
            }

            _activeCustomTransition = customTransition;
            customTransition.RunClose(
                this,
                _overlay,
                _overlay.Child,
                () => OnCustomCloseCompleted(visualVersion, customTransition));
            return;
        }

        if (_overlay is null)
        {
            RestoreBackgroundTabNavigation();
            OnClosed();
            return;
        }

        _overlay.IsHitTestVisible = false;

        TimeSpan duration = IsAnimationEnabled ? OverlayAnimationDuration : TimeSpan.Zero;
        float fromOpacity = GetCurrentOverlayOpacity();
        if (duration <= TimeSpan.Zero || fromOpacity <= 0.001f)
        {
            StopOverlayComposition(0.0f);
            OverlayCompositionAnimator.SetOpacityWithoutTransition(_overlay, 0.0);
            _overlay.IsVisible = false;
            RestoreBackgroundTabNavigation();
            OnClosed();
            return;
        }

        if (OverlayCompositionAnimator.TryAnimateOpacity(_overlay, fromOpacity, 0.0f, duration, OverlayAnimationEasing))
        {
            _isOverlayCompositionActive = true;
            _overlayFromOpacity = fromOpacity;
            _overlayToOpacity = 0.0f;
            _overlayAnimStartTimestamp = Stopwatch.GetTimestamp();
            _overlayAnimDuration = duration;
            _overlayAnimEasing = OverlayAnimationEasing;
            _fadeTimer = DispatcherTimer.RunOnce(() =>
            {
                if (visualVersion != _visualVersion)
                {
                    return;
                }

                _fadeTimer = null;
                StopOverlayComposition(0.0f);
                if (_overlay is not null)
                {
                    OverlayCompositionAnimator.SetOpacityWithoutTransition(_overlay, 0.0);
                    _overlay.IsVisible = false;
                }

                RestoreBackgroundTabNavigation();
                OnClosed();
            }, duration, DispatcherPriority.Render);
            return;
        }

        StopOverlayComposition(0.0f);
        OverlayCompositionAnimator.SetOpacityWithoutTransition(_overlay, 0.0);
        _overlay.IsVisible = false;
        RestoreBackgroundTabNavigation();
        OnClosed();
    }

    private void OnCustomOpenCompleted(int visualVersion, IOverlayTransition transition)
    {
        if (visualVersion != _visualVersion)
        {
            return;
        }

        if (ReferenceEquals(_activeCustomTransition, transition))
        {
            _activeCustomTransition = null;
        }

        if (IsOpen)
        {
            OnOpened();
        }
    }

    private void OnCustomCloseCompleted(int visualVersion, IOverlayTransition transition)
    {
        if (visualVersion != _visualVersion)
        {
            return;
        }

        if (ReferenceEquals(_activeCustomTransition, transition))
        {
            _activeCustomTransition = null;
        }

        if (_overlay is not null)
        {
            _overlay.IsVisible = false;
            _overlay.IsHitTestVisible = false;
        }

        RestoreBackgroundTabNavigation();
        OnClosed();
    }

    private void CancelActiveCustomTransition()
    {
        if (_activeCustomTransition is not null)
        {
            IOverlayTransition active = _activeCustomTransition;
            _activeCustomTransition = null;
            active.Cancel(this, _overlay, _overlay?.Child);
        }
    }

    private float GetCurrentOverlayOpacity()
    {
        if (!_isOverlayCompositionActive)
        {
            return (float)Math.Clamp(_overlay?.Opacity ?? (IsOpen ? 1.0 : 0.0), 0.0, 1.0);
        }

        double progress = OverlayCompositionAnimator.EvaluateProgress(
            _overlayAnimStartTimestamp,
            _overlayAnimDuration,
            _overlayAnimEasing,
            Stopwatch.GetTimestamp());
        return (float)Math.Clamp(_overlayFromOpacity + ((_overlayToOpacity - _overlayFromOpacity) * progress), 0.0, 1.0);
    }

    private void StopOverlayComposition(float? finalOpacity = null)
    {
        _isOverlayCompositionActive = false;
        OverlayCompositionAnimator.StopOpacity(_overlay, finalOpacity);
    }

    private void ApplyOverlayBackdropVisibility()
    {
        if (_overlay is null)
        {
            return;
        }

        if (IsOverlayVisible)
        {
            _overlay.ClearValue(Border.BackgroundProperty);
        }
        else
        {
            _overlay.Background = Brushes.Transparent;
        }
    }

    private void CaptureHostOptionsIfNeeded()
    {
        _hostOptions ??= new HostOptions(
            IndicatorStyle,
            IsOverlayVisible,
            ShowDelay,
            MinimumShowDuration,
            CloseDelay);
    }

    private void ApplyRequestOverrides(LoadingRequestOptions? options)
    {
        if (_hostOptions is not { } baseline)
        {
            return;
        }

        LoadingIndicatorStyle targetStyle = baseline.IndicatorStyle;
        if (options?.IndicatorStyle is { } styleName &&
            Enum.TryParse<LoadingIndicatorStyle>(styleName, ignoreCase: true, out LoadingIndicatorStyle parsedStyle))
        {
            targetStyle = parsedStyle;
        }

        SetCurrentValue(IndicatorStyleProperty, targetStyle);
        SetCurrentValue(IsOverlayVisibleProperty, options?.IsOverlayVisible ?? baseline.IsOverlayVisible);
        _activeMinimumShowDuration = options?.MinimumDisplayDuration;
        _activeCloseDelay = options?.CloseDelay;
    }

    private void RestoreHostOptions()
    {
        _activeMinimumShowDuration = null;
        _activeCloseDelay = null;
        if (_hostOptions is not { } baseline)
        {
            return;
        }

        _hostOptions = null;
        SetCurrentValue(IndicatorStyleProperty, baseline.IndicatorStyle);
        SetCurrentValue(IsOverlayVisibleProperty, baseline.IsOverlayVisible);
    }

    private void SuppressBackgroundTabNavigation()
    {
        if (_contentPresenter is not null && !_isBackgroundTabNavigationSuppressed)
        {
            _savedBackgroundTabNavigation = KeyboardNavigation.GetTabNavigation(_contentPresenter);
            KeyboardNavigation.SetTabNavigation(_contentPresenter, KeyboardNavigationMode.None);
            _isBackgroundTabNavigationSuppressed = true;
        }
    }

    private void RestoreBackgroundTabNavigation()
    {
        if (_isBackgroundTabNavigationSuppressed)
        {
            _isBackgroundTabNavigationSuppressed = false;
            if (_contentPresenter is not null)
            {
                KeyboardNavigation.SetTabNavigation(_contentPresenter, _savedBackgroundTabNavigation);
            }
        }
    }

    private sealed record HostOptions(
        LoadingIndicatorStyle IndicatorStyle,
        bool IsOverlayVisible,
        TimeSpan ShowDelay,
        TimeSpan MinimumShowDuration,
        TimeSpan CloseDelay);
}
