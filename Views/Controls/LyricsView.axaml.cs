using System.ComponentModel;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NullWave.Services;
using NullWave.Models;
using NullWave.ViewModels;

namespace NullWave.Views.Controls;

public partial class LyricsView : UserControl
{
    private LyricsViewModel? _lyrics;

    // Attached once, and only its duration changes (zero: at once). A transition that is taken away keeps
    // holding the offset it animated to, and the list then ignores every later scroll to the top.
    private readonly VectorTransition _glide = new() { Property = ScrollViewer.OffsetProperty, Easing = new CubicEaseOut() };

    public LyricsView()
    {
        InitializeComponent();
        LinesScroll.Transitions = [_glide];
        // Scrolling by hand (wheel, touchpad or the scroll bar) pauses following. Handled events included.
        LinesScroll.AddHandler(PointerWheelChangedEvent, (_, _) => PauseFollowing(), RoutingStrategies.Tunnel, true);
        LinesScroll.AddHandler(PointerPressedEvent, (_, e) =>
        {
            if ((e.Source as Visual)?.FindAncestorOfType<ScrollBar>(includeSelf: true) != null) PauseFollowing();
        }, RoutingStrategies.Tunnel, true);
    }

    /// <summary>Only the lines, white and in the FontSize of this view: for the full-screen player. Set once, never taken back.</summary>
    public bool IsStage
    {
        get => LinesList.Classes.Contains("stage");
        set
        {
            if (!value) return;
            LinesList.Classes.Add("stage");
            TimingRow.Classes.Add("stage");
            TimingLabel.Foreground = Avalonia.Media.Brushes.White;   // on the dark picture in every theme
            BorderThickness = default;
            Rows.Children.RemoveAll([HeaderRow, SongRow, EmptyState, CreditRow]);
        }
    }

    private void PauseFollowing()
    {
        _glide.Duration = default; // the wheel and the scroll bar move at once
        if (_lyrics is { IsSynced: true }) _lyrics.IsFollowing = false;
    }

    private async void OnCopyClick(object? sender, RoutedEventArgs e)
    {
        if (_lyrics == null || TopLevel.GetTopLevel(this)?.Clipboard is not { } clipboard) return;
        try
        {
            await clipboard.SetTextAsync(_lyrics.CopyText);
            ToastService.Instance.Show(LocalizationService.Instance["Lyrics_Copied"], ToastType.Success, scope: "lyrics");
        }
        catch (System.Exception ex) { Serilog.Log.Warning(ex, "[Lyrics] Copy failed"); }
    }

    private Window? _window; // kept: once detached, the view no longer knows its window

    // Back from Settings (where LRCLIB is turned on), the main window is activated again.
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _window = TopLevel.GetTopLevel(this) as Window;
        if (_window != null) _window.Activated += OnWindowActivated;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_window != null) _window.Activated -= OnWindowActivated;
        _window = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void OnWindowActivated(object? sender, System.EventArgs e) => _lyrics?.RefreshIfNoSource();

    protected override void OnDataContextChanged(System.EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_lyrics != null) _lyrics.PropertyChanged -= OnLyricsChanged;
        _lyrics = (DataContext as MainViewModel)?.Lyrics;
        if (_lyrics != null) _lyrics.PropertyChanged += OnLyricsChanged;
    }

    // Keeps the sung line in view: scroll so it sits about a third from the top.
    private void OnLyricsChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LyricsViewModel.State))
        {
            _glide.Duration = default;
            LinesScroll.Offset = default;
            // Lyrics that arrive in the middle of a song start at its line, once the lines have their places.
            Dispatcher.UIThread.Post(() => ScrollToCurrent(animate: false), DispatcherPriority.Loaded);
        }
        if (e.PropertyName is nameof(LyricsViewModel.CurrentIndex) or nameof(LyricsViewModel.IsFollowing)) ScrollToCurrent(animate: true);
    }

    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        ScrollToCurrent(animate: false);
    }

    private void ScrollToCurrent(bool animate)
    {
        if (_lyrics is not { IsFollowing: true, IsSynced: true } lyrics) return;
        // No line yet (the intro, a seek back to it, a new song): the top, not where the list was left.
        Control? line = null;
        if (lyrics.CurrentIndex >= 0 && (line = LinesList.ContainerFromIndex(lyrics.CurrentIndex) as Control) == null) return;
        var motion = animate && EffectsTierResolver.Shared.Current != EffectsTier.Minimal;
        LinesList.Classes.Set("motion", motion);
        _glide.Duration = System.TimeSpan.FromMilliseconds(motion ? 450 : 0);
        var top = line?.TranslatePoint(default, LinesList)?.Y ?? 0;
        LinesScroll.Offset = new Vector(0, System.Math.Max(0, top - LinesScroll.Viewport.Height / 3));
    }
}
