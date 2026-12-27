using System;
using System.Collections.Generic;
using System.Linq;
using NullWave.Services.Sync;
using Xunit;

namespace NullWave.Tests;

/// <summary>Library sync without a database and a network: made-up libraries that meet each other.</summary>
public sealed class SyncBookTests
{
    private const long Day = 24L * 3600 * 1000;
    private long _now = 1_800_000_000_000;

    /// <summary>A device: its library and its table. What the merge says is done to the library as the app does it.</summary>
    private sealed class Device(string name)
    {
        public string Name => name;
        public SyncBook Book = new(name, name);
        public readonly SyncLive Live = new();
        public SyncKinds Kinds = SyncKinds.All;
        public long ClockOff;

        public Guid Song(string title)
        {
            var id = Guid.NewGuid();
            Live.Songs[id] = new SyncSong(new SongCard(id, title, "Band", 200), false, 0);
            return id;
        }

        public Guid Id(string title) => Live.Songs.First(s => s.Value.Card.Title == title).Key;
        public bool Has(string title) => Live.Songs.Any(s => s.Value.Card.Title == title);
        public void Favorite(string title, bool on = true) => Live.Songs[Id(title)] = Live.Songs[Id(title)] with { Favorite = on };
        public bool IsFavorite(string title) => Live.Songs[Id(title)].Favorite;
        public void Play(string title, int times = 1) => Live.Songs[Id(title)] = Live.Songs[Id(title)] with { Plays = Live.Songs[Id(title)].Plays + times };
        public int Plays(string title) => Live.Songs[Id(title)].Plays;

        public Guid List(string listName, params string[] titles)
        {
            var id = Guid.NewGuid();
            Live.Lists[id] = new SyncList(listName, null, titles.Select(Id).ToList());
            return id;
        }

        public Guid ListId(string listName) => Live.Lists.First(l => l.Value.Name == listName).Key;
        public bool HasList(string listName) => Live.Lists.Any(l => l.Value.Name == listName);
        public string Songs(string listName) => string.Join(" ", Live.Lists[ListId(listName)].Songs.Select(s => Live.Songs[s].Card.Title));
        public void Set(string listName, params string[] titles) => Live.Lists[ListId(listName)] = Live.Lists[ListId(listName)] with { Songs = titles.Select(Id).ToList() };
        public void Rename(string listName, string to) => Live.Lists[ListId(listName)] = Live.Lists[ListId(listName)] with { Name = to };

        /// <summary>Two copies become one, as "find duplicates" does it.</summary>
        public (Guid Id, SyncSong Song) JoinSongs(string keep, string drop)
        {
            var (kept, old) = (Id(keep), Id(drop));
            var was = Live.Songs[old];
            Live.Songs[kept] = Live.Songs[kept] with { Plays = Live.Songs[kept].Plays + was.Plays };
            Delete(drop);
            Book.SongReplaced(old, kept);
            return (old, was);
        }

        public void Delete(string title)
        {
            var id = Id(title);
            Live.Songs.Remove(id);
            foreach (var (l, list) in Live.Lists.ToList()) Live.Lists[l] = list with { Songs = list.Songs.Where(s => s != id).ToList() };
        }

        public void Use(SyncResult result)
        {
            foreach (var (id, list) in Book.ListsOf(result.Lists, Live))
                if (list == null) Live.Lists.Remove(id); else Live.Lists[id] = list;
            var plays = Book.Sums();
            foreach (var id in result.Songs)
                Live.Songs[id] = Live.Songs[id] with { Favorite = Book.FavoriteOf(id) ?? Live.Songs[id].Favorite, Plays = Math.Max(plays.GetValueOrDefault(id), Live.Songs[id].Plays) };
            foreach (var (name, value) in result.Settings) Live.Settings[name] = new SyncSetting(value, false);
        }
    }

