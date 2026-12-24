using System.Diagnostics;
using System.Windows.Input;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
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
[TemplatePart(ContentPresenterPartName, typeof(ContentPresenter))]
[TemplatePart(TopLeftPartName, typeof(StackPanel))]
[TemplatePart(TopCenterPartName, typeof(StackPanel))]
[TemplatePart(TopRightPartName, typeof(StackPanel))]
[TemplatePart(BottomLeftPartName, typeof(StackPanel))]
[TemplatePart(BottomCenterPartName, typeof(StackPanel))]
[TemplatePart(BottomRightPartName, typeof(StackPanel))]
[PseudoClasses(":has-toasts", ":stack-expanded")]
public class ToastHost : ContentControl, IToastHost
{
    /// <summary>The default identifier used to match service requests to a host.</summary>
    public const string DefaultHostId = ToastHostIds.DefaultId;
    internal const string ContentPresenterPartName = "PART_ContentPresenter";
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

    /// <summary>Defines the <see cref="ExitAnimationEasing"/> property.</summary>
    public static readonly StyledProperty<Easing> ExitAnimationEasingProperty =
        AvaloniaProperty.Register<ToastHost, Easing>(nameof(ExitAnimationEasing), new SineEaseIn());

    /// <summary>Defines the <see cref="ReflowAnimationEasing"/> property.</summary>
    public static readonly StyledProperty<Easing> ReflowAnimationEasingProperty =
        AvaloniaProperty.Register<ToastHost, Easing>(nameof(ReflowAnimationEasing), new CubicEaseOut());

    /// <summary>Defines the <see cref="StackOrder"/> property.</summary>
    public static readonly StyledProperty<ToastStackOrder> StackOrderProperty =
        AvaloniaProperty.Register<ToastHost, ToastStackOrder>(nameof(StackOrder), ToastStackOrder.NewestOnTop);

    /// <summary>Defines the <see cref="StackLayoutMode"/> property.</summary>
    public static readonly StyledProperty<ToastStackLayoutMode> StackLayoutModeProperty =
        AvaloniaProperty.Register<ToastHost, ToastStackLayoutMode>(nameof(StackLayoutMode), ToastStackLayoutMode.Expanded);

    /// <summary>Defines the <see cref="MaxStackedVisible"/> property.</summary>
    public static readonly StyledProperty<int> MaxStackedVisibleProperty =
        AvaloniaProperty.Register<ToastHost, int>(nameof(MaxStackedVisible), 3, validate: value => value >= 1);

    /// <summary>Defines the <see cref="StackPeekOffset"/> property.</summary>
    public static readonly StyledProperty<double> StackPeekOffsetProperty =
        AvaloniaProperty.Register<ToastHost, double>(
            nameof(StackPeekOffset),
            12.0,
            validate: value => double.IsFinite(value) && value >= 0);

    /// <summary>Defines the <see cref="StackScaleStep"/> property.</summary>
    public static readonly StyledProperty<double> StackScaleStepProperty =
        AvaloniaProperty.Register<ToastHost, double>(
            nameof(StackScaleStep),
            0.05,
            validate: value => double.IsFinite(value) && value >= 0 && value < 0.5);

    /// <summary>Defines the <see cref="StackOpacityStep"/> property.</summary>
    public static readonly StyledProperty<double> StackOpacityStepProperty =
        AvaloniaProperty.Register<ToastHost, double>(
            nameof(StackOpacityStep),
            0.15,
            validate: value => double.IsFinite(value) && value >= 0 && value <= 1.0);

    /// <summary>Defines the <see cref="StackTiltAngle"/> property.</summary>
    public static readonly StyledProperty<double> StackTiltAngleProperty =
        AvaloniaProperty.Register<ToastHost, double>(
            nameof(StackTiltAngle),
            4.0,
            validate: value => double.IsFinite(value) && value >= -30 && value <= 30);

    /// <summary>Defines the <see cref="StackExpandDuration"/> property.</summary>
    public static readonly StyledProperty<TimeSpan> StackExpandDurationProperty =
        AvaloniaProperty.Register<ToastHost, TimeSpan>(
            nameof(StackExpandDuration),
            TimeSpan.FromMilliseconds(260),
            validate: value => value >= TimeSpan.Zero);

    /// <summary>Defines the <see cref="StackExpandEasing"/> property.</summary>
    public static readonly StyledProperty<Easing> StackExpandEasingProperty =
        AvaloniaProperty.Register<ToastHost, Easing>(nameof(StackExpandEasing), new CubicEaseOut());

    /// <summary>Defines the <see cref="StackCollapseDelay"/> property.</summary>
    public static readonly StyledProperty<TimeSpan> StackCollapseDelayProperty =
        AvaloniaProperty.Register<ToastHost, TimeSpan>(
            nameof(StackCollapseDelay),
            TimeSpan.FromMilliseconds(160),
            validate: value => value >= TimeSpan.Zero);

    /// <summary>Defines the <see cref="ExpandStackOnPointerOver"/> property.</summary>
    public static readonly StyledProperty<bool> ExpandStackOnPointerOverProperty =
        AvaloniaProperty.Register<ToastHost, bool>(nameof(ExpandStackOnPointerOver), true);

    /// <summary>Defines the <see cref="IsStackExpanded"/> property.</summary>
    public static readonly StyledProperty<bool> IsStackExpandedProperty =
        AvaloniaProperty.Register<ToastHost, bool>(
            nameof(IsStackExpanded),
            defaultBindingMode: BindingMode.TwoWay);

    /// <summary>Defines the <see cref="OverlayTransition"/> property.</summary>
    public static readonly StyledProperty<IOverlayTransition?> OverlayTransitionProperty =
        AvaloniaProperty.Register<ToastHost, IOverlayTransition?>(nameof(OverlayTransition));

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

    private const double StackPerspectiveDepth = 800.0;

    private readonly List<ToastEntry> _activeEntries = [];
    private readonly List<ToastPresentation> _waiting = [];
    private readonly PlacementStackState[] _placementStates =
    [
        new(), new(), new(), new(), new(), new(),
    ];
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
    private bool _isExplicitlyExpanded;
    private bool _isSyncingStackExpanded;

