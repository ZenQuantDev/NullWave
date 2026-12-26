using System;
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
    public static void Sort<T>(ObservableCollection<T> rows, List<string>? saved) where T : notnull => Sync(rows, Sorted(rows, saved));

    /// <summary>These rows in the saved order.</summary>
    public static List<T> Sorted<T>(IEnumerable<T> rows, List<string>? saved) where T : notnull =>
        saved is { Count: > 0 } ? rows.OrderBy(r => saved.IndexOf(Key(r)) is var i and >= 0 ? i : int.MaxValue).ToList() : rows.ToList();

    /// <summary>Makes the rows the wanted ones and leaves every row that stays alone: drawing one costs about 10 ms.</summary>
    public static void Sync<T>(ObservableCollection<T> rows, List<T> wanted) where T : notnull
    {
        var keep = wanted.ToHashSet();
        for (var i = rows.Count - 1; i >= 0; i--)
            if (!keep.Contains(rows[i])) rows.RemoveAt(i);

        for (var i = 0; i < wanted.Count; i++)
        {
            if (i < rows.Count && rows[i].Equals(wanted[i])) continue;
            var from = rows.IndexOf(wanted[i]);
            if (from < 0) rows.Insert(i, wanted[i]);
            else if (from == i + 1) rows.Move(i, Math.Min(wanted.IndexOf(rows[i]), rows.Count - 1)); // this row went down: one move, not one for each row it passed
            else rows.Move(from, i);
        }
    }
}
