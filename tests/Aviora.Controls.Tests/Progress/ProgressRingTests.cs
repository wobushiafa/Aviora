using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Aviora.Controls.Tests;

public class ProgressRingTests
{
    [Fact]
    public void Start_angle_defaults_to_top()
    {
        var progress = new ProgressRing();
        Assert.Equal(-90, progress.StartAngle);
    }

    [Fact]
    public void Progress_ring_has_usable_defaults()
    {
        var progress = new ProgressRing();
        Assert.Equal(0, progress.Minimum);
        Assert.Equal(100, progress.Maximum);
        Assert.Equal(0, progress.Value);
        Assert.Equal(4, progress.StrokeThickness);
        Assert.False(progress.IsIndeterminate);
    }

    [AvaloniaFact]
    public void Determinate_progress_renders_visible_pixels()
    {
        var progress = new ProgressRing
        {
            Width = 48, Height = 48, Value = 65,
            IndicatorBrush = Brushes.Magenta, TrackBrush = Brushes.Lime,
        };
        progress.Measure(new Size(48, 48));
        progress.Arrange(new Rect(0, 0, 48, 48));
        Assert.True(CountVisiblePixels(progress) > 50);
    }

    [AvaloniaFact]
    public void Start_angle_changes_determinate_arc_origin()
    {
        var progress = new ProgressRing
        {
            Width = 48,
            Height = 48,
            Value = 10,
            StartAngle = 0,
            IndicatorBrush = Brushes.Magenta,
            TrackBrush = null,
        };
        progress.Measure(new Size(48, 48));
        progress.Arrange(new Rect(0, 0, 48, 48));

        Assert.True(GetAlpha(progress, 46, 24) > 0);
        Assert.Equal(0, GetAlpha(progress, 24, 2));
    }

    [AvaloniaFact]
    public void Indeterminate_progress_renders_visible_pixels()
    {
        var progress = new ProgressRing
        {
            Width = 48, Height = 48, IsIndeterminate = true,
            IndicatorBrush = Brushes.Magenta, TrackBrush = Brushes.Lime,
        };
        progress.Measure(new Size(48, 48));
        progress.Arrange(new Rect(0, 0, 48, 48));
        Assert.True(CountVisiblePixels(progress) > 50);
    }

    [AvaloniaFact]
    public void Near_full_progress_still_renders_complete_ring_and_rejects_infinite_stroke()
    {
        var progress = new ProgressRing
        {
            Width = 48,
            Height = 48,
            Minimum = 0,
            Maximum = 100,
            Value = 99.995,
            IndicatorBrush = Brushes.Magenta,
            TrackBrush = null,
        };
        progress.Measure(new Size(48, 48));
        progress.Arrange(new Rect(0, 0, 48, 48));

        Assert.True(CountVisiblePixels(progress) > 100);
        Assert.Throws<ArgumentException>(() => progress.StrokeThickness = double.PositiveInfinity);
    }

    [AvaloniaFact]
    public void ProgressRing_updates_pseudo_classes_and_supports_counterclockwise_linecap_track_thickness_and_content()
    {
        var progress = new ProgressRing
        {
            Minimum = 0,
            Maximum = 100,
            Value = 40,
            LineCap = PenLineCap.Flat,
            SweepDirection = SweepDirection.CounterClockwise,
            TrackThickness = 2,
            StrokeThickness = 6,
            Content = new TextBlock { Text = "40%" },
            IndicatorBrush = Brushes.Magenta,
            TrackBrush = Brushes.Gray,
        };

        Assert.Contains(":determinate", progress.Classes);
        Assert.DoesNotContain(":indeterminate", progress.Classes);
        Assert.DoesNotContain(":completed", progress.Classes);

        progress.Value = 100;
        Assert.Contains(":completed", progress.Classes);

        progress.IsIndeterminate = true;
        Assert.Contains(":indeterminate", progress.Classes);
        Assert.DoesNotContain(":determinate", progress.Classes);
        Assert.DoesNotContain(":completed", progress.Classes);

        progress.IsIndeterminate = false;
        progress.Value = 25;
        progress.Measure(new Size(48, 48));
        progress.Arrange(new Rect(0, 0, 48, 48));
        Assert.True(CountVisiblePixels(progress) > 30);
    }

    private static int CountVisiblePixels(Control control)
    {
        const int size = 48;
        using var target = new RenderTargetBitmap(new PixelSize(size, size));
        target.Render(control);
        using var pixels = new WriteableBitmap(
            new PixelSize(size, size), new Vector(96, 96),
            PixelFormat.Bgra8888, AlphaFormat.Unpremul);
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

        return visiblePixels;
    }

    private static byte GetAlpha(Control control, int x, int y)
    {
        const int size = 48;
        using var target = new RenderTargetBitmap(new PixelSize(size, size));
        target.Render(control);
        using var pixels = new WriteableBitmap(
            new PixelSize(size, size), new Vector(96, 96),
            PixelFormat.Bgra8888, AlphaFormat.Unpremul);
        using ILockedFramebuffer framebuffer = pixels.Lock();
        target.CopyPixels(framebuffer);

        var buffer = new byte[framebuffer.RowBytes * framebuffer.Size.Height];
        Marshal.Copy(framebuffer.Address, buffer, 0, buffer.Length);
        return buffer[(y * framebuffer.RowBytes) + (x * 4) + 3];
    }

    [Fact]
    public void ProgressRing_Value_binding_defaults_to_OneWay_and_preserves_RangeBase_coercion()
    {
        var ring = new ProgressRing { Minimum = 0, Maximum = 100, Value = 150 };
        Assert.Equal(100, ring.Value);
        Assert.Equal(BindingMode.OneWay, RangeBase.ValueProperty.GetMetadata(typeof(ProgressRing)).DefaultBindingMode);
    }

    [AvaloniaFact]
    public void Indeterminate_ProgressRing_pauses_when_scrolled_offscreen_and_resumes_in_viewport()
    {
        var ring = new ProgressRing { Width = 44, Height = 44, IsIndeterminate = true };
        var scroller = new ScrollViewer
        {
            Height = 120,
            Template = new Avalonia.Controls.Templates.FuncControlTemplate<ScrollViewer>((_, scope) =>
            {
                var presenter = new Avalonia.Controls.Presenters.ScrollContentPresenter
                {
                    Name = "PART_ContentPresenter",
                    CanVerticallyScroll = true,
                };
                presenter.Bind(
                    Avalonia.Controls.Presenters.ContentPresenter.ContentProperty,
                    new Avalonia.Data.TemplateBinding(ContentControl.ContentProperty));
                scope.Register("PART_ContentPresenter", presenter);
                return presenter;
            }),
            Content = new StackPanel
            {
                Children =
                {
                    ring,
                    new Border { Height = 800 },
                },
            },
        };
        var window = new Window { Width = 200, Height = 140, Content = scroller };

        try
        {
            window.Show();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.True(ring.IsAnimationFramePending);

            scroller.Offset = new Vector(0, 500);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.False(ring.IsAnimationFramePending);

            scroller.Offset = new Vector(0, 0);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.True(ring.IsAnimationFramePending);
        }
        finally
        {
            window.Close();
        }
    }
}
