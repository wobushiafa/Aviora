using System.Diagnostics;
using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Rendering.Composition;
using Avalonia.Rendering.Composition.Animations;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Aviora.Controls.Presentation;

namespace Aviora.Controls;

/// <summary>
/// Hosts content and orchestrates shared-element (hero) transitions between matching <see cref="Hero"/>
/// controls or controls annotated with <see cref="Hero.KeyProperty"/>.
/// </summary>
[TemplatePart(ContentPresenterPartName, typeof(ContentPresenter))]
[TemplatePart(OverlayLayerPartName, typeof(Canvas))]
[PseudoClasses(":animating")]
public class HeroHost : ContentControl
{
    internal const string ContentPresenterPartName = "PART_ContentPresenter";
    internal const string OverlayLayerPartName = "PART_HeroOverlayLayer";
    internal const int FlightKeyframeSteps = 32;

    private static readonly Easing DefaultEasing = new CubicEaseInOut();

    /// <summary>Defines the <see cref="IsAnimationEnabled"/> property.</summary>
    public static readonly StyledProperty<bool> IsAnimationEnabledProperty =
        AvaloniaProperty.Register<HeroHost, bool>(nameof(IsAnimationEnabled), true);

    /// <summary>Defines the <see cref="Duration"/> property.</summary>
    public static readonly StyledProperty<TimeSpan> DurationProperty =
        AvaloniaProperty.Register<HeroHost, TimeSpan>(
            nameof(Duration),
            TimeSpan.FromMilliseconds(320),
            validate: value => value >= TimeSpan.Zero);

    /// <summary>Defines the <see cref="Easing"/> property.</summary>
    public static readonly StyledProperty<Easing?> EasingProperty =
        AvaloniaProperty.Register<HeroHost, Easing?>(nameof(Easing), DefaultEasing);

    /// <summary>Defines the <see cref="FlightMode"/> property.</summary>
    public static readonly StyledProperty<HeroFlightMode> FlightModeProperty =
        AvaloniaProperty.Register<HeroHost, HeroFlightMode>(nameof(FlightMode), HeroFlightMode.Arc);

    /// <summary>Defines the <see cref="ShuttleMode"/> property.</summary>
    public static readonly StyledProperty<HeroShuttleMode> ShuttleModeProperty =
        AvaloniaProperty.Register<HeroHost, HeroShuttleMode>(nameof(ShuttleMode), HeroShuttleMode.Snapshot);

    /// <summary>Defines the <see cref="MaxSnapshotSize"/> property.</summary>
    public static readonly StyledProperty<double> MaxSnapshotSizeProperty =
        AvaloniaProperty.Register<HeroHost, double>(
            nameof(MaxSnapshotSize),
            1280.0,
            validate: value => double.IsFinite(value) && value >= 0);

    /// <summary>Defines the <see cref="MaxSnapshotRenderScaling"/> property.</summary>
    public static readonly StyledProperty<double> MaxSnapshotRenderScalingProperty =
        AvaloniaProperty.Register<HeroHost, double>(
            nameof(MaxSnapshotRenderScaling),
            double.NaN,
            validate: value => double.IsNaN(value) || (double.IsFinite(value) && value > 0));

    /// <summary>Defines the <see cref="IsCornerRadiusAnimationEnabled"/> property.</summary>
    public static readonly StyledProperty<bool?> IsCornerRadiusAnimationEnabledProperty =
        AvaloniaProperty.Register<HeroHost, bool?>(nameof(IsCornerRadiusAnimationEnabled));

    /// <summary>Defines the <see cref="CaptureTimeout"/> property.</summary>
    public static readonly StyledProperty<TimeSpan> CaptureTimeoutProperty =
        AvaloniaProperty.Register<HeroHost, TimeSpan>(
            nameof(CaptureTimeout),
            TimeSpan.FromMilliseconds(180),
            validate: value => value >= TimeSpan.Zero);

    /// <summary>Defines the <see cref="DefaultShuttleTemplate"/> property.</summary>
    public static readonly StyledProperty<IDataTemplate?> DefaultShuttleTemplateProperty =
        AvaloniaProperty.Register<HeroHost, IDataTemplate?>(nameof(DefaultShuttleTemplate));

    /// <summary>Defines the <see cref="ArcHeight"/> property.</summary>
    public static readonly StyledProperty<double> ArcHeightProperty =
        AvaloniaProperty.Register<HeroHost, double>(
            nameof(ArcHeight),
            double.NaN,
            validate: value => double.IsNaN(value) || (double.IsFinite(value) && value >= 0));

    /// <summary>Defines the read-only <see cref="ActiveFlightCount"/> property.</summary>
    public static readonly DirectProperty<HeroHost, int> ActiveFlightCountProperty =
        AvaloniaProperty.RegisterDirect<HeroHost, int>(nameof(ActiveFlightCount), host => host.ActiveFlightCount);

    private readonly Dictionary<object, List<IHeroParticipant>> _heroesByTag = new(EqualityComparer<object>.Default);
    private readonly Dictionary<object, DepartureRecord> _departures = new(EqualityComparer<object>.Default);
    private readonly Dictionary<object, ActiveFlight> _activeFlights = new(EqualityComparer<object>.Default);
    private readonly List<PendingArrival> _pendingArrivals = [];

    private Canvas? _overlayLayer;
    private RenderTargetBitmap? _flightDestSnapshot;
    private Image? _flightSourceImage;
    private Image? _flightDestImage;
    private bool _arrivalDispatchScheduled;
    private bool _animationFrameRequested;
    private int _activeFlightCount;

    /// <summary>Occurs when a hero shuttle flight begins.</summary>
    public event EventHandler<HeroFlightEventArgs>? HeroFlightStarted;

    /// <summary>Occurs when a hero shuttle flight finishes or is cancelled.</summary>
    public event EventHandler<HeroFlightEventArgs>? HeroFlightCompleted;

    /// <summary>Gets or sets whether hero transitions are animated.</summary>
    public bool IsAnimationEnabled
    {
        get => GetValue(IsAnimationEnabledProperty);
        set => SetValue(IsAnimationEnabledProperty, value);
    }

    /// <summary>Gets or sets the default flight duration.</summary>
    public TimeSpan Duration
    {
        get => GetValue(DurationProperty);
        set => SetValue(DurationProperty, value);
    }

    /// <summary>Gets or sets the default easing function for flights.</summary>
    public Easing? Easing
    {
        get => GetValue(EasingProperty);
        set => SetValue(EasingProperty, value);
    }

    /// <summary>Gets or sets the default flight interpolation mode.</summary>
    public HeroFlightMode FlightMode
    {
        get => GetValue(FlightModeProperty);
        set => SetValue(FlightModeProperty, value);
    }

    /// <summary>Gets or sets the default shuttle rendering mode.</summary>
    public HeroShuttleMode ShuttleMode
    {
        get => GetValue(ShuttleModeProperty);
        set => SetValue(ShuttleModeProperty, value);
    }

    /// <summary>
    /// Gets or sets the maximum pixel dimension (width or height) for captured shuttle snapshots.
    /// Set to <c>0</c> to disable dimension capping.
    /// </summary>
    public double MaxSnapshotSize
    {
        get => GetValue(MaxSnapshotSizeProperty);
        set => SetValue(MaxSnapshotSizeProperty, value);
    }

    /// <summary>
    /// Gets or sets the maximum DPI render scaling used when capturing shuttle snapshots.
    /// Set to <see cref="double.NaN"/> (the default) to use the adaptive scaling heuristic
    /// (<c>1.0</c> for large surfaces above 250,000 DIP², otherwise up to <c>1.5</c>).
    /// </summary>
    public double MaxSnapshotRenderScaling
    {
        get => GetValue(MaxSnapshotRenderScalingProperty);
        set => SetValue(MaxSnapshotRenderScalingProperty, value);
    }