    static ToastHost()
    {
        ServiceProperty.Changed.AddClassHandler<ToastHost>((host, _) => host.UpdateServiceRegistration());
        HostIdProperty.Changed.AddClassHandler<ToastHost>((host, _) => host.UpdateServiceRegistration());
        MaxVisibleProperty.Changed.AddClassHandler<ToastHost>((host, _) => host.PromoteWaiting());
        ToastSpacingProperty.Changed.AddClassHandler<ToastHost>((host, _) => host.ApplyPanelSpacing());
        ToastTemplateProperty.Changed.AddClassHandler<ToastHost>((host, _) => host.UpdateActiveVisuals());
        ToastThemeProperty.Changed.AddClassHandler<ToastHost>((host, _) => host.UpdateActiveVisuals());
        StackOrderProperty.Changed.AddClassHandler<ToastHost>((host, _) => host.OnStackConfigurationChanged(animate: false));
        StackLayoutModeProperty.Changed.AddClassHandler<ToastHost>((host, _) => host.OnStackLayoutModeChanged());
        MaxStackedVisibleProperty.Changed.AddClassHandler<ToastHost>((host, _) => host.OnStackConfigurationChanged(animate: true));
        StackPeekOffsetProperty.Changed.AddClassHandler<ToastHost>((host, _) => host.OnStackConfigurationChanged(animate: true));
        StackScaleStepProperty.Changed.AddClassHandler<ToastHost>((host, _) => host.OnStackConfigurationChanged(animate: true));
        StackOpacityStepProperty.Changed.AddClassHandler<ToastHost>((host, _) => host.OnStackConfigurationChanged(animate: true));
        StackTiltAngleProperty.Changed.AddClassHandler<ToastHost>((host, _) => host.OnStackConfigurationChanged(animate: true));
        IsStackExpandedProperty.Changed.AddClassHandler<ToastHost>((host, e) => host.OnIsStackExpandedChanged(e.GetNewValue<bool>()));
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

    /// <summary>Gets or sets the easing used when a toast exits.</summary>
    public Easing ExitAnimationEasing { get => GetValue(ExitAnimationEasingProperty); set => SetValue(ExitAnimationEasingProperty, value); }

    /// <summary>Gets or sets the easing used when remaining notifications reflow into new positions.</summary>
    public Easing ReflowAnimationEasing
    {
        get => GetValue(ReflowAnimationEasingProperty);
        set => SetValue(ReflowAnimationEasingProperty, value);
    }

    /// <summary>Gets or sets how notifications are vertically ordered within each placement panel.</summary>
    public ToastStackOrder StackOrder
    {
        get => GetValue(StackOrderProperty);
        set => SetValue(StackOrderProperty, value);
    }

    /// <summary>Gets or sets whether notifications display as an expanded list or a compact 3D stacked deck.</summary>
    public ToastStackLayoutMode StackLayoutMode
    {
        get => GetValue(StackLayoutModeProperty);
        set => SetValue(StackLayoutModeProperty, value);
    }

    /// <summary>Gets or sets the maximum number of visible card layers in a collapsed 3D toast deck.</summary>
    public int MaxStackedVisible
    {
        get => GetValue(MaxStackedVisibleProperty);
        set => SetValue(MaxStackedVisibleProperty, value);
    }

    /// <summary>Gets or sets the vertical peek distance in DIPs for each deeper layer in a collapsed 3D toast deck.</summary>
    public double StackPeekOffset
    {
        get => GetValue(StackPeekOffsetProperty);
        set => SetValue(StackPeekOffsetProperty, value);
    }

    /// <summary>Gets or sets the scale reduction applied per depth layer in a collapsed 3D toast deck.</summary>
    public double StackScaleStep
    {
        get => GetValue(StackScaleStepProperty);
        set => SetValue(StackScaleStepProperty, value);
    }

    /// <summary>Gets or sets the opacity reduction applied per depth layer in a collapsed 3D toast deck.</summary>
    public double StackOpacityStep
    {
        get => GetValue(StackOpacityStepProperty);
        set => SetValue(StackOpacityStepProperty, value);
    }

    /// <summary>Gets or sets the perspective X-axis tilt angle in degrees applied per depth layer in a collapsed 3D toast deck.</summary>
    public double StackTiltAngle
    {
        get => GetValue(StackTiltAngleProperty);
        set => SetValue(StackTiltAngleProperty, value);
    }

    /// <summary>Gets or sets the duration of expand, collapse, and depth-shift transitions in stacked mode.</summary>
    public TimeSpan StackExpandDuration
    {
        get => GetValue(StackExpandDurationProperty);
        set => SetValue(StackExpandDurationProperty, value);
    }

    /// <summary>Gets or sets the easing function used for expand, collapse, and depth-shift transitions in stacked mode.</summary>
    public Easing StackExpandEasing
    {
        get => GetValue(StackExpandEasingProperty);
        set => SetValue(StackExpandEasingProperty, value);
    }

    /// <summary>Gets or sets the grace delay after the pointer leaves a stacked region before the deck collapses.</summary>
    public TimeSpan StackCollapseDelay
    {
        get => GetValue(StackCollapseDelayProperty);
        set => SetValue(StackCollapseDelayProperty, value);
    }

    /// <summary>Gets or sets whether hovering over a stacked toast region automatically expands the deck.</summary>
    public bool ExpandStackOnPointerOver
    {
        get => GetValue(ExpandStackOnPointerOverProperty);
        set => SetValue(ExpandStackOnPointerOverProperty, value);
    }

    /// <summary>Gets or sets whether stacked toast decks are currently expanded.</summary>
    public bool IsStackExpanded
    {
        get => GetValue(IsStackExpandedProperty);
        set => SetValue(IsStackExpandedProperty, value);
    }

    /// <summary>Gets or sets an optional custom enter/exit transition strategy for toasts.</summary>
    public IOverlayTransition? OverlayTransition
    {
        get => GetValue(OverlayTransitionProperty);
        set => SetValue(OverlayTransitionProperty, value);
    }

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
        private set
        {
            if (SetAndRaise(ActiveCountProperty, ref _activeCount, value))
            {
                PseudoClasses.Set(":has-toasts", value > 0);
            }
        }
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
        OnToastClosed(new ToastClosedEventArgs(waiting.Id, waiting.Request, reason));
        return true;
    }

    /// <inheritdoc />
    protected override Type StyleKeyOverride => typeof(ToastHost);

    /// <summary>Creates the <see cref="Toast"/> container control for one notification presentation.</summary>
    protected virtual Toast CreateToastContainer(ToastRequest request, object? content)
    {
        ArgumentNullException.ThrowIfNull(request);

        return new Toast
        {
            Title = request.Title,
            Severity = request.Severity,
            Icon = request.Icon,
            IsIconVisible = request.IsIconVisible ?? true,
            Content = content,
            ContentTemplate = ToastTemplate,
            Theme = ToastTheme,
            IsDismissible = request.IsDismissible ?? IsDismissible,
            IsClickDismissEnabled = request.IsClickDismissEnabled ?? IsClickDismissEnabled,
            ActionText = request.ActionText,
            ActionCommandParameter = request.ActionCommandParameter,
        };
    }

