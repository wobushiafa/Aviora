using System.Collections.ObjectModel;
using Avalonia.Media;
using Aviora.Controls;
using Aviora.Core.Charts;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Aviora.Demo.ViewModels;

public partial class ChartsPageViewModel : DemoPageViewModel
{
    private int _updateVersion;

    [ObservableProperty]
    private ObservableCollection<IChartDataPoint> _animatedTrend;

    [ObservableProperty]
    private bool _isAnimationEnabled = true;

    [ObservableProperty]
    private bool _isToolTipEnabled = true;

    [ObservableProperty]
    private bool _showGridLines = true;

    [ObservableProperty]
    private bool _showThresholdLabels = true;

    [ObservableProperty]
    private int _selectedColumnIndex = -1;

    [ObservableProperty]
    private IChartDataPoint? _selectedColumnItem;

    [ObservableProperty]
    private int _selectedLineIndex = -1;

    [ObservableProperty]
    private string _interactionStatus = "点击柱体或数据点查看交互结果";

    [ObservableProperty]
    private ColumnSeriesLayoutMode _selectedColumnLayoutMode = ColumnSeriesLayoutMode.Grouped;

    [ObservableProperty]
    private LineInterpolationMode _selectedLineInterpolation = LineInterpolationMode.MonotoneSmooth;

    [ObservableProperty]
    private double _lineTension = 1.0;

    [ObservableProperty]
    private ChartDownsampleMode _selectedDownsampleMode = ChartDownsampleMode.Lttb;

    [ObservableProperty]
    private IReadOnlyList<double> _largeDataset;

    [ObservableProperty]
    private double _zoomStartRatio;

    [ObservableProperty]
    private double _zoomEndRatio = 1.0;

    public ChartsPageViewModel()
        : base("图表")
    {
        _animatedTrend = [];
        _largeDataset = GenerateLargeDataset(5000);
    }

    public ColumnSeriesLayoutMode[] ColumnLayoutModes { get; } = Enum.GetValues<ColumnSeriesLayoutMode>();

    public LineInterpolationMode[] InterpolationModes { get; } = Enum.GetValues<LineInterpolationMode>();

    public ChartDownsampleMode[] DownsampleModes { get; } = Enum.GetValues<ChartDownsampleMode>();

    public IReadOnlyList<IChartDataPoint> MonthlySales { get; } =
    [
        new ChartDataPoint { Key = "Jan", Label = "1月", Value = 42, ToolTip = "1月销售额：42" },
        new ChartDataPoint { Key = "Feb", Label = "2月", Value = 56, ToolTip = "2月销售额：56" },
        new ChartDataPoint
        {
            Key = "Mar",
            Label = "3月",
            Value = 49,
            Brush = Brushes.MediumPurple,
            ColumnBackgroundBrush = new SolidColorBrush(Color.Parse("#F3E8FF")),
            ToolTip = "3月使用了单项自定义画刷",
        },
        new ChartDataPoint { Key = "Apr", Label = "4月", Value = 71, ToolTip = "4月销售额：71" },
        new ChartDataPoint { Key = "May", Label = "5月", Value = 64, ToolTip = "5月销售额：64" },
        new ChartDataPoint { Key = "Jun", Label = "6月", Value = 83, ToolTip = "6月销售额：83" },
    ];

    public IReadOnlyList<ChartThreshold> MonthlySalesThresholds { get; } =
    [
        new ChartThreshold { Label = "基线", Value = 40, Brush = Brushes.SeaGreen },
        new ChartThreshold
        {
            Label = "目标",
            Value = 65,
            Brush = Brushes.DarkOrange,
            LabelBrush = Brushes.SaddleBrown,
        },
        new ChartThreshold { Label = "冲刺", Value = 80, Brush = Brushes.Crimson },
    ];

    public IReadOnlyList<double> WeeklyValues { get; } = [24, 38, 31, 46, 40, 54, 48];

    public IReadOnlyList<string> WeeklyLabels { get; } = ["周一", "周二", "周三", "周四", "周五", "周六", "周日"];

    public IReadOnlyList<string> ComparisonLabels { get; } = ["1月", "2月", "3月", "4月", "5月", "6月"];

    public IReadOnlyList<LineChartSeries> ComparisonSeries { get; } =
    [
        new LineChartSeries
        {
            Title = "营收",
            Values = [38, 46, 52, 61, 68, 78],
            LineBrush = new SolidColorBrush(Color.Parse("#2563EB")),
            AreaFillBrush = new SolidColorBrush(Color.Parse("#302563EB")),
            PointBrush = new SolidColorBrush(Color.Parse("#1D4ED8")),
            PointShape = ChartPointShape.Circle,
        },
        new LineChartSeries
        {
            Title = "订单",
            Values = [31, 39, 36, 51, 57, 66],
            LineBrush = new SolidColorBrush(Color.Parse("#0F766E")),
            AreaFillBrush = new SolidColorBrush(Color.Parse("#300F766E")),
            PointBrush = new SolidColorBrush(Color.Parse("#0D9488")),
            PointShape = ChartPointShape.Square,
        },
        new LineChartSeries
        {
            Title = "预测",
            Values = [42, 44, 49, 56, 64, 72],
            LineBrush = new SolidColorBrush(Color.Parse("#D97706")),
            AreaFillBrush = new SolidColorBrush(Color.Parse("#20D97706")),
            PointBrush = new SolidColorBrush(Color.Parse("#F59E0B")),
            PointShape = ChartPointShape.Diamond,
            StrokeDashArray = [5.0, 4.0],
        },
    ];

