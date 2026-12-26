using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Media;
using Avalonia.Threading;
using Material.Icons;
using Serilog;
using NullWave.Models;
using NullWave.Services;
using NullWave.Services.Security;
using NullWave.Helpers;

namespace NullWave.ViewModels;

public partial class UserProfileViewModel
{
    private DispatcherTimer? _statsTimer;
    private readonly Dictionary<string, (string Path, string? Credit)> _artistPhotos = new();
    private bool _photosShown, _photosMissing, _photosLoading;

    /// <summary>The profile window is open: only now are photos of the top artists looked up.</summary>
    public void ShowArtistPhotos()
    {
        _photosShown = true;
        _ = LoadArtistPhotosAsync();
    }

    /// <summary>Saved photos first (they work offline), then the sources for artists without one, if online lookups are on.</summary>
    private async Task LoadArtistPhotosAsync()
    {
        if (_photosLoading || !_photosMissing) return;
        _photosLoading = true;
        try
        {
            foreach (var artist in TopArtists.Where(a => a.ImagePath == null).ToList())
            {
                var name = TrackNormalizer.SplitArtistCredits(artist.Name).FirstOrDefault() ?? artist.Name;
                var (info, path) = await Task.Run(() => (TrackDetailViewModel.SavedArtistInfo(NullWavePaths.ArtCacheDir, name), TrackDetailViewModel.SavedArtistPhoto(NullWavePaths.ArtCacheDir, name)));
                if (path == null && _metadata != null && _prefs.Current.AutoFetchMetadata)
                    (info, path) = await TrackDetailViewModel.LoadArtistAsync(_metadata, name);
                if (path == null) continue;
                var credit = TrackDetailViewModel.CreditText(TrackDetailViewModel.CreditOf(info, path).Credit);
                _artistPhotos[artist.Name] = (path, credit);
                foreach (var shown in TopArtists.Where(a => a.Name == artist.Name)) (shown.ImagePath, shown.PhotoCredit) = (path, credit); // the list may have been built again
            }
        }
        catch (Exception ex) { Log.Debug(ex, "[Profile] Artist photos not loaded"); }
        finally { _photosLoading = false; _photosMissing = false; }
    }

    private void OnLibraryChanged(object? sender, EventArgs e) => Dispatcher.UIThread.Post(() =>
    {
        if (_statsTimer == null)
        {
            _statsTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            _statsTimer.Tick += (_, _) => { _statsTimer.Stop(); UpdateStatistics(); };
        }
        _statsTimer.Stop();
        _statsTimer.Start();
    });


