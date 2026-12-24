using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Aviora.Presentation.Dialogs;

namespace Aviora.Controls;

/// <summary>
/// Unified composite presentation host combining <see cref="HeroHost"/>, <see cref="Drawer"/>,
/// <see cref="Dialog"/>, <see cref="LoadingOverlay"/>, and <see cref="ToastHost"/> under one root control.
/// </summary>
[TemplatePart(HeroHostPartName, typeof(HeroHost))]
[TemplatePart(DrawerPartName, typeof(Drawer))]
[TemplatePart(DialogPartName, typeof(Dialog))]
[TemplatePart(LoadingOverlayPartName, typeof(LoadingOverlay))]
[TemplatePart(ToastHostPartName, typeof(ToastHost))]
[TemplatePart(ContentPresenterPartName, typeof(ContentPresenter))]
public class AvioraHost : ContentControl
{
    /// <summary>The default identifier used to match service requests to this composite host.</summary>
    public const string DefaultHostId = DialogHostIds.DefaultId;

    internal const string HeroHostPartName = "PART_HeroHost";
    internal const string DrawerPartName = "PART_Drawer";
    internal const string DialogPartName = "PART_Dialog";
    internal const string LoadingOverlayPartName = "PART_LoadingOverlay";
    internal const string ToastHostPartName = "PART_ToastHost";
    internal const string ContentPresenterPartName = "PART_ContentPresenter";

    /// <summary>Defines the <see cref="HostId"/> property.</summary>
    public static readonly StyledProperty<string> HostIdProperty =
        AvaloniaProperty.Register<AvioraHost, string>(
            nameof(HostId),
            DefaultHostId,
            validate: value => !string.IsNullOrWhiteSpace(value));

    /// <summary>Defines the <see cref="DialogService"/> property.</summary>
    public static readonly StyledProperty<IDialogHostService?> DialogServiceProperty =
        AvaloniaProperty.Register<AvioraHost, IDialogHostService?>(nameof(DialogService));

    /// <summary>Defines the <see cref="DrawerService"/> property.</summary>
    public static readonly StyledProperty<IDrawerHostService?> DrawerServiceProperty =
        AvaloniaProperty.Register<AvioraHost, IDrawerHostService?>(nameof(DrawerService));

    /// <summary>Defines the <see cref="ToastService"/> property.</summary>
    public static readonly StyledProperty<IToastHostService?> ToastServiceProperty =
        AvaloniaProperty.Register<AvioraHost, IToastHostService?>(nameof(ToastService));

    /// <summary>Defines the <see cref="LoadingService"/> property.</summary>
    public static readonly StyledProperty<ILoadingHostService?> LoadingServiceProperty =
        AvaloniaProperty.Register<AvioraHost, ILoadingHostService?>(nameof(LoadingService));

    /// <summary>Defines the <see cref="IsHeroEnabled"/> property.</summary>
    public static readonly StyledProperty<bool> IsHeroEnabledProperty =
        AvaloniaProperty.Register<AvioraHost, bool>(nameof(IsHeroEnabled), true);

    /// <summary>Defines the <see cref="HeroDuration"/> property.</summary>
    public static readonly StyledProperty<TimeSpan> HeroDurationProperty =
        AvaloniaProperty.Register<AvioraHost, TimeSpan>(
            nameof(HeroDuration),
            TimeSpan.FromMilliseconds(320),
            validate: value => value >= TimeSpan.Zero);

    /// <summary>Defines the <see cref="HeroFlightMode"/> property.</summary>
    public static readonly StyledProperty<HeroFlightMode> HeroFlightModeProperty =
        AvaloniaProperty.Register<AvioraHost, HeroFlightMode>(nameof(HeroFlightMode), HeroFlightMode.Arc);

