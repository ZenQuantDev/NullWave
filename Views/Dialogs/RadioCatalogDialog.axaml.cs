using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Plugins.Contracts;
using NullWave.Services;
using NullWave.Services.Plugins;
using NullWave.ViewModels.Dialogs;

namespace NullWave.Views.Dialogs;

public partial class RadioCatalogDialog : Window
{
    private readonly IReadOnlyList<IRadioProvider> _providers = [];
    private readonly Func<RadioStationInfo, IRadioProvider?, bool>? _tryAdd;
    private readonly Func<RadioStationInfo, IRadioProvider?, bool>? _isAlreadyAdded;
    private readonly Action<RadioStationInfo>? _preview;
    private CancellationTokenSource? _searchCts;
    private List<RadioStationRowViewModel> _allRows = new();
    private string? _genre;

    public RadioCatalogDialog()
    {
        InitializeComponent();
        Closed += (_, _) => { _searchCts?.Cancel(); DisposeRows(_allRows); }; // every row, not only the filtered ones on screen
    }

    public RadioCatalogDialog(
        IReadOnlyList<IRadioProvider> providers,
        Func<RadioStationInfo, IRadioProvider?, bool> tryAdd,
        Func<RadioStationInfo, IRadioProvider?, bool> isAlreadyAdded,
        Action<RadioStationInfo>? preview = null) : this()
    {
        _preview = preview;
        _providers = providers;
        _tryAdd = tryAdd;
        _isAlreadyAdded = isAlreadyAdded;
        SourcesText.Text = providers.Count == 0 ? LocalizationService.Instance["Radio_Catalog_NoSources"]
            : string.Format(LocalizationService.Instance["Radio_Catalog_Sources"], string.Join(", ", providers.Select(p => p.Name)));

        _searchCts = new CancellationTokenSource(); // typing a search cancels this first load too
        _ = LoadStationsAsync(null, _searchCts.Token);
    }

    private async void OnSearchTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (sender is not TextBox tb) return;

        _searchCts?.Cancel();
        _searchCts = new CancellationTokenSource();
        var token = _searchCts.Token;

