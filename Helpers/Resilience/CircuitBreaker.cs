using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Serilog;

namespace NullWave.Helpers;

public enum CircuitState
{
    Closed,
    Open,
    HalfOpen
}

public sealed class CircuitBreaker
{
    private readonly object _gate = new();
    private readonly int _failureThreshold;
    private readonly TimeSpan _openDuration;
    private readonly TimeProvider _timeProvider;
    private int _failureCount;
    private long _openedAt; // a timestamp, not the time of day: a clock set back would make the pause hours longer
    private TimeSpan _openFor; // this opening's pause: the server's Retry-After when it is shorter
    private CircuitState _state;
    private bool _halfOpenProbeInFlight;

    public string Name { get; }
    public int FailureThreshold => _failureThreshold;

    public CircuitState State
    {
        get
        {
            lock (_gate)
            {
                UpdateStateForElapsedTime();
                return _state;
            }
        }
    }

    public int FailureCount
    {
        get { lock (_gate) return _failureCount; }
    }

    public TimeSpan? RetryAfter
    {
        get
        {
            lock (_gate)
            {
                UpdateStateForElapsedTime();
                if (_state != CircuitState.Open) return null;
                var remaining = _openFor - _timeProvider.GetElapsedTime(_openedAt);
                return remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
            }
        }
    }

    public CircuitBreaker(
        string name,
        int failureThreshold = 3,
        TimeSpan? openDuration = null,
        TimeProvider? timeProvider = null)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("A circuit name is required.", nameof(name));
        if (failureThreshold < 1) throw new ArgumentOutOfRangeException(nameof(failureThreshold));

        Name = name;
        _failureThreshold = failureThreshold;
        _openDuration = openDuration ?? TimeSpan.FromMinutes(15);
        if (_openDuration <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(openDuration));
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <summary>Forgets past failures, for when the network comes back.</summary>
    public void Reset()
    {
        lock (_gate)
        {
            _state = CircuitState.Closed;
            _failureCount = 0;
            _halfOpenProbeInFlight = false;
        }
    }

    private long? _skipLogged;

    /// <summary>Runs a request, unless the service failed too often lately. A passing failure (time-out, no connection) gives the default value and is counted; other errors are passed on.</summary>
    public async Task<T?> ExecuteAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(action);
        cancellationToken.ThrowIfCancellationRequested();

        if (!TryBeginRequest(out var isHalfOpenProbe))
        {
            if (_skipLogged is not { } logged || _timeProvider.GetElapsedTime(logged) >= TimeSpan.FromSeconds(30)) // one line, not one per skipped request
            {
                _skipLogged = _timeProvider.GetTimestamp();
                Log.Debug("[CircuitBreaker:{Name}] Circuit is open; skipping requests", Name);
            }
            return default;
        }

