using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using NullWave.Models;
using NullWave.Services;
using NullWave.ViewModels;
using NullWave.Views.Controls;
using Xunit;

namespace NullWave.Tests;

/// <summary>Changing the order of rows: songs in a playlist, rows in a sidebar box, and the scrolling while dragging.</summary>
[Collection("Database")]
public sealed class RowOrderTests : IDisposable
{
    private readonly DatabaseService _db;
    private readonly LibraryService _library;

    public RowOrderTests()
    {
        _db = new DatabaseService();
        _library = new LibraryService(_db, null, null, startBackgroundWork: false);
    }

    public void Dispose()
    {
        _library.Dispose();
        _db.Dispose();
    }

    [Theory]
    [InlineData("a", "c", true, "bcade")]    // down
    [InlineData("e", "b", false, "aebcd")]   // up
    [InlineData("db", "e", true, "acebd")]   // several keep their own order
    [InlineData("a", "b", false, null)]      // already there
    [InlineData("ab", "a", true, null)]      // onto itself
    public void Songs_dropped_on_a_playlist_row_land_next_to_it(string moved, string target, bool below, string? expected)
    {
        var playlists = new PlaylistService(_db, _library);
        var list = playlists.Create($"order-{Guid.NewGuid():N}");
        foreach (var name in "abcde") playlists.AddTrack(list.Id, new Track { Title = name.ToString() });
        Track Find(char name) => list.Tracks.First(t => t.Title == name.ToString());

        var changed = playlists.MoveTracks(list.Id, moved.Select(Find).ToList(), Find(target[0]), below);

        Assert.Equal(expected != null, changed);
        Assert.Equal(expected ?? "abcde", string.Concat(list.Tracks.Select(t => t.Title)));
    }

    [Fact]
    public void Sidebar_rows_follow_the_saved_order_and_unknown_ones_come_last()
    {
        var rows = new ObservableCollection<string> { "one", "two", "three", "four" };

        SidebarRows.Sort(rows, ["three", "gone", "one"]);
        Assert.Equal(["three", "one", "two", "four"], rows);

        SidebarRows.Sort(rows, null); // nothing saved: left alone
        Assert.Equal(["three", "one", "two", "four"], rows);
    }

    [Fact]
    public void Dragging_scrolls_only_near_an_edge()
    {
        Assert.Equal(0, RowDrag.ScrollSpeed(300, 600));
        Assert.True(RowDrag.ScrollSpeed(5, 600) < RowDrag.ScrollSpeed(30, 600)); // up, faster at the edge
        Assert.True(RowDrag.ScrollSpeed(30, 600) < 0 && RowDrag.ScrollSpeed(590, 600) > 0);
        Assert.Equal(0, RowDrag.ScrollSpeed(10, 0));
    }
}
