using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Threading;
using Aviora.Controls.Presentation;

namespace Aviora.Controls;

/// <summary>An <see cref="IOverlayTransition"/> that toggles visibility immediately without animation.</summary>
public sealed class NoneOverlayTransition : IOverlayTransition
{
    /// <summary>Gets a shared singleton instance.</summary>
    public static NoneOverlayTransition Instance { get; } = new();

    /// <inheritdoc />
    public TimeSpan GetOpenDuration(Control host) => TimeSpan.Zero;

    /// <inheritdoc />
    public TimeSpan GetCloseDuration(Control host) => TimeSpan.Zero;

    /// <inheritdoc />
    public void PrepareOpen(Control host, Visual? overlay, Visual? surface)
    {
        if (overlay is not null)
        {
            overlay.Opacity = 1.0;
        }

        if (surface is not null)
        {
            surface.Opacity = 1.0;
        }
    }

    /// <inheritdoc />
    public void RunOpen(Control host, Visual? overlay, Visual? surface, Action onCompleted)
    {
        PrepareOpen(host, overlay, surface);
        onCompleted();
    }

    /// <inheritdoc />
    public void RunClose(Control host, Visual? overlay, Visual? surface, Action onCompleted)
    {
        if (overlay is not null)
        {
            overlay.Opacity = 0.0;
        }

        if (surface is not null)
        {
            surface.Opacity = 0.0;
        }

        onCompleted();
    }

    /// <inheritdoc />
    public void Cancel(Control host, Visual? overlay, Visual? surface)
    {
    }
}

/// <summary>
/// Base helper for compositor-backed <see cref="IOverlayTransition"/> implementations that track per-target
/// completion timers safely across concurrent presentations.
/// </summary>
public abstract class OverlayTransitionBase : IOverlayTransition
{
    private readonly ConditionalWeakTable<object, TransitionTimerState> _states = new();

    /// <summary>Gets or sets the duration used for open and close transitions.</summary>
    public TimeSpan Duration { get; set; } = TimeSpan.FromMilliseconds(180);

    /// <summary>Gets or sets the easing curve applied to the transition.</summary>
    public Easing Easing { get; set; } = new CubicEaseOut();

    /// <inheritdoc />
    public virtual TimeSpan GetOpenDuration(Control host) =>
        Duration < TimeSpan.Zero ? TimeSpan.Zero : Duration;

    /// <inheritdoc />
    public virtual TimeSpan GetCloseDuration(Control host) =>
        Duration < TimeSpan.Zero ? TimeSpan.Zero : Duration;

    /// <inheritdoc />
    public abstract void PrepareOpen(Control host, Visual? overlay, Visual? surface);

    /// <inheritdoc />
    public abstract void RunOpen(Control host, Visual? overlay, Visual? surface, Action onCompleted);

    /// <inheritdoc />
    public abstract void RunClose(Control host, Visual? overlay, Visual? surface, Action onCompleted);

    /// <inheritdoc />
    public virtual void Cancel(Control host, Visual? overlay, Visual? surface)
    {
        object key = GetStateKey(host, overlay, surface);
        if (_states.TryGetValue(key, out TransitionTimerState? state))
        {
            state.Cancel();
        }

        OverlayCompositionAnimator.StopAll(
            overlay,
            finalTranslation: OverlayCompositionAnimator.ZeroVector,
            finalScale: OverlayCompositionAnimator.UnitScale);
        OverlayCompositionAnimator.StopAll(
            surface,
            finalTranslation: OverlayCompositionAnimator.ZeroVector,
            finalScale: OverlayCompositionAnimator.UnitScale);
    }

    /// <summary>Schedules <paramref name="onCompleted"/> after <paramref name="duration"/> with cancellation tracking.</summary>
    protected void ScheduleCompletion(
        Control host,
        Visual? overlay,
        Visual? surface,
        TimeSpan duration,
        Action onCompleted)
    {
        object key = GetStateKey(host, overlay, surface);
        TransitionTimerState state = _states.GetOrCreateValue(key);
        int version = state.NextVersion();

        if (duration <= TimeSpan.Zero)
        {
            onCompleted();
            return;
        }

        state.Timer = DispatcherTimer.RunOnce(
            () =>
            {
                if (state.Version == version)
                {
                    state.Timer = null;
                    onCompleted();
                }
            },
            duration,
            DispatcherPriority.Render);
    }