    public IReadOnlyList<string> QuarterLabels { get; } = ["Q1", "Q2", "Q3", "Q4", "Q5", "Q6"];

    public IReadOnlyList<double> ComboRevenueValues { get; } = [120_000, 165_000, 148_000, 210_000, 245_000, 290_000];

    public IReadOnlyList<double> ComboMarginValues { get; } = [22.5, 25.0, 23.8, 28.4, 31.2, 34.0];

    public Func<double, string> CurrencyAxisFormatter { get; } = value => $"¥{value:N0}";

    public Func<double, string> PercentAxisFormatter { get; } = value => $"{value:0.#}%";

    public IReadOnlyList<ColumnChartSeries> MultiColumnSeries { get; } =
    [
        new ColumnChartSeries
        {
            Title = "云服务",
            Values = [34, 48, 41, 59, 64, 72],
            Brush = new SolidColorBrush(Color.Parse("#0F766E")),
        },
        new ColumnChartSeries
        {
            Title = "桌面端",
            Values = [28, 32, 37, 42, 39, 45],
            Brush = new SolidColorBrush(Color.Parse("#2563EB")),
        },
        new ColumnChartSeries
        {
            Title = "增值服务",
            Values = [15, 19, 24, 22, 29, 34],
            Brush = new SolidColorBrush(Color.Parse("#D97706")),
        },
    ];

    public IReadOnlyList<double> StepAndOvershootValues { get; } = [0, 0, 100, 100, 35, 35, 90, 20];

    public IReadOnlyList<ChartThreshold> WeeklyScoreThresholds { get; } =
    [
        new ChartThreshold { Label = "严重", Value = 30, Brush = Brushes.Crimson },
        new ChartThreshold { Label = "关注", Value = 42, Brush = Brushes.DarkOrange },
        new ChartThreshold { Label = "健康", Value = 50, Brush = Brushes.SeaGreen },
    ];

    public IReadOnlyList<double> VarianceValues { get; } = [-24, 12, -8, 31, 18, -15, 27, 36, -5, 22];

    public IReadOnlyList<string> VarianceLabels { get; } =
        ["1月", "2月", "3月", "4月", "5月", "6月", "7月", "8月", "9月", "10月"];

    public IReadOnlyList<double> EmptyValues { get; } = [];

    public IReadOnlyList<string> PerformanceAxisLabels { get; } =
        ["0", "待改进", "达标", "优秀", "100"];

    public Func<double, string> VarianceAxisFormatter { get; } =
        value => value == 0 ? "0" : $"{value:+0;-0}k";

    public Func<IChartDataPoint, string> TrendToolTipFormatter { get; } =
        item => $"{item.Label} 表现：{item.Value:0.0}";

    [RelayCommand]
    private void UpdateTrend()
    {
        _updateVersion++;
        AnimatedTrend = new ObservableCollection<IChartDataPoint>(CreateTrend(_updateVersion));
    }

    [RelayCommand]
    private void AddRandomTrendPoint()
    {
        int pointNumber = AnimatedTrend.Count + 1;
        double value = Random.Shared.Next(25, 91) + Random.Shared.NextDouble();
        AnimatedTrend.Add(new ChartDataPoint
        {
            Key = $"Q{pointNumber}",
            Label = $"Q{pointNumber}",
            Value = value,
            ToolTip = $"随机追加节点：{value:0.0}",
        });
    }

    [RelayCommand]
    private void RegenerateLargeDataset()
    {
        LargeDataset = GenerateLargeDataset(5000);
        ResetLargeChartZoom();
    }

    [RelayCommand]
    private void ResetLargeChartZoom()
    {
        ZoomStartRatio = 0.0;
        ZoomEndRatio = 1.0;
    }

    [RelayCommand]
    private void ChartItemClicked(IChartDataPoint? item)
    {
        if (item != null)
        {
            InteractionStatus = $"点击命令：{item.Label} = {item.Value:0.##}";
        }
    }

    partial void OnSelectedColumnItemChanged(IChartDataPoint? value)
    {
        if (value != null)
        {
            InteractionStatus = $"当前选中：{value.Label} = {value.Value:0.##}";
        }
    }

    private static IReadOnlyList<IChartDataPoint> CreateTrend(int version)
    {
        double offset = version % 2 == 0 ? 0 : 9;
        return
        [
            new ChartDataPoint { Key = "Q1", Label = "Q1", Value = 32 + offset },
            new ChartDataPoint { Key = "Q2", Label = "Q2", Value = 48 - (offset / 2) },
            new ChartDataPoint { Key = "Q3", Label = "Q3", Value = 41 + (offset / 3) },
            new ChartDataPoint { Key = "Q4", Label = "Q4", Value = 68 - offset },
            new ChartDataPoint { Key = "Q5", Label = "Q5", Value = 59 + offset },
            new ChartDataPoint { Key = "Q6", Label = "Q6", Value = 82 - (offset / 2) },
        ];
    }

    private static double[] GenerateLargeDataset(int count)
    {
        var values = new double[count];
        double level = 50.0;
        for (int index = 0; index < count; index++)
        {
            double wave = Math.Sin(index * 0.025) * 18.0 + Math.Cos(index * 0.11) * 7.5;
            double noise = (Random.Shared.NextDouble() - 0.5) * 6.0;
            double spike = index % 617 == 150 ? 28.0 : index % 733 == 400 ? -24.0 : 0.0;
            values[index] = Math.Round(level + wave + noise + spike, 2);
        }

        return values;
    }
}
