using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Plugins.Contracts;
using NullWave.Services;
using NullWave.Services.Metadata;
using NullWave.Services.Plugins;
using NullWave.Services.SmartSorting;
using Serilog;

namespace NullWave.Services.Integration;

public partial class LastFmEnrichmentService
{
    private readonly MetadataLookup _metadata;
    private readonly LibraryService _library;
    private readonly LocalAIService _localAi;
    private readonly PreferencesService _prefsService;
    private readonly SemaphoreSlim _enrichSemaphore = new(3);
    private int _isBackfilling = 0;
    public bool IsBackfilling => Volatile.Read(ref _isBackfilling) == 1;

    [GeneratedRegex(@"\s*[\(\[].*?[\)\]]")]
    private static partial Regex ParenthesesRegex();

    [GeneratedRegex(@"\s+(ft\.|feat\.|featuring|Ft\.|Feat\.|Featuring).*", RegexOptions.IgnoreCase)]
    private static partial Regex FeaturesRegex();

    public event Action? BackfillCompleted;

    // Tracks no source knew are not asked again at every start, only after a week (or on a manual run).
    private static readonly TimeSpan RetryAfter = TimeSpan.FromDays(7);
    private readonly string _triedFile;

    private Dictionary<Guid, DateTime> LoadTried()
    {
        try { return JsonSerializer.Deserialize<Dictionary<Guid, DateTime>>(File.ReadAllText(_triedFile)) ?? new(); }
        catch { return new(); } // missing or damaged: everything is asked again, which only costs time
    }

    /// <summary>Saves which tracks were looked up with no answer so they are not retried until the retry delay has passed.</summary>
    internal void RememberTried(IEnumerable<Track> tracks)
    {
        var tried = LoadTried();
        var now = DateTime.UtcNow;
        foreach (var old in tried.Where(p => now - p.Value >= RetryAfter).Select(p => p.Key).ToList()) tried.Remove(old);
        foreach (var track in tracks) tried[track.Id] = now;
        try { File.WriteAllText(_triedFile, JsonSerializer.Serialize(tried)); }
        catch (IOException ex) { Log.Debug(ex, "[LastFmEnrichment] Could not save the list of tracks nobody knew"); }
    }

    public LastFmEnrichmentService(MetadataLookup metadata, LibraryService library, LocalAIService localAi, PreferencesService prefsService,
        string? triedFile = null)
    {
        _metadata = metadata;
        _library = library;
        _localAi = localAi;
        _prefsService = prefsService;
        _triedFile = triedFile ?? Path.Combine(NullWavePaths.DataDir, "enrich-tried.json");
    }

    /// <summary>Starts a background lookup for one track (one at a time), only if automatic metadata fetching is on.</summary>
    public void EnrichAsync(Track track, CancellationToken ct = default)
    {
        if (!_prefsService.Current.AutoFetchMetadata) return;
        _ = Task.Run(async () =>
        {
            await _enrichSemaphore.WaitAsync(ct);
            try
            {
                await EnrichTrackAsync(track, ct);
            }
            finally
            {
                _enrichSemaphore.Release();
            }
        }, ct);
    }

    /// <summary>Asks again for the tags of every song, also those that have some: new tags are added, none are taken away
    /// (NullWave does not know which ones the person typed). Returns how many songs are looked up, or -1 when it cannot
    /// start: offline, no metadata plugin on, or a run is already going.</summary>
    public int ResyncTags()
    {
        if (IsBackfilling || !_metadata.IsAvailable || !System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable()) return -1;
        return Backfill(default, manual: true, resync: true);
    }

    /// <summary>Starts a background lookup for the library's songs without tags. Automatic runs are skipped when the setting is off or there is no network; a manual run always starts.</summary>
    public void BackfillAsync(CancellationToken externalToken = default, bool manual = false) => Backfill(externalToken, manual, resync: false);

