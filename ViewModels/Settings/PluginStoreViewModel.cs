using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Plugins.Contracts;
using NullWave.Services;
using NullWave.Services.Plugins;
using NullWave.Services.Plugins.Store;
using Serilog;

namespace NullWave.ViewModels.Settings;

public enum StoreRowState { Available, Installed, UpdateAvailable, Included }

/// <summary>One plugin in the signed store list, with what the button does.</summary>
public sealed class StoreRowViewModel(StoreEntry entry, StoreRowState state, string? installedVersion)
{
    public StoreEntry Entry { get; } = entry;
    public string Name => Entry.Name;
    public string Author => Entry.Author;
    public string Version => Entry.Version;
    public string Description => Entry.Description;
    /// <summary>The websites the plugin may contact. The installer refuses a package that asks for others.</summary>
    public string Contacts => Entry.AllowedDomains is { Length: > 0 } domains
        ? string.Format(CultureInfo.CurrentCulture, LocalizationService.Instance["Settings_Store_Contacts"], string.Join(", ", domains))
        : string.Empty;
    public StoreRowState State { get; } = state;
    public string? InstalledVersion { get; } = installedVersion;
    public bool CanInstall => State is StoreRowState.Available or StoreRowState.UpdateAvailable;
    public string ActionLabel => LocalizationService.Instance[State == StoreRowState.UpdateAvailable ? "Settings_Store_Update" : "Settings_Store_Install"];
    public string StateText => State switch
    {
        StoreRowState.Installed => string.Format(CultureInfo.CurrentCulture, LocalizationService.Instance["Settings_Store_Installed"], InstalledVersion),
        StoreRowState.Included => LocalizationService.Instance["Settings_Store_Included"],
        StoreRowState.UpdateAvailable => string.Format(CultureInfo.CurrentCulture, LocalizationService.Instance["Settings_Store_UpdateFrom"], InstalledVersion),
        _ => string.Empty
    };

    /// <summary>What a row shows for the installed version (null = not installed). A version that is not newer counts as installed.</summary>
    public static StoreRowState StateFor(string entryVersion, string? installed) =>
        installed == null ? StoreRowState.Available
        : AppVersionInfo.Satisfies(installed, entryVersion) ? StoreRowState.Installed : StoreRowState.UpdateAvailable;
}

