using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Material.Icons;
using Serilog;
using NullWave.Models;
using NullWave.Services;
using NullWave.Services.Security;
using NullWave.Helpers;
using NullWave.ViewModels.Base;

namespace NullWave.ViewModels;

public partial class UserProfileViewModel : ViewModelBase, IDisposable
{
    private sealed record ProfileData(string Username, string Bio, string? AvatarPath, string? BannerImagePath, string? InstallId, DateTime CreatedAt);
    public sealed record ProfileBadge(string Id, MaterialIconKind Icon, string Name, string Description, IBrush ColorHex);
    /// <summary>A badge not earned yet, with how close the user is. Progress is 0-100.</summary>
    public sealed record LockedBadge(string Id, MaterialIconKind Icon, string Name, string Description, double Progress, string ProgressText);
    public sealed record TrackTag(string Tag, int Count);
    public sealed partial class ArtistStat(string name, int playCount) : ObservableObject
    {
        public string Name { get; } = name;
        public string PlaysText => string.Format(LocalizationService.Instance["Dup_Plays"], playCount);
        /// <summary>The saved photo; null shows the person icon.</summary>
        [ObservableProperty] private string? _imagePath;
        /// <summary>Author and licence of the photo, its tooltip.</summary>
        [ObservableProperty] private string? _photoCredit;
    }

    private readonly LibraryService? _library;
    private readonly PreferencesService _prefs;
    private readonly IdentityService _identity;
    private readonly Services.Integration.MetadataLookup? _metadata;
    private readonly Action<HashSet<string>> _prefsHandler;
    private readonly string _badgesPath;
    private List<SignedBadge> _grantedBadges = new();

    private string _username = string.Empty;
    private string _bio = string.Empty;
    private Bitmap? _avatar;
    private DateTime _createdAt;
    private string _savedUsername = string.Empty;
    private string _savedBio = string.Empty;
    private bool _savedHasAvatar;
    private string? _savedAvatarPath;
    private string? _savedBannerImagePath;
    private bool _showSaveToast;
    private string _toastMessage = string.Empty;
    private string _installId = string.Empty;
    private string? _avatarPath;
    private string? _bannerImagePath;
    private TimeSpan _totalListeningTime;
    private int _totalTracks;
    private int _totalFavorites;
    private int _totalPlays;
    private int _totalSkips;
    private string _mostPlayedTrack = "-";
    private Guid? _mostPlayedTrackId;
    private string? _mostPlayedTrackArtPath;
    private string _mostPlayedArtist = "-";
    private int _youtubeCount;
    private int _soundCloudCount;
    private int _localCount;
    private string _longestTrack = "-";
    private string _shortestTrack = "-";
    private string _averageTrackLength = "0:00";
    private int _currentStreak;
    private int _longestStreak;
    private int _radioStations;
    private double _audiobookHours;
    private Dictionary<string, double> _tasteDistribution = new();
    private Dictionary<string, double> _moodDistribution = new();
    private System.Threading.Timer? _saveTimer;
    private string _shareCode = "";
    private Bitmap? _shareQr;

    public ObservableCollection<ProfileBadge> Badges { get; } = new();
    public bool HasBadges => Badges.Count > 0;
    /// <summary>The nearest few badges still to earn, with progress bars.</summary>
    public ObservableCollection<LockedBadge> NextBadges { get; } = new();
    public bool HasNextBadges => NextBadges.Count > 0;
    public ObservableCollection<TrackTag> TopTags { get; } = new();
    public bool HasTopTags => TopTags.Count > 0;
    public ObservableCollection<ArtistStat> TopArtists { get; } = new();
    public bool HasTopArtists => TopArtists.Count > 0;
    public ObservableCollection<Track> RecentlyPlayed { get; } = new();
    public bool HasRecentlyPlayed => RecentlyPlayed.Count > 0;
    public bool HasTopTrack => _mostPlayedTrackId != null;
    public ObservableCollection<LiveNotification> ActiveToasts => ToastService.Instance.ActiveToasts;

    public event Action<string>? TagClickedRequested;
    public event Action<Guid>? PlayTrackByIdRequested;

    /// <summary>The yearly recap, opened from the Activity tab.</summary>
    public RecapViewModel? Recap { get; set; }

