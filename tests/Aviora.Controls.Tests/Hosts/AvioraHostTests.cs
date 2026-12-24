using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Aviora.Presentation.Dialogs;
using Aviora.Presentation.Drawers;
using Aviora.Presentation.Loadings;
using Aviora.Presentation.Toasts;

namespace Aviora.Controls.Tests;

public class AvioraHostTests
{
    [Fact]
    public void AvioraHost_has_safe_defaults_and_validates_HostId()
    {
        var host = new AvioraHost();

        Assert.Equal(AvioraHost.DefaultHostId, host.HostId);
        Assert.True(host.IsHeroEnabled);
        Assert.True(host.IsDrawerEnabled);
        Assert.True(host.IsDialogEnabled);
        Assert.True(host.IsLoadingEnabled);
        Assert.True(host.IsToastEnabled);
        Assert.False(host.UseOverlayLayer);
        Assert.Throws<ArgumentException>(() => host.HostId = "   ");
        Assert.Throws<ArgumentException>(() => host.HostId = string.Empty);
    }

    [AvaloniaFact]
    public async Task Single_AvioraHost_hosts_Dialog_Drawer_Toast_Loading_and_Hero_simultaneously()
    {
        var dialogService = new DialogService();
        var drawerService = new DrawerService();
        var toastService = new ToastService();
        var loadingService = new LoadingService();

        var sourceHero = CreateSizedHero("shared-card", 10, 10, 60, 48, Brushes.Teal);
        var host = new AvioraHost
        {
            DialogService = dialogService,
            DrawerService = drawerService,
            ToastService = toastService,
            LoadingService = loadingService,
            Content = CreateCanvasWithChild(sourceHero),
        };
        var window = new Window { Width = 640, Height = 480, Content = host };

        try
        {
            window.Show();
            await FlushDispatcherAsync();

            Assert.NotNull(host.HeroHost);
            Assert.NotNull(host.Drawer);
            Assert.NotNull(host.Dialog);
            Assert.NotNull(host.LoadingOverlay);
            Assert.NotNull(host.ToastHost);

            host.Dialog!.IsAnimationEnabled = false;
            host.Drawer!.IsAnimationEnabled = false;
            host.ToastHost!.IsAnimationEnabled = false;
            host.LoadingOverlay!.IsAnimationEnabled = false;

            Task<DialogResult> dialogTask = dialogService.ShowAsync(new DialogRequest("Dialog Body"));
            Task<DrawerResult> drawerTask = drawerService.ShowAsync(new DrawerRequest("Drawer Body"));
            IToastSession toastSession = toastService.Show(new ToastRequest("Toast Body")
            {
                Duration = Timeout.InfiniteTimeSpan,
            });
            using ILoadingSession loadingSession = loadingService.Show(new LoadingRequest("Loading Body"));
            await FlushDispatcherAsync();

            Assert.True(host.Dialog.IsOpen);
            Assert.Equal("Dialog Body", host.Dialog.DialogContent);
            Assert.True(host.Drawer.IsOpen);
            Assert.Equal("Drawer Body", host.Drawer.DrawerContent);
            Assert.Single(host.ToastHost.ActiveToasts);
            Assert.Equal("Toast Body", host.ToastHost.ActiveToasts[0].Content);
            Assert.True(host.LoadingOverlay.IsOpen);
            Assert.Equal("Loading Body", host.LoadingOverlay.LoadingContent);

            // Hero transition works inside the same AvioraHost
            int flightsStarted = 0;
            host.HeroHost!.HeroFlightStarted += (_, _) => flightsStarted++;
            var destHero = CreateSizedHero("shared-card", 220, 140, 160, 120, Brushes.Coral);
            host.Content = CreateCanvasWithChild(destHero);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(1, flightsStarted);
            host.HeroHost.CancelAllFlights();

            Assert.True(dialogService.Close(result: "ok"));
            Assert.True(drawerService.Close(result: "saved"));
            Assert.True(toastSession.Dismiss());
            loadingSession.Close();
            await FlushDispatcherAsync();

            Assert.Equal("ok", (await dialogTask).GetValue<string>());
            Assert.Equal("saved", (await drawerTask).GetValue<string>());
            Assert.Equal(ToastDismissReason.Programmatic, await toastSession.Completion);
            Assert.False(host.LoadingOverlay.IsOpen);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Per_layer_IsEnabled_toggles_attach_and_detach_each_layer()
    {
        var dialogService = new DialogService();
        var drawerService = new DrawerService();
        var toastService = new ToastService();
        var loadingService = new LoadingService();

        var host = new AvioraHost
        {
            DialogService = dialogService,
            DrawerService = drawerService,
            ToastService = toastService,
            LoadingService = loadingService,
            IsDialogEnabled = false,
            IsDrawerEnabled = false,
            IsToastEnabled = false,
            IsLoadingEnabled = false,
            IsHeroEnabled = false,
            Content = new TextBlock { Text = "Content" },
        };
        var window = new Window { Width = 500, Height = 400, Content = host };

        try
        {
            window.Show();
            await FlushDispatcherAsync();

            Assert.Null(host.Dialog!.Service);
            Assert.Null(host.Drawer!.Service);
            Assert.Null(host.ToastHost!.Service);
            Assert.Null(host.LoadingOverlay!.Service);
            Assert.False(host.HeroHost!.IsAnimationEnabled);

            host.Dialog.IsAnimationEnabled = false;
            host.Drawer.IsAnimationEnabled = false;
            host.ToastHost.IsAnimationEnabled = false;
            host.LoadingOverlay.IsAnimationEnabled = false;

            // Enable each layer dynamically and confirm services now route through AvioraHost.
            host.IsDialogEnabled = true;
            host.IsDrawerEnabled = true;
            host.IsToastEnabled = true;
            host.IsLoadingEnabled = true;
            host.IsHeroEnabled = true;

            Assert.Same(dialogService, host.Dialog.Service);
            Assert.Same(drawerService, host.Drawer.Service);
            Assert.Same(toastService, host.ToastHost.Service);
            Assert.Same(loadingService, host.LoadingOverlay.Service);
            Assert.True(host.HeroHost.IsAnimationEnabled);

            Task<DialogResult> dialogTask = dialogService.ShowAsync(new DialogRequest("Enabled dialog"));
            await FlushDispatcherAsync();
            Assert.True(host.Dialog.IsOpen);

            // Disabling dialog detaches service and closes the active dialog cleanly.
            host.IsDialogEnabled = false;
            await FlushDispatcherAsync();

            Assert.Null(host.Dialog.Service);
            Assert.False(host.Dialog.IsOpen);
            Assert.Equal(DialogCloseReason.HostDetached, (await dialogTask).Reason);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task UseOverlayLayer_mounts_overlays_into_TopLevel_OverlayLayer_and_cleans_up_on_toggle_and_detach()
    {
        var dialogService = new DialogService();
        var drawerService = new DrawerService();
        var toastService = new ToastService();
        var loadingService = new LoadingService();

        var host = new AvioraHost
        {
            DialogService = dialogService,
            DrawerService = drawerService,
            ToastService = toastService,
            LoadingService = loadingService,
            UseOverlayLayer = true,
            Content = new TextBlock { Text = "Main Page" },
        };
        var layerManager = new VisualLayerManager { EnableOverlayLayer = true, Child = host };
        var window = new Window { Width = 640, Height = 480, Content = layerManager };

        try
        {
            window.Show();
            await FlushDispatcherAsync();

            OverlayLayer? overlayLayer = OverlayLayer.GetOverlayLayer(host);
            Assert.NotNull(overlayLayer);
            Assert.True(host.IsMountedInOverlayLayer);
            Assert.Single(overlayLayer!.Children);

            ToastHost? mountedToastHost = host.ToastHost;
            Assert.NotNull(mountedToastHost);
            Assert.Same(mountedToastHost, overlayLayer.Children[0]);
            Assert.Equal(overlayLayer.Bounds.Width, mountedToastHost!.Width);
            Assert.Equal(overlayLayer.Bounds.Height, mountedToastHost.Height);

            host.Dialog!.IsAnimationEnabled = false;
            host.Drawer!.IsAnimationEnabled = false;
            host.ToastHost!.IsAnimationEnabled = false;
            host.LoadingOverlay!.IsAnimationEnabled = false;

            Task<DialogResult> dialogTask = dialogService.ShowAsync(new DialogRequest("Overlay Dialog"));
            IToastSession toastSession = toastService.Show(new ToastRequest("Overlay Toast")
            {
                Duration = Timeout.InfiniteTimeSpan,
            });
            using ILoadingSession loadingSession = loadingService.Show(new LoadingRequest("Overlay Loading"));
            await FlushDispatcherAsync();

            Assert.True(host.Dialog.IsOpen);
            Assert.Single(host.ToastHost.ActiveToasts);
            Assert.True(host.LoadingOverlay.IsOpen);

            Assert.True(dialogService.Close(result: "closed"));
            Assert.True(toastSession.Dismiss());
            loadingSession.Close();
            await FlushDispatcherAsync();
            Assert.Equal("closed", (await dialogTask).GetValue<string>());

            // Switching UseOverlayLayer back to false removes overlay stack and re-attaches inline hosts.
            host.UseOverlayLayer = false;
            await FlushDispatcherAsync();

            Assert.False(host.IsMountedInOverlayLayer);
            Assert.Empty(overlayLayer.Children);
            Assert.Same(dialogService, host.Dialog!.Service);

            // Re-enabling UseOverlayLayer re-mounts cleanly, then window.Close() detaches and cleans up.
            host.UseOverlayLayer = true;
            await FlushDispatcherAsync();
            Assert.True(host.IsMountedInOverlayLayer);
            Assert.Single(overlayLayer.Children);

            window.Close();
            await FlushDispatcherAsync();
            Assert.False(host.IsMountedInOverlayLayer);
            Assert.Empty(overlayLayer.Children);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task AvioraHost_forwards_Hero_configuration_properties_declaratively_and_dynamically()
    {
        var customEasing = new QuadraticEaseOut();
        var host = new AvioraHost
        {
            HeroDuration = TimeSpan.FromMilliseconds(450),
            HeroFlightMode = HeroFlightMode.Linear,
            HeroShuttleMode = HeroShuttleMode.Direct,
            HeroEasing = customEasing,
            Content = new TextBlock { Text = "Hero Host Content" },
        };
        var window = new Window { Width = 500, Height = 400, Content = host };

        try
        {
            Assert.Throws<ArgumentException>(() => host.HeroDuration = TimeSpan.FromMilliseconds(-1));

            window.Show();
            await FlushDispatcherAsync();

            Assert.NotNull(host.HeroHost);
            Assert.Equal(TimeSpan.FromMilliseconds(450), host.HeroHost!.Duration);
            Assert.Equal(HeroFlightMode.Linear, host.HeroHost.FlightMode);
            Assert.Equal(HeroShuttleMode.Direct, host.HeroHost.ShuttleMode);
            Assert.Same(customEasing, host.HeroHost.Easing);

            host.HeroDuration = TimeSpan.FromMilliseconds(180);
            host.HeroFlightMode = HeroFlightMode.Arc;
            host.HeroShuttleMode = HeroShuttleMode.Snapshot;
            host.HeroEasing = null;

            Assert.Equal(TimeSpan.FromMilliseconds(180), host.HeroHost.Duration);
            Assert.Equal(HeroFlightMode.Arc, host.HeroHost.FlightMode);
            Assert.Equal(HeroShuttleMode.Snapshot, host.HeroHost.ShuttleMode);
            Assert.NotNull(host.HeroHost.Easing);
            Assert.NotSame(customEasing, host.HeroHost.Easing);
        }
        finally
        {
            window.Close();
        }
    }

    private static Hero CreateSizedHero(string tag, double left, double top, double width, double height, IBrush fill)
    {
        Hero hero = new()
        {
            Tag = tag,
            Width = width,
            Height = height,
            CornerRadius = new CornerRadius(8),
            Content = new Border
            {
                Background = fill,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
            },
        };
        Canvas.SetLeft(hero, left);
        Canvas.SetTop(hero, top);
        return hero;
    }

    private static Canvas CreateCanvasWithChild(Control child)
    {
        Canvas canvas = new();
        canvas.Children.Add(child);
        return canvas;
    }

    private static async Task FlushDispatcherAsync()
    {
        await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
    }
}
