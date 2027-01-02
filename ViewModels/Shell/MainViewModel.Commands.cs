using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using NullWave.Helpers;
using NullWave.Helpers.Logging;
using NullWave.Models;
using NullWave.Services;
using Serilog;

namespace NullWave.ViewModels;

public partial class MainViewModel
{
    private void InitializeCommands()
    {
        ToggleCustomizeSidebarCommand = new RelayCommand(() => IsCustomizingSidebar = !IsCustomizingSidebar);
        ToggleSidebarCollapsedCommand = new RelayCommand(() =>
        {
            IsSidebarCollapsed = !IsSidebarCollapsed;
            _prefsService.Update(p => p.SidebarCollapsed = IsSidebarCollapsed);
        });
        ClearGlobalSearchCommand = new RelayCommand(() => GlobalSearchQuery = string.Empty);

        PlayPlaylistCommand = new RelayCommand<Playlist>(PlayPlaylist);
        ChangePlaylistCoverCommand = new RelayCommand<Playlist>(p => _ = ChangePlaylistCoverAsync(p));
        ClearPlaylistCoverCommand = new RelayCommand<Playlist>(ClearPlaylistCover);
        ToggleDetailCommand = new RelayCommand(ToggleDetail);

        AddTrackToPlaylistCommand = new RelayCommand<Track>(t => _ = AddTrackToPlaylistAsync(t));
        SaveQueueCommand = new SafeRelayCommand(SaveQueueAsync, errorScope: "playlist");
        MovePlaylistToFolderCommand = new RelayCommand<Playlist>(p => _ = MovePlaylistToFolderAsync(p));

        ExitCommand = new RelayCommand(() =>
        {
            NullActionLogger.User("AppExit", "shutdown", nameof(MainViewModel));
            QuitRequested?.Invoke(); // the window asks about running downloads first
        });

        OpenSettingsCommand = new RelayCommand(() =>
        {
            NullActionLogger.SettingChanged("SettingsOpened", nameof(MainViewModel));
            OpenSettings();
        });

        OpenProfileCommand = new RelayCommand(() =>
        {
            NullActionLogger.User("ProfileOpened", "profile", nameof(MainViewModel));
            OpenProfileWindow();
        });

        AboutCommand = new RelayCommand(() => Log.Information("[{Source}] About dialog requested", nameof(MainViewModel)));

        OpenDataFolderCommand = new RelayCommand(() =>
        {
            ShellHelper.OpenFolder(NullWavePaths.DataDir);
            Log.Information("[{Source}] Opened data folder: {Dir}", nameof(MainViewModel), NullWavePaths.DataDir);
        });

        OpenLogsCommand = new RelayCommand(() =>
        {
            ShellHelper.OpenFolder(NullWavePaths.LogsDir);
            Log.Information("[{Source}] Opened logs folder: {Dir}", nameof(MainViewModel), NullWavePaths.LogsDir);
        });

        NavigateLibraryCommand = new RelayCommand(() => { Library.ShowAll(); CurrentPage = "Library"; LogNav("Library"); });
        NavigateAlbumsCommand = new RelayCommand(() => { CurrentPage = "Albums"; LogNav("Albums"); });
        NavigateArtistsCommand = new RelayCommand(() => { CurrentPage = "Artists"; LogNav("Artists"); });
        NavigateRadioCommand = new RelayCommand(() => { CurrentPage = "Radio"; LogNav("Radio"); });
        NavigateAudiobooksCommand = new RelayCommand(() => { CurrentPage = "Audiobooks"; LogNav("Audiobooks"); });
        NavigateToFileBrowserCommand = new RelayCommand(() => { CurrentPage = "FileBrowser"; LogNav("FileBrowser"); });
        NavigatePlaylistsCommand = new RelayCommand(() =>
        {
            CurrentPage = "Playlists";
            Playlist.SelectFirst();
            Nav.SetPlaylistActive(Playlist.SelectedPlaylist?.Id);
            LogNav("Playlists");
        });

        NavigateToPlaylistCommand = new RelayCommand<Playlist>(p =>
        {
            if (p == null) return;
            CurrentPage = "Playlists";
            Playlist.SelectById(p.Id);
            Nav.SetPlaylistActive(p.Id);
            LogNav("Playlists");
        });

        ImportM3uCommand = new SafeRelayCommand(ImportM3uAsync, errorScope: "import");
        ImportSpotifyCommand = new SafeRelayCommand(() => ImportSpotifyAsync(), errorScope: "import");
        Input.SpotifyFileChosen += path => new SafeRelayCommand(() => ImportSpotifyAsync(path), errorScope: "import").Execute(null);

        ToggleQueueCommand = new RelayCommand(() => { Queue.IsOpen = !Queue.IsOpen; LogNav("Queue"); });
        ToggleLyricsCommand = new RelayCommand(() => { Lyrics.IsOpen = !Lyrics.IsOpen; LogNav("Lyrics"); });
        OpenLyricsSourcesCommand = new RelayCommand(() => { Settings.CurrentSettingsPage = "Integrations"; OpenSettings(); });
    }

