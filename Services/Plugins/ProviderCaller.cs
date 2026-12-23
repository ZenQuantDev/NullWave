using System;
using System.Threading;
using System.Threading.Tasks;
using Serilog;
using NullWave.Plugins.Contracts;

namespace NullWave.Services.Plugins;

/// <summary>
/// Wraps every call from app code into provider code with timeout + try/catch + logging.
/// This is the real fault isolation boundary - not assembly loading. A provider that throws or
/// hangs (even one that ignores its cancellation token) yields the fallback instead of an exception.
/// Cancellation by the caller's own token still propagates as <see cref="OperationCanceledException"/>.
/// </summary>
public static class ProviderCaller
{
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(8);

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, DateTime> SkipLogged = new();

    private static int _failures;

    /// <summary>How many calls ended without an answer (timeout, paused host, network or provider error), since start.
    /// A bulk job reads it before and after to tell "nobody knows this" from "the source was down".</summary>
    public static int Failures => Volatile.Read(ref _failures);

    /// <summary>Calls a plugin with a time limit; null when it fails or takes too long.</summary>
    public static Task<T?> CallAsync<T>(
        IPlugin provider,
        Func<CancellationToken, Task<T?>> action,
        TimeSpan? timeout = null,
        CancellationToken ct = default) where T : class =>
        CallAsync(provider, action, default(T), timeout, ct);

    /// <summary>Calls a plugin with a time limit; <paramref name="fallback"/> when it fails or takes too long. Only a cancel by the caller is passed on.</summary>
    public static async Task<T> CallAsync<T>(
        IPlugin provider,
        Func<CancellationToken, Task<T>> action,
        T fallback,
        TimeSpan? timeout = null,
        CancellationToken ct = default)
    {
        var effectiveTimeout = timeout ?? DefaultTimeout;
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(effectiveTimeout);

        Task<T>? call = null;
        try
        {
            // Off this thread: a plugin that blocks before its first await must not freeze the window.
            var token = timeoutCts.Token; // read now: the source may be disposed before a queued call starts
            call = Task.Run(() => action(token));
            return await call.WaitAsync(effectiveTimeout, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            Observe(call);
            throw;
        }
        catch (Exception ex) when (ex is TimeoutException or OperationCanceledException)
        {
            Observe(call);
            Interlocked.Increment(ref _failures);
            Log.Warning("[ProviderCaller] Provider {Id} timed out after {Seconds}s",
                provider.Id, effectiveTimeout.TotalSeconds);
            return fallback;
        }
        catch (RequestsPausedException ex)
        {
            Interlocked.Increment(ref _failures);
            var now = DateTime.UtcNow;
            if (!SkipLogged.TryGetValue(provider.Id, out var last) || now - last >= TimeSpan.FromSeconds(30))
            {
                SkipLogged[provider.Id] = now;
                Log.Debug("[ProviderCaller] Provider {Id} skipped: {Message}", provider.Id, ex.Message);
            }
            return fallback;
        }
        catch (System.Net.Http.HttpRequestException ex)
        {
            Interlocked.Increment(ref _failures);
            Log.Warning("[ProviderCaller] Provider {Id} failed: {Message}", provider.Id, ex.Message);
            return fallback;
        }
        catch (Exception ex)
        {
            Interlocked.Increment(ref _failures);
            Log.Error(ex, "[ProviderCaller] Provider {Id} threw", provider.Id);
            return fallback;
        }
    }

    // A call abandoned on timeout may still fault later; observe it so it is not an unobserved task exception.
    private static void Observe(Task? task)
    {
        if (task is { IsCompleted: false })
            _ = task.ContinueWith(t => _ = t.Exception, CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
    }
}
