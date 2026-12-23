using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using NullWave.Helpers;
using NullWave.ViewModels;
using Serilog;

namespace NullWave.Services.DevControl;

/// <summary>Start-up flags (see docs/GUIDE.md (dev control section)). Unknown flags are ignored.</summary>
public sealed record DevStartupFlags(string? Home, string? Page, int? Seed, string? Screenshot, bool Exit)
{
    public bool HasDevOnlyWork => Page != null || Seed != null || Screenshot != null || Exit;

    /// <summary>Reads the dev-only start options (--page, --seed, --screenshot, --exit) from the command line.</summary>
    public static DevStartupFlags Parse(string[] args)
    {
        string? home = null, page = null, screenshot = null;
        int? seed = null;
        bool exit = false;
        for (int i = 0; i < args.Length; i++)
        {
            string? Next() => i + 1 < args.Length ? args[++i] : null;
            switch (args[i])
            {
                case "--home": home = Next(); break;
                case "--page": page = Next(); break;
                case "--seed": seed = int.TryParse(Next(), out var n) ? n : null; break;
                case "--screenshot": screenshot = Next(); break;
                case "--exit": exit = true; break;
            }
        }
        return new DevStartupFlags(home, page, seed, screenshot, exit);
    }
}

/// <summary>Starts the dev control channel and runs dev start-up flags once the main window is open. Dev mode only.</summary>
public static class DevControlHost
{
    public static string DiscoveryFile => Path.Combine(NullWavePaths.DataDir, "dev-control.json");

    /// <summary>Starts the dev channel once the main window exists. Does nothing outside dev mode.</summary>
    public static void Attach(IClassicDesktopStyleApplicationLifetime desktop, Window mainWindow, DevStartupFlags flags)
    {
        if (!DevMode.IsEnabled)
        {
            if (flags.HasDevOnlyWork) Log.Warning("[DevControl] --page/--seed/--screenshot/--exit need --dev or NULLWAVE_DEV=1; ignored");
            return;
        }

        DevControlCommands.TrackPopups();
        DevControlServer? server = null;
        mainWindow.OnFirstOpened(async () =>
        {
            Log.Information("[DevControl] Avalonia log sink after startup: {Sink}", Avalonia.Logging.Logger.Sink?.GetType().Name ?? "none");
            var commands = new DevControlCommands(mainWindow.DataContext as MainViewModel);
            try
            {
                server = new DevControlServer($"nullwave-dev-{Environment.ProcessId}", commands.ExecuteAsync);
                server.Start();
                File.WriteAllText(DiscoveryFile, JsonSerializer.Serialize(new
                {
                    pipe = server.PipeName,
                    pid = Environment.ProcessId,
                    version = AppVersionInfo.Current,
                    startedUtc = DateTime.UtcNow,
                }, DevControlServer.Json));
                Log.Information("[DevControl] Listening on pipe {Pipe}", server.PipeName);
            }
            catch (Exception ex) { Log.Error(ex, "[DevControl] Could not start the control channel"); }

            await RunFlagsAsync(flags, commands, mainWindow.DataContext as MainViewModel);
        });

        desktop.Exit += (_, _) =>
        {
            server?.Dispose();
            try { if (server != null) File.Delete(DiscoveryFile); } catch { /* best effort */ }
        };
    }

    private static async Task RunFlagsAsync(DevStartupFlags flags, DevControlCommands commands, MainViewModel? vm)
    {
        if (vm == null || !flags.HasDevOnlyWork) return;
        try
        {
            string? window = null;
            if (flags.Page != null)
            {
                var (page, tab) = DevControlCommands.ParsePage(flags.Page, null);
                commands.Navigate(page, tab);
                if (page is "Settings" or "Profile") window = page + "Window";
            }
            if (flags.Seed is { } count)
            {
                if (DevMode.IsScratchHome && count is >= 1 and <= 10_000) vm.Settings.RequestSeedLibrary(count);
                else Log.Warning("[DevControl] --seed {Count}: {Reason}", count, DevMode.IsScratchHome ? "count must be 1..10000" : DevControlCommands.ScratchRefusal);
            }
            if (flags.Screenshot == null && !flags.Exit) return;

            await DevControlCommands.WaitIdleAsync(TimeSpan.FromSeconds(15), default);
            await Task.Delay(1000); // let freshly opened windows lay out and render a frame
            await DevControlCommands.WaitIdleAsync(TimeSpan.FromSeconds(5), default);
            if (flags.Screenshot != null)
            {
                // Command-line paths are trusted (the user typed them), so no data/temp restriction here.
                var path = DevControlCommands.ResolveScreenshotPath(flags.Screenshot, restrict: false);
                DevControlCommands.Screenshot(path, window);
                Log.Information("[DevControl] --screenshot saved {Path}", path);
            }
        }
        catch (Exception ex) { Log.Error(ex, "[DevControl] Start-up flags failed"); }

        if (flags.Exit)
        {
            Log.Information("[DevControl] --exit: shutting down");
            vm.ExitCommand.Execute(null);
        }
    }
}
