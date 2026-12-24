using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Aviora.Controls.Tests;

public class DialGaugeTests
{
    [Fact]
    public void DialGauge_has_consistent_range_and_tick_defaults()
    {
        var gauge = new DialGauge();

        Assert.Equal(0, gauge.Minimum);
        Assert.Equal(100, gauge.Maximum);
        Assert.Equal(0, gauge.Value);
        Assert.True(gauge.ShowTicks);
        Assert.Equal(20, gauge.TickCount);
        Assert.True(gauge.ShowTickLabels);
        Assert.Equal(5, gauge.TickLabelInterval);
        Assert.Equal("0.##", gauge.TickLabelFormat);
        Assert.Null(gauge.TickLabelFormatter);
        Assert.Equal(11, gauge.TickLabelFontSize);
        Assert.Equal(DialGaugeTickColorMode.Uniform, gauge.TickColorMode);
        Assert.Null(gauge.Transitions);
    }

    [Fact]
    public void Transitions_can_be_configured_by_the_consumer()
    {
        var transitions = new Transitions
        {
            new DoubleTransition
            {
                Property = DialGauge.ValueProperty,
                Duration = TimeSpan.FromMilliseconds(650),
            },
            new BrushTransition
            {
                Property = DialGauge.NeedleBrushProperty,
                Duration = TimeSpan.FromMilliseconds(450),
            },
        };
        var gauge = new DialGauge { Transitions = transitions };

        Assert.Same(transitions, gauge.Transitions);
        Assert.Equal(
            TimeSpan.FromMilliseconds(650),
            Assert.Single(transitions.OfType<DoubleTransition>()).Duration);
        Assert.Equal(
            TimeSpan.FromMilliseconds(450),
            Assert.Single(transitions.OfType<BrushTransition>()).Duration);
    }

    [Fact]
    public void Brushes_accept_standard_Avalonia_brushes()
    {
        var brush = new LinearGradientBrush
        {
            GradientStops =
            [
                new GradientStop(Colors.Blue, 0),
                new GradientStop(Colors.Red, 1),
            ],
        };
        var gauge = new DialGauge
        {
            TickBrush = brush,
            NeedleBrush = brush,
            PivotBrush = brush,
        };

        Assert.Same(brush, gauge.TickBrush);
        Assert.Same(brush, gauge.NeedleBrush);
        Assert.Same(brush, gauge.PivotBrush);
    }

    [AvaloniaFact]
    public void Theme_provides_the_shared_palette_and_allows_local_overrides()
    {
        var inherited = new DialGauge();
        var customBrush = Brushes.Magenta;
        var local = new DialGauge { TickBrush = customBrush };
        var window = new Window
        {
            Content = new StackPanel { Children = { inherited, local } },
        };

        try
        {
            window.Show();
            Application application = Assert.IsAssignableFrom<Application>(Application.Current);

            Assert.Same(application.FindResource("AvioraAccentBrush"), inherited.TickBrush);
            Assert.Same(application.FindResource("AvioraAccentStrongBrush"), inherited.NeedleBrush);
            Assert.Same(application.FindResource("AvioraWarningBrush"), inherited.MediumRangeBrush);
            Assert.Same(application.FindResource("AvioraDangerBrush"), inherited.HighRangeBrush);
            Assert.Same(customBrush, local.TickBrush);
        }
        finally
        {
            window.Close();
        }
    }

    [Fact]
    public void Tick_labels_support_format_strings_and_custom_formatters()
    {
        var gauge = new DialGauge { TickLabelFormat = "0.0" };

        Assert.Equal(12.34.ToString("0.0"), gauge.FormatTickLabel(12.34));

        gauge.TickLabelFormatter = value => $"Level {value:0}";

        Assert.Equal("Level 12", gauge.FormatTickLabel(12.34));
    }

    [Theory]
    [InlineData(0, 20, 5, true)]
    [InlineData(5, 20, 5, true)]
    [InlineData(20, 20, 5, true)]
    [InlineData(3, 20, 5, false)]
    public void Tick_label_interval_keeps_endpoints_visible(
        int index,
        int tickCount,
        int interval,
        bool expected)
    {
        Assert.Equal(expected, DialGauge.ShouldDrawTickLabel(index, tickCount, interval));
    }

    [Theory]
    [InlineData(50, 0, 100, 0.5)]
    [InlineData(-10, 0, 100, 0)]
    [InlineData(120, 0, 100, 1)]
    [InlineData(50, 100, 100, 0)]
    public void Value_is_normalized_to_the_configured_range(
        double value,
        double minimum,
        double maximum,
        double expected)
    {
        Assert.Equal(expected, DialGauge.NormalizeValue(value, minimum, maximum));
    }

