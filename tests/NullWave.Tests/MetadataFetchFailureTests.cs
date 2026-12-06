using System;
using System.IO;
using System.Threading.Tasks;
using NullWave.Services;
using NullWave.Services.Metadata;
using Xunit;

namespace NullWave.Tests;

/// <summary>
/// A failed lookup must return nothing. A placeholder title ("SoundCloud track") used to be saved as the
/// real title by the thumbnail backfill, and then never looked up again.
/// </summary>
[Collection("Database")] // shares the NULLWAVE_TOOL_YT_DLP override with DownloadServiceTests
public class MetadataFetchFailureTests
{
    [Fact]
    public async Task Failed_soundcloud_lookup_returns_no_placeholder_title()
    {
        Environment.SetEnvironmentVariable("NULLWAVE_TOOL_YT_DLP", Path.Combine(Path.GetTempPath(), $"no-yt-dlp-{Guid.NewGuid():N}.exe"));
        try
        {
            var prefs = new PreferencesService(Path.Combine(Path.GetTempPath(), $"prefs-{Guid.NewGuid():N}.json"));
            var (title, artist, thumb, _) = await new YtDlpMetadataFetcher("SoundCloud", prefs).FetchAsync("https://soundcloud.com/a/b");

            Assert.Equal(string.Empty, title);
            Assert.Equal(string.Empty, artist);
            Assert.Null(thumb);
        }
        finally
        {
            Environment.SetEnvironmentVariable("NULLWAVE_TOOL_YT_DLP", null);
        }
    }
}
