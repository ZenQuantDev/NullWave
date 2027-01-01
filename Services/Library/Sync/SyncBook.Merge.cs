using System;
using System.Collections.Generic;
using System.Linq;
using NullWave.Helpers;

namespace NullWave.Services.Sync;

/// <summary>What a merge changed. The library is not touched yet: see <see cref="SyncBook.ListsOf"/>, <see cref="SyncBook.FavoriteOf"/>, <see cref="SyncBook.Sums"/>.</summary>
public sealed class SyncResult
{
    /// <summary>Songs that both devices have.</summary>
    public int Matched { get; set; }
    /// <summary>Favorites and songs in playlists that are not on this device.</summary>
    public int Missing { get; set; }
    public List<SongPair> Unsure { get; set; } = [];
    /// <summary>What the other device calls the songs in <see cref="Unsure"/>.</summary>
    public Dictionary<Guid, string> Names { get; } = new();

    /// <summary>Playlists to build again, songs whose favorite mark or plays changed, settings groups with their new value.</summary>
    public HashSet<Guid> Lists { get; } = [];
    public HashSet<Guid> Songs { get; } = [];
    public Dictionary<string, string> Settings { get; } = new();
    /// <summary>Songs that were played later there, in ms since 1970.</summary>
    public Dictionary<Guid, long> LastPlayed { get; } = new();
    /// <summary>Songs the user agreed to delete here too.</summary>
    public List<Guid> DeleteSongs { get; } = [];

    // For the preview.
    public int FavoritesAdded { get; set; }
    public int FavoritesRemoved { get; set; }
    public int NewLists { get; set; }
    public int SongsAdded { get; set; }
    public int SongsTakenOut { get; set; }
    public int MorePlays { get; set; }
    public int NewQuestions { get; set; }

    public bool IsNothing => Lists.Count + Songs.Count + Settings.Count + DeleteSongs.Count + NewQuestions == 0;
}

public sealed partial class SyncBook
{
    public const long MaxClockGapMs = 2 * 60 * 1000;
    private const long Day = 24L * 3600 * 1000;
    public const long AnswerWithinMs = 7 * Day;
    public const long KeepCopiesMs = 30 * Day;

    /// <summary>Everything the other device needs. <paramref name="to"/>: its key, for the pairs found with it.</summary>
    public SyncSnapshot Snapshot(SyncLive live, string to, SyncKinds kinds, long now) => new(kinds, now)
    {
        Songs = live.Songs.Values.Select(s => s.Card).ToList(),
        Links = Links.All().Where(l => l.Key.Device == to).ToDictionary(l => l.Key.Theirs, l => l.Value),
        Items = Items.All().Where(i => KindOf(i.Key) is var kind && (kind == SyncKinds.None || kinds.HasFlag(kind))).ToDictionary(i => i.Key, i => i.Value with { Away = false }),
        Plays = kinds.HasFlag(SyncKinds.Plays) ? Plays.All().Select(p => new SyncPlay(p.Key.Song, p.Key.Device, p.Value)).ToList() : [],
        Joined = kinds.HasFlag(SyncKinds.Plays) ? Joined.All().ToDictionary(j => j.Key, j => j.Value) : new Dictionary<Guid, Guid>(),
    };

    /// <summary>Takes over what the other device knows. <see cref="Scan"/> must have run just before.</summary>
    /// <param name="device">The other device's key.</param>
    public SyncResult Merge(SyncSnapshot theirs, string device, SyncLive live, SyncKinds kinds, long now)
    {
        var result = new SyncResult();
        kinds &= theirs.Kinds;
        var clocksAgree = Math.Abs(theirs.Now - now) <= MaxClockGapMs;

        var songs = LinkSongs(theirs, device, live, result);
        var lists = LinkLists(theirs, device, live);
        var missing = new HashSet<Guid>();
        foreach (var (key, item) in theirs.Items)
        {
            if (KindOf(key) is var kind && kind != SyncKinds.None && !kinds.HasFlag(kind)) continue;
            Counter = Math.Max(Counter, SyncVersions.CountOf(item.Versions, Me));
            switch (key[0])
            {
                case 'f':
                    if (songs.TryGetValue(SongOf(key), out var song) && live.Songs.ContainsKey(song)) MergeItem(Fav(song), item, device, clocksAgree, now, result);
                    else if (item.Value == "1") missing.Add(SongOf(key));
                    break;
                case 'l':
                    if (lists.TryGetValue(SongOf(key), out var list)) MergeItem(ListKey(list), item, device, clocksAgree, now, result);
                    break;
                case 'i':
                    var (theirList, theirSong) = PlaceOf(key);
                    if (!lists.TryGetValue(theirList, out list)) break;
                    if (songs.TryGetValue(theirSong, out song) && live.Songs.ContainsKey(song)) MergePlace(list, song, item, result);
                    else if (item.Value != null) missing.Add(theirSong);
                    break;
                default:
                    if (kind == SyncKinds.Settings) MergeItem(key, item, device, clocksAgree, now, result);
                    else if (songs.TryGetValue(SongOf(key), out song)) MergeSong(song, item, device, live, now, result);
                    break;
            }
        }
        result.Missing = missing.Count;
        if (kinds.HasFlag(SyncKinds.Plays)) MergePlays(theirs, device, songs, live, now, result);
        CloseQuestions(now);
        return result;
    }

