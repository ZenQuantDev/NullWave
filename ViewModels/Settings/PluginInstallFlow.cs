using System;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Plugins.Contracts;
using NullWave.Services;
using NullWave.Services.Plugins;
using NullWave.Services.Plugins.Store;
using Serilog;

namespace NullWave.ViewModels.Settings;

/// <summary>The user-facing side of plugin trust: the permission prompt, install from a folder, uninstall.</summary>
internal static class PluginInstallFlow
{
    private static string L(string key) => LocalizationService.Instance[key];
    private static string F(string key, params object[] args) => string.Format(CultureInfo.CurrentCulture, L(key), args);

    /// <summary>Shows who made the plugin and what it declares. No window (headless, shutdown) means no.</summary>
    public static async Task<bool> AskAsync(PluginManifest manifest)
    {
        if (DialogService.Instance.MainWindow == null) return false;
        var builtIn = PluginTrust.FindUserPluginDir(manifest.Id, NullWavePaths.BundledPluginsDir) is { } dir
            ? PluginTrust.ReadManifest(dir, out _)?.Name : null;
        var allowed = await DialogService.Instance.ShowDialogAsync<bool>(() => new Views.ConfirmDialog(
            F("Plugin_Trust_Title", manifest.Name), PluginTrust.DescribePermissions(manifest, L, builtIn)));
        Log.Information("[PluginTrust] User {Result} plugin {Id}", allowed ? "allowed" : "declined", manifest.Id);
        return allowed;
    }

    /// <summary>Startup: a plugin found in the plugins folder that is new or changed since approval.</summary>
    public static async Task ReviewAsync(PreferencesService prefs, PluginManifest manifest, string dir)
    {
        if (!await AskAsync(manifest)) return;
        PluginTrust.Approve(prefs, manifest.Id, dir);
        ToastService.Instance.Show(F("Plugin_Trust_Approved", manifest.Name), ToastType.Success);
    }

    public static async Task InstallFromFolderAsync(PreferencesService prefs)
    {
        var source = await DialogService.Instance.PickFolderAsync(L("Settings_Plugins_PickFolder"));
        if (source == null) return;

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

        // Consent comes before anything is copied, so a declined plugin never lands in the plugins folder.
        if (!await AskAsync(manifest)) return;

        try
        {
            var dest = PluginTrust.Install(source, manifest, NullWavePaths.PluginsDir);
            PluginTrust.Approve(prefs, manifest.Id, dest);
            ToastService.Instance.Show(F("Plugin_Trust_Approved", manifest.Name), ToastType.Success);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Log.Warning("[PluginTrust] Install of {Id} failed: {Message}", manifest.Id, ex.Message);
            ToastService.Instance.Show(F("Settings_Plugins_InstallFailed", ex.Message), ToastType.Error);
        }
    }

    public static async Task<bool> UninstallAsync(PreferencesService prefs, PluginManifest manifest)
    {
        var dirs = PluginTrust.UserPluginDirs(manifest.Id, NullWavePaths.PluginsDir);
        if (dirs.Count == 0 || DialogService.Instance.MainWindow == null) return false;

        var confirmed = await DialogService.Instance.ShowDialogAsync<bool>(() => new Views.ConfirmDialog(
            F("Settings_Plugins_UninstallTitle", manifest.Name), L("Settings_Plugins_UninstallMessage")));
        if (!confirmed) return false;

        try
        {
            foreach (var dir in dirs) PluginTrust.MarkForUninstall(dir);
            PluginTrust.Revoke(prefs, manifest.Id);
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