    public string TotalListeningTimeDisplay => DurationFormatter.FormatListeningTime(_totalListeningTime);
    public string LongestTrack => _longestTrack;
    public string ShortestTrack => _shortestTrack;
    public string AverageTrackLength => _averageTrackLength;
    public int CurrentStreak => _currentStreak;
    public int LongestStreak => _longestStreak;
    public bool OfferCopiedText => _prefs.Current.OfferCopiedText;
    public bool ShowListeningStreak => _prefs.Current.ListeningStreakEnabled;
    public bool HasStreakChip => ShowListeningStreak && _currentStreak > 0;
    public string StreakChipText => string.Format(Loc("Profile_Streak_Chip", "{0}"), _currentStreak);
    public string StreakToday { get; private set; } = string.Empty;
    public string StreakProtection { get; private set; } = string.Empty;
    public string StreakMilestones { get; private set; } = string.Empty;
    public Dictionary<string, double> TasteDistribution => _tasteDistribution;
    public Dictionary<string, double> MoodDistribution => _moodDistribution;

    /// <param name="metadata">Finds photos of the top artists; without it only saved ones are shown.</param>
    public UserProfileViewModel(LibraryService? library, PreferencesService prefs, IdentityService identity, Services.Integration.MetadataLookup? metadata = null)
    {
        _metadata = metadata;
        _library = library;
        _prefs = prefs;
        _identity = identity;
        _prefsHandler = changed =>
        {
            if (changed.Contains(nameof(Preferences.ListeningStreakEnabled)))
            { OnPropertyChanged(nameof(ShowListeningStreak)); OnPropertyChanged(nameof(HasStreakChip)); }

            if (!changed.Contains(nameof(Preferences.ForceAllFeatures)) &&
                !changed.Contains(nameof(Preferences.EnableExperimentalFeatures)))
                return;

            OnPropertyChanged(nameof(IsExperimentalModeActive));
            OnPropertyChanged(nameof(ShowAdvancedFeatures));
        };
        _prefs.Changed += _prefsHandler;
        _badgesPath = NullWavePaths.BadgesPath;
        Load();
        _savedUsername = _username; _savedBio = _bio; _savedHasAvatar = HasAvatar; _savedAvatarPath = _avatarPath; _savedBannerImagePath = _bannerImagePath;
        
        InitializeCommands();

        if (_library != null) _library.LibraryChanged += OnLibraryChanged;
        Dispatcher.UIThread.Post(UpdateStatistics);
    }

    /// <summary>Rebuilds the badge texts in the new language (on the UI thread).</summary>
    protected override void OnLocaleChanged()
    {
        Dispatcher.UIThread.Post(RefreshBadges);
    }

    private static string L(string key) => LocalizationService.Instance[key];

    public string UsernameDisplay =>
        string.IsNullOrWhiteSpace(_username)
            ? L("Profile_Default_Username")
            : _username;

    public string BioDisplay =>
        string.IsNullOrWhiteSpace(_bio)
            ? L("Profile_Default_Bio")
            : _bio;

    private bool _isSavingChanges;
    public bool IsSavingChanges { get => _isSavingChanges; private set { _isSavingChanges = value; OnPropertyChanged(); } }
    private bool _isEditorOpen;
    public bool IsEditorOpen { get => _isEditorOpen; set { _isEditorOpen = value; OnPropertyChanged(); } }

