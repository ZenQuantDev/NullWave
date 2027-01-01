using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using NullWave.ViewModels;
using NullWave.Views.Dialogs;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")]
public sealed class TransitionTests : IDisposable
{
    private readonly DatabaseService _db = new();
    private readonly PreferencesService _prefs = new(Path.Combine(NullWavePaths.DataDir, $"nw-transition-{Guid.NewGuid():N}.json"));
    private readonly LibraryService _library;
    private readonly TransitionService _transitions;
    private readonly bool _shown = DevMode.ShowFutureFeatures;
    private readonly Track _a = Song("A", 200), _b = Song("B", 180), _c = Song("C", 200);
    private static readonly Transition Early = new(TimeSpan.FromSeconds(60), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(2));

    public TransitionTests()
    {
        DevMode.ShowFutureFeatures = true;
        Clean();
        _library = new LibraryService(_db, null, _prefs, startBackgroundWork: false);
        foreach (var t in new[] { _a, _b, _c }) Assert.True(_library.Add(t));
        _transitions = new TransitionService(_db, _library);
    }

    private static Track Song(string title, double seconds) => new() { Title = "Transition " + title, Artist = "Artist " + title, Duration = TimeSpan.FromSeconds(seconds) };

    private void Clean() => _db.ChangeTransitions(_db.GetTransitions().Select(t => t.Key).ToList(), []);

    public void Dispose()
    {
        DevMode.ShowFutureFeatures = _shown;
        foreach (var t in new[] { _a, _b, _c }) _library.Remove(t.Id);
        _library.Dispose();
        Clean();
        _db.Dispose();
        _prefs.Dispose();
    }

    [Fact]
    public void A_saved_pair_is_found_in_its_direction_only_also_after_a_restart()
    {
        _transitions.Save(_a, _b, Early);
        Assert.Equal(Early, _transitions.Find(_a, _b));
        Assert.Null(_transitions.Find(_b, _a));
        Assert.Equal(Early, new TransitionService(_db, _library).Find(_a, _b));

        _transitions.Remove(_a, _b);
        Assert.Null(_transitions.Find(_a, _b));
        Assert.Empty(_db.GetTransitions());
    }

    [Fact]
    public void Hidden_means_no_pair()
    {
        _transitions.Save(_a, _b, Early);
        DevMode.ShowFutureFeatures = false;
        Assert.Null(_transitions.Find(_a, _b));
        Assert.False(_transitions.StartsAt(_a));
    }

    [Theory]
    [InlineData(0.9, 0, true)]
    [InlineData(0, -0.9, true)]
    [InlineData(1.1, 0, false)]
    [InlineData(0, -1.1, false)]
    public void A_file_with_another_length_does_not_use_it(double longerA, double longerB, bool found)
    {
        _transitions.Save(_a, _b, Early);
        _a.Duration += TimeSpan.FromSeconds(longerA);
        _b.Duration += TimeSpan.FromSeconds(longerB);
        Assert.Equal(found, _transitions.Find(_a, _b) != null);
        Assert.Equal(!found, _transitions.IsOutdated(_a, _b));
    }

    [Theory] // a: 200 s, b: 180 s
    [InlineData(60, 5, 0.1, 60, 5, 0.4)]
    [InlineData(60, 5, 40, 60, 5, 12)]
    [InlineData(1, 0, 3, 3, 0, 3)]       // A must be there for the whole overlap
    [InlineData(500, 0, 3, 200, 0, 3)]
    [InlineData(60, 179, 3, 60, 174, 3)] // B still has to be heard
    [InlineData(-5, -5, -5, 0.4, 0, 0.4)]
    public void Values_are_limited(double fromEnd, double toStart, double fade, double wantEnd, double wantStart, double wantFade)
    {
        _transitions.Save(_a, _b, new Transition(TimeSpan.FromSeconds(fromEnd), TimeSpan.FromSeconds(toStart), TimeSpan.FromSeconds(fade)));
        Assert.Equal(new Transition(TimeSpan.FromSeconds(wantEnd), TimeSpan.FromSeconds(wantStart), TimeSpan.FromSeconds(wantFade)), _transitions.Find(_a, _b));
    }

    [Fact]
    public void Two_short_songs_get_an_overlap_that_fits()
    {
        _a.Duration = TimeSpan.FromSeconds(10);
        _transitions.Save(_a, _b, Early with { Fade = TimeSpan.FromSeconds(12) });
        Assert.Equal(TimeSpan.FromSeconds(5), _transitions.Find(_a, _b)!.Fade);
    }

    [Theory]
    [InlineData(204.52, "3:24.5")]
    [InlineData(204.99, "3:24.9")] // cut, not rounded: never past the end
    [InlineData(5, "0:05")]
    public void Times_are_shown_in_tenths(double seconds, string text)
    {
        Assert.Equal(text, TransitionDialog.Time(TimeSpan.FromSeconds(seconds)));
        Assert.True(TransitionDialog.TryTime(text.Replace('.', ','), out var back)); // typed on a Russian keyboard
        Assert.InRange(seconds - back.TotalSeconds, 0, 0.1);
    }

