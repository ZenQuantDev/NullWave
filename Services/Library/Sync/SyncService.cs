using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Models;
using Serilog;

namespace NullWave.Services.Sync;

/// <summary>Library sync with the real library: what is sent, what is taken over, one transaction for each run. All methods run on the UI thread, like the playlists.</summary>
public sealed class SyncService
{
    private readonly DatabaseService _db;
    private readonly LibraryService _library;
    private readonly PlaylistService _playlists;
    private readonly PreferencesService _prefs;
    private readonly TimeProvider _clock;
    private readonly string _keyId;
    private readonly string _counterFile;
    private readonly System.Threading.Lock _gate = new();
    private SyncBook? _book;

    /// <summary>Uses the settings that came from another device (theme, equalizer). Set by the app.</summary>
    public Action<IReadOnlyDictionary<string, object?>>? UseSettings { get; set; }

    /// <summary>Something was taken over, asked or answered.</summary>
    public event Action? Changed;

    /// <param name="keyHash">This device's own public key hash.</param>
    public SyncService(DatabaseService db, LibraryService library, PlaylistService playlists, PreferencesService prefs, string keyHash, TimeProvider? clock = null)
    {
        (_db, _library, _playlists, _prefs, _clock) = (db, library, playlists, prefs, clock ?? TimeProvider.System);
        _keyId = Convert.ToHexStringLower(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(keyHash)))[..12];
        _counterFile = Path.Combine(Path.GetDirectoryName(db.DbPath)!, "sync-counter");
        library.TrackMerged += (old, kept) =>
        {
            try { if (InUse) Change(book => { book.SongReplaced(old, kept.Id); return new SyncResult(); }); }
            catch (Exception ex) { Log.Warning(ex, "[Sync] A joined song was not noted"); } // the other device will ask about it
        };
    }

    private long Now => _clock.GetUtcNow().ToUnixTimeMilliseconds();
    private PairedDevice? Find(string keyHash) => _prefs.Current.PairedDevices.FirstOrDefault(d => d.KeyHash == keyHash);

    /// <summary>What is synced with a device. Nothing for a friend's device, and nothing while the library could not be read.</summary>
    public SyncKinds KindsOf(string keyHash) => !_db.LoadFailed && Find(keyHash) is { IsMine: true } device ? device.Sync : SyncKinds.None;

    /// <summary>The library could not be read whole: nothing is synced until the next start.</summary>
    public bool IsPartlyRead => _db.LoadFailed;

    private SyncKinds AllKinds => _prefs.Current.PairedDevices.Where(d => d.IsMine).Aggregate(SyncKinds.None, (all, d) => all | d.Sync);
    private bool InUse => _book != null || AllKinds != SyncKinds.None;

    /// <summary>The preview for this device was accepted, and the library was not replaced by a backup since then.</summary>
    public bool IsAccepted(string keyHash) => Find(keyHash)?.SyncAccepted == Book.Me;

    // ---- The table ----

    private SyncBook Book => _book ??= Load();

    private SyncBook Load()
    {
        string NewId() => _keyId[..8] + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(4));
        var saved = _db.LoadSync();
        if (saved == null) return new SyncBook(NewId(), _keyId);
        var file = ReadCounter();
        if (saved.PlaysId == _keyId && file.Me == saved.Me && file.Counter <= saved.Counter) return saved;

        // A backup was restored, or the folder was copied from another PC: the others know more about this id than this library does.
        Log.Information("[Sync] The library was replaced; sync starts over");
        var old = saved.AsNewDevice(NewId());
        var fresh = new SyncBook(old.Me, _keyId) { Items = old.Items, Plays = old.Plays, Links = old.Links, Joined = old.Joined };
        _db.SaveSync(fresh, [], [], [], all: true);
        WriteCounter(fresh);
        return fresh;
    }

    private (string? Me, long Counter) ReadCounter()
    {
        try { return File.ReadAllText(_counterFile).Split(' ') is [var me, var count] && long.TryParse(count, out var counter) ? (me, counter) : (null, 0); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return (null, 0); }
    }

    private void WriteCounter(SyncBook book)
    {
        try { File.WriteAllText(_counterFile, $"{book.Me} {book.Counter}"); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log.Warning("[Sync] The counter was not saved: {Error}", ex.GetType().Name); }
    }

    // ---- The library as sync sees it ----

    private static long Ms(DateTime? time) => time is { } t ? new DateTimeOffset(DateTime.SpecifyKind(t, DateTimeKind.Utc)).ToUnixTimeMilliseconds() : 0;

    private SyncLive Live()
    {
        var live = new SyncLive();
        foreach (var t in _library.GetAll())
            live.Songs[t.Id] = new SyncSong(new SongCard(t.Id, t.Title, t.Artist, t.Duration.TotalSeconds)
            {
                Hash = t.ContentHash, Recording = t.MbRecordingId, Acoust = t.AcoustId, Url = UrlGuard.IsPublicHttp(t.Url) ? t.Url : null, Last = Ms(t.LastPlayed),
            }, t.IsFavorite, t.PlayCount);
        foreach (var p in _playlists.GetAll().Where(p => !p.IsSmart)) live.Lists[p.Id] = new SyncList(p.Name, p.Description, p.Tracks.Select(t => t.Id).ToList());
        foreach (var (group, setting) in SyncSettings.Read(_prefs.Current)) live.Settings[group] = setting;
        return live;
    }

    // Everything goes through here: work on a copy, save it with the library in one transaction, then show it.
    private SyncResult Change(Func<SyncBook, SyncResult> change, SyncLive? live = null)
    {
        lock (_gate) return ChangeLocked(change, live); // duplicates may be joined on another thread
    }

    private SyncResult ChangeLocked(Func<SyncBook, SyncResult> change, SyncLive? live)
    {
        var next = Book.Copy();
        var result = change(next);
        if (next.Items.Changed.Count + next.Plays.Changed.Count + next.Links.Changed.Count + next.Questions.Changed.Count + next.Joined.Changed.Count == 0) return result;

        var plays = result.Songs.Count > 0 ? next.Sums() : [];
        // The favorite only when its row changed now: an old row, from before favorites were unticked, is not written back.
        var songs = _library.GetAll().Where(t => result.Songs.Contains(t.Id)).Select(t =>
            new SyncedSong(t, next.FavoriteChanged(t.Id) ?? t.IsFavorite, Math.Max(plays.GetValueOrDefault(t.Id), t.PlayCount), Later(t.LastPlayed, result.LastPlayed.GetValueOrDefault(t.Id)))).ToList();
        next.Saved(); // also when changes only came in, or a restored backup would pass for the newest state
        _playlists.UseSynced(live == null ? [] : next.ListsOf(result.Lists, live), _library.GetAll().ToDictionary(t => t.Id), (save, delete) => _db.SaveSync(next, save, delete, songs));
        _book = next.Copy(); // without the marks of what is saved now
        WriteCounter(next);
        if (songs.Count > 0) _library.UseSynced(songs);

        var settings = result.Settings.SelectMany(s => SyncSettings.Parse(s.Key, s.Value) ?? new Dictionary<string, object?>()).ToDictionary(s => s.Key, s => s.Value);
        if (settings.Count > 0) UseSettings?.Invoke(settings);
        foreach (var id in result.DeleteSongs) _library.Remove(id, recycleFile: true); // NullWave's own downloads go to the recycle bin; the user's files stay
        return result;
    }

    private static DateTime? Later(DateTime? ours, long theirs) => theirs > Ms(ours) ? DateTimeOffset.FromUnixTimeMilliseconds(theirs).UtcDateTime : ours;

    /// <summary>Notes what the user changed. True when there was something the other devices do not know.</summary>
    public bool Scan()
    {
        if (AllKinds is var kinds && (kinds == SyncKinds.None || _db.LoadFailed)) return false;
        var before = Book;
        var live = Live();
        Change(book => { book.Scan(live, kinds, Now); return new SyncResult(); });
        return Book != before;
    }

    // ---- With another device ----

    /// <summary>What a device may have; null when sync with it is off.</summary>
    public async Task<byte[]?> GiveAsync(string keyHash)
    {
        if (KindsOf(keyHash) is var kinds && kinds == SyncKinds.None) return null;
        Scan();
        var snapshot = Book.Snapshot(Live(), keyHash, kinds, Now);
        return await Task.Run(snapshot.Encode);
    }

    /// <summary>What a sync would change here. Nothing is changed.</summary>
    public SyncResult Preview(string keyHash, SyncSnapshot theirs) => Merge(Book.Copy(), keyHash, theirs, Live());

    private SyncResult Merge(SyncBook book, string keyHash, SyncSnapshot theirs, SyncLive live)
    {
        book.Scan(live, AllKinds, Now);
        return book.Merge(theirs, keyHash, live, KindsOf(keyHash), Now);
    }

    /// <summary>The user said yes to the preview: makes a backup, and from now on this device may change the library here. Throws when there is no backup.</summary>
    public async Task AcceptAsync(string keyHash)
    {
        Directory.CreateDirectory(NullWavePaths.BackupsDir);
        var path = Path.Combine(NullWavePaths.BackupsDir, $"before-sync-{UtcTime.FileStamp()}.db");
        await Task.Run(() => _db.BackupToPath(path));
        if (_db.LoadSync() == null) { _db.SaveSync(Book, [], [], []); WriteCounter(Book); } // the id must be the same after a restart
        Update(keyHash, d => d with { SyncAccepted = Book.Me });
    }

    /// <summary>The user says that these two are the same song.</summary>
    public void Join(string keyHash, SongPair pair) => Change(book => { book.Join(keyHash, pair); return new SyncResult(); });

    /// <summary>Takes over what the other device has. Throws when it could not be saved; then nothing changed.</summary>
    public SyncResult Run(string keyHash, SyncSnapshot theirs)
    {
        if (KindsOf(keyHash) == SyncKinds.None || !IsAccepted(keyHash)) throw new InvalidOperationException("Sync with this device was not accepted.");
        var live = Live();
        var result = Change(book => Merge(book, keyHash, theirs, live), live);
        Update(keyHash, d => d with { SyncedUtc = _clock.GetUtcNow().UtcDateTime });
        Log.Information("[Sync] {Lists} playlists and {Songs} songs changed, {Questions} new questions, {Missing} songs not here", result.Lists.Count, result.Songs.Count, result.NewQuestions, result.Missing);
        Changed?.Invoke();
        return result;
    }

    /// <summary>Changes the sync settings of a device.</summary>
    public void Update(string keyHash, Func<PairedDevice, PairedDevice> change)
    {
        _prefs.Update(p => p.PairedDevices = [.. p.PairedDevices.Select(d => d.KeyHash == keyHash ? change(d) : d)]);
        _prefs.Save();
    }

    // ---- Questions ----

    /// <summary>Open questions first, then what was decided by time and can still be taken back.</summary>
    public IReadOnlyList<SyncQuestion> Questions => !InUse ? [] : [.. Book.Questions.Values.OrderBy(q => q.Decided).ThenBy(q => q.Asked)];

    /// <summary>"Artist - Title" of a song that is here.</summary>
    public string? SongName(Guid id) => _library.GetAll().FirstOrDefault(t => t.Id == id) is { } t ? $"{t.Artist} - {t.Title}" : null;

    /// <summary>What this device has for a question; null = deleted here.</summary>
    public string? OursFor(SyncQuestion question) => Book.Items.Find(question.Key)?.Value;

    /// <summary>Answers these questions with "keep it as it is here", in one go. Nothing in the library changes.</summary>
    public void KeepMine(IReadOnlyCollection<string> ids)
    {
        ThrowIfPartlyRead();
        var live = Live();
        Change(book =>
        {
            foreach (var id in ids) book.Answer(id, takeTheirs: false, live, Now);
            return new SyncResult();
        }, live);
        Changed?.Invoke();
    }

    // Unread songs would be noted as taken out. The questions stay open, and the window says that it did not work.
    private void ThrowIfPartlyRead()
    {
        if (IsPartlyRead) throw new InvalidOperationException("The library was read only in part.");
    }

    public void Answer(string id, bool takeTheirs)
    {
        ThrowIfPartlyRead();
        var live = Live();
        Change(book => book.Answer(id, takeTheirs, live, Now), live);
        Changed?.Invoke();
    }
}