    /// <summary>Defines the <see cref="HeroShuttleMode"/> property.</summary>
    public static readonly StyledProperty<HeroShuttleMode> HeroShuttleModeProperty =
        AvaloniaProperty.Register<AvioraHost, HeroShuttleMode>(nameof(HeroShuttleMode), HeroShuttleMode.Snapshot);

    /// <summary>Defines the <see cref="HeroEasing"/> property.</summary>
    public static readonly StyledProperty<Easing?> HeroEasingProperty =
        AvaloniaProperty.Register<AvioraHost, Easing?>(nameof(HeroEasing));

    /// <summary>Defines the <see cref="IsDrawerEnabled"/> property.</summary>
    public static readonly StyledProperty<bool> IsDrawerEnabledProperty =
        AvaloniaProperty.Register<AvioraHost, bool>(nameof(IsDrawerEnabled), true);

    /// <summary>Defines the <see cref="IsDialogEnabled"/> property.</summary>
    public static readonly StyledProperty<bool> IsDialogEnabledProperty =
        AvaloniaProperty.Register<AvioraHost, bool>(nameof(IsDialogEnabled), true);

    /// <summary>Defines the <see cref="IsLoadingEnabled"/> property.</summary>
    public static readonly StyledProperty<bool> IsLoadingEnabledProperty =
        AvaloniaProperty.Register<AvioraHost, bool>(nameof(IsLoadingEnabled), true);

    /// <summary>Defines the <see cref="IsToastEnabled"/> property.</summary>
    public static readonly StyledProperty<bool> IsToastEnabledProperty =
        AvaloniaProperty.Register<AvioraHost, bool>(nameof(IsToastEnabled), true);

    /// <summary>Defines the <see cref="UseOverlayLayer"/> property.</summary>
    public static readonly StyledProperty<bool> UseOverlayLayerProperty =
        AvaloniaProperty.Register<AvioraHost, bool>(nameof(UseOverlayLayer), false);

    private HeroHost? _templateHeroHost;
    private Drawer? _templateDrawer;
    private Dialog? _templateDialog;
    private LoadingOverlay? _templateLoadingOverlay;
    private ToastHost? _templateToastHost;
    private ContentPresenter? _contentPresenter;

    private OverlayLayer? _mountedOverlayLayer;
    private ToastHost? _overlayRoot;
    private Drawer? _overlayDrawer;
    private Dialog? _overlayDialog;
    private LoadingOverlay? _overlayLoadingOverlay;
    private ToastHost? _overlayToastHost;

    static AvioraHost()
    {
        HorizontalContentAlignmentProperty.OverrideDefaultValue<AvioraHost>(HorizontalAlignment.Stretch);
        VerticalContentAlignmentProperty.OverrideDefaultValue<AvioraHost>(VerticalAlignment.Stretch);
        TemplateProperty.OverrideDefaultValue<AvioraHost>(CreateDefaultTemplate());

        HostIdProperty.Changed.AddClassHandler<AvioraHost>((host, _) => host.SynchronizeHosts());
        DialogServiceProperty.Changed.AddClassHandler<AvioraHost>((host, _) => host.SynchronizeHosts());
        DrawerServiceProperty.Changed.AddClassHandler<AvioraHost>((host, _) => host.SynchronizeHosts());
        ToastServiceProperty.Changed.AddClassHandler<AvioraHost>((host, _) => host.SynchronizeHosts());
        LoadingServiceProperty.Changed.AddClassHandler<AvioraHost>((host, _) => host.SynchronizeHosts());
        IsHeroEnabledProperty.Changed.AddClassHandler<AvioraHost>((host, _) => host.SynchronizeHosts());
        HeroDurationProperty.Changed.AddClassHandler<AvioraHost>((host, _) => host.ApplyHeroDuration());
        HeroFlightModeProperty.Changed.AddClassHandler<AvioraHost>((host, _) => host.ApplyHeroFlightMode());
        HeroShuttleModeProperty.Changed.AddClassHandler<AvioraHost>((host, _) => host.ApplyHeroShuttleMode());
        HeroEasingProperty.Changed.AddClassHandler<AvioraHost>((host, _) => host.ApplyHeroEasing());
        IsDrawerEnabledProperty.Changed.AddClassHandler<AvioraHost>((host, _) => host.SynchronizeHosts());
        IsDialogEnabledProperty.Changed.AddClassHandler<AvioraHost>((host, _) => host.SynchronizeHosts());
        IsLoadingEnabledProperty.Changed.AddClassHandler<AvioraHost>((host, _) => host.SynchronizeHosts());
        IsToastEnabledProperty.Changed.AddClassHandler<AvioraHost>((host, _) => host.SynchronizeHosts());
        UseOverlayLayerProperty.Changed.AddClassHandler<AvioraHost>((host, _) => host.SynchronizeHosts());
    }

