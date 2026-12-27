using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Threading;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using NullWave.Services.P2P;
using NullWave.Services.Sync;
using Serilog;

namespace NullWave.ViewModels;

// What paired devices do with this library and player (docs/PAIRING.md, steps 4 and 5a). The network part is PeerNode.
public partial class MainViewModel
{
    private void WireSync(DatabaseService db)
    {
        Settings.Devices.SyncFactory = key =>
        {
            var sync = new SyncService(db, _library, _playlists, _prefsService, key) { UseSettings = Settings.UseSettings };
            sync.Changed += () =>
            {
                Playlist.Refresh();
                Nav.RefreshPlaylistLists();
                Library.Refresh();
            };
            return sync;
        };
        Settings.Devices.StartSyncNotes();
        Settings.Devices.OpenSync = device =>
        {
            if (Settings.Devices.Sync is { } sync) DialogService.Instance.ShowModal(new Views.Dialogs.SyncWindow(new ViewModels.Settings.SyncViewModel(Settings.Devices, sync, device.KeyHash)));
        };
    }

    private void WireDevices()
    {
        Settings.Devices.NowPlaying = () => Dispatcher.UIThread.InvokeAsync(BuildNow).GetTask();
        Settings.Devices.SetVolume = percent => Dispatcher.UIThread.InvokeAsync(() => { Player.Volume = percent / 100f; return true; }).GetTask();
        Settings.Devices.ReceiveList = ReceiveListAsync;
    }

    private PeerNow? BuildNow()
    {
        var track = Player.CurrentTrack;
        var seconds = track == null || track.IsRadio ? 0 : (int)Player.TrackDuration.TotalSeconds;
        return new PeerNow(track?.Title, track?.Artist, seconds, (int)(Player.Position * seconds), Player.IsPlaying, (int)Math.Round(Player.Volume * 100),
            [.. _library.GetQueue().Take(5).Select(e => $"{e.Track.Artist} - {e.Track.Title}")]);
    }

    /// <summary>Shows what will be sent, then offers the list to the device.</summary>
    public async Task SendListAsync(PairedDevice device, string name, string? description, IReadOnlyList<Track> tracks)
    {
        var songs = SharedList.Sendable(tracks).ToList();
        if (songs.Count == 0) return;
        var list = await DialogService.Instance.ShowDialogAsync<SharedList?>(() => new Views.Dialogs.SendListDialog(device.Name, name, description, songs));
        if (list == null) return;
        var loc = LocalizationService.Instance;
        try
        {
            var taken = await Settings.Devices.OfferListAsync(device, list, songs.ConvertAll(t => t.AlbumArtPath));
            ToastService.Instance.Show(string.Format(loc[taken ? "Share_Offered" : "Share_NotTaken"], device.Name), taken ? ToastType.Success : ToastType.Warning, 7000, scope: "share");
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or InvalidDataException or OperationCanceledException)
        {
            Log.Information("[Share] The list was not sent: {Error}", ex.GetType().Name);
            ToastService.Instance.Show(string.Format(loc[ex is InvalidDataException ? "Share_TooLarge" : "Share_NotTaken"], device.Name), ToastType.Warning, scope: "share");
        }
    }

    /// <summary>A list the user accepted: shows what is here and what is missing, then makes the playlist. Songs are added as links, never downloaded.</summary>
    private async Task ReceiveListAsync(ListOffer offer, SharedList list)
    {
        var entries = list.Songs.Select(s => new M3uEntry(s.Url ?? "", s.Url != null, s.Title, s.Artist, s.Seconds > 0 ? s.Seconds : null)
        {
            Note = string.Join(" ", new[] { s.Favorite ? "★" : null, s.Note }.OfType<string>()) is { Length: > 0 } note ? note : null
        }).ToList();
        var import = new Dialogs.M3uImportDialogViewModel(new M3uImporter(_library).Match(entries, list.Name), list.Name, offerMissing: true);
        var dialog = new Views.Dialogs.M3uImportDialog { DataContext = import, Title = string.Format(LocalizationService.Instance["Share_From"], offer.DeviceName) };
        import.CloseRequested += () => dialog.Close();
        await DialogService.Instance.ShowDialogAsync(dialog);
        if (import.DialogResult is not { } result) return;

        var (matches, added) = result.AddMissing ? AddLinks(list, result.Preview.Matches) : (result.Preview.Matches, new List<(int Song, Track Track)>());
        var found = matches.Count(m => m.MatchedTrack != null);
        await Playlist.ImportM3uPlaylistAsync(result.Preview with { Matches = matches, MatchedCount = found, MissingCount = matches.Count - found },
            result.PlaylistName, list.Description, added.Count);
        NavigateToPlaylistCommand.Execute(Playlist.SelectedPlaylist);
        var playlist = Playlist.SelectedPlaylist;
        await FetchCoversAsync(offer, added.Where(a => list.Songs[a.Song].HasCover).ToList());
        // The playlist was shown before its covers came.
        playlist?.CoverChanged();
        Nav.RefreshPlaylistLists();
    }

    private (IReadOnlyList<M3uImportMatch> Matches, List<(int Song, Track Track)> Added) AddLinks(SharedList list, IReadOnlyList<M3uImportMatch> matches)
    {
        var added = new List<(int Song, Track Track)>();
        var all = matches.ToList();
        for (var i = 0; i < all.Count; i++)
        {
            var song = list.Songs[i];
            if (all[i].MatchedTrack != null || song.Url == null) continue;
            var track = new Track
            {
                Title = song.Title, Artist = song.Artist, Album = song.Album, TrackNumber = song.Number, Duration = TimeSpan.FromSeconds(song.Seconds),
                Tags = [.. song.Tags ?? []], Url = song.Url, Source = SourceDetector.Detect(song.Url), MbRecordingId = song.RecordingId
            };
            if (!_library.Add(track)) continue;
            added.Add((i, track));
            all[i] = all[i] with { MatchedTrack = track, MatchType = M3uMatchType.UrlMatch };
        }
        return (all, added);
    }

    // After the playlist is there, one by one. A device that goes offline just leaves the rest without a cover.
    private async Task FetchCoversAsync(ListOffer offer, List<(int Song, Track Track)> added)
    {
        try
        {
            foreach (var (song, track) in added)
            {
                if (track.AlbumArtPath != null || await Settings.Devices.FetchCoverAsync(offer, song) is not { } jpeg) continue;
                Directory.CreateDirectory(NullWavePaths.ArtCacheDir);
                var path = Path.Combine(NullWavePaths.ArtCacheDir, $"peer_{track.Id:N}.jpg");
                await File.WriteAllBytesAsync(path, jpeg);
                track.AlbumArtPath = path;
                _library.Update(track);
            }
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or InvalidDataException or UnauthorizedAccessException or OperationCanceledException)
        {
            Log.Information("[Share] Covers stopped: {Error}", ex.GetType().Name);
        }
    }
}
