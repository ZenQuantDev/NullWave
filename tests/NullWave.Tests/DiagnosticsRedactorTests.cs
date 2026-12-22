using System;
using NullWave.Helpers.Diagnostics;
using Xunit;

namespace NullWave.Tests;

public class DiagnosticsRedactorTests
{
    [Theory]
    [InlineData(@"C:\Users\Alex\Music\song.mp3")]
    [InlineData(@"D:\всё в месте\Xiaomi Pad 5\Audio\Chinese_Tom😢.mp3")]
    [InlineData(@"C:\Users\Alex\Desktop\VS Code Projects\NullWave\Services\Audio\PlaybackService.cs:line 166")]
    [InlineData(@"/home/alex/music/song.mp3")]
    [InlineData(@"\\NAS\Music\song.mp3")]
    [InlineData("/media/alex/song.mp3")]
    [InlineData("/run/media/alex/USB stick/Music/song.mp3")]
    public void RedactText_masks_directory_structure_but_can_keep_file_leaf(string path)
    {
        var redacted = DiagnosticsRedactor.RedactText(path);

        Assert.DoesNotContain(@"C:\Users\Alex", redacted, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(@"D:\всё в месте", redacted, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("/home/alex", redacted, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(@"\\NAS", redacted, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("media/alex", redacted, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("USB stick", redacted, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(@"Desktop\VS Code Projects", redacted, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Picture_addresses_keep_their_checksum_and_bare_keys_are_still_masked()
    {
        const string hex = "0123456789abcdef0123456789abcdef"; // not a real key
        foreach (var url in new[] { $"https://cdn-images.dzcdn.net/images/artist/{hex}/1000x1000.jpg", $"https://lastfm.freetls.fastly.net/i/u/300x300/{hex}.png" })
            Assert.Equal(url, NullWave.Helpers.Logging.ApiKeyRedactionEnricher.Redact(url));
        foreach (var secret in new[] { $"key was {hex} today", $"https://api.example/x?api_key={hex}", $"https://api.example/x?appid={hex}&q=1" })
            Assert.DoesNotContain(hex, NullWave.Helpers.Logging.ApiKeyRedactionEnricher.Redact(secret));
    }

    [Fact]
    public void RedactPreferencesJson_leaves_out_the_location()
    {
        var json = System.Text.Json.JsonSerializer.Serialize(new NullWave.Models.Preferences { Latitude = 41.7151, Longitude = 44.8271, LocationName = "Tbilisi" });

        var redacted = DiagnosticsRedactor.RedactPreferencesJson(json);

        Assert.DoesNotContain("41.7151", redacted);
        Assert.DoesNotContain("44.8271", redacted);
        Assert.DoesNotContain("Tbilisi", redacted);
    }

    [Fact]
    public void RedactPreferencesJson_masks_secrets_and_paths()
    {
        var json = """
        {
          "Language": "ru-RU",
          "LastFmApiKey": "super-secret",
          "Token": "abc123",
          "Password": "hunter2",
          "DownloadDirectory": "D:\\всё в месте",
          "PinnedFolders": [
            "D:\\всё в месте\\Xiaomi Pad 5"
          ]
        }
        """;

        var redacted = DiagnosticsRedactor.RedactPreferencesJson(json);

        Assert.DoesNotContain("super-secret", redacted, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("abc123", redacted, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("hunter2", redacted, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(@"D:\всё в месте", redacted, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("ru-RU", redacted, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("[REDACTED_SECRET]", redacted, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("[REDACTED_PATH]", redacted, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void RedactPreferencesJson_does_not_return_original_on_invalid_json()
    {
        var bad = "{ not json";
        var redacted = DiagnosticsRedactor.RedactPreferencesJson(bad);

        Assert.DoesNotContain(bad, redacted, StringComparison.Ordinal);
        Assert.Contains("could not be safely redacted", redacted, StringComparison.OrdinalIgnoreCase);
    }
}