    public string BannerColor { get => _prefs.Current.ProfileBannerColor; set { _prefs.Update(p => p.ProfileBannerColor = value); OnPropertyChanged(); OnPropertyChanged(nameof(IsCustomBanner)); OnPropertyChanged(nameof(IsDefaultBanner)); } }
    public string? BannerImagePath { get => _bannerImagePath; set { _bannerImagePath = value; OnPropertyChanged(); OnPropertyChanged(nameof(HasBannerImage)); OnPropertyChanged(nameof(IsCustomBanner)); OnPropertyChanged(nameof(IsDefaultBanner)); } }
    public bool HasBannerImage => !string.IsNullOrEmpty(BannerImagePath);
    public bool IsCustomBanner => !HasBannerImage && !string.IsNullOrEmpty(BannerColor) && BannerColor != "accent";
    public bool IsDefaultBanner => !HasBannerImage && !IsCustomBanner;
    public string ProfileFrameStyle { get => _prefs.Current.ProfileFrameStyle; set { _prefs.Update(p => p.ProfileFrameStyle = value); OnPropertyChanged(); ThemeService.Instance.ApplyProfileFrame(value); DebouncedSave(); } }
    /// <summary>Device pairing, owned by Settings; shown in the Sharing area.</summary>
    public NullWave.ViewModels.Settings.DevicesViewModel? Devices { get; set; }
    public bool TrackSharingEnabled { get => _prefs.Current.EnableTrackSharing; set { _prefs.Update(p => p.EnableTrackSharing = value); OnPropertyChanged(); DebouncedSave(); } }
    /// <summary>Asked for only when it is shown: a new identity key can wait for the system keyring.</summary>
    public string InstallId => string.IsNullOrEmpty(_installId) ? _installId = _identity.Fingerprint : _installId;
    public string DataDirDisplay => NullWavePaths.DataDir;
    [RelayCommand] private void OpenDataFolder() => ShellHelper.OpenFolder(NullWavePaths.DataDir);
    public string ToastMessage
    {
        get => string.IsNullOrWhiteSpace(_toastMessage) ? L("Profile_Saved") : _toastMessage;
        private set
        {
            _toastMessage = value;
            OnPropertyChanged();
        }
    }
    public string Username
    {
        get => _username;
        set
        {
            _username = value;
            _shareQr = null; // it carries the name and the bio
            OnPropertyChanged();
            OnPropertyChanged(nameof(UsernameDisplay));
            MarkDirty();
            DebouncedSave();
        }
    }
    public string Bio
    {
        get => _bio;
        set
        {
            _bio = value.Length > 160 ? value[..160] : value;
            _shareQr = null; // it carries the name and the bio
            OnPropertyChanged();
            OnPropertyChanged(nameof(BioLength));
            OnPropertyChanged(nameof(BioDisplay));
            MarkDirty();
            DebouncedSave();
        }
    }
    public int BioLength => Bio?.Length ?? 0;
    public Bitmap? Avatar { get => _avatar; private set { _avatar = value; OnPropertyChanged(); OnPropertyChanged(nameof(HasAvatar)); } }
    public bool HasAvatar => _avatar != null;
    public bool IsDirty => _username != _savedUsername || _bio != _savedBio || HasAvatar != _savedHasAvatar || _avatarPath != _savedAvatarPath || _bannerImagePath != _savedBannerImagePath;
    public bool ShowSaveToast { get => _showSaveToast; private set { _showSaveToast = value; OnPropertyChanged(); } }
    public bool IsExperimentalModeActive => _prefs.Current.EnableExperimentalFeatures || CheckDevAccess();
    public bool ShowAdvancedFeatures => _prefs.Current.ForceAllFeatures || IsExperimentalModeActive;

    
    public int TotalTracks => _totalTracks;
    public int TotalFavorites => _totalFavorites;
    public int TotalPlays => _totalPlays;
    public int TotalSkips => _totalSkips;
    public string MostPlayedTrack => _mostPlayedTrack;
    public string? MostPlayedTrackArtPath => _mostPlayedTrackArtPath;
    public bool HasMostPlayedTrackArt => !string.IsNullOrEmpty(MostPlayedTrackArtPath);
    public string MostPlayedArtist => _mostPlayedArtist;
    public string MemberSince => LocalizationService.MonthAndYear((_createdAt == default ? DateTime.UtcNow : UtcTime.AsUtc(_createdAt)).ToLocalTime());
    /// <summary>The month in "Member since" follows a language switch.</summary>
    public void RefreshLanguage() => OnPropertyChanged(nameof(MemberSince));
    public int YouTubeCount => _youtubeCount;
    public int SoundCloudCount => _soundCloudCount;
    public int LocalCount => _localCount;
    public int YouTubePercentage => TotalTracks > 0 ? (YouTubeCount * 100) / TotalTracks : 0;
    public int SoundCloudPercentage => TotalTracks > 0 ? (SoundCloudCount * 100) / TotalTracks : 0;
    public int LocalPercentage => TotalTracks > 0 ? (LocalCount * 100) / TotalTracks : 0;
    public string YouTubePercentageText => $"{YouTubeCount} ({YouTubePercentage}%)";
    public string SoundCloudPercentageText => $"{SoundCloudCount} ({SoundCloudPercentage}%)";
    public string LocalPercentageText => $"{LocalCount} ({LocalPercentage}%)";
    public string ShareCode => _shareCode;
    public Bitmap? ShareQrBitmap => _shareQr;
    public string ShareString => ProfileShareService.Encode(BuildSharePayload(), _identity);
    public ProfileSharePayload? LastGuest { get; private set; }
    public double GuestOverlap { get; private set; }
    public string GuestOverlapText => LastGuest == null ? "" : string.Format(LocalizationService.Instance["Profile_Guest_Overlap"], (int)(GuestOverlap * 100), LastGuest.Name)
        + " - " + LocalizationService.Instance[LastGuest.IsVerified ? "Profile_Guest_Verified" : "Profile_Guest_Unverified"];

