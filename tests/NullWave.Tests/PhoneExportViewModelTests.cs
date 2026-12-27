using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using NullWave.ViewModels.Dialogs;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")]
public sealed class PhoneExportViewModelTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("nw-phonevm-").FullName;
    private readonly DatabaseService _db = new();
    private readonly LibraryService _library;
    private readonly PlaylistService _playlists;
    private readonly PreferencesService _prefs;
    private readonly ExportService _export = new();
    private readonly PhoneFolderSync _sync;
    private readonly bool _shown = DevMode.ShowFutureFeatures;

    public PhoneExportViewModelTests()
    {
        DevMode.ShowFutureFeatures = true;
        foreach (var track in _db.LoadAll()) _db.Delete(track.Id);
        _library = new LibraryService(_db, null, null, startBackgroundWork: false);
        _playlists = new PlaylistService(_db, _library);
        _prefs = new PreferencesService(Path.Combine(_dir, "prefs.json"));
        _sync = new PhoneFolderSync(_library, _playlists, _export, _prefs, _ => { }, onUi: a => a());
        foreach (var name in new[] { "One", "Two" })
        {
            var file = Path.Combine(_dir, name + ".mp3");
            File.WriteAllText(file, name);
            _library.Add(new Track { Title = name, Artist = name == "One" ? "Queen" : "ABBA", FilePath = file });
        }
    }

    public void Dispose()
    {
        DevMode.ShowFutureFeatures = _shown;
        _sync.Dispose();
        _library.Dispose();
        foreach (var track in _db.LoadAll()) _db.Delete(track.Id);
        _db.Dispose();
        try { Directory.Delete(_dir, true); } catch { }
    }

    private PhoneExportViewModel Dialog(PhoneFolderSync? sync) => new(_library.GetAll(), _playlists.GetAll(), _export, _prefs, sync);

    [Fact]
    public void The_dialog_opens_with_what_was_chosen()
    {
        _prefs.Update(p => (p.PhoneFolderAuto, p.PhoneFolderPath, p.PhoneFolderMode, p.PhoneFolderChosen, p.PhoneFolderAlbums) =
            (true, _dir, "artists", [TrackCollections.ArtistKey(new Track { Artist = "Queen" })], true));
        var vm = Dialog(_sync);
        Assert.True(vm.Auto && vm.IsArtists && vm.AlbumFolders);
        Assert.Equal(_dir, vm.Folder);
        Assert.Equal("One", Assert.Single(vm.Chosen).Title);

        vm.Auto = false; // counts at once
        Assert.False(_prefs.Current.PhoneFolderAuto);
        Assert.False(Dialog(_sync).IsArtists);
    }

    [Fact]
    public async Task Saving_again_keeps_choices_whose_files_are_out_of_reach()
    {
        string Key(string artist) => TrackCollections.ArtistKey(new Track { Artist = artist });
        var folder = Path.Combine(_dir, "out");
        _prefs.Update(p => (p.PhoneFolderAuto, p.PhoneFolderPath, p.PhoneFolderMode, p.PhoneFolderChosen) =
            (true, folder, "artists", [Key("Queen"), Key("ABBA")]));
        File.Delete(Path.Combine(_dir, "Two.mp3")); // ABBA's drive is not there

        var vm = new PhoneExportViewModel(_library.GetAll(), _playlists.GetAll(), _export, _prefs, _sync) { OpenFolder = _ => { } };
        await vm.StartCommand.ExecuteAsync(null);

        Assert.Equal([Key("ABBA"), Key("Queen")], _prefs.Current.PhoneFolderChosen.Order());
    }

    [Fact]
    public void Hidden_the_dialog_is_the_old_one()
    {
        _prefs.Update(p => (p.PhoneFolderAuto, p.PhoneFolderPath, p.PhoneFolderMode) = (true, _dir, "artists"));
        DevMode.ShowFutureFeatures = false;
        var vm = Dialog(_sync);
        Assert.False(vm.CanAuto || vm.Auto);
        Assert.True(vm.IsAll);
        DevMode.ShowFutureFeatures = true;
        Assert.False(Dialog(null).CanAuto);
    }

    [Theory]
    [InlineData("inbox", true)]
    [InlineData("inbox/phone", true)]
    [InlineData("inbox2", false)]
    [InlineData("music/phone", true)]
    [InlineData("phone", false)]
    public void A_folder_that_is_read_into_the_library_is_refused(string folder, bool refused)
    {
        var prefs = new Preferences { InboxFolder = Path.Combine(_dir, "inbox") + Path.DirectorySeparatorChar, DownloadDirectory = Directory.CreateDirectory(Path.Combine(_dir, "music")).FullName };
        Assert.Equal(refused, PhoneExportViewModel.IsReadBack(Path.Combine(_dir, folder), prefs));
    }
}
