using System.Diagnostics;
using System.Windows.Input;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Aviora.Controls.Internal;
using Aviora.Controls.Presentation;
using Aviora.Presentation.Toasts;

namespace Aviora.Controls;

/// <summary>Hosts page content and presents concurrent global toast notifications above it.</summary>
[TemplatePart(TopLeftPartName, typeof(StackPanel))]
[TemplatePart(TopCenterPartName, typeof(StackPanel))]
[TemplatePart(TopRightPartName, typeof(StackPanel))]
[TemplatePart(BottomLeftPartName, typeof(StackPanel))]
[TemplatePart(BottomCenterPartName, typeof(StackPanel))]
[TemplatePart(BottomRightPartName, typeof(StackPanel))]
public class ToastHost : ContentControl, IToastHost
{
    /// <summary>The default identifier used to match service requests to a host.</summary>
    public const string DefaultHostId = ToastHosts.DefaultId;
    internal const string TopLeftPartName = "PART_TopLeftToasts";
    internal const string TopCenterPartName = "PART_TopCenterToasts";
    internal const string TopRightPartName = "PART_TopRightToasts";
    internal const string BottomLeftPartName = "PART_BottomLeftToasts";
    internal const string BottomCenterPartName = "PART_BottomCenterToasts";
    internal const string BottomRightPartName = "PART_BottomRightToasts";

    /// <summary>Defines the <see cref="Service"/> property.</summary>
    public static readonly StyledProperty<IToastHostService?> ServiceProperty =
        AvaloniaProperty.Register<ToastHost, IToastHostService?>(nameof(Service));

    /// <summary>Defines the <see cref="HostId"/> property.</summary>
    public static readonly StyledProperty<string> HostIdProperty =
        AvaloniaProperty.Register<ToastHost, string>(
            nameof(HostId),
            DefaultHostId,
            validate: value => !string.IsNullOrWhiteSpace(value));

    /// <summary>Defines the <see cref="Placement"/> property.</summary>
    public static readonly StyledProperty<ToastPlacement> PlacementProperty =
        AvaloniaProperty.Register<ToastHost, ToastPlacement>(nameof(Placement), ToastPlacement.TopRight);

    /// <summary>Defines the <see cref="DefaultDuration"/> property.</summary>
    public static readonly StyledProperty<TimeSpan> DefaultDurationProperty =
        AvaloniaProperty.Register<ToastHost, TimeSpan>(
            nameof(DefaultDuration),
            TimeSpan.FromSeconds(4),
            validate: IsValidDuration);

    /// <summary>Defines the <see cref="MaxVisible"/> property.</summary>
    public static readonly StyledProperty<int> MaxVisibleProperty =
        AvaloniaProperty.Register<ToastHost, int>(nameof(MaxVisible), 0, validate: value => value >= 0);

    /// <summary>Defines the <see cref="IsDismissible"/> property.</summary>
    public static readonly StyledProperty<bool> IsDismissibleProperty =
        AvaloniaProperty.Register<ToastHost, bool>(nameof(IsDismissible), true);

    /// <summary>Defines the <see cref="IsClickDismissEnabled"/> property.</summary>
    public static readonly StyledProperty<bool> IsClickDismissEnabledProperty =
        AvaloniaProperty.Register<ToastHost, bool>(nameof(IsClickDismissEnabled), true);

    /// <summary>Defines the <see cref="PauseOnPointerOver"/> property.</summary>
    public static readonly StyledProperty<bool> PauseOnPointerOverProperty =
        AvaloniaProperty.Register<ToastHost, bool>(nameof(PauseOnPointerOver), true);

    /// <summary>Defines the <see cref="IsAnimationEnabled"/> property.</summary>
    public static readonly StyledProperty<bool> IsAnimationEnabledProperty =
        AvaloniaProperty.Register<ToastHost, bool>(nameof(IsAnimationEnabled), true);

    /// <summary>Defines the <see cref="EntryAnimationDuration"/> property.</summary>
    public static readonly StyledProperty<TimeSpan> EntryAnimationDurationProperty =
        AvaloniaProperty.Register<ToastHost, TimeSpan>(
            nameof(EntryAnimationDuration),
            TimeSpan.FromMilliseconds(220),
            validate: value => value >= TimeSpan.Zero);

    /// <summary>Provides compatibility for the former <c>AnimationDuration</c> styled property.</summary>
    [Obsolete("Use EntryAnimationDurationProperty instead.")]
    public static readonly StyledProperty<TimeSpan> AnimationDurationProperty = EntryAnimationDurationProperty;

    /// <summary>Defines the <see cref="ExitAnimationDuration"/> property.</summary>
    public static readonly StyledProperty<TimeSpan> ExitAnimationDurationProperty =
        AvaloniaProperty.Register<ToastHost, TimeSpan>(
            nameof(ExitAnimationDuration),
            TimeSpan.FromMilliseconds(150),
            validate: value => value >= TimeSpan.Zero);

    /// <summary>Defines the <see cref="ReflowAnimationDuration"/> property.</summary>
    public static readonly StyledProperty<TimeSpan> ReflowAnimationDurationProperty =
        AvaloniaProperty.Register<ToastHost, TimeSpan>(
            nameof(ReflowAnimationDuration),
            TimeSpan.FromMilliseconds(180),
            validate: value => value >= TimeSpan.Zero);

    /// <summary>Defines the <see cref="EntryAnimationEasing"/> property.</summary>
    public static readonly StyledProperty<Easing> EntryAnimationEasingProperty =
        AvaloniaProperty.Register<ToastHost, Easing>(nameof(EntryAnimationEasing), new SineEaseOut());

    /// <summary>Provides compatibility for the former <c>EntryEasing</c> styled property.</summary>
    [Obsolete("Use EntryAnimationEasingProperty instead.")]
    public static readonly StyledProperty<Easing> EntryEasingProperty = EntryAnimationEasingProperty;

    /// <summary>Defines the <see cref="ExitAnimationEasing"/> property.</summary>
    public static readonly StyledProperty<Easing> ExitAnimationEasingProperty =
        AvaloniaProperty.Register<ToastHost, Easing>(nameof(ExitAnimationEasing), new SineEaseIn());

