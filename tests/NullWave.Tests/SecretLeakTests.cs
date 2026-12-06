using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NullWave.Helpers.Diagnostics;
using NullWave.Helpers.Logging;
using Xunit;

namespace NullWave.Tests;

public class SecretLeakTests
{
    private const string YouTubeKey = "AIzaSyA1b2C3d4E5f6G7h8I9j0K1l2M3n4O5p6Q";   // fake, right shape
    private const string HexKey = "0123456789abcdef0123456789abcdef";            // fake Last.fm/OpenWeather shape

    [Theory]
    [InlineData("https://www.last.fm/api/auth?api_key=" + HexKey + "&token=abc123def456")]
    [InlineData("https://www.googleapis.com/youtube/v3/videos?id=x&key=" + YouTubeKey)]
    [InlineData("https://api.openweathermap.org/data/2.5/weather?lat=1&lon=2&appid=" + HexKey + "&units=metric")]
    [InlineData("key is " + HexKey + " here")]
    public void Logged_urls_and_text_never_keep_a_key(string text)
    {
        var redacted = ApiKeyRedactionEnricher.Redact(text);

        Assert.DoesNotContain(HexKey, redacted);
        Assert.DoesNotContain(YouTubeKey, redacted);
        Assert.DoesNotContain("abc123def456", redacted);
    }

    [Fact]
    public void Plain_text_is_left_alone()
    {
        const string text = "https://www.youtube.com/watch?v=dQw4w9WgXcQ&list=PL123";
        Assert.Same(text, ApiKeyRedactionEnricher.Redact(text));
    }

    [Fact]
    public void Copied_diagnostics_are_key_free() =>
        Assert.DoesNotContain(HexKey, DiagnosticsRedactor.RedactText("Opened URL: https://x.test/?api_key=" + HexKey));

    [Fact]
    public void No_api_key_is_committed_in_the_source_tree()
    {
        var root = FindRepoRoot();
        var key = new Regex(@"AIzaSy[A-Za-z0-9_-]{33}|[?&](?:key|api_key|appid)=[A-Za-z0-9_-]{24,}");
        var skip = new[] { "bin", "obj", ".git", "publish", "releases", "publish-artifacts", "node_modules" };
        var exts = new[] { ".cs", ".json", ".md", ".yml", ".ps1", ".axaml", ".props", ".csproj", ".txt", ".config" };

        var hits = Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
            .Where(f => exts.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase))
            .Where(f => !Path.GetRelativePath(root, f).Split(Path.DirectorySeparatorChar)
                .Any(part => skip.Contains(part, StringComparer.OrdinalIgnoreCase)))
            .Where(f => !f.EndsWith(nameof(SecretLeakTests) + ".cs", StringComparison.Ordinal))
            .Where(f => key.IsMatch(File.ReadAllText(f)))
            .Select(f => Path.GetRelativePath(root, f))
            .ToList();

        Assert.True(hits.Count == 0, "API key committed in: " + string.Join(", ", hits));
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "NullWave.csproj"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Repo root not found");
    }
}
