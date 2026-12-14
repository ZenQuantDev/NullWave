
namespace NullWave.Tests;

public class TaskbarProgressTests
{
    [Fact]
    public void No_downloads_means_no_bar_unless_the_last_one_failed()
    {
        Assert.Equal((NullWave.Services.TaskbarState.None, 0d), NullWave.Services.TaskbarProgress.Compute([], false));
        Assert.Equal(NullWave.Services.TaskbarState.Error, NullWave.Services.TaskbarProgress.Compute([], true).State);
    }

    [Fact]
    public void The_bar_is_the_mean_of_running_downloads()
    {
        Assert.Equal((NullWave.Services.TaskbarState.Normal, 0.5d), NullWave.Services.TaskbarProgress.Compute([0.25f, 0.75f], false));
        Assert.Equal(NullWave.Services.TaskbarState.Indeterminate, NullWave.Services.TaskbarProgress.Compute([0f], false).State);
    }

    [Fact]
    public void Only_a_thumbnail_toolbar_click_decodes_to_a_button()
    {
        Assert.Equal(2u, NullWave.Services.ThumbnailButtons.ClickedButton(0x0111, (nint)0x18000002));
        Assert.Null(NullWave.Services.ThumbnailButtons.ClickedButton(0x0111, (nint)0x00000002));   // a menu command
        Assert.Null(NullWave.Services.ThumbnailButtons.ClickedButton(0x0001, (nint)0x18000002));   // not WM_COMMAND
    }

    [Theory]
    [InlineData('P')] [InlineData('N')] [InlineData('>')] [InlineData('|')]
    public void Every_glyph_draws_something_and_leaves_room(char kind)
    {
        var px = NullWave.Services.ThumbnailButtons.Glyph(kind);
        Assert.Equal(1024, px.Length);
        Assert.InRange(px.Count(p => p != 0), 40, 500);
    }
}
