using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using NullWave.Helpers.Attached;
using NullWave.Models;
using NullWave.Tests.Support;
using Track = NullWave.Models.Track;
using Xunit;

namespace NullWave.Tests;

public class SmallFixesTests
{
    [Theory]
    [InlineData(null, "https://youtu.be/x", MediaType.Music, true)]
    [InlineData("", "https://youtu.be/x", MediaType.Podcast, true)]
    [InlineData("C:/a.mp3", "https://youtu.be/x", MediaType.Music, false)]
    [InlineData(null, "https://radio.example/live", MediaType.Radio, false)]
    [InlineData(null, "C:/a.mp3", MediaType.Music, false)]
    [InlineData(null, null, MediaType.Music, false)]
    public void Only_a_song_that_is_just_a_link_can_be_downloaded(string? file, string? url, MediaType type, bool expected) =>
        Assert.Equal(expected, new Track { FilePath = file, Url = url, MediaType = type }.CanDownload);

    [Fact]
    public void The_download_button_goes_away_when_the_file_arrives()
    {
        var song = new Track { Url = "https://youtu.be/x" };
        var changed = new List<string?>();
        song.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        song.FilePath = "C:/a.mp3";
        Assert.Contains(nameof(Track.CanDownload), changed);
    }

    [Theory]
    [InlineData(0, 40, 0.1, 0)]     // opens below its button
    [InlineData(0, -400, 0.1, 1)]   // opens above it
    [InlineData(-160, 40, 0.9, 0)]  // right edges in line
    public void A_popup_grows_from_its_button(int left, int top, double x, double y)
    {
        var button = new PixelRect(500, 500, 40, 40);
        var origin = PopupMotion.Origin(button, new PixelRect(500 + left, 500 + top, 200, 400));
        Assert.Equal((x, y), (origin.Point.X, origin.Point.Y));
    }

    [Fact]
    public Task A_song_row_shows_the_keyboard_focus() => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        var list = new NullWave.Views.Controls.KeptList
        {
            SelectionMode = SelectionMode.Multiple,
            ItemsSource = new[] { "one", "two", "three" },
            ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<string>((text, _) => new TextBlock { Text = text, Height = 40 }),
        };
        var window = new Window { Width = 300, Height = 300, Content = list };
        window.Show();
        try
        {
            list.ContainerFromIndex(0)!.Focus(NavigationMethod.Tab);
            window.KeyPress(Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null);
            window.UpdateLayout();
            var row = list.ContainerFromIndex(1)!;
            Assert.True(row.IsFocused);
            var ring = Assert.Single(AdornerLayer.GetAdornerLayer(row)!.Children.OfType<Border>(), b => AdornerLayer.GetAdornedElement(b) == row);
            Assert.Equal((row.Bounds.Width, 40d, 2d), (ring.Bounds.Width, ring.Bounds.Height, ring.BorderThickness.Left));
            window.KeyPress(Key.Down, RawInputModifiers.Shift, PhysicalKey.ArrowDown, null);
            Assert.Equal(["two", "three"], list.SelectedItems!.Cast<string>()); // several rows can still be selected
            Assert.Contains(":focus-visible", list.ContainerFromIndex(2)!.Classes);
        }
        finally { window.Close(); }
    }, System.Threading.CancellationToken.None);

    /// <summary>A question whose Yes deletes or overrides nothing has the calm button.</summary>
    [Theory]
    [InlineData("ViewModels/Tools/TrackInputViewModel.cs", "Dialog_YtPlaylist_Message")]
    [InlineData("ViewModels/Tools/TrackInputViewModel.cs", "Dialog_SplitMix_Message")]
    [InlineData("ViewModels/Tools/TrackInputViewModel.cs", "Spotify_Match_Title")]
    [InlineData("ViewModels/Tools/ImportViewModel.cs", "Import_Mode_Text")]
    [InlineData("ViewModels/Tools/ImportViewModel.cs", "Import_Subfolders_Text")]
    [InlineData("ViewModels/Shell/MainViewModel.RadioHeal.cs", "RadioHeal_RepairTitle")]
    public void Harmless_questions_have_no_warning_button(string file, string key)
    {
        var code = File.ReadAllText(Path.Combine(RepoFiles.Root, file));
        Assert.Matches(new Regex("ConfirmDialog\\([^;]*" + key + "[^;]*\\.Safe\\(\\)"), code);
    }
}
