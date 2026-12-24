using System.Reflection;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Rendering.Composition;
using Avalonia.Threading;

namespace Aviora.Controls.Tests;

public class HeroTests
{
    [Fact]
    public void Interpolate_rect_linear_matches_endpoints_and_midpoint()
    {
        Rect from = new(10, 20, 40, 40);
        Rect to = new(110, 220, 140, 80);

        Assert.Equal(from, HeroHost.InterpolateRect(from, to, 0, HeroFlightMode.Linear));
        Assert.Equal(to, HeroHost.InterpolateRect(from, to, 1, HeroFlightMode.Linear));
        Assert.Equal(new Rect(60, 120, 90, 60), HeroHost.InterpolateRect(from, to, 0.5, HeroFlightMode.Linear));
    }

    [Fact]
    public void Interpolate_rect_arc_matches_endpoints_and_curves_midpoint()
    {
        Rect from = new(0, 0, 40, 40);
        Rect to = new(200, 0, 40, 40);

        Assert.Equal(from, HeroHost.InterpolateRect(from, to, 0, HeroFlightMode.Arc));
        Assert.Equal(to, HeroHost.InterpolateRect(from, to, 1, HeroFlightMode.Arc));

        Rect mid = HeroHost.InterpolateRect(from, to, 0.5, HeroFlightMode.Arc);
        Assert.Equal(120, mid.Center.X, 3);
        Assert.True(mid.Center.Y > from.Center.Y);
    }

    [Fact]
    public void Interpolate_corner_radius_interpolates_each_corner()
    {
        CornerRadius from = new(28, 28, 28, 28);
        CornerRadius to = new(8, 12, 16, 4);

        CornerRadius mid = HeroHost.InterpolateCornerRadius(from, to, 0.5);
        Assert.Equal(18, mid.TopLeft, 3);
        Assert.Equal(20, mid.TopRight, 3);
        Assert.Equal(22, mid.BottomRight, 3);
        Assert.Equal(16, mid.BottomLeft, 3);
    }

    [AvaloniaFact]
    public void Swapping_content_with_matching_hero_tags_starts_and_completes_flight()
    {
        Hero sourceHero = CreateSizedHero("card-1", 10, 20, 80, 60, Brushes.Teal);
        HeroHost host = new()
        {
            Duration = TimeSpan.FromMilliseconds(250),
            Content = CreateCanvasWithChild(sourceHero),
        };

        Window window = new() { Width = 600, Height = 400, Content = host };
        HeroFlightEventArgs? started = null;
        HeroFlightEventArgs? completed = null;
        host.HeroFlightStarted += (_, args) => started = args;
        host.HeroFlightCompleted += (_, args) => completed = args;

        window.Show();
        Dispatcher.UIThread.RunJobs();

        Hero destHero = CreateSizedHero("card-1", 260, 140, 220, 120, Brushes.Coral);
        host.Content = CreateCanvasWithChild(destHero);
        Dispatcher.UIThread.RunJobs();

        Assert.NotNull(started);
        Assert.Equal("card-1", started!.Tag);
        Assert.Equal(new Rect(10, 20, 80, 60), started.SourceBounds);
        Assert.Equal(new Rect(260, 140, 220, 120), started.DestinationBounds);
        Assert.Equal(1, host.ActiveFlightCount);
        Assert.Equal(0, destHero.Opacity);

        Canvas? overlay = host.GetTemplateDescendants().OfType<Canvas>().FirstOrDefault(c => c.Name == HeroHost.OverlayLayerPartName);
        Assert.NotNull(overlay);
        Assert.Single(overlay!.Children);

        host.CancelAllFlights();
        Assert.Equal(0, host.ActiveFlightCount);
        Assert.Equal(1, destHero.Opacity);
        Assert.Empty(overlay.Children);
        Assert.NotNull(completed);
        Assert.Equal("card-1", completed!.Tag);

        window.Close();
    }

    [AvaloniaFact]
    public void Toggling_is_visible_between_matching_heroes_starts_flight()
    {
        Hero compactHero = CreateSizedHero("avatar", 20, 20, 48, 48, Brushes.SteelBlue);
        Hero expandedHero = CreateSizedHero("avatar", 180, 100, 160, 120, Brushes.SteelBlue);
        expandedHero.IsVisible = false;

        Canvas canvas = new();
        canvas.Children.Add(compactHero);
        canvas.Children.Add(expandedHero);

        HeroHost host = new() { Content = canvas };
        Window window = new() { Width = 600, Height = 400, Content = host };

        int startedCount = 0;
        host.HeroFlightStarted += (_, _) => startedCount++;

        window.Show();
        Dispatcher.UIThread.RunJobs();

        compactHero.IsVisible = false;
        expandedHero.IsVisible = true;
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(1, startedCount);
        Assert.Equal(1, host.ActiveFlightCount);
        Assert.Equal(0, expandedHero.Opacity);

        host.CancelAllFlights();
        window.Close();
    }

    [AvaloniaFact]
    public void Non_matching_tags_or_disabled_animation_do_not_start_flight()
    {
        Hero sourceHero = CreateSizedHero("alpha", 10, 10, 60, 60, Brushes.Teal);
        HeroHost host = new() { Content = CreateCanvasWithChild(sourceHero) };
        Window window = new() { Width = 600, Height = 400, Content = host };

        int startedCount = 0;
        host.HeroFlightStarted += (_, _) => startedCount++;

        window.Show();
        Dispatcher.UIThread.RunJobs();

        Hero mismatchHero = CreateSizedHero("beta", 200, 120, 100, 80, Brushes.Orange);
        host.Content = CreateCanvasWithChild(mismatchHero);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(0, startedCount);
        Assert.Equal(0, host.ActiveFlightCount);

        host.IsAnimationEnabled = false;
        Hero matchingHero = CreateSizedHero("beta", 300, 160, 120, 90, Brushes.Purple);
        host.Content = CreateCanvasWithChild(matchingHero);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(0, startedCount);
        Assert.Equal(0, host.ActiveFlightCount);
        Assert.Equal(1, matchingHero.Opacity);

        window.Close();
    }

    [AvaloniaFact]
    public void Custom_shuttle_template_is_used_when_specified()
    {
        Hero sourceHero = CreateSizedHero("custom", 10, 10, 50, 50, Brushes.Green);
        HeroHost host = new() { Content = CreateCanvasWithChild(sourceHero) };
        Window window = new() { Width = 600, Height = 400, Content = host };

        window.Show();
        Dispatcher.UIThread.RunJobs();

        Hero destHero = CreateSizedHero("custom", 200, 150, 100, 100, Brushes.Red);
        destHero.ShuttleTemplate = new FuncDataTemplate<object?>((_, _) => new TextBlock { Name = "CustomShuttleText", Text = "Flying" });

        host.Content = CreateCanvasWithChild(destHero);
        Dispatcher.UIThread.RunJobs();

        Canvas? overlay = host.GetTemplateDescendants().OfType<Canvas>().FirstOrDefault(c => c.Name == HeroHost.OverlayLayerPartName);
        Assert.NotNull(overlay);
        Border shuttle = Assert.IsType<Border>(Assert.Single(overlay!.Children));
        TextBlock text = Assert.IsType<TextBlock>(shuttle.Child);
        Assert.Equal("CustomShuttleText", text.Name);
        Assert.Equal(0, host.SnapshotCaptureCount);

        host.CancelAllFlights();
        window.Close();
    }

    [AvaloniaFact]
    public void Hero_transition_control_swaps_content_and_triggers_hero_flight()
    {
        Hero sourceHero = CreateSizedHero("page-hero", 10, 10, 60, 60, Brushes.Teal);
        HeroTransitionControl transition = new()
        {
            TransitionDuration = TimeSpan.FromMilliseconds(200),
            Content = CreateCanvasWithChild(sourceHero),
        };
        HeroHost host = new() { Content = transition };
        Window window = new() { Width = 600, Height = 400, Content = host };

        int started = 0;
        host.HeroFlightStarted += (_, _) => started++;

        window.Show();
        Dispatcher.UIThread.RunJobs();

        Hero destHero = CreateSizedHero("page-hero", 200, 120, 160, 100, Brushes.Coral);
        transition.Content = CreateCanvasWithChild(destHero);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(1, started);
        Assert.Equal(1, host.ActiveFlightCount);

        host.CancelAllFlights();
        window.Close();
    }

