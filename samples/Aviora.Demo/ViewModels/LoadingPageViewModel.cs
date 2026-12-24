using Aviora.Presentation.Loadings;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Aviora.Demo.ViewModels;

public partial class LoadingPageViewModel : DemoPageViewModel
{
    private readonly ILoadingService _loadingService;

    [ObservableProperty]
    private string _operationStatus = "就绪";

    public LoadingPageViewModel(ILoadingService loadingService)
        : base("加载指示")
    {
        _loadingService = loadingService;
    }

    [RelayCommand]
    private async Task RunGlobalLoadingAsync()
    {
        OperationStatus = "正在刷新";
        await _loadingService.RunAsync(
            async cancellationToken => await Task.Delay(1600, cancellationToken),
            new LoadingRequest("正在刷新工作区"));
        OperationStatus = "已完成";
    }

    [RelayCommand]
    private async Task RunConcurrentLoadingAsync()
    {
        OperationStatus = "正在并发执行两个任务";
        using (ILoadingSession first = _loadingService.Show(new LoadingRequest("正在加载账户数据")))
        {
            Task firstOperation = Task.Delay(1800);
            await Task.Delay(300);
            using (ILoadingSession second = _loadingService.Show(new LoadingRequest("正在同步通知消息")))
            {
                await Task.Delay(800);
            }

            await firstOperation;
        }

        OperationStatus = "两个任务均已完成";
    }
}
