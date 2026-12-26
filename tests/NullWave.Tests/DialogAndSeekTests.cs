using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using NullWave.Services;
using NullWave.Services.FileSystem;
using NullWave.ViewModels;
using NullWave.ViewModels.Dialogs;
using NullWave.Views.Controls;
using NullWave.Views.Dialogs;

namespace NullWave.Tests;

[Collection("Database")]
public sealed class DialogAndSeekTests
{
    [Fact]
    public Task The_seek_bar_stays_under_the_mouse_while_the_song_goes_on() => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        var position = new TextBlock { Tag = 0.1 };
        var bar = new WaveSeekBar { Width = 400, Height = 28, Minimum = 0, Maximum = 1 };
        bar.Bind(RangeBase.ValueProperty, new Binding(nameof(Control.Tag)) { Source = position, Mode = BindingMode.OneWay });
        var window = new Window { Width = 400, Height = 100, Content = bar };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        double? seekedTo = null;
        bar.PointerCaptureLost += (_, _) => seekedTo ??= bar.Value;
        var spot = bar.TranslatePoint(new Point(300, 14), window)!.Value;

        window.MouseDown(spot, MouseButton.Left);
        var chosen = bar.Value;
        Assert.InRange(chosen, 0.7, 0.8);
        position.Tag = 0.11; // the player reports where the song is
        Assert.Equal(chosen, bar.Value, 6);
        window.MouseUp(spot, MouseButton.Left);

        Assert.Equal(chosen, seekedTo!.Value, 6);
        position.Tag = 0.76; // after the release it follows the song again
        Assert.Equal(0.76, bar.Value, 6);
        window.Close();
        return true;
    }, CancellationToken.None);

    // The player's volume: a float, and it reports every change, also one that came from the bar.
    private sealed class Loudness : System.ComponentModel.INotifyPropertyChanged
    {
        private float _volume;
        public int Sets;
        public float Volume
        {
            get => _volume;
            set { Sets++; _volume = value; PropertyChanged?.Invoke(this, new(nameof(Volume))); }
        }
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
    }

    // Music mostly plays behind other windows: nobody sees these 30 pictures a second.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task The_wave_stands_still_while_the_window_is_minimized(bool openedMinimized) => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        var bar = new WaveSeekBar { Width = 400, Height = 28, Minimum = 0, Maximum = 1, IsPlaying = true };
        var window = new Window { Width = 400, Height = 100, Content = bar, WindowState = openedMinimized ? WindowState.Minimized : WindowState.Normal };
        bool Moves() => ((DispatcherTimer)typeof(WaveSeekBar).GetField("_timer", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(bar)!).IsEnabled;
        window.Show();
        Assert.Equal(!openedMinimized, Moves());
        window.WindowState = WindowState.Minimized;
        Assert.False(Moves());
        window.WindowState = WindowState.Normal;
        Assert.True(Moves());
        window.Content = null;
        window.WindowState = WindowState.Minimized;
        window.WindowState = WindowState.Normal;
        Assert.False(Moves()); // a bar that left the window does not start again
        window.Close();
        return true;
    }, CancellationToken.None);

    [Fact]
    public Task Dragging_the_volume_does_not_go_back_and_forth_with_the_player() => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        var player = new Loudness();
        var bar = new WaveSeekBar { Width = 120, Height = 32, Minimum = 0, Maximum = 1 };
        bar.Bind(RangeBase.ValueProperty, new Binding(nameof(Loudness.Volume)) { Source = player, Mode = BindingMode.TwoWay });
        var window = new Window { Width = 200, Height = 100, Content = bar };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        player.Sets = 0;
        var from = bar.TranslatePoint(new Point(30, 16), window)!.Value;
        window.MouseDown(from, MouseButton.Left);
        for (var i = 1; i <= 10; i++) window.MouseMove(from + new Point(i * 5.3, 0));
        window.MouseUp(from + new Point(53, 0), MouseButton.Left);

        Assert.InRange(player.Sets, 10, 11); // one press, ten moves
        Assert.Equal(bar.Value, player.Volume, 5);
        window.Close();
        return true;
    }, CancellationToken.None);

    [Fact]
    public Task A_playlist_made_during_a_search_is_shown_and_chosen() => SettingsViewBindingTests.Session.Dispatch(async () =>
    {
        using var prefs = new PreferencesService();
        using var db = new DatabaseService(prefs);
        var playlists = new PlaylistService(db, new LibraryService(db, null, prefs, startBackgroundWork: false));
        var dialog = new AddToPlaylistDialog(playlists);
        dialog.Show();
        dialog.FindControl<TextBox>("SearchBox")!.Text = "no such name";
        Dispatcher.UIThread.RunJobs();
        dialog.FindControl<Button>("NewButton")!.RaiseEvent(new(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        var ask = dialog.OwnedWindows.OfType<CreatePlaylistDialog>().Single();
        ask.Close("Jazz evening");
        await Task.Delay(50);
        Dispatcher.UIThread.RunJobs();

        var made = playlists.GetAll().Single(p => p.Name == "Jazz evening");
        Assert.Same(made, dialog.FindControl<ListBox>("PlaylistList")!.SelectedItem);
        dialog.Close();
        playlists.Remove(made.Id);
        return true;
    }, CancellationToken.None);

    [Fact]
    public Task A_click_on_the_name_column_sorts_by_name_again_after_the_length_column() => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        using var prefs = new PreferencesService();
        using var db = new DatabaseService(prefs);
        var library = new LibraryService(db, null, prefs, startBackgroundWork: false);
        var files = new FileBrowserViewModel(new FileBrowserService(), library, prefs, null!);

        files.SortByColumnCommand.Execute("Length");
        Assert.True(files.IsSortedByLength);
        var shown = files.SelectedSortOption.Field;
        files.SortByColumnCommand.Execute("Name");
        Assert.True(files.IsSortedByName);
        Assert.Equal(FileSortField.Length, shown); // the dropdown said the same
        return true;
    }, CancellationToken.None);

    [Fact]
    public void A_playlist_file_cannot_be_imported_without_a_name()
    {
        using var prefs = new PreferencesService();
        using var db = new DatabaseService(prefs);
        var file = Path.Combine(Path.GetTempPath(), $"nw-{Guid.NewGuid():N}.m3u8");
        File.WriteAllText(file, "#EXTM3U\n#EXTINF:10,A - B\nb.mp3\n");
        try
        {
            var import = new M3uImportDialogViewModel(new M3uImporter(new LibraryService(db, null, prefs, startBackgroundWork: false)), file);
            Assert.True(import.CanImport);
            var told = 0;
            import.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(import.CanImport)) told++; };
            import.PlaylistName = " ";
            Assert.False(import.CanImport);
            Assert.Equal(1, told); // or the button stays as it was
        }
        finally { File.Delete(file); }
    }
}
