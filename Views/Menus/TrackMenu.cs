using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Material.Icons;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using NullWave.ViewModels;

namespace NullWave.Views.Menus;

/// <summary>Where the track menu was opened; only the last (destructive) group differs.</summary>
public enum TrackMenuSurface { Library, Playlist }

/// <summary>
/// The one track menu, used by the Library, Radio, Audiobooks and playlist pages. Every action gets the
/// tracks it acts on explicitly, so it works the same on any page. A clicked row inside a
/// multi-selection gets the selection menu.
/// </summary>
public static class TrackMenu
{
    /// <summary>The song of the row that was clicked, or null beside the rows.</summary>
    public static Track? SongAt(Visual? source) =>
        source?.GetSelfAndVisualAncestors().Select(v => v.DataContext).OfType<Track>().FirstOrDefault();

    /// <summary>The right-click menu of a song. With several songs selected it works on all of them and leaves out what fits only one.</summary>
    public static MenuFlyout Build(MainViewModel root, LibraryViewModel lib, Track track,
        IReadOnlyList<Track> selection, TrackMenuSurface surface)
    {
        var L = LocalizationService.Instance;
        var many = selection.Count > 1 && selection.Contains(track);
        IReadOnlyList<Track> targets = many ? selection.ToList() : new[] { track };
        var onPlaylist = surface == TrackMenuSurface.Playlist && root.Playlist.SelectedPlaylist != null;

        var entries = new List<object?>();
        if (many)
        {
            entries.Add(AppMenu.Title(string.Format(L["Common_SelectedCount"], targets.Count)));
            entries.Add(AppMenu.Sep());
        }
        else
        {
            entries.Add(AppMenu.Item(L["ContextMenu_Play"], MaterialIconKind.Play, lib.PlayTrackCommand, track));
        }

        entries.Add(AppMenu.Item(L["ContextMenu_AddToQueue"], MaterialIconKind.PlaylistPlus, lib.BulkAddToQueueCommand, targets));
        entries.Add(AppMenu.Item(L["ContextMenu_AddToPlaylist"], MaterialIconKind.PlaylistMusicOutline, lib.BulkAddToPlaylistCommand, targets));
        var addFav = targets.Any(t => !t.IsFavorite);
        entries.Add(AppMenu.Item(L[addFav ? "ContextMenu_AddFavorite" : "ContextMenu_RemoveFavorite"],
            addFav ? MaterialIconKind.StarOutline : MaterialIconKind.StarOffOutline, lib.BulkToggleFavoriteCommand, targets));
        if (targets.Any(t => t.CanDownload))
            entries.Add(AppMenu.Action(L["ContextMenu_Download"], MaterialIconKind.Download,
                () => { foreach (var t in targets.Where(t => t.CanDownload)) root.Player.DownloadTrackCommand.Execute(t); }));
        entries.Add(AppMenu.Sep());

        if (!many) entries.Add(AppMenu.Action(L["ContextMenu_ViewDetails"], MaterialIconKind.InformationOutline, () => root.Detail.OpenFor(track)));
        entries.Add(AppMenu.Item(L["ContextMenu_ChangeCover"], MaterialIconKind.ImageEditOutline, lib.ChangeCoverCommand, targets));
        if (targets.Any(t => NullWavePaths.IsCustomArt(t.AlbumArtPath)))
            entries.Add(AppMenu.Item(L["ContextMenu_ResetCover"], MaterialIconKind.ImageRefresh, lib.ResetCoverCommand, targets));
        if (targets.Any(t => File.Exists(t.AlbumArtPath)))
        {
            if (!many) entries.Add(AppMenu.Item(L["ContextMenu_EditCover"], MaterialIconKind.Crop, lib.EditCoverCommand, targets));
            entries.Add(AppMenu.Item(L["ContextMenu_RemoveBorders"], MaterialIconKind.BorderNoneVariant, lib.RemoveCoverBordersCommand, targets));
        }
        if (!many && TrackEditService.CanEdit(track) && track.Duration > TimeSpan.Zero)
            entries.Add(AppMenu.Action(L["ContextMenu_CutSplit"], MaterialIconKind.ContentCut, () => _ = CutAsync(root, track)));
        if (!many && DevMode.ShowFutureFeatures && TrackEditService.CanEdit(track) && VersionPicker.CanCheck(track))
            entries.Add(AppMenu.Action(L["Version_Menu"], MaterialIconKind.FileReplaceOutline, () => _ = root.FindAlbumVersionAsync(track)));
        if (!many && onPlaylist && root.Playlist.NextForTransition(track) is { } next)
            entries.Add(AppMenu.Action(L["Transition_Menu"], MaterialIconKind.Transition, () => _ = TransitionAsync(root, track, next)));
        if (many && targets.All(TrackEditService.CanEdit))
            entries.Add(AppMenu.Action(L["ContextMenu_Merge"], MaterialIconKind.CallMerge, () => _ = MergeAsync(root, targets)));
        if (targets.Any(TrackEditService.CanEdit) || targets.Any(t => File.Exists(t.AlbumArtPath)))
            entries.Add(AppMenu.Item(L["ContextMenu_Convert"], MaterialIconKind.FileSwapOutline, lib.ConvertCommand, targets));
        if (root.CanIdentifySongs && targets.Any(SongIdentifier.CanIdentify))
            entries.Add(AppMenu.Action(L["ContextMenu_Identify"], MaterialIconKind.Fingerprint, () => root.IdentifySongs(targets)));
        entries.AddRange(SendTo(root, many ? L["Share_Selection"] : track.Title, null, targets));
        // Only the conversion that changes something.
        if (targets.Any(t => t.MediaType != MediaType.Audiobook))
            entries.Add(AppMenu.Item(L["ContextMenu_MarkAudiobook"], MaterialIconKind.BookOpenPageVariantOutline, lib.MarkAsAudiobookCommand, targets));
        if (targets.Any(t => t.MediaType == MediaType.Audiobook))
            entries.Add(AppMenu.Item(L["ContextMenu_MarkMusic"], MaterialIconKind.MusicNoteOutline, lib.MarkAsMusicCommand, targets));
        entries.Add(AppMenu.Sep());

        if (!many)
        {
            if (track.Url?.StartsWith("http", StringComparison.OrdinalIgnoreCase) == true)
                entries.Add(AppMenu.Item(L["ContextMenu_CopyUrl"], MaterialIconKind.LinkVariant, lib.CopyUrlCommand, track));
            var filePath = track.FilePath;
            if (!string.IsNullOrEmpty(filePath) && File.Exists(filePath))
            {
                entries.Add(AppMenu.Action(L["ContextMenu_OpenFileLocation"], MaterialIconKind.FolderOpenOutline, () => ShellHelper.RevealInExplorer(filePath)));
                entries.Add(AppMenu.Action(L["ContextMenu_CopyFilePath"], MaterialIconKind.ContentCopy, () => _ = ClipboardHelper.SetTextAsync(filePath)));
            }
            entries.Add(AppMenu.Sep());
        }

        if (onPlaylist)
        {
            // The playlist page's own selection is what the menu shows, so its bulk command fits.
            entries.Add(many
                ? AppMenu.DangerAction(string.Format(L["ContextMenu_RemoveCountFromPlaylist"], targets.Count), MaterialIconKind.PlaylistRemove,
                    () => root.Playlist.BulkRemoveCommand.Execute(null))
                : AppMenu.DangerAction(L["ContextMenu_RemoveFromPlaylist"], MaterialIconKind.PlaylistRemove,
                    () => root.Playlist.RemoveFromPlaylistCommand.Execute(track)));
        }
        else
        {
            entries.Add(many
                ? AppMenu.Danger(string.Format(L["ContextMenu_RemoveCount"], targets.Count), lib.BulkRemoveCommand, targets, "Del")
                : AppMenu.Danger(L["ContextMenu_Remove"], lib.RemoveTrackCommand, track, "Del"));
        }

        return AppMenu.Build(entries);
    }

