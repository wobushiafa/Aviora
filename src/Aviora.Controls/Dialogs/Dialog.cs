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
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Aviora.Controls.Internal;
using Aviora.Controls.Presentation;
using Aviora.Presentation.Dialogs;

namespace Aviora.Controls;

/// <summary>Hosts primary content and presents modal content above it.</summary>
[TemplatePart(ContentPresenterPartName, typeof(ContentPresenter))]
[TemplatePart(OverlayPartName, typeof(Border))]
[TemplatePart(SurfacePartName, typeof(Border))]
[TemplatePart(PresenterPartName, typeof(ContentControl))]
[TemplatePart(LayerHostPartName, typeof(Panel))]
[PseudoClasses(":open")]
public class Dialog : ContentControl, IDialogHost
{
    /// <summary>The default identifier used to match service requests to a host.</summary>
    public const string DefaultHostId = DialogHostIds.DefaultId;
    internal const string ContentPresenterPartName = "PART_ContentPresenter";
    internal const string OverlayPartName = "PART_DialogOverlay";
    internal const string SurfacePartName = "PART_DialogSurface";
    internal const string PresenterPartName = "PART_DialogPresenter";
    internal const string LayerHostPartName = "PART_DialogLayerHost";

    /// <summary>Defines the <see cref="DialogContent"/> property.</summary>
    public static readonly StyledProperty<object?> DialogContentProperty =
        AvaloniaProperty.Register<Dialog, object?>(nameof(DialogContent));

    /// <summary>Defines the <see cref="DialogContentTemplate"/> property.</summary>
    public static readonly StyledProperty<IDataTemplate?> DialogContentTemplateProperty =
        AvaloniaProperty.Register<Dialog, IDataTemplate?>(nameof(DialogContentTemplate));

    /// <summary>Defines the <see cref="IsOpen"/> property.</summary>
    public static readonly StyledProperty<bool> IsOpenProperty =
        AvaloniaProperty.Register<Dialog, bool>(nameof(IsOpen), defaultBindingMode: Avalonia.Data.BindingMode.TwoWay);

    /// <summary>Defines the <see cref="Title"/> property.</summary>
    public static readonly StyledProperty<string?> TitleProperty =
        AvaloniaProperty.Register<Dialog, string?>(nameof(Title));

    /// <summary>Defines the <see cref="Description"/> property.</summary>
    public static readonly StyledProperty<string?> DescriptionProperty =
        AvaloniaProperty.Register<Dialog, string?>(nameof(Description));

    /// <summary>Defines the <see cref="InitialFocus"/> property.</summary>
    public static readonly StyledProperty<IInputElement?> InitialFocusProperty =
        AvaloniaProperty.Register<Dialog, IInputElement?>(nameof(InitialFocus));

    /// <summary>Defines the <see cref="RestoreFocusTarget"/> property.</summary>
    public static readonly StyledProperty<IInputElement?> RestoreFocusTargetProperty =
        AvaloniaProperty.Register<Dialog, IInputElement?>(nameof(RestoreFocusTarget));

    /// <summary>Defines the <see cref="DialogWidth"/> property.</summary>
    public static readonly StyledProperty<double> DialogWidthProperty =
        AvaloniaProperty.Register<Dialog, double>(nameof(DialogWidth), double.NaN, validate: IsValidSize);

    /// <summary>Defines the <see cref="DialogHeight"/> property.</summary>
    public static readonly StyledProperty<double> DialogHeightProperty =
        AvaloniaProperty.Register<Dialog, double>(nameof(DialogHeight), double.NaN, validate: IsValidSize);

    /// <summary>Defines the <see cref="MinDialogWidth"/> property.</summary>
    public static readonly StyledProperty<double> MinDialogWidthProperty =
        AvaloniaProperty.Register<Dialog, double>(nameof(MinDialogWidth), 0, validate: value => value >= 0);

    /// <summary>Defines the <see cref="MaxDialogWidth"/> property.</summary>
    public static readonly StyledProperty<double> MaxDialogWidthProperty =
        AvaloniaProperty.Register<Dialog, double>(nameof(MaxDialogWidth), double.PositiveInfinity, validate: value => value >= 0);

    /// <summary>Defines the <see cref="MinDialogHeight"/> property.</summary>
    public static readonly StyledProperty<double> MinDialogHeightProperty =
        AvaloniaProperty.Register<Dialog, double>(nameof(MinDialogHeight), 0, validate: value => value >= 0);

    /// <summary>Defines the <see cref="MaxDialogHeight"/> property.</summary>
    public static readonly StyledProperty<double> MaxDialogHeightProperty =
        AvaloniaProperty.Register<Dialog, double>(nameof(MaxDialogHeight), double.PositiveInfinity, validate: value => value >= 0);

    /// <summary>Defines the <see cref="IsLightDismissEnabled"/> property.</summary>
    public static readonly StyledProperty<bool> IsLightDismissEnabledProperty =
        AvaloniaProperty.Register<Dialog, bool>(nameof(IsLightDismissEnabled));

    /// <summary>Defines the <see cref="IsEscapeKeyEnabled"/> property.</summary>
    public static readonly StyledProperty<bool> IsEscapeKeyEnabledProperty =
        AvaloniaProperty.Register<Dialog, bool>(nameof(IsEscapeKeyEnabled));

    /// <summary>Defines the <see cref="IsOverlayVisible"/> property.</summary>
    public static readonly StyledProperty<bool> IsOverlayVisibleProperty =
        AvaloniaProperty.Register<Dialog, bool>(nameof(IsOverlayVisible), true);

    /// <summary>Defines the <see cref="OverlayBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> OverlayBrushProperty =
        AvaloniaProperty.Register<Dialog, IBrush?>(
            nameof(OverlayBrush),
            new ImmutableSolidColorBrush(Color.FromArgb(112, 0, 0, 0)));

    /// <summary>Defines the <see cref="SurfaceBackground"/> property.</summary>
    public static readonly StyledProperty<IBrush?> SurfaceBackgroundProperty =
        AvaloniaProperty.Register<Dialog, IBrush?>(nameof(SurfaceBackground));

    /// <summary>Defines the <see cref="SurfaceBorderBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> SurfaceBorderBrushProperty =
        AvaloniaProperty.Register<Dialog, IBrush?>(nameof(SurfaceBorderBrush));

    /// <summary>Defines the <see cref="SurfaceBorderThickness"/> property.</summary>
    public static readonly StyledProperty<Thickness> SurfaceBorderThicknessProperty =
        AvaloniaProperty.Register<Dialog, Thickness>(nameof(SurfaceBorderThickness));

    /// <summary>Defines the <see cref="SurfacePadding"/> property.</summary>
    public static readonly StyledProperty<Thickness> SurfacePaddingProperty =
        AvaloniaProperty.Register<Dialog, Thickness>(nameof(SurfacePadding));

