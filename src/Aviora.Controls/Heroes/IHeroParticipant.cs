using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Rendering.Composition;
using Avalonia.VisualTree;
using Aviora.Controls.Presentation;

namespace Aviora.Controls;

internal readonly record struct SavedCompositionTransform(
    Vector3D CenterPoint,
    Vector3D Translation,
    Vector3D Scale,
    IDisposable? RenderTransformOriginOverride);

internal interface IHeroParticipant
{
    Control Control { get; }

    object? EffectiveKey { get; }

    bool IsHeroEnabled { get; }

    TimeSpan? Duration { get; }

    Easing? Easing { get; }

    HeroFlightMode? FlightMode { get; }

    HeroShuttleMode? ShuttleMode { get; }

    IDataTemplate? ShuttleTemplate { get; }

    bool IsPlaceholderHiddenDuringFlight { get; }

    CornerRadius CornerRadius { get; }

    object? ShuttleDataContext { get; }

    Rect? LastBoundsInHost { get; }

    double LastRenderScaling { get; }

    HeroHost? Host { get; }

    bool IsDirectFlightActive { get; set; }

    HeroDepartureSession? ActiveDepartureSession { get; }

    bool TryGetCurrentBoundsInHost(HeroHost host, out Rect bounds);

    void BeginFlightPlaceholderHide();

    void EndFlightPlaceholderHide();

    SavedCompositionTransform CaptureOrReuseRestTransform(CompositionVisual visual);

    bool BeginCoordinatedDeparture(HeroDepartureSession session, out TimeSpan directFlightDuration);

    void DeferDirectTransformReset(CompositionVisual? visual, in SavedCompositionTransform savedTransform);

    void EndCoordinatedDeparture(HeroDepartureSession session);

    void NotifyAncestorVisibilityChanged();
}

internal static class HeroParticipantHelpers
{
    public static bool TryGetBoundsInHost(
        Control control,
        HeroHost host,
        ref Rect? lastBoundsInHost,
        ref double lastRenderScaling,
        out Rect bounds)
    {
        if (control.Bounds.Width > 0 && control.Bounds.Height > 0)
        {
            Matrix? transform = control.TransformToVisual(host);
            if (transform.HasValue)
            {
                Point topLeft = transform.Value.Transform(new Point(0, 0));
                Point bottomRight = transform.Value.Transform(new Point(control.Bounds.Width, control.Bounds.Height));
                double left = Math.Min(topLeft.X, bottomRight.X);
                double top = Math.Min(topLeft.Y, bottomRight.Y);
                double width = Math.Abs(bottomRight.X - topLeft.X);
                double height = Math.Abs(bottomRight.Y - topLeft.Y);
                if (width > 0 && height > 0)
                {
                    bounds = new Rect(left, top, width, height);
                    lastBoundsInHost = bounds;
                    lastRenderScaling = TopLevel.GetTopLevel(host)?.RenderScaling ?? lastRenderScaling;
                    return true;
                }
            }
        }

        bounds = default;
        return false;
    }

    public static bool HasPendingLayoutInAncestorChain(Control control, Visual host)
    {
        Visual? current = control;
        while (current is not null)
        {
            if (current is Layoutable layoutable && (!layoutable.IsMeasureValid || !layoutable.IsArrangeValid))
            {
                return true;
            }

            if (ReferenceEquals(current, host))
            {
                break;
            }

            current = current.GetVisualParent();
        }

        return false;
    }

    public static void RestoreCompositionTransform(CompositionVisual visual, in SavedCompositionTransform saved)
    {
        visual.StopAnimation(OverlayCompositionAnimator.TranslationPropertyName);
        visual.StopAnimation(OverlayCompositionAnimator.ScalePropertyName);
        saved.RenderTransformOriginOverride?.Dispose();
        visual.CenterPoint = saved.CenterPoint;
        OverlayCompositionAnimator.SetTranslationForced(visual, saved.Translation);
        OverlayCompositionAnimator.SetScaleForced(visual, saved.Scale);
    }

    public static void CollectParticipantsInScope(Visual scope, HeroHost? filterHost, List<IHeroParticipant> results)
    {
        if (scope is Control rootControl && TryResolveParticipant(rootControl, out IHeroParticipant? rootParticipant))
        {
            if (filterHost is null || ReferenceEquals(rootParticipant!.Host, filterHost))
            {
                results.Add(rootParticipant!);
            }
        }

        bool checkAttached = AttachedHeroParticipant.HasAny;
        foreach (Visual descendant in scope.GetVisualDescendants())
        {
            IHeroParticipant? participant = null;
            if (descendant is Hero hero)
            {
                participant = hero;
            }
            else if (checkAttached && descendant is Control control)
            {
                AttachedHeroParticipant.TryGet(control, out participant);
            }

            if (participant is not null &&
                (filterHost is null || ReferenceEquals(participant.Host, filterHost)) &&
                !results.Contains(participant))
            {
                results.Add(participant);
            }
        }
    }

