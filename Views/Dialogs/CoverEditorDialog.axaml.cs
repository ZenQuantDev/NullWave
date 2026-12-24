using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform;
using Avalonia.Threading;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using Serilog;
using SkiaSharp;
using Bitmap = Avalonia.Media.Imaging.Bitmap;

namespace NullWave.Views.Dialogs;

/// <summary>The cover editor. Result: true when a new cover was saved.</summary>
public partial class CoverEditorDialog : Window
{
    private const int PreviewSide = 900;
    private static readonly int[] Sizes = [0, 1200, 800, 600, 300];
    private static readonly string[] Formats = ["jpeg", "png", "webp"];

    private readonly Track _track;
    private readonly LibraryService _library;
    private SKBitmap? _source;   // the untouched picture, and a smaller copy to draw on screen
    private SKBitmap? _small;
    private CoverEdit _start = new();
    private EditHistory<CoverEdit> _history = new(new CoverEdit());
    private bool _showing;       // the controls are being filled in, not used
    private bool _comparing;
    private bool _saving, _saved;
    private int _measure;
    private readonly DispatcherTimer _measureTimer = new() { Interval = TimeSpan.FromMilliseconds(250) };

    public CoverEditorDialog() : this(new Track(), null!) { }   // the designer

    public CoverEditorDialog(Track track, LibraryService library)
    {
        InitializeComponent();
        _track = track;
        _library = library;
        var loc = LocalizationService.Instance;
        Title = $"{loc["CoverEdit_Title"]}  ·  {track.Title}";
        SizeBox.ItemsSource = Sizes.Select(s => s == 0 ? loc["CoverEdit_KeepSize"] : $"{s} px").ToList();
        FormatBox.ItemsSource = new[] { "JPEG", "PNG", "WebP" };
        Tools.IsEnabled = SaveButton.IsEnabled = false;

        StraightenSlider.ValueChanged += (_, _) => Apply(e => e with { Straighten = Math.Round(StraightenSlider.Value * 2) / 2 }, "straighten");
        QualitySlider.ValueChanged += (_, _) => Apply(e => e with { Quality = (int)Math.Round(QualitySlider.Value) }, "quality");
        SizeBox.SelectionChanged += (_, _) => { if (SizeBox.SelectedIndex >= 0) Apply(e => e with { MaxSide = Sizes[SizeBox.SelectedIndex] }); };
        FormatBox.SelectionChanged += (_, _) => { if (FormatBox.SelectedIndex >= 0) Apply(e => e with { Format = Formats[FormatBox.SelectedIndex] }); };
        foreach (var slider in new[] { StraightenSlider, QualitySlider })
        {
            slider.AddHandler(PointerCaptureLostEvent, (_, _) => _history.EndGroup(), handledEventsToo: true);
            slider.LostFocus += (_, _) => _history.EndGroup();
        }
        Picture.Changed += (crop, dragging) =>
        {
            _history.Change(_history.Current with { Crop = crop }, "crop");
            if (!dragging) _history.EndGroup();
            ShowState(redraw: false);
        };
        // Held down: show the picture as it was. Handled events too, the button marks presses as handled.
        CompareButton.AddHandler(PointerPressedEvent, (_, _) => Compare(true), handledEventsToo: true);
        CompareButton.AddHandler(PointerReleasedEvent, (_, _) => Compare(false), handledEventsToo: true);
        CompareButton.AddHandler(KeyDownEvent, (_, e) => { if (e.Key is Key.Space or Key.Enter) Compare(true); }, handledEventsToo: true);
        CompareButton.AddHandler(KeyUpEvent, (_, e) => { if (e.Key is Key.Space or Key.Enter) Compare(false); }, handledEventsToo: true);
        // Let go somewhere else (Tab, Alt+Tab): the button does not hear of it.
        CompareButton.LostFocus += (_, _) => Compare(false);
        Deactivated += (_, _) => Compare(false);
        _measureTimer.Tick += async (_, _) => { _measureTimer.Stop(); await MeasureAsync(); };

        Opened += async (_, _) => await LoadAsync();
        KeyDown += OnKeys;
        // The title bar's close button too: not while a save is running.
        Closing += (_, e) => e.Cancel = _saving && !_saved;
        Closed += (_, _) => { _measureTimer.Stop(); _measure++; };
    }