    private int Backfill(CancellationToken externalToken, bool manual, bool resync)
    {
        if (!manual && (!_prefsService.Current.AutoFetchMetadata || !System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable()))
        {
            Log.Information("[LastFmEnrichment] Automatic online lookups are off or there is no network; skipping backfill.");
            // Raise completion without touching _isBackfilling (a manual run may own it);
            // MainViewModel.OnBackfillCompleted starts the first Mood Mix run from this.
            _ = Dispatcher.UIThread.InvokeAsync(() => BackfillCompleted?.Invoke());
            return -1;
        }

        if (Interlocked.Exchange(ref _isBackfilling, 1) == 1)
        {
            Log.Warning("[LastFmEnrichment] Batch backfill execution blocked; process is already running.");
            return -1;
        }

        var tried = manual ? new() : LoadTried();
        var untagged = _library.GetAll()
            .Where(t => t.MediaType == MediaType.Music && (resync || t.Tags.Count == 0) && !string.IsNullOrWhiteSpace(t.Title) && t.Title != t.Url
                && !(tried.TryGetValue(t.Id, out var at) && UtcTime.IsRecent(at, RetryAfter)))
            .ToList();

        if (untagged.Count == 0)
        {
            ResetBackfillAndNotify();
            return 0;
        }

        int totalTracks = untagged.Count;
        Log.Information("[LastFmEnrichment] Starting batch backfill for {Count} tracks (re-sync: {Resync})", totalTracks, resync);

        var cts = CancellationTokenSource.CreateLinkedTokenSource(externalToken);
        ToastService.Instance.Show(string.Format(LocalizationService.Instance["Toast_Enrich_Start"], totalTracks), ToastType.Info, 4000);

        _ = Task.Run(async () =>
        {
            int enrichedCount = 0;
            var failuresBefore = ProviderCaller.Failures;
            var timer = Stopwatch.StartNew();
            var failedTracks = new ConcurrentBag<Track>();
            var options = new ParallelOptions
            {
                MaxDegreeOfParallelism = 3,
                CancellationToken = cts.Token
            };

            try
            {
                await Parallel.ForEachAsync(untagged, options, async (track, ct) =>
                {
                    ct.ThrowIfCancellationRequested();
                    bool success = await EnrichTrackLastFmAsync(track, failedTracks, resync, ct);
                    if (success) Interlocked.Increment(ref enrichedCount);
                    await Task.Delay(50, ct);
                });

                var failedList = failedTracks.Where(t => t.Tags.Count == 0).ToList(); // the AI only guesses, so not for songs that have tags

                // Gate: bulk AI fallback requires Ollama to actually be running.
                // Without this, a dead Ollama burns ~60s discovering it's dead on
                // every startup (395 tracks → 57s → "Enriched 0").
                bool ollamaReachable = false;
                if (failedList.Count > 0)
                {
                    try { ollamaReachable = await _localAi.IsBackendRunningAsync(); }
                    catch { /* treat as unreachable */ }
                }

                if (failedList.Count > 0 && !ollamaReachable)
                {
                    Log.Information("[LastFmEnrichment] Skipping bulk AI fallback for {Count} tracks - Ollama unreachable.", failedList.Count);
                }
                else if (failedList.Count > 0 && PowerStateService.ReadPowerState() != PowerState.Battery)
                {
                    Log.Information("[LastFmEnrichment] Routing {Count} failed tracks to bulk AI fallback.", failedList.Count);
                    var chunks = failedList.Chunk(10);
                    foreach (var chunk in chunks)
                    {
                        cts.Token.ThrowIfCancellationRequested();
                        var trackData = chunk.Select((t, idx) => (Index: idx + 1, t.Title, t.Artist, FilePath: t.FilePath ?? "")).ToList();
                        var aiResults = await _localAi.GenerateTagsBulkAsync(trackData, cts.Token);
                        for (int i = 0; i < chunk.Length; i++)
                        {
                            var track = chunk[i];
                            if (aiResults != null && i < aiResults.Count)
                            {
                                var tags = aiResults[i];
                                if (tags != null && tags.Length > 0 && await ApplyTrackTagsAsync(track, tags))
                                    Interlocked.Increment(ref enrichedCount);
                            }
                        }
                    }
                }
                else if (failedList.Count > 0)
                {
                    Log.Information("[LastFmEnrichment] Skipping AI fallback for {Count} tracks to preserve battery life.", failedList.Count);
                }

                // Only when something was found and no source failed or was paused on the way: otherwise "nobody knew" may just mean "it was down".
                if (enrichedCount > 0 && ProviderCaller.Failures == failuresBefore) RememberTried(failedTracks.Where(t => t.Tags.Count == 0));

                timer.Stop();
                Log.Information("[LastFmEnrichment] Batch backfill complete in {ElapsedMs}ms.", timer.ElapsedMilliseconds);
                ToastService.Instance.Show(string.Format(LocalizationService.Instance["Toast_Enrich_Done"], enrichedCount), ToastType.Success, 5000, important: true);
            }
            catch (OperationCanceledException)
            {
                timer.Stop();
                Log.Warning("[LastFmEnrichment] Batch processing cancelled by user intercept.");
                ToastService.Instance.Show(LocalizationService.Instance["Toast_Enrich_Aborted"], ToastType.Warning, 4000);
            }
            finally
            {
                cts.Dispose();
                Interlocked.Exchange(ref _isBackfilling, 0);
                await Dispatcher.UIThread.InvokeAsync(() => BackfillCompleted?.Invoke());
            }
        }, externalToken);
        return totalTracks;
    }

