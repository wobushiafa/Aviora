using System.Diagnostics;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;

namespace Aviora.Controls.Presentation;

/// <summary>
/// Coalesces completion callbacks for GPU compositor animations onto a single per-<see cref="TopLevel"/>
/// clock aligned with VSync frames, with a single shared <see cref="DispatcherTimer"/> fallback for
/// headless tests and minimized/non-rendering windows.
/// </summary>
internal sealed class CompositionCompletionClock
{
    private static readonly TimeSpan SameTickCoalesceWindow = TimeSpan.FromMilliseconds(2);
    private static readonly ConditionalWeakTable<TopLevel, CompositionCompletionClock> ClocksByTopLevel = new();
    private static readonly CompositionCompletionClock FallbackClock = new(topLevel: null);

    private readonly WeakReference<TopLevel>? _topLevelRef;
    private readonly List<ScheduledEntry> _entries = [];
    private DispatcherTimer? _fallbackTimer;
    private bool _frameRequested;
    private long _nextId;
    private long _lastScheduledTimestamp;

    private CompositionCompletionClock(TopLevel? topLevel)
    {
        _topLevelRef = topLevel is null ? null : new WeakReference<TopLevel>(topLevel);
    }

    /// <summary>
    /// Schedules <paramref name="onCompleted"/> to fire once <paramref name="duration"/> has elapsed
    /// on the shared clock associated with <paramref name="anchor"/>'s <see cref="TopLevel"/>.
    /// </summary>
    public static IDisposable Schedule(Visual? anchor, TimeSpan duration, Action onCompleted)
    {
        if (duration <= TimeSpan.Zero)
        {
            onCompleted();
            return EmptyDisposable.Instance;
        }

        TopLevel? topLevel = anchor is not null ? TopLevel.GetTopLevel(anchor) : null;
        CompositionCompletionClock clock = topLevel is not null
            ? ClocksByTopLevel.GetValue(topLevel, static tl => new CompositionCompletionClock(tl))
            : FallbackClock;

        return clock.ScheduleCore(duration, onCompleted);
    }

    private IDisposable ScheduleCore(TimeSpan duration, Action onCompleted)
    {
        long now = Stopwatch.GetTimestamp();
        long startTimestamp = _entries.Count > 0 &&
            Stopwatch.GetElapsedTime(_lastScheduledTimestamp, now) < SameTickCoalesceWindow
            ? _lastScheduledTimestamp
            : now;
        _lastScheduledTimestamp = startTimestamp;

        long id = ++_nextId;
        ScheduledEntry entry = new(id, startTimestamp, duration, onCompleted);
        _entries.Add(entry);
        EnsureScheduled(now);
        return new CancellationHandle(this, entry);
    }

    private void Cancel(ScheduledEntry entry)
    {
        if (entry.IsCancelled)
        {
            return;
        }

        entry.IsCancelled = true;
        _entries.Remove(entry);

        if (_entries.Count == 0)
        {
            StopFallbackTimer();
        }
        else
        {
            EnsureScheduled(Stopwatch.GetTimestamp());
        }
    }

    private void EnsureScheduled(long now)
    {
        if (_entries.Count == 0)
        {
            StopFallbackTimer();
            return;
        }

        if (_topLevelRef is not null && _topLevelRef.TryGetTarget(out TopLevel? topLevel) && !_frameRequested)
        {
            _frameRequested = true;
            topLevel.RequestAnimationFrame(OnAnimationFrame);
        }

        double minRemainingMs = double.PositiveInfinity;
        for (int i = 0; i < _entries.Count; i++)
        {
            ScheduledEntry entry = _entries[i];
            if (entry.IsCancelled)
            {
                continue;
            }

            TimeSpan elapsed = Stopwatch.GetElapsedTime(entry.StartTimestamp, now);
            double remainingMs = (entry.Duration - elapsed).TotalMilliseconds;
            if (remainingMs < minRemainingMs)
            {
                minRemainingMs = remainingMs;
            }
        }

        if (double.IsPositiveInfinity(minRemainingMs))
        {
            StopFallbackTimer();
            return;
        }

        TimeSpan interval = TimeSpan.FromMilliseconds(Math.Max(1.0, Math.Ceiling(minRemainingMs)));
        if (_fallbackTimer is null)
        {
            _fallbackTimer = new DispatcherTimer(DispatcherPriority.Render);
            _fallbackTimer.Tick += OnFallbackTimerTick;
        }

        _fallbackTimer.Stop();
        _fallbackTimer.Interval = interval;
        _fallbackTimer.Start();
    }

    private void OnAnimationFrame(TimeSpan _)
    {
        _frameRequested = false;
        ProcessDueEntries();
    }

    private void OnFallbackTimerTick(object? sender, EventArgs e)
    {
        StopFallbackTimer();
        ProcessDueEntries();
    }

    private void ProcessDueEntries()
    {
        if (_entries.Count == 0)
        {
            StopFallbackTimer();
            return;
        }

        long now = Stopwatch.GetTimestamp();
        List<ScheduledEntry>? due = null;

        for (int i = _entries.Count - 1; i >= 0; i--)
        {
            ScheduledEntry entry = _entries[i];
            if (entry.IsCancelled)
            {
                _entries.RemoveAt(i);
                continue;
            }

            if (Stopwatch.GetElapsedTime(entry.StartTimestamp, now) >= entry.Duration)
            {
                due ??= [];
                due.Add(entry);
                _entries.RemoveAt(i);
            }
        }

        if (due is not null)
        {
            // Invoke in FIFO registration order so paired container/host completions execute deterministically.
            for (int i = due.Count - 1; i >= 0; i--)
            {
                ScheduledEntry entry = due[i];
                if (!entry.IsCancelled)
                {
                    entry.IsCancelled = true;
                    entry.OnCompleted();
                }
            }
        }

        if (_entries.Count > 0)
        {
            EnsureScheduled(Stopwatch.GetTimestamp());
        }
        else
        {
            StopFallbackTimer();
        }
    }

    private void StopFallbackTimer() => _fallbackTimer?.Stop();

    private sealed class ScheduledEntry(long id, long startTimestamp, TimeSpan duration, Action onCompleted)
    {
        public long Id { get; } = id;

        public long StartTimestamp { get; } = startTimestamp;

        public TimeSpan Duration { get; } = duration;

        public Action OnCompleted { get; } = onCompleted;

        public bool IsCancelled { get; set; }
    }

    private sealed class CancellationHandle(CompositionCompletionClock clock, ScheduledEntry entry) : IDisposable
    {
        public void Dispose() => clock.Cancel(entry);
    }

    private sealed class EmptyDisposable : IDisposable
    {
        public static EmptyDisposable Instance { get; } = new();

        public void Dispose()
        {
        }
    }
}