    /// <summary>"here" takes over what "there" has.</summary>
    private SyncResult Pull(Device here, Device there)
    {
        _now += 1000;
        there.Book.Scan(there.Live, there.Kinds, _now + there.ClockOff);
        here.Book.Scan(here.Live, here.Kinds, _now + here.ClockOff);
        var packed = there.Book.Snapshot(there.Live, here.Name, there.Kinds, _now + there.ClockOff).Encode();
        var result = here.Book.Merge(SyncSnapshot.Decode(packed), there.Name, here.Live, here.Kinds, _now + here.ClockOff);
        here.Use(result);
        return result;
    }

    private void Scan(Device device) => device.Book.Scan(device.Live, device.Kinds, _now += 1000);

    private void Meet(Device a, Device b)
    {
        Pull(a, b);
        Pull(b, a);
    }

    private void Answer(Device device, bool takeTheirs)
    {
        _now += 1000;
        var question = Assert.Single(device.Book.Questions.Values);
        Answer(device, question, takeTheirs);
    }

    private void Answer(Device device, SyncQuestion question, bool takeTheirs)
    {
        var result = device.Book.Answer(question.Id, takeTheirs, device.Live, _now + device.ClockOff);
        foreach (var id in result.DeleteSongs) device.Delete(device.Live.Songs[id].Card.Title);
        device.Use(result);
    }

    /// <summary>Two devices with the songs a to e and the list "Mix" (a b c), in sync.</summary>
    private (Device A, Device B) Pair()
    {
        var (a, b) = (new Device("aaaa"), new Device("bbbb"));
        foreach (var title in (string[])["a", "b", "c", "d", "e"]) { a.Song(title); b.Song(title); }
        a.List("Mix", "a", "b", "c");
        Meet(a, b);
        Assert.Equal("a b c", b.Songs("Mix"));
        Assert.Empty(a.Book.Questions.Values);
        Assert.Empty(b.Book.Questions.Values);
        return (a, b);
    }

    // ---- The case table of guide 14 ----

    [Fact]
    public void Two_changes_at_the_same_millisecond_end_the_same_on_both()
    {
        var (a, b) = Pair();
        a.Set("Mix", "a", "b", "c", "d");
        Meet(a, b);
        a.Set("Mix", "b", "c", "d", "a");
        b.Set("Mix", "b", "c", "a", "d");
        _now += 1000;
        a.Book.Scan(a.Live, a.Kinds, _now);
        b.Book.Scan(b.Live, b.Kinds, _now);
        // Both send before one of them takes over, so each decides alone.
        var (fromA, fromB) = (a.Book.Snapshot(a.Live, b.Name, a.Kinds, _now), b.Book.Snapshot(b.Live, a.Name, b.Kinds, _now));
        a.Use(a.Book.Merge(fromB, b.Name, a.Live, a.Kinds, _now));
        b.Use(b.Book.Merge(fromA, a.Name, b.Live, b.Kinds, _now));
        Assert.Equal(a.Songs("Mix"), b.Songs("Mix"));
    }

    [Fact]
    public void The_first_sync_joins_both_libraries_and_takes_nothing_away()
    {
        var (a, b) = (new Device("aaaa"), new Device("bbbb"));
        foreach (var title in (string[])["a", "b", "c"]) { a.Song(title); b.Song(title); }
        a.Song("only here");
        a.Favorite("a"); b.Favorite("b"); a.Favorite("only here");
        a.List("Mix", "a", "b", "only here"); b.List("mix ", "c"); b.List("Other", "a");

        var first = Pull(b, a);
        Assert.Equal((3, 1), (first.Matched, first.Missing));
        Pull(a, b);

        Assert.True(a.IsFavorite("a") && a.IsFavorite("b") && b.IsFavorite("a") && b.IsFavorite("b"));
        Assert.Equal("a", a.Songs("Other"));
        Assert.Equal(["a", "b", "c"], b.Live.Lists.Values.Single(l => l.Name.Trim().ToLower() == "mix").Songs.Select(s => b.Live.Songs[s].Card.Title).Order());
        Assert.Equal(2, a.Live.Lists.Count);
        Assert.Equal(2, b.Live.Lists.Count);
    }

