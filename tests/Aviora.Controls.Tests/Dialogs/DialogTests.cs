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
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Rendering.Composition;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Aviora.Controls.Presentation;
using Aviora.Presentation.Dialogs;

namespace Aviora.Controls.Tests;

public class DialogTests
{
    [Fact]
    public void Dialog_has_safe_defaults()
    {
        var dialog = new Dialog();

        Assert.False(dialog.IsOpen);
        Assert.True(double.IsNaN(dialog.DialogWidth));
        Assert.True(double.IsNaN(dialog.DialogHeight));
        Assert.Equal(0, dialog.MinDialogWidth);
        Assert.True(double.IsPositiveInfinity(dialog.MaxDialogWidth));
        Assert.Equal(default, dialog.SurfaceCornerRadius);
        Assert.Equal(default, dialog.SurfaceBoxShadow);
        Assert.Equal(default, dialog.SurfacePadding);
        Assert.Equal(default, dialog.SurfaceMargin);
        Assert.False(dialog.IsLightDismissEnabled);
        Assert.False(dialog.IsEscapeKeyEnabled);
        Assert.True(dialog.IsOverlayVisible);
        Assert.True(dialog.IsAnimationEnabled);
        Assert.Equal(TimeSpan.FromMilliseconds(180), dialog.AnimationDuration);
        Assert.NotNull(dialog.AnimationEasing);
        Assert.Null(dialog.Title);
        Assert.Null(dialog.Description);
        Assert.Null(dialog.InitialFocus);
        Assert.Null(dialog.RestoreFocusTarget);
    }

    [Fact]
    public void Dialog_service_options_have_safe_defaults()
    {
        var options = new DialogServiceOptions();

        Assert.False(options.IsLightDismissEnabled);
        Assert.False(options.IsEscapeKeyEnabled);
        Assert.True(options.IsOverlayVisible);
        Assert.True(options.IsAnimationEnabled);
        Assert.Equal(TimeSpan.FromMilliseconds(180), options.AnimationDuration);
    }