    /// <summary>Defines the <see cref="SurfaceMargin"/> property.</summary>
    public static readonly StyledProperty<Thickness> SurfaceMarginProperty =
        AvaloniaProperty.Register<Dialog, Thickness>(nameof(SurfaceMargin));

    /// <summary>Defines the <see cref="Service"/> property.</summary>
    public static readonly StyledProperty<IDialogHostService?> ServiceProperty =
        AvaloniaProperty.Register<Dialog, IDialogHostService?>(nameof(Service));

    /// <summary>Defines the <see cref="HostId"/> property.</summary>
    public static readonly StyledProperty<string> HostIdProperty =
        AvaloniaProperty.Register<Dialog, string>(
            nameof(HostId),
            DefaultHostId,
            validate: value => !string.IsNullOrWhiteSpace(value));

    /// <summary>Defines the <see cref="IsAnimationEnabled"/> property.</summary>
    public static readonly StyledProperty<bool> IsAnimationEnabledProperty =
        AvaloniaProperty.Register<Dialog, bool>(nameof(IsAnimationEnabled), true);

    /// <summary>Defines the <see cref="AnimationDuration"/> property.</summary>
    public static readonly StyledProperty<TimeSpan> AnimationDurationProperty =
        AvaloniaProperty.Register<Dialog, TimeSpan>(
            nameof(AnimationDuration),
            TimeSpan.FromMilliseconds(180),
            validate: value => value >= TimeSpan.Zero);

    /// <summary>Defines the <see cref="AnimationEasing"/> property.</summary>
    public static readonly StyledProperty<Easing> AnimationEasingProperty =
        AvaloniaProperty.Register<Dialog, Easing>(nameof(AnimationEasing), new CubicEaseOut());

    /// <summary>Defines the <see cref="SurfaceCornerRadius"/> property.</summary>
    public static readonly StyledProperty<CornerRadius> SurfaceCornerRadiusProperty =
        AvaloniaProperty.Register<Dialog, CornerRadius>(nameof(SurfaceCornerRadius));

    /// <summary>Defines the <see cref="SurfaceBoxShadow"/> property.</summary>
    public static readonly StyledProperty<BoxShadows> SurfaceBoxShadowProperty =
        AvaloniaProperty.Register<Dialog, BoxShadows>(nameof(SurfaceBoxShadow));

    /// <summary>Defines the <see cref="ScaleFrom"/> property.</summary>
    public static readonly StyledProperty<double> ScaleFromProperty =
        AvaloniaProperty.Register<Dialog, double>(
            nameof(ScaleFrom),
            0.94,
            validate: value => double.IsFinite(value) && value > 0);

    /// <summary>Defines the <see cref="HorizontalDialogAlignment"/> property.</summary>
    public static readonly StyledProperty<HorizontalAlignment> HorizontalDialogAlignmentProperty =
        AvaloniaProperty.Register<Dialog, HorizontalAlignment>(
            nameof(HorizontalDialogAlignment),
            HorizontalAlignment.Center);

    /// <summary>Defines the <see cref="VerticalDialogAlignment"/> property.</summary>
    public static readonly StyledProperty<VerticalAlignment> VerticalDialogAlignmentProperty =
        AvaloniaProperty.Register<Dialog, VerticalAlignment>(
            nameof(VerticalDialogAlignment),
            VerticalAlignment.Center);

    /// <summary>Defines the <see cref="CloseOverlayAutomationName"/> property.</summary>
    public static readonly StyledProperty<string> CloseOverlayAutomationNameProperty =
        AvaloniaProperty.Register<Dialog, string>(nameof(CloseOverlayAutomationName), "Close dialog");

    /// <summary>Defines the <see cref="OverlayTransition"/> property.</summary>
    public static readonly StyledProperty<IOverlayTransition?> OverlayTransitionProperty =
        AvaloniaProperty.Register<Dialog, IOverlayTransition?>(nameof(OverlayTransition));

    private readonly CloseDialogCommand _closeCommand;
    private readonly List<Dialog> _nestedDialogs = [];
    private ContentPresenter? _contentPresenter;
    private Border? _overlay;
    private Border? _surface;
    private ContentControl? _presenter;
    private Panel? _layerHost;
    private ScaleTransform? _scaleTransform;
    private IOverlayTransition? _activeCustomTransition;
    private bool _isBackgroundTabNavigationSuppressed;
    private KeyboardNavigationMode _savedBackgroundTabNavigation;
    private IDisposable? _openedTimer;
    private IDisposable? _closeTimer;
    private IInputElement? _previousFocus;
    private DialogRequest? _activeRequest;
    private HostOptions? _hostOptions;
    private IDialogHostService? _attachedService;
    private string? _attachedHostId;
    private bool _isOverlayCompositionActive;
    private float _overlayFromOpacity;
    private float _overlayToOpacity;
    private long _overlayAnimStartTimestamp;
    private TimeSpan _overlayAnimDuration;
    private Easing? _overlayAnimEasing;
    private bool _isSurfaceCloseCompositionActive;
    private float _surfaceCloseFromOpacity;
    private double _surfaceCloseFromScale;
    private long _surfaceCloseStartTimestamp;
    private TimeSpan _surfaceCloseDuration;
    private Easing? _surfaceCloseEasing;
    private bool _internalChange;
    private bool _isPresented;
    private bool _isVisualOpen;
    private bool _isOpenTransitionPending;
    private int _transitionVersion;
    private int _clearedNestedCount;

    static Dialog()
    {
        IsOpenProperty.Changed.AddClassHandler<Dialog>((dialog, args) => dialog.OnIsOpenChanged(args));
        ServiceProperty.Changed.AddClassHandler<Dialog>((dialog, _) => dialog.UpdateServiceRegistration());
        HostIdProperty.Changed.AddClassHandler<Dialog>((dialog, _) => dialog.UpdateServiceRegistration());
        IsAnimationEnabledProperty.Changed.AddClassHandler<Dialog>((dialog, _) => dialog.OnAnimationConfigurationChanged());
        AnimationDurationProperty.Changed.AddClassHandler<Dialog>((dialog, _) => dialog.OnAnimationConfigurationChanged());
        AnimationEasingProperty.Changed.AddClassHandler<Dialog>((dialog, _) => dialog.ConfigureTransitions());
        IsOverlayVisibleProperty.Changed.AddClassHandler<Dialog>((dialog, _) => dialog.ApplyVisualState(dialog._isVisualOpen));
        IsLightDismissEnabledProperty.Changed.AddClassHandler<Dialog>((dialog, _) => dialog.ApplyVisualState(dialog._isVisualOpen));
        ScaleFromProperty.Changed.AddClassHandler<Dialog>((dialog, _) => dialog.OnScaleFromChanged());
        HorizontalDialogAlignmentProperty.Changed.AddClassHandler<Dialog>((dialog, _) => dialog.ApplySurfaceAlignment());
        VerticalDialogAlignmentProperty.Changed.AddClassHandler<Dialog>((dialog, _) => dialog.ApplySurfaceAlignment());
        CloseOverlayAutomationNameProperty.Changed.AddClassHandler<Dialog>((dialog, _) => dialog.ApplyOverlayAutomationName());
        OverlayTransitionProperty.Changed.AddClassHandler<Dialog>((dialog, args) => dialog.OnOverlayTransitionChanged(args));
    }

