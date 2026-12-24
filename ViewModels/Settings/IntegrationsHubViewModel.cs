using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Material.Icons;
using NullWave.Helpers;
using NullWave.Services;
using NullWave.Plugins.Contracts;
using IPluginCatalog = NullWave.Plugins.Contracts.IPluginCatalog;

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
    public static bool Matches(PluginManifest m, string name, string desc, string q, string category)
    {
        if (!string.Equals(category, "All", StringComparison.Ordinal) &&
            !m.Kinds.Any(k => string.Equals(k.ToString(), category, StringComparison.Ordinal)))
            return false;

        if (string.IsNullOrWhiteSpace(q)) return true;

        bool Has(string s) => s != null && s.Contains(q.Trim(), StringComparison.OrdinalIgnoreCase);
        return Has(name) || Has(desc) || Has(m.Author) || Tags(m.Kinds).Any(Has);
    }
}

public sealed record PluginGroup(string Title, List<PluginRowViewModel> Rows)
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

public sealed class StoreEntryViewModel
{
    public PluginManifest Manifest { get; }

    public StoreEntryViewModel(PluginManifest m) => Manifest = m;

    public string Name => Manifest.Name;
    public string AuthorText => PluginUi.By(Manifest.Author);
    public string Description => Manifest.Description;
    public string VersionLabel => Manifest.Version;
    public IReadOnlyList<string> KindTags => PluginUi.Tags(Manifest.Kinds);
    public MaterialIconKind PrimaryIcon => PluginUi.IconFor(Manifest.Kinds);

    public bool CanInstall => Manifest.Availability == PluginAvailability.Installable;

    public string ActionLabel => Manifest.Availability switch
    {
        PluginAvailability.Installed => PluginUi.L("Settings_Plugins_InstalledLabel"),
        PluginAvailability.Installable => PluginUi.L("Settings_Plugins_Install"),
        _ => PluginUi.L("Settings_Plugins_ComingSoon")
    };

    /// <summary>Same filter for this row.</summary>
    public bool Matches(string q, string cat) =>
        PluginUi.Matches(Manifest, Name, Description, q, cat);
}

public partial class IntegrationsHubViewModel : ObservableObject
{
    private IReadOnlyList<PluginRowViewModel> _installed;
    private IReadOnlyList<StoreEntryViewModel> _store;

    public IReadOnlyList<CategoryChipViewModel> Categories { get; private set; }
    public ObservableCollection<PluginRowViewModel> VisibleInstalled { get; } = new();
    /// <summary>The visible installed rows, one group per main kind, for the headed layout.</summary>
    [ObservableProperty] private IReadOnlyList<PluginGroup> _visibleGroups = [];
    public ObservableCollection<StoreEntryViewModel> VisibleStore { get; } = new();

    [ObservableProperty] private string _tab = "Installed";
    [ObservableProperty] private string _search = string.Empty;
    [ObservableProperty] private string _category = "All";

    public bool IsInstalledTab => Tab == "Installed";
    public bool IsStoreTab => Tab == "Store";
    public bool HasStore => _store.Count > 0;

    // Only what can actually be installed: planned ("coming soon") entries are not listed.
    private static IReadOnlyList<StoreEntryViewModel> StoreFor(IEnumerable<PluginRowViewModel> installed, IPluginCatalog catalog)
    {
        var ids = installed.Select(r => r.Manifest.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return catalog.StoreEntries
            .Where(m => m.Availability != PluginAvailability.Planned && !ids.Contains(m.Id))
            .Select(m => new StoreEntryViewModel(m))
            .ToList();
    }
    public bool HasNoResults => IsInstalledTab
        ? VisibleInstalled.Count == 0
        : VisibleStore.Count == 0;

    public IntegrationsHubViewModel(
        IEnumerable<PluginRowViewModel> installed,
        IPluginCatalog catalog)
    {
        _installed = installed.ToList();
        _store = StoreFor(_installed, catalog);

        var kinds = _installed.SelectMany(r => r.Manifest.Kinds)
            .Concat(_store.SelectMany(s => s.Manifest.Kinds))
            .Distinct()
            .OrderBy(k => k)
            .Select(k => k.ToString())
            .ToList();

        var categoryList = new List<CategoryChipViewModel> { new("All", true) };
        categoryList.AddRange(kinds.Select(k => new CategoryChipViewModel(k, false)));
        Categories = categoryList;

        Refilter();
    }

    partial void OnTabChanged(string value)
    {
        OnPropertyChanged(nameof(IsInstalledTab));
        OnPropertyChanged(nameof(IsStoreTab));
        OnPropertyChanged(nameof(HasNoResults));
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
        VisibleInstalled.Clear();
        var groups = new List<PluginGroup>();
        foreach (var (row, header) in Group(_installed.Where(r => r.Matches(Search, Category)), r => r.Manifest.Kinds.FirstOrDefault()))
        {
            if (header is { } kind) groups.Add(new PluginGroup(PluginUi.L($"Settings_Integrations_Group_{kind}"), []));
            groups[^1].Rows.Add(row);
            VisibleInstalled.Add(row);
        }
        VisibleGroups = groups;

        VisibleStore.Clear();
        foreach (var s in _store.Where(s => s.Matches(Search, Category)))
            VisibleStore.Add(s);

        foreach (var c in Categories)
            c.Count = IsInstalledTab ? _installed.Count(r => r.Matches(Search, c.Key)) : _store.Count(s => s.Matches(Search, c.Key));

        OnPropertyChanged(nameof(HasNoResults));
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

    /// <summary>Replaces the installed list and rebuilds the store list from the catalog.</summary>
    public void Refresh(IEnumerable<PluginRowViewModel> installed, IPluginCatalog catalog)
    {
        _installed = installed.ToList();
        _store = StoreFor(_installed, catalog);
        OnPropertyChanged(nameof(HasStore));

        var kinds = _installed.SelectMany(r => r.Manifest.Kinds)
            .Concat(_store.SelectMany(s => s.Manifest.Kinds))
            .Distinct()
            .OrderBy(k => k)
            .Select(k => k.ToString())
            .ToList();

        // The chosen category goes when its last plugin was uninstalled; the list would stay empty.
        var selectedKey = kinds.Contains(Category) ? Category : "All";
        var categoryList = new List<CategoryChipViewModel> { new("All", selectedKey == "All") };
        categoryList.AddRange(kinds.Select(k => new CategoryChipViewModel(k, k == selectedKey)));
        
        Categories = categoryList;
        OnPropertyChanged(nameof(Categories));
        Category = selectedKey;

        Refilter();
    }

    /// <summary>Re-reads every installed plugin's state for display.</summary>
    public void RefreshAll()
    {
        foreach (var r in _installed)
            r.RefreshFromPlugin();
    }
}