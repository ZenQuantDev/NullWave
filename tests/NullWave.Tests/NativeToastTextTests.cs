using System;
using System.Linq;
using System.Runtime.InteropServices;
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

    private delegate int Invoke(nint self, nint sender, nint args);

    [Fact]
    public void A_click_on_the_message_reaches_the_app()
    {
        if (!OperatingSystem.IsWindows()) return;
        var clicks = 0;
        WindowsToastSink.Clicked = () => clicks++;
        try
        {
            // Called the way Windows calls it: the fourth entry of the handler's method table.
            var handler = WindowsToastSink.ClickHandler();
            var invoke = Marshal.ReadIntPtr(Marshal.ReadIntPtr(handler), 3 * IntPtr.Size);

            Assert.Equal(0, Marshal.GetDelegateForFunctionPointer<Invoke>(invoke)(handler, 0, 0));
            Assert.Equal(1, clicks);
        }
        finally { WindowsToastSink.Clicked = null; }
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
