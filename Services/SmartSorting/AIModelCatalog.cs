using System;
using System.Collections.Generic;
using System.Linq;

namespace NullWave.Services.SmartSorting;

public enum ModelTier { Tiny, Small, Medium, Large, XL }
public enum ModelFit { Unknown, Good, Slow, TooBig }

public record AIModelEntry(
    string OllamaId,         
    string DisplayName,      
    ModelTier Tier,
    int ParametersBillions,  
    double WeightSizeGB,     
    int RightPicks);         // of 60; 0 = not measured

public static class AIModelCatalog
{
    // Measured 22-Dec-2026 with NullWave's own mood prompt (60 picks from 40 known songs without tags; "right" picks).
    // Not offered: models under 2B (as many opposite picks as right ones) and models that only answer after thinking.
    public static readonly IReadOnlyList<AIModelEntry> All = new List<AIModelEntry>
    {
        new("qwen2.5:3b",  "Qwen 2.5 3B",  ModelTier.Tiny,   3,  1.9,  34), // only for PCs with very little memory
        new("qwen3.5:2b",  "Qwen 3.5 2B",  ModelTier.Tiny,   2,  2.7,  49), // the fastest
        new("qwen3.5:4b",  "Qwen 3.5 4B",  ModelTier.Small,  4,  3.3,  49), // better tags than 2B
        new("gemma3:4b",   "Gemma 3 4B",   ModelTier.Small,  4,  3.3,  44), // very good tags
        new("qwen2.5:7b",  "Qwen 2.5 7B",  ModelTier.Medium, 7,  4.7,  46), // the default before 0.7.0
        new("qwen3.5:9b",  "Qwen 3.5 9B",  ModelTier.Medium, 9,  6.6,  55), // no opposite picks
        new("gemma4:e4b",  "Gemma 4 E4B",  ModelTier.Medium, 4,  6.6,  56), // no opposite picks
        new("gemma4:12b",  "Gemma 4 12B",  ModelTier.Large,  12, 7.7,  0),
        new("gemma4:26b",  "Gemma 4 26B",  ModelTier.XL,     26, 16.0, 0),
        new("qwen3.8:27b", "Qwen 3.8 27B", ModelTier.XL,     27, 18.0, 0)
    };

    // It ends at 9B: that already picks 55 of 60, and bigger models were not measured.
    private static readonly string[] RecommendedLadder = { "qwen3.5:2b", "qwen3.5:4b", "qwen3.5:9b" };

    private const long MinUsefulVramGB = 4;
    /// <summary>The size steps the recommendation picks between, smallest first.</summary>
    public static System.Collections.Generic.IReadOnlyList<AIModelEntry> Ladder =>
        RecommendedLadder.Select(id => All.First(m => m.OllamaId == id)).ToList();

    private const double GpuBudget = 0.85; // the share of VRAM a model may fill; same rule as Recommend

    /// <summary>How the model runs on this PC, with the same memory limits as <see cref="Recommend"/>.</summary>
    public static ModelFit FitOn(AIModelEntry? model, HardwareInfo? hw)
    {
        if (model == null || hw == null || hw.RamGB <= 0) return ModelFit.Unknown;
        if (hw.RecommendedModel == null) return ModelFit.Slow; // the processor is too old
        var recommended = All.First(m => m.OllamaId == hw.RecommendedModel);
        var gpu = (hw.HasNvidia || hw.HasAmd) && hw.GpuVramGB >= MinUsefulVramGB;
        if (model.WeightSizeGB <= recommended.WeightSizeGB || (gpu && model.WeightSizeGB <= hw.GpuVramGB * GpuBudget)) return ModelFit.Good;
        return model.WeightSizeGB <= hw.RamGB * 0.50 ? ModelFit.Slow : ModelFit.TooBig;
    }

    /// <summary>The AI model that fits this PC, with the reason. Null when the processor is too old.</summary>
    public static (string? model, string reason) Recommend(long ramGB, long vramGB, bool hasGpu, bool hasAvx, bool hasAvx2, bool isArm64)
    {
        if (!hasAvx && !isArm64)
            return (null, "CPU lacks AVX support - AI features not recommended");

        bool speedCapped = hasAvx && !hasAvx2 && !isArm64;
        var ladderModels = All.Where(m => RecommendedLadder.Contains(m.OllamaId)).ToList();

        if (speedCapped)
            ladderModels = ladderModels.Where(m => m.ParametersBillions <= 3).ToList();

        // FIX: Only use GPU path if VRAM is actually useful (>= 4GB)
        if (hasGpu && vramGB >= MinUsefulVramGB)
        {
            var best = ladderModels
                .Where(m => m.WeightSizeGB <= vramGB * GpuBudget)
                .OrderByDescending(m => m.ParametersBillions)
                .FirstOrDefault();
                
            if (best != null) return (best.OllamaId, $"Fits in {vramGB}GB VRAM (85% budget)");
        }
        
        // CPU Path (or fallback if GPU path found nothing / VRAM too small)
        if (ramGB < 7) ladderModels = ladderModels.Where(m => m.Tier == ModelTier.Tiny).ToList();
        else if (ramGB < 15) ladderModels = ladderModels.Where(m => m.Tier <= ModelTier.Small).ToList();

        var bestCpu = ladderModels
            .Where(m => m.WeightSizeGB <= ramGB * 0.50)
            .OrderByDescending(m => m.ParametersBillions)
            .FirstOrDefault();
            
        if (bestCpu != null) return (bestCpu.OllamaId, $"Fits in {ramGB}GB RAM (50% budget)");

        var smallest = All.OrderBy(m => m.WeightSizeGB).First();
        return (smallest.OllamaId, "Hardware limited - using smallest available model");
    }

    /// <summary>The smallest good model, which uses the least power; a smaller one when it needs more than half the RAM.</summary>
    public static string SuggestBatteryModel(long ramGB) =>
        (Ladder[0].WeightSizeGB <= ramGB * 0.50 ? Ladder[0] : All.OrderBy(m => m.WeightSizeGB).First()).OllamaId;
}