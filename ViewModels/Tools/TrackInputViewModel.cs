using System.Net.Http;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using Avalonia;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using NullWave.Helpers;
using NullWave.Helpers.Logging;
using NullWave.Models;
using NullWave.Services;
using NullWave.Services.P2P;
using NullWave.Services.Integration; 
using NullWave.Services.Plugins;
using NullWave.ViewModels.Base;
using NullWave.Services.Metadata;
using Serilog;

namespace NullWave.ViewModels;

public class TrackInputViewModel : ViewModelBase
{
    private readonly LibraryService _library;
    private readonly MetadataService _metadata;
    private readonly UrlParserService _urlParser;
    private readonly DownloadService _download;
    private readonly SpotifyBridgeService _spotifyBridge;
    private readonly SettingsViewModel _settings;
    private readonly AlbumArtService _albumArtService;
    
    private string _inputUrl = string.Empty;
    private string _lastFetchedUrl = string.Empty;
    private string _inputTitle = string.Empty;
    private string _inputArtist = string.Empty;
    private TrackSource _selectedSource = TrackSource.Unknown;
    private CancellationTokenSource? _fetchDebounce;
    private string? _autoTitle;
    private string? _autoArtist;
    private readonly Dictionary<string, Guid> _pendingIds = new(); // FIX: Track IDs for in-flight fetches
    
    public event Action? RadioCatalogRequested;
    private bool _isFetching;
    private bool _adding;
    private Task _addRun = Task.CompletedTask;
    private TaskCompletionSource _hurry = new(); // completed when the app wants to close and the added link must be saved now
    private bool _isUrlInputVisible;
    private readonly HashSet<string> _fetchesInFlight = new();
    private string? _lastFetchedThumbnail;
    private TimeSpan _lastFetchedDuration;
    private string? _lastDurationUrl;

    public ICommand AddTrackCommand { get; }
    public ICommand AddLocalFileCommand { get; }
    public ICommand ShowUrlInputCommand { get; }
    public ICommand BrowseRadioCatalogCommand { get; }
    
    public event Action? TrackAdded;
    public event Action? TrackMetadataUpdated;
    /// <summary>A list to import; the count is set when a Mix picker was already answered (0 = all).</summary>
    public event Action<string, int?>? PlaylistImportRequested;
    /// <summary>A plugin that reads links (IPlaylistImportProvider) may claim a pasted link; set by the shell.</summary>
    public Func<string, Task<bool>>? PluginTakesLink { get; set; }
    public event Action<string>? PluginImportRequested;
    /// <summary>A plugin install link from the website; carries the plugin id.</summary>
    public event Action<string>? PluginInstallRequested;
    public event Action<string, IReadOnlyList<RadioChannel>>? RadioSiteRequested;

    public bool IsFetching
    {
        get => _isFetching;
        set { _isFetching = value; OnPropertyChanged(); }
    }

    public bool IsUrlInputVisible
    {
        get => _isUrlInputVisible;
        set { _isUrlInputVisible = value; OnPropertyChanged(); }
    }

    private string? _copiedLink;
    /// <summary>A web link found in the clipboard when the Add box opened; shown as a button, used only when pressed.</summary>
    public string? CopiedLink { get => _copiedLink; set { _copiedLink = value; OnPropertyChanged(); } }
    public ICommand UseCopiedLinkCommand => field ??= new RelayCommand(() => { if (CopiedLink is { } link) { CopiedLink = null; InputUrl = link; } });

    public string InputUrl
    {
        get => _inputUrl;
        set
        {
            _inputUrl = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsInputUrlValid));
            
            var normalized = SourceDetector.NormalizeUrl(value);

            if (normalized != _lastFetchedUrl)
            {
                if (InputTitle == _autoTitle)   InputTitle = string.Empty;
                if (InputArtist == _autoArtist) InputArtist = string.Empty;
                _autoTitle = _autoArtist = null;
                _lastFetchedThumbnail = null;
            }

            if (ShareLink.TryParseTrack(normalized, out _, out _))
            {
                SelectedSource = TrackSource.Unknown;
                return;
            }

