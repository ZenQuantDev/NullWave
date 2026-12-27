using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;

namespace NullWave.Services.Sync;

[Flags]
public enum SyncKinds { None = 0, Favorites = 1, Playlists = 2, Plays = 4, Settings = 8, All = 15 }

/// <summary>One synced thing. The key says what it is (docs/guides/14-library-sync.md).</summary>
/// <param name="At">When it was changed, in ms since 1970. Only used where the newer change wins.</param>
/// <param name="Away">Only for songs, never sent: the song is not in this library.</param>
public sealed record SyncItem(string? Value, string Versions, long At, bool Away = false);

/// <summary>The other device has something else for this key, and the user decides. <paramref name="Decided"/> above 0: it was decided by time, and this is the version that lost.</summary>
public sealed record SyncQuestion(string Id, string Key, string Device, string? Value, string Versions, long At, long Asked, long Decided = 0);

public sealed record SyncList(string Name, string? Description, IReadOnlyList<Guid> Songs);
public sealed record SyncSong(SongCard Card, bool Favorite, int Plays);
/// <param name="IsDefault">Never changed by the user: not worth sending.</param>
public sealed record SyncSetting(string Value, bool IsDefault);

/// <summary>The library as sync sees it.</summary>
public sealed class SyncLive
{
    public Dictionary<Guid, SyncSong> Songs { get; } = new();
    public Dictionary<Guid, SyncList> Lists { get; } = new();
    public Dictionary<string, SyncSetting> Settings { get; } = new();
}

/// <summary>A dictionary that remembers which keys changed, so that only those are written.</summary>
public sealed class SyncTable<TKey, TValue> where TKey : notnull
{
    private readonly Dictionary<TKey, TValue> _rows;
    public HashSet<TKey> Changed { get; } = new();

    public SyncTable() => _rows = new();
    public SyncTable(IEnumerable<KeyValuePair<TKey, TValue>> rows) => _rows = new(rows);

    public TValue this[TKey key] { get => _rows[key]; set { _rows[key] = value; Changed.Add(key); } }
    public bool TryGetValue(TKey key, [System.Diagnostics.CodeAnalysis.MaybeNullWhen(false)] out TValue value) => _rows.TryGetValue(key, out value);
    public TValue? Find(TKey key) => _rows.GetValueOrDefault(key);
    public bool ContainsKey(TKey key) => _rows.ContainsKey(key);
    public void Remove(TKey key) { if (_rows.Remove(key)) Changed.Add(key); }
    public int Count => _rows.Count;
    public Dictionary<TKey, TValue>.ValueCollection Values => _rows.Values;
    /// <summary>A copy, so that rows may be changed while it is read.</summary>
    public List<KeyValuePair<TKey, TValue>> All() => [.. _rows];
}

/// <summary>What this device knows about everything that is synced. No database and no network: changes are made on a <see cref="Copy"/>, saved, and only then used.</summary>
public sealed partial class SyncBook
{
    private const double Gap = 1024;
    private const double SmallestGap = 1e-6;
    private static readonly JsonSerializerOptions Json = new() { DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull };

    /// <summary>This device in the counters. A new one after a restored backup.</summary>
    public string Me { get; }
    /// <summary>This device in the play counts. Stays the same after a restored backup, or the restored plays would count twice.</summary>
    public string PlaysId { get; }
    public long Counter { get; private set; }

    public SyncTable<string, SyncItem> Items { get; init; } = new();
    public SyncTable<(Guid Song, string Device), int> Plays { get; init; } = new();
    /// <summary>(device, their song or playlist) → ours.</summary>
    public SyncTable<(string Device, Guid Theirs), Guid> Links { get; init; } = new();
    public SyncTable<string, SyncQuestion> Questions { get; init; } = new();
    /// <summary>A song id that counts for another song here: a copy that was joined, or the id a device that counted plays
    /// has for it. A play row keeps the id it was counted under, on every device, and is added up when read: moved or
    /// added into another row, the same plays counted twice on the next device.</summary>
    public SyncTable<Guid, Guid> Joined { get; init; } = new();

    public SyncBook(string me, string playsId, long counter = 0) => (Me, PlaysId, Counter) = (me, playsId, counter);

    public SyncBook Copy() => new(Me, PlaysId, Counter)
    {
        Items = new(Items.All()), Plays = new(Plays.All()), Links = new(Links.All()), Questions = new(Questions.All()), Joined = new(Joined.All()),
    };

    /// <summary>For a restored library: starts over, so that the others do not take away what was restored. Pairs and plays stay.</summary>
    public SyncBook AsNewDevice(string me) => new(me, PlaysId)
    {
        Items = new(Items.All().Where(i => i.Value.Away)), // songs that were gone before the backup too: not deleted a second time
        Plays = new(Plays.All()), Links = new(Links.All()), Joined = new(Joined.All()),
    };

    // ---- Keys and values ----

    private static string Fav(Guid song) => $"fav:{song:N}";
    private static string SongKey(Guid song) => $"song:{song:N}";
    private static string ListKey(Guid list) => $"list:{list:N}";
    private static string Place(Guid list, Guid song) => $"in:{list:N}:{song:N}";