    /// <summary>Gets or sets the content displayed in the dialog.</summary>
    public object? DialogContent { get => GetValue(DialogContentProperty); set => SetValue(DialogContentProperty, value); }

    /// <summary>Gets or sets the template used to render <see cref="DialogContent"/>.</summary>
    public IDataTemplate? DialogContentTemplate { get => GetValue(DialogContentTemplateProperty); set => SetValue(DialogContentTemplateProperty, value); }

    /// <summary>Gets or sets whether the dialog is open.</summary>
    public bool IsOpen { get => GetValue(IsOpenProperty); set => SetValue(IsOpenProperty, value); }

    /// <summary>Gets or sets the title announced to assistive technologies.</summary>
    public string? Title { get => GetValue(TitleProperty); set => SetValue(TitleProperty, value); }

    /// <summary>Gets or sets the description announced to assistive technologies.</summary>
    public string? Description { get => GetValue(DescriptionProperty); set => SetValue(DescriptionProperty, value); }

    /// <summary>Gets or sets the control focused when the dialog opens.</summary>
    public IInputElement? InitialFocus { get => GetValue(InitialFocusProperty); set => SetValue(InitialFocusProperty, value); }

    /// <summary>Gets or sets the control focused after the dialog closes.</summary>
    public IInputElement? RestoreFocusTarget { get => GetValue(RestoreFocusTargetProperty); set => SetValue(RestoreFocusTargetProperty, value); }

    /// <summary>Gets or sets the dialog width, or NaN for automatic sizing.</summary>
    public double DialogWidth { get => GetValue(DialogWidthProperty); set => SetValue(DialogWidthProperty, value); }

    /// <summary>Gets or sets the dialog height, or NaN for automatic sizing.</summary>
    public double DialogHeight { get => GetValue(DialogHeightProperty); set => SetValue(DialogHeightProperty, value); }

    /// <summary>Gets or sets the minimum dialog width.</summary>
    public double MinDialogWidth { get => GetValue(MinDialogWidthProperty); set => SetValue(MinDialogWidthProperty, value); }

    /// <summary>Gets or sets the maximum dialog width.</summary>
    public double MaxDialogWidth { get => GetValue(MaxDialogWidthProperty); set => SetValue(MaxDialogWidthProperty, value); }

    /// <summary>Gets or sets the minimum dialog height.</summary>
    public double MinDialogHeight { get => GetValue(MinDialogHeightProperty); set => SetValue(MinDialogHeightProperty, value); }

    /// <summary>Gets or sets the maximum dialog height.</summary>
    public double MaxDialogHeight { get => GetValue(MaxDialogHeightProperty); set => SetValue(MaxDialogHeightProperty, value); }

    /// <summary>Gets or sets whether interacting with the overlay closes the dialog.</summary>
    public bool IsLightDismissEnabled { get => GetValue(IsLightDismissEnabledProperty); set => SetValue(IsLightDismissEnabledProperty, value); }

    /// <summary>Gets or sets whether Escape closes the dialog.</summary>
    public bool IsEscapeKeyEnabled { get => GetValue(IsEscapeKeyEnabledProperty); set => SetValue(IsEscapeKeyEnabledProperty, value); }

    /// <summary>Gets or sets whether the modal overlay is visible.</summary>
    public bool IsOverlayVisible { get => GetValue(IsOverlayVisibleProperty); set => SetValue(IsOverlayVisibleProperty, value); }

    /// <summary>Gets or sets the brush used to dim primary content.</summary>
    public IBrush? OverlayBrush { get => GetValue(OverlayBrushProperty); set => SetValue(OverlayBrushProperty, value); }

    /// <summary>Gets or sets the background of the dialog surface.</summary>
    public IBrush? SurfaceBackground { get => GetValue(SurfaceBackgroundProperty); set => SetValue(SurfaceBackgroundProperty, value); }

    /// <summary>Gets or sets the border brush of the dialog surface.</summary>
    public IBrush? SurfaceBorderBrush { get => GetValue(SurfaceBorderBrushProperty); set => SetValue(SurfaceBorderBrushProperty, value); }

    /// <summary>Gets or sets the border thickness of the dialog surface.</summary>
    public Thickness SurfaceBorderThickness { get => GetValue(SurfaceBorderThicknessProperty); set => SetValue(SurfaceBorderThicknessProperty, value); }

    /// <summary>Gets or sets the padding inside the dialog surface.</summary>
    public Thickness SurfacePadding { get => GetValue(SurfacePaddingProperty); set => SetValue(SurfacePaddingProperty, value); }

    /// <summary>Gets or sets the space around the dialog surface.</summary>
    public Thickness SurfaceMargin { get => GetValue(SurfaceMarginProperty); set => SetValue(SurfaceMarginProperty, value); }

    /// <summary>Gets or sets the service whose requests this dialog hosts.</summary>
    public IDialogHostService? Service { get => GetValue(ServiceProperty); set => SetValue(ServiceProperty, value); }

    /// <summary>Gets or sets the identifier used to route service requests.</summary>
    public string HostId { get => GetValue(HostIdProperty); set => SetValue(HostIdProperty, value); }

    /// <summary>Gets or sets whether transitions are enabled.</summary>
    public bool IsAnimationEnabled { get => GetValue(IsAnimationEnabledProperty); set => SetValue(IsAnimationEnabledProperty, value); }

    /// <summary>Gets or sets the open and close transition duration.</summary>
    public TimeSpan AnimationDuration { get => GetValue(AnimationDurationProperty); set => SetValue(AnimationDurationProperty, value); }

    /// <summary>Gets or sets the easing function used by dialog transitions.</summary>
    public Easing AnimationEasing { get => GetValue(AnimationEasingProperty); set => SetValue(AnimationEasingProperty, value); }

    /// <summary>Gets or sets the corner radius of the dialog surface.</summary>
    public CornerRadius SurfaceCornerRadius { get => GetValue(SurfaceCornerRadiusProperty); set => SetValue(SurfaceCornerRadiusProperty, value); }

