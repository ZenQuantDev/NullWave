using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Plugins.Contracts;
using NullWave.Services;
using NullWave.Services.Plugins;
using NullWave.Services.Plugins.Store;
using NullWave.Services.Security;
using Serilog;

namespace NullWave.ViewModels.Settings;

/// <summary>The user-facing side of plugin trust: the permission prompt, install from a folder, uninstall.</summary>
internal static class PluginInstallFlow
{
    private static string L(string key) => LocalizationService.Instance[key];
    private static string F(string key, params object[] args) => string.Format(CultureInfo.CurrentCulture, L(key), args);

    /// <summary>Shows who made the plugin and what it declares. No window (headless, shutdown) means no.</summary>
    public static async Task<bool> AskAsync(PluginManifest manifest, bool fromStore = false)
    {
        if (DialogService.Instance.MainWindow == null) return false;
        var allowed = await DialogService.Instance.ShowDialogAsync<bool>(() => new Views.ConfirmDialog(
            F("Plugin_Trust_Title", manifest.Name), PluginTrust.DescribePermissions(manifest, L, fromStore)));
        Log.Information("[PluginTrust] User {Result} plugin {Id}", allowed ? "allowed" : "declined", manifest.Id);
        return allowed;
    }

    /// <summary>Startup: a plugin found in the plugins folder that is new or changed since approval.</summary>
    public static async Task<bool> ReviewAsync(PreferencesService prefs, PluginRuntime runtime, PluginManifest manifest, string dir)
    {
        // The same marker decides that the plugin runs in its own process.
        if (!await AskAsync(manifest, File.Exists(Path.Combine(dir, PluginStore.Marker)))) return false;
        PluginTrust.Approve(prefs, manifest.Id, dir);
        await StartAsync(runtime, manifest, dir);
        return true;
    }

    private static async Task StartAsync(PluginRuntime runtime, PluginManifest manifest, string dir)
    {
        if (runtime.RunsInApp(manifest.Id))
            ToastService.Instance.Show(F("Plugin_AfterRestart", manifest.Name, manifest.Version), ToastType.Success);
        else if (await runtime.ReplaceAsync(manifest.Id, dir))
            ToastService.Instance.Show(F("Plugin_Started", manifest.Name), ToastType.Success);
        else
            ToastService.Instance.Show(F("Plugin_NotStarted", manifest.Name), ToastType.Warning);
    }

    /// <summary>Stops the plugin and loads its folder again; changed files are approved again first.</summary>
    public static async Task ReloadAsync(PreferencesService prefs, PluginRuntime runtime, PluginManifest manifest)
    {
        if (PluginTrust.FindUserPluginDir(manifest.Id, NullWavePaths.PluginsDir) is not { } dir) return;
        if (PluginTrust.IsTrusted(prefs.Current, manifest, dir))
        {
            await StartAsync(runtime, PluginTrust.ReadManifest(dir, out _) ?? manifest, dir);
            return;
        }
        // A "No" leaves the approved copy running; a "Yes" swaps it.
        await ReviewAsync(prefs, runtime, PluginTrust.ReadManifest(dir, out _) ?? manifest, dir);
    }

    /// <summary>Downloads a store package, lets <see cref="PluginStore.InstallAsync"/> check it, asks the user, then approves and starts it. An update stops the running copy only once the new one is in place.</summary>
    public static async Task InstallFromStoreAsync(PreferencesService prefs, PluginRuntime runtime, PluginStoreClient client, PluginStore store, StoreEntry entry)
    {
        try
        {
            if (await UnpackFromStoreAsync(prefs, client, store, entry, m => AskAsync(m, fromStore: true)) is { } done)
                await StartAsync(runtime, done.Manifest, done.Dir);
        }
        catch (Exception ex) when (IsInstallProblem(ex))
        {
            Log.Warning("[PluginStore] {Id} {Version} was not installed: {Message}", entry.Id, entry.Version, ex.Message);
            ToastService.Instance.Show(F("Settings_Plugins_InstallFailed", ex.Message), ToastType.Error);
        }
    }

    /// <summary>What can go wrong with a download or a package, as opposed to a bug.</summary>
    internal static bool IsInstallProblem(Exception ex) =>
        ex is StoreException or System.Net.Http.HttpRequestException or IOException or UnauthorizedAccessException or TaskCanceledException;

    /// <summary>Downloads, checks and unpacks a store package and records the approval; null when the user said no. A plugin that
    /// was not here before is switched on: whoever installs it wants to use it.</summary>
    internal static async Task<(PluginManifest Manifest, string Dir)?> UnpackFromStoreAsync(PreferencesService prefs, PluginStoreClient client,
        PluginStore store, StoreEntry entry, Func<PluginManifest, Task<bool>> consent)
    {
        var isNew = !store.PresentIds().Contains(entry.Id);
        var package = await client.DownloadPackageAsync(entry);
        var dest = await store.InstallAsync(entry, package, consent);
        if (dest == null || PluginTrust.ReadManifest(dest, out _) is not { } manifest) return null;
        PluginTrust.Approve(prefs, manifest.Id, dest);
        if (isNew) prefs.Update(p => PluginEnabledState.Persist(p, manifest.Id, true));
        return (manifest, dest);
    }

    /// <summary>Lets the user pick a folder with a plugin and installs it after they agree.</summary>
    public static async Task InstallFromFolderAsync(PreferencesService prefs, PluginRuntime runtime)
    {
        if (await DialogService.Instance.PickFolderAsync(L("Settings_Plugins_PickFolder")) is { } source)
            await InstallAsync(prefs, runtime, source);
    }

