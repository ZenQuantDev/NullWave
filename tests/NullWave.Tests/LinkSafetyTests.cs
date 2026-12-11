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

    [Fact]
    public void The_dev_flag_does_not_count_next_to_a_link()
    {
        Assert.True(DevMode.HasDevFlag(["--dev"]));
        Assert.False(DevMode.HasDevFlag(["nullwave://p/x", "--dev"]));
    }
}
