using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Serilog;

namespace NullWave.Services.Plugins.Store;

/// <summary>How far a plugin process is held back. Shown to the user; never claim more than the tier gives.</summary>
public enum ConfinementTier
{
    /// <summary>Own process only: crash and memory isolation.</summary>
    None,
    /// <summary>Windows Job Object: no other processes, memory cap, dies with the app.</summary>
    Job,
    /// <summary>Windows AppContainer plus the job: no network, no files outside what is granted.</summary>
    AppContainer,
}

/// <summary>What to start: the app (or its DLL under dotnet) in plugin-host mode.</summary>
internal sealed record LaunchSpec(string Exe, IReadOnlyList<string> Args, string WorkingDir, string PluginDir, string ProfileName,
    IReadOnlyDictionary<string, string> Environment);

/// <summary>A started plugin process, whichever way it was started.</summary>
internal interface IChildProcess : IDisposable
{
    Stream Input { get; }
    Stream Output { get; }
    Stream Error { get; }
    ConfinementTier Tier { get; }
    Task WaitForExitAsync(CancellationToken ct);
    void Kill();
}

internal static class ChildLauncher
{
    private static readonly SemaphoreSlim Probing = new(1, 1);
    private static bool? _appContainerWorks;

    // What .NET and the system need to start a program. Everything else stays out: some people keep passwords and keys there.
    private static readonly HashSet<string> Passed = new(StringComparer.OrdinalIgnoreCase)
    {
        "SystemRoot", "SystemDrive", "windir", "ComSpec", "OS", "PATH", "PATHEXT", "NUMBER_OF_PROCESSORS",
        "TEMP", "TMP", "TMPDIR", "HOME", "USERPROFILE", "APPDATA", "LOCALAPPDATA", "ProgramData",
        "ProgramFiles", "ProgramFiles(x86)", "ProgramW6432", "LANG", "LANGUAGE", "TZ", "LD_LIBRARY_PATH",
    };
    private static readonly string[] PassedPrefixes = ["DOTNET_", "PROCESSOR_", "LC_"];

    /// <summary>Environment for the child: a short list from the app's own, plus what this plugin is known to read.</summary>
    public static Dictionary<string, string> ChildEnvironment(IReadOnlyDictionary<string, string> forPlugin)
    {
        var environment = Environment.GetEnvironmentVariables().Cast<System.Collections.DictionaryEntry>()
            .Where(e => Passed.Contains((string)e.Key) || PassedPrefixes.Any(p => ((string)e.Key).StartsWith(p, StringComparison.OrdinalIgnoreCase)))
            .ToDictionary(e => (string)e.Key, e => (string?)e.Value ?? "", StringComparer.OrdinalIgnoreCase);
        foreach (var (name, value) in forPlugin) environment[name] = value;
        return environment;
    }

    /// <summary>Starts a plugin host: inside a Windows AppContainer when that works on this machine, otherwise as a plain child process limited by a job object.</summary>
    public static async Task<IChildProcess> StartAsync(LaunchSpec spec, CancellationToken ct)
    {
        if (OperatingSystem.IsWindows() && await AppContainerWorksAsync(spec, ct))
            return AppContainerProcess.Start(spec, ChildEnvironment(spec.Environment));
        return PlainChildProcess.Start(spec, ChildEnvironment(spec.Environment));
    }

    /// <summary>
    /// Tried once per run, with a harmless host that is told to stop at once. If it cannot run confined (the .NET install or
    /// the app folder is not readable to an AppContainer), plugins run in the job only, and that is logged. A failure of a
    /// plugin itself never downgrades anything: the choice is made here, before any plugin code runs.
    /// </summary>
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static async Task<bool> AppContainerWorksAsync(LaunchSpec spec, CancellationToken ct)
    {
        if (_appContainerWorks is { } known) return known;
        await Probing.WaitAsync(ct);
        try
        {
            if (_appContainerWorks is { } again) return again;
            var ok = false;
            try
            {
                var probe = spec with { PluginDir = AppContext.BaseDirectory, ProfileName = "NullWave.Plugin.probe" };
                using var process = AppContainerProcess.Start(probe, ChildEnvironment(probe.Environment));
                var pipe = new PluginPipe(process.Output, process.Input, 4096);
                await pipe.WriteAsync(new { id = 0, method = "shutdown", args = new { } });
                await process.WaitForExitAsync(ct).WaitAsync(TimeSpan.FromSeconds(15), ct);
                ok = true;
                process.Kill();
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                Log.Warning(ex, "[PluginProcess] Plugins cannot run in an AppContainer here; they run in a Job Object only");
            }
            if (ok) Log.Information("[PluginProcess] Plugins run in an AppContainer (no network, no files outside their folder)");
            return (_appContainerWorks = ok).Value;
        }
        finally { Probing.Release(); }
    }
}

/// <summary>A normal child with the redirected pipes .NET gives, put into the job on Windows.</summary>
internal sealed class PlainChildProcess : IChildProcess
{
    private readonly Process _process;
    private readonly ChildJob? _job;

    private PlainChildProcess(Process process, ChildJob? job) { _process = process; _job = job; }

    /// <summary>Starts the child with redirected pipes, an empty environment plus only the allowed variables, and no window.</summary>
    public static PlainChildProcess Start(LaunchSpec spec, Dictionary<string, string> environment)
    {
        var info = new ProcessStartInfo(spec.Exe)
        {
            UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = spec.WorkingDir,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
        };
        foreach (var arg in spec.Args) info.ArgumentList.Add(arg);
        info.Environment.Clear();
        foreach (var (key, value) in environment) info.Environment[key] = value;
        var process = Process.Start(info) ?? throw new InvalidOperationException("The plugin host did not start.");
        // shortcut: this child runs a few ms before it is in the job; its plugin code loads only on "init", after that.
        return new PlainChildProcess(process, ChildJob.TryAttach(process));
    }

    public Stream Input => _process.StandardInput.BaseStream;
    public Stream Output => _process.StandardOutput.BaseStream;
    public Stream Error => _process.StandardError.BaseStream;
    public ConfinementTier Tier => _job != null ? ConfinementTier.Job : ConfinementTier.None;
    /// <summary>Completes when the child process exits.</summary>
    public Task WaitForExitAsync(CancellationToken ct) => _process.WaitForExitAsync(ct);

    /// <summary>Kills the child and everything it started, then closes its job object. An already-exited child is fine.</summary>
    public void Kill()
    {
        try { _process.Kill(entireProcessTree: true); }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            Log.Debug(ex, "[PluginProcess] the plugin process had already exited");
        }
        _job?.Dispose();
    }

    /// <summary>Releases the job object and the process handle.</summary>
    public void Dispose() { _job?.Dispose(); _process.Dispose(); }
}
