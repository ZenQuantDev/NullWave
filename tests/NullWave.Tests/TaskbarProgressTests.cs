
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
}
