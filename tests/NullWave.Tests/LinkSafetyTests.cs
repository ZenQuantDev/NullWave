using NullWave.Helpers;
using Xunit;

namespace NullWave.Tests;

public class LinkSafetyTests
{
    [Theory]
    [InlineData("nullwave://p/x](https://www.youtube.com/watch?v=abc)")]
    [InlineData(" <nullwave://p/x](https://example.com/a)>")]
    public void A_nullwave_link_is_never_turned_into_a_web_address(string link)
    {
        Assert.StartsWith("nullwave:", SourceDetector.NormalizeUrl(link).TrimStart('<'));
    }

    [Theory]
    [InlineData("nullwave://plugin/install?id=somafm", "somafm")]
    [InlineData("NULLWAVE://Plugin/Install/?id=SomaFM", "somafm")]
    [InlineData("nullwave://plugin/install", null)]
    [InlineData("nullwave://plugin/install?id=", null)]
    [InlineData("nullwave://plugin/install?id=../evil", null)]
    [InlineData("nullwave://plugin/install?id=a&url=https://example.com/a.zip", null)]
    [InlineData("nullwave://plugin/install?id=a\n", null)]
    [InlineData("https://example.com/plugin/install?id=somafm", null)]
    public void An_install_link_carries_a_plugin_id_and_nothing_else(string link, string? id)
    {
        Assert.Equal(id != null, ShareLink.TryParsePluginInstall(link, out var parsed));
        Assert.Equal(id ?? "", parsed);
    }

    [Fact]
    public void The_dev_flag_does_not_count_next_to_a_link()
    {
        Assert.True(DevMode.HasDevFlag(["--dev"]));
        Assert.False(DevMode.HasDevFlag(["nullwave://p/x", "--dev"]));
    }
}
