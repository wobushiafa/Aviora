using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Rendering.Composition;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Aviora.Presentation.Drawers;
using DrawerPlacement = Aviora.Presentation.Drawers.DrawerPlacement;

namespace Aviora.Controls.Tests;

public class DrawerTests
{
    [Fact]
    public void Drawer_has_usable_defaults()
    {
        var drawer = new Drawer();

        Assert.False(drawer.IsOpen);
        Assert.Equal(DrawerPlacement.Right, drawer.Placement);
        Assert.Equal(DrawerDisplayMode.Overlay, drawer.DisplayMode);
        Assert.True(double.IsNaN(drawer.DrawerSize));
        Assert.True(drawer.IsLightDismissEnabled);
        Assert.True(drawer.IsEscapeKeyEnabled);
        Assert.True(drawer.IsOverlayVisible);
        Assert.True(drawer.IsAnimationEnabled);
        Assert.Equal(default, drawer.SurfaceCornerRadius);
        Assert.Equal(default, drawer.SurfaceBoxShadow);
        Assert.Equal(default, drawer.SurfacePadding);
        Assert.Equal(default, drawer.SurfaceMargin);
        Assert.Equal(TimeSpan.FromMilliseconds(260), drawer.PaneAnimationDuration);
        Assert.Equal(TimeSpan.FromMilliseconds(180), drawer.OverlayAnimationDuration);
        Assert.NotNull(drawer.PaneAnimationEasing);
        Assert.NotNull(drawer.OverlayAnimationEasing);
    }