    public ICommand PickAvatarCommand { get; private set; } = null!;
    public ICommand ResetAvatarCommand { get; private set; } = null!;
    public ICommand ManualSaveCommand { get; private set; } = null!;
    public ICommand ToggleEditorCommand { get; private set; } = null!;
    public ICommand OpenEditorCommand { get; private set; } = null!;
    public ICommand CloseEditorCommand { get; private set; } = null!;
    public ICommand SetBannerColorCommand { get; private set; } = null!;
    public ICommand PickBannerImageCommand { get; private set; } = null!;
    public ICommand ClearBannerImageCommand { get; private set; } = null!;
    public ICommand SetProfileFrameCommand { get; private set; } = null!;
    public ICommand FilterByTagCommand { get; private set; } = null!;
    public ICommand PlayTopTrackCommand { get; private set; } = null!;
    public ICommand CopyInstallIdCommand { get; private set; } = null!;
    public ICommand CopyShareStringCommand { get; private set; } = null!;
    public ICommand ImportShareStringCommand { get; private set; } = null!;
    public ICommand QueueMatchingTracksCommand { get; private set; } = null!;

    /// <summary>
    /// When NullWave was first used: the age of the data folder or the first song added, whichever is older. The folder alone
    /// is not enough, because on Linux .NET gives its last change instead of its creation.
    /// </summary>
    internal static DateTime FirstUse(DateTime folderUtc, IEnumerable<Track> tracks) => tracks
        .Select(t => UtcTime.AsUtc(t.DateAdded))
        .Where(added => added > DateTime.UnixEpoch) // no date
        .Append(folderUtc).Min();

    private void Load()
    {
        try
        {
            string dir = NullWavePaths.DataDir;
            string filePath = NullWavePaths.ProfilePath;
            if (File.Exists(filePath))
            {
                string json = File.ReadAllText(filePath);
                var data = JsonSerializer.Deserialize<ProfileData>(json);
                if (data != null)
                {
                    _username = data.Username; _bio = data.Bio; _createdAt = data.CreatedAt;
                    // Legacy installs persisted the English defaults as real values; treat them as unset.
                    if (_username == "Listener") _username = string.Empty;
                    if (_bio == "No bio yet") _bio = string.Empty;
                    var rawAvatar = data.AvatarPath;
                    if (!string.IsNullOrEmpty(rawAvatar)) _avatarPath = Path.IsPathRooted(rawAvatar) && File.Exists(rawAvatar) ? rawAvatar : Path.Combine(GetProfileAssetsDirectory(), Path.GetFileName(rawAvatar));
                    var rawBanner = data.BannerImagePath;
                    if (!string.IsNullOrEmpty(rawBanner)) _bannerImagePath = Path.IsPathRooted(rawBanner) && File.Exists(rawBanner) ? rawBanner : Path.Combine(GetProfileAssetsDirectory(), Path.GetFileName(rawBanner));
                    _installId = data.InstallId ?? string.Empty;
                }
            }
            try { if (File.Exists(_badgesPath)) _grantedBadges = JsonSerializer.Deserialize<List<SignedBadge>>(File.ReadAllText(_badgesPath)) ?? new(); }
            catch (Exception ex) { Log.Warning(ex, "Failed to load granted badges."); }
            if (_createdAt == default)
            {
                // Profiles saved before 0.7 can lack the date.
                _createdAt = File.Exists(filePath) ? FirstUse(Directory.GetCreationTimeUtc(dir), _library?.GetAll() ?? []) : DateTime.UtcNow;
                _ = SaveInternalAsync(showToast: false);
            }
            if (!string.IsNullOrEmpty(_avatarPath) && File.Exists(_avatarPath))
            {
                using var fileStream = File.OpenRead(_avatarPath);
                var memoryStream = new MemoryStream();
                fileStream.CopyTo(memoryStream);
                memoryStream.Position = 0;
                Avatar = new Bitmap(memoryStream);
            }
        }
        catch (Exception ex) { Log.Error(ex, "Failed to load user profile configuration."); }
    }