    [Fact]
    public void A_change_on_one_side_is_taken_over()
    {
        var (a, b) = Pair();
        a.Favorite("a");
        a.Set("Mix", "c", "a", "d");
        a.Rename("Mix", "Best");
        Meet(a, b);
        Assert.True(b.IsFavorite("a"));
        Assert.Equal("c a d", b.Songs("Best"));
        a.Favorite("a", false);
        Meet(a, b);
        Assert.False(b.IsFavorite("a"));
        Assert.Empty(b.Book.Questions.Values);
    }

    [Fact]
    public void Songs_added_on_both_sides_all_stay_in_the_same_order()
    {
        var (a, b) = Pair();
        a.Set("Mix", "a", "b", "c", "d");
        Scan(a); // its table sees the change first
        b.Set("Mix", "a", "b", "c", "e");
        Meet(a, b);
        Meet(a, b);
        Assert.Equal("a b c d e", a.Songs("Mix"));
        Assert.Equal("a b c d e", b.Songs("Mix"));
    }

    [Fact]
    public void Sorting_here_and_adding_there_keeps_both()
    {
        var (a, b) = Pair();
        a.Set("Mix", "c", "b", "a");
        b.Set("Mix", "a", "b", "c", "d");
        Meet(a, b);
        Meet(a, b);
        Assert.Equal("c b a d", a.Songs("Mix"));
        Assert.Equal(a.Songs("Mix"), b.Songs("Mix"));
        Assert.Empty(a.Book.Questions.Values);
    }

    [Fact]
    public void Two_different_names_are_a_question_and_the_answer_reaches_the_other_side()
    {
        var (a, b) = Pair();
        a.Rename("Mix", "From A");
        b.Rename("Mix", "From B");
        Meet(a, b);
        Assert.True(a.HasList("From A") && b.HasList("From B"));
        Answer(a, takeTheirs: true);
        Meet(a, b);
        Assert.True(a.HasList("From B") && b.HasList("From B"));
        Assert.Empty(a.Book.Questions.Values);
        Assert.Empty(b.Book.Questions.Values);
    }

