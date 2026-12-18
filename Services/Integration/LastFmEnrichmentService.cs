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

    /// <summary>Starts a background lookup for the library's tracks. Automatic runs are skipped when the setting is off or there is no network; a manual run always starts.</summary>
    public void BackfillAsync(CancellationToken externalToken = default, bool manual = false)
    {
        if (!manual && (!_prefsService.Current.AutoFetchMetadata || !System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable()))
        {
            Log.Information("[LastFmEnrichment] Automatic online lookups are off or there is no network; skipping backfill.");
            // Raise completion without touching _isBackfilling (a manual run may own it);
            // MainViewModel.OnBackfillCompleted starts the first Mood Mix run from this.
            _ = Dispatcher.UIThread.InvokeAsync(() => BackfillCompleted?.Invoke());
            return;
        }

        if (Interlocked.Exchange(ref _isBackfilling, 1) == 1)
        {
            Log.Warning("[LastFmEnrichment] Batch backfill execution blocked; process is already running.");
            return;
        }

        var tried = manual ? new() : LoadTried();
        var untagged = _library.GetAll()
            .Where(t => t.Tags.Count == 0 && !string.IsNullOrWhiteSpace(t.Title) && t.Title != t.Url
                && !(tried.TryGetValue(t.Id, out var at) && DateTime.UtcNow - at < RetryAfter))
            .ToList();

        if (untagged.Count == 0)
        {
            ResetBackfillAndNotify();
            return;
        }

        int totalTracks = untagged.Count;
        Log.Information("[LastFmEnrichment] Starting batch backfill for {Count} untagged tracks", totalTracks);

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
                    bool success = await EnrichTrackLastFmAsync(track, failedTracks, ct);
                    if (success) Interlocked.Increment(ref enrichedCount);
                    await Task.Delay(50, ct);
                });

                var failedList = failedTracks.ToList();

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
                                if (tags != null && tags.Length > 0)
                                {
                                    await ApplyTrackTagsAsync(track, tags);
                                    Interlocked.Increment(ref enrichedCount);
                                }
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
                ToastService.Instance.Show(string.Format(LocalizationService.Instance["Toast_Enrich_Done"], enrichedCount), ToastType.Success, 5000);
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
    }

    private async Task<bool> EnrichTrackLastFmAsync(Track track, ConcurrentBag<Track> failedTracks, CancellationToken ct)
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
                await ApplyTrackTagsAsync(track, stagedTags);
                return true;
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
                await ApplyTrackTagsAsync(track, stagedTags);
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

    private async Task ApplyTrackTagsAsync(Track track, IEnumerable<string> tags)
    {
        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            track.Tags.Clear();
            foreach (var tag in tags) track.Tags.Add(tag);
        });
        await _library.UpdateTrackMetadataAsync(track);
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