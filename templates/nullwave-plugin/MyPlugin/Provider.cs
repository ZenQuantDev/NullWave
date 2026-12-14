using NullWave.Plugins.Contracts;

namespace MyPlugin;

/// <summary>A lyrics provider that asks example.com for plain-text lyrics. Change the kind in plugin.json and the
/// interface here to build another sort of plugin (IRadioProvider, IPlaylistImportProvider, IDiscoveryProvider).</summary>
public sealed class Provider : ILyricsProvider
{
    private IPluginHost? _host;

    public string Id => "myplugin";
    public string Name => "MyPlugin";
    public string Description => "Sample lyrics provider";
    public PluginState State { get; set; } = PluginState.Unavailable;
    public bool IsEnabled { get; set; }

    public ProviderDescriptor Descriptor { get; } = new("myplugin", ProviderKind.Lyrics, "MyPlugin", PluginId: "myplugin");

    public Task<bool> InitializeAsync(IPluginHost host, CancellationToken ct = default)
    {
        _host = host;
        State = IsEnabled ? PluginState.Available : PluginState.Disabled;
        return Task.FromResult(IsEnabled);
    }

    public Task ShutdownAsync(CancellationToken ct = default)
    {
        State = PluginState.Unavailable;
        return Task.CompletedTask;
    }

    public async Task<Lyrics?> GetLyricsAsync(TrackInfo track, CancellationToken ct = default)
    {
        if (_host == null || State != PluginState.Available || string.IsNullOrWhiteSpace(track.Title)) return null;

        // Only hosts listed in plugin.json "allowedDomains" are reachable; the host refuses the rest.
        using var response = await _host.Http.GetAsync("https://example.com/lyrics?title=" + Uri.EscapeDataString(track.Title), ct);
        if (!response.IsSuccessStatusCode) return null;

        var text = await response.Content.ReadAsStringAsync(ct);
        if (string.IsNullOrWhiteSpace(text)) return null;
        var lines = text.Replace("\r", "").Split('\n').Select(l => new LyricsLine(TimeSpan.Zero, l)).ToList();
        return new Lyrics(LyricsKind.Plain, lines, Name);
    }
}