        try
        {
            var result = await action().ConfigureAwait(false);
            RecordSuccess();
            return result;
        }
        catch (Exception ex) when (IsTransientFailure(ex, cancellationToken))
        {
            RecordFailure(ex);
            return default;
        }
        catch
        {
            ReleaseHalfOpenProbe(isHalfOpenProbe);
            throw;
        }
    }

    /// <summary>Runs an HTTP request through the breaker. Transient status codes are turned into failures (keeping the server's Retry-After) so they count towards opening the breaker.</summary>
    public Task<HttpResponseMessage?> ExecuteHttpAsync(
        Func<Task<HttpResponseMessage>> request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        return ExecuteAsync(async () =>
        {
            var response = await request().ConfigureAwait(false);
            if (IsTransientStatusCode(response.StatusCode))
            {
                var statusCode = response.StatusCode;
                var retryAfter = response.Headers.RetryAfter?.Delta;
                response.Dispose();
                var failure = new HttpRequestException($"Transient HTTP status {(int)statusCode}.", null, statusCode);
                if (retryAfter is { } delay) failure.Data["RetryAfter"] = delay;
                throw failure;
            }
            return response;
        }, cancellationToken);
    }

    private static readonly TimeSpan MinPause = TimeSpan.FromSeconds(30);

    private bool TryBeginRequest(out bool isHalfOpenProbe)
    {
        lock (_gate)
        {
            UpdateStateForElapsedTime();
            isHalfOpenProbe = _state == CircuitState.HalfOpen;
            if (_state == CircuitState.Open) return false;
            if (isHalfOpenProbe)
            {
                if (_halfOpenProbeInFlight) return false;
                _halfOpenProbeInFlight = true;
            }
            return true;
        }
    }

    private void UpdateStateForElapsedTime()
    {
        if (_state != CircuitState.Open || _timeProvider.GetElapsedTime(_openedAt) < _openFor) return;
        _state = CircuitState.HalfOpen;
        _halfOpenProbeInFlight = false;
        Log.Debug("[CircuitBreaker:{Name}] Cooldown elapsed; allowing one probe", Name);
    }

    private void RecordSuccess()
    {
        lock (_gate)
        {
            if (_state != CircuitState.Closed)
                Log.Information("[CircuitBreaker:{Name}] Request succeeded; circuit closed", Name);
            _state = CircuitState.Closed;
            _failureCount = 0;
            _halfOpenProbeInFlight = false;
        }
    }

    private void RecordFailure(Exception exception)
    {
        lock (_gate)
        {
            _failureCount++;
            // Only the first run of failures is news; while a service stays down, probes are Debug.
            // No stack trace: it only shows this class.
            var wasClosed = _state == CircuitState.Closed;
            Log.Write(wasClosed ? Serilog.Events.LogEventLevel.Warning : Serilog.Events.LogEventLevel.Debug,
                "[CircuitBreaker:{Name}] Request failed {Count}/{Threshold}: {Error}",
                Name, _failureCount, _failureThreshold, exception.Message);

            if (_state == CircuitState.HalfOpen || _failureCount >= _failureThreshold)
            {
                _state = CircuitState.Open;
                _openedAt = _timeProvider.GetTimestamp();
                // A server may ask for a second (MusicBrainz does) and then refuse again: wait at least MinPause.
                var floor = _openDuration < MinPause ? _openDuration : MinPause;
                _openFor = exception.Data["RetryAfter"] is TimeSpan asked && asked > TimeSpan.Zero && asked < _openDuration
                    ? (asked > floor ? asked : floor) : _openDuration;
                _halfOpenProbeInFlight = false;
                Log.Write(wasClosed ? Serilog.Events.LogEventLevel.Warning : Serilog.Events.LogEventLevel.Debug,
                    "[CircuitBreaker:{Name}] Paused for {Duration}", Name, _openFor);
            }
        }
    }

    private void ReleaseHalfOpenProbe(bool isHalfOpenProbe)
    {
        if (!isHalfOpenProbe) return;
        lock (_gate) _halfOpenProbeInFlight = false;
    }

    private static bool IsTransientFailure(Exception exception, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested) return false;
        return exception is HttpRequestException or TimeoutException or OperationCanceledException;
    }

    private static bool IsTransientStatusCode(HttpStatusCode statusCode)
    {
        var numericStatus = (int)statusCode;
        return statusCode is HttpStatusCode.RequestTimeout or (HttpStatusCode)429 || numericStatus >= 500;
    }
}

public static class CircuitBreakerRegistry
{
    private static readonly ConcurrentDictionary<string, CircuitBreaker> Breakers = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets the shared breaker with this name, creating it on first use.</summary>
    public static CircuitBreaker Get(string name, int failureThreshold = 3, TimeSpan? openDuration = null)
        => Breakers.GetOrAdd(name, key => new CircuitBreaker(key, failureThreshold, openDuration));

    /// <summary>Closes every breaker.</summary>
    public static void ResetAll()
    {
        foreach (var breaker in Breakers.Values) breaker.Reset();
    }

    /// <summary>All breakers sorted by name.</summary>
    public static IReadOnlyList<CircuitBreaker> GetAll()
        => Breakers.Values.OrderBy(breaker => breaker.Name, StringComparer.OrdinalIgnoreCase).ToArray();
}