    private async Task<bool> EnrichTrackLastFmAsync(Track track, ConcurrentBag<Track> failedTracks, bool resync, CancellationToken ct)
    {
        try
        {
            ct.ThrowIfCancellationRequested();
            var (cleanTitle, cleanArtist) = _prefsService.Current.AutoCleanMetadata
                ? NormalizeMetadata(track.Title ?? string.Empty, track.Artist ?? string.Empty)
                : (track.Title ?? string.Empty, track.Artist ?? string.Empty);

            if (!_metadata.IsAvailable)
            {
                failedTracks.Add(track);
                return false;
            }

            var info = await FetchLastFmInfoWithFallbackAsync(cleanTitle, cleanArtist, ct);
            if (info == null || info.Tags.Count == 0)
            {
                failedTracks.Add(track);
                return false;
            }

            var stagedTags = FilterJunkTags(info.Tags);
            if (stagedTags.Count > 0)
            {
                return await ApplyTrackTagsAsync(track, stagedTags, resync);
            }

            failedTracks.Add(track);
            return false;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[LastFmEnrichment] Last.fm query failed for {Title}", track.Title);
            failedTracks.Add(track);
            return false;
        }
    }

    private async Task<bool> EnrichTrackAsync(Track track, CancellationToken ct = default)
    {
        try
        {
            ct.ThrowIfCancellationRequested();
            var (cleanTitle, cleanArtist) = _prefsService.Current.AutoCleanMetadata
                ? NormalizeMetadata(track.Title ?? string.Empty, track.Artist ?? string.Empty)
                : (track.Title ?? string.Empty, track.Artist ?? string.Empty);

            TrackDetails? info = null;
            if (_metadata.IsAvailable)
            {
                info = await FetchLastFmInfoWithFallbackAsync(cleanTitle, cleanArtist, ct);
            }

            List<string>? stagedTags = null;
            if (info != null && info.Tags.Count > 0 && track.Tags.Count == 0)
            {
                stagedTags = FilterJunkTags(info.Tags);
            }

            if ((stagedTags == null || stagedTags.Count == 0) && track.Tags.Count == 0 && await _localAi.IsBackendRunningAsync())
            {
                if (PowerStateService.ReadPowerState() == PowerState.Battery)
                {
                    Log.Debug("[LastFmEnrichment] Skipping AI fallback for '{Title}' to preserve battery life.", track.Title);
                }
                else
                {
                    Log.Debug("[LastFmEnrichment] Internet scraper found zero tags for '{Title}'. Routing to local AI fallback.", track.Title);
                    var aiTags = await _localAi.GenerateTagsForTrackAsync(cleanTitle, cleanArtist, track.FilePath ?? string.Empty, ct);
                    if (aiTags != null && aiTags.Length > 0)
                    {
                        stagedTags = aiTags.ToList();
                    }
                }
            }

            if (stagedTags != null && stagedTags.Count > 0)
            {
                ct.ThrowIfCancellationRequested();
                if (!await ApplyTrackTagsAsync(track, stagedTags)) return false;
                Log.Verbose("[LastFmEnrichment] Enriched: {Title} - tags: [{Tags}]", track.Title, string.Join(", ", track.Tags));
                return true;
            }

            return false;
        }
        catch (OperationCanceledException)
        {
            Log.Information("[LastFmEnrichment] Enrichment task was canceled for track: {Title}", track.Title);
            return false;
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[LastFmEnrichment] Failed for {Title}", track.Title);
            return false;
        }
    }