    /// <summary>Gets or sets the identifier used to route service requests across all hosted presentation layers.</summary>
    public string HostId
    {
        get => GetValue(HostIdProperty);
        set => SetValue(HostIdProperty, value);
    }

    /// <summary>Gets or sets the dialog service attached to this host.</summary>
    public IDialogHostService? DialogService
    {
        get => GetValue(DialogServiceProperty);
        set => SetValue(DialogServiceProperty, value);
    }

    /// <summary>Gets or sets the drawer service attached to this host.</summary>
    public IDrawerHostService? DrawerService
    {
        get => GetValue(DrawerServiceProperty);
        set => SetValue(DrawerServiceProperty, value);
    }

    /// <summary>Gets or sets the toast service attached to this host.</summary>
    public IToastHostService? ToastService
    {
        get => GetValue(ToastServiceProperty);
        set => SetValue(ToastServiceProperty, value);
    }

    /// <summary>Gets or sets the loading service attached to this host.</summary>
    public ILoadingHostService? LoadingService
    {
        get => GetValue(LoadingServiceProperty);
        set => SetValue(LoadingServiceProperty, value);
    }

    /// <summary>Gets or sets whether shared-element hero transitions are enabled on this host.</summary>
    public bool IsHeroEnabled
    {
        get => GetValue(IsHeroEnabledProperty);
        set => SetValue(IsHeroEnabledProperty, value);
    }

    /// <summary>Gets or sets the default flight duration forwarded to the embedded <see cref="HeroHost"/>.</summary>
    public TimeSpan HeroDuration
    {
        get => GetValue(HeroDurationProperty);
        set => SetValue(HeroDurationProperty, value);
    }

    /// <summary>Gets or sets the default flight interpolation mode forwarded to the embedded <see cref="HeroHost"/>.</summary>
    public HeroFlightMode HeroFlightMode
    {
        get => GetValue(HeroFlightModeProperty);
        set => SetValue(HeroFlightModeProperty, value);
    }

    /// <summary>Gets or sets the default shuttle rendering mode forwarded to the embedded <see cref="HeroHost"/>.</summary>
    public HeroShuttleMode HeroShuttleMode
    {
        get => GetValue(HeroShuttleModeProperty);
        set => SetValue(HeroShuttleModeProperty, value);
    }

    /// <summary>Gets or sets an optional default easing override forwarded to the embedded <see cref="HeroHost"/>.</summary>
    public Easing? HeroEasing
    {
        get => GetValue(HeroEasingProperty);
        set => SetValue(HeroEasingProperty, value);
    }

    /// <summary>Gets or sets whether the drawer presentation layer is enabled and attached.</summary>
    public bool IsDrawerEnabled
    {
        get => GetValue(IsDrawerEnabledProperty);
        set => SetValue(IsDrawerEnabledProperty, value);
    }

    /// <summary>Gets or sets whether the dialog presentation layer is enabled and attached.</summary>
    public bool IsDialogEnabled
    {
        get => GetValue(IsDialogEnabledProperty);
        set => SetValue(IsDialogEnabledProperty, value);
    }