    /// <summary>Lets the user pick a zip file with a plugin and installs it after they agree.</summary>
    public static async Task InstallFromZipAsync(PreferencesService prefs, PluginRuntime runtime)
    {
        if (await DialogService.Instance.PickFileAsync(L("Settings_Plugins_PickZip"), "*.zip") is not { } zip) return;

        var temp = Path.Combine(Path.GetTempPath(), "nullwave-plugin-" + Guid.NewGuid().ToString("N"));
        try
        {
            await InstallAsync(prefs, runtime, Unpack(zip, temp));
        }
        catch (Exception ex) when (ex is StoreException or IOException or UnauthorizedAccessException)
        {
            ToastService.Instance.Show(F("Settings_Plugins_InstallFailed", ex.Message), ToastType.Error);
        }
        finally
        {
            try { if (Directory.Exists(temp)) Directory.Delete(temp, recursive: true); }
            catch (Exception ex) { Log.Debug(ex, "[PluginTrust] Could not remove {Temp}", temp); }
        }
    }

    /// <summary>Unpacks with the store's limits and returns the folder holding plugin.json: a zip of a folder
    /// has it one level down.</summary>
    internal static string Unpack(string zip, string target)
    {
        if (new FileInfo(zip).Length > PluginStore.MaxExtractedBytes) throw new StoreException("The package is too large.");
        PluginStore.Extract(File.ReadAllBytes(zip), target);
        return !File.Exists(Path.Combine(target, "plugin.json"))
            && Directory.GetDirectories(target).Where(d => File.Exists(Path.Combine(d, "plugin.json"))).ToArray() is [var only]
            ? only : target;
    }

    private static async Task InstallAsync(PreferencesService prefs, PluginRuntime runtime, string source)
    {
        var manifest = PluginTrust.ReadManifest(source, out var error);
        if (manifest == null)
        {
            ToastService.Instance.Show(F("Settings_Plugins_InstallFailed", error ?? "?"), ToastType.Error);
            return;
        }

        try { PluginStore.RequireCompatible(manifest.ApiVersion, manifest.MinHostVersion); }
        catch (StoreException ex)
        {
            ToastService.Instance.Show(F("Settings_Plugins_InstallFailed", ex.Message), ToastType.Error);
            return;
        }

        if (PluginTrust.BuiltInIds.Contains(manifest.Id))
        {
            ToastService.Instance.Show(F("Plugin_Refused_BuiltInName", manifest.Name), ToastType.Error);
            return;
        }

        // Consent comes before anything is copied, so a declined plugin never lands in the plugins folder.
        if (!await AskAsync(manifest)) return;

        try
        {
            var dest = PluginTrust.Install(source, manifest, NullWavePaths.PluginsDir);
            PluginTrust.Approve(prefs, manifest.Id, dest);
            await StartAsync(runtime, manifest, dest);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Log.Warning("[PluginTrust] Install of {Id} failed: {Message}", manifest.Id, ex.Message);
            ToastService.Instance.Show(F("Settings_Plugins_InstallFailed", ex.Message), ToastType.Error);
        }
    }

    /// <summary>Removes a plugin after asking. When NullWave has its own copy, only the store copy goes: the own one takes over and keeps the keys. True when it is gone.</summary>
    public static async Task<bool> UninstallAsync(PreferencesService prefs, KeyStoreService keyStore, PluginRuntime runtime, PluginManifest manifest)
    {
        if (runtime.RunsInApp(manifest.Id)) return false;
        var bundled = PluginDiscovery.EnumeratePluginDirectories([NullWavePaths.BundledPluginsDir])
            .FirstOrDefault(d => string.Equals(PluginTrust.ReadManifest(d, out _)?.Id, manifest.Id, StringComparison.OrdinalIgnoreCase));
        var dirs = PluginTrust.UserPluginDirs(manifest.Id, NullWavePaths.PluginsDir);
        if (dirs.Count == 0 || DialogService.Instance.MainWindow == null) return false;

        var confirmed = await DialogService.Instance.ShowDialogAsync<bool>(() => new Views.ConfirmDialog(
            F("Settings_Plugins_UninstallTitle", manifest.Name), L(bundled != null ? "Settings_Plugins_UninstallStoreCopy" : "Settings_Plugins_UninstallMessage")));
        if (!confirmed) return false;

        try
        {
            await runtime.UnloadAsync(manifest.Id); // before its keys go, so it cannot save them again
            foreach (var dir in dirs) PluginTrust.MarkForUninstall(dir);
            PluginTrust.Revoke(prefs, manifest.Id);
            if (bundled != null)
            {
                await runtime.LoadAsync(bundled);
                ToastService.Instance.Show(F("Settings_Plugins_Uninstalled", manifest.Name), ToastType.Success);
                return true;
            }
            try { keyStore.DeleteKeys($"Plugin:{manifest.Id}:"); } // its secret settings and its own API keys
            catch (IOException ex)
            {
                Log.Warning(ex, "[Plugins] The keys of {Id} could not be removed", manifest.Id);
                ToastService.Instance.Show(LocalizationService.Instance["Settings_Keys_RemoveFailed"], ToastType.Error, 10000); // the plugin itself is gone
            }
            ToastService.Instance.Show(F("Settings_Plugins_Uninstalled", manifest.Name), ToastType.Success);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ToastService.Instance.Show(F("Settings_Plugins_InstallFailed", ex.Message), ToastType.Error);
            return false;
        }
    }
}
