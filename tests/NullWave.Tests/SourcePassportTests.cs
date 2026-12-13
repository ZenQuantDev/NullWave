using System;
using System.IO;
using System.Linq;
using NullWave.Models;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")]
public sealed class SourcePassportTests : IDisposable
{
    private readonly DatabaseService _db = new();
    private readonly string _work = Path.Combine(Path.GetTempPath(), $"nw-passport-{Guid.NewGuid():N}");

    public SourcePassportTests()
    {
        foreach (var t in _db.LoadAll()) _db.Delete(t.Id);
        Directory.CreateDirectory(_work);
    }

    public void Dispose()
    {
        foreach (var t in _db.LoadAll()) _db.Delete(t.Id);
        _db.Dispose();
        try { Directory.Delete(_work, true); } catch { }
    }

    private string Wav()
    {
        var path = Path.Combine(_work, $"{Guid.NewGuid():N}.wav");
        const int rate = 8000, samples = 800;
        using var w = new BinaryWriter(File.Create(path));
        w.Write("RIFF"u8); w.Write(36 + samples * 2); w.Write("WAVE"u8);
        w.Write("fmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data"u8); w.Write(samples * 2); w.Write(new byte[samples * 2]);
        return path;
    }

    [Fact]
    public void The_passport_survives_in_the_file_tags()
    {
        var path = Wav();
        var when = new DateTime(2026, 12, 13, 10, 0, 0, DateTimeKind.Utc);

        Assert.True(SourcePassport.Write(path, new PassportInfo("https://www.youtube.com/watch?v=abc", when, "2026.12.12")));

        var read = SourcePassport.Read(path);
        Assert.NotNull(read);
        Assert.Equal("https://www.youtube.com/watch?v=abc", read!.SourceUrl);
        Assert.Equal(when, read.DownloadedUtc.ToUniversalTime());
        Assert.Equal("2026.12.12", read.YtDlpVersion);
    }

    [Fact]
    public void A_file_without_a_passport_reads_as_null() => Assert.Null(SourcePassport.Read(Wav()));

    [Fact]
    public void The_stored_hash_follows_later_tag_writes()
    {
        var path = Wav();
        using var prefs = new PreferencesService();
        prefs.Update(p => p.TagWriteMode = TagWriteMode.Always);
        using var library = new LibraryService(_db, null, prefs, startBackgroundWork: false);
        var track = new Track { Title = "t", Artist = "a", FilePath = path, Url = "https://www.youtube.com/watch?v=abc" };
        library.Add(track);

        Assert.True(library.StampPassport(track, "2026.12.12"));
        Assert.Equal(SourcePassport.HashFile(path), track.SourceHash);

        Assert.True(MetadataService.EmbedCover(path, [0xFF, 0xD8, 0xFF, 0xD9]));   // any later write changes the file

        Assert.Equal(SourcePassport.HashFile(path), track.SourceHash);
    }

    [Fact]
    public void Nothing_is_written_where_tag_writes_are_off()
    {
        var path = Wav();
        using var prefs = new PreferencesService();
        prefs.Update(p => p.TagWriteMode = TagWriteMode.Never);
        using var library = new LibraryService(_db, null, prefs, startBackgroundWork: false);
        var track = new Track { Title = "t", Artist = "a", FilePath = path, Url = "https://www.youtube.com/watch?v=abc" };

        Assert.False(library.StampPassport(track, null));
        Assert.Null(track.SourceHash);
        Assert.Null(SourcePassport.Read(path));
    }

    private Track Stamped(LibraryService library, string name, string? url = null)
    {
        var track = new Track { Title = name, Artist = "a", FilePath = Wav(), Url = url ?? $"https://www.youtube.com/watch?v={name}", Source = TrackSource.YouTube };
        library.Add(track);
        Assert.True(library.StampPassport(track, null));
        return track;
    }

    [Fact]
    public void The_check_reports_missing_and_changed_files_and_adopts_the_new_hash()
    {
        using var prefs = new PreferencesService();
        prefs.Update(p => p.TagWriteMode = TagWriteMode.Always);
        using var library = new LibraryService(_db, null, prefs, startBackgroundWork: false);
        var fine = Stamped(library, "fine");
        var gone = Stamped(library, "gone");
        var edited = Stamped(library, "edited");
        File.Delete(gone.FilePath!);
        File.AppendAllText(edited.FilePath!, "x");   // changed behind NullWave's back

        var report = library.CheckFileIntegrity();

        Assert.Equal(3, report.Checked);
        Assert.Equal([gone.Id], report.Missing.Select(t => t.Id));
        Assert.Equal([edited.Id], report.Changed.Select(t => t.Id));
        Assert.False(library.CheckFileIntegrity().Changed.Any());   // reported once
        Assert.NotNull(fine.SourceHash);
    }

