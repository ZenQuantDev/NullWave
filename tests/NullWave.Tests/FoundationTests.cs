using System.Linq;
using System;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using NullWave.Services.P2P;
using NullWave.Services.Plugins;
using Xunit;

namespace NullWave.Tests;

/// <summary>Tests for the v0.7.0 foundations (Tailscale parsing, remote outcomes, store safety). None is used by the app yet.</summary>
public class FoundationTests
{
    private const string Status = """
        {"Self":{"HostName":"me","TailscaleIPs":["100.64.0.1"]},
         "Peer":{"nodekey:a":{"HostName":"fedora\u0007","TailscaleIPs":["100.101.2.3","fd7a::1"],"Online":true},
                 "nodekey:b":{"HostName":"phone","TailscaleIPs":["8.8.8.8"],"Online":true},
                 "nodekey:c":{"HostName":"laptop","TailscaleIPs":["100.100.0.9"],"Online":false}}}
        """;

    [Fact]
    public void Peers_keep_only_tailscale_addresses_and_clean_names()
    {
        var peers = Tailscale.ParsePeers(Status);

        Assert.Equal(["fedora", "laptop"], peers.Select(p => p.Name));
        Assert.Equal(IPAddress.Parse("100.101.2.3"), Assert.Single(peers[0].Addresses)); // IPv6 and public addresses dropped
        Assert.Equal([true, false], peers.Select(p => p.Online));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("""{"Peer":[1,2]}""")]
    [InlineData("[]")]
    [InlineData("""{"Peer":{"a":1}}""")]
    [InlineData("""{"Peer":{"a":{"TailscaleIPs":[1]}}}""")]
    public void Bad_status_output_gives_no_peers(string json) => Assert.Empty(Tailscale.ParsePeers(json));

    [Fact]
    public void A_local_tailscale_address_is_found_among_the_interfaces()
    {
        Assert.Equal(IPAddress.Parse("100.66.7.8"),
            Tailscale.FindLocalAddress([IPAddress.Parse("192.168.1.5"), IPAddress.Parse("100.66.7.8")]));
        Assert.Null(Tailscale.FindLocalAddress([IPAddress.Parse("192.168.1.5"), IPAddress.Parse("100.128.0.1")]));
    }

    [Fact]
    public async Task Remote_outcomes_are_done_denied_or_unreachable()
    {
        Assert.Equal(RemoteResult.Done, await RemoteControl.SendAsync(_ => Task.FromResult(true), "play"));
        Assert.Equal(RemoteResult.Denied, await RemoteControl.SendAsync(_ => Task.FromResult(false), "next"));
        Assert.Equal(RemoteResult.Unreachable,
            await RemoteControl.SendAsync(_ => throw new System.IO.IOException(), "pause"));
        await Assert.ThrowsAsync<ArgumentException>(() => RemoteControl.SendAsync(_ => Task.FromResult(true), "format"));
    }

    [Theory]
    [InlineData(null, 1, false)]
    [InlineData(5, 5, false)]
    [InlineData(5, 6, false)]
    [InlineData(5, 4, true)]
    public void An_older_store_index_is_a_rollback(int? saved, int incoming, bool rollback)
        => Assert.Equal(rollback, StoreSafety.IsRollback(saved, incoming));

    [Fact]
    public void Consent_follows_the_manifest_bytes()
    {
        var a = StoreSafety.ConsentKey("My.Plugin", Encoding.UTF8.GetBytes("{\"v\":1}"));
        Assert.Equal(a, StoreSafety.ConsentKey("my.plugin", Encoding.UTF8.GetBytes("{\"v\":1}")));
        Assert.NotEqual(a, StoreSafety.ConsentKey("my.plugin", Encoding.UTF8.GetBytes("{\"v\":2}")));
    }
}
