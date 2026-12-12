using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Plugins.ListenBrainz;
using NullWave.Services;
using NullWave.Services.Plugins;
using NullWave.Services.Security;
using NullWave.ViewModels;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")]
public sealed class OvernightFixTests
{
    [Fact]
    public void A_proxy_password_with_address_characters_stays_a_password()
    {
        ProxyCredentials.SetLookup(_ => "p#s/s?@1");
        try
        {
            var uri = new Uri(ProxyCredentials.Resolve("ProxyUrl", "http://bob@10.0.0.2:8080"));
            Assert.Equal("10.0.0.2", uri.Host);
            Assert.Equal("bob:p#s/s?@1", Uri.UnescapeDataString(uri.UserInfo));
        }
        finally { ProxyCredentials.SetLookup(null); }
    }

    [Fact]
    public void Moving_the_second_copy_of_a_queued_song_moves_that_copy()
    {
        using var db = new DatabaseService();
        using var library = new LibraryService(db, null, null, startBackgroundWork: false);
        var a = new Track { Title = $"a-{Guid.NewGuid():N}", Artist = "x" };
        var b = new Track { Title = $"b-{Guid.NewGuid():N}", Artist = "x" };
        library.Add(a);
        library.Add(b);
        library.ClearQueue();
        try
        {
            // The same song twice, as auto-fill can leave it.
            library.RestoreQueue([new QueueEntry(a, true), new QueueEntry(b, true), new QueueEntry(a, false)]);
            var second = library.GetQueue()[2];

            new QueueViewModel(library).MoveUpCommand.Execute(second);

            Assert.Same(second, library.GetQueue()[1]);
        }
        finally
        {
            library.ClearQueue();
            library.Remove(a.Id);
            library.Remove(b.Id);
        }
    }

    [Theory]
    [InlineData(true)]   // it became the current song: the entry leaves the queue
    [InlineData(false)]  // still downloading, say: the entry stays
    public void Playing_from_the_queue_takes_that_entry_out_only_if_it_started(bool started)
    {
        using var db = new DatabaseService();
        using var library = new LibraryService(db, null, null, startBackgroundWork: false);
        var a = new Track { Title = $"a-{Guid.NewGuid():N}", Artist = "x" };
        library.Add(a);
        library.ClearQueue();
        try
        {
            library.RestoreQueue([new QueueEntry(a, true), new QueueEntry(a, false)]);
            var second = library.GetQueue()[1];
            var queue = new QueueViewModel(library) { PlayTrackRequested = _ => started };

            queue.PlayNowCommand.Execute(second);

            Assert.Equal(started ? 1 : 2, library.GetQueue().Count);
            Assert.Equal(!started, library.GetQueue().Contains(second));
        }
        finally
        {
            library.ClearQueue();
            library.Remove(a.Id);
        }
    }

    private sealed class Offline : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            throw new HttpRequestException("no network");
    }

    [Fact]
    public async Task ListenBrainz_started_offline_still_takes_listens_for_the_backlog()
    {
        var keyFile = Path.Combine(Path.GetTempPath(), $"nw-lb-{Guid.NewGuid():N}.enc");
        var prefs = new PreferencesService();
        var manifest = PluginDiscoveryTests.ReadBundledManifest("NullWave.Plugins.ListenBrainz");
        var host = new PluginHost(prefs, new KeyStoreService(keyFile), manifest, httpInner: new Offline());
        host.SetSetting("token", "abc");
        var plugin = new ListenBrainzPlugin();
        try
        {
            Assert.True(await plugin.InitializeAsync(host));
            Assert.True(plugin.IsConnected);
        }
        finally { File.Delete(keyFile); }
    }
}
