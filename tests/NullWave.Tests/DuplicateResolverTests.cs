using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NullWave.Models;
using NullWave.Services;
using NullWave.ViewModels.Dialogs;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")]
public sealed class DuplicateResolverTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("nw-dup-").FullName;
    private readonly DatabaseService _db = new();
    private readonly LibraryService _library;

    public DuplicateResolverTests()
    {
        foreach (var t in _db.LoadAll()) _db.Delete(t.Id);
        _library = new LibraryService(_db, null, null, startBackgroundWork: false);
    }

    public void Dispose()
    {
        _library.Dispose();
        foreach (var t in _db.LoadAll()) _db.Delete(t.Id);
        _db.Dispose();
        try { Directory.Delete(_dir, true); } catch { }
    }

    private Track Add(string title, string? file = null, int seconds = 100, int plays = 0)
    {
        var t = new Track { Title = title, Artist = "Artist", FilePath = file, Url = $"https://example.com/{Guid.NewGuid():N}", Duration = TimeSpan.FromSeconds(seconds), PlayCount = plays };
        Assert.True(_library.Add(t));
        return t;
    }

    private string Audio(string name) { var p = Path.Combine(_dir, name); File.WriteAllText(p, "a"); return p; }

    /// <summary>Add() refuses an obvious duplicate, so the copies are renamed afterwards.</summary>
    private (Track onDisk, Track link, Track live) Trio()
    {
        var onDisk = Add("Song", Audio("a.m4a"), plays: 2);
        var link = Add("Song 2", plays: 5);
        var live = Add("Song 3", seconds: 400);
        link.Title = live.Title = "Song";
        return (onDisk, link, live);
    }

    [Fact]
    public void Keep_rules_tick_one_copy_in_each_group_and_skipped_groups_are_not_counted()
    {
        var (onDisk, link, live) = Trio();
        var vm = new DuplicateResolverViewModel(_library, [new[] { live, link, onDisk }]);

        vm.KeepCommand.Execute("local");
        Assert.Equal(onDisk.Id, vm.Groups[0].Keeper.Id);
        vm.KeepCommand.Execute("played");
        Assert.Equal(link.Id, vm.Groups[0].Keeper.Id);

        vm.Groups[0].Skip = true;
        Assert.False(vm.CanApply);
    }

    [Fact]
    public void A_local_copy_whose_artist_is_the_song_name_is_grouped_when_the_length_matches()
    {
        var song = Add("Sweden", Audio("s.m4a"), seconds: 215);
        var copy = new Track { Title = "Minecraft Volume Alpha", Artist = "Sweden", FilePath = Audio("c.mp3"), Source = TrackSource.Local, Duration = TimeSpan.FromSeconds(216) };
        var other = new Track { Title = "Volume Beta", Artist = "Sweden", FilePath = Audio("o.mp3"), Source = TrackSource.Local, Duration = TimeSpan.FromSeconds(400) };
        Assert.True(_library.Add(copy));
        Assert.True(_library.Add(other));

        var group = Assert.Single(_library.FindDuplicateGroups());

        Assert.Equal([song.Id, copy.Id], group.Select(t => t.Id));
        Assert.Equal(0, _library.RemoveDuplicates(dryRun: false).Removed);   // a guess: only Review may merge it
    }

    [Fact]
    public void The_start_menu_shortcut_carries_the_app_id()
    {
        if (!OperatingSystem.IsWindows()) return;
        var path = Path.Combine(_dir, "app.lnk");

        NullWave.Helpers.WindowsAppName.Write(path, Environment.ProcessPath!, "--dev", "NullWave.Test");

        Assert.Contains("NullWave.Test", System.Text.Encoding.Unicode.GetString(File.ReadAllBytes(path))
            + System.Text.Encoding.Unicode.GetString(File.ReadAllBytes(path).AsSpan(1)));
    }

    [Fact]
    public void Groups_suggest_the_track_with_a_file_first_and_leave_a_much_longer_version_out()
    {
        var (onDisk, link, live) = Trio();
        var group = Assert.Single(_library.FindDuplicateGroups());
        Assert.Equal(onDisk.Id, group[0].Id);
        Assert.Contains(group, t => t.Id == link.Id);
        Assert.DoesNotContain(group, t => t.Id == live.Id);
    }

    [Fact]
    public void Merging_into_a_track_the_user_chose_keeps_that_one_and_adds_up_the_plays()
    {
        var (onDisk, link, _) = Trio();
        var removed = _library.MergeDuplicates(link, new[] { onDisk, link });   // the keeper in the list is ignored

        Assert.Equal(1, removed);
        Assert.Equal(7, link.PlayCount);
        Assert.DoesNotContain(_library.GetAll(), t => t.Id == onDisk.Id);
        Assert.True(File.Exists(onDisk.FilePath));   // the music file itself stays
    }

    [Fact]
    public async Task The_dialog_honours_the_chosen_track_and_a_skipped_group()
    {
        var (onDisk, link, _) = Trio();
        var vm = new DuplicateResolverViewModel(_library, _library.FindDuplicateGroups());
        var group = Assert.Single(vm.Groups);
        Assert.Equal(onDisk.Id, group.Keeper.Id);          // suggestion is ticked by default

        group.Members.Single(m => m.Track.Id == link.Id).IsKeep = true;
        group.Members.Single(m => m.Track.Id == onDisk.Id).IsKeep = false;
        group.Skip = true;
        Assert.Equal(0, await vm.ApplyAsync());            // skipped: nothing changes
        Assert.Contains(_library.GetAll(), t => t.Id == onDisk.Id);

        group.Skip = false;
        Assert.Equal(1, await vm.ApplyAsync());
        Assert.DoesNotContain(_library.GetAll(), t => t.Id == onDisk.Id);
        Assert.Contains(_library.GetAll(), t => t.Id == link.Id);
    }
}
