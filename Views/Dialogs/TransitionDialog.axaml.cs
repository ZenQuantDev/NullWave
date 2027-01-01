using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using NullWave.Views.Controls;
using Serilog;

namespace NullWave.Views.Dialogs;

/// <summary>Sets how one song goes into the next one. Saves by itself; the result is true when something changed.</summary>
public partial class TransitionDialog : Window
{
    private const double ViewSeconds = 60, PeaksPerSecond = 20;
    private const int MaxPeaks = 200_000;

    private readonly Track _from, _to;
    private readonly TransitionService _service;
    private readonly Action<Track>? _play, _stop;
    private readonly CancellationTokenSource _cts = new();
    private readonly List<string> _previews = [];
    private IReadOnlyList<float>? _fromPeaks, _toPeaks;
    private Track? _listening;

    public TransitionDialog() : this(new Track(), new Track(), null!) { } // the designer

    public TransitionDialog(Track from, Track to, TransitionService service, double fadeSeconds = 3, Action<Track>? play = null, Action<Track>? stop = null)
    {
        InitializeComponent();
        (_from, _to, _service, _play, _stop) = (from, to, service, play, stop);

        var saved = service?.Find(from, to);
        var t = saved ?? TransitionService.Limit(new(from.Duration, TimeSpan.Zero, TimeSpan.FromSeconds(fadeSeconds)), from.Duration, to.Duration);
        OldText.IsVisible = service?.IsOutdated(from, to) == true;
        ResetButton.IsVisible = saved != null || OldText.IsVisible;
        ListenButton.IsVisible = play != null;

        var loc = LocalizationService.Instance;
        EndLabel.Text = string.Format(loc["Transition_End"], from.Title);
        StartLabel.Text = string.Format(loc["Transition_Start"], to.Title);

        EndBox.Text = Time(t.FromEnd);
        StartBox.Text = Time(t.ToStart);
        FadeSlider.Minimum = TransitionService.MinFadeSeconds;
        FadeSlider.Maximum = TransitionService.Limit(t with { Fade = TimeSpan.FromSeconds(TransitionService.MaxFadeSeconds) }, from.Duration, to.Duration).Fade.TotalSeconds;
        FadeSlider.Value = t.Fade.TotalSeconds;
        WholeBox.IsChecked = (from.Duration - t.FromEnd).TotalSeconds > ViewSeconds || t.ToStart.TotalSeconds > ViewSeconds;

        EndWave.Picked += (time, _) => EndBox.Text = Time(View(end: true).From + time);
        StartWave.Picked += (time, _) => StartBox.Text = Time(View(end: false).From + time);
        // A changed value: what is playing is another transition.
        void Edited() { StopListening(); ShowMarks(); }
        EndBox.TextChanged += (_, _) => Edited();
        StartBox.TextChanged += (_, _) => Edited();
        FadeSlider.ValueChanged += (_, _) => Edited();
        WholeBox.IsCheckedChanged += (_, _) => ShowMarks();
        ShowMarks();

        Opened += async (_, _) => await LoadAsync();
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(false); };
        Closed += (_, _) => { _cts.Cancel(); StopListening(); DeletePreviews(); };
    }

    // The dialog works without the pictures (no ffmpeg).
    private async Task LoadAsync()
    {
        try
        {
            var (a, b) = (PeaksOf(_from), PeaksOf(_to));
            (_fromPeaks, _toPeaks) = (await a, await b);
            ShowMarks();
        }
        catch (Exception ex) { Log.Warning(ex, "[Transition] The waveforms could not be read"); }
    }

    private Task<float[]?> PeaksOf(Track track) =>
        Waveform.ComputeAsync(track.FilePath ?? "", (int)Math.Clamp(track.Duration.TotalSeconds * PeaksPerSecond, 1000, MaxPeaks), _cts.Token);

    /// <summary>The part of a song its picture shows: the last or first minute, or all of it.</summary>
    private (TimeSpan From, TimeSpan To) View(bool end)
    {
        var length = (end ? _from : _to).Duration;
        var part = TimeSpan.FromSeconds(ViewSeconds);
        if (WholeBox.IsChecked == true || length <= part) return (TimeSpan.Zero, length);
        return end ? (length - part, length) : (TimeSpan.Zero, part);
    }

    private void ShowMarks()
    {
        ErrorText.IsVisible = false;
        FadeText.Text = string.Format(LocalizationService.Instance["Transition_Seconds"], FadeSlider.Value);
        var fade = TimeSpan.FromSeconds(FadeSlider.Value);
        var end = TryTime(EndBox.Text, out var e) ? e : (TimeSpan?)null;
        var start = TryTime(StartBox.Text, out var s) ? s : (TimeSpan?)null;
        Draw(EndWave, EndFrom, EndTo, _fromPeaks, _from.Duration, View(end: true), end is { } z ? (z - fade, z) : null, end is { } to ? (TimeSpan.Zero, to) : null);
        Draw(StartWave, StartFrom, StartTo, _toPeaks, _to.Duration, View(end: false), start is { } a ? (a, a + fade) : null, start is { } from ? (from, _to.Duration) : null);
    }

    private static void Draw(WaveformPicker wave, TextBlock left, TextBlock right, IReadOnlyList<float>? peaks, TimeSpan length,
        (TimeSpan From, TimeSpan To) view, (TimeSpan From, TimeSpan To)? overlap, (TimeSpan From, TimeSpan To)? heard)
    {
        (left.Text, right.Text) = (DurationFormatter.Format(view.From), DurationFormatter.Format(view.To));
        wave.Duration = view.To - view.From;
        wave.Peaks = Part(peaks, length, view);
        wave.Region = heard is { } h ? (h.From - view.From, h.To - view.From) : null;
        var marks = new List<TimeSpan>();
        if (overlap is { } o)
            foreach (var m in new[] { o.From, o.To })
                if (m >= view.From && m <= view.To) marks.Add(m - view.From);
        wave.Marks = marks;
    }

    private static IReadOnlyList<float>? Part(IReadOnlyList<float>? peaks, TimeSpan length, (TimeSpan From, TimeSpan To) view)
    {
        if (peaks is not float[] all || length <= TimeSpan.Zero) return peaks;
        var first = Math.Clamp((int)(view.From / length * all.Length), 0, all.Length);
        var last = Math.Clamp((int)Math.Ceiling(view.To / length * all.Length), first, all.Length);
        return new ArraySegment<float>(all, first, last - first);
    }

    /// <summary>"3:24.5"; tenths, because the ear hears them here. Cut, not rounded, so the end is never past the song.</summary>
    internal static string Time(TimeSpan t)
    {
        var tenths = (long)(t.TotalMilliseconds / 100) % 10;
        return DurationFormatter.Format(t) + (tenths > 0 ? "." + tenths : "");
    }

    internal static bool TryTime(string? text, out TimeSpan time) => TrackEditor.TryParseTime(text?.Replace(',', '.'), out time);

    /// <summary>What is entered, or null with the reason shown.</summary>
    private Transition? Entered()
    {
        string? problem = null;
        if (!TryTime(EndBox.Text, out var end) | !TryTime(StartBox.Text, out var start)) problem = "TrackEdit_BadTime";
        else if (end > _from.Duration || start >= _to.Duration) problem = "Transition_BadRange";
        if (problem == null) return TransitionService.Limit(new(end, start, TimeSpan.FromSeconds(FadeSlider.Value)), _from.Duration, _to.Duration);
        Fail(problem);
        return null;
    }

    private void Fail(string key)
    {
        ErrorText.Text = LocalizationService.Instance[key];
        ErrorText.IsVisible = true;
    }

    private async void OnListen(object? sender, RoutedEventArgs e)
    {
        if (_listening != null) { StopListening(); return; }
        if (Entered() is not { } t) return;
        ListenButton.IsEnabled = false;
        string? file = null;
        try { file = await TransitionPreview.MakeAsync(_from.FilePath!, _to.FilePath!, t, _cts.Token); }
        catch (Exception ex) { Log.Warning(ex, "[Transition] The preview could not be made"); }
        ListenButton.IsEnabled = true;
        if (file != null) _previews.Add(file);
        if (_cts.IsCancellationRequested) { DeletePreviews(); return; } // closed while it was made
        if (file == null) { Fail("TrackEdit_Failed"); return; }
        if (Entered() != t) return; // changed while it was made
        _listening = new Track { Title = _to.Title, Artist = _to.Artist, FilePath = file, Source = _to.Source, AlbumArtPath = _to.AlbumArtPath,
            Duration = t.Fade + TimeSpan.FromSeconds(2 * TransitionPreview.AroundSeconds) };
        _play!(_listening);
        ListenButton.Content = LocalizationService.Instance["TrackEdit_ListenStop"];
    }

    /// <summary>The preview played to its end: the button goes back to "Listen".</summary>
    public void PreviewEnded(Track track) { if (_listening?.Id == track.Id) StopListening(); }

    private void StopListening()
    {
        if (_listening is not { } track) return;
        _listening = null;
        ListenButton.Content = LocalizationService.Instance["Transition_Listen"];
        _stop?.Invoke(track);
    }

    // shortcut: a file the player still holds stays in the temp folder until the system clears it.
    private void DeletePreviews()
    {
        foreach (var file in _previews)
            try { File.Delete(file); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log.Debug(ex, "[Transition] Preview file left behind"); }
    }

    private void OnSave(object? sender, RoutedEventArgs e)
    {
        if (Entered() is not { } t) return;
        _service.Save(_from, _to, t);
        Close(true);
    }

    private void OnReset(object? sender, RoutedEventArgs e)
    {
        _service.Remove(_from, _to);
        Close(true);
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(false);
}
