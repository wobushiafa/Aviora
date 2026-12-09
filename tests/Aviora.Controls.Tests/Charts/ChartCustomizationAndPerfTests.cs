using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using Aviora.Core.Charts;

namespace Aviora.Controls.Tests;

public class ChartCustomizationAndPerfTests
{
    [AvaloniaFact]
    public void Selection_and_hover_do_not_rebuild_render_state()
    {
        var chart = new LineChart
        {
            Width = 320,
            Height = 200,
            IsAnimationEnabled = false,
            UpdateThrottleInterval = TimeSpan.Zero,
            CrosshairMode = ChartCrosshairMode.Both,
            HoverPointRadius = 6,
            HoverHaloBrush = Brushes.LightBlue,
            Values = [15, 45, 30, 80, 55],
        };

        var window = new Window
        {
            Width = 320,
            Height = 200,
            Content = chart,
        };

        try
        {
            window.Show();
            RenderToBitmap(chart, 320, 200);
            int baselineBuilds = chart.RenderStateBuildCount;
            Assert.True(baselineBuilds >= 1);

            chart.SelectedIndex = 2;
            RenderToBitmap(chart, 320, 200);
            Assert.Equal(baselineBuilds, chart.RenderStateBuildCount);

            window.MouseMove(new Point(140, 100), RawInputModifiers.None);
            window.MouseMove(new Point(220, 80), RawInputModifiers.None);
            RenderToBitmap(chart, 320, 200);
            Assert.Equal(baselineBuilds, chart.RenderStateBuildCount);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Poco_data_source_and_selectors_adapt_objects_and_observe_changes()
    {
        var items = new ObservableCollection<SampleMetric>
        {
            new("CPU", 32),
            new("Memory", 64),
        };

        var chart = new ColumnChart
        {
            Width = 320,
            Height = 200,
            IsAnimationEnabled = false,
            UpdateThrottleInterval = TimeSpan.Zero,
            DataSource = items,
            ValueSelector = obj => ((SampleMetric)obj).Reading,
            LabelSelector = obj => ((SampleMetric)obj).Name,
        };

        var window = new Window
        {
            Width = 320,
            Height = 200,
            Content = chart,
        };

        try
        {
            window.Show();
            chart.SelectedIndex = 1;
            Assert.Equal("Memory", chart.SelectedItem?.Label);
            Assert.Equal(64, chart.SelectedItem?.Value);

            items[1].Reading = 88;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(88, chart.SelectedItem?.Value);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void ColumnChart_supports_grouped_stacked_and_stacked100_with_rounded_bars_and_labels()
    {
        ColumnChartSeries[] series =
        [
            new() { Title = "A", Values = [30, 50], Brush = Brushes.SteelBlue },
            new() { Title = "B", Values = [40, 50], Brush = Brushes.Coral },
        ];

        var chart = new ColumnChart
        {
            IsAnimationEnabled = false,
            UpdateThrottleInterval = TimeSpan.Zero,
            Series = series,
            SeriesLayoutMode = ColumnSeriesLayoutMode.Stacked,
            BarCornerRadius = new CornerRadius(6, 6, 0, 0),
            ShowDataLabels = true,
            ShowLegend = true,
        };

        byte[] stackedPixels = RenderToBitmap(chart, 320, 200);
        Assert.True(CountVisiblePixels(stackedPixels) > 1_000);

        chart.SeriesLayoutMode = ColumnSeriesLayoutMode.Stacked100;
        byte[] stacked100Pixels = RenderToBitmap(chart, 320, 200);
        Assert.True(CountVisiblePixels(stacked100Pixels) > 1_000);

        chart.SeriesLayoutMode = ColumnSeriesLayoutMode.Grouped;
        byte[] groupedPixels = RenderToBitmap(chart, 320, 200);
        Assert.True(CountVisiblePixels(groupedPixels) > 1_000);
    }

    [Fact]
    public void LineChart_monotone_smooth_eliminates_overshoot_compared_to_catmull_rom()
    {
        Point[] pts =
        [
            new(0, 100),
            new(50, 100),
            new(100, 0),
            new(150, 0),
        ];

        (Point First, Point Second)[] monotone = LineChartRenderer.ComputeMonotoneBezierControls(pts);
        Assert.Equal(3, monotone.Length);
        foreach ((Point first, Point second) in monotone)
        {
            Assert.InRange(first.Y, 0.0, 100.0);
            Assert.InRange(second.Y, 0.0, 100.0);
        }

        // Standard Catmull-Rom around the sharp corner overshoots past 100 on segment 0->1.
        (Point catFirst, Point catSecond) = LineChartRenderer.GetBezierControls(pts[0], pts[0], pts[1], pts[2]);
        Assert.True(catFirst.Y >= 100.0 && catSecond.Y > 100.0);
    }

    [AvaloniaFact]
    public void Interactive_legend_click_toggles_series_visibility_and_step_modes_render()
    {
        LineChartSeries[] series =
        [
            new()
            {
                Title = "Actual",
                Values = [20, 60, 40, 80],
                LineBrush = Brushes.DodgerBlue,
                InterpolationMode = LineInterpolationMode.StepAfter,
                PointShape = ChartPointShape.Diamond,
            },
            new()
            {
                Title = "Target",
                Values = [30, 50, 70, 60],
                LineBrush = Brushes.OrangeRed,
                StrokeDashArray = [4.0, 3.0],
                PointShape = ChartPointShape.Triangle,
            },
        ];

        var chart = new LineChart
        {
            Width = 360,
            Height = 220,
            IsAnimationEnabled = false,
            UpdateThrottleInterval = TimeSpan.Zero,
            Series = series,
            ShowLegend = true,
            IsLegendInteractive = true,
            LegendPlacement = ChartLegendPlacement.Top,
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
            Assert.True(CountVisiblePixels(pixels) > 500);

            IReadOnlyList<Rect> legendBounds = chart.GetLegendItemBounds();
            Assert.Equal(2, legendBounds.Count);
            Point clickPoint = legendBounds[0].Center;
            window.MouseMove(clickPoint, RawInputModifiers.None);
            window.MouseDown(clickPoint, MouseButton.Left, RawInputModifiers.None);
            window.MouseUp(clickPoint, MouseButton.Left, RawInputModifiers.None);

            Assert.False(series[0].IsVisible);
            Assert.True(series[1].IsVisible);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void SharedCategory_tooltip_and_zoom_pan_and_reset_work()
    {
        LineChartSeries[] series =
        [
            new() { Title = "Alpha", Values = [10, 20, 30, 40, 50, 60, 70, 80], LineBrush = Brushes.Blue },
            new() { Title = "Beta", Values = [15, 25, 35, 45, 55, 65, 75, 85], LineBrush = Brushes.Green },
        ];

        var chart = new LineChart
        {
            Width = 360,
            Height = 220,
            IsAnimationEnabled = false,
            UpdateThrottleInterval = TimeSpan.Zero,
            Series = series,
            ShowXAxis = false,
            ShowYAxis = false,
            ToolTipMode = ChartToolTipMode.SharedCategory,
            CrosshairMode = ChartCrosshairMode.Vertical,
            IsZoomEnabled = true,
            IsPanEnabled = true,
            MinVisiblePoints = 3,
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
            window.MouseMove(new Point(180, 110), RawInputModifiers.None);

            var content = Assert.IsType<ContentControl>(chart.ToolTipPresenter.Child);
            Assert.True(chart.ToolTipPresenter.IsVisible);
            string? text = content.Content as string;
            Assert.NotNull(text);
            Assert.Contains("Alpha:", text);
            Assert.Contains("Beta:", text);

            window.MouseWheel(new Point(180, 110), new Vector(0, 1), RawInputModifiers.None);
            Assert.True((chart.ZoomEndRatio - chart.ZoomStartRatio) < 1.0);

            chart.ResetZoom();
            Assert.Equal(0.0, chart.ZoomStartRatio);
            Assert.Equal(1.0, chart.ZoomEndRatio);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void LineChart_point_properties_update_visually_and_clear_marker_cache()
    {
        var chart = new LineChart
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
            LineThickness = 0,
            ShowPoints = true,
            PointBrush = Brushes.Red,
            PointRadius = 6,
            PointShape = ChartPointShape.Circle,
            Values = [50, 50, 50],
        };

        byte[] initial = RenderToBitmap(chart, 320, 200);
        int baselineBuilds = chart.RenderStateBuildCount;
        int initialRed = CountColorPixels(initial, Colors.Red);
        Assert.True(initialRed > 100, $"Expected red point pixels, found {initialRed}.");
        Assert.Equal(0, CountColorPixels(initial, Colors.Blue));

        chart.PointBrush = Brushes.Blue;
        byte[] bluePixels = RenderToBitmap(chart, 320, 200);
        int smallBlue = CountColorPixels(bluePixels, Colors.Blue);
        Assert.True(smallBlue > 100, $"Expected blue point pixels, found {smallBlue}.");
        Assert.Equal(0, CountColorPixels(bluePixels, Colors.Red));

        chart.PointRadius = 12;
        byte[] largerPixels = RenderToBitmap(chart, 320, 200);
        int largeBlue = CountColorPixels(largerPixels, Colors.Blue);
        Assert.True(largeBlue > smallBlue * 2, $"Expected larger radius to increase blue pixels ({largeBlue} vs {smallBlue}).");

        chart.PointShape = ChartPointShape.Diamond;
        byte[] diamondPixels = RenderToBitmap(chart, 320, 200);
        Assert.True(chart.MarkerGeometryCacheCount > 0);
        Assert.True(CountColorPixels(diamondPixels, Colors.Blue) > 100);

        chart.PointStrokeBrush = Brushes.Lime;
        chart.PointStrokeThickness = 4;
        byte[] strokedPixels = RenderToBitmap(chart, 320, 200);
        Assert.True(CountColorPixels(strokedPixels, Colors.Lime) > 50);

        chart.ShowPoints = false;
        byte[] hiddenPixels = RenderToBitmap(chart, 320, 200);
        Assert.Equal(0, CountVisiblePixels(hiddenPixels));
        Assert.Equal(0, chart.MarkerGeometryCacheCount);
        Assert.Equal(baselineBuilds, chart.RenderStateBuildCount);
    }

    [AvaloniaFact]
    public void Series_brush_runtime_updates_reflect_visually_in_column_and_line_charts()
    {
        var columnSeries = new ColumnChartSeries
        {
            Title = "Sales",
            Values = [50, 80],
            Brush = Brushes.Red,
            SelectedBrush = Brushes.Lime,
        };
        var columnChart = new ColumnChart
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
            Series = [columnSeries],
        };

        byte[] colInitial = RenderToBitmap(columnChart, 320, 200);
        Assert.True(CountColorPixels(colInitial, Colors.Red) > 500);
        Assert.Equal(0, CountColorPixels(colInitial, Colors.Blue));

        columnSeries.Brush = Brushes.Blue;
        byte[] colUpdated = RenderToBitmap(columnChart, 320, 200);
        Assert.True(CountColorPixels(colUpdated, Colors.Blue) > 500);
        Assert.Equal(0, CountColorPixels(colUpdated, Colors.Red));

        columnChart.SelectedIndex = 0;
        byte[] colSelected = RenderToBitmap(columnChart, 320, 200);
        Assert.True(CountColorPixels(colSelected, Colors.Lime) > 200);

        columnSeries.SelectedBrush = Brushes.Yellow;
        byte[] colSelectedUpdated = RenderToBitmap(columnChart, 320, 200);
        Assert.True(CountColorPixels(colSelectedUpdated, Colors.Yellow) > 200);
        Assert.Equal(0, CountColorPixels(colSelectedUpdated, Colors.Lime));

        var lineSeries = new LineChartSeries
        {
            Title = "Temp",
            Values = [50, 50, 50],
            LineThickness = 0,
            ShowPoints = true,
            PointRadius = 8,
            PointBrush = Brushes.Red,
        };
        var lineChart = new LineChart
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
            Series = [lineSeries],
        };

        byte[] lineInitial = RenderToBitmap(lineChart, 320, 200);
        Assert.True(CountColorPixels(lineInitial, Colors.Red) > 100);
        Assert.Equal(0, CountColorPixels(lineInitial, Colors.Blue));

        lineSeries.PointBrush = Brushes.Blue;
        byte[] lineUpdated = RenderToBitmap(lineChart, 320, 200);
        Assert.True(CountColorPixels(lineUpdated, Colors.Blue) > 100);
        Assert.Equal(0, CountColorPixels(lineUpdated, Colors.Red));
    }

    [AvaloniaFact]
    public void Background_thread_collection_updates_succeed_and_detached_chart_does_not_resubscribe()
    {
        var items = new ObservableCollection<SampleMetric>
        {
            new("CPU", 32),
            new("Memory", 64),
        };
        var thresholds = new ObservableCollection<ChartThreshold>
        {
            new() { Value = 50, Brush = Brushes.Red },
        };

        var chart = new ColumnChart
        {
            Width = 320,
            Height = 200,
            IsAnimationEnabled = false,
            UpdateThrottleInterval = TimeSpan.Zero,
            DataSource = items,
            ValueSelector = obj => ((SampleMetric)obj).Reading,
            LabelSelector = obj => ((SampleMetric)obj).Name,
            Thresholds = thresholds,
            ShowThresholds = true,
        };

        var window = new Window
        {
            Width = 320,
            Height = 200,
            Content = chart,
        };

        bool closed = false;
        try
        {
            window.Show();
            Assert.Equal(2, chart.GetObservedCounts().Items);

            RunOnBackgroundThread(() => thresholds.Add(new ChartThreshold { Value = 80, Brush = Brushes.Orange }));
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(2, chart.GetObservedCounts().Items);

            RunOnBackgroundThread(() => items.Add(new SampleMetric("Disk", 75)));
            Dispatcher.UIThread.RunJobs();
            chart.SelectedIndex = 2;
            Assert.Equal("Disk", chart.SelectedItem?.Label);
            Assert.Equal(3, chart.GetObservedCounts().Items);

            // Queue a background-thread update, then detach BEFORE draining the UI queue.
            RunOnBackgroundThread(() => items.Add(new SampleMetric("Net", 90)));
            window.Close();
            closed = true;
            Dispatcher.UIThread.RunJobs();

            Assert.Equal((0, 0, 0), chart.GetObservedCounts());
        }
        finally
        {
            if (!closed)
            {
                window.Close();
            }
        }
    }

    [AvaloniaFact]
    public void Series_collection_changes_do_not_subscribe_series_objects_as_data_items()
    {
        var series = new ObservableCollection<LineChartSeries>
        {
            new() { Title = "S1", Values = [10, 20] },
        };
        var chart = new LineChart
        {
            Width = 320,
            Height = 200,
            IsAnimationEnabled = false,
            UpdateThrottleInterval = TimeSpan.Zero,
            Series = series,
        };
        var window = new Window
        {
            Width = 320,
            Height = 200,
            Content = chart,
        };

        try
        {
            window.Show();
            Assert.Equal(0, chart.GetObservedCounts().Items);
            Assert.Equal(1, chart.GetObservedCounts().AvaloniaObjects);

            series.Add(new LineChartSeries { Title = "S2", Values = [30, 40] });
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(0, chart.GetObservedCounts().Items);
            Assert.Equal(2, chart.GetObservedCounts().AvaloniaObjects);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Pre_attach_animated_data_renders_immediately_without_zero_stall()
    {
        var chart = new ColumnChart
        {
            Width = 320,
            Height = 200,
            ShowXAxis = false,
            ShowYAxis = false,
            ShowGridLines = false,
            DefaultBrush = Brushes.Red,
            Values = [30, 60, 90],
        };

        Assert.False(chart.IsAnimationRunning);
        Assert.Equal(new double[] { 30.0, 60.0, 90.0 }, chart.CurrentAnimatedValues);

        var window = new Window
        {
            Width = 320,
            Height = 200,
            Content = chart,
        };

        try
        {
            window.Show();

            Assert.Equal(new double[] { 30.0, 60.0, 90.0 }, chart.CurrentAnimatedValues);
            byte[] pixels = RenderToBitmap(chart, 320, 200);
            Assert.True(CountVisiblePixels(pixels) > 1_000);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Stacked100_AutoRange_scales_to_100_percent_and_stacked_hittest_and_crosshair_snap_accurately()
    {
        ColumnChartSeries[] series =
        [
            new() { Title = "A", Values = [20, 10], Brush = Brushes.SteelBlue },
            new() { Title = "B", Values = [30, 20], Brush = Brushes.Coral },
        ];

        var chart = new ColumnChart
        {
            Width = 320,
            Height = 200,
            IsAnimationEnabled = false,
            UpdateThrottleInterval = TimeSpan.Zero,
            ShowXAxis = false,
            ShowYAxis = false,
            ShowGridLines = false,
            AutoRange = true,
            GridLineCount = 5,
            BarWidthRatio = 0.5,
            Series = series,
            SeriesLayoutMode = ColumnSeriesLayoutMode.Stacked100,
        };

        RenderToBitmap(chart, 320, 200);
        ChartAxisScale stacked100Scale = chart.GetCurrentScale();
        Assert.Equal(0.0, stacked100Scale.Minimum);
        Assert.Equal(100.0, stacked100Scale.Maximum);
        Assert.Equal(100.0, stacked100Scale.Ticks[0]);
        Assert.Equal(0.0, stacked100Scale.Ticks[^1]);

        // Stacked100 crosshair snap for category 0: A = 40% (Y = 119.2), B = 100% (Y = 4.0).
        Point? snap100A = chart.GetCrosshairSnapPoint(0);
        Point? snap100B = chart.GetCrosshairSnapPoint(2);
        Assert.NotNull(snap100A);
        Assert.NotNull(snap100B);
        Assert.Equal(80.0, snap100A.Value.X, precision: 2);
        Assert.Equal(119.2, snap100A.Value.Y, precision: 2);
        Assert.Equal(80.0, snap100B.Value.X, precision: 2);
        Assert.Equal(4.0, snap100B.Value.Y, precision: 2);

        // Switch to fixed 0..100 Stacked mode to verify hit-test bounds and cumulative top Y snap.
        chart.AutoRange = false;
        chart.MinValue = 0;
        chart.MaxValue = 100;
        chart.SeriesLayoutMode = ColumnSeriesLayoutMode.Stacked;
        RenderToBitmap(chart, 320, 200);

        Assert.Equal(-1, chart.HitTestPoint(new Point(80, 20)));
        Assert.Equal(-1, chart.HitTestPoint(new Point(10, 176.8)));
        Assert.Equal(0, chart.HitTestPoint(new Point(80, 176.8)));
        Assert.Equal(2, chart.HitTestPoint(new Point(80, 128.8)));

        Point? snapStackedA = chart.GetCrosshairSnapPoint(0);
        Point? snapStackedB = chart.GetCrosshairSnapPoint(2);
        Assert.NotNull(snapStackedA);
        Assert.NotNull(snapStackedB);
        Assert.Equal(80.0, snapStackedA.Value.X, precision: 2);
        Assert.Equal(157.6, snapStackedA.Value.Y, precision: 2);
        Assert.Equal(80.0, snapStackedB.Value.X, precision: 2);
        Assert.Equal(100.0, snapStackedB.Value.Y, precision: 2);

        // Switch to Grouped mode to verify crosshair X snaps to each grouped sub-bar center.
        chart.SeriesLayoutMode = ColumnSeriesLayoutMode.Grouped;
        RenderToBitmap(chart, 320, 200);

        Point? snapGroupedA = chart.GetCrosshairSnapPoint(0);
        Point? snapGroupedB = chart.GetCrosshairSnapPoint(2);
        Assert.NotNull(snapGroupedA);
        Assert.NotNull(snapGroupedB);
        Assert.True(snapGroupedA.Value.X < 80.0);
        Assert.True(snapGroupedB.Value.X > 80.0);
        Assert.Equal(80.0, (snapGroupedA.Value.X + snapGroupedB.Value.X) / 2.0, precision: 2);
        Assert.Equal(157.6, snapGroupedA.Value.Y, precision: 2);
        Assert.Equal(138.4, snapGroupedB.Value.Y, precision: 2);
    }

    [AvaloniaFact]
    public void Chart_renders_safely_when_thresholds_contain_null_entries()
    {
        ChartThreshold[] thresholds =
        [
            null!,
            new ChartThreshold
            {
                Value = 50,
                Brush = Brushes.Red,
                Label = "High",
                BandBrush = Brushes.MistyRose,
            },
            null!,
        ];

        var chart = new ColumnChart
        {
            Width = 320,
            Height = 200,
            IsAnimationEnabled = false,
            UpdateThrottleInterval = TimeSpan.Zero,
            ShowThresholds = true,
            ShowThresholdLabels = true,
            Thresholds = thresholds,
            Values = [25, 75],
        };

        byte[] pixels = RenderToBitmap(chart, 320, 200);
        Assert.True(CountVisiblePixels(pixels) > 500);
    }

    private static void RunOnBackgroundThread(Action action)
    {
        Exception? captured = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                captured = ex;
            }
        });
        thread.Start();
        thread.Join();
        if (captured != null)
        {
            throw new InvalidOperationException("Background thread action failed.", captured);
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

    private static int CountVisiblePixels(byte[] pixels)
    {
        int count = 0;
        for (int index = 3; index < pixels.Length; index += 4)
        {
            if (pixels[index] != 0)
            {
                count++;
            }
        }

        return count;
    }

    private sealed class SampleMetric(string name, double reading) : INotifyPropertyChanged
    {
        private double _reading = reading;

        public string Name { get; } = name;

        public double Reading
        {
            get => _reading;
            set
            {
                if (_reading.Equals(value))
                {
                    return;
                }

                _reading = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Reading)));
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
    }
}
