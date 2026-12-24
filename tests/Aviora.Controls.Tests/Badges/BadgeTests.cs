using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Shapes;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;

namespace Aviora.Controls.Tests;

public class BadgeTests
{
    [Fact]
    public void Badge_has_safe_defaults_and_validates_bounds()
    {
        var badge = new Badge();

        Assert.Null(badge.Value);
        Assert.Null(badge.Max);
        Assert.False(badge.IsDot);
        Assert.True(badge.Show);
        Assert.False(badge.ShowZero);
        Assert.Equal(BadgeType.Default, badge.Type);
        Assert.False(badge.IsProcessing);
        Assert.Equal(BadgePlacement.TopRight, badge.Placement);
        Assert.Equal(default, badge.Offset);
        Assert.Equal(18, badge.BadgeMinHeight);
        Assert.Equal(8, badge.DotSize);
        Assert.True(badge.IsAnimationEnabled);
        Assert.True(badge.IsStandalone);
        Assert.False(badge.IsBadgeVisible);
        Assert.Equal(string.Empty, badge.DisplayText);

        Assert.Throws<ArgumentException>(() => badge.Max = -1);
        Assert.Throws<ArgumentException>(() => badge.DotSize = 0);
        Assert.Throws<ArgumentException>(() => badge.DotSize = -4);
        Assert.Throws<ArgumentException>(() => badge.BadgeMinHeight = 0);
        Assert.Throws<ArgumentException>(() => badge.BadgeMinHeight = double.NaN);
    }

    [Fact]
    public void Value_overflow_ShowZero_Show_and_IsDot_rules_compute_DisplayText_and_IsBadgeVisible()
    {
        var badge = new Badge { Value = 0 };

        // Numeric zero is hidden by default until ShowZero=true.
        Assert.False(badge.IsBadgeVisible);
        Assert.Equal("0", badge.DisplayText);
        Assert.Contains(":badge-hidden", badge.Classes);

        badge.ShowZero = true;
        Assert.True(badge.IsBadgeVisible);
        Assert.Equal("0", badge.DisplayText);
        Assert.Contains(":single-char", badge.Classes);
        Assert.Contains(":badge-visible", badge.Classes);

        // XAML string "0" behaves consistently with numeric 0.
        badge.ShowZero = false;
        badge.Value = "0";
        Assert.False(badge.IsBadgeVisible);
        badge.ShowZero = true;
        Assert.True(badge.IsBadgeVisible);

        // Max overflow works for both CLR numeric values and XAML string integers.
        badge.Max = 99;
        badge.Value = 100;
        Assert.True(badge.IsBadgeVisible);
        Assert.Equal("99+", badge.DisplayText);
        Assert.DoesNotContain(":single-char", badge.Classes);

        badge.Value = "120";
        Assert.Equal("99+", badge.DisplayText);

        badge.Value = 99;
        Assert.Equal("99", badge.DisplayText);

        // Non-numeric text & leading-zero codes are preserved.
        badge.Value = "NEW";
        Assert.True(badge.IsBadgeVisible);
        Assert.Equal("NEW", badge.DisplayText);

        badge.Value = "007";
        Assert.True(badge.IsBadgeVisible);
        Assert.Equal("007", badge.DisplayText);

        // Empty string hides badge unless IsDot=true.
        badge.Value = string.Empty;
        Assert.False(badge.IsBadgeVisible);

        badge.IsDot = true;
        Assert.True(badge.IsBadgeVisible);
        Assert.Contains(":dot", badge.Classes);

        // Show=false always hides indicator even in dot mode.
        badge.Show = false;
        Assert.False(badge.IsBadgeVisible);
    }