    // Pairs of before, then those the other device knows, then new ones.
    private Dictionary<Guid, Guid> LinkSongs(SyncSnapshot theirs, string device, SyncLive live, SyncResult result)
    {
        var there = theirs.Songs.Select(c => c.Id).ToHashSet();
        var all = Links.All().Where(l => l.Key.Device == device).ToDictionary(l => l.Key.Theirs, l => l.Value);
        var gone = all.Where(l => !there.Contains(l.Key)).ToLookup(l => l.Value, l => l.Key); // our song → the ids it had there
        var known = new Dictionary<Guid, Guid>();
        var taken = new HashSet<Guid>();
        foreach (var (their, our) in all)
            if (there.Contains(their) && live.Songs.ContainsKey(our) && taken.Add(our)) known[their] = our;
        foreach (var (our, their) in theirs.Links) // seen from there: our id → theirs
            if (there.Contains(their) && live.Songs.ContainsKey(our) && !known.ContainsKey(their) && taken.Add(our)) Link(their, our);

        var (sure, unsure) = SongLinks.Match(live.Songs.Values.Select(s => s.Card).ToList(), theirs.Songs, known);
        foreach (var pair in sure) Link(pair.Theirs, pair.Ours);
        (result.Matched, result.Unsure) = (known.Count, unsure);
        var asked = unsure.Select(p => p.Theirs).ToHashSet();
        foreach (var card in theirs.Songs.Where(c => asked.Contains(c.Id))) result.Names[card.Id] = $"{card.Artist} - {card.Title} ({DurationFormatter.Format(TimeSpan.FromSeconds(card.Seconds))})";
        return all;

        void Link(Guid their, Guid our)
        {
            // The song had another id there, and that one is gone: it was deleted and added again.
            foreach (var old in gone[our])
            {
                all.Remove(old);
                Links.Remove((device, old));
                if (Questions.Find(SongKey(our))?.Device == device) Questions.Remove(SongKey(our));
            }
            known[their] = all[their] = Links[(device, their)] = our;
        }
    }

    /// <summary>The user says that these two are the same song.</summary>
    public void Join(string device, SongPair pair) => Links[(device, pair.Theirs)] = pair.Ours;

    // The same playlist has the same id everywhere, except when both devices had one with this name before they met.
    private Dictionary<Guid, Guid> LinkLists(SyncSnapshot theirs, string device, SyncLive live)
    {
        static string Name(string name) => name.Trim().ToLowerInvariant();
        var known = new Dictionary<Guid, Guid>();
        var open = new List<(Guid Id, string Name)>();
        foreach (var (key, item) in theirs.Items.Where(i => i.Key[0] == 'l'))
        {
            var id = SongOf(key);
            if (Links.TryGetValue((device, id), out var ours)) known[id] = ours;
            else if (theirs.Links.FirstOrDefault(l => l.Value == id).Key is var told && told != default && Items.ContainsKey(ListKey(told))) known[id] = Links[(device, id)] = told;
            else if (Items.ContainsKey(ListKey(id))) known[id] = id;
            else if (ReadList(item.Value) is { } list) open.Add((id, Name(list.Name)));
        }
        var free = live.Lists.Where(l => !known.ContainsValue(l.Key)).OrderBy(l => l.Key).ToLookup(l => Name(l.Value.Name), l => l.Key);
        foreach (var (id, name) in open)
            if (free[name].FirstOrDefault(l => !known.ContainsValue(l)) is var same && same != default) known[id] = Links[(device, id)] = same;
            else known[id] = id;
        return known;
    }

