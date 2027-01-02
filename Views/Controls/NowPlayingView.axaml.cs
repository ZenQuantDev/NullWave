using System;
using System.ComponentModel;
using System.IO;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using NullWave.ViewModels;
using Serilog;
using SkiaSharp;

namespace NullWave.Views.Controls;

/// <summary>The full-screen player: cover, lyrics and a few controls that disappear after three seconds.
/// The main window makes a new one each time it opens and takes it away when it closes.</summary>
public partial class NowPlayingView : UserControl
{
    // The cover never takes more than 60 % of the height: 1296 pixels on a 4K screen.
    private const int MaxCoverPixels = 1300;

    private readonly IdleHider _idle = new(TimeProvider.System, TimeSpan.FromSeconds(3));
    private PlayerViewModel _player = null!; // both from the DataContext, which is set before the page is shown
    private LyricsViewModel _lyrics = null!;
    private TopLevel? _top;
    private Bitmap? _cover, _back;
    private Bitmap? _coverBefore, _backBefore; // still on screen under the new one
    private bool _motion;
    private static readonly Animation Appear = new()
    {
        Duration = TimeSpan.FromMilliseconds(450),
        Children =
        {
            new KeyFrame { Cue = new Cue(0), Setters = { new Setter(OpacityProperty, 0d) } },
            new KeyFrame { Cue = new Cue(1), Setters = { new Setter(OpacityProperty, 1d) } },
        },
    };
    private Size? _picture;     // the cover file's own size
    private int _coverLoad;
    private bool _hasLyrics, _seeking;

    public event Action? CloseRequested;