    private async Task LoadAsync()
    {
        try
        {
            var (source, edit, small) = await Task.Run(() =>
            {
                var (path, saved) = _library.LoadCoverEdit(_track);
                var full = path == null ? null : ImageLoad.Upright(path);
                return (full, saved, full == null ? null : Shrink(full, PreviewSide));
            });
            if (source == null) { Fail(LocalizationService.Instance["CoverEdit_NoPicture"]); return; }
            _source = source;
            _small = small;
            _start = edit;
            _history = new EditHistory<CoverEdit>(edit);
            Tools.IsEnabled = SaveButton.IsEnabled = true;
            SetShape(null);
            ShowState();
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[CoverEditor] Could not open the cover of {Title}", _track.Title);
            Fail(string.Format(LocalizationService.Instance["Cover_Failed"], ex.Message));
        }
    }

    private static SKBitmap Shrink(SKBitmap picture, int side)
    {
        var scale = (double)side / Math.Max(picture.Width, picture.Height);
        return scale >= 1 ? picture
            : picture.Resize(new SKImageInfo(Math.Max(1, (int)(picture.Width * scale)), Math.Max(1, (int)(picture.Height * scale))),
                new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear)) ?? picture;
    }

    private void Apply(Func<CoverEdit, CoverEdit> change, string? group = null)
    {
        if (_showing || _source == null) return;
        var before = _history.Current;
        var next = change(before);
        if (next == before) return;
        _history.Change(next, group);
        // Size, format and quality do not change what is drawn.
        ShowState(redraw: next with { MaxSide = before.MaxSide, Format = before.Format, Quality = before.Quality } != before);
    }

    /// <summary>Puts the current edit into the controls and the picture.</summary>
    private void ShowState(bool redraw = true)
    {
        var edit = _history.Current;
        var loc = LocalizationService.Instance;
        _showing = true;
        StraightenSlider.Value = edit.Straighten;
        QualitySlider.Value = edit.Quality;
        SizeBox.SelectedIndex = Array.IndexOf(Sizes, edit.MaxSide);
        FormatBox.SelectedIndex = Array.IndexOf(Formats, edit.Format);
        _showing = false;

        StraightenLabel.Text = string.Format(loc["CoverEdit_StraightenValue"], edit.Straighten.ToString("0.#"));
        QualityLabel.Text = string.Format(loc["CoverEdit_QualityValue"], edit.Quality);
        QualitySlider.IsEnabled = edit.Format != "png";
        UndoButton.IsEnabled = _history.CanUndo;
        RedoButton.IsEnabled = _history.CanRedo;
        if (!_comparing) Picture.Crop = edit.Crop;
        if (redraw) Redraw();
        _measureTimer.Stop();
        _measureTimer.Start();
    }

    private void Redraw()
    {
        if (_small == null) return;
        var edit = _comparing ? new CoverEdit() : _history.Current;
        using var oriented = edit.Orient(_small);
        Picture.ShowCrop = !_comparing;
        Picture.Crop = edit.Crop;
        var old = Picture.Picture;
        Picture.Picture = ToAvalonia(oriented);
        old?.Dispose();
    }

    private static Bitmap ToAvalonia(SKBitmap picture)
    {
        var format = picture.ColorType == SKColorType.Rgba8888 ? PixelFormat.Rgba8888 : PixelFormat.Bgra8888;
        return new Bitmap(format, AlphaFormat.Premul, picture.GetPixels(), new PixelSize(picture.Width, picture.Height),
            new Vector(96, 96), picture.RowBytes);
    }

    /// <summary>The size of the file that Save would write, worked out in the background.</summary>
    private async Task MeasureAsync()
    {
        if (_source is not { } source) return;
        var edit = _history.Current;
        var run = ++_measure;
        try
        {
            var (w, h, bytes) = await Task.Run(() =>
            {
                using var result = edit.Render(source);
                return (result.Width, result.Height, edit.Encode(result).LongLength);
            });
            if (run == _measure)
                ResultText.Text = string.Format(LocalizationService.Instance["CoverEdit_Result"], w, h, Math.Max(1, bytes / 1024));
        }
        catch (Exception ex) { Log.Debug(ex, "[CoverEditor] Could not work out the result size"); }
    }

    private void Compare(bool on)
    {
        if (_comparing == on) return;
        _comparing = on;
        Redraw();
    }

    private void OnRemoveBorders(object? sender, RoutedEventArgs e)
    {
        if (_source == null) return;
        var edit = _history.Current;
        using var oriented = edit.Orient(_source);
        var found = CoverEdit.FindBorders(oriented, (int)ToleranceSlider.Value);
        if (found == CropRect.Full) { Fail(LocalizationService.Instance["CoverEdit_NoBorders"]); return; }
        ErrorText.IsVisible = false;
        SetShape(null);
        Apply(x => x with { Crop = found });
    }

    private void OnFree(object? sender, RoutedEventArgs e) => SetShape(null);
    private void OnSquare(object? sender, RoutedEventArgs e) => SetShape(1);
    private void OnOriginalShape(object? sender, RoutedEventArgs e)
    {
        if (_source != null) SetShape((double)Oriented().Width / Oriented().Height);
    }

    private (int Width, int Height) Oriented() => _history.Current.Turns % 2 == 0
        ? (_source!.Width, _source.Height) : (_source!.Height, _source.Width);

    private double? _shape; // width/height in pixels of the fixed shape; null = free

    private void SetShape(double? shape)
    {
        _shape = shape;
        FreeChip.Classes.Set("active", shape == null);
        SquareChip.Classes.Set("active", shape == 1);
        OriginalChip.Classes.Set("active", shape != null && shape != 1);
        if (_source == null) return;
        var (w, h) = Oriented();
        Picture.Ratio = shape * h / w;
        if (shape is { } s) Apply(e => e with { Crop = CropRect.Centred(w, h, s) });
    }

    private void Turn(Func<CoverEdit, CoverEdit> turn)
    {
        Apply(turn);
        if (_shape != 1) { SetShape(null); return; } // a turned crop keeps its place; another fixed shape would no longer describe it
        var (w, h) = Oriented();
        Picture.Ratio = (double)h / w;
    }

    private void OnTurnLeft(object? sender, RoutedEventArgs e) => Turn(x => x.TurnLeft());
    private void OnTurnRight(object? sender, RoutedEventArgs e) => Turn(x => x.TurnRight());
    private void OnMirrorH(object? sender, RoutedEventArgs e) => Apply(x => x.MirrorHorizontal());
    private void OnMirrorV(object? sender, RoutedEventArgs e) => Apply(x => x.MirrorVertical());

    private void OnUndo(object? sender, RoutedEventArgs e) { if (_history.Undo()) { SetShape(null); ShowState(); } }
    private void OnRedo(object? sender, RoutedEventArgs e) { if (_history.Redo()) { SetShape(null); ShowState(); } }
    private void OnReset(object? sender, RoutedEventArgs e)
    {
        SetShape(null);
        Apply(_ => new CoverEdit());
    }

    private void OnKeys(object? sender, KeyEventArgs e)
    {
        if (_saving) return; // the save is running: the window closes itself when it is done
        if (e.Key == Key.Escape) Close((bool?)false);
        else if (e.KeyModifiers.HasFlag(KeyModifiers.Control) && e.Key == Key.Z)
        {
            if (e.KeyModifiers.HasFlag(KeyModifiers.Shift)) OnRedo(null, e); else OnUndo(null, e);
        }
        else if (e.KeyModifiers.HasFlag(KeyModifiers.Control) && e.Key == Key.Y) OnRedo(null, e);
    }

    private void Fail(string message)
    {
        ErrorText.Text = message;
        ErrorText.IsVisible = true;
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => Close((bool?)false);

    private async void OnSave(object? sender, RoutedEventArgs e)
    {
        var edit = _history.Current;
        if (edit == _start) { Close((bool?)false); return; } // nothing was changed
        ErrorText.IsVisible = false;
        Tools.IsEnabled = SaveButton.IsEnabled = CancelButton.IsEnabled = false;
        _saving = true;
        try
        {
            await Task.Run(() => _library.SaveCoverEdit(_track, edit));
            _saved = true;
            Close((bool?)true);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[CoverEditor] Could not save the cover of {Title}", _track.Title);
            Fail(string.Format(LocalizationService.Instance["Cover_Failed"], ex.Message));
            Tools.IsEnabled = SaveButton.IsEnabled = CancelButton.IsEnabled = true;
            _saving = false;
        }
    }
}
