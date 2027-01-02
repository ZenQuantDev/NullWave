using NullWave.Views.Windows;
using System;
using System.Threading.Tasks;
using System.Reflection;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using NullWave.Views;
using NullWave.Helpers;
using NullWave.Helpers.Diagnostics;
using NullWave.Helpers.Logging;
using NullWave.Services;
using Serilog;
using System.Net.Http;
using System.Net.Sockets;
using System.Linq;
using System.Runtime.InteropServices;

namespace NullWave;

public partial class App : Application
{
    /// <summary>Registers accessible names, loads the XAML and applies the saved look before the window opens.</summary>
    public override void Initialize()
    {
        NullWave.Helpers.AccessibleNames.Register();
        NullWave.Helpers.Localization.ChosenText.Register();
        AvaloniaXamlLoader.Load(this);
        
        // Removed AvaloniaLocator diagnostic block (API changed in this Avalonia version).
        // The Win32PlatformOptions log in Program.cs is sufficient to confirm the GPU path.
        
        var prefs = PreferencesService.Shared.Current;

        // Initialize localization with saved preference BEFORE ThemeService
        LocalizationService.Instance.Initialize(prefs.Language);

        ThemeService.Instance.Initialize(prefs);
        Helpers.Imaging.AppIcon.Install();
        Helpers.ScreenFit.Install();
        System.Net.NetworkInformation.NetworkChange.NetworkAddressChanged += (_, _) => // not AvailabilityChanged: a virtual adapter keeps it "available" all along
        {
            if (!System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable()) return;
            NullWave.Helpers.CircuitBreakerRegistry.ResetAll();
            NullWave.ViewModels.TrackDetailViewModel.ForgetPartialAnswers();
        };
        Helpers.Attached.PopupMotion.Install();
        var wallpaperBeforeApply = (prefs.WallpaperStyle, prefs.WallpaperPath, prefs.WallpaperSceneId, prefs.WallpaperBuiltInId);
        WallpaperService.Instance.ApplyFrom(prefs);
        if (wallpaperBeforeApply != (prefs.WallpaperStyle, prefs.WallpaperPath, prefs.WallpaperSceneId, prefs.WallpaperBuiltInId))
            PreferencesService.Shared.Save();
        RegisterAntiCrashSystem();
        
        StartupTimeline.Mark("App initialized");
    }

    private static PosixSignalRegistration[]? _signals;

    /// <summary>Logout, reboot, <c>systemctl stop</c> and Ctrl+C send SIGTERM, SIGHUP or SIGINT. Without a handler the
    /// process ends at once: no plugin shutdown, no journal flush, and settings changed in the last 2 s are lost. This
    /// closes the app the same way as the window does. If that stalls, the process still ends after 8 s.</summary>
    private static void RegisterTerminationSignals(IClassicDesktopStyleApplicationLifetime desktop)
    {
        if (OperatingSystem.IsWindows() || _signals != null) return;
        void OnSignal(PosixSignalContext context)
        {
            context.Cancel = true; // the app exits itself, after a normal shutdown
            Log.Information("[App] {Signal} received, shutting down", context.Signal);
            Avalonia.Threading.Dispatcher.UIThread.Post(() => desktop.TryShutdown());
            _ = Task.Delay(TimeSpan.FromSeconds(8)).ContinueWith(_ => Environment.Exit(128 + context.Signal switch
            {
                PosixSignal.SIGHUP => 1, PosixSignal.SIGINT => 2, _ => 15,
            }));
        }
        _signals = new[] { PosixSignal.SIGTERM, PosixSignal.SIGHUP, PosixSignal.SIGINT }
            .Select(signal => PosixSignalRegistration.Create(signal, OnSignal)).ToArray();
    }

