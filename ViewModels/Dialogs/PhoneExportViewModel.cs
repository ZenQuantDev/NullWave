using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;

namespace NullWave.ViewModels.Dialogs;

/// <summary>An artist or a playlist that can be ticked.</summary>
public sealed partial class PhoneExportItem(string key, string name, IReadOnlyList<Track> tracks) : ObservableObject
{
    /// <summary>Artist key or playlist id, to find it again.</summary>
    public string Key { get; } = key;
    public string Name { get; } = name;
    public IReadOnlyList<Track> Tracks { get; } = tracks;
    public string Label => $"{Name} ({Tracks.Count})";
    [ObservableProperty] private bool _isChecked;
}

/// <summary>File > Send to phone: copies all songs, or those of chosen artists or playlists, into artist folders.</summary>
public sealed partial class PhoneExportViewModel : ObservableObject
{
    private readonly ExportService _export;
    private readonly PreferencesService _prefs;
    private readonly PhoneFolderSync? _sync;
    private readonly IReadOnlyList<Track> _all;
    private CancellationTokenSource? _running;
    private readonly HashSet<string> _unlistedArtists, _unlistedPlaylists; // no file within reach: not offered, but not forgotten

    public PhoneExportViewModel(IEnumerable<Track> library, IEnumerable<Playlist> playlists, ExportService export, PreferencesService prefs, PhoneFolderSync? sync = null)
    {
        _export = export;
        _prefs = prefs;
        _sync = sync;
        var songs = library.ToList();
        var lists = playlists.ToList();
        _all = songs.Where(HasFile).ToList();
        var unknown = LocalizationService.Instance["Phone_UnknownArtist"];
        Artists = _all.GroupBy(TrackCollections.ArtistKey)
            .Select(g => new PhoneExportItem(g.Key, g.Key.Length == 0 ? unknown : TrackCollections.MainArtist(g.First().Artist), g.ToList()))
            .OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        Playlists = lists.Select(p => new PhoneExportItem(p.Id.ToString(), p.Name, p.Tracks.Where(HasFile).ToList())).Where(p => p.Tracks.Count > 0).ToList();
        _unlistedArtists = songs.Select(TrackCollections.ArtistKey).Except(Artists.Select(a => a.Key)).ToHashSet();
        _unlistedPlaylists = lists.Select(p => p.Id.ToString()).Except(Playlists.Select(p => p.Key)).ToHashSet();
        foreach (var item in Artists.Concat(Playlists)) item.PropertyChanged += (_, _) => Recount();
        _folder = prefs.Current.PhoneExportFolder is { Length: > 0 } last ? last
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic), "NullWave for phone");
        if (CanAuto && prefs.Current is { PhoneFolderAuto: true } saved)
        {
            (_auto, _mode, _folder, _albumFolders) = (true, saved.PhoneFolderMode, saved.PhoneFolderPath, saved.PhoneFolderAlbums);
            foreach (var item in Items.Where(i => saved.PhoneFolderChosen.Contains(i.Key))) item.IsChecked = true;
        }
        Recount();
    }

    private static bool HasFile(Track t) => !string.IsNullOrEmpty(t.FilePath) && File.Exists(t.FilePath);

    public IReadOnlyList<PhoneExportItem> Artists { get; }
    public IReadOnlyList<PhoneExportItem> Playlists { get; }
    public IReadOnlyList<PhoneExportItem> Items => Mode == "playlists" ? Playlists : Artists;
    public bool HasPlaylists => Playlists.Count > 0;

    /// <summary>"all", "artists" or "playlists".</summary>
    [ObservableProperty] private string _mode = "all";
    [ObservableProperty] private string _folder;
    [ObservableProperty] private bool _albumFolders;
    [ObservableProperty] private bool _onlyNew = true;
    /// <summary>This folder follows the library by itself.</summary>
    [ObservableProperty] private bool _auto;
    public bool CanAuto => _sync != null && DevMode.ShowFutureFeatures;
    [ObservableProperty] private string _summary = "";
    [ObservableProperty] private bool _isRunning;
    [ObservableProperty] private double _progress;
    [ObservableProperty] private bool _canStart;

    public bool IsAll => Mode == "all";
    public bool IsArtists => Mode == "artists";
    public bool IsPlaylists => Mode == "playlists";

    /// <summary>Shows the folder afterwards. Settable for tests.</summary>
    internal Action<string> OpenFolder { get; init; } = ShellHelper.OpenFolder;

    /// <summary>Opens a folder picker; set by the dialog.</summary>
    public Func<Task<string?>>? PickFolder { get; set; }
    public event Action? CloseRequested;

    internal List<Track> Chosen => IsAll ? _all.ToList()
        : Items.Where(i => i.IsChecked).SelectMany(i => i.Tracks).DistinctBy(t => t.Id).ToList();

    [RelayCommand] private void SetMode(string mode) => Mode = mode;

    partial void OnModeChanged(string value)
    {
        foreach (var name in new[] { nameof(IsAll), nameof(IsArtists), nameof(IsPlaylists), nameof(Items) }) OnPropertyChanged(name);
        Recount();
    }

    // Switched off at once; switched on only with "Copy songs", when the folder and the choice are final.
    partial void OnAutoChanged(bool value) { if (!value) _prefs.Update(p => p.PhoneFolderAuto = false); }

    private void Recount()
    {
        var chosen = Chosen;
        var bytes = chosen.Sum(t => { try { return new FileInfo(t.FilePath!).Length; } catch (IOException) { return 0; } });
        Summary = string.Format(CultureInfo.CurrentCulture, LocalizationService.Instance["Phone_Summary"], chosen.Count, bytes / 1e9);
        CanStart = chosen.Count > 0;
    }

    [RelayCommand]
    private async Task Browse()
    {
        if (PickFolder != null && await PickFolder() is { Length: > 0 } dir) Folder = dir;
    }

    [RelayCommand]
    private void Cancel()
    {
        if (_running != null) _running.Cancel();
        else CloseRequested?.Invoke();
    }

    /// <summary>The window was closed: stop copying.</summary>
    public void Stop() => _running?.Cancel();

    [RelayCommand]
    private async Task Start()
    {
        if (IsRunning || string.IsNullOrWhiteSpace(Folder)) return;
        var l = LocalizationService.Instance;
        if (Auto && CanAuto && IsReadBack(Folder, _prefs.Current)) { ToastService.Instance.Show(l["Phone_Auto_Inside"], ToastType.Warning, 8000, scope: "phone-export"); return; }
        var tracks = Chosen;
        var lists = (IsAll ? Playlists : IsPlaylists ? Playlists.Where(p => p.IsChecked) : []).Select(p => (p.Name, p.Tracks)).ToList();
        _prefs.Update(p => p.PhoneExportFolder = Folder);
        IsRunning = true;
        using var cts = _running = new CancellationTokenSource();
        try
        {
            var progress = new Progress<int>(n =>
            {
                Progress = n * 100.0 / tracks.Count;
                Summary = string.Format(CultureInfo.CurrentCulture, l["Phone_Copying"], n, tracks.Count);
            });
            if (Auto && CanAuto)
            {
                _prefs.Update(p => (p.PhoneFolderPath, p.PhoneFolderMode, p.PhoneFolderChosen, p.PhoneFolderAlbums) =
                    (Folder, Mode, IsAll ? [] : Items.Where(i => i.IsChecked).Select(i => i.Key)
                        .Concat(p.PhoneFolderChosen.Where((IsPlaylists ? _unlistedPlaylists : _unlistedArtists).Contains)).ToList(), AlbumFolders));
                var s = await _sync!.RunNowAsync(PhoneRemoval.Few, create: true, progress, cts.Token);
                _prefs.Update(p => p.PhoneFolderAuto = true);
                Done(s.Copied + s.Refreshed, Math.Max(0, tracks.Count - s.Copied - s.Refreshed - s.Failed), s.Failed);
                return;
            }
            var r = await _export.ExportForPhoneAsync(tracks, lists, Folder, new PhoneExportOptions(AlbumFolders, OnlyNew), progress, cts.Token);
            Done(r.Copied, r.Already, r.Failed);
        }
        catch (OperationCanceledException) { Recount(); }
        catch (Exception ex) { ErrorReporter.Report(ex, l["Phone_Failed"], "phone-export"); Recount(); }
        finally { _running = null; IsRunning = false; Progress = 0; }
    }

    private void Done(int copied, int already, int failed)
    {
        ToastService.Instance.Show(string.Format(CultureInfo.CurrentCulture, LocalizationService.Instance["Phone_Done"], copied, already, failed),
            failed > 0 ? ToastType.Warning : ToastType.Success, 10000, scope: "phone-export");
        OpenFolder(Folder);
        CloseRequested?.Invoke();
    }

    /// <summary>The inbox and the download folder are read into the library: copies in there would come back as new songs.</summary>
    internal static bool IsReadBack(string folder, Preferences prefs)
    {
        static string Full(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        return new[] { prefs.InboxFolder, NullWavePaths.ResolveDownloadsDir(prefs.DownloadDirectory) }.Any(w => !string.IsNullOrWhiteSpace(w) && PathHelper.IsInside(Full(folder), Full(w)));
    }
}
