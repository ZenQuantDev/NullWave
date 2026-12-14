using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using NullWave.Helpers;

namespace NullWave.ViewModels;

public partial class MainViewModel
{
    public const int MaxSavedSearches = 20;

    private ObservableCollection<string>? _savedSearches;
    private ICommand? _saveSearchCommand, _applySavedSearchCommand, _removeSavedSearchCommand, _togglePinCommand;

    /// <summary>Search texts kept from the search box menu, newest first.</summary>
    public ObservableCollection<string> SavedSearches => _savedSearches ??= new(_prefsService.Current.SavedSearches);
    public bool HasSavedSearches => SavedSearches.Count > 0;

    public ICommand SaveSearchCommand => _saveSearchCommand ??= new RelayCommand(() =>
    {
        if (!AddSavedSearch(SavedSearches, GlobalSearchQuery)) return;
        PersistSavedSearches();
    });
    public ICommand ApplySavedSearchCommand => _applySavedSearchCommand ??= new RelayCommand<string>(q => { if (q != null) GlobalSearchQuery = q; });
    /// <summary>Pins the saved search to the sidebar, or unpins it when it is already there.</summary>
    public ICommand TogglePinSavedSearchCommand => _togglePinCommand ??= new RelayCommand<string>(q =>
    {
        if (q == null) return;
        if (Nav.IsSearchPinned(q)) Nav.UnpinSearch(q); else Nav.PinSearch(q);
    });
    public ICommand RemoveSavedSearchCommand => _removeSavedSearchCommand ??= new RelayCommand<string>(q =>
    {
        if (q == null || !SavedSearches.Remove(q)) return;
        Nav.UnpinSearch(q);
        PersistSavedSearches();
    });

    /// <summary>Playlists whose name holds the text (any case), for the Ctrl+K palette.</summary>
    public IEnumerable<NullWave.Models.Playlist> FindPlaylists(string text) =>
        _playlists.GetAll().Where(p => p.Name.Contains(text, StringComparison.CurrentCultureIgnoreCase));

    public bool ShowSidebarFilters => _prefsService.Current.ShowSidebarFilters;
    public bool ShowSidebarSources => _prefsService.Current.ShowSidebarSources;

    private void PersistSavedSearches()
    {
        var copy = SavedSearches.ToList();
        _prefsService.Update(p => p.SavedSearches = copy);
        OnPropertyChanged(nameof(HasSavedSearches));
    }

    /// <summary>Puts <paramref name="query"/> first (trimmed, no repeats ignoring case, at most <see cref="MaxSavedSearches"/>).
    /// False when it is empty.</summary>
    public static bool AddSavedSearch(IList<string> list, string? query)
    {
        var q = query?.Trim();
        if (string.IsNullOrEmpty(q)) return false;
        for (var i = list.Count - 1; i >= 0; i--)
            if (string.Equals(list[i], q, StringComparison.OrdinalIgnoreCase)) list.RemoveAt(i);
        list.Insert(0, q);
        while (list.Count > MaxSavedSearches) list.RemoveAt(list.Count - 1);
        return true;
    }
}
