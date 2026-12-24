using NullWave.Models;
using NullWave.Services;
using NullWave.ViewModels;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")]
public class PinnedSearchTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"nw-pinsearch-{Guid.NewGuid():N}");
    private readonly DatabaseService _db = new();
    private readonly PreferencesService _prefs;
    private readonly NavigationViewModel _nav;
    private readonly List<string> _ran = new();

    public PinnedSearchTests()
    {
        Directory.CreateDirectory(_root);
        _prefs = new PreferencesService(Path.Combine(_root, "prefs.json"));
        var library = new LibraryService(_db, null, _prefs, startBackgroundWork: false);
        var noCommand = () => (System.Windows.Input.ICommand)new NullWave.Helpers.RelayCommand(() => { });
        _nav = new NavigationViewModel(_prefs, new PlaylistService(_db, library), new SmartPlaylistService(library, TimeProvider.System),
            noCommand, noCommand, noCommand, noCommand, noCommand, noCommand, noCommand, _ => { }, _ => { }, _ran.Add);
    }

    public void Dispose()
    {
        _prefs.Dispose(); // its delayed save would recreate the folder
        _db.Dispose();
        try { Directory.Delete(_root, true); } catch { }
    }

    [Fact]
    public void A_pinned_search_shows_in_the_sidebar_runs_when_clicked_and_goes_when_unpinned()
    {
        _nav.PinSearch("  Is:Favorite ");

        var item = Assert.Single(_nav.Items, i => i.Type == NavItemType.SavedSearch);
        Assert.Equal("Is:Favorite", item.Label);
        Assert.True(_nav.IsSearchPinned("is:favorite"));
        item.Command!.Execute(null);
        Assert.Equal(["Is:Favorite"], _ran);

        _nav.PinSearch("is:favorite"); // same search again: no second row
        Assert.Single(_nav.Items, i => i.Type == NavItemType.SavedSearch);

        _nav.UnpinSearch("IS:FAVORITE");
        Assert.DoesNotContain(_nav.Items, i => i.Type == NavItemType.SavedSearch);
    }

    [Fact]
    public void The_sidebar_holds_six_pins_and_refuses_a_seventh_by_name()
    {
        for (var i = 1; i <= NavigationViewModel.MaxPins; i++) _nav.PinSearch($"search {i}");
        Assert.Equal(6, NavigationViewModel.MaxPins);

        _nav.PinSearch("one too many");

        Assert.Equal(NavigationViewModel.MaxPins, _prefs.Current.PinnedItems.Count);
        Assert.False(_nav.IsSearchPinned("one too many"));
        Assert.True(_nav.IsSearchPinned("search 6"));
    }

    [Fact]
    public void Someone_with_more_pins_than_the_limit_keeps_them_but_cannot_add()
    {
        _prefs.Update(p => { for (var i = 1; i <= 8; i++) p.PinnedItems.Add(new PinnedItemData { Key = $"search:old {i}", Type = NavItemType.SavedSearch, Label = $"old {i}", TargetQuery = $"old {i}" }); });

        _nav.PinSearch("new");
        Assert.Equal(8, _prefs.Current.PinnedItems.Count);

        _nav.UnpinSearch("old 1");
        _nav.UnpinSearch("old 2");
        _nav.UnpinSearch("old 3");
        Assert.Equal(5, _prefs.Current.PinnedItems.Count);
        _nav.PinSearch("new");
        Assert.True(_nav.IsSearchPinned("new"));
    }
}
