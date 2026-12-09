using System.Diagnostics;
using Avalonia.Threading;

namespace Aviora.Controls;

internal sealed class ChartUpdateScheduler
{
    private readonly Action<List<IChartDataPoint>> _apply;
    private readonly Func<bool>? _canApplyDeferred;
    private DispatcherTimer? _timer;
    private Func<List<IChartDataPoint>>? _pendingBuilder;
    private List<IChartDataPoint>? _pendingItems;
    private long _lastAppliedTimestamp;
    private bool _hasApplied;

    public ChartUpdateScheduler(Action<List<IChartDataPoint>> apply, Func<bool>? canApplyDeferred = null)
    {
        _apply = apply;
        _canApplyDeferred = canApplyDeferred;
    }

    public bool HasPendingUpdate => _pendingBuilder != null || _pendingItems != null;

    public bool WillApplyImmediately(TimeSpan interval)
    {
        interval = interval > TimeSpan.Zero ? interval : TimeSpan.Zero;
        return !HasPendingUpdate && HasElapsed(interval, out _);
    }

    public void ApplyImmediate(List<IChartDataPoint> items)
    {
        _timer?.Stop();
        Apply(items);
    }

    public void Schedule(List<IChartDataPoint> items, TimeSpan interval)
    {
        interval = interval > TimeSpan.Zero ? interval : TimeSpan.Zero;
        if (items.Count == 0 || HasElapsed(interval, out TimeSpan remaining))
        {
            Apply(items);
            return;
        }

        _pendingBuilder = null;
        _pendingItems = items;
        StartOrResetTimer(remaining);
    }

    public void Schedule(Func<List<IChartDataPoint>> builder, TimeSpan interval)
    {
        interval = interval > TimeSpan.Zero ? interval : TimeSpan.Zero;
        if (HasElapsed(interval, out TimeSpan remaining))
        {
            Apply(builder());
            return;
        }

        _pendingItems = null;
        _pendingBuilder = builder;
        StartOrResetTimer(remaining);
    }

    public void Flush()
    {
        _timer?.Stop();
        if (_pendingBuilder != null)
        {
            Func<List<IChartDataPoint>> builder = _pendingBuilder;
            _pendingBuilder = null;
            Apply(builder());
            return;
        }

        if (_pendingItems != null)
        {
            List<IChartDataPoint> items = _pendingItems;
            _pendingItems = null;
            Apply(items);
        }
    }

    public void Stop()
    {
        _timer?.Stop();
        _pendingBuilder = null;
        _pendingItems = null;
    }

    public void ResetThrottle()
    {
        Stop();
        _hasApplied = false;
    }

    private bool HasElapsed(TimeSpan interval, out TimeSpan remaining)
    {
        if (!_hasApplied || interval <= TimeSpan.Zero)
        {
            remaining = TimeSpan.Zero;
            return true;
        }

        TimeSpan elapsed = Stopwatch.GetElapsedTime(_lastAppliedTimestamp);
        if (elapsed >= interval)
        {
            remaining = TimeSpan.Zero;
            return true;
        }

        remaining = interval - elapsed;
        return false;
    }

    private void StartOrResetTimer(TimeSpan remaining)
    {
        if (_timer == null)
        {
            _timer = new DispatcherTimer(remaining, DispatcherPriority.Normal, OnTimerTick);
        }
        else
        {
            _timer.Interval = remaining;
            _timer.Stop();
        }

        _timer.Start();
    }

    private void OnTimerTick(object? sender, EventArgs e)
    {
        if (_canApplyDeferred != null && !_canApplyDeferred())
        {
            Stop();
            return;
        }

        Flush();
    }

    private void Apply(List<IChartDataPoint> items)
    {
        _pendingBuilder = null;
        _pendingItems = null;
        if (items.Count > 0)
        {
            _lastAppliedTimestamp = Stopwatch.GetTimestamp();
            _hasApplied = true;
        }
        else
        {
            _hasApplied = false;
        }

        _apply(items);
    }
}