    private void MergeItem(string key, SyncItem theirs, string device, bool clocksAgree, long now, SyncResult result)
    {
        var ours = Items.Find(key);
        var order = SyncVersions.Compare(ours?.Versions ?? "", theirs.Versions);
        if (order == SyncOrder.Ours || (order == SyncOrder.Same && ours!.Value == theirs.Value)) return;
        if (ours != null && ours.Value == theirs.Value) { Items[key] = Both(ours, theirs, theirs); return; }

        // A playlist that is here is never deleted without asking, also when only the other side changed something.
        var deletion = ours != null && key[0] == 'l' && ours.Value != null != (theirs.Value != null) && (order == SyncOrder.Both || ours.Value != null);
        if (order == SyncOrder.Same) Put(key, Newer(ours!, theirs), result);
        else if (order == SyncOrder.Theirs && !deletion) Put(key, theirs, result);
        else if (!deletion && clocksAgree && Questions.TryGetValue(key, out var open) && open.Versions == theirs.Versions && now - open.Asked >= AnswerWithinMs)
        {
            var winner = Newer(ours!, theirs);
            var loser = winner == theirs ? ours! : theirs;
            Put(key, Both(ours!, theirs, winner), result);
            var id = $"{key}|{now}";
            Questions[id] = new SyncQuestion(id, key, device, loser.Value, loser.Versions, loser.At, open.Asked, now);
        }
        else Ask(key, theirs, device, now, result);
    }

    private void Ask(string key, SyncItem theirs, string device, long now, SyncResult result)
    {
        if (Questions.TryGetValue(key, out var open) && (open.Versions == theirs.Versions || SyncVersions.Compare(open.Versions, theirs.Versions) is SyncOrder.Ours or SyncOrder.Both)) return; // that one first
        Questions[key] = new SyncQuestion(key, key, device, theirs.Value, theirs.Versions, theirs.At, now);
        result.NewQuestions++;
    }

    // Nothing is lost whatever happens here, so it never asks: a song that one side moved and the other took out stays, and of two places the newer one counts.
    private void MergePlace(Guid list, Guid song, SyncItem theirs, SyncResult result)
    {
        var key = Place(list, song);
        var ours = Items.Find(key);
        var next = SyncVersions.Compare(ours?.Versions ?? "", theirs.Versions) switch
        {
            SyncOrder.Ours => ours!,
            SyncOrder.Theirs => theirs,
            SyncOrder.Same => ours!.Value == theirs.Value ? ours : Newer(ours, theirs),
            _ => Both(ours!, theirs, Newer(ours!, theirs)),
        };
        if (next == ours) return;
        Items[key] = next with { Away = false };
        if (next.Value == ours?.Value) return;
        result.Lists.Add(list);
        if (ours?.Value == null) result.SongsAdded++;
        else if (next.Value == null) result.SongsTakenOut++;
    }

    private void MergeSong(Guid song, SyncItem theirs, string device, SyncLive live, long now, SyncResult result)
    {
        var key = SongKey(song);
        var ours = Items.Find(key);
        var order = SyncVersions.Compare(ours?.Versions ?? "", theirs.Versions);
        if (order is SyncOrder.Ours || (order == SyncOrder.Same && ours!.Value == theirs.Value)) return;
        if (!live.Songs.ContainsKey(song))
        {
            // Not here any more, so there is nothing to decide. "Kept" wins, because it deletes nothing on the next device.
            var kept = order != SyncOrder.Theirs && ours!.Value == Kept ? ours : theirs;
            Items[key] = (ours == null ? theirs : Both(ours, theirs, kept)) with { Away = true };
        }
        else if (theirs.Value == Gone) Ask(key, theirs, device, now, result);
        else Items[key] = ours == null ? theirs : Both(ours, theirs, theirs);
    }

