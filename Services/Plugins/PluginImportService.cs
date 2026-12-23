using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Plugins.Contracts;
using Serilog;

namespace NullWave.Services.Plugins;

/// <summary>What a plugin import produced.</summary>
public sealed record PluginImportResult(string PlaylistName, int Added, int AlreadyHad, IReadOnlyList<string> Missing, string Provider);

/// <summary>
/// Lets a plugin add a link type: a pasted link goes to the first enabled <see cref="IPlaylistImportProvider"/> that takes it,
/// and its tracks become library tracks inside one new playlist. Everything the plugin returns is treated as untrusted text.
/// </summary>
public sealed class PluginImportService(ProviderRegistry registry, LibraryService library, PlaylistService playlists, TimeSpan? canImportTimeout = null)
{
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(45);
    /// <summary>How long one provider may take to say whether a link is its own.</summary>
    public static readonly TimeSpan CanImportTimeout = TimeSpan.FromSeconds(1);
    public const int MaxTracks = 1000, MaxTextLength = 300;

    /// <summary>The provider that takes this link, or null. A provider whose <c>CanImport</c> throws or takes too long counts as "no".</summary>
    public async Task<IPlaylistImportProvider?> FindProviderAsync(string url)
    {
        foreach (var provider in registry.GetAllActive(ProviderKind.PlaylistImport).OfType<IPlaylistImportProvider>().ToList())
            if (await TakesAsync(provider, url)) return provider;
        return null;
    }

    private async Task<bool> TakesAsync(IPlaylistImportProvider provider, string url)
    {
        try
        {
            // shortcut: a hung check keeps its pool thread and costs the limit again on the next link; remember it if that shows up.
            var check = Task.Run(() => provider.CanImport(url));
            return await check.WaitAsync(canImportTimeout ?? CanImportTimeout); // the window stays usable meanwhile
        }
        catch (TimeoutException)
        {
            Log.Warning("[PluginImport] {Provider}.CanImport did not answer; treated as no", provider.Name);
            return false;
        }
        catch (Exception ex) { Log.Warning(ex, "[PluginImport] {Provider}.CanImport threw; treated as no", provider.Name); return false; }
    }

    /// <summary>Imports the link; null when no provider takes it or it returned nothing usable.</summary>
    public async Task<PluginImportResult?> ImportAsync(string url, CancellationToken ct = default)
    {
        if (await FindProviderAsync(url) is not { } provider) return null;
        var list = await ProviderCaller.CallAsync(provider, t => provider.ImportAsync(url, t), Timeout, ct);
        if (list == null) return null;

        var wanted = new List<(ImportedTrack Entry, string Url)>();
        var missing = new List<string>();
        void Miss(ImportedTrack e) => missing.Add(ImportTally.Line(Clean(e.Artist, null), Clean(e.Title, null), Clean(e.Url, null)));
        foreach (var entry in list.Tracks.Take(MaxTracks))
        {
            if (string.IsNullOrWhiteSpace(entry.Title) || !IsWebUrl(entry.Url)) { Miss(entry); continue; }
            wanted.Add((entry, entry.Url!));
        }
        if (wanted.Count == 0) return null;
        foreach (var entry in list.Tracks.Skip(MaxTracks)) Miss(entry); // over the limit

        var playlist = playlists.Create(playlists.FreeName(Clean(list.Name, "Imported playlist")!));
        int added = 0, had = 0;
        foreach (var (entry, trackUrl) in wanted)
        {
            var track = new Track
            {
                Title = Clean(entry.Title, "Unknown")!, Artist = Clean(entry.Artist, "Unknown")!, Album = Clean(entry.Album, null),
                Url = trackUrl, Source = TrackSource.Unknown, MediaType = MediaType.Music, DateAdded = DateTime.UtcNow,
            };
            var inLibrary = library.Add(track) ? track : library.GetAll().FirstOrDefault(t => Same(t, track));
            if (inLibrary == null) { Miss(entry); continue; }
            if (ReferenceEquals(inLibrary, track)) added++; else had++;
            if (playlist.Tracks.Any(t => t.Id == inLibrary.Id)) continue;
            playlist.Tracks.Add(inLibrary);
            playlist.TrackDateAdded[inLibrary.Id] = DateTime.UtcNow;
        }
        playlists.UpdatePlaylist(playlist);   // one save, not one per track
        Log.Information("[PluginImport] {Provider} imported {Added} new and {Had} known tracks into '{Name}'", provider.Name, added, had, playlist.Name);
        return new PluginImportResult(playlist.Name, added, had, missing, provider.Name);
    }

    private static bool IsWebUrl(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var u) && (u.Scheme == Uri.UriSchemeHttp || u.Scheme == Uri.UriSchemeHttps);

    // The same rules by which LibraryService.Add refused it as known.
    private static bool Same(Track a, Track b) => string.Equals(a.Url, b.Url, StringComparison.OrdinalIgnoreCase)
        || (TrackNormalizer.NormalizeForCompare(a.Title) == TrackNormalizer.NormalizeForCompare(b.Title)
            && TrackNormalizer.NormalizeForCompare(a.Artist) == TrackNormalizer.NormalizeForCompare(b.Artist));

    private static string? Clean(string? text, string? fallback)
    {
        var t = new string((text ?? "").Where(c => !char.IsControl(c)).ToArray()).Trim();
        if (t.Length == 0) return fallback;
        return t.Length > MaxTextLength ? t[..MaxTextLength] : t;
    }
}
