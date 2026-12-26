using Avalonia.Threading;
using NullWave.Models;
using NullWave.Services;
using NullWave.ViewModels.Settings;

namespace NullWave.ViewModels;

public partial class MainViewModel
{
    private GameWatcher _games = null!;

    private void WireGames(DatabaseService db)
    {
        _games = new GameWatcher(SteamGames.OnThisPc(), db, _library, _prefsService, () => Player?.IsPlaying == true, System.TimeProvider.System);
        _games.Offered += offer => Dispatcher.UIThread.Post(() => OfferGameMusic(offer));
        _library.CurrentGame = _games.CurrentId;
        var l = LocalizationService.Instance;
        Settings.Games = new GameMusicViewModel(db, _playlists, _prefsService, _games.Update,
            name => DialogService.Instance.ShowDialogAsync<bool>(new Views.ConfirmDialog(l["Settings_Games_Forget"], string.Format(l["Settings_Games_ForgetConfirm"], name), holdToConfirm: true)));
        _prefsService.Reset += _games.Update;
        _games.Update();
    }

    private void OfferGameMusic(GameOffer offer)
    {
        var music = offer.PlaylistId is { } id && _playlists.GetById(id) is { Tracks.Count: > 0 } chosen ? chosen : new Playlist { Name = offer.GameName, Tracks = new(offer.Mix) };
        if (music.Tracks.Count == 0 || Player.IsPlaying) return;
        void Play() => Player.PlayPlaylist(music);
        var l = LocalizationService.Instance;
        if (offer.Start)
        {
            Play();
            ToastService.Instance.Show(string.Format(l["Games_Started"], offer.GameName), ToastType.Info, scope: "Games", important: true);
        }
        else
            ToastService.Instance.Show(string.Format(l["Games_Offer"], offer.GameName), ToastType.Info, 30_000, actionText: l["ContextMenu_Play"], actionCallback: Play, scope: "Games", important: true);
    }
}