    private static object GetStateKey(Control host, Visual? overlay, Visual? surface) =>
        (object?)surface ?? (object?)overlay ?? host;

    private sealed class TransitionTimerState
    {
        public int Version { get; private set; }

        public IDisposable? Timer { get; set; }

        public int NextVersion()
        {
            Timer?.Dispose();
            Timer = null;
            return ++Version;
        }

        public void Cancel()
        {
            Version++;
            Timer?.Dispose();
            Timer = null;
        }
    }
}

/// <summary>Fades overlay and surface opacity smoothly using GPU composition animations when available.</summary>
public class FadeOverlayTransition : OverlayTransitionBase
{
    /// <inheritdoc />
    public override void PrepareOpen(Control host, Visual? overlay, Visual? surface)
    {
        if (overlay is not null)
        {
            overlay.Opacity = 0.0;
        }

        if (surface is not null)
        {
            surface.Opacity = 0.0;
        }
    }

    /// <inheritdoc />
    public override void RunOpen(Control host, Visual? overlay, Visual? surface, Action onCompleted)
    {
        TimeSpan duration = GetOpenDuration(host);
        if (duration <= TimeSpan.Zero)
        {
            if (overlay is not null)
            {
                overlay.Opacity = 1.0;
            }

            if (surface is not null)
            {
                surface.Opacity = 1.0;
            }

            onCompleted();
            return;
        }

        if (overlay is not null)
        {
            if (!OverlayCompositionAnimator.TryAnimateOpacity(overlay, (float)overlay.Opacity, 1.0f, duration, Easing))
            {
                overlay.Opacity = 1.0;
            }
        }

        if (surface is not null)
        {
            if (!OverlayCompositionAnimator.TryAnimateOpacity(surface, (float)surface.Opacity, 1.0f, duration, Easing))
            {
                surface.Opacity = 1.0;
            }
        }

        ScheduleCompletion(host, overlay, surface, duration, () =>
        {
            if (overlay is not null)
            {
                OverlayCompositionAnimator.StopOpacity(overlay, 1.0f);
                overlay.Opacity = 1.0;
            }

            if (surface is not null)
            {
                OverlayCompositionAnimator.StopOpacity(surface, 1.0f);
                surface.Opacity = 1.0;
            }

            onCompleted();
        });
    }

    /// <inheritdoc />
    public override void RunClose(Control host, Visual? overlay, Visual? surface, Action onCompleted)
    {
        TimeSpan duration = GetCloseDuration(host);
        if (duration <= TimeSpan.Zero)
        {
            if (overlay is not null)
            {
                overlay.Opacity = 0.0;
            }

            if (surface is not null)
            {
                surface.Opacity = 0.0;
            }

            onCompleted();
            return;
        }

        if (overlay is not null)
        {
            if (!OverlayCompositionAnimator.TryAnimateOpacity(overlay, (float)overlay.Opacity, 0.0f, duration, Easing))
            {
                overlay.Opacity = 0.0;
            }
        }

        if (surface is not null)
        {
            if (!OverlayCompositionAnimator.TryAnimateOpacity(surface, (float)surface.Opacity, 0.0f, duration, Easing))
            {
                surface.Opacity = 0.0;
            }
        }

        ScheduleCompletion(host, overlay, surface, duration, () =>
        {
            if (overlay is not null)
            {
                OverlayCompositionAnimator.StopOpacity(overlay, 0.0f);
                overlay.Opacity = 0.0;
            }

            if (surface is not null)
            {
                OverlayCompositionAnimator.StopOpacity(surface, 0.0f);
                surface.Opacity = 0.0;
            }

            onCompleted();
        });
    }
}

/// <summary>Fades overlay opacity while scaling and fading the presentation surface via GPU composition.</summary>
public class ScaleFadeOverlayTransition : OverlayTransitionBase
{
    private double _scaleFrom = 0.94;

