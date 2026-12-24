using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Rendering.Composition;
using Avalonia.VisualTree;

namespace Aviora.Controls;

/// <summary>
/// Marks a content element for shared-element (hero) transitions within a <see cref="HeroHost"/>.
/// </summary>
/// <remarks>
/// Place two <see cref="Hero"/> controls (or any <see cref="Control"/> instances annotated with the
/// attached <see cref="KeyProperty"/>) carrying matching keys inside the same <see cref="HeroHost"/>.
/// Legacy <see cref="Control.Tag"/> values remain supported as an automatic fallback when <see cref="Key"/>
/// is not specified.
/// </remarks>
[TemplatePart(ContentPresenterPartName, typeof(ContentPresenter))]
[PseudoClasses(":in-flight")]
public class Hero : ContentControl, IHeroParticipant
{
    internal const string ContentPresenterPartName = "PART_ContentPresenter";

    /// <summary>
    /// Defines the attached <see cref="Key"/> property, enabling shared-element transitions on
    /// <see cref="Hero"/> or any <see cref="Control"/> without wrapping or occupying <see cref="Control.Tag"/>.
    /// </summary>
    public static readonly AttachedProperty<object?> KeyProperty =
        AvaloniaProperty.RegisterAttached<Hero, Control, object?>("Key");

    /// <summary>Defines the <see cref="IsHeroEnabled"/> property.</summary>
    public static readonly StyledProperty<bool> IsHeroEnabledProperty =
        AvaloniaProperty.Register<Hero, bool>(nameof(IsHeroEnabled), true);

    /// <summary>Defines the <see cref="Duration"/> property.</summary>
    public static readonly StyledProperty<TimeSpan?> DurationProperty =
        AvaloniaProperty.Register<Hero, TimeSpan?>(
            nameof(Duration),
            validate: value => value is null || value >= TimeSpan.Zero);

    /// <summary>Defines the <see cref="Easing"/> property.</summary>
    public static readonly StyledProperty<Easing?> EasingProperty =
        AvaloniaProperty.Register<Hero, Easing?>(nameof(Easing));

    /// <summary>Defines the <see cref="FlightMode"/> property.</summary>
    public static readonly StyledProperty<HeroFlightMode?> FlightModeProperty =
        AvaloniaProperty.Register<Hero, HeroFlightMode?>(nameof(FlightMode));

    /// <summary>Defines the <see cref="ShuttleMode"/> property.</summary>
    public static readonly StyledProperty<HeroShuttleMode?> ShuttleModeProperty =
        AvaloniaProperty.Register<Hero, HeroShuttleMode?>(nameof(ShuttleMode));

    /// <summary>Defines the <see cref="ShuttleTemplate"/> property.</summary>
    public static readonly StyledProperty<IDataTemplate?> ShuttleTemplateProperty =
        AvaloniaProperty.Register<Hero, IDataTemplate?>(nameof(ShuttleTemplate));

    /// <summary>Defines the <see cref="IsPlaceholderHiddenDuringFlight"/> property.</summary>
    public static readonly StyledProperty<bool> IsPlaceholderHiddenDuringFlightProperty =
        AvaloniaProperty.Register<Hero, bool>(nameof(IsPlaceholderHiddenDuringFlight), true);

    /// <summary>Defines the read-only <see cref="IsInFlight"/> property.</summary>
    public static readonly DirectProperty<Hero, bool> IsInFlightProperty =
        AvaloniaProperty.RegisterDirect<Hero, bool>(nameof(IsInFlight), hero => hero.IsInFlight);

    private HeroHost? _host;
    private Rect? _lastBoundsInHost;
    private double _lastRenderScaling = 1.0;
    private bool _isRegisteredAsVisible;
    private object? _registeredKey;
    private int _flightHideCount;
    private IDisposable? _opacityHideOverride;
    private IDisposable? _hitTestHideOverride;
    private bool _isDirectFlightActive;
    private bool _isInFlight;
    private HeroDepartureSession? _activeDepartureSession;
    private bool _hidSelfDuringDeparture;
    private CompositionVisual? _deferredDirectResetVisual;
    private SavedCompositionTransform? _deferredDirectResetTransform;

