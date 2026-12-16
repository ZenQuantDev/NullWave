using System.Diagnostics;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;

namespace NullWave.DevMcp;

/// <summary>An error to show the agent as is: the app refused the command, or the app cannot be reached.</summary>
public sealed class DevControlException(string message) : Exception(message);

/// <summary>Contents of &lt;data dir&gt;/dev-control.json.</summary>
public sealed record Discovery(string Pipe, int Pid, string? Version, string? StartedUtc);

/// <summary>
/// Client for the app's dev control pipe (docs/GUIDE.md (dev control section)): finds the app through its discovery file,
/// keeps one connection open, sends one request per call and reconnects when the app or the pipe changed.
/// </summary>
public sealed class PipeClient(string? home) : IDisposable
{
    public const string DiscoveryFileName = "dev-control.json";
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(20); // server's own limit is 15 s

    private static readonly UTF8Encoding Utf8 = new(false);
    private readonly SemaphoreSlim _gate = new(1, 1);
    private NamedPipeClientStream? _pipe;
    private StreamReader? _reader;
    private string? _pipeName;
    private int _nextId;
    private Discovery? _known;

    /// <summary>Data dir to look in; null = NULLWAVE_HOME of this process, else the default data dirs.</summary>
    public string? Home { get; set; } = home;

    /// <summary>The data dirs the app falls back to without NULLWAVE_HOME (mirrors NullWavePaths.DefaultDataDirs).</summary>
    public static string[] DefaultDataDirs =>
    [
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "NullWaveDev"), // Debug builds
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NullWave"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nullwave"),
    ];

    public static Discovery? ParseDiscovery(string json)
    {
        try
        {
            var root = JsonDocument.Parse(json).RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("pipe", out var pipe) || pipe.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(pipe.GetString())
                || !root.TryGetProperty("pid", out var pid) || pid.ValueKind != JsonValueKind.Number || !pid.TryGetInt32(out var pidValue))
                return null;
            return new Discovery(pipe.GetString()!, pidValue, Str(root, "version"), Str(root, "startedUtc"));
        }
        catch (JsonException) { return null; }

        static string? Str(JsonElement e, string name) =>
            e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    }

    /// <summary>Discovery file of a live app in <paramref name="home"/>, or null (missing, unreadable, or stale after a crash).</summary>
    public static Discovery? ReadLiveDiscovery(string home)
    {
        string json;
        try { json = File.ReadAllText(Path.Combine(home, DiscoveryFileName)); }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
        var d = ParseDiscovery(json);
        return d != null && IsAlive(d.Pid) ? d : null;
    }

    private static bool IsAlive(int pid)
    {
        try { using var p = Process.GetProcessById(pid); return !p.HasExited; }
        catch (ArgumentException) { return false; }
        catch (InvalidOperationException) { return false; }
    }

    public IEnumerable<string> CandidateHomes()
    {
        var env = Environment.GetEnvironmentVariable("NULLWAVE_HOME");
        if (!string.IsNullOrWhiteSpace(Home)) return [Home];
        if (!string.IsNullOrWhiteSpace(env)) return [env];
        return DefaultDataDirs;
    }

    public Discovery FindApp()
    {
        foreach (var dir in CandidateHomes())
            if (ReadLiveDiscovery(dir) is { } d) return d;
        throw new DevControlException(
            $"NullWave is not running in dev mode (no live {DiscoveryFileName} in {string.Join(", ", CandidateHomes())}). " +
            "Call the launch tool, or start it yourself: bin\\Debug\\net10.0\\NullWave.exe --dev --home <scratch dir> " +
            "(and start this MCP server with --home <scratch dir> or NULLWAVE_HOME, or call launch with that home).");
    }

    /// <summary>
    /// FindApp, except that a still-running app we are connected to stays reachable when its discovery file is gone
    /// (Wipe everything deletes the data folder, so without this even exit would fail afterwards).
    /// </summary>
    private Discovery FindOrKeep()
    {
        try { return _known = FindApp(); }
        catch (DevControlException) when (_known is { } k && _pipe is { IsConnected: true } && IsAlive(k.Pid)) { return k; }
    }

    /// <summary>Sends one command and returns its result. Throws DevControlException with the app's error text on failure.</summary>
    public async Task<JsonElement> CallAsync(string cmd, IReadOnlyDictionary<string, object?>? args = null, TimeSpan? timeout = null, CancellationToken ct = default)
    {
        var limit = timeout ?? DefaultTimeout;
        await _gate.WaitAsync(ct);
        try
        {
            var app = FindOrKeep();
            var id = ++_nextId;
            var line = JsonSerializer.Serialize(new { id, cmd, args = args ?? new Dictionary<string, object?>() }) + "\n";
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(limit);
            try
            {
                // A write to a pipe the app already closed fails before the command runs, so one retry is safe.
                try { await WriteAsync(app, line, cts.Token); }
                catch (IOException) { Drop(); await WriteAsync(app, line, cts.Token); }

                while (true)
                {
                    var response = await _reader!.ReadLineAsync(cts.Token)
                        ?? throw new IOException("the app closed the connection");
                    var root = JsonDocument.Parse(response).RootElement.Clone();
                    var gotId = root.TryGetProperty("id", out var idEl) && idEl.ValueKind == JsonValueKind.Number && idEl.TryGetInt32(out var n) ? n : (int?)null;
                    var ok = root.TryGetProperty("ok", out var okEl) && okEl.ValueKind == JsonValueKind.True;
                    if (!ok && gotId == null) { Drop(); throw new DevControlException(Error(root)); } // e.g. message too large: server closed us
                    if (gotId != id) continue; // a stale answer; ours follows in order
                    if (!ok) throw new DevControlException(Error(root));
                    return root.TryGetProperty("result", out var result) ? result : default;
                }
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                Drop(); // the late answer would be read as the next call's, so start clean
                throw new DevControlException($"no answer to '{cmd}' within {(int)limit.TotalSeconds} s");
            }
            catch (Exception ex) when (ex is IOException or JsonException)
            {
                Drop();
                throw new DevControlException($"lost the connection to NullWave during '{cmd}': {ex.Message}");
            }
        }
        finally { _gate.Release(); }
    }

    private static string Error(JsonElement root) =>
        root.TryGetProperty("error", out var e) ? e.ToString() : root.GetRawText();

    private async Task WriteAsync(Discovery app, string line, CancellationToken ct)
    {
        if (_pipe is not { IsConnected: true } || _pipeName != app.Pipe)
        {
            Drop();
            var pipe = new NamedPipeClientStream(".", app.Pipe, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            try { await pipe.ConnectAsync(5000, ct); }
            catch (TimeoutException)
            {
                await pipe.DisposeAsync();
                throw new DevControlException($"could not connect to pipe '{app.Pipe}' (pid {app.Pid}) within 5 s; another client may hold it");
            }
            (_pipe, _reader, _pipeName) = (pipe, new StreamReader(pipe, Utf8), app.Pipe);
        }
        await _pipe.WriteAsync(Utf8.GetBytes(line), ct);
        await _pipe.FlushAsync(ct);
    }

    private void Drop()
    {
        _reader?.Dispose();
        _pipe?.Dispose();
        (_pipe, _reader, _pipeName) = (null, null, null);
    }

    public void Dispose() => Drop();
}
