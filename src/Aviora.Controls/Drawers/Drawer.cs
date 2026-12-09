using System.Diagnostics;
using System.Windows.Input;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Aviora.Controls.Internal;
using Aviora.Controls.Presentation;
using Aviora.Presentation.Drawers;
using DrawerPlacement = Aviora.Presentation.Drawers.DrawerPlacement;

namespace Aviora.Controls;

/// <summary>
/// Hosts primary content and presents secondary content from any edge.
/// </summary>
[TemplatePart(RootPartName, typeof(Grid))]
[TemplatePart(ContentPresenterPartName, typeof(ContentPresenter))]
[TemplatePart(OverlayPartName, typeof(Border))]
[TemplatePart(PaneSurfacePartName, typeof(Border))]
[TemplatePart(PanePartName, typeof(ContentControl))]
[PseudoClasses(":open", ":closed", ":presented", ":left", ":top", ":right", ":bottom", ":overlay", ":push", ":overlay-visible")]
public class Drawer : ContentControl, IDrawerHost
{
    /// <summary>The default identifier used to match service requests to a host.</summary>
    public const string DefaultHostId = DrawerHost.DefaultId;
    internal const string RootPartName = "PART_Root";
    internal const string ContentPresenterPartName = "PART_ContentPresenter";
    internal const string OverlayPartName = "PART_Overlay";
    internal const string PaneSurfacePartName = "PART_PaneSurface";
    internal const string PanePartName = "PART_Pane";

    /// <summary>Defines the <see cref="DrawerContent"/> property.</summary>
    public static readonly StyledProperty<object?> DrawerContentProperty =
        AvaloniaProperty.Register<Drawer, object?>(nameof(DrawerContent));

    /// <summary>Defines the <see cref="DrawerContentTemplate"/> property.</summary>
    public static readonly StyledProperty<IDataTemplate?> DrawerContentTemplateProperty =
        AvaloniaProperty.Register<Drawer, IDataTemplate?>(nameof(DrawerContentTemplate));

    /// <summary>Defines the <see cref="IsOpen"/> property.</summary>
    public static readonly StyledProperty<bool> IsOpenProperty =
        AvaloniaProperty.Register<Drawer, bool>(nameof(IsOpen), defaultBindingMode: Avalonia.Data.BindingMode.TwoWay);

    /// <summary>Defines the <see cref="Placement"/> property.</summary>
    public static readonly StyledProperty<DrawerPlacement> PlacementProperty =
        AvaloniaProperty.Register<Drawer, DrawerPlacement>(nameof(Placement), DrawerPlacement.Right);

    /// <summary>Defines the <see cref="DisplayMode"/> property.</summary>
    public static readonly StyledProperty<DrawerDisplayMode> DisplayModeProperty =
        AvaloniaProperty.Register<Drawer, DrawerDisplayMode>(nameof(DisplayMode));

    /// <summary>Defines the <see cref="DrawerSize"/> property.</summary>
    public static readonly StyledProperty<double> DrawerSizeProperty =
        AvaloniaProperty.Register<Drawer, double>(nameof(DrawerSize), double.NaN, validate: value => double.IsNaN(value) || value >= 0);

    /// <summary>Defines the <see cref="MinDrawerSize"/> property.</summary>
    public static readonly StyledProperty<double> MinDrawerSizeProperty =
        AvaloniaProperty.Register<Drawer, double>(nameof(MinDrawerSize), 0, validate: value => value >= 0);

    /// <summary>Defines the <see cref="MaxDrawerSize"/> property.</summary>
    public static readonly StyledProperty<double> MaxDrawerSizeProperty =
        AvaloniaProperty.Register<Drawer, double>(nameof(MaxDrawerSize), double.PositiveInfinity, validate: value => value >= 0);

    /// <summary>Defines the <see cref="IsLightDismissEnabled"/> property.</summary>
    public static readonly StyledProperty<bool> IsLightDismissEnabledProperty =
        AvaloniaProperty.Register<Drawer, bool>(nameof(IsLightDismissEnabled), true);

    /// <summary>Defines the <see cref="IsEscapeKeyEnabled"/> property.</summary>
    public static readonly StyledProperty<bool> IsEscapeKeyEnabledProperty =
        AvaloniaProperty.Register<Drawer, bool>(nameof(IsEscapeKeyEnabled), true);

    /// <summary>Defines the <see cref="IsOverlayVisible"/> property.</summary>
    public static readonly StyledProperty<bool> IsOverlayVisibleProperty =
        AvaloniaProperty.Register<Drawer, bool>(nameof(IsOverlayVisible), true);

    /// <summary>Defines the <see cref="OverlayBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> OverlayBrushProperty =
        AvaloniaProperty.Register<Drawer, IBrush?>(nameof(OverlayBrush), new ImmutableSolidColorBrush(Color.FromArgb(112, 0, 0, 0)));

    /// <summary>Defines the <see cref="SurfaceBackground"/> property.</summary>
    public static readonly StyledProperty<IBrush?> SurfaceBackgroundProperty =
        AvaloniaProperty.Register<Drawer, IBrush?>(nameof(SurfaceBackground));

    /// <summary>Defines the <see cref="SurfaceBorderBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> SurfaceBorderBrushProperty =
        AvaloniaProperty.Register<Drawer, IBrush?>(nameof(SurfaceBorderBrush));

    /// <summary>Defines the <see cref="SurfaceBorderThickness"/> property.</summary>
    public static readonly StyledProperty<Thickness> SurfaceBorderThicknessProperty =
        AvaloniaProperty.Register<Drawer, Thickness>(nameof(SurfaceBorderThickness));

    /// <summary>Defines the <see cref="SurfacePadding"/> property.</summary>
    public static readonly StyledProperty<Thickness> SurfacePaddingProperty =
        AvaloniaProperty.Register<Drawer, Thickness>(nameof(SurfacePadding));

    /// <summary>Defines the <see cref="SurfaceMargin"/> property.</summary>
    public static readonly StyledProperty<Thickness> SurfaceMarginProperty =
        AvaloniaProperty.Register<Drawer, Thickness>(nameof(SurfaceMargin));

    /// <summary>Defines the <see cref="Service"/> property.</summary>
    public static readonly StyledProperty<IDrawerHostService?> ServiceProperty =
        AvaloniaProperty.Register<Drawer, IDrawerHostService?>(nameof(Service));

    /// <summary>Defines the <see cref="HostId"/> property.</summary>
    public static readonly StyledProperty<string> HostIdProperty =
        AvaloniaProperty.Register<Drawer, string>(nameof(HostId), DefaultHostId, validate: value => !string.IsNullOrWhiteSpace(value));

    /// <summary>Defines the <see cref="IsAnimationEnabled"/> property.</summary>
    public static readonly StyledProperty<bool> IsAnimationEnabledProperty =
        AvaloniaProperty.Register<Drawer, bool>(nameof(IsAnimationEnabled), true);

    /// <summary>Defines the <see cref="PaneAnimationDuration"/> property.</summary>
    public static readonly StyledProperty<TimeSpan> PaneAnimationDurationProperty =
        AvaloniaProperty.Register<Drawer, TimeSpan>(nameof(PaneAnimationDuration), TimeSpan.FromMilliseconds(260),
            validate: value => value >= TimeSpan.Zero);

