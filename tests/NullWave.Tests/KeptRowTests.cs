using Avalonia.LogicalTree;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Views.Controls;
using Xunit;

namespace NullWave.Tests;

/// <summary>Building a song row costs about 7 ms, so a KeptList gives the controls of a row that left the screen to the next song.</summary>
[Collection("Database")]
public sealed class KeptRowTests
{
    private int _built;

    private (ListBox List, Window Window, BulkObservableCollection<Track> Songs) Show(bool faded = false)
    {
        var songs = new BulkObservableCollection<Track>();
        songs.ReplaceAll(Enumerable.Range(0, 300).Select(i => new Track { Title = $"Song {i}" }).ToList());
        var list = new KeptList
        {
            ItemsSource = songs, SelectionMode = SelectionMode.Multiple,
            ItemsPanel = new FuncTemplate<Panel?>(() => new VirtualizingStackPanel()),
            ItemTemplate = new FuncDataTemplate<Track>((_, _) => { _built++; var text = new TextBlock { Height = 40, [!TextBlock.TextProperty] = new Binding("Title") }; if (faded) text.Classes.Add("draggable-row"); return text; }),
        };
        var window = new Window { Width = 400, Height = 600, Content = list };
        window.Show();
        Settle(window);
        return (list, window, songs);
    }

    private static void Settle(Window window)
    {
        for (var i = 0; i < 3; i++) { Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); }
    }

    private static List<ListBoxItem> Rows(ListBox list) => list.GetVisualDescendants().OfType<ListBoxItem>().Where(r => r.IsVisible).ToList();

    private static void AssertRowsShowTheirSongs(ListBox list) => Assert.All(Rows(list), row =>
        Assert.Equal(((Track)row.DataContext!).Title, row.GetVisualDescendants().OfType<TextBlock>().Single().Text));

    [Fact]
    public Task Scrolling_and_new_contents_build_no_new_rows() => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        var (list, window, songs) = Show();
        var scroll = list.GetVisualDescendants().OfType<ScrollViewer>().First();
        scroll.Offset = new Vector(0, 300);
        Settle(window);
        var before = _built;
        Assert.InRange(before, 10, 40);

        for (var y = 0; y < 8000; y += 500)
        {
            scroll.Offset = new Vector(0, y);
            Settle(window);
            AssertRowsShowTheirSongs(list);
        }
        songs.ReplaceAll(songs.Reverse().ToList());
        Settle(window);
        AssertRowsShowTheirSongs(list);
        Assert.InRange(_built - before, 0, 3);
        window.Close();
        return true;
    }, default);

    [Fact]
    public Task The_selection_belongs_to_the_song_and_not_to_the_controls() => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        var (list, window, songs) = Show();
        var scroll = list.GetVisualDescendants().OfType<ScrollViewer>().First();
        Track[] Selected() => Rows(list).Where(r => r.IsSelected).Select(r => (Track)r.DataContext!).OrderBy(songs.IndexOf).ToArray();
        list.SelectedItems!.Add(songs[5]);
        list.SelectedItems.Add(songs[2]);
        Settle(window);
        scroll.Offset = new Vector(0, 6000);
        Settle(window);
        Assert.Subset(new HashSet<Track> { songs[2], songs[5] }, Selected().ToHashSet()); // Avalonia keeps the last one alive out of sight
        Assert.Equal([songs[5], songs[2]], list.SelectedItems.Cast<Track>());
        scroll.Offset = default;
        Settle(window);
        Assert.Equal([songs[2], songs[5]], Selected());
        songs[2].Title = "New name"; // a kept row still follows its song
        Settle(window);
        AssertRowsShowTheirSongs(list);
        window.Close();
        return true;
    }, default);

    [Fact]
    public Task The_controls_of_a_row_never_leave_the_tree() => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        var (list, window, songs) = Show();
        var scroll = list.GetVisualDescendants().OfType<ScrollViewer>().First();
        scroll.Offset = new Vector(0, 300);
        Settle(window);
        var styledAgain = 0; // coming back into the tree makes Avalonia apply every style again: two thirds of the time of a scroll
        foreach (var text in list.GetVisualDescendants().OfType<TextBlock>()) text.AttachedToLogicalTree += (_, _) => styledAgain++;
        for (var y = 0; y < 6000; y += 500) { scroll.Offset = new Vector(0, y); Settle(window); }
        songs.ReplaceAll(songs.Reverse().ToList());
        Settle(window);
        Assert.Equal(0, styledAgain);

        window.Content = null; // another page: now they do leave, and nothing holds on to them
        Settle(window);
        Assert.All(list.GetLogicalChildren().OfType<TextBlock>(), t => Assert.False(((Avalonia.LogicalTree.ILogical)t).IsAttachedToLogicalTree));
        window.Content = list;
        Settle(window);
        AssertRowsShowTheirSongs(list);
        window.Close();
        return true;
    }, default);

    [Fact]
    public Task Only_the_row_of_a_selected_song_has_the_class_selected() => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        var (list, window, songs) = Show();
        var scroll = list.GetVisualDescendants().OfType<ScrollViewer>().First();
        void Check() => Assert.All(Rows(list), row =>
            Assert.Equal(list.SelectedItems!.Contains(row.DataContext), row.GetVisualDescendants().OfType<TextBlock>().Single().Classes.Contains("selected")));
        list.SelectedItems!.Add(songs[1]);
        list.SelectedItems.Add(songs[4]);
        Settle(window);
        Assert.Equal(2, Rows(list).Count(r => r.GetVisualDescendants().OfType<TextBlock>().Single().Classes.Contains("selected")));
        for (var y = 0; y < 3000; y += 250) { scroll.Offset = new Vector(0, y); Settle(window); Check(); }
        scroll.Offset = default;
        Settle(window);
        Check();
        list.SelectedItems.Remove(songs[4]);
        Settle(window);
        Check();
        window.Close();
        return true;
    }, default);

    [Fact]
    public Task While_the_list_scrolls_only_the_dragged_song_is_faded() => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        var (list, window, songs) = Show(faded: true);
        var drag = new RowDrag(list);
        void Set(string field, object value) => typeof(RowDrag).GetField(field, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.SetValue(drag, value);
        Set("_items", new object[] { songs[3] });
        drag.ScrollStep();
        List<Track> Faded() => Rows(list).SelectMany(r => r.GetVisualDescendants().OfType<TextBlock>()).Where(t => t.Classes.Contains("dragging")).Select(t => (Track)t.DataContext!).ToList();
        Assert.Equal([songs[3]], Faded());

        list.GetVisualDescendants().OfType<ScrollViewer>().First().Offset = new Vector(0, 2000); // the wheel, or the pointer at the edge
        Settle(window);
        drag.ScrollStep(); // the next frame, with the pointer in the calm middle
        Assert.Empty(Faded());
        window.Close();
        return true;
    }, default);
}
