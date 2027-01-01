using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using NullWave.Models;
using NullWave.Services;

namespace NullWave.Views.Dialogs;

/// <summary>Songs or their covers in another format. Result: the message to show, or null when nothing was made.</summary>
public partial class ConvertDialog : Window
{
    private static readonly int[] Sizes = [0, 1200, 800, 600, 300];
    private static readonly string[] CoverFormats = ["jpeg", "png", "webp"];

    private readonly List<Track> _songs, _covers;
    private readonly LibraryService _library;
    private CancellationTokenSource? _running;

    public ConvertDialog() : this([], null!) { }   // the designer

    public ConvertDialog(IReadOnlyList<Track> tracks, LibraryService library)
    {
        InitializeComponent();
        _library = library;
        _songs = tracks.Where(TrackEditService.CanEdit).ToList();
        _covers = tracks.Where(t => File.Exists(t.AlbumArtPath)).ToList();
        var loc = LocalizationService.Instance;
        FormatBox.ItemsSource = new[] { "MP3", "M4A (AAC)", "OGG Vorbis", "Opus", "FLAC" }; // the order of TrackConverter.Formats
        QualityBox.ItemsSource = new[] { loc["Convert_Best"], loc["Convert_Good"], loc["Convert_Small"] };
        CoverFormatBox.ItemsSource = new[] { "JPEG", "PNG", "WebP" };
        CoverSizeBox.ItemsSource = Sizes.Select(s => s == 0 ? loc["CoverEdit_KeepSize"] : $"{s} px").ToList();
        FormatBox.SelectionChanged += (_, _) => ShowNote();
        FormatBox.SelectedIndex = QualityBox.SelectedIndex = CoverFormatBox.SelectedIndex = 0;
        CoverSizeBox.SelectedIndex = 1;
        Modes.IsVisible = _songs.Count > 0 && _covers.Count > 0;
        Select(covers: _songs.Count == 0);
        Closed += (_, _) => _running?.Cancel();
    }

    private bool Covers => CoversPanel.IsVisible;
    private string Format => TrackConverter.Formats[Math.Max(0, FormatBox.SelectedIndex)];

    private void Select(bool covers)
    {
        SongsPanel.IsVisible = !covers;
        CoversPanel.IsVisible = covers;
        SongsChip.Classes.Set("active", !covers);
        CoversChip.Classes.Set("active", covers);
        ErrorText.IsVisible = false;
        ShowNote();
    }

    /// <summary>What the chosen format does to these songs, said before it happens.</summary>
    private void ShowNote()
    {
        var loc = LocalizationService.Instance;
        var todo = _songs.Where(t => !TrackConverter.IsAlready(t.FilePath, Format)).ToList();
        var count = Covers ? _covers.Count : todo.Count;
        Heading.Text = count == 1 ? (Covers ? _covers[0] : todo[0]).Title : string.Format(loc[Covers ? "Convert_CountCovers" : "Convert_Count"], count);
        QualityPanel.IsVisible = Format != "flac";
        var lossy = todo.Any(t => !TrackConverter.IsLossless(t.FilePath));
        var note = !lossy ? "" : loc[Format == "flac" ? "Convert_NoGain" : "Convert_Loses"] + " ";
        var already = _songs.Count - todo.Count;
        LossNote.Text = (already > 0 ? string.Format(loc["Convert_Already"], already) + " " : "") + note + loc["Convert_Note"];
        RunButton.IsEnabled = count > 0 && _running == null;
    }

    private void OnSongs(object? sender, RoutedEventArgs e) => Select(covers: false);
    private void OnCovers(object? sender, RoutedEventArgs e) => Select(covers: true);

    private async void OnBrowse(object? sender, RoutedEventArgs e)
    {
        var picked = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = LocalizationService.Instance["Phone_Folder"] });
        if (picked.Count > 0 && picked[0].TryGetLocalPath() is { } dir) FolderBox.Text = dir;
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(null); // Closed stops a running conversion

    private async void OnRun(object? sender, RoutedEventArgs e)
    {
        var loc = LocalizationService.Instance;
        using var cts = _running = new CancellationTokenSource();
        Modes.IsEnabled = SongsPanel.IsEnabled = CoversPanel.IsEnabled = RunButton.IsEnabled = false;
        ErrorText.IsVisible = false;
        Bar.IsVisible = true;
        try
        {
            if (Covers)
            {
                Bar.IsIndeterminate = true;
                var (format, size) = (CoverFormats[CoverFormatBox.SelectedIndex], Sizes[CoverSizeBox.SelectedIndex]);
                var changed = await Task.Run(() => _library.ConvertCovers(_covers, format, size, Helpers.CoverEdit.DefaultQuality));
                Close(string.Format(loc["Convert_CoversDone"], changed));
                return;
            }
            var folder = string.IsNullOrWhiteSpace(FolderBox.Text) ? null : FolderBox.Text.Trim();
            var options = new ConvertOptions(Format, (ConvertQuality)QualityBox.SelectedIndex, folder, UseBox.IsChecked == true);
            Bar.Maximum = _songs.Count(t => !TrackConverter.IsAlready(t.FilePath, Format));
            var r = await new TrackConverter(_library).ConvertAsync(_songs, options, new Progress<int>(n => Bar.Value = Math.Max(Bar.Value, n)), cts.Token);
            if (r.Made > 0 && !cts.IsCancellationRequested)
                Close(string.Format(loc["Convert_Done"], r.Made) + (r.Failed > 0 ? " " + string.Format(loc["Convert_SomeFailed"], r.Failed) : ""));
            else Fail(loc["Convert_Failed"]);
        }
        catch (Exception ex)
        {
            Serilog.Log.Warning(ex, "[Convert] Could not start");
            Fail(ex.Message);
        }
        finally
        {
            _running = null;
            Bar.IsVisible = false;
            Modes.IsEnabled = SongsPanel.IsEnabled = CoversPanel.IsEnabled = RunButton.IsEnabled = true;
        }
    }

    private void Fail(string text)
    {
        ErrorText.Text = text;
        ErrorText.IsVisible = true;
    }
}
