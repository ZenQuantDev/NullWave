using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NullWave.Models;
using NullWave.Services;
using NullWave.Services.Security;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")]
public sealed class UndoTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("nw-undo-").FullName;
    private readonly DatabaseService _db = new();
    private readonly LibraryService _library;
    private readonly PlaylistService _playlists;

    public UndoTests()
    {
        foreach (var track in _db.LoadAll()) _db.Delete(track.Id);
        _library = new LibraryService(_db, null, null, startBackgroundWork: false);
        _playlists = new PlaylistService(_db, _library);
        foreach (var playlist in _playlists.GetAll().ToList()) _playlists.Remove(playlist.Id);
        _library.TrackRemovedFromLibrary += (_, id) => _playlists.ApplyLibraryChanges([(id, null)]); // as MainViewModel does
    }

    public void Dispose()
    {
        foreach (var playlist in _playlists.GetAll().ToList()) _playlists.Remove(playlist.Id);
        foreach (var folder in _playlists.GetAllFolders().ToList()) _playlists.RemoveFolder(folder.Id);
        foreach (var track in _library.GetAll().ToList()) _library.Remove(track.Id);
        _library.Dispose();
        _db.Dispose();
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }

    private Track Add(string title)
    {
        var track = new Track { Title = title, Artist = "A", Url = $"https://example.com/{title}" };
        Assert.True(_library.Add(track));
        return track;
    }

    [Fact]
    public void A_song_put_back_before_its_playlist_is_in_it_again()
    {
        Track[] songs = [Add("a"), Add("b"), Add("c")];
        var list = _playlists.CreateFrom("P", songs);
        var places = _playlists.GetPlaces(songs[1].Id);
        _library.Remove(songs[1].Id);
        _playlists.Remove(list.Id);

        _library.Restore(songs[1]);
        _playlists.RestoreTracks([(songs[1], places)]);
        _playlists.Restore(list);

        Assert.Equal(songs, _playlists.GetById(list.Id)!.Tracks);
    }

    [Fact]
    public void A_playlist_put_back_does_not_list_a_song_removed_meanwhile()
    {
        Track[] songs = [Add("a"), Add("b"), Add("c")];
        var list = _playlists.CreateFrom("P", songs);
        _playlists.Remove(list.Id);
        _library.Remove(songs[1].Id);
        _playlists.Restore(list);
        Assert.Equal([songs[0], songs[2]], _playlists.GetById(list.Id)!.Tracks);
    }

    [Fact]
    public void A_playlist_put_back_after_its_folder_was_deleted_shows_in_the_sidebar()
    {
        var folder = _playlists.CreateFolder("F");
        var list = _playlists.Create("In a folder", null, folder.Id);
        _playlists.Remove(list.Id);
        _playlists.RemoveFolder(folder.Id);
        _playlists.Restore(list);

        using var prefs = new PreferencesService(Path.Combine(_dir, "prefs.json"));
        prefs.Update(p => p.AutoSuggestPinEnabled = false);
        var nav = new NullWave.ViewModels.NavigationViewModel(prefs, _playlists, new SmartPlaylistService(_library, TimeProvider.System),
            () => null!, () => null!, () => null!, () => null!, () => null!, () => null!, () => null!, _ => { }, _ => { });
        nav.RefreshPlaylistLists();
        Assert.Contains(list, nav.UnpinnedPlaylists);
    }

    [Fact]
    public void A_name_that_differs_only_by_a_space_is_taken() // the next start would merge the two
    {
        _playlists.CreateFrom("Mix", [Add("a")]);
        _playlists.CreateFrom(_playlists.FreeName("Mix "), [Add("b")]);
        Assert.Equal(2, new PlaylistService(_db, _library).GetAll().Count);
    }

    [Fact]
    public Task What_Undo_answers_is_shown() => SettingsViewBindingTests.Session.Dispatch(async () =>
    {
        var toasts = ToastService.Instance;
        toasts.ResetForTests();
        toasts.Show("Removed", ToastType.Warning, 6000, actionText: "Undo", scope: "undo-test",
            actionCallback: () => toasts.Show("Could not be restored", ToastType.Warning, scope: "undo-test"));
        toasts.ActiveToasts.Single(t => t.Scope == "undo-test").ActionCommand!.Execute(null);
        await Task.Delay(600); // the first message has faded out by now
        Assert.Contains("Could not be restored", toasts.ActiveToasts.Select(t => t.Message));
        toasts.ResetForTests();
        return true;
    }, default);

    [Fact]
    public void The_copy_before_a_wipe_is_whole_while_the_library_is_open()
    {
        var data = Directory.CreateDirectory(Path.Combine(_dir, "data")).FullName;
        using var open = new SQLite.SQLiteConnection(Path.Combine(data, "library.db"));
        open.ExecuteScalar<string>("PRAGMA journal_mode=WAL;");
        open.Execute("CREATE TABLE Tracks(Id INTEGER PRIMARY KEY, T TEXT)");
        open.Execute("INSERT INTO Tracks(T) VALUES('still in the write-ahead file')");

        var copy = SecureDeleteService.BackupBeforeWipe(data, Path.Combine(_dir, "documents"))!;

        Assert.Equal(["library.db"], Directory.GetFiles(copy, "library.db*").Select(Path.GetFileName)); // one file, complete by itself
        using var read = new SQLite.SQLiteConnection(Path.Combine(copy, "library.db"));
        Assert.Equal(1, read.ExecuteScalar<int>("SELECT count(*) FROM Tracks"));
    }
}