    [AvaloniaFact]
    public void Hero_overlay_open_and_close_triggers_enter_and_exit_flights()
    {
        Hero sourceHero = CreateSizedHero("fs-1", 20, 20, 80, 60, Brushes.Teal);
        Hero overlayHero = CreateSizedHero("fs-1", 40, 40, 480, 300, Brushes.Teal);

        HeroOverlay overlay = new()
        {
            TransitionDuration = TimeSpan.FromMilliseconds(220),
            Content = CreateCanvasWithChild(overlayHero),
        };

        Grid root = new();
        root.Children.Add(CreateCanvasWithChild(sourceHero));
        root.Children.Add(overlay);

        HeroHost host = new() { Content = root };
        Window window = new() { Width = 600, Height = 400, Content = host };

        List<HeroFlightEventArgs> flights = [];
        host.HeroFlightStarted += (_, args) => flights.Add(args);

        window.Show();
        Dispatcher.UIThread.RunJobs();

        // Enter fullscreen
        overlay.IsOpen = true;
        Dispatcher.UIThread.RunJobs();

        Assert.True(overlay.IsVisible);
        Assert.Single(flights);
        Assert.Equal(new Rect(20, 20, 80, 60), flights[0].SourceBounds);
        Assert.Equal(new Rect(40, 40, 480, 300), flights[0].DestinationBounds);

        host.CancelAllFlights();

        // Exit fullscreen
        overlay.IsOpen = false;
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(2, flights.Count);
        Assert.Equal(new Rect(40, 40, 480, 300), flights[1].SourceBounds);
        Assert.Equal(new Rect(20, 20, 80, 60), flights[1].DestinationBounds);

        host.CancelAllFlights();
        window.Close();
    }

    [AvaloniaFact]
    public void Large_fullscreen_flight_attaches_composition_visual_without_ui_corner_loop()
    {
        Hero sourceHero = CreateSizedHero("fs-comp", 20, 20, 200, 120, Brushes.Teal);
        Hero overlayHero = CreateSizedHero("fs-comp", 40, 40, 520, 320, Brushes.Teal);
        overlayHero.CornerRadius = new CornerRadius(20);

        HeroOverlay overlay = new()
        {
            TransitionDuration = TimeSpan.FromMilliseconds(220),
            Content = CreateCanvasWithChild(overlayHero),
        };

        Grid root = new();
        root.Children.Add(CreateCanvasWithChild(sourceHero));
        root.Children.Add(overlay);

        HeroHost host = new() { Content = root };
        Window window = new() { Width = 600, Height = 400, Content = host };

        window.Show();
        Dispatcher.UIThread.RunJobs();

        overlay.IsOpen = true;
        Dispatcher.UIThread.RunJobs();

        Canvas? overlayLayer = host.GetTemplateDescendants().OfType<Canvas>().FirstOrDefault(c => c.Name == HeroHost.OverlayLayerPartName);
        Assert.NotNull(overlayLayer);
        Border shuttle = Assert.IsType<Border>(Assert.Single(overlayLayer!.Children));
        Assert.NotNull(ElementComposition.GetElementVisual(shuttle));

        host.CancelAllFlights();
        window.Close();
    }

    [AvaloniaFact]
    public void Direct_shuttle_mode_runs_fullscreen_enter_and_exit_with_zero_snapshots()
    {
        Hero sourceHero = CreateSizedHero("video-1", 20, 20, 200, 120, Brushes.Teal);
        Hero overlayHero = CreateSizedHero("video-1", 40, 40, 520, 320, Brushes.Teal);
        sourceHero.ShuttleMode = HeroShuttleMode.Direct;
        overlayHero.ShuttleMode = HeroShuttleMode.Direct;

        HeroOverlay overlay = new()
        {
            TransitionDuration = TimeSpan.FromMilliseconds(220),
            Content = CreateCanvasWithChild(overlayHero),
        };

        Grid root = new();
        root.Children.Add(CreateCanvasWithChild(sourceHero));
        root.Children.Add(overlay);

        HeroHost host = new() { Content = root };
        Window window = new() { Width = 600, Height = 400, Content = host };

        List<HeroFlightEventArgs> flights = [];
        host.HeroFlightStarted += (_, args) => flights.Add(args);

        window.Show();
        Dispatcher.UIThread.RunJobs();

        // Enter fullscreen: animates overlayHero directly, zero snapshots, zero overlay shuttles.
        overlay.IsOpen = true;
        Dispatcher.UIThread.RunJobs();

        Canvas? overlayLayer = host.GetTemplateDescendants().OfType<Canvas>().FirstOrDefault(c => c.Name == HeroHost.OverlayLayerPartName);
        Assert.NotNull(overlayLayer);
        Assert.Single(flights);
        Assert.Equal(1, host.ActiveFlightCount);
        Assert.Equal(0, host.SnapshotCaptureCount);
        Assert.Empty(overlayLayer!.Children);
        Assert.True(overlayHero.IsDirectFlightActive);
        Assert.Equal(1, overlayHero.Opacity);
        Assert.Equal(0, sourceHero.Opacity);

        host.CancelAllFlights();
        Assert.False(overlayHero.IsDirectFlightActive);
        Assert.Equal(1, sourceHero.Opacity);

        // Exit fullscreen: animates overlayHero directly back to sourceHero, zero snapshots.
        overlay.IsOpen = false;
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(2, flights.Count);
        Assert.Equal(1, host.ActiveFlightCount);
        Assert.Equal(0, host.SnapshotCaptureCount);
        Assert.Empty(overlayLayer.Children);
        Assert.True(overlayHero.IsDirectFlightActive);
        Assert.Equal(1, overlayHero.Opacity);
        Assert.Equal(0, sourceHero.Opacity);

        host.CancelAllFlights();
        Assert.False(overlayHero.IsDirectFlightActive);
        Assert.Equal(1, sourceHero.Opacity);
        window.Close();
    }