    /// <summary>Counts everything on the profile page again from the library.</summary>
    public void UpdateStatistics()
    {
        if (_library == null) return;
        var everything = _library.GetAll().ToList();
        UpdateStreak();
        _radioStations = everything.Count(t => t.MediaType == MediaType.Radio);
        _audiobookHours = everything.Where(t => t.MediaType == MediaType.Audiobook).Sum(t => t.Duration.TotalHours);
        var allTracks = everything.Where(t => t.MediaType == MediaType.Music).ToList();
        if (allTracks.Count == 0)
        {
            _totalTracks = 0; _totalFavorites = 0; _totalPlays = 0; _totalSkips = 0;
            _mostPlayedTrack = "-"; _mostPlayedTrackId = null; _mostPlayedTrackArtPath = null; _mostPlayedArtist = "-";
            _youtubeCount = 0; _soundCloudCount = 0; _localCount = 0;
            _totalListeningTime = TimeSpan.Zero;
            _longestTrack = "-"; _shortestTrack = "-"; _averageTrackLength = "0:00";
            _tasteDistribution = TagTaxonomy.GenreAxes.Keys.ToDictionary(k => k, _ => 0.0);
            _moodDistribution = TagTaxonomy.MoodAxes.Keys.ToDictionary(k => k, _ => 0.0);
            RecentlyPlayed.Clear(); TopTags.Clear(); TopArtists.Clear();
            RefreshStatProperties(); RefreshBadges(); return;
        }

        _totalTracks = allTracks.Count;
        _totalFavorites = allTracks.Count(t => t.IsFavorite);
        _totalPlays = allTracks.Sum(t => t.PlayCount);
        _totalSkips = allTracks.Sum(t => t.SkipCount);

        var topTrack = allTracks.OrderByDescending(t => t.PlayCount).FirstOrDefault(t => t.PlayCount > 0);
        _mostPlayedTrack = topTrack?.Title ?? "-";
        _mostPlayedTrackId = topTrack?.Id;
        _mostPlayedTrackArtPath = topTrack?.AlbumArtPath;

        _mostPlayedArtist = allTracks.Where(t => t.Artist != "Unknown" && !string.IsNullOrEmpty(t.Artist)).GroupBy(t => t.Artist).OrderByDescending(g => g.Sum(t => t.PlayCount)).FirstOrDefault()?.Key ?? "-";
        _youtubeCount = allTracks.Count(t => t.Source == TrackSource.YouTube);
        _soundCloudCount = allTracks.Count(t => t.Source == TrackSource.SoundCloud);
        _localCount = allTracks.Count(t => t.Source == TrackSource.Local);
        _totalListeningTime = TimeSpan.FromTicks(allTracks.Sum(t => t.Duration.Ticks * (long)t.PlayCount));

        var validDurations = allTracks.Where(t => t.Duration > TimeSpan.Zero).ToList();
        if (validDurations.Any())
        {
            var longest = validDurations.OrderByDescending(t => t.Duration).First();
            _longestTrack = $"{longest.Title} ({longest.DisplayDuration})";
            var shortest = validDurations.OrderBy(t => t.Duration).First();
            _shortestTrack = $"{shortest.Title} ({shortest.DisplayDuration})";
            var avgTicks = (long)validDurations.Average(t => t.Duration.Ticks);
            _averageTrackLength = DurationFormatter.Format(TimeSpan.FromTicks(avgTicks));
        }
        else { _longestTrack = "-"; _shortestTrack = "-"; _averageTrackLength = "0:00"; }

        TopArtists.Clear();
        foreach (var g in allTracks.Where(t => t.Artist != "Unknown" && !string.IsNullOrEmpty(t.Artist)).GroupBy(t => t.Artist).OrderByDescending(g => g.Sum(t => t.PlayCount)).Take(3))
            TopArtists.Add(new ArtistStat(g.Key, g.Sum(t => t.PlayCount)) { ImagePath = _artistPhotos.GetValueOrDefault(g.Key).Path, PhotoCredit = _artistPhotos.GetValueOrDefault(g.Key).Credit });
        _photosMissing = TopArtists.Any(a => a.ImagePath == null);
        if (_photosShown) _ = LoadArtistPhotosAsync();

        _tasteDistribution = TagTaxonomy.ComputeDistribution(allTracks, TagTaxonomy.GenreAxes);
        _moodDistribution = TagTaxonomy.ComputeDistribution(allTracks, TagTaxonomy.MoodAxes);

        RecentlyPlayed.Clear();
        foreach (var t in allTracks.Where(t => t.LastPlayed.HasValue).OrderByDescending(t => t.LastPlayed).Take(5)) RecentlyPlayed.Add(t);

        TopTags.Clear();
        foreach (var g in allTracks.Where(t => t.Tags != null && t.Tags.Count > 0).SelectMany(t => t.Tags!).Where(t => !string.IsNullOrWhiteSpace(t) && !Services.Integration.TagNames.IsYear(t)).GroupBy(t => t, StringComparer.OrdinalIgnoreCase).OrderByDescending(g => g.Count()).Take(12))
            TopTags.Add(new TrackTag(g.Key, g.Count()));

        RefreshStatProperties();
        RefreshBadges();
        _shareQr = null;
    }

    private bool _playedOnChristmas, _playedOnNewYear;