    /// <summary>Gets or sets whether the loading overlay presentation layer is enabled and attached.</summary>
    public bool IsLoadingEnabled
    {
        get => GetValue(IsLoadingEnabledProperty);
        set => SetValue(IsLoadingEnabledProperty, value);
    }

    /// <summary>Gets or sets whether the toast notification layer is enabled and attached.</summary>
    public bool IsToastEnabled
    {
        get => GetValue(IsToastEnabledProperty);
        set => SetValue(IsToastEnabledProperty, value);
    }

    /// <summary>
    /// Gets or sets whether overlay presentation layers (<see cref="Drawer"/>, <see cref="Dialog"/>,
    /// <see cref="LoadingOverlay"/>, and <see cref="ToastHost"/>) are mounted into the top-level
    /// <see cref="OverlayLayer"/> instead of wrapping content inline.
    /// </summary>
    public bool UseOverlayLayer
    {
        get => GetValue(UseOverlayLayerProperty);
        set => SetValue(UseOverlayLayerProperty, value);
    }

    /// <summary>Gets the active <see cref="HeroHost"/> part for advanced configuration.</summary>
    public HeroHost? HeroHost => _templateHeroHost;

    /// <summary>Gets the active <see cref="Drawer"/> host for advanced configuration.</summary>
    public Drawer? Drawer => _overlayDrawer ?? _templateDrawer;

    /// <summary>Gets the active <see cref="Dialog"/> host for advanced configuration.</summary>
    public Dialog? Dialog => _overlayDialog ?? _templateDialog;

    /// <summary>Gets the active <see cref="LoadingOverlay"/> host for advanced configuration.</summary>
    public LoadingOverlay? LoadingOverlay => _overlayLoadingOverlay ?? _templateLoadingOverlay;

    /// <summary>Gets the active <see cref="ToastHost"/> host for advanced configuration.</summary>
    public ToastHost? ToastHost => _overlayToastHost ?? _templateToastHost;

    internal bool IsMountedInOverlayLayer => _mountedOverlayLayer is not null && _overlayRoot is not null;

    internal ContentPresenter? ContentPresenterPart => _contentPresenter;

    /// <inheritdoc />
    protected override Type StyleKeyOverride => typeof(AvioraHost);

    /// <summary>Creates the programmatic fallback control template used when no control theme is applied.</summary>
    public static IControlTemplate CreateDefaultTemplate() =>
        new FuncControlTemplate<AvioraHost>((parent, scope) =>
        {
            var contentPresenter = new ContentPresenter
            {
                Name = ContentPresenterPartName,
                [~ContentPresenter.ContentProperty] = parent[~ContentProperty],
                [~ContentPresenter.ContentTemplateProperty] = parent[~ContentTemplateProperty],
                [~ContentPresenter.HorizontalContentAlignmentProperty] = parent[~HorizontalContentAlignmentProperty],
                [~ContentPresenter.VerticalContentAlignmentProperty] = parent[~VerticalContentAlignmentProperty],
            };
            scope.Register(ContentPresenterPartName, contentPresenter);

            var heroHost = new HeroHost
            {
                Name = HeroHostPartName,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Stretch,
                Content = contentPresenter,
            };
            scope.Register(HeroHostPartName, heroHost);

            var drawer = new Drawer
            {
                Name = DrawerPartName,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Stretch,
                Content = heroHost,
            };
            scope.Register(DrawerPartName, drawer);

            var dialog = new Dialog
            {
                Name = DialogPartName,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Stretch,
                Content = drawer,
            };
            scope.Register(DialogPartName, dialog);

            var loadingOverlay = new LoadingOverlay
            {
                Name = LoadingOverlayPartName,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Stretch,
                Content = dialog,
            };
            scope.Register(LoadingOverlayPartName, loadingOverlay);

            var toastHost = new ToastHost
            {
                Name = ToastHostPartName,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Stretch,
                Content = loadingOverlay,
            };
            scope.Register(ToastHostPartName, toastHost);

            return toastHost;
        });