    public static bool TryResolveParticipant(Control control, out IHeroParticipant? participant)
    {
        if (control is Hero hero)
        {
            participant = hero;
            return true;
        }

        if (AttachedHeroParticipant.HasAny && AttachedHeroParticipant.TryGet(control, out IHeroParticipant? attached))
        {
            participant = attached;
            return true;
        }

        participant = null;
        return false;
    }
}

internal sealed class AttachedHeroParticipant : IHeroParticipant
{
    private static readonly ConditionalWeakTable<Control, AttachedHeroParticipant> Table = new();
    private static int s_activeCount;

    private readonly Control _control;
    private HeroHost? _host;
    private Rect? _lastBoundsInHost;
    private double _lastRenderScaling = 1.0;
    private bool _isRegisteredAsVisible;
    private object? _registeredKey;
    private int _flightHideCount;
    private IDisposable? _opacityHideOverride;
    private IDisposable? _hitTestHideOverride;
    private bool _isDirectFlightActive;
    private HeroDepartureSession? _activeDepartureSession;
    private bool _hidSelfDuringDeparture;
    private CompositionVisual? _deferredDirectResetVisual;
    private SavedCompositionTransform? _deferredDirectResetTransform;
    private bool _isDisposed;

    private AttachedHeroParticipant(Control control)
    {
        _control = control;
        _control.AttachedToVisualTree += OnAttachedToVisualTree;
        _control.DetachedFromVisualTree += OnDetachedFromVisualTree;
        _control.PropertyChanged += OnControlPropertyChanged;
        Interlocked.Increment(ref s_activeCount);

        if (_control.IsAttachedToVisualTree())
        {
            AttachToHost();
        }
    }

    public static bool HasAny => Volatile.Read(ref s_activeCount) > 0;

    public static bool TryGet(Control control, out IHeroParticipant? participant)
    {
        if (Table.TryGetValue(control, out AttachedHeroParticipant? found))
        {
            participant = found;
            return true;
        }

        participant = null;
        return false;
    }

    public static void OnKeyChanged(Control control, object? oldValue, object? newValue)
    {
        if (newValue is not null)
        {
            AttachedHeroParticipant participant = Table.GetValue(control, static c => new AttachedHeroParticipant(c));
            participant.HandleKeyChanged(oldValue, newValue);
            return;
        }

        if (Table.TryGetValue(control, out AttachedHeroParticipant? existing))
        {
            existing.HandleKeyChanged(oldValue, null);
            existing.DisposeAndRemove();
        }
    }

    public Control Control => _control;

    public object? EffectiveKey => Hero.GetKey(_control);

    public bool IsHeroEnabled => EffectiveKey is not null;

    public TimeSpan? Duration => null;

    public Easing? Easing => null;

    public HeroFlightMode? FlightMode => null;

    public HeroShuttleMode? ShuttleMode => null;

    public IDataTemplate? ShuttleTemplate => null;

    public bool IsPlaceholderHiddenDuringFlight => true;

    public CornerRadius CornerRadius => _control switch
    {
        Border border => border.CornerRadius,
        TemplatedControl templated => templated.CornerRadius,
        _ => default,
    };

    public object? ShuttleDataContext => _control.DataContext ?? (_control as ContentControl)?.Content;

    public Rect? LastBoundsInHost => _lastBoundsInHost;

    public double LastRenderScaling => _lastRenderScaling;

    public HeroHost? Host => _host;

    public bool IsDirectFlightActive
    {
        get => _isDirectFlightActive;
        set => _isDirectFlightActive = value;
    }

    public HeroDepartureSession? ActiveDepartureSession => _activeDepartureSession;

    public bool TryGetCurrentBoundsInHost(HeroHost host, out Rect bounds) =>
        HeroParticipantHelpers.TryGetBoundsInHost(_control, host, ref _lastBoundsInHost, ref _lastRenderScaling, out bounds);