    /// <summary>The song of a "fav" or "song" key, the playlist of a "list" key.</summary>
    public static Guid SongOf(string key) => Guid.ParseExact(key.AsSpan(key.IndexOf(':') + 1), "N");
    private static (Guid List, Guid Song) PlaceOf(string key) => (Guid.ParseExact(key.AsSpan(3, 32), "N"), Guid.ParseExact(key.AsSpan(36), "N"));

    private const string Gone = "gone", Kept = "kept";

    private sealed record ListValue(string N, string? D);
    internal static string Text(string name, string? description) => JsonSerializer.Serialize(new ListValue(name, string.IsNullOrWhiteSpace(description) ? null : description), Json);

    /// <summary>Name and description out of the value of a "list" row; null when it is not one.</summary>
    public static (string Name, string? Description)? ReadList(string? value)
    {
        try { return value != null && JsonSerializer.Deserialize<ListValue>(value) is { N: { } name } list ? (name, list.D) : null; }
        catch (JsonException) { return null; }
    }

    private static string Rank(double place) => place.ToString("R", CultureInfo.InvariantCulture);
    private static double Rank(string place) => double.Parse(place, CultureInfo.InvariantCulture);

    private static SyncKinds KindOf(string key) => key[0] switch { 'f' => SyncKinds.Favorites, 'l' or 'i' => SyncKinds.Playlists, 's' when key.StartsWith("set:", StringComparison.Ordinal) => SyncKinds.Settings, _ => SyncKinds.None };

    private void Bump(string key, string? value, long now, bool away = false)
    {
        var old = Items.Find(key);
        if (Questions.Find(key) is { } open && open.Value == value) Questions.Remove(key); // done by hand what the other side has: that is the answer
        // Later than the change before it, also when the clock was set back.
        Items[key] = new SyncItem(value, SyncVersions.Raise(old?.Versions ?? "", Me, ++Counter), Math.Max(now, (old?.At ?? 0) + 1), away);
    }

    // ---- Scan ----

    /// <summary>Notes what the user changed since the last scan. Must run before anything is sent or taken over.</summary>
    public void Scan(SyncLive live, SyncKinds kinds, long now)
    {
        if (live.Songs.Count == 0) return; // nothing to sync, or it could not be read: never "all deleted"

        foreach (var (id, _) in Joined.All().Where(j => live.Songs.ContainsKey(j.Key)).ToList()) Joined.Remove(id); // it came back (undo): its plays are its own again

        foreach (var id in Links.All().Select(l => l.Value).Distinct())
        {
            if (live.Lists.ContainsKey(id) || Items.ContainsKey(ListKey(id))) continue; // a playlist's pair
            var row = Items.Find(SongKey(id));
            var here = live.Songs.ContainsKey(id);
            if (!here && row?.Away != true) Bump(SongKey(id), Gone, now, away: true);
            else if (here && row?.Away == true) Bump(SongKey(id), Kept, now);
        }

        if (kinds.HasFlag(SyncKinds.Favorites))
            foreach (var (id, song) in live.Songs)
                if (song.Favorite != (Items.Find(Fav(id))?.Value == "1")) Bump(Fav(id), song.Favorite ? "1" : "0", now);

        if (kinds.HasFlag(SyncKinds.Plays))
        {
            var known = Sums();
            foreach (var (id, song) in live.Songs)
                if (song.Plays - known.GetValueOrDefault(id) is > 0 and var more) Plays[(id, PlaysId)] = Plays.Find((id, PlaysId)) + more;
        }

        if (kinds.HasFlag(SyncKinds.Settings))
            foreach (var (name, setting) in live.Settings)
                if (Items.Find("set:" + name) is { } row ? row.Value != setting.Value : !setting.IsDefault) Bump("set:" + name, setting.Value, now);

        if (kinds.HasFlag(SyncKinds.Playlists)) ScanLists(live, now);
    }

    private void ScanLists(SyncLive live, long now)
    {
        foreach (var (key, item) in Items.All())
            if (item.Value != null && key.StartsWith("list:", StringComparison.Ordinal) && !live.Lists.ContainsKey(SongOf(key))) Bump(key, null, now);

        var places = Places();
        foreach (var (id, list) in live.Lists)
        {
            if (Items.Find(ListKey(id))?.Value is var old && Text(list.Name, list.Description) is var text && old != text) Bump(ListKey(id), text, now);
            ScanPlaces(id, list.Songs.Distinct().Where(live.Songs.ContainsKey).ToList(), places[id].Where(p => live.Songs.ContainsKey(p.Song)).ToList(), now);
        }
    }

    private ILookup<Guid, (Guid Song, SyncItem Item)> Places() => Items.All().Where(i => i.Value.Value != null && i.Key.StartsWith("in:", StringComparison.Ordinal))
        .Select(i => (Key: PlaceOf(i.Key), Item: i.Value)).ToLookup(p => p.Key.List, p => (p.Key.Song, p.Item));