    /// <summary>Raises the <see cref="ToastOpened"/> event.</summary>
    protected virtual void OnToastOpened(ToastOpenedEventArgs e) => ToastOpened?.Invoke(this, e);

    /// <summary>Raises the <see cref="ToastClosed"/> event.</summary>
    protected virtual void OnToastClosed(ToastClosedEventArgs e) => ToastClosed?.Invoke(this, e);

    /// <inheritdoc />
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        DetachPanelEventHandlers();
        ClearPanelChildren();
        base.OnApplyTemplate(e);
        _topLeft = e.NameScope.Find<StackPanel>(TopLeftPartName);
        _topCenter = e.NameScope.Find<StackPanel>(TopCenterPartName);
        _topRight = e.NameScope.Find<StackPanel>(TopRightPartName);
        _bottomLeft = e.NameScope.Find<StackPanel>(BottomLeftPartName);
        _bottomCenter = e.NameScope.Find<StackPanel>(BottomCenterPartName);
        _bottomRight = e.NameScope.Find<StackPanel>(BottomRightPartName);
        AttachPanelEventHandlers();
        ApplyPanelSpacing();
        SyncAllPanelStackConfigs();

        foreach (ToastEntry entry in _activeEntries)
        {
            AddToPanel(entry);
        }

        if (StackLayoutMode == ToastStackLayoutMode.Stacked)
        {
            ApplyAllStackedVisuals(animate: false);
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
        DetachPanelEventHandlers();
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
        Toast control = CreateToastContainer(presentation.Request, presentation.Content)
            ?? throw new InvalidOperationException("CreateToastContainer cannot return null.");
        control.Placement = placement;
        bool hasUserHorizontalAlignment = control.IsSet(HorizontalAlignmentProperty);
        if (!hasUserHorizontalAlignment)
        {
            control.HorizontalAlignment = StackLayoutMode == ToastStackLayoutMode.Stacked
                ? HorizontalAlignment.Stretch
                : GetToastHorizontalAlignment(placement);
        }

        if (actionCommand is not null)
        {
            control.ActionCommand = actionCommand;
        }

        IOverlayTransition? customTransition = OverlayTransition;
        var stackScale = new ScaleTransform(1, 1);
        var stackTilt = new Rotate3DTransform { Depth = StackPerspectiveDepth };
        var reflowTransform = new TranslateTransform();
        var transform = new TranslateTransform();
        if (customTransition is null)
        {
            control.Opacity = 0;
            control.RenderTransform = new TransformGroup
            {
                Children = { stackScale, stackTilt, reflowTransform, transform },
            };
            control.RenderTransformOrigin = StackLayoutMode == ToastStackLayoutMode.Stacked
                ? GetStackTransformOrigin(placement)
                : RelativePoint.Center;
        }

        TimeSpan duration = presentation.Request.Duration ?? DefaultDuration;
        var entry = new ToastEntry(presentation, control, transform, reflowTransform, stackScale, stackTilt, placement, duration)
        {
            HasUserHorizontalAlignment = hasUserHorizontalAlignment,
            UsesCustomTransition = customTransition is not null,
            ActiveCustomTransition = customTransition,
        };
        control.DismissRequested += OnToastDismissRequested;
        control.PointerEntered += OnToastPointerEntered;
        control.PointerExited += OnToastPointerExited;

        if (customTransition is not null)
        {
            customTransition.PrepareOpen(this, null, control);
            TimeSpan customEntryDuration = IsAnimationEnabled ? customTransition.GetOpenDuration(this) : TimeSpan.Zero;
            if (IsAnimationEnabled && customEntryDuration > TimeSpan.Zero)
            {
                entry.IsEntryPending = true;
            }

            _activeEntries.Add(entry);
            AddToPanel(entry);
            ActiveCount = _activeEntries.Count;
            OnToastOpened(new ToastOpenedEventArgs(presentation.Id, presentation.Request, control));

            if (!IsAnimationEnabled)
            {
                StartLifetime(entry);
                return;
            }

            if (customEntryDuration <= TimeSpan.Zero)
            {
                entry.IsEntryAnimating = true;
                customTransition.RunOpen(this, null, control, () => OnCustomEntryCompleted(entry));
                return;
            }

            PresentationFrameScheduler.ScheduleAfterFirstFrame(control, () =>
            {
                if (!entry.IsActive || entry.IsClosing)
                {
                    return;
                }

                entry.IsEntryPending = false;
                entry.IsEntryAnimating = true;
                customTransition.RunOpen(this, null, control, () => OnCustomEntryCompleted(entry));
            });
            return;
        }

        TimeSpan entryDuration = GetEntryAnimationDuration();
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

        bool isStacked = StackLayoutMode == ToastStackLayoutMode.Stacked;
        Dictionary<ToastEntry, double>? previousPositions = isStacked
            ? null
            : CapturePanelPositions(placement);
        if (isStacked)
        {
            PrepareStackedTransition(placement, animate: GetStackExpandDuration() > TimeSpan.Zero);
        }

        _activeEntries.Add(entry);
        AddToPanel(entry);
        if (isStacked)
        {
            UpdatePanelHitTestBackground(placement);
            ApplyInitialStackedVisualsForNewEntry(entry);
            ApplyStackedVisuals(placement, animate: GetStackExpandDuration() > TimeSpan.Zero);
        }
        else
        {
            AnimateReflowOnInsert(entry, previousPositions!);
        }

        ActiveCount = _activeEntries.Count;
        OnToastOpened(new ToastOpenedEventArgs(presentation.Id, presentation.Request, control));

        if (entryDuration <= TimeSpan.Zero)
        {
            StartLifetime(entry);
            return;
        }

        PresentationFrameScheduler.ScheduleAfterFirstFrame(control, () => StartEntryTransition(entry));
    }

    private void OnCustomEntryCompleted(ToastEntry entry)
    {
        if (!entry.IsActive || entry.IsClosing)
        {
            return;
        }

        entry.IsEntryAnimating = false;
        StartLifetime(entry);
    }