    public void BeginFlightPlaceholderHide()
    {
        if (_flightHideCount == 0)
        {
            _opacityHideOverride = _control.SetValue(Visual.OpacityProperty, 0.0, BindingPriority.Animation);
            _hitTestHideOverride = _control.SetValue(InputElement.IsHitTestVisibleProperty, false, BindingPriority.Animation);
        }

        _flightHideCount++;
    }

    public void EndFlightPlaceholderHide()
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
    }

    public SavedCompositionTransform CaptureOrReuseRestTransform(CompositionVisual visual)
    {
        if (_deferredDirectResetTransform is { } saved)
        {
            _deferredDirectResetTransform = null;
            _deferredDirectResetVisual = null;
            return saved;
        }

        IDisposable? originOverride = _control.SetValue(
            Visual.RenderTransformOriginProperty,
            RelativePoint.TopLeft,
            BindingPriority.Animation);
        return new SavedCompositionTransform(visual.CenterPoint, visual.Translation, visual.Scale, originOverride);
    }

    public bool BeginCoordinatedDeparture(HeroDepartureSession session, out TimeSpan directFlightDuration)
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

    public void DeferDirectTransformReset(CompositionVisual? visual, in SavedCompositionTransform savedTransform)
    {
        _deferredDirectResetVisual = visual ?? ElementComposition.GetElementVisual(_control);
        _deferredDirectResetTransform = savedTransform;
        BeginDepartureSelfHide();
    }

    public void EndCoordinatedDeparture(HeroDepartureSession session)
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

    public void NotifyAncestorVisibilityChanged() => SyncVisibilityState();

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

    private void AttachToHost()
    {
        _host = _control.FindAncestorOfType<HeroHost>();
        _control.EffectiveViewportChanged -= OnEffectiveViewportChanged;
        _control.EffectiveViewportChanged += OnEffectiveViewportChanged;

        if (_host is not null)
        {
            _lastRenderScaling = TopLevel.GetTopLevel(_host)?.RenderScaling ?? 1.0;
        }

        SyncVisibilityState();
    }

    private void OnAttachedToVisualTree(object? sender, VisualTreeAttachmentEventArgs e) => AttachToHost();

    private void OnDetachedFromVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        _control.EffectiveViewportChanged -= OnEffectiveViewportChanged;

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
    }

    private void OnEffectiveViewportChanged(object? sender, EffectiveViewportChangedEventArgs e) =>
        OnBoundsOrViewportChanged();

    private void OnControlPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == Visual.IsVisibleProperty)
        {
            SyncVisibilityState();
        }
        else if (e.Property == Visual.BoundsProperty)
        {
            OnBoundsOrViewportChanged();
        }
    }

    private void OnBoundsOrViewportChanged()
    {
        if (_host is null)
        {
            return;
        }

        if (_control.IsEffectivelyVisible)
        {
            if (!HeroParticipantHelpers.HasPendingLayoutInAncestorChain(_control, _host))
            {
                TryGetCurrentBoundsInHost(_host, out _);
            }

            _host.NotifyHeroLaidOut(this);
        }

        SyncVisibilityState();
    }

    private void HandleKeyChanged(object? oldValue, object? newValue)
    {
        if (_host is null)
        {
            return;
        }

        if (_isRegisteredAsVisible && !Equals(_registeredKey, newValue))
        {
            object? departingKey = _registeredKey ?? oldValue;
            TryGetCurrentBoundsInHost(_host, out _);
            _isRegisteredAsVisible = false;
            _registeredKey = null;
            if (departingKey is not null)
            {
                _host.NotifyHeroDeparting(this, departingKey, _lastBoundsInHost, _lastRenderScaling);
                _host.UnregisterHero(this, departingKey);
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
        bool shouldBeActive = _activeDepartureSession is null && _control.IsEffectivelyVisible && key is not null;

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

    private void DisposeAndRemove()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _control.AttachedToVisualTree -= OnAttachedToVisualTree;
        _control.DetachedFromVisualTree -= OnDetachedFromVisualTree;
        _control.EffectiveViewportChanged -= OnEffectiveViewportChanged;
        _control.PropertyChanged -= OnControlPropertyChanged;
        _host?.CompleteCoordinatedDirectFlight(this, resetTransformImmediately: true, isCancelled: true);
        ResetDeferredDirectTransform();
        _activeDepartureSession = null;
        _hidSelfDuringDeparture = false;
        if (_flightHideCount > 0)
        {
            _flightHideCount = 0;
            ReleasePlaceholderHideOverrides();
        }

        _isDirectFlightActive = false;
        _host = null;
        Table.Remove(_control);
        Interlocked.Decrement(ref s_activeCount);
    }
}
