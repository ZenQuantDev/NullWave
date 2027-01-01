using System;
using System.Collections.Concurrent;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Serilog;

namespace NullWave.Services.P2P;

/// <summary>
/// A lasting connection to one paired device, used in both directions. Each request has a number (<see cref="PeerMessage.Id"/>) and
/// its answer names it (<see cref="PeerMessage.Re"/>), so both sides can ask at the same time. The stream is already encrypted and
/// checked against the pinned key; whoever creates the link closes the stream.
/// </summary>
public sealed class PeerLink(Stream stream, bool openedHere, Func<PeerMessage, CancellationToken, Task<PeerMessage>> answer)
{
    private const int MaxMessagesPerSecond = 100;
    private const int MaxOpenRequests = 8;

    private readonly CancellationTokenSource _closed = new();
    private readonly SemaphoreSlim _write = new(1, 1);
    private readonly ConcurrentDictionary<int, TaskCompletionSource<PeerMessage>> _waiting = new();
    private int _lastId;
    private int _openRequests;

    /// <summary>Both sides send a sign of life this often.</summary>
    public TimeSpan PingInterval { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>Nothing heard for this long: the other side is gone (cable pulled, PC asleep).</summary>
    public TimeSpan SilenceLimit { get; init; } = TimeSpan.FromSeconds(75);

    /// <summary>True when this PC made the connection. Decides which one stays when both sides connect at once.</summary>
    public bool OpenedHere => openedHere;

    /// <summary>When the other side last sent anything.</summary>
    public DateTime LastHeardUtc { get; private set; } = DateTime.UtcNow;

    /// <summary>The other side removed this device from its list.</summary>
    public bool SaidBye { get; private set; }

    /// <summary>Reads until the connection ends, for whatever reason. Never throws for a broken connection.</summary>
    public async Task RunAsync(CancellationToken stop)
    {
        using var end = CancellationTokenSource.CreateLinkedTokenSource(stop, _closed.Token);
        var ping = PingAsync(end.Token);
        try
        {
            long second = 0;
            var inSecond = 0;
            while (true)
            {
                using var silence = CancellationTokenSource.CreateLinkedTokenSource(end.Token);
                silence.CancelAfter(SilenceLimit);
                var message = await PeerProtocol.ReadAsync(stream, silence.Token);
                if (message == null) return;
                LastHeardUtc = DateTime.UtcNow;

                var now = Environment.TickCount64 / 1000;
                if (now != second) (second, inSecond) = (now, 0);
                if (++inSecond > MaxMessagesPerSecond) throw new InvalidDataException("Too many messages.");

                if (message.Re is { } re)
                {
                    if (_waiting.TryRemove(re, out var waiting)) waiting.TrySetResult(message);
                }
                else if (message.Type == PeerProtocol.Bye)
                {
                    SaidBye = true;
                    return;
                }
                else if (message.Id is { } id) _ = AnswerAsync(id, message, end.Token); // not awaited: a question to the user must not block the rest
                // Anything else is a sign of life, or something from a later version.
            }
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or ObjectDisposedException or PeerException)
        {
            Log.Debug("[P2P] Link ended: {Error}", ex.GetType().Name);
        }
        catch (Exception ex) when (ex is InvalidDataException or CryptographicException)
        {
            Log.Information("[P2P] Link closed, the other side sent something invalid: {Error}", ex.Message);
        }
        finally
        {
            Close();
            await ping;
            foreach (var id in _waiting.Keys)
                if (_waiting.TryRemove(id, out var waiting)) waiting.TrySetException(new IOException("The connection was closed."));
        }
    }

    /// <summary>Sends a request and waits for its answer. Throws IOException when the link closes, TimeoutException without an answer.</summary>
    public async Task<PeerMessage> RequestAsync(PeerMessage request, TimeSpan timeout)
    {
        var id = Interlocked.Increment(ref _lastId);
        var waiting = _waiting[id] = new TaskCompletionSource<PeerMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            if (_closed.IsCancellationRequested) throw new IOException("The connection was closed.");
            await SendAsync(request with { Id = id });
            return await waiting.Task.WaitAsync(timeout);
        }
        finally { _waiting.TryRemove(id, out _); }
    }

    /// <summary>Tells the other side that it was removed, then closes. Waits 2 seconds at most.</summary>
    public async Task SayByeAsync()
    {
        try { await SendAsync(new(PeerProtocol.Bye)).WaitAsync(TimeSpan.FromSeconds(2)); }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or ObjectDisposedException or TimeoutException) { }
        finally { Close(); }
    }

    /// <summary>Ends <see cref="RunAsync"/>. May be called more than once and from any thread.</summary>
    public void Close() => _closed.Cancel();

    private async Task AnswerAsync(int id, PeerMessage request, CancellationToken end)
    {
        var open = Interlocked.Increment(ref _openRequests);
        try
        {
            var reply = open > MaxOpenRequests ? new PeerMessage(PeerProtocol.Error) : await answer(request, end);
            await SendAsync(reply with { Id = null, Re = id });
        }
        catch (Exception ex)
        {
            Log.Debug("[P2P] Could not answer {Type}: {Error}", request.Type.Length > 20 ? "?" : request.Type, ex.GetType().Name);
        }
        finally { Interlocked.Decrement(ref _openRequests); }
    }

    private async Task PingAsync(CancellationToken end)
    {
        try
        {
            while (true)
            {
                await Task.Delay(PingInterval, end);
                await SendAsync(new(PeerProtocol.Ping));
            }
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or ObjectDisposedException)
        {
            Close(); // a failed write means the connection is broken
        }
    }

    // One message at a time. A message that was cut off would confuse the other side, so a write that fails or hangs closes the link.
    private async Task SendAsync(PeerMessage message)
    {
        await _write.WaitAsync(_closed.Token);
        try
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(_closed.Token);
            limit.CancelAfter(SilenceLimit);
            await PeerProtocol.WriteAsync(stream, message, limit.Token);
        }
        catch (Exception ex) when (ex is not InvalidDataException) // too large: nothing was written
        {
            Close();
            throw;
        }
        finally { _write.Release(); }
    }
}
