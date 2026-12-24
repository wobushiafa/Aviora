using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Aviora.Controls.Tests;

public class LoadingTests
{
    [Fact]
    public void Loading_has_usable_defaults()
    {
        var loading = new Loading();

        Assert.Equal(LoadingIndicatorStyle.Ring, loading.IndicatorStyle);
        Assert.True(loading.IsActive);
        Assert.Equal(3, loading.StrokeThickness);
        Assert.Equal(TimeSpan.FromMilliseconds(900), loading.AnimationDuration);
        Assert.Null(loading.Content);
    }

    [Theory]
    [InlineData(LoadingIndicatorStyle.Ring)]
    [InlineData(LoadingIndicatorStyle.Dots)]
    [InlineData(LoadingIndicatorStyle.Pulse)]
    [InlineData(LoadingIndicatorStyle.Bars)]
    [InlineData(LoadingIndicatorStyle.Wave)]
    [InlineData(LoadingIndicatorStyle.Orbit)]
    [InlineData(LoadingIndicatorStyle.DoubleRing)]
    public void Built_in_styles_can_be_selected(LoadingIndicatorStyle style)
    {
        var loading = new Loading { IndicatorStyle = style };

        Assert.Equal(style, loading.IndicatorStyle);
    }

    [Theory]
    [InlineData(0, 70)]
    [InlineData(0.25, 175)]
    [InlineData(0.5, 280)]
    [InlineData(0.75, 175)]
    [InlineData(1, 70)]
    public void Ring_arc_expands_and_contracts_during_each_cycle(double progress, double expectedSweep)
    {
        (double start, double sweep) = Loading.CalculateRingArc(progress);

        Assert.Equal(expectedSweep, sweep, 6);
        Assert.True(double.IsFinite(start));
    }

    [AvaloniaFact]
    public void Ring_arc_is_an_open_unfilled_path()
    {
        StreamGeometry geometry = RingDrawing.CreateArcStreamGeometry(new Point(24, 24), 20, -90, 180);
        var pen = new Pen(Brushes.Black, 4);

        Assert.Equal(24, geometry.Bounds.X, 1);
        Assert.Equal(4, geometry.Bounds.Y, 1);
        Assert.Equal(20, geometry.Bounds.Width, 1);
        Assert.Equal(40, geometry.Bounds.Height, 1);
        Assert.True(geometry.StrokeContains(pen, new Point(44, 24)));
        Assert.False(geometry.StrokeContains(pen, new Point(24, 24)));
        Assert.False(geometry.FillContains(new Point(34, 24)));
    }

    [Fact]
    public void Content_replaces_the_builtin_indicator()
    {
        var customIndicator = new Border { Background = Brushes.Magenta };
        var loading = new Loading { Content = customIndicator };

        Assert.Same(customIndicator, loading.Content);
    }