    /// <summary>Defines the <see cref="OverlayAnimationDuration"/> property.</summary>
    public static readonly StyledProperty<TimeSpan> OverlayAnimationDurationProperty =
        AvaloniaProperty.Register<Drawer, TimeSpan>(nameof(OverlayAnimationDuration), TimeSpan.FromMilliseconds(180),
            validate: value => value >= TimeSpan.Zero);

    /// <summary>Defines the <see cref="PaneAnimationEasing"/> property.</summary>
    public static readonly StyledProperty<Easing> PaneAnimationEasingProperty =
        AvaloniaProperty.Register<Drawer, Easing>(nameof(PaneAnimationEasing), new CubicEaseOut());

    /// <summary>Provides compatibility for the former <c>PaneEasing</c> styled property.</summary>
    [Obsolete("Use PaneAnimationEasingProperty instead.")]
    public static readonly StyledProperty<Easing> PaneEasingProperty = PaneAnimationEasingProperty;

    /// <summary>Defines the <see cref="OverlayAnimationEasing"/> property.</summary>
    public static readonly StyledProperty<Easing> OverlayAnimationEasingProperty =
        AvaloniaProperty.Register<Drawer, Easing>(nameof(OverlayAnimationEasing), new CubicEaseOut());

    /// <summary>Provides compatibility for the former <c>OverlayEasing</c> styled property.</summary>
    [Obsolete("Use OverlayAnimationEasingProperty instead.")]
    public static readonly StyledProperty<Easing> OverlayEasingProperty = OverlayAnimationEasingProperty;

    /// <summary>Defines the <see cref="SurfaceCornerRadius"/> property.</summary>
    public static readonly StyledProperty<CornerRadius> SurfaceCornerRadiusProperty =
        AvaloniaProperty.Register<Drawer, CornerRadius>(nameof(SurfaceCornerRadius));

    /// <summary>Defines the <see cref="SurfaceBoxShadow"/> property.</summary>
    public static readonly StyledProperty<BoxShadows> SurfaceBoxShadowProperty =
        AvaloniaProperty.Register<Drawer, BoxShadows>(nameof(SurfaceBoxShadow));

    /// <summary>Defines the <see cref="CloseOverlayAutomationName"/> property.</summary>
    public static readonly StyledProperty<string> CloseOverlayAutomationNameProperty =
        AvaloniaProperty.Register<Drawer, string>(nameof(CloseOverlayAutomationName), "Close drawer");

    /// <summary>Defines the <see cref="OverlayTransition"/> property.</summary>
    public static readonly StyledProperty<IOverlayTransition?> OverlayTransitionProperty =
        AvaloniaProperty.Register<Drawer, IOverlayTransition?>(nameof(OverlayTransition));

    private ContentPresenter? _contentPresenter;
    private Border? _overlay;
    private Grid? _root;
    private ContentControl? _pane;
    private IInputElement? _previousFocus;
    private DrawerRequest? _activeRequest;
    private HostOptions? _hostOptions;
    private IDrawerHostService? _attachedService;
    private string? _attachedHostId;
    private Border? _paneSurface;
    private TranslateTransform? _paneTransform;
    private IOverlayTransition? _activeCustomTransition;
    private bool _isBackgroundTabNavigationSuppressed;
    private KeyboardNavigationMode _savedBackgroundTabNavigation;
    private bool _isPaneTabNavigationOverridden;
    private KeyboardNavigationMode _savedPaneTabNavigation;
    private IDisposable? _openedTimer;
    private IDisposable? _closeTimer;
    private IDisposable? _overlayAnimTimer;
    private readonly CloseDrawerCommand _closeCommand;
    private bool? _isColumnAutoFirst;
    private bool? _isRowStarFirst;
    private bool _isOverlayCompositionActive;
    private float _overlayFromOpacity;
    private float _overlayToOpacity;
    private long _overlayAnimStartTimestamp;
    private TimeSpan _overlayAnimDuration;
    private Easing? _overlayAnimEasing;
    private bool _isPaneCloseCompositionActive;
    private Vector3D _paneCloseFromOffset;
    private Vector3D _paneCloseToOffset;
    private long _paneCloseStartTimestamp;
    private TimeSpan _paneCloseDuration;
    private Easing? _paneCloseEasing;
    private bool _internalChange;
    private bool _isPresented;
    private bool _isVisualOpen;
    private bool _isOpenTransitionPending;
    private int _transitionVersion;

    static Drawer()
    {
        IsOpenProperty.Changed.AddClassHandler<Drawer>((drawer, args) => drawer.OnIsOpenChanged(args));
        PlacementProperty.Changed.AddClassHandler<Drawer>((drawer, _) => drawer.UpdatePseudoClasses());
        PlacementProperty.Changed.AddClassHandler<Drawer>((drawer, _) => drawer.UpdatePaneOffset(drawer._isVisualOpen));
        DisplayModeProperty.Changed.AddClassHandler<Drawer>((drawer, _) => drawer.UpdatePseudoClasses());
        DisplayModeProperty.Changed.AddClassHandler<Drawer>((drawer, _) => drawer.UpdateLayoutTracks());
        DisplayModeProperty.Changed.AddClassHandler<Drawer>((drawer, _) => drawer.UpdateFocusTrapping());
        PlacementProperty.Changed.AddClassHandler<Drawer>((drawer, _) => drawer.UpdateLayoutTracks());
        IsOverlayVisibleProperty.Changed.AddClassHandler<Drawer>((drawer, _) => drawer.UpdatePseudoClasses());
        IsOverlayVisibleProperty.Changed.AddClassHandler<Drawer>((drawer, _) => drawer.ApplyOverlayState(drawer._isVisualOpen));
        IsLightDismissEnabledProperty.Changed.AddClassHandler<Drawer>((drawer, _) => drawer.ApplyOverlayState(drawer._isVisualOpen));
        IsAnimationEnabledProperty.Changed.AddClassHandler<Drawer>((drawer, _) => drawer.OnAnimationConfigurationChanged());
        PaneAnimationDurationProperty.Changed.AddClassHandler<Drawer>((drawer, _) => drawer.OnAnimationConfigurationChanged());
        OverlayAnimationDurationProperty.Changed.AddClassHandler<Drawer>((drawer, _) => drawer.OnAnimationConfigurationChanged());
        PaneAnimationEasingProperty.Changed.AddClassHandler<Drawer>((drawer, _) => drawer.ConfigureTransitions());
        OverlayAnimationEasingProperty.Changed.AddClassHandler<Drawer>((drawer, _) => drawer.ConfigureTransitions());
        DrawerSizeProperty.Changed.AddClassHandler<Drawer>((drawer, _) => drawer.UpdatePaneOffset(drawer._isVisualOpen));
        BoundsProperty.Changed.AddClassHandler<Drawer>((drawer, _) => drawer.UpdatePaneOffset(drawer._isVisualOpen));
        ServiceProperty.Changed.AddClassHandler<Drawer>((drawer, _) => drawer.UpdateServiceRegistration());
        HostIdProperty.Changed.AddClassHandler<Drawer>((drawer, _) => drawer.UpdateServiceRegistration());
        CloseOverlayAutomationNameProperty.Changed.AddClassHandler<Drawer>((drawer, _) => drawer.ApplyOverlayAutomationName());
        OverlayTransitionProperty.Changed.AddClassHandler<Drawer>((drawer, args) => drawer.OnOverlayTransitionChanged(args));
    }

