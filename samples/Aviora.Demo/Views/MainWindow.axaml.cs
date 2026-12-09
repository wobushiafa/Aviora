using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Media;
using Aviora.Controls;
using Aviora.Demo.ViewModels;

namespace Aviora.Demo.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        AppHost.TemplateApplied += OnAppHostTemplateApplied;
    }

    public MainWindow(
        IDrawerHostService drawerService,
        IDialogHostService dialogService,
        ILoadingHostService loadingService,
        IToastHostService toastService)
        : this()
    {
        AppHost.DrawerService = drawerService;
        AppHost.DialogService = dialogService;
        AppHost.LoadingService = loadingService;
        AppHost.ToastService = toastService;
    }

    private void OnAppHostTemplateApplied(object? sender, TemplateAppliedEventArgs e)
    {
        if (AppHost.LoadingOverlay is { } loadingOverlay)
        {
            loadingOverlay.ShowDelay = TimeSpan.FromMilliseconds(100);
            loadingOverlay.CloseDelay = TimeSpan.FromMilliseconds(200);
            loadingOverlay.MinimumShowDuration = TimeSpan.FromMilliseconds(350);
            loadingOverlay.LoadingContentTemplate = new FuncDataTemplate<string>(
                (text, _) => new TextBlock
                {
                    Text = text,
                    Foreground = Brushes.White,
                    FontWeight = FontWeight.Medium,
                });
        }

        if (AppHost.Drawer is { } drawer)
        {
            drawer.SurfaceBorderThickness = new Thickness(1);
            drawer.SurfacePadding = new Thickness(24);
        }

        if (AppHost.HeroHost is { } heroHost && DataContext is MainWindowViewModel vm)
        {
            heroHost.Duration = vm.HeroPage.FlightDuration;
            heroHost.FlightMode = vm.HeroPage.SelectedFlightMode;
            heroHost.IsAnimationEnabled = vm.HeroPage.IsAnimationEnabled;
            vm.HeroPage.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(HeroPageViewModel.FlightDuration))
                {
                    heroHost.Duration = vm.HeroPage.FlightDuration;
                }
                else if (args.PropertyName == nameof(HeroPageViewModel.SelectedFlightMode))
                {
                    heroHost.FlightMode = vm.HeroPage.SelectedFlightMode;
                }
                else if (args.PropertyName == nameof(HeroPageViewModel.IsAnimationEnabled))
                {
                    heroHost.IsAnimationEnabled = vm.HeroPage.IsAnimationEnabled;
                }
            };
        }
    }
}