    /// <summary>Gets or sets the starting and closing scale factor applied to the surface.</summary>
    public double ScaleFrom
    {
        get => _scaleFrom;
        set
        {
            if (!double.IsFinite(value) || value <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "ScaleFrom must be a finite positive number.");
            }

            _scaleFrom = value;
        }
    }

    /// <inheritdoc />
    public override void PrepareOpen(Control host, Visual? overlay, Visual? surface)
    {
        if (overlay is not null)
        {
            overlay.Opacity = 0.0;
        }

        if (surface is not null)
        {
            surface.Opacity = 0.0;
        }
    }

    /// <inheritdoc />
    public override void RunOpen(Control host, Visual? overlay, Visual? surface, Action onCompleted)
    {
        TimeSpan duration = GetOpenDuration(host);
        if (duration <= TimeSpan.Zero)
        {
            if (overlay is not null)
            {
                overlay.Opacity = 1.0;
            }

            if (surface is not null)
            {
                surface.Opacity = 1.0;
            }

            onCompleted();
            return;
        }

        if (overlay is not null)
        {
            if (!OverlayCompositionAnimator.TryAnimateOpacity(overlay, 0.0f, 1.0f, duration, Easing))
            {
                overlay.Opacity = 1.0;
            }
        }

        if (surface is not null)
        {
            if (!OverlayCompositionAnimator.TryAnimateOpacity(surface, 0.0f, 1.0f, duration, Easing))
            {
                surface.Opacity = 1.0;
            }

            OverlayCompositionAnimator.TryAnimateScale(
                surface,
                new Vector3D(ScaleFrom, ScaleFrom, 1.0),
                OverlayCompositionAnimator.UnitScale,
                OverlayCompositionAnimator.GetCenterPoint(surface),
                duration,
                Easing);
        }

        ScheduleCompletion(host, overlay, surface, duration, () =>
        {
            if (overlay is not null)
            {
                OverlayCompositionAnimator.StopOpacity(overlay, 1.0f);
                overlay.Opacity = 1.0;
            }

            if (surface is not null)
            {
                OverlayCompositionAnimator.StopAll(surface, finalOpacity: 1.0f, finalScale: OverlayCompositionAnimator.UnitScale);
                surface.Opacity = 1.0;
            }

            onCompleted();
        });
    }

    /// <inheritdoc />
    public override void RunClose(Control host, Visual? overlay, Visual? surface, Action onCompleted)
    {
        TimeSpan duration = GetCloseDuration(host);
        if (duration <= TimeSpan.Zero)
        {
            if (overlay is not null)
            {
                overlay.Opacity = 0.0;
            }

            if (surface is not null)
            {
                surface.Opacity = 0.0;
            }

            onCompleted();
            return;
        }

        if (overlay is not null)
        {
            if (!OverlayCompositionAnimator.TryAnimateOpacity(overlay, (float)overlay.Opacity, 0.0f, duration, Easing))
            {
                overlay.Opacity = 0.0;
            }
        }

        if (surface is not null)
        {
            if (!OverlayCompositionAnimator.TryAnimateOpacity(surface, (float)surface.Opacity, 0.0f, duration, Easing))
            {
                surface.Opacity = 0.0;
            }

            OverlayCompositionAnimator.TryAnimateScale(
                surface,
                OverlayCompositionAnimator.UnitScale,
                new Vector3D(ScaleFrom, ScaleFrom, 1.0),
                OverlayCompositionAnimator.GetCenterPoint(surface),
                duration,
                Easing);
        }

        ScheduleCompletion(host, overlay, surface, duration, () =>
        {
            if (overlay is not null)
            {
                OverlayCompositionAnimator.StopOpacity(overlay, 0.0f);
                overlay.Opacity = 0.0;
            }

            if (surface is not null)
            {
                OverlayCompositionAnimator.StopAll(surface, finalOpacity: 0.0f, finalScale: OverlayCompositionAnimator.UnitScale);
                surface.Opacity = 0.0;
            }

            onCompleted();
        });
    }
}