    [AvaloniaFact]
    public async Task Drawer_pane_defaults_to_white_and_can_be_made_transparent()
    {
        var drawer = new Drawer
        {
            IsOpen = true,
            IsAnimationEnabled = false,
            SurfaceBackground = Brushes.Transparent,
            SurfaceBorderBrush = Brushes.Navy,
            SurfaceBorderThickness = new Thickness(2),
            SurfacePadding = new Thickness(12),
            SurfaceMargin = new Thickness(16),
            SurfaceCornerRadius = new CornerRadius(6),
            SurfaceBoxShadow = new BoxShadows(new BoxShadow { Blur = 8 }),
        };
        var window = new Window { Content = drawer };

        try
        {
            window.Show();
            await FlushDispatcherAsync();

            var pane = drawer.GetVisualDescendants()
                .OfType<Border>()
                .Single(control => control.Name == "PART_PaneSurface");
            var presenter = drawer.GetVisualDescendants()
                .OfType<ContentControl>()
                .Single(control => control.Name == "PART_Pane");

            Assert.Equal(Brushes.Transparent, pane.Background);
            Assert.Equal(Brushes.Navy, pane.BorderBrush);
            Assert.Equal(new Thickness(2), pane.BorderThickness);
            Assert.Equal(new CornerRadius(6), pane.CornerRadius);
            Assert.Equal(new BoxShadows(new BoxShadow { Blur = 8 }), pane.BoxShadow);
            Assert.Equal(new Thickness(16), pane.Margin);
            Assert.Equal(new Thickness(12), presenter.Padding);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Drawer_pane_defaults_to_white()
    {
        var drawer = new Drawer { IsOpen = true, IsAnimationEnabled = false };
        var window = new Window { Content = drawer };

        try
        {
            window.Show();
            await FlushDispatcherAsync();

            var pane = drawer.GetVisualDescendants()
                .OfType<Border>()
                .Single(control => control.Name == "PART_PaneSurface");

            var paneBrush = Assert.IsAssignableFrom<ISolidColorBrush>(pane.Background);
            Assert.Equal(Colors.White, paneBrush.Color);
        }
        finally
        {
            window.Close();
        }
    }

    [Fact]
    public void Closing_can_cancel_a_state_change()
    {
        var drawer = new Drawer { IsOpen = true };
        drawer.Closing += (_, args) => args.Cancel = true;

        drawer.IsOpen = false;

        Assert.True(drawer.IsOpen);
    }

    [Fact]
    public void Close_command_returns_its_parameter()
    {
        var drawer = new Drawer { IsOpen = true };
        DrawerClosedEventArgs? closed = null;
        drawer.Closed += (_, args) => closed = args;

        drawer.CloseCommand.Execute("saved");

        Assert.False(drawer.IsOpen);
        Assert.NotNull(closed);
        Assert.Equal(DrawerCloseReason.Command, closed.Reason);
        Assert.Equal("saved", closed.Result);
    }

    [Fact]
    public void Close_command_notifies_when_its_availability_changes()
    {
        var drawer = new Drawer();
        var notifications = 0;
        drawer.CloseCommand.CanExecuteChanged += (_, _) => notifications++;

        Assert.False(drawer.CloseCommand.CanExecute(null));
        drawer.IsOpen = true;

        Assert.True(drawer.CloseCommand.CanExecute(null));
        Assert.Equal(1, notifications);
    }

    [AvaloniaFact]
    public async Task Service_queues_requests_until_a_host_is_attached()
    {
        var service = new DrawerService();
        Task<DrawerResult> first = service.ShowAsync(new DrawerRequest("first"));
        Task<DrawerResult> second = service.ShowAsync(new DrawerRequest("second"));
        var drawer = new Drawer { Service = service, IsAnimationEnabled = false };
        var window = new Window { Content = drawer };

        try
        {
            window.Show();
            await FlushDispatcherAsync();

            Assert.True(drawer.IsOpen);
            Assert.Equal("first", drawer.DrawerContent);
            Assert.False(first.IsCompleted);
            Assert.True(service.Close(result: 42));
            await FlushDispatcherAsync();

            DrawerResult firstResult = await first;
            Assert.Equal(42, firstResult.GetValue<int>());
            Assert.Equal(DrawerCloseReason.Programmatic, firstResult.Reason);
            Assert.True(drawer.IsOpen);
            Assert.Equal("second", drawer.DrawerContent);

            drawer.CloseCommand.Execute("done");
            DrawerResult secondResult = await second;
            Assert.Equal("done", secondResult.GetValue<string>());
            Assert.Equal(DrawerCloseReason.Command, secondResult.Reason);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Session_closes_only_its_own_presentation()
    {
        var service = new DrawerService();
        IDrawerSession? firstSession = null;
        IDrawerSession? secondSession = null;
        Task<DrawerResult> first = service.ShowAsync(DrawerRequest.Create(session =>
        {
            firstSession = session;
            return "first";
        }));
        Task<DrawerResult> second = service.ShowAsync(DrawerRequest.Create(session =>
        {
            secondSession = session;
            return "second";
        }));
        var drawer = new Drawer { Service = service, IsAnimationEnabled = false };
        var window = new Window { Content = drawer };

        try
        {
            window.Show();
            await FlushDispatcherAsync();

            Assert.Equal("first", drawer.DrawerContent);
            Assert.NotNull(firstSession);
            Assert.NotNull(secondSession);
            Assert.True(secondSession.Cancel());
            Assert.True((await second).IsCanceled);
            Assert.True(secondSession.IsClosed);
            Assert.Equal("first", drawer.DrawerContent);
            Assert.False(first.IsCompleted);

            Assert.True(firstSession.Close("done"));
            await FlushDispatcherAsync();

            Assert.Equal("done", (await first).GetValue<string>());
            Assert.True(firstSession.IsClosed);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Drawer_attaches_through_the_host_service_contract()
    {
        var service = new RecordingDrawerHostService();
        var drawer = new Drawer { Service = service };
        var window = new Window { Content = drawer };

        window.Show();
        await FlushDispatcherAsync();

        Assert.Same(drawer, service.AttachedHost);
        Assert.Equal(DrawerHostIds.DefaultId, service.AttachedHostId);

        window.Close();

        Assert.True(service.WasDetached);
    }

    [AvaloniaFact]
    public async Task Request_options_are_restored_after_close()
    {
        var service = new DrawerService();
        var drawer = new Drawer
        {
            Service = service,
            Placement = DrawerPlacement.Left,
            DisplayMode = DrawerDisplayMode.Push,
            DrawerSize = 240,
            IsLightDismissEnabled = false,
            IsAnimationEnabled = true,
            PaneAnimationDuration = TimeSpan.FromMilliseconds(111),
            OverlayAnimationDuration = TimeSpan.FromMilliseconds(88),
            SurfaceCornerRadius = new Avalonia.CornerRadius(7),
        };
        var window = new Window { Content = drawer };

        try
        {
            window.Show();
            Task<DrawerResult> result = service.ShowAsync(new DrawerRequest("temporary")
            {
                Placement = DrawerPlacement.Bottom,
                DisplayMode = DrawerDisplayMode.Overlay,
                Size = 420,
                IsLightDismissEnabled = true,
                IsAnimationEnabled = false,
                PaneAnimationDuration = TimeSpan.FromMilliseconds(5),
                OverlayAnimationDuration = TimeSpan.FromMilliseconds(4),
            });
            await FlushDispatcherAsync();

            Assert.Equal(DrawerPlacement.Bottom, drawer.Placement);
            Assert.Equal(420, drawer.DrawerSize);
            Assert.False(drawer.IsAnimationEnabled);
            Assert.Equal(TimeSpan.FromMilliseconds(5), drawer.PaneAnimationDuration);
            Assert.Equal(new Avalonia.CornerRadius(7), drawer.SurfaceCornerRadius);
            drawer.TryClose();
            await result;

            Assert.Equal(DrawerPlacement.Left, drawer.Placement);
            Assert.Equal(DrawerDisplayMode.Push, drawer.DisplayMode);
            Assert.Equal(240, drawer.DrawerSize);
            Assert.False(drawer.IsLightDismissEnabled);
            Assert.True(drawer.IsAnimationEnabled);
            Assert.Equal(TimeSpan.FromMilliseconds(111), drawer.PaneAnimationDuration);
            Assert.Equal(TimeSpan.FromMilliseconds(88), drawer.OverlayAnimationDuration);
            Assert.Equal(new Avalonia.CornerRadius(7), drawer.SurfaceCornerRadius);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData(DrawerPlacement.Left, true)]
    [InlineData(DrawerPlacement.Right, true)]
    [InlineData(DrawerPlacement.Top, false)]
    [InlineData(DrawerPlacement.Bottom, false)]
    public void Push_mode_reserves_the_requested_edge(DrawerPlacement placement, bool horizontal)
    {
        var drawer = new Drawer
        {
            IsOpen = true,
            Placement = placement,
            DisplayMode = DrawerDisplayMode.Push,
            DrawerSize = 120,
            IsAnimationEnabled = false,
            DrawerContent = "pane",
            Content = "primary",
        };
        var window = new Window
        {
            Width = 500,
            Height = 400,
            Content = drawer,
        };

        try
        {
            window.Show();
            var pane = drawer.GetVisualDescendants()
                .OfType<Border>()
                .Single(control => control.Name == "PART_PaneSurface");

            Assert.Equal(120, horizontal ? pane.Bounds.Width : pane.Bounds.Height);
            if (placement == DrawerPlacement.Left)
            {
                Assert.Equal(0, pane.Bounds.X);
            }
            else if (placement == DrawerPlacement.Right)
            {
                Assert.Equal(drawer.Bounds.Width, pane.Bounds.Right);
            }
            else if (placement == DrawerPlacement.Top)
            {
                Assert.Equal(0, pane.Bounds.Y);
            }
            else
            {
                Assert.Equal(drawer.Bounds.Height, pane.Bounds.Bottom);
            }
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Overlay_is_a_neutral_hit_target_and_dismisses_on_release()
    {
        var drawer = new Drawer
        {
            IsOpen = true,
            DrawerSize = 120,
            IsAnimationEnabled = false,
            DrawerContent = "pane",
            Content = "primary",
        };
        var window = new Window
        {
            Width = 500,
            Height = 400,
            Content = drawer,
        };

        try
        {
            window.Show();
            var overlay = drawer.GetVisualDescendants()
                .OfType<Border>()
                .Single(control => control.Name == "PART_Overlay");
            var originalBackground = overlay.Background;
            var originalTransform = overlay.RenderTransform;

            window.MouseDown(new Avalonia.Point(40, 200), MouseButton.Left, RawInputModifiers.None);

            Assert.True(drawer.IsOpen);
            Assert.Same(originalBackground, overlay.Background);
            Assert.Same(originalTransform, overlay.RenderTransform);

            window.MouseUp(new Avalonia.Point(40, 200), MouseButton.Left, RawInputModifiers.None);

            Assert.False(drawer.IsOpen);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData(DrawerPlacement.Left, -140, 0)]
    [InlineData(DrawerPlacement.Top, 0, -140)]
    [InlineData(DrawerPlacement.Right, 140, 0)]
    [InlineData(DrawerPlacement.Bottom, 0, 140)]
    public void Closed_pane_is_offset_by_its_full_size(DrawerPlacement placement, double expectedX, double expectedY)
    {
        var drawer = new Drawer
        {
            Placement = placement,
            DrawerSize = 140,
            DrawerContent = "pane",
        };
        var window = new Window
        {
            Width = 500,
            Height = 400,
            Content = drawer,
        };

        try
        {
            window.Show();
            var pane = drawer.GetVisualDescendants()
                .OfType<Border>()
                .Single(control => control.Name == "PART_PaneSurface");
            var transform = Assert.IsType<TranslateTransform>(pane.RenderTransform);

            Assert.Equal(expectedX, transform.X);
            Assert.Equal(expectedY, transform.Y);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Pane_and_overlay_use_the_configured_transitions()
    {
        var paneEasing = new QuadraticEaseOut();
        var overlayEasing = new SineEaseOut();
        var drawer = new Drawer
        {
            DrawerContent = "pane",
            PaneAnimationDuration = TimeSpan.FromMilliseconds(321),
            OverlayAnimationDuration = TimeSpan.FromMilliseconds(123),
            PaneAnimationEasing = paneEasing,
            OverlayAnimationEasing = overlayEasing,
        };
        var window = new Window { Content = drawer };

        try
        {
            window.Show();
            var pane = drawer.GetVisualDescendants()
                .OfType<Border>()
                .Single(control => control.Name == "PART_PaneSurface");
            var overlay = drawer.GetVisualDescendants()
                .OfType<Border>()
                .Single(control => control.Name == "PART_Overlay");
            var transform = Assert.IsType<TranslateTransform>(pane.RenderTransform);
            DoubleTransition[] paneTransitions = Assert.IsType<Transitions>(transform.Transitions)
                .OfType<DoubleTransition>()
                .ToArray();
            DoubleTransition overlayTransition = Assert.Single(
                Assert.IsType<Transitions>(overlay.Transitions).OfType<DoubleTransition>());

            Assert.Equal(2, paneTransitions.Length);
            Assert.All(paneTransitions, transition => Assert.Equal(TimeSpan.FromMilliseconds(321), transition.Duration));
            Assert.All(paneTransitions, transition => Assert.Same(paneEasing, transition.Easing));
            Assert.Equal(TimeSpan.FromMilliseconds(123), overlayTransition.Duration);
            Assert.Same(overlayEasing, overlayTransition.Easing);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Closing_keeps_the_visuals_present_until_the_animation_finishes()
    {
        var drawer = new Drawer
        {
            DrawerSize = 140,
            DrawerContent = "pane",
            PaneAnimationDuration = TimeSpan.FromMilliseconds(30),
            OverlayAnimationDuration = TimeSpan.FromMilliseconds(20),
        };
        var window = new Window { Width = 500, Height = 400, Content = drawer };

        try
        {
            window.Show();
            drawer.IsOpen = true;
            await Task.Delay(60);
            await FlushDispatcherAsync();
            var pane = drawer.GetVisualDescendants()
                .OfType<Border>()
                .Single(control => control.Name == "PART_PaneSurface");
            var overlay = drawer.GetVisualDescendants()
                .OfType<Border>()
                .Single(control => control.Name == "PART_Overlay");

            Assert.True(pane.IsVisible);
            Assert.Equal(1, overlay.Opacity);

            Assert.True(drawer.TryClose());

            Assert.True(pane.IsVisible);
            Assert.True(overlay.IsVisible);
            Assert.False(overlay.IsHitTestVisible);

            await Task.Delay(70);
            await FlushDispatcherAsync();

            Assert.False(pane.IsVisible);
            Assert.False(overlay.IsVisible);
        }
        finally
        {
            window.Close();
        }
    }

    [Fact]
    public async Task Canceled_queued_request_completes_with_a_canceled_result()
    {
        var service = new DrawerService();
        using var cancellation = new CancellationTokenSource();
        Task<DrawerResult> result = service.ShowAsync(new DrawerRequest("content"), cancellation.Token);

        cancellation.Cancel();
        DrawerResult drawerResult = await result;

        Assert.True(drawerResult.IsCanceled);
    }

    [AvaloniaFact]
    public async Task Active_cancellation_completes_even_when_closing_is_declined()
    {
        var service = new DrawerService();
        var drawer = new Drawer { Service = service };
        drawer.Closing += (_, args) => args.Cancel = true;
        var window = new Window { Content = drawer };
        using var cancellation = new CancellationTokenSource();

        try
        {
            window.Show();
            Task<DrawerResult> result = service.ShowAsync(new DrawerRequest("content"), cancellation.Token);
            await FlushDispatcherAsync();

            cancellation.Cancel();
            await FlushDispatcherAsync();

            Assert.True((await result).IsCanceled);
        }
        finally
        {
            window.Close();
        }
    }

    private static async Task FlushDispatcherAsync()
    {
        await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
    }

    [AvaloniaFact]
    public async Task Auto_size_measures_each_bottom_request_from_its_content()
    {
        var service = new DrawerService();
        var drawer = new Drawer
        {
            Service = service,
            Padding = new Avalonia.Thickness(0),
            BorderThickness = new Avalonia.Thickness(0),
            IsAnimationEnabled = false,
        };
        var window = new Window
        {
            Width = 800,
            Height = 700,
            Content = drawer,
        };

        try
        {
            window.Show();
            Task<DrawerResult> first = service.ShowAsync(new DrawerRequest(new Border { Height = 400 })
            {
                Placement = DrawerPlacement.Bottom,
            });
            await FlushDispatcherAsync();

            var pane = drawer.GetVisualDescendants()
                .OfType<Border>()
                .Single(control => control.Name == "PART_PaneSurface");
            Assert.Equal(400, pane.Bounds.Height);

            drawer.TryClose();
            await first;

            Task<DrawerResult> second = service.ShowAsync(new DrawerRequest(new Border { Height = 200 })
            {
                Placement = DrawerPlacement.Bottom,
            });
            await FlushDispatcherAsync();

            Assert.Equal(200, pane.Bounds.Height);
            drawer.TryClose();
            await second;
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task First_open_preserves_initial_offset_until_first_frame_commits_and_animates_to_open()
    {
        var drawer = new Drawer
        {
            DrawerSize = 400,
            Placement = DrawerPlacement.Right,
            DrawerContent = "pane",
            PaneAnimationDuration = TimeSpan.FromMilliseconds(160),
            OverlayAnimationDuration = TimeSpan.FromMilliseconds(120),
        };
        var openedCount = 0;
        drawer.Opened += (_, _) => openedCount++;
        var window = new Window { Width = 800, Height = 500, Content = drawer };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();

            var pane = drawer.GetVisualDescendants()
                .OfType<Border>()
                .Single(control => control.Name == "PART_PaneSurface");
            var overlay = drawer.GetVisualDescendants()
                .OfType<Border>()
                .Single(control => control.Name == "PART_Overlay");
            var transform = Assert.IsType<TranslateTransform>(pane.RenderTransform);

            Assert.False(pane.IsVisible);
            Assert.False(overlay.IsVisible);

            drawer.IsOpen = true;
            // Simulate synchronous work on the UI thread immediately after opening.
            Thread.Sleep(40);
            Dispatcher.UIThread.RunJobs(DispatcherPriority.Render);

            // Before Frame 0 commits, the start state must remain intact without premature transitions.
            Assert.True(pane.IsVisible);
            Assert.True(overlay.IsVisible);
            Assert.Equal(400, transform.X);
            Assert.Equal(0, overlay.Opacity);
            Assert.Null(transform.Transitions);
            Assert.Null(overlay.Transitions);
            Assert.Equal(0, openedCount);

            // Commit Frame 0 (RAF -> Layout/Paint/Commit -> Loaded).
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();

            Assert.NotNull(transform.Transitions);
            Assert.NotNull(overlay.Transitions);

            // Advance past the first animation tick and verify mid-flight interpolation occurs.
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(50);
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();

            Assert.InRange(transform.X, 1, 399);

            // Wait for the transition duration to finish.
            await Task.Delay(200);
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            await FlushDispatcherAsync();

            Assert.Equal(0, transform.X);
            Assert.Equal(1, overlay.Opacity);
            Assert.Equal(1, openedCount);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task First_open_with_auto_size_measures_pane_offset_before_starting_transition()
    {
        var drawer = new Drawer
        {
            Placement = DrawerPlacement.Right,
            DrawerContent = new Border { Width = 320, Height = 200 },
            PaneAnimationDuration = TimeSpan.FromMilliseconds(160),
            OverlayAnimationDuration = TimeSpan.FromMilliseconds(120),
        };
        var window = new Window { Width = 800, Height = 500, Content = drawer };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();

            var pane = drawer.GetVisualDescendants()
                .OfType<Border>()
                .Single(control => control.Name == "PART_PaneSurface");
            var transform = Assert.IsType<TranslateTransform>(pane.RenderTransform);

            Assert.Equal(0, pane.Bounds.Width);
            Assert.Equal(0, transform.X);

            drawer.IsOpen = true;
            Dispatcher.UIThread.RunJobs(DispatcherPriority.Render);

            // Layout measures the auto-sized pane and snaps the offscreen offset before Frame 0 commits.
            Assert.Equal(320, pane.Bounds.Width);
            Assert.Equal(320, transform.X);
            Assert.Null(transform.Transitions);

            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(50);
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();

            Assert.InRange(transform.X, 1, 319);

            await Task.Delay(200);
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            await FlushDispatcherAsync();

            Assert.Equal(0, transform.X);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Closing_while_open_is_pending_cancels_open_and_restores_transitions()
    {
        var drawer = new Drawer
        {
            DrawerSize = 300,
            DrawerContent = "pane",
            PaneAnimationDuration = TimeSpan.FromMilliseconds(120),
            OverlayAnimationDuration = TimeSpan.FromMilliseconds(120),
        };
        var openedCount = 0;
        var closedCount = 0;
        drawer.Opened += (_, _) => openedCount++;
        drawer.Closed += (_, _) => closedCount++;
        var window = new Window { Width = 800, Height = 500, Content = drawer };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            var pane = drawer.GetVisualDescendants()
                .OfType<Border>()
                .Single(control => control.Name == "PART_PaneSurface");
            var overlay = drawer.GetVisualDescendants()
                .OfType<Border>()
                .Single(control => control.Name == "PART_Overlay");
            var transform = Assert.IsType<TranslateTransform>(pane.RenderTransform);

            drawer.IsOpen = true;
            Assert.True(drawer.TryClose());

            Assert.Equal(1, closedCount);
            Assert.Equal(0, openedCount);
            Assert.False(pane.IsVisible);
            Assert.False(overlay.IsVisible);
            Assert.NotNull(transform.Transitions);
            Assert.NotNull(overlay.Transitions);

            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            await Task.Delay(160);
            await FlushDispatcherAsync();

            Assert.Equal(0, openedCount);
            Assert.False(pane.IsVisible);
        }
        finally
        {
            window.Close();
        }
    }

    [Fact]
    public void Opening_fires_before_Opened_when_animation_is_disabled()
    {
        var events = new List<string>();
        var drawer = new Drawer { IsAnimationEnabled = false };
        drawer.Opening += (_, _) => events.Add("Opening");
        drawer.Opened += (_, _) => events.Add("Opened");

        drawer.IsOpen = true;

        Assert.Equal(["Opening", "Opened"], events);
    }

    [AvaloniaFact]
    public void Overlay_blocks_hit_testing_when_light_dismiss_is_disabled_and_ignores_right_click()
    {
        var drawer = new Drawer
        {
            IsOpen = true,
            DrawerSize = 120,
            IsAnimationEnabled = false,
            IsLightDismissEnabled = false,
            DrawerContent = "pane",
            Content = "primary",
        };
        var window = new Window
        {
            Width = 500,
            Height = 400,
            Content = drawer,
        };

        try
        {
            window.Show();
            var overlay = drawer.GetVisualDescendants()
                .OfType<Border>()
                .Single(control => control.Name == "PART_Overlay");

            Assert.True(overlay.IsHitTestVisible);

            drawer.IsLightDismissEnabled = true;
            window.MouseDown(new Point(40, 200), MouseButton.Right, RawInputModifiers.None);
            window.MouseUp(new Point(40, 200), MouseButton.Right, RawInputModifiers.None);

            Assert.True(drawer.IsOpen);

            window.MouseDown(new Point(40, 200), MouseButton.Left, RawInputModifiers.None);
            window.MouseUp(new Point(40, 200), MouseButton.Left, RawInputModifiers.None);

            Assert.False(drawer.IsOpen);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Vertical_and_horizontal_placements_only_constrain_the_active_axis()
    {
        var drawer = new Drawer
        {
            IsOpen = true,
            Placement = DrawerPlacement.Bottom,
            DrawerSize = 120,
            MinDrawerSize = 100,
            MaxDrawerSize = 150,
            IsAnimationEnabled = false,
            DrawerContent = "pane",
            Content = "primary",
        };
        var window = new Window
        {
            Width = 500,
            Height = 400,
            Content = drawer,
        };

        try
        {
            window.Show();
            var pane = drawer.GetVisualDescendants()
                .OfType<Border>()
                .Single(control => control.Name == "PART_PaneSurface");

            Assert.Equal(500, pane.Bounds.Width);
            Assert.Equal(120, pane.Bounds.Height);

            drawer.Placement = DrawerPlacement.Left;
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.Equal(120, pane.Bounds.Width);
            Assert.Equal(400, pane.Bounds.Height);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Closing_service_drawer_clears_service_content_and_preserves_declarative_content()
    {
        var service = new DrawerService();
        var drawer = new Drawer
        {
            Service = service,
            IsAnimationEnabled = false,
        };
        var window = new Window { Content = drawer };

        try
        {
            window.Show();
            Task<DrawerResult> presentation = service.ShowAsync(new DrawerRequest("service-vm"));
            await FlushDispatcherAsync();

            Assert.Equal("service-vm", drawer.DrawerContent);
            Assert.True(drawer.TryClose());
            await presentation;

            Assert.Null(drawer.DrawerContent);

            drawer.DrawerContent = "declarative-content";
            drawer.IsOpen = true;
            Assert.True(drawer.TryClose());
            Assert.Equal("declarative-content", drawer.DrawerContent);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Detaching_drawer_completes_active_and_queued_requests_with_HostDetached()
    {
        var service = new DrawerService();
        var drawer = new Drawer { Service = service, IsAnimationEnabled = false };
        var window = new Window { Content = drawer };

        try
        {
            window.Show();
            Task<DrawerResult> first = service.ShowAsync(new DrawerRequest("first"));
            Task<DrawerResult> second = service.ShowAsync(new DrawerRequest("second"));
            await FlushDispatcherAsync();

            Assert.Equal("first", drawer.DrawerContent);
            window.Close();

            Assert.Equal(DrawerCloseReason.HostDetached, (await first).Reason);
            Assert.Equal(DrawerCloseReason.HostDetached, (await second).Reason);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Content_factory_invoked_from_background_thread_runs_on_ui_thread()
    {
        var service = new DrawerService();
        var drawer = new Drawer { Service = service, IsAnimationEnabled = false };
        var window = new Window { Content = drawer };
        var ranOnUiThread = false;

        try
        {
            window.Show();
            await FlushDispatcherAsync();

            Task<DrawerResult>? result = null;
            await Task.Run(() =>
            {
                result = service.ShowAsync(DrawerRequest.Create(_ =>
                {
                    ranOnUiThread = Dispatcher.UIThread.CheckAccess();
                    return "bg-drawer";
                }));
            });
            await FlushDispatcherAsync();

            Assert.True(ranOnUiThread);
            Assert.Equal("bg-drawer", drawer.DrawerContent);
            Assert.True(drawer.TryClose());
            await result!;
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void UpdateLayoutTracks_preserves_column_and_row_definitions_when_layout_mode_is_unchanged()
    {
        var drawer = new Drawer
        {
            Placement = DrawerPlacement.Right,
            DisplayMode = DrawerDisplayMode.Overlay,
            DrawerSize = 180,
            IsAnimationEnabled = false,
            DrawerContent = "pane",
            Content = "primary",
        };
        var window = new Window { Width = 600, Height = 400, Content = drawer };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            var root = drawer.GetVisualDescendants()
                .OfType<Grid>()
                .Single(control => control.Name == "PART_Root");
            ColumnDefinitions initialCols = root.ColumnDefinitions;
            RowDefinitions initialRows = root.RowDefinitions;

            drawer.IsOpen = true;
            drawer.Placement = DrawerPlacement.Top;
            drawer.Placement = DrawerPlacement.Bottom;
            drawer.Placement = DrawerPlacement.Left;
            drawer.IsOpen = false;
            Dispatcher.UIThread.RunJobs();

            Assert.Same(initialCols, root.ColumnDefinitions);
            Assert.Same(initialRows, root.RowDefinitions);

            drawer.DisplayMode = DrawerDisplayMode.Push;
            drawer.Placement = DrawerPlacement.Left;
            drawer.IsOpen = true;
            Dispatcher.UIThread.RunJobs();

            ColumnDefinitions pushLeftCols = root.ColumnDefinitions;
            Assert.NotSame(initialCols, pushLeftCols);
            Assert.Same(initialRows, root.RowDefinitions);

            drawer.DrawerSize = 220;
            Dispatcher.UIThread.RunJobs();

            Assert.Same(pushLeftCols, root.ColumnDefinitions);
            Assert.Same(initialRows, root.RowDefinitions);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Drawer_focuses_cached_pane_and_reopens_cleanly_during_composition_close()
    {
        var input = new TextBox();
        var drawer = new Drawer
        {
            DrawerSize = 240,
            Placement = DrawerPlacement.Right,
            DrawerContent = input,
            PaneAnimationDuration = TimeSpan.FromMilliseconds(120),
            OverlayAnimationDuration = TimeSpan.FromMilliseconds(80),
        };
        var window = new Window { Width = 600, Height = 400, Content = drawer };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();

            var pane = drawer.GetVisualDescendants()
                .OfType<Border>()
                .Single(control => control.Name == "PART_PaneSurface");
            var overlay = drawer.GetVisualDescendants()
                .OfType<Border>()
                .Single(control => control.Name == "PART_Overlay");
            var transform = Assert.IsType<TranslateTransform>(pane.RenderTransform);

            drawer.IsOpen = true;
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(170);
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            await FlushDispatcherAsync();

            Assert.Same(input, window.FocusManager?.GetFocusedElement());
            Assert.Equal(1, overlay.Opacity);
            Assert.Equal(0, transform.X);

            Assert.True(drawer.TryClose());
            await Task.Delay(30);
            drawer.IsOpen = true;
            await Task.Delay(170);
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            await FlushDispatcherAsync();

            Assert.True(drawer.IsOpen);
            Assert.Equal(1, overlay.Opacity);
            Assert.Equal(0, transform.X);
            Assert.Equal(new Vector3D(0, 0, 0), ElementComposition.GetElementVisual(pane)?.Translation);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Custom_OverlayTransition_on_Drawer_preserves_user_transform_and_transitions()
    {
        var transition = new RecordingDrawerTransition();
        var userTransform = new ScaleTransform(0.9, 0.9);
        var userTransitions = new Transitions
        {
            new DoubleTransition { Property = Visual.OpacityProperty, Duration = TimeSpan.FromMilliseconds(50) },
        };
        var drawer = new Drawer { OverlayTransition = transition };
        var window = new Window { Content = drawer };

        try
        {
            window.Show();
            await FlushDispatcherAsync();

            var paneSurface = drawer.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "PART_PaneSurface");
            var overlay = drawer.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "PART_Overlay");
            paneSurface.RenderTransform = userTransform;
            paneSurface.Transitions = userTransitions;
            overlay.Transitions = userTransitions;

            drawer.IsOpen = true;
            await FlushDispatcherAsync();

            Assert.Equal(1, transition.PrepareOpenCount);
            Assert.Equal(1, transition.RunOpenCount);
            Assert.Same(userTransform, paneSurface.RenderTransform);
            Assert.Same(userTransitions, paneSurface.Transitions);
            Assert.Same(userTransitions, overlay.Transitions);

            Assert.True(drawer.TryClose());
            await FlushDispatcherAsync();

            Assert.Equal(1, transition.RunCloseCount);
            Assert.Same(userTransform, paneSurface.RenderTransform);
            Assert.Same(userTransitions, paneSurface.Transitions);
            Assert.Same(userTransitions, overlay.Transitions);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task DrawerService_options_subclassing_hooks_and_automation_name_work()
    {
        var options = new DrawerServiceOptions
        {
            DefaultPlacement = DrawerPlacement.Left,
            DefaultDisplayMode = DrawerDisplayMode.Push,
            DefaultLightDismiss = false,
            DefaultEscapeKey = false,
            DefaultAnimationEnabled = false,
        };
        var service = new CustomDrawerService(options);
        var drawer = new CustomDrawer
        {
            Service = service,
            CloseOverlayAutomationName = "Dismiss navigation drawer",
        };
        var window = new Window { Content = drawer };

        try
        {
            Assert.Throws<ArgumentException>(() => service.Close("  "));
            window.Show();
            await FlushDispatcherAsync();

            var overlay = drawer.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "PART_Overlay");
            Assert.Equal("Dismiss navigation drawer", AutomationProperties.GetName(overlay));

            Task<DrawerResult> task = service.ShowAsync(new DrawerRequest("Navigation"));
            await FlushDispatcherAsync();

            Assert.Equal(1, service.PresentCount);
            Assert.Equal(DrawerPlacement.Left, drawer.Placement);
            Assert.Equal(DrawerDisplayMode.Push, drawer.DisplayMode);
            Assert.False(drawer.IsLightDismissEnabled);
            Assert.False(drawer.IsEscapeKeyEnabled);
            Assert.False(drawer.IsAnimationEnabled);
            Assert.Equal(1, drawer.OpeningCount);
            Assert.Equal(1, drawer.OpenedCount);

            Assert.True(service.Close(result: "ok"));
            await FlushDispatcherAsync();

            Assert.Equal("ok", (await task).GetValue<string>());
            Assert.Equal(1, drawer.ClosingCount);
            Assert.Equal(1, drawer.ClosedCount);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Drawer_traps_focus_in_Overlay_mode_only_and_restores_on_close_or_Push_mode()
    {
        var drawer = new Drawer
        {
            IsAnimationEnabled = false,
            DisplayMode = DrawerDisplayMode.Overlay,
            Content = new Button { Content = "Background" },
            DrawerContent = new Button { Content = "Pane Button" },
        };
        var window = new Window { Content = drawer };

        try
        {
            window.Show();
            await FlushDispatcherAsync();

            ContentPresenter contentPresenter = drawer.GetTemplateDescendants()
                .OfType<ContentPresenter>()
                .Single(p => p.Name == "PART_ContentPresenter");
            Border paneSurface = drawer.GetTemplateDescendants()
                .OfType<Border>()
                .Single(b => b.Name == "PART_PaneSurface");

            KeyboardNavigation.SetTabNavigation(contentPresenter, KeyboardNavigationMode.Continue);

            drawer.IsOpen = true;
            await FlushDispatcherAsync();

            Assert.True(contentPresenter.IsEnabled);
            Assert.Equal(KeyboardNavigationMode.None, KeyboardNavigation.GetTabNavigation(contentPresenter));
            Assert.Equal(KeyboardNavigationMode.Cycle, KeyboardNavigation.GetTabNavigation(paneSurface));

            // Switching to Push mode releases focus trap so underlying content remains reachable.
            drawer.DisplayMode = DrawerDisplayMode.Push;
            await FlushDispatcherAsync();

            Assert.Equal(KeyboardNavigationMode.Continue, KeyboardNavigation.GetTabNavigation(contentPresenter));

            // Switching back to Overlay re-engages trap, and closing restores cleanly.
            drawer.DisplayMode = DrawerDisplayMode.Overlay;
            await FlushDispatcherAsync();
            Assert.Equal(KeyboardNavigationMode.None, KeyboardNavigation.GetTabNavigation(contentPresenter));

            Assert.True(drawer.TryClose());
            await FlushDispatcherAsync();
            Assert.Equal(KeyboardNavigationMode.Continue, KeyboardNavigation.GetTabNavigation(contentPresenter));
        }
        finally
        {
            window.Close();
        }
    }

    private sealed class RecordingDrawerTransition : IOverlayTransition
    {
        public int PrepareOpenCount { get; private set; }
        public int RunOpenCount { get; private set; }
        public int RunCloseCount { get; private set; }

        public TimeSpan GetOpenDuration(Control host) => TimeSpan.Zero;
        public TimeSpan GetCloseDuration(Control host) => TimeSpan.Zero;

        public void PrepareOpen(Control host, Visual? overlay, Visual? surface) => PrepareOpenCount++;

        public void RunOpen(Control host, Visual? overlay, Visual? surface, Action onCompleted)
        {
            RunOpenCount++;
            onCompleted();
        }

        public void RunClose(Control host, Visual? overlay, Visual? surface, Action onCompleted)
        {
            RunCloseCount++;
            onCompleted();
        }

        public void Cancel(Control host, Visual? overlay, Visual? surface)
        {
        }
    }

    private sealed class CustomDrawer : Drawer
    {
        public int OpeningCount { get; private set; }
        public int OpenedCount { get; private set; }
        public int ClosingCount { get; private set; }
        public int ClosedCount { get; private set; }

        protected override void OnOpening(DrawerOpeningEventArgs e)
        {
            OpeningCount++;
            base.OnOpening(e);
        }

        protected override void OnOpened()
        {
            OpenedCount++;
            base.OnOpened();
        }

        protected override void OnClosing(DrawerClosingEventArgs e)
        {
            ClosingCount++;
            base.OnClosing(e);
        }

        protected override void OnClosed(DrawerClosedEventArgs e)
        {
            ClosedCount++;
            base.OnClosed(e);
        }
    }

    private sealed class CustomDrawerService(DrawerServiceOptions? options) : DrawerService(options)
    {
        public int PresentCount { get; private set; }

        protected override void PresentOnHost(IDrawerHost host, DrawerRequest request, object? content)
        {
            PresentCount++;
            base.PresentOnHost(host, request, content);
        }
    }

    private sealed class RecordingDrawerHostService : IDrawerHostService
    {
        public IDrawerHost? AttachedHost { get; private set; }

        public string? AttachedHostId { get; private set; }

        public bool WasDetached { get; private set; }

        public Task<DrawerResult> ShowAsync(
            DrawerRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new DrawerResult(null, DrawerCloseReason.Programmatic));

        public bool Close(string hostId = DrawerHostIds.DefaultId, object? result = null) => false;

        public void Attach(IDrawerHost host, string hostId)
        {
            AttachedHost = host;
            AttachedHostId = hostId;
        }

        public void Detach(IDrawerHost host, string hostId)
        {
            WasDetached = ReferenceEquals(AttachedHost, host) && AttachedHostId == hostId;
            AttachedHost = null;
            AttachedHostId = null;
        }

        public void Complete(IDrawerHost host, string hostId, object? result, DrawerCloseReason reason)
        {
        }
    }

    [AvaloniaFact]
    public async Task Animated_drawer_reopen_after_Right_close_and_Top_Push_does_not_retain_stale_compositor_translation()
    {
        var service = new DrawerService();
        var drawer = new Drawer
        {
            Service = service,
            IsAnimationEnabled = true,
            PaneAnimationDuration = TimeSpan.FromMilliseconds(45),
            OverlayAnimationDuration = TimeSpan.FromMilliseconds(45),
            Content = new Border { Background = Brushes.DarkSlateGray },
        };
        var window = new Window { Width = 600, Height = 400, Content = drawer };

        static Color SampleRenderedPixel(Window w, int x, int y)
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            using WriteableBitmap? bmp = w.CaptureRenderedFrame();
            Assert.NotNull(bmp);
            using ILockedFramebuffer fb = bmp!.Lock();
            byte[] row = new byte[fb.RowBytes];
            Marshal.Copy(fb.Address + (y * fb.RowBytes), row, 0, row.Length);
            int idx = x * 4;
            return fb.Format == PixelFormats.Rgba8888
                ? Color.FromArgb(row[idx + 3], row[idx], row[idx + 1], row[idx + 2])
                : Color.FromArgb(row[idx + 3], row[idx + 2], row[idx + 1], row[idx]);
        }

        try
        {
            window.Show();
            await FlushDispatcherAsync();

            // 1. Open Right and close (compositor animates Translation to +200).
            Task<DrawerResult> right = service.ShowAsync(new DrawerRequest(new Border { Background = Brushes.White })
            {
                Placement = DrawerPlacement.Right,
                DisplayMode = DrawerDisplayMode.Overlay,
                Size = 200,
                IsAnimationEnabled = true,
            });
            await Task.Delay(120);
            Assert.True(drawer.TryClose());
            await right;
            await Task.Delay(120);

            // 2. Open Top Overlay — left portion (60, 60) must be white (NOT shifted +200 right).
            Task<DrawerResult> topOverlay = service.ShowAsync(new DrawerRequest(new Border { Background = Brushes.White })
            {
                Placement = DrawerPlacement.Top,
                DisplayMode = DrawerDisplayMode.Overlay,
                Size = 180,
                IsAnimationEnabled = true,
            });
            await Task.Delay(140);
            Color topLeftPx = SampleRenderedPixel(window, 60, 60);
            Assert.True(
                topLeftPx.R > 240 && topLeftPx.G > 240 && topLeftPx.B > 240,
                $"Top drawer after Right close was shifted off-origin; pixel(60,60)={topLeftPx}");
            Assert.True(drawer.TryClose());
            await topOverlay;
            await Task.Delay(120);

            // 3. Open Top Push — pane (300, 60) must be white (NOT shifted -180 off the top).
            Task<DrawerResult> topPush = service.ShowAsync(new DrawerRequest(new Border { Background = Brushes.White })
            {
                Placement = DrawerPlacement.Top,
                DisplayMode = DrawerDisplayMode.Push,
                Size = 180,
                IsAnimationEnabled = true,
            });
            await Task.Delay(140);
            Color pushPx = SampleRenderedPixel(window, 300, 60);
            Assert.True(
                pushPx.R > 240 && pushPx.G > 240 && pushPx.B > 240,
                $"Top Push drawer after Top close was shifted off-screen; pixel(300,60)={pushPx}");
            Assert.True(drawer.TryClose());
            await topPush;
        }
        finally
        {
            window.Close();
        }
    }
}
