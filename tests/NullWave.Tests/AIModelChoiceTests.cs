using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NullWave.Models;
using NullWave.Services.SmartSorting;
using NullWave.ViewModels;
using Xunit;

namespace NullWave.Tests;

/// <summary>Which model is used, and what the model list offers.</summary>
public class AIModelChoiceTests
{
    [Fact]
    public async Task The_picked_model_is_used_except_on_battery_with_switching_on()
    {
        using var ai = new LocalAIService(() => null);
        async Task Expect(string model)
        {
            for (var i = 0; i < 100 && ai.CurrentModel != model; i++) await Task.Delay(20);
            Assert.Equal(model, ai.CurrentModel);
        }

        ai.ConfigureModels("phi4", "qwen2.5:1.5b", false);
        await Expect("phi4");
        ai.ConfigureModels("mistral", "qwen2.5:1.5b", true); // plugged in: picking applies at once
        await Expect("mistral");
        ai.OnPowerStateChanged(PowerState.Battery);
        await Expect("qwen2.5:1.5b");
        ai.ConfigureModels("mistral", "qwen2.5:1.5b", false); // switching off again
        await Expect("mistral");
    }

    [Theory]
    [InlineData("phi4", "phi4:latest,qwen2.5:7b", "phi4:latest")]
    [InlineData("phi4", "phi4-mini:latest", "phi4-mini:latest")] // another model, only as a stand-in
    [InlineData("missing", "gemma3:4b,gemma4:26b,qwen3.5:9b,phi4:latest", "qwen3.5:9b")] // the known one that picks best
    [InlineData("missing", "qwen2.5:3b,qwen3.5:2b", "qwen3.5:2b")]
    [InlineData("missing", "qwen2.5:7b,gemma4:e4b", "gemma4:e4b")]
    [InlineData("missing", "my-own:latest", "my-own:latest")]
    [InlineData("missing", "", null)]
    public void A_missing_model_is_replaced_by_a_downloaded_one(string wanted, string installed, string? expected) =>
        Assert.Equal(expected, LocalAIService.PickInstalled(wanted, installed.Split(',', StringSplitOptions.RemoveEmptyEntries)));

    private static IReadOnlyList<SettingsViewModel.ModelRow> Rows(string[]? installed, string picked, string? inUse, bool canDownload) =>
        SettingsViewModel.BuildModelRows(installed, picked, inUse, null, canDownload, false, key => key);

    [Fact]
    public void Each_row_offers_one_action()
    {
        var rows = Rows(["qwen2.5:7b", "my-own:latest"], "phi4", "qwen2.5:7b", canDownload: true);

        var used = rows.Single(r => r.Id == "qwen2.5:7b");
        Assert.True(used.IsInUse && used.IsDownloaded && used.CanUse && !used.IsPicked);
        var picked = rows.Single(r => r.Id == "phi4");
        Assert.True(picked.IsPicked && picked.CanDownload && !picked.CanUse && !picked.IsOnlyPicked);
        Assert.True(rows.Single(r => r.Id == "my-own:latest").CanUse);
        Assert.All(rows, r => Assert.False(r.CanUse && r.CanDownload));
        Assert.Equal(rows.Count, rows.Select(r => r.Id).Distinct().Count());
    }

    [Fact]
    public void An_app_that_cannot_download_lists_only_what_it_has()
    {
        var rows = Rows(["my-own:latest"], "my-own:latest", "my-own:latest", canDownload: false);
        Assert.Equal("my-own:latest", Assert.Single(rows).Id);
        Assert.True(Assert.Single(Rows(["my-own"], "qwen3.5:4b", "my-own", canDownload: false)).CanUse); // the model picked for Ollama is not listed
    }

    [Fact]
    public void Without_an_answer_a_model_can_still_be_picked() =>
        Assert.All(Rows(null, "qwen2.5:7b", null, canDownload: true), r => Assert.True(r.CanUse != r.IsPicked && !r.CanDownload));

    [Fact]
    public void Every_accent_has_a_translated_name()
    {
        var names = NullWave.Services.ThemeService.BaseAccents.Concat(NullWave.Services.ThemeService.DuotoneAccents).Select(a => a.Name);
        Assert.All(names, n => Assert.True(NullWave.Helpers.Localization.Locales.English.TryGetValue(NullWave.Helpers.Converters.AccentNameConverter.KeyOf(n), out var text) && text == n, n));
    }
}