/// <summary>Fades overlay opacity while sliding and fading the presentation surface via GPU composition.</summary>
public class SlideOverlayTransition : OverlayTransitionBase
{
    /// <summary>Initializes a slide transition with default duration.</summary>
    public SlideOverlayTransition()
    {
        Duration = TimeSpan.FromMilliseconds(220);
    }

    /// <summary>Gets or sets the horizontal offset in DIPs applied when closed.</summary>
    public double OffsetX { get; set; }

    /// <summary>Gets or sets the vertical offset in DIPs applied when closed.</summary>
    public double OffsetY { get; set; } = 16;

    /// <inheritdoc />
    public override void PrepareOpen(Control host, Visual? overlay, Visual? surface)
    {
        if (overlay is not null)
        {
            overlay.Opacity = 0.0;
        }

        if (surface is not null)
        {
            surface.Opacity = 0.0;
        }
    }

    /// <inheritdoc />
    public override void RunOpen(Control host, Visual? overlay, Visual? surface, Action onCompleted)
    {
        TimeSpan duration = GetOpenDuration(host);
        if (duration <= TimeSpan.Zero)
        {
            if (overlay is not null)
            {
                overlay.Opacity = 1.0;
            }

            if (surface is not null)
            {
                surface.Opacity = 1.0;
            }

            onCompleted();
            return;
        }

        if (overlay is not null)
        {
            if (!OverlayCompositionAnimator.TryAnimateOpacity(overlay, 0.0f, 1.0f, duration, Easing))
            {
                overlay.Opacity = 1.0;
            }
        }

        if (surface is not null)
        {
            if (!OverlayCompositionAnimator.TryAnimateOpacity(surface, 0.0f, 1.0f, duration, Easing))
            {
                surface.Opacity = 1.0;
            }

            OverlayCompositionAnimator.TryAnimateTranslation(
                surface,
                new Vector3D(OffsetX, OffsetY, 0),
                OverlayCompositionAnimator.ZeroVector,
                duration,
                Easing);
        }

        ScheduleCompletion(host, overlay, surface, duration, () =>
        {
            if (overlay is not null)
            {
                OverlayCompositionAnimator.StopOpacity(overlay, 1.0f);
                overlay.Opacity = 1.0;
            }

            if (surface is not null)
            {
                OverlayCompositionAnimator.StopAll(surface, finalOpacity: 1.0f, finalTranslation: OverlayCompositionAnimator.ZeroVector);
                surface.Opacity = 1.0;
            }

            onCompleted();
        });
    }

    /// <inheritdoc />
    public override void RunClose(Control host, Visual? overlay, Visual? surface, Action onCompleted)
    {
        TimeSpan duration = GetCloseDuration(host);
        if (duration <= TimeSpan.Zero)
        {
            if (overlay is not null)
            {
                overlay.Opacity = 0.0;
            }

            if (surface is not null)
            {
                surface.Opacity = 0.0;
            }

            onCompleted();
            return;
        }

        if (overlay is not null)
        {
            if (!OverlayCompositionAnimator.TryAnimateOpacity(overlay, (float)overlay.Opacity, 0.0f, duration, Easing))
            {
                overlay.Opacity = 0.0;
            }
        }

        if (surface is not null)
        {
            if (!OverlayCompositionAnimator.TryAnimateOpacity(surface, (float)surface.Opacity, 0.0f, duration, Easing))
            {
                surface.Opacity = 0.0;
            }

            OverlayCompositionAnimator.TryAnimateTranslation(
                surface,
                OverlayCompositionAnimator.ZeroVector,
                new Vector3D(OffsetX, OffsetY, 0),
                duration,
                Easing);
        }

        ScheduleCompletion(host, overlay, surface, duration, () =>
        {
            if (overlay is not null)
            {
                OverlayCompositionAnimator.StopOpacity(overlay, 0.0f);
                overlay.Opacity = 0.0;
            }

            if (surface is not null)
            {
                OverlayCompositionAnimator.StopAll(surface, finalOpacity: 0.0f, finalTranslation: OverlayCompositionAnimator.ZeroVector);
                surface.Opacity = 0.0;
            }

            onCompleted();
        });
    }
}
