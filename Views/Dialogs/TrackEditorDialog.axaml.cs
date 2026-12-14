using System;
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

    public TrackEditorDialog() : this(new Track(), null!) { }   // the designer

    public TrackEditorDialog(Track track, TrackEditService service)
    {
        InitializeComponent();
        _track = track;
        _service = service;
        Heading.Text = $"{track.Title}  ·  {TrackEditor.FormatTime(track.Duration)}";
        ToBox.PlaceholderText = TrackEditor.FormatTime(track.Duration);
        Select(split: false);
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
            made = (await _service.SplitAsync(_track, cuts, _cts.Token)).Count;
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
