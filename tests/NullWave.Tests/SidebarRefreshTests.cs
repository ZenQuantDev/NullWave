using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.IO;
using System.Linq;
using NullWave.Models;
using NullWave.Services;
using NullWave.ViewModels;
using Xunit;

namespace NullWave.Tests;

/// <summary>A sidebar row costs about 10 ms to draw, so a change may only touch the rows it changes.</summary>
[Collection("Database")]
public sealed class SidebarRefreshTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"nw-sidebar-{Guid.NewGuid():N}");
    private readonly DatabaseService _db = new();
    private readonly LibraryService _library;
    private readonly PlaylistService _playlists;
    private readonly PreferencesService _prefs;
    private readonly NavigationViewModel _nav;
    private readonly List<string> _touched = [];

    public SidebarRefreshTests()
    {
        Directory.CreateDirectory(_dir);
        foreach (var track in _db.LoadAll()) _db.Delete(track.Id);
        _library = new LibraryService(_db, null, null, startBackgroundWork: false);
        _playlists = new PlaylistService(_db, _library);
        Clear();
        _prefs = new PreferencesService(Path.Combine(_dir, "prefs.json"));
        _prefs.Update(p => p.AutoSuggestPinEnabled = false);
        for (var i = 0; i < 6; i++) _playlists.CreateFrom($"P{i}", [Song($"S{i}")]);
        _nav = new NavigationViewModel(_prefs, _playlists, new SmartPlaylistService(_library, TimeProvider.System),
            () => null!, () => null!, () => null!, () => null!, () => null!, () => null!, () => null!, _ => { }, _ => { }, _ => { });
        Watch();
    }

    public void Dispose()
    {
        Clear();
        foreach (var track in _library.GetAll().ToList()) _library.Remove(track.Id);
        _prefs.Dispose();
        _library.Dispose();
        _db.Dispose();
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }

    private void Clear()
    {
        foreach (var playlist in _playlists.GetAll().ToList()) _playlists.Remove(playlist.Id);
        foreach (var folder in _playlists.GetAllFolders().ToList()) _playlists.RemoveFolder(folder.Id);
    }

    private Track Song(string title)
    {
        var song = new Track { Title = title, Artist = "A" };
        _library.Add(song);
        return song;
    }

    private void Watch()
    {
        void On(INotifyCollectionChanged rows, string box) => rows.CollectionChanged += (_, e) => _touched.Add($"{box} {e.Action}");
        On(_nav.Items, "nav");
        On(_nav.UnpinnedPlaylists, "free");
        On(_nav.FolderNodes, "folders");
        foreach (var node in _nav.FolderNodes) On(node.Playlists, node.Folder.Name);
    }

    private string Free => string.Join(",", _nav.UnpinnedPlaylists.Select(p => p.Name));

    [Fact]
    public void Nothing_changed_touches_no_row()
    {
        _nav.PinPlaylist(_playlists.GetAll()[0].Id, "P0");
        _touched.Clear();
        _nav.Rebuild();
        Assert.Empty(_touched);
    }

    [Fact]
    public void A_new_playlist_adds_one_row()
    {
        _playlists.Create("New");
        _nav.Rebuild();
        Assert.Equal(["free Add"], _touched);
        Assert.Equal("P0,P1,P2,P3,P4,P5,New", Free);
    }

    [Fact]
    public void A_deleted_playlist_removes_one_row()
    {
        _playlists.Remove(_playlists.GetAll()[2].Id);
        _nav.Rebuild();
        Assert.Equal(["free Remove"], _touched);
        Assert.Equal("P0,P1,P3,P4,P5", Free);
    }

    [Fact]
    public void Pinning_moves_one_row_and_unpinning_puts_it_back_in_its_place()
    {
        var list = _playlists.GetAll()[1];
        _nav.PinPlaylist(list.Id, list.Name);
        Assert.Equal(["nav Add", "free Remove"], _touched);
        Assert.Equal("P0,P2,P3,P4,P5", Free);
        _nav.UnpinPlaylist(list.Id);
        Assert.Equal("P0,P1,P2,P3,P4,P5", Free);
        Assert.DoesNotContain(_nav.Items, i => i.Type == NavItemType.PinnedPlaylist);
    }

    [Fact]
    public void A_renamed_playlist_tells_its_row()
    {
        var list = _playlists.GetAll()[0];
        _nav.PinPlaylist(list.Id, list.Name);
        var pin = _nav.Items.Single(i => i.Type == NavItemType.PinnedPlaylist);
        var told = new List<string?>();
        list.PropertyChanged += (_, e) => told.Add(e.PropertyName);
        _playlists.Rename(list.Id, "Null"); // also the Easter egg: another icon
        _nav.Rebuild();
        Assert.Superset(new HashSet<string?> { "Name", "IconKind", "ArtPath" }, told.ToHashSet());
        Assert.Same(pin, _nav.Items.Single(i => i.Type == NavItemType.PinnedPlaylist));
        Assert.Equal("Null", pin.Label);
        Assert.Equal(Material.Icons.MaterialIconKind.CircleOffOutline, pin.IconKind);
    }

    [Fact]
    public void A_cover_that_came_later_shows_on_the_row_that_stays()
    {
        var list = _playlists.GetAll()[0];
        var told = false;
        list.PropertyChanged += (_, e) => told |= e.PropertyName == nameof(Playlist.ArtPath);
        list.Tracks[0].AlbumArtPath = "cover.jpg";
        _nav.RefreshPlaylistLists();
        Assert.True(told);
    }

    [Fact]
    public void The_highlight_stays_and_the_saved_order_counts()
    {
        _nav.SetActivePage("Albums");
        _prefs.Update(p => p.NavOrder = ["Radio", "Albums"]);
        _nav.Rebuild();
        Assert.Equal(["Radio", "Albums"], _nav.Items.Take(2).Select(i => i.Key));
        Assert.Equal("Albums", _nav.Items.Single(i => i.IsActive).Key);
        Assert.DoesNotContain("nav Reset", _touched);
    }

    [Fact]
    public void Smart_lists_and_folders_keep_their_rows_until_their_songs_change()
    {
        var node = _nav.FolderNodes.Single();
        var smart = node.Playlists.ToList();
        Assert.NotEmpty(smart);
        node.IsExpanded = node.Folder.IsExpanded = false;

        _nav.RefreshPlaylistLists();
        Assert.Same(node, _nav.FolderNodes.Single());
        Assert.Equal(smart, node.Playlists);
        Assert.False(node.IsExpanded); // a folded folder does not open by itself
        Assert.Empty(_touched);

        Song("Newest");
        _nav.RefreshPlaylistLists();
        Assert.Contains(node.Playlists, p => p.Tracks.Any(t => t.Title == "Newest"));
    }

    [Fact]
    public void Moving_into_a_folder_touches_only_the_two_boxes()
    {
        var folder = _playlists.CreateFolder("F");
        _nav.RefreshPlaylistLists();
        Assert.Same(folder, _nav.FolderNodes.Single().Folder);
        _touched.Clear();
        Watch();
        _touched.Clear();
        _nav.MovePlaylistToFolder(_playlists.GetAll()[3].Id, folder.Id);
        Assert.Equal(["F Add", "free Remove"], _touched.Distinct().Order());
        Assert.Equal("P3", _nav.FolderNodes.Single().Playlists.Single().Name);
    }

    [Theory]
    [InlineData("abcd", "bcda", 1)] // to the end: one move, not three
    [InlineData("abcd", "dabc", 1)]
    [InlineData("abcd", "ab", 2)]
    [InlineData("abcd", "axbcd", 1)]
    [InlineData("abcd", "dcba", 3)]
    [InlineData("", "ab", 2)]
    [InlineData("ab", "", 2)]
    public void Rows_become_the_wanted_ones_in_few_steps(string from, string to, int steps)
    {
        var rows = new ObservableCollection<string>(from.Select(c => c.ToString()));
        var done = 0;
        rows.CollectionChanged += (_, _) => done++;
        SidebarRows.Sync(rows, to.Select(c => c.ToString()).ToList());
        Assert.Equal(to, string.Concat(rows));
        Assert.True(done <= steps, $"{done} steps");
    }
}
