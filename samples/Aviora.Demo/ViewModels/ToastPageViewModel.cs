using Aviora.Controls;
using Aviora.Presentation.Toasts;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Aviora.Demo.ViewModels;

public partial class ToastPageViewModel(IToastService toastService) : DemoPageViewModel("Toast")
{
    private IToastSession? _lastSession;

    public IReadOnlyList<ToastPlacement> Placements { get; } = Enum.GetValues<ToastPlacement>();

    public IReadOnlyList<ToastStackLayoutMode> StackLayoutModes { get; } = Enum.GetValues<ToastStackLayoutMode>();

    [ObservableProperty]
    private ToastPlacement _selectedPlacement = ToastPlacement.BottomRight;

    [ObservableProperty]
    private ToastStackLayoutMode _selectedStackLayoutMode = ToastStackLayoutMode.Stacked;

    [ObservableProperty]
    private int _maxStackedVisible = 3;

    [ObservableProperty]
    private double _stackPeekOffset = 12;

    [ObservableProperty]
    private double _stackScaleStep = 0.05;

    [ObservableProperty]
    private double _stackTiltAngle = 4;

    [ObservableProperty]
    private bool _expandStackOnPointerOver = true;

    [ObservableProperty]
    private bool _isPersistent = true;

    [ObservableProperty]
    private string _toastStatus = "Ready — try 'Show 4 stacked toasts' and hover over the deck to expand";

    [RelayCommand]
    private void ShowInformation() => Show(
        "A background sync has started.",
        "Syncing workspace",
        ToastSeverity.Information);

    [RelayCommand]
    private void ShowSuccess() => Show(
        "Your changes are available across all devices.",
        "Settings saved",
        ToastSeverity.Success);

    [RelayCommand]
    private void ShowWarning() => Show(
        "The current session expires in five minutes.",
        "Session expiring",
        ToastSeverity.Warning);

    [RelayCommand]
    private void ShowError() => Show(
        "Check your connection and try again.",
        "Upload failed",
        ToastSeverity.Error);

    [RelayCommand]
    private void ShowStackedBurst()
    {
        Show("Telemetry pipeline initialized.", "Connected", ToastSeverity.Information);
        Show("Build artifacts verified and cached.", "Build succeeded", ToastSeverity.Success);
        Show("Memory pressure reached 84% threshold.", "High memory usage", ToastSeverity.Warning);
        _lastSession = toastService.Show(new ToastRequest("Release v0.8.0 is ready to deploy.")
        {
            Title = "Deployment ready",
            Severity = ToastSeverity.Success,
            Placement = SelectedPlacement,
            Duration = IsPersistent ? Timeout.InfiniteTimeSpan : null,
            ActionText = "Deploy",
            ActionCommand = UndoCommand,
        });
        ToastStatus = $"4 notifications stacked at {SelectedPlacement} — hover over the deck to expand";
    }

    [RelayCommand]
    private void ShowAction()
    {
        _lastSession = toastService.Show(new ToastRequest("The selected item was moved to the archive.")
        {
            Title = "Item archived",
            Severity = ToastSeverity.Information,
            Placement = SelectedPlacement,
            Duration = IsPersistent ? Timeout.InfiniteTimeSpan : null,
            ActionText = "Undo",
            ActionCommand = UndoCommand,
        });
        ToastStatus = $"Action toast shown at {SelectedPlacement}";
    }

    [RelayCommand]
    private void DismissLast()
    {
        ToastStatus = _lastSession?.Dismiss() == true
            ? "Last toast dismissed"
            : "No active toast to dismiss";
    }

    [RelayCommand]
    private void ClearAll()
    {
        int cleared = toastService.Clear();
        ToastStatus = cleared > 0 ? $"Cleared {cleared} notification(s)" : "No active notifications";
    }

    [RelayCommand]
    private void Undo() => ToastStatus = "Toast action invoked";

    private void Show(object content, string title, ToastSeverity severity)
    {
        _lastSession = toastService.Show(new ToastRequest(content)
        {
            Title = title,
            Severity = severity,
            Placement = SelectedPlacement,
            Duration = IsPersistent ? Timeout.InfiniteTimeSpan : null,
        });
        ToastStatus = $"{severity} toast shown at {SelectedPlacement}";
    }
}