    [AvaloniaFact]
    public void Toggling_is_visible_false_still_captures_source_snapshot()
    {
        Hero compactHero = CreateSizedHero("avatar-vis", 20, 20, 48, 48, Brushes.SteelBlue);
        Hero expandedHero = CreateSizedHero("avatar-vis", 180, 100, 160, 120, Brushes.Coral);
        expandedHero.IsVisible = false;

        Canvas canvas = new();
        canvas.Children.Add(compactHero);
        canvas.Children.Add(expandedHero);

        HeroHost host = new() { Content = canvas };
        Window window = new() { Width = 600, Height = 400, Content = host };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            compactHero.IsVisible = false;
            expandedHero.IsVisible = true;
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(1, host.ActiveFlightCount);
            Assert.Equal(2, host.SnapshotCaptureCount);

            Canvas? overlay = host.GetTemplateDescendants()
                .OfType<Canvas>()
                .FirstOrDefault(c => c.Name == HeroHost.OverlayLayerPartName);
            Assert.NotNull(overlay);
            Border shuttle = Assert.IsType<Border>(Assert.Single(overlay!.Children));
            Panel container = Assert.IsType<Panel>(shuttle.Child);
            Assert.Equal(2, container.Children.OfType<Image>().Count());

            host.CancelAllFlights();
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Multi_hero_transition_hides_and_restores_all_departing_heroes()
    {
        Hero heroA = CreateSizedHero("multi-a", 10, 10, 60, 60, Brushes.Teal);
        heroA.Opacity = 0.9;
        Hero heroB = CreateSizedHero("multi-b", 100, 10, 60, 60, Brushes.SteelBlue);
        heroB.Opacity = 0.75;

        Canvas sourcePage = new();
        sourcePage.Children.Add(heroA);
        sourcePage.Children.Add(heroB);

        HeroTransitionControl transition = new()
        {
            TransitionDuration = TimeSpan.FromMilliseconds(200),
            Content = sourcePage,
        };
        HeroHost host = new() { Content = transition };
        Window window = new() { Width = 600, Height = 400, Content = host };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            Hero destA = CreateSizedHero("multi-a", 200, 120, 120, 90, Brushes.Coral);
            Hero destB = CreateSizedHero("multi-b", 350, 120, 120, 90, Brushes.Orange);
            Canvas destPage = new();
            destPage.Children.Add(destA);
            destPage.Children.Add(destB);

            transition.Content = destPage;
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(2, host.ActiveFlightCount);
            Assert.Equal(0.9, heroA.Opacity);
            Assert.Equal(0.75, heroB.Opacity);

            host.CancelAllFlights();
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Hero_overlay_synchronizes_visual_opacity_after_open_and_close()
    {
        HeroOverlay overlay = new()
        {
            TransitionDuration = TimeSpan.FromMilliseconds(40),
            Content = new Border { Background = Brushes.Teal, Width = 200, Height = 120 },
        };
        Window window = new() { Width = 600, Height = 400, Content = overlay };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            overlay.IsOpen = true;
            await Task.Delay(100);
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);

            Border backdrop = overlay.GetTemplateDescendants()
                .OfType<Border>()
                .Single(control => control.Name == HeroOverlay.BackdropPartName);
            ContentControl presenter = overlay.GetTemplateDescendants()
                .OfType<ContentControl>()
                .Single(control => control.Name == HeroOverlay.PresenterPartName);

            Assert.True(overlay.IsVisible);
            Assert.Equal(1.0, backdrop.Opacity);
            Assert.Equal(1.0, presenter.Opacity);

            overlay.IsOpen = false;
            await Task.Delay(100);
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);

            Assert.False(overlay.IsVisible);
            Assert.Equal(0.0, backdrop.Opacity);
            Assert.Equal(0.0, presenter.Opacity);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Direct_shuttle_mode_does_not_decrement_unrelated_destination_hide_count()
    {
        Hero sourceHero = CreateSizedHero("video-hide", 20, 20, 200, 120, Brushes.Teal);
        Hero overlayHero = CreateSizedHero("video-hide", 40, 40, 520, 320, Brushes.Teal);
        sourceHero.ShuttleMode = HeroShuttleMode.Direct;
        overlayHero.ShuttleMode = HeroShuttleMode.Direct;

        HeroOverlay overlay = new()
        {
            TransitionDuration = TimeSpan.FromMilliseconds(220),
            Content = CreateCanvasWithChild(overlayHero),
        };

        Grid root = new();
        root.Children.Add(CreateCanvasWithChild(sourceHero));
        root.Children.Add(overlay);

        HeroHost host = new() { Content = root };
        Window window = new() { Width = 600, Height = 400, Content = host };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            overlayHero.BeginFlightPlaceholderHide();
            Assert.Equal(0, overlayHero.Opacity);

            overlay.IsOpen = true;
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(1, host.ActiveFlightCount);
            Assert.True(overlayHero.IsDirectFlightActive);

            host.CancelAllFlights();

            Assert.Equal(0, overlayHero.Opacity);
            overlayHero.EndFlightPlaceholderHide();
            Assert.Equal(1, overlayHero.Opacity);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Hero_does_not_subscribe_to_window_LayoutUpdated_and_tracks_tag_registry_accurately()
    {
        Hero hero = CreateSizedHero("tag-a", 20, 20, 80, 60, Brushes.Teal);
        HeroHost host = new() { Content = CreateCanvasWithChild(hero) };
        Window window = new() { Width = 600, Height = 400, Content = host };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            FieldInfo? layoutUpdatedField = typeof(Layoutable).GetField(
                "_layoutUpdated",
                BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo? viewportChangedField = typeof(Layoutable).GetField(
                "_effectiveViewportChanged",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(layoutUpdatedField);
            Assert.NotNull(viewportChangedField);
            Assert.Null(layoutUpdatedField!.GetValue(hero));
            Assert.NotNull(viewportChangedField!.GetValue(hero));

            Assert.True(host.IsHeroRegistered("tag-a", hero));
            Assert.Equal(1, host.RegisteredTagCount);

            hero.Tag = "tag-b";
            Dispatcher.UIThread.RunJobs();

            Assert.False(host.IsHeroRegistered("tag-a", hero));
            Assert.True(host.IsHeroRegistered("tag-b", hero));
            Assert.Equal(1, host.RegisteredTagCount);

            hero.IsHeroEnabled = false;
            Dispatcher.UIThread.RunJobs();

            Assert.False(host.IsHeroRegistered("tag-b", hero));
            Assert.Equal(0, host.RegisteredTagCount);

            hero.IsHeroEnabled = true;
            Dispatcher.UIThread.RunJobs();
            Assert.True(host.IsHeroRegistered("tag-b", hero));

            host.Content = null;
            Dispatcher.UIThread.RunJobs();
            Assert.False(host.IsHeroRegistered("tag-b", hero));
            Assert.Equal(0, host.RegisteredTagCount);
            Assert.Null(viewportChangedField.GetValue(hero));
        }
        finally
        {
            window.Close();
        }
    }

    [Fact]
    public void Overshoot_easing_is_preserved_in_hero_interpolation_and_arc_density_is_high()
    {
        Rect from = new(10, 20, 60, 40);
        Rect to = new(210, 120, 160, 140);

        OvershootEasing customOvershoot = new(1.2);
        Rect linearOvershoot = HeroHost.EvaluateFlightRect(from, to, 0.5, HeroFlightMode.Linear, customOvershoot);
        Assert.True(linearOvershoot.X > to.X);
        Assert.True(linearOvershoot.Width > to.Width);
        Assert.True(linearOvershoot.Height > to.Height);

        BackEaseOut backEaseOut = new();
        double sampleT = 0.7;
        Assert.True(backEaseOut.Ease(sampleT) > 1.0);
        Rect arcOvershoot = HeroHost.EvaluateFlightRect(from, to, sampleT, HeroFlightMode.Arc, backEaseOut);
        Assert.True(arcOvershoot.Width > to.Width);
        Assert.True(arcOvershoot.Height > to.Height);

        Assert.InRange(HeroHost.FlightKeyframeSteps, 24, 32);
    }

    [AvaloniaFact]
    public void Hero_transition_control_MaxSnapshotSize_caps_snapshot_pixel_dimensions()
    {
        HeroTransitionControl transition = new()
        {
            Width = 400,
            Height = 200,
            MaxSnapshotSize = 128,
            TransitionDuration = TimeSpan.FromMilliseconds(160),
            Content = new Border { Background = Brushes.Teal },
        };
        Window window = new() { Width = 500, Height = 300, Content = transition };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            transition.Content = new Border { Background = Brushes.Coral };
            Dispatcher.UIThread.RunJobs();

            Assert.NotNull(transition.LastSnapshotPixelSize);
            PixelSize pixelSize = transition.LastSnapshotPixelSize!.Value;
            Assert.True(pixelSize.Width <= 128);
            Assert.True(pixelSize.Height <= 128);
            Assert.Equal(128, pixelSize.Width);
            Assert.Equal(64, pixelSize.Height);

            Assert.Throws<ArgumentException>(() => transition.MaxSnapshotSize = -1);
            Assert.Throws<ArgumentException>(() => transition.MaxSnapshotSize = double.NaN);
            Assert.Throws<ArgumentException>(() => transition.MaxSnapshotSize = double.PositiveInfinity);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void HeroHost_protected_virtual_BuildShuttleVisual_and_InterpolateRect_hooks_are_invoked()
    {
        Hero sourceHero = CreateSizedHero("hook-card", 10, 20, 80, 60, Brushes.Teal);
        CustomHeroHost host = new()
        {
            Duration = TimeSpan.FromMilliseconds(220),
            ArcHeight = 48.0,
            Content = CreateCanvasWithChild(sourceHero),
        };
        Window window = new() { Width = 600, Height = 400, Content = host };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            Hero destHero = CreateSizedHero("hook-card", 260, 140, 200, 100, Brushes.Coral);
            host.Content = CreateCanvasWithChild(destHero);
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(1, host.BuildShuttleCallCount);
            Assert.True(host.InterpolateRectCallCount > 0);
            Assert.Equal(48.0, host.LastArcHeight);

            Canvas? overlay = host.GetTemplateDescendants()
                .OfType<Canvas>()
                .FirstOrDefault(c => c.Name == HeroHost.OverlayLayerPartName);
            Assert.NotNull(overlay);
            Border shuttle = Assert.IsType<Border>(Assert.Single(overlay!.Children));
            TextBlock customVisual = Assert.IsType<TextBlock>(shuttle.Child);
            Assert.Equal("CustomHookShuttle", customVisual.Name);

            host.CancelAllFlights();
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void HeroOverlay_invokes_OnOpening_and_OnClosed_and_traps_focus_inside_presenter()
    {
        var overlay = new CustomHeroOverlay
        {
            IsAnimationEnabled = false,
            Content = new Button { Content = "Close overlay" },
        };
        var window = new Window { Width = 500, Height = 400, Content = overlay };

        try
        {
            window.Show();
            overlay.ApplyTemplate();
            Dispatcher.UIThread.RunJobs();

            ContentControl presenter = overlay.GetTemplateDescendants()
                .OfType<ContentControl>()
                .Single(c => c.Name == HeroOverlay.PresenterPartName);
            KeyboardNavigation.SetTabNavigation(presenter, KeyboardNavigationMode.Continue);

            overlay.IsOpen = true;
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(1, overlay.OpeningCount);
            Assert.Equal(0, overlay.ClosedCount);
            Assert.Equal(KeyboardNavigationMode.Cycle, KeyboardNavigation.GetTabNavigation(presenter));

            overlay.IsOpen = false;
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(1, overlay.ClosedCount);
            Assert.Equal(KeyboardNavigationMode.Continue, KeyboardNavigation.GetTabNavigation(presenter));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void HeroHost_ActiveFlightCountProperty_notifies_on_flight_start_and_finish()
    {
        Hero sourceHero = CreateSizedHero("count-card", 10, 20, 80, 60, Brushes.Teal);
        HeroHost host = new()
        {
            Duration = TimeSpan.FromMilliseconds(250),
            Content = CreateCanvasWithChild(sourceHero),
        };
        Window window = new() { Width = 600, Height = 400, Content = host };

        List<int> observedCounts = [];
        List<(int OldValue, int NewValue)> propertyChanges = [];
        using IDisposable subscription = host.GetObservable(HeroHost.ActiveFlightCountProperty)
            .Subscribe(new RecordingObserver<int>(observedCounts));
        host.PropertyChanged += (_, args) =>
        {
            if (args.Property == HeroHost.ActiveFlightCountProperty)
            {
                propertyChanges.Add((args.GetOldValue<int>(), args.GetNewValue<int>()));
            }
        };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            Hero destHero = CreateSizedHero("count-card", 260, 140, 220, 120, Brushes.Coral);
            host.Content = CreateCanvasWithChild(destHero);
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(1, host.ActiveFlightCount);
            Assert.Equal(1, host.GetValue(HeroHost.ActiveFlightCountProperty));

            host.CancelAllFlights();

            Assert.Equal(0, host.ActiveFlightCount);
            Assert.Equal(0, host.GetValue(HeroHost.ActiveFlightCountProperty));
            Assert.Equal([0, 1, 0], observedCounts);
            Assert.Equal([(0, 1), (1, 0)], propertyChanges);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void HeroOverlay_OverlayBrush_binds_to_backdrop_border()
    {
        IBrush expectedBrush = Brushes.MediumSlateBlue;
        HeroOverlay overlay = new()
        {
            IsAnimationEnabled = false,
            OverlayBrush = expectedBrush,
            Content = new Border(),
        };
        Window window = new() { Width = 500, Height = 400, Content = overlay };

        try
        {
            window.Show();
            overlay.ApplyTemplate();
            Dispatcher.UIThread.RunJobs();

            Border backdrop = overlay.GetTemplateDescendants()
                .OfType<Border>()
                .Single(border => border.Name == HeroOverlay.BackdropPartName);

            Assert.Same(expectedBrush, overlay.OverlayBrush);
            Assert.Same(expectedBrush, overlay.GetValue(HeroOverlay.OverlayBrushProperty));
            Assert.Same(expectedBrush, backdrop.Background);
        }
        finally
        {
            window.Close();
        }
    }

    private sealed class RecordingObserver<T>(List<T> values) : IObserver<T>
    {
        public void OnCompleted()
        {
        }

        public void OnError(Exception error)
        {
        }

        public void OnNext(T value) => values.Add(value);
    }

    private sealed class CustomHeroHost : HeroHost
    {
        public int BuildShuttleCallCount { get; private set; }
        public int InterpolateRectCallCount { get; private set; }
        public double LastArcHeight { get; private set; }

        protected override Control BuildShuttleVisual(
            Hero? sourceHero,
            Hero destinationHero,
            RenderTargetBitmap? snapshot)
        {
            BuildShuttleCallCount++;
            return new TextBlock { Name = "CustomHookShuttle", Text = "Custom" };
        }

        protected override Rect InterpolateRect(
            Rect from,
            Rect to,
            double progress,
            HeroFlightMode mode,
            double arcHeight)
        {
            InterpolateRectCallCount++;
            LastArcHeight = arcHeight;
            return base.InterpolateRect(from, to, progress, mode, arcHeight);
        }
    }

    private sealed class CustomHeroOverlay : HeroOverlay
    {
        public int OpeningCount { get; private set; }
        public int ClosedCount { get; private set; }

        protected override void OnOpening()
        {
            OpeningCount++;
            base.OnOpening();
        }

        protected override void OnClosed()
        {
            ClosedCount++;
            base.OnClosed();
        }
    }

    private sealed class OvershootEasing(double peak) : Easing
    {
        public override double Ease(double progress) => progress switch
        {
            <= 0.0 => 0.0,
            >= 1.0 => 1.0,
            _ => peak,
        };
    }

    private static Hero CreateSizedHero(string tag, double left, double top, double width, double height, IBrush fill)
    {
        Hero hero = new()
        {
            Tag = tag,
            Width = width,
            Height = height,
            CornerRadius = new CornerRadius(12),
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

    [AvaloniaFact]
    public async Task HeroOverlay_reopen_after_direct_exit_flight_renders_full_size_without_stale_compositor_transform()
    {
        var sourceHero = new Hero
        {
            Tag = "reopen-direct",
            Width = 120,
            Height = 80,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(16),
            Content = new Border { Background = Brushes.OrangeRed },
        };
        var overlayHero = new Hero
        {
            Tag = "reopen-direct",
            Content = new Border { Background = Brushes.Teal },
        };
        var overlay = new HeroOverlay
        {
            IsAnimationEnabled = true,
            TransitionDuration = TimeSpan.FromMilliseconds(50),
            Content = new Panel { Margin = new Thickness(32), Children = { overlayHero } },
        };
        var host = new HeroHost
        {
            Duration = TimeSpan.FromMilliseconds(50),
            IsAnimationEnabled = true,
            Content = new Panel
            {
                Children =
                {
                    new Border { Background = Brushes.White, Child = sourceHero },
                    overlay,
                },
            },
        };
        var window = new Window { Width = 500, Height = 360, Content = host };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();

            overlay.IsOpen = true;
            await Task.Delay(140);
            overlay.IsOpen = false;
            await Task.Delay(140);
            Dispatcher.UIThread.RunJobs();

            overlay.IsOpen = true;
            await Task.Delay(150);
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();

            using WriteableBitmap? bmp = window.CaptureRenderedFrame();
            Assert.NotNull(bmp);
            using ILockedFramebuffer fb = bmp!.Lock();
            byte[] row = new byte[fb.RowBytes];
            Marshal.Copy(fb.Address + (280 * fb.RowBytes), row, 0, row.Length);
            int idx = 400 * 4;
            Color px = fb.Format == PixelFormats.Rgba8888
                ? Color.FromArgb(row[idx + 3], row[idx], row[idx + 1], row[idx + 2])
                : Color.FromArgb(row[idx + 3], row[idx + 2], row[idx + 1], row[idx]);
            Assert.True(px.G > 100 && px.B > 100 && px.R < 50, $"HeroOverlay 2nd open after direct exit was stuck shrunken/translated: {px}");
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Direct_exit_close_uses_single_completion_point_synchronizing_overlay_and_destination()
    {
        Hero sourceHero = CreateSizedHero("sync-direct", 20, 20, 140, 90, Brushes.OrangeRed);
        Hero overlayHero = CreateSizedHero("sync-direct", 40, 40, 480, 300, Brushes.Teal);
        sourceHero.ShuttleMode = HeroShuttleMode.Direct;
        overlayHero.ShuttleMode = HeroShuttleMode.Direct;

        HeroOverlay overlay = new()
        {
            IsAnimationEnabled = true,
            TransitionDuration = TimeSpan.FromMilliseconds(60),
            Content = CreateCanvasWithChild(overlayHero),
        };

        Grid root = new();
        root.Children.Add(CreateCanvasWithChild(sourceHero));
        root.Children.Add(overlay);

        HeroHost host = new()
        {
            Duration = TimeSpan.FromMilliseconds(60),
            IsAnimationEnabled = true,
            Content = root,
        };
        Window window = new() { Width = 600, Height = 400, Content = host };

        bool exitPhase = false;
        bool? overlayVisibleAtFlightCompleted = null;
        double? sourceOpacityAtFlightCompleted = null;
        int? activeFlightsAtOverlayClosed = null;
        double? sourceOpacityAtOverlayClosed = null;

        host.HeroFlightCompleted += (_, _) =>
        {
            if (exitPhase)
            {
                overlayVisibleAtFlightCompleted = overlay.IsVisible;
                sourceOpacityAtFlightCompleted = sourceHero.Opacity;
            }
        };

        overlay.Closed += (_, _) =>
        {
            if (exitPhase)
            {
                activeFlightsAtOverlayClosed = host.ActiveFlightCount;
                sourceOpacityAtOverlayClosed = sourceHero.Opacity;
            }
        };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            overlay.IsOpen = true;
            await Task.Delay(140);
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
            Assert.Equal(0, host.ActiveFlightCount);
            Assert.True(overlay.IsVisible);

            exitPhase = true;
            overlay.IsOpen = false;
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(1, host.ActiveFlightCount);
            Assert.True(overlayHero.IsDirectFlightActive);
            Assert.True(overlay.IsVisible);
            Assert.Equal(0.0, sourceHero.Opacity);
            Assert.Equal(1.0, overlayHero.Opacity);

            await Task.Delay(160);
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);

            Assert.False(overlay.IsVisible);
            Assert.Equal(0, host.ActiveFlightCount);
            Assert.False(overlayHero.IsDirectFlightActive);
            Assert.Equal(1.0, sourceHero.Opacity);
            Assert.Equal(1.0, overlayHero.Opacity);
            Assert.False(overlayVisibleAtFlightCompleted);
            Assert.Equal(1.0, sourceOpacityAtFlightCompleted);
            Assert.Equal(0, activeFlightsAtOverlayClosed);
            Assert.Equal(1.0, sourceOpacityAtOverlayClosed);

            CompositionVisual? overlayHeroVisual = ElementComposition.GetElementVisual(overlayHero);
            Assert.NotNull(overlayHeroVisual);
            Assert.Equal(new Vector3D(0, 0, 0), overlayHeroVisual!.Translation);
            Assert.Equal(new Vector3D(1, 1, 1), overlayHeroVisual.Scale);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Direct_exit_early_cancel_hides_source_hero_and_defers_transform_reset_until_overlay_closes()
    {
        Hero sourceHero = CreateSizedHero("cancel-direct", 20, 20, 140, 90, Brushes.OrangeRed);
        Hero overlayHero = CreateSizedHero("cancel-direct", 40, 40, 480, 300, Brushes.Teal);
        sourceHero.ShuttleMode = HeroShuttleMode.Direct;
        overlayHero.ShuttleMode = HeroShuttleMode.Direct;

        HeroOverlay overlay = new()
        {
            IsAnimationEnabled = true,
            TransitionDuration = TimeSpan.FromMilliseconds(90),
            Content = CreateCanvasWithChild(overlayHero),
        };

        Grid root = new();
        root.Children.Add(CreateCanvasWithChild(sourceHero));
        root.Children.Add(overlay);

        HeroHost host = new()
        {
            Duration = TimeSpan.FromMilliseconds(90),
            IsAnimationEnabled = true,
            Content = root,
        };
        Window window = new() { Width = 600, Height = 400, Content = host };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            overlay.IsOpen = true;
            await Task.Delay(160);
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);

            overlay.IsOpen = false;
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(1, host.ActiveFlightCount);
            Assert.True(overlay.IsVisible);
            Assert.Equal(0.0, sourceHero.Opacity);
            Assert.Equal(1.0, overlayHero.Opacity);

            host.CancelAllFlights();

            Assert.Equal(0, host.ActiveFlightCount);
            Assert.False(overlayHero.IsDirectFlightActive);
            Assert.True(overlay.IsVisible);
            Assert.Equal(1.0, sourceHero.Opacity);
            Assert.Equal(0.0, overlayHero.Opacity);

            await Task.Delay(180);
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);

            Assert.False(overlay.IsVisible);
            Assert.Equal(1.0, overlayHero.Opacity);

            CompositionVisual? overlayHeroVisual = ElementComposition.GetElementVisual(overlayHero);
            Assert.NotNull(overlayHeroVisual);
            Assert.Equal(new Vector3D(0, 0, 0), overlayHeroVisual!.Translation);
            Assert.Equal(new Vector3D(1, 1, 1), overlayHeroVisual.Scale);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Direct_exit_keeps_overlay_visible_until_longer_hero_flight_completes()
    {
        Hero sourceHero = CreateSizedHero("longer-direct", 20, 20, 140, 90, Brushes.OrangeRed);
        Hero overlayHero = CreateSizedHero("longer-direct", 40, 40, 480, 300, Brushes.Teal);
        sourceHero.ShuttleMode = HeroShuttleMode.Direct;
        overlayHero.ShuttleMode = HeroShuttleMode.Direct;

        HeroOverlay overlay = new()
        {
            IsAnimationEnabled = true,
            TransitionDuration = TimeSpan.FromMilliseconds(40),
            Content = CreateCanvasWithChild(overlayHero),
        };

        Grid root = new();
        root.Children.Add(CreateCanvasWithChild(sourceHero));
        root.Children.Add(overlay);

        HeroHost host = new()
        {
            Duration = TimeSpan.FromMilliseconds(160),
            IsAnimationEnabled = true,
            Content = root,
        };
        Window window = new() { Width = 600, Height = 400, Content = host };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            overlay.IsOpen = true;
            await Task.Delay(240);
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);

            overlay.IsOpen = false;
            Dispatcher.UIThread.RunJobs();

            await Task.Delay(80);
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);

            Assert.True(overlay.IsVisible);
            Assert.Equal(1, host.ActiveFlightCount);
            Assert.Equal(0.0, sourceHero.Opacity);

            await Task.Delay(180);
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);

            Assert.False(overlay.IsVisible);
            Assert.Equal(0, host.ActiveFlightCount);
            Assert.Equal(1.0, sourceHero.Opacity);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Direct_shuttle_mode_reopen_after_exit_renders_full_size_without_stale_transform()
    {
        var sourceHero = new Hero
        {
            Tag = "reopen-true-direct",
            ShuttleMode = HeroShuttleMode.Direct,
            Width = 120,
            Height = 80,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(16),
            Content = new Border { Background = Brushes.OrangeRed },
        };
        var overlayHero = new Hero
        {
            Tag = "reopen-true-direct",
            ShuttleMode = HeroShuttleMode.Direct,
            Content = new Border { Background = Brushes.Teal },
        };
        var overlay = new HeroOverlay
        {
            IsAnimationEnabled = true,
            TransitionDuration = TimeSpan.FromMilliseconds(50),
            Content = new Panel { Margin = new Thickness(32), Children = { overlayHero } },
        };
        var host = new HeroHost
        {
            Duration = TimeSpan.FromMilliseconds(50),
            IsAnimationEnabled = true,
            Content = new Panel
            {
                Children =
                {
                    new Border { Background = Brushes.White, Child = sourceHero },
                    overlay,
                },
            },
        };
        var window = new Window { Width = 500, Height = 360, Content = host };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();

            overlay.IsOpen = true;
            await Task.Delay(140);
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);

            overlay.IsOpen = false;
            await Task.Delay(140);
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
            Assert.False(overlay.IsVisible);
            Assert.Equal(0, host.ActiveFlightCount);
            Assert.Equal(1.0, sourceHero.Opacity);

            overlay.IsOpen = true;
            await Task.Delay(150);
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();

            using WriteableBitmap? bmp = window.CaptureRenderedFrame();
            Assert.NotNull(bmp);
            using ILockedFramebuffer fb = bmp!.Lock();
            byte[] row = new byte[fb.RowBytes];
            Marshal.Copy(fb.Address + (280 * fb.RowBytes), row, 0, row.Length);
            int idx = 400 * 4;
            Color px = fb.Format == PixelFormats.Rgba8888
                ? Color.FromArgb(row[idx + 3], row[idx], row[idx + 1], row[idx + 2])
                : Color.FromArgb(row[idx + 3], row[idx + 2], row[idx + 1], row[idx]);
            Assert.True(px.G > 100 && px.B > 100 && px.R < 50, $"Direct HeroOverlay 2nd open after exit was stuck shrunken/translated: {px}");
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Direct_exit_detaching_overlay_hero_mid_close_completes_flight_and_restores_destination()
    {
        Hero sourceHero = CreateSizedHero("detach-direct", 20, 20, 140, 90, Brushes.OrangeRed);
        Hero overlayHero = CreateSizedHero("detach-direct", 40, 40, 480, 300, Brushes.Teal);
        sourceHero.ShuttleMode = HeroShuttleMode.Direct;
        overlayHero.ShuttleMode = HeroShuttleMode.Direct;

        HeroOverlay overlay = new()
        {
            IsAnimationEnabled = true,
            TransitionDuration = TimeSpan.FromMilliseconds(120),
            Content = CreateCanvasWithChild(overlayHero),
        };

        Grid root = new();
        root.Children.Add(CreateCanvasWithChild(sourceHero));
        root.Children.Add(overlay);

        HeroHost host = new()
        {
            Duration = TimeSpan.FromMilliseconds(120),
            IsAnimationEnabled = true,
            Content = root,
        };
        Window window = new() { Width = 600, Height = 400, Content = host };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            overlay.IsOpen = true;
            await Task.Delay(200);
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);

            overlay.IsOpen = false;
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(1, host.ActiveFlightCount);
            Assert.Equal(0.0, sourceHero.Opacity);

            overlay.Content = null;
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(0, host.ActiveFlightCount);
            Assert.False(overlayHero.IsDirectFlightActive);
            Assert.Equal(1.0, sourceHero.Opacity);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Direct_exit_reopen_mid_close_completes_cleanly_without_stale_state()
    {
        Hero sourceHero = CreateSizedHero("mid-reopen-direct", 20, 20, 140, 90, Brushes.OrangeRed);
        Hero overlayHero = CreateSizedHero("mid-reopen-direct", 40, 40, 480, 300, Brushes.Teal);
        sourceHero.ShuttleMode = HeroShuttleMode.Direct;
        overlayHero.ShuttleMode = HeroShuttleMode.Direct;

        HeroOverlay overlay = new()
        {
            IsAnimationEnabled = true,
            TransitionDuration = TimeSpan.FromMilliseconds(120),
            Content = CreateCanvasWithChild(overlayHero),
        };

        Grid root = new();
        root.Children.Add(CreateCanvasWithChild(sourceHero));
        root.Children.Add(overlay);

        HeroHost host = new()
        {
            Duration = TimeSpan.FromMilliseconds(120),
            IsAnimationEnabled = true,
            Content = root,
        };
        Window window = new() { Width = 600, Height = 400, Content = host };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            overlay.IsOpen = true;
            await Task.Delay(200);
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);

            overlay.IsOpen = false;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(1, host.ActiveFlightCount);

            await Task.Delay(40);
            overlay.IsOpen = true;
            Dispatcher.UIThread.RunJobs();

            await Task.Delay(220);
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);

            Assert.True(overlay.IsOpen);
            Assert.True(overlay.IsVisible);
            Assert.Equal(0, host.ActiveFlightCount);
            Assert.False(overlayHero.IsDirectFlightActive);
            Assert.Equal(1.0, overlayHero.Opacity);
            Assert.Equal(1.0, sourceHero.Opacity);

            CompositionVisual? overlayHeroVisual = ElementComposition.GetElementVisual(overlayHero);
            Assert.NotNull(overlayHeroVisual);
            Assert.Equal(new Vector3D(0, 0, 0), overlayHeroVisual!.Translation);
            Assert.Equal(new Vector3D(1, 1, 1), overlayHeroVisual.Scale);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void HeroDepartureSession_coordinates_direct_exit_in_custom_container_without_HeroOverlay()
    {
        Hero cardHero = CreateSizedHero("custom-session", 20, 20, 120, 80, Brushes.OrangeRed);
        Hero modalHero = CreateSizedHero("custom-session", 40, 40, 460, 280, Brushes.Teal);
        cardHero.ShuttleMode = HeroShuttleMode.Direct;
        modalHero.ShuttleMode = HeroShuttleMode.Direct;

        Border customModal = new()
        {
            Background = Brushes.Black,
            Child = CreateCanvasWithChild(modalHero),
        };

        Grid root = new();
        root.Children.Add(CreateCanvasWithChild(cardHero));
        root.Children.Add(customModal);

        HeroHost host = new()
        {
            Duration = TimeSpan.FromMilliseconds(240),
            Content = root,
        };
        Window window = new() { Width = 600, Height = 400, Content = host };

        HeroFlightEventArgs? completedArgs = null;
        host.HeroFlightCompleted += (_, args) => completedArgs = args;

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            host.CancelAllFlights();
            completedArgs = null;

            using HeroDepartureSession session = host.BeginCoordinatedDeparture(customModal);

            Assert.True(session.HasDirectFlights);
            Assert.Equal(TimeSpan.FromMilliseconds(240), session.MaxDirectFlightDuration);
            Assert.Same(modalHero, Assert.Single(session.DirectFlightControls));
            Assert.False(session.IsCompleted);
            Assert.Equal(1, host.ActiveFlightCount);
            Assert.True(modalHero.IsDirectFlightActive);
            Assert.True(modalHero.IsInFlight);
            Assert.Equal(0.0, cardHero.Opacity);
            Assert.True(cardHero.IsInFlight);

            customModal.IsVisible = false;
            session.Complete();

            Assert.True(session.IsCompleted);
            Assert.Equal(0, host.ActiveFlightCount);
            Assert.False(modalHero.IsDirectFlightActive);
            Assert.False(modalHero.IsInFlight);
            Assert.Equal(1.0, cardHero.Opacity);
            Assert.False(cardHero.IsInFlight);
            Assert.NotNull(completedArgs);
            Assert.False(completedArgs!.IsCancelled);
            Assert.Equal(HeroShuttleMode.Direct, completedArgs.ShuttleMode);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task HeroOverlay_direct_exit_fades_non_hero_chrome_siblings_and_restores_on_close()
    {
        Hero sourceHero = CreateSizedHero("chrome-direct", 20, 20, 120, 80, Brushes.OrangeRed);
        Hero overlayHero = CreateSizedHero("chrome-direct", 40, 40, 440, 260, Brushes.Teal);
        sourceHero.ShuttleMode = HeroShuttleMode.Direct;
        overlayHero.ShuttleMode = HeroShuttleMode.Direct;

        Border topToolbar = new()
        {
            Background = Brushes.White,
            Height = 40,
            VerticalAlignment = VerticalAlignment.Top,
            Opacity = 0.85,
        };
        Button closeButton = new()
        {
            Content = "Close",
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
        };

        Grid overlayContent = new();
        overlayContent.Children.Add(CreateCanvasWithChild(overlayHero));
        overlayContent.Children.Add(topToolbar);
        overlayContent.Children.Add(closeButton);

        HeroOverlay overlay = new()
        {
            IsAnimationEnabled = true,
            TransitionDuration = TimeSpan.FromMilliseconds(60),
            Content = overlayContent,
        };

        Grid root = new();
        root.Children.Add(CreateCanvasWithChild(sourceHero));
        root.Children.Add(overlay);

        HeroHost host = new()
        {
            Duration = TimeSpan.FromMilliseconds(60),
            Content = root,
        };
        Window window = new() { Width = 600, Height = 400, Content = host };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            overlay.IsOpen = true;
            await Task.Delay(140);
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
            Assert.True(overlay.IsVisible);

            overlay.IsOpen = false;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(1, host.ActiveFlightCount);
            Assert.Equal(1.0, overlayHero.Opacity);

            await Task.Delay(160);
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);

            Assert.False(overlay.IsVisible);
            Assert.Equal(0, host.ActiveFlightCount);
            Assert.Equal(0.85, topToolbar.Opacity);
            Assert.Equal(1.0, closeButton.Opacity);
            Assert.Equal(0.85f, ElementComposition.GetElementVisual(topToolbar)!.Opacity, 2);
            Assert.Equal(1.0f, ElementComposition.GetElementVisual(closeButton)!.Opacity, 2);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void HeroOverlay_closes_on_Escape_without_focusable_content_and_suppresses_background_tab_navigation()
    {
        Button backgroundButton = new() { Content = "Background Action" };
        StackPanel backgroundPanel = new() { Children = { backgroundButton } };
        KeyboardNavigation.SetTabNavigation(backgroundPanel, KeyboardNavigationMode.Continue);

        HeroOverlay overlay = new()
        {
            IsAnimationEnabled = false,
            IsEscapeKeyEnabled = true,
            Content = new Border { Background = Brushes.Teal, Width = 300, Height = 200 },
        };

        Grid root = new();
        root.Children.Add(backgroundPanel);
        root.Children.Add(overlay);

        Window window = new() { Width = 600, Height = 400, Content = root };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            backgroundButton.Focus();

            overlay.IsOpen = true;
            Dispatcher.UIThread.RunJobs();

            Assert.True(overlay.IsOpen);
            Assert.True(overlay.IsVisible);
            Assert.Equal(KeyboardNavigationMode.None, KeyboardNavigation.GetTabNavigation(backgroundPanel));

            KeyEventArgs escapeArgs = new()
            {
                RoutedEvent = InputElement.KeyDownEvent,
                Key = Key.Escape,
                Source = backgroundButton,
            };
            backgroundButton.RaiseEvent(escapeArgs);
            Dispatcher.UIThread.RunJobs();

            Assert.True(escapeArgs.Handled);
            Assert.False(overlay.IsOpen);
            Assert.False(overlay.IsVisible);
            Assert.Equal(KeyboardNavigationMode.Continue, KeyboardNavigation.GetTabNavigation(backgroundPanel));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Hero_Key_takes_precedence_over_Tag_and_ignores_application_Tag_changes()
    {
        Hero sourceHero = CreateSizedHero("app-tag-a", 10, 20, 80, 60, Brushes.Teal);
        sourceHero.Key = "shared-hero-key";

        HeroHost host = new()
        {
            Duration = TimeSpan.FromMilliseconds(220),
            Content = CreateCanvasWithChild(sourceHero),
        };
        Window window = new() { Width = 600, Height = 400, Content = host };

        List<HeroFlightEventArgs> startedFlights = [];
        host.HeroFlightStarted += (_, args) => startedFlights.Add(args);

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            Assert.True(host.IsHeroRegistered("shared-hero-key", sourceHero));

            // Changing Tag while Key is set must not disturb HeroHost registration.
            sourceHero.Tag = "app-tag-updated";
            Dispatcher.UIThread.RunJobs();
            Assert.True(host.IsHeroRegistered("shared-hero-key", sourceHero));
            Assert.Empty(startedFlights);

            Hero destHero = CreateSizedHero("completely-different-tag", 240, 120, 180, 110, Brushes.Coral);
            destHero.Key = "shared-hero-key";

            host.Content = CreateCanvasWithChild(destHero);
            Dispatcher.UIThread.RunJobs();

            Assert.Single(startedFlights);
            Assert.Equal("shared-hero-key", startedFlights[0].Tag);
            Assert.True(destHero.IsInFlight);
            Assert.Equal(0.0, destHero.Opacity);

            host.CancelAllFlights();
            Assert.False(destHero.IsInFlight);
            Assert.Equal(1.0, destHero.Opacity);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Attached_Hero_Key_enables_wrapper_free_snapshot_and_direct_flights_on_plain_controls()
    {
        Border sourceBorder = new()
        {
            Width = 90,
            Height = 70,
            CornerRadius = new CornerRadius(12),
            Background = Brushes.Teal,
        };
        Canvas.SetLeft(sourceBorder, 15);
        Canvas.SetTop(sourceBorder, 25);
        Hero.SetKey(sourceBorder, "attached-border");

        HeroHost host = new()
        {
            Duration = TimeSpan.FromMilliseconds(220),
            Content = CreateCanvasWithChild(sourceBorder),
        };
        Window window = new() { Width = 600, Height = 400, Content = host };

        List<HeroFlightEventArgs> startedFlights = [];
        host.HeroFlightStarted += (_, args) => startedFlights.Add(args);

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            // Snapshot flight between two plain Borders
            Border destBorder = new()
            {
                Width = 220,
                Height = 140,
                CornerRadius = new CornerRadius(20),
                Background = Brushes.Coral,
            };
            Canvas.SetLeft(destBorder, 240);
            Canvas.SetTop(destBorder, 120);
            Hero.SetKey(destBorder, "attached-border");

            host.Content = CreateCanvasWithChild(destBorder);
            Dispatcher.UIThread.RunJobs();

            Assert.Single(startedFlights);
            Assert.Equal("attached-border", startedFlights[0].Tag);
            Assert.Equal(HeroShuttleMode.Snapshot, startedFlights[0].ShuttleMode);
            Assert.Equal(1, host.ActiveFlightCount);
            Assert.Equal(0.0, destBorder.Opacity);

            host.CancelAllFlights();
            Assert.Equal(0, host.ActiveFlightCount);
            Assert.Equal(1.0, destBorder.Opacity);

            // Direct mode coordinated departure with plain Border inside HeroOverlay
            host.ShuttleMode = HeroShuttleMode.Direct;
            Border cardBorder = new()
            {
                Width = 140,
                Height = 90,
                CornerRadius = new CornerRadius(12),
                Background = Brushes.Coral,
            };
            Canvas.SetLeft(cardBorder, 20);
            Canvas.SetTop(cardBorder, 20);
            Hero.SetKey(cardBorder, "attached-direct-border");

            Border overlayBorder = new()
            {
                Width = 420,
                Height = 260,
                CornerRadius = new CornerRadius(20),
                Background = Brushes.SteelBlue,
            };
            Canvas.SetLeft(overlayBorder, 50);
            Canvas.SetTop(overlayBorder, 50);
            Hero.SetKey(overlayBorder, "attached-direct-border");

            HeroOverlay overlay = new()
            {
                TransitionDuration = TimeSpan.FromMilliseconds(220),
                Content = CreateCanvasWithChild(overlayBorder),
            };

            Grid combined = new();
            combined.Children.Add(CreateCanvasWithChild(cardBorder));
            combined.Children.Add(overlay);
            host.Content = combined;
            Dispatcher.UIThread.RunJobs();
            host.CancelAllFlights();

            overlay.IsOpen = true;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(1, host.ActiveFlightCount);
            host.CancelAllFlights();

            overlay.IsOpen = false;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(1, host.ActiveFlightCount);
            Assert.Equal(0.0, cardBorder.Opacity);
            Assert.Equal(1.0, overlayBorder.Opacity);

            host.CancelAllFlights();
            Assert.Equal(1.0, cardBorder.Opacity);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Placeholder_hide_uses_animation_priority_and_preserves_mid_flight_opacity_binding_updates()
    {
        Hero sourceHero = CreateSizedHero("binding-opacity", 10, 20, 80, 60, Brushes.Teal);
        HeroHost host = new()
        {
            Duration = TimeSpan.FromMilliseconds(250),
            Content = CreateCanvasWithChild(sourceHero),
        };
        Window window = new() { Width = 600, Height = 400, Content = host };

        var opacitySubject = new SimpleSubject<double>(0.9);

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            Hero destHero = CreateSizedHero("binding-opacity", 240, 120, 180, 100, Brushes.Coral);
            using IDisposable binding = destHero.Bind(Visual.OpacityProperty, opacitySubject);
            Assert.Equal(0.9, destHero.Opacity);

            host.Content = CreateCanvasWithChild(destHero);
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(1, host.ActiveFlightCount);
            Assert.Equal(0.0, destHero.Opacity);

            // Mutate bound Opacity mid-flight; releasing placeholder hide must reveal 0.45, not stale 0.9.
            opacitySubject.OnNext(0.45);
            Assert.Equal(0.0, destHero.Opacity);

            host.CancelAllFlights();
            Assert.Equal(0.45, destHero.Opacity);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Direct_flight_preserves_and_restores_existing_compositor_transform()
    {
        Hero sourceHero = CreateSizedHero("preserve-xform", 20, 20, 120, 80, Brushes.OrangeRed);
        Hero overlayHero = CreateSizedHero("preserve-xform", 40, 40, 440, 260, Brushes.Teal);
        sourceHero.ShuttleMode = HeroShuttleMode.Direct;
        overlayHero.ShuttleMode = HeroShuttleMode.Direct;

        HeroOverlay overlay = new()
        {
            IsAnimationEnabled = true,
            TransitionDuration = TimeSpan.FromMilliseconds(50),
            Content = CreateCanvasWithChild(overlayHero),
        };

        Grid root = new();
        root.Children.Add(CreateCanvasWithChild(sourceHero));
        root.Children.Add(overlay);

        HeroHost host = new()
        {
            Duration = TimeSpan.FromMilliseconds(50),
            Content = root,
        };
        Window window = new() { Width = 600, Height = 400, Content = host };

        Vector3D customCenter = new(110, 75, 0);
        Vector3D customTranslation = new(14, -9, 0);
        Vector3D customScale = new(1.05, 0.95, 1);

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            overlay.IsOpen = true;
            await Task.Delay(130);
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);

            CompositionVisual? overlayVisual = ElementComposition.GetElementVisual(overlayHero);
            Assert.NotNull(overlayVisual);
            overlayVisual!.CenterPoint = customCenter;
            overlayVisual.Translation = customTranslation;
            overlayVisual.Scale = customScale;

            overlay.IsOpen = false;
            await Task.Delay(140);
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);

            Assert.False(overlay.IsVisible);
            Assert.Equal(customCenter, overlayVisual.CenterPoint);
            Assert.Equal(customTranslation, overlayVisual.Translation);
            Assert.Equal(customScale, overlayVisual.Scale);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task HeroHost_resolves_source_properties_symmetrically_reports_cancellation_and_honors_config_options()
    {
        Hero sourceHero = CreateSizedHero("sym-card", 20, 20, 120, 80, Brushes.OrangeRed);
        Hero overlayHero = CreateSizedHero("sym-card", 40, 40, 440, 260, Brushes.Teal);
        overlayHero.Duration = TimeSpan.FromMilliseconds(95);
        overlayHero.FlightMode = HeroFlightMode.Linear;

        HeroOverlay overlay = new()
        {
            IsAnimationEnabled = true,
            TransitionDuration = TimeSpan.FromMilliseconds(50),
            Content = CreateCanvasWithChild(overlayHero),
        };

        Grid root = new();
        root.Children.Add(CreateCanvasWithChild(sourceHero));
        root.Children.Add(overlay);

        HeroHost host = new()
        {
            Duration = TimeSpan.FromMilliseconds(320),
            FlightMode = HeroFlightMode.Arc,
            MaxSnapshotRenderScaling = 2.0,
            IsCornerRadiusAnimationEnabled = false,
            Content = root,
        };
        Window window = new() { Width = 600, Height = 400, Content = host };

        List<HeroFlightEventArgs> started = [];
        List<HeroFlightEventArgs> completed = [];
        host.HeroFlightStarted += (_, args) => started.Add(args);
        host.HeroFlightCompleted += (_, args) => completed.Add(args);

        try
        {
            Assert.Throws<ArgumentException>(() => host.MaxSnapshotRenderScaling = 0);
            Assert.Throws<ArgumentException>(() => host.MaxSnapshotRenderScaling = -1);
            Assert.Throws<ArgumentException>(() => host.MaxSnapshotRenderScaling = double.PositiveInfinity);

            window.Show();
            Dispatcher.UIThread.RunJobs();

            // Enter flight: cancelled explicitly -> IsCancelled == true
            overlay.IsOpen = true;
            Dispatcher.UIThread.RunJobs();
            Assert.Single(started);
            Assert.Equal(TimeSpan.FromMilliseconds(95), started[0].Duration);
            Assert.Equal(HeroFlightMode.Linear, started[0].FlightMode);

            host.CancelAllFlights();
            Assert.Single(completed);
            Assert.True(completed[0].IsCancelled);
            Assert.Equal(HeroShuttleMode.Snapshot, completed[0].ShuttleMode);

            // Exit flight: sourceHero has null Duration/FlightMode, overlayHero (source) has 95ms / Linear -> symmetric!
            overlay.IsOpen = false;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(2, started.Count);
            Assert.Equal(TimeSpan.FromMilliseconds(95), started[1].Duration);
            Assert.Equal(HeroFlightMode.Linear, started[1].FlightMode);

            // Natural completion -> IsCancelled == false
            await Task.Delay(200);
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
            Assert.Equal(2, completed.Count);
            Assert.False(completed[1].IsCancelled);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void First_open_fullscreen_hero_inside_margined_panel_uses_settled_post_layout_bounds()
    {
        Hero sourceHero = CreateSizedHero("fs-margin", 20, 30, 120, 80, Brushes.Teal);
        Hero overlayHero = new()
        {
            Tag = "fs-margin",
            CornerRadius = new CornerRadius(20),
            Content = new Border { Background = Brushes.Teal, CornerRadius = new CornerRadius(20) },
        };

        Panel marginedPanel = new()
        {
            Margin = new Thickness(40),
            Children = { overlayHero },
        };

        HeroOverlay overlay = new()
        {
            TransitionDuration = TimeSpan.FromMilliseconds(220),
            Content = marginedPanel,
        };

        Grid root = new();
        root.Children.Add(CreateCanvasWithChild(sourceHero));
        root.Children.Add(overlay);

        HeroHost host = new() { Duration = TimeSpan.FromMilliseconds(220), Content = root };
        Window window = new() { Width = 600, Height = 400, Content = host };

        List<HeroFlightEventArgs> started = [];
        host.HeroFlightStarted += (_, args) => started.Add(args);

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            // Very first open: marginedPanel and overlayHero have never been laid out before!
            overlay.IsOpen = true;
            Dispatcher.UIThread.RunJobs();

            Assert.Single(started);
            Assert.True(overlayHero.TryGetCurrentBoundsInHost(host, out Rect settledBounds));
            Assert.Equal(40, settledBounds.X, 1);
            Assert.Equal(40, settledBounds.Y, 1);
            Assert.Equal(settledBounds, started[0].DestinationBounds);
        }
        finally
        {
            host.CancelAllFlights();
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Morphing_hero_inside_fresh_padded_ancestor_uses_settled_bounds_and_keeps_shuttle_center_point()
    {
        Hero compactHero = new()
        {
            Tag = "profile-avatar",
            Width = 56,
            Height = 56,
            CornerRadius = new CornerRadius(28),
            Content = new Border { Background = Brushes.Teal, CornerRadius = new CornerRadius(28) },
        };

        StackPanel compactView = new()
        {
            Orientation = Orientation.Horizontal,
            Children = { compactHero },
        };

        HeroTransitionControl transition = new()
        {
            VerticalAlignment = VerticalAlignment.Top,
            TransitionDuration = TimeSpan.FromMilliseconds(180),
            TransitionMode = HeroContentTransitionMode.Fade,
            Content = compactView,
        };

        HeroHost host = new()
        {
            Duration = TimeSpan.FromMilliseconds(320),
            Content = new Border { Padding = new Thickness(24), Child = transition },
        };
        Window window = new() { Width = 600, Height = 400, Content = host };

        List<HeroFlightEventArgs> started = [];
        host.HeroFlightStarted += (_, args) => started.Add(args);

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            Hero expandedHero = new()
            {
                Tag = "profile-avatar",
                Width = 112,
                Height = 96,
                CornerRadius = new CornerRadius(12),
                Content = new Border { Background = Brushes.Teal, CornerRadius = new CornerRadius(12) },
            };
            Grid expandedGrid = new()
            {
                ColumnDefinitions = ColumnDefinitions.Parse("Auto,*"),
                Children = { expandedHero },
            };
            Border expandedCard = new()
            {
                Padding = new Thickness(16),
                CornerRadius = new CornerRadius(12),
                Child = expandedGrid,
            };

            transition.Content = expandedCard;
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();

            Assert.Single(started);
            Assert.True(expandedHero.TryGetCurrentBoundsInHost(host, out Rect settledBounds));
            Assert.Equal(new Rect(24, 24, 56, 56), started[0].SourceBounds);
            Assert.Equal(new Rect(40, 40, 112, 96), settledBounds);
            Assert.Equal(settledBounds, started[0].DestinationBounds);

            Canvas overlayLayer = host.GetTemplateDescendants()
                .OfType<Canvas>()
                .Single(c => c.Name == HeroHost.OverlayLayerPartName);
            Border shuttle = Assert.IsType<Border>(Assert.Single(overlayLayer.Children));
            Assert.Equal(RelativePoint.TopLeft, shuttle.RenderTransformOrigin);
            CompositionVisual? shuttleVisual = ElementComposition.GetElementVisual(shuttle);
            if (shuttleVisual is not null)
            {
                Assert.Equal(new Vector3D(0, 0, 0), shuttleVisual.CenterPoint);
            }

            // Ensure dest snapshot Image starts at Opacity 0.0 so layout composition sync never cancels its fade-in.
            Panel shuttleContent = Assert.IsType<Panel>(shuttle.Child);
            Assert.Equal(2, shuttleContent.Children.Count);
            Image sourceImg = Assert.IsType<Image>(shuttleContent.Children[0]);
            Image destImg = Assert.IsType<Image>(shuttleContent.Children[1]);
            Assert.Equal(1.0, sourceImg.Opacity);
            Assert.Equal(0.0, destImg.Opacity);
        }
        finally
        {
            host.CancelAllFlights();
            window.Close();
        }
    }

    private sealed class SimpleSubject<T>(T initial) : IObservable<T>
    {
        private readonly List<IObserver<T>> _observers = [];
        private T _current = initial;

        public IDisposable Subscribe(IObserver<T> observer)
        {
            _observers.Add(observer);
            observer.OnNext(_current);
            return new Subscription(_observers, observer);
        }

        public void OnNext(T value)
        {
            _current = value;
            for (int i = 0; i < _observers.Count; i++)
            {
                _observers[i].OnNext(value);
            }
        }

        private sealed class Subscription(List<IObserver<T>> observers, IObserver<T> observer) : IDisposable
        {
            public void Dispose() => observers.Remove(observer);
        }
    }
}
