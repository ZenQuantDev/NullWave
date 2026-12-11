using NullWave.Services.SmartSorting;
using Xunit;

namespace NullWave.Tests;

public class NvidiaSmiParseTests
{
    [Fact]
    public void Reads_the_first_gpu_only()
    {
        var gpu = HardwareDetector.ParseNvidiaSmi("NVIDIA GeForce RTX 4060, 8188\nNVIDIA Tesla T4, 15360\n");
        Assert.Equal(("NVIDIA GeForce RTX 4060", (long?)8188), gpu);
    }

    [Theory]
    [InlineData("")]
    [InlineData("no devices were found")]
    public void Gives_nothing_for_other_output(string text) => Assert.Null(HardwareDetector.ParseNvidiaSmi(text));
}
