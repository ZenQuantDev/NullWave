using System;
using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input.Platform;
using Avalonia.Threading;
using NullWave.Helpers;
using NullWave.Helpers.Logging;
using NullWave.Models;
using NullWave.Services;
using NullWave.Plugins.Contracts;
using NullWave.Services.Integration;
using NullWave.Services.Security;
using NullWave.ViewModels.Base;
using Serilog;

namespace NullWave.ViewModels;

public class TrackDetailViewModel : ViewModelBase
{

    private static readonly HttpClient ArtistHttp = NullWave.Helpers.UrlGuard.CreateImageClient();

    // Per-artist memoization: clicking several tracks of one artist asks the sources once. Only a complete answer
    // (bio and photo) is kept for the session; a partial one, or "no photo", expires so a one-off outage heals.
    private static readonly TimeSpan PartialLifetime = TimeSpan.FromMinutes(10);
    internal static readonly ConcurrentDictionary<string, (ArtistDetails? Info, DateTime Expires)> ArtistInfoCache = new();
    internal static readonly ConcurrentDictionary<string, (string? Path, DateTime Expires)> ArtistImagePathCache = new();

    internal static void CacheInfo(string artist, ArtistDetails? info)
    {
        if (info == null) return; // a failure is asked again next time
        var complete = !string.IsNullOrWhiteSpace(info.Bio) && info.ImageUrl != null;
        ArtistInfoCache[artist] = (info, complete ? DateTime.MaxValue : DateTime.UtcNow + PartialLifetime);
    }

    internal static void CacheImage(string artist, string? path) =>
        ArtistImagePathCache[artist] = (path, path != null ? DateTime.MaxValue : DateTime.UtcNow + PartialLifetime);

    /// <summary>After an outage, the short-lived "nothing found" answers are asked again.</summary>
    internal static void ForgetPartialAnswers()
    {
        foreach (var e in ArtistInfoCache.Where(e => e.Value.Expires != DateTime.MaxValue)) ArtistInfoCache.TryRemove(e.Key, out _);
        foreach (var e in ArtistImagePathCache.Where(e => e.Value.Path == null)) ArtistImagePathCache.TryRemove(e.Key, out _);
    }

    // The last answer and photo are kept beside the covers, so the panel still has them offline.
    private static string InfoFile(string dir, string artist) => Path.Combine(dir, $"artist_{NullWave.Helpers.FileNamer.ReplaceInvalid(artist)}.json");

