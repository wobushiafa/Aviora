using Aviora.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Aviora.Demo.ViewModels;

public sealed partial class HeroPageViewModel : DemoPageViewModel
{
    [ObservableProperty]
    private HeroGalleryItem? _selectedItem;

    [ObservableProperty]
    private HeroGalleryItem? _fullscreenItem;

    [ObservableProperty]
    private bool _isFullscreenOpen;

    [ObservableProperty]
    private bool _isProfileExpanded;

    [ObservableProperty]
    private HeroFlightMode _selectedFlightMode = HeroFlightMode.Arc;

    [ObservableProperty]
    private double _durationMs = 380;

    [ObservableProperty]
    private bool _isAnimationEnabled = true;

    public HeroPageViewModel()
        : base("共享元素")
    {
        Items =
        [
            new HeroGalleryItem(
                "aurora-ui",
                "极光毛玻璃",
                "设计系统",
                "层次通透与景深质感",
                "演示共享元素从紧凑画廊卡片平滑飞跃至全宽详情横幅，并同步插值尺寸与圆角。",
                "#0F766E",
                "#14B8A6",
                "AG",
                "组件数",
                "42"),
            new HeroGalleryItem(
                "telemetry-core",
                "遥测脉冲",
                "可观测性",
                "实时流式指标监控",
                "观察卡片徽标与渐变表面在打开或关闭详情视图时沿 Material 风格弧线平滑飞跃。",
                "#1D4ED8",
                "#60A5FA",
                "TP",
                "吞吐量",
                "12.4k/s"),
            new HeroGalleryItem(
                "amber-engine",
                "琥珀渲染",
                "图形管线",
                "硬件加速渲染引擎",
                "在飞行过程中自动捕获源与目标视觉快照并无缝交叉淡变，避免文字与布局跳变。",
                "#B45309",
                "#F59E0B",
                "AR",
                "帧耗时",
                "4.2 ms"),
            new HeroGalleryItem(
                "crimson-guard",
                "绯红护盾",
                "安全策略",
                "零信任策略引擎",
                "若在飞行途中触发打断，穿梭层会从当前插值位置平滑转向并飞回目标区域。",
                "#BE123C",
                "#FB7185",
                "CS",
                "策略数",
                "128"),
            new HeroGalleryItem(
                "violet-synth",
                "紫罗兰合成器",
                "音频处理",
                "空间 DSP 音频工作站",
                "支持在 <aviora:Hero> 内包裹任意 Avalonia 控件，包括图片、卡片、徽标与自定义模板。",
                "#6D28D9",
                "#A78BFA",
                "VS",
                "声道数",
                "64"),
            new HeroGalleryItem(
                "slate-atlas",
                "岩灰图谱",
                "路由导航",
                "跨视图路由过渡",
                "将页面、TabControl 或 Window 根容器包裹在 <aviora:HeroHost> 中，通过相同 Tag 配对共享元素。",
                "#334155",
                "#64748B",
                "SA",
                "路由数",
                "19"),
        ];

        FullscreenItems =
        [
            new HeroGalleryItem(
                "fs-nebula",
                "星云视界",
                "全屏演示",
                "全窗口 HeroOverlay 过渡",
                "在渐显背板之上平滑展开至整个应用窗口；按 Esc、点击空白区域或点击关闭即可飞回卡片。",
                "#0F766E",
                "#2DD4BF",
                "NH",
                "分辨率",
                "4K"),
            new HeroGalleryItem(
                "fs-solaris",
                "曦光之巅",
                "全屏演示",
                "平滑背板与穿梭退场",
                "关闭全屏时，源 Hero 立即开始缩小飞回，同时背板与辅助文案在下方平滑淡出。",
                "#9A3412",
                "#FB923C",
                "SP",
                "峰值亮度",
                "980 nit"),
            new HeroGalleryItem(
                "fs-cobalt",
                "钴蓝波纹",
                "全屏演示",
                "圆角与缩放同步变形",
                "结合 HeroHost 飞行与 HeroOverlay 进出场过渡，让展开与收起都连贯自然。",
                "#1E3A8A",
                "#60A5FA",
                "CW",
                "刷新率",
                "120 Hz"),
        ];

        _activeGalleryView = new HeroGalleryStateViewModel(this);
        _activeProfileView = new HeroCompactProfileStateViewModel(this);
    }

    public IReadOnlyList<HeroGalleryItem> Items { get; }

    public IReadOnlyList<HeroGalleryItem> FullscreenItems { get; }

    public IReadOnlyList<HeroFlightMode> FlightModes { get; } =
    [
        HeroFlightMode.Arc,
        HeroFlightMode.Linear,
    ];

    [ObservableProperty]
    private object _activeGalleryView;

    [ObservableProperty]
    private object _activeProfileView;

    public TimeSpan FlightDuration => TimeSpan.FromMilliseconds(DurationMs);

    public string DurationLabel => $"{DurationMs:0} ms";

    partial void OnDurationMsChanged(double value)
    {
        OnPropertyChanged(nameof(FlightDuration));
        OnPropertyChanged(nameof(DurationLabel));
    }

    partial void OnSelectedItemChanged(HeroGalleryItem? value)
    {
        ActiveGalleryView = value is null
            ? new HeroGalleryStateViewModel(this)
            : new HeroDetailStateViewModel(this, value);
    }

    partial void OnIsProfileExpandedChanged(bool value)
    {
        ActiveProfileView = value
            ? new HeroExpandedProfileStateViewModel(this)
            : new HeroCompactProfileStateViewModel(this);
    }

    [RelayCommand]
    private void SelectItem(HeroGalleryItem item)
    {
        SelectedItem = item;
    }

    [RelayCommand]
    private void ClearSelection()
    {
        SelectedItem = null;
    }

    [RelayCommand]
    private void OpenFullscreen(HeroGalleryItem item)
    {
        FullscreenItem = item;
        IsFullscreenOpen = true;
    }

    [RelayCommand]
    private void CloseFullscreen()
    {
        IsFullscreenOpen = false;
    }

    [RelayCommand]
    private void ToggleProfile()
    {
        IsProfileExpanded = !IsProfileExpanded;
    }
}

public sealed record HeroGalleryStateViewModel(HeroPageViewModel Owner);

public sealed record HeroDetailStateViewModel(HeroPageViewModel Owner, HeroGalleryItem Item);

public sealed record HeroCompactProfileStateViewModel(HeroPageViewModel Owner);

public sealed record HeroExpandedProfileStateViewModel(HeroPageViewModel Owner);

public sealed record HeroGalleryItem(
    string Id,
    string Title,
    string Category,
    string Subtitle,
    string Description,
    string AccentHex,
    string SecondaryHex,
    string BadgeText,
    string MetricLabel,
    string MetricValue);