    public NowPlayingView()
    {
        InitializeComponent();
        _motion = EffectsTierResolver.Shared.Current != EffectsTier.Minimal;
        Classes.Set("motion", _motion);
        BackLayer.IsVisible = _motion;

        _idle.Changed += ShowOrHideControls;
        AddHandler(PointerMovedEvent, (_, e) => _idle.MovedTo(e.GetPosition(this)), RoutingStrategies.Tunnel, true);
        AddHandler(PointerWheelChangedEvent, (_, _) => _idle.Moved(), RoutingStrategies.Tunnel, true);
        AddHandler(PointerPressedEvent, (_, _) => { _idle.SetHeld(false); _idle.Moved(); }, RoutingStrategies.Tunnel, true);
        // Someone who goes through the controls with the keyboard or a gamepad must see where they are.
        AddHandler(GotFocusEvent, (_, e) => _idle.SetHeld(e.NavigationMethod is NavigationMethod.Tab or NavigationMethod.Directional), RoutingStrategies.Bubble, true);

        Seek.PointerPressed += (_, e) => _seeking = e.GetCurrentPoint(null).Properties.IsLeftButtonPressed;
        Seek.PointerReleased += (_, _) => EndSeek();
        Seek.PointerCaptureLost += (_, _) => EndSeek();
        Seek.Committed += (_, _) => _player.SeekTo((float)Seek.Value);
        SizeChanged += (_, _) => Arrange();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        var vm = (MainViewModel)DataContext!;
        (_player, _lyrics) = (vm.Player, vm.Lyrics);
        _player.PropertyChanged += OnPlayerChanged;
        _lyrics.PropertyChanged += OnLyricsChanged;
        _top = TopLevel.GetTopLevel(this);
        _top?.AddHandler(KeyDownEvent, OnAnyKey, RoutingStrategies.Tunnel, true); // the window uses Space and the arrows up
        _hasLyrics = _lyrics.HasLines;
        _ = LoadCoverAsync();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _player.PropertyChanged -= OnPlayerChanged;
        _lyrics.PropertyChanged -= OnLyricsChanged;
        _top?.RemoveHandler(KeyDownEvent, OnAnyKey);
        _idle.Dispose();
        _coverLoad++;
        ShowCover(null, null, null);
        ShowCover(null, null, null); // the second lets go of the one before
        DataContext = null; // the lyrics below stop listening too
    }

    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        Play.Focus();
    }

    private void OnAnyKey(object? sender, KeyEventArgs e) => _idle.Moved();
    private void OnCloseClick(object? sender, RoutedEventArgs e) => CloseRequested?.Invoke();

    private void OnVolumeWheel(object? sender, PointerWheelEventArgs e)
    {
        _player.Volume = Math.Clamp(_player.Volume + (float)(e.Delta.Y * 0.05), 0f, 1f);
        e.Handled = true;
    }

    private void EndSeek()
    {
        if (!_seeking) return;
        _seeking = false;
        _player.SeekTo((float)Seek.Value);
    }

    private void ShowOrHideControls()
    {
        var hidden = _idle.Hidden;
        Controls.Opacity = CloseButton.Opacity = hidden ? 0 : 1;
        Curtain.IsVisible = hidden;
        Seek.Animate = Volume.Animate = !hidden; // no frames for a bar that nobody sees
    }

    private void OnPlayerChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PlayerViewModel.AlbumArtPath)) _ = LoadCoverAsync();
        if (e.PropertyName == nameof(PlayerViewModel.CurrentTrackDisplay)) FadeIn(Names);
    }

    private void FadeIn(Visual what)
    {
        if (_motion) _ = Appear.RunAsync((Animatable)what);
    }

    private void OnLyricsChanged(object? sender, PropertyChangedEventArgs e)
    {
        // Between two songs the page keeps its form, so that the cover does not jump to the middle and back.
        if (e.PropertyName != nameof(LyricsViewModel.State) || _lyrics.State == LyricsPanelState.Loading) return;
        _hasLyrics = _lyrics.HasLines;
        Arrange();
        FadeIn(Words);
    }

    private void Arrange()
    {
        var window = Bounds.Size;
        if (window.Width <= 0 || window.Height <= 0) return;
        var shape = NowPlayingLayout.Shape(window, _hasLyrics);
        Body.ColumnDefinitions = new ColumnDefinitions(shape == NowPlayingShape.Wide ? "*,*" : "*");
        Body.RowDefinitions = new RowDefinitions(shape == NowPlayingShape.Tall ? "Auto,*" : "*");
        Words.IsVisible = shape != NowPlayingShape.CoverOnly;
        Grid.SetColumn(Words, shape == NowPlayingShape.Wide ? 1 : 0);
        Grid.SetRow(Words, shape == NowPlayingShape.Tall ? 1 : 0);

        var cover = NowPlayingLayout.Cover(_picture, window, shape, _top?.RenderScaling ?? 1);
        (CoverBox.Width, CoverBox.Height) = (cover.Width, cover.Height);
        SongTitle.FontSize = Math.Clamp(window.Height * 0.04, 20, 64);
        SongArtist.FontSize = SongTitle.FontSize * 0.65;
        Words.FontSize = Math.Clamp(window.Height * 0.038, 20, 60);
    }

    // Not through the shared image cache: it counts pictures, not megabytes, and one of these takes up to 7 MB.
    private async Task LoadCoverAsync()
    {
        var load = ++_coverLoad;
        var path = _player.AlbumArtPath;
        var (bitmap, back, size) = await Task.Run(() => ReadCover(path));
        if (load == _coverLoad) ShowCover(bitmap, back, size);
        else { bitmap?.Dispose(); back?.Dispose(); }
    }

    private void ShowCover(Bitmap? bitmap, Bitmap? back, Size? size)
    {
        var gone = (_coverBefore, _backBefore);
        (_coverBefore, _backBefore) = (_cover, _back);
        // With no new cover the old one must not shine through behind the placeholder.
        CoverOld.Source = bitmap == null ? null : _coverBefore;
        BackOld.Source = back == null ? null : _backBefore;
        Cover.Source = _cover = bitmap;
        Back.Source = _back = back;
        _picture = size;
        gone._coverBefore?.Dispose();
        gone._backBefore?.Dispose();
        Arrange();
        if (bitmap == null) return;
        FadeIn(Cover);
        FadeIn(Back);
    }

    // The background is a tiny copy of the cover, stretched: as soft as a blur, without the cost of one.
    private static (Bitmap?, Bitmap?, Size?) ReadCover(string? path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return default;
        try
        {
            using var file = File.OpenRead(path);
            int width, height;
            using (var data = SKData.Create(file))
            using (var codec = SKCodec.Create(data))
            {
                if (codec == null || !ImageLoad.Fits(codec)) return default;
                (width, height) = (codec.Info.Width, codec.Info.Height);
            }
            file.Position = 0;
            var cover = Bitmap.DecodeToWidth(file, Math.Min(width, MaxCoverPixels));
            file.Position = 0;
            return (cover, Bitmap.DecodeToWidth(file, 24), new Size(width, height));
        }
        catch (Exception ex)
        {
            Log.Debug("[NowPlaying] cover not readable: {Reason}", ex.Message);
            return default;
        }
    }
}
