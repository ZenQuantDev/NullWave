using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using NullWave.Models;

namespace NullWave.ViewModels;

/// <summary>The rows inside one sidebar box (Filters, Sources, Folders, playlists, a folder): how each is named in the settings and put in the saved order.</summary>
internal static class SidebarRows
{
    /// <summary>The two fixed rows of the Filters box, in their default order.</summary>
    public static readonly string[] Filters = ["favorites", "recent"];

    /// <summary>The box of the playlists inside one folder.</summary>
    public static string FolderBox(PlaylistFolder folder) => $"folder:{folder.Id}";

    /// <summary>The name a row is saved under.</summary>
    public static string Key(object row) => row switch
    {
        NavItem item => NavigationViewModel.NavKey(item),
        SourceFilterViewModel filter => filter.Source.ToString(),
        SidebarFolderNode node => node.Folder.Id.ToString(),
        Playlist playlist => playlist.Id.ToString(),
        _ => row.ToString()!,
    };

    /// <summary>Puts the rows in the saved order. Rows the settings do not know keep their order and come last.</summary>
    public static void Sort<T>(ObservableCollection<T> rows, List<string>? saved) where T : notnull
    {
        if (saved is not { Count: > 0 }) return;
        var sorted = rows.OrderBy(r => saved.IndexOf(Key(r)) is var i and >= 0 ? i : int.MaxValue).ToList();
        for (var i = 0; i < sorted.Count; i++)
            if (rows.IndexOf(sorted[i]) is var from && from != i) rows.Move(from, i);
    }
}
