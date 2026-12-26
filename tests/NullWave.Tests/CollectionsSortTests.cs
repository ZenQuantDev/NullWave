using System;
using System.Linq;
using NullWave.Models;
using NullWave.Services;
using NullWave.ViewModels;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")]
public sealed class CollectionsSortTests : IDisposable
{
    private readonly DatabaseService _db = new();
    private readonly LibraryService _library;

    public CollectionsSortTests()
    {
        foreach (var track in _db.LoadAll()) _db.Delete(track.Id); // left by other tests
        _library = new LibraryService(_db, null, null, startBackgroundWork: false);
    }

    public void Dispose()
    {
        foreach (var id in _library.GetAll().Select(t => t.Id).ToList()) _library.Remove(id);
        _library.Dispose();
        foreach (var track in _db.LoadAll()) _db.Delete(track.Id);
        _db.Dispose();
    }

    private Track Add(string artist, string title)
    {
        var track = new Track { Title = title, Artist = artist, Url = $"https://example.com/{Guid.NewGuid():N}" };
        _library.Add(track);
        return track;
    }

    [Fact]
    public void Cards_sort_by_name_and_by_number_of_songs_with_the_unknown_artist_last()
    {
        Add("Beta", "1"); Add("Alpha", "2"); Add("Beta", "3"); Add("Gamma", "4");
        Add("", "5"); Add("", "6"); Add("", "7");
        var vm = new CollectionsViewModel(false, _library, (_, _) => { });
        string[] Names() => vm.Cards.Select(c => c.Source.Name).ToArray();
        vm.Refresh();
        Assert.Equal(["Alpha", "Beta", "Gamma", ""], Names());

        vm.CurrentSort = SortField.TrackCount;
        Assert.False(vm.SortAscending);
        Assert.Equal(["Beta", "Alpha", "Gamma", ""], Names());

        vm.ToggleSortDirectionCommand.Execute(null);
        Assert.Equal(["Alpha", "Gamma", "Beta", ""], Names());

        vm.CurrentSort = SortField.Name;
        vm.ToggleSortDirectionCommand.Execute(null);
        Assert.Equal(["Gamma", "Beta", "Alpha", ""], Names());
    }

    [Theory]
    [InlineData("Albums")]
    [InlineData("Artists")]
    public void Card_pages_never_get_a_song_sort(string page) =>
        Assert.Equal(SortField.Name, SortFieldCatalog.Clamp(page, SortField.DateAdded));

    [Fact]
    public void A_playlist_made_from_the_queue_keeps_the_order_and_survives_a_reload()
    {
        Track a = Add("A", "a"), b = Add("B", "b"), c = Add("C", "c");
        var folder = Guid.NewGuid();
        var made = new PlaylistService(_db, _library).CreateFrom("From queue", [c, a, b, a], "made by a test", folder);

        var service = new PlaylistService(_db, _library);
        try
        {
            var saved = service.GetById(made.Id)!;
            Assert.Equal([c.Id, a.Id, b.Id], saved.Tracks.Select(t => t.Id));
            Assert.Equal(("made by a test", folder), (saved.Description, saved.FolderId));
        }
        finally { service.Remove(made.Id); }
    }
}
