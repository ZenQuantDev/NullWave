using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using NullWave.Services.Plugins;
using NullWave.Services.Metadata;
using SkiaSharp;
using Xunit;

namespace NullWave.Tests;

/// <summary>Faults found by hand testing 0.7.2.</summary>
[Collection("Database")]
public sealed class HandTestFixTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("nw-handtest-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    // A cover with `bar` dark columns left at each side, as the border trim used to leave them.
    private string Cover(int width, int height, int bar)
    {
        using var bmp = new SKBitmap(width, height);
        for (var x = 0; x < width; x++)
            for (var y = 0; y < height; y++)
            {
                var dark = x < bar || x >= width - bar;
                bmp.SetPixel(x, y, dark ? (y % 2 == 0 ? new SKColor(30, 30, 30) : new SKColor(62, 62, 62)) : new SKColor((byte)(x % 250), (byte)(y % 250), 200));
            }
        var path = Path.Combine(_dir, $"{width}x{height}-{Guid.NewGuid():N}.png");
        using var data = bmp.Encode(SKEncodedImageFormat.Png, 100);
        using var file = File.Create(path);
        data.SaveTo(file);
        return path;
    }

    // The "Add track" button's dark text rule reached every text in its panel: black on the dark theme.
    [Fact]
    public void Accent_and_red_button_text_rules_stop_at_the_button()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "NullWave.csproj"))) dir = dir.Parent;
        var styles = File.ReadAllText(Path.Combine(dir!.FullName, "Themes", "ControlStyles.axaml"));
        Assert.DoesNotMatch(@"<Style Selector=""[^""]*Button\.(primary|danger)(:\w+)? TextBlock", styles);
    }

    private static (int, int) Size(string path)
    {
        using var codec = SKCodec.Create(path);
        return (codec.Info.Width, codec.Info.Height);
    }

    [Theory]
    [InlineData(726, 720, 3, 720, 720)]    // nearly square: the lines go
    [InlineData(720, 724, 0, 720, 720)]
    [InlineData(1280, 720, 0, 1280, 720)]  // a wide picture stays wide
    [InlineData(760, 720, 0, 760, 720)]
    public void A_nearly_square_cover_becomes_square(int width, int height, int bar, int wantWidth, int wantHeight)
    {
        var path = Cover(width, height, bar);

        ThumbnailCropper.TrimLetterboxInPlace(path);

        Assert.Equal((wantWidth, wantHeight), Size(path));
    }

    private sealed class Answer(HttpStatusCode status) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(status));
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, true)]
    [InlineData(HttpStatusCode.Forbidden, true)]
    [InlineData(HttpStatusCode.OK, false)]
    [InlineData(HttpStatusCode.InternalServerError, false)]   // YouTube's own trouble says nothing about the key
    public async Task A_refused_YouTube_key_is_noticed(HttpStatusCode status, bool refused)
    {
        using var http = new HttpClient(new Answer(status));

        Assert.Equal(refused, await YouTubeMetadataFetcher.IsKeyRefusedAsync(http, "key"));
    }

    [Fact]
    public void A_hint_is_shown_once_and_only_in_the_running_app()
    {
        using var prefs = new PreferencesService(Path.Combine(_dir, "hints.json"));
        Assert.False(Hints.Show("x", "text", prefs));   // nothing is wired: no window to show it in
        Hints.OpenHelp = () => { };
        try
        {
            Assert.True(Hints.Show("x", "text", prefs));
            Assert.False(Hints.Show("x", "text", prefs));
        }
        finally { Hints.OpenHelp = null; }
    }

    // With "Info" messages off nothing is shown, so the tip must not count as seen.
    [Fact]
    public void A_hint_that_cannot_be_shown_is_kept_for_later()
    {
        using var prefs = new PreferencesService(Path.Combine(_dir, "muted.json"));
        var was = ToastService.Instance.IsTypeEnabled;
        ToastService.Instance.IsTypeEnabled = type => type != ToastType.Info;
        Hints.OpenHelp = () => { };
        try
        {
            Assert.False(Hints.Show("x", "text", prefs));
            Assert.Empty(prefs.Current.ShownHints);
        }
        finally { Hints.OpenHelp = null; ToastService.Instance.IsTypeEnabled = was; }
    }

    [Fact]
    public void Lyrics_timing_is_remembered_per_song_and_survives_a_reload()
    {
        var lyrics = new LyricsService(new ProviderRegistry(new PreferencesService(Path.Combine(_dir, "p.json"))), _dir);

        lyrics.SetOffset("a.mp3", TimeSpan.FromSeconds(1.5));
        lyrics.Forget("a.mp3");

        Assert.Equal(TimeSpan.FromSeconds(1.5), new LyricsService(new ProviderRegistry(new PreferencesService(Path.Combine(_dir, "p.json"))), _dir).Offset("a.mp3"));
        Assert.Equal(TimeSpan.Zero, lyrics.Offset("b.mp3"));
        lyrics.SetOffset("a.mp3", TimeSpan.Zero);
        Assert.Equal(TimeSpan.Zero, lyrics.Offset("a.mp3"));
    }
}
