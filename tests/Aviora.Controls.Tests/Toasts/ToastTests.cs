using System.Runtime.InteropServices;
using System.Windows.Input;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Shapes;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Aviora.Presentation.Toasts;

namespace Aviora.Controls.Tests;

public class ToastTests
{
    [Fact]
    public void ToastHost_has_usable_defaults()
    {
        var host = new ToastHost();

        Assert.Equal(ToastPlacement.TopRight, host.Placement);
        Assert.Equal(TimeSpan.FromSeconds(4), host.DefaultDuration);
        Assert.Equal(0, host.MaxVisible);
        Assert.True(host.IsDismissible);
        Assert.True(host.IsClickDismissEnabled);
        Assert.True(host.PauseOnPointerOver);
        Assert.True(host.IsAnimationEnabled);
        Assert.Equal(TimeSpan.FromMilliseconds(220), host.EntryAnimationDuration);
        Assert.Equal(TimeSpan.FromMilliseconds(150), host.ExitAnimationDuration);
        Assert.Equal(TimeSpan.FromMilliseconds(180), host.ReflowAnimationDuration);
        Assert.NotNull(host.EntryAnimationEasing);
        Assert.NotNull(host.ExitAnimationEasing);
        Assert.Equal(12, host.SlideDistance);
        Assert.Equal(8, host.ToastSpacing);
        Assert.Equal(new Thickness(16), host.ToastMargin);
    }

    [Fact]
    public void Toast_exposes_a_dismiss_command()
    {
        var toast = new Toast();

        Assert.NotNull(toast.DismissCommand);
        Assert.Same(toast.DismissCommand, toast.GetValue(Toast.DismissCommandProperty));
    }

