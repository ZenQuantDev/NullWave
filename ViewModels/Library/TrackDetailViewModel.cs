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
using NullWave.Helpers.Converters;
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

    /// <summary>Remembers an artist's info for this run. Complete answers (bio, image and similar artists) are kept for good, partial ones only for a short time; a failure is not cached.</summary>
    /// <param name="answer">What the sources said now, when <paramref name="info"/> also has parts of an earlier answer.</param>
    internal static void CacheInfo(string artist, ArtistDetails? info, ArtistDetails? answer = null)
    {
        if (info == null) return; // a failure is asked again next time
        answer ??= info;
        var complete = !string.IsNullOrWhiteSpace(answer.Bio) && answer.ImageUrl != null && answer.SimilarArtists.Count > 0;
        ArtistInfoCache[artist] = (info, complete ? DateTime.MaxValue : DateTime.UtcNow + PartialLifetime);
    }

    /// <summary>Remembers an artist photo path (or "none found" for a short time).</summary>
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

    /// <summary>Writes the artist's info as JSON in the cache folder so it can be shown offline later; errors are ignored.</summary>
    internal static void SaveArtistInfo(string dir, string artist, ArtistDetails info)
    {
        try
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(InfoFile(dir, artist), System.Text.Json.JsonSerializer.Serialize(info));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log.Debug(ex, "[TrackDetailViewModel] Artist info not saved"); }
    }

    /// <summary>Reads the saved artist info from the cache folder, or null if missing or unreadable.</summary>
    internal static ArtistDetails? SavedArtistInfo(string dir, string artist)
    {
        try
        {
            var file = InfoFile(dir, artist);
            return File.Exists(file) ? System.Text.Json.JsonSerializer.Deserialize<ArtistDetails>(File.ReadAllText(file)) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException) { return null; }
    }

    /// <summary>Saves a new answer and returns what to show: it keeps the photo (with its credit) and the similar artists of an earlier one, and without a new biography the saved answer is shown.</summary>
    internal static ArtistDetails? KeepArtistInfo(string dir, string artist, ArtistDetails? answer)
    {
        var saved = SavedArtistInfo(dir, artist);
        if (answer == null) return saved; // offline, or every source failed
        var info = MetadataLookup.WithPhotoOf(answer, saved);
        if (info.SimilarArtists.Count == 0 && saved != null) info = info with { SimilarArtists = saved.SimilarArtists };
        CacheInfo(artist, info, answer);
        if (string.IsNullOrWhiteSpace(info.Bio)) return saved ?? info;
        SaveArtistInfo(dir, artist, info);
        return info;
    }

    /// <summary>Where the photo from this address is kept; the address is part of the name, so a corrected photo replaces a wrong one.</summary>
    internal static string PhotoFile(string dir, string artist, string url) =>
        Path.Combine(dir, $"artist_{NullWave.Helpers.FileNamer.ReplaceInvalid(artist)}{PhotoEnding(url)}");

    private static string PhotoEnding(string url) => $"_{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(url)))[..8]}.jpg";

    private static bool IsPhotoOf(string path, string url) => path.EndsWith(PhotoEnding(url), StringComparison.Ordinal);

    /// <summary>Author, licence and page of the photo in <paramref name="path"/>; nothing when the info is about another picture.</summary>
    internal static (string? Credit, string? Page) CreditOf(ArtistDetails? info, string? path) =>
        info?.ImageUrl is { } url && path != null && IsPhotoOf(path, url) ? (info.ImageCredit, info.ImagePage) : (null, null);

    /// <summary>"Photo: Jane Doe, CC BY 2.0", or null.</summary>
    internal static string? CreditText(string? credit) =>
        string.IsNullOrWhiteSpace(credit) ? null : string.Format(LocalizationService.Instance["Detail_Artist_PhotoCredit"], credit);

    /// <summary>Finds the saved photo file for exactly this artist (name plus 8-character hash), or null.</summary>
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
    // What the boxes were filled with: a box still showing it follows a change made elsewhere, a typed one does not.
    private (string Title, string Artist, string Notes) _shown;
    private bool _isOpen;
    private string _editTitle = string.Empty;
    private string _editArtist = string.Empty;
    private string _editNotes = string.Empty;
    private string _newTag = string.Empty;
    private string _copyStatus = "";
    private bool _isCopying;

    private string? _otherArtists;
    /// <summary>Credits beyond the cards (6th artist on), shown as one line.</summary>
    public string? OtherArtists
    {
        get => _otherArtists;
        private set { _otherArtists = value; OnPropertyChanged(); OnPropertyChanged(nameof(HasOtherArtists)); }
    }
    /// <summary>Cards for the 2nd to 5th credited artist of the open track.</summary>
    public ObservableCollection<CoArtistCard> CoArtists { get; } = new();

    private string _primaryArtistName = string.Empty;
    /// <summary>The first credited artist, the one the main artist block describes.</summary>
    public string PrimaryArtistName { get => _primaryArtistName; private set { _primaryArtistName = value; OnPropertyChanged(); } }

    public bool HasOtherArtists => !string.IsNullOrEmpty(OtherArtists);

    /// <summary>The other credited artists after the first (up to 5), joined for display, or null if there are none.</summary>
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

    private string? _photoCredit, _photoPage;
    /// <summary>Author and licence of the shown photo, or null.</summary>
    public string? PhotoCredit { get => _photoCredit; private set { _photoCredit = value; OnPropertyChanged(); } }
    public ICommand OpenPhotoPageCommand => new RelayCommand(() => NullWave.Helpers.ShellHelper.OpenUrl(_photoPage ?? ""));

    private void SetPhoto(string? path, ArtistDetails? info)
    {
        ArtistImagePath = path;
        (var credit, _photoPage) = CreditOf(info, path);
        PhotoCredit = CreditText(credit);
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
    public string CopyStatus { get => _copyStatus.Length > 0 ? _copyStatus : LocalizationService.Instance["Detail_Copy"]; set { _copyStatus = value; OnPropertyChanged(); } }

    public ObservableCollection<string> Tags { get; } = new();

    public string? CurrentTrackArtPath => _currentTrack?.AlbumArtPath;
    public bool HasCustomArt => NullWavePaths.IsCustomArt(_currentTrack?.AlbumArtPath);
    public bool CanEditCover => File.Exists(_currentTrack?.AlbumArtPath);
    public string DisplayUrl => _currentTrack?.Url ?? _currentTrack?.FilePath ?? "-";
    
    public string DisplaySource => _currentTrack?.MediaType switch
    {
        MediaType.Radio     => LocalizationService.Instance["Detail_Source_Live"],
        MediaType.Audiobook => LocalizationService.Instance["Detail_Source_Audiobook"],
        _ => LibraryTextConverter.Text(_currentTrack?.Source) ?? "-"
    };
    public string? DisplayAlbum => string.IsNullOrWhiteSpace(_currentTrack?.Album) ? null : _currentTrack.Album;
    public string DisplayDateAdded => _currentTrack?.DateAdded.ToLocalTime().ToString("dd MMM yyyy") ?? "-";
    public string DisplayLastPlayed => _currentTrack?.LastPlayed?.ToLocalTime().ToString("dd MMM yyyy HH:mm") ?? LocalizationService.Instance["Detail_Never"];
    public string DisplayPlayCount => _currentTrack?.PlayCount.ToString() ?? "0";
    public string DisplayDuration => _currentTrack?.DisplayDuration ?? "-";
    
    public string DisplaySkipWeight
    {
        get
        {
            if (_currentTrack == null) return "0";
            return PlaybackNavigator.EffectiveSkips(_currentTrack).ToString();
        }
    }

    public string DisplayLastSkipped => _currentTrack?.LastSkipped?.ToLocalTime().ToString("dd MMM yyyy HH:mm") ?? LocalizationService.Instance["Detail_Never"];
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
    public ICommand EditCoverCommand { get; }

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
        EditCoverCommand = new RelayCommand(async () =>
        {
            if (_currentTrack is { } track) await LibraryViewModel.EditCoverAsync(_library, track);
        });
        ResetCoverCommand = new RelayCommand(async () =>
        {
            if (_currentTrack is { } track) await Task.Run(() => _library.ResetArt(new[] { track }));
        });
    }

    /// <summary>Closes the panel if it currently shows this track (for example after the track was deleted).</summary>
    public void CloseIfShowing(Guid id)
    {
        if (_currentTrack?.Id == id) IsOpen = false;
    }

    /// <summary>Opens the panel for a track: loads its editable fields and tags, clears the old artist info and starts loading the new one in the background.</summary>
    public void OpenFor(Track track)
    {
        if (_currentTrack != null)
            _currentTrack.PropertyChanged -= OnTrackPropertyChanged;

        _currentTrack = track;
        track.PropertyChanged += OnTrackPropertyChanged;

        _shown = (track.Title, track.Artist, track.Notes ?? string.Empty);
        (EditTitle, EditArtist, EditNotes) = _shown;

        Tags.Clear();
        foreach (var tag in track.Tags) Tags.Add(tag);

        RefreshDisplayProperties();
        IsOpen = true;

        ArtistBio = null;
        ArtistListeners = null;
        SetPhoto(null, null);
        SimilarArtists.Clear();
        HasSimilarArtists = false;
        LibraryArtistTrackCount = 0;
        IsBioExpanded = false;
        FillCoArtists(track);

        _ = LoadArtistInfoAsync(track);
    }

    /// <summary>The credits after the first (up to 4) get their own card; any further ones are listed as plain text.</summary>
    private void FillCoArtists(Track track)
    {
        CoArtists.Clear();
        PrimaryArtistName = NullWave.Helpers.TrackNormalizer.SplitArtistCredits(track.Artist ?? "").FirstOrDefault() ?? track.Artist ?? "";
        var credits = track.MediaType == MediaType.Radio ? [] : NullWave.Helpers.TrackNormalizer.SplitArtistCredits(track.Artist ?? "").Skip(1).ToList();
        OtherArtists = credits.Count > 4 ? string.Join(" · ", credits.Skip(4).Take(5)) : null;
        foreach (var name in credits.Take(4))
        {
            var card = new CoArtistCard(name);
            CoArtists.Add(card);
            _ = LoadCoArtistAsync(card, track.Id);
        }
    }

    private void OnTrackPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (_currentTrack is { } track)
        {
            var now = (track.Title, track.Artist, Notes: track.Notes ?? string.Empty);
            if (EditTitle == _shown.Title) EditTitle = now.Title;
            if (EditArtist == _shown.Artist) EditArtist = now.Artist;
            if (EditNotes == _shown.Notes) EditNotes = now.Notes;
            _shown = now;
        }
        RefreshDisplayProperties();
    }

    private void RefreshDisplayProperties()
    {
        OnPropertyChanged(nameof(CurrentTrackArtPath));
        OnPropertyChanged(nameof(HasCustomArt));
        OnPropertyChanged(nameof(CanEditCover));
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
        if (string.IsNullOrWhiteSpace(EditTitle)) EditTitle = _currentTrack.Title; // a song keeps a name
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
                CopyStatus = LocalizationService.Instance["Detail_Copied"];
                await Task.Delay(2000);
            }
            else
            {
                CopyStatus = LocalizationService.Instance["Detail_CopyFailed"];
                await Task.Delay(2000);
            }
        }
        finally
        {
            CopyStatus = "";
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
        if (_currentTrack is not { } track) return; // kept: the panel can close or show another song while the cover loads
        var window = Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop
            ? desktop.MainWindow : null;
        if (window == null) return;

        var result = await new Views.Dialogs.RelinkDialog(track.Url ?? "").ShowDialog<Views.Dialogs.RelinkResult>(window);
        if (result.Cancelled) return;

        string changes = "";

        if (result.Path != null)
        {
            track.FilePath = result.Path;
            await _library.RefreshAlbumArtAsync(track);
            changes += $"FilePath relinked to \"{result.Path}\"";
            Log.Information("Track relinked to local file: {Title} > {Path}", track.Title, result.Path);
        }

        if (result.Url != null)
        {
            track.Url = result.Url;
            if (changes.Length > 0) changes += ", ";
            changes += $"Url relinked to \"{result.Url}\"";
            Log.Information("Track relinked to URL: {Title} > {Url}", track.Title, result.Url);
        }

        _library.Update(track);
        NullActionLogger.TrackEdited(track.Id.ToString(), changes, "TrackDetailViewModel");
        ToastService.Instance.Show(string.Format(LocalizationService.Instance["Toast_Detail_Relinked"], track.Title), ToastType.Success);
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
            Show(KeepArtistInfo(NullWavePaths.ArtCacheDir, primaryArtist, info), true);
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
        var url = info?.ImageUrl;
        if (ArtistImagePathCache.TryGetValue(primaryArtist, out var cachedImage) && cachedImage.Expires >= DateTime.UtcNow
            && (url == null || cachedImage.Path == null || IsPhotoOf(cachedImage.Path, url))) // a first, partial answer may have had another picture
        {
            SetPhoto(cachedImage.Path ?? SavedArtistPhoto(NullWavePaths.ArtCacheDir, primaryArtist), info);
            return;
        }

        if (string.IsNullOrEmpty(url))
        {
            // The album cover is not a photo of the artist: show the person icon instead.
            Log.Debug("[TrackDetailViewModel] No artist photo for {Artist}", primaryArtist);
            if (info != null) CacheImage(primaryArtist, null);
            SetPhoto(SavedArtistPhoto(NullWavePaths.ArtCacheDir, primaryArtist), info);
            return;
        }

        Log.Information("[TrackDetailViewModel] Artist image for {Artist}: {Url}", primaryArtist, url);

        _ = Task.Run(async () =>
        {
            var localPath = await FetchArtistPhotoAsync(primaryArtist, url);
            CacheImage(primaryArtist, localPath); // null: not retried for a while
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                if (_currentTrack != null && _currentTrack.Id == trackId)
                    SetPhoto(localPath ?? SavedArtistPhoto(NullWavePaths.ArtCacheDir, primaryArtist), info);
            });
        });
    }

    /// <summary>Downloads an artist photo into the art cache. Returns the file path, or null if it failed.</summary>
    private static async Task<string?> FetchArtistPhotoAsync(string artist, string url)
    {
        try
        {
            Directory.CreateDirectory(NullWavePaths.ArtCacheDir);
            var localPath = PhotoFile(NullWavePaths.ArtCacheDir, artist, url);

            if (!File.Exists(localPath) || new FileInfo(localPath).Length == 0)
            {
                var bytes = await NullWave.Helpers.UrlGuard.GetPublicBytesAsync(ArtistHttp, url);
                if (bytes == null) return null;
                await File.WriteAllBytesAsync(localPath, bytes);
                Log.Information("[TrackDetailViewModel] Downloaded artist image for {Artist} ({Bytes} bytes)", artist, bytes.Length);
            }
            return localPath;
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[TrackDetailViewModel] Failed to download artist image for {Artist}", artist);
            return null;
        }
    }

    /// <summary>Fills one co-artist card: biography, listeners and photo, from the same cache and sources as the main artist.</summary>
    private async Task LoadCoArtistAsync(CoArtistCard card, Guid trackId)
    {
        // Fire-and-forget caller: a failed lookup must not stay unobserved or leave the card loading.
        try { await LoadCoArtistCoreAsync(card, trackId); }
        catch (Exception ex)
        {
            Log.Debug(ex, "[TrackDetailViewModel] Co-artist lookup failed for {Artist}", card.Name);
            await Dispatcher.UIThread.InvokeAsync(() => card.IsLoading = false);
        }
    }

    /// <summary>What is known about an artist: from this run, else from the sources, else (offline) what was saved before.</summary>
    internal static async Task<(ArtistDetails? Info, string? Photo)> LoadArtistAsync(MetadataLookup metadata, string artist)
    {
        ArtistDetails? info;
        if (ArtistInfoCache.TryGetValue(artist, out var cached) && cached.Expires >= DateTime.UtcNow) info = cached.Info;
        else
        {
            info = await metadata.GetArtistInfoAsync(artist);
            info = KeepArtistInfo(NullWavePaths.ArtCacheDir, artist, info);
        }

        string? photo = null;
        if (ArtistImagePathCache.TryGetValue(artist, out var cachedImage) && cachedImage.Expires >= DateTime.UtcNow
            && (info?.ImageUrl == null || cachedImage.Path == null || IsPhotoOf(cachedImage.Path, info.ImageUrl))) photo = cachedImage.Path;
        else if (!string.IsNullOrEmpty(info?.ImageUrl))
        {
            photo = await FetchArtistPhotoAsync(artist, info.ImageUrl);
            CacheImage(artist, photo);
        }
        return (info, photo ?? SavedArtistPhoto(NullWavePaths.ArtCacheDir, artist));
    }

    private async Task LoadCoArtistCoreAsync(CoArtistCard card, Guid trackId)
    {
        var (info, photo) = await LoadArtistAsync(_metadata, card.Name);

        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            if (_currentTrack == null || _currentTrack.Id != trackId) return;
            card.Bio = string.IsNullOrWhiteSpace(info?.Bio) ? null : info.Bio;
            card.Listeners = info?.Listeners?.ToString("N0", System.Globalization.CultureInfo.CurrentCulture);
            card.ImagePath = photo;
            (var credit, card.PhotoPage) = CreditOf(info, photo);
            card.PhotoCredit = CreditText(credit);
            card.IsLoading = false;
        });
    }
}

/// <summary>One more credited artist of a track (the second, third...), shown under the main artist with the same facts.</summary>
public sealed class CoArtistCard : NotifyBase
{
    private string? _bio, _listeners, _imagePath, _photoCredit;
    private bool _isLoading = true;

    public CoArtistCard(string name) => Name = name;

    public string Name { get; }
    public string? Bio { get => _bio; set { if (SetField(ref _bio, value)) OnPropertyChanged(nameof(HasBio)); } }
    public string? Listeners { get => _listeners; set { if (SetField(ref _listeners, value)) OnPropertyChanged(nameof(HasListeners)); } }
    public string? ImagePath { get => _imagePath; set => SetField(ref _imagePath, value); }
    public string? PhotoCredit { get => _photoCredit; set => SetField(ref _photoCredit, value); }
    public string? PhotoPage { get; set; }
    public ICommand OpenPhotoPageCommand => new RelayCommand(() => NullWave.Helpers.ShellHelper.OpenUrl(PhotoPage ?? ""));
    public bool IsLoading { get => _isLoading; set => SetField(ref _isLoading, value); }
    public bool HasBio => !string.IsNullOrWhiteSpace(Bio);
    public bool HasListeners => !string.IsNullOrEmpty(Listeners);
}
