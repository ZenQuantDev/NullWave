using System;
using System.Collections.Generic;
using System.Linq;
using NullWave.Models;
using NullWave.Services;
using NullWave.ViewModels;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")]
public sealed class PlaylistSelectionTests : IDisposable
{
    private readonly DatabaseService _db = new();
    private readonly LibraryService _library;
    private readonly PlaylistService _playlists;
    private readonly PlaylistViewModel _vm;

    public PlaylistSelectionTests()
    {
        foreach (var t in _db.LoadAll()) _db.Delete(t.Id);
        _library = new LibraryService(_db, null, null, startBackgroundWork: false);
        _playlists = new PlaylistService(_db, _library);
        _vm = new PlaylistViewModel(_playlists, new SmartPlaylistService(_library, TimeProvider.System));
    }

    public void Dispose()
    {
        foreach (var p in _playlists.GetAll().ToList()) _playlists.Remove(p.Id);
        _library.Dispose();
    }

    [Fact]
    public void Deleting_the_open_playlist_says_so_and_Refresh_after_a_deletion_elsewhere_too()
    {
        var first = _playlists.Create("Going");
        var second = _playlists.Create("Gone elsewhere");
        _vm.Refresh();
        var gone = 0;
        _vm.OpenPlaylistGone += () => gone++;

        _vm.SelectById(first.Id);
        _vm.Refresh();
        Assert.Equal(0, gone);
        _vm.RemovePlaylistCommand.Execute(null);
        Assert.Equal(1, gone);

        _vm.SelectById(second.Id);
        _playlists.Remove(second.Id); // as a sync does
        _vm.Refresh();
        Assert.Equal(2, gone);
    }

    [Fact]
    public void One_click_opens_the_playlist_page()
    {
        // The page binds IsVisible to HasActivePlaylist; it must be announced when a playlist is picked.
        var playlist = _playlists.Create("Elec Essentials");
        if (!_vm.Playlists.Contains(playlist)) _vm.Playlists.Add(playlist);
        var changed = new List<string?>();
        _vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        _vm.SelectById(playlist.Id);

        Assert.True(_vm.HasActivePlaylist);
        // Announced AFTER the playlist was set, so the binding reads true.
        var selected = changed.IndexOf(nameof(PlaylistViewModel.SelectedPlaylist));
        Assert.Contains(nameof(PlaylistViewModel.HasActivePlaylist), changed.Skip(selected));
        Assert.Equal("Elec Essentials", _vm.HeaderTitle);
    }

    [Fact]
    public async System.Threading.Tasks.Task An_m3u_import_makes_one_playlist_in_file_order_without_doubles()
    {
        Track a = new() { Title = "A" }, b = new() { Title = "B" };
        M3uImportMatch Match(Track? t) => new(new M3uEntry("x.mp3", false, "x", null, null), t, t == null ? M3uMatchType.NotFound : M3uMatchType.PathMatch);

        await _vm.ImportM3uPlaylistAsync(new M3uImportPreview([Match(b), Match(null), Match(a), Match(b)], 4, 3, 1, null), "From file");

        Assert.Equal([b, a], Assert.Single(_playlists.GetAll(), p => p.Name == "From file").Tracks);
        Assert.Equal("From file", _vm.SelectedPlaylist?.Name);
    }

    [Fact]
    public void Switching_playlist_closes_the_rename_box()
    {
        var a = _playlists.Create("A");
        var b = _playlists.Create("B");
        foreach (var p in new[] { a, b }) if (!_vm.Playlists.Contains(p)) _vm.Playlists.Add(p);
        _vm.SelectById(a.Id);
        _vm.IsRenaming = true;

        _vm.SelectById(b.Id);

        Assert.False(_vm.IsRenaming);
    }

    [Fact]
    public void Active_id_follows_the_shown_playlist_including_smart_ones()
    {
        var playlist = _playlists.Create("Mine");
        if (!_vm.Playlists.Contains(playlist)) _vm.Playlists.Add(playlist);
        _vm.SelectById(playlist.Id);
        Assert.Equal(playlist.Id, _vm.ActivePlaylistId);

        var raised = false;
        _vm.PropertyChanged += (_, e) => raised |= e.PropertyName == nameof(PlaylistViewModel.ActivePlaylistId);
        _vm.CurrentSmartPlaylistId = "smart.most-played";
        Assert.True(raised);
        Assert.Equal(SmartPlaylistIds.ToGuid("smart.most-played"), _vm.ActivePlaylistId);
    }
}