    /// <summary>Gets or sets the content displayed in the drawer pane.</summary>
    public object? DrawerContent { get => GetValue(DrawerContentProperty); set => SetValue(DrawerContentProperty, value); }

    /// <summary>Gets or sets the template used to render <see cref="DrawerContent"/>.</summary>
    public IDataTemplate? DrawerContentTemplate { get => GetValue(DrawerContentTemplateProperty); set => SetValue(DrawerContentTemplateProperty, value); }

    /// <summary>Gets or sets whether the drawer is open.</summary>
    public bool IsOpen { get => GetValue(IsOpenProperty); set => SetValue(IsOpenProperty, value); }

    /// <summary>Gets or sets the edge from which the drawer opens.</summary>
    public DrawerPlacement Placement { get => GetValue(PlacementProperty); set => SetValue(PlacementProperty, value); }

    /// <summary>Gets or sets how the drawer is composed with primary content.</summary>
    public DrawerDisplayMode DisplayMode { get => GetValue(DisplayModeProperty); set => SetValue(DisplayModeProperty, value); }

    /// <summary>
    /// Gets or sets the pane width for horizontal placement or height for vertical placement.
    /// Set to NaN to measure the pane from its content.
    /// </summary>
    public double DrawerSize { get => GetValue(DrawerSizeProperty); set => SetValue(DrawerSizeProperty, value); }

    /// <summary>Gets or sets the minimum pane size.</summary>
    public double MinDrawerSize { get => GetValue(MinDrawerSizeProperty); set => SetValue(MinDrawerSizeProperty, value); }

    /// <summary>Gets or sets the maximum pane size.</summary>
    public double MaxDrawerSize { get => GetValue(MaxDrawerSizeProperty); set => SetValue(MaxDrawerSizeProperty, value); }

    /// <summary>Gets or sets whether interacting with the overlay closes the drawer.</summary>
    public bool IsLightDismissEnabled { get => GetValue(IsLightDismissEnabledProperty); set => SetValue(IsLightDismissEnabledProperty, value); }

    /// <summary>Gets or sets whether the Escape key closes the drawer.</summary>
    public bool IsEscapeKeyEnabled { get => GetValue(IsEscapeKeyEnabledProperty); set => SetValue(IsEscapeKeyEnabledProperty, value); }

    /// <summary>Gets or sets whether the modal overlay is visible.</summary>
    public bool IsOverlayVisible { get => GetValue(IsOverlayVisibleProperty); set => SetValue(IsOverlayVisibleProperty, value); }

    /// <summary>Gets or sets the brush used to dim primary content.</summary>
    public IBrush? OverlayBrush { get => GetValue(OverlayBrushProperty); set => SetValue(OverlayBrushProperty, value); }

    /// <summary>Gets or sets the background of the drawer surface.</summary>
    public IBrush? SurfaceBackground { get => GetValue(SurfaceBackgroundProperty); set => SetValue(SurfaceBackgroundProperty, value); }

    /// <summary>Gets or sets the border brush of the drawer surface.</summary>
    public IBrush? SurfaceBorderBrush { get => GetValue(SurfaceBorderBrushProperty); set => SetValue(SurfaceBorderBrushProperty, value); }

    /// <summary>Gets or sets the border thickness of the drawer surface.</summary>
    public Thickness SurfaceBorderThickness { get => GetValue(SurfaceBorderThicknessProperty); set => SetValue(SurfaceBorderThicknessProperty, value); }

    /// <summary>Gets or sets the padding inside the drawer surface.</summary>
    public Thickness SurfacePadding { get => GetValue(SurfacePaddingProperty); set => SetValue(SurfacePaddingProperty, value); }

    /// <summary>Gets or sets the space around the drawer surface.</summary>
    public Thickness SurfaceMargin { get => GetValue(SurfaceMarginProperty); set => SetValue(SurfaceMarginProperty, value); }

    /// <summary>Gets or sets the service whose requests this drawer hosts.</summary>
    public IDrawerHostService? Service { get => GetValue(ServiceProperty); set => SetValue(ServiceProperty, value); }

    /// <summary>Gets or sets the identifier used to route service requests.</summary>
    public string HostId { get => GetValue(HostIdProperty); set => SetValue(HostIdProperty, value); }

    /// <summary>Gets or sets whether the pane and overlay transitions are enabled.</summary>
    public bool IsAnimationEnabled { get => GetValue(IsAnimationEnabledProperty); set => SetValue(IsAnimationEnabledProperty, value); }

    /// <summary>Gets or sets the duration of the pane slide transition.</summary>
    public TimeSpan PaneAnimationDuration { get => GetValue(PaneAnimationDurationProperty); set => SetValue(PaneAnimationDurationProperty, value); }

    /// <summary>Gets or sets the duration of the overlay fade transition.</summary>
    public TimeSpan OverlayAnimationDuration { get => GetValue(OverlayAnimationDurationProperty); set => SetValue(OverlayAnimationDurationProperty, value); }

    /// <summary>Gets or sets the easing function used by the pane transition.</summary>
    public Easing PaneAnimationEasing { get => GetValue(PaneAnimationEasingProperty); set => SetValue(PaneAnimationEasingProperty, value); }

    /// <summary>Gets or sets the easing function used by the pane transition.</summary>
    [Obsolete("Use PaneAnimationEasing instead.")]
    public Easing PaneEasing { get => PaneAnimationEasing; set => PaneAnimationEasing = value; }

    /// <summary>Gets or sets the easing function used by the overlay transition.</summary>
    public Easing OverlayAnimationEasing { get => GetValue(OverlayAnimationEasingProperty); set => SetValue(OverlayAnimationEasingProperty, value); }

    /// <summary>Gets or sets the easing function used by the overlay transition.</summary>
    [Obsolete("Use OverlayAnimationEasing instead.")]
    public Easing OverlayEasing { get => OverlayAnimationEasing; set => OverlayAnimationEasing = value; }

    /// <summary>Gets or sets the corner radius of the drawer surface.</summary>
    public CornerRadius SurfaceCornerRadius { get => GetValue(SurfaceCornerRadiusProperty); set => SetValue(SurfaceCornerRadiusProperty, value); }

    /// <summary>Gets or sets the shadow of the drawer surface.</summary>
    public BoxShadows SurfaceBoxShadow { get => GetValue(SurfaceBoxShadowProperty); set => SetValue(SurfaceBoxShadowProperty, value); }

    /// <summary>Gets or sets the automation name assigned to the modal backdrop overlay.</summary>
    public string CloseOverlayAutomationName
    {
        get => GetValue(CloseOverlayAutomationNameProperty);
        set => SetValue(CloseOverlayAutomationNameProperty, value);
    }

    /// <summary>Gets or sets an optional custom enter/exit transition strategy.</summary>
    public IOverlayTransition? OverlayTransition
    {
        get => GetValue(OverlayTransitionProperty);
        set => SetValue(OverlayTransitionProperty, value);
    }

    /// <summary>
    /// Gets a command that closes the drawer and uses its parameter as the result.
    /// </summary>
    public ICommand CloseCommand { get; }