    /// <summary>Gets or sets the shadow of the dialog surface.</summary>
    public BoxShadows SurfaceBoxShadow { get => GetValue(SurfaceBoxShadowProperty); set => SetValue(SurfaceBoxShadowProperty, value); }

    /// <summary>Gets or sets the starting and closing scale factor applied to the dialog surface.</summary>
    public double ScaleFrom { get => GetValue(ScaleFromProperty); set => SetValue(ScaleFromProperty, value); }

    /// <summary>Gets or sets the horizontal alignment of the dialog surface within the host.</summary>
    public HorizontalAlignment HorizontalDialogAlignment
    {
        get => GetValue(HorizontalDialogAlignmentProperty);
        set => SetValue(HorizontalDialogAlignmentProperty, value);
    }

    /// <summary>Gets or sets the vertical alignment of the dialog surface within the host.</summary>
    public VerticalAlignment VerticalDialogAlignment
    {
        get => GetValue(VerticalDialogAlignmentProperty);
        set => SetValue(VerticalDialogAlignmentProperty, value);
    }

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

    /// <summary>Gets a command that closes the dialog and uses its parameter as the result.</summary>
    public ICommand CloseCommand { get; }

    /// <summary>Occurs before the dialog opens.</summary>
    public event EventHandler<DialogOpeningEventArgs>? Opening;

    /// <summary>Occurs after the dialog enters the open state.</summary>
    public event EventHandler? Opened;

    /// <summary>Occurs before the dialog closes and allows the operation to be canceled.</summary>
    public event EventHandler<DialogClosingEventArgs>? Closing;

    /// <summary>Occurs after the dialog closes.</summary>
    public event EventHandler<DialogClosedEventArgs>? Closed;

    /// <summary>Initializes a new dialog host.</summary>
    public Dialog()
    {
        _closeCommand = new CloseDialogCommand(this);
        CloseCommand = _closeCommand;
    }

    /// <summary>Attempts to close the dialog with an optional result.</summary>
    public bool TryClose(DialogCloseReason reason = DialogCloseReason.Programmatic, object? result = null)
    {
        if (_nestedDialogs.Count > 0)
        {
            return _nestedDialogs[^1].TryClose(reason, result);
        }

        if (!IsOpen)
        {
            return false;
        }

        var args = new DialogClosingEventArgs(reason, result);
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
    protected override Type StyleKeyOverride => typeof(Dialog);

    /// <summary>Raises the <see cref="Opening"/> event.</summary>
    protected virtual void OnOpening(DialogOpeningEventArgs e) => Opening?.Invoke(this, e);

    /// <summary>Raises the <see cref="Opened"/> event.</summary>
    protected virtual void OnOpened() => Opened?.Invoke(this, EventArgs.Empty);

    /// <summary>Raises the <see cref="Closing"/> event.</summary>
    protected virtual void OnClosing(DialogClosingEventArgs e) => Closing?.Invoke(this, e);

    /// <summary>Raises the <see cref="Closed"/> event.</summary>
    protected virtual void OnClosed(DialogClosedEventArgs e) => Closed?.Invoke(this, e);

    /// <summary>Creates a nested dialog instance used for stacked modal presentations.</summary>
    protected virtual Dialog CreateNestedDialog(DialogRequest request, object? content)
    {
        HostOptions? baseline = _hostOptions;
        var nested = new Dialog
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalContentAlignment,
            VerticalContentAlignment = VerticalContentAlignment,
            HorizontalDialogAlignment = HorizontalDialogAlignment,
            VerticalDialogAlignment = VerticalDialogAlignment,
            DialogWidth = baseline?.Width ?? DialogWidth,
            DialogHeight = baseline?.Height ?? DialogHeight,
            MinDialogWidth = MinDialogWidth,
            MaxDialogWidth = MaxDialogWidth,
            MinDialogHeight = MinDialogHeight,
            MaxDialogHeight = MaxDialogHeight,
            IsLightDismissEnabled = baseline?.IsLightDismissEnabled ?? IsLightDismissEnabled,
            IsEscapeKeyEnabled = baseline?.IsEscapeKeyEnabled ?? IsEscapeKeyEnabled,
            IsOverlayVisible = baseline?.IsOverlayVisible ?? IsOverlayVisible,
            InitialFocus = InitialFocus,
            RestoreFocusTarget = RestoreFocusTarget,
            OverlayBrush = OverlayBrush,
            CloseOverlayAutomationName = CloseOverlayAutomationName,
            SurfaceBackground = SurfaceBackground,
            SurfaceBorderBrush = SurfaceBorderBrush,
            SurfaceBorderThickness = SurfaceBorderThickness,
            SurfacePadding = SurfacePadding,
            SurfaceMargin = SurfaceMargin,
            DialogContentTemplate = DialogContentTemplate,
            SurfaceCornerRadius = SurfaceCornerRadius,
            SurfaceBoxShadow = SurfaceBoxShadow,
            ScaleFrom = ScaleFrom,
            OverlayTransition = OverlayTransition,
            IsAnimationEnabled = baseline?.IsAnimationEnabled ?? IsAnimationEnabled,
            AnimationDuration = baseline?.AnimationDuration ?? AnimationDuration,
            AnimationEasing = AnimationEasing,
        };
        if (Theme is not null)
        {
            nested.Theme = Theme;
        }

        return nested;
    }

    /// <inheritdoc />
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        CancelActiveCustomTransition();
        StopCompositionAnimations();
        RestoreBackgroundTabNavigation();
        if (_overlay is not null)
        {
            _overlay.PointerReleased -= OnOverlayPointerReleased;
        }

        base.OnApplyTemplate(e);
        _contentPresenter = e.NameScope.Find<ContentPresenter>(ContentPresenterPartName);
        _overlay = e.NameScope.Find<Border>(OverlayPartName);
        _surface = e.NameScope.Find<Border>(SurfacePartName);
        _presenter = e.NameScope.Find<ContentControl>(PresenterPartName);
        _layerHost = e.NameScope.Find<Panel>(LayerHostPartName);
        if (_overlay is not null)
        {
            _overlay.PointerReleased += OnOverlayPointerReleased;
        }

        ApplyOverlayAutomationName();
        ApplySurfaceAlignment();

        if (OverlayTransition is null)
        {
            EnsureBuiltInSurfaceTransform();
        }
        else
        {
            _scaleTransform = null;
        }

        if (IsOpen)
        {
            SuppressBackgroundTabNavigation();
        }

        if (_isOpenTransitionPending)
        {
            ClearTransitions();
            ApplyVisualState(false);
        }
        else
        {
            ApplyVisualState(_isVisualOpen);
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
        RestoreBackgroundTabNavigation();
        _isOpenTransitionPending = false;
        _previousFocus = null;
        _activeRequest = null;
        _hostOptions = null;
        _clearedNestedCount = 0;

        IDialogHostService? attachedService = _attachedService;
        string? attachedHostId = _attachedHostId;
        _attachedService = null;
        _attachedHostId = null;
        if (attachedService is not null && attachedHostId is not null)
        {
            attachedService.Detach(this, attachedHostId);
        }

        ClearNestedDialogs();
        base.OnDetachedFromVisualTree(e);
    }