    /// <summary>True when any year has a counted listening day (as long as a streak day) on this month and day, in the user's own time zone.</summary>
    private static bool PlayedOn(Dictionary<DateOnly, double> days, int month, int day) =>
        days.Any(d => d.Key.Month == month && d.Key.Day == day && d.Value >= ListeningStreaks.ValidDaySeconds);

    // Measured listening only (all media types), so it runs even when the music library is empty.
    private void UpdateStreak()
    {
        var days = _library!.GetListeningDays();
        var streak = ListeningStreaks.Compute(days, DateTime.UtcNow);
        _currentStreak = streak.Current;
        _longestStreak = streak.Longest;
        var hours = days.Values.Sum() / 3600;
        _playedOnChristmas = PlayedOn(days, 12, 25);
        _playedOnNewYear = PlayedOn(days, 1, 1);

        StreakToday = string.Format(Loc("Profile_Streak_Today", "{0}"), (int)(streak.TodaySeconds / 60), (int)(ListeningStreaks.ValidDaySeconds / 60));
        StreakProtection = string.Format(Loc("Profile_Streak_Protection", "{0} {1}"), streak.Shields, streak.FreezesUsed);

        var reached = ListeningStreaks.StreakMilestones.Where(m => streak.Longest >= m).Select(m => string.Format(Loc("Profile_Streak_Days", "{0}"), m))
            .Concat(ListeningStreaks.HourMilestones.Where(m => hours >= m).Select(m => string.Format(Loc("Profile_Streak_Hours", "{0}"), m))).ToList();
        var next = new List<string>();
        var nextDays = ListeningStreaks.StreakMilestones.FirstOrDefault(m => streak.Longest < m);
        if (nextDays > 0) next.Add(string.Format(Loc("Profile_Streak_Days", "{0}"), nextDays));
        var nextHours = ListeningStreaks.HourMilestones.FirstOrDefault(m => hours < m);
        if (nextHours > 0) next.Add(string.Format(Loc("Profile_Streak_Hours", "{0}"), nextHours));
        StreakMilestones = string.Format(Loc("Profile_Streak_Milestones", "{0} {1} {2}"), hours.ToString("0.#"),
            reached.Count > 0 ? string.Join(", ", reached) : "-", next.Count > 0 ? string.Join(", ", next) : "-");

        OnPropertyChanged(nameof(StreakToday)); OnPropertyChanged(nameof(StreakProtection));
        OnPropertyChanged(nameof(StreakMilestones));
    }

    private void RefreshStatProperties()
    {
        OnPropertyChanged(nameof(TotalTracks)); OnPropertyChanged(nameof(TotalFavorites)); OnPropertyChanged(nameof(TotalPlays)); OnPropertyChanged(nameof(TotalSkips));
        OnPropertyChanged(nameof(MostPlayedTrack)); OnPropertyChanged(nameof(MostPlayedArtist)); OnPropertyChanged(nameof(HasMostPlayedTrackArt)); OnPropertyChanged(nameof(MostPlayedTrackArtPath));
        OnPropertyChanged(nameof(HasTopTrack)); OnPropertyChanged(nameof(YouTubeCount)); OnPropertyChanged(nameof(SoundCloudCount)); OnPropertyChanged(nameof(LocalCount));
        OnPropertyChanged(nameof(YouTubePercentage)); OnPropertyChanged(nameof(SoundCloudPercentage)); OnPropertyChanged(nameof(LocalPercentage));
        OnPropertyChanged(nameof(YouTubePercentageText)); OnPropertyChanged(nameof(SoundCloudPercentageText)); OnPropertyChanged(nameof(LocalPercentageText));
        OnPropertyChanged(nameof(TotalListeningTimeDisplay)); OnPropertyChanged(nameof(HasRecentlyPlayed)); OnPropertyChanged(nameof(HasTopTags)); OnPropertyChanged(nameof(HasTopArtists));
        OnPropertyChanged(nameof(LongestTrack)); OnPropertyChanged(nameof(ShortestTrack)); OnPropertyChanged(nameof(AverageTrackLength));
        OnPropertyChanged(nameof(CurrentStreak)); OnPropertyChanged(nameof(HasStreakChip)); OnPropertyChanged(nameof(StreakChipText)); OnPropertyChanged(nameof(LongestStreak)); OnPropertyChanged(nameof(TasteDistribution)); OnPropertyChanged(nameof(MoodDistribution));
    }

