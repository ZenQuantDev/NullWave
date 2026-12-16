using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using NullWave.Models;
using NullWave.Services;

namespace NullWave.Views.Dialogs;

/// <summary>Keep a part of a track, or split it into parts. Result: how many tracks were made, or null when cancelled or nothing was made.</summary>
public partial class TrackEditorDialog : Window
{
    private readonly Track _track;
    private readonly TrackEditService _service;
    private readonly CancellationTokenSource _cts = new();
    private bool _split;
    private List<Chapter> _chapters = [];
    private (List<TimeSpan> Cuts, List<string> Titles)? _chapterPlan;
    private string _chapterText = "";

    public TrackEditorDialog() : this(new Track(), null!) { }   // the designer

    public TrackEditorDialog(Track track, TrackEditService service)
    {
        InitializeComponent();
        _track = track;
        _service = service;
        Heading.Text = $"{track.Title}  ·  {TrackEditor.FormatTime(track.Duration)}";
        ToBox.PlaceholderText = TrackEditor.FormatTime(track.Duration);
        Select(split: false);
        Wave.Duration = track.Duration;
        Wave.Picked += OnWavePicked;
        FromBox.TextChanged += (_, _) => ShowMarks();
        ToBox.TextChanged += (_, _) => ShowMarks();
        SplitBox.TextChanged += (_, _) => ShowMarks();
        Opened += async (_, _) =>
        {
            try { await LoadAsync(); }
            catch (Exception ex) { Serilog.Log.Warning(ex, "[TrackEditor] Waveform or chapters could not be read"); }
        };
        KeyDown += (_, e) => { if (e.Key == Key.Escape) OnCancel(null, null!); };
        Closed += (_, _) => _cts.Cancel();
    }

    private void Select(bool split)
    {
        _split = split;
        CropChip.Classes.Set("active", !split);
        SplitChip.Classes.Set("active", split);
        CropPanel.IsVisible = !split;
        SplitPanel.IsVisible = split;
        ErrorText.IsVisible = false;
        WaveHint.Text = LocalizationService.Instance[split ? "TrackEdit_WaveHintSplit" : "TrackEdit_WaveHintCrop"];
        ShowMarks();
    }

    /// <summary>The waveform and the chapters are read in the background; the dialog works without them (no ffmpeg, no chapters).</summary>
    private async System.Threading.Tasks.Task LoadAsync()
    {
        if (_track.FilePath is not { } path) return;
        var peaks = Waveform.ComputeAsync(path, 1000, _cts.Token);
        _chapters = await TrackEditor.ReadChaptersAsync(path, _cts.Token);
        var loc = LocalizationService.Instance;
        _chapterPlan = TrackEditor.PlanChapterParts(_chapters, _track.Duration, loc["TrackEdit_Intro"]);
        if (_chapterPlan != null)
        {
            ChaptersButton.Content = string.Format(loc["TrackEdit_Chapters"], _chapterPlan.Value.Titles.Count);
            ChaptersButton.IsVisible = true;
        }
        Wave.Peaks = await peaks;
    }

    private void OnUseChapters(object? sender, RoutedEventArgs e)
    {
        if (_chapterPlan is not { } plan) return;
        _chapterText = string.Join(", ", plan.Cuts.Select(TrackEditor.FormatTime));
        SplitBox.Text = _chapterText;   // the titles are used for as long as the user leaves these times alone
    }

    private void ShowMarks()
    {
        if (!IsInitialized) return;
        var marks = new List<TimeSpan>();
        if (_split) marks.AddRange(TrackEditor.ParseCuts(SplitBox.Text) ?? []);
        else
        {
            if (TrackEditor.TryParseTime(FromBox.Text, out var from)) marks.Add(from);
            if (TrackEditor.TryParseTime(ToBox.Text, out var to)) marks.Add(to);
        }
        Wave.Marks = marks;
    }

    private void OnWavePicked(TimeSpan time, bool secondary)
    {
        var text = TrackEditor.FormatTime(time);
        if (!_split) { (secondary ? ToBox : FromBox).Text = text; return; }
        var cuts = TrackEditor.ParseCuts(SplitBox.Text) ?? [];
        if (secondary) { if (cuts.Count > 0) cuts.Remove(cuts.OrderBy(c => Math.Abs((c - time).TotalSeconds)).First()); }
        else cuts.Add(time);
        SplitBox.Text = string.Join(", ", cuts.Distinct().OrderBy(c => c).Select(TrackEditor.FormatTime));
    }

    private void OnCropMode(object? sender, RoutedEventArgs e) => Select(false);
    private void OnSplitMode(object? sender, RoutedEventArgs e) => Select(true);
    private void OnCancel(object? sender, RoutedEventArgs e) => Close((int?)null);

    private void Fail(string key)
    {
        ErrorText.Text = LocalizationService.Instance[key];
        ErrorText.IsVisible = true;
    }

    private async void OnRun(object? sender, RoutedEventArgs e)
    {
        ErrorText.IsVisible = false;
        int made;
        if (_split)
        {
            if (TrackEditor.ParseCuts(SplitBox.Text) is not { Count: > 0 } cuts) { Fail("TrackEdit_BadTime"); return; }
            if (TrackEditor.PlanParts(cuts, _track.Duration) == null) { Fail("TrackEdit_BadCuts"); return; }
            SetBusy(true);
            var useTitles = _chapterPlan != null && SplitBox.Text?.Trim() == _chapterText;
            made = (await _service.SplitAsync(_track, cuts, _cts.Token, useTitles ? _chapterPlan!.Value.Titles : null)).Count;
        }
        else
        {
            if (!TrackEditor.TryParseTime(FromBox.Text, out var from)) { Fail("TrackEdit_BadTime"); return; }
            TimeSpan? to = null;
            if (!string.IsNullOrWhiteSpace(ToBox.Text))
            {
                if (!TrackEditor.TryParseTime(ToBox.Text, out var parsed)) { Fail("TrackEdit_BadTime"); return; }
                to = parsed;
            }
            if (from >= _track.Duration || (to is { } t && (t <= from || t > _track.Duration))) { Fail("TrackEdit_BadRange"); return; }
            SetBusy(true);
            made = await _service.CropAsync(_track, from, to, _cts.Token) == null ? 0 : 1;
        }

        if (made > 0) Close((int?)made);
        else { SetBusy(false); Fail("TrackEdit_Failed"); }
    }

    private void SetBusy(bool busy)
    {
        RunButton.IsEnabled = !busy;
        CropPanel.IsEnabled = SplitPanel.IsEnabled = CropChip.IsEnabled = SplitChip.IsEnabled = !busy;
        if (busy) { ErrorText.Text = LocalizationService.Instance["TrackEdit_Working"]; ErrorText.IsVisible = true; }
    }
}