    private void MergePlays(SyncSnapshot theirs, string from, Dictionary<Guid, Guid> songs, SyncLive live, long now, SyncResult result)
    {
        foreach (var card in theirs.Songs)
            if (songs.TryGetValue(card.Id, out var played) && live.Songs.TryGetValue(played, out var here)
                && card.Last > here.Card.Last && card.Last <= now + MaxClockGapMs) // a time from the future is a wrong clock there
            {
                result.LastPlayed[played] = card.Last;
                result.Songs.Add(played);
            }
        foreach (var (song, device, count) in theirs.Plays)
        {
            if (OurSong(song) is not { } ours) continue;
            var known = Plays.Find((song, device));
            if (known >= count) continue;
            result.MorePlays += count - known;
            Plays[(song, device)] = count;
            result.Songs.Add(ours);
        }

        // Which of the songs here a row counts for; null when none does.
        Guid? OurSong(Guid id)
        {
            var mine = Resolve(id);
            if (live.Songs.ContainsKey(mine)) return mine;
            // Not met yet. The sender's ids for this song: the id itself, what it was joined into there, and what was joined into it.
            var ids = new List<Guid> { id };
            for (var i = 0; i < ids.Count && ids.Count < 100; i++)
                if (theirs.Joined.TryGetValue(ids[i], out var next) && !ids.Contains(next)) ids.Add(next);
            ids.AddRange(theirs.Joined.Where(j => j.Value == id).Select(j => j.Key));
            foreach (var theirId in ids)
            {
                mine = songs.TryGetValue(theirId, out var linked) || Links.TryGetValue((from, theirId), out linked) ? Resolve(linked) : Resolve(theirId);
                if (!live.Songs.ContainsKey(mine)) continue;
                Joined[id] = mine;
                result.Songs.Add(mine); // a row already known may count for this song only now
                return mine;
            }
            return null;
        }
    }

    private void Put(string key, SyncItem item, SyncResult result)
    {
        var before = Items.Find(key)?.Value;
        Items[key] = item with { Away = false };
        if (before == item.Value) return;
        switch (key[0])
        {
            case 'f':
                if (item.Value != (before ?? "0")) { if (item.Value == "1") result.FavoritesAdded++; else result.FavoritesRemoved++; }
                result.Songs.Add(SongOf(key));
                break;
            case 'l':
                if (before == null) result.NewLists++;
                result.Lists.Add(SongOf(key));
                break;
            default: result.Settings[key[4..]] = item.Value!; break;
        }
    }

    // The same result on every device and in every order: what is there before what is not, then the later one, then the text.
    private static SyncItem Newer(SyncItem a, SyncItem b)
    {
        if (a.Value == null != (b.Value == null)) return a.Value == null ? b : a;
        if (a.At != b.At) return a.At > b.At ? a : b;
        return string.CompareOrdinal(a.Value, b.Value) >= 0 ? a : b;
    }

    private static SyncItem Both(SyncItem a, SyncItem b, SyncItem winner) =>
        winner with { Versions = SyncVersions.Merge(a.Versions, b.Versions), At = a.Value == b.Value ? Math.Max(a.At, b.At) : winner.At, Away = false };

    // ---- Questions ----

    // A question ends when this device knows what the other one knew: somebody answered it, here or there.
    private void CloseQuestions(long now)
    {
        foreach (var (id, question) in Questions.All())
            if (question.Decided > 0 ? now - question.Decided > KeepCopiesMs
                : SyncVersions.Compare(Items.Find(question.Key)?.Versions ?? "", question.Versions) is SyncOrder.Ours or SyncOrder.Same) Questions.Remove(id);
    }

    /// <summary>The user decided. For a question that was decided by time, "theirs" is the version that lost.</summary>
    public SyncResult Answer(string id, bool takeTheirs, SyncLive live, long now)
    {
        var result = new SyncResult();
        if (!Questions.TryGetValue(id, out var question)) return result;
        Questions.Remove(id);
        if (question.Decided > 0 && !takeTheirs) return result;

        Scan(live, SyncKinds.All, now);
        var (key, ours) = (question.Key, Items.Find(question.Key));
        var value = takeTheirs ? question.Value : key.StartsWith("song:", StringComparison.Ordinal) ? Kept : ours?.Value;
        var versions = SyncVersions.Raise(SyncVersions.Merge(ours?.Versions ?? "", question.Versions), Me, ++Counter);
        var item = new SyncItem(value, versions, Math.Max(now, Math.Max(ours?.At ?? 0, question.At) + 1));
        if (key.StartsWith("song:", StringComparison.Ordinal))
        {
            var here = live.Songs.ContainsKey(SongOf(key));
            Items[key] = item with { Away = takeTheirs || !here };
            if (takeTheirs && here) result.DeleteSongs.Add(SongOf(key));
        }
        else Put(key, item, result);
        CloseQuestions(now);
        return result;
    }
}
