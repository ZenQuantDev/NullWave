using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Plugins.Contracts;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public sealed class ScrobbleBacklogTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"nw-backlog-{Guid.NewGuid():N}.json");

    public void Dispose() => File.Delete(_path);

    [Fact]
    public async Task A_failed_scrobble_is_sent_after_the_next_one_goes_through()
    {
        var service = new FakeScrobbler { Online = false };
        var when = DateTime.UtcNow.AddMinutes(-10);

        Assert.False(await new ScrobbleBacklog(_path).SendAsync(service, new TrackInfo("Offline", "Artist"), when));
        service.Online = true;
        Assert.True(await new ScrobbleBacklog(_path).SendAsync(service, new TrackInfo("Online", "Artist"), DateTime.UtcNow));

        Assert.Equal(["Online", "Offline"], service.Sent);
        Assert.False(File.Exists(_path));
    }

    [Fact]
    public async Task A_track_without_an_artist_is_not_kept()
    {
        var service = new FakeScrobbler { Online = false };

        await new ScrobbleBacklog(_path).SendAsync(service, new TrackInfo("Song", "Unknown Artist"), DateTime.UtcNow);

        Assert.False(File.Exists(_path));
    }

    private sealed class FakeScrobbler : IScrobbleProvider
    {
        public bool Online;
        public readonly List<string> Sent = new();
        public Task<bool> ScrobbleAsync(TrackInfo track, DateTime playedAtUtc, CancellationToken ct = default)
        {
            if (Online) Sent.Add(track.Title);
            return Task.FromResult(Online);
        }

        public string Id => "fake";
        public string Name => "Fake";
        public string Description => "";
        public PluginState State { get; set; }
        public bool IsEnabled { get; set; } = true;
        public ProviderDescriptor Descriptor { get; } = new("fake", ProviderKind.Scrobble, "Fake");
        public bool IsConnected => true;
        public string? AccountName => null;
        public Task<bool> InitializeAsync(IPluginHost host, CancellationToken ct = default) => Task.FromResult(true);
        public Task ShutdownAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task<ScrobbleConnectStart?> BeginConnectAsync(CancellationToken ct = default) => Task.FromResult<ScrobbleConnectStart?>(null);
        public Task<ScrobbleConnectResult> CompleteConnectAsync(string state, CancellationToken ct = default) => Task.FromResult(new ScrobbleConnectResult(true));
        public Task DisconnectAsync(CancellationToken ct = default) => Task.CompletedTask;
    }
}