    [AvaloniaFact]
    public async Task Requests_created_before_attachment_are_presented_and_dismissed()
    {
        var service = new ToastService();
        IToastSession session = service.Show(new ToastRequest("Workspace ready")
        {
            Title = "Completed",
            Severity = ToastSeverity.Success,
            IsClickDismissEnabled = false,
        });
        var host = CreateHost(service);
        var window = new Window { Content = host };

        try
        {
            window.Show();
            await FlushDispatcherAsync();

            Toast toast = Assert.Single(host.ActiveToasts);
            Assert.Equal("Completed", toast.Title);
            Assert.Equal("Workspace ready", toast.Content);
            Assert.Equal(ToastSeverity.Success, toast.Severity);
            Assert.False(toast.IsClickDismissEnabled);

            Assert.True(session.Dismiss());
            await FlushDispatcherAsync();

            Assert.Equal(ToastDismissReason.Programmatic, await session.Completion);
            Assert.Empty(host.ActiveToasts);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task MaxVisible_queues_and_promotes_notifications_in_order()
    {
        var service = new ToastService();
        var host = CreateHost(service);
        host.MaxVisible = 1;
        var window = new Window { Content = host };

        try
        {
            window.Show();
            IToastSession first = service.Show(Persistent("first"));
            IToastSession second = service.Show(Persistent("second"));
            IToastSession third = service.Show(Persistent("third"));
            await FlushDispatcherAsync();

            Assert.Equal("first", Assert.Single(host.ActiveToasts).Content);
            Assert.Equal(2, host.WaitingCount);

            Assert.True(first.Dismiss());
            await FlushDispatcherAsync();

            Assert.Equal("second", Assert.Single(host.ActiveToasts).Content);
            Assert.Equal(1, host.WaitingCount);
            Assert.Equal(2, service.Clear());
            await FlushDispatcherAsync();

            Assert.Equal(ToastDismissReason.Cleared, await second.Completion);
            Assert.Equal(ToastDismissReason.Cleared, await third.Completion);
            Assert.Empty(host.ActiveToasts);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task MaxVisible_zero_does_not_limit_visible_notifications()
    {
        var service = new ToastService();
        var host = CreateHost(service);
        var window = new Window { Content = host };

        try
        {
            window.Show();
            service.Show(Persistent("first"));
            service.Show(Persistent("second"));
            service.Show(Persistent("third"));
            service.Show(Persistent("fourth"));
            await FlushDispatcherAsync();

            Assert.Equal(4, host.ActiveToasts.Count);
            Assert.Equal(0, host.WaitingCount);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Requests_can_mix_placements_within_one_host()
    {
        var service = new ToastService();
        var host = CreateHost(service);
        var window = new Window { Content = host };

        try
        {
            window.Show();
            service.Show(new ToastRequest("left")
            {
                Duration = Timeout.InfiniteTimeSpan,
                Placement = ToastPlacement.TopLeft,
            });
            service.Show(new ToastRequest("right")
            {
                Duration = Timeout.InfiniteTimeSpan,
                Placement = ToastPlacement.BottomRight,
            });
            await FlushDispatcherAsync();

            Toast left = host.ActiveToasts.Single(toast => toast.Placement == ToastPlacement.TopLeft);
            Toast right = host.ActiveToasts.Single(toast => toast.Placement == ToastPlacement.BottomRight);
            Assert.Equal(HorizontalAlignment.Left, left.HorizontalAlignment);
            Assert.Equal(HorizontalAlignment.Right, right.HorizontalAlignment);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task ToastTemplate_is_applied_to_generated_controls()
    {
        IDataTemplate template = new FuncDataTemplate<string>(
            (value, _) => new TextBlock { Text = value?.ToUpperInvariant() });
        var service = new ToastService();
        var host = CreateHost(service);
        host.ToastTemplate = template;
        var window = new Window { Content = host };

        try
        {
            window.Show();
            service.Show(Persistent("custom content"));
            await FlushDispatcherAsync();

            Assert.Same(template, Assert.Single(host.ActiveToasts).ContentTemplate);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Action_command_can_dismiss_with_the_action_reason()
    {
        var command = new RecordingCommand();
        var service = new ToastService();
        var host = CreateHost(service);
        var window = new Window { Content = host };
        object parameter = new();

        try
        {
            window.Show();
            IToastSession session = service.Show(new ToastRequest("A newer version is available")
            {
                Duration = Timeout.InfiniteTimeSpan,
                ActionText = "Install",
                ActionCommand = command,
                ActionCommandParameter = parameter,
            });
            await FlushDispatcherAsync();

            Toast toast = Assert.Single(host.ActiveToasts);
            Assert.NotNull(toast.ActionCommand);
            toast.ActionCommand.Execute(null);
            await FlushDispatcherAsync();

            Assert.Same(parameter, command.Parameter);
            Assert.Equal(ToastDismissReason.Action, await session.Completion);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Toast_auto_dismisses_after_its_duration()
    {
        var service = new ToastService();
        var host = CreateHost(service);
        host.DefaultDuration = TimeSpan.FromMilliseconds(30);
        var window = new Window { Content = host };

        try
        {
            window.Show();
            IToastSession session = service.Show(new ToastRequest("Saved"));
            await FlushDispatcherAsync();
            await Task.Delay(80);
            await FlushDispatcherAsync();

            Assert.Equal(ToastDismissReason.Timeout, await session.Completion);
            Assert.Empty(host.ActiveToasts);
        }
        finally
        {
            window.Close();
        }
    }

    [Fact]
    public async Task Cancellation_before_attachment_completes_the_session()
    {
        var service = new ToastService();
        using var cancellation = new CancellationTokenSource();
        IToastSession session = service.Show(Persistent("pending"), cancellation.Token);

        cancellation.Cancel();

        Assert.Equal(ToastDismissReason.Canceled, await session.Completion);
        Assert.True(session.IsDismissed);
    }

    [AvaloniaFact]
    public async Task Host_ids_route_notifications_independently()
    {
        const string secondaryId = "Secondary";
        var service = new ToastService();
        var primary = CreateHost(service);
        var secondary = CreateHost(service);
        secondary.HostId = secondaryId;
        var primaryWindow = new Window { Content = primary };
        var secondaryWindow = new Window { Content = secondary };

        try
        {
            primaryWindow.Show();
            secondaryWindow.Show();
            service.Show(Persistent("primary"));
            service.Show(new ToastRequest("secondary")
            {
                HostId = secondaryId,
                Duration = Timeout.InfiniteTimeSpan,
            });
            await FlushDispatcherAsync();

            Assert.Equal("primary", Assert.Single(primary.ActiveToasts).Content);
            Assert.Equal("secondary", Assert.Single(secondary.ActiveToasts).Content);
        }
        finally
        {
            primaryWindow.Close();
            secondaryWindow.Close();
        }
    }

    [AvaloniaFact]
    public async Task Content_factory_receives_the_presentation_session()
    {
        IToastSession? received = null;
        var service = new ToastService();
        var host = CreateHost(service);
        var window = new Window { Content = host };

        try
        {
            window.Show();
            IToastSession session = service.Show(ToastRequest.Create(candidate =>
            {
                received = candidate;
                return "session content";
            }));
            await FlushDispatcherAsync();

            Assert.Same(session, received);
            Assert.Equal("session content", Assert.Single(host.ActiveToasts).Content);
        }
        finally
        {
            window.Close();
        }
    }

    [Fact]
    public void Invalid_duration_is_rejected()
    {
        var service = new ToastService();

        Assert.Throws<ArgumentOutOfRangeException>(() => service.Show(new ToastRequest("invalid")
        {
            Duration = TimeSpan.Zero,
        }, TestContext.Current.CancellationToken));
    }

    [AvaloniaFact]
    public async Task Animated_toast_starts_offset_without_premature_transitions_until_first_frame_commits()
    {
        var service = new ToastService();
        var host = new ToastHost
        {
            Service = service,
            IsAnimationEnabled = true,
            DefaultDuration = Timeout.InfiniteTimeSpan,
            EntryAnimationDuration = TimeSpan.FromMilliseconds(160),
            SlideDistance = 16,
            Placement = ToastPlacement.TopRight,
        };
        var window = new Window { Width = 600, Height = 400, Content = host };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();

            double? opacityOnOpen = null;
            double? offsetXOnOpen = null;
            Avalonia.Animation.Transitions? controlTransitionsOnOpen = null;
            Avalonia.Animation.Transitions? transformTransitionsOnOpen = null;
            bool observedDuringFirstFrame = false;
            double? opacityDuringFirstFrame = null;
            double? offsetXDuringFirstFrame = null;
            Avalonia.Animation.Transitions? controlTransitionsDuringFirstFrame = null;
            Avalonia.Animation.Transitions? transformTransitionsDuringFirstFrame = null;

            host.ToastOpened += (_, args) =>
            {
                var openedGroup = Assert.IsType<TransformGroup>(args.Toast.RenderTransform);
                var openedTransform = openedGroup.Children.OfType<TranslateTransform>().Last();
                opacityOnOpen = args.Toast.Opacity;
                offsetXOnOpen = openedTransform.X;
                controlTransitionsOnOpen = args.Toast.Transitions;
                transformTransitionsOnOpen = openedTransform.Transitions;

                window.RequestAnimationFrame(_ =>
                {
                    observedDuringFirstFrame = true;
                    opacityDuringFirstFrame = args.Toast.Opacity;
                    offsetXDuringFirstFrame = openedTransform.X;
                    controlTransitionsDuringFirstFrame = args.Toast.Transitions;
                    transformTransitionsDuringFirstFrame = openedTransform.Transitions;
                });
            };

            service.Show(Persistent("animated"));
            await FlushDispatcherAsync();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();

            Toast toast = Assert.Single(host.ActiveToasts);
            var group = Assert.IsType<TransformGroup>(toast.RenderTransform);
            var entryTransform = group.Children.OfType<TranslateTransform>().Last();

            Assert.Equal(0, opacityOnOpen);
            Assert.Equal(16, offsetXOnOpen);
            Assert.Null(controlTransitionsOnOpen);
            Assert.Null(transformTransitionsOnOpen);
            Assert.True(observedDuringFirstFrame);
            Assert.Equal(0, opacityDuringFirstFrame);
            Assert.Equal(16, offsetXDuringFirstFrame);
            Assert.Null(controlTransitionsDuringFirstFrame);
            Assert.Null(transformTransitionsDuringFirstFrame);

            Assert.NotNull(toast.Transitions);
            Assert.NotNull(entryTransform.Transitions);

            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(50);
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();

            Assert.InRange(entryTransform.X, 0.1, 15.9);

            await Task.Delay(200);
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            await FlushDispatcherAsync();

            Assert.Equal(1, toast.Opacity);
            Assert.Equal(0, entryTransform.X);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Dismissing_toast_while_entry_is_pending_completes_immediately()
    {
        var service = new ToastService();
        var host = new ToastHost
        {
            Service = service,
            IsAnimationEnabled = true,
            DefaultDuration = Timeout.InfiniteTimeSpan,
            EntryAnimationDuration = TimeSpan.FromMilliseconds(160),
            ExitAnimationDuration = TimeSpan.FromMilliseconds(160),
        };
        var window = new Window { Width = 600, Height = 400, Content = host };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            IToastSession session = service.Show(Persistent("ephemeral"));
            Assert.True(session.Dismiss());

            Assert.Equal(ToastDismissReason.Programmatic, await session.Completion);
            Assert.Empty(host.ActiveToasts);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Reflow_snaps_without_transition_then_animates_after_first_frame_commits()
    {
        var service = new ToastService();
        var host = new ToastHost
        {
            Service = service,
            IsAnimationEnabled = true,
            DefaultDuration = Timeout.InfiniteTimeSpan,
            EntryAnimationDuration = TimeSpan.FromMilliseconds(40),
            ReflowAnimationDuration = TimeSpan.FromMilliseconds(160),
            Placement = ToastPlacement.TopRight,
        };
        var window = new Window { Width = 600, Height = 400, Content = host };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            service.Show(Persistent("first"));
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            await Task.Delay(80);
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            await FlushDispatcherAsync();

            Toast first = Assert.Single(host.ActiveToasts);
            var firstGroup = Assert.IsType<TransformGroup>(first.RenderTransform);
            var reflowTransform = firstGroup.Children.OfType<TranslateTransform>().First();

            double? reflowYOnInsert = null;
            Avalonia.Animation.Transitions? reflowTransitionsOnInsert = null;
            bool observedDuringFirstFrame = false;
            double? reflowYDuringFirstFrame = null;
            Avalonia.Animation.Transitions? reflowTransitionsDuringFirstFrame = null;

            host.ToastOpened += (_, args) =>
            {
                if (!Equals(args.Request.Content, "second"))
                {
                    return;
                }

                reflowYOnInsert = reflowTransform.Y;
                reflowTransitionsOnInsert = reflowTransform.Transitions;
                window.RequestAnimationFrame(_ =>
                {
                    observedDuringFirstFrame = true;
                    reflowYDuringFirstFrame = reflowTransform.Y;
                    reflowTransitionsDuringFirstFrame = reflowTransform.Transitions;
                });
            };

            service.Show(Persistent("second"));
            await FlushDispatcherAsync();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();

            Assert.NotNull(reflowYOnInsert);
            Assert.True(reflowYOnInsert < 0);
            Assert.Null(reflowTransitionsOnInsert);
            Assert.True(observedDuringFirstFrame);
            Assert.True(reflowYDuringFirstFrame < 0);
            Assert.Null(reflowTransitionsDuringFirstFrame);
            Assert.NotNull(reflowTransform.Transitions);

            await Task.Delay(220);
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            await FlushDispatcherAsync();

            Assert.Equal(0, reflowTransform.Y);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Detaching_host_raises_ToastClosed_with_HostDetached_and_completes_sessions()
    {
        var service = new ToastService();
        var host = CreateHost(service);
        host.MaxVisible = 1;
        var closedReasons = new List<ToastDismissReason>();
        host.ToastClosed += (_, args) => closedReasons.Add(args.Reason);
        var window = new Window { Content = host };

        try
        {
            window.Show();
            IToastSession first = service.Show(Persistent("first"));
            IToastSession second = service.Show(Persistent("second"));
            await FlushDispatcherAsync();

            Assert.Single(host.ActiveToasts);
            Assert.Equal(1, host.WaitingCount);

            window.Close();

            Assert.Equal(ToastDismissReason.HostDetached, await first.Completion);
            Assert.Equal(ToastDismissReason.HostDetached, await second.Completion);
            Assert.Equal(0, host.ActiveCount);
            Assert.Equal([ToastDismissReason.HostDetached, ToastDismissReason.HostDetached], closedReasons);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Content_factory_invoked_from_background_thread_runs_on_ui_thread()
    {
        var service = new ToastService();
        var host = CreateHost(service);
        var window = new Window { Content = host };
        var ranOnUiThread = false;

        try
        {
            window.Show();
            await FlushDispatcherAsync();

            IToastSession session = await Task.Run(() => service.Show(ToastRequest.Create(_ =>
            {
                ranOnUiThread = Dispatcher.UIThread.CheckAccess();
                return "background content";
            })));
            await FlushDispatcherAsync();

            Assert.True(ranOnUiThread);
            Assert.Equal("background content", Assert.Single(host.ActiveToasts).Content);
            Assert.True(session.Dismiss());
            await FlushDispatcherAsync();
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Duplicate_host_registration_failure_rolls_back_attachment()
    {
        var service = new ToastService();
        var primary = CreateHost(service);
        primary.HostId = "primary";
        var secondary = CreateHost(service);
        secondary.HostId = "secondary";
        var primaryWindow = new Window { Content = primary };
        var secondaryWindow = new Window { Content = secondary };

        try
        {
            primaryWindow.Show();
            secondaryWindow.Show();
            await FlushDispatcherAsync();

            Assert.Throws<InvalidOperationException>(() => secondary.HostId = "primary");

            secondary.HostId = "secondary";
            service.Show(new ToastRequest("to-primary") { HostId = "primary", Duration = Timeout.InfiniteTimeSpan });
            service.Show(new ToastRequest("to-secondary") { HostId = "secondary", Duration = Timeout.InfiniteTimeSpan });
            await FlushDispatcherAsync();

            Assert.Equal("to-primary", Assert.Single(primary.ActiveToasts).Content);
            Assert.Equal("to-secondary", Assert.Single(secondary.ActiveToasts).Content);
        }
        finally
        {
            primaryWindow.Close();
            secondaryWindow.Close();
        }
    }

    [AvaloniaFact]
    public async Task Hovering_during_entry_animation_pauses_lifetime_until_pointer_exits()
    {
        var service = new ToastService();
        var host = new ToastHost
        {
            Service = service,
            IsAnimationEnabled = true,
            PauseOnPointerOver = true,
            EntryAnimationDuration = TimeSpan.FromMilliseconds(120),
            ExitAnimationDuration = TimeSpan.Zero,
            DefaultDuration = TimeSpan.FromMilliseconds(60),
            SlideDistance = 0,
            Placement = ToastPlacement.TopRight,
        };
        var window = new Window { Width = 600, Height = 400, Content = host };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();

            IToastSession session = service.Show(new ToastRequest("hovered"));
            await FlushDispatcherAsync();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();

            Toast toast = Assert.Single(host.ActiveToasts);
            Point? center = toast.TranslatePoint(new Point(toast.Bounds.Width / 2, toast.Bounds.Height / 2), window);
            Assert.NotNull(center);

            window.MouseMove(center.Value, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            Assert.True(toast.IsPointerOver);

            await Task.Delay(220);
            await FlushDispatcherAsync();

            Assert.False(session.Completion.IsCompleted);
            Assert.Single(host.ActiveToasts);

            window.MouseMove(new Point(1, 1), RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(140);
            await FlushDispatcherAsync();

            Assert.Equal(ToastDismissReason.Timeout, await session.Completion);
            Assert.Empty(host.ActiveToasts);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Shared_lifetime_timer_expires_staggered_toasts_in_order_and_stops_when_empty_or_detached()
    {
        var service = new ToastService();
        var host = CreateHost(service);
        var closedOrder = new List<string>();
        host.ToastClosed += (_, args) =>
        {
            if (args.Reason == ToastDismissReason.Timeout && args.Request.Content is string label)
            {
                closedOrder.Add(label);
            }
        };
        var window = new Window { Width = 600, Height = 400, Content = host };

        try
        {
            window.Show();
            await FlushDispatcherAsync();

            Assert.False(host.IsLifetimeTimerRunning);

            IToastSession slow = service.Show(new ToastRequest("slow") { Duration = TimeSpan.FromMilliseconds(220) });
            IToastSession fast = service.Show(new ToastRequest("fast") { Duration = TimeSpan.FromMilliseconds(50) });
            IToastSession medium = service.Show(new ToastRequest("medium") { Duration = TimeSpan.FromMilliseconds(130) });
            await FlushDispatcherAsync();

            Assert.True(host.IsLifetimeTimerRunning);

            await Task.WhenAll(fast.Completion, medium.Completion, slow.Completion).WaitAsync(TimeSpan.FromSeconds(2));
            await FlushDispatcherAsync();

            Assert.Equal(["fast", "medium", "slow"], closedOrder);
            Assert.Empty(host.ActiveToasts);
            Assert.False(host.IsLifetimeTimerRunning);

            IToastSession longToast = service.Show(new ToastRequest("long") { Duration = TimeSpan.FromSeconds(30) });
            await FlushDispatcherAsync();
            Assert.True(host.IsLifetimeTimerRunning);

            window.Close();
            Assert.Equal(ToastDismissReason.HostDetached, await longToast.Completion);
            Assert.False(host.IsLifetimeTimerRunning);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Hovering_one_toast_pauses_only_that_toast_without_delaying_others()
    {
        var service = new ToastService();
        var host = CreateHost(service);
        host.PauseOnPointerOver = true;
        var window = new Window { Width = 600, Height = 400, Content = host };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            // Show "other" first and "hovered" second so "hovered" sits at index 0 (TopRight)
            // and does not shift out from under the pointer when "other" expires below it.
            IToastSession otherSession = service.Show(new ToastRequest("other") { Duration = TimeSpan.FromMilliseconds(140) });
            IToastSession hoveredSession = service.Show(new ToastRequest("hovered") { Duration = TimeSpan.FromMilliseconds(100) });
            await FlushDispatcherAsync();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();

            Toast hoveredToast = host.ActiveToasts.Single(toast => Equals(toast.Content, "hovered"));
            Point? hoveredCenter = hoveredToast.TranslatePoint(
                new Point(hoveredToast.Bounds.Width / 2, hoveredToast.Bounds.Height / 2),
                window);
            Assert.NotNull(hoveredCenter);

            window.MouseMove(hoveredCenter.Value, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            Assert.True(hoveredToast.IsPointerOver);

            await otherSession.Completion.WaitAsync(TimeSpan.FromSeconds(2));
            await FlushDispatcherAsync();

            Assert.Equal(ToastDismissReason.Timeout, await otherSession.Completion);
            Assert.False(hoveredSession.Completion.IsCompleted);
            Assert.Single(host.ActiveToasts);
            Assert.False(host.IsLifetimeTimerRunning);

            window.MouseMove(new Point(1, 1), RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            Assert.True(host.IsLifetimeTimerRunning);

            Assert.Equal(ToastDismissReason.Timeout, await hoveredSession.Completion.WaitAsync(TimeSpan.FromSeconds(2)));
            await FlushDispatcherAsync();
            Assert.Empty(host.ActiveToasts);
            Assert.False(host.IsLifetimeTimerRunning);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Custom_OverlayTransition_on_ToastHost_preserves_user_transform_and_transitions()
    {
        var transition = new RecordingToastTransition();
        var userTransform = new RotateTransform(5);
        var userTransitions = new Transitions
        {
            new DoubleTransition { Property = Visual.OpacityProperty, Duration = TimeSpan.FromMilliseconds(40) },
        };
        var service = new ToastService();
        var host = new CustomToastHost
        {
            Service = service,
            OverlayTransition = transition,
            CustomTransform = userTransform,
            CustomTransitions = userTransitions,
        };
        var window = new Window { Content = host };

        try
        {
            window.Show();
            IToastSession session = service.Show(Persistent("Custom animated toast"));
            await FlushDispatcherAsync();

            Toast toast = Assert.Single(host.ActiveToasts);
            Assert.Equal(1, transition.PrepareOpenCount);
            Assert.Equal(1, transition.RunOpenCount);
            Assert.Same(userTransform, toast.RenderTransform);
            Assert.Same(userTransitions, toast.Transitions);
            Assert.Equal(1, host.CreateContainerCount);
            Assert.Equal(1, host.OpenedHookCount);

            Assert.True(session.Dismiss());
            await FlushDispatcherAsync();

            Assert.Equal(1, transition.RunCloseCount);
            Assert.Equal(ToastDismissReason.Programmatic, await session.Completion);
            Assert.Equal(1, host.ClosedHookCount);
            Assert.Same(userTransform, toast.RenderTransform);
            Assert.Same(userTransitions, toast.Transitions);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task ToastService_options_MaxQueueSize_subclassing_StackOrder_and_Toast_customization_work()
    {
        var options = new ToastServiceOptions
        {
            DefaultPlacement = ToastPlacement.BottomLeft,
            DefaultDuration = Timeout.InfiniteTimeSpan,
            DefaultSeverity = ToastSeverity.Warning,
            DefaultDismissible = false,
            MaxQueueSize = 2,
        };
        var service = new CustomToastService(options);
        var host = CreateHost(service);
        host.StackOrder = ToastStackOrder.OldestOnTop;
        host.ReflowAnimationEasing = new QuadraticEaseOut();
        var window = new Window { Content = host };

        try
        {
            Assert.Throws<ArgumentException>(() => service.Clear("  "));
            window.Show();

            IToastSession first = service.Show(new ToastRequest("First"));
            IToastSession second = service.Show(new ToastRequest("Second"));
            IToastSession third = service.Show(new ToastRequest("Third") { Severity = ToastSeverity.Success });
            await FlushDispatcherAsync();

            // MaxQueueSize = 2 evicted the oldest toast ("First").
            Assert.Equal(ToastDismissReason.Cleared, await first.Completion);
            Assert.Equal(2, host.ActiveToasts.Count);
            Assert.True(service.PresentCount >= 2);

            Toast secondToast = host.ActiveToasts.Single(t => Equals(t.Content, "Second"));
            Toast thirdToast = host.ActiveToasts.Single(t => Equals(t.Content, "Third"));

            Assert.Equal(ToastPlacement.BottomLeft, secondToast.Placement);
            Assert.Equal(ToastSeverity.Warning, secondToast.Severity);
            Assert.False(secondToast.IsDismissible);
            Assert.Equal(ToastSeverity.Success, thirdToast.Severity);

            // StackOrder = OldestOnTop places older toast at index 0 and newer toast at index 1.
            StackPanel bottomLeftPanel = host.GetVisualDescendants()
                .OfType<StackPanel>()
                .Single(p => p.Name == ToastHost.BottomLeftPartName);
            Assert.Same(secondToast, bottomLeftPanel.Children[0]);
            Assert.Same(thirdToast, bottomLeftPanel.Children[1]);

            // Toast does not clip its own BoxShadow to rectangular bounds.
            Assert.False(secondToast.ClipToBounds);

            // Toast.BoxShadow & Toast.DismissAutomationName customization
            var shadow = new BoxShadows(new BoxShadow { Blur = 12, OffsetY = 4 });
            secondToast.BoxShadow = shadow;
            secondToast.DismissAutomationName = "Close alert";
            Assert.Equal(shadow, secondToast.BoxShadow);

            Button closeButton = secondToast.GetVisualDescendants()
                .OfType<Button>()
                .Single(b => b.Name == Toast.ClosePartName);
            Assert.Equal("Close alert", AutomationProperties.GetName(closeButton));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Stacked_mode_arranges_3D_deck_with_uniform_width_depth_transforms_opacity_zindex_and_overhang_clip()
    {
        var service = new ToastService();
        var host = CreateHost(service);
        host.StackLayoutMode = ToastStackLayoutMode.Stacked;
        host.MaxStackedVisible = 3;
        host.StackPeekOffset = 12;
        host.StackScaleStep = 0.05;
        host.StackOpacityStep = 0.15;
        host.StackTiltAngle = 4.0;
        var window = new Window { Width = 900, Height = 560, Content = host };

        try
        {
            window.Show();
            await FlushDispatcherAsync();

            service.Show(new ToastRequest("Oldest hidden layer") { Title = "Archived", Placement = ToastPlacement.TopRight });
            service.Show(new ToastRequest("Cached artifacts.") { Title = "Build", Placement = ToastPlacement.TopRight });
            service.Show(new ToastRequest("This is a much taller multi-line warning notification body that wraps across multiple lines inside the card to verify overhang clipping in collapsed 3D deck mode.") { Title = "Memory", Placement = ToastPlacement.TopRight });
            service.Show(new ToastRequest("Done.") { Title = "Ready", Placement = ToastPlacement.TopRight });

            service.Show(new ToastRequest("Oldest bottom") { Title = "Archived", Placement = ToastPlacement.BottomRight });
            service.Show(new ToastRequest("Connected.") { Title = "Telemetry", Placement = ToastPlacement.BottomRight });
            service.Show(new ToastRequest("Another taller multi-line warning message that exceeds the front toast height so bottom overhang clipping is exercised cleanly.") { Title = "Pressure", Placement = ToastPlacement.BottomRight });
            service.Show(new ToastRequest("All passed.") { Title = "Verified", Placement = ToastPlacement.BottomRight });

            await FlushDispatcherAsync();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();

            // Template parts still satisfy StackPanel compatibility while using ToastStackPanel.
            StackPanel topRight = host.GetVisualDescendants().OfType<StackPanel>().Single(p => p.Name == ToastHost.TopRightPartName);
            StackPanel bottomRight = host.GetVisualDescendants().OfType<StackPanel>().Single(p => p.Name == ToastHost.BottomRightPartName);
            Assert.IsType<ToastStackPanel>(topRight);
            Assert.IsType<ToastStackPanel>(bottomRight);
            Assert.Equal(4, topRight.Children.Count);
            Assert.Equal(4, bottomRight.Children.Count);

            Toast trFront = Assert.IsType<Toast>(topRight.Children[0]);
            Toast trMid = Assert.IsType<Toast>(topRight.Children[1]);
            Toast trBack = Assert.IsType<Toast>(topRight.Children[2]);
            Toast trHidden = Assert.IsType<Toast>(topRight.Children[3]);

            // Uniform widths across the stacked deck + wrapped multi-line height on taller card.
            Assert.Equal(trFront.Bounds.Width, trMid.Bounds.Width, precision: 1);
            Assert.Equal(trFront.Bounds.Width, trBack.Bounds.Width, precision: 1);
            Assert.True(trMid.Bounds.Height > trFront.Bounds.Height + 10);

            // Collapsed panel height = front card + (MaxStackedVisible - 1) * StackPeekOffset.
            Assert.Equal(trFront.Bounds.Height + 24, topRight.Bounds.Height, precision: 1);

            // Front card visuals & pseudo-classes.
            Assert.Equal(4, trFront.ZIndex);
            Assert.Equal(1.0, trFront.Opacity, precision: 3);
            Assert.True(trFront.IsHitTestVisible);
            Assert.Null(trFront.Clip);
            Assert.Contains(":stacked", trFront.Classes);
            Assert.Contains(":stack-front", trFront.Classes);
            Assert.DoesNotContain(":stack-hidden", trFront.Classes);
            AssertStackTransform(trFront, expectedScale: 1.0, expectedAngleX: 0.0);

            // Layer 2 (depth = 1, taller card gets overhang clip).
            Assert.Equal(3, trMid.ZIndex);
            Assert.Equal(0.85, trMid.Opacity, precision: 3);
            Assert.False(trMid.IsHitTestVisible);
            Assert.NotNull(trMid.Clip);
            Assert.Contains(":stacked", trMid.Classes);
            Assert.DoesNotContain(":stack-front", trMid.Classes);
            Assert.DoesNotContain(":stack-hidden", trMid.Classes);
            AssertStackTransform(trMid, expectedScale: 0.95, expectedAngleX: 4.0);

            // Layer 3 (depth = 2).
            Assert.Equal(2, trBack.ZIndex);
            Assert.Equal(0.70, trBack.Opacity, precision: 3);
            Assert.False(trBack.IsHitTestVisible);
            AssertStackTransform(trBack, expectedScale: 0.90, expectedAngleX: 8.0);

            // Layer 4 (depth = 3 >= MaxStackedVisible -> hidden).
            Assert.Equal(1, trHidden.ZIndex);
            Assert.Equal(0.0, trHidden.Opacity, precision: 3);
            Assert.False(trHidden.IsHitTestVisible);
            Assert.Contains(":stack-hidden", trHidden.Classes);

            // BottomRight mirrors tilt sign and clips bottom overhang cleanly.
            Toast brFront = Assert.IsType<Toast>(bottomRight.Children[0]);
            Toast brMid = Assert.IsType<Toast>(bottomRight.Children[1]);
            Toast brBack = Assert.IsType<Toast>(bottomRight.Children[2]);
            Assert.Equal(brFront.Bounds.Width, brMid.Bounds.Width, precision: 1);
            Assert.True(brMid.Bounds.Height > brFront.Bounds.Height + 10);
            Assert.Equal(brFront.Bounds.Height + 24, bottomRight.Bounds.Height, precision: 1);
            Assert.Null(brFront.Clip);
            Assert.NotNull(brMid.Clip);
            AssertStackTransform(brMid, expectedScale: 0.95, expectedAngleX: -4.0);
            AssertStackTransform(brBack, expectedScale: 0.90, expectedAngleX: -8.0);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Hovering_stacked_placement_expands_only_hovered_region_and_collapses_after_delay()
    {
        var service = new ToastService();
        var host = CreateHost(service);
        host.StackLayoutMode = ToastStackLayoutMode.Stacked;
        host.MaxStackedVisible = 3;
        host.StackCollapseDelay = TimeSpan.FromMilliseconds(120);
        var window = new Window { Width = 900, Height = 560, Content = host };

        try
        {
            window.Show();
            await FlushDispatcherAsync();

            for (int i = 1; i <= 4; i++)
            {
                service.Show(new ToastRequest($"Bottom #{i}") { Title = $"B{i}", Placement = ToastPlacement.BottomRight });
            }

            for (int i = 1; i <= 3; i++)
            {
                service.Show(new ToastRequest($"Top #{i}") { Title = $"T{i}", Placement = ToastPlacement.TopRight });
            }

            await FlushDispatcherAsync();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();

            ToastStackPanel bottomRight = host.GetVisualDescendants().OfType<ToastStackPanel>().Single(p => p.Name == ToastHost.BottomRightPartName);
            ToastStackPanel topRight = host.GetVisualDescendants().OfType<ToastStackPanel>().Single(p => p.Name == ToastHost.TopRightPartName);
            double collapsedBottomHeight = bottomRight.Bounds.Height;
            Assert.False(host.IsStackExpanded);
            Assert.DoesNotContain(":stack-expanded", host.Classes);

            Point brCenter = bottomRight.TranslatePoint(new Point(bottomRight.Bounds.Width * 0.5, bottomRight.Bounds.Height * 0.5), window)!.Value;
            window.MouseMove(brCenter, RawInputModifiers.None);
            await FlushDispatcherAsync();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();

            // BottomRight expanded, TopRight stayed collapsed.
            Assert.True(host.IsStackExpanded);
            Assert.Contains(":stack-expanded", host.Classes);
            Assert.True(bottomRight.Bounds.Height > collapsedBottomHeight + 100);

            foreach (Toast brToast in bottomRight.Children.OfType<Toast>())
            {
                Assert.Equal(1.0, brToast.Opacity, precision: 3);
                Assert.True(brToast.IsHitTestVisible);
                Assert.Null(brToast.Clip);
                Assert.DoesNotContain(":stacked", brToast.Classes);
                Assert.DoesNotContain(":stack-hidden", brToast.Classes);
                AssertStackTransform(brToast, expectedScale: 1.0, expectedAngleX: 0.0);
            }

            Toast trDepth1 = Assert.IsType<Toast>(topRight.Children[1]);
            Assert.Contains(":stacked", trDepth1.Classes);
            AssertStackTransform(trDepth1, expectedScale: 0.95, expectedAngleX: 4.0);

            // Moving pointer away does NOT collapse immediately (grace delay), and re-entering cancels collapse.
            window.MouseMove(new Point(10, 10), RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            Assert.True(host.IsStackExpanded);

            await Task.Delay(40);
            Point brExpandedCenter = bottomRight.TranslatePoint(new Point(bottomRight.Bounds.Width * 0.5, bottomRight.Bounds.Height * 0.5), window)!.Value;
            window.MouseMove(brExpandedCenter, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(130);
            await FlushDispatcherAsync();
            Assert.True(host.IsStackExpanded);

            // Leaving and waiting past StackCollapseDelay collapses cleanly.
            window.MouseMove(new Point(10, 10), RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(200);
            await FlushDispatcherAsync();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();

            Assert.False(host.IsStackExpanded);
            Assert.DoesNotContain(":stack-expanded", host.Classes);
            Assert.Equal(collapsedBottomHeight, bottomRight.Bounds.Height, precision: 1);
            Toast brDepth1 = Assert.IsType<Toast>(bottomRight.Children[1]);
            Assert.Contains(":stacked", brDepth1.Classes);
            AssertStackTransform(brDepth1, expectedScale: 0.95, expectedAngleX: -4.0);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Hovering_stacked_placement_pauses_lifetimes_in_region_and_resumes_after_collapse()
    {
        var service = new ToastService();
        var host = CreateHost(service);
        host.StackLayoutMode = ToastStackLayoutMode.Stacked;
        host.PauseOnPointerOver = true;
        host.StackCollapseDelay = TimeSpan.FromMilliseconds(50);
        var window = new Window { Width = 900, Height = 560, Content = host };

        try
        {
            window.Show();
            await FlushDispatcherAsync();

            IToastSession br1 = service.Show(new ToastRequest("BR 1") { Placement = ToastPlacement.BottomRight, Duration = TimeSpan.FromMilliseconds(120) });
            IToastSession br2 = service.Show(new ToastRequest("BR 2") { Placement = ToastPlacement.BottomRight, Duration = TimeSpan.FromMilliseconds(140) });
            IToastSession tr1 = service.Show(new ToastRequest("TR 1") { Placement = ToastPlacement.TopRight, Duration = TimeSpan.FromMilliseconds(80) });
            await FlushDispatcherAsync();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();

            ToastStackPanel bottomRight = host.GetVisualDescendants().OfType<ToastStackPanel>().Single(p => p.Name == ToastHost.BottomRightPartName);
            Point brCenter = bottomRight.TranslatePoint(new Point(bottomRight.Bounds.Width * 0.5, bottomRight.Bounds.Height * 0.5), window)!.Value;
            window.MouseMove(brCenter, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            Assert.True(host.IsStackExpanded);

            // TopRight toast expires normally while hovered BottomRight toasts stay paused.
            Assert.Equal(ToastDismissReason.Timeout, await tr1.Completion.WaitAsync(TimeSpan.FromSeconds(2)));
            await Task.Delay(120);
            await FlushDispatcherAsync();
            Assert.False(br1.Completion.IsCompleted);
            Assert.False(br2.Completion.IsCompleted);

            // Leaving collapses BottomRight and resumes both paused lifetimes.
            window.MouseMove(new Point(10, 10), RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            await Task.WhenAll(br1.Completion, br2.Completion).WaitAsync(TimeSpan.FromSeconds(2));
            await FlushDispatcherAsync();

            Assert.Empty(host.ActiveToasts);
            Assert.False(host.IsStackExpanded);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Programmatic_IsStackExpanded_runtime_mode_switch_OldestOnTop_and_disabled_hover_work()
    {
        var service = new ToastService();
        var host = CreateHost(service);
        host.StackLayoutMode = ToastStackLayoutMode.Stacked;
        host.StackOrder = ToastStackOrder.OldestOnTop;
        host.ExpandStackOnPointerOver = false;
        var window = new Window { Width = 900, Height = 560, Content = host };

        try
        {
            window.Show();
            await FlushDispatcherAsync();

            service.Show(new ToastRequest("Older") { Title = "First", Placement = ToastPlacement.BottomRight });
            service.Show(new ToastRequest("Newer") { Title = "Second", Placement = ToastPlacement.BottomRight });
            await FlushDispatcherAsync();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();

            ToastStackPanel bottomRight = host.GetVisualDescendants().OfType<ToastStackPanel>().Single(p => p.Name == ToastHost.BottomRightPartName);
            Toast older = Assert.IsType<Toast>(bottomRight.Children[0]);
            Toast newer = Assert.IsType<Toast>(bottomRight.Children[1]);

            // OldestOnTop at BottomRight places newest toast at the front (depth 0) and older toast behind (depth 1).
            Assert.Contains(":stack-front", newer.Classes);
            Assert.DoesNotContain(":stack-front", older.Classes);
            Assert.Equal(2, newer.ZIndex);
            Assert.Equal(1, older.ZIndex);
            AssertStackTransform(newer, expectedScale: 1.0, expectedAngleX: 0.0);
            AssertStackTransform(older, expectedScale: 0.95, expectedAngleX: -4.0);

            // Hovering does not expand when ExpandStackOnPointerOver is false.
            Point brCenter = bottomRight.TranslatePoint(new Point(bottomRight.Bounds.Width * 0.5, bottomRight.Bounds.Height * 0.5), window)!.Value;
            window.MouseMove(brCenter, RawInputModifiers.None);
            await FlushDispatcherAsync();
            Assert.False(host.IsStackExpanded);

            // Programmatic IsStackExpanded expands and holds open.
            host.IsStackExpanded = true;
            await FlushDispatcherAsync();
            Assert.Contains(":stack-expanded", host.Classes);
            AssertStackTransform(older, expectedScale: 1.0, expectedAngleX: 0.0);
            Assert.True(older.IsHitTestVisible);

            host.IsStackExpanded = false;
            await FlushDispatcherAsync();
            Assert.DoesNotContain(":stack-expanded", host.Classes);
            AssertStackTransform(older, expectedScale: 0.95, expectedAngleX: -4.0);

            // Runtime switching back to Expanded resets transforms, z-index, pseudo-classes, and alignment.
            host.StackLayoutMode = ToastStackLayoutMode.Expanded;
            await FlushDispatcherAsync();
            Assert.Equal(HorizontalAlignment.Right, newer.HorizontalAlignment);
            Assert.Equal(HorizontalAlignment.Right, older.HorizontalAlignment);
            Assert.Equal(0, newer.ZIndex);
            Assert.Equal(0, older.ZIndex);
            Assert.True(older.IsHitTestVisible);
            Assert.DoesNotContain(":stacked", newer.Classes);
            Assert.DoesNotContain(":stack-front", newer.Classes);
            Assert.DoesNotContain(":stacked", older.Classes);
            AssertStackTransform(older, expectedScale: 1.0, expectedAngleX: 0.0);
        }
        finally
        {
            window.Close();
        }
    }

    private static void AssertStackTransform(Toast toast, double expectedScale, double expectedAngleX)
    {
        TransformGroup group = Assert.IsType<TransformGroup>(toast.RenderTransform);
        ScaleTransform scale = group.Children.OfType<ScaleTransform>().Single();
        Rotate3DTransform tilt = group.Children.OfType<Rotate3DTransform>().Single();
        Assert.Equal(expectedScale, scale.ScaleX, precision: 3);
        Assert.Equal(expectedScale, scale.ScaleY, precision: 3);
        Assert.Equal(expectedAngleX, tilt.AngleX, precision: 3);
    }

    private sealed class RecordingToastTransition : IOverlayTransition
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

    private sealed class CustomToastHost : ToastHost
    {
        public ITransform? CustomTransform { get; set; }
        public Transitions? CustomTransitions { get; set; }
        public int CreateContainerCount { get; private set; }
        public int OpenedHookCount { get; private set; }
        public int ClosedHookCount { get; private set; }

        protected override Toast CreateToastContainer(ToastRequest request, object? content)
        {
            CreateContainerCount++;
            Toast toast = base.CreateToastContainer(request, content);
            toast.RenderTransform = CustomTransform;
            toast.Transitions = CustomTransitions;
            return toast;
        }

        protected override void OnToastOpened(ToastOpenedEventArgs e)
        {
            OpenedHookCount++;
            base.OnToastOpened(e);
        }

        protected override void OnToastClosed(ToastClosedEventArgs e)
        {
            ClosedHookCount++;
            base.OnToastClosed(e);
        }
    }

    private sealed class CustomToastService(ToastServiceOptions? options) : ToastService(options)
    {
        public int PresentCount { get; private set; }

        protected override void PresentOnHost(IToastHost host, ToastPresentation presentation)
        {
            PresentCount++;
            base.PresentOnHost(host, presentation);
        }
    }

    private static ToastHost CreateHost(IToastHostService service) => new()
    {
        Service = service,
        IsAnimationEnabled = false,
        DefaultDuration = Timeout.InfiniteTimeSpan,
    };

    private static ToastRequest Persistent(string content) => new(content)
    {
        Duration = Timeout.InfiniteTimeSpan,
    };

    private static async Task FlushDispatcherAsync()
    {
        await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
    }

    private sealed class RecordingCommand : ICommand
    {
        public event EventHandler? CanExecuteChanged;

        public object? Parameter { get; private set; }

        public bool CanExecute(object? parameter) => true;

        public void Execute(object? parameter) => Parameter = parameter;

        public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }

    [AvaloniaFact]
    public void Toast_renders_distinct_filled_vector_icons_for_all_severities_and_visible_close_icon()
    {
        ToastSeverity[] severities =
        [
            ToastSeverity.Information,
            ToastSeverity.Success,
            ToastSeverity.Warning,
            ToastSeverity.Error,
        ];

        HashSet<Geometry> distinctGeometries = [];

        foreach (ToastSeverity severity in severities)
        {
            Toast toast = new()
            {
                Title = $"{severity} notice",
                Content = "Detailed message body",
                Severity = severity,
                IsDismissible = true,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(16),
            };
            Window window = new()
            {
                Width = 460,
                Height = 160,
                Background = Brushes.White,
                Content = toast,
            };

            try
            {
                window.Show();
                Dispatcher.UIThread.RunJobs();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();

                Border indicator = toast.GetTemplateDescendants()
                    .OfType<Border>()
                    .Single(b => b.Name == Toast.SeverityIndicatorPartName);
                Avalonia.Controls.Shapes.Path severityIcon = toast.GetTemplateDescendants()
                    .OfType<Avalonia.Controls.Shapes.Path>()
                    .Single(icon => icon.Name == Toast.SeverityIconPartName);
                Button closeButton = toast.GetTemplateDescendants()
                    .OfType<Button>()
                    .Single(b => b.Name == Toast.ClosePartName);
                Avalonia.Controls.Shapes.Path closeIcon = closeButton.GetVisualDescendants()
                    .OfType<Avalonia.Controls.Shapes.Path>()
                    .Single();

                Assert.True(indicator.IsVisible);
                Assert.True(severityIcon.IsVisible);
                Assert.NotNull(severityIcon.Data);
                Assert.True(severityIcon.Data!.Bounds.Width > 10 && severityIcon.Data.Bounds.Height > 10);
                distinctGeometries.Add(severityIcon.Data);

                Assert.True(closeButton.IsVisible);
                Assert.NotNull(closeIcon.Data);
                Assert.True(closeIcon.Data!.Bounds.Width > 5 && closeIcon.Data.Bounds.Height > 5);

                using WriteableBitmap? bmp = window.CaptureRenderedFrame();
                Assert.NotNull(bmp);

                // Verify the severity icon actually painted saturated colored pixels inside its bounds.
                Point? iconOrigin = severityIcon.TranslatePoint(new Point(0, 0), window);
                Assert.NotNull(iconOrigin);
                int iconColoredPixels = CountNonNeutralPixels(
                    bmp!,
                    new Rect(iconOrigin!.Value, severityIcon.Bounds.Size));
                Assert.True(
                    iconColoredPixels > 40,
                    $"Expected visible filled vector pixels for {severity}, found {iconColoredPixels}");

                // Verify the close button '×' actually painted visible dark pixels (closed filled geometry, not invisible stroke lines).
                Point? closeOrigin = closeIcon.TranslatePoint(new Point(0, 0), window);
                Assert.NotNull(closeOrigin);
                int closeInkPixels = CountDarkPixels(
                    bmp!,
                    new Rect(closeOrigin!.Value, closeIcon.Bounds.Size),
                    maxChannelThreshold: 215);
                Assert.True(
                    closeInkPixels > 12,
                    $"Expected visible filled close '×' pixels for {severity}, found {closeInkPixels}");
            }
            finally
            {
                window.Close();
            }
        }

        Assert.Equal(4, distinctGeometries.Count);
    }

    [AvaloniaFact]
    public async Task Toast_supports_custom_Icon_IconTemplate_and_IsIconVisible_directly_and_via_ToastRequest()
    {
        var service = new ToastService(new ToastServiceOptions { DefaultSeverity = ToastSeverity.Success });
        var host = CreateHost(service);
        var window = new Window { Width = 500, Height = 300, Content = host };

        try
        {
            window.Show();
            await FlushDispatcherAsync();

            var customGlyph = new TextBlock { Name = "CustomToastGlyph", Text = "★" };
            service.Show(new ToastRequest("Custom icon toast")
            {
                Duration = Timeout.InfiniteTimeSpan,
                Icon = customGlyph,
            });
            service.Show(new ToastRequest("Hidden icon toast")
            {
                Duration = Timeout.InfiniteTimeSpan,
                IsIconVisible = false,
            });
            await FlushDispatcherAsync();

            Assert.Equal(2, host.ActiveToasts.Count);

            Toast customToast = host.ActiveToasts[0];
            Assert.Same(customGlyph, customToast.Icon);
            Assert.True(customToast.IsIconVisible);

            Avalonia.Controls.Shapes.Path customDefaultIcon = customToast.GetTemplateDescendants()
                .OfType<Avalonia.Controls.Shapes.Path>()
                .Single(icon => icon.Name == Toast.SeverityIconPartName);
            ContentPresenter customPresenter = customToast.GetTemplateDescendants()
                .OfType<ContentPresenter>()
                .Single(p => p.Name == Toast.CustomIconPartName);
            Assert.False(customDefaultIcon.IsVisible);
            Assert.True(customPresenter.IsVisible);
            Assert.Same(customGlyph, customPresenter.Content);

            Toast hiddenToast = host.ActiveToasts[1];
            Assert.False(hiddenToast.IsIconVisible);
            Border hiddenIndicator = hiddenToast.GetTemplateDescendants()
                .OfType<Border>()
                .Single(b => b.Name == Toast.SeverityIndicatorPartName);
            Assert.False(hiddenIndicator.IsVisible);

            // Clearing custom icon restores the default semantic vector icon; re-enabling IsIconVisible shows the badge again.
            customToast.Icon = null;
            hiddenToast.IsIconVisible = true;
            Dispatcher.UIThread.RunJobs();
            Assert.True(customDefaultIcon.IsVisible);
            Assert.False(customPresenter.IsVisible);
            Assert.True(hiddenIndicator.IsVisible);
        }
        finally
        {
            window.Close();
        }
    }

    private static int CountNonNeutralPixels(WriteableBitmap bitmap, Rect region)
    {
        using ILockedFramebuffer fb = bitmap.Lock();
        int x0 = Math.Clamp((int)Math.Floor(region.Left), 0, fb.Size.Width - 1);
        int y0 = Math.Clamp((int)Math.Floor(region.Top), 0, fb.Size.Height - 1);
        int x1 = Math.Clamp((int)Math.Ceiling(region.Right), 0, fb.Size.Width);
        int y1 = Math.Clamp((int)Math.Ceiling(region.Bottom), 0, fb.Size.Height);
        byte[] row = new byte[fb.RowBytes];
        int count = 0;

        for (int y = y0; y < y1; y++)
        {
            Marshal.Copy(fb.Address + (y * fb.RowBytes), row, 0, row.Length);
            for (int x = x0; x < x1; x++)
            {
                int idx = x * 4;
                byte r = fb.Format == PixelFormats.Rgba8888 ? row[idx] : row[idx + 2];
                byte g = row[idx + 1];
                byte b = fb.Format == PixelFormats.Rgba8888 ? row[idx + 2] : row[idx];
                int spread = Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b));
                if (spread >= 35)
                {
                    count++;
                }
            }
        }

        return count;
    }

    private static int CountDarkPixels(WriteableBitmap bitmap, Rect region, byte maxChannelThreshold)
    {
        using ILockedFramebuffer fb = bitmap.Lock();
        int x0 = Math.Clamp((int)Math.Floor(region.Left), 0, fb.Size.Width - 1);
        int y0 = Math.Clamp((int)Math.Floor(region.Top), 0, fb.Size.Height - 1);
        int x1 = Math.Clamp((int)Math.Ceiling(region.Right), 0, fb.Size.Width);
        int y1 = Math.Clamp((int)Math.Ceiling(region.Bottom), 0, fb.Size.Height);
        byte[] row = new byte[fb.RowBytes];
        int count = 0;

        for (int y = y0; y < y1; y++)
        {
            Marshal.Copy(fb.Address + (y * fb.RowBytes), row, 0, row.Length);
            for (int x = x0; x < x1; x++)
            {
                int idx = x * 4;
                byte r = fb.Format == PixelFormats.Rgba8888 ? row[idx] : row[idx + 2];
                byte g = row[idx + 1];
                byte b = fb.Format == PixelFormats.Rgba8888 ? row[idx + 2] : row[idx];
                if (r < maxChannelThreshold && g < maxChannelThreshold && b < maxChannelThreshold)
                {
                    count++;
                }
            }
        }

        return count;
    }
}
