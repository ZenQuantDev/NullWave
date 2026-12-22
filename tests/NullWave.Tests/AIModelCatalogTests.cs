using Xunit;
using NullWave.Services.SmartSorting;

namespace NullWave.Tests;

public class AIModelCatalogTests
{
    [Theory]
    // [InlineData(ramGB, vramGB, hasGpu, hasAvx, hasAvx2, isArm64, expectedModel)]
    
    // CPU Path (AVX2 supported)
    [InlineData(4, 0, false, true, true, false, "qwen2.5:3b")]
    [InlineData(6, 0, false, true, true, false, "qwen3.5:2b")]
    [InlineData(8, 0, false, true, true, false, "qwen3.5:4b")]
    [InlineData(16, 0, false, true, true, false, "qwen3.5:9b")]
    [InlineData(32, 0, false, true, true, false, "qwen3.5:9b")]
    [InlineData(32, 0, false, true, false, false, "qwen3.5:2b")] // AVX without AVX2: slow
    
    // GPU Path (85% VRAM budget)
    [InlineData(16, 4, true, true, true, false, "qwen3.5:4b")]
    [InlineData(16, 6, true, true, true, false, "qwen3.5:4b")]
    [InlineData(16, 8, true, true, true, false, "qwen3.5:9b")]
    [InlineData(16, 24, true, true, true, false, "qwen3.5:9b")]
    
    // No AVX / Legacy CPU (Should return null / not recommended)
    [InlineData(16, 0, false, false, false, false, null)]
    public void Recommend_MatchesAgreedMatrix(long ramGB, long vramGB, bool hasGpu, bool hasAvx, bool hasAvx2, bool isArm64, string? expectedModel)
    {
        var (model, _) = AIModelCatalog.Recommend(ramGB, vramGB, hasGpu, hasAvx, hasAvx2, isArm64);
        Assert.Equal(expectedModel, model);
    }

    [Fact]
    public void Recommend_FallsBackToCpuPath_WhenGpuBudgetFails()
    {
        // 2 GB VRAM is too little for the GPU path, so the 8 GB of RAM decide.
        var (model, _) = AIModelCatalog.Recommend(8, 2, true, true, true, false);
        Assert.Equal("qwen3.5:4b", model);
    }

    [Fact]
    public void AllCatalogModels_HaveValidOllamaIds()
    {
        foreach (var model in AIModelCatalog.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(model.OllamaId));
            // Ollama IDs can be just the name (defaults to :latest) or name:tag
            // e.g., "phi4-mini" is valid, "qwen2.5:7b" is valid.
            Assert.Matches(@"^[a-zA-Z0-9._-]+(:[a-zA-Z0-9._-]+)?$", model.OllamaId);
        }
    }

    [Theory]
    [InlineData("qwen3.5:9b", 8, 32, ModelFit.Good)]    // 6.6 GB of 8 GB GPU memory
    [InlineData("gemma4:12b", 8, 32, ModelFit.Slow)]    // 7.7 GB: not in the GPU, fits in RAM
    [InlineData("gemma4:26b", 8, 16, ModelFit.TooBig)]  // more than half of the RAM
    [InlineData("qwen3.5:2b", 0, 8, ModelFit.Good)]   // no GPU, small enough for the processor
    [InlineData("no-such-model", 8, 32, ModelFit.Unknown)]
    public void Fit_follows_the_limits_of_the_recommendation(string id, long vram, long ram, ModelFit expected)
    {
        var model = AIModelCatalog.All.FirstOrDefault(m => m.OllamaId == id);
        var (recommended, _) = AIModelCatalog.Recommend(ram, vram, vram > 0, true, true, false);
        var hw = new HardwareInfo { RamGB = ram, GpuVramGB = vram, HasNvidia = vram > 0, RecommendedModel = recommended };
        Assert.Equal(expected, AIModelCatalog.FitOn(model, hw));
        Assert.Equal(ModelFit.Unknown, AIModelCatalog.FitOn(model, null));
    }

    [Fact]
    public void Ladder_lists_the_size_steps_smallest_first()
    {
        var sizes = AIModelCatalog.Ladder.Select(m => m.WeightSizeGB).ToList();
        Assert.Equal(3, sizes.Count);
        Assert.Equal(sizes.OrderBy(s => s), sizes);
    }
}
