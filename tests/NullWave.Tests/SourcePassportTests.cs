using System.Threading;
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

    // ID3v2 (TXXX frames) is a different code path from the RIFF/WAV one above.
    private string Mp3()
    {
        var path = Path.Combine(_work, $"{Guid.NewGuid():N}.mp3");
        using var f = File.Create(path);
        for (var i = 0; i < 8; i++)   // MPEG1 layer 3, 128 kbps, 44.1 kHz: 417 bytes per frame
        {
            var frame = new byte[417];
            frame[0] = 0xFF; frame[1] = 0xFB; frame[2] = 0x90; frame[3] = 0x00;
            f.Write(frame);
        }
        return path;
    }

    [Fact]
    public void The_passport_survives_in_an_mp3()
    {
        var path = Mp3();
        var when = new DateTime(2026, 12, 13, 10, 0, 0, DateTimeKind.Utc);

        Assert.True(SourcePassport.Write(path, new PassportInfo("https://www.youtube.com/watch?v=abc", when, "2026.12.12")));

        Assert.Equal("https://www.youtube.com/watch?v=abc", SourcePassport.Read(path)?.SourceUrl);
    }

    // Real encoders make real M4A / Opus / FLAC containers; each has its own tag layout. Skipped where ffmpeg is not installed.
    [Theory]
    [InlineData("m4a", "-c:a aac")]
    [InlineData("opus", "-c:a libopus")]
    [InlineData("flac", "-c:a flac")]
    public void The_passport_survives_in_other_containers(string ext, string codec)
    {
        var path = Path.Combine(_work, $"{Guid.NewGuid():N}.{ext}");
        try
        {
            using var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ffmpeg",
                $"-v error -f lavfi -i anullsrc=r=48000:cl=stereo -t 1 {codec} \"{path}\"") { CreateNoWindow = true, RedirectStandardError = true })!;
            p.WaitForExit(20000);
        }
        catch (System.ComponentModel.Win32Exception) { return; }
        if (!File.Exists(path)) return;

        Assert.True(SourcePassport.Write(path, new PassportInfo("https://www.youtube.com/watch?v=abc", DateTime.UtcNow, "2026.12.12")));
        Assert.Equal("https://www.youtube.com/watch?v=abc", SourcePassport.Read(path)?.SourceUrl);
    }

    [Fact]
    public void A_file_without_a_passport_reads_as_null() => Assert.Null(SourcePassport.Read(Wav()));

    [Fact]
    public void The_stored_hash_follows_later_tag_writes()
    {
        var path = Wav();
        using var prefs = new PreferencesService(Path.Combine(_work, Guid.NewGuid().ToString("N") + ".json"));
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
        using var prefs = new PreferencesService(Path.Combine(_work, Guid.NewGuid().ToString("N") + ".json"));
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
        using var prefs = new PreferencesService(Path.Combine(_work, Guid.NewGuid().ToString("N") + ".json"));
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

    // Add reads the cover in the background, and Windows does not delete a file that is being read.
    private static void DeleteWhenFree(string path)
    {
        for (var tries = 0; File.Exists(path) && tries < 40; tries++) { try { File.Delete(path); } catch (IOException) { Thread.Sleep(50); } }
        Assert.False(File.Exists(path));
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
    public void A_file_with_swapped_tags_is_fixed_and_the_library_keeps_its_names()
    {
        using var prefs = new PreferencesService(Path.Combine(_work, Guid.NewGuid().ToString("N") + ".json"));
        using var library = RebuildLibrary(prefs);
        var path = Path.Combine(_work, "Wet Hands - Minecraft Volume Alpha [nw-0a1b2c3d].mp3");   // the marker makes it a managed download
        File.Move(Mp3(), path);
        using (var f = TagLib.File.Create(path)) { f.Tag.Title = "Minecraft Volume Alpha"; f.Tag.Performers = ["Wet Hands"]; f.Save(); }
        var track = new Track { Title = "Wet Hands", Artist = "C418", FilePath = path, Source = TrackSource.Local };
        library.Add(track);

        library.NormalizeLocalFile(track);

        Assert.Equal(("Wet Hands", "C418"), (track.Title, track.Artist));
        using var after = TagLib.File.Create(track.FilePath);
        Assert.Equal("Wet Hands", after.Tag.Title);
        Assert.Equal("C418", after.Tag.FirstPerformer);
    }

    [Fact]
    public void A_users_own_edit_repairs_a_swapped_file_too()
    {
        using var prefs = new PreferencesService(Path.Combine(_work, Guid.NewGuid().ToString("N") + ".json"));
        using var library = RebuildLibrary(prefs);
        var path = Path.Combine(_work, "x [nw-0a1b2c3d].mp3");
        File.Move(Mp3(), path);
        using (var f = TagLib.File.Create(path)) { f.Tag.Title = "Minecraft Volume Alpha"; f.Tag.Performers = ["Wet Hands"]; f.Save(); }
        var track = new Track { Title = "Wet Hands", Artist = "C418", FilePath = path, Source = TrackSource.Local };
        library.Add(track);

        library.UpdateFileTags(track, userEdit: true);

        using var after = TagLib.File.Create(path);
        Assert.Equal("Wet Hands", after.Tag.Title);
    }

    [Fact]
    public void The_cleanup_plan_changes_nothing_until_it_is_applied()
    {
        using var prefs = new PreferencesService(Path.Combine(_work, Guid.NewGuid().ToString("N") + ".json"));
        using var library = RebuildLibrary(prefs);
        prefs.Update(p => p.AutoCleanMetadata = false);   // keep Add from cleaning the title first
        var track = new Track { Title = "Eminem - Godzilla ft. Juice WRLD", Artist = "Eminem", Source = TrackSource.Local };
        library.Add(track);

        var plan = library.PlanTitleCleanup();

        var change = Assert.Single(plan.Changes);
        Assert.Equal("Eminem, Juice WRLD - Godzilla", change.After);
        Assert.Equal("Eminem - Godzilla ft. Juice WRLD", track.Title);   // not touched yet
        Assert.Equal(1, library.ApplyTitleCleanup(plan));
        Assert.Equal(("Godzilla", "Eminem, Juice WRLD"), (track.Title, track.Artist));
    }

    private string SetAside(string name)
    {
        var dir = Path.Combine(_work, "_orphans");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, name);
        File.Move(Wav(), path);
        return path;
    }

    [Fact]
    public void Rebuild_does_not_bring_back_what_was_set_aside()
    {
        using var prefs = new PreferencesService(Path.Combine(_work, Guid.NewGuid().ToString("N") + ".json"));
        using var library = RebuildLibrary(prefs);
        var path = SetAside("Old - Song [nw-0a1b2c3d].wav");

        var result = library.RebuildFromFiles();

        Assert.DoesNotContain(library.GetAll(), t => t.FilePath == path);
        Assert.Equal(0, result.Added);
        Assert.True(File.Exists(path));
    }

    [Fact]
    public void Rebuild_moves_a_library_song_out_of_the_set_aside_folder()
    {
        using var prefs = new PreferencesService(Path.Combine(_work, Guid.NewGuid().ToString("N") + ".json"));
        using var library = RebuildLibrary(prefs);
        var path = SetAside("C418 - Sweden [nw-1b2c3d4e].wav");
        var track = new Track { Title = "Sweden", Artist = "C418", FilePath = path, Source = TrackSource.Local };
        library.Add(track);

        // Another program (or the cover reader after Add) can hold the file for a moment; the song stayed among the leftovers then.
        var held = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        _ = System.Threading.Tasks.Task.Delay(250).ContinueWith(_ => held.Dispose(), System.Threading.Tasks.TaskScheduler.Default);
        library.RebuildFromFiles();

        Assert.Equal(Path.Combine(_work, "C418 - Sweden [nw-1b2c3d4e].wav"), track.FilePath);
        Assert.True(File.Exists(track.FilePath));
        Assert.False(File.Exists(path));
    }

    [Fact]
    public void A_file_missing_from_the_library_comes_back_with_its_source_link()
    {
        using var prefs = new PreferencesService(Path.Combine(_work, Guid.NewGuid().ToString("N") + ".json"));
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
        using var prefs = new PreferencesService(Path.Combine(_work, Guid.NewGuid().ToString("N") + ".json"));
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
    public void A_file_named_with_a_songs_id_goes_to_that_song_whatever_its_tags_say()
    {
        using var prefs = new PreferencesService(Path.Combine(_work, Guid.NewGuid().ToString("N") + ".json"));
        using var library = RebuildLibrary(prefs);
        var entry = new Track { Title = "Wet Hands", Artist = "C418", FilePath = Wav(), Source = TrackSource.Local };
        library.Add(entry);
        var first = entry.FilePath!;
        entry.FilePath = Path.Combine(_work, "gone.wav");   // the entry exists, its file does not
        library.Update(entry);
        DeleteWhenFree(first);
        var path = Path.Combine(_work, $"C418 - Wet Hands [nw-{entry.Id.ToString("N")[..8]}].wav");
        File.Move(Wav(), path);   // its tags know nothing of the song

        var result = library.RebuildFromFiles();

        Assert.Equal((1, 0, 0), (result.Relinked, result.Added, result.Skipped));
        Assert.Equal(path, library.GetAll().Single(t => t.Id == entry.Id).FilePath);
    }

    [Fact]
    public void An_entry_whose_file_is_gone_gets_its_file_back_instead_of_a_second_entry()
    {
        using var prefs = new PreferencesService(Path.Combine(_work, Guid.NewGuid().ToString("N") + ".json"));
        using var library = RebuildLibrary(prefs);
        var path = Wav();
        SourcePassport.Write(path, new PassportInfo("https://www.youtube.com/watch?v=lost1", DateTime.UtcNow, null));
        var entry = new Track { Title = "lost", Artist = "a", Url = "https://www.youtube.com/watch?v=lost1", Source = TrackSource.YouTube, FilePath = Wav() };
        library.Add(entry);
        DeleteWhenFree(entry.FilePath!);   // the entry exists, its file does not

        var result = library.RebuildFromFiles();

        Assert.True(result.Relinked >= 1);
        Assert.Equal(path, library.GetAll().Single(t => t.Id == entry.Id).FilePath);
        Assert.Single(library.GetAll(), t => t.Url == entry.Url);
    }

    [Fact]
    public void A_missing_folder_is_an_unplugged_drive_not_missing_files()
    {
        using var prefs = new PreferencesService(Path.Combine(_work, Guid.NewGuid().ToString("N") + ".json"));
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
    public void Inbox_files_named_song_dash_album_get_the_shared_ending_as_album()
    {
        var inbox = Path.Combine(_work, "inbox-album");
        Directory.CreateDirectory(inbox);
        using var prefs = new PreferencesService(Path.Combine(_work, "prefs.json"));
        using var library = RebuildLibrary(prefs);
        foreach (var song in new[] { "Sweden", "Wet Hands", "Subwoofer Lullaby" })
            File.Move(Wav(), Path.Combine(inbox, $"{song} - Minecraft Volume Alpha.wav"));

        library.ImportFolder(inbox);

        Assert.All(library.GetAll(), t => Assert.Equal("Minecraft Volume Alpha", t.Album));
        Assert.Contains(library.GetAll(), t => t.Title == "Sweden");
    }

    [Fact]
    public void An_inbox_file_is_added_once_where_it_lies_and_other_files_are_ignored()
    {
        var inbox = Path.Combine(_work, "inbox");
        Directory.CreateDirectory(inbox);
        using var prefs = new PreferencesService(Path.Combine(_work, "prefs.json"));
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

    [Fact]
    public async Task The_inbox_watcher_adds_a_dropped_file_once_and_not_a_changed_folder_setting()
    {
        var inbox = Path.Combine(_work, "watched");
        Directory.CreateDirectory(inbox);
        using var prefs = new PreferencesService(Path.Combine(_work, "prefs2.json"));
        using var library = RebuildLibrary(prefs);
        var songs = 0;
        using var watcher = new InboxWatcher(library, prefs, r => Interlocked.Add(ref songs, r.Added), TimeSpan.FromMilliseconds(150));

        File.Move(Wav(), Path.Combine(inbox, "pre-existing.wav"));
        prefs.Update(p => p.InboxFolder = inbox);               // choosing the folder alone must not import
        await Task.Delay(700);
        Assert.Empty(library.GetAll());

        watcher.ScanNow();                                      // what Browse does
        await WaitFor(() => library.GetAll().Count == 1);
        File.Move(Wav(), Path.Combine(inbox, "dropped.wav"));   // a later drop is found by the file watcher
        await WaitFor(() => library.GetAll().Count == 2);
        await Task.Delay(700);                                  // no scan may add either file again

        Assert.Equal(2, library.GetAll().Count);
        Assert.Equal(2, Volatile.Read(ref songs));
    }

    [Fact]
    public void A_removed_file_stays_removed_for_the_inbox_until_it_is_added_on_purpose()
    {
        var inbox = Path.Combine(_work, "removed");
        Directory.CreateDirectory(inbox);
        using var prefs = new PreferencesService(Path.Combine(_work, "prefs3.json"));
        using var library = RebuildLibrary(prefs);
        File.Move(Wav(), Path.Combine(inbox, "song.wav"));
        Assert.Equal(1, library.ImportFolder(inbox, remember: true).Added);

        library.Remove(Assert.Single(library.GetAll()).Id);
        Assert.Equal(0, library.ImportFolder(inbox, remember: true).Added); // the inbox leaves it alone
        Assert.Equal(1, library.ImportFolder(inbox).Added);                 // a manual import brings it back
        Assert.True(File.Exists(Path.Combine(inbox, "song.wav")));
    }

    [Fact]
    public void A_file_still_being_copied_waits_for_the_next_scan()
    {
        if (!OperatingSystem.IsWindows()) return; // only Windows refuses to share a file that is open for writing
        var inbox = Path.Combine(_work, "copying");
        Directory.CreateDirectory(inbox);
        using var prefs = new PreferencesService(Path.Combine(_work, "prefs4.json"));
        using var library = RebuildLibrary(prefs);
        var file = Path.Combine(inbox, "half.wav");
        File.Move(Wav(), file);
        using (new FileStream(file, FileMode.Open, FileAccess.Write, FileShare.Read))
        {
            var during = library.ImportFolder(inbox, remember: true);
            Assert.Equal((0, 1), (during.Added, during.Busy));
        }
        Assert.Equal(1, library.ImportFolder(inbox, remember: true).Added);
    }

    [Fact]
    public async Task A_file_held_open_is_not_rescanned_forever()
    {
        if (!OperatingSystem.IsWindows()) return;
        var inbox = Path.Combine(_work, "held");
        Directory.CreateDirectory(inbox);
        using var prefs = new PreferencesService(Path.Combine(_work, "prefs5.json"));
        prefs.Update(p => p.InboxFolder = inbox);
        using var library = RebuildLibrary(prefs);
        var file = Path.Combine(inbox, "held.wav");
        File.Move(Wav(), file);
        using var hold = new FileStream(file, FileMode.Open, FileAccess.Write, FileShare.Read);

        using var watcher = new InboxWatcher(library, prefs, _ => { }, TimeSpan.FromMilliseconds(30));
        await Task.Delay(2000);

        Assert.InRange(watcher.BusyScans, 2, 11);
    }

    private static async Task WaitFor(Func<bool> done)
    {
        for (var i = 0; i < 50 && !done(); i++) await Task.Delay(100);
    }
}