    /// <inheritdoc />
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        DetachTemplateOverlayHosts();

        base.OnApplyTemplate(e);

        _templateHeroHost = e.NameScope.Find<HeroHost>(HeroHostPartName);
        _templateDrawer = e.NameScope.Find<Drawer>(DrawerPartName);
        _templateDialog = e.NameScope.Find<Dialog>(DialogPartName);
        _templateLoadingOverlay = e.NameScope.Find<LoadingOverlay>(LoadingOverlayPartName);
        _templateToastHost = e.NameScope.Find<ToastHost>(ToastHostPartName);
        _contentPresenter = e.NameScope.Find<ContentPresenter>(ContentPresenterPartName);

        SynchronizeHeroHostProperties();
        SynchronizeHosts();
    }

    private void SynchronizeHeroHostProperties()
    {
        if (_templateHeroHost is null)
        {
            return;
        }

        if (IsSet(HeroDurationProperty))
        {
            ApplyHeroDuration();
        }

        if (IsSet(HeroFlightModeProperty))
        {
            ApplyHeroFlightMode();
        }

        if (IsSet(HeroShuttleModeProperty))
        {
            ApplyHeroShuttleMode();
        }

        if (IsSet(HeroEasingProperty))
        {
            ApplyHeroEasing();
        }
    }

    private void ApplyHeroDuration()
    {
        if (_templateHeroHost is not null)
        {
            _templateHeroHost.Duration = HeroDuration;
        }
    }

    private void ApplyHeroFlightMode()
    {
        if (_templateHeroHost is not null)
        {
            _templateHeroHost.FlightMode = HeroFlightMode;
        }
    }

    private void ApplyHeroShuttleMode()
    {
        if (_templateHeroHost is not null)
        {
            _templateHeroHost.ShuttleMode = HeroShuttleMode;
        }
    }

    private void ApplyHeroEasing()
    {
        if (_templateHeroHost is null)
        {
            return;
        }

        if (HeroEasing is { } easing)
        {
            _templateHeroHost.Easing = easing;
        }
        else
        {
            _templateHeroHost.ClearValue(HeroHost.EasingProperty);
        }
    }

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        SynchronizeHosts();
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        UnmountOverlayStack();
        DetachTemplateOverlayHosts();
        base.OnDetachedFromVisualTree(e);
    }

    private void SynchronizeHosts()
    {
        if (_templateHeroHost is not null)
        {
            _templateHeroHost.IsAnimationEnabled = IsHeroEnabled;
            if (!IsHeroEnabled)
            {
                _templateHeroHost.CancelAllFlights();
            }
        }

        if (VisualRoot is null)
        {
            UnmountOverlayStack();
            DetachTemplateOverlayHosts();
            return;
        }

        OverlayLayer? targetOverlayLayer = UseOverlayLayer ? OverlayLayer.GetOverlayLayer(this) : null;
        if (targetOverlayLayer is not null)
        {
            DetachTemplateOverlayHosts();
            EnsureOverlayStackMounted(targetOverlayLayer);
            ApplyOverlayHostConfiguration(_overlayDrawer, _overlayDialog, _overlayLoadingOverlay, _overlayToastHost);
        }
        else
        {
            UnmountOverlayStack();
            ApplyOverlayHostConfiguration(_templateDrawer, _templateDialog, _templateLoadingOverlay, _templateToastHost);
        }
    }

    private void ApplyOverlayHostConfiguration(
        Drawer? drawer,
        Dialog? dialog,
        LoadingOverlay? loadingOverlay,
        ToastHost? toastHost)
    {
        string hostId = HostId;

        if (drawer is not null)
        {
            drawer.HostId = hostId;
            drawer.Service = IsDrawerEnabled ? DrawerService : null;
            if (!IsDrawerEnabled && drawer.IsOpen)
            {
                drawer.TryClose();
            }
        }

        if (dialog is not null)
        {
            dialog.HostId = hostId;
            dialog.Service = IsDialogEnabled ? DialogService : null;
            if (!IsDialogEnabled && dialog.IsOpen)
            {
                dialog.TryClose();
            }
        }

        if (loadingOverlay is not null)
        {
            loadingOverlay.HostId = hostId;
            loadingOverlay.Service = IsLoadingEnabled ? LoadingService : null;
            if (!IsLoadingEnabled && loadingOverlay.IsOpen)
            {
                loadingOverlay.IsOpen = false;
            }
        }

        if (toastHost is not null)
        {
            toastHost.HostId = hostId;
            toastHost.Service = IsToastEnabled ? ToastService : null;
        }
    }

    private void DetachTemplateOverlayHosts()
    {
        if (_templateDrawer is not null)
        {
            _templateDrawer.Service = null;
        }

        if (_templateDialog is not null)
        {
            _templateDialog.Service = null;
        }

        if (_templateLoadingOverlay is not null)
        {
            _templateLoadingOverlay.Service = null;
        }

        if (_templateToastHost is not null)
        {
            _templateToastHost.Service = null;
        }
    }

    private void EnsureOverlayStackMounted(OverlayLayer overlayLayer)
    {
        if (ReferenceEquals(_mountedOverlayLayer, overlayLayer) && _overlayRoot is not null)
        {
            UpdateOverlayRootSize();
            return;
        }

        UnmountOverlayStack();

        var drawer = new Drawer
        {
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch,
        };
        var dialog = new Dialog
        {
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch,
            Content = drawer,
        };
        var loadingOverlay = new LoadingOverlay
        {
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch,
            Content = dialog,
        };
        var toastHost = new ToastHost
        {
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch,
            Content = loadingOverlay,
        };

        Canvas.SetLeft(toastHost, 0);
        Canvas.SetTop(toastHost, 0);

        _overlayDrawer = drawer;
        _overlayDialog = dialog;
        _overlayLoadingOverlay = loadingOverlay;
        _overlayToastHost = toastHost;
        _overlayRoot = toastHost;
        _mountedOverlayLayer = overlayLayer;

        overlayLayer.PropertyChanged += OnOverlayLayerPropertyChanged;
        overlayLayer.Children.Add(toastHost);
        UpdateOverlayRootSize();
    }

    private void UnmountOverlayStack()
    {
        if (_overlayDrawer is not null)
        {
            _overlayDrawer.Service = null;
        }

        if (_overlayDialog is not null)
        {
            _overlayDialog.Service = null;
        }

        if (_overlayLoadingOverlay is not null)
        {
            _overlayLoadingOverlay.Service = null;
        }

        if (_overlayToastHost is not null)
        {
            _overlayToastHost.Service = null;
        }

        if (_mountedOverlayLayer is not null)
        {
            _mountedOverlayLayer.PropertyChanged -= OnOverlayLayerPropertyChanged;
            if (_overlayRoot is not null)
            {
                _mountedOverlayLayer.Children.Remove(_overlayRoot);
            }
        }

        _mountedOverlayLayer = null;
        _overlayRoot = null;
        _overlayDrawer = null;
        _overlayDialog = null;
        _overlayLoadingOverlay = null;
        _overlayToastHost = null;
    }

    private void OnOverlayLayerPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == BoundsProperty)
        {
            UpdateOverlayRootSize();
        }
    }

    private void UpdateOverlayRootSize()
    {
        if (_mountedOverlayLayer is null || _overlayRoot is null)
        {
            return;
        }

        Rect bounds = _mountedOverlayLayer.Bounds;
        if (bounds.Width > 0 && bounds.Height > 0)
        {
            _overlayRoot.Width = bounds.Width;
            _overlayRoot.Height = bounds.Height;
        }
    }
}
