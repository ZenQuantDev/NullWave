using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;

namespace NullWave.ViewModels;

/// <summary>The page's line for a playlist that follows a YouTube playlist.</summary>
public partial class PlaylistViewModel
{
    private FollowService? _follow;
    private int _newSongs;
    private bool _autoAdd, _checkFailed;

    public Func<Task<string?>>? RequestPlaylistLink;

    public bool CanFollow => DevMode.ShowFutureFeatures && _follow != null && SelectedPlaylist != null;
    public bool IsFollowed { get; private set; }
    public bool ShowFollowButton => CanFollow && !IsFollowed;
    public bool HasNewSongs => _newSongs > 0;
    public string NewSongsText => string.Format(L("Follow_New"), _newSongs);
    /// <summary>What the line says when there is nothing new.</summary>
    public string FollowStatus => L(_checkFailed ? "Follow_Failed" : "Follow_Line");
    /// <summary>Links of the songs YouTube does not have any more.</summary>
    public IReadOnlyList<string> GoneLinks { get; private set; } = [];

    public bool AutoAddNewSongs
    {
        get => _autoAdd;
        set { if (value != _autoAdd && IsFollowed) _follow!.SetAutoAdd(SelectedPlaylist!.Id, value); }
    }

    public ICommand FollowLinkCommand { get; private set; } = null!;
    public ICommand StopFollowingCommand { get; private set; } = null!;
    public ICommand AddNewSongsCommand { get; private set; } = null!;
    public ICommand DismissNewSongsCommand { get; private set; } = null!;

    private void CreateFollowCommands()
    {
        FollowLinkCommand = new SafeRelayCommand(FollowLinkAsync, errorScope: "playlist");
        StopFollowingCommand = new RelayCommand(() => { if (IsFollowed) _follow!.Unfollow(SelectedPlaylist!.Id); });
        AddNewSongsCommand = new SafeRelayCommand(async () => { if (IsFollowed) await _follow!.AddPendingAsync(SelectedPlaylist!.Id, CancellationToken.None); }, errorScope: "playlist");
        DismissNewSongsCommand = new RelayCommand(() => { if (IsFollowed) _follow!.DismissPending(SelectedPlaylist!.Id); });
    }

    public void AttachFollow(FollowService follow)
    {
        _follow = follow;
        follow.Changed += OnFollowChanged;
        RefreshFollow();
    }

    private void OnFollowChanged(Guid playlistId)
    {
        if (Playlists.All(p => p.Id != playlistId)) Refresh(); // following made a new one
        PlaylistsChanged?.Invoke(); // the sidebar shows the number of songs
        if (SelectedPlaylist?.Id != playlistId) return;
        RefreshFollow();
        // Only when songs came in: rebuilding the list drops the selection.
        if (HasSearchQuery || FilteredTracks.Count != SelectedPlaylist.Tracks.Count) RefreshFilteredTracks();
    }

    /// <summary>Asks for a link and lets the open playlist follow it.</summary>
    public async Task FollowLinkAsync()
    {
        if (!ShowFollowButton || RequestPlaylistLink == null) return;
        var playlist = SelectedPlaylist!;
        if (await RequestPlaylistLink() is { } link) await FollowAsync(link, playlist.Id);
    }

    /// <summary>Follows the link with this playlist, or with a new one, and says how it went.</summary>
    public async Task FollowAsync(string link, Guid? playlistId)
    {
        var problem = await _follow!.FollowAsync(link, playlistId, CancellationToken.None);
        ToastService.Instance.Show(problem ?? L("Follow_Started"), problem == null ? ToastType.Success : ToastType.Warning, scope: "playlist");
    }

    private void RefreshFollow()
    {
        var list = CanFollow ? _follow!.For(SelectedPlaylist!.Id) : null;
        IsFollowed = list != null;
        _autoAdd = list?.AutoAdd == true;
        _checkFailed = list is { FailedDays: > 0 } or { ShortDays: > 0 };
        _newSongs = list != null ? _follow!.PendingCount(SelectedPlaylist!.Id) : 0;
        GoneLinks = list != null ? _follow!.GoneFrom(SelectedPlaylist!.Id) : [];
        foreach (var name in new[] { nameof(CanFollow), nameof(IsFollowed), nameof(ShowFollowButton), nameof(HasNewSongs), nameof(NewSongsText), nameof(FollowStatus), nameof(AutoAddNewSongs), nameof(GoneLinks) })
            OnPropertyChanged(name);
    }
}
