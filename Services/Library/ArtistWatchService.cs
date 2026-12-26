using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Plugins.Contracts;
using NullWave.Services.Plugins;
using Serilog;

namespace NullWave.Services;

public enum ReleaseState { New, Dismissed, Added }

/// <summary>Asks once a day what the followed artists released. Downloads nothing.</summary>
/// <param name="source">The provider that knows releases; null while there is none.</param>
public sealed class ArtistWatchService(DatabaseService db, LibraryService library, Func<IMetadataProvider?> source, TimeProvider clock) : IDisposable
{
    public const int MaxArtists = 50;
    private const int MaxSilent = 3;
    // Longer than for other questions: the provider lets one request a second through, and tags of new songs wait in the same line.
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);
    private readonly CancellationTokenSource _stop = new();

    /// <summary>There are other new releases, or an artist is followed or not any more. Can come from any thread.</summary>
    public event Action? Changed;

    private DateOnly Today => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
    private static string Text(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public bool HasSource => source() != null;
    public bool IsFollowing(string artistKey) => db.GetFollowedArtists().Any(a => a.ArtistKey == artistKey);
    public bool IsFull => db.GetFollowedArtists().Count >= MaxArtists;

    /// <summary>Artists with this name; null when the source did not answer.</summary>
    public async Task<IReadOnlyList<ArtistHit>?> FindAsync(string name, CancellationToken ct)
    {
        if (source() is not { } p) return null;
        Task<IReadOnlyList<ArtistHit>?> Ask() => ProviderCaller.CallAsync(p, t => p.FindArtistsAsync(name, 5, t), Timeout, ct);
        return await Ask() ?? await Ask(); // "busy, try again" is a normal answer of MusicBrainz
    }

    /// <summary>False when 50 artists are followed already.</summary>
    public bool Follow(string artistKey, ArtistHit hit)
    {
        if (source() is not { } p || !IsFollowing(artistKey) && IsFull) return false;
        db.SaveFollowedArtist(new FollowedArtistRecord { ArtistKey = artistKey, Name = hit.Name, SourceId = hit.Id, Source = p.Id, SinceUtcMs = clock.GetUtcNow().ToUnixTimeMilliseconds() });
        Changed?.Invoke();
        return true;
    }

    public void Unfollow(string artistKey)
    {
        db.DeleteFollowedArtist(artistKey);
        Changed?.Invoke();
    }

    /// <summary>The first look comes after a minute, then one an hour; each artist is asked once a day.</summary>
    public void Start()
    {
        if (DevMode.ShowFutureFeatures) _ = RunAsync();
    }

    private async Task RunAsync()
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(60), clock, _stop.Token).ConfigureAwait(false); // off the UI thread from here on
            while (true)
            {
                try { await CheckDueAsync(_stop.Token); }
                catch (Exception ex) when (ex is not OperationCanceledException) { Log.Warning("[Artists] Check failed: {Error}", ex.GetType().Name); }
                await Task.Delay(TimeSpan.FromHours(1), clock, _stop.Token);
            }
        }
        catch (OperationCanceledException) { }
    }

    /// <summary>Asks about every artist whose last answer is a day old. One without an answer is asked again at the next look.</summary>
    public async Task CheckDueAsync(CancellationToken ct)
    {
        if (!DevMode.ShowFutureFeatures || source() is not { } p) return;
        db.DeleteReleasesBefore(Text(Today.AddDays(-ReleaseFilter.MaxDays)));
        int silent = 0, found = 0;
        foreach (var artist in db.GetFollowedArtists().Where(a => a.Source == p.Id && IsDue(a)))
        {
            ct.ThrowIfCancellationRequested();
            var followed = DateOnly.FromDateTime(DateTimeOffset.FromUnixTimeMilliseconds(artist.SinceUtcMs).UtcDateTime);
            var oldest = Today.AddDays(-ReleaseFilter.MaxDays);
            var since = followed > oldest ? followed : oldest;
            var releases = await ProviderCaller.CallAsync(p, t => p.GetReleasesAsync(artist.SourceId, since, t), Timeout, ct);
            if (releases == null)
            {
                if (++silent >= MaxSilent) break; // offline, or the source is down
                continue;
            }
            silent = 0;
            var seen = db.GetSeenReleases().Select(r => r.ReleaseId).ToHashSet();
            var owned = library.GetAll().Where(t => TrackCollections.ArtistKey(t) == artist.ArtistKey).Select(t => SongKey(t.Title)).ToHashSet();
            var fresh = ReleaseFilter.Fresh(releases, since, Today, seen, title => owned.Contains(SongKey(title)));
            db.SaveReleases(artist, fresh.Select(r => new SeenReleaseRecord { ReleaseId = r.Id, ArtistKey = artist.ArtistKey, Artist = artist.Name, Title = r.Title, Kind = r.Kind, Date = Text(r.Date), CoverUrl = r.CoverUrl }),
                clock.GetUtcNow().ToUnixTimeMilliseconds());
            found += fresh.Count;
        }
        if (found > 0) { Log.Information("[Artists] {Count} new releases", found); Changed?.Invoke(); }
    }

    private bool IsDue(FollowedArtistRecord artist)
    {
        var ago = clock.GetUtcNow() - DateTimeOffset.FromUnixTimeMilliseconds(artist.LastCheckedUtcMs);
        return ago >= TimeSpan.FromHours(24) || ago < TimeSpan.Zero; // the clock was set back
    }

    private static string SongKey(string title) => TrackNormalizer.NormalizeForCompare(TrackNormalizer.CleanTitle(title));

    /// <summary>The new releases, the latest first.</summary>
    public IReadOnlyList<SeenReleaseRecord> New() =>
        db.GetSeenReleases().Where(r => r.State == (int)ReleaseState.New && Today.DayNumber - r.Day.DayNumber <= ReleaseFilter.MaxDays).ToList();

    public void SetState(string releaseId, ReleaseState state)
    {
        db.SetReleaseState(releaseId, (int)state);
        Changed?.Invoke();
    }

    public void Dispose() => _stop.Cancel();
}