    // Two devices may give two songs the same place; the older change comes first, on every device.
    private static IEnumerable<Guid> InOrder(IEnumerable<(Guid Song, SyncItem Item)> places) =>
        places.OrderBy(p => Rank(p.Item.Value!)).ThenBy(p => p.Item.At).ThenBy(p => p.Item.Versions, StringComparer.Ordinal).Select(p => p.Song);

    // Songs that kept their order keep their place; the others get one between their neighbours. So a moved song is one change, not a hundred.
    private void ScanPlaces(Guid list, List<Guid> songs, List<(Guid Song, SyncItem Item)> known, long now)
    {
        var here = songs.ToHashSet();
        foreach (var (song, _) in known.Where(k => !here.Contains(k.Song))) Bump(Place(list, song), null, now);

        var before = InOrder(known.Where(k => here.Contains(k.Song))).Select((song, i) => (song, i)).ToDictionary(p => p.song, p => p.i);
        var ranks = known.ToDictionary(k => k.Song, k => Rank(k.Item.Value!));
        var stay = LongestRise(songs.Where(before.ContainsKey).ToList(), before);
        var place = songs.Select(s => stay.Contains(s) ? ranks[s] : (double?)null).ToArray();
        var crowded = false;
        for (var i = 0; i < place.Length; i++)
        {
            if (place[i] != null) continue;
            var end = Array.FindIndex(place, i, p => p != null);
            if (end < 0) end = place.Length;
            var (left, right) = (i > 0 ? place[i - 1] : null, end < place.Length ? place[end] : null);
            var step = left != null && right != null ? (right.Value - left.Value) / (end - i + 1) : Gap;
            crowded |= step < SmallestGap;
            var start = left ?? (right ?? (end - i + 1) * Gap) - (end - i + 1) * step;
            for (var k = i; k < end; k++) place[k] = start + (k - i + 1) * step;
            i = end;
        }
        for (var i = 0; i < songs.Count; i++)
        {
            var rank = Rank(crowded ? (i + 1) * Gap : place[i]!.Value);
            if (Items.Find(Place(list, songs[i]))?.Value != rank) Bump(Place(list, songs[i]), rank, now);
        }
    }

    // The most songs that are still in the order they were in.
    private static HashSet<Guid> LongestRise(List<Guid> songs, Dictionary<Guid, int> before)
    {
        var tails = new List<int>(); // index into songs of the smallest end of a run of each length
        var previous = new int[songs.Count];
        for (var i = 0; i < songs.Count; i++)
        {
            var (low, high) = (0, tails.Count);
            while (low < high)
            {
                var middle = (low + high) / 2;
                if (before[songs[tails[middle]]] < before[songs[i]]) low = middle + 1; else high = middle;
            }
            previous[i] = low > 0 ? tails[low - 1] : -1;
            if (low == tails.Count) tails.Add(i); else tails[low] = i;
        }
        var stay = new HashSet<Guid>();
        for (var i = tails.Count > 0 ? tails[^1] : -1; i >= 0; i = previous[i]) stay.Add(songs[i]);
        return stay;
    }

    // ---- What the library should look like ----

    /// <summary>These playlists as the table has them; null = deleted.</summary>
    public Dictionary<Guid, SyncList?> ListsOf(IReadOnlyCollection<Guid> lists, SyncLive live)
    {
        var places = lists.Count > 0 ? Places() : null;
        return lists.ToDictionary(id => id, id => ReadList(Items.Find(ListKey(id))?.Value) is { } head
            ? new SyncList(head.Name, head.Description, InOrder(places![id]).Where(live.Songs.ContainsKey).ToList()) : null);
    }

    public bool? FavoriteOf(Guid song) => Items.Find(Fav(song)) is { } row ? row.Value == "1" : null;

    /// <summary>The favorite mark of a song whose row changed since the last save; null when it did not.</summary>
    public bool? FavoriteChanged(Guid song) => Items.Changed.Contains(Fav(song)) ? FavoriteOf(song) : null;

    /// <summary>Counts every save, so that a restored library has a lower number than the one on disk.</summary>
    public void Saved() => Counter++;

    /// <summary>The plays of every song on all devices together.</summary>
    public Dictionary<Guid, int> Sums() => Plays.All().GroupBy(p => Resolve(p.Key.Song)).ToDictionary(g => g.Key, g => g.Sum(p => p.Value));

    /// <summary>The song an id counts for now.</summary>
    private Guid Resolve(Guid id)
    {
        for (var steps = 0; steps < 100 && Joined.TryGetValue(id, out var next); steps++) id = next;
        return id;
    }

    /// <summary>Two copies of a song became one here: its pairs move to the one that stays, and its plays count there.</summary>
    public void SongReplaced(Guid old, Guid kept)
    {
        if (old == kept) return;
        Joined.Remove(kept);
        foreach (var (key, ours) in Links.All().Where(l => l.Value == old))
            if (Links.All().Any(l => l.Key.Device == key.Device && l.Value == kept)) Links.Remove(key); else Links[key] = kept;
        Joined[old] = kept;
    }
}