    /// <summary>Occurs before the drawer opens.</summary>
    public event EventHandler<DrawerOpeningEventArgs>? Opening;

    /// <summary>Occurs after the drawer enters the open state.</summary>
    public event EventHandler? Opened;

    /// <summary>Occurs before the drawer closes and allows the operation to be canceled.</summary>
    public event EventHandler<DrawerClosingEventArgs>? Closing;

    /// <summary>Occurs after the drawer closes.</summary>
    public event EventHandler<DrawerClosedEventArgs>? Closed;

    /// <summary>Initializes a new drawer.</summary>
    public Drawer()
    {
        _closeCommand = new CloseDrawerCommand(this);
        CloseCommand = _closeCommand;
    }

    /// <summary>Attempts to close the drawer with an optional result.</summary>
    public bool TryClose(DrawerCloseReason reason = DrawerCloseReason.Programmatic, object? result = null)
    {
        if (!IsOpen)
        {
            return false;
        }

        var args = new DrawerClosingEventArgs(reason, result);
        OnClosing(args);
        if (args.Cancel)
        {
            return false;
        }

        _internalChange = true;
        try
        {
            SetCurrentValue(IsOpenProperty, false);
        }
        finally
        {
            _internalChange = false;
        }

        BeginClose(reason, result);
        return true;
    }

    /// <inheritdoc />
    protected override Type StyleKeyOverride => typeof(Drawer);

    /// <summary>Raises the <see cref="Opening"/> event.</summary>
    protected virtual void OnOpening(DrawerOpeningEventArgs e) => Opening?.Invoke(this, e);

    /// <summary>Raises the <see cref="Opened"/> event.</summary>
    protected virtual void OnOpened() => Opened?.Invoke(this, EventArgs.Empty);

    /// <summary>Raises the <see cref="Closing"/> event.</summary>
    protected virtual void OnClosing(DrawerClosingEventArgs e) => Closing?.Invoke(this, e);

    /// <summary>Raises the <see cref="Closed"/> event.</summary>
    protected virtual void OnClosed(DrawerClosedEventArgs e) => Closed?.Invoke(this, e);

    /// <inheritdoc />
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        CancelActiveCustomTransition();
        StopCompositionAnimations();
        RestoreFocusTrapping();
        if (_overlay is not null)
        {
            _overlay.PointerReleased -= OnOverlayPointerReleased;
        }

        if (_paneSurface is not null)
        {
            _paneSurface.SizeChanged -= OnPaneSurfaceSizeChanged;
        }

        base.OnApplyTemplate(e);
        _contentPresenter = e.NameScope.Find<ContentPresenter>(ContentPresenterPartName);
        _overlay = e.NameScope.Find<Border>(OverlayPartName);
        _paneSurface = e.NameScope.Find<Border>(PaneSurfacePartName);
        _pane = e.NameScope.Find<ContentControl>(PanePartName);
        _root = e.NameScope.Find<Grid>(RootPartName);
        _isColumnAutoFirst = null;
        _isRowStarFirst = null;
        if (_overlay is not null)
        {
            _overlay.PointerReleased += OnOverlayPointerReleased;
        }

        ApplyOverlayAutomationName();

        if (_paneSurface is not null)
        {
            _paneSurface.SizeChanged += OnPaneSurfaceSizeChanged;
        }

        if (OverlayTransition is null)
        {
            EnsureBuiltInPaneTransform();
        }
        else
        {
            _paneTransform = null;
        }

        UpdatePseudoClasses();
        UpdateLayoutTracks();
        UpdateFocusTrapping();
        if (_isOpenTransitionPending)
        {
            ClearTransitions();
            UpdatePaneOffset(open: false);
            ApplyOverlayState(open: false);
        }
        else
        {
            UpdatePaneOffset(_isVisualOpen);
            ApplyOverlayState(_isVisualOpen);
            ConfigureTransitions();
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
        _transitionVersion++;
        CancelPendingTimers();
        CancelActiveCustomTransition();
        StopCompositionAnimations();
        RestoreFocusTrapping();
        _isOpenTransitionPending = false;
        _previousFocus = null;
        _activeRequest = null;
        _hostOptions = null;

        IDrawerHostService? attachedService = _attachedService;
        string? attachedHostId = _attachedHostId;
        _attachedService = null;
        _attachedHostId = null;
        if (attachedService is not null && attachedHostId is not null)
        {
            attachedService.Detach(this, attachedHostId);
        }

        base.OnDetachedFromVisualTree(e);
    }

