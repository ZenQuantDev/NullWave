using System;
using System.IO;
using System.Security.Cryptography;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")]
public sealed class LibraryFileSafetyTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "nw-library-safety-" + Guid.NewGuid().ToString("N"));
    private readonly DatabaseService _db;
    private readonly PreferencesService _preferences;
    private readonly LibraryService _library;

    public LibraryFileSafetyTests()
    {
        Directory.CreateDirectory(_root);
        _db = new DatabaseService();
        foreach (var track in _db.LoadAll())
            _db.Delete(track.Id);
        _preferences = new PreferencesService(Path.Combine(_root, "prefs.json"));
        _library = new LibraryService(_db, null, _preferences, startBackgroundWork: false);
    }

    public void Dispose()
    {
        _library.Dispose();
        foreach (var track in _db.LoadAll())
            _db.Delete(track.Id);
        _preferences.Dispose();
        _db.Dispose();
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    [Theory]
    [InlineData(TagWriteMode.Never, true, false)]
    [InlineData(TagWriteMode.Never, false, false)]
    [InlineData(TagWriteMode.DownloadsOnly, true, true)]
    [InlineData(TagWriteMode.DownloadsOnly, false, false)]
    [InlineData(TagWriteMode.Always, true, true)]
    [InlineData(TagWriteMode.Always, false, true)]
    public void CanWriteTags_obeys_mode_and_configured_directory_marker(
        TagWriteMode mode, bool hasManagedMarker, bool expected)
    {
        var configuredDirectory = Path.Combine(_root, "configured-downloads");
        Directory.CreateDirectory(configuredDirectory);
        var fileName = hasManagedMarker ? "track [nw-12345678].mp3" : "track.mp3";
        var filePath = Path.Combine(configuredDirectory, fileName);
        File.WriteAllBytes(filePath, new byte[] { 1, 2, 3 });
        _preferences.Update(p =>
        {
            p.DownloadDirectory = configuredDirectory;
            p.TagWriteMode = mode;
        });

        Assert.Equal(expected, _library.CanWriteTags(filePath));
    }

    [Fact]
    public void DownloadsOnly_refuses_external_file_when_user_dir_equals_default_dir()
    {
        var musicDirectory = Path.Combine(_root, "music");
        Directory.CreateDirectory(musicDirectory);
        var filePath = Path.Combine(musicDirectory, "personal-track.mp3");
        File.WriteAllBytes(filePath, new byte[] { 1, 2, 3 });
        _preferences.Update(p =>
        {
            p.DownloadDirectory = NullWavePaths.DownloadsDir;
            p.TagWriteMode = TagWriteMode.DownloadsOnly;
        });

        Assert.False(_library.CanWriteTags(filePath));
    }

    [Fact]
    public void TryRelink_finds_FileNamer_name_with_new_nw_id_suffix()
    {
        var downloads = Path.Combine(_root, "downloads");
        Directory.CreateDirectory(downloads);
        _preferences.Update(p => p.DownloadDirectory = downloads);
        var track = new Track
        {
            Title = "A renamed title",
            Artist = "An artist",
            FilePath = Path.Combine(_root, "missing.mp3"),
            Source = TrackSource.Local
        };
        var fileName = FileNamer.Generate(track.Artist, track.Title, track.Id.ToString(), ".mp3");
        var renamedPath = Path.Combine(downloads, fileName);
        File.WriteAllBytes(renamedPath, new byte[] { 1, 2, 3 });

        Assert.True(_library.TryRelink(track));
        Assert.Equal(renamedPath, track.FilePath);
    }

    [Fact]
    public void Relink_takes_no_used_file_and_only_the_own_id_when_the_folder_is_gone()
    {
        var downloads = Path.Combine(_root, "downloads");
        Directory.CreateDirectory(downloads);
        _preferences.Update(p => p.DownloadDirectory = downloads);
        var used = Path.Combine(downloads, "Owner - Used.mp3");
        File.WriteAllBytes(used, new byte[] { 1 });
        Assert.True(_library.Add(new Track { Title = "Used", Artist = "Owner", FilePath = used, Source = TrackSource.Local }));
        var copy = new Track { Title = "Used", Artist = "Owner", FilePath = Path.Combine(_root, "gone.mp3") };

        Assert.False(_library.TryRelink(copy));

        var away = new Track { Title = "Away", Artist = "Owner", FilePath = Path.Combine(_root, "no-drive", "away.mp3") };
        File.WriteAllBytes(Path.Combine(downloads, "Owner - Away.mp3"), new byte[] { 1 });

        Assert.False(_library.TryRelink(away));

        var own = Path.Combine(downloads, FileNamer.Generate(away.Artist, away.Title, away.Id.ToString(), ".mp3"));
        File.WriteAllBytes(own, new byte[] { 1 });

        Assert.True(_library.TryRelink(away));
        Assert.Equal(own, away.FilePath);
    }

    [Fact]
    public void Removing_unmanaged_track_deletes_only_the_library_row()
    {
        var configuredDownloads = Path.Combine(_root, "configured-downloads");
        var importedDirectory = Path.Combine(_root, "imported");
        Directory.CreateDirectory(configuredDownloads);
        Directory.CreateDirectory(importedDirectory);
        _preferences.Update(p => p.DownloadDirectory = configuredDownloads);
        var filePath = Path.Combine(importedDirectory, "personal-track.mp3");
        File.WriteAllBytes(filePath, new byte[] { 1, 2, 3, 4 });
        var track = new Track
        {
            Title = "Imported",
            Artist = "User",
            FilePath = filePath,
            Source = TrackSource.Local
        };
        _library.Add(track);

        _library.Remove(track.Id, recycleFile: true);

        Assert.True(File.Exists(filePath));
        Assert.DoesNotContain(_library.GetAll(), item => item.Id == track.Id);
        Assert.DoesNotContain(_db.LoadAll(), item => item.Id == track.Id);
    }

    [Fact]
    public void Add_path_identity_is_case_insensitive_only_on_windows()
    {
        var firstPath = Path.Combine(_root, "CaseTrack.mp3");
        var secondPath = Path.Combine(_root, "casetrack.mp3");
        File.WriteAllBytes(firstPath, new byte[] { 1, 2, 3 });
        File.WriteAllBytes(secondPath, new byte[] { 4, 5, 6 });
        var first = new Track
        {
            Title = "First",
            Artist = "Artist One",
            FilePath = firstPath,
            Source = TrackSource.Local
        };
        var second = new Track
        {
            Title = "Second",
            Artist = "Artist Two",
            FilePath = secondPath,
            Source = TrackSource.Local
        };

        Assert.True(_library.Add(first));
        Assert.Equal(!OperatingSystem.IsWindows(), _library.Add(second));
    }

    [Fact]
    public async Task Folder_export_keeps_original_file_bytes_unchanged()
    {
        var sourceDirectory = Path.Combine(_root, "source");
        var exportDirectory = Path.Combine(_root, "export");
        Directory.CreateDirectory(sourceDirectory);
        var sourcePath = Path.Combine(sourceDirectory, "original.mp3");
        var originalBytes = new byte[] { 0, 1, 2, 3, 4, 5, 250, 255 };
        await File.WriteAllBytesAsync(sourcePath, originalBytes);
        var originalHash = SHA256.HashData(await File.ReadAllBytesAsync(sourcePath));
        var track = new Track
        {
            Title = "Exported",
            Artist = "Artist",
            FilePath = sourcePath,
            Source = TrackSource.Local
        };

        var steps = new Steps();
        var result = await new ExportService().ExportToFolderAsync(new[] { track }, exportDirectory, progress: steps);

        Assert.Equal(new[] { 0 }, steps.Seen);
        Assert.Equal(1, result.Copied);
        Assert.Equal(originalHash, SHA256.HashData(await File.ReadAllBytesAsync(sourcePath)));
    }

    private sealed class Steps : IProgress<int>
    {
        public List<int> Seen { get; } = new();
        public void Report(int value) => Seen.Add(value);
    }
}
