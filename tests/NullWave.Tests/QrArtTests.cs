using System.Linq;
using NullWave.Helpers.Imaging;
using NullWave.Plugins.Contracts;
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

    private sealed class Catalog(params PluginManifest[] entries) : IPluginCatalog
    {
        public System.Collections.Generic.IReadOnlyList<PluginManifest> StoreEntries { get; } = entries;
    }

    [Fact]
    public void Store_lists_only_what_can_be_installed()
    {
        var planned = new PluginManifest("soon", "Soon", "a", "1", "d", new[] { ProviderKind.Radio }, false, PluginAvailability.Planned);
        var ready = new PluginManifest("ready", "Ready", "a", "1", "d", new[] { ProviderKind.Radio }, false, PluginAvailability.Installable);
        var hub = new IntegrationsHubViewModel([], new Catalog(planned, ready));

        hub.SetTabCommand.Execute("Store");
        Assert.Equal("ready", Assert.Single(hub.VisibleStore).Manifest.Id);
        Assert.True(hub.HasStore);
        Assert.False(new IntegrationsHubViewModel([], new Catalog(planned)).HasStore);

        hub.SetCategoryCommand.Execute("Radio");
        var other = ready with { Id = "other", Kinds = [ProviderKind.Weather] }; // the last radio plugin is gone
        hub.Refresh([], new Catalog(other));
        Assert.Equal("other", Assert.Single(hub.VisibleStore).Manifest.Id);
        Assert.Equal("All", Assert.Single(hub.Categories, c => c.IsSelected).Key);
    }
}
