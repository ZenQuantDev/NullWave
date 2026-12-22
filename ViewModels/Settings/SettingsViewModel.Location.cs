using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullWave.Services;
using NullWave.Services.SmartSorting;

namespace NullWave.ViewModels;

/// <summary>The place whose weather the Mood Mix uses: found by city name, kept as coordinates.</summary>
public partial class SettingsViewModel
{
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(FindCityCommand))]
    private string _cityQuery = string.Empty;

    [ObservableProperty] private IReadOnlyList<CityMatch> _cityMatches = [];
    [ObservableProperty] private string _citySearchMessage = string.Empty;

    public bool HasLocation => Latitude != 0 || Longitude != 0;

    /// <summary>The chosen city; the coordinates for a location typed in before 0.7.0.</summary>
    public string LocationText
    {
        get
        {
            var p = _prefsService.Current;
            if (!HasLocation) return LocalizationService.Instance["Settings_Smart_City_None"];
            return p.LocationName.Length > 0 ? p.LocationName : string.Create(CultureInfo.InvariantCulture, $"{p.Latitude}, {p.Longitude}");
        }
    }

    private bool CanFindCity() => CityQuery.Trim().Length >= 2; // the service answers nothing to one letter

    [RelayCommand(CanExecute = nameof(CanFindCity))]
    private async Task FindCity()
    {
        var l = LocalizationService.Instance;
        CityMatches = [];
        CitySearchMessage = l["Settings_Smart_City_Searching"];
        var found = await CitySearch.FindAsync(CityQuery, l.CurrentLanguage[..2]);
        CityMatches = found ?? [];
        CitySearchMessage = found == null ? l["Settings_Smart_City_Offline"] : found.Count == 0 ? l["Settings_Smart_City_NotFound"] : string.Empty;
    }

    [RelayCommand]
    private void PickCity(CityMatch city) => SetLocation(city.Label, city.Latitude, city.Longitude);

    [RelayCommand]
    private void RemoveLocation() => SetLocation(string.Empty, 0, 0);

    private void SetLocation(string name, double latitude, double longitude)
    {
        _prefsService.Update(p => { p.LocationName = name; p.Latitude = latitude; p.Longitude = longitude; });
        CityMatches = [];
        CityQuery = CitySearchMessage = string.Empty;
        OnPropertyChanged(nameof(Latitude));
        OnPropertyChanged(nameof(Longitude));
        OnPropertyChanged(nameof(HasLocation));
        OnPropertyChanged(nameof(LocationText));
    }
}
