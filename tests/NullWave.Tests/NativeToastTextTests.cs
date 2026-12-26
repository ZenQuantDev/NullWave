using System.Linq;
using System.Xml.Linq;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public class NativeToastTextTests
{
    [Fact]
    public void The_text_cannot_break_out_of_the_xml()
    {
        var texts = XDocument.Parse(WindowsToastSink.Xml("A & B", "<b>\"x\"</b>")).Descendants("text").Select(t => t.Value);
        Assert.Equal(["A & B", "<b>\"x\"</b>"], texts);
    }

    [Theory]
    [InlineData(4, 1, "4 finished, 1 failed")]
    [InlineData(4, 0, "4 finished")]
    [InlineData(0, 2, "2 failed")]
    public void A_collected_message_counts_both(int finished, int failed, string text) =>
        Assert.Equal(text, NullWave.ViewModels.MainViewModel.SystemSummary(finished, failed));

    [Fact]
    public void Linux_desktops_read_the_text_as_markup() =>
        Assert.Equal("Rock &amp; Roll &lt;live&gt;", LinuxToastSink.Escape("Rock & Roll <live>"));
}
