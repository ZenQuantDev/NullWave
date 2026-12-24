using System.Linq;
using NullWave.Helpers.Imaging;
using NullWave.Plugins.Contracts;
using NullWave.Services.Plugins.Store;
using NullWave.ViewModels;
using NullWave.ViewModels.Settings;
using QRCoder;
using SkiaSharp;
using Xunit;

namespace NullWave.Tests;

public sealed class QrArtTests
{
    // Scannability proxy: every module outside the badge reads back as the right colour at its centre.
    [Theory]
    [InlineData("nullwave://pair?v=2&h=192.168.1.20&p=47321&k=0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef&t=AAAAAAAAAAAAAAAAAAAAAA&e=1800000000")]
    [InlineData("hi")] // too small for a badge
    public void Every_module_outside_the_badge_reads_back_correctly(string text)
    {
        const int px = 7, quiet = 4; // odd, so the sampled pixel is the module centre
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(text, QrArt.Level);
        using var bitmap = SKBitmap.Decode(QrArt.RenderPng(data, px, new SKColor(0xF2, 0xB7, 0x05), new SKColor(0x5D, 0xA2, 0x0F)));
        var matrix = data.ModuleMatrix;
        var inner = matrix.Count - 2 * quiet;
        var badge = QrArt.BadgeSize(inner);
        var b0 = (inner - badge) / 2;

        var wrong = 0;
        for (var y = -quiet; y < inner + quiet; y++)
            for (var x = -quiet; x < inner + quiet; x++)
            {
                if (QrArt.InBadge(x, y, b0, badge)) continue;
                var pixel = bitmap.GetPixel((x + quiet) * px + px / 2, (y + quiet) * px + px / 2);
                var dark = (pixel.Red + pixel.Green + pixel.Blue) / 3 < 128;
                if (dark != matrix[y + quiet][x + quiet]) wrong++;
            }
        Assert.Equal(0, wrong);
        Assert.True(badge * badge <= inner * inner * 0.05, "badge must stay well inside level-Q recovery");
    }

    [Theory]
    [InlineData(true, true, "running")]
    [InlineData(true, false, "not running")]
    [InlineData(false, false, "not installed")]
    public void Ollama_status_tells_installed_from_running(bool installed, bool running, string expected) =>
        Assert.Contains(expected, SettingsViewModel.OllamaStatus(installed, running));

    [Fact]
    public void Store_tab_groups_by_kind_with_updates_first_and_keeps_the_search()
    {
        static StoreRowViewModel Row(string id, ProviderKind kind, StoreRowState state) =>
            new(new StoreEntry(id, id, "a", "1.1.0", "d", [kind], "", "", ""), state, "1.0.0");
        var hub = new IntegrationsHubViewModel([]);
        hub.SetTabCommand.Execute("Store");
        Assert.False(hub.HasNoResults); // not loaded yet: the store's own line says so

        hub.SetStore([Row("a-radio", ProviderKind.Radio, StoreRowState.Available), Row("b-radio", ProviderKind.Radio, StoreRowState.UpdateAvailable),
            Row("words", ProviderKind.Lyrics, StoreRowState.Installed)]);
        Assert.Equal(1, hub.UpdateCount);
        Assert.Equal(["b-radio", "a-radio"], hub.VisibleGroups.Single(g => g.Rows.Count == 2).Rows.Cast<StoreRowViewModel>().Select(r => r.Name));

        hub.SetCategoryCommand.Execute("Lyrics");
        Assert.Equal("words", Assert.IsType<StoreRowViewModel>(Assert.Single(Assert.Single(hub.VisibleGroups).Rows)).Name);
        hub.SetStore([]); // the chosen kind is gone, so the page goes back to all
        Assert.Equal("All", hub.Category);
    }
}
