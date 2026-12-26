using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullWave.Helpers;
using NullWave.Helpers.Localization;
using NullWave.Models;
using NullWave.Services;
using NullWave.Services.Metadata;
using NullWave.Services.Integration;

namespace NullWave.ViewModels;

/// <summary>One mislabelled album in the preview.</summary>
public sealed class MislabelledGroupViewModel(MislabelledAlbum group)
{
    public MislabelledAlbum Group { get; } = group;
    public string Header => string.Format(LocalizationService.Instance["Swap_Group"], Group.Album, Group.Tracks.Count);
    public string Artist { get; set; } = group.SuggestedArtist;
    public bool Skip { get; set; }
    public IEnumerable<string> Changes =>
        Group.Tracks.Select(t => string.Format(LocalizationService.Instance["Swap_Row"], t.Artist, t.Title));
}

public sealed record CollectionCard(TrackCollection Source, string Name, string Subtitle, Avalonia.CornerRadius Corner);

/// <summary>The Albums page or the Artists page: cards, filtered by the search box.</summary>
public partial class CollectionsViewModel : ObservableObject
{
    private readonly LibraryService _library;
    private readonly MetadataLookup? _lookup;
    private readonly Func<string, System.Threading.Tasks.Task<bool>>? _confirm;
    private readonly Action<CollectionsViewModel, CollectionCard> _open;

    public bool IsAlbums { get; }
    public BulkObservableCollection<CollectionCard> Cards { get; } = new();

    [ObservableProperty] private string _searchQuery = "";
    [ObservableProperty] private bool _isEmpty;
    [ObservableProperty] private string _emptyText = "";
    [ObservableProperty] private string _emptyHint = "";
    public Material.Icons.MaterialIconKind EmptyIcon => IsAlbums ? Material.Icons.MaterialIconKind.Album : Material.Icons.MaterialIconKind.AccountMusic;

    [ObservableProperty] private string _missingText = "";
    [ObservableProperty] private bool _hasMissing;
    public bool HasNotices => HasMissing || HasSwaps;
    /// <summary>New releases of followed artists; null on the Albums page and while the feature is hidden.</summary>
    [ObservableProperty] private ArtistWatchViewModel? _watch;
    [ObservableProperty] private string _swapText = "";
    [ObservableProperty] private bool _hasSwaps;

    /// <summary>Shows the preview; true when the user accepts it.</summary>
    public Func<IReadOnlyList<MislabelledGroupViewModel>, System.Threading.Tasks.Task<bool>>? Review { get; set; }
    public Action? TracksChanged { get; set; }

    [RelayCommand]
    private async System.Threading.Tasks.Task ReviewSwaps()
    {
        var groups = SwappedTags.Find(Music()).Select(g => new MislabelledGroupViewModel(g)).ToList();
        if (groups.Count == 0 || Review == null || !await Review(groups)) return;
        var fixedCount = groups.Where(g => !g.Skip).Sum(g => _library.FixMislabelledAlbum(g.Group, g.Artist));
        ToastService.Instance.Show(string.Format(LocalizationService.Instance["Swap_Done"], fixedCount), ToastType.Success);
        TracksChanged?.Invoke();
        Refresh();
    }

    public CollectionsViewModel(bool albums, LibraryService library,
        Action<CollectionsViewModel, CollectionCard> open,
        MetadataLookup? lookup = null, Func<string, System.Threading.Tasks.Task<bool>>? confirm = null)
    {
        _lookup = lookup;
        _confirm = confirm;
        IsAlbums = albums;
        _library = library;
        _open = open;
    }

    [ObservableProperty] private SortField _currentSort = SortField.Name;
    [ObservableProperty] private bool _sortAscending = true;

    partial void OnSearchQueryChanged(string value) => Refresh();
    partial void OnCurrentSortChanged(SortField value)
    {
        SortAscending = value == SortField.Name; // names A to Z, counts biggest first
        Refresh();
    }

    [RelayCommand]
    private void ToggleSortDirection()
    {
        SortAscending = !SortAscending;
        Refresh();
    }

    // The groups come sorted by name, and both sorts keep that order between equal counts. The card without a name stays last.
    private IEnumerable<TrackCollection> Sorted(List<TrackCollection> groups)
    {
        var named = groups.Where(g => g.Key.Length > 0);
        var sorted = (CurrentSort, SortAscending) switch
        {
            (SortField.TrackCount, true) => named.OrderBy(g => g.Count),
            (SortField.TrackCount, false) => named.OrderByDescending(g => g.Count),
            (_, false) => named.Reverse(),
            _ => named
        };
        return sorted.Concat(groups.Where(g => g.Key.Length == 0));
    }

