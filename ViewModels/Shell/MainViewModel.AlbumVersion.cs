using System;
using System.Threading.Tasks;
using NullWave.Models;
using NullWave.Services;
using NullWave.ViewModels.Dialogs;

namespace NullWave.ViewModels;

public partial class MainViewModel
{
    private const int UndoMs = 15_000;
    private SongFileSwap _swap = null!;

    /// <summary>"Find the album version" for a song whose file may be the music video.</summary>
    public async Task FindAlbumVersionAsync(Track song)
    {
        var strings = LocalizationService.Instance;
        if (_metadataLookup.LengthSource == null) { ToastService.Instance.Show(strings["Version_NoSource"], ToastType.Warning); return; }

        SwapUndo? undo = null;
        var vm = new AlbumVersionViewModel(song, _metadataLookup.AskLengthAsync, OnlineSearch.RunAsync, _downloadService.EnsureConsentAsync, OnlineSearch.FetchForKeepingAsync,
            SoundMatcher.FingerprintAsync, url => _swap.OwnerOf(url, song.Id), async (file, url) =>
            {
                var playing = StopIfPlaying(song);
                undo = await _swap.SwapAsync(song, file, url);
                if (undo != null) await Task.Run(() => _library.StampPassport(song, null));
                if (playing) Player.PlayTrack(song);
                Lyrics.Reload(song);
                return undo != null;
            }) { Play = Player.PlayPreview, Stop = Player.EndPreview };
        Player.PreviewFinished += vm.PreviewEnded;
        try { await DialogService.Instance.ShowDialogAsync<bool>(() => new Views.Dialogs.AlbumVersionDialog(vm)); }
        finally { Player.PreviewFinished -= vm.PreviewEnded; }
        if (undo is not { } done) return;

        ToastService.Instance.Show(strings["Version_Done"], ToastType.Success, UndoMs, actionText: strings["Common_Undo"], actionCallback: () => _ = UndoSwapAsync(song, done));
        await Task.Delay(UndoMs * 4); // the message stays while the pointer is on it
        await Task.Run(() => _swap.Finish(done));
    }

    private async Task UndoSwapAsync(Track song, SwapUndo undo)
    {
        var playing = StopIfPlaying(song);
        var back = await _swap.UndoAsync(undo);
        if (playing) Player.PlayTrack(song);
        Lyrics.Reload(song);
        ToastService.Instance.Show(LocalizationService.Instance[back ? "Version_Undone" : "Version_Failed"], back ? ToastType.Info : ToastType.Warning);
    }

    // The player holds the file, and a changed file under a playing song would end in noise.
    private bool StopIfPlaying(Track song)
    {
        if (Player.CurrentTrack?.Id != song.Id) return false;
        var was = Player.IsPlaying;
        Player.EndPreview(song);
        return was;
    }
}
