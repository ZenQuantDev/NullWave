using System.Collections;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using NullWave.Helpers;
using NullWave.Models;

namespace NullWave.ViewModels;

// Changing the order of the sidebar rows. A row only moves inside its own box: a source stays under Sources.
public partial class MainViewModel
{
    private ICommand? _sidebarRowUpCommand, _sidebarRowDownCommand;

    /// <summary>The rows of the Filters box, in the order they are shown.</summary>
    public ObservableCollection<string> SidebarFilterRows { get; } = new(SidebarRows.Filters);

    public ICommand SidebarRowUpCommand => _sidebarRowUpCommand ??= new RelayCommand<object>(row => MoveSidebarRow(row, -1));
    public ICommand SidebarRowDownCommand => _sidebarRowDownCommand ??= new RelayCommand<object>(row => MoveSidebarRow(row, 1));

    /// <summary>How many places below <paramref name="row"/> the other row is (negative = above); 0 when they are not in the same box.</summary>
    public int SidebarRowDistance(object row, object? other)
    {
        if (other == null || BoxOf(row) is not { } box) return 0;
        var at = box.Rows.IndexOf(other);
        return at < 0 ? 0 : at - box.Rows.IndexOf(row);
    }

    /// <summary>Moves a row by this many places inside its box and remembers the new order. False when there is no such place.</summary>
    public bool MoveSidebarRow(object? row, int by)
    {
        if (row == null || by == 0 || BoxOf(row) is not { } box) return false;
        var from = box.Rows.IndexOf(row);
        var to = from + by;
        if (to < 0 || to >= box.Rows.Count) return false;

        box.Rows.RemoveAt(from);
        box.Rows.Insert(to, row);

        var order = box.Rows.Cast<object>().Select(SidebarRows.Key).ToList();
        _prefsService.Update(p =>
        {
            if (row is NavItem) p.NavOrder = order;
            else p.SidebarItemOrder[box.Id] = order;
        });
        return true;
    }

    private (IList Rows, string Id)? BoxOf(object row) => row switch
    {
        NavItem => (Nav.Items, "nav"),
        SourceFilterViewModel => (Library.SourceFilters, SidebarSections.Sources),
        SidebarFolderNode => (Nav.FolderNodes, SidebarSections.Folders),
        string => (SidebarFilterRows, SidebarSections.Filters),
        Playlist p when Nav.UnpinnedPlaylists.Contains(p) => (Nav.UnpinnedPlaylists, SidebarSections.Unpinned),
        Playlist p when Nav.FolderNodes.FirstOrDefault(n => n.Playlists.Contains(p)) is { } node => (node.Playlists, SidebarRows.FolderBox(node.Folder)),
        _ => null,
    };

    /// <summary>Shows every box in its default order again, after the settings page cleared the saved ones.</summary>
    private void ResetSidebarRows()
    {
        SidebarRows.Sort(SidebarFilterRows, [.. SidebarRows.Filters]);
        Library.ResetSourceOrder();
        Nav.Rebuild();
        Nav.SetActivePage(CurrentPage);
    }
}