    [AvaloniaFact]
    public void DialGauge_renders_non_transparent_pixels()
    {
        const int width = 300;
        const int height = 220;
        var gauge = new DialGauge
        {
            Value = 64,
            TickColorMode = DialGaugeTickColorMode.Range,
        };
        gauge.Measure(new Size(width, height));
        gauge.Arrange(new Rect(0, 0, width, height));

        using var target = new RenderTargetBitmap(new PixelSize(width, height));
        target.Render(gauge);
        using var pixels = new WriteableBitmap(
            new PixelSize(width, height),
            new Vector(96, 96),
            PixelFormat.Bgra8888,
            AlphaFormat.Unpremul);
        using ILockedFramebuffer framebuffer = pixels.Lock();
        target.CopyPixels(framebuffer);

        var buffer = new byte[framebuffer.RowBytes * framebuffer.Size.Height];
        Marshal.Copy(framebuffer.Address, buffer, 0, buffer.Length);
        int visiblePixels = 0;
        for (int index = 3; index < buffer.Length; index += 4)
        {
            if (buffer[index] != 0)
            {
                visiblePixels++;
            }
        }

        Assert.True(visiblePixels > 500, $"Expected a rendered dial gauge, but found {visiblePixels} visible pixels.");
    }

    [AvaloniaFact]
    public void Value_updates_redraw_needle_across_frames_with_cached_scale()
    {
        const int width = 240;
        const int height = 180;
        var gauge = new DialGauge
        {
            Minimum = 0,
            Maximum = 100,
            Value = 10,
            TickColorMode = DialGaugeTickColorMode.Range,
            NeedleBrush = Brushes.Red,
            PivotBrush = Brushes.Black,
            TickBrush = Brushes.Gray,
        };
        gauge.Measure(new Size(width, height));
        gauge.Arrange(new Rect(0, 0, width, height));

        byte[] RenderPixels()
        {
            using var target = new RenderTargetBitmap(new PixelSize(width, height));
            target.Render(gauge);
            using var wb = new WriteableBitmap(
                new PixelSize(width, height),
                new Vector(96, 96),
                PixelFormat.Bgra8888,
                AlphaFormat.Unpremul);
            using ILockedFramebuffer fb = wb.Lock();
            target.CopyPixels(fb);
            var bytes = new byte[fb.RowBytes * fb.Size.Height];
            Marshal.Copy(fb.Address, bytes, 0, bytes.Length);
            return bytes;
        }

        byte[] at10 = RenderPixels();
        gauge.Value = 90;
        byte[] at90 = RenderPixels();

        Assert.False(at10.SequenceEqual(at90));
    }

    private sealed class HookTrackingDialGauge : DialGauge
    {
        public bool ScaleDrawn { get; private set; }
        public bool NeedleDrawn { get; private set; }
        public bool PivotDrawn { get; private set; }

        public static Point TestPointOnCircle(double cx, double cy, double r, double angleDegrees) =>
            PointOnCircle(cx, cy, r, angleDegrees);

        protected override void DrawScale(DrawingContext context, double centerX, double centerY, double radius, int tickCount)
        {
            ScaleDrawn = true;
            base.DrawScale(context, centerX, centerY, radius, tickCount);
        }

        protected override void DrawNeedle(DrawingContext context, double centerX, double centerY, double radius)
        {
            NeedleDrawn = true;
            base.DrawNeedle(context, centerX, centerY, radius);
        }

        protected override void DrawPivot(DrawingContext context, double centerX, double centerY, double radius)
        {
            PivotDrawn = true;
            base.DrawPivot(context, centerX, centerY, radius);
        }
    }

    [AvaloniaFact]
    public void DialGauge_inherits_RangeBase_supports_zones_custom_angles_content_and_virtual_hooks()
    {
        var gauge = new HookTrackingDialGauge
        {
            Minimum = 0,
            Maximum = 100,
            Value = 65,
            StartAngle = 150,
            SweepAngle = 240,
            ActiveArcBrush = Brushes.Teal,
            Content = new TextBlock { Text = "65%" },
        };
        gauge.Zones.Add(new GaugeZone { From = 0, To = 50, Brush = Brushes.Green, Thickness = 5 });
        gauge.Zones.Add(new GaugeZone { From = 50, To = 100, Brush = Brushes.Red, Thickness = 5, Opacity = 0.8 });

        Assert.IsAssignableFrom<Avalonia.Controls.Primitives.RangeBase>(gauge);
        bool valueChangedFired = false;
        gauge.ValueChanged += (_, _) => valueChangedFired = true;
        gauge.Value = 75;
        Assert.True(valueChangedFired);

        var window = new Window { Width = 280, Height = 220, Content = gauge };
        try
        {
            window.Show();
            using var target = new RenderTargetBitmap(new PixelSize(240, 180));
            target.Render(gauge);
            Assert.True(gauge.ScaleDrawn);
            Assert.True(gauge.NeedleDrawn);
            Assert.True(gauge.PivotDrawn);
        }
        finally
        {
            window.Close();
        }
    }

