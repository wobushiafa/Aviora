using Aviora.Controls;
using Aviora.Presentation.Toasts;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Aviora.Demo.ViewModels;

public partial class ToastPageViewModel(IToastService toastService) : DemoPageViewModel("轻提示")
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
    private string _toastStatus = "就绪 —— 可点击“连续显示 4 条堆叠提示”，然后将鼠标悬停到堆叠卡片上体验自动展开";

    [RelayCommand]
    private void ShowInformation() => Show(
        "后台同步任务已启动。",
        "正在同步工作区",
        ToastSeverity.Information);

    [RelayCommand]
    private void ShowSuccess() => Show(
        "您的更改已同步至所有设备。",
        "设置已保存",
        ToastSeverity.Success);

    [RelayCommand]
    private void ShowWarning() => Show(
        "当前会话将在 5 分钟后过期。",
        "会话即将过期",
        ToastSeverity.Warning);

    [RelayCommand]
    private void ShowError() => Show(
        "请检查网络连接后重试。",
        "上传失败",
        ToastSeverity.Error);

    [RelayCommand]
    private void ShowStackedBurst()
    {
        Show("遥测数据管线已完成初始化。", "已连接", ToastSeverity.Information);
        Show("构建产物校验通过并已缓存。", "构建成功", ToastSeverity.Success);
        Show("内存占用已达到 84% 阈值。", "内存占用偏高", ToastSeverity.Warning);
        _lastSession = toastService.Show(new ToastRequest("Release v0.9.0 已准备就绪，可以发布。")
        {
            Title = "部署就绪",
            Severity = ToastSeverity.Success,
            Placement = SelectedPlacement,
            Duration = IsPersistent ? Timeout.InfiniteTimeSpan : null,
            ActionText = "立即部署",
            ActionCommand = UndoCommand,
        });
        ToastStatus = $"已在 {SelectedPlacement} 堆叠显示 4 条通知 —— 鼠标悬停可展开查看";
    }

    [RelayCommand]
    private void ShowAction()
    {
        _lastSession = toastService.Show(new ToastRequest("所选项目已移入归档。")
        {
            Title = "项目已归档",
            Severity = ToastSeverity.Information,
            Placement = SelectedPlacement,
            Duration = IsPersistent ? Timeout.InfiniteTimeSpan : null,
            ActionText = "撤销",
            ActionCommand = UndoCommand,
        });
        ToastStatus = $"已在 {SelectedPlacement} 显示带操作按钮的通知";
    }

    [RelayCommand]
    private void DismissLast()
    {
        ToastStatus = _lastSession?.Dismiss() == true
            ? "已关闭最新一条通知"
            : "当前没有可关闭的活动通知";
    }

    [RelayCommand]
    private void ClearAll()
    {
        int cleared = toastService.Clear();
        ToastStatus = cleared > 0 ? $"已清空 {cleared} 条通知" : "当前没有活动通知";
    }

    [RelayCommand]
    private void Undo() => ToastStatus = "已触发通知操作按钮";

    private void Show(object content, string title, ToastSeverity severity)
    {
        _lastSession = toastService.Show(new ToastRequest(content)
        {
            Title = title,
            Severity = severity,
            Placement = SelectedPlacement,
            Duration = IsPersistent ? Timeout.InfiniteTimeSpan : null,
        });
        ToastStatus = $"已在 {SelectedPlacement} 显示 {severity} 通知";
    }
}
