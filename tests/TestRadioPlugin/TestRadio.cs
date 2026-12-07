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
            case "env": return [Station(Environment.GetEnvironmentVariable("NULLWAVE_LASTFM_KEY") ?? "none")];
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