    [Fact]
    public void Dialog_service_options_reject_a_negative_animation_duration()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new DialogServiceOptions
        {
            AnimationDuration = TimeSpan.FromMilliseconds(-1),
        });
    }

    [AvaloniaFact]
    public async Task Dialog_surface_defaults_to_white_and_can_be_made_transparent()
    {
        var dialog = new Dialog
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
        var window = new Window { Content = dialog };

        try
        {
            window.Show();
            await FlushDispatcherAsync();

            var surface = dialog.GetVisualDescendants()
                .OfType<Border>()
                .Single(control => control.Name == "PART_DialogSurface");
            var presenter = dialog.GetVisualDescendants()
                .OfType<ContentControl>()
                .Single(control => control.Name == "PART_DialogPresenter");

            Assert.Equal(Brushes.Transparent, surface.Background);
            Assert.Equal(Brushes.Navy, surface.BorderBrush);
            Assert.Equal(new Thickness(2), surface.BorderThickness);
            Assert.Equal(new CornerRadius(6), surface.CornerRadius);
            Assert.Equal(new BoxShadows(new BoxShadow { Blur = 8 }), surface.BoxShadow);
            Assert.Equal(new Thickness(16), surface.Margin);
            Assert.Equal(new Thickness(12), presenter.Padding);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Dialog_surface_defaults_to_white()
    {
        var dialog = new Dialog { IsOpen = true, IsAnimationEnabled = false };
        var window = new Window { Content = dialog };

        try
        {
            window.Show();
            await FlushDispatcherAsync();

            var surface = dialog.GetVisualDescendants()
                .OfType<Border>()
                .Single(control => control.Name == "PART_DialogSurface");

            var surfaceBrush = Assert.IsAssignableFrom<ISolidColorBrush>(surface.Background);
            Assert.Equal(Colors.White, surfaceBrush.Color);
        }
        finally
        {
            window.Close();
        }
    }

    [Fact]
    public void Closing_can_cancel_a_state_change()
    {
        var dialog = new Dialog { IsOpen = true };
        dialog.Closing += (_, args) => args.Cancel = true;

        dialog.IsOpen = false;

        Assert.True(dialog.IsOpen);
    }

    [Fact]
    public void Close_command_returns_its_parameter()
    {
        var dialog = new Dialog { IsOpen = true };
        DialogClosedEventArgs? closed = null;
        dialog.Closed += (_, args) => closed = args;

        dialog.CloseCommand.Execute("saved");

        Assert.NotNull(closed);
        Assert.Equal("saved", closed.Result);
        Assert.Equal(DialogCloseReason.Command, closed.Reason);
    }

    [AvaloniaFact]
    public async Task Dialog_exposes_title_and_description_to_automation()
    {
        var dialog = new Dialog
        {
            IsOpen = true,
            IsAnimationEnabled = false,
            Title = "Edit profile",
            Description = "Update your account details.",
        };
        var window = new Window { Content = dialog };

        try
        {
            window.Show();
            await FlushDispatcherAsync();

            var surface = dialog.GetVisualDescendants()
                .OfType<Border>()
                .Single(control => control.Name == "PART_DialogSurface");

            Assert.Equal("Edit profile", AutomationProperties.GetName(surface));
            Assert.Equal("Update your account details.", AutomationProperties.GetHelpText(surface));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Dialog_prefers_the_specified_initial_and_restore_focus_targets()
    {
        var opener = new Button { Content = "Open" };
        var initial = new TextBox();
        var restoreTarget = new Button { Content = "Other" };
        var dialog = new Dialog
        {
            IsAnimationEnabled = false,
            InitialFocus = initial,
            RestoreFocusTarget = restoreTarget,
            DialogContent = new StackPanel
            {
                Children = { initial, new Button { Content = "Save" } },
            },
        };
        var window = new Window
        {
            Content = new StackPanel { Children = { opener, restoreTarget, dialog } },
        };

        try
        {
            window.Show();
            opener.Focus();
            dialog.IsOpen = true;
            await FlushDispatcherAsync();

            Assert.Same(initial, window.FocusManager?.GetFocusedElement());

            Assert.True(dialog.TryClose());
            await FlushDispatcherAsync();

            Assert.Same(restoreTarget, window.FocusManager?.GetFocusedElement());
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Service_request_applies_dialog_automation_metadata()
    {
        var service = new DialogService();
        var dialog = new Dialog { Service = service, IsAnimationEnabled = false };
        var window = new Window { Content = dialog };

        try
        {
            window.Show();
            Task<DialogResult> result = service.ShowAsync(new DialogRequest("content")
            {
                Title = "Confirm deletion",
                Description = "This action cannot be undone.",
            });
            await FlushDispatcherAsync();

            Assert.Equal("Confirm deletion", dialog.Title);
            Assert.Equal("This action cannot be undone.", dialog.Description);

            dialog.TryClose();
            await result;
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Navigate_request_does_not_inherit_automation_metadata()
    {
        var service = new DialogService();
        var dialog = new Dialog { Service = service, IsAnimationEnabled = false };
        var window = new Window { Content = dialog };

        try
        {
            window.Show();
            Task<DialogResult> parent = service.ShowAsync(new DialogRequest("parent"));
            await FlushDispatcherAsync();

            Task<DialogResult> child = service.ShowAsync(new DialogRequest("child")
            {
                Title = "Child dialog",
                Description = "Child description.",
                PresentationMode = DialogPresentationMode.Navigate,
            });
            await FlushDispatcherAsync();

            Assert.Equal("Child dialog", dialog.Title);
            Assert.Equal("Child description.", dialog.Description);

            Assert.True(service.Close());
            await FlushDispatcherAsync();
            await child;

            Assert.Null(dialog.Title);
            Assert.Null(dialog.Description);

            dialog.TryClose();
            await FlushDispatcherAsync();
            await parent;
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Service_queues_requests_until_a_host_is_attached()
    {
        var service = new DialogService();
        Task<DialogResult> first = service.ShowAsync(new DialogRequest("first"));
        Task<DialogResult> second = service.ShowAsync(new DialogRequest("second"));
        var dialog = new Dialog { Service = service, IsAnimationEnabled = false };
        var window = new Window { Content = dialog };

        try
        {
            window.Show();
            await FlushDispatcherAsync();

            Assert.True(dialog.IsOpen);
            Assert.Equal("first", dialog.DialogContent);
            Assert.False(first.IsCompleted);

            Assert.True(service.Close(result: 42));
            await FlushDispatcherAsync();

            Assert.Equal(42, (await first).GetValue<int>());
            Assert.True(dialog.IsOpen);
            Assert.Equal("second", dialog.DialogContent);

            dialog.CloseCommand.Execute("done");
            Assert.Equal("done", (await second).GetValue<string>());
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Navigate_request_shows_one_layer_and_restores_the_parent()
    {
        var service = new DialogService();
        var dialog = new Dialog { Service = service, IsAnimationEnabled = false };
        var window = new Window { Content = dialog };

        try
        {
            window.Show();
            Task<DialogResult> parent = service.ShowAsync(new DialogRequest("parent"));
            await FlushDispatcherAsync();

            Task<DialogResult> child = service.ShowAsync(new DialogRequest("child")
            {
                PresentationMode = DialogPresentationMode.Navigate,
            });
            await FlushDispatcherAsync();

            Assert.Equal("child", dialog.DialogContent);
            Assert.False(parent.IsCompleted);

            Assert.True(service.Close(result: "child-result"));
            await FlushDispatcherAsync();

            Assert.Equal("child-result", (await child).GetValue<string>());
            Assert.True(dialog.IsOpen);
            Assert.Equal("parent", dialog.DialogContent);
            Assert.False(parent.IsCompleted);

            Assert.True(service.Close(result: "parent-result"));
            await FlushDispatcherAsync();
            Assert.Equal("parent-result", (await parent).GetValue<string>());
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Stack_request_keeps_the_parent_visible_below_the_child()
    {
        var service = new DialogService();
        var dialog = new Dialog { Service = service, IsAnimationEnabled = false };
        var window = new Window { Content = dialog };

        try
        {
            window.Show();
            Task<DialogResult> parent = service.ShowAsync(new DialogRequest("parent"));
            await FlushDispatcherAsync();

            Task<DialogResult> child = service.ShowAsync(new DialogRequest("child")
            {
                PresentationMode = DialogPresentationMode.Stack,
                IsAnimationEnabled = false,
            });
            await FlushDispatcherAsync();

            Assert.Equal("parent", dialog.DialogContent);
            Dialog nested = Assert.Single(dialog.GetVisualDescendants().OfType<Dialog>());
            Assert.True(nested.IsOpen);
            Assert.Equal("child", nested.DialogContent);
            Assert.False(parent.IsCompleted);

            Task<DialogResult> grandchild = service.ShowAsync(new DialogRequest("grandchild")
            {
                PresentationMode = DialogPresentationMode.Stack,
                IsAnimationEnabled = false,
            });
            await FlushDispatcherAsync();

            Assert.Equal(2, dialog.GetVisualDescendants().OfType<Dialog>().Count());
            Assert.True(service.Close(result: "grandchild-result"));
            await FlushDispatcherAsync();
            Assert.Equal("grandchild-result", (await grandchild).GetValue<string>());
            Assert.Single(dialog.GetVisualDescendants().OfType<Dialog>());
            Assert.Equal("child", nested.DialogContent);

            Assert.True(service.Close(result: "child-result"));
            await FlushDispatcherAsync();

            Assert.Equal("child-result", (await child).GetValue<string>());
            Assert.Empty(dialog.GetVisualDescendants().OfType<Dialog>());
            Assert.Equal("parent", dialog.DialogContent);
            Assert.False(parent.IsCompleted);

            Assert.True(service.Close(result: "parent-result"));
            await FlushDispatcherAsync();
            Assert.Equal("parent-result", (await parent).GetValue<string>());
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Request_options_are_restored_after_close()
    {
        var service = new DialogService();
        var dialog = new Dialog
        {
            Service = service,
            DialogWidth = 500,
            DialogHeight = 300,
            IsLightDismissEnabled = false,
            IsAnimationEnabled = false,
        };
        var window = new Window { Content = dialog };

        try
        {
            window.Show();
            Task<DialogResult> result = service.ShowAsync(new DialogRequest("temporary")
            {
                Width = 420,
                Height = 240,
                IsLightDismissEnabled = true,
                IsEscapeKeyEnabled = false,
                IsOverlayVisible = false,
                IsAnimationEnabled = false,
                AnimationDuration = TimeSpan.FromMilliseconds(5),
            });
            await FlushDispatcherAsync();

            Assert.Equal(420, dialog.DialogWidth);
            Assert.Equal(240, dialog.DialogHeight);
            Assert.True(dialog.IsLightDismissEnabled);
            Assert.False(dialog.IsEscapeKeyEnabled);
            Assert.False(dialog.IsOverlayVisible);

            dialog.TryClose();
            await result;

            Assert.Equal(500, dialog.DialogWidth);
            Assert.Equal(300, dialog.DialogHeight);
            Assert.False(dialog.IsLightDismissEnabled);
            Assert.False(dialog.IsEscapeKeyEnabled);
            Assert.True(dialog.IsOverlayVisible);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Global_options_apply_and_request_options_take_precedence()
    {
        var service = new DialogService(new DialogServiceOptions
        {
            IsLightDismissEnabled = true,
            IsEscapeKeyEnabled = true,
            IsOverlayVisible = false,
            IsAnimationEnabled = false,
            AnimationDuration = TimeSpan.FromMilliseconds(5),
        });
        var dialog = new Dialog { Service = service };
        var window = new Window { Content = dialog };

        try
        {
            window.Show();
            Task<DialogResult> first = service.ShowAsync(new DialogRequest("global"));
            await FlushDispatcherAsync();

            Assert.True(dialog.IsLightDismissEnabled);
            Assert.True(dialog.IsEscapeKeyEnabled);
            Assert.False(dialog.IsOverlayVisible);
            Assert.False(dialog.IsAnimationEnabled);
            Assert.Equal(TimeSpan.FromMilliseconds(5), dialog.AnimationDuration);

            dialog.TryClose();
            await first;

            Task<DialogResult> second = service.ShowAsync(new DialogRequest("request")
            {
                IsLightDismissEnabled = false,
                IsEscapeKeyEnabled = false,
                IsOverlayVisible = true,
                IsAnimationEnabled = false,
                AnimationDuration = TimeSpan.FromMilliseconds(10),
            });
            await FlushDispatcherAsync();

            Assert.False(dialog.IsLightDismissEnabled);
            Assert.False(dialog.IsEscapeKeyEnabled);
            Assert.True(dialog.IsOverlayVisible);
            Assert.False(dialog.IsAnimationEnabled);
            Assert.Equal(TimeSpan.FromMilliseconds(10), dialog.AnimationDuration);

            dialog.TryClose();
            await second;
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Session_closes_only_its_own_presentation()
    {
        var service = new DialogService();
        IDialogSession? firstSession = null;
        IDialogSession? secondSession = null;
        Task<DialogResult> first = service.ShowAsync(DialogRequest.Create(session =>
        {
            firstSession = session;
            return "first";
        }));
        Task<DialogResult> second = service.ShowAsync(DialogRequest.Create(session =>
        {
            secondSession = session;
            return "second";
        }));
        var dialog = new Dialog { Service = service, IsAnimationEnabled = false };
        var window = new Window { Content = dialog };

        try
        {
            window.Show();
            await FlushDispatcherAsync();

            Assert.NotNull(firstSession);
            Assert.NotNull(secondSession);
            Assert.True(secondSession.Cancel());
            Assert.True((await second).IsCanceled);
            Assert.Equal("first", dialog.DialogContent);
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
    public async Task Dialog_attaches_through_the_host_service_contract()
    {
        var service = new RecordingDialogHostService();
        var dialog = new Dialog { Service = service };
        var window = new Window { Content = dialog };

        window.Show();
        await FlushDispatcherAsync();

        Assert.Same(dialog, service.AttachedHost);
        Assert.Equal(DialogHostIds.DefaultId, service.AttachedHostId);

        window.Close();

        Assert.True(service.WasDetached);
    }

    [AvaloniaFact]
    public async Task Host_ids_route_presentations_independently()
    {
        const string secondaryHostId = "Secondary";
        var service = new DialogService();
        var primary = new Dialog { Service = service, IsAnimationEnabled = false };
        var secondary = new Dialog
        {
            Service = service,
            HostId = secondaryHostId,
            IsAnimationEnabled = false,
        };
        var primaryWindow = new Window { Content = primary };
        var secondaryWindow = new Window { Content = secondary };

        try
        {
            primaryWindow.Show();
            secondaryWindow.Show();
            Task<DialogResult> primaryResult = service.ShowAsync(new DialogRequest("primary"));
            Task<DialogResult> secondaryResult = service.ShowAsync(new DialogRequest("secondary")
            {
                HostId = secondaryHostId,
            });
            await FlushDispatcherAsync();

            Assert.Equal("primary", primary.DialogContent);
            Assert.Equal("secondary", secondary.DialogContent);
            Assert.True(service.Close(secondaryHostId, "secondary-result"));
            Assert.True(service.Close(result: "primary-result"));
            await FlushDispatcherAsync();

            Assert.Equal("primary-result", (await primaryResult).GetValue<string>());
            Assert.Equal("secondary-result", (await secondaryResult).GetValue<string>());
        }
        finally
        {
            primaryWindow.Close();
            secondaryWindow.Close();
        }
    }

    [Fact]
    public async Task Canceled_queued_request_completes_with_a_canceled_result()
    {
        var service = new DialogService();
        using var cancellation = new CancellationTokenSource();
        Task<DialogResult> result = service.ShowAsync(new DialogRequest("content"), cancellation.Token);

        cancellation.Cancel();

        Assert.True((await result).IsCanceled);
    }

    [AvaloniaFact]
    public async Task Active_cancellation_respects_a_declined_close()
    {
        var service = new DialogService();
        var dialog = new Dialog { Service = service, IsAnimationEnabled = false };
        EventHandler<DialogClosingEventArgs> rejectClose = (_, args) => args.Cancel = true;
        dialog.Closing += rejectClose;
        var window = new Window { Content = dialog };
        using var cancellation = new CancellationTokenSource();

        try
        {
            window.Show();
            Task<DialogResult> result = service.ShowAsync(new DialogRequest("content"), cancellation.Token);
            await FlushDispatcherAsync();

            cancellation.Cancel();
            await FlushDispatcherAsync();

            Assert.False(result.IsCompleted);
            Assert.True(dialog.IsOpen);

            dialog.Closing -= rejectClose;
            Assert.True(dialog.TryClose());
            Assert.Equal(DialogCloseReason.Programmatic, (await result).Reason);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task First_open_preserves_initial_visual_state_until_first_frame_commits_and_animates()
    {
        var dialog = new Dialog
        {
            DialogContent = "dialog",
            AnimationDuration = TimeSpan.FromMilliseconds(160),
        };
        var openedCount = 0;
        dialog.Opened += (_, _) => openedCount++;
        var window = new Window { Width = 600, Height = 400, Content = dialog };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();

            var overlay = dialog.GetVisualDescendants()
                .OfType<Border>()
                .Single(control => control.Name == "PART_DialogOverlay");
            var surface = dialog.GetVisualDescendants()
                .OfType<Border>()
                .Single(control => control.Name == "PART_DialogSurface");
            var scale = Assert.IsType<ScaleTransform>(surface.RenderTransform);

            dialog.IsOpen = true;
            Thread.Sleep(40);
            Dispatcher.UIThread.RunJobs(DispatcherPriority.Render);

            Assert.True(overlay.IsVisible);
            Assert.True(surface.IsVisible);
            Assert.Equal(0, overlay.Opacity);
            Assert.Equal(0, surface.Opacity);
            Assert.Equal(0.94, scale.ScaleX);
            Assert.Equal(0.94, scale.ScaleY);
            Assert.Null(surface.Transitions);
            Assert.Null(scale.Transitions);
            Assert.Equal(0, openedCount);

            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();

            Assert.NotNull(overlay.Transitions);
            Assert.NotNull(surface.Transitions);
            Assert.NotNull(scale.Transitions);

            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(50);
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();

            Assert.InRange(surface.Opacity, 0.01, 0.99);
            Assert.InRange(scale.ScaleX, 0.941, 0.999);

            await Task.Delay(200);
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            await FlushDispatcherAsync();

            Assert.Equal(1, overlay.Opacity);
            Assert.Equal(1, surface.Opacity);
            Assert.Equal(1, scale.ScaleX);
            Assert.Equal(1, scale.ScaleY);
            Assert.Equal(1, openedCount);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Stacked_dialog_starts_from_hidden_visual_state_before_first_frame_commits()
    {
        var service = new DialogService();
        var dialog = new Dialog { Service = service, IsAnimationEnabled = false };
        var window = new Window { Width = 600, Height = 400, Content = dialog };

        try
        {
            window.Show();
            Task<DialogResult> parent = service.ShowAsync(new DialogRequest("parent"));
            await FlushDispatcherAsync();

            bool observedOnTemplateApplied = false;
            double? opacityOnTemplateApplied = null;
            double? scaleOnTemplateApplied = null;
            Avalonia.Animation.Transitions? transitionsOnTemplateApplied = null;

            Panel layerHost = dialog.GetVisualDescendants()
                .OfType<Panel>()
                .Single(control => control.Name == "PART_DialogLayerHost");
            layerHost.Children.CollectionChanged += (_, args) =>
            {
                if (args.NewItems is null)
                {
                    return;
                }

                foreach (Dialog candidate in args.NewItems.OfType<Dialog>())
                {
                    candidate.TemplateApplied += (_, templateArgs) =>
                    {
                        var candidateSurface = templateArgs.NameScope.Find<Border>("PART_DialogSurface");
                        if (candidateSurface is not null && candidateSurface.RenderTransform is ScaleTransform candidateScale)
                        {
                            observedOnTemplateApplied = true;
                            opacityOnTemplateApplied = candidateSurface.Opacity;
                            scaleOnTemplateApplied = candidateScale.ScaleX;
                            transitionsOnTemplateApplied = candidateSurface.Transitions;
                        }
                    };
                }
            };

            Task<DialogResult> child = service.ShowAsync(new DialogRequest("child")
            {
                PresentationMode = DialogPresentationMode.Stack,
                IsAnimationEnabled = true,
                AnimationDuration = TimeSpan.FromMilliseconds(160),
            });

            await FlushDispatcherAsync();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();

            Dialog nested = Assert.Single(dialog.GetVisualDescendants().OfType<Dialog>());
            var surface = nested.GetVisualDescendants()
                .OfType<Border>()
                .Single(control => control.Name == "PART_DialogSurface");
            var scale = Assert.IsType<ScaleTransform>(surface.RenderTransform);

            // When the nested dialog's template is applied during Frame 0, it must remain in its initial hidden state.
            Assert.True(observedOnTemplateApplied);
            Assert.Equal(0, opacityOnTemplateApplied);
            Assert.Equal(0.94, scaleOnTemplateApplied);
            Assert.Null(transitionsOnTemplateApplied);

            Assert.True(surface.IsVisible);
            Assert.NotNull(surface.Transitions);

            await Task.Delay(220);
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            await FlushDispatcherAsync();

            Assert.Equal(1, surface.Opacity);
            Assert.Equal(1, scale.ScaleX);

            Assert.True(service.Close());
            await Task.Delay(220);
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            await FlushDispatcherAsync();
            await child;

            Assert.True(service.Close());
            await FlushDispatcherAsync();
            await parent;
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Closing_while_open_is_pending_cancels_open_and_restores_transitions()
    {
        var dialog = new Dialog
        {
            DialogContent = "dialog",
            AnimationDuration = TimeSpan.FromMilliseconds(120),
        };
        var openedCount = 0;
        var closedCount = 0;
        dialog.Opened += (_, _) => openedCount++;
        dialog.Closed += (_, _) => closedCount++;
        var window = new Window { Width = 600, Height = 400, Content = dialog };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            var overlay = dialog.GetVisualDescendants()
                .OfType<Border>()
                .Single(control => control.Name == "PART_DialogOverlay");
            var surface = dialog.GetVisualDescendants()
                .OfType<Border>()
                .Single(control => control.Name == "PART_DialogSurface");
            var scale = Assert.IsType<ScaleTransform>(surface.RenderTransform);

            dialog.IsOpen = true;
            Assert.True(dialog.TryClose());

            Assert.Equal(1, closedCount);
            Assert.Equal(0, openedCount);
            Assert.False(overlay.IsVisible);
            Assert.False(surface.IsVisible);
            Assert.NotNull(overlay.Transitions);
            Assert.NotNull(surface.Transitions);
            Assert.NotNull(scale.Transitions);

            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            await Task.Delay(160);
            await FlushDispatcherAsync();

            Assert.Equal(0, openedCount);
            Assert.False(surface.IsVisible);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Escape_key_on_stacked_dialog_with_escape_disabled_does_not_bypass_via_parent()
    {
        var service = new DialogService();
        var dialog = new Dialog
        {
            Service = service,
            IsAnimationEnabled = false,
            IsEscapeKeyEnabled = true,
        };
        var window = new Window { Content = dialog };

        try
        {
            window.Show();
            Task<DialogResult> parent = service.ShowAsync(new DialogRequest("parent"));
            await FlushDispatcherAsync();

            Task<DialogResult> child = service.ShowAsync(new DialogRequest("child")
            {
                PresentationMode = DialogPresentationMode.Stack,
                IsEscapeKeyEnabled = false,
                IsAnimationEnabled = false,
            });
            await FlushDispatcherAsync();

            Dialog nested = Assert.Single(dialog.GetVisualDescendants().OfType<Dialog>());
            nested.RaiseEvent(new KeyEventArgs
            {
                RoutedEvent = InputElement.KeyDownEvent,
                Key = Key.Escape,
                Source = nested,
            });

            Assert.True(nested.IsOpen);
            Assert.False(child.IsCompleted);
            Assert.False(parent.IsCompleted);

            Task<DialogResult> grandchild = service.ShowAsync(new DialogRequest("grandchild")
            {
                PresentationMode = DialogPresentationMode.Stack,
                IsEscapeKeyEnabled = true,
                IsAnimationEnabled = false,
            });
            await FlushDispatcherAsync();

            Dialog top = dialog.GetVisualDescendants().OfType<Dialog>().Last();
            top.RaiseEvent(new KeyEventArgs
            {
                RoutedEvent = InputElement.KeyDownEvent,
                Key = Key.Escape,
                Source = top,
            });

            Assert.Equal(DialogCloseReason.EscapeKey, (await grandchild).Reason);
            Assert.True(nested.IsOpen);
            Assert.False(child.IsCompleted);

            Assert.True(service.Close());
            await FlushDispatcherAsync();
            await child;

            Assert.True(service.Close());
            await FlushDispatcherAsync();
            await parent;
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Stacked_dialog_propagates_host_layout_and_behavior_defaults()
    {
        var service = new DialogService();
        var dialog = new Dialog
        {
            Service = service,
            DialogWidth = 420,
            DialogHeight = 260,
            MinDialogWidth = 200,
            MaxDialogWidth = 600,
            MinDialogHeight = 150,
            MaxDialogHeight = 500,
            IsLightDismissEnabled = true,
            IsEscapeKeyEnabled = true,
            IsOverlayVisible = false,
            IsAnimationEnabled = false,
        };
        var window = new Window { Content = dialog };

        try
        {
            window.Show();
            Task<DialogResult> parent = service.ShowAsync(new DialogRequest("parent")
            {
                Width = 300,
                IsEscapeKeyEnabled = false,
            });
            await FlushDispatcherAsync();

            Task<DialogResult> child = service.ShowAsync(new DialogRequest("child")
            {
                PresentationMode = DialogPresentationMode.Stack,
            });
            await FlushDispatcherAsync();

            Dialog nested = Assert.Single(dialog.GetVisualDescendants().OfType<Dialog>());
            Assert.Equal(420, nested.DialogWidth);
            Assert.Equal(260, nested.DialogHeight);
            Assert.Equal(200, nested.MinDialogWidth);
            Assert.Equal(600, nested.MaxDialogWidth);
            Assert.Equal(150, nested.MinDialogHeight);
            Assert.Equal(500, nested.MaxDialogHeight);
            Assert.True(nested.IsLightDismissEnabled);
            Assert.True(nested.IsEscapeKeyEnabled);
            Assert.False(nested.IsOverlayVisible);

            Assert.True(service.Close());
            await FlushDispatcherAsync();
            await child;

            Assert.True(service.Close());
            await FlushDispatcherAsync();
            await parent;
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Navigate_request_does_not_inherit_parent_overrides_and_close_clears_content()
    {
        var service = new DialogService();
        var dialog = new Dialog
        {
            Service = service,
            DialogWidth = 500,
            IsEscapeKeyEnabled = false,
            IsAnimationEnabled = false,
        };
        var window = new Window { Content = dialog };

        try
        {
            window.Show();
            Task<DialogResult> parent = service.ShowAsync(new DialogRequest("parent")
            {
                Width = 320,
                IsEscapeKeyEnabled = true,
            });
            await FlushDispatcherAsync();

            Assert.Equal(320, dialog.DialogWidth);
            Assert.True(dialog.IsEscapeKeyEnabled);

            Task<DialogResult> child = service.ShowAsync(new DialogRequest("child")
            {
                PresentationMode = DialogPresentationMode.Navigate,
            });
            await FlushDispatcherAsync();

            Assert.Equal(500, dialog.DialogWidth);
            Assert.False(dialog.IsEscapeKeyEnabled);

            Assert.True(service.Close());
            await FlushDispatcherAsync();
            await child;

            Assert.Equal(320, dialog.DialogWidth);
            Assert.True(dialog.IsEscapeKeyEnabled);

            Assert.True(service.Close());
            await FlushDispatcherAsync();
            await parent;

            Assert.Null(dialog.DialogContent);
            Assert.Equal(500, dialog.DialogWidth);
            Assert.False(dialog.IsEscapeKeyEnabled);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Closing_parent_directly_cleans_up_stacked_nested_dialogs()
    {
        var service = new DialogService();
        var dialog = new Dialog { Service = service, IsAnimationEnabled = false };
        var window = new Window { Content = dialog };

        try
        {
            window.Show();
            Task<DialogResult> parent = service.ShowAsync(new DialogRequest("parent"));
            await FlushDispatcherAsync();

            Task<DialogResult> child = service.ShowAsync(new DialogRequest("child")
            {
                PresentationMode = DialogPresentationMode.Stack,
                IsAnimationEnabled = false,
            });
            await FlushDispatcherAsync();

            Assert.Single(dialog.GetVisualDescendants().OfType<Dialog>());

            dialog.IsOpen = false;
            await FlushDispatcherAsync();

            Assert.False(dialog.IsOpen);
            Assert.Empty(dialog.GetVisualDescendants().OfType<Dialog>());
            Assert.Equal(DialogCloseReason.Programmatic, (await child).Reason);
            Assert.Equal(DialogCloseReason.Programmatic, (await parent).Reason);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Detaching_dialog_completes_active_and_queued_requests_with_HostDetached()
    {
        var service = new DialogService();
        var dialog = new Dialog { Service = service, IsAnimationEnabled = false };
        var window = new Window { Content = dialog };

        try
        {
            window.Show();
            Task<DialogResult> first = service.ShowAsync(new DialogRequest("first"));
            Task<DialogResult> second = service.ShowAsync(new DialogRequest("second"));
            await FlushDispatcherAsync();

            window.Close();

            Assert.Equal(DialogCloseReason.HostDetached, (await first).Reason);
            Assert.Equal(DialogCloseReason.HostDetached, (await second).Reason);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Content_factory_invoked_from_background_thread_runs_on_ui_thread()
    {
        var service = new DialogService();
        var dialog = new Dialog { Service = service, IsAnimationEnabled = false };
        var window = new Window { Content = dialog };
        var ranOnUiThread = false;

        try
        {
            window.Show();
            await FlushDispatcherAsync();

            Task<DialogResult>? result = null;
            await Task.Run(() =>
            {
                result = service.ShowAsync(DialogRequest.Create(_ =>
                {
                    ranOnUiThread = Dispatcher.UIThread.CheckAccess();
                    return "bg-dialog";
                }));
            });
            await FlushDispatcherAsync();

            Assert.True(ranOnUiThread);
            Assert.Equal("bg-dialog", dialog.DialogContent);
            Assert.True(dialog.TryClose());
            await result!;
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Right_click_on_overlay_does_not_light_dismiss_dialog()
    {
        var dialog = new Dialog
        {
            IsOpen = true,
            DialogWidth = 160,
            DialogHeight = 120,
            IsLightDismissEnabled = true,
            IsAnimationEnabled = false,
            DialogContent = "dialog",
            Content = "primary",
        };
        var window = new Window { Width = 500, Height = 400, Content = dialog };

        try
        {
            window.Show();

            window.MouseDown(new Point(20, 20), MouseButton.Right, RawInputModifiers.None);
            window.MouseUp(new Point(20, 20), MouseButton.Right, RawInputModifiers.None);

            Assert.True(dialog.IsOpen);

            window.MouseDown(new Point(20, 20), MouseButton.Left, RawInputModifiers.None);
            window.MouseUp(new Point(20, 20), MouseButton.Left, RawInputModifiers.None);

            Assert.False(dialog.IsOpen);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void OverlayCompositionAnimator_handles_detached_fallback_attached_animations_and_sync_helpers()
    {
        var detached = new Border { Width = 100, Height = 80 };
        Assert.False(OverlayCompositionAnimator.HasCompositionVisual(detached));
        Assert.False(OverlayCompositionAnimator.TryAnimateOpacity(detached, 0f, 1f, TimeSpan.FromMilliseconds(120)));
        Assert.False(OverlayCompositionAnimator.TryAnimateTranslation(detached, new Vector3D(20, 0, 0), default, TimeSpan.FromMilliseconds(120)));
        Assert.False(OverlayCompositionAnimator.TryAnimateOffset(detached, new Vector3D(0, 10, 0), default, TimeSpan.FromMilliseconds(120)));
        Assert.False(OverlayCompositionAnimator.TryAnimateScale(detached, new Vector3D(0.95, 0.95, 1), new Vector3D(1, 1, 1), default, TimeSpan.FromMilliseconds(120)));

        var attached = new Border { Width = 120, Height = 80, Opacity = 0 };
        var transitions = new Transitions
        {
            new DoubleTransition { Property = Visual.OpacityProperty, Duration = TimeSpan.FromMilliseconds(200) },
        };
        attached.Transitions = transitions;
        var window = new Window { Width = 300, Height = 200, Content = attached };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            Assert.True(OverlayCompositionAnimator.HasCompositionVisual(attached));
            Assert.False(OverlayCompositionAnimator.TryAnimateOpacity(attached, 0f, 1f, TimeSpan.Zero));
            Assert.True(OverlayCompositionAnimator.TryAnimateOpacity(attached, 0f, 1f, TimeSpan.FromMilliseconds(120), new CubicEaseOut()));
            Assert.True(OverlayCompositionAnimator.TryAnimateTranslation(attached, new Vector3D(40, 0, 0), default, TimeSpan.FromMilliseconds(120)));
            Assert.True(OverlayCompositionAnimator.TryAnimateScale(
                attached,
                new Vector3D(0.96, 0.96, 1),
                new Vector3D(1, 1, 1),
                OverlayCompositionAnimator.GetCenterPoint(attached),
                TimeSpan.FromMilliseconds(120)));

            OverlayCompositionAnimator.StopAll(
                attached,
                finalOpacity: 1.0f,
                finalTranslation: OverlayCompositionAnimator.ZeroVector,
                finalScale: OverlayCompositionAnimator.UnitScale);
            OverlayCompositionAnimator.SetOpacityWithoutTransition(attached, 1.0);

            Assert.Equal(1.0, attached.Opacity);
            Assert.Same(transitions, attached.Transitions);
            CompositionVisual? visual = ElementComposition.GetElementVisual(attached);
            Assert.NotNull(visual);
            Assert.Equal(1.0f, visual!.Opacity);
            Assert.Equal(OverlayCompositionAnimator.ZeroVector, visual.Translation);
            Assert.Equal(OverlayCompositionAnimator.UnitScale, visual.Scale);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Reopening_dialog_during_close_synchronizes_composition_and_logical_state()
    {
        var dialog = new Dialog
        {
            DialogContent = "dialog",
            AnimationDuration = TimeSpan.FromMilliseconds(120),
        };
        var window = new Window { Width = 600, Height = 400, Content = dialog };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();

            var overlay = dialog.GetVisualDescendants()
                .OfType<Border>()
                .Single(control => control.Name == "PART_DialogOverlay");
            var surface = dialog.GetVisualDescendants()
                .OfType<Border>()
                .Single(control => control.Name == "PART_DialogSurface");
            var scale = Assert.IsType<ScaleTransform>(surface.RenderTransform);

            dialog.IsOpen = true;
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(170);
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            await FlushDispatcherAsync();

            Assert.Equal(1, overlay.Opacity);
            Assert.Equal(1, surface.Opacity);
            Assert.Equal(1, scale.ScaleX);

            Assert.True(dialog.TryClose());
            await Task.Delay(30);
            dialog.IsOpen = true;
            await Task.Delay(170);
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            await FlushDispatcherAsync();

            Assert.True(dialog.IsOpen);
            Assert.Equal(1, overlay.Opacity);
            Assert.Equal(1, surface.Opacity);
            Assert.Equal(1, scale.ScaleX);
            Assert.Equal(1, scale.ScaleY);
            Assert.Equal(new Vector3D(1, 1, 1), ElementComposition.GetElementVisual(surface)?.Scale);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Custom_OverlayTransition_is_invoked_without_overwriting_user_transform_or_transitions()
    {
        var transition = new RecordingOverlayTransition();
        var userTransform = new RotateTransform(15);
        var userTransitions = new Transitions
        {
            new DoubleTransition { Property = Visual.OpacityProperty, Duration = TimeSpan.FromMilliseconds(50) },
        };
        var dialog = new Dialog { OverlayTransition = transition };
        var window = new Window { Content = dialog };

        try
        {
            window.Show();
            await FlushDispatcherAsync();

            var surface = dialog.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "PART_DialogSurface");
            var overlay = dialog.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "PART_DialogOverlay");
            surface.RenderTransform = userTransform;
            surface.Transitions = userTransitions;
            overlay.Transitions = userTransitions;

            int openedCount = 0;
            int closedCount = 0;
            dialog.Opened += (_, _) => openedCount++;
            dialog.Closed += (_, _) => closedCount++;

            dialog.IsOpen = true;
            await FlushDispatcherAsync();

            Assert.Equal(1, transition.PrepareOpenCount);
            Assert.Equal(1, transition.RunOpenCount);
            Assert.Equal(1, openedCount);
            Assert.Same(userTransform, surface.RenderTransform);
            Assert.Same(userTransitions, surface.Transitions);
            Assert.Same(userTransitions, overlay.Transitions);

            Assert.True(dialog.TryClose());
            await FlushDispatcherAsync();

            Assert.Equal(1, transition.RunCloseCount);
            Assert.Equal(1, closedCount);
            Assert.Same(userTransform, surface.RenderTransform);
            Assert.Same(userTransitions, surface.Transitions);
            Assert.Same(userTransitions, overlay.Transitions);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Dialog_customizable_properties_and_protected_virtual_hooks_work()
    {
        var service = new CustomDialogService();
        var dialog = new CustomDialog
        {
            Service = service,
            IsAnimationEnabled = false,
            ScaleFrom = 0.85,
            HorizontalDialogAlignment = HorizontalAlignment.Right,
            VerticalDialogAlignment = VerticalAlignment.Bottom,
            CloseOverlayAutomationName = "Dismiss modal",
        };
        var window = new Window { Content = dialog };

        try
        {
            Assert.Throws<ArgumentException>(() => dialog.ScaleFrom = 0);
            Assert.Throws<ArgumentException>(() => dialog.ScaleFrom = double.NaN);
            Assert.Throws<ArgumentException>(() => service.Close("   "));

            window.Show();
            await FlushDispatcherAsync();

            var surface = dialog.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "PART_DialogSurface");
            var overlay = dialog.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "PART_DialogOverlay");
            var scale = Assert.IsType<ScaleTransform>(surface.RenderTransform);

            Assert.Equal(0.85, scale.ScaleX);
            Assert.Equal(HorizontalAlignment.Right, surface.HorizontalAlignment);
            Assert.Equal(VerticalAlignment.Bottom, surface.VerticalAlignment);
            Assert.Equal("Dismiss modal", AutomationProperties.GetName(overlay));

            Task<DialogResult> first = service.ShowAsync(new DialogRequest("Parent"));
            await FlushDispatcherAsync();
            Task<DialogResult> nested = service.ShowAsync(new DialogRequest("Child")
            {
                PresentationMode = DialogPresentationMode.Stack,
            });
            await FlushDispatcherAsync();

            Assert.Equal(1, service.PresentCount);
            Assert.Equal(1, dialog.OpeningCount);
            Assert.Equal(1, dialog.OpenedCount);
            Assert.Equal(1, dialog.NestedCreatedCount);

            Assert.True(service.Close(result: "child-ok"));
            await FlushDispatcherAsync();
            Assert.Equal("child-ok", (await nested).GetValue<string>());

            Assert.True(service.Close(result: "parent-ok"));
            await FlushDispatcherAsync();
            Assert.Equal("parent-ok", (await first).GetValue<string>());
            Assert.Equal(1, dialog.ClosingCount);
            Assert.Equal(1, dialog.ClosedCount);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Dialog_traps_tab_navigation_off_background_content_presenter_and_restores_on_close()
    {
        var backgroundButton = new Button { Content = "Background" };
        var dialog = new Dialog
        {
            IsAnimationEnabled = false,
            Content = backgroundButton,
            DialogContent = new Button { Content = "Inside" },
        };
        var window = new Window { Content = dialog };

        try
        {
            window.Show();
            await FlushDispatcherAsync();

            ContentPresenter contentPresenter = dialog.GetTemplateDescendants()
                .OfType<ContentPresenter>()
                .Single(p => p.Name == "PART_ContentPresenter");
            KeyboardNavigation.SetTabNavigation(contentPresenter, KeyboardNavigationMode.Continue);

            dialog.IsOpen = true;
            await FlushDispatcherAsync();

            Assert.True(contentPresenter.IsEnabled);
            Assert.Equal(KeyboardNavigationMode.None, KeyboardNavigation.GetTabNavigation(contentPresenter));

            Assert.True(dialog.TryClose());
            await FlushDispatcherAsync();

            Assert.True(contentPresenter.IsEnabled);
            Assert.Equal(KeyboardNavigationMode.Continue, KeyboardNavigation.GetTabNavigation(contentPresenter));
        }
        finally
        {
            window.Close();
        }
    }

    private sealed class RecordingOverlayTransition : IOverlayTransition
    {
        public int PrepareOpenCount { get; private set; }
        public int RunOpenCount { get; private set; }
        public int RunCloseCount { get; private set; }
        public int CancelCount { get; private set; }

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

        public void Cancel(Control host, Visual? overlay, Visual? surface) => CancelCount++;
    }

    private sealed class CustomDialog : Dialog
    {
        public int OpeningCount { get; private set; }
        public int OpenedCount { get; private set; }
        public int ClosingCount { get; private set; }
        public int ClosedCount { get; private set; }
        public int NestedCreatedCount { get; private set; }

        protected override void OnOpening(DialogOpeningEventArgs e)
        {
            OpeningCount++;
            base.OnOpening(e);
        }

        protected override void OnOpened()
        {
            OpenedCount++;
            base.OnOpened();
        }

        protected override void OnClosing(DialogClosingEventArgs e)
        {
            ClosingCount++;
            base.OnClosing(e);
        }

        protected override void OnClosed(DialogClosedEventArgs e)
        {
            ClosedCount++;
            base.OnClosed(e);
        }

        protected override Dialog CreateNestedDialog(DialogRequest request, object? content)
        {
            NestedCreatedCount++;
            return base.CreateNestedDialog(request, content);
        }
    }

    private sealed class CustomDialogService : DialogService
    {
        public int PresentCount { get; private set; }

        protected override void PresentOnHost(IDialogHost host, DialogRequest request, object? content)
        {
            if (request.PresentationMode != DialogPresentationMode.Stack)
            {
                PresentCount++;
            }

            base.PresentOnHost(host, request, content);
        }
    }

    private static async Task FlushDispatcherAsync()
    {
        await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
    }

    private sealed class RecordingDialogHostService : IDialogHostService
    {
        public IDialogHost? AttachedHost { get; private set; }

        public string? AttachedHostId { get; private set; }

        public bool WasDetached { get; private set; }

        public Task<DialogResult> ShowAsync(
            DialogRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new DialogResult(null, DialogCloseReason.Programmatic));

        public bool Close(string hostId = DialogHostIds.DefaultId, object? result = null) => false;

        public void Attach(IDialogHost host, string hostId)
        {
            AttachedHost = host;
            AttachedHostId = hostId;
        }

        public void Detach(IDialogHost host, string hostId)
        {
            WasDetached = ReferenceEquals(AttachedHost, host) && AttachedHostId == hostId;
            AttachedHost = null;
            AttachedHostId = null;
        }

        public void Complete(IDialogHost host, string hostId, object? result, DialogCloseReason reason)
        {
        }
    }

    [AvaloniaFact]
    public async Task Animated_dialog_reopen_resets_compositor_scale_and_opacity_cleanly()
    {
        var service = new DialogService();
        var dialog = new Dialog
        {
            Service = service,
            IsAnimationEnabled = true,
            AnimationDuration = TimeSpan.FromMilliseconds(45),
            Content = new Border { Background = Brushes.DarkSlateBlue },
        };
        var window = new Window { Width = 600, Height = 400, Content = dialog };

        try
        {
            window.Show();
            await FlushDispatcherAsync();

            Task<DialogResult> first = service.ShowAsync(new DialogRequest(new Border
            {
                Width = 240,
                Height = 140,
                Background = Brushes.White,
            }) { IsAnimationEnabled = true });
            await Task.Delay(130);
            Assert.True(dialog.TryClose());
            await first;
            await Task.Delay(130);

            Task<DialogResult> second = service.ShowAsync(new DialogRequest(new Border
            {
                Width = 240,
                Height = 140,
                Background = Brushes.White,
            }) { IsAnimationEnabled = true });
            await Task.Delay(140);

            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            using WriteableBitmap? bmp = window.CaptureRenderedFrame();
            Assert.NotNull(bmp);
            using ILockedFramebuffer fb = bmp!.Lock();
            byte[] row = new byte[fb.RowBytes];
            Marshal.Copy(fb.Address + (200 * fb.RowBytes), row, 0, row.Length);
            int idx = 300 * 4;
            Color centerPx = fb.Format == PixelFormats.Rgba8888
                ? Color.FromArgb(row[idx + 3], row[idx], row[idx + 1], row[idx + 2])
                : Color.FromArgb(row[idx + 3], row[idx + 2], row[idx + 1], row[idx]);
            Assert.True(centerPx.R > 240 && centerPx.G > 240 && centerPx.B > 240, $"Reopened Dialog was not visible: {centerPx}");

            Assert.True(dialog.TryClose());
            await second;
        }
        finally
        {
            window.Close();
        }
    }
}
