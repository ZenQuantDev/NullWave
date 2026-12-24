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

    private readonly Action<Track>? _play;
    private readonly Action<Track>? _stop;
    private Track? _listening;
    private readonly List<string> _previews = [];

    public TrackEditorDialog(Track track, TrackEditService service, Action<Track>? play = null, Action<Track>? stop = null)
    {
        InitializeComponent();
        _play = play;
        _stop = stop;
        _track = track;
        _service = service;
        Heading.Text = $"{track.Title}  ·  {TrackEditor.FormatTime(track.Duration)}";
        ToBox.PlaceholderText = TrackEditor.FormatTime(track.Duration);
        Select(split: false);
        Wave.Duration = track.Duration;
        BuildRuler();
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
        Closed += (_, _) => { _cts.Cancel(); StopListening(); DeletePreviews(); };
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

        TimeSpan start = TimeSpan.Zero, end = _track.Duration;
        if (TrackEditor.TryParseTime(FromBox.Text, out var a)) start = a;
        if (TrackEditor.TryParseTime(ToBox.Text, out var z)) end = z;
        Wave.Region = _split ? null : (start, end);

        StopListening(); // the times changed: what was playing is no longer the chosen part
        ListenButton.IsVisible = _play != null && _track.FilePath != null && end > start && end <= _track.Duration;
        ListenButton.Content = string.Format(LocalizationService.Instance["TrackEdit_Listen"], TrackEditor.FormatTime(end - start));
    }

    /// <summary>Cuts the chosen part to a temporary file, the same way Create does, and plays that.</summary>
    private async void OnListen(object? sender, RoutedEventArgs e)
    {
        if (_listening != null) { ShowMarks(); return; }
        if (Wave.Region is not { } region || _track.FilePath is not { } source) return;
        ListenButton.IsEnabled = false;
        var file = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "nullwave-listen-" + Guid.NewGuid().ToString("N") + System.IO.Path.GetExtension(source));
        var ok = false;
        try { ok = await TrackEditor.RunAsync(TrackEditor.CutArgs(source, file, region.From, region.To), file, _cts.Token); }
        catch (Exception ex) { Serilog.Log.Warning(ex, "[TrackEditor] Preview could not be cut"); }
        ListenButton.IsEnabled = true;
        if (_cts.IsCancellationRequested) return;
        if (!ok) { Fail("TrackEdit_Failed"); return; }
        _previews.Add(file);
        if (Wave.Region != region) return; // the times changed while it was being cut
        // Marked as radio: not scrobbled or counted, and it ends without moving on.
        _listening = new Track { Title = _track.Title, Artist = _track.Artist, Url = file, MediaType = MediaType.Radio, AlbumArtPath = _track.AlbumArtPath };
        _play!(_listening);
        ListenButton.Content = LocalizationService.Instance["TrackEdit_ListenStop"];
    }

    /// <summary>The clip played to its end: the button goes back to "Listen".</summary>
    public void PreviewEnded(Track track)
    {
        if (_listening?.Id == track.Id) ShowMarks();
    }

    private void StopListening()
    {
        if (_listening is not { } track) return;
        _listening = null;
        _stop?.Invoke(track);
    }

    // shortcut: a file the player still holds stays in the temp folder until the system clears it.
    private void DeletePreviews()
    {
        foreach (var file in _previews)
            try { System.IO.File.Delete(file); }
            catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException) { Serilog.Log.Debug(ex, "[TrackEditor] Preview file left behind"); }
    }

    /// <summary>Five times under the waveform: start, quarters and end.</summary>
    private void BuildRuler()
    {
        for (var i = 0; i < 5; i++)
        {
            var label = new TextBlock { Text = TrackEditor.FormatTime(_track.Duration * i / 4.0), Classes = { "setting-note" } };
            label.HorizontalAlignment = i == 0 ? Avalonia.Layout.HorizontalAlignment.Left
                : i == 4 ? Avalonia.Layout.HorizontalAlignment.Right : Avalonia.Layout.HorizontalAlignment.Center;
            Grid.SetColumn(label, i);
            Ruler.Children.Add(label);
        }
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
            if (TrackEditor.PlanParts(cuts, _track.Duration) is not { } parts) { Fail("TrackEdit_BadCuts"); return; }
            SetBusy(true);
            var useTitles = _chapterPlan != null && SplitBox.Text?.Trim() == _chapterText;
            made = (await _service.SplitAsync(_track, cuts, _cts.Token, useTitles ? _chapterPlan!.Value.Titles : null)).Count;
            if (made > 0 && made < parts.Count) // stopped half way (full disk, window closed): not a success
            {
                ToastService.Instance.Show(string.Format(LocalizationService.Instance["TrackEdit_Partly"], made, parts.Count), ToastType.Warning);
                Close((int?)null);
                return;
            }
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
