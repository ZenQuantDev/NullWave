using System;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using NullWave.Services;
using NullWave.ViewModels;
using NullWave.Views.Dialogs;
using Serilog;

namespace NullWave.Views;

// Closing the window: hide in the tray, ask about running downloads, or really close.
public partial class MainWindow
{
    private TrayService? _tray;
    private TaskbarPlayer? _taskbarPlayer;
    private bool _closeForReal;      // everything has been asked, let the window close
    private bool _quitWhenIdle;      // hidden until the last download ends
    private bool _asking;
    private bool _updateOnClose;     // "Restart to update": the updater takes over after the close

    private void AttachTray(MainViewModel vm)
    {
        _tray = new TrayService(vm, ShowFromTray, Quit);
        _tray.IsVisible = vm.Settings.CloseToTray;
        vm.Settings.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(vm.Settings.CloseToTray)) _tray.IsVisible = vm.Settings.CloseToTray || !IsVisible;
        };
        LocalizationService.Instance.PropertyChanged += (_, _) => { if (_tray.IsVisible) _tray.IsVisible = true; };
        vm.Downloads.BecameIdle += () => Dispatcher.UIThread.Post(() => _ = CloseIfIdleAsync());
        vm.QuitRequested += Quit;
        vm.Settings.RestartToUpdateRequested += () => { _updateOnClose = true; Quit(); };
        if (TaskbarPlayer.IsAvailable) _taskbarPlayer = new TaskbarPlayer(vm, ShowFromTray, _tray.ShowMenu);
        Closed += (_, _) => { _taskbarPlayer?.Dispose(); _tray.Dispose(); };
    }

    /// <summary>Brings the window back from the tray, or to the front.</summary>
    public void ShowFromTray()
    {
        _quitWhenIdle = _updateOnClose = false;
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        if (DataContext is not MainViewModel vm) return;
        vm.Player.PlaysFinishedDownloads = true;
        if (_tray != null) _tray.IsVisible = vm.Settings.CloseToTray;
    }

    private void HideToTray()
    {
        if (_tray != null) _tray.IsVisible = true;
        Hide();
    }

    /// <summary>File > Exit and the tray's Quit: closes even when the window is set to stay in the tray.</summary>
    private void Quit()
    {
        if (DataContext is MainViewModel vm && MustAsk(vm)) _ = AskAboutDownloadsAsync(vm);
        else CloseNow();
    }

    // A paused queue does not finish by waiting, so there is nothing to ask.
    // A link that is still being looked up is saved nowhere yet: it counts as a running download.
    private static bool MustAsk(MainViewModel vm) =>
        vm.Input.IsLookingUp || vm.Downloads.IsBusy && !(vm.Downloads.QueuePaused && vm.Downloads.ActiveDownloads == 0);

    /// <returns>True when the window must stay for now.</returns>
    private bool HoldClosing(WindowClosingEventArgs e)
    {
        // Shutdown and log-off do not wait for an answer: the saved queue continues at the next start.
        if (_closeForReal || e.CloseReason is WindowCloseReason.ApplicationShutdown or WindowCloseReason.OSShutdown
            || DataContext is not MainViewModel vm) return false;

        if (vm.Settings.CloseToTray) { HideToTray(); return true; }
        if (!MustAsk(vm)) return false;
        _ = AskAboutDownloadsAsync(vm);
        return true;
    }

    private async Task AskAboutDownloadsAsync(MainViewModel vm)
    {
        if (_asking) return;
        _asking = true;
        try
        {
            await vm.Input.FinishLookupNowAsync();
            if (!IsVisible) ShowFromTray(); // a dialog needs its window
            switch (await new DownloadsRunningDialog().ShowDialog<CloseChoice>(this))
            {
                case CloseChoice.Background:
                    if (vm.Player.IsPlaying) vm.Player.PlayPauseCommand.Execute(null); // closing means quiet
                    vm.Player.PlaysFinishedDownloads = false;
                    _quitWhenIdle = true;
                    HideToTray();
                    await CloseIfIdleAsync();
                    break;
                case CloseChoice.Stop:
                    // The updater first: stopping the downloads is final, so nothing may bring the window back after it.
                    if (_updateOnClose && !vm.Settings.ApplyUpdateAfterExit()) { _updateOnClose = false; break; }
                    _updateOnClose = false;
                    Hide();
                    if (!await vm.Downloads.StopAllAsync(TimeSpan.FromSeconds(8)))
                        Log.Warning("[MainWindow] A download was still ending when the app closed");
                    CloseNow();
                    break;
                default:
                    _updateOnClose = false; // stays open
                    break;
            }
        }
        catch (Exception ex) { Log.Error(ex, "[MainWindow] Closing with running downloads failed"); }
        finally { _asking = false; }
    }

    private async Task CloseIfIdleAsync()
    {
        if (!_quitWhenIdle || DataContext is not MainViewModel vm || vm.Downloads.IsBusy) return;
        await Task.Delay(TimeSpan.FromSeconds(5)); // the last song's cover and tags are still being saved
        if (!_quitWhenIdle || vm.Downloads.IsBusy) return;
        Log.Information("[MainWindow] Downloads finished in the background, closing");
        CloseNow();
    }

    private void CloseNow()
    {
        if (_updateOnClose && DataContext is MainViewModel vm && !vm.Settings.ApplyUpdateAfterExit()) { ShowFromTray(); return; }
        _closeForReal = true;
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop) desktop.Shutdown();
        else Close();
    }
}