    [Fact]
    public void A_split_chapter_is_not_fetched_again_as_a_whole_mix()
    {
        Assert.True(IntegrityReport.CanRedownload(new Track { Url = "https://www.youtube.com/watch?v=abc", Source = TrackSource.YouTube }));
        Assert.False(IntegrityReport.CanRedownload(new Track { Url = "https://www.youtube.com/watch?v=abc&t=200s", Source = TrackSource.YouTube }));
        Assert.False(IntegrityReport.CanRedownload(new Track { Source = TrackSource.Local }));
    }

    private LibraryService RebuildLibrary(PreferencesService prefs)
    {
        prefs.Update(p => { p.TagWriteMode = TagWriteMode.Always; p.DownloadDirectory = _work; });
        var metadata = new MetadataService(
            new ConfigService(new NullWave.Services.Security.KeyStoreService(Path.Combine(_work, "keys.enc"))),
            new NullWave.Services.Integration.MetadataLookup(() => null));
        return new LibraryService(_db, metadata, prefs, startBackgroundWork: false);
    }

    [Fact]
    public void A_file_missing_from_the_library_comes_back_with_its_source_link()
    {
        using var prefs = new PreferencesService();
        using var library = RebuildLibrary(prefs);
        var path = Wav();
        SourcePassport.Write(path, new PassportInfo("https://www.youtube.com/watch?v=abc123", new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc), null));

        library.RebuildFromFiles();

        var track = Assert.Single(library.GetAll(), t => t.FilePath == path);
        Assert.Equal("https://www.youtube.com/watch?v=abc123", track.Url);
        Assert.Equal(TrackSource.YouTube, track.Source);
        Assert.Equal(new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc), track.DateAdded.ToUniversalTime());
        Assert.Equal(SourcePassport.HashFile(path), track.SourceHash);
    }

    [Fact]
    public void A_file_with_no_passport_is_added_as_a_local_song_and_linked_files_are_left_alone()
    {
        using var prefs = new PreferencesService();
        using var library = RebuildLibrary(prefs);
        var plain = Wav();
        var known = new Track { Title = "known", Artist = "a", FilePath = Wav(), Source = TrackSource.Local };
        library.Add(known);

        library.RebuildFromFiles();
        library.RebuildFromFiles();   // twice: no second copy

        Assert.Equal(TrackSource.Local, Assert.Single(library.GetAll(), t => t.FilePath == plain).Source);
        Assert.Single(library.GetAll(), t => t.FilePath == known.FilePath);
    }

    [Fact]
    public void An_entry_whose_file_is_gone_gets_its_file_back_instead_of_a_second_entry()
    {
        using var prefs = new PreferencesService();
        using var library = RebuildLibrary(prefs);
        var path = Wav();
        SourcePassport.Write(path, new PassportInfo("https://www.youtube.com/watch?v=lost1", DateTime.UtcNow, null));
        var entry = new Track { Title = "lost", Artist = "a", Url = "https://www.youtube.com/watch?v=lost1", Source = TrackSource.YouTube, FilePath = Wav() };
        library.Add(entry);
        File.Delete(entry.FilePath!);   // the entry exists, its file does not

        var result = library.RebuildFromFiles();

        Assert.True(result.Relinked >= 1);
        Assert.Equal(path, library.GetAll().Single(t => t.Id == entry.Id).FilePath);
        Assert.Single(library.GetAll(), t => t.Url == entry.Url);
    }

    [Fact]
    public void A_missing_folder_is_an_unplugged_drive_not_missing_files()
    {
        using var prefs = new PreferencesService();
        prefs.Update(p => p.TagWriteMode = TagWriteMode.Always);
        using var library = new LibraryService(_db, null, prefs, startBackgroundWork: false);
        var drive = Path.Combine(_work, "usb");
        Directory.CreateDirectory(drive);
        var track = new Track { Title = "t", Artist = "a", FilePath = Path.Combine(drive, "t.wav"), Url = "https://www.youtube.com/watch?v=usb1", Source = TrackSource.YouTube };
        File.Copy(Wav(), track.FilePath);
        library.Add(track);
        Assert.True(library.StampPassport(track, null));
        Directory.Delete(drive, true);   // the drive is unplugged

        var report = library.CheckFileIntegrity();

        Assert.Empty(report.Missing);
    }

    [Fact]
    public void An_inbox_file_is_added_once_where_it_lies_and_other_files_are_ignored()
    {
        var inbox = Path.Combine(_work, "inbox");
        Directory.CreateDirectory(inbox);
        var prefs = new PreferencesService(Path.Combine(_work, "prefs.json"));
        using var library = RebuildLibrary(prefs);
        var file = Path.Combine(inbox, "dropped.wav");
        File.Move(Wav(), file);
        File.WriteAllText(Path.Combine(inbox, "notes.txt"), "not audio");

        var first = library.ImportFolder(inbox);
        var second = library.ImportFolder(inbox);

        Assert.Equal((1, 0), (first.Added, second.Added));
        Assert.Equal(file, Assert.Single(library.GetAll()).FilePath);
        Assert.True(File.Exists(file));   // nothing is moved or copied
        Assert.Equal((0, 0, 0), library.ImportFolder(Path.Combine(_work, "nowhere")) is var r ? (r.Added, r.Relinked, r.Skipped) : default);
    }
}
