using Aviora.Presentation.Dialogs;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Aviora.Demo.ViewModels;

public partial class DialogPageViewModel(IDialogService dialogService) : DemoPageViewModel("对话框")
{
    [ObservableProperty]
    private string _dialogStatus = "暂无对话框返回结果";

    [ObservableProperty]
    private bool _isLightDismissEnabled;

    [ObservableProperty]
    private bool _isEscapeKeyEnabled = true;

    [ObservableProperty]
    private bool _isOverlayVisible = true;

    [ObservableProperty]
    private bool _isAnimationEnabled = true;

    [ObservableProperty]
    private double _dialogWidth = 440;

    [RelayCommand]
    private async Task OpenProfileDialogAsync()
    {
        DialogResult result = await dialogService.ShowAsync(new DialogRequest(null)
        {
            ContentFactory = session => new ProfileDialogViewModel(session, dialogService),
            Width = DialogWidth,
            IsLightDismissEnabled = IsLightDismissEnabled,
            IsEscapeKeyEnabled = IsEscapeKeyEnabled,
            IsOverlayVisible = IsOverlayVisible,
            IsAnimationEnabled = IsAnimationEnabled,
        });

        DialogStatus = result.Value is ProfileDialogResult profile
            ? $"已保存：{profile.DisplayName} ({profile.Email})"
            : $"个人资料对话框已关闭：{result.Reason}";
    }

    [RelayCommand]
    private async Task OpenConfirmationAsync()
    {
        DialogResult result = await dialogService.ShowAsync(
            session => new ConfirmationDialogViewModel(session));

        DialogStatus = result.GetValue<bool>()
            ? "操作已确认"
            : $"确认对话框已关闭：{result.Reason}";
    }
}
