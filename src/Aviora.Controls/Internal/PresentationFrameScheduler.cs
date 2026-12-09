using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;

namespace Aviora.Controls.Internal;

/// <summary>
/// Schedules a callback to execute after the target visual has completed its first
/// layout pass and compositor frame commit, ensuring transition start values are
/// realized before animating to target values.
/// </summary>
internal static class PresentationFrameScheduler
{
    public static void ScheduleAfterFirstFrame(Visual target, Action callback)
    {
        if (TopLevel.GetTopLevel(target) is { } topLevel)
        {
            ScheduleOnTopLevel(topLevel, callback);
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            if (TopLevel.GetTopLevel(target) is { } attachedTopLevel)
            {
                ScheduleOnTopLevel(attachedTopLevel, callback);
            }
            else
            {
                callback();
            }
        }, DispatcherPriority.Loaded);
    }

    private static void ScheduleOnTopLevel(TopLevel topLevel, Action callback)
    {
        // TopLevel.RequestAnimationFrame fires at the start of the next frame tick,
        // before that frame's layout, paint, and Compositor.Commit() execute.
        // Posting at DispatcherPriority.Loaded from within that callback ensures the
        // frame has finished layout and composition commit before transitions begin.
        topLevel.RequestAnimationFrame(_ =>
            Dispatcher.UIThread.Post(callback, DispatcherPriority.Loaded));
    }
}