            SelectedSource = SourceDetector.Detect(normalized);
            if (_urlParser.IsValidUrl(normalized) && SourceDetector.IsPlayableUrl(normalized) && normalized != _lastFetchedUrl
                && DetectMediaType(normalized) != MediaType.Radio)
            {
                _lastFetchedUrl = normalized;
                _fetchDebounce?.Cancel();
                var cts = _fetchDebounce = new CancellationTokenSource();
                _ = Task.Delay(400, cts.Token).ContinueWith(t => 
                { 
                    if (!t.IsCanceled) Avalonia.Threading.Dispatcher.UIThread.Post(() => _ = FetchMetadataAsync(normalized)); 
                }, TaskScheduler.Default);
            }
        }
    }

    public bool IsInputUrlValid
    {
        get
        {
            if (PairingInvite.LooksLikeInvite(InputUrl)) return true;
            var url = SourceDetector.NormalizeUrl(InputUrl);
            if (string.IsNullOrWhiteSpace(url)) return false;
            
            if (ShareLink.IsProfileLink(url) || 
                ShareLink.IsBarePayload(url) || 
                url.StartsWith("NW-", StringComparison.OrdinalIgnoreCase)) return true;

            if (ShareLink.TryParseTrack(url, out _, out _)) return true;
            
            if (_urlParser.IsValidUrl(url) && SourceDetector.IsPlayableUrl(url)) return true;
            if (Directory.Exists(url)) return true;
            if (File.Exists(url) && _urlParser.IsSupportedAudioFile(url)) return true;
            return false;
        }
    }

    public string InputTitle
    {
        get => _inputTitle;
        set { _inputTitle = value; OnPropertyChanged(); }
    }

    public string InputArtist
    {
        get => _inputArtist;
        set { _inputArtist = value; OnPropertyChanged(); }
    }

    public TrackSource SelectedSource
    {
        get => _selectedSource;
        set { _selectedSource = value; OnPropertyChanged(); }
    }

    public TrackInputViewModel(
        LibraryService library,
        MetadataService metadata,
        UrlParserService urlParser,
        DownloadService download,
        SpotifyBridgeService spotifyBridge,
        SettingsViewModel settings,
        AlbumArtService albumArtService)
    {
        _library = library;
        _metadata = metadata;
        _urlParser = urlParser;
        _download = download;
        _spotifyBridge = spotifyBridge;
        _settings = settings;
        _albumArtService = albumArtService;

        _download.DownloadCompleted += async (trackId, filePath, _) =>
        {
            if (!Guid.TryParse(trackId, out var trackGuid)) return;
            var track = _library.GetAll().FirstOrDefault(t => t.Id == trackGuid);
            if (track == null) return;
            track.FilePath = filePath;
            track.ContentHash = null; // new sound, even under the same path
            _library.Update(track); // at once: the cover below can take seconds, and NullWave may be closed meanwhile
            // Imports that are not played right away would otherwise show 0:00 until their first play.
            // SponsorBlock cuts make the file shorter than the video the length was read from.
            var before = track.Duration;
            if (track.Duration == TimeSpan.Zero || (_settings.SkipNonMusicParts && track.Source == TrackSource.YouTube))
                track.Duration = await Task.Run(() => _metadata.FetchFromLocalFile(filePath).Duration);
            var cut = before - track.Duration;
            if (_settings.SkipNonMusicParts && track.Source == TrackSource.YouTube && before > TimeSpan.Zero && cut >= TimeSpan.FromSeconds(2))
                ToastService.Instance.Show(string.Format(LocalizationService.Instance["Toast_SponsorBlock_Cut"], (int)cut.TotalSeconds), ToastType.Info);
            // "" means nothing was found: never wipe a cover another step has just saved.
            if (await _albumArtService.GetArtPathAsync(track) is { Length: > 0 } art) track.AlbumArtPath = art;
            _library.Update(track);
            _library.StampPassport(track, await ToolVersionProbe.GetVersionAsync("yt-dlp"));
            Avalonia.Threading.Dispatcher.UIThread.Post(() => Hints.Show("maintenance", LocalizationService.Instance["Hint_Maintenance"]));
            // The first lookup was cut off (NullWave was closed) or failed: the song still has its stand-in name.
            if (track.Url is { Length: > 0 } link && NullWave.Helpers.TrackNormalizer.IsPlaceholderTitle(track.Title))
                Avalonia.Threading.Dispatcher.UIThread.Post(async () => await FetchMetadataAsync(link, track.Id));
        };

        AddTrackCommand = new SafeRelayCommand(AddTrackSafeAsync, errorScope: "add-track");
        AddLocalFileCommand = new RelayCommand(async () => await AddLocalFileAsync());
        ShowUrlInputCommand = new RelayCommand(() => IsUrlInputVisible = !IsUrlInputVisible);
        BrowseRadioCatalogCommand = new RelayCommand(() => RadioCatalogRequested?.Invoke());
    }

    private static string StripQueryStringForDisplay(string url)
    {
        var qIndex = url.IndexOf('?');
        return qIndex > 0 ? url[..qIndex] : url;
    }

    // Only the path: a single song can carry "?in=name/sets/..." for the list it was opened from.
    internal static bool IsSoundCloudSet(string url) =>
        SourceDetector.Detect(url) == TrackSource.SoundCloud
        && Uri.TryCreate(url, UriKind.Absolute, out var u) && (u.AbsolutePath.Contains("/sets/", StringComparison.OrdinalIgnoreCase)
            || u.AbsolutePath.Trim('/').Split('/') is [_, var page] && page.ToLowerInvariant() is "likes" or "tracks" or "reposts" or "albums" or "sets"); // a person's whole list

    private static readonly HttpClient ShortLinks = UrlGuard.CreateImageClient();

    /// <summary>Where an on.soundcloud.com short link leads, so that a set behind it is imported as a list.
    /// Any other link, and a short one that cannot be followed to SoundCloud, is returned as it is.</summary>
    internal static async Task<string> FollowShortLinkAsync(string url, HttpClient http)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var u) || !u.Host.Equals("on.soundcloud.com", StringComparison.OrdinalIgnoreCase)) return url;
        try
        {
            return await UrlGuard.FinalAddressAsync(http, url) is { } end && SourceDetector.Detect(end.ToString()) == TrackSource.SoundCloud
                ? SourceDetector.NormalizeUrl(end.ToString()) : url;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            Log.Debug(ex, "Short link could not be followed");
            return url; // yt-dlp follows it itself; only a set behind it is then added as one song
        }
    }

    private static bool IsYouTubePlaylist(string url) =>
        SourceDetector.Detect(url) == TrackSource.YouTube &&
        url.Contains("/playlist?", StringComparison.OrdinalIgnoreCase);

    /// <summary>What happens after the online search dialog has put a track in the library.</summary>
    internal void AfterSearchAdd(Track track, bool download)
    {
        NullActionLogger.TrackAdded(track.Id.ToString(), track.Url ?? "", nameof(TrackInputViewModel));
        var thumbnail = track.AlbumArtPath; // a web address until it is cached below
        TrackAdded?.Invoke();

        if (download)
        {
            _ = Task.Run(() => _download.DownloadAsync(track.Id.ToString(), track.Url!, _settings.AudioFormat, _settings.AudioQuality,
                title: track.Title, artist: track.Artist));
        }
        else if (!string.IsNullOrEmpty(thumbnail))
        {
            _ = CacheCoverAsync(track);
        }
    }

    internal async Task CacheCoverAsync(Track track)
    {
        try
        {
            if (await _albumArtService.GetArtPathAsync(track) is not { Length: > 0 } art) return;
            track.AlbumArtPath = art;
            _library.Update(track);
            TrackMetadataUpdated?.Invoke();
        }
        catch (Exception ex) { Log.Warning(ex, "Cover for a searched track failed"); }
    }

    public void AddTrack() => _ = AddTrackSafeAsync();

    private async Task AddTrackSafeAsync()
    {
        if (_adding) return; // Add can now take a few seconds; a second press must not add the track twice
        _adding = true;
        _hurry = new();
        try { await (_addRun = AddTrackAsync()); }
        catch (Exception ex)
        {
            NullActionLogger.Error(nameof(TrackInputViewModel), ex, "AddTrack failed");
            ToastService.Instance.Show(LocalizationService.Instance["Toast_AddTrack_Failed"], ToastType.Warning);
        }
        finally { _adding = false; }
    }

    /// <summary>True while a link that was added is only being looked up, so it is not in the library yet.</summary>
    public bool IsLookingUp { get; private set; }

    /// <summary>The app wants to close: saves the link that is being looked up now, without the question about splitting a mix.</summary>
    public async Task FinishLookupNowAsync()
    {
        if (!IsLookingUp) return;
        _hurry.TrySetResult();
        try { await _addRun; }
        catch (Exception ex) { Log.Debug(ex, "[{Source}] Add ended with an error while closing", nameof(TrackInputViewModel)); } // AddTrackSafeAsync tells the user
    }

    /// <summary>Waits for a lookup, or stops waiting when the app wants to close. The lookup itself goes on.</summary>
    private async Task<bool> LookupFinishedAsync(Task lookup)
    {
        IsLookingUp = true;
        try
        {
            if (await Task.WhenAny(lookup, _hurry.Task) != lookup) return false;
            await lookup;
            return true;
        }
        finally { IsLookingUp = false; }
    }

    private async Task WaitForDurationAsync(string url)
    {
        if (!_fetchesInFlight.Contains(url)) await FetchMetadataAsync(url);
        for (var i = 0; i < 150 && _fetchesInFlight.Contains(url); i++) await Task.Delay(100);
    }

    private async Task AddTrackAsync()
    {
        var providedTitle = InputTitle.Trim();
        var rawUrl = InputUrl.Trim();

        // Checked before any normalising or logging: an invite carries a secret. It is only filled in, never joined.
        if (PairingInvite.LooksLikeInvite(rawUrl))
        {
            _settings.Devices.JoinText = rawUrl;
            ToastService.Instance.Show(LocalizationService.Instance["Toast_PairInvite_Pasted"], type: ToastType.Info, durationMs: 6000);
            ClearInputs();
            IsUrlInputVisible = false;
            return;
        }

        // --- MIX / PLAYLIST FRONT DOOR ---
        // Inspect the URL *before* NormalizeUrl strips the list= parameter
        var withList = SourceDetector.NormalizeUrl(rawUrl, keepListParam: true);
        // A song inside a Mix or playlist; private lists (Liked, Watch Later) cannot be imported, so just add the song.
        var listKind = YouTubeListLink.Classify(withList);
        if (listKind is YouTubeListKind.Mix or YouTubeListKind.Playlist)
        {
            var loc = LocalizationService.Instance;
            int? mixCount = null;
            var importList = listKind == YouTubeListKind.Mix
                ? (mixCount = await DialogService.Instance.ShowDialogAsync<int?>(new Views.Dialogs.MixImportDialog(offerSingleSong: true))) is not null
                : await DialogService.Instance.ShowDialogAsync<bool>(new Views.ConfirmDialog(
                    loc["Dialog_YtPlaylist_Title"], loc["Dialog_YtPlaylist_Message"]).Safe());

            if (importList)
            {
                PlaylistImportRequested?.Invoke(withList, mixCount);
                ClearInputs();
                IsUrlInputVisible = false;
                return;
            }
        }

        // Standard normalization (strips list= if they chose single song)
        var url = SourceDetector.NormalizeUrl(rawUrl); 
        if (string.IsNullOrWhiteSpace(url))
        {
            IsUrlInputVisible = true;
            return;
        }

        url = await FollowShortLinkAsync(url, ShortLinks);

        if (ShareLink.IsProfileLink(url) || 
            ShareLink.IsBarePayload(url) || 
            url.StartsWith("NW-", StringComparison.OrdinalIgnoreCase))
        {
            ToastService.Instance.Show(
                LocalizationService.Instance["Toast_ProfileLink_Pasted"],
                type: ToastType.Info,
                durationMs: 6000,
                title: "Profile Sharing");
            ClearInputs();
            IsUrlInputVisible = false;
            return;
        }

        if (ShareLink.TryParseTrack(url, out _, out _))
        {
            ToastService.Instance.Show(
                LocalizationService.Instance["Toast_TrackLink_Unsupported"],
                type: ToastType.Info,
                durationMs: 6000,
                title: "Track Sharing");
            ClearInputs();
            IsUrlInputVisible = false;
            return;
        }

        if (ShareLink.TryParsePluginInstall(url, out var pluginId))
        {
            PluginInstallRequested?.Invoke(pluginId);
            ClearInputs();
            IsUrlInputVisible = false;
            return;
        }

        if (ShareLink.IsNullWaveLink(url))
        {
            ToastService.Instance.Show(LocalizationService.Instance["Toast_TrackLink_Unsupported"], type: ToastType.Info, durationMs: 6000);
            ClearInputs();
            IsUrlInputVisible = false;
            return;
        }

        if (PluginTakesLink != null && await PluginTakesLink(url))
        {
            PluginImportRequested?.Invoke(url);
            ClearInputs();
            IsUrlInputVisible = false;
            return;
        }

        if (IsYouTubePlaylist(url) || (SelectedSource == TrackSource.Bandcamp && url.Contains("/album/", StringComparison.OrdinalIgnoreCase)) || IsSoundCloudSet(url))
        {
            PlaylistImportRequested?.Invoke(url, null);
            ClearInputs();
            IsUrlInputVisible = false;
            return;
        }

        if (RadioStationCatalog.TryGetChannels(url, out var stationName, out var channels))
        {
            RadioSiteRequested?.Invoke(stationName, channels);
            ClearInputs();
            IsUrlInputVisible = false;
            return;
        }

        if (SelectedSource == TrackSource.Spotify)
        {
            IsUrlInputVisible = false;
            ClearInputs();
            _ = HandleSpotifyUrlAsync(url);
            return;
        }

        if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            if (Directory.Exists(url))
            {
                _ = AddFolderPathAsync(url);
                return;
            }
            if (File.Exists(url) && _urlParser.IsSupportedAudioFile(url))
            {
                AddLocalTrack(url, providedTitle, InputArtist.Trim());
                ClearInputs();
                IsUrlInputVisible = false;
                return;
            }
        }

        if (!SourceDetector.IsPlayableUrl(url))
        {
            ToastService.Instance.Show(
                LocalizationService.Instance["Toast_Url_Invalid"],
                type: ToastType.Warning,
                durationMs: 4000,
                title: LocalizationService.Instance["Toast_Url_InvalidTitle"]
            );
            Log.Warning("[{Source}] Rejected unplayable URL: {Url}", nameof(TrackInputViewModel), url);
            return;
        }

        // Many stations use a plain address ("/kexp160.aac"). Only the server can tell such a stream from a song.
        var mediaType = DetectMediaType(url);
        if (mediaType == MediaType.Music && SelectedSource == TrackSource.Unknown)
        {
            using var http = UrlGuard.CreateImageClient();
            if (await UrlGuard.IsLiveStreamAsync(http, url))
            {
                mediaType = MediaType.Radio;
                if (providedTitle == _autoTitle) providedTitle = string.Empty; // "Unknown Title", filled in while it still counted as a song
                if (InputArtist == _autoArtist) InputArtist = string.Empty;
            }
        }

        var usedFallbackTitle = string.IsNullOrWhiteSpace(providedTitle);
        var fallbackTitle = SelectedSource switch
        {
            TrackSource.SoundCloud => "SoundCloud track",
            TrackSource.YouTube    => "YouTube track",
            TrackSource.Spotify    => "Spotify track",
            TrackSource.Bandcamp   => "Bandcamp track",
            TrackSource.Audiomack  => "Audiomack track",
            TrackSource.ArchiveOrg => "Archive.org track",
            TrackSource.Mixcloud   => "Mixcloud set",
            _                      => mediaType == MediaType.Radio
                ? FriendlyRadioName(url)
                : StripQueryStringForDisplay(url)
        };

        var title = usedFallbackTitle ? fallbackTitle : providedTitle;
        var source = SelectedSource;
        var newTrack = new Track
        {
            Title        = title,
            Artist       = InputArtist.Trim(),
            Url          = url,
            Source       = source,
            MediaType    = mediaType,
            AlbumArtPath = _lastFetchedThumbnail
        };
        _lastFetchedThumbnail = null;

        // Canonicalize YouTube URLs to prevent duplicates from tracking params like &pp=
        if (YouTubeLink.IdOf(newTrack.Url) is { } videoId) newTrack.Url = $"https://www.youtube.com/watch?v={videoId}";

        // Strip tracking params from display URLs for new sources to help duplicate detection
        if (source is TrackSource.Bandcamp or TrackSource.Audiomack or TrackSource.ArchiveOrg or TrackSource.Mixcloud)
            newTrack.Url = StripQueryStringForDisplay(newTrack.Url);

        if (_library.IsDuplicate(newTrack))
        {
            ToastService.Instance.Show(LocalizationService.Instance["Toast_AddTrack_Exists"], ToastType.Info, durationMs: 3000);
            ClearInputs();
            IsUrlInputVisible = false;
            return;
        }

        // A web track cannot be fetched without a network; keep what was typed for later.
        if (SourceDetector.IsYtDlpSource(source) && !System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable())
        {
            ToastService.Instance.Show(LocalizationService.Instance["Toast_AddTrack_Offline"], ToastType.Warning, durationMs: 5000);
            return;
        }

        // With "Download on Add" off the song is only listed; pressing play fetches it.
        var download = SourceDetector.IsYtDlpSource(source) && _settings.DownloadOnAdd;

        // FIX: Check consent BEFORE adding to the library to prevent ghost rows on decline
        if (download && !await _download.EnsureConsentAsync()) return;

        // The split question needs the length. Add pressed before it arrived must wait for it, not skip the question.
        if (download && source == TrackSource.YouTube && _settings.OfferMixSplit && _download.DownloadsEnabled && _lastDurationUrl != url)
        {
            _fetchDebounce?.Cancel(); // Add can beat the typing delay, so start the lookup now or wait for the running one
            await LookupFinishedAsync(WaitForDurationAsync(url));
        }

        if (download && source == TrackSource.YouTube && _settings.OfferMixSplit && _lastDurationUrl == url
            && _download.DownloadsEnabled && _lastFetchedDuration >= MixChapters.MinLength && await TryOfferMixSplitAsync(url))
            return;

        _library.Add(newTrack);
        NullActionLogger.TrackAdded(newTrack.Id.ToString(), newTrack.Url, nameof(TrackInputViewModel));

        if (usedFallbackTitle)
        {
            _ = FetchMetadataAsync(url, newTrack.Id);
        }

        ClearInputs();
        IsUrlInputVisible = false;
        TrackAdded?.Invoke();

        if (download)
        {
            _ = Task.Run(async () =>
                await _download.DownloadAsync(
                    newTrack.Id.ToString(), newTrack.Url,
                    _settings.AudioFormat, _settings.AudioQuality,
                    title: newTrack.Title, artist: newTrack.Artist)); 
        }
    }

    /// <summary>Asks to split a long chaptered video into one album of tracks. False means: add it as a single track.</summary>
    private async Task<bool> TryOfferMixSplitAsync(string url)
    {
        var probing = _download.ProbeChaptersAsync(url);
        if (!await LookupFinishedAsync(probing)) return false;
        var probe = await probing;
        if (probe == null || !MixChapters.ShouldOffer(_lastFetchedDuration, probe.Chapters.Count)) return false;
        var loc = LocalizationService.Instance;
        if (!await DialogService.Instance.ShowDialogAsync<bool>(new Views.ConfirmDialog(
                loc["Dialog_SplitMix_Title"], string.Format(loc["Dialog_SplitMix_Message"], probe.Chapters.Count)).Safe())) return false;

        ClearInputs();
        IsUrlInputVisible = false;
        _ = Task.Run(() => SplitMixAsync(url, probe));
        return true;
    }

    private async Task SplitMixAsync(string url, DownloadService.ChapterProbe probe)
    {
        var loc = LocalizationService.Instance;
        var activity = ToastService.Instance.StartLiveActivity(loc["Toast_SplitMix_Working"], probe.Title, isIndeterminate: false);
        using var cts = new CancellationTokenSource();
        await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() =>
        {
            activity.ActionButtonText = loc["Common_Cancel"];
            activity.ActionCommand = new RelayCommand(() =>
            {
                try { cts.Cancel(); } catch (ObjectDisposedException) { }   // already finished
                activity.ShowActionButton = false;
            });
        });
        try
        {
            var albumDir = Path.Combine(_download.DownloadDirectory, ExportService.FolderName(probe.Title));
            var files = await _download.DownloadChaptersAsync(url, albumDir, _settings.AudioFormat, _settings.AudioQuality,
                p => ToastService.Instance.UpdateLiveActivity(activity, progressValue: p * 100), cts.Token);
            if (files.Count == 0)
            {
                ToastService.Instance.CompleteLiveActivity(activity, loc[cts.IsCancellationRequested ? "Toast_SplitMix_Cancelled" : "Toast_SplitMix_Failed"],
                    finalType: cts.IsCancellationRequested ? ToastType.Info : ToastType.Warning);
                return;
            }

            var artists = TrackNormalizer.ArtistKeys(_library.GetAll().Select(t => t.Artist));
            var ytDlp = await ToolVersionProbe.GetVersionAsync("yt-dlp");
            int added = 0, skipped = 0;
            foreach (var (number, path) in files)
            {
                var chapter = probe.Chapters.FirstOrDefault(c => c.Number == number) ?? new MixChapter(number, "", TimeSpan.Zero);
                var (artist, title) = MixChapters.TrackInfo(chapter, probe.Uploader, artists);
                var track = new Track
                {
                    Title = title, Artist = artist, Album = probe.Title, TrackNumber = number,
                    Url = $"https://www.youtube.com/watch?v={probe.VideoId}&t={(int)chapter.Start.TotalSeconds}s",
                    FilePath = path, Source = TrackSource.YouTube, MediaType = MediaType.Music,
                    Duration = _metadata.FetchFromLocalFile(path).Duration
                };
                if (await _albumArtService.GetArtPathAsync(track) is { Length: > 0 } art) track.AlbumArtPath = art;
                if (_library.IsDuplicate(track)) { skipped++; continue; }   // already listed (the same mix split twice, or a song you own): the file stays
                _library.Add(track);
                added++;
                _library.StampPassport(track, ytDlp);
                NullActionLogger.TrackAdded(track.Id.ToString(), track.Url ?? "", nameof(TrackInputViewModel));
            }
            Avalonia.Threading.Dispatcher.UIThread.Post(() => TrackAdded?.Invoke());
            ToastService.Instance.CompleteLiveActivity(activity, skipped == 0 ? string.Format(loc["Toast_SplitMix_Done"], added) : string.Format(loc["Toast_SplitMix_DoneSkipped"], added, skipped));
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Splitting a mix failed: {Url}", url);
            ToastService.Instance.CompleteLiveActivity(activity, loc["Toast_SplitMix_Failed"], finalType: ToastType.Warning);
        }
    }

    /// <summary>Guesses from the link whether it is music, an audiobook or a radio station.</summary>
    internal static MediaType DetectMediaType(string url)
    {
        if (SourceDetector.IsYtDlpSource(SourceDetector.Detect(url)))
        {
            var lower = url.ToLowerInvariant();
            if (lower.Contains("audiobook") || lower.Contains("librivox") || lower.Contains("spoken word") ||
                lower.Contains("full book") || lower.Contains("archive.org/details/audiobook"))
                return MediaType.Audiobook;
            return MediaType.Music;
        }

        var value = url.ToLowerInvariant();
        if (value.EndsWith(".m3u8") || value.EndsWith(".m3u") || value.EndsWith(".pls") ||
            value.Contains("icecast") || value.Contains("/stream") ||
            RadioStationCatalog.TryGetChannels(url, out _, out _))
        {
            return MediaType.Radio;
        }
        if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            var host = uri.Host.ToLowerInvariant();
            if (host.Contains("radio") && 
                !host.Contains("radiohead") &&  
                (host.StartsWith("radio") || host.EndsWith("radio") || host.Contains(".radio.")))
            {
                return MediaType.Radio;
            }
        }
        if (value.Contains("audiobook") || value.Contains("librivox") || value.Contains("spoken word") ||
            value.Contains("full book") || value.Contains("archive.org/details/audiobook"))
            return MediaType.Audiobook;
        return MediaType.Music;
    }

    private static string FriendlyRadioName(string url)
    {
        return Uri.TryCreate(url, UriKind.Absolute, out var u)
            ? u.Host.Replace("www.", "")
            : url;
    }

    private async Task FetchMetadataAsync(string url, Guid? trackId = null)
    {
        if (!_fetchesInFlight.Add(url))
        {
            // FIX: If a fetch is already running, map the new trackId to the URL 
            // so the running fetch can update the correct database row when it finishes.
            if (trackId is { } pid) _pendingIds[url] = pid;
            Log.Debug("[{Source}] Skipping duplicate in-flight metadata fetch for {Url}",
                nameof(TrackInputViewModel), url);
            return;
        }

        IsFetching = true;
        try
        {
            var (title, artist, thumbnail, duration) = await _metadata.FetchFromUrlAsync(url);
            
            // FIX: Recover the trackId if it was registered while we were waiting
            if (trackId == null && _pendingIds.Remove(url, out var pending)) trackId = pending;
            
            // FIX: Only touch the form if the user is still on this URL
            if (SourceDetector.NormalizeUrl(InputUrl) == url)
            {
                if (!string.IsNullOrWhiteSpace(title) && string.IsNullOrWhiteSpace(InputTitle))
                { 
                    InputTitle = title; 
                    _autoTitle = title; 
                }
                if (!string.IsNullOrWhiteSpace(artist) && string.IsNullOrWhiteSpace(InputArtist)) 
                { 
                    InputArtist = artist; 
                    _autoArtist = artist; 
                }
                _lastFetchedThumbnail = thumbnail;
                _lastFetchedDuration = duration;
                _lastDurationUrl = url;
            }
            
            Log.Information("[{Source}] Metadata fetched: {Title} by {Artist}",
                nameof(TrackInputViewModel), title, artist);

            // FIX: Look up by track ID first to survive URL canonicalization
            var existing = trackId is { } id
                ? _library.GetAll().FirstOrDefault(t => t.Id == id)
                : _library.GetAll().FirstOrDefault(t => t.Url == url);

            if (existing != null)
            {
                if (!string.IsNullOrWhiteSpace(title))
                {
                    var (cleanArtist, cleanTitle) = NullWave.Helpers.TrackNormalizer.ResolveArtistTitle(title, artist,
                        NullWave.Helpers.TrackNormalizer.ArtistKeys(_library.GetAll().Select(t => t.Artist)));
                    if (NullWave.Helpers.TrackNormalizer.IsPlaceholderTitle(existing.Title))  existing.Title  = cleanTitle;
                    if (NullWave.Helpers.TrackNormalizer.IsPlaceholderArtist(existing.Artist) &&
                        !string.IsNullOrWhiteSpace(cleanArtist))              existing.Artist = cleanArtist;
                }

                if (string.IsNullOrEmpty(existing.AlbumArtPath) && thumbnail != null)
                    existing.AlbumArtPath = thumbnail;
                if (existing.Duration == TimeSpan.Zero && duration > TimeSpan.Zero)
                    existing.Duration = duration;

                _library.Update(existing);
                _download.UpdateJobMetadata(existing.Id.ToString(), existing.Title, existing.Artist); 
                Avalonia.Threading.Dispatcher.UIThread.Post(
                    () => TrackMetadataUpdated?.Invoke());
                Log.Information("[{Source}] Backfilled track metadata: {Title} by {Artist}",
                    nameof(TrackInputViewModel), existing.Title, existing.Artist);
            }
        }
        catch (Exception ex)
        {
            NullActionLogger.Error(nameof(TrackInputViewModel), ex, $"Metadata fetch failed for {url}");
        }
        finally
        {
            _fetchesInFlight.Remove(url);
            _pendingIds.Remove(url);
            IsFetching = false;
        }
    }

    private static readonly string[] SpotifyFiles = [".zip", ".json"];

    /// <summary>"File" was used for the data file from Spotify, which has its own window.</summary>
    public event Action<string>? SpotifyFileChosen;

    internal static string[] FilePatterns =>
        NullWave.Helpers.DevMode.ShowFutureFeatures ? [.. NullWave.Helpers.AudioFiles.Patterns, .. SpotifyFiles.Select(e => "*" + e)] : NullWave.Helpers.AudioFiles.Patterns;

    internal bool OpenSpotifyFile(string path)
    {
        if (!NullWave.Helpers.DevMode.ShowFutureFeatures || !SpotifyFiles.Contains(System.IO.Path.GetExtension(path), StringComparer.OrdinalIgnoreCase)) return false;
        SpotifyFileChosen?.Invoke(path);
        return true;
    }

    private async Task AddLocalFileAsync()
    {
        var window = DialogService.Instance.MainWindow;
        if (window == null) return;

        var files = await window.StorageProvider.OpenFilesAsync(new FilePickerOpenOptions
        {
            Title = LocalizationService.Instance["Picker_AudioFile"],
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("Audio Files")
                {
                    Patterns = FilePatterns
                }
            }
        });

        if (files.Count == 0) return;
        var filePath = files[0].Path.LocalPath;
        if (OpenSpotifyFile(filePath)) return;
        if (!_urlParser.IsSupportedAudioFile(filePath)) return;

        AddLocalTrack(filePath);
    }

    /// <summary>Adds one audio file where it lies; a typed title or artist wins over the file's own.</summary>
    internal void AddLocalTrack(string filePath, string typedTitle = "", string typedArtist = "")
    {
        var (title, artist, duration) = _metadata.FetchFromLocalFile(filePath);
        var (album, number) = _metadata.FetchAlbumAndTrackNumber(filePath);
        var track = new Track
        {
            Title = typedTitle.Length > 0 ? typedTitle : title,
            Artist = typedArtist.Length > 0 ? typedArtist : artist,
            Album = album,
            TrackNumber = number,
            Tags = _metadata.FetchTags(filePath),
            FilePath = filePath,
            Source = TrackSource.Local,
            Duration = duration,
            MediaType = _metadata.DetectLocalMediaType(filePath)
        };
        if (!_library.Add(track))
        {
            ToastService.Instance.Show(LocalizationService.Instance["Toast_AddTrack_Exists"], ToastType.Info, durationMs: 3000);
            return;
        }
        NullActionLogger.TrackAdded(track.Id.ToString(), filePath, nameof(TrackInputViewModel));
        TrackAdded?.Invoke();
    }

    private async Task AddFolderPathAsync(string folderPath)
    {
        ClearInputs();
        IsUrlInputVisible = false;
        try
        {
            await Task.Run(() => _library.ImportFolder(folderPath));
            TrackAdded?.Invoke();
        }
        catch (Exception ex)
        {
            NullActionLogger.Error(nameof(TrackInputViewModel), ex, $"Folder import failed for {folderPath}");
            ToastService.Instance.Show(string.Format(LocalizationService.Instance["Import_FolderFailed"], ex.Message), ToastType.Error);
        }
    }

    private async Task HandleSpotifyUrlAsync(string spotifyUrl)
    {
        ToastService.Instance.Show(LocalizationService.Instance["Spotify_Looking"], ToastType.Info, scope: "spotify");
        var result = await _spotifyBridge.BridgeAsync(spotifyUrl);
        if (!result.Found)
        {
            ToastService.Instance.Show(LocalizationService.Instance[result.IsList ? "Spotify_OnlySongs" : "Spotify_NoMatch"], ToastType.Warning, scope: "spotify");
            return;
        }

        var window = DialogService.Instance.MainWindow;
        if (window == null) return;

        var message = string.Format(LocalizationService.Instance["Spotify_Match_Text"], result.YouTubeTitle, result.SpotifyTitle, result.SpotifyArtist);
        var dialog = new Views.ConfirmDialog(LocalizationService.Instance["Spotify_Match_Title"], message).Safe();
        var confirmed = await dialog.ShowDialog<bool>(window);
        if (!confirmed) return;

        // FIX: Check consent BEFORE adding to the library
        if (_settings.DownloadOnAdd && !await _download.EnsureConsentAsync())
        {
            ToastService.Instance.Show(LocalizationService.Instance["Main_DownloadsDisabled"], ToastType.Warning, scope: "spotify");
            return;
        }

        var track = new Track
        {
            Title = result.SpotifyTitle,
            Artist = result.SpotifyArtist,
            Url = result.YouTubeUrl,
            Source = TrackSource.Spotify
        };

        if (!_library.Add(track)) // refused duplicate: downloading would leave a file no track points to
        {
            ToastService.Instance.Show(LocalizationService.Instance["Toast_AddTrack_Exists"], ToastType.Info, scope: "spotify");
            return;
        }
        NullActionLogger.TrackAdded(track.Id.ToString(), result.YouTubeUrl, nameof(TrackInputViewModel));
        TrackAdded?.Invoke();
        ToastService.Instance.Show(string.Format(LocalizationService.Instance["Spotify_Added"], track.Title), ToastType.Success, scope: "spotify");
        _ = CacheCoverAsync(track);
        if (!_settings.DownloadOnAdd) return;

        _ = Task.Run(async () =>
            await _download.DownloadAsync(
                track.Id.ToString(), result.YouTubeUrl,
                _settings.AudioFormat, _settings.AudioQuality,
                title: track.Title, artist: track.Artist)); 
    }

    private void ClearInputs()
    {
        InputUrl = string.Empty;
        InputTitle = string.Empty;
        InputArtist = string.Empty;
        SelectedSource = TrackSource.Unknown;
        _lastFetchedThumbnail = null;
        _lastFetchedUrl = string.Empty;
        _autoTitle = _autoArtist = null;
    }
}