    /// <summary>
    /// Gets or sets whether snapshot shuttles run the per-frame corner-radius interpolation loop.
    /// Set to <c>null</c> (the default) to apply the automatic size and radius-delta heuristic.
    /// </summary>
    public bool? IsCornerRadiusAnimationEnabled
    {
        get => GetValue(IsCornerRadiusAnimationEnabledProperty);
        set => SetValue(IsCornerRadiusAnimationEnabledProperty, value);
    }

    /// <summary>Gets or sets how long a departing hero remains eligible to match an arriving hero.</summary>
    public TimeSpan CaptureTimeout
    {
        get => GetValue(CaptureTimeoutProperty);
        set => SetValue(CaptureTimeoutProperty, value);
    }

    /// <summary>Gets or sets an optional fallback template for rendering flying shuttles.</summary>
    public IDataTemplate? DefaultShuttleTemplate
    {
        get => GetValue(DefaultShuttleTemplateProperty);
        set => SetValue(DefaultShuttleTemplateProperty, value);
    }

    /// <summary>
    /// Gets or sets the arc curvature bulge height in DIPs when <see cref="FlightMode"/> is
    /// <see cref="HeroFlightMode.Arc"/>. Set to <see cref="double.NaN"/> for automatic distance-scaled curvature.
    /// </summary>
    public double ArcHeight
    {
        get => GetValue(ArcHeightProperty);
        set => SetValue(ArcHeightProperty, value);
    }

    /// <summary>Gets the number of hero shuttles currently in flight.</summary>
    public int ActiveFlightCount => _activeFlightCount;

    internal int SnapshotCaptureCount { get; private set; }

    internal PixelSize? LastSnapshotPixelSize { get; private set; }

    internal int RegisteredTagCount => _heroesByTag.Count;

    internal bool IsHeroRegistered(object tag, Hero hero) => IsHeroRegistered(tag, (IHeroParticipant)hero);

    internal bool IsHeroRegistered(object tag, IHeroParticipant participant) =>
        _heroesByTag.TryGetValue(tag, out List<IHeroParticipant>? bucket) && bucket.Contains(participant);

    /// <summary>
    /// Begins a coordinated hero departure session for all hero participants inside <paramref name="scope"/>
    /// belonging to this host.
    /// </summary>
    /// <param name="scope">The closing container or presenter visual.</param>
    /// <returns>A session whose <see cref="HeroDepartureSession.Complete"/> atomically finishes direct flights.</returns>
    public HeroDepartureSession BeginCoordinatedDeparture(Visual scope) =>
        HeroDepartureSession.Begin(scope, this);

    /// <summary>
    /// Cancels all active hero flights and restores placeholder visibility.
    /// </summary>
    public void CancelAllFlights()
    {
        if (_activeFlights.Count == 0)
        {
            return;
        }

        List<ActiveFlight> flights = [.. _activeFlights.Values];
        foreach (ActiveFlight flight in flights)
        {
            CompleteFlight(flight, allowDeferredDirectReset: true, isCancelled: true);
        }
    }

    /// <inheritdoc />
    protected override Type StyleKeyOverride => typeof(HeroHost);

