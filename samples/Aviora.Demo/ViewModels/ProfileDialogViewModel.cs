using Aviora.Presentation.Dialogs;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Aviora.Demo.ViewModels;

public sealed record ProfileDialogResult(string DisplayName, string Email);

public partial class ProfileDialogViewModel(
    IDialogSession session,
    IDialogService dialogService) : ViewModelBase
{
    [ObservableProperty]
    private string _displayName = "Aviora 用户";

    [ObservableProperty]
    private string _email = "user@example.com";

    [ObservableProperty]
    private string _nestedDialogStatus = "暂无子对话框返回结果";

    [RelayCommand]
    private Task OpenNavigatedChildDialogAsync() =>
        OpenChildDialogAsync(DialogPresentationMode.Navigate);

    [RelayCommand]
    private Task OpenStackedChildDialogAsync() =>
        OpenChildDialogAsync(DialogPresentationMode.Stack);

    private async Task OpenChildDialogAsync(DialogPresentationMode presentationMode)
    {
        DialogResult result = await dialogService.ShowAsync(new DialogRequest(null)
        {
            ContentFactory = childSession => new ConfirmationDialogViewModel(childSession),
            PresentationMode = presentationMode,
            Width = 408,
        });

        NestedDialogStatus = result.GetValue<bool>()
            ? $"{presentationMode} 模式子对话框已确认，父对话框已恢复"
            : $"子对话框已关闭：{result.Reason}";
    }

    [RelayCommand]
    private void Save() => session.Close(new ProfileDialogResult(DisplayName, Email));

    [RelayCommand]
    private void Cancel() => session.Cancel();
}