    static Hero()
    {
        ClipToBoundsProperty.OverrideDefaultValue<Hero>(false);
        KeyProperty.Changed.AddClassHandler<Control>((control, e) => OnKeyPropertyChanged(control, e.OldValue, e.NewValue));
        TagProperty.Changed.AddClassHandler<Hero>((hero, _) => hero.OnEffectiveKeyPossiblyChanged());
        IsHeroEnabledProperty.Changed.AddClassHandler<Hero>((hero, _) => hero.SyncVisibilityState());
        IsVisibleProperty.Changed.AddClassHandler<Hero>((hero, _) => hero.SyncVisibilityState());
        BoundsProperty.Changed.AddClassHandler<Hero>((hero, _) => hero.OnBoundsOrViewportChanged());
    }

    /// <summary>Gets the shared-element transition key attached to <paramref name="element"/>.</summary>
    public static object? GetKey(Control element) => element.GetValue(KeyProperty);

    /// <summary>Sets the shared-element transition key attached to <paramref name="element"/>.</summary>
    public static void SetKey(Control element, object? value) => element.SetValue(KeyProperty, value);

    /// <summary>
    /// Gets or sets the dedicated shared-element key for this hero. When set, takes precedence over
    /// <see cref="Control.Tag"/> so <see cref="Control.Tag"/> remains free for application data.
    /// </summary>
    public object? Key
    {
        get => GetKey(this);
        set => SetKey(this, value);
    }

    /// <summary>Gets or sets whether this control participates in hero transitions.</summary>
    public bool IsHeroEnabled
    {
        get => GetValue(IsHeroEnabledProperty);
        set => SetValue(IsHeroEnabledProperty, value);
    }

    /// <summary>Gets or sets an optional flight duration override for this hero.</summary>
    public TimeSpan? Duration
    {
        get => GetValue(DurationProperty);
        set => SetValue(DurationProperty, value);
    }

    /// <summary>Gets or sets an optional easing override for this hero.</summary>
    public Easing? Easing
    {
        get => GetValue(EasingProperty);
        set => SetValue(EasingProperty, value);
    }

    /// <summary>Gets or sets an optional flight mode override for this hero.</summary>
    public HeroFlightMode? FlightMode
    {
        get => GetValue(FlightModeProperty);
        set => SetValue(FlightModeProperty, value);
    }

    /// <summary>Gets or sets an optional shuttle rendering mode override for this hero.</summary>
    public HeroShuttleMode? ShuttleMode
    {
        get => GetValue(ShuttleModeProperty);
        set => SetValue(ShuttleModeProperty, value);
    }

    /// <summary>Gets or sets an optional template used to render the flying shuttle.</summary>
    public IDataTemplate? ShuttleTemplate
    {
        get => GetValue(ShuttleTemplateProperty);
        set => SetValue(ShuttleTemplateProperty, value);
    }

    /// <summary>Gets or sets whether this hero is hidden while a matching shuttle is in flight.</summary>
    public bool IsPlaceholderHiddenDuringFlight
    {
        get => GetValue(IsPlaceholderHiddenDuringFlightProperty);
        set => SetValue(IsPlaceholderHiddenDuringFlightProperty, value);
    }

    /// <summary>Gets whether this hero is currently hidden as a placeholder or animating in a direct flight.</summary>
    public bool IsInFlight => _isInFlight;

    internal object? EffectiveKey => Key ?? Tag;

    internal Rect? LastBoundsInHost => _lastBoundsInHost;

    internal double LastRenderScaling => _lastRenderScaling;

    Control IHeroParticipant.Control => this;

    object? IHeroParticipant.EffectiveKey => EffectiveKey;

    object? IHeroParticipant.ShuttleDataContext => DataContext ?? Content;

    Rect? IHeroParticipant.LastBoundsInHost => _lastBoundsInHost;

    double IHeroParticipant.LastRenderScaling => _lastRenderScaling;

    HeroHost? IHeroParticipant.Host => _host;

    HeroDepartureSession? IHeroParticipant.ActiveDepartureSession => _activeDepartureSession;

    internal bool TryGetCurrentBoundsInHost(HeroHost host, out Rect bounds) =>
        HeroParticipantHelpers.TryGetBoundsInHost(this, host, ref _lastBoundsInHost, ref _lastRenderScaling, out bounds);

    bool IHeroParticipant.TryGetCurrentBoundsInHost(HeroHost host, out Rect bounds) =>
        TryGetCurrentBoundsInHost(host, out bounds);

    internal void BeginFlightPlaceholderHide()
    {
        if (!IsPlaceholderHiddenDuringFlight)
        {
            return;
        }

        if (_flightHideCount == 0)
        {
            _opacityHideOverride = SetValue(OpacityProperty, 0.0, BindingPriority.Animation);
            _hitTestHideOverride = SetValue(IsHitTestVisibleProperty, false, BindingPriority.Animation);
        }

        _flightHideCount++;
        UpdateInFlightState();
    }

