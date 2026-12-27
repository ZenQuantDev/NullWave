using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Time.Testing;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using NullWave.ViewModels;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")] // shares the fake yt-dlp settings with DownloadServiceTests
public sealed class FollowServiceTests : IDisposable
{
    private const string List = "https://www.youtube.com/playlist?list=PLfollow";
    private readonly string _root = Directory.CreateTempSubdirectory("nw-follow-").FullName;
    private readonly string _downloads;
    private readonly DatabaseService _db = new();
    private readonly PreferencesService _prefs;
    private readonly LibraryService _library;
    private readonly PlaylistService _playlists;
    private readonly DownloadQueueStore _queue;
    private readonly DownloadService _download;
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2027, 2, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly FollowService _follow;
    private readonly bool _shown = DevMode.ShowFutureFeatures;

    public FollowServiceTests()
    {
        DevMode.ShowFutureFeatures = true;
        _downloads = Path.Combine(_root, "downloads");
        Directory.CreateDirectory(_downloads);
        var exe = OperatingSystem.IsWindows() ? "FakeYtDlp.exe" : "FakeYtDlp";
        Environment.SetEnvironmentVariable("NULLWAVE_TOOL_YT_DLP",
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "FakeYtDlp", "bin", "Debug", "net10.0", exe)));
        Environment.SetEnvironmentVariable("FAKE_YTDLP_OUTDIR", _downloads);
        Environment.SetEnvironmentVariable("FAKE_YTDLP_MODE", "playlist_file");
        Clean();
        _prefs = new PreferencesService(Path.Combine(_root, "prefs.json"));
        _prefs.Update(p =>
        {
            p.DownloadDirectory = _downloads;
            p.DownloaderConsent = new DownloaderConsent { AcceptedVersion = DownloaderConsent.CurrentVersion, AcceptedAtUtc = DateTime.UtcNow };
        });
        _library = new LibraryService(_db, null, _prefs, startBackgroundWork: false);
        _playlists = new PlaylistService(_db, _library);
        _queue = new DownloadQueueStore(Path.Combine(_root, "queue.json"));
        _download = new DownloadService(_library, _prefs, null!, _queue);
        _follow = Service();
    }

    private FollowService Service() => new(_download, _library, _playlists, _db, _clock) { IsAvailable = (_, _) => Task.FromResult<bool?>(null) };

    private void Clean()
    {
        foreach (var track in _db.LoadAll()) _db.Delete(track.Id);
        foreach (var list in _db.GetFollowedLists()) _db.DeleteFollow(list.Id);
        foreach (var playlist in _db.LoadPlaylists([])) _db.DeletePlaylist(playlist.Id);
    }

    public void Dispose()
    {
        DevMode.ShowFutureFeatures = _shown;
        foreach (var name in new[] { "NULLWAVE_TOOL_YT_DLP", "FAKE_YTDLP_MODE", "FAKE_YTDLP_OUTDIR", "FAKE_YTDLP_BROKEN", "FAKE_YTDLP_SLOW" }) Environment.SetEnvironmentVariable(name, null);
        _library.Dispose();
        Clean();
        _prefs.Dispose();
        _db.Dispose();
        try { Directory.Delete(_root, true); } catch { }
    }

    /// <summary>What YouTube lists from now on: one song per letter.</summary>
    private void Listed(string letters) => File.WriteAllLines(Path.Combine(_downloads, "list.txt"),
        letters.Select(c => JsonSerializer.Serialize(new { id = Id(c), title = $"Song {c}", channel = "Band", playlist_title = "My list" })));
    private void ListBroken() => File.WriteAllText(Path.Combine(_downloads, "list.txt"), "ERROR: [youtube:tab] PLfollow: Unable to download API page");
    private static string Id(char c) => new(c, 11);
    private static string Link(char c) => $"https://www.youtube.com/watch?v={Id(c)}";
    private string[] Asked => File.Exists(Path.Combine(_downloads, "asked.log")) ? File.ReadAllLines(Path.Combine(_downloads, "asked.log")) : [];
    private int Readings => Asked.Count(l => l == "list");

    private Track Own(char c, string? url = null)
    {
        var track = new Track { Title = $"Song {c}", Artist = "Band", Url = url ?? Link(c), Source = TrackSource.YouTube };
        Assert.True(_library.Add(track));
        return track;
    }

    private async Task<Playlist> Followed(string letters)
    {
        Listed(letters);
        Assert.Null(await _follow.FollowAsync(List, null, default));
        return _playlists.GetById(Guid.Parse(_db.GetFollowedLists().Single().PlaylistId))!;
    }

    private Dictionary<string, FollowedItemRecord> Items() => _db.GetFollowedItems(_db.GetFollowedLists().Single().Id).ToDictionary(i => i.Title[^1..]);
    private string Pending() => string.Concat(Items().Values.Where(i => i.Offered).Select(i => i.Title[^1..]));
    private FollowedListRecord Saved => _db.GetFollowedLists().Single();
    private async Task NextDay(int hours = 24) { _clock.Advance(TimeSpan.FromHours(hours)); await _follow.CheckDueAsync(default); }

    [Fact]
    public async Task Following_fills_the_playlist_with_songs_the_library_already_had()
    {
        Track b = Own('b'), a = Own('a');
        var playlist = await Followed("axb");
        Assert.Equal("My list", playlist.Name);
        Assert.Equal([a.Id, b.Id], playlist.Tracks.Select(t => t.Id)); // the order of the list
        Assert.Equal("x", Pending());
        Assert.Equal(["list"], Asked); // nothing was downloaded
    }

    [Theory]
    [InlineData("https://www.youtube.com/playlist?list=RDabc")]
    [InlineData("https://www.youtube.com/watch?v=aaaaaaaaaaa&list=RDaaaaaaaaaaa&start_radio=1")]
    [InlineData("https://www.youtube.com/watch?v=aaaaaaaaaaa")]
    [InlineData("https://www.youtube.com/playlist?list=WL")]
    [InlineData("https://evil.example/playlist?list=PLfollow")]
    [InlineData("--exec=calc list=PLfollow")]
    [InlineData("")]
    public async Task A_mix_and_a_wrong_link_are_refused(string url)
    {
        Listed("a");
        Assert.NotNull(await _follow.FollowAsync(url, null, default));
        Assert.Empty(_db.GetFollowedLists());
        Assert.Empty(Asked);
    }

    [Fact]
    public async Task A_list_that_cannot_be_read_is_not_followed()
    {
        ListBroken();
        Assert.NotNull(await _follow.FollowAsync(List, null, default));
        Assert.Empty(_db.GetFollowedLists());
        Assert.Empty(_playlists.GetAll());
    }

    [Fact]
    public async Task The_same_list_is_followed_once()
    {
        await Followed("a");
        var other = _playlists.Create("Other");
        Assert.NotNull(await _follow.FollowAsync("https://youtube.com/watch?v=aaaaaaaaaaa&list=PLfollow", other.Id, default));
        Assert.Single(_db.GetFollowedLists());
    }

    [Fact]
    public async Task A_list_whose_playlist_is_gone_is_forgotten_at_the_next_start()
    {
        var playlist = await Followed("a");
        _playlists.Remove(playlist.Id);
        await NextDay(); // the check does not trip over it
        Assert.Single(_db.GetFollowedLists()); // the deleting can still be undone
        using var next = Service();
        next.Start();
        Assert.Empty(_db.GetFollowedLists());
    }

    [Fact]
    public async Task Playlists_that_could_not_be_read_do_not_end_the_following()
    {
        await Followed("a");
        using var other = new SQLite.SQLiteConnection(_db.DbPath);
        other.Execute("ALTER TABLE Playlists RENAME TO Unreadable");
        PlaylistService none;
        try { none = new PlaylistService(_db, _library); }
        finally { other.Execute("ALTER TABLE Unreadable RENAME TO Playlists"); }
        Assert.Empty(none.GetAll());
        Assert.True(_db.LoadFailed);
        using var next = new FollowService(_download, _library, none, _db, _clock);
        next.Start();
        Assert.Single(_db.GetFollowedLists());
    }

    [Fact]
    public async Task A_list_whose_playlist_was_deleted_can_be_followed_again()
    {
        var first = await Followed("ab");
        _playlists.Remove(first.Id);
        Assert.True(_follow.CanOffer(List));
        var again = await Followed("ab");
        Assert.NotEqual(first.Id, again.Id);
        Assert.Equal("ab", Pending());
    }

    [Fact]
    public async Task With_a_partly_read_library_no_followed_playlist_is_touched()
    {
        var playlist = await Followed("ax"); // "a" and "x" are waiting
        var asked = Asked.Length;
        typeof(DatabaseService).GetProperty(nameof(DatabaseService.LoadFailed))!.SetValue(_db, true);
        try
        {
            Listed("axb");
            await NextDay();
            ToastService.Instance.ResetForTests();
            await _follow.AddPendingAsync(playlist.Id, default);
            // On the UI thread: after a UI test, the message waits in that thread's queue. Other tests can leave toasts.
            await SettingsViewBindingTests.Session.Dispatch(() => Assert.Contains(ToastService.Instance.ActiveToasts, t => t.Message == LocalizationService.Instance["Library_PartlyRead"]), default);
        }
        finally { typeof(DatabaseService).GetProperty(nameof(DatabaseService.LoadFailed))!.SetValue(_db, false); }
        Assert.Equal(asked, Asked.Length); // nothing was read and nothing downloaded
    }

    [Fact]
    public async Task A_song_that_comes_back_is_offered_again()
    {
        var playlist = await Followed("abcd");
        _follow.IsAvailable = (_, _) => Task.FromResult<bool?>(false);
        Listed("abc");
        await NextDay();
        Assert.Equal(3, _follow.PendingCount(playlist.Id));
        Listed("abcd");
        await NextDay();
        Assert.Equal(4, _follow.PendingCount(playlist.Id));
    }

    [Fact]
    public async Task With_downloads_switched_off_the_button_does_not_try()
    {
        var playlist = await Followed("a");
        _download.DownloadsAllowed = () => false;
        await _follow.AddPendingAsync(playlist.Id, default);
        Assert.Equal(["list"], Asked);
        Assert.Equal(0, Items()["a"].Tries);
        Assert.Empty(_library.GetAll());
    }

    [Fact]
    public async Task Two_lists_with_the_same_name_stay_two_playlists()
    {
        _playlists.Create("My list");
        await Followed("a");
        Assert.Equal(2, new PlaylistService(_db, _library).GetAll().Count); // a start merges playlists of one name
    }

    [Fact]
    public async Task Checked_at_most_once_in_24_hours()
    {
        await Followed("a");
        await NextDay(23);
        Assert.Equal(1, Readings);
        await NextDay(1);
        Assert.Equal(2, Readings);
        await _follow.CheckDueAsync(default);
        Assert.Equal(2, Readings);
    }

    [Fact]
    public async Task A_clock_that_was_set_back_does_not_stop_the_checks()
    {
        await Followed("a");
        var list = Saved;
        list.LastCheckedUtcMs = list.LastTriedUtcMs = _clock.GetUtcNow().AddYears(3).ToUnixTimeMilliseconds();
        _db.SaveFollow(list, []);
        await _follow.CheckDueAsync(default);
        Assert.Equal(2, Readings);
    }

    [Fact]
    public async Task A_found_song_stays_pending_until_it_is_added_or_dismissed()
    {
        Own('a');
        var playlist = await Followed("a");
        Listed("ab");
        for (var day = 0; day < 8; day++) await NextDay();
        Assert.Equal("b", Pending());

        await _follow.AddPendingAsync(playlist.Id, default);
        Assert.Equal("", Pending());
        Assert.Equal(["Song a", "Song b"], playlist.Tracks.Select(t => t.Title));

        Listed("abcd");
        await NextDay();
        Assert.Equal("cd", Pending());
        _follow.DismissPending(playlist.Id);
        await NextDay();
        Assert.Equal("", Pending());
        Assert.Equal(2, playlist.Tracks.Count);
    }

    [Fact]
    public async Task A_song_removed_from_the_library_is_not_offered_again()
    {
        var a = Own('a');
        var playlist = await Followed("a");
        _follow.SetAutoAdd(playlist.Id, true);
        _playlists.RemoveTrackFromAllPlaylists(a.Id);
        _library.Remove(a.Id);
        await NextDay();
        Assert.Equal("", Pending());
        Assert.Empty(_library.GetAll());
    }

    [Fact]
    public async Task A_missing_song_is_asked_about_once()
    {
        Listed("abcdef");
        await Followed("abcdef");
        var questions = new List<string>();
        _follow.IsAvailable = (url, _) => { questions.Add(url); return Task.FromResult<bool?>(url == Link('d') ? false : url == Link('e') ? true : null); };
        Listed("abc");
        await NextDay();
        await NextDay();
        var items = Items();
        Assert.Equal((FollowedState.Gone, FollowedState.NotInList, FollowedState.There), ((FollowedState)items["d"].State, (FollowedState)items["e"].State, (FollowedState)items["f"].State));
        Assert.Equal([Link('d'), Link('e'), Link('f'), Link('f')], questions); // only the one without an answer is asked again
        Assert.Equal("abcf", Pending()); // what is gone or taken out is not offered
        Assert.Equal([Link('d')], _follow.GoneFrom(Guid.Parse(Saved.PlaylistId)));
    }

    [Fact]
    public async Task A_failed_check_changes_nothing_and_counts_the_day()
    {
        await Followed("ab");
        ListBroken();
        await NextDay();
        Assert.Equal(1, Saved.FailedDays);
        Assert.All(Items().Values, i => Assert.Equal((int)FollowedState.There, i.State));
        Listed("ab");
        await NextDay();
        Assert.Equal(0, Saved.FailedDays);
    }

    [Fact]
    public async Task A_failed_reading_is_tried_again_after_three_hours()
    {
        await Followed("a");
        ListBroken();
        await NextDay();
        Assert.Equal(2, Readings);
        _clock.Advance(TimeSpan.FromMinutes(179));
        await _follow.CheckDueAsync(default);
        Assert.Equal(2, Readings);
        _clock.Advance(TimeSpan.FromMinutes(1));
        await _follow.CheckDueAsync(default);
        Assert.Equal((3, 1), (Readings, Saved.FailedDays));
    }

    [Fact]
    public async Task Three_days_without_internet_do_not_make_a_short_list_true()
    {
        await Followed("abcdefghi");
        ListBroken();
        for (var day = 0; day < 3; day++) await NextDay();
        Assert.Equal(3, Saved.FailedDays);
        Listed("abc");
        await NextDay();
        Assert.All(Items().Values, i => Assert.Equal((int)FollowedState.There, i.State));
        Assert.Equal(1, Saved.ShortDays);

        _follow.IsAvailable = (_, _) => Task.FromResult<bool?>(true);
        await NextDay();
        await NextDay();
        Assert.Equal(3, Saved.ShortDays);
        await NextDay(); // the same for three days: the user really shortened it
        Assert.Equal((6, 0), (Items().Values.Count(i => i.State == (int)FollowedState.NotInList), Saved.ShortDays));
    }

    [Fact]
    public async Task A_list_that_became_much_shorter_is_done_a_part_each_day_and_not_doubted_again()
    {
        await Followed("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ01234567"); // 60
        _follow.IsAvailable = (_, _) => Task.FromResult<bool?>(true);
        Listed("abcdefghij");
        for (var day = 0; day < 3; day++) await NextDay();
        int Left() => Items().Values.Count(i => i.State == (int)FollowedState.NotInList);
        Assert.Equal(0, Left());
        await NextDay();
        Assert.Equal(20, Left()); // YouTube is asked about 20 a day
        await NextDay();
        Assert.Equal(40, Left());
        await NextDay();
        Assert.Equal((50, 0), (Left(), Saved.ShortDays));
    }

    [Fact]
    public async Task A_song_the_library_has_under_another_link_joins_the_playlist()
    {
        await Followed("a");
        var b = Own('b', "https://www.youtube.com/watch?v=otherupload");
        Listed("ab");
        await NextDay();
        Assert.Equal("a", Pending());
        Assert.Contains(_playlists.GetAll().Single().Tracks, t => t.Id == b.Id);
        Assert.Equal(["list", "list"], Asked);
    }

    [Fact]
    public async Task An_interrupted_add_does_not_import_the_whole_list_later()
    {
        var playlist = await Followed("abc");
        Environment.SetEnvironmentVariable("FAKE_YTDLP_SLOW", Id('b'));
        using var stop = new CancellationTokenSource();
        var run = _follow.AddPendingAsync(playlist.Id, stop.Token);
        for (var i = 0; i < 400 && !Asked.Contains(Link('b')); i++) await Task.Delay(50);
        Assert.Empty(new DownloadQueueStore(Path.Combine(_root, "queue.json")).Playlists);
        stop.Cancel();
        await run.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal("bc", Pending());
        Assert.All(Items().Values, i => Assert.Equal(0, i.Tries)); // stopped is not failed
        Assert.Equal(["Song a"], playlist.Tracks.Select(t => t.Title));
    }

    [Fact]
    public async Task A_song_that_fails_three_times_is_not_tried_by_itself()
    {
        Environment.SetEnvironmentVariable("FAKE_YTDLP_BROKEN", Id('b'));
        Own('a');
        var playlist = await Followed("a");
        _follow.SetAutoAdd(playlist.Id, true);
        Listed("ab");
        for (var day = 0; day < 5; day++) await NextDay();
        Assert.Equal((3, 3), (Asked.Count(l => l == Link('b')), Items()["b"].Tries));
        Assert.Equal("b", Pending()); // still offered

        Environment.SetEnvironmentVariable("FAKE_YTDLP_BROKEN", null);
        await _follow.AddPendingAsync(playlist.Id, default); // the button tries it
        Assert.Equal(["Song a", "Song b"], playlist.Tracks.Select(t => t.Title));
    }

    [Fact]
    public async Task Without_consent_the_daily_check_does_nothing()
    {
        await Followed("a");
        _prefs.Update(p => p.DownloaderConsent = null);
        await NextDay();
        Assert.Equal(1, Readings);
    }

    [Fact]
    public async Task Hidden_means_no_request()
    {
        await Followed("a");
        DevMode.ShowFutureFeatures = false;
        await NextDay();
        using var next = Service();
        next.Start();
        _clock.Advance(TimeSpan.FromHours(30));
        await Task.Delay(100);
        Assert.Equal(1, Readings);
    }

    [Fact]
    public async Task Stopping_to_follow_during_a_check_does_not_bring_the_list_back()
    {
        var playlist = await Followed("ab");
        Listed("a");
        _follow.IsAvailable = (_, _) => { _follow.Unfollow(playlist.Id); return Task.FromResult<bool?>(true); };
        await NextDay();
        Assert.Empty(_db.GetFollowedLists());
        Assert.NotNull(_playlists.GetById(playlist.Id)); // the playlist and its songs stay
    }

    [Fact]
    public async Task Not_now_while_a_song_is_failing_stays_not_now()
    {
        Own('a');
        var playlist = await Followed("ax");
        Environment.SetEnvironmentVariable("FAKE_YTDLP_BROKEN", Id('x'));
        try
        {
            _download.PlaylistTrackStarted += (_, _, _, _) => _follow.DismissPending(playlist.Id);
            await _follow.AddPendingAsync(playlist.Id, default);
        }
        finally { Environment.SetEnvironmentVariable("FAKE_YTDLP_BROKEN", null); }
        Assert.Equal("", Pending());
    }

    private PlaylistViewModel Page()
    {
        var page = new PlaylistViewModel(_playlists, new SmartPlaylistService(_library, _clock));
        page.AttachFollow(_follow);
        return page;
    }

    [Fact]
    public async Task The_page_offers_the_new_songs_until_Not_now()
    {
        Own('a');
        var playlist = await Followed("axy");
        var other = _playlists.Create("Other");
        var page = Page();

        page.SelectById(playlist.Id);
        Assert.True(page.IsFollowed);
        Assert.True(page.HasNewSongs);
        Assert.Contains("2", page.NewSongsText);

        page.DismissNewSongsCommand.Execute(null);
        Assert.False(page.HasNewSongs); // told by the service's event
        Assert.True(page.IsFollowed);

        page.SelectById(other.Id);
        Assert.False(page.IsFollowed);
        Assert.True(page.CanFollow);
    }

    [Fact]
    public async Task The_page_can_follow_a_link_and_stop_again()
    {
        Own('a');
        Listed("ab");
        var playlist = _playlists.Create("Mine");
        var page = Page();
        page.SelectById(playlist.Id);
        var sidebar = 0;
        page.PlaylistsChanged += () => sidebar++;
        page.RequestPlaylistLink = () => Task.FromResult<string?>(List);

        await page.FollowLinkAsync();
        Assert.True(page.IsFollowed);
        Assert.Equal(["Song a"], page.FilteredTracks.Select(t => t.Title)); // the page shows what was put in

        Assert.True(sidebar > 0); // it shows the number of songs

        page.AutoAddNewSongs = true;
        Assert.True(Saved.AutoAdd);

        page.StopFollowingCommand.Execute(null);
        Assert.False(page.IsFollowed);
        Assert.Single(playlist.Tracks);
    }

    [Fact]
    public async Task Hidden_the_page_shows_nothing_of_it()
    {
        var playlist = await Followed("ax");
        DevMode.ShowFutureFeatures = false;
        var page = Page();
        page.SelectById(playlist.Id);
        Assert.False(page.IsFollowed);
        Assert.False(page.CanFollow);
        Assert.False(page.HasNewSongs);
        Assert.Empty(page.GoneLinks);
    }

    [Fact]
    public async Task A_gone_song_is_marked_on_the_page()
    {
        Own('a'); Own('b'); Own('c');
        var playlist = await Followed("abc");
        _follow.IsAvailable = (_, _) => Task.FromResult<bool?>(false);
        Listed("ab");
        await NextDay();
        var page = Page();
        page.SelectById(playlist.Id);
        Assert.Equal([Link('c')], page.GoneLinks);
        Assert.Equal(3, page.FilteredTracks.Count); // it stays in the playlist
    }
}