    /// <returns>False when nothing was written: the song is gone, it got tags while the lookup ran, or it has all of these already.</returns>
    private async Task<bool> ApplyTrackTagsAsync(Track track, IEnumerable<string> tags, bool addToExisting = false)
    {
        // The lookup took a while: the library may hold a newer copy of the song by now, or none.
        if (_library.GetAll().FirstOrDefault(t => t.Id == track.Id) is not { } current) return false;
        if (!await Dispatcher.UIThread.InvokeAsync(() => AddTags(current, tags, addToExisting))) return false;
        await _library.UpdateTrackMetadataAsync(current);
        return true;
    }

    /// <summary>Adds the tags a song does not have yet. A song with tags is left alone unless <paramref name="addToExisting"/>. True when something was added.</summary>
    internal static bool AddTags(Track track, IEnumerable<string> tags, bool addToExisting)
    {
        if (track.Tags.Count > 0 && !addToExisting) return false;
        var added = tags.Where(tag => !track.Tags.Contains(tag, StringComparer.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        track.Tags.AddRange(added);
        return added.Count > 0;
    }

    private async Task<TrackDetails?> FetchLastFmInfoWithFallbackAsync(string title, string artist, CancellationToken ct)
    {
        var info = await _metadata.GetTrackInfoAsync(title, artist);
        if (info == null && artist != "Unknown")
        {
            ct.ThrowIfCancellationRequested();
            info = await _metadata.GetTrackInfoAsync(artist, title);
        }
        return info;
    }

    private (string Title, string Artist) NormalizeMetadata(string rawTitle, string rawArtist)
    {
        string cleanTitle = ParenthesesRegex().Replace(rawTitle ?? string.Empty, "").Trim();
        cleanTitle = FeaturesRegex().Replace(cleanTitle, "").Trim();
        string cleanArtist = string.IsNullOrWhiteSpace(rawArtist) ? "Unknown" : rawArtist.Trim();
        if (string.IsNullOrWhiteSpace(cleanTitle)) cleanTitle = rawTitle ?? string.Empty;
        return (cleanTitle, cleanArtist);
    }

    private List<string> FilterJunkTags(IEnumerable<string> tags)
    {
        var filtered = new List<string>();
        foreach (var tag in tags)
        {
            bool isTagJunk = (tag.Length > 20 && tag.Contains(" "))
                || TagDenylist.IsBlocked(tag);
            if (!isTagJunk) filtered.Add(tag);
        }
        return filtered;
    }

    private void ResetBackfillAndNotify()
    {
        Interlocked.Exchange(ref _isBackfilling, 0);
        _ = Dispatcher.UIThread.InvokeAsync(() => BackfillCompleted?.Invoke());
    }
}