    [Fact]
    public void GaugeBase_Value_binding_defaults_to_OneWay_and_preserves_RangeBase_coercion()
    {
        var gauge = new DialGauge { Minimum = 0, Maximum = 100, Value = 180 };
        var angleGauge = new AngleGauge();
        Assert.Equal(100, gauge.Value);
        Assert.Equal(BindingMode.OneWay, RangeBase.ValueProperty.GetMetadata(typeof(DialGauge)).DefaultBindingMode);
        Assert.Equal(BindingMode.OneWay, RangeBase.ValueProperty.GetMetadata(typeof(AngleGauge)).DefaultBindingMode);

        // Unified standard screen-degree coordinate defaults (0° = 3 o'clock, clockwise; matches ProgressRing).
        Assert.Equal(165.0, gauge.StartAngle);
        Assert.Equal(210.0, gauge.SweepAngle);
        Assert.Equal(180.0, angleGauge.StartAngle);
        Assert.Equal(180.0, angleGauge.SweepAngle);

        // Verify PointOnCircle matches standard screen coordinates at cardinal angles.
        Point right = HookTrackingDialGauge.TestPointOnCircle(100, 100, 50, 0);
        Point bottom = HookTrackingDialGauge.TestPointOnCircle(100, 100, 50, 90);
        Point left = HookTrackingDialGauge.TestPointOnCircle(100, 100, 50, 180);
        Point top = HookTrackingDialGauge.TestPointOnCircle(100, 100, 50, -90);
        Assert.InRange(right.X, 149.9, 150.1);
        Assert.InRange(right.Y, 99.9, 100.1);
        Assert.InRange(bottom.X, 99.9, 100.1);
        Assert.InRange(bottom.Y, 149.9, 150.1);
        Assert.InRange(left.X, 49.9, 50.1);
        Assert.InRange(left.Y, 99.9, 100.1);
        Assert.InRange(top.X, 99.9, 100.1);
        Assert.InRange(top.Y, 49.9, 50.1);
    }

    [AvaloniaFact]
    public void Zone_and_ActiveArc_caches_survive_repeated_Value_updates_and_invalidate_on_zone_change()
    {
        var zone = new GaugeZone { From = 0, To = 60, Brush = Brushes.Green, Thickness = 5 };
        var gauge = new DialGauge
        {
            Width = 240,
            Height = 180,
            Minimum = 0,
            Maximum = 100,
            Value = 25,
            ActiveArcBrush = Brushes.Teal,
            ActiveArcThickness = 4,
        };
        gauge.Zones.Add(zone);
        gauge.Zones.Add(new GaugeZone { From = 60, To = 100, Brush = Brushes.Red, Thickness = 5, Opacity = 0.8 });

        gauge.Measure(new Size(240, 180));
        gauge.Arrange(new Rect(0, 0, 240, 180));

        using var target = new RenderTargetBitmap(new PixelSize(240, 180));
        target.Render(gauge);
        Assert.Equal(1, gauge.ZoneCacheBuildCount);
        Assert.Equal(1, gauge.ActiveArcPenBuildCount);

        // Changing Value repeatedly must NOT rebuild zone geometry/pens or ActiveArc pen.
        for (int v = 30; v <= 90; v += 15)
        {
            gauge.Value = v;
            target.Render(gauge);
        }

        Assert.Equal(1, gauge.ZoneCacheBuildCount);
        Assert.Equal(1, gauge.ActiveArcPenBuildCount);

        // Mutating a GaugeZone invalidates and rebuilds the zone cache cleanly.
        zone.To = 70;
        target.Render(gauge);
        Assert.Equal(2, gauge.ZoneCacheBuildCount);

        // Changing ActiveArcBrush rebuilds the ActiveArc pen once.
        gauge.ActiveArcBrush = Brushes.Orange;
        target.Render(gauge);
        Assert.Equal(2, gauge.ActiveArcPenBuildCount);
    }
}