    /// <inheritdoc />
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        CancelAllFlights();
        _overlayLayer = e.NameScope.Find<Canvas>(OverlayLayerPartName);
    }

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        LayoutUpdated += OnHostLayoutUpdated;
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        LayoutUpdated -= OnHostLayoutUpdated;
        _animationFrameRequested = false;
        CancelAllFlights();
        ClearDepartures();
        ReleasePendingArrivals();
        _heroesByTag.Clear();
        base.OnDetachedFromVisualTree(e);
    }

    internal void NotifyHeroArrived(IHeroParticipant participant, object tag)
    {
        if (!_heroesByTag.TryGetValue(tag, out List<IHeroParticipant>? bucket))
        {
            bucket = [];
            _heroesByTag[tag] = bucket;
        }

        if (!bucket.Contains(participant))
        {
            bucket.Add(participant);
        }

        bool hasPendingHide = false;
        if (IsAnimationEnabled)
        {
            IHeroParticipant? sourceCandidate = null;
            bool hasMatch = false;
            if (_departures.TryGetValue(tag, out DepartureRecord? departure))
            {
                hasMatch = true;
                sourceCandidate = departure.SourceParticipant;
            }
            else if (FindVisiblePeer(participant, tag) is { } peer)
            {
                hasMatch = true;
                sourceCandidate = peer;
            }

            if (hasMatch && (participant.Duration ?? sourceCandidate?.Duration ?? Duration) > TimeSpan.Zero)
            {
                participant.BeginFlightPlaceholderHide();
                hasPendingHide = true;
            }
        }

        _pendingArrivals.Add(new PendingArrival(participant, tag, 0, hasPendingHide));
        ScheduleArrivalProcessing(DispatcherPriority.Render);
    }

    internal void NotifyHeroLaidOut(IHeroParticipant participant)
    {
        if (_pendingArrivals.Count == 0)
        {
            return;
        }

        // Never measure or start a flight synchronously inside BoundsProperty.Changed / ArrangeCore,
        // because newly inserted or newly visible ancestors (e.g. Margin/Padding wrappers) have not
        // yet written their final Bounds. Wait for LayoutUpdated / Render after the layout pass settles.
        for (int i = 0; i < _pendingArrivals.Count; i++)
        {
            if (ReferenceEquals(_pendingArrivals[i].Participant, participant))
            {
                ScheduleArrivalProcessing(DispatcherPriority.Render);
                return;
            }
        }
    }

    private void OnHostLayoutUpdated(object? sender, EventArgs e)
    {
        if (_pendingArrivals.Count > 0)
        {
            ProcessPendingArrivals();
        }
    }

    internal bool NotifyHeroDeparting(
        IHeroParticipant participant,
        object tag,
        Rect? lastBoundsInHost,
        double scaling,
        HeroDepartureSession? coordinatedSession = null) =>
        NotifyHeroDeparting(participant, tag, lastBoundsInHost, scaling, coordinatedSession, out _);

    internal bool NotifyHeroDeparting(
        IHeroParticipant participant,
        object tag,
        Rect? lastBoundsInHost,
        double scaling,
        HeroDepartureSession? coordinatedSession,
        out TimeSpan directFlightDuration)
    {
        directFlightDuration = TimeSpan.Zero;

        // If this participant was the destination of an active flight, interrupt from mid-air bounds.
        if (_activeFlights.TryGetValue(tag, out ActiveFlight? inFlight) &&
            ReferenceEquals(inFlight.DestinationParticipant, participant))
        {
            (Rect currentBounds, CornerRadius currentCornerRadius) = inFlight.EvaluateCurrentState(Stopwatch.GetTimestamp());
            object? dataContext = participant.ShuttleDataContext;
            IDataTemplate? shuttleTemplate = participant.ShuttleTemplate;
            HeroShuttleMode effectiveMode = participant.ShuttleMode ?? ShuttleMode;
            bool skipSnapshot = effectiveMode == HeroShuttleMode.Direct ||
                (shuttleTemplate ?? DefaultShuttleTemplate) is not null;

            RenderTargetBitmap? midAirSnapshot = skipSnapshot || inFlight.ShuttleBorder is null
                ? null
                : CaptureSnapshot(inFlight.ShuttleBorder, currentBounds.Size, scaling);

            CompleteFlight(inFlight, allowDeferredDirectReset: true, isCancelled: true);

            RecordDeparture(new DepartureRecord(
                tag,
                currentBounds,
                currentCornerRadius,
                scaling,
                null,
                dataContext,
                shuttleTemplate,
                midAirSnapshot));
            return false;
        }

        if (lastBoundsInHost is not { Width: > 0, Height: > 0 } bounds)
        {
            return false;
        }

        // If a settled visible peer with the same key is already in the tree (e.g. closing an overlay),
        // fly directly back to that peer.
        IHeroParticipant? settledPeer = FindVisiblePeer(participant, tag);
        if (settledPeer is not null && settledPeer.TryGetCurrentBoundsInHost(this, out Rect peerBounds))
        {
            HeroShuttleMode effectiveMode = settledPeer.ShuttleMode ?? participant.ShuttleMode ?? ShuttleMode;
            bool hasTemplate = (settledPeer.ShuttleTemplate ?? participant.ShuttleTemplate ?? DefaultShuttleTemplate) is not null;
            bool willAnimate = IsAnimationEnabled &&
                (settledPeer.Duration ?? participant.Duration ?? Duration) > TimeSpan.Zero &&
                _overlayLayer is not null;
            RenderTargetBitmap? sourceSnapshot = !willAnimate || effectiveMode == HeroShuttleMode.Direct || hasTemplate
                ? null
                : CaptureSnapshot(participant.Control, bounds.Size, ResolveSnapshotScaling(scaling, bounds));

            DepartureRecord directDeparture = new(
                tag,
                bounds,
                participant.CornerRadius,
                scaling,
                participant,
                participant.ShuttleDataContext,
                participant.ShuttleTemplate,
                sourceSnapshot);
            return StartFlight(
                directDeparture,
                settledPeer,
                peerBounds,
                sourcePeer: null,
                coordinatedSession: coordinatedSession,
                directFlightDuration: out directFlightDuration);
        }

        RecordDeparture(new DepartureRecord(
            tag,
            bounds,
            participant.CornerRadius,
            scaling,
            participant,
            participant.ShuttleDataContext,
            participant.ShuttleTemplate,
            null));
        return false;
    }

    internal bool TryGetDirectSourceFlightDuration(IHeroParticipant directSourceParticipant, out TimeSpan duration)
    {
        foreach (ActiveFlight flight in _activeFlights.Values)
        {
            if (flight.CoordinatedSession is not null &&
                ReferenceEquals(flight.DirectAnimatedParticipant, directSourceParticipant))
            {
                duration = flight.Duration;
                return true;
            }
        }

        duration = TimeSpan.Zero;
        return false;
    }

    internal void CompleteCoordinatedDirectFlight(
        IHeroParticipant directSourceParticipant,
        bool resetTransformImmediately = true,
        bool isCancelled = false)
    {
        ActiveFlight? match = null;
        foreach (ActiveFlight flight in _activeFlights.Values)
        {
            if (flight.CoordinatedSession is not null &&
                ReferenceEquals(flight.DirectAnimatedParticipant, directSourceParticipant))
            {
                match = flight;
                break;
            }
        }

        if (match is not null)
        {
            CompleteFlight(match, allowDeferredDirectReset: !resetTransformImmediately, isCancelled: isCancelled);
        }
    }

    internal void UnregisterHero(IHeroParticipant participant, object? tag = null)
    {
        if (tag is not null)
        {
            if (_heroesByTag.TryGetValue(tag, out List<IHeroParticipant>? bucket) &&
                bucket.Remove(participant) &&
                bucket.Count == 0)
            {
                _heroesByTag.Remove(tag);
            }

            return;
        }

        List<object>? emptyTags = null;
        foreach (KeyValuePair<object, List<IHeroParticipant>> pair in _heroesByTag)
        {
            if (pair.Value.Remove(participant) && pair.Value.Count == 0)
            {
                emptyTags ??= [];
                emptyTags.Add(pair.Key);
            }
        }

        if (emptyTags is not null)
        {
            for (int i = 0; i < emptyTags.Count; i++)
            {
                _heroesByTag.Remove(emptyTags[i]);
            }
        }
    }

    private void ScheduleArrivalProcessing(DispatcherPriority priority)
    {
        if (_arrivalDispatchScheduled)
        {
            return;
        }

        _arrivalDispatchScheduled = true;
        Dispatcher.UIThread.Post(ProcessPendingArrivals, priority);
    }

    private void ProcessPendingArrivals()
    {
        _arrivalDispatchScheduled = false;
        if (_pendingArrivals.Count == 0)
        {
            return;
        }

        List<PendingArrival> batch = [.. _pendingArrivals];
        _pendingArrivals.Clear();

        List<PendingArrival> retryLater = [];

        foreach (PendingArrival arrival in batch)
        {
            IHeroParticipant participant = arrival.Participant;
            object tag = arrival.Tag;

            if (!participant.IsHeroEnabled ||
                !participant.Control.IsEffectivelyVisible ||
                !Equals(participant.EffectiveKey, tag))
            {
                if (arrival.HasPendingHide)
                {
                    participant.EndFlightPlaceholderHide();
                }

                continue;
            }

            if (HeroParticipantHelpers.HasPendingLayoutInAncestorChain(participant.Control, this) ||
                !participant.TryGetCurrentBoundsInHost(this, out Rect destBounds))
            {
                if (arrival.RetryCount < 4)
                {
                    retryLater.Add(arrival with { RetryCount = arrival.RetryCount + 1 });
                }
                else if (arrival.HasPendingHide)
                {
                    participant.EndFlightPlaceholderHide();
                }

                continue;
            }

            if (_departures.Remove(tag, out DepartureRecord? departure))
            {
                if (arrival.HasPendingHide)
                {
                    participant.EndFlightPlaceholderHide();
                }

                departure.StopExpiry();
                StartFlight(departure, participant, destBounds);
                continue;
            }

            IHeroParticipant? peer = FindVisiblePeer(participant, tag);
            if (peer is not null && HeroParticipantHelpers.HasPendingLayoutInAncestorChain(peer.Control, this))
            {
                if (arrival.RetryCount < 4)
                {
                    retryLater.Add(arrival with { RetryCount = arrival.RetryCount + 1 });
                }
                else if (arrival.HasPendingHide)
                {
                    participant.EndFlightPlaceholderHide();
                }

                continue;
            }

            if (arrival.HasPendingHide)
            {
                participant.EndFlightPlaceholderHide();
            }

            if (peer is not null && peer.TryGetCurrentBoundsInHost(this, out Rect peerBounds))
            {
                DepartureRecord peerDeparture = new(
                    tag,
                    peerBounds,
                    peer.CornerRadius,
                    peer.LastRenderScaling,
                    peer,
                    peer.ShuttleDataContext,
                    peer.ShuttleTemplate,
                    null);
                StartFlight(peerDeparture, participant, destBounds, sourcePeer: peer);
            }
        }

        if (retryLater.Count > 0)
        {
            _pendingArrivals.AddRange(retryLater);
            ScheduleArrivalProcessing(DispatcherPriority.Render);
        }
    }

    private void ReleasePendingArrivals()
    {
        foreach (PendingArrival arrival in _pendingArrivals)
        {
            if (arrival.HasPendingHide)
            {
                arrival.Participant.EndFlightPlaceholderHide();
            }
        }

        _pendingArrivals.Clear();
    }

    private IHeroParticipant? FindVisiblePeer(IHeroParticipant exclude, object tag)
    {
        if (!_heroesByTag.TryGetValue(tag, out List<IHeroParticipant>? bucket))
        {
            return null;
        }

        for (int i = bucket.Count - 1; i >= 0; i--)
        {
            IHeroParticipant candidate = bucket[i];
            if (!ReferenceEquals(candidate, exclude) &&
                candidate.IsHeroEnabled &&
                candidate.Control.IsEffectivelyVisible &&
                Equals(candidate.EffectiveKey, tag))
            {
                return candidate;
            }
        }

        return null;
    }

    private void RecordDeparture(DepartureRecord record)
    {
        if (_departures.Remove(record.Tag, out DepartureRecord? existing))
        {
            existing.Dispose();
        }

        _departures[record.Tag] = record;

        TimeSpan timeout = CaptureTimeout;
        if (timeout > TimeSpan.Zero)
        {
            record.ExpirySchedule = CompositionCompletionClock.Schedule(this, timeout, () =>
            {
                if (_departures.TryGetValue(record.Tag, out DepartureRecord? current) && ReferenceEquals(current, record))
                {
                    _departures.Remove(record.Tag);
                    record.Dispose();
                }
            });
        }
        else
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (_departures.TryGetValue(record.Tag, out DepartureRecord? current) && ReferenceEquals(current, record))
                {
                    _departures.Remove(record.Tag);
                    record.Dispose();
                }
            }, DispatcherPriority.Loaded);
        }
    }

    private void ClearDepartures()
    {
        foreach (DepartureRecord record in _departures.Values)
        {
            record.Dispose();
        }

        _departures.Clear();
    }

    private bool StartFlight(
        DepartureRecord departure,
        IHeroParticipant destination,
        Rect destBounds,
        IHeroParticipant? sourcePeer = null,
        HeroDepartureSession? coordinatedSession = null) =>
        StartFlight(departure, destination, destBounds, sourcePeer, coordinatedSession, out _);

    private bool StartFlight(
        DepartureRecord departure,
        IHeroParticipant destination,
        Rect destBounds,
        IHeroParticipant? sourcePeer,
        HeroDepartureSession? coordinatedSession,
        out TimeSpan directFlightDuration)
    {
        directFlightDuration = TimeSpan.Zero;
        object tag = departure.Tag;
        IHeroParticipant? sourceParticipant = departure.SourceParticipant;
        TimeSpan duration = destination.Duration ?? sourceParticipant?.Duration ?? Duration;
        HeroFlightMode flightMode = destination.FlightMode ?? sourceParticipant?.FlightMode ?? FlightMode;
        Easing easing = destination.Easing ?? sourceParticipant?.Easing ?? Easing ?? DefaultEasing;

        if (!IsAnimationEnabled || duration <= TimeSpan.Zero || _overlayLayer is null)
        {
            departure.Dispose();
            return false;
        }

        if (_activeFlights.TryGetValue(tag, out ActiveFlight? existingFlight))
        {
            CompleteFlight(existingFlight, allowDeferredDirectReset: true, isCancelled: true);
        }

        IDataTemplate? shuttleTemplate = destination.ShuttleTemplate ?? departure.ShuttleTemplate ?? DefaultShuttleTemplate;
        HeroShuttleMode shuttleMode = destination.ShuttleMode ?? sourceParticipant?.ShuttleMode ?? ShuttleMode;

        // Zero-snapshot Direct CompositionVisual mode (ideal for live video & fullscreen views).
        if (shuttleMode == HeroShuttleMode.Direct && shuttleTemplate is null)
        {
            if (TryStartDirectFlight(
                departure,
                destination,
                destBounds,
                sourcePeer,
                duration,
                flightMode,
                easing,
                coordinatedSession,
                out bool animatedSource))
            {
                if (animatedSource)
                {
                    directFlightDuration = duration;
                }

                return animatedSource;
            }
        }

        object? shuttleData = destination.ShuttleDataContext ?? departure.DataContext;
        Control? customShuttleContent = shuttleTemplate?.Build(shuttleData);
        if (customShuttleContent is not null)
        {
            customShuttleContent.DataContext ??= shuttleData;
        }

        RenderTargetBitmap? sourceSnapshot = null;
        RenderTargetBitmap? destSnapshot = null;
        if (customShuttleContent is null)
        {
            double hostScaling = TopLevel.GetTopLevel(this)?.RenderScaling ?? departure.RenderScaling;
            double destScaling = ResolveSnapshotScaling(hostScaling, destBounds);
            double sourceScaling = ResolveSnapshotScaling(departure.RenderScaling, departure.BoundsInHost);

            sourceSnapshot = departure.TakeSnapshot() ??
                CaptureSnapshot(sourceParticipant?.Control, departure.BoundsInHost.Size, sourceScaling);
            destSnapshot = CaptureSnapshot(destination.Control, destBounds.Size, destScaling);
        }

        Control shuttleContent;
        Image? sourceImage = null;
        Image? destImage = null;
        if (customShuttleContent is not null)
        {
            shuttleContent = customShuttleContent;
        }
        else
        {
            _flightDestSnapshot = destSnapshot;
            _flightSourceImage = null;
            _flightDestImage = null;
            try
            {
                shuttleContent = destination.Control is Hero destinationHero
                    ? BuildShuttleVisual(sourceParticipant?.Control as Hero, destinationHero, sourceSnapshot) ?? new Panel()
                    : BuildDefaultShuttleVisual(sourceSnapshot);
                sourceImage = _flightSourceImage;
                destImage = _flightDestImage;
            }
            finally
            {
                _flightDestSnapshot = null;
                _flightSourceImage = null;
                _flightDestImage = null;
            }
        }

        Border shuttleBorder = WrapShuttleVisual(shuttleContent, destBounds, destination.CornerRadius);

        destination.BeginFlightPlaceholderHide();
        sourcePeer?.BeginFlightPlaceholderHide();

        _overlayLayer.Children.Add(shuttleBorder);

        CompositionVisual? shuttleVisual = ElementComposition.GetElementVisual(shuttleBorder);
        CompositionVisual? sourceVisual = sourceImage is not null ? ElementComposition.GetElementVisual(sourceImage) : null;
        CompositionVisual? destVisual = destImage is not null ? ElementComposition.GetElementVisual(destImage) : null;

        bool usesComposition = shuttleVisual is not null;
        bool needsUiFrameLoop = !usesComposition || ShouldAnimateCornerRadius(departure.CornerRadius, destination.CornerRadius, destBounds);

        ScaleTransform? fallbackScale = null;
        TranslateTransform? fallbackTranslate = null;

        if (usesComposition)
        {
            StartCompositionFlightAnimations(
                shuttleVisual!,
                sourceVisual,
                destVisual,
                departure.BoundsInHost,
                destBounds,
                duration,
                flightMode,
                easing);

            if (needsUiFrameLoop)
            {
                double baseWidth = Math.Max(1.0, destBounds.Width);
                double baseHeight = Math.Max(1.0, destBounds.Height);
                shuttleBorder.CornerRadius = ScaleCornerRadiusForShuttle(
                    departure.CornerRadius,
                    departure.BoundsInHost.Width / baseWidth,
                    departure.BoundsInHost.Height / baseHeight);
            }
        }
        else
        {
            double baseWidth = Math.Max(1.0, destBounds.Width);
            double baseHeight = Math.Max(1.0, destBounds.Height);
            fallbackScale = new ScaleTransform(departure.BoundsInHost.Width / baseWidth, departure.BoundsInHost.Height / baseHeight);
            fallbackTranslate = new TranslateTransform(departure.BoundsInHost.X, departure.BoundsInHost.Y);
            TransformGroup transformGroup = new();
            transformGroup.Children.Add(fallbackScale);
            transformGroup.Children.Add(fallbackTranslate);
            shuttleBorder.RenderTransformOrigin = new RelativePoint(0, 0, RelativeUnit.Relative);
            shuttleBorder.RenderTransform = transformGroup;
            shuttleBorder.CornerRadius = ScaleCornerRadiusForShuttle(
                departure.CornerRadius,
                fallbackScale.ScaleX,
                fallbackScale.ScaleY);
        }

        ActiveFlight flight = new(
            this,
            tag,
            departure.BoundsInHost,
            destBounds,
            departure.CornerRadius,
            destination.CornerRadius,
            duration,
            flightMode,
            HeroShuttleMode.Snapshot,
            ArcHeight,
            easing,
            Stopwatch.GetTimestamp(),
            shuttleBorder,
            shuttleVisual,
            sourceVisual,
            destVisual,
            fallbackScale,
            fallbackTranslate,
            sourceImage,
            destImage,
            sourceSnapshot,
            destSnapshot,
            destination,
            sourcePeer,
            hidDestination: true,
            hidSourcePeer: sourcePeer is not null,
            directAnimatedParticipant: null,
            savedDirectTransform: default,
            coordinatedSession: null,
            needsUiFrameLoop);

        RegisterAndScheduleFlight(flight, departure);
        if (needsUiFrameLoop)
        {
            RequestNextFrame();
        }

        return false;
    }

    private bool TryStartDirectFlight(
        DepartureRecord departure,
        IHeroParticipant destination,
        Rect destBounds,
        IHeroParticipant? sourcePeer,
        TimeSpan duration,
        HeroFlightMode flightMode,
        Easing easing,
        HeroDepartureSession? coordinatedSession,
        out bool animatedSource)
    {
        animatedSource = false;

        IHeroParticipant? animatedParticipant = null;
        Rect anchorBounds = default;
        bool hideDestination = false;

        if (coordinatedSession is not null &&
            departure.SourceParticipant is { } sourceParticipant &&
            ElementComposition.GetElementVisual(sourceParticipant.Control) is not null)
        {
            animatedParticipant = sourceParticipant;
            anchorBounds = departure.BoundsInHost;
            hideDestination = true;
            animatedSource = true;
        }
        else if (ElementComposition.GetElementVisual(destination.Control) is not null)
        {
            animatedParticipant = destination;
            anchorBounds = destBounds;
        }

        if (animatedParticipant is null)
        {
            return false;
        }

        CompositionVisual? targetVisual = ElementComposition.GetElementVisual(animatedParticipant.Control);
        if (targetVisual is null)
        {
            return false;
        }

        bool hidDestination = false;
        bool hidSourcePeer = false;
        if (hideDestination)
        {
            destination.BeginFlightPlaceholderHide();
            hidDestination = true;
        }
        else if (sourcePeer is not null)
        {
            sourcePeer.BeginFlightPlaceholderHide();
            hidSourcePeer = true;
        }

        SavedCompositionTransform savedTransform = animatedParticipant.CaptureOrReuseRestTransform(targetVisual);
        animatedParticipant.IsDirectFlightActive = true;
        StartDirectCompositionAnimations(
            targetVisual,
            departure.BoundsInHost,
            destBounds,
            anchorBounds,
            duration,
            flightMode,
            easing);

        HeroDepartureSession? activeCoordinatedSession = animatedSource &&
            coordinatedSession is not null &&
            ReferenceEquals(animatedParticipant.ActiveDepartureSession, coordinatedSession)
            ? coordinatedSession
            : null;

        ActiveFlight flight = new(
            this,
            departure.Tag,
            departure.BoundsInHost,
            destBounds,
            departure.CornerRadius,
            destination.CornerRadius,
            duration,
            flightMode,
            HeroShuttleMode.Direct,
            ArcHeight,
            easing,
            Stopwatch.GetTimestamp(),
            shuttleBorder: null,
            shuttleVisual: targetVisual,
            sourceVisual: null,
            destVisual: null,
            fallbackScale: null,
            fallbackTranslate: null,
            sourceImage: null,
            destImage: null,
            sourceSnapshot: null,
            destSnapshot: null,
            destination,
            sourcePeer,
            hidDestination,
            hidSourcePeer,
            directAnimatedParticipant: animatedParticipant,
            savedDirectTransform: savedTransform,
            coordinatedSession: activeCoordinatedSession,
            needsUiFrameLoop: false);

        RegisterAndScheduleFlight(flight, departure);
        return true;
    }

    private void RegisterAndScheduleFlight(ActiveFlight flight, DepartureRecord departure)
    {
        object tag = flight.Tag;
        if (flight.CoordinatedSession is null)
        {
            flight.CompletionSchedule = CompositionCompletionClock.Schedule(this, flight.Duration, () =>
            {
                if (_activeFlights.TryGetValue(tag, out ActiveFlight? current) && ReferenceEquals(current, flight))
                {
                    CompleteFlight(flight, allowDeferredDirectReset: true, isCancelled: false);
                }
            });
        }

        departure.Dispose();
        _activeFlights[tag] = flight;
        SetAndRaise(ActiveFlightCountProperty, ref _activeFlightCount, _activeFlights.Count);
        PseudoClasses.Set(":animating", _activeFlights.Count > 0);

        HeroFlightStarted?.Invoke(
            this,
            new HeroFlightEventArgs(
                tag,
                flight.SourceBounds,
                flight.DestinationBounds,
                flight.Duration,
                flight.FlightMode,
                flight.ShuttleMode,
                isCancelled: false));
    }

    private void StartDirectCompositionAnimations(
        CompositionVisual targetVisual,
        Rect from,
        Rect to,
        Rect anchorBounds,
        TimeSpan duration,
        HeroFlightMode mode,
        Easing easing)
    {
        Compositor compositor = targetVisual.Compositor;
        double baseWidth = Math.Max(1.0, anchorBounds.Width);
        double baseHeight = Math.Max(1.0, anchorBounds.Height);
        double arcHeight = ArcHeight;

        Vector3DKeyFrameAnimation translationAnim = compositor.CreateVector3DKeyFrameAnimation();
        translationAnim.Duration = duration;
        translationAnim.StopBehavior = AnimationStopBehavior.LeaveCurrentValue;

        Vector3DKeyFrameAnimation scaleAnim = compositor.CreateVector3DKeyFrameAnimation();
        scaleAnim.Duration = duration;
        scaleAnim.StopBehavior = AnimationStopBehavior.LeaveCurrentValue;

        for (int i = 0; i <= FlightKeyframeSteps; i++)
        {
            float key = i / (float)FlightKeyframeSteps;
            double easedT = easing.Ease(key);
            Rect rect = InterpolateRect(from, to, easedT, mode, arcHeight);
            translationAnim.InsertKeyFrame(key, new Vector3D(rect.X - anchorBounds.X, rect.Y - anchorBounds.Y, 0));
            scaleAnim.InsertKeyFrame(
                key,
                new Vector3D(Math.Max(0.01, rect.Width / baseWidth), Math.Max(0.01, rect.Height / baseHeight), 1));
        }

        targetVisual.StopAnimation("Translation");
        targetVisual.StopAnimation("Scale");
        targetVisual.CenterPoint = new Vector3D(0, 0, 0);
        OverlayCompositionAnimator.SetTranslationForced(
            targetVisual,
            new Vector3D(from.X - anchorBounds.X, from.Y - anchorBounds.Y, 0));
        OverlayCompositionAnimator.SetScaleForced(
            targetVisual,
            new Vector3D(from.Width / baseWidth, from.Height / baseHeight, 1));
        targetVisual.StartAnimation("Translation", translationAnim);
        targetVisual.StartAnimation("Scale", scaleAnim);
    }

    private double ResolveSnapshotScaling(double renderScaling, Rect bounds)
    {
        double safeScaling = double.IsFinite(renderScaling) && renderScaling > 0 ? renderScaling : 1.0;
        double cap = MaxSnapshotRenderScaling;
        if (double.IsFinite(cap) && cap > 0)
        {
            return Math.Min(safeScaling, cap);
        }

        double area = bounds.Width * bounds.Height;
        return area > 250_000 ? 1.0 : Math.Min(safeScaling, 1.5);
    }

    private bool ShouldAnimateCornerRadius(CornerRadius from, CornerRadius to, Rect destBounds)
    {
        bool? configured = IsCornerRadiusAnimationEnabled;
        if (configured == false)
        {
            return false;
        }

        double maxDiff = Math.Max(
            Math.Max(Math.Abs(from.TopLeft - to.TopLeft), Math.Abs(from.TopRight - to.TopRight)),
            Math.Max(Math.Abs(from.BottomRight - to.BottomRight), Math.Abs(from.BottomLeft - to.BottomLeft)));

        if (configured == true)
        {
            return maxDiff > 0.5;
        }

        return maxDiff > 10.0 && (destBounds.Width * destBounds.Height) < 120_000;
    }

    private void StartCompositionFlightAnimations(
        CompositionVisual shuttleVisual,
        CompositionVisual? sourceVisual,
        CompositionVisual? destVisual,
        Rect from,
        Rect to,
        TimeSpan duration,
        HeroFlightMode mode,
        Easing easing)
    {
        Compositor compositor = shuttleVisual.Compositor;
        double baseWidth = Math.Max(1.0, to.Width);
        double baseHeight = Math.Max(1.0, to.Height);
        double arcHeight = ArcHeight;

        Vector3DKeyFrameAnimation translationAnim = compositor.CreateVector3DKeyFrameAnimation();
        translationAnim.Duration = duration;
        translationAnim.StopBehavior = AnimationStopBehavior.LeaveCurrentValue;

        Vector3DKeyFrameAnimation scaleAnim = compositor.CreateVector3DKeyFrameAnimation();
        scaleAnim.Duration = duration;
        scaleAnim.StopBehavior = AnimationStopBehavior.LeaveCurrentValue;

        for (int i = 0; i <= FlightKeyframeSteps; i++)
        {
            float key = i / (float)FlightKeyframeSteps;
            double easedT = easing.Ease(key);
            Rect rect = InterpolateRect(from, to, easedT, mode, arcHeight);
            translationAnim.InsertKeyFrame(key, new Vector3D(rect.X, rect.Y, 0));
            scaleAnim.InsertKeyFrame(
                key,
                new Vector3D(Math.Max(0.01, rect.Width / baseWidth), Math.Max(0.01, rect.Height / baseHeight), 1));
        }

        shuttleVisual.CenterPoint = new Vector3D(0, 0, 0);
        OverlayCompositionAnimator.SetTranslationForced(shuttleVisual, new Vector3D(from.X, from.Y, 0));
        OverlayCompositionAnimator.SetScaleForced(
            shuttleVisual,
            new Vector3D(from.Width / baseWidth, from.Height / baseHeight, 1));
        shuttleVisual.StartAnimation("Translation", translationAnim);
        shuttleVisual.StartAnimation("Scale", scaleAnim);

        if (sourceVisual is not null && destVisual is not null)
        {
            ScalarKeyFrameAnimation destFade = compositor.CreateScalarKeyFrameAnimation();
            destFade.Duration = duration;
            destFade.StopBehavior = AnimationStopBehavior.LeaveCurrentValue;
            destFade.InsertKeyFrame(0.0f, 0.0f);
            destFade.InsertKeyFrame(0.55f, 1.0f, easing);
            destFade.InsertKeyFrame(1.0f, 1.0f);

            ScalarKeyFrameAnimation sourceFade = compositor.CreateScalarKeyFrameAnimation();
            sourceFade.Duration = duration;
            sourceFade.StopBehavior = AnimationStopBehavior.LeaveCurrentValue;
            sourceFade.InsertKeyFrame(0.0f, 1.0f);
            sourceFade.InsertKeyFrame(0.55f, 1.0f);
            sourceFade.InsertKeyFrame(1.0f, 0.0f);

            OverlayCompositionAnimator.SetOpacityForced(destVisual, 0.0f);
            OverlayCompositionAnimator.SetOpacityForced(sourceVisual, 1.0f);
            destVisual.StartAnimation("Opacity", destFade);
            sourceVisual.StartAnimation("Opacity", sourceFade);
        }
    }

    /// <summary>
    /// Creates the visual rendered inside the flying shuttle during a snapshot-mode hero flight.
    /// Override to customize or replace the default cross-faded snapshot content.
    /// </summary>
    protected virtual Control BuildShuttleVisual(
        Hero? sourceHero,
        Hero destinationHero,
        RenderTargetBitmap? snapshot) =>
        BuildDefaultShuttleVisual(snapshot);

    private Control BuildDefaultShuttleVisual(RenderTargetBitmap? snapshot)
    {
        Panel container = new();
        Image? sourceImage = null;
        Image? destImage = null;

        if (snapshot is not null)
        {
            sourceImage = new Image
            {
                Source = snapshot,
                Stretch = Stretch.Fill,
            };
            RenderOptions.SetBitmapInterpolationMode(sourceImage, BitmapInterpolationMode.MediumQuality);
            container.Children.Add(sourceImage);
        }

        if (_flightDestSnapshot is not null)
        {
            destImage = new Image
            {
                Source = _flightDestSnapshot,
                Stretch = Stretch.Fill,
                // Match the initial compositor fade value (0.0) when cross-fading with sourceImage so
                // Visual.SynchronizeCompositionProperties does not overwrite CompositionVisual.Opacity
                // and cancel the GPU fade-in animation during the shuttle's first layout pass.
                Opacity = sourceImage is not null ? 0.0 : 1.0,
            };
            RenderOptions.SetBitmapInterpolationMode(destImage, BitmapInterpolationMode.MediumQuality);
            container.Children.Add(destImage);
        }

        _flightSourceImage = sourceImage;
        _flightDestImage = destImage;
        return container;
    }

    /// <summary>
    /// Interpolates the shuttle bounding rectangle between <paramref name="from"/> and <paramref name="to"/>
    /// at the eased progress <paramref name="progress"/>.
    /// </summary>
    protected virtual Rect InterpolateRect(
        Rect from,
        Rect to,
        double progress,
        HeroFlightMode mode,
        double arcHeight) =>
        InterpolateRectCore(from, to, progress, mode, arcHeight);

    private static Border WrapShuttleVisual(
        Control shuttleContent,
        Rect destinationBounds,
        CornerRadius destinationCornerRadius)
    {
        double baseWidth = Math.Max(1.0, destinationBounds.Width);
        double baseHeight = Math.Max(1.0, destinationBounds.Height);

        Border shuttle = new()
        {
            Width = baseWidth,
            Height = baseHeight,
            CornerRadius = destinationCornerRadius,
            ClipToBounds = true,
            IsHitTestVisible = false,
            RenderTransformOrigin = RelativePoint.TopLeft,
            Child = shuttleContent,
        };
        Canvas.SetLeft(shuttle, 0);
        Canvas.SetTop(shuttle, 0);
        return shuttle;
    }

    private void RequestNextFrame()
    {
        if (_animationFrameRequested)
        {
            return;
        }

        bool hasUiDrivenFlight = false;
        foreach (ActiveFlight flight in _activeFlights.Values)
        {
            if (flight.NeedsUiFrameLoop)
            {
                hasUiDrivenFlight = true;
                break;
            }
        }

        if (!hasUiDrivenFlight)
        {
            return;
        }

        TopLevel? topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is null)
        {
            CancelAllFlights();
            return;
        }

        _animationFrameRequested = true;
        topLevel.RequestAnimationFrame(OnAnimationFrame);
    }

    private void OnAnimationFrame(TimeSpan _)
    {
        _animationFrameRequested = false;
        if (_activeFlights.Count == 0)
        {
            return;
        }

        long now = Stopwatch.GetTimestamp();
        List<ActiveFlight>? completed = null;

        foreach (ActiveFlight flight in _activeFlights.Values)
        {
            if (!flight.NeedsUiFrameLoop)
            {
                continue;
            }

            double elapsedMs = (now - flight.StartTimestamp) * 1000.0 / Stopwatch.Frequency;
            double durationMs = Math.Max(1.0, flight.Duration.TotalMilliseconds);
            double rawT = Math.Clamp(elapsedMs / durationMs, 0.0, 1.0);
            double easedT = flight.Easing.Ease(rawT);

            Rect rect = InterpolateRect(flight.SourceBounds, flight.DestinationBounds, easedT, flight.FlightMode, flight.ArcHeight);
            CornerRadius cornerRadius = InterpolateCornerRadius(flight.SourceCornerRadius, flight.DestinationCornerRadius, easedT);

            double baseWidth = Math.Max(1.0, flight.ShuttleBaseSize.Width);
            double baseHeight = Math.Max(1.0, flight.ShuttleBaseSize.Height);
            double scaleX = Math.Max(0.01, rect.Width / baseWidth);
            double scaleY = Math.Max(0.01, rect.Height / baseHeight);

            if (flight.ShuttleVisual is null)
            {
                if (flight.FallbackScale is not null)
                {
                    flight.FallbackScale.ScaleX = scaleX;
                    flight.FallbackScale.ScaleY = scaleY;
                }

                if (flight.FallbackTranslate is not null)
                {
                    flight.FallbackTranslate.X = rect.X;
                    flight.FallbackTranslate.Y = rect.Y;
                }

                if (flight.SourceImage is not null && flight.DestImage is not null)
                {
                    flight.SourceImage.Opacity = Math.Clamp((1.0 - easedT) * 2.0, 0.0, 1.0);
                    flight.DestImage.Opacity = Math.Clamp(easedT * 2.0, 0.0, 1.0);
                }
            }

            if (flight.ShuttleBorder is not null)
            {
                flight.ShuttleBorder.CornerRadius = ScaleCornerRadiusForShuttle(cornerRadius, scaleX, scaleY);
            }

            if (rawT >= 1.0)
            {
                completed ??= [];
                completed.Add(flight);
            }
        }

        if (completed is not null)
        {
            foreach (ActiveFlight flight in completed)
            {
                CompleteFlight(flight, allowDeferredDirectReset: true, isCancelled: false);
            }
        }

        RequestNextFrame();
    }

    private void CompleteFlight(ActiveFlight flight, bool allowDeferredDirectReset = true, bool isCancelled = false)
    {
        if (!_activeFlights.Remove(flight.Tag))
        {
            return;
        }

        SetAndRaise(ActiveFlightCountProperty, ref _activeFlightCount, _activeFlights.Count);
        PseudoClasses.Set(":animating", _activeFlights.Count > 0);

        bool deferDirectTransformReset = allowDeferredDirectReset &&
            flight.CoordinatedSession is { IsCompleted: false } &&
            flight.DirectAnimatedParticipant is not null;

        flight.StopAnimations(deferDirectTransformReset);
        if (deferDirectTransformReset)
        {
            flight.DirectAnimatedParticipant!.DeferDirectTransformReset(
                flight.ShuttleVisual,
                flight.SavedDirectTransform);
        }

        if (flight.ShuttleBorder is not null)
        {
            _overlayLayer?.Children.Remove(flight.ShuttleBorder);
        }

        if (flight.HidDestination)
        {
            flight.DestinationParticipant.EndFlightPlaceholderHide();
        }

        if (flight.HidSourcePeer)
        {
            flight.SourcePeer?.EndFlightPlaceholderHide();
        }

        flight.DisposeSnapshots();

        HeroFlightCompleted?.Invoke(
            this,
            new HeroFlightEventArgs(
                flight.Tag,
                flight.SourceBounds,
                flight.DestinationBounds,
                flight.Duration,
                flight.FlightMode,
                flight.ShuttleMode,
                isCancelled));
    }

    internal static Rect InterpolateRect(Rect from, Rect to, double t, HeroFlightMode mode) =>
        InterpolateRectCore(from, to, t, mode, double.NaN);

    private static Rect InterpolateRectCore(Rect from, Rect to, double t, HeroFlightMode mode, double arcHeight)
    {
        double width = Math.Max(0.0, Lerp(from.Width, to.Width, t));
        double height = Math.Max(0.0, Lerp(from.Height, to.Height, t));

        if (mode == HeroFlightMode.Linear)
        {
            double x = Lerp(from.X, to.X, t);
            double y = Lerp(from.Y, to.Y, t);
            return new Rect(x, y, width, height);
        }

        Point c0 = from.Center;
        Point c1 = to.Center;
        double dx = c1.X - c0.X;
        double dy = c1.Y - c0.Y;
        double distance = Math.Sqrt((dx * dx) + (dy * dy));

        Point center;
        if (distance < 1.0)
        {
            center = new Point(Lerp(c0.X, c1.X, t), Lerp(c0.Y, c1.Y, t));
        }
        else
        {
            double nx = -dy / distance;
            double ny = dx / distance;
            // Keep arc curving consistently outward/downward for a natural Material-like trajectory.
            if (ny < 0)
            {
                nx = -nx;
                ny = -ny;
            }

            double bulge = double.IsFinite(arcHeight) && arcHeight >= 0
                ? arcHeight
                : Math.Min(distance * 0.18, 64.0);
            Point control = new(
                ((c0.X + c1.X) * 0.5) + (nx * bulge),
                ((c0.Y + c1.Y) * 0.5) + (ny * bulge));

            double oneMinusT = 1.0 - t;
            center = new Point(
                (oneMinusT * oneMinusT * c0.X) + (2.0 * oneMinusT * t * control.X) + (t * t * c1.X),
                (oneMinusT * oneMinusT * c0.Y) + (2.0 * oneMinusT * t * control.Y) + (t * t * c1.Y));
        }

        return new Rect(center.X - (width * 0.5), center.Y - (height * 0.5), width, height);
    }

    internal static CornerRadius InterpolateCornerRadius(CornerRadius from, CornerRadius to, double t) =>
        new(
            Math.Max(0.0, Lerp(from.TopLeft, to.TopLeft, t)),
            Math.Max(0.0, Lerp(from.TopRight, to.TopRight, t)),
            Math.Max(0.0, Lerp(from.BottomRight, to.BottomRight, t)),
            Math.Max(0.0, Lerp(from.BottomLeft, to.BottomLeft, t)));

    internal static Rect EvaluateFlightRect(Rect from, Rect to, double rawT, HeroFlightMode mode, Easing? easing) =>
        InterpolateRect(from, to, (easing ?? DefaultEasing).Ease(Math.Clamp(rawT, 0.0, 1.0)), mode);

    private static CornerRadius ScaleCornerRadiusForShuttle(CornerRadius target, double scaleX, double scaleY)
    {
        double avgScale = Math.Max(0.05, (scaleX + scaleY) * 0.5);
        return new CornerRadius(
            target.TopLeft / avgScale,
            target.TopRight / avgScale,
            target.BottomRight / avgScale,
            target.BottomLeft / avgScale);
    }

    private static double Lerp(double a, double b, double t) => a + ((b - a) * t);

    private RenderTargetBitmap? CaptureSnapshot(Control? visual, Size size, double renderScaling)
    {
        if (visual is null || size.Width < 1 || size.Height < 1)
        {
            return null;
        }

        Visual? renderTarget = visual;
        if (!visual.IsVisible)
        {
            renderTarget = visual.GetVisualChildren().FirstOrDefault(child =>
                child.IsVisible && child.Bounds.Width >= 1 && child.Bounds.Height >= 1);
            if (renderTarget is null)
            {
                return null;
            }
        }

        double scale = double.IsFinite(renderScaling) && renderScaling > 0 ? renderScaling : 1.0;
        double maxDimension = MaxSnapshotSize;
        if (maxDimension > 0)
        {
            double longestEdge = Math.Max(size.Width, size.Height) * scale;
            if (longestEdge > maxDimension)
            {
                scale *= maxDimension / longestEdge;
            }
        }

        int maxPixels = maxDimension > 0 ? Math.Max(1, (int)Math.Floor(maxDimension)) : int.MaxValue;
        int pixelWidth = Math.Clamp((int)Math.Ceiling(size.Width * scale), 1, maxPixels);
        int pixelHeight = Math.Clamp((int)Math.Ceiling(size.Height * scale), 1, maxPixels);

        try
        {
            SnapshotCaptureCount++;
            PixelSize pixelSize = new(pixelWidth, pixelHeight);
            LastSnapshotPixelSize = pixelSize;
            RenderTargetBitmap bitmap = new(pixelSize, new Vector(96 * scale, 96 * scale));
            bitmap.Render(renderTarget);
            return bitmap;
        }
        catch
        {
            return null;
        }
    }

    private sealed record PendingArrival(IHeroParticipant Participant, object Tag, int RetryCount, bool HasPendingHide);

    private sealed class DepartureRecord : IDisposable
    {
        private readonly WeakReference<IHeroParticipant>? _sourceParticipantRef;
        private bool _ownershipTransferred;

        public DepartureRecord(
            object tag,
            Rect boundsInHost,
            CornerRadius cornerRadius,
            double renderScaling,
            IHeroParticipant? sourceParticipant,
            object? dataContext,
            IDataTemplate? shuttleTemplate,
            RenderTargetBitmap? snapshot)
        {
            Tag = tag;
            BoundsInHost = boundsInHost;
            CornerRadius = cornerRadius;
            RenderScaling = renderScaling;
            _sourceParticipantRef = sourceParticipant is null ? null : new WeakReference<IHeroParticipant>(sourceParticipant);
            DataContext = dataContext;
            ShuttleTemplate = shuttleTemplate;
            Snapshot = snapshot;
        }

        public object Tag { get; }

        public Rect BoundsInHost { get; }

        public CornerRadius CornerRadius { get; }

        public double RenderScaling { get; }

        public IHeroParticipant? SourceParticipant =>
            _sourceParticipantRef is not null && _sourceParticipantRef.TryGetTarget(out IHeroParticipant? participant)
                ? participant
                : null;

        public object? DataContext { get; }

        public IDataTemplate? ShuttleTemplate { get; }

        public RenderTargetBitmap? Snapshot { get; }

        public IDisposable? ExpirySchedule { get; set; }

        public void StopExpiry()
        {
            ExpirySchedule?.Dispose();
            ExpirySchedule = null;
        }

        public RenderTargetBitmap? TakeSnapshot()
        {
            _ownershipTransferred = true;
            return Snapshot;
        }

        public void Dispose()
        {
            StopExpiry();
            if (!_ownershipTransferred)
            {
                Snapshot?.Dispose();
            }
        }
    }

    private sealed class ActiveFlight
    {
        private readonly HeroHost _owner;
        private readonly RenderTargetBitmap? _sourceSnapshot;
        private readonly RenderTargetBitmap? _destSnapshot;

        public ActiveFlight(
            HeroHost owner,
            object tag,
            Rect sourceBounds,
            Rect destinationBounds,
            CornerRadius sourceCornerRadius,
            CornerRadius destinationCornerRadius,
            TimeSpan duration,
            HeroFlightMode flightMode,
            HeroShuttleMode shuttleMode,
            double arcHeight,
            Easing easing,
            long startTimestamp,
            Border? shuttleBorder,
            CompositionVisual? shuttleVisual,
            CompositionVisual? sourceVisual,
            CompositionVisual? destVisual,
            ScaleTransform? fallbackScale,
            TranslateTransform? fallbackTranslate,
            Image? sourceImage,
            Image? destImage,
            RenderTargetBitmap? sourceSnapshot,
            RenderTargetBitmap? destSnapshot,
            IHeroParticipant destinationParticipant,
            IHeroParticipant? sourcePeer,
            bool hidDestination,
            bool hidSourcePeer,
            IHeroParticipant? directAnimatedParticipant,
            SavedCompositionTransform savedDirectTransform,
            HeroDepartureSession? coordinatedSession,
            bool needsUiFrameLoop)
        {
            _owner = owner;
            Tag = tag;
            SourceBounds = sourceBounds;
            DestinationBounds = destinationBounds;
            ShuttleBaseSize = new Size(Math.Max(1.0, destinationBounds.Width), Math.Max(1.0, destinationBounds.Height));
            SourceCornerRadius = sourceCornerRadius;
            DestinationCornerRadius = destinationCornerRadius;
            Duration = duration;
            FlightMode = flightMode;
            ShuttleMode = shuttleMode;
            ArcHeight = arcHeight;
            Easing = easing;
            StartTimestamp = startTimestamp;
            ShuttleBorder = shuttleBorder;
            ShuttleVisual = shuttleVisual;
            SourceVisual = sourceVisual;
            DestVisual = destVisual;
            FallbackScale = fallbackScale;
            FallbackTranslate = fallbackTranslate;
            SourceImage = sourceImage;
            DestImage = destImage;
            _sourceSnapshot = sourceSnapshot;
            _destSnapshot = destSnapshot;
            DestinationParticipant = destinationParticipant;
            SourcePeer = sourcePeer;
            HidDestination = hidDestination;
            HidSourcePeer = hidSourcePeer;
            DirectAnimatedParticipant = directAnimatedParticipant;
            SavedDirectTransform = savedDirectTransform;
            CoordinatedSession = coordinatedSession;
            NeedsUiFrameLoop = needsUiFrameLoop;
        }

        public object Tag { get; }

        public Rect SourceBounds { get; }

        public Rect DestinationBounds { get; }

        public Size ShuttleBaseSize { get; }

        public CornerRadius SourceCornerRadius { get; }

        public CornerRadius DestinationCornerRadius { get; }

        public TimeSpan Duration { get; }

        public HeroFlightMode FlightMode { get; }

        public HeroShuttleMode ShuttleMode { get; }

        public double ArcHeight { get; }

        public Easing Easing { get; }

        public long StartTimestamp { get; }

        public Border? ShuttleBorder { get; }

        public CompositionVisual? ShuttleVisual { get; }

        public CompositionVisual? SourceVisual { get; }

        public CompositionVisual? DestVisual { get; }

        public ScaleTransform? FallbackScale { get; }

        public TranslateTransform? FallbackTranslate { get; }

        public Image? SourceImage { get; }

        public Image? DestImage { get; }

        public IHeroParticipant DestinationParticipant { get; }

        public IHeroParticipant? SourcePeer { get; }

        public bool HidDestination { get; }

        public bool HidSourcePeer { get; }

        public IHeroParticipant? DirectAnimatedParticipant { get; }

        public SavedCompositionTransform SavedDirectTransform { get; }

        public HeroDepartureSession? CoordinatedSession { get; }

        public bool NeedsUiFrameLoop { get; }

        public IDisposable? CompletionSchedule { get; set; }

        public (Rect Bounds, CornerRadius CornerRadius) EvaluateCurrentState(long timestamp)
        {
            double elapsedMs = (timestamp - StartTimestamp) * 1000.0 / Stopwatch.Frequency;
            double durationMs = Math.Max(1.0, Duration.TotalMilliseconds);
            double rawT = Math.Clamp(elapsedMs / durationMs, 0.0, 1.0);
            double easedT = Easing.Ease(rawT);
            return (
                _owner.InterpolateRect(SourceBounds, DestinationBounds, easedT, FlightMode, ArcHeight),
                InterpolateCornerRadius(SourceCornerRadius, DestinationCornerRadius, easedT));
        }

        public void StopAnimations(bool deferDirectTransformReset = false)
        {
            CompletionSchedule?.Dispose();
            CompletionSchedule = null;
            ShuttleVisual?.StopAnimation("Translation");
            ShuttleVisual?.StopAnimation("Scale");
            SourceVisual?.StopAnimation("Opacity");
            DestVisual?.StopAnimation("Opacity");

            if (DirectAnimatedParticipant is not null)
            {
                DirectAnimatedParticipant.IsDirectFlightActive = false;
                if (!deferDirectTransformReset && ShuttleVisual is not null)
                {
                    HeroParticipantHelpers.RestoreCompositionTransform(ShuttleVisual, SavedDirectTransform);
                }
            }
        }

        public void DisposeSnapshots()
        {
            if (SourceImage is not null)
            {
                SourceImage.Source = null;
            }

            if (DestImage is not null)
            {
                DestImage.Source = null;
            }

            _sourceSnapshot?.Dispose();
            _destSnapshot?.Dispose();
        }
    }
}
