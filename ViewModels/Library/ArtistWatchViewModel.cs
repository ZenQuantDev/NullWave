using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullWave.Models;
using NullWave.Plugins.Contracts;
using NullWave.Services;

namespace NullWave.ViewModels;

/// <summary>A new release in the card on the Artists page.</summary>
public sealed partial class ReleaseRow(SeenReleaseRecord release) : ObservableObject
{
    public string Id => release.ReleaseId;
    public string Title => release.Title;
    public string Artist => release.Artist;
    public string? CoverUrl => release.CoverUrl;
    /// <summary>"Artist · Album · 3 Mar".</summary>
    public string Line => string.Join(" · ", release.Artist, LocalizationService.Instance["Artist_Kind_" + release.Kind], release.Day.ToString("d MMM", CultureInfo.CurrentCulture));
    /// <summary>The cover, once it is saved locally.</summary>
    [ObservableProperty] private string? _cover;
}

/// <summary>"Tell me about new songs" on an artist's page, and the card with what was found on the Artists page.</summary>
/// <param name="pick">Shows the artists that were found; the chosen one, or null.</param>
/// <param name="search">Opens the online search with a text; the action runs when something was added.</param>
/// <param name="cover">Saves a picture (address, key) and gives its file.</param>
public sealed partial class ArtistWatchViewModel(ArtistWatchService watch, Func<ArtistPickViewModel, Task<ArtistHit?>> pick, Action<string, Action> search,
    Action<string, ToastType> tell, Func<string, string, Task<string?>> cover) : ObservableObject
{
    public ObservableCollection<ReleaseRow> New { get; } = [];
    public bool HasNew => New.Count > 0;
    public bool IsFollowing => _key.Length > 0 && watch.IsFollowing(_key);
    public string ButtonText => LocalizationService.Instance[IsFollowing ? "Artist_Watching" : "Artist_Watch"];
    public string ButtonTip => LocalizationService.Instance[IsFollowing ? "Artist_Watch_Stop" : "Artist_Watch_Tip"];
    private string _key = "", _name = "";

    /// <summary>The artist whose page is open.</summary>
    public void Show(string artistKey, string name)
    {
        (_key, _name) = (artistKey, name);
        ButtonChanged();
    }

    private void ButtonChanged()
    {
        OnPropertyChanged(nameof(IsFollowing));
        OnPropertyChanged(nameof(ButtonText));
        OnPropertyChanged(nameof(ButtonTip));
    }

    /// <summary>Reads the releases again.</summary>
    public void Refresh()
    {
        New.Clear();
        foreach (var release in watch.New())
        {
            var row = new ReleaseRow(release);
            New.Add(row);
            if (row.CoverUrl is { } url) _ = LoadCoverAsync(row, url);
        }
        OnPropertyChanged(nameof(HasNew));
        ButtonChanged();
    }

    private async Task LoadCoverAsync(ReleaseRow row, string url) => row.Cover = await cover(url, "release-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(row.Id)))); // the id comes from a plugin and must not become a path

    [RelayCommand]
    private async Task Toggle()
    {
        var l = LocalizationService.Instance;
        var (key, name) = (_key, _name); // another page can be open when the answer comes
        if (key.Length == 0) return;
        if (watch.IsFollowing(key)) watch.Unfollow(key);
        else if (!watch.HasSource) tell(l["Artist_Watch_NoSource"], ToastType.Warning);
        else if (watch.IsFull) tell(l["Artist_Watch_Full"], ToastType.Warning);
        else if (await pick(new ArtistPickViewModel(name, watch.FindAsync)) is { } hit && watch.Follow(key, hit)) tell(string.Format(l["Artist_Watch_Done"], hit.Name), ToastType.Success);
        ButtonChanged();
    }

    [RelayCommand] private void Open(ReleaseRow row) => search($"{row.Artist} {row.Title}", () => Set(row, ReleaseState.Added));
    [RelayCommand] private void Hide(ReleaseRow row) => Set(row, ReleaseState.Dismissed);

    private void Set(ReleaseRow row, ReleaseState state)
    {
        watch.SetState(row.Id, state);
        New.Remove(row);
        OnPropertyChanged(nameof(HasNew));
    }
}

/// <summary>"Which one do you mean?": the artists a source found by name.</summary>
public sealed partial class ArtistPickViewModel(string name, Func<string, CancellationToken, Task<IReadOnlyList<ArtistHit>?>> find) : ObservableObject
{
    public string Name => name;
    public ObservableCollection<ArtistHit> Artists { get; } = [];
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string? _status;
    [ObservableProperty] private bool _canRetry;
    private CancellationToken _closed;

    public async Task StartAsync(CancellationToken ct)
    {
        _closed = ct;
        (IsBusy, CanRetry, Status) = (true, false, null);
        try
        {
            var found = await find(name, ct);
            foreach (var artist in found ?? []) Artists.Add(artist);
            CanRetry = found == null;
            if (Artists.Count == 0) Status = LocalizationService.Instance[found == null ? "Artist_Watch_Failed" : "Artist_Watch_Nobody"];
        }
        catch (OperationCanceledException) { } // the dialog was closed
        finally { IsBusy = false; }
    }

    [RelayCommand] private Task Retry() => StartAsync(_closed);
}