    private async Task ManualSaveAsync() { _saveTimer?.Dispose(); IsSavingChanges = true; await SaveInternalAsync(showToast: true); }

    /// <summary>At quit: writes a change the 2 second timer has not saved yet.</summary>
    public void SaveNow()
    {
        if (!IsDirty) return;
        _saveTimer?.Dispose();
        try { Task.Run(WriteProfileAsync).Wait(TimeSpan.FromSeconds(2)); }
        catch (AggregateException ex) { Log.Error(ex, "Failed to save user profile."); }
    }

    private async Task WriteProfileAsync()
    {
        string dir = NullWavePaths.DataDir;
        if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
        string filePath = NullWavePaths.ProfilePath;
        var data = new ProfileData(Username, Bio, string.IsNullOrEmpty(_avatarPath) ? null : Path.GetFileName(_avatarPath), string.IsNullOrEmpty(_bannerImagePath) ? null : Path.GetFileName(_bannerImagePath), _installId, _createdAt);
        string json = JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true });
        // Written aside and swapped in: a crash half way must not leave a cut-off profile, which loads as blank.
        var temp = $"{filePath}.{Guid.NewGuid():N}.tmp";
        try
        {
            await File.WriteAllTextAsync(temp, json);
            File.Move(temp, filePath, overwrite: true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
        _savedUsername = data.Username; _savedBio = data.Bio; _savedHasAvatar = HasAvatar; _savedAvatarPath = _avatarPath; _savedBannerImagePath = _bannerImagePath;
    }

    private async Task SaveInternalAsync(bool showToast)
    {
        try
        {
            await WriteProfileAsync();
            MarkDirty();
            if (_shareCode.Length > 0) await Dispatcher.UIThread.InvokeAsync(EnsureShareAssets); // the pass on screen follows a new name
            if (showToast) { await Dispatcher.UIThread.InvokeAsync(() => ShowSaveToast = true); await Task.Delay(2500); await Dispatcher.UIThread.InvokeAsync(() => ShowSaveToast = false); }
        }
        catch (Exception ex) { Log.Error(ex, "Failed to save user profile."); }
        finally { await Dispatcher.UIThread.InvokeAsync(() => IsSavingChanges = false); }
    }

    private void MarkDirty()
    {
        OnPropertyChanged(nameof(IsDirty));
        OnPropertyChanged(nameof(UsernameDisplay));
        OnPropertyChanged(nameof(BioDisplay));
    }

    private void DebouncedSave()
    {
        Dispatcher.UIThread.Post(() => IsSavingChanges = true);
        _saveTimer?.Dispose();
        _saveTimer = new System.Threading.Timer(async _ => await SaveInternalAsync(showToast: false), null, 2000, System.Threading.Timeout.Infinite);
    }

    private static string GetProfileAssetsDirectory() => NullWavePaths.ProfileAssetsDir;

    private static void TryDeleteProfileAsset(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        try
        {
            string fullPath = PathHelper.Resolve(path) ?? path;
            string assetsDirectory = Path.GetFullPath(GetProfileAssetsDirectory()).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string candidate = Path.GetFullPath(fullPath);
            if (File.Exists(candidate) && candidate.StartsWith(assetsDirectory, StringComparison.OrdinalIgnoreCase)) File.Delete(candidate);
        }
        catch (Exception ex) { Log.Warning(ex, "Failed to delete old profile asset: {Path}", path); }
    }

    /// <summary>Stops the timers and unsubscribes from preference and library events.</summary>
    public void Dispose()
    {
        _saveTimer?.Dispose();
        _prefs.Changed -= _prefsHandler;
        if (_library != null) _library.LibraryChanged -= OnLibraryChanged;
        _statsTimer?.Stop();
    }

    private static bool CheckDevAccess() => NullWave.Helpers.DevMode.IsEnabled;
}