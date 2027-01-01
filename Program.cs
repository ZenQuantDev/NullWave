using System;
using System.IO;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Win32;
using NullWave.Views;
using NullWave.Helpers;
using NullWave.Helpers.Diagnostics;
using NullWave.Helpers.Logging;
using NullWave.Services;
using Serilog;
using Velopack;

namespace NullWave;

class Program
{
    private static FileStream? _singleInstanceLock;

    [STAThread]
    public static void Main(string[] args)
    {
        StartupTimeline.Mark("Main entered");
        args = UriSchemeRegistrar.SanitizeArgs(args);

        // Hidden child mode for store plugins: before Velopack, logging, the instance lock and any window.
        // After SanitizeArgs, so a nullwave: link cannot reach it.
        if (args is [NullWave.Services.Plugins.Store.PluginHostProcess.Switch, var pluginDir])
        {
            Environment.ExitCode = NullWave.Services.Plugins.Store.PluginHostProcess.RunAsync(pluginDir).GetAwaiter().GetResult();
            return;
        }

        // --home <dir> must win before anything resolves a path (NullWavePaths reads NULLWAVE_HOME on each access).
        if (NullWave.Services.DevControl.DevStartupFlags.Parse(args).Home is { Length: > 0 } home)
            Environment.SetEnvironmentVariable("NULLWAVE_HOME", Path.GetFullPath(home));
        else if (Environment.GetEnvironmentVariable("NULLWAVE_HOME") is { } relative && !string.IsNullOrWhiteSpace(relative))
            Environment.SetEnvironmentVariable("NULLWAVE_HOME", Path.GetFullPath(relative));

        // Windows looks for a program named without a folder (yt-dlp, ffmpeg, explorer) in the current folder first, and so does
        // yt-dlp. Started from a downloads folder, NullWave would run an ffmpeg.exe that someone else put there.
        if (OperatingSystem.IsWindows()) Environment.CurrentDirectory = Environment.SystemDirectory;

        // Install/update/uninstall hooks only: a dev or portable run never touches the registry.
        // The registrar does nothing off Windows.
        var velopack = VelopackApp.Build();
        if (OperatingSystem.IsWindows())
        {
            velopack.OnAfterInstallFastCallback(_ => UriSchemeRegistrar.RegisterWindows())
                    .OnAfterUpdateFastCallback(_ => UriSchemeRegistrar.RegisterWindows())
                    .OnBeforeUninstallFastCallback(_ => UriSchemeRegistrar.UnregisterWindows());
        }
        velopack.Run();
        UriSchemeRegistrar.RegisterLinuxIfAppImage();

        NullWavePaths.EnsureDirectories();

        // Restrict data directory permissions on Linux (owner-only access)
        if (OperatingSystem.IsLinux())
        {
            try
            {
                File.SetUnixFileMode(NullWavePaths.DataDir,
                    UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
                Log.Debug("[Program] Set restrictive permissions on data directory");
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "[Program] Could not set restrictive permissions on data directory");
            }
        }

        if (!TryAcquireSingleInstanceLock())
        {
            Console.WriteLine("NullWave is already running.");
            SingleInstancePipe.Send(NullWavePaths.DataDir, args is [var link] && UriSchemeRegistrar.IsLink(link) ? link : SingleInstancePipe.Show);
            return;
        }

        // A "Wipe everything" from the last run finishes here, before the settings, logs or database are opened.
        try { if (NullWave.Services.SecureDeleteService.FinishPendingWipe(NullWavePaths.DataDir)) NullWavePaths.EnsureDirectories(); }
        catch (Exception ex) { Console.WriteLine($"Could not finish the wipe: {ex.Message}"); }

        // A restore chosen in the last run brings its settings back here, before they are read.
        SettingsSnapshot.ApplyPending(NullWavePaths.DataDir);

        NullWaveLogConfig.Initialize(PreferencesService.Shared.Current.VerboseLogging);
        // Before any HTTP request: handlers take HttpClient.DefaultProxy on their first send (D7 unified proxy).
        AppProxy.Install(PreferencesService.Shared);
        if (OperatingSystem.IsWindows()) // before the first window: the app id is fixed once one exists
            WindowsAppName.Ensure(Array.IndexOf(args, "--dev") >= 0 || Environment.GetEnvironmentVariable("NULLWAVE_DEV") == "1");

        try
        {
            var appBuilder = BuildAvaloniaApp();
            // Dev mode (same check as SettingsViewModel.CheckDevAccess): binding errors go to the Serilog log.
            if (Environment.GetEnvironmentVariable("NULLWAVE_DEV") == "1" || Array.IndexOf(args, "--dev") >= 0)
                Avalonia.Logging.Logger.Sink = new AvaloniaBindingLogSink(Log.Logger);
            appBuilder.StartWithClassicDesktopLifetime(args);
        }
        catch (Exception ex)
        {
            // Catch synchronous startup crashes (like MainViewModel constructor failures)
            NullActionLogger.Error("Program", ex, "Unhandled top-level exception");
            CrashHandler.HandleFatalCrash(ex);
        }
        finally
        {
            NullWaveLogConfig.CloseAndFlush();
        }
    }

    private static bool TryAcquireSingleInstanceLock()
    {
        try
        {
            _singleInstanceLock = new FileStream(
                Path.Combine(NullWavePaths.DataDir, "single.instance.lock"),
                FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
    }

    public static AppBuilder BuildAvaloniaApp()
    {
        var builder = AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();

        if (OperatingSystem.IsWindows())
        {
            // NULLWAVE_RENDER=software -> CPU rendering for GPU-less floor machines (i3 380M).
            var forceSoftware = string.Equals(
                Environment.GetEnvironmentVariable("NULLWAVE_RENDER"), "software",
                StringComparison.OrdinalIgnoreCase);

            // Compose mode: winui (default) is the only one that gives menus and flyouts real transparency;
            // under lowlatency their rounded corners are black.
            // direct bypasses V-Sync entirely and produces uncapped render storms (confirmed
            // 40,000+ fps CPU churn) - do not use as a "smoother" alternative, it's the opposite.
            var compose = (Environment.GetEnvironmentVariable("NULLWAVE_COMPOSE") ?? "winui").Trim().ToLowerInvariant();

            if (forceSoftware)
            {
                builder.With(new Win32PlatformOptions
                {
                    RenderingMode = new[] { Win32RenderingMode.Software }
                });
            }
            else
            {
                Win32CompositionMode[] composition = compose switch
                {
                    "direct" => new[] { Win32CompositionMode.DirectComposition, Win32CompositionMode.WinUIComposition, Win32CompositionMode.LowLatencyDxgiSwapChain },
                    "winui"  => new[] { Win32CompositionMode.WinUIComposition, Win32CompositionMode.DirectComposition, Win32CompositionMode.LowLatencyDxgiSwapChain },
                    _        => new[] { Win32CompositionMode.LowLatencyDxgiSwapChain, Win32CompositionMode.DirectComposition, Win32CompositionMode.WinUIComposition },
                };

                builder.With(new Win32PlatformOptions
                {
                    RenderingMode = new[] { Win32RenderingMode.AngleEgl, Win32RenderingMode.Wgl, Win32RenderingMode.Software },
                    CompositionMode = composition
                });
            }

            Log.Information("[STARTUP] Render config: software={Software}, compose={Compose}", forceSoftware, compose);
        }

        return builder;
    }
}