    [RelayCommand] private void Open(CollectionCard card) => _open(this, card);

    /// <summary>Builds the album or artist cards again from the library.</summary>
    public void Refresh()
    {
        var music = Music();
        var groups = Sorted(IsAlbums ? TrackCollections.Albums(music) : TrackCollections.Artists(music));

        var query = SearchQuery?.Trim() ?? "";
        if (query.StartsWith("ai:", StringComparison.OrdinalIgnoreCase)) query = ""; // AI search, as on playlists
        var cards = groups.Select(Card)
            .Where(c => query.Length == 0
                || c.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase)
                || c.Source.Artist.Contains(query, StringComparison.CurrentCultureIgnoreCase))
            .ToList();
        if (!cards.SequenceEqual(Cards)) Cards.ReplaceAll(cards); // rebuilding every card stalls the window
        IsEmpty = cards.Count == 0;
        EmptyText = query.Length == 0
            ? LocalizationService.Instance["Collections_Empty"]
            : string.Format(LocalizationService.Instance["Collections_NoMatch"], query);
        EmptyHint = LocalizationService.Instance[
            query.Length > 0 ? "Collections_NoMatch_Hint" : IsAlbums ? "Collections_Empty_Albums" : "Collections_Empty_Artists"];

        var missing = IsAlbums ? music.Count(t => string.IsNullOrWhiteSpace(t.Album)) : 0;
        HasMissing = missing > 0;
        MissingText = string.Format(LocalizationService.Instance["Collections_Missing"], missing);

        var swapped = SwappedTags.Find(music).Sum(g => g.Tracks.Count);
        HasSwaps = swapped > 0;
        SwapText = string.Format(LocalizationService.Instance["Swap_Found"], swapped);
        OnPropertyChanged(nameof(HasNotices));
    }

    private List<Track> Music() =>
        _library.GetAll().Where(t => t.MediaType is not (MediaType.Radio or MediaType.Audiobook)).ToList();

    /// <summary>First the files' own tags (exact, offline), then the metadata sources, shown before anything is saved.</summary>
    [RelayCommand]
    private async System.Threading.Tasks.Task FindAlbums()
    {
        try
        {
            var loc = LocalizationService.Instance;
            var missing = Music().Where(t => string.IsNullOrWhiteSpace(t.Album)).ToList();

            var tagged = await System.Threading.Tasks.Task.Run(() =>
            {
                var reader = new LocalMetadataFetcher();
                return missing.Where(t => System.IO.File.Exists(t.FilePath))
                    .Select(t => (Track: t, Album: reader.FetchAlbumAndTrackNumber(t.FilePath!).Album))
                    .Where(x => x.Album != null).Select(x => (x.Track, x.Album!)).ToList();
            });
            var fromFiles = _library.SetMissingAlbums(tagged);
            Refresh();

            var found = new List<(Track Track, string Album)>();
            var mislabelled = SwappedTags.Find(Music()).SelectMany(g => g.Tracks).ToHashSet();
            var rest = missing.Where(t => string.IsNullOrWhiteSpace(t.Album) && !mislabelled.Contains(t)).ToList();
            for (var i = 0; _lookup != null && i < rest.Count; i++)
            {
                MissingText = string.Format(loc["Collections_Searching"], i + 1, rest.Count);
                if (await _lookup.FindAlbumAsync(rest[i].Title, rest[i].Artist) is { } album) found.Add((rest[i], album));
                await System.Threading.Tasks.Task.Delay(150); // the free sources limit how often they are asked
            }

            var saved = 0;
            if (found.Count > 0 && _confirm != null)
            {
                var sample = string.Join("\n", found.Take(8).Select(f => $"{f.Track.Artist} - {f.Track.Title}  →  {f.Album}"));
                if (await _confirm(string.Format(loc["Collections_Confirm"], found.Count) + "\n\n" + sample))
                    saved = _library.SetMissingAlbums(found);
            }
            ToastService.Instance.Show(string.Format(loc["Collections_Result"], fromFiles + saved), ToastType.Info);
        }
        catch (Exception ex)
        {
            Serilog.Log.Warning(ex, "[{Source}] Finding albums failed", nameof(CollectionsViewModel));
        }
        finally
        {
            Refresh();
        }
    }

    private CollectionCard Card(TrackCollection c)
    {
        var loc = LocalizationService.Instance;
        var count = loc.TrackCount(c.Count);
        var name = c.Key.Length > 0 ? c.Name : loc["Collections_UnknownArtist"];
        return new CollectionCard(c, name, IsAlbums && c.Artist.Length > 0 ? $"{c.Artist} · {count}" : count,
            new Avalonia.CornerRadius(IsAlbums ? 8 : 100));
    }
}
