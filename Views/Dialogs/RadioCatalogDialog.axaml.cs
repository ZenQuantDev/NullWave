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
    private readonly IRadioProvider? _radioProvider;
    private readonly Func<RadioStationInfo, bool>? _tryAdd;
    private readonly Func<RadioStationInfo, bool>? _isAlreadyAdded;
    private readonly Action<RadioStationInfo>? _preview;
    private CancellationTokenSource? _searchCts;
    private List<RadioStationRowViewModel> _allRows = new();
    private string? _genre;

    public RadioCatalogDialog()
    {
        InitializeComponent();
        Closed += (_, _) => { _searchCts?.Cancel(); DisposeStationRows(); };
    }

    public RadioCatalogDialog(
        IRadioProvider? radioProvider,
        Func<RadioStationInfo, bool> tryAdd,
        Func<RadioStationInfo, bool> isAlreadyAdded,
        Action<RadioStationInfo>? preview = null) : this()
    {
        _preview = preview;
        _radioProvider = radioProvider;
        _tryAdd = tryAdd;
        _isAlreadyAdded = isAlreadyAdded;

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
                .Select(s => new RadioStationInfo("curated:" + s.Name, s.Name, s.Genre, null, null, s.StreamUrl, null))
                .ToList()
            : new List<RadioStationInfo>();

        // The built-in stations need no network: show them while the directory is still answering.
        if (featured.Count > 0 && _allRows.Count == 0) SetStationRows(Rows(featured));

        List<RadioStationInfo> stations;
        if (_radioProvider == null)
        {
            stations = featured;
        }
        else
        {
            var provider = _radioProvider;
            List<RadioStationInfo>? live;
            try
            {
                live = await ProviderCaller.CallAsync<List<RadioStationInfo>>(provider, async t => string.IsNullOrWhiteSpace(query)
                    ? await provider.GetTopStationsAsync(50, t)
                    : await provider.SearchStationsAsync(query, 50, t), ct: ct);
            }
            catch (OperationCanceledException) { return; }
            if (ct.IsCancellationRequested) return;

            if (live == null)
                ToastService.Instance.Show(string.Format(LocalizationService.Instance["Toast_Radio_SearchFailed"], provider.Name), ToastType.Error);
            stations = live == null ? featured : featured.Concat(live).ToList();
        }

        SetStationRows(Rows(stations));
    }

    private List<RadioStationRowViewModel> Rows(List<RadioStationInfo> stations) =>
        stations.Select(s => new RadioStationRowViewModel(s, _isAlreadyAdded?.Invoke(s) ?? false)).ToList();

    private void SetStationRows(List<RadioStationRowViewModel> rows)
    {
        DisposeStationRows();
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

    private void DisposeStationRows()
    {
        foreach (var row in _allRows) // every row, not only the filtered ones on screen
            row.Dispose();
    }

    private async void OnAddStationClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: RadioStationRowViewModel row } || _tryAdd == null) return;

        row.IsBusy = true;
        try
        {
            var streamUrl = row.StreamUrl;
            if (string.IsNullOrWhiteSpace(streamUrl) && _radioProvider is { } provider)
                streamUrl = await ProviderCaller.CallAsync(provider, t => provider.ResolveStreamUrlAsync(row.Id, t));

            if (string.IsNullOrWhiteSpace(streamUrl))
            {
                ToastService.Instance.Show(string.Format(LocalizationService.Instance["Toast_Radio_ResolveFailed"], row.Name), ToastType.Warning);
                return;
            }

            var added = _tryAdd(row.Station with { StreamUrl = streamUrl });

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
        if (string.IsNullOrWhiteSpace(streamUrl) && _radioProvider is { } provider)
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