    /// <summary>Provides compatibility for the former <c>ExitEasing</c> styled property.</summary>
    [Obsolete("Use ExitAnimationEasingProperty instead.")]
    public static readonly StyledProperty<Easing> ExitEasingProperty = ExitAnimationEasingProperty;

    /// <summary>Defines the <see cref="SlideDistance"/> property.</summary>
    public static readonly StyledProperty<double> SlideDistanceProperty =
        AvaloniaProperty.Register<ToastHost, double>(nameof(SlideDistance), 12, validate: value => value >= 0);

    /// <summary>Defines the <see cref="ToastSpacing"/> property.</summary>
    public static readonly StyledProperty<double> ToastSpacingProperty =
        AvaloniaProperty.Register<ToastHost, double>(nameof(ToastSpacing), 8, validate: value => value >= 0);

    /// <summary>Defines the <see cref="ToastMargin"/> property.</summary>
    public static readonly StyledProperty<Thickness> ToastMarginProperty =
        AvaloniaProperty.Register<ToastHost, Thickness>(nameof(ToastMargin), new Thickness(16));

    /// <summary>Defines the <see cref="ToastTemplate"/> property.</summary>
    public static readonly StyledProperty<IDataTemplate?> ToastTemplateProperty =
        AvaloniaProperty.Register<ToastHost, IDataTemplate?>(nameof(ToastTemplate));

    /// <summary>Defines the <see cref="ToastTheme"/> property.</summary>
    public static readonly StyledProperty<ControlTheme?> ToastThemeProperty =
        AvaloniaProperty.Register<ToastHost, ControlTheme?>(nameof(ToastTheme));

    /// <summary>Defines the read-only <see cref="ActiveCount"/> property.</summary>
    public static readonly DirectProperty<ToastHost, int> ActiveCountProperty =
        AvaloniaProperty.RegisterDirect<ToastHost, int>(nameof(ActiveCount), host => host.ActiveCount);

    private readonly List<ToastEntry> _activeEntries = [];
    private readonly List<ToastPresentation> _waiting = [];
    private StackPanel? _topLeft;
    private StackPanel? _topCenter;
    private StackPanel? _topRight;
    private StackPanel? _bottomLeft;
    private StackPanel? _bottomCenter;
    private StackPanel? _bottomRight;
    private DispatcherTimer? _lifetimeTimer;
    private IToastHostService? _attachedService;
    private string? _attachedHostId;
    private int _activeCount;

    static ToastHost()
    {
        ServiceProperty.Changed.AddClassHandler<ToastHost>((host, _) => host.UpdateServiceRegistration());
        HostIdProperty.Changed.AddClassHandler<ToastHost>((host, _) => host.UpdateServiceRegistration());
        MaxVisibleProperty.Changed.AddClassHandler<ToastHost>((host, _) => host.PromoteWaiting());
        ToastSpacingProperty.Changed.AddClassHandler<ToastHost>((host, _) => host.ApplyPanelSpacing());
        ToastTemplateProperty.Changed.AddClassHandler<ToastHost>((host, _) => host.UpdateActiveVisuals());
        ToastThemeProperty.Changed.AddClassHandler<ToastHost>((host, _) => host.UpdateActiveVisuals());
    }

    /// <summary>Gets or sets the service whose requests this host presents.</summary>
    public IToastHostService? Service { get => GetValue(ServiceProperty); set => SetValue(ServiceProperty, value); }

    /// <summary>Gets or sets the identifier used to route toast requests.</summary>
    public string HostId { get => GetValue(HostIdProperty); set => SetValue(HostIdProperty, value); }

    /// <summary>Gets or sets the default placement for requests without an override.</summary>
    public ToastPlacement Placement { get => GetValue(PlacementProperty); set => SetValue(PlacementProperty, value); }

    /// <summary>Gets or sets the default display duration. Use <see cref="Timeout.InfiniteTimeSpan"/> for persistent toasts.</summary>
    public TimeSpan DefaultDuration { get => GetValue(DefaultDurationProperty); set => SetValue(DefaultDurationProperty, value); }

    /// <summary>Gets or sets the maximum number of visible notifications. Use zero for no limit.</summary>
    public int MaxVisible { get => GetValue(MaxVisibleProperty); set => SetValue(MaxVisibleProperty, value); }

    /// <summary>Gets or sets whether notifications are user-dismissible by default.</summary>
    public bool IsDismissible { get => GetValue(IsDismissibleProperty); set => SetValue(IsDismissibleProperty, value); }

    /// <summary>Gets or sets whether clicking non-interactive notification content dismisses it by default.</summary>
    public bool IsClickDismissEnabled
    {
        get => GetValue(IsClickDismissEnabledProperty);
        set => SetValue(IsClickDismissEnabledProperty, value);
    }

    /// <summary>Gets or sets whether the timeout pauses while the pointer is over a toast.</summary>
    public bool PauseOnPointerOver
    {
        get => GetValue(PauseOnPointerOverProperty);
        set => SetValue(PauseOnPointerOverProperty, value);
    }

    /// <summary>Gets or sets whether entry and exit transitions are enabled.</summary>
    public bool IsAnimationEnabled
    {
        get => GetValue(IsAnimationEnabledProperty);
        set => SetValue(IsAnimationEnabledProperty, value);
    }

    /// <summary>Gets or sets the entry transition duration.</summary>
    public TimeSpan EntryAnimationDuration
    {
        get => GetValue(EntryAnimationDurationProperty);
        set => SetValue(EntryAnimationDurationProperty, value);
    }

    /// <summary>Gets or sets the entry transition duration.</summary>
    [Obsolete("Use EntryAnimationDuration instead.")]
    public TimeSpan AnimationDuration
    {
        get => EntryAnimationDuration;
        set => EntryAnimationDuration = value;
    }

    /// <summary>Gets or sets the exit transition duration.</summary>
    public TimeSpan ExitAnimationDuration
    {
        get => GetValue(ExitAnimationDurationProperty);
        set => SetValue(ExitAnimationDurationProperty, value);
    }

    /// <summary>Gets or sets the duration used when remaining notifications move into their new positions.</summary>
    public TimeSpan ReflowAnimationDuration
    {
        get => GetValue(ReflowAnimationDurationProperty);
        set => SetValue(ReflowAnimationDurationProperty, value);
    }