    /// <summary>"Send the list to Laptop", one entry per paired device that is online and takes lists; none otherwise.</summary>
    public static IEnumerable<object?> SendTo(MainViewModel root, string name, string? description, IReadOnlyList<Track> tracks) =>
        tracks.All(t => t.IsRadio) ? [] : root.Settings.Devices.ListTargets.Select(device =>
            AppMenu.Action(string.Format(LocalizationService.Instance["Share_SendTo"], device.Name), MaterialIconKind.SendOutline,
                () => _ = root.SendListAsync(device, name, description, tracks)));

    private static async System.Threading.Tasks.Task CutAsync(MainViewModel root, Track track)
    {
        var service = new TrackEditService(root.LibraryService);
        Dialogs.TrackEditorDialog? editor = null;
        void Ended(Track t) => editor?.PreviewEnded(t);
        root.Player.PreviewFinished += Ended;
        int? made;
        try
        {
            made = await DialogService.Instance.ShowDialogAsync<int?>(() => editor = new Dialogs.TrackEditorDialog(track, service,
                root.Player.PlayPreview,
                root.Player.EndPreview));
        }
        finally { root.Player.PreviewFinished -= Ended; }
        if (made is > 0) ToastService.Instance.Show(string.Format(LocalizationService.Instance["TrackEdit_Done"], made), Models.ToastType.Success);
    }

    internal static async System.Threading.Tasks.Task TransitionAsync(MainViewModel root, Track track, Track next)
    {
        Dialogs.TransitionDialog? dialog = null;
        void Ended(Track t) => dialog?.PreviewEnded(t);
        root.Player.PreviewFinished += Ended;
        try
        {
            var fade = root.Settings.CrossfadeEnabled ? root.Settings.CrossfadeDurationSeconds : 3;
            await DialogService.Instance.ShowDialogAsync<bool?>(() => dialog = new Dialogs.TransitionDialog(track, next, root.Player.Transitions!, fade,
                root.Player.PlayPreview, root.Player.EndPreview));
        }
        finally { root.Player.PreviewFinished -= Ended; }
    }

    private static async System.Threading.Tasks.Task MergeAsync(MainViewModel root, IReadOnlyList<Track> tracks)
    {
        var loc = LocalizationService.Instance;
        ToastService.Instance.Show(loc["TrackEdit_Joining"], Models.ToastType.Info);
        var joined = await new TrackEditService(root.LibraryService).MergeAsync(tracks);
        ToastService.Instance.Show(joined != null ? string.Format(loc["TrackEdit_Joined"], joined.Title) : loc["TrackEdit_JoinFailed"],
            joined != null ? Models.ToastType.Success : Models.ToastType.Warning);
    }
}