    void IHeroParticipant.BeginFlightPlaceholderHide() => BeginFlightPlaceholderHide();

    internal void EndFlightPlaceholderHide()
    {
        if (_flightHideCount <= 0)
        {
            return;
        }

        _flightHideCount--;
        if (_flightHideCount == 0)
        {
            ReleasePlaceholderHideOverrides();
        }

        UpdateInFlightState();
    }

    void IHeroParticipant.EndFlightPlaceholderHide() => EndFlightPlaceholderHide();

    internal bool IsDirectFlightActive
    {
        get => _isDirectFlightActive;
        set
        {
            if (_isDirectFlightActive != value)
            {
                _isDirectFlightActive = value;
                UpdateInFlightState();
            }
        }
    }

    bool IHeroParticipant.IsDirectFlightActive
    {
        get => IsDirectFlightActive;
        set => IsDirectFlightActive = value;
    }

    SavedCompositionTransform IHeroParticipant.CaptureOrReuseRestTransform(CompositionVisual visual)
    {
        if (_deferredDirectResetTransform is { } saved)
        {
            _deferredDirectResetTransform = null;
            _deferredDirectResetVisual = null;
            return saved;
        }

        IDisposable? originOverride = SetValue(
            RenderTransformOriginProperty,
            RelativePoint.TopLeft,
            BindingPriority.Animation);
        return new SavedCompositionTransform(visual.CenterPoint, visual.Translation, visual.Scale, originOverride);
    }

    bool IHeroParticipant.BeginCoordinatedDeparture(HeroDepartureSession session, out TimeSpan directFlightDuration)
    {
        directFlightDuration = TimeSpan.Zero;
        if (_activeDepartureSession is not null)
        {
            return _host is not null && _host.TryGetDirectSourceFlightDuration(this, out directFlightDuration);
        }

        _activeDepartureSession = session;
        bool directExitStarted = false;

        if (_host is not null && _isRegisteredAsVisible && _registeredKey is not null)
        {
            object departingKey = _registeredKey;
            TryGetCurrentBoundsInHost(_host, out _);
            directExitStarted = _host.NotifyHeroDeparting(
                this,
                departingKey,
                _lastBoundsInHost,
                _lastRenderScaling,
                coordinatedSession: session,
                out directFlightDuration);
            _host.UnregisterHero(this, departingKey);
            _isRegisteredAsVisible = false;
            _registeredKey = null;
        }

        if (!directExitStarted)
        {
            BeginDepartureSelfHide();
        }

        return directExitStarted;
    }

    void IHeroParticipant.DeferDirectTransformReset(CompositionVisual? visual, in SavedCompositionTransform savedTransform)
    {
        _deferredDirectResetVisual = visual ?? ElementComposition.GetElementVisual(this);
        _deferredDirectResetTransform = savedTransform;
        BeginDepartureSelfHide();
    }

    void IHeroParticipant.EndCoordinatedDeparture(HeroDepartureSession session)
    {
        if (!ReferenceEquals(_activeDepartureSession, session))
        {
            return;
        }

        _activeDepartureSession = null;
        ResetDeferredDirectTransform();

        if (_hidSelfDuringDeparture)
        {
            _hidSelfDuringDeparture = false;
            EndFlightPlaceholderHide();
        }

        _host?.CompleteCoordinatedDirectFlight(this, resetTransformImmediately: true, isCancelled: false);
        SyncVisibilityState();
    }

    internal void NotifyAncestorVisibilityChanged() => SyncVisibilityState();

    void IHeroParticipant.NotifyAncestorVisibilityChanged() => NotifyAncestorVisibilityChanged();

    /// <inheritdoc />
    protected override Type StyleKeyOverride => typeof(Hero);

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _host = this.FindAncestorOfType<HeroHost>();
        EffectiveViewportChanged += OnEffectiveViewportChanged;

        if (_host is not null)
        {
            _lastRenderScaling = TopLevel.GetTopLevel(_host)?.RenderScaling ?? 1.0;
        }

        SyncVisibilityState();
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        EffectiveViewportChanged -= OnEffectiveViewportChanged;