        try { await Task.Delay(300, token); } catch (TaskCanceledException) { return; }
        await LoadStationsAsync(tb.Text, token);
    }

    private async Task LoadStationsAsync(string? query, CancellationToken ct = default)
    {
        var featured = string.IsNullOrWhiteSpace(query)
            ? RadioStationCatalog.GetCuratedStations()
                .Select(s => Row(new RadioStationInfo("curated:" + s.Name, s.Name, s.Genre, null, null, s.StreamUrl, null), null))
                .ToList()
            : new List<RadioStationRowViewModel>();

        // The built-in stations need no network: show them while the directory is still answering.
        if (featured.Count > 0 && _allRows.Count == 0) SetStationRows(featured);

        List<RadioStationInfo>?[] answers;
        try
        {
            answers = await Task.WhenAll(_providers.Select(p => ProviderCaller.CallAsync<List<RadioStationInfo>>(p, async t => string.IsNullOrWhiteSpace(query)
                ? await p.GetTopStationsAsync(50, t)
                : await p.SearchStationsAsync(query, 50, t), ct: ct)));
        }
        catch (OperationCanceledException) { DisposeRows(featured); return; }
        if (ct.IsCancellationRequested) { DisposeRows(featured); return; }

        var rows = featured;
        foreach (var (provider, live) in _providers.Zip(answers))
        {
            if (live == null)
                ToastService.Instance.Show(string.Format(LocalizationService.Instance["Toast_Radio_SearchFailed"], provider.Name), ToastType.Error);
            else
                rows.AddRange(live.Select(s => Row(s, provider)));
        }
        SetStationRows(rows);
    }

    private RadioStationRowViewModel Row(RadioStationInfo station, IRadioProvider? provider) =>
        new(station, _isAlreadyAdded?.Invoke(station, provider) ?? false, provider) { ShowSource = _providers.Count > 1 };

    private void SetStationRows(List<RadioStationRowViewModel> rows)
    {
        DisposeRows(_allRows.Except(rows)); // the built-in stations already on screen are used again
        _allRows = rows;
        _genre = null;
        BuildGenreChips();
        BuildCountries();
        ApplyFilters();
    }

    private void BuildCountries()
    {
        var countries = _allRows.Select(r => r.Country).Where(c => !string.IsNullOrWhiteSpace(c)).Select(c => c!)
            .Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.CurrentCultureIgnoreCase).ToList();
        CountryBox.ItemsSource = countries.Prepend(LocalizationService.Instance["Radio_Catalog_AnyCountry"]).ToList();
        CountryBox.SelectedIndex = 0;
        CountryBox.IsVisible = countries.Count > 1;
    }

    private void OnCountryChanged(object? sender, SelectionChangedEventArgs e) => ApplyFilters();

    private void ApplyFilters()
    {
        var country = CountryBox.SelectedIndex > 0 ? CountryBox.SelectedItem as string : null;
        StationList.ItemsSource = _allRows
            .Where(r => _genre == null || r.Genre?.Contains(_genre, StringComparison.OrdinalIgnoreCase) == true)
            .Where(r => country == null || string.Equals(r.Country, country, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    /// <summary>Up to six most common first genres ("rock, indie" counts as rock), as toggle chips.</summary>
    private void BuildGenreChips()
    {
        var top = _allRows.Select(r => r.Genre?.Split([',', ';', '/'])[0].Trim().ToLowerInvariant())
            .Where(g => !string.IsNullOrEmpty(g)).GroupBy(g => g!).OrderByDescending(g => g.Count()).Take(6).Select(g => g.Key);
        var chips = top.Select(g =>
        {
            var chip = new Button { Content = g, Tag = g, Classes = { "chip" }, Margin = new Avalonia.Thickness(0, 0, 6, 6) };
            chip.Click += (_, _) => OnGenreChip(g!);
            return chip;
        }).ToList();
        GenreChips.ItemsSource = chips;
        GenreChips.IsVisible = chips.Count > 0;
    }

    /// <summary>One genre at a time; clicking the chosen one again shows everything.</summary>
    private void OnGenreChip(string genre)
    {
        _genre = _genre == genre ? null : genre;
        foreach (var chip in (List<Button>)GenreChips.ItemsSource!) chip.Classes.Set("active", (string?)chip.Tag == _genre);
        ApplyFilters();
    }

    private static void DisposeRows(IEnumerable<RadioStationRowViewModel> rows)
    {
        foreach (var row in rows) row.Dispose();
    }

    private async void OnAddStationClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: RadioStationRowViewModel row } || _tryAdd == null) return;

        row.IsBusy = true;
        try
        {
            var streamUrl = row.StreamUrl;
            if (string.IsNullOrWhiteSpace(streamUrl) && row.Provider is { } provider)
                streamUrl = await ProviderCaller.CallAsync(provider, t => provider.ResolveStreamUrlAsync(row.Id, t));

            if (string.IsNullOrWhiteSpace(streamUrl))
            {
                ToastService.Instance.Show(string.Format(LocalizationService.Instance["Toast_Radio_ResolveFailed"], row.Name), ToastType.Warning);
                return;
            }

            var added = _tryAdd(row.Station with { StreamUrl = streamUrl }, row.Provider);

            // Either we just added it, or it was already there. Both mean "in library".
            row.IsAdded = true;
            ToastService.Instance.Show(
                string.Format(LocalizationService.Instance[added ? "Toast_Radio_Added" : "Toast_Radio_AlreadyAdded"], row.Name),
                added ? ToastType.Success : ToastType.Info,
                scope: "radio-add");
        }
        finally
        {
            row.IsBusy = false;
        }
    }

    /// <summary>Listen before adding: resolves the stream and hands a one-off station to the player; nothing is saved to the library.</summary>
    private async void OnPreviewStationClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: RadioStationRowViewModel row } || _preview == null) return;
        var streamUrl = row.StreamUrl;
        if (string.IsNullOrWhiteSpace(streamUrl) && row.Provider is { } provider)
            streamUrl = await ProviderCaller.CallAsync(provider, t => provider.ResolveStreamUrlAsync(row.Id, t));
        if (string.IsNullOrWhiteSpace(streamUrl))
        {
            ToastService.Instance.Show(string.Format(LocalizationService.Instance["Toast_Radio_ResolveFailed"], row.Name), ToastType.Warning);
            return;
        }
        _preview(row.Station with { StreamUrl = streamUrl });
    }

    private void OnCloseClicked(object? sender, RoutedEventArgs e) => Close();
}