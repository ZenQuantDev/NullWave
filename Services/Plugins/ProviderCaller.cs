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

    public static Task<T?> CallAsync<T>(
        IPlugin provider,
        Func<CancellationToken, Task<T?>> action,
        TimeSpan? timeout = null,
        CancellationToken ct = default) where T : class =>
        CallAsync(provider, action, default(T), timeout, ct);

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
            call = action(timeoutCts.Token);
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
            Log.Warning("[ProviderCaller] Provider {Id} timed out after {Seconds}s",
                provider.Id, effectiveTimeout.TotalSeconds);
            return fallback;
        }
        catch (RequestsPausedException ex)
        {
            Log.Debug("[ProviderCaller] Provider {Id} skipped: {Message}", provider.Id, ex.Message);
            return fallback;
        }
        catch (System.Net.Http.HttpRequestException ex)
        {
            Log.Warning("[ProviderCaller] Provider {Id} failed: {Message}", provider.Id, ex.Message);
            return fallback;
        }
        catch (Exception ex)
        {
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