    /// <summary>Asks for an M3U file, shows what was found, makes the playlist and opens it.</summary>
    private async Task ImportM3uAsync()
    {
        if (await DialogService.Instance.PickFileAsync(LocalizationService.Instance["Picker_M3u"], "*.m3u", "*.m3u8") is not { } path) return;
        try
        {
            var import = new Dialogs.M3uImportDialogViewModel(new M3uImporter(_library), path);
            var dialog = new Views.Dialogs.M3uImportDialog { DataContext = import };
            import.CloseRequested += () => dialog.Close();
            await DialogService.Instance.ShowDialogAsync(dialog);
            if (import.DialogResult is not { } result) return;
            await Playlist.ImportM3uPlaylistAsync(result.Preview, result.PlaylistName);
            NavigateToPlaylistCommand.Execute(Playlist.SelectedPlaylist);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[MainViewModel] M3U import failed");
            ToastService.Instance.Show(LocalizationService.Instance["Toast_M3uImport_Failed"], ToastType.Error);
        }
    }

    /// <summary>Makes playlists from Spotify's data file; songs that were found online are added as links.</summary>
    private async Task ImportSpotifyAsync(string? path = null)
    {
        if (!DevMode.ShowFutureFeatures) return;
        var import = new Dialogs.SpotifyImportViewModel(_library, (query, ct) => OnlineSearch.RunAsync(TrackSource.YouTube, query, ct), _downloadService.EnsureConsentAsync, _downloadService.DownloadsEnabled);
        if (path != null) _ = import.OpenAsync(path);
        await DialogService.Instance.ShowDialogAsync(new Views.Dialogs.SpotifyImportDialog(import));
        if (import.DialogResult is not { } result) return;

        Playlist.AddLists(result.Lists);
        ImportTally.Show(string.Format(LocalizationService.Instance["SpotifyFile_Lists"], result.Lists.Count) + ". " + ImportTally.Counts(result.Added.Count, result.Had, result.Missing.Count), result.Missing);
        // One after the other: hundreds of pictures at once would look like an attack.
        foreach (var track in result.Added) await Input.CacheCoverAsync(track);
        Nav.RefreshPlaylistLists();
    }

    private void OpenSettings()
    {
        // A link from the browser can arrive while Settings is already open.
        if (DialogService.Instance.MainWindow?.OwnedWindows.OfType<Views.Windows.SettingsWindow>().FirstOrDefault() is { } open)
        {
            open.Activate();
            return;
        }
        if (DevMode.ShowFutureFeatures) Settings.Games?.Refresh();
        if (Settings.VoiceDuck is { IsOn: true } duck) _ = duck.RefreshAsync();
        var win = new Views.Windows.SettingsWindow { DataContext = Settings };
        DialogService.Instance.ShowModal(win);
    }

    private void OpenProfileWindow()
    {
        Profile.UpdateStatistics(); // listening time grows without library changes
        var win = new Views.Windows.ProfileWindow { DataContext = Profile };
        DialogService.Instance.ShowModal(win);
    }

    private void PlayPlaylist(Playlist? playlist)
    {
        if (playlist == null || playlist.Tracks.Count == 0 || Player == null) return;
        Player.PlayPlaylist(playlist);
    }

    private async Task ChangePlaylistCoverAsync(Playlist? playlist)
    {
        if (playlist == null) return;
        var path = await DialogService.Instance.PickFileAsync(LocalizationService.Instance["Cover_Picker_Title"], "*.png", "*.jpg", "*.jpeg", "*.webp");
        if (string.IsNullOrEmpty(path)) return;
        // 2.4 FIX: Unique name with timestamp to prevent cache collisions
        var ext = System.IO.Path.GetExtension(path);
        if (string.IsNullOrEmpty(ext)) ext = ".jpg";
        var dest = System.IO.Path.Combine(NullWavePaths.ArtCacheDir, $"pl_{playlist.Id:N}_{DateTime.UtcNow.Ticks}{ext}");
        try
        {
            await using var inStream = System.IO.File.OpenRead(path);
            await using var outStream = System.IO.File.Create(dest);
            await inStream.CopyToAsync(outStream);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[Playlist] cover copy failed for {Name}", playlist.Name);
            ToastService.Instance.Show(string.Format(LocalizationService.Instance["Toast_Cover_CopyFailed"], ex.Message), ToastType.Error, scope: "playlist");
            return;
        }
        // 2.4 FIX: Delete old cover file and invalidate cache
        var oldPath = playlist.CustomArtPath;
        if (!string.IsNullOrEmpty(oldPath) && System.IO.File.Exists(oldPath))
        {
            try { System.IO.File.Delete(oldPath); } catch { }
            BitmapCacheService.InvalidatePath(oldPath);
        }

        playlist.CustomArtPath = dest;
        _playlists.UpdatePlaylist(playlist);
        Playlist.Refresh();
        Nav.RefreshPlaylistLists();
        ToastService.Instance.Show(string.Format(LocalizationService.Instance["Toast_Playlist_CoverUpdated"], playlist.Name), ToastType.Success, scope: "playlist");
    }

