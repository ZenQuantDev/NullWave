using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Models;
using Serilog;

namespace NullWave.Services;

/// <summary>Playlists that belong to a YouTube playlist: reads each about once a day, offers new songs and notes which ones YouTube lost. Never deletes a song.
/// Meant for the UI thread, like <see cref="PlaylistService"/>; the reading runs in its own process.</summary>
public sealed class FollowService : IDisposable
{
    private static readonly TimeSpan Day = TimeSpan.FromHours(24), RetryAfter = TimeSpan.FromHours(3);
    private const int MaxTries = 3, MaxQuestions = 20, MessageAfterDays = 7;

    private readonly DownloadService _download;
    private readonly LibraryService _library;
    private readonly PlaylistService _playlists;
    private readonly DatabaseService _db;
    private readonly TimeProvider _clock;
    private readonly CancellationTokenSource _stop = new();
    private bool _checking;

    public FollowService(DownloadService download, LibraryService library, PlaylistService playlists, DatabaseService db, TimeProvider clock)
    {
        (_download, _library, _playlists, _db, _clock) = (download, library, playlists, db, clock);
        IsAvailable = download.IsVideoAvailableAsync;
    }

    /// <summary>The state of a followed playlist changed (its id).</summary>
    public event Action<Guid>? Changed;
    /// <summary>A new song was downloaded.</summary>
    public event Action<Track>? SongAdded;
    /// <summary>A list could not be read for a week (its playlist).</summary>
    public event Action<Playlist>? FailedForLong;

    /// <summary>Is this video still on YouTube? Null: could not ask.</summary>
    internal Func<string, CancellationToken, Task<bool?>> IsAvailable { get; set; }

    private DateTimeOffset Now => _clock.GetUtcNow();
    private static string L(string key) => LocalizationService.Instance[key];

    /// <summary>Forgets lists whose playlist was deleted, then checks after a minute and once an hour which lists are due.</summary>
    public void Start()
    {
        if (!DevMode.ShowFutureFeatures) return;
        if (!_db.LoadFailed) // or every playlist looks deleted
            foreach (var list in _db.GetFollowedLists().Where(l => PlaylistOf(l) == null)) _db.DeleteFollow(list.Id);
        _ = RunAsync();
    }