    [Fact]
    public Task The_window_saves_what_is_entered_and_refuses_a_moment_outside_the_song() => Ui(() =>
    {
        var dialog = new TransitionDialog(_a, _b, _transitions, fadeSeconds: 4);
        dialog.Show();
        T Part<T>(string name) where T : Control => dialog.FindControl<T>(name)!;
        void Click(string name) => Part<Button>(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(("3:20", "0:00", 4d), (Part<TextBox>("EndBox").Text, Part<TextBox>("StartBox").Text, Part<Slider>("FadeSlider").Value));
        Assert.False(Part<Button>("ResetButton").IsVisible);
        Assert.Contains(_a.Title, Avalonia.Automation.AutomationProperties.GetName(Part<TextBox>("EndBox")));

        Part<TextBox>("EndBox").Text = "9:00";
        Click("SaveButton");
        Assert.True(Part<TextBlock>("ErrorText").IsVisible);
        Assert.Null(_transitions.Find(_a, _b));

        Part<TextBox>("EndBox").Text = "2:30,5";
        Part<TextBox>("StartBox").Text = "0:03";
        Click("SaveButton");
        Assert.Equal(new Transition(TimeSpan.FromSeconds(150.5), TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(4)), _transitions.Find(_a, _b));

        dialog = new TransitionDialog(_a, _b, _transitions);
        dialog.Show();
        Assert.Equal("2:30.5", Part<TextBox>("EndBox").Text);
        Click("ResetButton");
        Assert.Null(_transitions.Find(_a, _b));
    });

    [Fact]
    public void Undoing_the_removal_of_songs_brings_their_transitions_back()
    {
        _transitions.Save(_a, _b, Early);
        _library.Remove(_a.Id);
        _library.Remove(_b.Id);
        _library.Restore(_a);
        Assert.Null(_transitions.Find(_a, _b)); // the other song is still out
        _library.Restore(_b);

        Assert.Equal(Early, _transitions.Find(_a, _b));
        Assert.Equal(Early, new TransitionService(_db, _library).Find(_a, _b));
    }

    [Fact]
    public Task A_preview_goes_on_when_the_waveforms_appear() => Ui(() =>
    {
        var dialog = new TransitionDialog(_a, _b, _transitions);
        const System.Reflection.BindingFlags Hidden = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        var listening = typeof(TransitionDialog).GetField("_listening", Hidden)!;
        listening.SetValue(dialog, _a);

        typeof(TransitionDialog).GetMethod("ShowMarks", Hidden)!.Invoke(dialog, null); // what the end of reading them does
        Assert.NotNull(listening.GetValue(dialog));

        dialog.FindControl<Slider>("FadeSlider")!.Value = 6;
        Assert.Null(listening.GetValue(dialog));
    });

    [Fact]
    public Task The_playlist_marks_pairs_only_in_its_own_order() => Ui(() =>
    {
        var file = Path.GetTempFileName();
        foreach (var t in new[] { _a, _b, _c }) t.FilePath = file;
        var playlists = new PlaylistService(_db, _library);
        var list = playlists.Create("Transitions " + Guid.NewGuid());
        try
        {
            playlists.AddTracks(list.Id, [_a, _b, _c]);
            var page = new PlaylistViewModel(playlists, new SmartPlaylistService(_library, TimeProvider.System));
            page.AttachTransitions(_transitions);
            page.SelectedPlaylist = page.Playlists.First(p => p.Id == list.Id);
            page.CurrentSort = SortField.Custom;
            Assert.Same(_b, page.NextForTransition(_a));
            Assert.Null(page.NextForTransition(_c)); // the last one

            _transitions.Save(_a, _b, Early);
            _transitions.Save(_a, _c, Early); // not next to each other
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.Equal([new(_b.Id, Early)], page.OwnTransitions); // the mark is drawn in the lower row
            Assert.Same(_a, page.BeforeTransition(_b));
            Assert.Null(page.BeforeTransition(_a)); // the first one

            var longer = Early with { Fade = Early.Fade + TimeSpan.FromSeconds(1) };
            _transitions.Save(_a, _b, longer);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.Equal(longer, page.OwnTransitions[_b.Id]); // the mark shows the new length

            page.CurrentSort = SortField.Title;
            Assert.Empty(page.OwnTransitions);
            Assert.Null(page.NextForTransition(_a));
            Assert.Equal(2, _db.GetTransitions().Count); // hidden, not deleted
        }
        finally { playlists.Remove(list.Id); File.Delete(file); }
    });

    private static Task Ui(Action test) => SettingsViewBindingTests.Session.Dispatch(() => { test(); return true; }, default);

    [Fact]
    public void A_removed_song_takes_its_pairs_with_it()
    {
        _transitions.Save(_a, _b, Early);
        _transitions.Save(_c, _a, Early);
        _transitions.Save(_b, _c, Early);
        _library.Remove(_a.Id);
        Assert.Equal($"{_b.Id}>{_c.Id}", Assert.Single(_db.GetTransitions()).Key);
        Assert.NotNull(_transitions.Find(_b, _c));
    }

    [Fact]
    public void Merged_songs_hand_their_pairs_to_the_one_that_stays()
    {
        var early = Early with { ToStart = TimeSpan.Zero };
        _transitions.Save(_a, _b, early);  // a goes into c
        _transitions.Save(_a, _c, early);  // would be c to c
        _transitions.Save(_b, _a, early);
        _transitions.Save(_b, _c, early with { Fade = TimeSpan.FromSeconds(7) }); // the one of the kept song wins
        _library.MergeDuplicates(_c, [_a]);
        Assert.Equal(new[] { $"{_b.Id}>{_c.Id}", $"{_c.Id}>{_b.Id}" }.Order(), _db.GetTransitions().Select(t => t.Key).Order());
        Assert.Equal(early, _transitions.Find(_c, _b));
        Assert.Equal(7, _transitions.Find(_b, _c)!.Fade.TotalSeconds);
    }
}
