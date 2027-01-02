using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Threading;
using NullWave.Models;
using NullWave.Services;
using NullWave.ViewModels;
using NullWave.Views.Controls;
using Xunit;

namespace NullWave.Tests;

// Every added or downloaded song opened the detail panel again: the list puts its selection back after each change.
[Collection("Database")]
public sealed class DetailPanelSelectionTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("nw-detail-").FullName;
    private readonly PreferencesService _prefs;
    private readonly DatabaseService _db;
    private readonly LibraryService _library;
    private readonly MainViewModel _main = (MainViewModel)RuntimeHelpers.GetUninitializedObject(typeof(MainViewModel)); // the whole app is not needed

    public DetailPanelSelectionTests()
    {
        _prefs = new PreferencesService(Path.Combine(_dir, "prefs.json"));
        _db = new DatabaseService(_prefs);
        foreach (var t in _db.LoadAll()) _db.Delete(t.Id);
        _library = new LibraryService(_db, null, _prefs, startBackgroundWork: false);
    }

    public void Dispose()
    {
        foreach (var t in _db.LoadAll()) _db.Delete(t.Id);
        _library.Dispose();
        _db.Dispose();
        _prefs.Dispose();
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }

    private void Give(string property, object value) => typeof(MainViewModel).GetProperty(property)!.SetValue(_main, value);

    private static Track Song(string title) => new() { Title = title, Artist = "a", MediaType = MediaType.Radio }; // radio: no artist lookup

    private (Window Window, KeptList List) Show(Control page)
    {
        var window = new Window { Width = 1000, Height = 700, DataContext = _main, Content = page };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (window, page.FindControl<KeptList>("TrackList")!);
    }

    [Fact]
    public Task Only_the_users_own_choice_opens_the_panel() => SettingsViewBindingTests.Session.Dispatch(async () =>
    {
        Give("Detail", new TrackDetailViewModel(_library, null!, null!, _prefs));
        var page = new LibraryViewModel(_library, null!, _prefs, null!) { MediaTypeFilter = MediaType.Radio };
        var (window, list) = Show(new TrackListView { DataContext = page });

        async Task Add(string title)
        {
            _library.Add(Song(title));
            page.Refresh();
            for (var i = 0; i < 300 && page.Tracks.All(t => t.Title != title); i++) { await Task.Delay(10); Dispatcher.UIThread.RunJobs(); }
            Dispatcher.UIThread.RunJobs();
            Assert.Contains(page.Tracks, t => t.Title == title);
        }

        await Add("one");
        Assert.False(_main.Detail.IsOpen, "opened by the first song");

        list.SelectedItem = page.Tracks[0];
        Assert.True(_main.Detail.IsOpen, "a click did not open it");

        _main.Detail.IsOpen = false;
        await Add("two");
        Assert.False(_main.Detail.IsOpen, "opened by a new song");
        Assert.Equal("one", page.SelectedTrack?.Title); // the selection is kept

        list.SelectedItem = page.Tracks.Single(t => t.Title == "two");
        Assert.True(_main.Detail.IsOpen, "a later click did not open it");
        window.Close();
        return true; // without a result the session would not wait for the end
    }, CancellationToken.None);

    [Fact]
    public Task A_playlist_that_changes_does_not_open_the_panel() => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        Give("Detail", new TrackDetailViewModel(_library, null!, null!, _prefs));
        var page = new PlaylistViewModel(new PlaylistService(_db, _library), new SmartPlaylistService(_library, TimeProvider.System));
        Give("Playlist", page);
        page.TrackDetailRequested += _main.Detail.OpenFor;
        var playlist = new Playlist { Name = "p", Tracks = [Song("one"), Song("two")] };
        var (window, list) = Show(new PlaylistsView { DataContext = _main });
        page.SelectedPlaylist = playlist;
        Dispatcher.UIThread.RunJobs();
        list.SelectedIndex = 0;
        Assert.True(_main.Detail.IsOpen, "a click did not open it");

        _main.Detail.IsOpen = false;
        playlist.Tracks.Add(Song("three"));
        page.RefreshFilteredTracks();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(3, page.FilteredTracks.Count);
        Assert.False(_main.Detail.IsOpen, "opened by a new song");
        window.Close();
    }, CancellationToken.None);
}
