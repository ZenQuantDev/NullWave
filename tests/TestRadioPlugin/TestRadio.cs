using NullWave.Plugins.Contracts;

namespace TestRadioPlugin;

/// <summary>The search text picks the behaviour.</summary>
public sealed class TestRadio : IRadioProvider
{
    private IPluginHost _host = null!;

    public ProviderDescriptor Descriptor { get; } = new("testradio", ProviderKind.Radio, "Test Radio");
    public string Id => "testradio";
    public string Name => "Test Radio";
    public string Description => "";
    public PluginState State { get; set; }
    public bool IsEnabled { get; set; } = true;

    public Task<bool> InitializeAsync(IPluginHost host, CancellationToken ct = default)
    {
        _host = host;
        State = PluginState.Available;
        Console.WriteLine("stray output must not break the protocol");
        host.Log(LogLevel.Info, "ready");
        return Task.FromResult(true);
    }

    public Task ShutdownAsync(CancellationToken ct = default) => Task.CompletedTask;

    public async Task<List<RadioStationInfo>> SearchStationsAsync(string query, int limit = 50, CancellationToken ct = default)
    {
        switch (query)
        {
            case "crash": Environment.Exit(3); break;
            case "hang": Thread.Sleep(Timeout.Infinite); break;
            case "huge": return [Station(new string('x', 100_000))];
            case "file": return [new RadioStationInfo("1", "n", null, null, null, "file:///etc/passwd", null)];
            case "blocked": await _host.Http.GetAsync("https://not-allowed.invalid/", ct); break;
            case var q when q.StartsWith("fetch:"): return [Station(await _host.Http.GetStringAsync(q[6..], ct))];
            case var q when q.StartsWith("length:"): return [Station((await _host.Http.GetStringAsync(q[7..], ct)).Length.ToString())];
            case "secret-env": return [Station(Environment.GetEnvironmentVariable("SOME_SERVICE_TOKEN") ?? "none")];
            case "env": return [Station(Environment.GetEnvironmentVariable("NULLWAVE_LASTFM_KEY") ?? "none")];
            case var q when q.StartsWith("read:"):
                try { return [Station("read " + System.IO.File.ReadAllText(q[5..]).Length)]; } catch (Exception) { return [Station("denied")]; }
            case var q when q.StartsWith("connect:"):
                try { using var c = new System.Net.Sockets.TcpClient(); using var cut = CancellationTokenSource.CreateLinkedTokenSource(ct); cut.CancelAfter(2000); await c.ConnectAsync("127.0.0.1", int.Parse(q[8..]), cut.Token); return [Station("connected")]; }
                catch (Exception) { return [Station("denied")]; }
            case "spawn":
                try { using var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", "/c exit 0") { CreateNoWindow = true }); p?.WaitForExit(3000); return [Station("spawned")]; }
                catch (Exception) { return [Station("refused")]; }
            case "memory":
                try { var big = new byte[1_500_000_000]; Array.Fill(big, (byte)1); return [Station("allocated" + big[^1])]; }
                catch (OutOfMemoryException) { return [Station("limited")]; }
        }
        return [Station(query)];
    }

    private static RadioStationInfo Station(string name) =>
        new("1", name, "genre", null, null, "https://example.com/stream", null, ClickCount: 7);

    public Task<List<RadioStationInfo>> GetTopStationsAsync(int limit = 50, CancellationToken ct = default) =>
        Task.FromResult(Enumerable.Range(0, limit).Select(i => Station($"top{i}")).ToList());

    public Task<RadioStationInfo?> GetStationAsync(string stationId, CancellationToken ct = default) =>
        Task.FromResult<RadioStationInfo?>(stationId == "1" ? Station("one") : null);

    public Task<string?> ResolveStreamUrlAsync(string stationId, CancellationToken ct = default) =>
        Task.FromResult<string?>("https://example.com/stream");
}
