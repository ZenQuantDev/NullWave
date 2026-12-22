using System;
using NullWave.Models;
using NullWave.Services;
using NullWave.Services.Security;
using Serilog;

namespace NullWave.Helpers;

/// <summary>
/// Proxy passwords live in the keystore ("Proxy:&lt;pref name&gt;"), never in prefs.json.
/// Prefs keep the URL without the password; the full URL is rebuilt only at use time (AppProxy, yt-dlp start).
/// </summary>
internal static class ProxyCredentials
{
    public const string Mask = "••••••";
    private static Func<string, string?>? _lookup;

    /// <summary>The key store name for a proxy setting's password.</summary>
    public static string KeyName(string prefName) => "Proxy:" + prefName;

    /// <summary>Wires the keystore lookup and moves any password still stored in prefs into the keystore.</summary>
    public static void Initialize(KeyStoreService keyStore, PreferencesService prefs)
    {
        _lookup = keyStore.GetKey;
        var moved = MoveLegacyKey(keyStore, nameof(Preferences.YtDlpProxy), nameof(Preferences.ProxyUrl));
        moved |= Migrate(keyStore, prefs, nameof(Preferences.ProxyUrl), p => p.ProxyUrl, (p, v) => p.ProxyUrl = v);
        moved |= Migrate(keyStore, prefs, nameof(Preferences.YtDlpGeoProxy), p => p.YtDlpGeoProxy, (p, v) => p.YtDlpGeoProxy = v);
        if (moved) prefs.Save();
    }

    /// <summary>D7: the yt-dlp proxy password follows its URL into the unified proxy setting.</summary>
    private static bool MoveLegacyKey(KeyStoreService keyStore, string from, string to)
    {
        var password = keyStore.GetKey(KeyName(from));
        if (password == null) return false;
        try
        {
            if (string.IsNullOrEmpty(keyStore.GetKey(KeyName(to)))) keyStore.SaveKey(KeyName(to), password);
            keyStore.DeleteKey(KeyName(from));
            Log.Information("[ProxyCredentials] Moved the {From} password to {To}", from, to);
            return true;
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[ProxyCredentials] Could not move the {From} password", from);
            return false;
        }
    }

    /// <summary>Replaces the password lookup (used by tests).</summary>
    internal static void SetLookup(Func<string, string?>? lookup) => _lookup = lookup;

    private static bool Migrate(KeyStoreService keyStore, PreferencesService prefs, string name,
        Func<Preferences, string> get, Action<Preferences, string> set)
    {
        var (bare, password) = Split(get(prefs.Current) ?? string.Empty);
        if (password == null) return false;
        // Without a persistent OS store the password would be lost at exit, so it stays where it is.
        if (!keyStore.PersistsSecurely)
        {
            Log.Warning("[ProxyCredentials] {Name} has a password in prefs.json; no OS secret store to move it to", name);
            return false;
        }
        try
        {
            keyStore.SaveKey(KeyName(name), Uri.UnescapeDataString(password)); // stored as typed, escaped at use
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[ProxyCredentials] Could not move the {Name} password to the keystore", name);
            return false;
        }
        prefs.Update(p => set(p, bare));
        Log.Information("[ProxyCredentials] Moved the {Name} password from prefs.json to the keystore", name);
        return true;
    }

    /// <summary>Settings entry point: saves the password (unless it is the mask) and returns the URL to keep in prefs.</summary>
    public static string Store(KeyStoreService keyStore, string prefName, string? entered, string? current)
    {
        var (bare, password) = Split((entered ?? string.Empty).Trim());
        // Mask left in place: keep the saved password, including a legacy one still in prefs (no OS store).
        if (password == Mask) return Join(bare, Split(current ?? string.Empty).Password);
        try
        {
            if (!string.IsNullOrEmpty(password)) keyStore.SaveKey(KeyName(prefName), Uri.UnescapeDataString(password));
            else keyStore.DeleteKey(KeyName(prefName));
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[ProxyCredentials] Could not update the {Name} password", prefName);
            ToastService.Instance.Show(LocalizationService.Instance[string.IsNullOrEmpty(password) ? "Settings_Keys_RemoveFailed" : "Settings_Keys_SaveFailed"], ToastType.Error, 10000);
        }
        return bare;
    }

    /// <summary>The URL as shown in Settings: password replaced by the mask.</summary>
    public static string Display(KeyStoreService keyStore, string prefName, string? stored)
    {
        var (bare, legacyPassword) = Split(stored ?? string.Empty);
        var hasPassword = legacyPassword != null || !string.IsNullOrEmpty(keyStore.GetKey(KeyName(prefName)));
        return hasPassword ? Join(bare, Mask) : bare;
    }

    /// <summary>The full URL for use time. A password still in prefs (no OS store) is used as is.</summary>
    public static string Resolve(string prefName, string? stored)
    {
        var url = (stored ?? string.Empty).Trim();
        // A '#', '/' or '?' in a password would otherwise end the address early.
        var secret = _lookup?.Invoke(KeyName(prefName));
        return url.Length == 0 ? url : Join(url, string.IsNullOrEmpty(secret) ? secret : Uri.EscapeDataString(secret));
    }

    /// <summary>True when the proxy address contains a password.</summary>
    public static bool HasPassword(string url) => Split(url).Password != null;

    /// <summary>"scheme://user:pass@host" → ("scheme://user@host", "pass"). Password is null when there is none.</summary>
    public static (string Url, string? Password) Split(string url)
    {
        if (!TryFindUserInfo(url, out var start, out var at)) return (url, null);
        var colon = url.IndexOf(':', start, at - start);
        return colon < 0 ? (url, null) : (url[..colon] + url[at..], url[(colon + 1)..at]);
    }

    /// <summary>Puts the password back after the user name. Needs a user name and no password in the URL.</summary>
    public static string Join(string url, string? password)
    {
        if (string.IsNullOrEmpty(password) || !TryFindUserInfo(url, out var start, out var at)) return url;
        if (url.IndexOf(':', start, at - start) >= 0) return url;
        return url[..at] + ":" + password + url[at..];
    }

    private static bool TryFindUserInfo(string url, out int start, out int at)
    {
        start = at = -1;
        var scheme = url.IndexOf("://", StringComparison.Ordinal);
        if (scheme < 0) return false;
        start = scheme + 3;
        var end = url.IndexOfAny(['/', '?', '#'], start);
        if (end < 0) end = url.Length;
        if (end <= start) return false;
        at = url.LastIndexOf('@', end - 1, end - start);
        return at >= start;
    }
}