    internal static void SaveArtistInfo(string dir, string artist, ArtistDetails info)
    {
        try
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(InfoFile(dir, artist), System.Text.Json.JsonSerializer.Serialize(info));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log.Debug(ex, "[TrackDetailViewModel] Artist info not saved"); }
    }

    internal static ArtistDetails? SavedArtistInfo(string dir, string artist)
    {
        try
        {
            var file = InfoFile(dir, artist);
            return File.Exists(file) ? System.Text.Json.JsonSerializer.Deserialize<ArtistDetails>(File.ReadAllText(file)) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException) { return null; }
    }

    internal static string? SavedArtistPhoto(string dir, string artist)
    {
        if (!Directory.Exists(dir)) return null;
        // Exactly name + 8 hex: "artist_A_*" alone would also match the artist "A_B".
        var name = new System.Text.RegularExpressions.Regex($"^artist_{System.Text.RegularExpressions.Regex.Escape(NullWave.Helpers.FileNamer.ReplaceInvalid(artist))}_[0-9A-F]{{8}}\\.jpg$");
        return new DirectoryInfo(dir).EnumerateFiles("artist_*.jpg")
            .Where(f => f.Length > 0 && name.IsMatch(f.Name))
            .OrderByDescending(f => f.LastWriteTimeUtc)
            .FirstOrDefault()?.FullName;
    }

    private readonly LibraryService _library;
    private readonly MetadataLookup _metadata;
    private readonly IdentityService _identity;
    private readonly PreferencesService _prefs;

    private Track? _currentTrack;
    private bool _isOpen;
    private string _editTitle = string.Empty;
    private string _editArtist = string.Empty;
    private string _editNotes = string.Empty;
    private string _newTag = string.Empty;
    private string _copyStatus = "Copy";
    private bool _isCopying;

    private string? _otherArtists;
    /// <summary>The other credits of a track by several artists (at most 5 more), shown under the main artist.</summary>
    public string? OtherArtists
    {
        get => _otherArtists;
        private set { _otherArtists = value; OnPropertyChanged(); OnPropertyChanged(nameof(HasOtherArtists)); }
    }
    public bool HasOtherArtists => !string.IsNullOrEmpty(OtherArtists);

    internal static string? OtherCredits(string? artist) =>
        NullWave.Helpers.TrackNormalizer.SplitArtistCredits(artist ?? "").Skip(1).Take(5) is var rest && rest.Any() ? string.Join(" · ", rest) : null;

    private string? _artistBio;
    public string? ArtistBio
    {
        get => _artistBio;
        set { _artistBio = value; OnPropertyChanged(); OnPropertyChanged(nameof(HasArtistBio)); OnPropertyChanged(nameof(ShowNoBio)); }
    }

    private bool _isBioExpanded;
    public bool IsBioExpanded
    {
        get => _isBioExpanded;
        set { _isBioExpanded = value; OnPropertyChanged(); OnPropertyChanged(nameof(BioMaxLines)); OnPropertyChanged(nameof(BioToggleText)); }
    }
    public int BioMaxLines => IsBioExpanded ? 0 : 4; // 0 = no limit
    public string BioToggleText => LocalizationService.Instance[IsBioExpanded ? "Detail_Bio_Less" : "Detail_Bio_More"];
    public ICommand ToggleBioCommand => new RelayCommand(() => IsBioExpanded = !IsBioExpanded);

    private string? _artistListeners;
    public string? ArtistListeners
    {
        get => _artistListeners;
        set { _artistListeners = value; OnPropertyChanged(); OnPropertyChanged(nameof(HasListeners)); }
    }
    public bool HasListeners
    {
        get => !string.IsNullOrEmpty(ArtistListeners);
    }

    public ObservableCollection<string> SimilarArtists { get; } = new();

    private bool _hasSimilarArtists;
    public bool HasSimilarArtists
    {
        get => _hasSimilarArtists;
        set { _hasSimilarArtists = value; OnPropertyChanged(); }
    }

    private string? _artistImagePath;
    public string? ArtistImagePath
    {
        get => _artistImagePath;
        set { _artistImagePath = value; OnPropertyChanged(); }
    }

    private bool _isLoadingArtistInfo;
    public bool IsLoadingArtistInfo
    {
        get => _isLoadingArtistInfo;
        set { _isLoadingArtistInfo = value; OnPropertyChanged(); OnPropertyChanged(nameof(ShowNoBio)); }
    }

    private int _libraryArtistTrackCount;
    public int LibraryArtistTrackCount
    {
        get => _libraryArtistTrackCount;
        set { _libraryArtistTrackCount = value; OnPropertyChanged(); OnPropertyChanged(nameof(HasLibraryCount)); }
    }

    public bool HasArtistBio => !string.IsNullOrWhiteSpace(ArtistBio);
    public bool ShowNoBio => !IsLoadingArtistInfo && !HasArtistBio;
    public bool HasLibraryCount => LibraryArtistTrackCount > 0;

    public bool IsOpen
    {
        get => _isOpen;
        set
        {
            _isOpen = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(PanelWidth));
            OnPropertyChanged(nameof(PanelOpacity));
            if (!_isOpen && _currentTrack != null)
            {
                _currentTrack.PropertyChanged -= OnTrackPropertyChanged;
                _currentTrack = null;
            }
        }
    }

    public double PanelWidth => _isOpen ? 320 : 0;
    public double PanelOpacity => _isOpen ? 1.0 : 0.0;

    public string EditTitle { get => _editTitle; set { _editTitle = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    public string EditArtist { get => _editArtist; set { _editArtist = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    public string EditNotes { get => _editNotes; set { _editNotes = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }

    /// <summary>True once title, artist, notes or tags differ from the saved track; the Save button shows only then.</summary>
    public bool IsDirty => _currentTrack is { } t
        && (EditTitle.Trim() != t.Title || EditArtist.Trim() != t.Artist || EditNotes != (t.Notes ?? string.Empty) || !Tags.SequenceEqual(t.Tags));
    public string NewTag { get => _newTag; set { _newTag = value; OnPropertyChanged(); } }
    public string CopyStatus { get => _copyStatus; set { _copyStatus = value; OnPropertyChanged(); } }

    public ObservableCollection<string> Tags { get; } = new();

    public string? CurrentTrackArtPath => _currentTrack?.AlbumArtPath;
    public bool HasCustomArt => NullWavePaths.IsCustomArt(_currentTrack?.AlbumArtPath);
    public string DisplayUrl => _currentTrack?.Url ?? _currentTrack?.FilePath ?? "-";
    
    public string DisplaySource => _currentTrack?.MediaType switch
    {
        MediaType.Radio     => "Live",
        MediaType.Audiobook => "Audiobook",
        _ => _currentTrack?.Source.ToString() ?? "-"
    };
    public string? DisplayAlbum => string.IsNullOrWhiteSpace(_currentTrack?.Album) ? null : _currentTrack.Album;
    public string DisplayDateAdded => _currentTrack?.DateAdded.ToString("dd MMM yyyy") ?? "-";
    public string DisplayLastPlayed => _currentTrack?.LastPlayed?.ToString("dd MMM yyyy HH:mm") ?? LocalizationService.Instance["Detail_Never"];
    public string DisplayPlayCount => _currentTrack?.PlayCount.ToString() ?? "0";
    public string DisplayDuration => _currentTrack?.DisplayDuration ?? "-";
    
    public string DisplaySkipWeight
    {
        get
        {
            if (_currentTrack == null) return "0";
            var skipCount = _currentTrack.SkipCount;
            if (_currentTrack.LastSkipped.HasValue && _currentTrack.LastSkipped.Value != DateTime.MinValue)
            {
                var daysSinceLastSkip = (DateTime.UtcNow - _currentTrack.LastSkipped.Value).TotalDays;
                var decayFactor = Math.Pow(0.5, daysSinceLastSkip);
                skipCount = (int)Math.Round(skipCount * decayFactor);
            }
            return skipCount.ToString();
        }
    }

    public string DisplayLastSkipped => _currentTrack?.LastSkipped?.ToString("dd MMM yyyy HH:mm") ?? LocalizationService.Instance["Detail_Never"];
    public bool IsFavorite => _currentTrack?.IsFavorite ?? false;
    public bool IsTrackSharingEnabled => _prefs.Current.EnableTrackSharing;
    public bool HasUrl => !string.IsNullOrEmpty(_currentTrack?.Url);

    public ICommand SaveCommand { get; }
    public ICommand CloseCommand { get; }
    public ICommand AddTagCommand { get; }
    public ICommand RemoveTagCommand { get; }
    public ICommand ToggleFavoriteCommand { get; }
    public ICommand CopyUrlCommand { get; }
    public ICommand CopyShareLinkCommand { get; }
    public ICommand RelinkFileCommand { get; }
    public ICommand ChangeCoverCommand { get; }
    public ICommand ResetCoverCommand { get; }

    public TrackDetailViewModel(LibraryService library, MetadataLookup metadata, IdentityService identity, PreferencesService prefs)
    {
        _library = library;
        _metadata = metadata;
        _identity = identity;
        _prefs = prefs;

        SaveCommand = new RelayCommand(Save);
        Tags.CollectionChanged += (_, _) => OnPropertyChanged(nameof(IsDirty));
        CloseCommand = new RelayCommand(() => IsOpen = false);
        AddTagCommand = new RelayCommand(AddTag);
        RemoveTagCommand = new RelayCommand<string>(RemoveTag);
        ToggleFavoriteCommand = new RelayCommand(ToggleFavorite);
        CopyUrlCommand = new RelayCommand(async () => await CopyUrlAsync());
        CopyShareLinkCommand = new RelayCommand(async () => await CopyShareLinkAsync(), () => IsTrackSharingEnabled);
        RelinkFileCommand = new RelayCommand(async () => await RelinkFileAsync());
        ChangeCoverCommand = new RelayCommand(async () =>
        {
            if (_currentTrack is not { } track) return;
            var image = await DialogService.Instance.PickFileAsync(
                LocalizationService.Instance["Cover_Picker_Title"], "*.jpg", "*.jpeg", "*.png", "*.webp", "*.bmp");
            if (!string.IsNullOrEmpty(image)) await LibraryViewModel.ApplyCoverAsync(_library, new[] { track }, image);
        });
        ResetCoverCommand = new RelayCommand(async () =>
        {
            if (_currentTrack is { } track) await Task.Run(() => _library.ResetArt(new[] { track }));
        });
    }

    public void CloseIfShowing(Guid id)
    {
        if (_currentTrack?.Id == id) IsOpen = false;
    }

    public void OpenFor(Track track)
    {
        if (_currentTrack != null)
            _currentTrack.PropertyChanged -= OnTrackPropertyChanged;

        _currentTrack = track;
        track.PropertyChanged += OnTrackPropertyChanged;

        EditTitle = track.Title;
        EditArtist = track.Artist;
        EditNotes = track.Notes ?? string.Empty;

        Tags.Clear();
        foreach (var tag in track.Tags) Tags.Add(tag);

        RefreshDisplayProperties();
        IsOpen = true;

        ArtistBio = null;
        ArtistListeners = null;
        ArtistImagePath = null;
        SimilarArtists.Clear();
        HasSimilarArtists = false;
        LibraryArtistTrackCount = 0;
        IsBioExpanded = false;

        _ = LoadArtistInfoAsync(track);
    }

    private void OnTrackPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        RefreshDisplayProperties();
    }

    private void RefreshDisplayProperties()
    {
        OnPropertyChanged(nameof(CurrentTrackArtPath));
        OnPropertyChanged(nameof(HasCustomArt));
        OnPropertyChanged(nameof(DisplayUrl));
        OnPropertyChanged(nameof(DisplaySource));
        OnPropertyChanged(nameof(DisplayAlbum));
        OnPropertyChanged(nameof(DisplayDateAdded));
        OnPropertyChanged(nameof(DisplayLastPlayed));
        OnPropertyChanged(nameof(DisplayPlayCount));
        OnPropertyChanged(nameof(DisplaySkipWeight));
        OnPropertyChanged(nameof(DisplayLastSkipped));
        OnPropertyChanged(nameof(IsFavorite));
        OnPropertyChanged(nameof(DisplayDuration));
        OnPropertyChanged(nameof(IsTrackSharingEnabled));
        ((RelayCommand)CopyShareLinkCommand).RaiseCanExecuteChanged();
        OnPropertyChanged(nameof(HasUrl));
        OnPropertyChanged(nameof(IsDirty));
    }

    private void Save()
    {
        if (_currentTrack == null) return;
        _currentTrack.Title = EditTitle.Trim();
        _currentTrack.Artist = EditArtist.Trim();
        _currentTrack.Notes = EditNotes;
        _currentTrack.TitleForceCleaned = true;

        _currentTrack.Tags.Clear();
        foreach (var tag in Tags) _currentTrack.Tags.Add(tag);

        _library.Update(_currentTrack);
        _library.UpdateFileTags(_currentTrack, userEdit: true);

        string alteredFieldsSummary = $"Title=\"{EditTitle}\", Artist=\"{EditArtist}\", TotalTagsCount={Tags.Count}";
        NullActionLogger.TrackEdited(_currentTrack.Id.ToString(), alteredFieldsSummary, "TrackDetailViewModel");
        Log.Information("Track details saved: {Title}", EditTitle);
        ToastService.Instance.Show(LocalizationService.Instance["Toast_Detail_Saved"], ToastType.Success);
        OnPropertyChanged(nameof(IsDirty));
    }

    private void AddTag()
    {
        var tag = NewTag.Trim();
        if (string.IsNullOrWhiteSpace(tag) || Tags.Contains(tag)) return;
        Tags.Add(tag);
        NewTag = string.Empty;
    }

    private void RemoveTag(string? tag)
    {
        if (tag == null) return;
        Tags.Remove(tag);
    }

    private void ToggleFavorite()
    {
        if (_currentTrack == null) return;
        bool expectedNewState = !_currentTrack.IsFavorite;
        _library.ToggleFavorite(_currentTrack.Id);
        NullActionLogger.FavoriteToggled(_currentTrack.Id.ToString(), expectedNewState, "TrackDetailViewModel");
        OnPropertyChanged(nameof(IsFavorite));
    }

    private async Task CopyUrlAsync()
    {
        if (_isCopying) return;
        try
        {
            _isCopying = true;
            if (await Helpers.ClipboardHelper.CopyTrackLinkAsync(_currentTrack, _prefs, _identity))
            {
                CopyStatus = "Copied!";
                await Task.Delay(2000);
            }
            else
            {
                CopyStatus = "Failed";
                await Task.Delay(2000);
            }
        }
        finally
        {
            CopyStatus = "Copy";
            _isCopying = false;
        }
    }

    private async Task CopyShareLinkAsync()
    {
        // P4: the sharing switch is enforced here too, not only by the hidden button.
        if (_currentTrack == null || !IsTrackSharingEnabled || string.IsNullOrEmpty(_identity.Fingerprint)) return;
        var window = Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop ? desktop.MainWindow : null;
        if (window == null) return;
        var clipboard = TopLevel.GetTopLevel(window)?.Clipboard;
        if (clipboard == null) return;

        try
        {
            var shareUrl = ShareLink.Track(_identity.Fingerprint, _currentTrack.Id);
            await clipboard.SetTextAsync(shareUrl);
            ToastService.Instance.Show(LocalizationService.Instance["Toast_Detail_ShareCopied"], ToastType.Success, durationMs: 4000);
            Log.Information("Track share link copied"); // never log the link (P3)
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to copy track share link to clipboard.");
            ToastService.Instance.Show(LocalizationService.Instance["Toast_Detail_ShareFailed"], ToastType.Error);
        }
    }

    private async Task RelinkFileAsync()
    {
        if (_currentTrack == null) return;
        var window = Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop
            ? desktop.MainWindow : null;
        if (window == null) return;

        var result = await new Views.Dialogs.RelinkDialog(_currentTrack.Url ?? "").ShowDialog<Views.Dialogs.RelinkResult>(window);
        if (result.Cancelled) return;

        string changes = "";

        if (result.Path != null)
        {
            _currentTrack.FilePath = result.Path;
            await _library.RefreshAlbumArtAsync(_currentTrack);
            changes += $"FilePath relinked to \"{result.Path}\"";
            Log.Information("Track relinked to local file: {Title} > {Path}", _currentTrack.Title, result.Path);
        }

        if (result.Url != null)
        {
            _currentTrack.Url = result.Url;
            if (changes.Length > 0) changes += ", ";
            changes += $"Url relinked to \"{result.Url}\"";
            Log.Information("Track relinked to URL: {Title} > {Url}", _currentTrack.Title, result.Url);
        }

        _library.Update(_currentTrack);
        NullActionLogger.TrackEdited(_currentTrack.Id.ToString(), changes, "TrackDetailViewModel");
        ToastService.Instance.Show(string.Format(LocalizationService.Instance["Toast_Detail_Relinked"], _currentTrack.Title), ToastType.Success);
        RefreshDisplayProperties();
    }

    private async Task LoadArtistInfoAsync(Track track)
    {
        // Radio tracks use genre as "artist" - no Last.fm lookup makes sense.
        if (track.MediaType == MediaType.Radio)
        {
            ArtistImagePath = track.AlbumArtPath;
            IsLoadingArtistInfo = false;
            return;
        }

        var trackId = track.Id;
        IsLoadingArtistInfo = true;

        var primaryArtist = NullWave.Helpers.TrackNormalizer.SplitArtistCredits(track.Artist).FirstOrDefault() ?? track.Artist ?? "Unknown";

        // Each fact on its own: a source may have fans or similar artists but no biography.
        var imageStarted = false;
        void Show(ArtistDetails? d, bool final)
        {
            if (_currentTrack == null || _currentTrack.Id != trackId) return;
            ArtistBio = string.IsNullOrWhiteSpace(d?.Bio) ? null : d.Bio;
            ArtistListeners = d?.Listeners?.ToString("N0", System.Globalization.CultureInfo.CurrentCulture);
            SimilarArtists.Clear();
            foreach (var sim in d?.SimilarArtists ?? []) SimilarArtists.Add(sim);
            HasSimilarArtists = SimilarArtists.Count > 0;
            // The photo is looked up once: at the first answer that has one, or at the last. A partial answer without
            // one must not be taken for "this artist has no photo".
            if (!imageStarted && (final || d?.ImageUrl != null))
            {
                imageStarted = true;
                ResolveArtistImageAsync(d, primaryArtist, track, trackId);
            }
            if (final || !string.IsNullOrWhiteSpace(d?.Bio)) IsLoadingArtistInfo = false;
        }

        if (!ArtistInfoCache.TryGetValue(primaryArtist, out var cached) || cached.Expires < DateTime.UtcNow)
        {
            var info = await _metadata.GetArtistInfoAsync(primaryArtist, onPartial: d => Show(d, false));
            CacheInfo(primaryArtist, info);
            var dir = NullWavePaths.ArtCacheDir;
            if (!string.IsNullOrWhiteSpace(info?.Bio)) SaveArtistInfo(dir, primaryArtist, info);
            else info = SavedArtistInfo(dir, primaryArtist) ?? info; // offline, or every source failed
            Show(info, true);
        }
        else Show(cached.Info, true);

        var target = NullWave.Helpers.TrackNormalizer.NormalizeArtistKey(primaryArtist);
        var count = await Task.Run(() => _library.GetAll() // full library scan, off the UI thread
            .Count(t => NullWave.Helpers.TrackNormalizer.SplitArtistCredits(t.Artist)
                .Any(name => NullWave.Helpers.TrackNormalizer.NormalizeArtistKey(name) == target)));
        if (_currentTrack == null || _currentTrack.Id != trackId) return;
        LibraryArtistTrackCount = count;
    }

    private void ResolveArtistImageAsync(ArtistDetails? info, string primaryArtist, Track track, Guid trackId)
    {
        if (track.MediaType == MediaType.Radio)
        {
            ArtistImagePath = track.AlbumArtPath;
            return;
        }

        // Memoize: if we already know the path (or know there isn't one), apply immediately.
        if (ArtistImagePathCache.TryGetValue(primaryArtist, out var cachedImage) && cachedImage.Expires >= DateTime.UtcNow)
        {
            ArtistImagePath = cachedImage.Path ?? SavedArtistPhoto(NullWavePaths.ArtCacheDir, primaryArtist);
            return;
        }

        var url = info?.ImageUrl;
        if (string.IsNullOrEmpty(url))
        {
            // The album cover is not a photo of the artist: show the person icon instead.
            Log.Debug("[TrackDetailViewModel] No artist photo for {Artist}", primaryArtist);
            if (info != null) CacheImage(primaryArtist, null);
            ArtistImagePath = SavedArtistPhoto(NullWavePaths.ArtCacheDir, primaryArtist);
            return;
        }

        Log.Information("[TrackDetailViewModel] Artist image for {Artist}: {Url}", primaryArtist, url);

        _ = Task.Run(async () =>
        {
            try
            {
                var cacheDir = NullWavePaths.ArtCacheDir;
                Directory.CreateDirectory(cacheDir);
                var safeName = NullWave.Helpers.FileNamer.ReplaceInvalid(primaryArtist);
                // The address is part of the name, so a corrected photo replaces a wrong one downloaded earlier.
                var urlKey = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(url)))[..8];
                var fileName = $"artist_{safeName}_{urlKey}.jpg";
                var localPath = Path.Combine(cacheDir, fileName);

                if (!File.Exists(localPath) || new FileInfo(localPath).Length == 0)
                {
                    var bytes = await NullWave.Helpers.UrlGuard.GetPublicBytesAsync(ArtistHttp, url);
                    if (bytes == null) return;
                    await File.WriteAllBytesAsync(localPath, bytes);
                    Log.Information("[TrackDetailViewModel] Downloaded artist image for {Artist} ({Bytes} bytes)", primaryArtist, bytes.Length);
                }

                CacheImage(primaryArtist, localPath);

                await Dispatcher.UIThread.InvokeAsync(() =>
                {
                    if (_currentTrack != null && _currentTrack.Id == trackId)
                        ArtistImagePath = localPath;
                });
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "[TrackDetailViewModel] Failed to download artist image for {Artist}", primaryArtist);
                CacheImage(primaryArtist, null); // not retried for a while
                
                await Dispatcher.UIThread.InvokeAsync(() =>
                {
                    if (_currentTrack != null && _currentTrack.Id == trackId)
                        ArtistImagePath = SavedArtistPhoto(NullWavePaths.ArtCacheDir, primaryArtist);
                });
            }
        });
    }
}