    private void StartEntryTransition(ToastEntry entry)
    {
        if (!entry.IsActive || entry.IsClosing)
        {
            return;
        }

        entry.IsEntryPending = false;
        TimeSpan entryDuration = GetEntryAnimationDuration();
        float targetOpacity = (float)Math.Clamp(entry.TargetOpacity, 0.0, 1.0);
        ConfigureTransitions(entry, EntryAnimationEasing, entryDuration);
        entry.Transform.X = 0;
        entry.Transform.Y = 0;

        if (entryDuration <= TimeSpan.Zero)
        {
            entry.IsEntryAnimating = false;
            entry.IsCompositionOpacityActive = false;
            OverlayCompositionAnimator.StopOpacity(entry.Control, targetOpacity);
            entry.Control.Opacity = targetOpacity;
            StartLifetime(entry);
            return;
        }

        if (OverlayCompositionAnimator.TryAnimateOpacity(
            entry.Control,
            0.0f,
            targetOpacity,
            entryDuration,
            EntryAnimationEasing))
        {
            entry.IsCompositionOpacityActive = true;
            entry.OpacityFrom = 0.0f;
            entry.OpacityTo = targetOpacity;
            entry.OpacityStartTimestamp = Stopwatch.GetTimestamp();
            entry.OpacityDuration = entryDuration;
            entry.OpacityEasing = EntryAnimationEasing;
        }
        else
        {
            entry.Control.Opacity = targetOpacity;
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
                    float finalOpacity = (float)Math.Clamp(entry.TargetOpacity, 0.0, 1.0);
                    entry.IsCompositionOpacityActive = false;
                    OverlayCompositionAnimator.StopOpacity(entry.Control, finalOpacity);
                    OverlayCompositionAnimator.SetOpacityWithoutTransition(entry.Control, finalOpacity);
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

        if (entry.UsesCustomTransition && entry.ActiveCustomTransition is { } customTransition)
        {
            customTransition.Cancel(this, null, entry.Control);
            if (wasEntryPending || !IsAnimationEnabled)
            {
                FinishDismiss(entry, reason);
                return;
            }

            customTransition.RunClose(this, null, entry.Control, () => FinishDismiss(entry, reason));
            return;
        }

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
        ToastPlacement placement = entry.Placement;
        bool isStacked = StackLayoutMode == ToastStackLayoutMode.Stacked;
        Dictionary<ToastEntry, double>? previousPositions = isStacked
            ? null
            : CapturePanelPositions(placement);
        if (isStacked)
        {
            PrepareStackedTransition(placement, animate: GetStackExpandDuration() > TimeSpan.Zero);
        }

        DetachControl(entry);
        if (isStacked)
        {
            HandleStackedPlacementCountChanged(placement, animate: GetStackExpandDuration() > TimeSpan.Zero);
        }
        else
        {
            AnimateReflowOnRemove(previousPositions!, removedY, removedHeight);
        }

        ActiveCount = _activeEntries.Count;
        _attachedService?.Complete(this, _attachedHostId ?? HostId, entry.Presentation.Id, reason);
        OnToastClosed(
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
            (PauseOnPointerOver && (entry.Control.IsPointerOver || IsPlacementPausedByHover(entry.Placement))))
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
        if (entry is { IsClosing: false, IsLifetimeRunning: false } &&
            !IsPlacementPausedByHover(entry.Placement))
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
                Easing = ReflowAnimationEasing,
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
        if (StackOrder == ToastStackOrder.NewestOnTop)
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
            if (!existing.IsActive || existing.IsClosing || existing.UsesCustomTransition)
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
            if (!existing.IsActive || existing.IsClosing || existing.UsesCustomTransition)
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
            Easing easing = ReflowAnimationEasing;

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

        if (StackOrder == ToastStackOrder.NewestOnTop)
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
        ResetAllPlacementStackStates();
        ActiveCount = 0;
        ClearPanelChildren();

        foreach (ToastEntry entry in activeEntries)
        {
            OnToastClosed(
                new ToastClosedEventArgs(
                    entry.Presentation.Id,
                    entry.Presentation.Request,
                    ToastDismissReason.HostDetached));
        }

        foreach (ToastPresentation presentation in waiting)
        {
            OnToastClosed(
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
        if (entry.UsesCustomTransition)
        {
            entry.ActiveCustomTransition?.Cancel(this, null, entry.Control);
        }
        else
        {
            OverlayCompositionAnimator.StopAll(entry.Control, finalTranslation: OverlayCompositionAnimator.ZeroVector);
        }
        entry.Control.DismissRequested -= OnToastDismissRequested;
        entry.Control.PointerEntered -= OnToastPointerEntered;
        entry.Control.PointerExited -= OnToastPointerExited;
        entry.Control.Clip = null;
        entry.Control.ZIndex = 0;
        entry.Control.IsHitTestVisible = true;
        entry.Control.SetStackVisualState(isStacked: false, isFront: false, isHidden: false);
        GetPanel(entry.Placement)?.Children.Remove(entry.Control);
        if (!entry.UsesCustomTransition)
        {
            entry.Control.Transitions = null;
            entry.Transform.Transitions = null;
            entry.ReflowTransform.Transitions = null;
            entry.StackScale.Transitions = null;
            entry.StackTilt.Transitions = null;
        }
    }

    private void ClearPanelChildren()
    {
        foreach (StackPanel? panel in GetPanels())
        {
            panel?.Children.Clear();
        }
    }

    private TimeSpan GetStackExpandDuration() =>
        IsAnimationEnabled ? StackExpandDuration : TimeSpan.Zero;

    private static bool IsBottomPlacement(ToastPlacement placement) =>
        placement is ToastPlacement.BottomLeft or ToastPlacement.BottomCenter or ToastPlacement.BottomRight;

    private static RelativePoint GetStackTransformOrigin(ToastPlacement placement) =>
        IsBottomPlacement(placement)
            ? new RelativePoint(0.5, 0.0, RelativeUnit.Relative)
            : new RelativePoint(0.5, 1.0, RelativeUnit.Relative);

    private static int GetPlacementIndex(ToastPlacement placement) => placement switch
    {
        ToastPlacement.TopLeft => 0,
        ToastPlacement.TopCenter => 1,
        ToastPlacement.TopRight => 2,
        ToastPlacement.BottomLeft => 3,
        ToastPlacement.BottomCenter => 4,
        ToastPlacement.BottomRight => 5,
        _ => 2,
    };

    private static ToastPlacement GetPlacementFromIndex(int index) => index switch
    {
        0 => ToastPlacement.TopLeft,
        1 => ToastPlacement.TopCenter,
        2 => ToastPlacement.TopRight,
        3 => ToastPlacement.BottomLeft,
        4 => ToastPlacement.BottomCenter,
        5 => ToastPlacement.BottomRight,
        _ => ToastPlacement.TopRight,
    };

    private ToastPlacement? TryGetPlacementForPanel(object? panel)
    {
        if (ReferenceEquals(panel, _topLeft)) return ToastPlacement.TopLeft;
        if (ReferenceEquals(panel, _topCenter)) return ToastPlacement.TopCenter;
        if (ReferenceEquals(panel, _topRight)) return ToastPlacement.TopRight;
        if (ReferenceEquals(panel, _bottomLeft)) return ToastPlacement.BottomLeft;
        if (ReferenceEquals(panel, _bottomCenter)) return ToastPlacement.BottomCenter;
        if (ReferenceEquals(panel, _bottomRight)) return ToastPlacement.BottomRight;
        return null;
    }

    private PlacementStackState GetPlacementState(ToastPlacement placement) =>
        _placementStates[GetPlacementIndex(placement)];

    private bool IsPlacementPausedByHover(ToastPlacement placement)
    {
        if (StackLayoutMode != ToastStackLayoutMode.Stacked || !PauseOnPointerOver)
        {
            return false;
        }

        PlacementStackState state = GetPlacementState(placement);
        return state.IsPointerOver && state.IsExpanded;
    }

    private void AttachPanelEventHandlers()
    {
        for (int i = 0; i < 6; i++)
        {
            ToastPlacement placement = GetPlacementFromIndex(i);
            StackPanel? panel = GetPanel(placement);
            if (panel is null)
            {
                continue;
            }

            panel.PointerEntered += OnPanelPointerEntered;
            panel.PointerExited += OnPanelPointerExited;
            if (panel is ToastStackPanel stackPanel)
            {
                stackPanel.IsBottomAnchored = IsBottomPlacement(placement);
                stackPanel.StackedArranged += OnStackedPanelArranged;
            }
        }
    }

    private void DetachPanelEventHandlers()
    {
        for (int i = 0; i < 6; i++)
        {
            _placementStates[i].DisposeCollapseTimer();
            StackPanel? panel = GetPanel(GetPlacementFromIndex(i));
            if (panel is null)
            {
                continue;
            }

            panel.PointerEntered -= OnPanelPointerEntered;
            panel.PointerExited -= OnPanelPointerExited;
            if (panel is ToastStackPanel stackPanel)
            {
                stackPanel.StackedArranged -= OnStackedPanelArranged;
            }
        }
    }

    private void SyncAllPanelStackConfigs()
    {
        bool isStacked = StackLayoutMode == ToastStackLayoutMode.Stacked;
        for (int i = 0; i < 6; i++)
        {
            ToastPlacement placement = GetPlacementFromIndex(i);
            StackPanel? panel = GetPanel(placement);
            if (panel is ToastStackPanel stackPanel)
            {
                stackPanel.IsStackedLayout = isStacked;
                stackPanel.IsBottomAnchored = IsBottomPlacement(placement);
                stackPanel.IsExpanded = _placementStates[i].IsExpanded;
                stackPanel.MaxStackedVisible = MaxStackedVisible;
                stackPanel.StackPeekOffset = StackPeekOffset;
                stackPanel.StackOrder = StackOrder;
            }

            UpdatePanelHitTestBackground(placement);
        }
    }

    private void UpdatePanelHitTestBackground(ToastPlacement placement)
    {
        StackPanel? panel = GetPanel(placement);
        if (panel is null)
        {
            return;
        }

        bool needsHitSurface = StackLayoutMode == ToastStackLayoutMode.Stacked && panel.Children.Count > 0;
        panel.Background = needsHitSurface ? Brushes.Transparent : null;
    }

    private void OnStackLayoutModeChanged()
    {
        bool isStacked = StackLayoutMode == ToastStackLayoutMode.Stacked;
        if (!isStacked)
        {
            ResetAllPlacementStackStates();
        }
        else if (_isExplicitlyExpanded)
        {
            for (int i = 0; i < 6; i++)
            {
                StackPanel? panel = GetPanel(GetPlacementFromIndex(i));
                _placementStates[i].IsExpanded = panel is { Children.Count: > 0 };
            }
        }

        SyncAllPanelStackConfigs();

        for (int i = 0; i < _activeEntries.Count; i++)
        {
            ToastEntry entry = _activeEntries[i];
            if (!entry.HasUserHorizontalAlignment)
            {
                entry.Control.HorizontalAlignment = isStacked
                    ? HorizontalAlignment.Stretch
                    : GetToastHorizontalAlignment(entry.Placement);
            }

            if (entry.UsesCustomTransition)
            {
                continue;
            }

            entry.Control.RenderTransformOrigin = isStacked
                ? GetStackTransformOrigin(entry.Placement)
                : RelativePoint.Center;
            if (!isStacked)
            {
                ResetEntryStackVisuals(entry);
            }
        }

        if (isStacked)
        {
            ApplyAllStackedVisuals(animate: GetStackExpandDuration() > TimeSpan.Zero);
        }

        SyncHostStackExpandedState();
    }

    private void OnStackConfigurationChanged(bool animate)
    {
        SyncAllPanelStackConfigs();
        if (StackLayoutMode == ToastStackLayoutMode.Stacked)
        {
            ApplyAllStackedVisuals(animate: animate && GetStackExpandDuration() > TimeSpan.Zero);
        }
    }

    private void OnIsStackExpandedChanged(bool expanded)
    {
        if (_isSyncingStackExpanded)
        {
            return;
        }

        _isExplicitlyExpanded = expanded;
        PseudoClasses.Set(":stack-expanded", expanded);

        if (StackLayoutMode != ToastStackLayoutMode.Stacked)
        {
            return;
        }

        bool animate = GetStackExpandDuration() > TimeSpan.Zero;
        for (int i = 0; i < 6; i++)
        {
            ToastPlacement placement = GetPlacementFromIndex(i);
            PlacementStackState state = _placementStates[i];
            state.DisposeCollapseTimer();
            StackPanel? panel = GetPanel(placement);
            bool targetExpanded = expanded && panel is { Children.Count: > 0 };
            if (state.IsExpanded != targetExpanded)
            {
                SetPlacementExpanded(placement, targetExpanded, animate, syncHostProperty: false);
            }
        }
    }

    private void OnPanelPointerEntered(object? sender, PointerEventArgs e)
    {
        if (StackLayoutMode != ToastStackLayoutMode.Stacked || !ExpandStackOnPointerOver)
        {
            return;
        }

        if (TryGetPlacementForPanel(sender) is not { } placement)
        {
            return;
        }

        StackPanel? panel = GetPanel(placement);
        if (panel is null || panel.Children.Count == 0)
        {
            return;
        }

        PlacementStackState state = GetPlacementState(placement);
        state.IsPointerOver = true;
        state.DisposeCollapseTimer();

        if (!state.IsExpanded)
        {
            SetPlacementExpanded(placement, expanded: true, animate: GetStackExpandDuration() > TimeSpan.Zero);
        }

        if (PauseOnPointerOver)
        {
            PausePlacementLifetimes(placement);
        }
    }

    private void OnPanelPointerExited(object? sender, PointerEventArgs e)
    {
        if (TryGetPlacementForPanel(sender) is not { } placement)
        {
            return;
        }

        PlacementStackState state = GetPlacementState(placement);
        state.IsPointerOver = false;

        if (StackLayoutMode != ToastStackLayoutMode.Stacked || !ExpandStackOnPointerOver)
        {
            return;
        }

        if (_isExplicitlyExpanded)
        {
            if (PauseOnPointerOver)
            {
                ResumePlacementLifetimes(placement);
            }

            return;
        }

        TimeSpan delay = StackCollapseDelay;
        if (delay <= TimeSpan.Zero)
        {
            CollapsePlacementAfterHover(placement);
            return;
        }

        state.DisposeCollapseTimer();
        IDisposable? timer = null;
        timer = DispatcherTimer.RunOnce(
            () =>
            {
                if (ReferenceEquals(state.CollapseTimer, timer))
                {
                    state.CollapseTimer = null;
                }

                if (!state.IsPointerOver && !_isExplicitlyExpanded)
                {
                    CollapsePlacementAfterHover(placement);
                }
            },
            delay,
            DispatcherPriority.Normal);
        state.CollapseTimer = timer;
    }

    private void CollapsePlacementAfterHover(ToastPlacement placement)
    {
        SetPlacementExpanded(placement, expanded: false, animate: GetStackExpandDuration() > TimeSpan.Zero);
        if (PauseOnPointerOver)
        {
            ResumePlacementLifetimes(placement);
        }
    }

    private void PausePlacementLifetimes(ToastPlacement placement)
    {
        for (int i = 0; i < _activeEntries.Count; i++)
        {
            ToastEntry entry = _activeEntries[i];
            if (entry.Placement == placement && !entry.IsClosing)
            {
                StopLifetime(entry, preserveRemaining: true);
            }
        }
    }

    private void ResumePlacementLifetimes(ToastPlacement placement)
    {
        for (int i = 0; i < _activeEntries.Count; i++)
        {
            ToastEntry entry = _activeEntries[i];
            if (entry.Placement == placement &&
                !entry.IsClosing &&
                !entry.IsLifetimeRunning &&
                !entry.Control.IsPointerOver)
            {
                StartLifetime(entry);
            }
        }
    }

    private void SetPlacementExpanded(
        ToastPlacement placement,
        bool expanded,
        bool animate,
        bool syncHostProperty = true)
    {
        PlacementStackState state = GetPlacementState(placement);
        if (state.IsExpanded == expanded)
        {
            return;
        }

        PrepareStackedTransition(placement, animate);
        state.IsExpanded = expanded;

        if (GetPanel(placement) is ToastStackPanel stackPanel)
        {
            stackPanel.IsExpanded = expanded;
        }

        ApplyStackedVisuals(placement, animate);

        if (syncHostProperty)
        {
            SyncHostStackExpandedState();
        }
    }

    private void SyncHostStackExpandedState()
    {
        bool anyExpanded = false;
        for (int i = 0; i < _placementStates.Length; i++)
        {
            if (_placementStates[i].IsExpanded)
            {
                anyExpanded = true;
                break;
            }
        }

        PseudoClasses.Set(":stack-expanded", anyExpanded);
        if (IsStackExpanded != anyExpanded)
        {
            _isSyncingStackExpanded = true;
            try
            {
                SetCurrentValue(IsStackExpandedProperty, anyExpanded);
            }
            finally
            {
                _isSyncingStackExpanded = false;
            }
        }
    }

    private void ResetAllPlacementStackStates()
    {
        for (int i = 0; i < _placementStates.Length; i++)
        {
            PlacementStackState state = _placementStates[i];
            state.DisposeCollapseTimer();
            state.IsPointerOver = false;
            state.IsExpanded = false;
            state.PendingFlipAnchorPositions = null;
            state.AnimateNextArrange = false;

            ToastPlacement placement = GetPlacementFromIndex(i);
            if (GetPanel(placement) is ToastStackPanel stackPanel)
            {
                stackPanel.IsExpanded = false;
                stackPanel.Background = null;
            }
        }

        SyncHostStackExpandedState();
    }

    private void PrepareStackedTransition(ToastPlacement placement, bool animate)
    {
        StackPanel? panel = GetPanel(placement);
        PlacementStackState state = GetPlacementState(placement);
        if (panel is null || panel.Bounds.Height <= 0 || panel.Children.Count == 0)
        {
            state.PendingFlipAnchorPositions = null;
            state.AnimateNextArrange = animate;
            return;
        }

        bool isBottom = IsBottomPlacement(placement);
        double panelHeight = panel.Bounds.Height;
        Dictionary<ToastEntry, double> anchors = new(panel.Children.Count);

        for (int i = 0; i < _activeEntries.Count; i++)
        {
            ToastEntry entry = _activeEntries[i];
            if (entry.Placement != placement || entry.UsesCustomTransition || entry.IsClosing || entry.IsEntryPending)
            {
                continue;
            }

            if (entry.Control.Bounds.Height <= 0)
            {
                continue;
            }

            double reflowY = entry.ReflowTransform.Y;
            double anchor = isBottom
                ? (panelHeight - entry.Control.Bounds.Top) - reflowY
                : entry.Control.Bounds.Top + reflowY;
            anchors[entry] = anchor;
        }

        state.PendingFlipAnchorPositions = anchors;
        state.AnimateNextArrange = animate;
    }

    private void OnStackedPanelArranged(ToastStackPanel panel, Size finalSize)
    {
        if (StackLayoutMode != ToastStackLayoutMode.Stacked ||
            TryGetPlacementForPanel(panel) is not { } placement)
        {
            return;
        }

        PlacementStackState state = GetPlacementState(placement);
        Dictionary<ToastEntry, double>? oldAnchors = state.PendingFlipAnchorPositions;
        bool animate = state.AnimateNextArrange && GetStackExpandDuration() > TimeSpan.Zero;
        state.PendingFlipAnchorPositions = null;
        state.AnimateNextArrange = false;

        bool isBottom = IsBottomPlacement(placement);
        TimeSpan duration = animate ? StackExpandDuration : TimeSpan.Zero;

        if (oldAnchors is { Count: > 0 } && animate)
        {
            foreach (KeyValuePair<ToastEntry, double> pair in oldAnchors)
            {
                ToastEntry entry = pair.Key;
                if (!entry.IsActive || entry.IsClosing || entry.UsesCustomTransition || entry.IsEntryPending)
                {
                    continue;
                }

                double newAnchor = isBottom
                    ? finalSize.Height - entry.Control.Bounds.Top
                    : entry.Control.Bounds.Top;
                double deltaY = isBottom
                    ? newAnchor - pair.Value
                    : pair.Value - newAnchor;

                if (Math.Abs(deltaY) <= 0.25)
                {
                    continue;
                }

                entry.ReflowTransform.Transitions = null;
                entry.ReflowTransform.Y = deltaY;
                ConfigureStackReflowTransition(entry, duration);
                entry.ReflowTransform.Y = 0;
            }
        }
        else
        {
            for (int i = 0; i < _activeEntries.Count; i++)
            {
                ToastEntry entry = _activeEntries[i];
                if (entry.Placement == placement && !entry.UsesCustomTransition && !entry.IsClosing)
                {
                    entry.ReflowTransform.Transitions = null;
                    entry.ReflowTransform.Y = 0;
                }
            }
        }

        UpdateStackedOverhangClips(placement, panel, finalSize.Height);
    }

    private void HandleStackedPlacementCountChanged(ToastPlacement placement, bool animate)
    {
        StackPanel? panel = GetPanel(placement);
        PlacementStackState state = GetPlacementState(placement);
        UpdatePanelHitTestBackground(placement);

        if (panel is null || panel.Children.Count == 0)
        {
            state.DisposeCollapseTimer();
            state.IsPointerOver = false;
            state.IsExpanded = false;
            state.PendingFlipAnchorPositions = null;
            state.AnimateNextArrange = false;
            if (panel is ToastStackPanel stackPanel)
            {
                stackPanel.IsExpanded = false;
            }

            SyncHostStackExpandedState();
            return;
        }

        ApplyStackedVisuals(placement, animate);
    }

    private void ApplyAllStackedVisuals(bool animate)
    {
        for (int i = 0; i < 6; i++)
        {
            ToastPlacement placement = GetPlacementFromIndex(i);
            if (GetPanel(placement) is { Children.Count: > 0 })
            {
                ApplyStackedVisuals(placement, animate);
            }
        }
    }

    private void ApplyInitialStackedVisualsForNewEntry(ToastEntry entry)
    {
        if (entry.UsesCustomTransition || GetPanel(entry.Placement) is not { } panel)
        {
            return;
        }

        int count = panel.Children.Count;
        int childIndex = panel.Children.IndexOf(entry.Control);
        if (childIndex < 0 || count <= 0)
        {
            return;
        }

        bool isBottom = IsBottomPlacement(entry.Placement);
        int depth = panel is ToastStackPanel sp
            ? sp.GetDepthIndex(childIndex, count)
            : childIndex;
        bool isExpanded = GetPlacementState(entry.Placement).IsExpanded;
        (double scale, double angleX, double opacity, bool isHidden) = ComputeStackTargets(depth, isExpanded, isBottom);

        entry.TargetOpacity = opacity;
        entry.Control.ZIndex = Math.Max(0, count - depth);
        entry.StackScale.Transitions = null;
        entry.StackScale.ScaleX = scale;
        entry.StackScale.ScaleY = scale;
        entry.StackTilt.Transitions = null;
        entry.StackTilt.AngleX = angleX;
        entry.Control.IsHitTestVisible = isExpanded || depth == 0;
        entry.Control.SetStackVisualState(isStacked: !isExpanded, isFront: depth == 0, isHidden: !isExpanded && isHidden);

        if (!entry.IsEntryPending)
        {
            entry.Control.Opacity = opacity;
        }
    }

    private void ApplyStackedVisuals(ToastPlacement placement, bool animate)
    {
        if (StackLayoutMode != ToastStackLayoutMode.Stacked || GetPanel(placement) is not { } panel)
        {
            return;
        }

        int count = panel.Children.Count;
        if (count == 0)
        {
            return;
        }

        bool isBottom = IsBottomPlacement(placement);
        bool isExpanded = GetPlacementState(placement).IsExpanded;
        TimeSpan duration = animate && IsAnimationEnabled ? StackExpandDuration : TimeSpan.Zero;
        ToastStackPanel? stackPanel = panel as ToastStackPanel;

        for (int i = 0; i < count; i++)
        {
            if (panel.Children[i] is not Toast toastControl)
            {
                continue;
            }

            ToastEntry? entry = FindEntry(toastControl);
            if (entry is null || entry.UsesCustomTransition || entry.IsClosing)
            {
                continue;
            }

            int depth = stackPanel is not null ? stackPanel.GetDepthIndex(i, count) : i;
            (double targetScale, double targetAngleX, double targetOpacity, bool isHidden) =
                ComputeStackTargets(depth, isExpanded, isBottom);

            entry.TargetOpacity = targetOpacity;
            toastControl.ZIndex = Math.Max(0, count - depth);
            toastControl.IsHitTestVisible = isExpanded || depth == 0;
            toastControl.SetStackVisualState(isStacked: !isExpanded, isFront: depth == 0, isHidden: !isExpanded && isHidden);

            ConfigureStackTransformTransitions(entry, duration);
            entry.StackScale.ScaleX = targetScale;
            entry.StackScale.ScaleY = targetScale;
            entry.StackTilt.AngleX = targetAngleX;

            if (!entry.IsEntryPending && !entry.IsEntryAnimating)
            {
                if (entry.IsCompositionOpacityActive)
                {
                    float currentOpacity = GetCurrentOpacity(entry);
                    entry.IsCompositionOpacityActive = false;
                    OverlayCompositionAnimator.StopOpacity(toastControl, currentOpacity);
                    OverlayCompositionAnimator.SetOpacityWithoutTransition(toastControl, currentOpacity);
                }

                ConfigureStackOpacityTransition(entry, duration);
                toastControl.Opacity = targetOpacity;
            }
        }

        if (stackPanel is not null && panel.Bounds.Height > 0)
        {
            UpdateStackedOverhangClips(placement, stackPanel, panel.Bounds.Height);
        }
    }

    private void UpdateStackedOverhangClips(ToastPlacement placement, ToastStackPanel panel, double panelHeight)
    {
        bool isExpanded = GetPlacementState(placement).IsExpanded;
        bool isBottom = IsBottomPlacement(placement);
        int count = panel.Children.Count;
        const double shadowPad = 48.0;

        for (int i = 0; i < count; i++)
        {
            if (panel.Children[i] is not Toast toast)
            {
                continue;
            }

            int depth = panel.GetDepthIndex(i, count);
            if (isExpanded || depth == 0 || toast.Bounds.Width <= 0 || toast.Bounds.Height <= 0)
            {
                toast.Clip = null;
                continue;
            }

            if (!isBottom && toast.Bounds.Top < -0.5)
            {
                double clipTop = -toast.Bounds.Top;
                double clipHeight = Math.Max(0, toast.Bounds.Height - clipTop) + shadowPad;
                toast.Clip = new RectangleGeometry(new Rect(-shadowPad, clipTop, toast.Bounds.Width + (shadowPad * 2), clipHeight));
            }
            else if (isBottom && toast.Bounds.Bottom > panelHeight + 0.5)
            {
                double visibleHeight = Math.Max(0, panelHeight - toast.Bounds.Top);
                toast.Clip = new RectangleGeometry(new Rect(-shadowPad, -shadowPad, toast.Bounds.Width + (shadowPad * 2), visibleHeight + shadowPad));
            }
            else
            {
                toast.Clip = null;
            }
        }
    }

    private (double Scale, double AngleX, double Opacity, bool IsHidden) ComputeStackTargets(
        int depth,
        bool isExpanded,
        bool isBottom)
    {
        if (isExpanded || depth <= 0)
        {
            return (1.0, 0.0, 1.0, false);
        }

        int maxVisible = Math.Max(1, MaxStackedVisible);
        bool isHidden = depth >= maxVisible;
        int visualDepth = Math.Min(depth, maxVisible);
        double scale = Math.Max(0.5, 1.0 - (visualDepth * StackScaleStep));
        double sign = isBottom ? -1.0 : 1.0;
        double angleX = sign * visualDepth * StackTiltAngle;
        double opacity = isHidden ? 0.0 : Math.Clamp(1.0 - (depth * StackOpacityStep), 0.0, 1.0);
        return (scale, angleX, opacity, isHidden);
    }

    private void ConfigureStackTransformTransitions(ToastEntry entry, TimeSpan duration)
    {
        if (duration <= TimeSpan.Zero)
        {
            entry.StackScale.Transitions = null;
            entry.StackTilt.Transitions = null;
            return;
        }

        Easing easing = StackExpandEasing;
        entry.StackScale.Transitions = new Transitions
        {
            new DoubleTransition
            {
                Property = ScaleTransform.ScaleXProperty,
                Duration = duration,
                Easing = easing,
            },
            new DoubleTransition
            {
                Property = ScaleTransform.ScaleYProperty,
                Duration = duration,
                Easing = easing,
            },
        };
        entry.StackTilt.Transitions = new Transitions
        {
            new DoubleTransition
            {
                Property = Rotate3DTransform.AngleXProperty,
                Duration = duration,
                Easing = easing,
            },
        };
    }

    private void ConfigureStackReflowTransition(ToastEntry entry, TimeSpan duration)
    {
        if (duration <= TimeSpan.Zero)
        {
            entry.ReflowTransform.Transitions = null;
            return;
        }

        entry.ReflowTransform.Transitions = new Transitions
        {
            new DoubleTransition
            {
                Property = TranslateTransform.YProperty,
                Duration = duration,
                Easing = StackExpandEasing,
            },
        };
    }

    private void ConfigureStackOpacityTransition(ToastEntry entry, TimeSpan duration)
    {
        if (duration <= TimeSpan.Zero)
        {
            entry.Control.Transitions = null;
            return;
        }

        entry.Control.Transitions = new Transitions
        {
            new DoubleTransition
            {
                Property = Visual.OpacityProperty,
                Duration = duration,
                Easing = StackExpandEasing,
            },
        };
    }

    private void ResetEntryStackVisuals(ToastEntry entry)
    {
        entry.TargetOpacity = 1.0;
        entry.StackScale.Transitions = null;
        entry.StackScale.ScaleX = 1.0;
        entry.StackScale.ScaleY = 1.0;
        entry.StackTilt.Transitions = null;
        entry.StackTilt.AngleX = 0.0;
        entry.ReflowTransform.Transitions = null;
        entry.ReflowTransform.Y = 0;
        ConfigureReflowTransition(entry);
        entry.Control.Clip = null;
        entry.Control.ZIndex = 0;
        entry.Control.IsHitTestVisible = true;
        entry.Control.SetStackVisualState(isStacked: false, isFront: false, isHidden: false);
        if (!entry.IsEntryPending && !entry.IsEntryAnimating && !entry.IsClosing)
        {
            entry.Control.Opacity = 1.0;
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

    private sealed class PlacementStackState
    {
        public bool IsPointerOver { get; set; }

        public bool IsExpanded { get; set; }

        public IDisposable? CollapseTimer { get; set; }

        public Dictionary<ToastEntry, double>? PendingFlipAnchorPositions { get; set; }

        public bool AnimateNextArrange { get; set; }

        public void DisposeCollapseTimer()
        {
            CollapseTimer?.Dispose();
            CollapseTimer = null;
        }
    }

    private sealed class ToastEntry(
        ToastPresentation presentation,
        Toast control,
        TranslateTransform transform,
        TranslateTransform reflowTransform,
        ScaleTransform stackScale,
        Rotate3DTransform stackTilt,
        ToastPlacement placement,
        TimeSpan duration)
    {
        public ToastPresentation Presentation { get; } = presentation;

        public Toast Control { get; } = control;

        public TranslateTransform Transform { get; } = transform;

        public TranslateTransform ReflowTransform { get; } = reflowTransform;

        public ScaleTransform StackScale { get; } = stackScale;

        public Rotate3DTransform StackTilt { get; } = stackTilt;

        public ToastPlacement Placement { get; } = placement;

        public double TargetOpacity { get; set; } = 1.0;

        public TimeSpan Remaining { get; set; } = duration;

        public long? ExpiresAtTimestamp { get; set; }

        public bool IsLifetimeRunning => ExpiresAtTimestamp.HasValue;

        public IDisposable? PendingTimer { get; set; }

        public bool IsActive { get; set; } = true;

        public bool IsClosing { get; set; }

        public bool IsEntryPending { get; set; }

        public bool IsEntryAnimating { get; set; }

        public bool HasUserHorizontalAlignment { get; set; }

        public bool UsesCustomTransition { get; set; }

        public IOverlayTransition? ActiveCustomTransition { get; set; }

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