/// <summary>The "Plugin store" card (FUTURE-DESIGN 20): browse the signed list, install, update. Nothing is fetched until the user presses Refresh or opens an install link from the website.</summary>
public partial class PluginStoreViewModel : ObservableObject
{
    private static readonly Lazy<HttpClient> Http = new(() =>
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("NullWave-PluginStore");
        return c;
    });

    private readonly PreferencesService _prefs;
    private readonly Func<PluginRuntime?> _runtime;
    private readonly PluginStore _store = new(NullWavePaths.PluginsDir, NullWavePaths.BundledPluginsDir);
    private readonly PluginStoreClient _client;

    public PluginStoreViewModel(PreferencesService prefs, Func<PluginRuntime?> runtime)
    {
        _prefs = prefs;
        _runtime = runtime;
        _client = new PluginStoreClient(Http.Value, _store, Path.Combine(NullWavePaths.DataDir, "store-cache"));
    }

    public ObservableCollection<StoreRowViewModel> Rows { get; } = new();
    [ObservableProperty] private string _status = string.Empty;
    [ObservableProperty] private bool _isBusy;

    public bool UpdateHints
    {
        get => _prefs.Current.StoreUpdateHints;
        set { _prefs.Update(p => p.StoreUpdateHints = value); OnPropertyChanged(); }
    }

    private static string L(string key) => LocalizationService.Instance[key];

    [RelayCommand]
    private Task Refresh() => LoadAsync();

    /// <summary>False when no usable list was loaded; <see cref="Status"/> then says why.</summary>
    private async Task<bool> LoadAsync()
    {
        if (IsBusy) return false;
        IsBusy = true;
        Status = L("Settings_Store_Loading");
        try
        {
            var result = await _client.FetchIndexAsync();
            _index = result.Index;
            Fill();
            Status = Rows.Count == 0 ? L("Settings_Store_Empty")
                : result.FromCache ? L("Settings_Store_Offline") : string.Empty;
            return true;
        }
        catch (Exception ex) when (ex is StoreException or HttpRequestException or IOException or UnauthorizedAccessException)
        {
            Status = Explain(ex);
            return false;
        }
        finally { IsBusy = false; }
    }

    private StoreIndex? _index;

    /// <summary>A readable reason why the store list could not be loaded.</summary>
    internal static string Explain(Exception ex) => ex is StoreListException list
        ? L("Settings_Store_Problem_" + list.Problem)
        : string.Format(CultureInfo.CurrentCulture, L("Settings_Store_Failed"), ex.Message);

    /// <summary>Row texts are made when a row is built, so a language change builds them again.</summary>
    public void RefreshLabels() { Fill(); Status = string.Empty; }

    private void Fill()
    {
        if (_index == null) return;
        Rows.Clear();
        foreach (var row in RowsFor(_index, _store.InstalledVersions(), AppVersionInfo.Current, _store.BundledVersion)) Rows.Add(row);
    }

    /// <summary>One row per plugin. The list keeps every published version as its own entry, so the newest one this NullWave can run is shown; incomplete entries are left out.</summary>
    internal static List<StoreRowViewModel> RowsFor(StoreIndex index, IReadOnlyDictionary<string, string> installed, string appVersion, Func<string, string?>? bundled = null) =>
        index.Plugins
            .Where(e => !string.IsNullOrWhiteSpace(e.Id) && !string.IsNullOrWhiteSpace(e.Name) && !string.IsNullOrWhiteSpace(e.Version)
                && ContractsInfo.IsCompatible(e.ApiVersion)
                && (string.IsNullOrWhiteSpace(e.MinHostVersion) || AppVersionInfo.Satisfies(appVersion, e.MinHostVersion)))
            .GroupBy(e => e.Id, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.Aggregate((best, e) => AppVersionInfo.Satisfies(e.Version, best.Version) ? e : best))
            .OrderBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(e =>
            {
                installed.TryGetValue(e.Id, out var version);
                // Without a store copy, what counts is the one inside NullWave.
                if (version == null && bundled?.Invoke(e.Id) is { } inApp)
                {
                    var state = StoreRowViewModel.StateFor(e.Version, inApp);
                    return new StoreRowViewModel(e, state == StoreRowState.Installed ? StoreRowState.Included : state, inApp);
                }
                return new StoreRowViewModel(e, StoreRowViewModel.StateFor(e.Version, version), version);
            }).ToList();

    [RelayCommand]
    private async Task Install(StoreRowViewModel? row)
    {
        if (row == null || _runtime() is not { } runtime || IsBusy) return;
        IsBusy = true;
        try
        {
            await PluginInstallFlow.InstallFromStoreAsync(_prefs, runtime, _client, _store, row.Entry);
            Fill();
        }
        finally { IsBusy = false; }
    }

    /// <summary>"Install in NullWave" on the website: loads the signed list and does what the Install button of that row does, so it asks first.</summary>
    public async Task InstallByIdAsync(string id)
    {
        while (IsBusy) await Task.Delay(200); // a second link while the first one still asks or installs
        if (!await LoadAsync()) return;
        var row = Rows.FirstOrDefault(r => string.Equals(r.Entry.Id, id, StringComparison.OrdinalIgnoreCase));
        if (row == null) Status = string.Format(CultureInfo.CurrentCulture, L("Settings_Store_NotListed"), id);
        else if (row.CanInstall) await Install(row);
        else Status = $"{row.Name}: {row.StateText}";
    }

    /// <summary>At start, only when the user switched "update hints" on and a day has passed: one toast if something can be updated.</summary>
    public async Task CheckUpdatesIfDueAsync()
    {
        var p = _prefs.Current;
        if (!p.StoreUpdateHints || UtcTime.IsRecent(p.LastStoreCheckUtc, TimeSpan.FromHours(24))) return;
        try
        {
            var index = (await _client.FetchIndexAsync()).Index;
            _prefs.Update(x => x.LastStoreCheckUtc = DateTime.UtcNow);
            var updates = RowsFor(index, _store.InstalledVersions(), AppVersionInfo.Current, _store.BundledVersion).Count(r => r.State == StoreRowState.UpdateAvailable);
            if (updates > 0)
                ToastService.Instance.Show(string.Format(CultureInfo.CurrentCulture, L("Toast_StoreUpdates"), updates), ToastType.Info);
        }
        catch (Exception ex) when (ex is StoreException or HttpRequestException or IOException or UnauthorizedAccessException)
        {
            Log.Debug("[PluginStore] Update hint check skipped: {Reason}", ex.Message);
        }
    }
}