    /// <summary>Gets or sets the easing used when a toast enters.</summary>
    public Easing EntryAnimationEasing { get => GetValue(EntryAnimationEasingProperty); set => SetValue(EntryAnimationEasingProperty, value); }

    /// <summary>Gets or sets the easing used when a toast enters.</summary>
    [Obsolete("Use EntryAnimationEasing instead.")]
    public Easing EntryEasing { get => EntryAnimationEasing; set => EntryAnimationEasing = value; }

    /// <summary>Gets or sets the easing used when a toast exits.</summary>
    public Easing ExitAnimationEasing { get => GetValue(ExitAnimationEasingProperty); set => SetValue(ExitAnimationEasingProperty, value); }

    /// <summary>Gets or sets the easing used when a toast exits.</summary>
    [Obsolete("Use ExitAnimationEasing instead.")]
    public Easing ExitEasing { get => ExitAnimationEasing; set => ExitAnimationEasing = value; }

    /// <summary>Gets or sets the entry and exit translation distance.</summary>
    public double SlideDistance { get => GetValue(SlideDistanceProperty); set => SetValue(SlideDistanceProperty, value); }

    /// <summary>Gets or sets the spacing between visible notifications.</summary>
    public double ToastSpacing { get => GetValue(ToastSpacingProperty); set => SetValue(ToastSpacingProperty, value); }

    /// <summary>Gets or sets the inset from the host edges.</summary>
    public Thickness ToastMargin { get => GetValue(ToastMarginProperty); set => SetValue(ToastMarginProperty, value); }

    /// <summary>Gets or sets the content template applied to generated toast controls.</summary>
    public IDataTemplate? ToastTemplate
    {
        get => GetValue(ToastTemplateProperty);
        set => SetValue(ToastTemplateProperty, value);
    }

    /// <summary>Gets or sets the control theme applied to generated toast controls.</summary>
    public ControlTheme? ToastTheme { get => GetValue(ToastThemeProperty); set => SetValue(ToastThemeProperty, value); }

    /// <summary>Gets the number of currently visible notifications.</summary>
    public int ActiveCount
    {
        get => _activeCount;
        private set => SetAndRaise(ActiveCountProperty, ref _activeCount, value);
    }

    /// <summary>Occurs after a toast is added to the visual tree.</summary>
    public event EventHandler<ToastOpenedEventArgs>? ToastOpened;

    /// <summary>Occurs after a toast is removed from the visual tree.</summary>
    public event EventHandler<ToastClosedEventArgs>? ToastClosed;

    internal IReadOnlyList<Toast> ActiveToasts => _activeEntries.Select(entry => entry.Control).ToArray();

    internal int WaitingCount => _waiting.Count;

    internal bool IsLifetimeTimerRunning => _lifetimeTimer?.IsEnabled == true;

    /// <inheritdoc />
    public void Present(ToastPresentation presentation)
    {
        ArgumentNullException.ThrowIfNull(presentation);
        if (_activeEntries.Any(entry => entry.Presentation.Id == presentation.Id) ||
            _waiting.Any(candidate => candidate.Id == presentation.Id))
        {
            return;
        }

        _waiting.Add(presentation);
        PromoteWaiting();
    }

    /// <inheritdoc />
    public bool Dismiss(Guid id, ToastDismissReason reason)
    {
        ToastEntry? active = _activeEntries.FirstOrDefault(entry => entry.Presentation.Id == id);
        if (active is not null)
        {
            if (!active.IsClosing)
            {
                BeginDismiss(active, reason);
            }

            return true;
        }

        int waitingIndex = _waiting.FindIndex(presentation => presentation.Id == id);
        if (waitingIndex < 0)
        {
            return false;
        }

        ToastPresentation waiting = _waiting[waitingIndex];
        _waiting.RemoveAt(waitingIndex);
        _attachedService?.Complete(this, _attachedHostId ?? HostId, waiting.Id, reason);
        ToastClosed?.Invoke(this, new ToastClosedEventArgs(waiting.Id, waiting.Request, reason));
        return true;
    }

    /// <inheritdoc />
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        ClearPanelChildren();
        base.OnApplyTemplate(e);
        _topLeft = e.NameScope.Find<StackPanel>(TopLeftPartName);
        _topCenter = e.NameScope.Find<StackPanel>(TopCenterPartName);
        _topRight = e.NameScope.Find<StackPanel>(TopRightPartName);
        _bottomLeft = e.NameScope.Find<StackPanel>(BottomLeftPartName);
        _bottomCenter = e.NameScope.Find<StackPanel>(BottomCenterPartName);
        _bottomRight = e.NameScope.Find<StackPanel>(BottomRightPartName);
        ApplyPanelSpacing();

        foreach (ToastEntry entry in _activeEntries)
        {
            AddToPanel(entry);
        }

        PromoteWaiting();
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
        IToastHostService? attachedService = _attachedService;
        string? attachedHostId = _attachedHostId;
        _attachedService = null;
        _attachedHostId = null;

        if (attachedService is not null && attachedHostId is not null)
        {
            attachedService.Detach(this, attachedHostId);
        }