    /// <inheritdoc />
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!e.Handled && e.Key == Key.Escape && IsOpen && IsEscapeKeyEnabled && _nestedDialogs.Count == 0)
        {
            e.Handled = TryClose(DialogCloseReason.EscapeKey);
        }
    }

    internal void Present(DialogRequest request, object? content)
    {
        if (IsOpen && _nestedDialogs.Count == 0 && ReferenceEquals(_activeRequest, request))
        {
            FocusDialogContent();
            return;
        }

        if (request.PresentationMode == DialogPresentationMode.Stack && IsOpen && _layerHost is not null)
        {
            if (_nestedDialogs.Count > 0 && ReferenceEquals(_nestedDialogs[^1]._activeRequest, request))
            {
                _nestedDialogs[^1].FocusDialogContent();
                return;
            }

            PresentNested(request, content);
            return;
        }

        if (_hostOptions is null)
        {
            _hostOptions = new HostOptions(
                DialogContent,
                DialogWidth,
                DialogHeight,
                Title,
                Description,
                IsLightDismissEnabled,
                IsEscapeKeyEnabled,
                IsOverlayVisible,
                IsAnimationEnabled,
                AnimationDuration);
        }
        else
        {
            ApplyHostOptions(_hostOptions, includeContent: false);
        }

        _activeRequest = request;
        SetCurrentValue(DialogContentProperty, content);
        SetCurrentValue(TitleProperty, request.Title);
        SetCurrentValue(DescriptionProperty, request.Description);

        if (request.Width is { } width)
        {
            SetCurrentValue(DialogWidthProperty, width);
        }

        if (request.Height is { } height)
        {
            SetCurrentValue(DialogHeightProperty, height);
        }

        if (request.IsLightDismissEnabled is { } lightDismiss)
        {
            SetCurrentValue(IsLightDismissEnabledProperty, lightDismiss);
        }

        if (request.IsEscapeKeyEnabled is { } escapeKey)
        {
            SetCurrentValue(IsEscapeKeyEnabledProperty, escapeKey);
        }

        if (request.IsOverlayVisible is { } overlayVisible)
        {
            SetCurrentValue(IsOverlayVisibleProperty, overlayVisible);
        }

        if (request.IsAnimationEnabled is { } animationEnabled)
        {
            SetCurrentValue(IsAnimationEnabledProperty, animationEnabled);
        }

        if (request.AnimationDuration is { } animationDuration)
        {
            SetCurrentValue(AnimationDurationProperty, animationDuration);
        }

        if (!IsOpen)
        {
            SetCurrentValue(IsOpenProperty, true);
        }
    }

    private void PresentNested(DialogRequest request, object? content)
    {
        Dialog nested = CreateNestedDialog(request, content)
            ?? throw new InvalidOperationException("CreateNestedDialog cannot return null.");
        nested.Closed += OnNestedDialogClosed;
        _nestedDialogs.Add(nested);
        _layerHost!.Children.Add(nested);
        nested.Present(request, content);
    }

    private void OnNestedDialogClosed(object? sender, DialogClosedEventArgs e)
    {
        if (sender is not Dialog nested)
        {
            return;
        }

        nested.Closed -= OnNestedDialogClosed;
        _nestedDialogs.Remove(nested);
        _layerHost?.Children.Remove(nested);
        if (_attachedService is not null && _attachedHostId is not null)
        {
            _attachedService.Complete(this, _attachedHostId, e.Result, e.Reason);
        }
    }

    private void ClearNestedDialogs()
    {
        foreach (Dialog nested in _nestedDialogs)
        {
            nested.Closed -= OnNestedDialogClosed;
            nested.CancelPendingTimers();
        }

        _nestedDialogs.Clear();
        _layerHost?.Children.Clear();
    }

    void IDialogHost.Present(DialogRequest request, object? content) => Present(request, content);

    private static bool IsValidSize(double value) => double.IsNaN(value) || value >= 0;

    private void OnIsOpenChanged(AvaloniaPropertyChangedEventArgs args)
    {
        var isOpen = args.GetNewValue<bool>();
        PseudoClasses.Set(":open", isOpen);
        _closeCommand.RaiseCanExecuteChanged();
        if (_internalChange)
        {
            return;
        }

        if (isOpen)
        {
            _previousFocus = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
            OnOpening(new DialogOpeningEventArgs(_activeRequest));
            if (!IsOpen)
            {
                return;
            }

            BeginOpen();
        }
        else
        {
            var closing = new DialogClosingEventArgs(DialogCloseReason.Programmatic, null);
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

            BeginClose(DialogCloseReason.Programmatic, null);
        }
    }

    private void BeginOpen()
    {
        _transitionVersion++;
        CancelPendingTimers();
        CancelActiveCustomTransition();
        SuppressBackgroundTabNavigation();
        if (_clearedNestedCount > 0)
        {
            int clearedNestedCount = _clearedNestedCount;
            _clearedNestedCount = 0;
            if (_attachedService is not null && _attachedHostId is not null)
            {
                for (int i = 0; i < clearedNestedCount; i++)
                {
                    _attachedService.Complete(this, _attachedHostId, null, DialogCloseReason.Programmatic);
                }
            }
        }

        var version = _transitionVersion;
        if (OverlayTransition is { } customTransition)
        {
            BeginCustomOpen(version, customTransition);
            return;
        }

        TimeSpan openDuration = GetEffectiveAnimationDuration();

        if (openDuration <= TimeSpan.Zero)
        {
            _isOpenTransitionPending = false;
            _isPresented = true;
            _isVisualOpen = true;
            StopCompositionAnimations(finalOverlayOpacity: IsOverlayVisible ? 1.0f : 0.0f);
            ClearTransitions();
            ApplyVisualState(true);
            ConfigureTransitions();
            FocusDialogContent();
            OnOpened();
            return;
        }

        if (_isPresented && _surface is not null && _overlay is not null && !_isOpenTransitionPending)
        {
            float currentOverlayOpacity = GetCurrentOverlayOpacity();
            StopSurfaceCloseCompositionForReopen();
            ConfigureTransitions();
            _isVisualOpen = true;
            ApplySurfaceVisualState(open: true);
            AnimateOverlayOpacity(currentOverlayOpacity, IsOverlayVisible ? 1.0f : 0.0f, openDuration);
            FocusDialogContent();
            ScheduleOpened(version, openDuration);
            return;
        }

        _isOpenTransitionPending = true;
        StopCompositionAnimations(finalOverlayOpacity: 0.0f);
        ClearTransitions();
        _isPresented = true;
        _isVisualOpen = false;
        ApplyVisualState(false);

        PresentationFrameScheduler.ScheduleAfterFirstFrame(this, () => StartOpenTransition(version));
    }

    private void BeginCustomOpen(int version, IOverlayTransition transition)
    {
        _isPresented = true;
        if (_overlay is not null)
        {
            _overlay.IsVisible = true;
            _overlay.IsHitTestVisible = true;
            if (!IsOverlayVisible)
            {
                _overlay.Opacity = 0;
            }
        }

        if (_surface is not null)
        {
            _surface.IsVisible = true;
            _surface.IsHitTestVisible = true;
        }

        Visual? overlayVisual = IsOverlayVisible ? _overlay : null;
        transition.PrepareOpen(this, overlayVisual, _surface);

        TimeSpan openDuration = IsAnimationEnabled ? transition.GetOpenDuration(this) : TimeSpan.Zero;
        if (!IsAnimationEnabled)
        {
            _isOpenTransitionPending = false;
            _isVisualOpen = true;
            FocusDialogContent();
            OnOpened();
            return;
        }

        _activeCustomTransition = transition;
        if (openDuration <= TimeSpan.Zero)
        {
            _isOpenTransitionPending = false;
            _isVisualOpen = true;
            FocusDialogContent();
            transition.RunOpen(this, overlayVisual, _surface, () => OnCustomOpenCompleted(version, transition));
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
            FocusDialogContent();
            transition.RunOpen(this, IsOverlayVisible ? _overlay : null, _surface, () => OnCustomOpenCompleted(version, transition));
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
        ConfigureTransitions();
        _isVisualOpen = true;
        TimeSpan duration = GetEffectiveAnimationDuration();
        ApplySurfaceVisualState(open: true);
        AnimateOverlayOpacity(0.0f, IsOverlayVisible ? 1.0f : 0.0f, duration);
        FocusDialogContent();
        ScheduleOpened(version, duration);
    }

    private void ScheduleOpened(int version, TimeSpan duration)
    {
        _openedTimer?.Dispose();
        _openedTimer = null;

        if (duration <= TimeSpan.Zero)
        {
            if (version == _transitionVersion && IsOpen)
            {
                CompleteOverlayComposition(IsOverlayVisible ? 1.0f : 0.0f);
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
                    CompleteOverlayComposition(IsOverlayVisible ? 1.0f : 0.0f);
                    OnOpened();
                }
            }
        }, duration, DispatcherPriority.Render);
    }

    private TimeSpan GetEffectiveAnimationDuration() =>
        IsAnimationEnabled ? AnimationDuration : TimeSpan.Zero;

    private void BeginClose(DialogCloseReason reason, object? result)
    {
        _transitionVersion++;
        CancelPendingTimers();
        CancelActiveCustomTransition();
        if (_nestedDialogs.Count > 0)
        {
            _clearedNestedCount += _nestedDialogs.Count;
            ClearNestedDialogs();
        }

        var version = _transitionVersion;
        bool wasOpenTransitionPending = _isOpenTransitionPending;
        _isOpenTransitionPending = false;
        _isVisualOpen = false;

        if (OverlayTransition is { } customTransition)
        {
            if (_surface is not null)
            {
                _surface.IsHitTestVisible = false;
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
                _surface,
                () => OnCustomCloseCompleted(version, customTransition, reason, result));
            return;
        }

        float currentOverlayOpacity = GetCurrentOverlayOpacity();
        (float currentSurfaceOpacity, double currentSurfaceScale) = GetCurrentSurfaceState();

        ConfigureTransitions();
        var duration = !wasOpenTransitionPending && _isPresented && _surface is not null && IsAnimationEnabled
            ? AnimationDuration
            : TimeSpan.Zero;
        if (duration <= TimeSpan.Zero)
        {
            StopCompositionAnimations(finalOverlayOpacity: 0.0f);
            ApplyVisualState(false);
            FinishClose(version, reason, result);
            return;
        }

        AnimateOverlayOpacity(currentOverlayOpacity, 0.0f, duration);
        AnimateSurfaceClose(currentSurfaceOpacity, currentSurfaceScale, duration);

        _closeTimer = DispatcherTimer.RunOnce(() =>
        {
            if (version == _transitionVersion)
            {
                _closeTimer = null;
            }

            FinishClose(version, reason, result);
        }, duration, DispatcherPriority.Render);
    }

    private void OnCustomCloseCompleted(int version, IOverlayTransition transition, DialogCloseReason reason, object? result)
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

    private void FinishClose(int version, DialogCloseReason reason, object? result)
    {
        if (version != _transitionVersion)
        {
            return;
        }

        bool hasCustomTransition = OverlayTransition is not null;
        if (!hasCustomTransition)
        {
            StopCompositionAnimations(finalOverlayOpacity: 0.0f, finalSurfaceOpacity: 0.0f);
        }

        bool hadActiveRequest = _activeRequest is not null;
        int clearedNestedCount = _clearedNestedCount;
        _activeRequest = null;
        _clearedNestedCount = 0;
        _isPresented = false;

        if (_overlay is not null)
        {
            _overlay.IsVisible = false;
            _overlay.IsHitTestVisible = false;
            if (!hasCustomTransition)
            {
                OverlayCompositionAnimator.SetOpacityWithoutTransition(_overlay, 0);
            }
        }

        if (_surface is not null)
        {
            _surface.IsVisible = false;
            _surface.IsHitTestVisible = false;
            if (!hasCustomTransition)
            {
                OverlayCompositionAnimator.SetOpacityWithoutTransition(_surface, 0);
            }
        }

        if (!hasCustomTransition && _scaleTransform is not null)
        {
            double closedScale = ScaleFrom;
            OverlayCompositionAnimator.SetScaleWithoutTransition(_scaleTransform, closedScale, closedScale);
        }

        RestoreBackgroundTabNavigation();
        OnClosed(new DialogClosedEventArgs(reason, result));
        if (!IsOpen)
        {
            RestoreHostOptions();
        }

        if (hadActiveRequest && _attachedService is not null && _attachedHostId is not null)
        {
            for (int i = 0; i < clearedNestedCount; i++)
            {
                _attachedService.Complete(this, _attachedHostId, null, reason);
            }

            _attachedService.Complete(this, _attachedHostId, result, reason);
        }

        if (!IsOpen)
        {
            RestoreFocus();
        }

        _previousFocus = null;
    }

    private void FocusDialogContent()
    {
        int version = _transitionVersion;
        Dispatcher.UIThread.Post(() =>
        {
            if (version != _transitionVersion || !IsOpen)
            {
                return;
            }

            var focusTarget = IsFocusableDialogContent(InitialFocus)
                ? InitialFocus
                : _presenter?
                .GetVisualDescendants()
                .OfType<Control>()
                .FirstOrDefault(IsFocusable);
            (focusTarget ?? _presenter ?? this).Focus();
        }, DispatcherPriority.Input);
    }

    private bool IsFocusableDialogContent(IInputElement? target) =>
        IsFocusable(target) &&
        target is Visual visual &&
        (ReferenceEquals(visual, _presenter) || visual.GetVisualAncestors().Any(ancestor => ReferenceEquals(ancestor, _presenter)));

    private void RestoreFocus()
    {
        if (RestoreFocusTarget is { } restoreTarget && IsFocusable(restoreTarget))
        {
            restoreTarget.Focus();
        }
        else if (_previousFocus is { } previousFocus && IsFocusable(previousFocus))
        {
            previousFocus.Focus();
        }
    }

    private static bool IsFocusable(IInputElement? target) =>
        target is Control { Focusable: true, IsEffectivelyEnabled: true, IsEffectivelyVisible: true };

    private void OnOverlayPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (IsOpen &&
            IsLightDismissEnabled &&
            e.InitialPressMouseButton == MouseButton.Left &&
            _nestedDialogs.Count == 0)
        {
            e.Handled = TryClose(DialogCloseReason.LightDismiss);
        }
    }

    private void ApplyVisualState(bool open)
    {
        if (_overlay is not null)
        {
            double targetOverlayOpacity = open && IsOverlayVisible ? 1 : 0;
            if (_isOverlayCompositionActive)
            {
                _isOverlayCompositionActive = false;
                OverlayCompositionAnimator.StopOpacity(_overlay, (float)targetOverlayOpacity);
            }

            _overlay.IsVisible = _isPresented;
            _overlay.IsHitTestVisible = _isPresented;
            if (OverlayTransition is null || !IsOverlayVisible)
            {
                _overlay.Opacity = targetOverlayOpacity;
            }
        }

        ApplySurfaceVisualState(open);
    }

    private void ApplySurfaceVisualState(bool open)
    {
        if (_surface is not null)
        {
            _surface.IsVisible = _isPresented;
            _surface.IsHitTestVisible = open;
            if (OverlayTransition is null)
            {
                _surface.Opacity = open ? 1 : 0;
            }
        }

        if (OverlayTransition is null && _scaleTransform is not null)
        {
            var scale = open ? 1 : ScaleFrom;
            _scaleTransform.ScaleX = scale;
            _scaleTransform.ScaleY = scale;
        }
    }

    private void AnimateOverlayOpacity(float fromOpacity, float targetOpacity, TimeSpan duration)
    {
        if (_overlay is null)
        {
            return;
        }

        _overlay.IsVisible = _isPresented;
        _overlay.IsHitTestVisible = _isPresented;

        if (duration <= TimeSpan.Zero || Math.Abs(targetOpacity - fromOpacity) <= 0.001f)
        {
            _isOverlayCompositionActive = false;
            OverlayCompositionAnimator.StopOpacity(_overlay, targetOpacity);
            OverlayCompositionAnimator.SetOpacityWithoutTransition(_overlay, targetOpacity);
            return;
        }

        if (OverlayCompositionAnimator.TryAnimateOpacity(_overlay, fromOpacity, targetOpacity, duration, AnimationEasing))
        {
            _isOverlayCompositionActive = true;
            _overlayFromOpacity = fromOpacity;
            _overlayToOpacity = targetOpacity;
            _overlayAnimStartTimestamp = Stopwatch.GetTimestamp();
            _overlayAnimDuration = duration;
            _overlayAnimEasing = AnimationEasing;
            return;
        }

        _isOverlayCompositionActive = false;
        _overlay.Opacity = targetOpacity;
    }

    private void AnimateSurfaceClose(float fromOpacity, double fromScale, TimeSpan duration)
    {
        if (_surface is null)
        {
            return;
        }

        _surface.IsVisible = _isPresented;
        _surface.IsHitTestVisible = false;

        if (duration > TimeSpan.Zero &&
            _scaleTransform is not null &&
            OverlayCompositionAnimator.HasCompositionVisual(_surface))
        {
            OverlayCompositionAnimator.SetOpacityWithoutTransition(_surface, fromOpacity);
            OverlayCompositionAnimator.SetScaleWithoutTransition(_scaleTransform, 1.0, 1.0);
            bool opacityAnimated = OverlayCompositionAnimator.TryAnimateOpacity(
                _surface,
                fromOpacity,
                0.0f,
                duration,
                AnimationEasing);
            double closedScale = ScaleFrom;
            bool scaleAnimated = OverlayCompositionAnimator.TryAnimateScale(
                _surface,
                new Vector3D(fromScale, fromScale, 1.0),
                new Vector3D(closedScale, closedScale, 1.0),
                OverlayCompositionAnimator.GetCenterPoint(_surface),
                duration,
                AnimationEasing);
            if (opacityAnimated && scaleAnimated)
            {
                _isSurfaceCloseCompositionActive = true;
                _surfaceCloseFromOpacity = fromOpacity;
                _surfaceCloseFromScale = fromScale;
                _surfaceCloseStartTimestamp = Stopwatch.GetTimestamp();
                _surfaceCloseDuration = duration;
                _surfaceCloseEasing = AnimationEasing;
                return;
            }
        }

        _isSurfaceCloseCompositionActive = false;
        OverlayCompositionAnimator.StopAll(_surface, finalScale: new Vector3D(1.0, 1.0, 1.0));
        _surface.Opacity = 0;
        if (_scaleTransform is not null)
        {
            double closedScale = ScaleFrom;
            _scaleTransform.ScaleX = closedScale;
            _scaleTransform.ScaleY = closedScale;
        }
    }

    private void StopSurfaceCloseCompositionForReopen()
    {
        if (!_isSurfaceCloseCompositionActive || _surface is null)
        {
            return;
        }

        (float currentOpacity, double currentScale) = GetCurrentSurfaceState();
        _isSurfaceCloseCompositionActive = false;
        OverlayCompositionAnimator.StopAll(
            _surface,
            finalOpacity: currentOpacity,
            finalScale: new Vector3D(1.0, 1.0, 1.0));
        OverlayCompositionAnimator.SetOpacityWithoutTransition(_surface, currentOpacity);
        if (_scaleTransform is not null)
        {
            OverlayCompositionAnimator.SetScaleWithoutTransition(_scaleTransform, currentScale, currentScale);
        }
    }

    private void CompleteOverlayComposition(float targetOpacity)
    {
        if (!_isOverlayCompositionActive || _overlay is null)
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

    private (float Opacity, double Scale) GetCurrentSurfaceState()
    {
        if (!_isSurfaceCloseCompositionActive)
        {
            return (
                (float)Math.Clamp(_surface?.Opacity ?? 0.0, 0.0, 1.0),
                _scaleTransform?.ScaleX ?? 1.0);
        }

        double progress = OverlayCompositionAnimator.EvaluateProgress(
            _surfaceCloseStartTimestamp,
            _surfaceCloseDuration,
            _surfaceCloseEasing,
            Stopwatch.GetTimestamp());
        float opacity = (float)Math.Clamp(_surfaceCloseFromOpacity * (1.0 - progress), 0.0, 1.0);
        double scale = _surfaceCloseFromScale + ((ScaleFrom - _surfaceCloseFromScale) * progress);
        return (opacity, scale);
    }

    private void StopCompositionAnimations(float? finalOverlayOpacity = null, float? finalSurfaceOpacity = null)
    {
        _isOverlayCompositionActive = false;
        _isSurfaceCloseCompositionActive = false;
        OverlayCompositionAnimator.StopOpacity(_overlay, finalOverlayOpacity);
        OverlayCompositionAnimator.StopAll(_surface, finalOpacity: finalSurfaceOpacity, finalScale: new Vector3D(1.0, 1.0, 1.0));
    }

    private void OnAnimationConfigurationChanged()
    {
        if (OverlayTransition is not null)
        {
            return;
        }

        if (_isOpenTransitionPending && IsOpen && GetEffectiveAnimationDuration() <= TimeSpan.Zero)
        {
            _transitionVersion++;
            CancelPendingTimers();
            _isOpenTransitionPending = false;
            _isPresented = true;
            _isVisualOpen = true;
            StopCompositionAnimations(finalOverlayOpacity: IsOverlayVisible ? 1.0f : 0.0f);
            ClearTransitions();
            ApplyVisualState(true);
            ConfigureTransitions();
            FocusDialogContent();
            OnOpened();
            return;
        }

        ConfigureTransitions();
    }

    private void ConfigureTransitions()
    {
        if (OverlayTransition is not null || _isOpenTransitionPending || _overlay is null || _surface is null || _scaleTransform is null)
        {
            return;
        }

        var duration = IsAnimationEnabled ? AnimationDuration : TimeSpan.Zero;
        _overlay.Transitions = new Transitions
        {
            new DoubleTransition
            {
                Property = Visual.OpacityProperty,
                Duration = duration,
                Easing = AnimationEasing,
            },
        };
        _surface.Transitions = new Transitions
        {
            new DoubleTransition
            {
                Property = Visual.OpacityProperty,
                Duration = duration,
                Easing = AnimationEasing,
            },
        };
        _scaleTransform.Transitions = new Transitions
        {
            new DoubleTransition
            {
                Property = ScaleTransform.ScaleXProperty,
                Duration = duration,
                Easing = AnimationEasing,
            },
            new DoubleTransition
            {
                Property = ScaleTransform.ScaleYProperty,
                Duration = duration,
                Easing = AnimationEasing,
            },
        };
    }

    private void ClearTransitions()
    {
        if (OverlayTransition is not null)
        {
            return;
        }

        if (_overlay is not null)
        {
            _overlay.Transitions = null;
        }

        if (_surface is not null)
        {
            _surface.Transitions = null;
        }

        if (_scaleTransform is not null)
        {
            _scaleTransform.Transitions = null;
        }
    }

    private void EnsureBuiltInSurfaceTransform()
    {
        if (_surface is null)
        {
            return;
        }

        double initialScale = _isVisualOpen ? 1.0 : ScaleFrom;
        _scaleTransform ??= new ScaleTransform(initialScale, initialScale);
        _surface.RenderTransform = _scaleTransform;
        _surface.RenderTransformOrigin = RelativePoint.Center;
    }

    private void OnScaleFromChanged()
    {
        if (OverlayTransition is null && !_isVisualOpen && _scaleTransform is not null)
        {
            double closedScale = ScaleFrom;
            OverlayCompositionAnimator.SetScaleWithoutTransition(_scaleTransform, closedScale, closedScale);
        }
    }

    private void ApplySurfaceAlignment()
    {
        if (_surface is not null)
        {
            _surface.HorizontalAlignment = HorizontalDialogAlignment;
            _surface.VerticalAlignment = VerticalDialogAlignment;
        }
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
            EnsureBuiltInSurfaceTransform();
            ConfigureTransitions();
        }
        else
        {
            StopCompositionAnimations();
            _scaleTransform = null;
        }
    }

    private void CancelActiveCustomTransition()
    {
        if (_activeCustomTransition is not null)
        {
            IOverlayTransition active = _activeCustomTransition;
            _activeCustomTransition = null;
            active.Cancel(this, IsOverlayVisible ? _overlay : null, _surface);
        }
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

    private void CancelPendingTimers()
    {
        _openedTimer?.Dispose();
        _openedTimer = null;
        _closeTimer?.Dispose();
        _closeTimer = null;
    }

    private void UpdateServiceRegistration()
    {
        if (VisualRoot is null)
        {
            return;
        }

        IDialogHostService? next = Service;
        string hostId = HostId;
        if (ReferenceEquals(next, _attachedService) && string.Equals(hostId, _attachedHostId, StringComparison.Ordinal))
        {
            return;
        }

        if (_attachedService is not null && _attachedHostId is not null)
        {
            IDialogHostService previousService = _attachedService;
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
            SetCurrentValue(DialogContentProperty, options.DialogContent);
        }

        SetCurrentValue(DialogWidthProperty, options.Width);
        SetCurrentValue(DialogHeightProperty, options.Height);
        SetCurrentValue(TitleProperty, options.Title);
        SetCurrentValue(DescriptionProperty, options.Description);
        SetCurrentValue(IsLightDismissEnabledProperty, options.IsLightDismissEnabled);
        SetCurrentValue(IsEscapeKeyEnabledProperty, options.IsEscapeKeyEnabled);
        SetCurrentValue(IsOverlayVisibleProperty, options.IsOverlayVisible);
        SetCurrentValue(IsAnimationEnabledProperty, options.IsAnimationEnabled);
        SetCurrentValue(AnimationDurationProperty, options.AnimationDuration);
    }

    private sealed class CloseDialogCommand(Dialog owner) : ICommand
    {
        public event EventHandler? CanExecuteChanged;

        public bool CanExecute(object? parameter) => owner.IsOpen;

        public void Execute(object? parameter) => owner.TryClose(DialogCloseReason.Command, parameter);

        public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }

    private sealed record HostOptions(
        object? DialogContent,
        double Width,
        double Height,
        string? Title,
        string? Description,
        bool IsLightDismissEnabled,
        bool IsEscapeKeyEnabled,
        bool IsOverlayVisible,
        bool IsAnimationEnabled,
        TimeSpan AnimationDuration);
}
