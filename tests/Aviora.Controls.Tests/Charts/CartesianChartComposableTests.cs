using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Aviora.Controls.Tests;

public class CartesianChartComposableTests
{
    [AvaloniaFact]
    public void Combo_CartesianChart_renders_and_hittests_columns_lines_and_custom_series()
    {
        var columns = new ColumnChartSeries
        {
            Title = "Volume",
            Values = [40, 70, 50],
            Brush = Brushes.Red,
            CornerRadius = new CornerRadius(4, 4, 0, 0),
        };
        var line = new LineChartSeries
        {
            Title = "Trend",
            Values = [30, 80, 60],
            LineBrush = Brushes.Blue,
            PointBrush = Brushes.Blue,
            PointRadius = 5,
        };
        var custom = new CustomMarkerSeries
        {
            Title = "Target",
            Values = [90, 20, 85],
            Brush = Brushes.Lime,
        };

        var chart = new CartesianChart
        {
            Width = 360,
            Height = 220,
            IsAnimationEnabled = false,
            UpdateThrottleInterval = TimeSpan.Zero,
            AutoRange = false,
            MinValue = 0,
            MaxValue = 100,
            ShowGridLines = false,
            ShowLegend = true,
            IsLegendInteractive = true,
            ToolTipMode = ChartToolTipMode.SharedCategory,
            XAxisLabelsSource = ["Jan", "Feb", "Mar"],
            Series = [columns, line, custom],
        };

        var window = new Window
        {
            Width = 360,
            Height = 220,
            Content = chart,
        };

        try
        {
            window.Show();
            byte[] pixels = RenderToBitmap(chart, 360, 220);

            Assert.True(CountColorPixels(pixels, Colors.Red) > 200, "Expected red column pixels.");
            Assert.True(CountColorPixels(pixels, Colors.Blue) > 50, "Expected blue line pixels.");
            Assert.True(CountColorPixels(pixels, Colors.Lime) > 50, "Expected green custom series pixels.");
            Assert.True(custom.RenderCallCount >= 1);

            // Unified legend includes all 3 series, and clicking custom series toggles its visibility.
            IReadOnlyList<Rect> legendBounds = chart.GetLegendItemBounds();
            Assert.Equal(3, legendBounds.Count);
            Assert.Same(Brushes.Blue, line.LegendBrush);
            Assert.Same(Brushes.Lime, custom.LegendBrush);

            // Hit-testing custom series point 0 directly via HitTestSeries.
            ChartPlotContext ctx = chart.GetPlotContext();
            var customPt0 = new Point(ctx.MapCategoryCenterX(0), ctx.MapY(90));
            window.MouseMove(customPt0, RawInputModifiers.None);
            Assert.True(custom.HitTestCallCount >= 1);
            Assert.True(chart.ToolTipPresenter.IsVisible);
            var tipContent = Assert.IsType<ContentControl>(chart.ToolTipPresenter.Child);
            string? tipText = tipContent.Content as string;
            Assert.NotNull(tipText);
            Assert.Contains("Volume:", tipText);
            Assert.Contains("Trend:", tipText);
            Assert.Contains("Target:", tipText);

            // Toggle custom series visibility via legend click.
            Point customLegendCenter = legendBounds[2].Center;
            window.MouseDown(customLegendCenter, MouseButton.Left, RawInputModifiers.None);
            window.MouseUp(customLegendCenter, MouseButton.Left, RawInputModifiers.None);
            Assert.False(custom.IsVisible);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Series_supports_IChartDataSource_and_POCO_ItemsSource_with_ValueSelector()
    {
        var streamingSource = new StreamingTestDataSource([10, 40, 80]);
        var pocoItems = new ObservableCollection<MetricRecord>
        {
            new("P1", 25),
            new("P2", 55),
            new("P3", 75),
        };

        var streamSeries = new LineChartSeries
        {
            Title = "Stream",
            DataSource = streamingSource,
            LineBrush = Brushes.DodgerBlue,
        };
        var pocoSeries = new ColumnChartSeries
        {
            Title = "Metrics",
            ItemsSource = pocoItems,
            ValueSelector = o => ((MetricRecord)o).Amount,
            LabelSelector = o => ((MetricRecord)o).Name,
            Brush = Brushes.Orange,
        };

        var chart = new CartesianChart
        {
            Width = 320,
            Height = 200,
            IsAnimationEnabled = false,
            UpdateThrottleInterval = TimeSpan.Zero,
            Series = [pocoSeries, streamSeries],
        };

        var window = new Window { Width = 320, Height = 200, Content = chart };
        try
        {
            window.Show();
            Assert.Equal(6, chart.CurrentChartItems.Count);
            Assert.True(streamingSource.HasSubscribers);

            streamingSource.Push([20, 60, 95, 50]);
            Assert.Equal(7, chart.CurrentChartItems.Count);

            pocoItems.Add(new MetricRecord("P4", 85));
            Assert.Equal(8, chart.CurrentChartItems.Count);
        }
        finally
        {
            window.Close();
        }

        Assert.False(streamingSource.HasSubscribers);
    }

    [AvaloniaFact]
    public void ChartSeries_ChartAxis_and_ChartThreshold_resolve_DataContext_Bindings_and_DynamicResources()
    {
        var vm = new BindingViewModel
        {
            SeriesTitle = "Bound Revenue",
            AxisTitle = "USD ($)",
            ThresholdValue = 65.0,
        };

        var series = new LineChartSeries { Values = [10, 50, 90] };
        series.Bind(ChartSeries.TitleProperty, new Binding(nameof(BindingViewModel.SeriesTitle)));
        series.Bind(LineChartSeries.LineBrushProperty, CreateDynamicResourceBinding("SeriesAccent"));

        var yAxis = new ChartAxis { Position = ChartAxisPosition.Left };
        yAxis.Bind(ChartAxis.TitleProperty, new Binding(nameof(BindingViewModel.AxisTitle)));
        yAxis.Bind(ChartAxis.LabelBrushProperty, CreateDynamicResourceBinding("AxisAccent"));

        var xAxis = new ChartAxis { Position = ChartAxisPosition.Bottom };
        xAxis.Bind(ChartAxis.AxisLineBrushProperty, CreateDynamicResourceBinding("AxisAccent"));

        var threshold = new ChartThreshold { Label = "Goal" };
        threshold.Bind(ChartThreshold.ValueProperty, new Binding(nameof(BindingViewModel.ThresholdValue)));
        threshold.Bind(ChartThreshold.BrushProperty, CreateDynamicResourceBinding("ThresholdAccent"));

        var chart = new CartesianChart
        {
            Width = 320,
            Height = 200,
            IsAnimationEnabled = false,
            UpdateThrottleInterval = TimeSpan.Zero,
            ShowThresholds = true,
            XAxis = xAxis,
            YAxes = [yAxis],
            Thresholds = [threshold],
            Series = [series],
        };

        Assert.Same(chart, series.Parent);
        Assert.Same(chart, yAxis.Parent);
        Assert.Same(chart, xAxis.Parent);
        Assert.Same(chart, threshold.Parent);

        var window = new Window
        {
            Width = 320,
            Height = 200,
            DataContext = vm,
            Content = chart,
        };
        window.Resources["SeriesAccent"] = Brushes.DeepPink;
        window.Resources["AxisAccent"] = Brushes.DarkCyan;
        window.Resources["ThresholdAccent"] = Brushes.OrangeRed;

        try
        {
            window.Show();

            Assert.Equal("Bound Revenue", series.Title);
            Assert.Same(Brushes.DeepPink, series.LineBrush);
            Assert.Equal("USD ($)", yAxis.Title);
            Assert.Same(Brushes.DarkCyan, yAxis.LabelBrush);
            Assert.Same(Brushes.DarkCyan, xAxis.AxisLineBrush);
            Assert.Equal(65.0, threshold.Value);
            Assert.Same(Brushes.OrangeRed, threshold.Brush);

            // Dynamic updates propagate live.
            vm.SeriesTitle = "Updated Revenue";
            vm.ThresholdValue = 80.0;
            window.Resources["SeriesAccent"] = Brushes.MediumVioletRed;

            Assert.Equal("Updated Revenue", series.Title);
            Assert.Equal(80.0, threshold.Value);
            Assert.Same(Brushes.MediumVioletRed, series.LineBrush);

            // Detaching elements clears logical Parent cleanly.
            chart.Series.Remove(series);
            chart.YAxes.Remove(yAxis);
            chart.XAxis = null;
            chart.Thresholds = null;
            Assert.Null(series.Parent);
            Assert.Null(yAxis.Parent);
            Assert.Null(xAxis.Parent);
            Assert.Null(threshold.Parent);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Shared_thresholds_across_two_charts_do_not_throw_logical_parent_errors()
    {
        ChartThreshold[] sharedThresholds =
        [
            new ChartThreshold { Label = "Target", Value = 50, Brush = Brushes.Orange },
        ];

        var first = new ColumnChart { Values = [20, 60], Thresholds = sharedThresholds, ShowThresholds = true };
        var second = new LineChart { Values = [30, 80], Thresholds = sharedThresholds, ShowThresholds = true };

        Assert.Same(first, sharedThresholds[0].Parent);
        Assert.NotNull(second.Thresholds);
        RenderToBitmap(first, 240, 160);
        RenderToBitmap(second, 240, 160);
    }

    [AvaloniaFact]
    public void Multi_YAxis_Logarithmic_Inverted_DateTime_Rotation_and_Titles_scale_and_render_correctly()
    {
        var leftAxis = new ChartAxis
        {
            Key = "Revenue",
            Title = "Revenue",
            Position = ChartAxisPosition.Left,
            AutoRange = false,
            Minimum = 0,
            Maximum = 1000,
            ShowMinorGridLines = true,
            LabelBrush = Brushes.Navy,
        };
        var rightAxis = new ChartAxis
        {
            Key = "Rate",
            Title = "Rate %",
            Position = ChartAxisPosition.Right,
            AutoRange = false,
            Minimum = 0,
            Maximum = 100,
            LabelFormatter = v => $"{v:0}%",
            LabelBrush = Brushes.Crimson,
            AxisLineBrush = Brushes.Crimson,
        };

        DateTime baseDate = new(2026, 1, 1);
        var xAxis = new ChartAxis
        {
            Title = "Date",
            Position = ChartAxisPosition.Bottom,
            ScaleMode = ChartAxisScaleMode.DateTime,
            DateTimeFormat = "MM-dd",
            LabelRotation = -35,
            ShowTicks = true,
        };

        IChartDataPoint[] revPoints =
        [
            new ChartDataPoint { Key = baseDate, Value = 500 },
            new ChartDataPoint { Key = baseDate.AddDays(1), Value = 750 },
            new ChartDataPoint { Key = baseDate.AddDays(2), Value = 250 },
        ];

        var chart = new CartesianChart
        {
            Width = 420,
            Height = 260,
            IsAnimationEnabled = false,
            UpdateThrottleInterval = TimeSpan.Zero,
            XAxis = xAxis,
            YAxes = [leftAxis, rightAxis],
            Series =
            [
                new ColumnChartSeries { Title = "Revenue", ItemsSource = revPoints, YAxisKey = "Revenue", Brush = Brushes.SteelBlue },
                new LineChartSeries { Title = "Conversion", Values = [50, 75, 25], YAxisKey = "Rate", LineBrush = Brushes.Crimson },
            ],
        };

        byte[] pixels = RenderToBitmap(chart, 420, 260);
        ChartPlotContext ctx = chart.GetPlotContext();

        // Right axis reserves space on the right side and maps independently from the left axis.
        Assert.True(ctx.Plot.Right < 400, $"Expected right Y-axis to reserve space, got Plot.Right={ctx.Plot.Right}");
        Assert.Equal(ctx.MapY(500, "Revenue"), ctx.MapY(50, "Rate"), precision: 4);
        Assert.Equal(ctx.MapY(750, "Revenue"), ctx.MapY(75, "Rate"), precision: 4);
        Assert.True(CountColorPixels(pixels, Colors.Crimson) > 50);
        Assert.True(CountColorPixels(pixels, Colors.SteelBlue) > 200);

        // Logarithmic scale places 10 exactly halfway between 1 and 100, and guards <= 0 values.
        var logAxis = new ChartAxis
        {
            ScaleMode = ChartAxisScaleMode.Logarithmic,
            AutoRange = false,
            Minimum = 1,
            Maximum = 100,
            ShowMinorGridLines = true,
        };
        var logChart = new LineChart
        {
            Width = 320,
            Height = 200,
            IsAnimationEnabled = false,
            UpdateThrottleInterval = TimeSpan.Zero,
            YAxes = [logAxis],
            Values = [0, -5, 1, 10, 100],
        };
        RenderToBitmap(logChart, 320, 200);
        ChartPlotContext logCtx = logChart.GetPlotContext();
        Assert.Equal(logCtx.Plot.Center.Y, logCtx.MapY(10), precision: 4);
        Assert.Equal(logCtx.Plot.Bottom, logCtx.MapY(1), precision: 4);
        Assert.Equal(logCtx.Plot.Top, logCtx.MapY(100), precision: 4);
        Assert.Equal(logCtx.Plot.Bottom, logCtx.MapY(-10), precision: 4);
        Assert.Equal(10.0, logCtx.UnmapY(logCtx.MapY(10)), precision: 4);

        // Inverted Y & X axes flip mapping directions cleanly.
        logAxis.ScaleMode = ChartAxisScaleMode.Linear;
        logAxis.Minimum = 0;
        logAxis.Maximum = 100;
        logAxis.IsInverted = true;
        logChart.XAxis = new ChartAxis { IsInverted = true };
        RenderToBitmap(logChart, 320, 200);
        ChartPlotContext invCtx = logChart.GetPlotContext();
        Assert.Equal(invCtx.Plot.Top, invCtx.MapY(0), precision: 4);
        Assert.Equal(invCtx.Plot.Bottom, invCtx.MapY(100), precision: 4);
        Assert.True(invCtx.MapCategoryCenterX(0) > invCtx.MapCategoryCenterX(4));
        Assert.Equal(0.0, invCtx.UnmapX(invCtx.MapCategoryCenterX(0)), precision: 6);
        Assert.Equal(4.0, invCtx.UnmapX(invCtx.MapCategoryCenterX(4)), precision: 6);
        Assert.Equal(37.5, invCtx.UnmapY(invCtx.MapY(37.5)), precision: 6);
    }

    [AvaloniaFact]
    public void Auto_measured_YAxis_width_expands_for_long_labels_without_overpadding_short_labels()
    {
        var shortChart = new LineChart
        {
            Width = 360,
            Height = 200,
            IsAnimationEnabled = false,
            UpdateThrottleInterval = TimeSpan.Zero,
            AutoRange = false,
            MinValue = 0,
            MaxValue = 100,
            Values = [10, 50, 90],
        };
        RenderToBitmap(shortChart, 360, 200);
        double shortLeft = shortChart.GetPlotContext().Plot.Left;
        Assert.Equal(44.0, shortLeft, precision: 2);

        var longChart = new LineChart
        {
            Width = 360,
            Height = 200,
            IsAnimationEnabled = false,
            UpdateThrottleInterval = TimeSpan.Zero,
            AutoRange = false,
            MinValue = 0,
            MaxValue = 1_000_000,
            YAxisLabelFormatter = v => $"${v:N2}",
            Values = [100_000, 500_000, 1_000_000],
        };
        RenderToBitmap(longChart, 360, 200);
        double longLeft = longChart.GetPlotContext().Plot.Left;
        Assert.True(longLeft > 65.0, $"Expected auto-measured left margin > 65px for '$1,000,000.00', got {longLeft}.");
    }

    [AvaloniaFact]
    public void ChartDataPoint_is_unsealed_and_live_mutations_refresh_rendered_chart()
    {
        var p0 = new CustomDataPoint { Label = "A", Value = 20, Brush = Brushes.Red, Tag = "initial" };
        var p1 = new ChartDataPoint { Label = "B", Value = 40, Brush = Brushes.Red };

        var notified = new List<string?>();
        p0.PropertyChanged += (_, e) => notified.Add(e.PropertyName);

        var chart = new ColumnChart
        {
            Width = 320,
            Height = 200,
            IsAnimationEnabled = false,
            UpdateThrottleInterval = TimeSpan.Zero,
            ShowXAxis = false,
            ShowYAxis = false,
            ShowGridLines = false,
            AutoRange = false,
            MinValue = 0,
            MaxValue = 100,
            ItemsSource = [p0, p1],
        };

        var window = new Window { Width = 320, Height = 200, Content = chart };
        try
        {
            window.Show();
            byte[] before = RenderToBitmap(chart, 320, 200);
            Assert.True(CountColorPixels(before, Colors.Red) > 300);
            Assert.Equal(0, CountColorPixels(before, Colors.Blue));

            p0.Value = 90;
            p0.Brush = Brushes.Blue;
            p0.Label = "A+";
            p0.IsSelected = true;
            p0.Tag = "updated";
            Dispatcher.UIThread.RunJobs();

            Assert.Contains(nameof(ChartDataPoint.Value), notified);
            Assert.Contains(nameof(ChartDataPoint.Brush), notified);
            Assert.Contains(nameof(ChartDataPoint.Label), notified);
            Assert.Contains(nameof(ChartDataPoint.IsSelected), notified);
            Assert.Contains(nameof(ChartDataPoint.Tag), notified);

            Assert.Equal(90, chart.CurrentAnimatedValues[0]);
            byte[] after = RenderToBitmap(chart, 320, 200);
            Assert.True(CountColorPixels(after, Colors.Blue) > 500, "Expected mutated ChartDataPoint brush to render blue.");
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Templateable_chrome_supports_ControlTemplate_EmptyContentTemplate_LegendItemTemplate_SharedToolTipTemplate_and_PopupToolTip()
    {
        ChartSharedToolTipContext? receivedSharedContext = null;

        var emptyTemplate = new FuncDataTemplate<object?>((_, _) => new TextBlock { Name = "CustomEmptyText", Text = "No metrics yet" });
        var legendTemplate = new FuncDataTemplate<ChartLegendItem>((item, _) =>
            new TextBlock { Text = $"[{item?.Title}]" });
        var sharedTipTemplate = new FuncDataTemplate<ChartSharedToolTipContext>((ctx, _) =>
        {
            receivedSharedContext = ctx;
            return new TextBlock { Text = $"{ctx?.CategoryLabel}: {ctx?.Items.Count} series" };
        });

        var s1 = new ColumnChartSeries { Title = "Sales", Values = [40, 80], Brush = Brushes.SteelBlue };
        var s2 = new LineChartSeries { Title = "Margin", Values = [25, 65], LineBrush = Brushes.Crimson };

        var chart = new CartesianChart
        {
            Width = 360,
            Height = 220,
            IsAnimationEnabled = false,
            UpdateThrottleInterval = TimeSpan.Zero,
            Template = new FuncControlTemplate<CartesianChart>((_, scope) =>
            {
                var plotHost = new Panel { Name = CartesianChart.PartPlotHost };
                scope.Register(CartesianChart.PartPlotHost, plotHost);
                return new Border
                {
                    Background = Brushes.White,
                    BorderBrush = Brushes.LightGray,
                    BorderThickness = new Thickness(1),
                    Child = plotHost,
                };
            }),
            EmptyContentTemplate = emptyTemplate,
            LegendItemTemplate = legendTemplate,
            SharedToolTipTemplate = sharedTipTemplate,
            ShowLegend = true,
            IsLegendInteractive = true,
            ToolTipMode = ChartToolTipMode.SharedCategory,
            XAxisLabelsSource = ["Q1", "Q2"],
        };

        var window = new Window
        {
            Width = 360,
            Height = 220,
            Content = new VisualLayerManager { Child = chart },
        };
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            // Empty state uses EmptyContentTemplate and sets :empty pseudo-class.
            Assert.True(chart.EmptyHost.IsVisible);
            Assert.Contains(":empty", chart.Classes);
            TextBlock emptyText = Assert.Single(chart.EmptyHost.GetVisualDescendants().OfType<TextBlock>());
            Assert.Equal("No metrics yet", emptyText.Text);

            // Populate series -> EmptyContentTemplate hides, templated legend shows, template chrome doesn't cover chart!
            chart.Series.Add(s1);
            chart.Series.Add(s2);
            Dispatcher.UIThread.RunJobs();
            window.CaptureRenderedFrame();

            Assert.False(chart.EmptyHost.IsVisible);
            Assert.DoesNotContain(":empty", chart.Classes);
            Assert.True(chart.LegendHost.IsVisible);
            Assert.Equal(2, chart.LegendHost.Children.Count);
            byte[] pixels = RenderToBitmap(chart, 360, 220);
            Assert.True(CountColorPixels(pixels, Colors.SteelBlue) > 100);
            Assert.True(CountColorPixels(pixels, Colors.Crimson) > 30);

            // Hover -> SharedToolTipTemplate receives ChartSharedToolTipContext.
            ChartPlotContext ctx = chart.GetPlotContext();
            window.MouseMove(new Point(ctx.MapCategoryCenterX(0), ctx.MapY(40)), RawInputModifiers.None);
            Assert.NotNull(receivedSharedContext);
            Assert.Equal(0, receivedSharedContext!.CategoryIndex);
            Assert.Equal("Q1", receivedSharedContext.CategoryLabel);
            Assert.Equal(2, receivedSharedContext.Items.Count);
            Assert.Equal("Sales", receivedSharedContext.Items[0].SeriesTitle);
            Assert.Equal("Margin", receivedSharedContext.Items[1].SeriesTitle);

            // Enable UsePopupToolTip -> tooltip hosts inside Popup anchored to chart.
            chart.UsePopupToolTip = true;
            window.MouseMove(new Point(ctx.MapCategoryCenterX(1), ctx.MapY(80)), RawInputModifiers.None);
            Assert.NotNull(chart.ToolTipPopup);
            Assert.Same(chart, chart.ToolTipPopup!.PlacementTarget);
            Assert.Same(chart.ToolTipPresenter, chart.ToolTipPopup.Child);
            Assert.True(chart.ToolTipPopup.IsOpen);

            // Click templated legend item -> toggles visibility.
            IReadOnlyList<Rect> legendBounds = chart.GetLegendItemBounds();
            Assert.Equal(2, legendBounds.Count);
            Point legendClick = legendBounds[0].Center;
            window.MouseDown(legendClick, MouseButton.Left, RawInputModifiers.None);
            window.MouseUp(legendClick, MouseButton.Left, RawInputModifiers.None);
            Assert.False(s1.IsVisible);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void PlotContext_Unmap_AtomicSetZoomRange_and_BoxZoom_work_accurately()
    {
        var values = Enumerable.Range(0, 20).Select(i => (double)(i * 5)).ToArray();
        var chart = new LineChart
        {
            Width = 400,
            Height = 200,
            IsAnimationEnabled = false,
            UpdateThrottleInterval = TimeSpan.Zero,
            ShowXAxis = false,
            ShowYAxis = false,
            ShowGridLines = false,
            AutoRange = false,
            MinValue = 0,
            MaxValue = 100,
            IsZoomEnabled = true,
            IsPanEnabled = true,
            IsBoxZoomEnabled = true,
            MinVisiblePoints = 3,
            Values = values,
        };

        var window = new Window { Width = 400, Height = 200, Content = chart };
        try
        {
            window.Show();
            RenderToBitmap(chart, 400, 200);
            int buildsBeforeZoom = chart.RenderStateBuildCount;

            // Round-trip Map / Unmap accuracy.
            ChartPlotContext ctx = chart.GetPlotContext();
            for (int i = 0; i < 20; i += 4)
            {
                Assert.Equal(i, ctx.UnmapX(ctx.MapCategoryCenterX(i)), precision: 6);
            }

            Assert.Equal(42.5, ctx.UnmapY(ctx.MapY(42.5)), precision: 6);
            Assert.Equal(0, ctx.SeriesCount);

            // Atomic SetZoomRange triggers at most ONE state rebuild on next render and clamps/swaps cleanly.
            chart.SetZoomRange(0.75, 0.25);
            Assert.Equal(0.25, chart.ZoomStartRatio, precision: 6);
            Assert.Equal(0.75, chart.ZoomEndRatio, precision: 6);
            Assert.Contains(":zoomed", chart.Classes);
            RenderToBitmap(chart, 400, 200);
            Assert.Equal(buildsBeforeZoom + 1, chart.RenderStateBuildCount);

            // ResetZoom restores full [0, 1].
            chart.ResetZoom();
            Assert.Equal(0.0, chart.ZoomStartRatio, precision: 6);
            Assert.Equal(1.0, chart.ZoomEndRatio, precision: 6);
            Assert.DoesNotContain(":zoomed", chart.Classes);

            // Box zoom drag selects [25%..75%] of plot width and zooms on release.
            Rect plot = chart.GetPlotContext().Plot;
            Point dragStart = new(plot.Left + (plot.Width * 0.25), plot.Center.Y);
            Point dragEnd = new(plot.Left + (plot.Width * 0.75), plot.Center.Y);

            window.MouseDown(dragStart, MouseButton.Left, RawInputModifiers.None);
            window.MouseMove(dragEnd, RawInputModifiers.LeftMouseButton);
            Assert.NotNull(chart.BoxZoomSelectionRect);
            Assert.True(chart.BoxZoomSelectionRect!.Value.Width > 100);
            Assert.Contains(":box-zooming", chart.Classes);

            window.MouseUp(dragEnd, MouseButton.Left, RawInputModifiers.None);
            Assert.Null(chart.BoxZoomSelectionRect);
            Assert.DoesNotContain(":box-zooming", chart.Classes);
            Assert.Equal(0.25, chart.ZoomStartRatio, precision: 2);
            Assert.Equal(0.75, chart.ZoomEndRatio, precision: 2);

            // Shift+drag performs nested box zoom even while zoomed in with IsPanEnabled=true.
            Point nestedStart = new(plot.Left + (plot.Width * 0.2), plot.Center.Y);
            Point nestedEnd = new(plot.Left + (plot.Width * 0.8), plot.Center.Y);
            window.MouseDown(nestedStart, MouseButton.Left, RawInputModifiers.Shift);
            window.MouseMove(nestedEnd, RawInputModifiers.LeftMouseButton | RawInputModifiers.Shift);
            Assert.NotNull(chart.BoxZoomSelectionRect);
            window.MouseUp(nestedEnd, MouseButton.Left, RawInputModifiers.Shift);
            Assert.True(chart.ZoomStartRatio > 0.30);
            Assert.True(chart.ZoomEndRatio < 0.70);
        }
        finally
        {
            window.Close();
        }
    }

    private static BindingBase CreateDynamicResourceBinding(string key) =>
        Assert.IsAssignableFrom<BindingBase>(new DynamicResourceExtension(key).ProvideValue(new EmptyServiceProvider()));

    private sealed class EmptyServiceProvider : IServiceProvider
    {
        public object? GetService(Type serviceType) => null;
    }

    private sealed class CustomMarkerSeries : ChartSeries
    {
        public int RenderCallCount { get; private set; }
        public int HitTestCallCount { get; private set; }

        public override void RenderSeries(
            DrawingContext context,
            ChartPlotContext plotContext,
            IReadOnlyList<IChartDataPoint> points)
        {
            RenderCallCount++;
            IBrush brush = Brush ?? Brushes.Lime;
            for (int i = 0; i < points.Count; i++)
            {
                var center = new Point(plotContext.MapCategoryCenterX(i), plotContext.MapY(points[i].Value));
                context.DrawEllipse(brush, null, center, 8, 8);
            }
        }

        public override int HitTestSeries(
            Point point,
            ChartPlotContext plotContext,
            IReadOnlyList<IChartDataPoint> points)
        {
            HitTestCallCount++;
            for (int i = 0; i < points.Count; i++)
            {
                var center = new Point(plotContext.MapCategoryCenterX(i), plotContext.MapY(points[i].Value));
                double dx = point.X - center.X;
                double dy = point.Y - center.Y;
                if ((dx * dx) + (dy * dy) <= 100)
                {
                    return i;
                }
            }

            return -1;
        }
    }

    private sealed class StreamingTestDataSource : IChartDataSource
    {
        private List<IChartDataPoint> _points;

        public StreamingTestDataSource(double[] initial)
        {
            _points = initial.Select((v, i) => (IChartDataPoint)new ChartDataPoint { Key = i, Label = $"S{i}", Value = v }).ToList();
        }

        public event EventHandler? DataChanged;

        public bool HasSubscribers => DataChanged != null;

        public IEnumerable<IChartDataPoint> GetDataPoints() => _points;

        public void Push(double[] next)
        {
            _points = next.Select((v, i) => (IChartDataPoint)new ChartDataPoint { Key = i, Label = $"S{i}", Value = v }).ToList();
            DataChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private sealed record MetricRecord(string Name, double Amount);

    private sealed class CustomDataPoint : ChartDataPoint;

    private sealed class BindingViewModel : INotifyPropertyChanged
    {
        private string _seriesTitle = string.Empty;
        private string _axisTitle = string.Empty;
        private double _thresholdValue;

        public event PropertyChangedEventHandler? PropertyChanged;

        public string SeriesTitle
        {
            get => _seriesTitle;
            set
            {
                _seriesTitle = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SeriesTitle)));
            }
        }

        public string AxisTitle
        {
            get => _axisTitle;
            set
            {
                _axisTitle = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(AxisTitle)));
            }
        }

        public double ThresholdValue
        {
            get => _thresholdValue;
            set
            {
                _thresholdValue = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ThresholdValue)));
            }
        }
    }

    private static int CountColorPixels(byte[] pixels, Color target, int tolerance = 25)
    {
        int count = 0;
        for (int index = 0; index + 3 < pixels.Length; index += 4)
        {
            byte b = pixels[index];
            byte g = pixels[index + 1];
            byte r = pixels[index + 2];
            byte a = pixels[index + 3];
            if (a > 200 &&
                Math.Abs(r - target.R) <= tolerance &&
                Math.Abs(g - target.G) <= tolerance &&
                Math.Abs(b - target.B) <= tolerance)
            {
                count++;
            }
        }

        return count;
    }

    private static byte[] RenderToBitmap(Control control, int width, int height)
    {
        control.Measure(new Size(width, height));
        control.Arrange(new Rect(0, 0, width, height));

        using var target = new RenderTargetBitmap(new PixelSize(width, height));
        target.Render(control);
        using var pixels = new WriteableBitmap(
            new PixelSize(width, height),
            new Vector(96, 96),
            PixelFormat.Bgra8888,
            AlphaFormat.Unpremul);
        using ILockedFramebuffer framebuffer = pixels.Lock();
        target.CopyPixels(framebuffer);

        var result = new byte[framebuffer.RowBytes * framebuffer.Size.Height];
        Marshal.Copy(framebuffer.Address, result, 0, result.Length);
        return result;
    }
}