    private void ClearPlaylistCover(Playlist? playlist)
    {
        if (playlist == null) return;
        
        // 2.4 FIX: Delete the file and invalidate cache
        var oldPath = playlist.CustomArtPath;
        if (!string.IsNullOrEmpty(oldPath) && File.Exists(oldPath))
        {
            try { File.Delete(oldPath); } catch { }
            BitmapCacheService.InvalidatePath(oldPath);
        }

        playlist.CustomArtPath = null;
        _playlists.UpdatePlaylist(playlist);
        Playlist.Refresh();
        Nav.RefreshPlaylistLists();
    }

    private void ToggleDetail()
    {
        if (Player == null) return;
        if (Detail.IsOpen) Detail.IsOpen = false;
        else if (Player.CurrentTrack != null) Detail.OpenFor(Player.CurrentTrack);
    }

    private async Task AddTracksToPlaylistAsync(List<Track> tracks)
    {
        if (tracks.Count == 1) { await AddTrackToPlaylistAsync(tracks[0]); return; }
        if (tracks.Count == 0) return;
        var playlist = await DialogService.Instance.ShowDialogAsync<Playlist?>(new Views.Dialogs.AddToPlaylistDialog(_playlists));
        if (playlist == null) return;
        var added = _playlists.AddTracks(playlist.Id, tracks);
        ToastService.Instance.Show(
            added > 0 ? string.Format(LocalizationService.Instance["Playlist_Toast_AddedMany"], playlist.Name, LocalizationService.Instance.TrackCount(added))
                : string.Format(LocalizationService.Instance["Playlist_Toast_AllAlreadyIn"], playlist.Name),
            added > 0 ? ToastType.Success : ToastType.Info, scope: "playlist");
        Playlist.Refresh();
        Nav.RefreshPlaylistLists();
    }

    /// <summary>Asks for a name and saves the upcoming songs, in order, as a normal playlist. Radio stations are left out.</summary>
    private async Task SaveQueueAsync()
    {
        var loc = LocalizationService.Instance;
        var tracks = _library.GetQueue().Select(e => e.Track).Where(t => t.MediaType != MediaType.Radio).ToList();
        if (tracks.Count == 0)
        {
            ToastService.Instance.Show(loc["Queue_Save_Nothing"], ToastType.Info, scope: "playlist");
            return;
        }
        var now = DateTime.UtcNow.ToLocalTime();
        var suggested = string.Format(loc["Queue_Save_Name"], now.ToString("d MMM yyyy", System.Globalization.CultureInfo.GetCultureInfo(loc.CurrentLanguage)));
        var name = await DialogService.Instance.ShowDialogAsync<string?>(new Views.Dialogs.CreatePlaylistDialog(suggested));
        if (name == null) return;
        if (_playlists.NameExists(name)) name = $"{name} ({now:HH:mm:ss})";
        var playlist = _playlists.CreateFrom(name, tracks);
        Playlist.Refresh();
        Nav.RefreshPlaylistLists();
        ToastService.Instance.Show(string.Format(loc["Queue_Save_Done"], playlist.Name, playlist.Tracks.Count), ToastType.Success, scope: "playlist",
            actionText: loc["ContextMenu_Open"], actionCallback: () => NavigateToPlaylistCommand.Execute(playlist));
    }

    private async Task AddTrackToPlaylistAsync(Track? track)
    {
        if (track == null) return;
        var playlist = await DialogService.Instance.ShowDialogAsync<Playlist?>(new Views.Dialogs.AddToPlaylistDialog(_playlists));
        if (playlist == null) return;
        if (_playlists.AddTrack(playlist.Id, track))
        {
            ToastService.Instance.Show(string.Format(LocalizationService.Instance["Playlist_Toast_Added"], track.Title, playlist.Name), ToastType.Success, scope: "playlist");
            Playlist.Refresh();
            Nav.RefreshPlaylistLists();
        }
        else
        {
            ToastService.Instance.Show(string.Format(LocalizationService.Instance["Playlist_Toast_AlreadyIn"], track.Title, playlist.Name), ToastType.Info, scope: "playlist");
        }
    }

    private async Task MovePlaylistToFolderAsync(Playlist? playlist)
    {
        if (playlist == null) return;
        var choice = await DialogService.Instance.ShowDialogAsync<Views.Dialogs.FolderOption?>(new Views.Dialogs.MoveToFolderDialog(_playlists, playlist.FolderId));
        if (choice == null) return;
        Nav.MovePlaylistToFolder(playlist.Id, choice.FolderId);
        ToastService.Instance.Show(choice.FolderId == null
            ? string.Format(LocalizationService.Instance["Playlist_Toast_MovedOut"], playlist.Name)
            : string.Format(LocalizationService.Instance["Playlist_Toast_Moved"], playlist.Name, choice.Name), ToastType.Success, scope: "playlist");
    }

    private static void LogNav(string destination) => NullActionLogger.User("Navigate", destination, nameof(MainViewModel));
}