    /// <inheritdoc />
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!e.Handled && e.Key == Key.Escape && IsOpen && IsEscapeKeyEnabled)
        {
            e.Handled = TryClose(DrawerCloseReason.EscapeKey);
        }
    }

    internal void Present(DrawerRequest request, object? content)
    {
        if (!IsOpen && _hostOptions is null)
        {
            _hostOptions = new HostOptions(
                DrawerContent,
                Placement,
                DisplayMode,
                DrawerSize,
                IsLightDismissEnabled,
                IsEscapeKeyEnabled,
                IsOverlayVisible,
                IsAnimationEnabled,
                PaneAnimationDuration,
                OverlayAnimationDuration);
        }
        else if (_hostOptions is { } baseline)
        {
            ApplyHostOptions(baseline, includeContent: false);
        }

        _activeRequest = request;
        DrawerContent = content;
        if (request.Placement is { } placement)
        {
            Placement = placement;
        }

        if (request.DisplayMode is { } displayMode)
        {
            DisplayMode = displayMode;
        }

        if (request.Size is { } size)
        {
            DrawerSize = size;
        }

        if (request.IsLightDismissEnabled is { } lightDismiss)
        {
            IsLightDismissEnabled = lightDismiss;
        }

        if (request.IsEscapeKeyEnabled is { } escapeKey)
        {
            IsEscapeKeyEnabled = escapeKey;
        }

        if (request.IsOverlayVisible is { } overlayVisible)
        {
            IsOverlayVisible = overlayVisible;
        }

        if (request.IsAnimationEnabled is { } animationEnabled)
        {
            IsAnimationEnabled = animationEnabled;
        }

        if (request.PaneAnimationDuration is { } paneAnimationDuration)
        {
            PaneAnimationDuration = paneAnimationDuration;
        }

        if (request.OverlayAnimationDuration is { } overlayAnimationDuration)
        {
            OverlayAnimationDuration = overlayAnimationDuration;
        }

        if (!IsOpen)
        {
            IsOpen = true;
        }
    }

    void IDrawerHost.Present(DrawerRequest request, object? content) => Present(request, content);

    private void OnIsOpenChanged(AvaloniaPropertyChangedEventArgs args)
    {
        var isOpen = args.GetNewValue<bool>();
        UpdatePseudoClasses();
        UpdateLayoutTracks();
        _closeCommand.RaiseCanExecuteChanged();
        if (_internalChange)
        {
            return;
        }

        if (isOpen)
        {
            _previousFocus = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
            OnOpening(new DrawerOpeningEventArgs(_activeRequest));
            if (!IsOpen)
            {
                return;
            }

            BeginOpen();
        }
        else
        {
            var closing = new DrawerClosingEventArgs(DrawerCloseReason.Programmatic, null);
            OnClosing(closing);
            if (closing.Cancel)
            {
                _internalChange = true;
                try
                {
                    SetCurrentValue(IsOpenProperty, true);
                }
                finally
                {
                    _internalChange = false;
                }

                return;
            }

            BeginClose(DrawerCloseReason.Programmatic, null);
        }
    }

    private void BeginOpen()
    {
        _transitionVersion++;
        CancelPendingTimers();
        CancelActiveCustomTransition();
        UpdateFocusTrapping();
        var version = _transitionVersion;

        if (OverlayTransition is { } customTransition)
        {
            BeginCustomOpen(version, customTransition);
            return;
        }

        TimeSpan openDuration = GetEffectiveOpenDuration();

        if (openDuration <= TimeSpan.Zero)
        {
            _isOpenTransitionPending = false;
            _isPresented = true;
            _isVisualOpen = true;
            StopCompositionAnimations(finalOverlayOpacity: IsOverlayVisible ? 1.0f : 0.0f);
            ClearTransitions();
            UpdatePseudoClasses();
            UpdateLayoutTracks();
            ApplyOverlayState(open: true);
            UpdatePaneOffset(open: true);
            ConfigureTransitions();
            FocusDrawerContent();
            OnOpened();
            return;
        }

        if (_isPresented && _paneSurface is not null && _overlay is not null && !_isOpenTransitionPending)
        {
            float currentOverlayOpacity = GetCurrentOverlayOpacity();
            StopPaneCloseCompositionForReopen();
            ConfigureTransitions();
            _isVisualOpen = true;
            UpdatePseudoClasses();
            UpdateLayoutTracks();
            AnimateOverlayOpen(version, currentOverlayOpacity);
            UpdatePaneOffset(open: true);
            FocusDrawerContent();
            ScheduleOpened(version, openDuration);
            return;
        }

        _isOpenTransitionPending = true;
        StopCompositionAnimations(finalOverlayOpacity: 0.0f);
        ClearTransitions();
        _isPresented = true;
        _isVisualOpen = false;
        UpdatePseudoClasses();
        UpdateLayoutTracks();
        ApplyOverlayState(open: false);
        UpdatePaneOffset(open: false);

        PresentationFrameScheduler.ScheduleAfterFirstFrame(this, () => StartOpenTransition(version));
    }

    private void BeginCustomOpen(int version, IOverlayTransition transition)
    {
        _isPresented = true;
        UpdatePseudoClasses();
        UpdateLayoutTracks();

        if (_overlay is not null)
        {
            _overlay.IsVisible = true;
            _overlay.IsHitTestVisible = true;
            if (!IsOverlayVisible)
            {
                _overlay.Opacity = 0;
            }
        }

        if (_paneSurface is not null)
        {
            _paneSurface.IsVisible = true;
            _paneSurface.IsHitTestVisible = true;
        }

        Visual? overlayVisual = IsOverlayVisible ? _overlay : null;
        transition.PrepareOpen(this, overlayVisual, _paneSurface);

        TimeSpan openDuration = IsAnimationEnabled ? transition.GetOpenDuration(this) : TimeSpan.Zero;
        if (!IsAnimationEnabled)
        {
            _isOpenTransitionPending = false;
            _isVisualOpen = true;
            UpdatePseudoClasses();
            FocusDrawerContent();
            OnOpened();
            return;
        }

        _activeCustomTransition = transition;
        if (openDuration <= TimeSpan.Zero)
        {
            _isOpenTransitionPending = false;
            _isVisualOpen = true;
            UpdatePseudoClasses();
            FocusDrawerContent();
            transition.RunOpen(this, overlayVisual, _paneSurface, () => OnCustomOpenCompleted(version, transition));
            return;
        }

        _isOpenTransitionPending = true;
        _isVisualOpen = false;
        PresentationFrameScheduler.ScheduleAfterFirstFrame(this, () =>
        {
            if (!IsOpen || version != _transitionVersion)
            {
                return;
            }

            _isOpenTransitionPending = false;
            _isVisualOpen = true;
            UpdatePseudoClasses();
            FocusDrawerContent();
            transition.RunOpen(this, IsOverlayVisible ? _overlay : null, _paneSurface, () => OnCustomOpenCompleted(version, transition));
        });
    }

    private void OnCustomOpenCompleted(int version, IOverlayTransition transition)
    {
        if (version != _transitionVersion)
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

    private void StartOpenTransition(int version)
    {
        if (!IsOpen || version != _transitionVersion)
        {
            return;
        }

        _isOpenTransitionPending = false;
        UpdatePaneOffset(open: false);
        ConfigureTransitions();
        _isVisualOpen = true;
        UpdatePseudoClasses();
        AnimateOverlayOpen(version, 0.0f);
        UpdatePaneOffset(open: true);
        FocusDrawerContent();
        ScheduleOpened(version, GetEffectiveOpenDuration());
    }

    private void ScheduleOpened(int version, TimeSpan duration)
    {
        _openedTimer?.Dispose();
        _openedTimer = null;

        if (duration <= TimeSpan.Zero)
        {
            if (version == _transitionVersion && IsOpen)
            {
                CompleteOverlayComposition(version, IsOverlayVisible ? 1.0f : 0.0f);
                OnOpened();
            }

            return;
        }

        _openedTimer = DispatcherTimer.RunOnce(() =>
        {
            if (version == _transitionVersion)
            {
                _openedTimer = null;
                if (IsOpen)
                {
                    CompleteOverlayComposition(version, IsOverlayVisible ? 1.0f : 0.0f);
                    OnOpened();
                }
            }
        }, duration, DispatcherPriority.Render);
    }

    private TimeSpan GetEffectiveOpenDuration() =>
        IsAnimationEnabled ? Max(PaneAnimationDuration, OverlayAnimationDuration) : TimeSpan.Zero;

    private void BeginClose(DrawerCloseReason reason, object? result)
    {
        _transitionVersion++;
        CancelPendingTimers();
        CancelActiveCustomTransition();
        var version = _transitionVersion;
        bool wasOpenTransitionPending = _isOpenTransitionPending;
        _isOpenTransitionPending = false;
        _isVisualOpen = false;
        UpdatePseudoClasses();

        if (OverlayTransition is { } customTransition)
        {
            if (_overlay is not null)
            {
                _overlay.IsHitTestVisible = false;
            }

            if (_paneSurface is not null)
            {
                _paneSurface.IsHitTestVisible = false;
            }

            if (wasOpenTransitionPending || !_isPresented || !IsAnimationEnabled)
            {
                FinishClose(version, reason, result);
                return;
            }

            _activeCustomTransition = customTransition;
            Visual? overlayVisual = IsOverlayVisible ? _overlay : null;
            customTransition.RunClose(
                this,
                overlayVisual,
                _paneSurface,
                () => OnCustomCloseCompleted(version, customTransition, reason, result));
            return;
        }

        float currentOverlayOpacity = GetCurrentOverlayOpacity();
        Vector3D currentPaneOffset = _isPaneCloseCompositionActive
            ? EvaluatePaneCloseOffset()
            : new Vector3D(_paneTransform?.X ?? 0, _paneTransform?.Y ?? 0, 0);

        ConfigureTransitions();

        var closeDuration = !wasOpenTransitionPending && _isPresented && _paneSurface is not null && IsAnimationEnabled
            ? Max(PaneAnimationDuration, OverlayAnimationDuration)
            : TimeSpan.Zero;
        if (closeDuration <= TimeSpan.Zero)
        {
            StopCompositionAnimations(finalOverlayOpacity: 0.0f);
            ApplyOverlayState(open: false);
            UpdatePaneOffset(open: false);
            FinishClose(version, reason, result);
            return;
        }

        AnimateOverlayClose(version, currentOverlayOpacity);
        AnimatePaneClose(currentPaneOffset);

        _closeTimer = DispatcherTimer.RunOnce(() =>
        {
            if (version == _transitionVersion)
            {
                _closeTimer = null;
            }

            FinishClose(version, reason, result);
        }, closeDuration, DispatcherPriority.Render);
    }

    private void OnCustomCloseCompleted(int version, IOverlayTransition transition, DrawerCloseReason reason, object? result)
    {
        if (version != _transitionVersion)
        {
            return;
        }

        if (ReferenceEquals(_activeCustomTransition, transition))
        {
            _activeCustomTransition = null;
        }

        FinishClose(version, reason, result);
    }

    private void FinishClose(int version, DrawerCloseReason reason, object? result)
    {
        if (version != _transitionVersion)
        {
            return;
        }

        bool hasCustomTransition = OverlayTransition is not null;
        _overlayAnimTimer?.Dispose();
        _overlayAnimTimer = null;
        if (!hasCustomTransition)
        {
            StopCompositionAnimations(finalOverlayOpacity: 0.0f);
        }

        _isPresented = false;
        UpdatePseudoClasses();
        UpdateLayoutTracks();
        UpdateFocusTrapping();

        if (_overlay is not null)
        {
            _overlay.IsHitTestVisible = false;
            if (!hasCustomTransition)
            {
                OverlayCompositionAnimator.SetOpacityWithoutTransition(_overlay, 0);
            }
            _overlay.IsVisible = false;
        }

        if (_paneSurface is not null)
        {
            _paneSurface.IsHitTestVisible = false;
            _paneSurface.IsVisible = false;
        }

        if (!hasCustomTransition && _paneTransform is not null)
        {
            Vector3D closedOffset = GetClosedPaneOffset();
            OverlayCompositionAnimator.SetTranslateWithoutTransition(_paneTransform, closedOffset.X, closedOffset.Y);
        }

        CompleteClose(reason, result);
    }

    private static TimeSpan Max(TimeSpan first, TimeSpan second) => first >= second ? first : second;

    private void CompleteClose(DrawerCloseReason reason, object? result)
    {
        bool hadActiveRequest = _activeRequest is not null;
        _activeRequest = null;
        OnClosed(new DrawerClosedEventArgs(reason, result));
        if (!IsOpen)
        {
            RestoreHostOptions();
        }

        if (hadActiveRequest && _attachedService is not null && _attachedHostId is not null)
        {
            _attachedService.Complete(this, _attachedHostId, result, reason);
        }

        if (!IsOpen &&
            _previousFocus is Control { Focusable: true, IsEffectivelyEnabled: true, IsEffectivelyVisible: true } previous)
        {
            previous.Focus();
        }

        _previousFocus = null;
    }

    private void FocusDrawerContent()
    {
        int version = _transitionVersion;
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (version != _transitionVersion || !IsOpen)
            {
                return;
            }

            ContentControl? pane = _pane;
            var focusable = pane?.GetVisualDescendants()
                .OfType<Control>()
                .FirstOrDefault(control =>
                    control.Focusable && control.IsEffectivelyEnabled && control.IsEffectivelyVisible);
            (focusable ?? pane)?.Focus();
        });
    }

    private void OnPaneSurfaceSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        if (!_isVisualOpen)
        {
            UpdatePaneOffset(open: false);
        }
    }

    private void OnOverlayPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (IsOpen && IsLightDismissEnabled && e.InitialPressMouseButton == MouseButton.Left)
        {
            e.Handled = TryClose(DrawerCloseReason.LightDismiss);
        }
    }

    private void UpdatePseudoClasses()
    {
        PseudoClasses.Set(":open", _isVisualOpen);
        PseudoClasses.Set(":closed", !_isVisualOpen);
        PseudoClasses.Set(":presented", _isPresented);
        PseudoClasses.Set(":left", Placement == DrawerPlacement.Left);
        PseudoClasses.Set(":top", Placement == DrawerPlacement.Top);
        PseudoClasses.Set(":right", Placement == DrawerPlacement.Right);
        PseudoClasses.Set(":bottom", Placement == DrawerPlacement.Bottom);
        PseudoClasses.Set(":overlay", DisplayMode == DrawerDisplayMode.Overlay);
        PseudoClasses.Set(":push", DisplayMode == DrawerDisplayMode.Push);
        PseudoClasses.Set(":overlay-visible", IsOverlayVisible);
    }

    private void UpdateLayoutTracks()
    {
        if (_root is null)
        {
            return;
        }

        bool isPushPresented = _isPresented && DisplayMode == DrawerDisplayMode.Push;
        bool columnAutoFirst = isPushPresented && Placement == DrawerPlacement.Left;
        bool rowStarFirst = isPushPresented && Placement == DrawerPlacement.Bottom;

        if (_isColumnAutoFirst != columnAutoFirst)
        {
            _isColumnAutoFirst = columnAutoFirst;
            _root.ColumnDefinitions = columnAutoFirst
                ? new ColumnDefinitions("Auto,*")
                : new ColumnDefinitions("*,Auto");
        }

        if (_isRowStarFirst != rowStarFirst)
        {
            _isRowStarFirst = rowStarFirst;
            _root.RowDefinitions = rowStarFirst
                ? new RowDefinitions("*,Auto")
                : new RowDefinitions("Auto,*");
        }
    }

    private void UpdatePaneOffset(bool open = false)
    {
        if (OverlayTransition is not null || _paneTransform is null || (!open && _isPaneCloseCompositionActive))
        {
            return;
        }

        if (open)
        {
            _paneTransform.X = 0;
            _paneTransform.Y = 0;
        }
        else
        {
            Vector3D closedOffset = GetClosedPaneOffset();
            _paneTransform.X = closedOffset.X;
            _paneTransform.Y = closedOffset.Y;
        }
    }

    private Vector3D GetClosedPaneOffset()
    {
        double distance = Placement is DrawerPlacement.Left or DrawerPlacement.Right
            ? _paneSurface?.Bounds.Width > 0 ? _paneSurface.Bounds.Width : DrawerSize
            : _paneSurface?.Bounds.Height > 0 ? _paneSurface.Bounds.Height : DrawerSize;
        if (double.IsNaN(distance) || double.IsInfinity(distance))
        {
            distance = 0;
        }

        double x = Placement == DrawerPlacement.Left ? -distance : Placement == DrawerPlacement.Right ? distance : 0;
        double y = Placement == DrawerPlacement.Top ? -distance : Placement == DrawerPlacement.Bottom ? distance : 0;
        return new Vector3D(x, y, 0);
    }

    private void AnimateOverlayOpen(int version, float fromOpacity)
    {
        if (_paneSurface is not null)
        {
            _paneSurface.IsHitTestVisible = true;
            _paneSurface.IsVisible = _isPresented;
        }

        if (_overlay is null)
        {
            return;
        }

        _overlay.IsHitTestVisible = true;
        _overlay.IsVisible = _isPresented;

        float targetOpacity = IsOverlayVisible ? 1.0f : 0.0f;
        TimeSpan duration = IsAnimationEnabled ? OverlayAnimationDuration : TimeSpan.Zero;
        if (duration <= TimeSpan.Zero || Math.Abs(targetOpacity - fromOpacity) <= 0.001f)
        {
            _isOverlayCompositionActive = false;
            OverlayCompositionAnimator.StopOpacity(_overlay, targetOpacity);
            OverlayCompositionAnimator.SetOpacityWithoutTransition(_overlay, targetOpacity);
            return;
        }

        if (OverlayCompositionAnimator.TryAnimateOpacity(_overlay, fromOpacity, targetOpacity, duration, OverlayAnimationEasing))
        {
            _isOverlayCompositionActive = true;
            _overlayFromOpacity = fromOpacity;
            _overlayToOpacity = targetOpacity;
            _overlayAnimStartTimestamp = Stopwatch.GetTimestamp();
            _overlayAnimDuration = duration;
            _overlayAnimEasing = OverlayAnimationEasing;
            _overlayAnimTimer?.Dispose();
            _overlayAnimTimer = DispatcherTimer.RunOnce(
                () =>
                {
                    if (version == _transitionVersion)
                    {
                        _overlayAnimTimer = null;
                        CompleteOverlayComposition(version, targetOpacity);
                    }
                },
                duration,
                DispatcherPriority.Render);
            return;
        }

        _isOverlayCompositionActive = false;
        _overlay.Opacity = targetOpacity;
    }

    private void AnimateOverlayClose(int version, float fromOpacity)
    {
        if (_paneSurface is not null)
        {
            _paneSurface.IsHitTestVisible = false;
            _paneSurface.IsVisible = _isPresented;
        }

        if (_overlay is null)
        {
            return;
        }

        _overlay.IsHitTestVisible = false;
        _overlay.IsVisible = _isPresented;

        TimeSpan duration = IsAnimationEnabled ? OverlayAnimationDuration : TimeSpan.Zero;
        if (duration <= TimeSpan.Zero || fromOpacity <= 0.001f)
        {
            _isOverlayCompositionActive = false;
            OverlayCompositionAnimator.StopOpacity(_overlay, 0.0f);
            OverlayCompositionAnimator.SetOpacityWithoutTransition(_overlay, 0.0);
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
            _overlayAnimTimer?.Dispose();
            _overlayAnimTimer = DispatcherTimer.RunOnce(
                () =>
                {
                    if (version == _transitionVersion)
                    {
                        _overlayAnimTimer = null;
                        CompleteOverlayComposition(version, 0.0f);
                    }
                },
                duration,
                DispatcherPriority.Render);
            return;
        }

        _isOverlayCompositionActive = false;
        _overlay.Opacity = 0;
    }

    private void AnimatePaneClose(Vector3D currentOffset)
    {
        if (_paneTransform is null)
        {
            return;
        }

        Vector3D closedOffset = GetClosedPaneOffset();
        TimeSpan duration = IsAnimationEnabled ? PaneAnimationDuration : TimeSpan.Zero;
        if (duration > TimeSpan.Zero &&
            _paneSurface is not null &&
            OverlayCompositionAnimator.HasCompositionVisual(_paneSurface))
        {
            OverlayCompositionAnimator.SetTranslateWithoutTransition(_paneTransform, 0, 0);
            if (OverlayCompositionAnimator.TryAnimateTranslation(
                _paneSurface,
                currentOffset,
                closedOffset,
                duration,
                PaneAnimationEasing))
            {
                _isPaneCloseCompositionActive = true;
                _paneCloseFromOffset = currentOffset;
                _paneCloseToOffset = closedOffset;
                _paneCloseStartTimestamp = Stopwatch.GetTimestamp();
                _paneCloseDuration = duration;
                _paneCloseEasing = PaneAnimationEasing;
                return;
            }
        }

        _isPaneCloseCompositionActive = false;
        OverlayCompositionAnimator.StopTranslation(_paneSurface, OverlayCompositionAnimator.ZeroVector);
        _paneTransform.X = closedOffset.X;
        _paneTransform.Y = closedOffset.Y;
    }

    private void StopPaneCloseCompositionForReopen()
    {
        if (!_isPaneCloseCompositionActive)
        {
            return;
        }

        Vector3D currentOffset = EvaluatePaneCloseOffset();
        _isPaneCloseCompositionActive = false;
        OverlayCompositionAnimator.StopTranslation(_paneSurface, OverlayCompositionAnimator.ZeroVector);
        if (_paneTransform is not null)
        {
            OverlayCompositionAnimator.SetTranslateWithoutTransition(_paneTransform, currentOffset.X, currentOffset.Y);
        }
    }

    private void CompleteOverlayComposition(int version, float targetOpacity)
    {
        if (version != _transitionVersion || !_isOverlayCompositionActive || _overlay is null)
        {
            return;
        }

        _isOverlayCompositionActive = false;
        OverlayCompositionAnimator.StopOpacity(_overlay, targetOpacity);
        OverlayCompositionAnimator.SetOpacityWithoutTransition(_overlay, targetOpacity);
    }

    private float GetCurrentOverlayOpacity()
    {
        if (!_isOverlayCompositionActive)
        {
            return (float)Math.Clamp(_overlay?.Opacity ?? 0.0, 0.0, 1.0);
        }

        double progress = OverlayCompositionAnimator.EvaluateProgress(
            _overlayAnimStartTimestamp,
            _overlayAnimDuration,
            _overlayAnimEasing,
            Stopwatch.GetTimestamp());
        return (float)Math.Clamp(_overlayFromOpacity + ((_overlayToOpacity - _overlayFromOpacity) * progress), 0.0, 1.0);
    }

    private Vector3D EvaluatePaneCloseOffset()
    {
        double progress = OverlayCompositionAnimator.EvaluateProgress(
            _paneCloseStartTimestamp,
            _paneCloseDuration,
            _paneCloseEasing,
            Stopwatch.GetTimestamp());
        return new Vector3D(
            _paneCloseFromOffset.X + ((_paneCloseToOffset.X - _paneCloseFromOffset.X) * progress),
            _paneCloseFromOffset.Y + ((_paneCloseToOffset.Y - _paneCloseFromOffset.Y) * progress),
            0);
    }

    private void StopCompositionAnimations(float? finalOverlayOpacity = null)
    {
        _isOverlayCompositionActive = false;
        _isPaneCloseCompositionActive = false;
        OverlayCompositionAnimator.StopOpacity(_overlay, finalOverlayOpacity);
        OverlayCompositionAnimator.StopTranslation(_paneSurface, OverlayCompositionAnimator.ZeroVector);
    }

    private void OnAnimationConfigurationChanged()
    {
        if (OverlayTransition is not null)
        {
            return;
        }

        if (_isOpenTransitionPending && IsOpen && GetEffectiveOpenDuration() <= TimeSpan.Zero)
        {
            _transitionVersion++;
            CancelPendingTimers();
            _isOpenTransitionPending = false;
            _isPresented = true;
            _isVisualOpen = true;
            StopCompositionAnimations(finalOverlayOpacity: IsOverlayVisible ? 1.0f : 0.0f);
            ClearTransitions();
            UpdatePseudoClasses();
            UpdateLayoutTracks();
            ApplyOverlayState(open: true);
            UpdatePaneOffset(open: true);
            ConfigureTransitions();
            FocusDrawerContent();
            OnOpened();
            return;
        }

        ConfigureTransitions();
    }

    private void ConfigureTransitions()
    {
        if (OverlayTransition is not null || _isOpenTransitionPending || _paneTransform is null || _overlay is null)
        {
            return;
        }

        var paneDuration = IsAnimationEnabled ? PaneAnimationDuration : TimeSpan.Zero;
        var overlayDuration = IsAnimationEnabled ? OverlayAnimationDuration : TimeSpan.Zero;
        _paneTransform.Transitions = new Transitions
        {
            new DoubleTransition
            {
                Property = TranslateTransform.XProperty,
                Duration = paneDuration,
                Easing = PaneAnimationEasing,
            },
            new DoubleTransition
            {
                Property = TranslateTransform.YProperty,
                Duration = paneDuration,
                Easing = PaneAnimationEasing,
            },
        };
        _overlay.Transitions = new Transitions
        {
            new DoubleTransition
            {
                Property = Visual.OpacityProperty,
                Duration = overlayDuration,
                Easing = OverlayAnimationEasing,
            },
        };
    }

    private void ClearTransitions()
    {
        if (OverlayTransition is not null)
        {
            return;
        }

        if (_paneTransform is not null)
        {
            _paneTransform.Transitions = null;
        }

        if (_overlay is not null)
        {
            _overlay.Transitions = null;
        }
    }

    private void ApplyOverlayState(bool open)
    {
        if (_overlay is not null)
        {
            double targetOpacity = open && IsOverlayVisible ? 1 : 0;
            if (_isOverlayCompositionActive)
            {
                _overlayAnimTimer?.Dispose();
                _overlayAnimTimer = null;
                _isOverlayCompositionActive = false;
                OverlayCompositionAnimator.StopOpacity(_overlay, (float)targetOpacity);
            }

            _overlay.IsHitTestVisible = open;
            if (OverlayTransition is null || !IsOverlayVisible)
            {
                _overlay.Opacity = targetOpacity;
            }
            _overlay.IsVisible = _isPresented;
        }

        if (_paneSurface is not null)
        {
            _paneSurface.IsHitTestVisible = open;
            _paneSurface.IsVisible = _isPresented;
        }
    }

    private void EnsureBuiltInPaneTransform()
    {
        if (_paneSurface is null)
        {
            return;
        }

        _paneTransform ??= new TranslateTransform();
        _paneSurface.RenderTransform = _paneTransform;
    }

    private void ApplyOverlayAutomationName()
    {
        if (_overlay is not null)
        {
            AutomationProperties.SetName(_overlay, CloseOverlayAutomationName);
        }
    }

    private void OnOverlayTransitionChanged(AvaloniaPropertyChangedEventArgs args)
    {
        CancelActiveCustomTransition();
        if (args.GetNewValue<IOverlayTransition?>() is null)
        {
            EnsureBuiltInPaneTransform();
            UpdatePaneOffset(_isVisualOpen);
            ConfigureTransitions();
        }
        else
        {
            StopCompositionAnimations();
            _paneTransform = null;
        }
    }

    private void CancelActiveCustomTransition()
    {
        if (_activeCustomTransition is not null)
        {
            IOverlayTransition active = _activeCustomTransition;
            _activeCustomTransition = null;
            active.Cancel(this, IsOverlayVisible ? _overlay : null, _paneSurface);
        }
    }

    private void UpdateFocusTrapping()
    {
        bool shouldTrap = IsOpen && DisplayMode == DrawerDisplayMode.Overlay;
        if (shouldTrap)
        {
            if (_contentPresenter is not null && !_isBackgroundTabNavigationSuppressed)
            {
                _savedBackgroundTabNavigation = KeyboardNavigation.GetTabNavigation(_contentPresenter);
                KeyboardNavigation.SetTabNavigation(_contentPresenter, KeyboardNavigationMode.None);
                _isBackgroundTabNavigationSuppressed = true;
            }

            if (_paneSurface is not null && !_isPaneTabNavigationOverridden)
            {
                _savedPaneTabNavigation = KeyboardNavigation.GetTabNavigation(_paneSurface);
                KeyboardNavigation.SetTabNavigation(_paneSurface, KeyboardNavigationMode.Cycle);
                _isPaneTabNavigationOverridden = true;
            }
        }
        else
        {
            RestoreFocusTrapping();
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

        if (_isPaneTabNavigationOverridden)
        {
            _isPaneTabNavigationOverridden = false;
            if (_paneSurface is not null)
            {
                KeyboardNavigation.SetTabNavigation(_paneSurface, _savedPaneTabNavigation);
            }
        }
    }

    private void CancelPendingTimers()
    {
        _openedTimer?.Dispose();
        _openedTimer = null;
        _closeTimer?.Dispose();
        _closeTimer = null;
        _overlayAnimTimer?.Dispose();
        _overlayAnimTimer = null;
    }

    private void UpdateServiceRegistration()
    {
        if (VisualRoot is null)
        {
            return;
        }

        IDrawerHostService? next = Service;
        string hostId = HostId;
        if (ReferenceEquals(next, _attachedService) && string.Equals(hostId, _attachedHostId, StringComparison.Ordinal))
        {
            return;
        }

        if (_attachedService is not null && _attachedHostId is not null)
        {
            IDrawerHostService previousService = _attachedService;
            string previousHostId = _attachedHostId;
            _attachedService = null;
            _attachedHostId = null;
            previousService.Detach(this, previousHostId);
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

    private void RestoreHostOptions()
    {
        if (_hostOptions is not { } options)
        {
            return;
        }

        _hostOptions = null;
        ApplyHostOptions(options, includeContent: true);
    }

    private void ApplyHostOptions(HostOptions options, bool includeContent)
    {
        if (includeContent)
        {
            DrawerContent = options.DrawerContent;
        }

        Placement = options.Placement;
        DisplayMode = options.DisplayMode;
        DrawerSize = options.Size;
        IsLightDismissEnabled = options.IsLightDismissEnabled;
        IsEscapeKeyEnabled = options.IsEscapeKeyEnabled;
        IsOverlayVisible = options.IsOverlayVisible;
        IsAnimationEnabled = options.IsAnimationEnabled;
        PaneAnimationDuration = options.PaneAnimationDuration;
        OverlayAnimationDuration = options.OverlayAnimationDuration;
    }

    private sealed class CloseDrawerCommand(Drawer owner) : ICommand
    {
        public event EventHandler? CanExecuteChanged;

        public bool CanExecute(object? parameter) => owner.IsOpen;

        public void Execute(object? parameter) => owner.TryClose(DrawerCloseReason.Command, parameter);

        public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }

    private sealed record HostOptions(
        object? DrawerContent,
        DrawerPlacement Placement,
        DrawerDisplayMode DisplayMode,
        double Size,
        bool IsLightDismissEnabled,
        bool IsEscapeKeyEnabled,
        bool IsOverlayVisible,
        bool IsAnimationEnabled,
        TimeSpan PaneAnimationDuration,
        TimeSpan OverlayAnimationDuration);

}