    [Fact]
    public void A_favorite_set_here_and_removed_there_is_a_question()
    {
        var (a, b) = Pair();
        a.Favorite("a");
        Meet(a, b);
        a.Favorite("a", false);
        Scan(a);
        a.Favorite("a");
        b.Favorite("a", false);
        Pull(a, b);
        Assert.True(a.IsFavorite("a"));
        Answer(a, takeTheirs: false);
        Meet(a, b);
        Meet(a, b);
        Assert.True(a.IsFavorite("a") && b.IsFavorite("a"));
        Assert.Empty(b.Book.Questions.Values);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_deleted_list_is_always_a_question(bool delete)
    {
        var (a, b) = Pair();
        a.Live.Lists.Clear();
        b.Set("Mix", "a", "b", "c", "d"); // a song added there does not change that
        for (var i = 0; i < 10; i++) { _now += Day; Meet(a, b); }
        Assert.True(b.HasList("Mix"));
        Assert.False(a.HasList("Mix"));
        Answer(b, delete);
        Meet(a, b);
        Meet(a, b);
        Assert.Equal((!delete, !delete), (a.HasList("Mix"), b.HasList("Mix")));
        if (!delete) Assert.Equal(("a b c d", "a b c d"), (a.Songs("Mix"), b.Songs("Mix")));
        Assert.Empty(a.Book.Questions.Values);
        Assert.Empty(b.Book.Questions.Values);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_deleted_song_is_always_a_question(bool delete)
    {
        var (a, b) = Pair();
        a.Delete("a");
        for (var i = 0; i < 10; i++) { _now += Day; Meet(a, b); }
        Assert.True(b.Has("a"));
        Assert.Equal("a b c", b.Songs("Mix"));
        Answer(b, delete);
        for (var i = 0; i < 3; i++) Meet(a, b);
        Assert.Equal((false, !delete), (a.Has("a"), b.Has("a")));
        Assert.Empty(a.Book.Questions.Values);
        Assert.Empty(b.Book.Questions.Values);

        if (delete) return;
        b.Delete("a"); // later deleted there after all: the other one does not have it, so nobody is asked
        Meet(a, b);
        Assert.Empty(a.Book.Questions.Values);
    }

    [Fact]
    public void A_song_that_was_deleted_and_added_again_is_not_a_deletion()
    {
        var (a, b) = Pair();
        a.Delete("a");
        a.Song("a");
        a.Favorite("a");
        Meet(a, b);
        Meet(a, b);
        Assert.Empty(b.Book.Questions.Values);
        Assert.True(b.IsFavorite("a"));
    }

    [Fact]
    public void The_same_change_on_both_sides_is_nothing()
    {
        var (a, b) = Pair();
        a.Favorite("a"); b.Favorite("a");
        a.Rename("Mix", "Best"); b.Rename("Mix", "Best");
        a.Live.Songs.Remove(a.Id("e")); b.Live.Songs.Remove(b.Id("e"));
        Meet(a, b);
        Assert.Empty(a.Book.Questions.Values);
        Assert.Empty(b.Book.Questions.Values);
    }

    [Fact]
    public void Without_an_answer_the_newer_change_wins_after_a_week_and_the_other_one_can_be_taken_back()
    {
        var (a, b) = Pair();
        a.Rename("Mix", "Older");
        Scan(a);
        _now += Day;
        b.Rename("Mix", "Newer");
        Meet(a, b);
        _now += 6 * Day;
        Meet(a, b);
        Assert.True(a.HasList("Older") && b.HasList("Newer"));
        _now += 2 * Day;
        Meet(a, b);
        Assert.True(a.HasList("Newer") && b.HasList("Newer"));

        var kept = Assert.Single(a.Book.Questions.Values);
        Assert.True(kept.Decided > 0);
        Answer(a, kept, takeTheirs: true);
        Meet(a, b);
        Assert.True(a.HasList("Older") && b.HasList("Older"));

        // A copy nobody wants is gone after 30 days.
        a.Rename("Older", "X"); b.Rename("Older", "Y");
        Meet(a, b);
        _now += 8 * Day;
        Meet(a, b);
        Assert.Contains(a.Book.Questions.Values.Concat(b.Book.Questions.Values), q => q.Decided > 0);
        _now += 31 * Day;
        Meet(a, b);
        Assert.Empty(a.Book.Questions.Values);
        Assert.Empty(b.Book.Questions.Values);
    }

    [Fact]
    public void With_a_wrong_clock_it_keeps_asking()
    {
        var (a, b) = Pair();
        b.ClockOff = 365 * Day;
        a.Rename("Mix", "From A");
        b.Rename("Mix", "From B");
        Meet(a, b);
        _now += 30 * Day;
        Meet(a, b);
        Assert.True(a.HasList("From A") && b.HasList("From B"));
        Assert.Single(a.Book.Questions.Values);
        a.Favorite("a"); // everything else goes on, whatever the clocks say
        Meet(a, b);
        a.Favorite("a", false);
        Meet(a, b);
        Assert.False(b.IsFavorite("a"));
    }

    // ---- Play counts, settings, kinds ----

    private static SyncSetting Look(string theme, bool usual) =>
        SyncSettings.Read(new NullWave.Models.Preferences { ThemeMode = theme })["look"] with { IsDefault = usual };

    [Fact]
    public void Plays_of_both_are_added_and_never_counted_twice()
    {
        var (a, b) = (new Device("aaaa"), new Device("bbbb"));
        a.Song("a"); b.Song("a");
        a.Play("a", 3); b.Play("a", 2);
        for (var i = 0; i < 3; i++) Meet(a, b);
        Assert.Equal((5, 5), (a.Plays("a"), b.Plays("a")));
        a.Play("a"); b.Play("a", 2);
        for (var i = 0; i < 3; i++) Meet(a, b);
        Assert.Equal((8, 8), (a.Plays("a"), b.Plays("a")));
    }

    [Fact]
    public void Joining_two_copies_of_a_song_keeps_the_pair_and_the_plays()
    {
        var (a, b) = Pair();
        a.Play("a", 3); b.Play("a", 2);
        Meet(a, b);
        var copy = a.Song("a");
        a.Live.Songs[copy] = a.Live.Songs[copy] with { Plays = 4 };
        a.Book.Scan(a.Live, SyncKinds.All, _now);
        var old = a.Live.Songs.First(s => s.Value.Card.Title == "a" && s.Key != copy).Key;
        a.Live.Songs[copy] = a.Live.Songs[copy] with { Plays = 9 };
        a.Live.Lists[a.ListId("Mix")] = a.Live.Lists[a.ListId("Mix")] with { Songs = [copy, a.Id("b"), a.Id("c")] };
        a.Live.Songs.Remove(old);
        a.Book.SongReplaced(old, copy);
        Meet(a, b);
        Meet(a, b);
        Assert.Empty(b.Book.Questions.Values);
        Assert.Equal((9, 9), (a.Plays("a"), b.Plays("a")));
        Assert.Equal("a b c", b.Songs("Mix"));
    }

    /// <summary>Both devices have "a" (3 plays, counted on the first) and "b" (2 plays), in sync.</summary>
    private (Device A, Device B) TwoCopiesPlayed()
    {
        var (a, b) = Pair();
        a.Play("a", 3); a.Play("b", 2);
        Meet(a, b);
        Assert.Equal((3, 2), (b.Plays("a"), b.Plays("b")));
        return (a, b);
    }

    [Theory]
    [InlineData("a", "a")] // both keep the same one
    [InlineData("a", "b")] // each keeps the other one
    public void Plays_do_not_double_when_both_devices_join_the_same_copies(string keptThere, string keptHere)
    {
        var (a, b) = TwoCopiesPlayed();
        a.JoinSongs(keptThere, keptThere == "a" ? "b" : "a");
        b.JoinSongs(keptHere, keptHere == "a" ? "b" : "a");
        for (var i = 0; i < 3; i++) Meet(a, b);
        Assert.Equal((5, 5), (a.Plays(keptThere), b.Plays(keptHere)));

        a.Play(keptThere); b.Play(keptHere, 2);
        for (var i = 0; i < 3; i++) Meet(a, b);
        Assert.Equal((8, 8), (a.Plays(keptThere), b.Plays(keptHere)));
    }

    [Fact]
    public void Plays_do_not_double_when_the_other_device_joins_later()
    {
        var (a, b) = TwoCopiesPlayed();
        a.JoinSongs("a", "b");
        Meet(a, b);
        Meet(a, b);
        Assert.True(b.Plays("a") <= 5, $"before joining: {b.Plays("a")} and {b.Plays("b")}");

        b.JoinSongs("a", "b");
        for (var i = 0; i < 3; i++) Meet(a, b);
        Assert.Equal((5, 5), (a.Plays("a"), b.Plays("a")));
    }

    [Fact]
    public void An_undone_join_does_not_make_the_plays_grow()
    {
        var (a, b) = TwoCopiesPlayed();
        var (old, song) = a.JoinSongs("a", "b");
        a.Live.Songs[old] = song; // undo
        a.Live.Songs[a.Id("a")] = a.Live.Songs[a.Id("a")] with { Plays = 3 };

        for (var i = 0; i < 4; i++) Meet(a, b);

        Assert.Equal((3, 2, 3, 2), (a.Plays("a"), a.Plays("b"), b.Plays("a"), b.Plays("b")));
        Assert.Equal((3, 2), (a.Book.Sums()[a.Id("a")], a.Book.Sums()[old]));
    }

    [Fact]
    public void Plays_are_still_counted_after_the_other_device_removed_its_copy()
    {
        var (a, b) = TwoCopiesPlayed();
        a.JoinSongs("a", "b");
        b.Delete("b");
        for (var i = 0; i < 3; i++) Meet(a, b);
        b.Play("a", 2);
        for (var i = 0; i < 3; i++) Meet(a, b);
        Assert.Equal((7, 7), (a.Plays("a"), b.Plays("a")));
    }

    [Fact]
    public void Settings_follow_and_two_different_ones_are_a_question()
    {
        var (a, b) = Pair();
        a.Live.Settings["look"] = Look("Dark", true);
        b.Live.Settings["look"] = Look("Light", false);
        Meet(a, b);
        Assert.Contains("Light", a.Live.Settings["look"].Value); // the other one never chose anything
        a.Live.Settings["look"] = Look("System", false);
        b.Live.Settings["look"] = Look("TrueBlack", false);
        Meet(a, b);
        Assert.Contains("System", a.Live.Settings["look"].Value);
        Assert.Single(a.Book.Questions.Values);
    }

    [Fact]
    public void Only_what_is_ticked_on_both_devices_is_synced()
    {
        var (a, b) = (new Device("aaaa") { Kinds = SyncKinds.Favorites | SyncKinds.Plays }, new Device("bbbb") { Kinds = SyncKinds.Favorites | SyncKinds.Playlists });
        a.Song("a"); b.Song("a");
        a.Favorite("a"); a.Play("a", 3); a.List("From A", "a"); b.List("From B", "a");
        Meet(a, b);
        Assert.True(b.IsFavorite("a"));
        Assert.Equal((0, false, false), (b.Plays("a"), b.HasList("From A"), a.HasList("From B")));
    }

    // ---- What goes wrong ----

    [Fact]
    public void After_a_restored_backup_nothing_restored_is_taken_away()
    {
        var (a, b) = Pair();
        a.Rename("Mix", "Later"); // the backup is from before this
        a.Set("Later", "a");
        Meet(a, b);
        a.Rename("Later", "Mix");
        a.Set("Mix", "a", "b", "c");
        a.Book = a.Book.AsNewDevice("a2a2");
        Meet(a, b);
        Assert.Equal(["a", "b", "c"], a.Songs("Mix").Split(' ').Order());
        Assert.Single(a.Book.Questions.Values); // the name
    }

    [Fact]
    public void A_library_that_is_empty_deletes_nothing()
    {
        var (a, b) = Pair();
        a.Live.Songs.Clear();
        a.Live.Lists.Clear();
        Pull(b, a);
        Assert.Empty(b.Book.Questions.Values);
        Assert.True(b.HasList("Mix"));
    }

    [Fact]
    public void Many_moves_between_the_same_two_songs_still_work()
    {
        var (a, b) = Pair();
        for (var i = 0; i < 80; i++)
        {
            a.Set("Mix", i % 2 == 0 ? ["a", "c", "b"] : ["a", "b", "c"]);
            a.Book.Scan(a.Live, SyncKinds.All, _now += 1000);
        }
        a.Set("Mix", "a", "d", "b", "c");
        Meet(a, b);
        Assert.Equal("a d b c", b.Songs("Mix"));
    }

    // ---- The test that decides ----

    [Theory]
    [InlineData(2, 0)]
    [InlineData(3, 0)]
    [InlineData(2, 100)]
    [InlineData(3, 100)]
    public void Random_changes_and_meetings_end_with_equal_libraries_and_nothing_lost(int devices, int first)
    {
        for (var seed = first; seed < first + 100; seed++)
        {
            try { RandomRun(seed, devices); }
            catch (Exception ex) { throw new Xunit.Sdk.XunitException($"Seed {seed}, {devices} devices: {ex.Message}\n{ex.StackTrace}"); }
        }
    }

    private void RandomRun(int seed, int count)
    {
        var random = new Random(seed);
        var all = Enumerable.Range(0, count).Select(i => new Device($"dev{i}")).ToList();
        var titles = Enumerable.Range(0, 20).Select(i => $"s{i:00}").ToList();
        foreach (var device in all) foreach (var title in titles) device.Song(title);
        if (seed % 3 == 0) all[0].ClockOff = (seed % 2 == 0 ? 1 : -1) * 365 * Day;
        var had = new HashSet<(Device, Guid)>();     // lists a device ever had
        var agreed = new HashSet<(Device, Guid)>();  // lists deleted there by hand or with a yes
        var removed = new HashSet<string>();         // device + song: deleted there by hand or with a yes
        var played = titles.ToDictionary(t => t, _ => 0);
        var lists = 0;

        for (var step = 0; step < 200; step++)
        {
            _now += random.Next(60) == 0 ? 8 * Day : random.Next(1, 100_000); // sometimes nobody answers for a week
            var device = all[random.Next(count)];
            var present = titles.Where(device.Has).ToList();
            var title = present[random.Next(present.Count)];
            var list = device.Live.Lists.Values.OrderBy(l => l.Name, StringComparer.Ordinal).ElementAtOrDefault(random.Next(Math.Max(1, device.Live.Lists.Count)))?.Name;
            var songs = list == null ? [] : device.Songs(list).Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
            switch (random.Next(12))
            {
                case 0 or 1: device.Favorite(title, !device.IsFavorite(title)); break;
                case 2: device.Play(title); played[title]++; break;
                case 3: device.List($"L{lists++}", present.OrderBy(_ => random.Next()).Take(4).ToArray()); break;
                case 4 or 5 when list != null && !songs.Contains(title): songs.Insert(random.Next(songs.Count + 1), title); device.Set(list, songs.ToArray()); break;
                case 6 when songs.Count > 1: songs.RemoveAt(random.Next(songs.Count)); device.Set(list!, songs.ToArray()); break;
                case 7 when songs.Count > 1: device.Set(list!, songs.OrderBy(_ => random.Next()).ToArray()); break;
                case 8 when list != null: device.Rename(list, $"L{lists++}"); break;
                case 9 when list != null && random.Next(4) == 0: agreed.Add((device, device.ListId(list))); device.Live.Lists.Remove(device.ListId(list)); break;
                case 10 when present.Count > 15 && random.Next(6) == 0: device.Delete(title); removed.Add(device.Name + title); break;
                case 11: device.Book.Scan(device.Live, SyncKinds.All, _now); break;
            }
            if (random.Next(5) == 0) Pull(all[random.Next(count)], device);
            if (random.Next(20) == 0)
            {
                var yes = random.Next(2) == 0;
                foreach (var q in device.Book.Questions.Values.Where(q => yes && q.Value is null or "gone"))
                    if (q.Value == null) agreed.Add((device, SyncBook.SongOf(q.Key))); else if (device.Live.Songs.ContainsKey(SyncBook.SongOf(q.Key))) removed.Add(device.Name + device.Live.Songs[SyncBook.SongOf(q.Key)].Card.Title);
                AnswerAll(device, yes);
            }
            foreach (var d in all) foreach (var id in d.Live.Lists.Keys) had.Add((d, id));
        }

        // Quiet now: everybody meets everybody, one device answers, until nothing changes any more.
        for (var round = 0; round < 12; round++)
        {
            foreach (var a in all) foreach (var b in all) if (a != b) Pull(a, b);
            AnswerAll(all[round % count], takeTheirs: false);
        }
        foreach (var a in all) foreach (var b in all)
            if (a != b)
            {
                var again = Pull(a, b);
                Assert.True(again.IsNothing, "a second round still changes something");
            }

        foreach (var device in all) Assert.DoesNotContain(device.Book.Questions.Values, q => q.Decided == 0);
        var everywhere = titles.Where(t => all.All(d => d.Has(t))).ToHashSet();
        string State(Device d) => string.Join("\n", d.Live.Lists.Values.Select(l =>
                l.Name + ": " + string.Join(" ", l.Songs.Select(s => d.Live.Songs[s].Card.Title).Where(everywhere.Contains))).Order(StringComparer.Ordinal))
            + "\nfav " + string.Join(" ", everywhere.Where(d.IsFavorite).Order()) + "\nplays " + string.Join(" ", everywhere.Order().Select(d.Plays));
        foreach (var device in all.Skip(1)) Assert.Equal(State(all[0]), State(device));
        foreach (var (d, id) in had) Assert.True(d.Live.Lists.ContainsKey(id) || agreed.Contains((d, id)), "a list is lost");
        foreach (var device in all) foreach (var title in titles) Assert.True(device.Has(title) || removed.Contains(device.Name + title), "a song is lost");
        foreach (var title in everywhere) Assert.Equal(played[title], all[0].Plays(title));
    }

    private void AnswerAll(Device device, bool takeTheirs)
    {
        foreach (var question in device.Book.Questions.Values.ToList())
        {
            _now += 10;
            if (device.Book.Questions.ContainsKey(question.Id)) Answer(device, question, takeTheirs);
        }
    }
}
