using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Material.Icons;
using NullWave.Helpers;
using NullWave.Services;
using NullWave.Plugins.Contracts;

namespace NullWave.ViewModels.Settings;

internal static class PluginUi
{
    /// <summary>Looks up a translated text.</summary>
    public static string L(string key) => LocalizationService.Instance[key];
    /// <summary>The line "by (author)" in the current language.</summary>
    public static string By(string author) => string.Format(L("Settings_Plugins_By"), author);

    /// <summary>Translated group names for a plugin's kinds, shown as tags.</summary>
    public static IReadOnlyList<string> Tags(ProviderKind[] kinds) =>
        kinds.Select(k => L($"Settings_Integrations_Group_{k}")).ToList();

    /// <summary>Order of the local AI apps: Ollama (the default) first, then LM Studio, then the rest.</summary>
    public static int AiRank(string id) => id.ToLowerInvariant() switch { "ollama" => 0, "lmstudio" => 1, _ => 2 };

    /// <summary>Picks the icon from the plugin's first kind (a generic icon when it has none or an unknown one).</summary>
    public static MaterialIconKind IconFor(ProviderKind[] kinds) =>
        (kinds.Length > 0 ? kinds[0] : (ProviderKind?)null) switch
        {
            ProviderKind.Download => MaterialIconKind.Download,
            ProviderKind.Metadata => MaterialIconKind.TagMultiple,
            ProviderKind.Weather => MaterialIconKind.WeatherPartlyCloudy,
            ProviderKind.Mood => MaterialIconKind.Brain,
            ProviderKind.Search => MaterialIconKind.Magnify,
            ProviderKind.Radio => MaterialIconKind.Radio,
            ProviderKind.PlaylistImport => MaterialIconKind.PlaylistPlus,
            ProviderKind.Scrobble => MaterialIconKind.History,
            ProviderKind.Lyrics => MaterialIconKind.TextBox,
            ProviderKind.Discovery => MaterialIconKind.Compass,
            _ => MaterialIconKind.Puzzle
        };

    /// <summary>True when a plugin fits the chosen category ("All" or one kind) and the search text (name, description, author or kind names, ignoring case).</summary>
    public static bool Matches(ProviderKind[] kinds, string author, string name, string desc, string q, string category)
    {
        if (!string.Equals(category, "All", StringComparison.Ordinal) &&
            !kinds.Any(k => string.Equals(k.ToString(), category, StringComparison.Ordinal)))
            return false;

        if (string.IsNullOrWhiteSpace(q)) return true;

        bool Has(string s) => s != null && s.Contains(q.Trim(), StringComparison.OrdinalIgnoreCase);
        return Has(name) || Has(desc) || Has(author) || Tags(kinds).Any(Has);
    }
}

/// <summary>One headed block of cards. Rows are <see cref="PluginRowViewModel"/> on the Installed tab and <see cref="StoreRowViewModel"/> on the Store tab.</summary>
public sealed record PluginGroup(string Title, List<object> Rows)
{
    public string Count => Rows.Count.ToString();
}

public partial class CategoryChipViewModel : ObservableObject
{
    public string Key { get; }
    public string Label => Key == "All"
        ? PluginUi.L("Settings_Plugins_All")
        : PluginUi.L($"Settings_Integrations_Group_{Key}");

    [ObservableProperty] private bool _isSelected;
    /// <summary>How many plugins on the open tab (installed or store) this chip shows, with the search applied.</summary>
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(IsEmpty))] private int _count;
    public bool IsEmpty => Count == 0;

    public CategoryChipViewModel(string key, bool selected)
    {
        Key = key;
        _isSelected = selected;
    }
}

/// <summary>The plugins page: what is installed and what the store offers, with one search and one row of categories for both.</summary>
public partial class IntegrationsHubViewModel : ObservableObject
{
    private IReadOnlyList<PluginRowViewModel> _installed;
    private IReadOnlyList<StoreRowViewModel> _store = [];

    public IReadOnlyList<CategoryChipViewModel> Categories { get; private set; } = [];
    /// <summary>The cards of the open tab, one group per main kind.</summary>
    [ObservableProperty] private IReadOnlyList<PluginGroup> _visibleGroups = [];

    [ObservableProperty] private string _tab = "Installed";
    [ObservableProperty] private string _search = string.Empty;
    [ObservableProperty] private string _category = "All";

