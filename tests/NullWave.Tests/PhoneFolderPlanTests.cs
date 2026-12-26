using System;
using System.Collections.Generic;
using System.Linq;
using NullWave.Models;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public sealed class PhoneFolderPlanTests
{
    private readonly Dictionary<string, string> _paths = [];
    private readonly Dictionary<string, PhoneCopy> _copies = [];
    private readonly Dictionary<string, (long, long)?> _files = [];

    private Track Song(string title) { var t = new Track { Title = title, Artist = "A" }; t.FilePath = t.Id + ".mp3"; _files[t.FilePath] = (100, 50_000); return t; }

    private Track Copied(string title)
    {
        var t = Song(title);
        _paths[t.Id.ToString()] = "A/" + title + ".mp3";
        _files["A/" + title + ".mp3"] = (110, 60_000);
        _copies[t.Id.ToString()] = new PhoneCopy(100, 50_000, PhoneFolderPlan.TagText(t, false), 110, 60_000);
        return t;
    }

    private PhoneFolderPlan Make(params Track[] wanted) => PhoneFolderPlan.Make(wanted, _paths, _copies, f => _files.GetValueOrDefault(f), albumFolders: false);

    [Fact]
    public void A_new_song_is_copied_and_an_unchanged_one_is_left()
    {
        var (old, fresh) = (Copied("Old"), Song("New"));
        var plan = Make(old, fresh);
        Assert.Equal([fresh], plan.Copy);
        Assert.Empty(plan.Refresh);
        Assert.Empty(plan.Remove);
    }

    [Fact]
    public void A_changed_title_or_source_file_refreshes_the_copy()
    {
        Track[] songs = [Copied("Title"), Copied("Size"), Copied("Time"), Copied("Rounded")];
        songs[0].Title = "Other";
        _files[songs[1].FilePath!] = (101, 50_000);
        _files[songs[2].FilePath!] = (100, 53_000);
        _files[songs[3].FilePath!] = (100, 51_900); // FAT rounds times to 2 s
        Assert.Equal(songs[..3], Make(songs).Refresh);
    }

    [Theory]
    [InlineData(3_600_000)]
    [InlineData(-3_600_000)]
    [InlineData(3_601_500)]
    public void After_the_clock_change_the_files_of_a_FAT_stick_are_still_the_same(int shift)
    {
        var (renamed, gone, same) = (Copied("Renamed"), Copied("Gone"), Copied("Same"));
        foreach (var file in _files.Keys.ToList()) _files[file] = (_files[file]!.Value.Item1, _files[file]!.Value.Item2 + shift);
        renamed.Title = "Other";
        var plan = Make(renamed, same);
        Assert.Equal([renamed], plan.Refresh);
        Assert.Equal([gone.Id.ToString()], plan.Remove);
    }

    [Fact]
    public void A_copy_the_user_changed_is_neither_refreshed_nor_removed()
    {
        var (edited, gone) = (Copied("Edited"), Copied("Gone"));
        edited.Title = "Other";
        _files["A/Edited.mp3"] = (111, 60_000);
        _files["A/Gone.mp3"] = (110, 90_000);
        var plan = Make(edited, Copied("Same"));
        Assert.Empty(plan.Refresh);
        Assert.Empty(plan.Remove);
        Assert.NotNull(gone);
    }

    [Fact]
    public void A_copy_that_disappeared_is_made_again()
    {
        var t = Copied("Lost");
        _files["A/Lost.mp3"] = null;
        Assert.Equal([t], Make(t).Copy);
    }

    [Theory]
    [InlineData(30, 10, false)]
    [InlineData(30, 11, true)]
    [InlineData(8, 4, false)]
    [InlineData(8, 5, true)]
    public void Many_songs_to_remove_are_asked_about(int copied, int gone, bool ask)
    {
        var songs = Enumerable.Range(0, copied).Select(i => Copied("S" + i)).ToArray();
        var plan = Make(songs[gone..]);
        Assert.Equal(songs[..gone].Select(t => t.Id.ToString()), plan.Remove);
        Assert.Equal(ask, plan.AskBeforeRemoving);
    }

    [Fact]
    public void All_copies_at_once_are_asked_about_even_when_they_are_few()
    {
        for (var i = 0; i < 8; i++) Copied("S" + i);
        var plan = Make(Song("From another library"));
        Assert.Equal(8, plan.Remove.Count);
        Assert.True(plan.AskBeforeRemoving);
    }

    [Fact]
    public void An_empty_library_removes_nothing()
    {
        Copied("One");
        var plan = Make();
        Assert.Empty(plan.Copy);
        Assert.Empty(plan.Refresh);
        Assert.Empty(plan.Remove);
    }

    [Fact]
    public void A_copy_without_saved_facts_is_never_touched()
    {
        var (kept, gone) = (Copied("Kept"), Copied("Gone"));
        _copies.Clear();
        kept.Title = "Other";
        var plan = Make(kept);
        Assert.Empty(plan.Refresh);
        Assert.Empty(plan.Remove);
        Assert.NotNull(gone);
    }

    [Fact]
    public void A_song_whose_file_cannot_be_reached_keeps_its_copy()
    {
        var t = Copied("On the network drive");
        _files[t.FilePath!] = null;
        t.Title = "Other";
        var never = Song("Never copied");
        _files[never.FilePath!] = null;
        var plan = Make(t, never);
        Assert.Empty(plan.Copy);
        Assert.Empty(plan.Refresh);
        Assert.Empty(plan.Remove);
    }

    [Fact]
    public void Lists_are_not_songs()
    {
        var t = Copied("One");
        _paths["playlist:Mix"] = "Mix.m3u8";
        _copies["playlist:Mix"] = new PhoneCopy(0, 0, "", 5, 5);
        Assert.Empty(Make(t).Remove);
    }
}