    [AvaloniaFact]
    public void Wrapped_mode_preserves_target_footprint_and_anchors_all_four_placements_with_offset()
    {
        var target = new Border { Width = 60, Height = 40, Background = Brushes.SlateGray };
        var badge = new Badge
        {
            Value = 9,
            Placement = BadgePlacement.TopRight,
            Offset = new Point(4, -2),
            Content = target,
        };

        var host = new Canvas { Width = 240, Height = 180 };
        Canvas.SetLeft(badge, 60);
        Canvas.SetTop(badge, 50);
        host.Children.Add(badge);

        Window window = new() { Width = 240, Height = 180, Content = host };
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            Assert.False(badge.IsStandalone);
            Assert.DoesNotContain(":standalone", badge.Classes);
            // Layout footprint equals wrapped target exactly (overflow badge does not inflate parent layout).
            Assert.Equal(new Size(60, 40), badge.Bounds.Size);

            Control container = badge.GetTemplateDescendants()
                .OfType<Control>()
                .Single(c => c.Name == Badge.BadgeContainerPartName);

            double halfW = container.Bounds.Width * 0.5;
            double halfH = container.Bounds.Height * 0.5;
            Assert.InRange(container.Bounds.X, 60 - halfW + 4 - 1.0, 60 - halfW + 4 + 1.0);
            Assert.InRange(container.Bounds.Y, 0 - halfH - 2 - 1.0, 0 - halfH - 2 + 1.0);

            badge.Placement = BadgePlacement.TopLeft;
            Dispatcher.UIThread.RunJobs();
            Assert.InRange(container.Bounds.X, 0 - halfW + 4 - 1.0, 0 - halfW + 4 + 1.0);
            Assert.InRange(container.Bounds.Y, 0 - halfH - 2 - 1.0, 0 - halfH - 2 + 1.0);

            badge.Placement = BadgePlacement.BottomRight;
            Dispatcher.UIThread.RunJobs();
            Assert.InRange(container.Bounds.X, 60 - halfW + 4 - 1.0, 60 - halfW + 4 + 1.0);
            Assert.InRange(container.Bounds.Y, 40 - halfH - 2 - 1.0, 40 - halfH - 2 + 1.0);

            badge.Placement = BadgePlacement.BottomLeft;
            Dispatcher.UIThread.RunJobs();
            Assert.InRange(container.Bounds.X, 0 - halfW + 4 - 1.0, 0 - halfW + 4 + 1.0);
            Assert.InRange(container.Bounds.Y, 40 - halfH - 2 - 1.0, 40 - halfH - 2 + 1.0);

            // Switching to standalone sizes directly to badge pill, and collapses when hidden.
            badge.Content = null;
            Dispatcher.UIThread.RunJobs();
            Assert.True(badge.IsStandalone);
            Assert.Contains(":standalone", badge.Classes);
            Assert.True(badge.Bounds.Width >= 18 && badge.Bounds.Height >= 18);

            badge.Show = false;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(new Size(0, 0), badge.Bounds.Size);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Dot_mode_and_custom_Value_control_and_ValueTemplate_switch_template_parts_cleanly()
    {
        var icon = new Ellipse { Width = 10, Height = 10, Fill = Brushes.White };
        var badge = new Badge
        {
            Value = icon,
            DotSize = 12,
        };

        Window window = new() { Width = 200, Height = 120, Content = badge };
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            Border border = badge.GetTemplateDescendants()
                .OfType<Border>()
                .Single(b => b.Name == Badge.BadgeBorderPartName);
            TextBlock valueText = badge.GetTemplateDescendants()
                .OfType<TextBlock>()
                .Single(t => t.Name == Badge.ValueTextPartName);
            ContentPresenter valuePresenter = badge.GetTemplateDescendants()
                .OfType<ContentPresenter>()
                .Single(p => p.Name == Badge.ValuePresenterPartName);
            BadgeWave wave = badge.GetTemplateDescendants()
                .OfType<BadgeWave>()
                .Single(w => w.Name == Badge.ProcessingWavePartName);

            // Custom control Value uses PART_ValuePresenter.
            Assert.Contains(":custom-value", badge.Classes);
            Assert.True(valuePresenter.IsVisible);
            Assert.False(valueText.IsVisible);

            // Switching to ValueTemplate with string Value also uses PART_ValuePresenter.
            badge.Value = "Tag";
            badge.ValueTemplate = new FuncDataTemplate<object?>((val, _) => new TextBlock { Text = $"[{val}]" });
            Dispatcher.UIThread.RunJobs();
            Assert.Contains(":custom-value", badge.Classes);
            Assert.True(valuePresenter.IsVisible);

            // Switching to dot mode hides text/presenter and applies DotSize to border + wave radius.
            badge.IsDot = true;
            Dispatcher.UIThread.RunJobs();
            Assert.False(valueText.IsVisible);
            Assert.False(valuePresenter.IsVisible);
            Assert.Equal(12, border.Width);
            Assert.Equal(12, border.Height);
            Assert.Equal(new CornerRadius(6), border.CornerRadius);
            Assert.Equal(new CornerRadius(6), wave.CornerRadius);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Semantic_types_custom_BadgeBackground_processing_wave_and_rendered_pixels_work_without_FluentTheme()
    {
        var successBadge = new Badge
        {
            Value = 42,
            Type = BadgeType.Success,
            IsProcessing = true,
            Margin = new Thickness(24),
        };
        var customBadge = new Badge
        {
            Value = "NEW",
            BadgeBackground = new SolidColorBrush(Color.Parse("#2563EB")),
            Margin = new Thickness(24),
        };

        var panel = new StackPanel
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal,
            Children = { successBadge, customBadge },
        };

        Window window = new()
        {
            Width = 320,
            Height = 140,
            Background = Brushes.White,
            Content = panel,
        };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();

            Assert.Contains(":success", successBadge.Classes);
            Assert.Contains(":processing", successBadge.Classes);

            BadgeWave wave = successBadge.GetTemplateDescendants()
                .OfType<BadgeWave>()
                .Single(w => w.Name == Badge.ProcessingWavePartName);
            Assert.True(wave.IsActive);

            // Incrementing numeric value exercises roll transition cleanly without breaking rendering.
            successBadge.Value = 43;
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Assert.Equal("43", successBadge.DisplayText);

            using WriteableBitmap? bmp = window.CaptureRenderedFrame();
            Assert.NotNull(bmp);
            (int greenPixels, int bluePixels) = CountGreenAndBluePixels(bmp!);
            Assert.True(greenPixels > 120, $"Expected visible Success badge green pixels, found {greenPixels}");
            Assert.True(bluePixels > 120, $"Expected visible custom blue badge pixels, found {bluePixels}");

            // Disabling IsProcessing stops wave cleanly.
            successBadge.IsProcessing = false;
            Dispatcher.UIThread.RunJobs();
            Assert.False(wave.IsActive);
            Assert.DoesNotContain(":processing", successBadge.Classes);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Processing_wave_pauses_when_ancestor_hidden_or_scrolled_offscreen_and_resumes_in_viewport()
    {
        var badge = new Badge
        {
            IsDot = true,
            IsProcessing = true,
            Type = BadgeType.Success,
            Margin = new Thickness(16),
        };
        var container = new Border { Child = badge };
        var content = new StackPanel
        {
            Children =
            {
                container,
                new Border { Height = 900 },
            },
        };
        var scroller = new ScrollViewer
        {
            Height = 140,
            Template = new FuncControlTemplate<ScrollViewer>((_, scope) =>
            {
                var presenter = new ScrollContentPresenter
                {
                    Name = "PART_ContentPresenter",
                    CanVerticallyScroll = true,
                };
                presenter.Bind(ContentPresenter.ContentProperty, new Avalonia.Data.TemplateBinding(ContentControl.ContentProperty));
                scope.Register("PART_ContentPresenter", presenter);
                return presenter;
            }),
            Content = content,
        };
        Window window = new() { Width = 240, Height = 160, Content = scroller };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            BadgeWave wave = badge.GetTemplateDescendants()
                .OfType<BadgeWave>()
                .Single(w => w.Name == Badge.ProcessingWavePartName);

            Assert.True(wave.IsActive);
            Assert.True(wave.IsAnimationFramePending);

            // Scroll badge completely offscreen -> animation pauses automatically.
            scroller.Offset = new Vector(0, 600);
            Dispatcher.UIThread.RunJobs();
            Assert.False(wave.IsAnimationFramePending);

            // Scroll back into viewport -> animation resumes automatically.
            scroller.Offset = new Vector(0, 0);
            Dispatcher.UIThread.RunJobs();
            Assert.True(wave.IsAnimationFramePending);

            // Hide ancestor container -> next animation tick observes IsEffectivelyVisible == false and stops scheduling.
            container.IsVisible = false;
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
            Assert.False(wave.IsAnimationFramePending);

            container.IsVisible = true;
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
            Assert.True(wave.IsAnimationFramePending);
        }
        finally
        {
            window.Close();
        }
    }

    private static (int GreenPixels, int BluePixels) CountGreenAndBluePixels(WriteableBitmap bitmap)
    {
        using ILockedFramebuffer fb = bitmap.Lock();
        byte[] row = new byte[fb.RowBytes];
        int green = 0;
        int blue = 0;

        for (int y = 0; y < fb.Size.Height; y++)
        {
            Marshal.Copy(fb.Address + (y * fb.RowBytes), row, 0, row.Length);
            for (int x = 0; x < fb.Size.Width; x++)
            {
                int idx = x * 4;
                byte r = fb.Format == PixelFormats.Rgba8888 ? row[idx] : row[idx + 2];
                byte g = row[idx + 1];
                byte b = fb.Format == PixelFormats.Rgba8888 ? row[idx + 2] : row[idx];
                if (g > r + 25 && g > b + 20)
                {
                    green++;
                }
                else if (b > r + 25 && b > g + 15)
                {
                    blue++;
                }
            }
        }

        return (green, blue);
    }
}