    public bool IsInstalledTab => Tab == "Installed";
    public bool IsStoreTab => Tab == "Store";
    /// <summary>How many plugins have a newer version in the loaded store list; shown on the Store tab.</summary>
    public int UpdateCount => _store.Count(s => s.State == StoreRowState.UpdateAvailable);
    public bool HasUpdates => UpdateCount > 0;
    /// <summary>Nothing fits the search. An empty store list is not that: the store's own line says why it is empty.</summary>
    public bool HasNoResults => VisibleGroups.Count == 0 && (IsInstalledTab || _store.Count > 0);

    public IntegrationsHubViewModel(IEnumerable<PluginRowViewModel> installed)
    {
        _installed = installed.ToList();
        Rebuild();
    }

    partial void OnTabChanged(string value)
    {
        OnPropertyChanged(nameof(IsInstalledTab));
        OnPropertyChanged(nameof(IsStoreTab));
        Refilter();
    }

    partial void OnSearchChanged(string value) => Refilter();

    partial void OnCategoryChanged(string value)
    {
        foreach (var c in Categories)
            c.IsSelected = string.Equals(c.Key, value, StringComparison.Ordinal);
        Refilter();
    }

    [RelayCommand]
    private void SetTab(string tab) => Tab = tab;

    [RelayCommand]
    private void SetCategory(string key) => Category = key;

    private void Refilter()
    {
        VisibleGroups = IsInstalledTab
            ? GroupsOf(_installed.Where(r => r.Matches(Search, Category)).OrderBy(r => PluginUi.AiRank(r.Manifest.Id)), r => r.Manifest.Kinds)
            : GroupsOf(_store.Where(s => s.Matches(Search, Category)).OrderBy(s => s.State != StoreRowState.UpdateAvailable).ThenBy(s => PluginUi.AiRank(s.Entry.Id)), s => s.Entry.Kinds);

        foreach (var c in Categories)
            c.Count = IsInstalledTab ? _installed.Count(r => r.Matches(Search, c.Key)) : _store.Count(s => s.Matches(Search, c.Key));

        OnPropertyChanged(nameof(HasNoResults));
    }

    private static List<PluginGroup> GroupsOf<T>(IEnumerable<T> rows, Func<T, ProviderKind[]> kinds) where T : class
    {
        var groups = new List<PluginGroup>();
        foreach (var (row, header) in Group(rows, r => kinds(r).FirstOrDefault()))
        {
            if (header is { } kind) groups.Add(new PluginGroup(PluginUi.L($"Settings_Integrations_Group_{kind}"), []));
            groups[^1].Rows.Add(row);
        }
        return groups;
    }

    /// <summary>Orders items by kind (stable, so each group keeps its order) and pairs the first of each kind with
    /// that kind; the rest get null.</summary>
    internal static IEnumerable<(T Item, ProviderKind? Header)> Group<T>(IEnumerable<T> items, Func<T, ProviderKind> kindOf)
    {
        ProviderKind? last = null;
        foreach (var item in items.OrderBy(kindOf))
        {
            var kind = kindOf(item);
            yield return (item, kind == last ? null : kind);
            last = kind;
        }
    }

    /// <summary>Replaces the installed list.</summary>
    public void Refresh(IEnumerable<PluginRowViewModel> installed)
    {
        _installed = installed.ToList();
        Rebuild();
    }

    /// <summary>Replaces the store list.</summary>
    public void SetStore(IReadOnlyList<StoreRowViewModel> store)
    {
        _store = store;
        OnPropertyChanged(nameof(UpdateCount));
        OnPropertyChanged(nameof(HasUpdates));
        Rebuild();
    }

    // One chip per kind that either list has; the chosen one stays chosen while it exists.
    private void Rebuild()
    {
        var keys = _installed.SelectMany(r => r.Manifest.Kinds)
            .Concat(_store.SelectMany(s => s.Entry.Kinds))
            .Distinct()
            .OrderBy(k => k)
            .Select(k => k.ToString())
            .Prepend("All")
            .ToList();

        Categories = keys.Select(k => new CategoryChipViewModel(k, k == Category)).ToList();
        OnPropertyChanged(nameof(Categories));
        Category = selectedKey;

        if (keys.Contains(Category)) Refilter();
        else Category = "All"; // filters again
    }

    /// <summary>Re-reads every installed plugin's state for display.</summary>
    public void RefreshAll()
    {
        foreach (var r in _installed)
            r.RefreshFromPlugin();
    }
}
