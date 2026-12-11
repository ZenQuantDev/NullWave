using NullWave.Services.SmartSorting;
using Xunit;

namespace NullWave.Tests;

public class LspciGpuNameTests
{
    [Fact]
    public void Intel_graphics_use_the_bracketed_marketing_name()
    {
        const string output = """
            00:00.0 "Host bridge" "Intel Corporation" "11th Gen Core Processor Host Bridge/DRAM Registers" -r01 "Dell" "Device 0a24"
            00:02.0 "VGA compatible controller" "Intel Corporation" "11th Gen Core Processor GT2 [Iris Xe Graphics]" -r01 -p00 "Dell" "Device 0a24"
            """;

        Assert.Equal("Intel Iris Xe Graphics", HardwareDetector.ParseLspciGpuName(output));
    }

    [Fact]
    public void Discrete_cards_are_found_and_brands_are_not_doubled()
    {
        const string output = "01:00.0 \"3D controller\" \"NVIDIA Corporation\" \"GA107M [GeForce RTX 3050 Mobile]\" -ra1 \"Lenovo\" \"Device 3a4d\"";

        Assert.Equal("NVIDIA GeForce RTX 3050 Mobile", HardwareDetector.ParseLspciGpuName(output));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("00:1f.3 \"Audio device\" \"Intel Corporation\" \"Tiger Lake-LP Smart Sound\"")]
    public void No_graphics_controller_gives_null(string? output) =>
        Assert.Null(HardwareDetector.ParseLspciGpuName(output));
}