        if (_host is not null)
        {
            _host.CompleteCoordinatedDirectFlight(this, resetTransformImmediately: true, isCancelled: true);

            if (_isRegisteredAsVisible && _registeredKey is not null)
            {
                object departingKey = _registeredKey;
                _host.NotifyHeroDeparting(this, departingKey, _lastBoundsInHost, _lastRenderScaling);
                _host.UnregisterHero(this, departingKey);
            }
        }

        ResetDeferredDirectTransform();

        _isRegisteredAsVisible = false;
        _registeredKey = null;
        _activeDepartureSession = null;
        _hidSelfDuringDeparture = false;
        _host = null;

        if (_flightHideCount > 0)
        {
            _flightHideCount = 0;
            ReleasePlaceholderHideOverrides();
        }

        _isDirectFlightActive = false;
        UpdateInFlightState();

        base.OnDetachedFromVisualTree(e);
    }

    private static void OnKeyPropertyChanged(Control control, object? oldValue, object? newValue)
    {
        if (control is Hero hero)
        {
            hero.OnEffectiveKeyPossiblyChanged();
            return;
        }

        AttachedHeroParticipant.OnKeyChanged(control, oldValue, newValue);
    }

    private void UpdateInFlightState()
    {
        bool inFlight = _flightHideCount > 0 || _isDirectFlightActive;
        SetAndRaise(IsInFlightProperty, ref _isInFlight, inFlight);
        PseudoClasses.Set(":in-flight", inFlight);
    }

    private void BeginDepartureSelfHide()
    {
        if (_hidSelfDuringDeparture)
        {
            return;
        }

        _hidSelfDuringDeparture = true;
        BeginFlightPlaceholderHide();
    }

    private void ResetDeferredDirectTransform()
    {
        CompositionVisual? visual = _deferredDirectResetVisual;
        SavedCompositionTransform? saved = _deferredDirectResetTransform;
        _deferredDirectResetVisual = null;
        _deferredDirectResetTransform = null;
        if (visual is null || saved is null)
        {
            return;
        }

        HeroParticipantHelpers.RestoreCompositionTransform(visual, saved.Value);
    }

    private void ReleasePlaceholderHideOverrides()
    {
        _opacityHideOverride?.Dispose();
        _opacityHideOverride = null;
        _hitTestHideOverride?.Dispose();
        _hitTestHideOverride = null;
    }

    private void OnEffectiveViewportChanged(object? sender, EffectiveViewportChangedEventArgs e) =>
        OnBoundsOrViewportChanged();

    private void OnBoundsOrViewportChanged()
    {
        if (_host is null)
        {
            return;
        }

        if (IsEffectivelyVisible)
        {
            if (!HeroParticipantHelpers.HasPendingLayoutInAncestorChain(this, _host))
            {
                TryGetCurrentBoundsInHost(_host, out _);
            }

            _host.NotifyHeroLaidOut(this);
        }

        SyncVisibilityState();
    }

    private void OnEffectiveKeyPossiblyChanged()
    {
        if (_host is null)
        {
            return;
        }

        object? currentKey = EffectiveKey;
        if (_isRegisteredAsVisible && !Equals(_registeredKey, currentKey))
        {
            object? previousKey = _registeredKey;
            TryGetCurrentBoundsInHost(_host, out _);
            _isRegisteredAsVisible = false;
            _registeredKey = null;
            if (previousKey is not null)
            {
                _host.NotifyHeroDeparting(this, previousKey, _lastBoundsInHost, _lastRenderScaling);
                _host.UnregisterHero(this, previousKey);
            }
        }

        SyncVisibilityState();
    }

    private void SyncVisibilityState()
    {
        if (_host is null)
        {
            return;
        }

        object? key = EffectiveKey;
        bool shouldBeActive = _activeDepartureSession is null && IsHeroEnabled && IsEffectivelyVisible && key is not null;

        if (shouldBeActive && !_isRegisteredAsVisible)
        {
            _isRegisteredAsVisible = true;
            _registeredKey = key;
            TryGetCurrentBoundsInHost(_host, out _);
            _host.NotifyHeroArrived(this, key!);
        }
        else if (!shouldBeActive && _isRegisteredAsVisible)
        {
            object? departingKey = _registeredKey ?? key;
            TryGetCurrentBoundsInHost(_host, out _);
            _isRegisteredAsVisible = false;
            _registeredKey = null;
            if (departingKey is not null)
            {
                _host.NotifyHeroDeparting(this, departingKey, _lastBoundsInHost, _lastRenderScaling);
            }

            _host.UnregisterHero(this, departingKey);
        }
    }
}
