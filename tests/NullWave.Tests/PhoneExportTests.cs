using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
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
}
