using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public sealed class PhoneExportTests : IDisposable
{
    private readonly string _root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "nw-phone-" + Guid.NewGuid().ToString("N"))).FullName;
    private string Out => Path.Combine(_root, "out");

    public void Dispose() { try { Directory.Delete(_root, true); } catch { } }

    private Track Song(string artist, string title, string? album = null)
    {
        var t = new Track { Artist = artist, Title = title, Album = album };
        t.FilePath = Path.Combine(_root, t.Id + ".m4a");
        File.WriteAllText(t.FilePath, title);
        return t;
    }

    private Task<PhoneExportResult> Export(Track[] tracks, PhoneExportOptions? options = null, params (string, System.Collections.Generic.IReadOnlyList<Track>)[] lists) =>
        new ExportService().ExportForPhoneAsync(tracks, lists, Out, options ?? new PhoneExportOptions());

    private string[] Files() => Directory.GetFiles(Out, "*.m4a", SearchOption.AllDirectories)
        .Select(f => Path.GetRelativePath(Out, f).Replace('\\', '/')).Order(StringComparer.Ordinal).ToArray();

    [Fact]
    public async Task Songs_go_into_the_folder_of_their_main_artist()
    {
        var r = await Export([Song("Eminem", "Stan"), Song("Eminem, Rihanna", "Monster: Live?"), Song("Eminem", "Stan"), Song("Unknown Artist", "Lost")]);

        Assert.Equal(new PhoneExportResult(4, 0, 0), r);
        Assert.Equal(["Eminem/Monster Live.m4a", "Eminem/Stan (2).m4a", "Eminem/Stan.m4a", "Unknown Artist/Lost.m4a"], Files());
    }

    [Fact]
    public async Task Album_folders_are_optional_and_names_cannot_leave_the_folder()
    {
        await Export([Song("..", "../../evil", "..\\up"), Song("A", "One", "First"), Song("A", "Two")], new PhoneExportOptions(AlbumFolders: true));
        Assert.Contains("A/First/One.m4a", Files());
        Assert.Contains("A/Two.m4a", Files());
        Assert.Equal(3, Files().Length); // all three are inside the export folder
    }

    [Fact]
    public async Task The_next_export_brings_only_new_songs_even_when_the_old_ones_were_moved_away()
    {
        var old = Song("A", "Old");
        await Export([old]);
        File.Delete(Path.Combine(Out, "A", "Old.m4a")); // moved to the phone

        Assert.Equal(new PhoneExportResult(1, 1, 0), await Export([old, Song("A", "New")]));
        Assert.Equal(["A/New.m4a"], Files());

        await Export([old], new PhoneExportOptions(OnlyNew: false));
        Assert.Contains("A/Old.m4a", Files());
    }

    [Fact]
    public async Task Files_that_are_already_there_are_kept_and_playlists_point_at_the_copies()
    {
        Directory.CreateDirectory(Path.Combine(Out, "A"));
        File.WriteAllText(Path.Combine(Out, "A", "One.m4a"), "mine");
        File.WriteAllText(Path.Combine(Out, "Mix.m3u8"), "mine");
        Track[] songs = [Song("A", "One"), Song("A", "Two")];

        var r = await Export(songs, null, ("Mix", songs));
        await Export(songs, null, ("Mix", songs)); // our own list is replaced, not numbered again

        Assert.Equal(new PhoneExportResult(1, 1, 0), r);
        Assert.Equal("mine", File.ReadAllText(Path.Combine(Out, "A", "One.m4a")));
        Assert.Equal("mine", File.ReadAllText(Path.Combine(Out, "Mix.m3u8")));
        Assert.Equal(2, Directory.GetFiles(Out, "*.m3u8").Length);
        Assert.Contains("\nA/Two.m4a", File.ReadAllText(Path.Combine(Out, "Mix_2.m3u8")));
    }

    [Fact]
    public async Task Playlists_are_also_written_as_m3u_for_players_that_refuse_m3u8()
    {
        Track[] songs = [Song("A", "One"), Song("A", "Two")];
        await Export(songs, null, ("Vol. 2", songs));
        await Export(songs, null, ("Vol. 2", songs));
        Assert.Equal(["Vol. 2.m3u", "Vol. 2.m3u8"], Directory.GetFiles(Out, "Vol*").Select(Path.GetFileName).Order());
        Assert.Equal(File.ReadAllText(Path.Combine(Out, "Vol. 2.m3u8")), File.ReadAllText(Path.Combine(Out, "Vol. 2.m3u")));
    }

    [Fact]
    public async Task Both_files_of_a_playlist_follow_it_in_the_folder_that_updates_itself()
    {
        var (a, b) = (Song("A", "One"), Song("A", "Two"));
        await Sync([a, b], lists: ("Mix", [a]));
        await Sync([a, b], lists: ("Mix", [a, b]));
        foreach (var name in new[] { "Mix.m3u8", "Mix.m3u" }) Assert.Contains("A/Two.m4a", File.ReadAllText(Path.Combine(Out, name)));
        await Sync([a, b]); // the playlist was deleted
        Assert.Empty(Directory.GetFiles(Out, "Mix*"));
    }

    [Fact]
    public async Task A_folder_of_songs_gets_both_kinds_of_playlist()
    {
        Directory.CreateDirectory(Out);
        await new ExportService().ExportToFolderAsync([Song("A", "One")], Out);
        Assert.Equal(["playlist.m3u", "playlist.m3u8"], Directory.GetFiles(Out, "playlist*").Select(Path.GetFileName).Order());
    }

    // --- the folder that updates itself ---

    private readonly System.Collections.Generic.List<string> _recycled = [];
    private bool _started;
    private Task<PhoneSyncResult> Sync(Track[] wanted, PhoneRemoval removal = PhoneRemoval.Few, params (string, System.Collections.Generic.IReadOnlyList<Track>)[] lists)
    {
        var create = !_started;
        _started = true;
        return new ExportService { RemoveCopy = f => { _recycled.Add(Path.GetFileName(f)); File.Delete(f); return true; } }
            .SyncPhoneFolderAsync(wanted, lists, Out, new PhoneSyncOptions(Removal: removal, Create: create));
    }

    [Fact]
    public async Task A_new_title_reaches_the_copy_and_a_removed_song_leaves()
    {
        var (a, b) = (Song("A", "One"), Song("A", "Two"));
        await Sync([a, b]);
        a.Title = "One (new)";
        var r = await Sync([a]);
        Assert.Equal((0, 1, 1), (r.Copied, r.Refreshed, r.Removed));
        Assert.Equal(["A/One (new).m4a"], Files());
        Assert.Equal(["Two.m4a"], _recycled);
        var again = await Sync([a]);
        Assert.Equal((0, 0, 0), (again.Copied, again.Refreshed, again.Removed));
    }

    [Fact]
    public async Task An_export_by_hand_into_the_folder_does_not_stop_its_updates()
    {
        var (a, b, c) = (Song("A", "One"), Song("A", "Two"), Song("A", "Three"));
        await Sync([a], lists: ("Mix", [a]));
        await Export([a, b], lists: ("Mix", [a, b]));
        b.Title = "Two (new)";
        var r = await Sync([a, b, c], lists: ("Mix", [a, b, c]));
        Assert.Equal((1, 1), (r.Copied, r.Refreshed));
        var list = File.ReadAllText(Path.Combine(Out, "Mix.m3u8"));
        Assert.Contains("A/Two (new).m4a", list);
        Assert.Contains("A/Three.m4a", list);
    }

    [Fact]
    public async Task Eleven_removed_songs_wait_for_a_yes()
    {
        var songs = Enumerable.Range(0, 12).Select(i => Song("A", $"S{i:00}")).ToArray();
        await Sync(songs);
        Assert.Equal(11, (await Sync([songs[0]])).Waiting.Count);
        Assert.Equal(12, Files().Length);
        Assert.Equal(11, (await Sync([songs[0]], PhoneRemoval.All)).Removed);
        Assert.Single(Files());
    }

    [Fact]
    public async Task Nothing_is_removed_when_the_choice_is_incomplete()
    {
        var songs = Enumerable.Range(0, 5).Select(i => Song("A", $"S{i:00}")).ToArray();
        await Sync(songs);
        Assert.Equal(["A/S04.m4a"], (await Sync(songs[..4], PhoneRemoval.None)).Waiting);
        Assert.Equal(5, Files().Length);
    }

    [Fact]
    public async Task A_folder_that_is_gone_is_not_made_again()
    {
        await Sync([Song("A", "One")]);
        Directory.Delete(Out, true);
        Assert.True((await Sync([Song("A", "Two")])).FolderMissing);
        Assert.False(Directory.Exists(Out));
        Directory.CreateDirectory(Out); // an empty mount point
        Assert.True((await Sync([Song("A", "Two")])).FolderMissing);
        Assert.Empty(Files());
    }

    [Fact]
    public async Task A_title_changed_only_in_case_keeps_one_file()
    {
        var a = Song("A", "stan");
        await Sync([a]);
        a.Title = "Stan";
        Assert.Equal(1, (await Sync([a])).Refreshed);
        Assert.Equal(["A/Stan.m4a"], Files());
    }

    [Fact]
    public async Task Two_songs_that_swap_titles_both_survive()
    {
        var (a, b) = (Song("A", "One"), Song("A", "Two"));
        await Sync([a, b]);
        (a.Title, b.Title) = ("Two", "One");
        await Sync([a, b]);
        Assert.Equal(2, Files().Length);
        // The content is the song's first title.
        Assert.Equal(["One", "Two"], Files().Select(f => File.ReadAllText(Path.Combine(Out, f))).Order());
        Assert.Equal("Two", File.ReadAllText(Path.Combine(Out, "A/One.m4a")));
        await Sync([a, b]);
        Assert.Equal(2, Files().Length);
    }

    [Fact]
    public async Task A_new_artist_moves_the_copy_and_the_empty_folder_goes()
    {
        var a = Song("Old", "One");
        await Sync([a]);
        a.Artist = "New";
        await Sync([a]);
        Assert.Equal(["New/One.m4a"], Files());
        Assert.False(Directory.Exists(Path.Combine(Out, "Old")));
    }

    [Fact]
    public async Task A_copy_that_cannot_be_replaced_stays_and_is_tried_again()
    {
        var a = Song("A", "One");
        await Sync([a]);
        a.Title = "Two";
        var folder = Path.Combine(Out, "A");
        if (OperatingSystem.IsWindows())
            using (new FileStream(Path.Combine(folder, "One.m4a"), FileMode.Open, FileAccess.Read, FileShare.None))
                Assert.Equal(1, (await Sync([a])).Failed);
        else // Linux deletes a file that is in use, so there the folder is write-protected
        {
            var mode = File.GetUnixFileMode(folder);
            File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserExecute);
            try { Assert.Equal(1, (await Sync([a])).Failed); }
            finally { File.SetUnixFileMode(folder, mode); }
        }
        Assert.Equal(["A/One.m4a"], Files());
        Assert.Equal(1, (await Sync([a])).Refreshed);
        Assert.Equal(["A/Two.m4a"], Files());
    }

    [Fact]
    public async Task Playlists_follow_and_are_only_written_when_they_change()
    {
        var (a, b) = (Song("A", "One"), Song("A", "Two"));
        await Sync([a, b], lists: ("Mix", [a, b]));
        var mix = Directory.GetFiles(Out, "Mix.m3u8").Single();
        var before = File.GetLastWriteTimeUtc(mix);
        await Task.Delay(30);
        await Sync([a, b], lists: ("Mix", [a, b]));
        Assert.Equal(before, File.GetLastWriteTimeUtc(mix));
        await Sync([a, b], lists: ("Mix", [b]));
        Assert.DoesNotContain("One", File.ReadAllText(mix));
        await Sync([a, b]);
        Assert.False(File.Exists(mix)); // the playlist was deleted in NullWave
    }

    [Fact]
    public async Task A_playlist_the_user_changed_stays()
    {
        var a = Song("A", "One");
        await Sync([a], lists: ("Mix", [a]));
        var mix = Directory.GetFiles(Out, "Mix.m3u8").Single();
        File.WriteAllText(mix, "mine");
        await Sync([a], lists: ("Mix", [a]));
        await Sync([a]);
        Assert.Equal("mine", File.ReadAllText(mix));
    }

    [Fact]
    public async Task Songs_of_an_older_export_stay_as_they_are()
    {
        var (a, b) = (Song("A", "One"), Song("A", "Two"));
        await Export([a, b]);
        a.Title = "Other";
        var r = await Sync([a]);
        Assert.Equal((0, 0, 0, 0), (r.Copied, r.Refreshed, r.Removed, r.Waiting.Count));
        Assert.Equal(["A/One.m4a", "A/Two.m4a"], Files());
    }

    [Fact]
    public async Task Copies_are_v23_and_the_programs_setting_stays()
    {
        var source = Path.Combine(_root, "v4.mp3");
        var made = await ProcessRunner.RunAsync("ffmpeg", ["-v", "error", "-y", "-f", "lavfi", "-i", "sine=duration=1", "-id3v2_version", "4", "-metadata", "title=x", source], timeout: TimeSpan.FromSeconds(60));
        Assert.True(made.ExitCode == 0, made.StandardError);
        Assert.Equal(4, File.ReadAllBytes(source)[3]);
        var forced = false;
        await new ExportService().ExportForPhoneAsync([new Track { Artist = "A", Title = "One", FilePath = source }], [], Out, new PhoneExportOptions(),
            new Now(() => forced |= TagLib.Id3v2.Tag.ForceDefaultVersion));
        Assert.False(forced);
        var copy = File.ReadAllBytes(Path.Combine(Out, "A", "One.mp3"));
        Assert.Equal("ID3", System.Text.Encoding.ASCII.GetString(copy, 0, 3));
        Assert.Equal(3, copy[3]);
        using var tag = TagLib.File.Create(Path.Combine(Out, "A", "One.mp3"));
        Assert.Equal("One", tag.Tag.Title);
        Assert.Equal(4, File.ReadAllBytes(source)[3]);
    }

    private sealed class Now(Action report) : IProgress<int> { public void Report(int value) => report(); }
}