    private static string Loc(string key, string fallback) { var value = LocalizationService.Instance[key]; return string.IsNullOrEmpty(value) || value == key ? fallback : value; }
    private static IBrush Brush(string key) => Application.Current?.Resources.TryGetValue(key, out var value) == true && value is IBrush brush ? brush : new SolidColorBrush(Avalonia.Media.Colors.Gray);

    private double? BadgeMetric(string name) => name switch
    {
        "totalTracks" => TotalTracks,
        "totalPlays" => TotalPlays,
        "totalFavorites" => TotalFavorites,
        "localPercentage" => LocalPercentage,
        "longestStreak" => LongestStreak,
        "radioStations" => _radioStations,
        "audiobookHours" => _audiobookHours,
        "daysSinceCreation" => _createdAt == default ? 0 : (DateTime.UtcNow - UtcTime.AsUtc(_createdAt)).TotalDays,
        "soundCloudDominant" => SoundCloudCount > 0 && SoundCloudCount >= YouTubeCount && SoundCloudCount >= LocalCount ? 1 : 0,
        "playedOnChristmas" => _playedOnChristmas ? 1 : 0,
        "playedOnNewYear" => _playedOnNewYear ? 1 : 0,
        _ => null
    };

    private static ProfileBadge ToProfileBadge(BadgeDefinition d)
    {
        var icon = Enum.TryParse<MaterialIconKind>(d.Icon, out var k) ? k : MaterialIconKind.Certificate;
        return new ProfileBadge(d.Id, icon, Loc(d.NameKey, d.Id), Loc(d.DescKey, ""), Brush(d.Color));
    }

    private void RefreshBadges()
    {
        Badges.Clear();
        BadgeCatalog.Load();
        var owned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var badge in _grantedBadges)
        {
            if (!badge.IsValidFor(_identity.Fingerprint, _identity.PublicKeyHash)) continue;
            var type = badge.Payload.BadgeType;
            if (string.IsNullOrWhiteSpace(type) || !owned.Add(type)) continue;

            var def = BadgeCatalog.GetById(type);
            if (def != null && def.Kind == BadgeKind.Granted)
                Badges.Add(ToProfileBadge(def));
            else
                Badges.Add(new ProfileBadge(type, MaterialIconKind.Certificate, type,
                    badge.Payload.IssuerName ?? "NullWave", Brush("BrushTextSecondary")));
        }

        DateTime? createdUtc = _createdAt == default ? null : UtcTime.AsUtc(_createdAt);
        var earned = new List<(string Id, string Name)>();
        foreach (var def in BadgeCatalog.GetComputed())
            if (def.Rule != null && !owned.Contains(def.Id) && BadgeRuleEvaluator.IsEarned(def.Rule, BadgeMetric, createdUtc))
            {
                var badge = ToProfileBadge(def);
                Badges.Add(badge);
                earned.Add((def.Id, badge.Name));
            }

        foreach (var def in BadgeCatalog.Definitions.Values.Where(d => d.Kind == BadgeKind.Hidden))
            if (_prefs.Current.HiddenBadges.Contains(def.Id, StringComparer.OrdinalIgnoreCase)) Badges.Add(ToProfileBadge(def));

        AnnounceNewBadges(earned);

