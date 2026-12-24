using System;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input.Platform;
using NullWave.Models;
using NullWave.Services;
using NullWave.Services.Security;
using Serilog;

namespace NullWave.Helpers;

public static class ClipboardHelper
{
    /// <summary>Copies a share link for the track when sharing is on and an identity exists; otherwise its web address or file path. False if there is no track or the copy failed.</summary>
    public static async Task<bool> CopyTrackLinkAsync(Track? track, PreferencesService prefs, IdentityService identity)
    {
        if (track == null) return false;

        string textToCopy = (prefs.Current.EnableTrackSharing && !string.IsNullOrWhiteSpace(identity.Fingerprint))
            ? ShareLink.Track(identity.Fingerprint, track.Id)
            : track.Url ?? track.FilePath ?? "";

        if (string.IsNullOrEmpty(textToCopy)) return false;
        return await SetTextAsync(textToCopy);
    }

    /// <summary>Puts text on the clipboard; false if there is no clipboard or it failed.</summary>
    public static async Task<bool> SetTextAsync(string text)
    {
        try
        {
            var clipboard = GetClipboard();
            if (clipboard != null)
            {
                await clipboard.SetTextAsync(text);
                Log.Debug("Copied {Length} characters to the clipboard", text.Length); // never the text: share links, ids
                return true;
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to copy text to system clipboard.");
        }
        return false;
    }

    /// <summary>Reads text from the clipboard, or null if unavailable.</summary>
    public static async Task<string?> GetTextAsync()
    {
        var clipboard = GetClipboard();
        if (clipboard == null) return null;

        try
        {
            return await clipboard.TryGetTextAsync();
        }
        catch (Exception ex)
        {
            Log.Debug(ex, "[ClipboardHelper] Failed to read text from clipboard.");
        }
        return null;
    }

    /// <summary>The copied text when it is one web link without a user name or password in it, otherwise null. Nothing is sent anywhere.</summary>
    public static string? WebLink(string? text)
    {
        text = text?.Trim();
        return text is { Length: > 0 and <= 2048 } && !text.Any(char.IsWhiteSpace) && Uri.TryCreate(text, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) && uri.UserInfo.Length == 0 ? text : null;
    }

    private static IClipboard? GetClipboard()
    {
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop && desktop.MainWindow != null)
        {
            return TopLevel.GetTopLevel(desktop.MainWindow)?.Clipboard;
        }
        return null;
    }
}