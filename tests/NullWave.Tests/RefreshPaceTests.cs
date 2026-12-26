using NullWave.ViewModels;
using Xunit;

namespace NullWave.Tests;

/// <summary>An import changes the library several times a second, and every refresh of the page costs the window 60 to 100 ms.</summary>
public class RefreshPaceTests
{
    [Fact]
    public void Single_changes_show_at_once_and_a_stream_of_them_once_a_second()
    {
        var pace = new RefreshPace();
        Assert.Equal(120, pace.Next(10_000));
        Assert.Equal(120, pace.Next(10_300)); // a few quick clicks
        Assert.Equal(120, pace.Next(10_600));
        Assert.Equal(1000, pace.Next(10_900)); // an import
        Assert.Equal(1000, pace.Next(11_200));
        Assert.Equal(120, pace.Next(13_000)); // it is over
    }
}