    /// <summary>Runs once the framework is ready: registers the dropdown scroll guard, links hardware detection to the effects tier, applies motion settings and creates the main window.</summary>
    public override void OnFrameworkInitializationCompleted()
    {
        // Register ComboBox scroll guard (closes dropdowns when user scrolls outside them)
        NullWave.Helpers.Attached.ComboBoxScrollGuard.Register();
        
        // Attach hardware detection to effects tier resolver so it re-evaluates when detection completes
        _ = EffectsTierResolver.Shared.AttachDetection(NullWave.Services.SmartSorting.HardwareDetector.GetCachedInfoAsync());
        var prefs = PreferencesService.Shared;
        MotionScale.Apply(MotionScale.FromMode(prefs.Current.MotionMode));
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // FIX (What's New every launch): read + persist LastSeenVersion BEFORE
            // MainWindow (and thus MainViewModel's own PreferencesService instance)
            // is constructed, and save SYNCHRONOUSLY. Previously the debounced save
            // raced with the MainViewModel instance, which then wrote its stale
            // in-memory LastSeenVersion back to disk, re-triggering the dialog
            // on every single launch.
            var currentVersion = GetAppVersion();
            bool showWhatsNew = prefs.Current.LastSeenVersion != currentVersion;
            bool firstRun = !prefs.Current.HasCompletedOnboarding;

            if (showWhatsNew)
            {
                prefs.Current.LastSeenVersion = currentVersion;
                prefs.Save(); // synchronous write, bypasses the 2s debounce
            }

            var mainWindow = new MainWindow();
            StartupTimeline.Mark("MainWindow constructed");
            desktop.MainWindow = mainWindow;
            // Updates are written 2 s later; without this, quitting sooner lost them.
            desktop.Exit += (_, _) => prefs.Save();
            RegisterTerminationSignals(desktop);
            GamepadRouter.Attach(desktop, mainWindow);
            // Once: Opened comes again each time the window returns from the tray.
            mainWindow.OnFirstOpened(() =>
            {
                if (mainWindow.DataContext is not NullWave.ViewModels.MainViewModel vm) return;
                // LibVLC itself is left to the process exit: stopping its players here could hang the quit.
                desktop.Exit += (_, _) =>
                {
                    try { vm.SaveOnExit(); }
                    catch (Exception ex) { Log.Warning(ex, "[App] Could not save playback state at exit"); }
                };
                var media = MediaControlsService.Start(vm.Player, mainWindow.TryGetPlatformHandle()?.Handle ?? 0);
                desktop.Exit += (_, _) => media.Dispose();
                var taskbar = TaskbarProgress.Start(vm.Downloads, mainWindow.TryGetPlatformHandle()?.Handle ?? 0);
                desktop.Exit += (_, _) => taskbar?.Dispose();
                var thumbs = ThumbnailButtons.Start(vm.Player, mainWindow, mainWindow.TryGetPlatformHandle()?.Handle ?? 0);
                desktop.Exit += (_, _) => thumbs?.Dispose();
            });
            NullWave.Services.DevControl.DevControlHost.Attach(desktop, mainWindow,
                NullWave.Services.DevControl.DevStartupFlags.Parse(desktop.Args ?? []));

            // Opened through a nullwave:// link: same route as pasting it. Never joins or imports by itself.
            void OpenLink(string link)
            {
                if (mainWindow.DataContext is not NullWave.ViewModels.MainViewModel vm) return;
                vm.Input.InputUrl = link;
                vm.Input.AddTrack();
            }
            if (desktop.Args is [var link] && UriSchemeRegistrar.IsLink(link))
                mainWindow.OnFirstOpened(() => OpenLink(link));

            // A second launch shows this window (it may be hidden in the tray) or hands over its link.
            var listening = new System.Threading.CancellationTokenSource();
            desktop.Exit += (_, _) => listening.Cancel();
            _ = Task.Run(() => SingleInstancePipe.ListenAsync(NullWavePaths.DataDir, message => Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                mainWindow.ShowFromTray();
                if (UriSchemeRegistrar.IsLink(message)) OpenLink(message);
            }), listening.Token));

            // "What's New" screen: shown as an owned modal dialog AFTER the main window
            // is visible. An ownerless window shown at startup breaks activation/z-order,
            // misbehaves with Win+D / Alt+Tab, and glitches MainWindow during drags.
            if (showWhatsNew && !firstRun) // a new user gets the setup window, not both on top of each other
            {
                mainWindow.OnFirstOpened(() =>
                {
                    var whatsNew = new WhatsNewWindow(currentVersion);
                    _ = whatsNew.ShowDialog(mainWindow);
                });
            }
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static string GetAppVersion()
    {
        var info = typeof(App).Assembly
            .GetCustomAttribute<System.Reflection.AssemblyInformationalVersionAttribute>()?
            .InformationalVersion;
        if (!string.IsNullOrWhiteSpace(info))
        {
            var plus = info.IndexOf('+');
            if (plus > 0) info = info[..plus];
            return info;
        }
        return typeof(App).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";
    }

    /// <summary>
    /// Three nets for errors nobody caught: on the UI thread the app shows a message and keeps running; in a background task
    /// the error is logged; anywhere else the app has to end, so a crash report is written to the desktop first.
    /// </summary>
    private void RegisterAntiCrashSystem()
    {
        Avalonia.Threading.Dispatcher.UIThread.UnhandledException += (sender, e) =>
        {
            ErrorReporter.Report(e.Exception, LocalizationService.Instance["Error_KeptRunning"], "ui");
            e.Handled = true;
        };
        TaskScheduler.UnobservedTaskException += (sender, e) =>
        {
            var exception = e.Exception.InnerException ?? e.Exception;

            if (exception is TaskCanceledException ||
                exception is OperationCanceledException ||
                exception is HttpRequestException ||
                exception is SocketException ||
                exception is TimeoutException)
            {
                e.SetObserved();
                Log.Warning(exception, "Anti-Crash: Swallowed a benign network/cancellation async task exception.");
                NullActionLogger.Error("Global_AsyncEngine", exception, "Background network/cancellation exception intercepted and suppressed.");
            }
            else
            {
                Log.Fatal(exception, "Anti-Crash: CRITICAL unobserved async task exception. App state may be corrupted.");
                NullActionLogger.Error("Global_CriticalCore", exception, "Fatal background async loop exception intercepted. Allowing crash.");
            }
        };

        // UI tests start many copies of the app without a lifetime: each would add a handler and write its own report.
        if (ApplicationLifetime == null) return;
        AppDomain.CurrentDomain.UnhandledException += (sender, e) =>
        {
            if (e.ExceptionObject is Exception exception)
            {
                Log.Fatal(exception, "Anti-Crash: Critical unhandled domain exception. IsTerminating: {IsTerminating}", e.IsTerminating);
                NullActionLogger.Error("Global_CriticalCore", exception, $"Fatal application boundary crash intercepted. IsTerminating={e.IsTerminating}");

                // Generate user-friendly crash report before the app dies
                if (e.IsTerminating)
                {
                    CrashHandler.HandleFatalCrash(exception);
                    Log.Information("NullWave is shutting down due to a fatal environment failure. Emergency cleanup executed.");
                }
            }
        };
    }
}