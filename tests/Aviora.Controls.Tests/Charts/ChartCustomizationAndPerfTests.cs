using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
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
        AvaloniaList<ChartSeries> series =
        [
            new ColumnChartSeries { Title = "A", Values = [30, 50], Brush = Brushes.SteelBlue },
            new ColumnChartSeries { Title = "B", Values = [40, 50], Brush = Brushes.Coral },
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
        AvaloniaList<ChartSeries> series =
        [
            new LineChartSeries
            {
                Title = "Actual",
                Values = [20, 60, 40, 80],
                LineBrush = Brushes.DodgerBlue,
                InterpolationMode = LineInterpolationMode.StepAfter,
                PointShape = ChartPointShape.Diamond,
            },
            new LineChartSeries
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
        AvaloniaList<ChartSeries> series =
        [
            new LineChartSeries { Title = "Alpha", Values = [10, 20, 30, 40, 50, 60, 70, 80], LineBrush = Brushes.Blue },
            new LineChartSeries { Title = "Beta", Values = [15, 25, 35, 45, 55, 65, 75, 85], LineBrush = Brushes.Green },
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

            var addedThreshold = new ChartThreshold { Value = 80, Brush = Brushes.Orange };
            RunOnBackgroundThread(() => thresholds.Add(addedThreshold));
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
        var series = new AvaloniaList<ChartSeries>
        {
            new LineChartSeries { Title = "S1", Values = [10, 20] },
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
        AvaloniaList<ChartSeries> series =
        [
            new ColumnChartSeries { Title = "A", Values = [20, 10], Brush = Brushes.SteelBlue },
            new ColumnChartSeries { Title = "B", Values = [30, 20], Brush = Brushes.Coral },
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

    [AvaloniaFact]
    public void Pointer_movement_only_invalidates_interaction_overlay_and_snapped_crosshair_deduplicates()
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
            CrosshairMode = ChartCrosshairMode.Both,
            CrosshairBrush = Brushes.Magenta,
            CrosshairThickness = 2,
            SnapCrosshairToDataPoint = true,
            HoverPointRadius = 6,
            HoverHaloBrush = Brushes.Cyan,
            Values = [20, 80, 40, 90],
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
            Dispatcher.UIThread.RunJobs();
            window.CaptureRenderedFrame();

            // Verify overlay child layering: above chart body, below ToolTipHost/ToolTipPresenter, not hit-test visible.
            var visualChildren = chart.GetVisualChildren().ToList();
            int overlayIndex = visualChildren.IndexOf(chart.InteractionOverlay);
            int tooltipIndex = visualChildren.IndexOf(chart.ToolTipHost);
            Assert.True(overlayIndex >= 0);
            Assert.True(tooltipIndex > overlayIndex);
            Assert.False(chart.InteractionOverlay.IsHitTestVisible);
            Assert.Equal(chart.Bounds.Size, chart.InteractionOverlay.Bounds.Size);

            int baselineStaticRenders = chart.StaticRenderCount;
            int baselineOverlayInvalidations = chart.InteractionOverlayInvalidationCount;
            int baselineOverlayRenders = chart.InteractionOverlayRenderCount;
            int baselineStateBuilds = chart.RenderStateBuildCount;

            // Move pointer onto item 1 (slot center ~120).
            window.MouseMove(new Point(118, 100), RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            window.CaptureRenderedFrame();

            Assert.Equal(baselineStaticRenders, chart.StaticRenderCount);
            Assert.Equal(baselineStateBuilds, chart.RenderStateBuildCount);
            Assert.Equal(baselineOverlayInvalidations + 1, chart.InteractionOverlayInvalidationCount);
            Assert.True(chart.InteractionOverlayRenderCount > baselineOverlayRenders);

            // Verify crosshair + hover halo actually rendered on the interaction overlay.
            byte[] hoveredPixels = RenderToBitmap(chart, 320, 200);
            Assert.True(CountColorPixels(hoveredPixels, Colors.Magenta) > 50);
            Assert.True(CountColorPixels(hoveredPixels, Colors.Cyan) > 20);

            int afterFirstMoveStatic = chart.StaticRenderCount;
            int afterFirstMoveInvalidations = chart.InteractionOverlayInvalidationCount;
            int afterFirstMoveOverlayRenders = chart.InteractionOverlayRenderCount;

            // Move slightly within the same snapped data point: must skip even overlay invalidation.
            window.MouseMove(new Point(122, 104), RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            window.CaptureRenderedFrame();

            Assert.Equal(afterFirstMoveStatic, chart.StaticRenderCount);
            Assert.Equal(afterFirstMoveInvalidations, chart.InteractionOverlayInvalidationCount);
            Assert.Equal(afterFirstMoveOverlayRenders, chart.InteractionOverlayRenderCount);

            // Move to a different data point (item 3, slot center ~280): overlay invalidates once, static still 0.
            window.MouseMove(new Point(278, 60), RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            window.CaptureRenderedFrame();

            Assert.Equal(afterFirstMoveStatic, chart.StaticRenderCount);
            Assert.Equal(afterFirstMoveInvalidations + 1, chart.InteractionOverlayInvalidationCount);
            Assert.True(chart.InteractionOverlayRenderCount > afterFirstMoveOverlayRenders);

            // Unsnapped crosshair updates on sub-slot moves, still without static chart redraw.
            chart.SnapCrosshairToDataPoint = false;
            Dispatcher.UIThread.RunJobs();
            window.CaptureRenderedFrame();
            int unsnappedStatic = chart.StaticRenderCount;
            int unsnappedInvalidations = chart.InteractionOverlayInvalidationCount;

            window.MouseMove(new Point(270, 70), RawInputModifiers.None);
            window.MouseMove(new Point(275, 85), RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            window.CaptureRenderedFrame();

            Assert.Equal(unsnappedStatic, chart.StaticRenderCount);
            Assert.True(chart.InteractionOverlayInvalidationCount >= unsnappedInvalidations + 2);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void ColumnChart_hover_slot_renders_on_interaction_overlay_without_static_redraw()
    {
        var chart = new ColumnChart
        {
            Width = 320,
            Height = 200,
            IsAnimationEnabled = false,
            UpdateThrottleInterval = TimeSpan.Zero,
            ShowXAxis = false,
            ShowYAxis = false,
            ShowGridLines = false,
            HoverSlotBrush = Brushes.Yellow,
            Values = [25, 60, 40, 80],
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
            Dispatcher.UIThread.RunJobs();
            window.CaptureRenderedFrame();

            int baselineStatic = chart.StaticRenderCount;
            int baselineOverlayInvalidations = chart.InteractionOverlayInvalidationCount;

            // Hover category 1 (X in [80..160])
            window.MouseMove(new Point(110, 100), RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            window.CaptureRenderedFrame();

            Assert.Equal(baselineStatic, chart.StaticRenderCount);
            Assert.Equal(baselineOverlayInvalidations + 1, chart.InteractionOverlayInvalidationCount);

            // Moving within same slot skips redundant overlay invalidation.
            window.MouseMove(new Point(125, 110), RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            window.CaptureRenderedFrame();

            Assert.Equal(baselineStatic, chart.StaticRenderCount);
            Assert.Equal(baselineOverlayInvalidations + 1, chart.InteractionOverlayInvalidationCount);

            // Render bitmap confirms hover slot pixels are drawn by the overlay.
            byte[] pixels = RenderToBitmap(chart, 320, 200);
            Assert.True(CountColorPixels(pixels, Colors.Yellow) > 500);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void ColumnChart_multi_series_downsampling_caches_indices_and_stacked_hittest_is_accurate()
    {
        const int count = 800;
        var valuesA = new double[count];
        var valuesB = new double[count];
        for (int i = 0; i < count; i++)
        {
            valuesA[i] = 10 + (i % 15);
            valuesB[i] = i == 333 ? 220.0 : 12 + (i % 10);
        }

        AvaloniaList<ChartSeries> series =
        [
            new ColumnChartSeries { Title = "Series A", Values = valuesA, Brush = Brushes.SteelBlue },
            new ColumnChartSeries { Title = "Series B", Values = valuesB, Brush = Brushes.Coral },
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
            DownsampleMode = ChartDownsampleMode.MinMax,
            DownsampleThreshold = 200,
            MaxDisplayPoints = 80,
            ColumnBackgroundBrush = Brushes.WhiteSmoke,
            Series = series,
            SeriesLayoutMode = ColumnSeriesLayoutMode.Grouped,
        };

        byte[] groupedPixels = RenderToBitmap(chart, 320, 200);
        Assert.True(CountVisiblePixels(groupedPixels) > 1_000);
        Assert.Equal(1, chart.ColumnDownsampleComputeCount);

        int[]? groupedIndices = chart.GetResolvedColumnIndices();
        Assert.NotNull(groupedIndices);
        Assert.True(groupedIndices.Length < count);
        Assert.Contains(333, groupedIndices);

        // Multiple hit-test calls must reuse cached indices without recomputing downsampling.
        for (int x = 10; x < 310; x += 15)
        {
            _ = chart.HitTestPoint(new Point(x, 120));
        }

        Assert.Equal(1, chart.ColumnDownsampleComputeCount);

        // Stacked mode also downsamples multi-series consistently and caches results.
        chart.SeriesLayoutMode = ColumnSeriesLayoutMode.Stacked;
        byte[] stackedPixels = RenderToBitmap(chart, 320, 200);
        Assert.True(CountVisiblePixels(stackedPixels) > 1_000);
        Assert.Equal(2, chart.ColumnDownsampleComputeCount);

        int[]? stackedIndices = chart.GetResolvedColumnIndices();
        Assert.NotNull(stackedIndices);
        Assert.Contains(333, stackedIndices);

        for (int x = 10; x < 310; x += 15)
        {
            _ = chart.HitTestPoint(new Point(x, 120));
        }

        Assert.Equal(2, chart.ColumnDownsampleComputeCount);

        // Verify exact O(S) precomputed stacked interval hit-testing with negative + positive values.
        AvaloniaList<ChartSeries> stackedHitSeries =
        [
            new ColumnChartSeries { Title = "Pos1", Values = [30, 20], Brush = Brushes.SteelBlue },
            new ColumnChartSeries { Title = "Pos2", Values = [40, 10], Brush = Brushes.Coral },
            new ColumnChartSeries { Title = "Neg1", Values = [-25, -35], Brush = Brushes.MediumPurple },
        ];

        var hitChart = new ColumnChart
        {
            Width = 320,
            Height = 200,
            IsAnimationEnabled = false,
            UpdateThrottleInterval = TimeSpan.Zero,
            ShowXAxis = false,
            ShowYAxis = false,
            ShowGridLines = false,
            AutoRange = false,
            MinValue = -50,
            MaxValue = 100,
            BarWidthRatio = 0.5,
            Series = stackedHitSeries,
            SeriesLayoutMode = ColumnSeriesLayoutMode.Stacked,
        };

        RenderToBitmap(hitChart, 320, 200);
        // Plot is Y in [4..196] (height = 192), range = 150 (-50..100) => 1.28 px per unit; y=0 at 132.
        // Category 0 center X = 80:
        // Pos1: [0..30] => Y in [93.6..132]
        // Pos2: [30..70] => Y in [42.4..93.6]
        // Neg1: [-25..0] => Y in [132..164]
        Assert.Equal(0, hitChart.HitTestPoint(new Point(80, 115)));
        Assert.Equal(2, hitChart.HitTestPoint(new Point(80, 68)));
        Assert.Equal(4, hitChart.HitTestPoint(new Point(80, 148)));
        Assert.Equal(-1, hitChart.HitTestPoint(new Point(80, 20)));
        Assert.Equal(-1, hitChart.HitTestPoint(new Point(80, 185)));
        Assert.Equal(-1, hitChart.HitTestPoint(new Point(10, 115)));
    }

    [AvaloniaFact]
    public void DownsampleThreshold_and_MaxDisplayPoints_are_decoupled()
    {
        double[] values300 = Enumerable.Range(0, 300).Select(i => (double)(i % 50 + 10)).ToArray();
        var chart = new ColumnChart
        {
            Width = 320,
            Height = 200,
            IsAnimationEnabled = false,
            UpdateThrottleInterval = TimeSpan.Zero,
            ShowXAxis = false,
            ShowYAxis = false,
            DownsampleMode = ChartDownsampleMode.Lttb,
            DownsampleThreshold = 500,
            MaxDisplayPoints = 60,
            Values = values300,
        };

        // 300 <= DownsampleThreshold (500): must NOT truncate even though MaxDisplayPoints is 60.
        RenderToBitmap(chart, 320, 200);
        Assert.Null(chart.GetResolvedColumnIndices());

        // 600 > DownsampleThreshold (500) with MaxDisplayPoints = 60: must downsample to <= 60.
        double[] values600 = Enumerable.Range(0, 600).Select(i => (double)(i % 50 + 10)).ToArray();
        chart.Values = values600;
        RenderToBitmap(chart, 320, 200);
        int[]? capped = chart.GetResolvedColumnIndices();
        Assert.NotNull(capped);
        Assert.InRange(capped.Length, 3, 60);

        // Wide viewport (1200px) with MaxDisplayPoints = 0 (auto) and 600 points:
        // pixel target (~1800) > 600, so it must NOT artificially clamp down to DownsampleThreshold (500).
        chart.MaxDisplayPoints = 0;
        chart.Width = 1200;
        RenderToBitmap(chart, 1200, 200);
        Assert.Null(chart.GetResolvedColumnIndices());
    }

    [AvaloniaFact]
    public void LineChart_caches_multi_series_pens_preserves_pens_on_zoom_and_uses_skia_fast_path()
    {
        AvaloniaList<ChartSeries> multiSeries =
        [
            new LineChartSeries
            {
                Title = "S1",
                Values = [20, 40, 30, 60, 50, 70],
                LineBrush = Brushes.DodgerBlue,
                PointStrokeBrush = Brushes.Red,
                PointStrokeThickness = 2,
                InterpolationMode = LineInterpolationMode.MonotoneSmooth,
            },
            new LineChartSeries
            {
                Title = "S2",
                Values = [30, 25, 55, 45, 75, 65],
                LineBrush = Brushes.SeaGreen,
                PointStrokeBrush = Brushes.Blue,
                PointStrokeThickness = 2,
                InterpolationMode = LineInterpolationMode.MonotoneSmooth,
            },
            new LineChartSeries
            {
                Title = "S3",
                Values = [15, 50, 35, 80, 40, 60],
                LineBrush = Brushes.Orange,
                PointStrokeBrush = Brushes.Purple,
                PointStrokeThickness = 3,
                InterpolationMode = LineInterpolationMode.MonotoneSmooth,
            },
        ];

        var multiChart = new LineChart
        {
            Width = 360,
            Height = 220,
            IsAnimationEnabled = false,
            UpdateThrottleInterval = TimeSpan.Zero,
            PlotBorderBrush = Brushes.DarkGray,
            PlotBorderThickness = new Thickness(1),
            ShowGridLines = true,
            ShowPoints = true,
            Series = multiSeries,
        };

        byte[] multiPixels = RenderToBitmap(multiChart, 360, 220);
        Assert.True(CountVisiblePixels(multiPixels) > 500);
        Assert.Equal(3, multiChart.PointPenCacheCount);
        Assert.True(multiChart.HasCachedGridPen);
        Assert.True(multiChart.HasCachedPlotBorderPen);

        // Pan/Zoom (LayoutAndScale) must keep cached pens alive.
        multiChart.ZoomStartRatio = 0.2;
        multiChart.ZoomEndRatio = 0.8;
        Assert.True(multiChart.HasCachedGridPen);
        Assert.True(multiChart.HasCachedPlotBorderPen);
        Assert.Equal(3, multiChart.PointPenCacheCount);
        RenderToBitmap(multiChart, 360, 220);
        Assert.Equal(3, multiChart.PointPenCacheCount);

        // Large dataset engages Skia batched fast path and renders cleanly across MonotoneSmooth + area + dashes + markers.
        double[] largeValues = Enumerable.Range(0, 600)
            .Select(i => 50.0 + (Math.Sin(i * 0.08) * 35.0))
            .ToArray();
        var largeChart = new LineChart
        {
            Width = 480,
            Height = 240,
            IsAnimationEnabled = false,
            UpdateThrottleInterval = TimeSpan.Zero,
            ShowXAxis = false,
            ShowYAxis = false,
            ShowGridLines = false,
            DownsampleMode = ChartDownsampleMode.None,
            InterpolationMode = LineInterpolationMode.MonotoneSmooth,
            LineBrush = Brushes.Crimson,
            LineThickness = 2.5,
            LineDashArray = [4.0, 2.0],
            AreaFillBrush = new SolidColorBrush(Color.FromArgb(128, 30, 144, 255)),
            ShowPoints = true,
            PointShape = ChartPointShape.Diamond,
            PointRadius = 2.5,
            PointBrush = Brushes.Gold,
            Values = largeValues,
        };

        byte[] largePixels = RenderToBitmap(largeChart, 480, 240);
        Assert.True(largeChart.SkiaFastPathRenderCount >= 1);
        Assert.True(CountVisiblePixels(largePixels) > 2_000);
        Assert.True(CountColorPixels(largePixels, Colors.Crimson, tolerance: 45) > 50);

        // Exercise StepAfter + Linear + Smooth modes on Skia fast path without exceptions.
        largeChart.InterpolationMode = LineInterpolationMode.StepAfter;
        Assert.True(CountVisiblePixels(RenderToBitmap(largeChart, 480, 240)) > 2_000);
        largeChart.InterpolationMode = LineInterpolationMode.Linear;
        Assert.True(CountVisiblePixels(RenderToBitmap(largeChart, 480, 240)) > 2_000);
        largeChart.InterpolationMode = LineInterpolationMode.Smooth;
        Assert.True(CountVisiblePixels(RenderToBitmap(largeChart, 480, 240)) > 2_000);

        // Exercise MonotoneSmooth animation interpolation path across multiple frames.
        var animChart = new LineChart
        {
            Width = 320,
            Height = 200,
            IsAnimationEnabled = true,
            AnimationDuration = TimeSpan.FromMilliseconds(200),
            UpdateThrottleInterval = TimeSpan.Zero,
            InterpolationMode = LineInterpolationMode.MonotoneSmooth,
            AreaFillBrush = Brushes.LightSkyBlue,
            Values = [10, 50, 20, 80, 40, 90],
        };
        byte[] animPixels = RenderToBitmap(animChart, 320, 200);
        Assert.True(CountVisiblePixels(animPixels) > 500);
    }

    [AvaloniaFact]
    public void Incremental_collection_add_replace_remove_updates_data_without_resubscribing_untouched_items()
    {
        var p0 = new TrackingChartPoint("A", 10);
        var p1 = new TrackingChartPoint("B", 20);
        var p2 = new TrackingChartPoint("C", 30);
        var items = new ObservableCollection<IChartDataPoint> { p0, p1, p2 };

        var chart = new LineChart
        {
            Width = 320,
            Height = 200,
            IsAnimationEnabled = false,
            UpdateThrottleInterval = TimeSpan.Zero,
            ItemsSource = items,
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
            Assert.Equal(3, chart.CurrentChartItems.Count);
            Assert.Equal((1, 0), (p0.SubscribeCount, p0.UnsubscribeCount));
            Assert.Equal((1, 0), (p1.SubscribeCount, p1.UnsubscribeCount));
            Assert.Equal((1, 0), (p2.SubscribeCount, p2.UnsubscribeCount));

            // Add: untouched items must NOT be unsubscribed or re-subscribed.
            var p3 = new TrackingChartPoint("D", 40);
            items.Add(p3);
            Assert.Equal(4, chart.CurrentChartItems.Count);
            Assert.Same(p3, chart.CurrentChartItems[3]);
            Assert.Equal((1, 0), (p0.SubscribeCount, p0.UnsubscribeCount));
            Assert.Equal((1, 0), (p1.SubscribeCount, p1.UnsubscribeCount));
            Assert.Equal((1, 0), (p2.SubscribeCount, p2.UnsubscribeCount));
            Assert.Equal((1, 0), (p3.SubscribeCount, p3.UnsubscribeCount));

            // Replace: only p1 is unsubscribed and pReplacement subscribed; p0, p2, p3 untouched.
            var pReplacement = new TrackingChartPoint("B2", 25);
            items[1] = pReplacement;
            Assert.Equal(4, chart.CurrentChartItems.Count);
            Assert.Same(pReplacement, chart.CurrentChartItems[1]);
            Assert.Equal((1, 1), (p1.SubscribeCount, p1.UnsubscribeCount));
            Assert.Equal((1, 0), (pReplacement.SubscribeCount, pReplacement.UnsubscribeCount));
            Assert.Equal((1, 0), (p0.SubscribeCount, p0.UnsubscribeCount));
            Assert.Equal((1, 0), (p2.SubscribeCount, p2.UnsubscribeCount));
            Assert.Equal((1, 0), (p3.SubscribeCount, p3.UnsubscribeCount));

            // Remove: only p2 is unsubscribed; p0, pReplacement, p3 untouched.
            items.RemoveAt(2);
            Assert.Equal(3, chart.CurrentChartItems.Count);
            Assert.Same(p3, chart.CurrentChartItems[2]);
            Assert.Equal((1, 1), (p2.SubscribeCount, p2.UnsubscribeCount));
            Assert.Equal((1, 0), (p0.SubscribeCount, p0.UnsubscribeCount));
            Assert.Equal((1, 0), (pReplacement.SubscribeCount, pReplacement.UnsubscribeCount));
            Assert.Equal((1, 0), (p3.SubscribeCount, p3.UnsubscribeCount));

            // Property change on remaining item still updates chart cleanly without re-subscribing others.
            p3.Value = 99;
            Assert.Equal(99, chart.CurrentAnimatedValues[2]);
            Assert.Equal((1, 0), (p0.SubscribeCount, p0.UnsubscribeCount));
            Assert.Equal((1, 0), (pReplacement.SubscribeCount, pReplacement.UnsubscribeCount));
            Assert.Equal((1, 0), (p3.SubscribeCount, p3.UnsubscribeCount));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Initial_population_source_swap_and_reset_bypass_throttle_timer()
    {
        var firstSource = new ObservableCollection<IChartDataPoint>
        {
            new ChartDataPoint { Label = "A", Value = 10 },
            new ChartDataPoint { Label = "B", Value = 20 },
        };

        var chart = new ColumnChart
        {
            Width = 320,
            Height = 200,
            IsAnimationEnabled = false,
            UpdateThrottleInterval = TimeSpan.FromSeconds(10),
            ItemsSource = firstSource,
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
            // Initial population applied immediately despite 10s throttle.
            Assert.Equal(2, chart.CurrentChartItems.Count);

            // High-frequency incremental burst is still throttled.
            firstSource.Add(new ChartDataPoint { Label = "C", Value = 30 });
            Assert.Equal(2, chart.CurrentChartItems.Count);

            // Source swap applies immediately despite 10s throttle.
            var secondSource = new ObservableCollection<IChartDataPoint>
            {
                new ChartDataPoint { Label = "X", Value = 50 },
                new ChartDataPoint { Label = "Y", Value = 60 },
                new ChartDataPoint { Label = "Z", Value = 70 },
            };
            chart.ItemsSource = secondSource;
            Assert.Equal(3, chart.CurrentChartItems.Count);
            Assert.Equal("X", chart.CurrentChartItems[0].Label);

            // Reset (Clear) applies immediately despite 10s throttle.
            secondSource.Clear();
            Assert.Empty(chart.CurrentChartItems);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void SharedCategory_tooltip_uses_category_index_lookup_accurately_across_multi_series()
    {
        AvaloniaList<ChartSeries> series =
        [
            new ColumnChartSeries { Title = "Revenue", Values = [100, 200, 300], Brush = Brushes.SteelBlue },
            new ColumnChartSeries { Title = "Hidden", Values = [999, 999, 999], Brush = Brushes.Gray, IsVisible = false },
            new ColumnChartSeries { Title = "Cost", Values = [40, 80], Brush = Brushes.Coral },
        ];

        var chart = new ColumnChart
        {
            Width = 300,
            Height = 200,
            IsAnimationEnabled = false,
            UpdateThrottleInterval = TimeSpan.Zero,
            ShowXAxis = false,
            ShowYAxis = false,
            ShowGridLines = false,
            XAxisLabelsSource = ["Q1", "Q2", "Q3"],
            ToolTipMode = ChartToolTipMode.SharedCategory,
            Series = series,
            SeriesLayoutMode = ColumnSeriesLayoutMode.Grouped,
        };

        var window = new Window
        {
            Width = 300,
            Height = 200,
            Content = chart,
        };

        try
        {
            window.Show();
            RenderToBitmap(chart, 300, 200);
            int baselineStateBuilds = chart.RenderStateBuildCount;

            // Hover category 0 ("Q1": Revenue=100, Cost=40, Hidden omitted).
            window.MouseMove(new Point(50, 100), RawInputModifiers.None);
            var content = Assert.IsType<ContentControl>(chart.ToolTipPresenter.Child);
            Assert.True(chart.ToolTipPresenter.IsVisible);
            string? q1Text = content.Content as string;
            Assert.NotNull(q1Text);
            Assert.Contains("Q1", q1Text);
            Assert.Contains("Revenue: 100", q1Text);
            Assert.Contains("Cost: 40", q1Text);
            Assert.DoesNotContain("Hidden", q1Text);

            // Hover category 1 ("Q2": Revenue=200, Cost=80).
            window.MouseMove(new Point(150, 100), RawInputModifiers.None);
            string? q2Text = content.Content as string;
            Assert.NotNull(q2Text);
            Assert.Contains("Q2", q2Text);
            Assert.Contains("Revenue: 200", q2Text);
            Assert.Contains("Cost: 80", q2Text);

            // Hover category 2 ("Q3": ragged series -> Revenue=300 only, no Cost).
            window.MouseMove(new Point(250, 100), RawInputModifiers.None);
            string? q3Text = content.Content as string;
            Assert.NotNull(q3Text);
            Assert.Contains("Q3", q3Text);
            Assert.Contains("Revenue: 300", q3Text);
            Assert.DoesNotContain("Cost:", q3Text);

            Assert.Equal(baselineStateBuilds, chart.RenderStateBuildCount);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Incremental_series_and_zoomed_large_xaxis_render_accurately()
    {
        var s0p0 = new TrackingChartPoint("M1", 10);
        var s0p1 = new TrackingChartPoint("M2", 20);
        var s1p0 = new TrackingChartPoint("M1", 15);
        var s1p1 = new TrackingChartPoint("M2", 25);

        var series0Items = new ObservableCollection<IChartDataPoint> { s0p0, s0p1 };
        var series1Items = new ObservableCollection<IChartDataPoint> { s1p0, s1p1 };

        var chart = new LineChart
        {
            Width = 360,
            Height = 200,
            IsAnimationEnabled = false,
            UpdateThrottleInterval = TimeSpan.Zero,
            Series =
            [
                new LineChartSeries { Title = "S0", ItemsSource = series0Items, LineBrush = Brushes.Blue },
                new LineChartSeries { Title = "S1", ItemsSource = series1Items, LineBrush = Brushes.Red },
            ],
        };

        var window = new Window
        {
            Width = 360,
            Height = 200,
            Content = chart,
        };

        try
        {
            window.Show();
            Assert.Equal(4, chart.CurrentChartItems.Count);
            Assert.Equal((1, 0), (s0p0.SubscribeCount, s0p0.UnsubscribeCount));
            Assert.Equal((1, 0), (s1p0.SubscribeCount, s1p0.UnsubscribeCount));

            // Append to series 0 incrementally -> series 1 and existing series 0 items untouched.
            var s0p2 = new TrackingChartPoint("M3", 35);
            series0Items.Add(s0p2);
            Assert.Equal(5, chart.CurrentChartItems.Count);
            Assert.Equal((1, 0), (s0p0.SubscribeCount, s0p0.UnsubscribeCount));
            Assert.Equal((1, 0), (s0p1.SubscribeCount, s0p1.UnsubscribeCount));
            Assert.Equal((1, 0), (s0p2.SubscribeCount, s0p2.UnsubscribeCount));
            Assert.Equal((1, 0), (s1p0.SubscribeCount, s1p0.UnsubscribeCount));
            Assert.Equal((1, 0), (s1p1.SubscribeCount, s1p1.UnsubscribeCount));

            // Replace in series 1 incrementally -> only s1p0 unsubscribed.
            var s1p0New = new TrackingChartPoint("M1", 18);
            series1Items[0] = s1p0New;
            Assert.Equal(5, chart.CurrentChartItems.Count);
            Assert.Equal((1, 1), (s1p0.SubscribeCount, s1p0.UnsubscribeCount));
            Assert.Equal((1, 0), (s1p0New.SubscribeCount, s1p0New.UnsubscribeCount));
            Assert.Equal((1, 0), (s0p0.SubscribeCount, s0p0.UnsubscribeCount));
            Assert.Equal((1, 0), (s1p1.SubscribeCount, s1p1.UnsubscribeCount));

            // Remove trailing item from series 0 incrementally.
            series0Items.RemoveAt(2);
            Assert.Equal(4, chart.CurrentChartItems.Count);
            Assert.Equal((1, 1), (s0p2.SubscribeCount, s0p2.UnsubscribeCount));
            Assert.Equal((1, 0), (s0p0.SubscribeCount, s0p0.UnsubscribeCount));
            Assert.Equal((1, 0), (s0p1.SubscribeCount, s0p1.UnsubscribeCount));
        }
        finally
        {
            window.Close();
        }

        // Large dataset zoomed into narrow viewport renders X-axis labels cleanly via viewport-bounded label cache.
        const int total = 5000;
        double[] values = new double[total];
        string[] labels = new string[total];
        for (int i = 0; i < total; i++)
        {
            values[i] = 40 + (Math.Sin(i * 0.05) * 30);
            labels[i] = $"P{i}";
        }

        var zoomedChart = new LineChart
        {
            Width = 400,
            Height = 200,
            IsAnimationEnabled = false,
            UpdateThrottleInterval = TimeSpan.Zero,
            ShowXAxis = true,
            ShowYAxis = true,
            Values = values,
            XAxisLabelsSource = labels,
            ZoomStartRatio = 0.50,
            ZoomEndRatio = 0.51,
        };

        byte[] zoomedPixels = RenderToBitmap(zoomedChart, 400, 200);
        Assert.True(CountVisiblePixels(zoomedPixels) > 500);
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

    private sealed class TrackingChartPoint(string label, double value) : IChartDataPoint, INotifyPropertyChanged
    {
        private double _value = value;
        private PropertyChangedEventHandler? _propertyChanged;

        public int SubscribeCount { get; private set; }

        public int UnsubscribeCount { get; private set; }

        public object? Key => label;

        public string? Label => label;

        public double Value
        {
            get => _value;
            set
            {
                if (_value.Equals(value))
                {
                    return;
                }

                _value = value;
                _propertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Value)));
            }
        }

        public IBrush? Brush => null;

        public string? ToolTip => null;

        public event PropertyChangedEventHandler? PropertyChanged
        {
            add
            {
                SubscribeCount++;
                _propertyChanged += value;
            }
            remove
            {
                UnsubscribeCount++;
                _propertyChanged -= value;
            }
        }
    }
}