    private async Task RunAsync()
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(60), _clock, _stop.Token);
            while (true)
            {
                try { await CheckDueAsync(_stop.Token); }
                catch (Exception ex) when (ex is not OperationCanceledException) { Log.Warning(ex, "[Follow] Check failed"); }
                await Task.Delay(TimeSpan.FromHours(1), _clock, _stop.Token);
            }
        }
        catch (OperationCanceledException) { }
    }

    public void Dispose() => _stop.Cancel();

    public FollowedListRecord? For(Guid playlistId) => _db.GetFollowedLists().FirstOrDefault(l => l.PlaylistId == playlistId.ToString());

    /// <summary>How many songs were found and neither added nor dismissed.</summary>
    public int PendingCount(Guid playlistId) => For(playlistId) is { } list ? _db.GetFollowedItems(list.Id).Count(i => i.Offered) : 0;

    /// <summary>Links of the songs YouTube does not have any more.</summary>
    public IReadOnlyList<string> GoneFrom(Guid playlistId) =>
        For(playlistId) is { } list ? _db.GetFollowedItems(list.Id).Where(i => i.State == (int)FollowedState.Gone).Select(i => i.Url).ToList() : [];

    /// <summary>May "Follow this playlist" be offered for this link?</summary>
    public bool CanOffer(string url) => DevMode.ShowFutureFeatures && ListIdOf(url, out _) is { } id && !_db.GetFollowedLists().Any(l => l.ListId == id && PlaylistOf(l) != null);

    /// <summary>YouTube's id of a public playlist, or null with the reason.</summary>
    private static string? ListIdOf(string url, out string reason)
    {
        reason = L("Follow_NotList");
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri) || uri.Scheme is not ("https" or "http")) return null;
        var host = uri.Host.ToLowerInvariant();
        if (host is not ("youtu.be" or "youtube.com") && !host.EndsWith(".youtube.com", StringComparison.Ordinal)) return null;
        if (YouTubeListLink.IsMix(url)) { reason = L("Follow_NotMix"); return null; }
        var id = System.Web.HttpUtility.ParseQueryString(uri.Query)["list"];
        return string.IsNullOrEmpty(id) || id is "LL" or "WL" || !id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_') ? null : id;
    }

    /// <summary>Follows a YouTube playlist with this NullWave playlist, or with a new one. Songs the library has are put in, nothing is downloaded.</summary>
    /// <returns>Null when it is followed now, otherwise the reason as text.</returns>
    public async Task<string?> FollowAsync(string url, Guid? playlistId, CancellationToken ct)
    {
        if (ListIdOf(url, out var reason) is not { } listId) return reason;
        bool Taken() => _db.GetFollowedLists().Any(l => PlaylistOf(l) != null && (l.ListId == listId || (playlistId is { } p && l.PlaylistId == p.ToString())));
        if (Taken()) return L("Follow_Already");
        if (!_download.DownloadsEnabled) return L("Main_DownloadsDisabled");
        if (!await _download.EnsureConsentAsync()) return L("Toast_Download_Terms");

        var link = "https://www.youtube.com/playlist?list=" + listId;
        var read = await ReadAsync(link, ct);
        if (read.Error != null || read.Canceled || read.Entries.Count == 0) return L("Follow_CannotRead");
        if (Taken()) return L("Follow_Already"); // followed twice while the list was being read

        // Its playlist was deleted, so nobody follows it any more; it was only kept for Undo.
        foreach (var old in _db.GetFollowedLists().Where(l => l.ListId == listId).ToList()) _db.DeleteFollow(old.Id);
        var playlist = playlistId is { } id ? _playlists.GetById(id) : _playlists.Create(_playlists.FreeName(string.IsNullOrWhiteSpace(read.Title) ? L("Follow_DefaultName") : read.Title));
        if (playlist == null) return L("Follow_CannotRead");
        var now = Now.ToUnixTimeMilliseconds();
        var list = new FollowedListRecord { Id = Guid.NewGuid().ToString(), Url = link, ListId = listId, PlaylistId = playlist.Id.ToString(), LastCheckedUtcMs = now, LastTriedUtcMs = now };
        var items = read.Entries.Where(e => !e.Gone).DistinctBy(e => e.Url, StringComparer.Ordinal).Select(e => NewItem(list, e, now)).ToList();
        JoinKnown(playlist, items);
        _db.SaveFollow(list, items);
        Changed?.Invoke(playlist.Id);
        return null;
    }

    /// <summary>Stops following. The playlist and its songs stay.</summary>
    public void Unfollow(Guid playlistId)
    {
        if (For(playlistId) is not { } list) return;
        _db.DeleteFollow(list.Id);
        Changed?.Invoke(playlistId);
    }

    public void SetAutoAdd(Guid playlistId, bool on)
    {
        if (For(playlistId) is not { } list) return;
        list.AutoAdd = on;
        _db.SaveFollow(list, []);
        Changed?.Invoke(playlistId);
    }

    /// <summary>"Not now": the songs found so far are not offered again.</summary>
    public void DismissPending(Guid playlistId)
    {
        if (For(playlistId) is not { } list) return;
        var items = _db.GetFollowedItems(list.Id).Where(i => i.Offered).ToList();
        foreach (var item in items) item.Pending = false;
        _db.SaveFollow(list, items);
        Changed?.Invoke(playlistId);
    }

    /// <summary>Reads every list that was not read for 24 hours. After a failure it is tried again after 3 hours. Never asks for consent: only a click may open that window.</summary>
    public async Task CheckDueAsync(CancellationToken ct)
    {
        // A partly read library: a followed playlist would be saved without the unread songs.
        if (!DevMode.ShowFutureFeatures || _checking || _db.LoadFailed || !_download.HasConsent() || !_download.DownloadsEnabled) return;
        _checking = true;
        try
        {
            foreach (var list in _db.GetFollowedLists())
            {
                if (ct.IsCancellationRequested) return;
                if (PlaylistOf(list) is { } playlist && Passed(list.LastCheckedUtcMs, Day) && Passed(list.LastTriedUtcMs, RetryAfter)) await CheckAsync(list, playlist, ct);
            }
        }
        finally { _checking = false; }
    }

    /// <summary>A moment in the future (the clock was set back) counts as long ago.</summary>
    private bool Passed(long sinceUtcMs, TimeSpan time) => Now.ToUnixTimeMilliseconds() - sinceUtcMs is var ms && (ms < 0 || ms >= time.TotalMilliseconds);

    private async Task CheckAsync(FollowedListRecord list, Playlist playlist, CancellationToken ct)
    {
        var read = await ReadAsync(list.Url, ct);
        if (read.Canceled) return;
        if (Fresh(list) is not { } current) return;
        var now = Now.ToUnixTimeMilliseconds();
        current.LastTriedUtcMs = now;
        if (read.Error != null)
        {
            if (Passed(current.LastFailedDayUtcMs, Day))
            {
                current.LastFailedDayUtcMs = now;
                current.FailedDays++;
                if (current.FailedDays == MessageAfterDays) FailedForLong?.Invoke(playlist);
            }
            _db.SaveFollow(current, []);
            Changed?.Invoke(playlist.Id);
            return;
        }

        var changes = PlaylistDiff.Compare(_db.GetFollowedItems(list.Id).Select(i => new FollowedEntry(i.Url, (FollowedState)i.State)).ToList(), read.Entries, current.ShortDays);
        current.LastCheckedUtcMs = now;
        if (changes.Rejected)
        {
            current.ShortDays++;
            _db.SaveFollow(current, []);
            Changed?.Invoke(playlist.Id);
            return;
        }

        var states = new Dictionary<string, FollowedState>(StringComparer.Ordinal);
        foreach (var url in changes.Back) states[url] = FollowedState.There;
        foreach (var url in changes.Gone) states[url] = FollowedState.Gone;
        foreach (var url in changes.Missing.Take(MaxQuestions)) // the others are asked about the next day
            if (await IsAvailable(url, ct) is { } available) states[url] = available ? FollowedState.NotInList : FollowedState.Gone;

        if (ct.IsCancellationRequested || Fresh(list) is not { } still) return; // stopped following while YouTube was asked
        // A list that was believed stays believed until all its missing songs were asked about.
        var shortDays = changes.Missing.All(states.ContainsKey) ? 0 : still.ShortDays;
        (still.LastTriedUtcMs, still.LastCheckedUtcMs, still.ShortDays, still.FailedDays) = (now, now, shortDays, 0);
        var listed = read.Entries.Select(e => e.Url).ToHashSet(StringComparer.Ordinal);
        var items = _db.GetFollowedItems(list.Id);
        foreach (var item in items)
        {
            if (states.TryGetValue(item.Url, out var state)) item.State = (int)state;
            if (listed.Contains(item.Url)) item.LastSeenUtcMs = now;
        }
        items.AddRange(changes.New.Select(e => NewItem(still, e, now)));
        JoinKnown(playlist, items);
        _db.SaveFollow(still, items);
        Changed?.Invoke(playlist.Id);
        if (still.AutoAdd) await AddAsync(still, playlist, byItself: true, ct);
    }

    /// <summary>Downloads the songs that were found and puts them into the playlist.</summary>
    public async Task AddPendingAsync(Guid playlistId, CancellationToken ct)
    {
        if (For(playlistId) is not { } list || PlaylistOf(list) is not { } playlist) return;
        if (_db.LoadFailed) { ToastService.Instance.Show(L("Library_PartlyRead"), ToastType.Warning, scope: "follow"); return; }
        if (!_download.DownloadsEnabled) { ToastService.Instance.Show(L("Main_DownloadsDisabled"), ToastType.Warning, scope: "follow"); return; }
        if (await _download.EnsureConsentAsync()) await AddAsync(list, playlist, byItself: false, ct);
    }

    // The list is not saved in the download queue: after a crash that would import all of it, removed songs too. What is left stays pending.
    private async Task AddAsync(FollowedListRecord list, Playlist playlist, bool byItself, CancellationToken ct)
    {
        if (_db.LoadFailed) return;
        var items = _db.GetFollowedItems(list.Id).Where(i => i.Offered && (!byItself || i.Tries < MaxTries)).ToList();
        JoinKnown(playlist, items);
        _db.SaveFollow(list, items);
        var todo = items.Where(i => i.Pending).ToList();
        if (todo.Count == 0) { Changed?.Invoke(playlist.Id); return; }

        var started = 0;
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, _stop.Token);
        var stopped = await _download.DownloadListedAsync(list.ListId, todo.Select(EntryOf).ToList(), linked.Token,
            onTrackReady: track =>
            {
                Join(playlist, todo.First(i => i.Url == track.Url), track);
                SongAdded?.Invoke(track);
                Changed?.Invoke(playlist.Id);
            },
            onTrackStarted: (_, number, _) => started = number);

        var found = _download.FindInLibrary(todo.Select(EntryOf));
        for (var i = 0; i < todo.Count; i++)
        {
            if (!todo[i].Pending) continue;
            if (found[i] is { } track) Join(playlist, todo[i], track);
            else if (i < (stopped ? started - 1 : started)) Change(todo[i], saved => saved.Tries++); // the one that was stopped did not fail
        }
        Changed?.Invoke(playlist.Id);

        void Join(Playlist into, FollowedItemRecord item, Track track)
        {
            _playlists.AddTrack(into.Id, track);
            item.Pending = false;
            Change(item, saved => saved.Pending = false);
        }
        // On what is saved now: "Not now" or a check may have changed the song while others were downloading.
        void Change(FollowedItemRecord item, Action<FollowedItemRecord> change)
        {
            if (Fresh(list) is not { } still || _db.GetFollowedItems(list.Id).FirstOrDefault(i => i.Key == item.Key) is not { } saved) return;
            change(saved);
            _db.SaveFollow(still, [saved]);
        }
    }

    private Playlist? PlaylistOf(FollowedListRecord list) => Guid.TryParse(list.PlaylistId, out var id) ? _playlists.GetById(id) : null;
    /// <summary>The list as it is saved now, or null when it is not followed any more: saving an old copy would bring it back.</summary>
    private FollowedListRecord? Fresh(FollowedListRecord list) => _db.GetFollowedLists().FirstOrDefault(l => l.Id == list.Id);
    private Task<PlaylistReading> ReadAsync(string url, CancellationToken ct) => Task.Run(() => _download.ReadPlaylistAsync(url, 0, ct), CancellationToken.None);

    private static FollowedItemRecord NewItem(FollowedListRecord list, PlaylistEntry entry, long now) =>
        new() { Key = list.Id + "|" + entry.Url, FollowId = list.Id, Url = entry.Url, Title = entry.Title, Channel = entry.Artist, FirstSeenUtcMs = now, LastSeenUtcMs = now, Pending = true };

    private static PlaylistEntry EntryOf(FollowedItemRecord item) => new(item.Title, item.Channel, item.Url, TrackSource.YouTube, DownloadService.YouTubeThumbnail(item.Url), Named: true);

    /// <summary>Pending songs the library has, also under another link, join the playlist in the order of the list.</summary>
    private void JoinKnown(Playlist playlist, IEnumerable<FollowedItemRecord> items)
    {
        var pending = items.Where(i => i.Offered).ToList();
        if (pending.Count == 0 || _db.LoadFailed) return;
        var known = new List<Track>();
        foreach (var (item, track) in pending.Zip(_download.FindInLibrary(pending.Select(EntryOf))))
            if (track != null) { known.Add(track); item.Pending = false; }
        _playlists.AddTracks(playlist.Id, known);
    }
}