        NextBadges.Clear();
        var earnedIds = new HashSet<string>(Badges.Select(b => b.Id), StringComparer.OrdinalIgnoreCase);
        foreach (var next in BadgeCatalog.GetComputed()
                     .Where(d => d.Rule != null && !earnedIds.Contains(d.Id))
                     .Select(d => (Def: d, P: BadgeRuleEvaluator.Progress(d.Rule!, BadgeMetric)))
                     .Where(x => x.P != null)
                     .OrderByDescending(x => x.P!.Value.Current / x.P.Value.Target)
                     .Take(4))
        {
            var (cur, target) = next.P!.Value;
            NextBadges.Add(new LockedBadge(next.Def.Id, Enum.TryParse<MaterialIconKind>(next.Def.Icon, out var k) ? k : MaterialIconKind.Certificate,
                Loc(next.Def.NameKey, next.Def.Id), Loc(next.Def.DescKey, ""), Math.Min(100, cur / target * 100),
                $"{Math.Min(cur, target):0.#} / {target:0.#}"));
        }

        OnPropertyChanged(nameof(HasBadges));
        OnPropertyChanged(nameof(HasNextBadges));
    }

    /// <summary>One toast per newly earned badge. The first run only records what is already earned.</summary>
    private void AnnounceNewBadges(List<(string Id, string Name)> earned)
    {
        var p = _prefs.Current;
        if (!p.AnnouncedBadgesSeeded && _totalTracks == 0) return;   // the library may still be loading: do not record an empty list as "seen"
        var fresh = earned.Where(b => !p.AnnouncedBadges.Contains(b.Id, StringComparer.OrdinalIgnoreCase)).ToList();
        if (fresh.Count == 0 && p.AnnouncedBadgesSeeded) return;
        var quiet = !p.AnnouncedBadgesSeeded;
        _prefs.Update(x => { x.AnnouncedBadgesSeeded = true; x.AnnouncedBadges.AddRange(fresh.Select(b => b.Id)); });
        if (quiet) return;
        foreach (var b in fresh)
            ToastService.Instance.Show(string.Format(LocalizationService.Instance["Toast_BadgeEarned"], b.Name), ToastType.Success);
    }

    /// <summary>Adds a badge from its JSON text. A text over 16 KB or of the wrong form is refused with a message.</summary>
    public void ImportBadge(string json)
    {
        try
        {
            if (json.Length > 16_384)
            {
                ToastService.Instance.Show(LocalizationService.Instance["Profile_Badge_Invalid"], ToastType.Error);
                return;
            }
            
            var badge = JsonSerializer.Deserialize<SignedBadge>(json);
            if (badge == null || badge.Payload == null || badge.IsExpired || !badge.IsOfficial())
            {
                ToastService.Instance.Show(LocalizationService.Instance["Profile_Badge_Invalid"], ToastType.Error);
                return;
            }
            
            if (!badge.IsBoundTo(_identity.Fingerprint, _identity.PublicKeyHash))
            {
                ToastService.Instance.Show(LocalizationService.Instance["Profile_Badge_NotYours"], ToastType.Warning);
                return;
            }
            
            if (_grantedBadges.Any(b => string.Equals(b.Payload?.BadgeType, badge.Payload.BadgeType, StringComparison.OrdinalIgnoreCase)))
            {
                ToastService.Instance.Show(LocalizationService.Instance["Profile_Badge_AlreadyOwned"], ToastType.Info);
                return;
            }
            
            Directory.CreateDirectory(Path.GetDirectoryName(_badgesPath)!);
            var next = new List<SignedBadge>(_grantedBadges) { badge };
            var tmp = _badgesPath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(next));
            File.Move(tmp, _badgesPath, overwrite: true);
            _grantedBadges = next;
            
            Dispatcher.UIThread.Post(RefreshBadges);
            ToastService.Instance.Show(LocalizationService.Instance["Profile_Badge_Unlocked"], ToastType.Success);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Badge import failed");
            ToastService.Instance.Show(LocalizationService.Instance["Profile_Badge_Invalid"], ToastType.Error);
        }
    }
}
