using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Aviora.Presentation.Loadings;

namespace Aviora.Controls.Tests;

public class LoadingOverlayTests
{
    [Fact]
    public void LoadingOverlay_has_safe_defaults()
    {
        var overlay = new LoadingOverlay();

        Assert.False(overlay.IsOpen);
        Assert.Equal(LoadingHostIds.DefaultId, overlay.HostId);
        Assert.Equal(LoadingIndicatorStyle.Ring, overlay.IndicatorStyle);
        Assert.Equal(48, overlay.IndicatorSize);
        Assert.Equal(TimeSpan.FromMilliseconds(900), overlay.IndicatorAnimationDuration);
        Assert.Equal(TimeSpan.Zero, overlay.ShowDelay);
        Assert.Equal(TimeSpan.Zero, overlay.MinimumShowDuration);
        Assert.Equal(TimeSpan.Zero, overlay.CloseDelay);
    }

    [AvaloniaFact]
    public async Task Loading_content_container_uses_the_ambient_foreground()
    {
        var overlay = new LoadingOverlay { IsOpen = true };
        var window = new Window { Content = overlay };

        try
        {
            window.Show();
            await FlushDispatcherAsync();

            StackPanel contentContainer = Assert.Single(overlay.GetVisualDescendants().OfType<StackPanel>());

            Assert.Equal(Brushes.Black, contentContainer.GetValue(Avalonia.Controls.Documents.TextElement.ForegroundProperty));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Requests_created_before_attachment_are_presented()
    {
        var service = new LoadingService();
        using ILoadingSession session = service.Show(new LoadingRequest("Preparing workspace"));
        var overlay = new LoadingOverlay { Service = service };
        var window = new Window { Content = overlay };

        try
        {
            window.Show();
            await FlushDispatcherAsync();

            Assert.True(overlay.IsOpen);
            Assert.Equal("Preparing workspace", overlay.LoadingContent);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Concurrent_sessions_keep_the_overlay_open_and_restore_previous_content()
    {
        var service = new LoadingService();
        var overlay = new LoadingOverlay { Service = service };
        var window = new Window { Content = overlay };

        try
        {
            window.Show();
            ILoadingSession first = service.Show(new LoadingRequest("First operation"));
            ILoadingSession second = service.Show(new LoadingRequest("Second operation"));
            await FlushDispatcherAsync();

            Assert.True(overlay.IsOpen);
            Assert.Equal("Second operation", overlay.LoadingContent);

            Assert.True(second.Close());
            await FlushDispatcherAsync();

            Assert.True(overlay.IsOpen);
            Assert.Equal("First operation", overlay.LoadingContent);

            Assert.True(first.Close());
            await FlushDispatcherAsync();

            Assert.False(overlay.IsOpen);
            Assert.Null(overlay.LoadingContent);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task RunAsync_closes_the_overlay_after_success_and_returns_the_result()
    {
        var service = new LoadingService();
        var overlay = new LoadingOverlay { Service = service };
        var window = new Window { Content = overlay };
        var completion = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);

        try
        {
            window.Show();
            Task<int> operation = service.RunAsync(
                () => completion.Task,
                new LoadingRequest("Loading dashboard"));
            await FlushDispatcherAsync();

            Assert.True(overlay.IsOpen);
            completion.SetResult(42);
            Assert.Equal(42, await operation);
            await FlushDispatcherAsync();

            Assert.False(overlay.IsOpen);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task RunAsync_closes_the_overlay_when_the_operation_fails()
    {
        var service = new LoadingService();
        var overlay = new LoadingOverlay { Service = service };
        var window = new Window { Content = overlay };

        try
        {
            window.Show();

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.RunAsync(
                () => Task.FromException(new InvalidOperationException("failure")),
                new LoadingRequest("Failing operation")));
            await FlushDispatcherAsync();

            Assert.False(overlay.IsOpen);
            Assert.Null(overlay.LoadingContent);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task RunAsync_closes_the_overlay_when_the_operation_is_canceled()
    {
        var service = new LoadingService();
        var overlay = new LoadingOverlay { Service = service };
        var window = new Window { Content = overlay };
        using var cancellation = new CancellationTokenSource();

        try
        {
            window.Show();
            Task operation = service.RunAsync(
                async cancellationToken => await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken),
                new LoadingRequest("Cancelable operation"),
                cancellation.Token);
            await FlushDispatcherAsync();
            Assert.True(overlay.IsOpen);

            cancellation.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => operation);
            await FlushDispatcherAsync();

            Assert.False(overlay.IsOpen);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Host_ids_route_loading_presentations_independently()
    {
        const string secondaryHostId = "Secondary";
        var service = new LoadingService();
        var primary = new LoadingOverlay { Service = service };
        var secondary = new LoadingOverlay { Service = service, HostId = secondaryHostId };
        var primaryWindow = new Window { Content = primary };
        var secondaryWindow = new Window { Content = secondary };

        try
        {
            primaryWindow.Show();
            secondaryWindow.Show();
            using ILoadingSession primarySession = service.Show(new LoadingRequest("Primary"));
            using ILoadingSession secondarySession = service.Show(new LoadingRequest("Secondary")
            {
                HostId = secondaryHostId,
            });
            await FlushDispatcherAsync();

            Assert.Equal("Primary", primary.LoadingContent);
            Assert.Equal("Secondary", secondary.LoadingContent);
            Assert.True(primary.IsOpen);
            Assert.True(secondary.IsOpen);
        }
        finally
        {
            primaryWindow.Close();
            secondaryWindow.Close();
        }
    }

    [AvaloniaFact]
    public async Task Show_delay_suppresses_short_presentations()
    {
        var service = new LoadingService();
        var overlay = new LoadingOverlay
        {
            Service = service,
            ShowDelay = TimeSpan.FromMilliseconds(50),
        };
        var window = new Window { Content = overlay };

        try
        {
            window.Show();
            ILoadingSession session = service.Show();
            await FlushDispatcherAsync();
            Assert.False(overlay.IsOpen);

            session.Dispose();
            await FlushDispatcherAsync();
            await Task.Delay(80);
            await FlushDispatcherAsync();

            Assert.False(overlay.IsOpen);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Minimum_show_duration_prevents_flashing_after_open()
    {
        var service = new LoadingService();
        var overlay = new LoadingOverlay
        {
            Service = service,
            MinimumShowDuration = TimeSpan.FromMilliseconds(60),
        };
        var window = new Window { Content = overlay };

        try
        {
            window.Show();
            ILoadingSession session = service.Show();
            await FlushDispatcherAsync();
            Assert.True(overlay.IsOpen);

            session.Dispose();
            await FlushDispatcherAsync();
            Assert.True(overlay.IsOpen);

            await Task.Delay(90);
            await FlushDispatcherAsync();
            Assert.False(overlay.IsOpen);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Close_delay_keeps_the_overlay_visible_after_the_final_session_closes()
    {
        var service = new LoadingService();
        var overlay = new LoadingOverlay
        {
            Service = service,
            CloseDelay = TimeSpan.FromMilliseconds(60),
        };
        var window = new Window { Content = overlay };

        try
        {
            window.Show();
            ILoadingSession session = service.Show(new LoadingRequest("Quick operation"));
            await FlushDispatcherAsync();
            Assert.True(overlay.IsOpen);

            session.Dispose();
            await FlushDispatcherAsync();
            Assert.True(overlay.IsOpen);

            await Task.Delay(90);
            await FlushDispatcherAsync();
            Assert.False(overlay.IsOpen);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task A_new_session_cancels_a_pending_delayed_close()
    {
        var service = new LoadingService();
        var overlay = new LoadingOverlay
        {
            Service = service,
            CloseDelay = TimeSpan.FromMilliseconds(70),
        };
        var window = new Window { Content = overlay };

        try
        {
            window.Show();
            ILoadingSession first = service.Show(new LoadingRequest("First"));
            await FlushDispatcherAsync();
            first.Dispose();
            await FlushDispatcherAsync();

            await Task.Delay(25);
            using ILoadingSession second = service.Show(new LoadingRequest("Second"));
            await FlushDispatcherAsync();
            await Task.Delay(80);
            await FlushDispatcherAsync();

            Assert.True(overlay.IsOpen);
            Assert.Equal("Second", overlay.LoadingContent);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task LoadingOverlay_attaches_through_the_host_service_contract()
    {
        var service = new RecordingLoadingHostService();
        var overlay = new LoadingOverlay { Service = service };
        var window = new Window { Content = overlay };

        window.Show();
        await FlushDispatcherAsync();

        Assert.Same(overlay, service.AttachedHost);
        Assert.Equal(LoadingHostIds.DefaultId, service.AttachedHostId);

        window.Close();
        Assert.True(service.WasDetached);
    }

    [AvaloniaFact]
    public async Task Overlapping_requests_do_not_starve_show_delay()
    {
        var service = new LoadingService();
        var overlay = new LoadingOverlay
        {
            Service = service,
            ShowDelay = TimeSpan.FromMilliseconds(120),
        };
        var window = new Window { Content = overlay };

        try
        {
            window.Show();
            using ILoadingSession first = service.Show(new LoadingRequest("First"));
            await FlushDispatcherAsync();
            Assert.False(overlay.IsOpen);

            await Task.Delay(70);
            using ILoadingSession second = service.Show(new LoadingRequest("Second"));
            await FlushDispatcherAsync();

            await Task.Delay(75);
            await FlushDispatcherAsync();

            Assert.True(overlay.IsOpen);
            Assert.Equal("Second", overlay.LoadingContent);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Duplicate_host_registration_failure_rolls_back_attachment()
    {
        var service = new LoadingService();
        var primary = new LoadingOverlay { Service = service, HostId = "primary" };
        var secondary = new LoadingOverlay { Service = service, HostId = "secondary" };
        var primaryWindow = new Window { Content = primary };
        var secondaryWindow = new Window { Content = secondary };

        try
        {
            primaryWindow.Show();
            secondaryWindow.Show();
            await FlushDispatcherAsync();

            Assert.Throws<InvalidOperationException>(() => secondary.HostId = "primary");

            secondary.HostId = "secondary";
            using ILoadingSession primarySession = service.Show(new LoadingRequest("Primary") { HostId = "primary" });
            using ILoadingSession secondarySession = service.Show(new LoadingRequest("Secondary") { HostId = "secondary" });
            await FlushDispatcherAsync();

            Assert.True(primary.IsOpen);
            Assert.Equal("Primary", primary.LoadingContent);
            Assert.True(secondary.IsOpen);
            Assert.Equal("Secondary", secondary.LoadingContent);
        }
        finally
        {
            primaryWindow.Close();
            secondaryWindow.Close();
        }
    }

    [AvaloniaFact]
    public async Task LoadingService_options_content_factory_cancellation_and_request_overrides_work()
    {
        var service = new CustomLoadingService(new LoadingServiceOptions
        {
            DefaultMessage = "Default loading...",
            DefaultIndicatorStyle = nameof(LoadingIndicatorStyle.Dots),
        });
        var overlay = new CustomLoadingOverlay
        {
            Service = service,
            IsAnimationEnabled = false,
        };
        var window = new Window { Content = overlay };

        try
        {
            Assert.Throws<ArgumentException>(() => service.Show(new LoadingRequest("x") { HostId = "  " }));
            window.Show();

            // Service options default message + indicator style
            using (ILoadingSession defaultSession = service.Show())
            {
                await FlushDispatcherAsync();
                Assert.True(overlay.IsOpen);
                Assert.Equal("Default loading...", overlay.LoadingContent);
                Assert.Equal(LoadingIndicatorStyle.Dots, overlay.IndicatorStyle);
                Assert.True(service.SyncCount >= 1);
                Assert.Equal(1, overlay.OpeningCount);
                Assert.Equal(1, overlay.OpenedCount);
            }

            await FlushDispatcherAsync();
            Assert.False(overlay.IsOpen);
            Assert.Equal(LoadingIndicatorStyle.Ring, overlay.IndicatorStyle);
            Assert.Equal(1, overlay.ClosingCount);
            Assert.Equal(1, overlay.ClosedCount);

            // ContentFactory + LoadingRequestOptions + CancellationToken
            using var cts = new CancellationTokenSource();
            var requestOptions = new LoadingRequestOptions
            {
                IndicatorStyle = nameof(LoadingIndicatorStyle.Pulse),
                IsOverlayVisible = false,
            };
            using ILoadingSession factorySession = service.Show(
                () => "Built from factory",
                requestOptions,
                cancellationToken: cts.Token);
            await FlushDispatcherAsync();

            Assert.True(overlay.IsOpen);
            Assert.Equal("Built from factory", overlay.LoadingContent);
            Assert.Equal(LoadingIndicatorStyle.Pulse, overlay.IndicatorStyle);
            Assert.False(overlay.IsOverlayVisible);

            // Canceling the token closes the loading session automatically and restores host defaults.
            cts.Cancel();
            await FlushDispatcherAsync();

            Assert.True(factorySession.IsClosed);
            Assert.False(overlay.IsOpen);
            Assert.Equal(LoadingIndicatorStyle.Ring, overlay.IndicatorStyle);
            Assert.True(overlay.IsOverlayVisible);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task LoadingOverlay_supports_fade_custom_OverlayTransition_and_focus_trapping()
    {
        var transition = new RecordingLoadingTransition();
        var userTransform = new ScaleTransform(1.05, 1.05);
        var userTransitions = new Transitions
        {
            new DoubleTransition { Property = Visual.OpacityProperty, Duration = TimeSpan.FromMilliseconds(50) },
        };

        var overlay = new LoadingOverlay
        {
            OverlayTransition = transition,
            Content = new Button { Content = "Background action" },
            Template = CreateNamedLoadingOverlayTemplate(userTransform, userTransitions),
        };
        var window = new Window { Width = 400, Height = 300, Content = overlay };

        try
        {
            window.Show();
            await FlushDispatcherAsync();

            Border overlayPart = overlay.GetTemplateDescendants()
                .OfType<Border>()
                .Single(b => b.Name == LoadingOverlay.OverlayPartName);
            ContentPresenter contentPresenter = overlay.GetTemplateDescendants()
                .OfType<ContentPresenter>()
                .Single(p => p.Name == LoadingOverlay.ContentPresenterPartName);
            KeyboardNavigation.SetTabNavigation(contentPresenter, KeyboardNavigationMode.Continue);

            overlay.IsOpen = true;
            await FlushDispatcherAsync();

            Assert.Equal(1, transition.PrepareOpenCount);
            Assert.Equal(1, transition.RunOpenCount);
            Assert.Same(userTransform, overlayPart.RenderTransform);
            Assert.Same(userTransitions, overlayPart.Transitions);
            Assert.True(contentPresenter.IsEnabled);
            Assert.Equal(KeyboardNavigationMode.None, KeyboardNavigation.GetTabNavigation(contentPresenter));

            overlay.IsOpen = false;
            await FlushDispatcherAsync();

            Assert.Equal(1, transition.RunCloseCount);
            Assert.False(overlayPart.IsVisible);
            Assert.Same(userTransform, overlayPart.RenderTransform);
            Assert.Same(userTransitions, overlayPart.Transitions);
            Assert.Equal(KeyboardNavigationMode.Continue, KeyboardNavigation.GetTabNavigation(contentPresenter));

            // Built-in opacity fade with PART_Overlay when OverlayTransition is null
            overlay.OverlayTransition = null;
            overlay.OverlayAnimationDuration = TimeSpan.FromMilliseconds(40);
            overlay.OverlayAnimationEasing = new QuadraticEaseOut();
            overlay.IsOpen = true;
            await Task.Delay(80);
            await FlushDispatcherAsync();

            Assert.True(overlayPart.IsVisible);
            Assert.Equal(1.0, overlayPart.Opacity);

            overlay.IsOpen = false;
            await Task.Delay(80);
            await FlushDispatcherAsync();

            Assert.False(overlayPart.IsVisible);
            Assert.Equal(0.0, overlayPart.Opacity);
        }
        finally
        {
            window.Close();
        }
    }

    private static IControlTemplate CreateNamedLoadingOverlayTemplate(
        ITransform? overlayTransform = null,
        Transitions? overlayTransitions = null) =>
        new FuncControlTemplate<LoadingOverlay>((parent, scope) =>
        {
            var presenter = new ContentPresenter
            {
                Name = LoadingOverlay.ContentPresenterPartName,
                [~ContentPresenter.ContentProperty] = parent[~ContentControl.ContentProperty],
            };
            scope.Register(LoadingOverlay.ContentPresenterPartName, presenter);

            var overlayBorder = new Border
            {
                Name = LoadingOverlay.OverlayPartName,
                IsVisible = false,
                RenderTransform = overlayTransform,
                Transitions = overlayTransitions,
                Child = new TextBlock { Text = "Busy" },
            };
            scope.Register(LoadingOverlay.OverlayPartName, overlayBorder);

            return new Panel
            {
                Children = { presenter, overlayBorder },
            };
        });

    private sealed class RecordingLoadingTransition : IOverlayTransition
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

    private sealed class CustomLoadingOverlay : LoadingOverlay
    {
        public int OpeningCount { get; private set; }
        public int OpenedCount { get; private set; }
        public int ClosingCount { get; private set; }
        public int ClosedCount { get; private set; }

        protected override void OnOpening()
        {
            OpeningCount++;
            base.OnOpening();
        }

        protected override void OnOpened()
        {
            OpenedCount++;
            base.OnOpened();
        }

        protected override void OnClosing()
        {
            ClosingCount++;
            base.OnClosing();
        }

        protected override void OnClosed()
        {
            ClosedCount++;
            base.OnClosed();
        }
    }

    private sealed class CustomLoadingService(LoadingServiceOptions? options) : LoadingService(options)
    {
        public int SyncCount { get; private set; }

        protected override void SynchronizeHost(ILoadingHost host, IReadOnlyList<LoadingPresentation> presentations)
        {
            SyncCount++;
            base.SynchronizeHost(host, presentations);
        }
    }

    private static async Task FlushDispatcherAsync()
    {
        await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
    }

    private sealed class RecordingLoadingHostService : ILoadingHostService
    {
        public ILoadingHost? AttachedHost { get; private set; }

        public string? AttachedHostId { get; private set; }

        public bool WasDetached { get; private set; }

        public ILoadingSession Show(LoadingRequest? request = null) => new RecordingLoadingSession();

        public ILoadingSession Show(LoadingRequest? request, CancellationToken cancellationToken) =>
            new RecordingLoadingSession();

        public void Attach(ILoadingHost host, string hostId)
        {
            AttachedHost = host;
            AttachedHostId = hostId;
        }

        public void Detach(ILoadingHost host, string hostId)
        {
            WasDetached = ReferenceEquals(AttachedHost, host) && AttachedHostId == hostId;
        }
    }

    private sealed class RecordingLoadingSession : ILoadingSession
    {
        public bool IsClosed { get; private set; }

        public bool Close()
        {
            if (IsClosed)
            {
                return false;
            }

            IsClosed = true;
            return true;
        }

        public void Dispose() => Close();
    }

    [AvaloniaFact]
    public async Task LoadingOverlay_reopens_visibly_with_animation_without_stale_compositor_opacity()
    {
        var service = new LoadingService();
        var overlay = new LoadingOverlay
        {
            Service = service,
            IsAnimationEnabled = true,
            OverlayAnimationDuration = TimeSpan.FromMilliseconds(45),
            ShowDelay = TimeSpan.Zero,
            CloseDelay = TimeSpan.Zero,
            MinimumShowDuration = TimeSpan.Zero,
            Content = new Border { Background = Brushes.White },
        };
        var window = new Window { Width = 400, Height = 300, Content = overlay };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            using (service.Show(new LoadingRequest("First")))
            {
                await Task.Delay(120);
            }
            await Task.Delay(120);

            using (service.Show(new LoadingRequest("Second")))
            {
                await Task.Delay(130);
                Dispatcher.UIThread.RunJobs();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                using WriteableBitmap? bmp = window.CaptureRenderedFrame();
                Assert.NotNull(bmp);
                using ILockedFramebuffer fb = bmp!.Lock();
                byte[] row = new byte[fb.RowBytes];
                Marshal.Copy(fb.Address + (20 * fb.RowBytes), row, 0, row.Length);
                int idx = 20 * 4;
                byte channel = row[idx];
                Assert.True(channel < 210, $"Reopened LoadingOverlay scrim was invisible over white background (channel={channel}).");
            }
        }
        finally
        {
            window.Close();
        }
    }
}
