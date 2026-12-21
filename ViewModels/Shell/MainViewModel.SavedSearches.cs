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
    public bool ShowSidebarFolders => _prefsService.Current.ShowSidebarFolders;
    public bool ShowSidebarUnpinned => _prefsService.Current.ShowSidebarUnpinned;

    /// <summary>The sidebar sections in the saved order.</summary>
    public IReadOnlyList<string> SidebarSectionOrder => Helpers.SidebarSections.Normalize(_prefsService.Current.SidebarSectionOrder);

    // A folded section stays open in the narrow rail, where its header is not shown.
    private bool IsFolded(string id) => _prefsService.Current.SidebarCollapsedSections.Contains(id);
    public bool IsFiltersFolded => IsFolded(Helpers.SidebarSections.Filters);
    public bool IsSourcesFolded => IsFolded(Helpers.SidebarSections.Sources);
    public bool ShowFiltersBody => !IsFiltersFolded || !IsSidebarExpanded;
    public bool ShowSourcesBody => !IsSourcesFolded || !IsSidebarExpanded;

    /// <summary>Folds or unfolds a sidebar section (parameter: its id) and remembers it.</summary>
    public ICommand ToggleSidebarSectionCommand => _toggleSectionCommand ??= new RelayCommand<string>(id =>
    {
        if (id == null) return;
        _prefsService.Update(p => { if (!p.SidebarCollapsedSections.Remove(id)) p.SidebarCollapsedSections.Add(id); });
    });
    private ICommand? _toggleSectionCommand;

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
