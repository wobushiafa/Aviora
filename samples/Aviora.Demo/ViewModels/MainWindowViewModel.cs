using Avalonia;
using Avalonia.Styling;
using Aviora.Presentation.Dialogs;
using Aviora.Presentation.Drawers;
using Aviora.Presentation.Loadings;
using Aviora.Presentation.Toasts;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Aviora.Demo.ViewModels;

public partial class MainWindowViewModel : ViewModelBase
{
    [ObservableProperty]
    private DemoPageViewModel _selectedPage;

    [ObservableProperty]
    private bool _isDarkTheme;

    public MainWindowViewModel(
        IDrawerService drawerService,
        IDialogService dialogService,
        ILoadingService loadingService,
        IToastService toastService)
    {
        HeroPage = new HeroPageViewModel();
        ToastPage = new ToastPageViewModel(toastService);
        Pages =
        [
            new ChartsPageViewModel(),
            new DialGaugePageViewModel(),
            new ThermometerPageViewModel(),
            new BackdropBlurPageViewModel(),
            new SmoothScrollPageViewModel(),
            new TextInputPageViewModel(),
            new OtpInputPageViewModel(),
            new BadgePageViewModel(),
            new LoadingPageViewModel(loadingService),
            new ProgressPageViewModel(),
            HeroPage,
            new DrawerPageViewModel(drawerService),
            new DialogPageViewModel(dialogService),
            ToastPage,
        ];
        _selectedPage = Pages[0];
        _isDarkTheme = Application.Current?.ActualThemeVariant == ThemeVariant.Dark;
    }

    public HeroPageViewModel HeroPage { get; }

    public ToastPageViewModel ToastPage { get; }

    public IReadOnlyList<DemoPageViewModel> Pages { get; }

    public string ThemeToggleLabel => IsDarkTheme ? "切换浅色主题" : "切换深色主题";

    partial void OnIsDarkThemeChanged(bool value)
    {
        if (Application.Current is not null)
        {
            Application.Current.RequestedThemeVariant = value ? ThemeVariant.Dark : ThemeVariant.Light;
        }

        OnPropertyChanged(nameof(ThemeToggleLabel));
    }

    [RelayCommand]
    private void ToggleTheme() => IsDarkTheme = !IsDarkTheme;
}
