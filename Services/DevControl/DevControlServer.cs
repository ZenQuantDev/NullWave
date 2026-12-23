using System;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Serilog;

namespace NullWave.Services.DevControl;

/// <summary>A command error whose message goes back to the client as is.</summary>
public sealed class DevCommandException(string message) : Exception(message);

/// <summary>Runs one command. args is always a JSON object (empty when the request had none).</summary>
public delegate Task<object?> DevCommandHandler(string cmd, JsonElement args, CancellationToken ct);

/// <summary>
/// Dev control channel transport: a current-user-only named pipe speaking newline-delimited JSON.
/// One client at a time; see docs/GUIDE.md (dev control section) for the protocol.
/// </summary>
public sealed class DevControlServer : IDisposable
{
    public const int MaxMessageBytes = 1024 * 1024;
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(15);

    internal static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        // Responses go to a local dev client, never into HTML, so keep quotes and paths readable.
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static readonly JsonElement EmptyArgs = JsonDocument.Parse("{}").RootElement.Clone();

    private readonly string _pipeName;
    private readonly DevCommandHandler _handler;
    private readonly CancellationTokenSource _cts = new();
    private Task? _loop;

    public string PipeName => _pipeName;

    public DevControlServer(string pipeName, DevCommandHandler handler)
    {
        _pipeName = pipeName;
        _handler = handler;
    }

    /// <summary>Starts waiting for dev tools to connect, on a background thread.</summary>
    public void Start() => _loop = Task.Run(() => AcceptLoopAsync(_cts.Token));

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await using var pipe = new NamedPipeServerStream(_pipeName, PipeDirection.InOut, 1,
                    PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await pipe.WaitForConnectionAsync(ct);
                Log.Information("[DevControl] Client connected");
                await ServeClientAsync(pipe, ct);
                Log.Information("[DevControl] Client disconnected");
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                // A broken client must never take the app down; back off briefly and accept the next one.
                Log.Warning(ex, "[DevControl] Client session ended with an error");
                try { await Task.Delay(200, ct); } catch (OperationCanceledException) { break; }
            }
        }
    }

    private async Task ServeClientAsync(Stream stream, CancellationToken ct)
    {
        var buffer = new byte[8192];
        using var line = new MemoryStream();
        while (true)
        {
            int n;
            try { n = await stream.ReadAsync(buffer, ct); }
            catch (IOException) { return; }
            if (n == 0) return;

            int start = 0;
            for (int i = 0; i < n; i++)
            {
                if (buffer[i] != (byte)'\n') continue;
                line.Write(buffer, start, i - start);
                start = i + 1;
                var text = Encoding.UTF8.GetString(line.GetBuffer(), 0, (int)line.Length);
                line.SetLength(0);
                if (string.IsNullOrWhiteSpace(text)) continue;
                if (!await WriteAsync(stream, await HandleLineAsync(text, _handler, DefaultTimeout, ct), ct)) return;
            }
            line.Write(buffer, start, n - start);

            if (line.Length > MaxMessageBytes)
            {
                // The stream cannot be resynchronised mid-message, so answer and drop the client.
                await WriteAsync(stream, ErrorResponse(null, $"message too large (max {MaxMessageBytes} bytes)"), ct);
                return;
            }
        }
    }

    private static async Task<bool> WriteAsync(Stream stream, string response, CancellationToken ct)
    {
        try
        {
            await stream.WriteAsync(Encoding.UTF8.GetBytes(response + "\n"), ct);
            await stream.FlushAsync(ct);
            return true;
        }
        catch (IOException) { return false; }
    }

    /// <summary>Parses one request line, runs it with a timeout and returns the response line (no newline).</summary>
    public static async Task<string> HandleLineAsync(string line, DevCommandHandler handler, TimeSpan timeout, CancellationToken ct = default)
    {
        if (Encoding.UTF8.GetByteCount(line) > MaxMessageBytes)
            return ErrorResponse(null, $"message too large (max {MaxMessageBytes} bytes)");

        int? id = null;
        string cmd;
        JsonElement args;
        try
        {
            using var doc = JsonDocument.Parse(line);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return ErrorResponse(null, "request must be a JSON object");
            if (root.TryGetProperty("id", out var idEl) && idEl.TryGetInt32(out var parsedId)) id = parsedId;
            if (!root.TryGetProperty("cmd", out var cmdEl) || cmdEl.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(cmdEl.GetString()))
                return ErrorResponse(id, "missing \"cmd\"");
            cmd = cmdEl.GetString()!;
            args = root.TryGetProperty("args", out var a) && a.ValueKind == JsonValueKind.Object
                ? a.Clone()
                : EmptyArgs;
            // A command with its own timeoutMs (wait_idle) gets that plus a second of slack.
            if (args.TryGetProperty("timeoutMs", out var t) && t.TryGetInt32(out var ms) && ms > 0)
                timeout = TimeSpan.FromMilliseconds(Math.Min(ms, 600_000) + 1000);
        }
        catch (JsonException ex)
        {
            return ErrorResponse(null, "invalid JSON: " + ex.Message);
        }

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeout);
        try
        {
            var result = await handler(cmd, args, cts.Token).WaitAsync(timeout, ct);
            return JsonSerializer.Serialize(new { id, ok = true, result }, Json);
        }
        catch (DevCommandException ex) { return ErrorResponse(id, ex.Message); }
        catch (Exception ex) when (ex is TimeoutException or OperationCanceledException) { return ErrorResponse(id, $"timeout after {(int)timeout.TotalMilliseconds} ms"); }
        catch (Exception ex)
        {
            Log.Warning(ex, "[DevControl] Command {Cmd} failed", cmd);
            return ErrorResponse(id, $"{ex.GetType().Name}: {ex.Message}");
        }
    }

    /// <summary>The JSON answer for a command that failed.</summary>
    internal static string ErrorResponse(int? id, string error) =>
        JsonSerializer.Serialize(new { id, ok = false, error }, Json);

    public void Dispose()
    {
        _cts.Cancel();
        try { _loop?.Wait(TimeSpan.FromSeconds(2)); } catch { /* shutting down */ }
        _cts.Dispose();
    }
}