        ResetPresentations();
        DisposeLifetimeTimer();
        base.OnDetachedFromVisualTree(e);
    }

    private static bool IsValidDuration(TimeSpan value) =>
        value == Timeout.InfiniteTimeSpan || value > TimeSpan.Zero;

    private void PromoteWaiting()
    {
        while ((MaxVisible == 0 || _activeEntries.Count < MaxVisible) && _waiting.Count > 0)
        {
            ToastPresentation presentation = _waiting[0];
            ToastPlacement placement = presentation.Request.Placement ?? Placement;
            if (GetPanel(placement) is null)
            {
                return;
            }

            _waiting.RemoveAt(0);
            ShowPresentation(presentation, placement);
        }
    }

    private void ShowPresentation(ToastPresentation presentation, ToastPlacement placement)
    {
        ICommand? actionCommand = presentation.Request.ActionCommand is null
            ? null
            : new ToastActionCommand(
                presentation.Request.ActionCommand,
                presentation.Request.ActionCommandParameter,
                () =>
                {
                    if (presentation.Request.DismissOnAction)
                    {
                        RequestDismiss(presentation.Id, ToastDismissReason.Action);
                    }
                });
        var control = new Toast
        {
            Title = presentation.Request.Title,
            Severity = presentation.Request.Severity,
            Placement = placement,
            Content = presentation.Content,
            ContentTemplate = ToastTemplate,
            Theme = ToastTheme,
            HorizontalAlignment = GetToastHorizontalAlignment(placement),
            IsDismissible = presentation.Request.IsDismissible ?? IsDismissible,
            IsClickDismissEnabled = presentation.Request.IsClickDismissEnabled ?? IsClickDismissEnabled,
            ActionText = presentation.Request.ActionText,
            ActionCommand = actionCommand,
            ActionCommandParameter = presentation.Request.ActionCommandParameter,
            Opacity = 0,
        };
        var reflowTransform = new TranslateTransform();
        var transform = new TranslateTransform();
        control.RenderTransform = new TransformGroup
        {
            Children = { reflowTransform, transform },
        };
        control.RenderTransformOrigin = RelativePoint.Center;

        TimeSpan duration = presentation.Request.Duration ?? DefaultDuration;
        TimeSpan entryDuration = GetEntryAnimationDuration();
        var entry = new ToastEntry(presentation, control, transform, reflowTransform, placement, duration);
        control.DismissRequested += OnToastDismissRequested;
        control.PointerEntered += OnToastPointerEntered;
        control.PointerExited += OnToastPointerExited;
        ConfigureReflowTransition(entry);

        if (entryDuration <= TimeSpan.Zero)
        {
            control.Opacity = 1;
            ConfigureTransitions(entry, EntryAnimationEasing, TimeSpan.Zero);
        }
        else
        {
            ApplyOffset(entry);
            entry.IsEntryPending = true;
        }

        Dictionary<ToastEntry, double> previousPositions = CapturePanelPositions(placement);
        _activeEntries.Add(entry);
        AddToPanel(entry);
        AnimateReflowOnInsert(entry, previousPositions);
        ActiveCount = _activeEntries.Count;
        ToastOpened?.Invoke(this, new ToastOpenedEventArgs(presentation.Id, presentation.Request, control));

        if (entryDuration <= TimeSpan.Zero)
        {
            StartLifetime(entry);
            return;
        }

        PresentationFrameScheduler.ScheduleAfterFirstFrame(control, () => StartEntryTransition(entry));
    }

    private void StartEntryTransition(ToastEntry entry)
    {
        if (!entry.IsActive || entry.IsClosing)
        {
            return;
        }

        entry.IsEntryPending = false;
        TimeSpan entryDuration = GetEntryAnimationDuration();
        ConfigureTransitions(entry, EntryAnimationEasing, entryDuration);
        entry.Transform.X = 0;
        entry.Transform.Y = 0;

        if (entryDuration <= TimeSpan.Zero)
        {
            entry.IsEntryAnimating = false;
            entry.IsCompositionOpacityActive = false;
            OverlayCompositionAnimator.StopOpacity(entry.Control, 1.0f);
            entry.Control.Opacity = 1;
            StartLifetime(entry);
            return;
        }

        if (OverlayCompositionAnimator.TryAnimateOpacity(
            entry.Control,
            0.0f,
            1.0f,
            entryDuration,
            EntryAnimationEasing))
        {
            entry.IsCompositionOpacityActive = true;
            entry.OpacityFrom = 0.0f;
            entry.OpacityTo = 1.0f;
            entry.OpacityStartTimestamp = Stopwatch.GetTimestamp();
            entry.OpacityDuration = entryDuration;
            entry.OpacityEasing = EntryAnimationEasing;
        }
        else
        {
            entry.Control.Opacity = 1;
        }

        entry.IsEntryAnimating = true;
        entry.DisposePendingTimer();
        IDisposable? timerHandle = null;
        timerHandle = DispatcherTimer.RunOnce(
            () =>
            {
                if (ReferenceEquals(entry.PendingTimer, timerHandle))
                {
                    entry.PendingTimer = null;
                }

                entry.IsEntryAnimating = false;
                if (entry.IsActive && !entry.IsClosing && entry.IsCompositionOpacityActive)
                {
                    entry.IsCompositionOpacityActive = false;
                    OverlayCompositionAnimator.StopOpacity(entry.Control, 1.0f);
                    OverlayCompositionAnimator.SetOpacityWithoutTransition(entry.Control, 1.0);
                }

                StartLifetime(entry);
            },
            entryDuration,
            DispatcherPriority.Normal);
        entry.PendingTimer = timerHandle;
    }

    private void RequestDismiss(Guid id, ToastDismissReason reason)
    {
        if (_attachedService is null || !_attachedService.RequestDismiss(this, _attachedHostId ?? HostId, id, reason))
        {
            Dismiss(id, reason);
        }
    }

    private void BeginDismiss(ToastEntry entry, ToastDismissReason reason)
    {
        bool wasEntryPending = entry.IsEntryPending;
        entry.IsEntryPending = false;
        entry.IsEntryAnimating = false;
        entry.IsClosing = true;
        entry.DisposePendingTimer();
        StopLifetime(entry, preserveRemaining: false);
        TimeSpan duration = wasEntryPending ? TimeSpan.Zero : GetExitAnimationDuration();
        ConfigureTransitions(entry, ExitAnimationEasing, duration);

        if (duration <= TimeSpan.Zero)
        {
            entry.IsCompositionOpacityActive = false;
            entry.IsCompositionReflowActive = false;
            OverlayCompositionAnimator.StopAll(entry.Control, finalOpacity: 0.0f, finalTranslation: OverlayCompositionAnimator.ZeroVector);
            entry.Control.Opacity = 0;
            ApplyOffset(entry);
            FinishDismiss(entry, reason);
            return;
        }

        float currentOpacity = GetCurrentOpacity(entry);
        double currentReflowY = GetCurrentReflowY(entry);
        if (OverlayCompositionAnimator.HasCompositionVisual(entry.Control))
        {
            (double exitX, double exitY) = GetSlideOffset(entry.Placement);
            Vector3D startTranslation = new(entry.Transform.X, entry.Transform.Y + currentReflowY, 0);
            Vector3D endTranslation = new(exitX, exitY + currentReflowY, 0);
            entry.IsCompositionReflowActive = false;
            OverlayCompositionAnimator.SetTranslateWithoutTransition(entry.Transform, 0, 0);
            OverlayCompositionAnimator.SetTranslateWithoutTransition(entry.ReflowTransform, 0, 0);
            OverlayCompositionAnimator.TryAnimateOpacity(
                entry.Control,
                currentOpacity,
                0.0f,
                duration,
                ExitAnimationEasing);
            OverlayCompositionAnimator.TryAnimateTranslation(
                entry.Control,
                startTranslation,
                endTranslation,
                duration,
                ExitAnimationEasing);
            entry.IsCompositionOpacityActive = true;
            entry.OpacityFrom = currentOpacity;
            entry.OpacityTo = 0.0f;
            entry.OpacityStartTimestamp = Stopwatch.GetTimestamp();
            entry.OpacityDuration = duration;
            entry.OpacityEasing = ExitAnimationEasing;
        }
        else
        {
            entry.Control.Opacity = 0;
            ApplyOffset(entry);
        }

        IDisposable? timerHandle = null;
        timerHandle = DispatcherTimer.RunOnce(
            () =>
            {
                if (ReferenceEquals(entry.PendingTimer, timerHandle))
                {
                    entry.PendingTimer = null;
                }

                FinishDismiss(entry, reason);
            },
            duration,
            DispatcherPriority.Normal);
        entry.PendingTimer = timerHandle;
    }

    private void FinishDismiss(ToastEntry entry, ToastDismissReason reason)
    {
        if (!_activeEntries.Remove(entry))
        {
            return;
        }

        double removedY = entry.Control.Bounds.Position.Y;
        double removedHeight = entry.Control.Bounds.Height;
        Dictionary<ToastEntry, double> previousPositions = CapturePanelPositions(entry.Placement);
        DetachControl(entry);
        AnimateReflowOnRemove(previousPositions, removedY, removedHeight);
        ActiveCount = _activeEntries.Count;
        _attachedService?.Complete(this, _attachedHostId ?? HostId, entry.Presentation.Id, reason);
        ToastClosed?.Invoke(
            this,
            new ToastClosedEventArgs(entry.Presentation.Id, entry.Presentation.Request, reason));
        PromoteWaiting();
    }

    private void StartLifetime(ToastEntry entry)
    {
        if (!entry.IsActive ||
            entry.IsClosing ||
            entry.IsEntryPending ||
            entry.IsEntryAnimating ||
            entry.Remaining == Timeout.InfiniteTimeSpan ||
            entry.IsLifetimeRunning ||
            (PauseOnPointerOver && entry.Control.IsPointerOver))
        {
            return;
        }

        if (entry.Remaining <= TimeSpan.Zero)
        {
            RequestDismiss(entry.Presentation.Id, ToastDismissReason.Timeout);
            return;
        }

        long now = Stopwatch.GetTimestamp();
        entry.ExpiresAtTimestamp = ComputeDeadlineTimestamp(now, entry.Remaining);
        UpdateLifetimeTimer(now);
    }

    private void StopLifetime(ToastEntry entry, bool preserveRemaining)
    {
        if (entry.ExpiresAtTimestamp is not { } expiresAt)
        {
            return;
        }

        long now = Stopwatch.GetTimestamp();
        entry.ExpiresAtTimestamp = null;

        if (preserveRemaining)
        {
            entry.Remaining = RemainingUntil(now, expiresAt);
        }

        UpdateLifetimeTimer(now);
    }

    private void UpdateLifetimeTimer(long nowTimestamp)
    {
        long earliestDeadline = long.MaxValue;
        bool hasActiveDeadline = false;

        for (int i = 0; i < _activeEntries.Count; i++)
        {
            ToastEntry candidate = _activeEntries[i];
            if (!candidate.IsClosing && candidate.ExpiresAtTimestamp is { } deadline)
            {
                if (!hasActiveDeadline || deadline < earliestDeadline)
                {
                    earliestDeadline = deadline;
                    hasActiveDeadline = true;
                }
            }
        }

        if (!hasActiveDeadline)
        {
            _lifetimeTimer?.Stop();
            return;
        }

        TimeSpan delay = RemainingUntil(nowTimestamp, earliestDeadline);
        if (delay < TimeSpan.FromMilliseconds(1))
        {
            delay = TimeSpan.FromMilliseconds(1);
        }

        if (_lifetimeTimer is null)
        {
            _lifetimeTimer = new DispatcherTimer { Interval = delay };
            _lifetimeTimer.Tick += OnLifetimeTimerTick;
        }
        else
        {
            _lifetimeTimer.Stop();
            _lifetimeTimer.Interval = delay;
        }

        _lifetimeTimer.Start();
    }

    private void OnLifetimeTimerTick(object? sender, EventArgs e)
    {
        _lifetimeTimer?.Stop();

        long now = Stopwatch.GetTimestamp();
        List<ToastEntry>? expired = null;

        for (int i = 0; i < _activeEntries.Count; i++)
        {
            ToastEntry candidate = _activeEntries[i];
            if (!candidate.IsClosing &&
                candidate.ExpiresAtTimestamp is { } deadline &&
                deadline <= now)
            {
                candidate.ExpiresAtTimestamp = null;
                candidate.Remaining = TimeSpan.Zero;
                expired ??= [];
                expired.Add(candidate);
            }
        }

        if (expired is not null)
        {
            for (int i = 0; i < expired.Count; i++)
            {
                ToastEntry expiredEntry = expired[i];
                if (expiredEntry.IsActive && !expiredEntry.IsClosing)
                {
                    RequestDismiss(expiredEntry.Presentation.Id, ToastDismissReason.Timeout);
                }
            }
        }

        UpdateLifetimeTimer(Stopwatch.GetTimestamp());
    }

    private void DisposeLifetimeTimer()
    {
        if (_lifetimeTimer is null)
        {
            return;
        }

        _lifetimeTimer.Stop();
        _lifetimeTimer.Tick -= OnLifetimeTimerTick;
        _lifetimeTimer = null;
    }

    private static long ComputeDeadlineTimestamp(long nowTimestamp, TimeSpan duration)
    {
        double ticks = duration.TotalSeconds * Stopwatch.Frequency;
        if (ticks >= long.MaxValue - nowTimestamp)
        {
            return long.MaxValue;
        }

        return nowTimestamp + Math.Max(1L, (long)Math.Ceiling(ticks));
    }

    private static TimeSpan RemainingUntil(long nowTimestamp, long deadlineTimestamp)
    {
        if (deadlineTimestamp <= nowTimestamp)
        {
            return TimeSpan.Zero;
        }

        return Stopwatch.GetElapsedTime(nowTimestamp, deadlineTimestamp);
    }

    private void OnToastDismissRequested(object? sender, EventArgs e)
    {
        ToastEntry? entry = FindEntry(sender);
        if (entry is not null)
        {
            RequestDismiss(entry.Presentation.Id, ToastDismissReason.User);
        }
    }

    private void OnToastPointerEntered(object? sender, PointerEventArgs e)
    {
        if (!PauseOnPointerOver)
        {
            return;
        }

        ToastEntry? entry = FindEntry(sender);
        if (entry is { IsClosing: false })
        {
            StopLifetime(entry, preserveRemaining: true);
        }
    }

    private void OnToastPointerExited(object? sender, PointerEventArgs e)
    {
        if (!PauseOnPointerOver)
        {
            return;
        }

        ToastEntry? entry = FindEntry(sender);
        if (entry is { IsClosing: false, IsLifetimeRunning: false })
        {
            StartLifetime(entry);
        }
    }

    private ToastEntry? FindEntry(object? sender) =>
        _activeEntries.FirstOrDefault(entry => ReferenceEquals(entry.Control, sender));

    private void ConfigureTransitions(ToastEntry entry, Easing easing, TimeSpan duration)
    {
        entry.Control.Transitions = new Transitions
        {
            new DoubleTransition
            {
                Property = Visual.OpacityProperty,
                Duration = duration,
                Easing = easing,
            },
        };
        entry.Transform.Transitions = new Transitions
        {
            new DoubleTransition
            {
                Property = TranslateTransform.XProperty,
                Duration = duration,
                Easing = easing,
            },
            new DoubleTransition
            {
                Property = TranslateTransform.YProperty,
                Duration = duration,
                Easing = easing,
            },
        };
    }

    private void ConfigureReflowTransition(ToastEntry entry)
    {
        entry.ReflowTransform.Transitions = new Transitions
        {
            new DoubleTransition
            {
                Property = TranslateTransform.YProperty,
                Duration = GetReflowAnimationDuration(),
                Easing = EntryAnimationEasing,
            },
        };
    }

    private void ApplyOffset(ToastEntry entry)
    {
        (double x, double y) = GetSlideOffset(entry.Placement);
        entry.Transform.X = x;
        entry.Transform.Y = y;
    }

    private (double X, double Y) GetSlideOffset(ToastPlacement placement) =>
    (
        placement switch
        {
            ToastPlacement.TopLeft or ToastPlacement.BottomLeft => -SlideDistance,
            ToastPlacement.TopRight or ToastPlacement.BottomRight => SlideDistance,
            _ => 0,
        },
        placement switch
        {
            ToastPlacement.TopCenter => -SlideDistance,
            ToastPlacement.BottomCenter => SlideDistance,
            _ => 0,
        }
    );

    private float GetCurrentOpacity(ToastEntry entry)
    {
        if (!entry.IsCompositionOpacityActive)
        {
            return (float)Math.Clamp(entry.Control.Opacity, 0.0, 1.0);
        }

        double progress = OverlayCompositionAnimator.EvaluateProgress(
            entry.OpacityStartTimestamp,
            entry.OpacityDuration,
            entry.OpacityEasing,
            Stopwatch.GetTimestamp());
        return (float)Math.Clamp(entry.OpacityFrom + ((entry.OpacityTo - entry.OpacityFrom) * progress), 0.0, 1.0);
    }

    private double GetCurrentReflowY(ToastEntry entry)
    {
        if (!entry.IsCompositionReflowActive)
        {
            return entry.ReflowTransform.Y;
        }

        long now = Stopwatch.GetTimestamp();
        if (Stopwatch.GetElapsedTime(entry.ReflowStartTimestamp, now) >= entry.ReflowDuration)
        {
            entry.IsCompositionReflowActive = false;
            return 0;
        }

        double progress = OverlayCompositionAnimator.EvaluateProgress(
            entry.ReflowStartTimestamp,
            entry.ReflowDuration,
            entry.ReflowEasing,
            now);
        return entry.ReflowFromY * (1.0 - progress);
    }

    private TimeSpan GetEntryAnimationDuration() =>
        IsAnimationEnabled ? EntryAnimationDuration : TimeSpan.Zero;

    private TimeSpan GetExitAnimationDuration() =>
        IsAnimationEnabled ? ExitAnimationDuration : TimeSpan.Zero;

    private TimeSpan GetReflowAnimationDuration() =>
        IsAnimationEnabled ? ReflowAnimationDuration : TimeSpan.Zero;

    private Dictionary<ToastEntry, double> CapturePanelPositions(ToastPlacement placement)
    {
        Dictionary<ToastEntry, double> positions = new();
        for (int i = 0; i < _activeEntries.Count; i++)
        {
            ToastEntry entry = _activeEntries[i];
            if (entry.Placement == placement)
            {
                positions[entry] = entry.Control.Bounds.Position.Y + GetCurrentReflowY(entry);
            }
        }

        return positions;
    }

    private void AnimateReflowOnInsert(
        ToastEntry insertedEntry,
        Dictionary<ToastEntry, double> previousPositions)
    {
        if (previousPositions.Count == 0 || GetReflowAnimationDuration() <= TimeSpan.Zero)
        {
            return;
        }

        double predictedShift = 0;
        if (IsTopPlacement(insertedEntry.Placement))
        {
            double availableWidth = Bounds.Width > 0
                ? Math.Max(0, Bounds.Width - ToastMargin.Left - ToastMargin.Right)
                : double.PositiveInfinity;
            insertedEntry.Control.Measure(new Size(availableWidth, double.PositiveInfinity));
            if (insertedEntry.Control.DesiredSize.Height > 0)
            {
                predictedShift = insertedEntry.Control.DesiredSize.Height + ToastSpacing;
            }
        }

        List<(ToastEntry Entry, int Version, double PreviousVisualY)> movedEntries = new(previousPositions.Count);
        foreach (KeyValuePair<ToastEntry, double> pair in previousPositions)
        {
            ToastEntry existing = pair.Key;
            if (!existing.IsActive || existing.IsClosing)
            {
                continue;
            }

            double currentReflowY = GetCurrentReflowY(existing);
            double immediateDelta = currentReflowY - predictedShift;
            if (Math.Abs(immediateDelta) <= 0.01)
            {
                continue;
            }

            if (existing.IsCompositionReflowActive)
            {
                existing.IsCompositionReflowActive = false;
                OverlayCompositionAnimator.StopTranslation(existing.Control, OverlayCompositionAnimator.ZeroVector);
            }

            existing.ReflowVersion++;
            existing.ReflowTransform.Transitions = null;
            existing.ReflowTransform.Y = immediateDelta;
            movedEntries.Add((existing, existing.ReflowVersion, pair.Value));
        }

        if (movedEntries.Count > 0)
        {
            ScheduleReflowCompletion(movedEntries);
        }
    }

    private void AnimateReflowOnRemove(
        Dictionary<ToastEntry, double> previousPositions,
        double removedY,
        double removedHeight)
    {
        if (previousPositions.Count == 0 || GetReflowAnimationDuration() <= TimeSpan.Zero)
        {
            return;
        }

        double shiftUp = removedHeight > 0 ? removedHeight + ToastSpacing : 0;
        List<(ToastEntry Entry, int Version, double PreviousVisualY)> movedEntries = new(previousPositions.Count);

        foreach (KeyValuePair<ToastEntry, double> pair in previousPositions)
        {
            ToastEntry existing = pair.Key;
            if (!existing.IsActive || existing.IsClosing)
            {
                continue;
            }

            bool wasBelowRemoved = existing.Control.Bounds.Position.Y > removedY;
            double currentReflowY = GetCurrentReflowY(existing);
            double immediateDelta = wasBelowRemoved ? currentReflowY + shiftUp : currentReflowY;
            if (Math.Abs(immediateDelta) <= 0.01)
            {
                continue;
            }

            if (existing.IsCompositionReflowActive)
            {
                existing.IsCompositionReflowActive = false;
                OverlayCompositionAnimator.StopTranslation(existing.Control, OverlayCompositionAnimator.ZeroVector);
            }

            existing.ReflowVersion++;
            existing.ReflowTransform.Transitions = null;
            existing.ReflowTransform.Y = immediateDelta;
            movedEntries.Add((existing, existing.ReflowVersion, pair.Value));
        }

        if (movedEntries.Count > 0)
        {
            ScheduleReflowCompletion(movedEntries);
        }
    }

    private void ScheduleReflowCompletion(List<(ToastEntry Entry, int Version, double PreviousVisualY)> movedEntries)
    {
        PresentationFrameScheduler.ScheduleAfterFirstFrame(this, () =>
        {
            TimeSpan reflowDuration = GetReflowAnimationDuration();
            long now = Stopwatch.GetTimestamp();
            Easing easing = EntryAnimationEasing;

            for (int i = 0; i < movedEntries.Count; i++)
            {
                (ToastEntry movedEntry, int version, double previousVisualY) = movedEntries[i];
                if (!movedEntry.IsActive || movedEntry.IsClosing || movedEntry.ReflowVersion != version)
                {
                    continue;
                }

                double actualDelta = previousVisualY - movedEntry.Control.Bounds.Position.Y;
                if (reflowDuration <= TimeSpan.Zero || Math.Abs(actualDelta) <= 0.01)
                {
                    movedEntry.IsCompositionReflowActive = false;
                    OverlayCompositionAnimator.StopTranslation(movedEntry.Control, OverlayCompositionAnimator.ZeroVector);
                    movedEntry.ReflowTransform.Transitions = null;
                    movedEntry.ReflowTransform.Y = 0;
                    ConfigureReflowTransition(movedEntry);
                    continue;
                }

                if (OverlayCompositionAnimator.HasCompositionVisual(movedEntry.Control))
                {
                    movedEntry.ReflowTransform.Transitions = null;
                    movedEntry.ReflowTransform.Y = 0;
                    ConfigureReflowTransition(movedEntry);
                    if (OverlayCompositionAnimator.TryAnimateTranslation(
                        movedEntry.Control,
                        new Vector3D(0, actualDelta, 0),
                        default,
                        reflowDuration,
                        easing))
                    {
                        movedEntry.IsCompositionReflowActive = true;
                        movedEntry.ReflowFromY = actualDelta;
                        movedEntry.ReflowStartTimestamp = now;
                        movedEntry.ReflowDuration = reflowDuration;
                        movedEntry.ReflowEasing = easing;
                        continue;
                    }
                }

                movedEntry.ReflowTransform.Transitions = null;
                movedEntry.ReflowTransform.Y = actualDelta;
                ConfigureReflowTransition(movedEntry);
                movedEntry.ReflowTransform.Y = 0;
            }
        });
    }

    private void AddToPanel(ToastEntry entry)
    {
        StackPanel? panel = GetPanel(entry.Placement);
        if (panel is null || panel.Children.Contains(entry.Control))
        {
            return;
        }

        if (IsTopPlacement(entry.Placement))
        {
            panel.Children.Insert(0, entry.Control);
        }
        else
        {
            panel.Children.Add(entry.Control);
        }
    }

    private StackPanel? GetPanel(ToastPlacement placement) => placement switch
    {
        ToastPlacement.TopLeft => _topLeft,
        ToastPlacement.TopCenter => _topCenter,
        ToastPlacement.TopRight => _topRight,
        ToastPlacement.BottomLeft => _bottomLeft,
        ToastPlacement.BottomCenter => _bottomCenter,
        ToastPlacement.BottomRight => _bottomRight,
        _ => _topRight,
    };

    private static bool IsTopPlacement(ToastPlacement placement) =>
        placement is ToastPlacement.TopLeft or ToastPlacement.TopCenter or ToastPlacement.TopRight;

    private static HorizontalAlignment GetToastHorizontalAlignment(ToastPlacement placement) => placement switch
    {
        ToastPlacement.TopLeft or ToastPlacement.BottomLeft => HorizontalAlignment.Left,
        ToastPlacement.TopCenter or ToastPlacement.BottomCenter => HorizontalAlignment.Center,
        _ => HorizontalAlignment.Right,
    };

    private void ApplyPanelSpacing()
    {
        foreach (StackPanel? panel in GetPanels())
        {
            if (panel is not null)
            {
                panel.Spacing = ToastSpacing;
            }
        }
    }

    private void UpdateActiveVisuals()
    {
        foreach (ToastEntry entry in _activeEntries)
        {
            entry.Control.ContentTemplate = ToastTemplate;
            entry.Control.Theme = ToastTheme;
        }
    }

    private void UpdateServiceRegistration()
    {
        if (VisualRoot is null)
        {
            return;
        }

        IToastHostService? next = Service;
        string hostId = HostId;
        if (ReferenceEquals(next, _attachedService) &&
            string.Equals(hostId, _attachedHostId, StringComparison.Ordinal))
        {
            return;
        }

        if (_attachedService is not null && _attachedHostId is not null)
        {
            IToastHostService previousService = _attachedService;
            string previousHostId = _attachedHostId;
            _attachedService = null;
            _attachedHostId = null;
            previousService.Detach(this, previousHostId);
            ResetPresentations();
        }

        if (next is not null)
        {
            _attachedService = next;
            _attachedHostId = hostId;
            try
            {
                next.Attach(this, hostId);
            }
            catch
            {
                _attachedService = null;
                _attachedHostId = null;
                throw;
            }
        }
    }

    private void ResetPresentations()
    {
        ToastEntry[] activeEntries = _activeEntries.ToArray();
        ToastPresentation[] waiting = _waiting.ToArray();
        _activeEntries.Clear();
        _waiting.Clear();

        foreach (ToastEntry entry in activeEntries)
        {
            DetachControl(entry);
        }

        _lifetimeTimer?.Stop();
        ActiveCount = 0;
        ClearPanelChildren();

        foreach (ToastEntry entry in activeEntries)
        {
            ToastClosed?.Invoke(
                this,
                new ToastClosedEventArgs(
                    entry.Presentation.Id,
                    entry.Presentation.Request,
                    ToastDismissReason.HostDetached));
        }

        foreach (ToastPresentation presentation in waiting)
        {
            ToastClosed?.Invoke(
                this,
                new ToastClosedEventArgs(
                    presentation.Id,
                    presentation.Request,
                    ToastDismissReason.HostDetached));
        }
    }

    private void DetachControl(ToastEntry entry)
    {
        entry.IsActive = false;
        entry.IsEntryAnimating = false;
        entry.IsCompositionOpacityActive = false;
        entry.IsCompositionReflowActive = false;
        entry.DisposePendingTimer();
        StopLifetime(entry, preserveRemaining: false);
        OverlayCompositionAnimator.StopAll(entry.Control, finalTranslation: OverlayCompositionAnimator.ZeroVector);
        entry.Control.DismissRequested -= OnToastDismissRequested;
        entry.Control.PointerEntered -= OnToastPointerEntered;
        entry.Control.PointerExited -= OnToastPointerExited;
        GetPanel(entry.Placement)?.Children.Remove(entry.Control);
        entry.Control.Transitions = null;
        entry.Transform.Transitions = null;
        entry.ReflowTransform.Transitions = null;
    }

    private void ClearPanelChildren()
    {
        foreach (StackPanel? panel in GetPanels())
        {
            panel?.Children.Clear();
        }
    }

    private IEnumerable<StackPanel?> GetPanels()
    {
        yield return _topLeft;
        yield return _topCenter;
        yield return _topRight;
        yield return _bottomLeft;
        yield return _bottomCenter;
        yield return _bottomRight;
    }

    private sealed class ToastEntry(
        ToastPresentation presentation,
        Toast control,
        TranslateTransform transform,
        TranslateTransform reflowTransform,
        ToastPlacement placement,
        TimeSpan duration)
    {
        public ToastPresentation Presentation { get; } = presentation;

        public Toast Control { get; } = control;

        public TranslateTransform Transform { get; } = transform;

        public TranslateTransform ReflowTransform { get; } = reflowTransform;

        public ToastPlacement Placement { get; } = placement;

        public TimeSpan Remaining { get; set; } = duration;

        public long? ExpiresAtTimestamp { get; set; }

        public bool IsLifetimeRunning => ExpiresAtTimestamp.HasValue;

        public IDisposable? PendingTimer { get; set; }

        public bool IsActive { get; set; } = true;

        public bool IsClosing { get; set; }

        public bool IsEntryPending { get; set; }

        public bool IsEntryAnimating { get; set; }

        public bool IsCompositionOpacityActive { get; set; }

        public float OpacityFrom { get; set; }

        public float OpacityTo { get; set; }

        public long OpacityStartTimestamp { get; set; }

        public TimeSpan OpacityDuration { get; set; }

        public Easing? OpacityEasing { get; set; }

        public bool IsCompositionReflowActive { get; set; }

        public double ReflowFromY { get; set; }

        public long ReflowStartTimestamp { get; set; }

        public TimeSpan ReflowDuration { get; set; }

        public Easing? ReflowEasing { get; set; }

        public int ReflowVersion { get; set; }

        public void DisposePendingTimer()
        {
            PendingTimer?.Dispose();
            PendingTimer = null;
        }
    }

    private sealed class ToastActionCommand(ICommand inner, object? parameter, Action executed) : ICommand
    {
        public event EventHandler? CanExecuteChanged
        {
            add => inner.CanExecuteChanged += value;
            remove => inner.CanExecuteChanged -= value;
        }

        public bool CanExecute(object? ignored) => inner.CanExecute(parameter);

        public void Execute(object? ignored)
        {
            if (!CanExecute(ignored))
            {
                return;
            }

            inner.Execute(parameter);
            executed();
        }
    }
}
