using System;
using System.ComponentModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using NullWave.Plugins.Contracts;
using NullWave.Services;

namespace NullWave.ViewModels.Dialogs;

/// <summary>
/// UI row for the radio catalog. Keeps library state (IsAdded) out of the
/// plugin contract record, which must stay pure data.
/// </summary>
public partial class RadioStationRowViewModel : ObservableObject, IDisposable
{
    public RadioStationInfo Station { get; private set; }
    /// <summary>The plugin this station came from; null for the built-in stations.</summary>
    public IRadioProvider? Provider { get; }
    /// <summary>Set when more than one plugin is listed, so the row says which one it came from.</summary>
    public bool ShowSource { get; init; }

    public RadioStationRowViewModel(RadioStationInfo station, bool isAdded, IRadioProvider? provider = null)
    {
        Station = station;
        Provider = provider;
        _isAdded = isAdded;
        LocalizationService.Instance.PropertyChanged += OnLocalizationChanged;
    }

    [ObservableProperty] private bool _isAdded;
    [ObservableProperty] private bool _isBusy;

    public string Id => Station.Id;
    public string Name => Station.Name;
    /// <summary>Two letters for the tile: the first of each of the first two words.</summary>
    public string Initials => string.Concat(Name.Split(' ', StringSplitOptions.RemoveEmptyEntries)
        .Where(w => char.IsLetterOrDigit(w[0])).Take(2).Select(w => char.ToUpperInvariant(w[0])));
    public string? Genre => Station.Genre;
    public string? Country => Station.Country;
    public string? SourceName => Provider?.Name;
    public bool HasSource => ShowSource && Provider != null;
    public int ClickCount => Station.ClickCount;
    public string? StreamUrl => Station.StreamUrl;

    public string ActionLabel => LocalizationService.Instance[
        IsAdded ? "Radio_Catalog_Added" : "Radio_Catalog_Add"];
    public string PlaysLabel => string.Format(
        LocalizationService.Instance["Radio_Catalog_PlaysFormat"], ClickCount);
    /// <summary>A station nobody has clicked yet shows no count, rather than a row of "0 plays".</summary>
    public bool HasPlays => ClickCount > 0;
    public bool CanAdd => !IsAdded && !IsBusy;

    partial void OnIsAddedChanged(bool value)
    {
        OnPropertyChanged(nameof(ActionLabel));
        OnPropertyChanged(nameof(CanAdd));
    }

    partial void OnIsBusyChanged(bool value) => OnPropertyChanged(nameof(CanAdd));

    private void OnLocalizationChanged(object? sender, PropertyChangedEventArgs e)
    {
        OnPropertyChanged(nameof(ActionLabel));
        OnPropertyChanged(nameof(PlaysLabel));
    }

    public void Dispose() => LocalizationService.Instance.PropertyChanged -= OnLocalizationChanged;
}