    [AvaloniaFact]
    public void Theme_uses_palette_resources_and_allows_local_overrides()
    {
        var inherited = new Loading();
        var local = new Loading { IndicatorBrush = Brushes.Orange };
        var window = new Window
        {
            Content = new StackPanel { Children = { inherited, local } },
        };
        window.Resources["AvioraAccentBrush"] = Brushes.Magenta;

        try
        {
            window.Show();

            Assert.Same(Brushes.Magenta, inherited.IndicatorBrush);
            Assert.Same(Brushes.Orange, local.IndicatorBrush);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Every_builtin_style_renders_visible_pixels()
    {
        foreach (LoadingIndicatorStyle style in Enum.GetValues<LoadingIndicatorStyle>())
        {
            var loading = new Loading
            {
                Width = 48,
                Height = 48,
                IndicatorStyle = style,
                IndicatorBrush = Brushes.White,
                TrackBrush = Brushes.Gray,
            };
            loading.Measure(new Size(48, 48));
            loading.Arrange(new Rect(0, 0, 48, 48));

            Assert.True(CountVisiblePixels(loading) > 20, $"Expected {style} to render visible pixels.");
        }
    }

    [AvaloniaFact]
    public void Themed_ring_renders_track_and_active_arc()
    {
        var loading = new Loading
        {
            Width = 48,
            Height = 48,
            IndicatorStyle = LoadingIndicatorStyle.Ring,
            IndicatorBrush = Brushes.Magenta,
            TrackBrush = Brushes.Lime,
            StrokeThickness = 5,
        };
        var window = new Window { Content = loading };

        try
        {
            window.Show();

            (int activePixels, int trackPixels) = CountRingPixels(loading);
            Assert.True(activePixels > 20, $"Expected an active ring arc, but found {activePixels} pixels.");
            Assert.True(trackPixels > 5, $"Expected a visible ring track, but found {trackPixels} pixels.");
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Inactive_indicator_does_not_render_builtin_pixels()
    {
        var loading = new Loading
        {
            Width = 48,
            Height = 48,
            IsActive = false,
        };
        loading.Measure(new Size(48, 48));
        loading.Arrange(new Rect(0, 0, 48, 48));

        Assert.Equal(0, CountVisiblePixels(loading));
    }

    [AvaloniaFact]
    public void DoubleRing_and_Ring_cached_geometries_render_across_repeated_frames()
    {
        foreach (LoadingIndicatorStyle style in new[] { LoadingIndicatorStyle.Ring, LoadingIndicatorStyle.DoubleRing })
        {
            var loading = new Loading
            {
                Width = 48,
                Height = 48,
                IndicatorStyle = style,
                IndicatorBrush = Brushes.White,
                TrackBrush = Brushes.Gray,
            };
            loading.Measure(new Size(48, 48));
            loading.Arrange(new Rect(0, 0, 48, 48));

            int first = CountVisiblePixels(loading);
            int second = CountVisiblePixels(loading);
            Assert.True(first > 20);
            Assert.Equal(first, second);
        }
    }

    [AvaloniaFact]
    public void Zero_size_indicator_renders_no_pixels_and_rejects_infinite_stroke()
    {
        foreach (LoadingIndicatorStyle style in Enum.GetValues<LoadingIndicatorStyle>())
        {
            var loading = new Loading
            {
                Width = 0,
                Height = 0,
                IndicatorStyle = style,
                IndicatorBrush = Brushes.White,
            };
            loading.Measure(new Size(0, 0));
            loading.Arrange(new Rect(0, 0, 0, 0));

            Assert.Equal(0, CountVisiblePixels(loading));
        }

        Assert.Throws<ArgumentException>(() => new Loading { StrokeThickness = double.PositiveInfinity });
    }

    [AvaloniaFact]
    public void Loading_animation_pauses_when_scrolled_offscreen_and_resumes_in_viewport()
    {
        var loading = new Loading { Width = 36, Height = 36, IsActive = true };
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
                    loading,
                    new Border { Height = 800 },
                },
            },
        };
        var window = new Window { Width = 200, Height = 140, Content = scroller };

        try
        {
            window.Show();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.True(loading.IsAnimationFramePending);

            scroller.Offset = new Vector(0, 500);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.False(loading.IsAnimationFramePending);

            scroller.Offset = new Vector(0, 0);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.True(loading.IsAnimationFramePending);
        }
        finally
        {
            window.Close();
        }
    }

    private static int CountVisiblePixels(Control control)
    {
        const int size = 48;
        using var target = new RenderTargetBitmap(new PixelSize(size, size));
        target.Render(control);
        using var pixels = new WriteableBitmap(
            new PixelSize(size, size),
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

        return visiblePixels;
    }

    private static (int Active, int Track) CountRingPixels(Control control)
    {
        const int size = 48;
        using var target = new RenderTargetBitmap(new PixelSize(size, size));
        target.Render(control);
        using var pixels = new WriteableBitmap(
            new PixelSize(size, size),
            new Vector(96, 96),
            PixelFormat.Bgra8888,
            AlphaFormat.Unpremul);
        using ILockedFramebuffer framebuffer = pixels.Lock();
        target.CopyPixels(framebuffer);

        var buffer = new byte[framebuffer.RowBytes * framebuffer.Size.Height];
        Marshal.Copy(framebuffer.Address, buffer, 0, buffer.Length);
        int activePixels = 0;
        int trackPixels = 0;
        for (int index = 0; index < buffer.Length; index += 4)
        {
            byte blue = buffer[index];
            byte green = buffer[index + 1];
            byte red = buffer[index + 2];
            if (red > 180 && blue > 180 && green < 100)
            {
                activePixels++;
            }
            else if (green > 180 && red < 100 && blue < 100)
            {
                trackPixels++;
            }
        }

        return (activePixels, trackPixels);
    }
}
