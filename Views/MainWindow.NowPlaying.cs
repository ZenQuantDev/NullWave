using System;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using NullWave.ViewModels;
using NullWave.Views.Controls;

namespace NullWave.Views;

// The full-screen player: a page over the whole window, made when it opens and gone when it closes.
public partial class MainWindow
{
    private NowPlayingView? _nowPlaying;
    private WindowState _stateBeforeNowPlaying;
    private IInputElement? _focusBeforeNowPlaying;

    public bool IsNowPlayingOpen => _nowPlaying != null;

    private static readonly TimeSpan Fade = TimeSpan.FromMilliseconds(300);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if ((change.Property == WindowStateProperty || change.Property == IsVisibleProperty) && DataContext is MainViewModel vm)
            vm.IsWindowHidden = !IsVisible || WindowState == WindowState.Minimized;
    }

    public void OpenNowPlaying()
    {
        if (!DevMode.ShowFutureFeatures || IsNowPlayingOpen || DataContext is not MainViewModel { Player: not null, Lyrics: not null } vm) return;
        _focusBeforeNowPlaying = FocusManager?.GetFocusedElement();
        _stateBeforeNowPlaying = WindowState;
        vm.IsNowPlayingOpen = true;

        _nowPlaying = new NowPlayingView { DataContext = vm };
        _nowPlaying.CloseRequested += CloseNowPlaying;
        var page = _nowPlaying;
        var motion = EffectsTierResolver.Shared.Current != EffectsTier.Minimal;
        if (motion)
        {
            page.Opacity = 0;
            page.Transitions = [new DoubleTransition { Property = OpacityProperty, Duration = Fade, Easing = new CubicEaseOut() }];
        }
        RootPanel.Children.Insert(RootPanel.Children.IndexOf(Toasts), page);
        // Hidden: Tab and the gamepad stay on the page. With motion, only once the page covers it.
        if (!motion) MainLayer.IsVisible = false;
        else
        {
            Dispatcher.UIThread.Post(() => page.Opacity = 1, DispatcherPriority.Loaded);
            DispatcherTimer.RunOnce(() => { if (_nowPlaying == page) MainLayer.IsVisible = false; }, Fade);
        }
        WindowState = WindowState.FullScreen;
    }

    public void CloseNowPlaying()
    {
        if (_nowPlaying is not { } page || DataContext is not MainViewModel vm) return;
        _nowPlaying = null;
        page.CloseRequested -= CloseNowPlaying;
        MainLayer.IsVisible = true;
        if (page.Transitions == null) RootPanel.Children.Remove(page);
        else
        {
            page.IsHitTestVisible = page.IsEnabled = false; // it only fades out now
            page.Opacity = 0;
            DispatcherTimer.RunOnce(() => RootPanel.Children.Remove(page), Fade);
        }
        vm.IsNowPlayingOpen = false;
        // Someone may have left full screen with the system's own keys: then the window stays as they made it.
        if (WindowState == WindowState.FullScreen) WindowState = _stateBeforeNowPlaying;
        var focus = _focusBeforeNowPlaying;
        _focusBeforeNowPlaying = null;
        Dispatcher.UIThread.Post(() => focus?.Focus(), DispatcherPriority.Loaded); // it can take the focus once it is laid out again
    }

    /// <summary>The keys and gamepad buttons that make sense on the page; the others would change something behind it.</summary>
    private static bool WorksInNowPlaying(KeyAction action) => action is
        KeyAction.PlayPause or KeyAction.NextTrack or KeyAction.PreviousTrack
        or KeyAction.SeekBack or KeyAction.SeekForward or KeyAction.SeekBack30 or KeyAction.SeekForward30
        or KeyAction.VolumeUp or KeyAction.VolumeDown or KeyAction.Mute
        or KeyAction.Fullscreen or KeyAction.PerfOverlay;
}
