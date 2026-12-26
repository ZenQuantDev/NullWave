using System;
using System.Threading;
using Avalonia;
using Avalonia.Threading;

namespace NullWave.Helpers;

/// <summary>Says when controls may disappear: after a while without movement, never while they are held
/// (keyboard focus on a control, an open menu). Call it on the UI thread; <see cref="Changed"/> comes there too.</summary>
public sealed class IdleHider : IDisposable
{
    private const double MinMove = 3; // a table shakes

    private readonly TimeProvider _clock;
    private readonly TimeSpan _delay;
    private readonly ITimer _timer;
    private long _since;
    private Point? _last;
    private bool _held, _disposed;

    public IdleHider(TimeProvider clock, TimeSpan delay, Action<Action>? post = null)
    {
        post ??= work => Dispatcher.UIThread.Post(work);
        (_clock, _delay, _since) = (clock, delay, clock.GetTimestamp());
        // Moved() may come between the timer and its turn on the UI thread, so the time is asked again there.
        _timer = clock.CreateTimer(_ => post(OnTime), null, delay, Timeout.InfiniteTimeSpan);
    }

    private void OnTime()
    {
        if (_held || _disposed) return;
        var left = _delay - _clock.GetElapsedTime(_since);
        if (left <= TimeSpan.Zero) Set(true);
        else _timer.Change(left + TimeSpan.FromMilliseconds(1), Timeout.InfiniteTimeSpan); // timers can come a little early
    }

    public bool Hidden { get; private set; }
    public event Action? Changed;

    /// <summary>The pointer is here now. Less than 3 px from where it last counted is not a movement.</summary>
    public void MovedTo(Point point)
    {
        if (_last is { } last && Math.Abs(point.X - last.X) < MinMove && Math.Abs(point.Y - last.Y) < MinMove) return;
        _last = point;
        Moved();
    }

    public void Moved()
    {
        if (_disposed) return;
        _since = _clock.GetTimestamp();
        if (!_held) _timer.Change(_delay, Timeout.InfiniteTimeSpan);
        Set(false);
    }

    public void SetHeld(bool held)
    {
        if (_held == held) return;
        _held = held;
        Moved();
    }

    private void Set(bool hidden)
    {
        if (_disposed || Hidden == hidden) return;
        Hidden = hidden;
        Changed?.Invoke();
    }

    public void Dispose()
    {
        _disposed = true;
        _timer.Dispose();
    }
}
