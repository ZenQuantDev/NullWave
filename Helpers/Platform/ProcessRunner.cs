using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.ComponentModel; 
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Serilog;

namespace NullWave.Helpers;

public record ProcessResult(
    int ExitCode,
    string StandardOutput,
    string StandardError,
    bool TimedOut,
    bool Canceled
);

public static class ProcessRunner
{
    /// <summary>
    /// The Workhorse. Safely captures all stdout/stderr to strings without deadlocking.
    /// </summary>
    public static Task<ProcessResult> RunAsync(
        string executable, IList<string> arguments,
        TimeSpan? timeout = null, CancellationToken ct = default, bool resolveViaPath = true,
        IReadOnlyDictionary<string, string>? environment = null)
        => RunCoreAsync(executable, arguments, null, null, true, timeout, ct, resolveViaPath, environment);

    /// <summary>
    /// The Streamer. Fires events line-by-line without buffering to strings.
    /// </summary>
    public static Task<ProcessResult> RunWithStreamingAsync(
        string executable, IList<string> arguments,
        Action<string>? onStdOutLine = null, Action<string>? onStdErrLine = null,
        TimeSpan? timeout = null, CancellationToken ct = default, bool resolveViaPath = true,
        IReadOnlyDictionary<string, string>? environment = null)
        => RunCoreAsync(executable, arguments, onStdOutLine, onStdErrLine, false, timeout, ct, resolveViaPath, environment);

    private static async Task<ProcessResult> RunCoreAsync(
        string executable, IList<string> arguments,
        Action<string>? onOut, Action<string>? onErr, bool capture,
        TimeSpan? timeout, CancellationToken ct, bool resolveViaPath,
        IReadOnlyDictionary<string, string>? environment)
    {
        var exePath = resolveViaPath ? PlatformHelper.ResolveExecutable(executable) : executable;
        
        var psi = new ProcessStartInfo(exePath)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        foreach (var argument in arguments) psi.ArgumentList.Add(argument);
        if (environment != null)
            foreach (var (name, value) in environment) psi.Environment[name] = value;

        var stdout = new StringBuilder();
        var stderr = new StringBuilder();

        using var process = new Process { StartInfo = psi };
        
        // Always read both streams to prevent OS buffer deadlocks. Each on a thread of its own: reading a pipe blocks, and a few
        // yt-dlp at once took every thread of the pool, so the whole app waited for seconds.
        // shortcut: a program that outlives the killed one and keeps its pipe open holds both threads until it ends.
        Task Read(StreamReader stream, StringBuilder all, Action<string>? onLine) => Task.Factory.StartNew(() =>
        {
            using (stream) // Process.Dispose leaves it open
                try
                {
                    while (stream.ReadLine() is { } line)
                    {
                        if (capture) all.AppendLine(line);
                        // Reading goes on: a full pipe would stop the program until the time limit.
                        try { onLine?.Invoke(line); }
                        catch (Exception ex) { Log.Error(ex, "[ProcessRunner] A line of {Exe} could not be handled", executable); }
                    }
                }
                catch (IOException ex) { Log.Debug(ex, "[ProcessRunner] The output of {Exe} broke off", executable); }
        }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        Task output;

        try
        {
            process.Start();
            if (executable == "yt-dlp" && OperatingSystem.IsWindows()) ChildProcessJob.Add(process); // a download must not outlive NullWave
            output = Task.WhenAll(Read(process.StandardOutput, stdout, onOut), Read(process.StandardError, stderr, onErr));
        }
        catch (Win32Exception wex) when (wex.NativeErrorCode is 2 or 3)
        {
            Log.Debug("[ProcessRunner] {Exe} not present on this machine", executable);
            return new ProcessResult(-1, "", wex.Message, false, false);
        }
        catch (Exception ex)
        {
            Log.Warning("[ProcessRunner] Failed to start {Exe}: {Msg}", executable, ex.Message);
            return new ProcessResult(-1, "", ex.Message, false, false);
        }

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        if (timeout.HasValue) cts.CancelAfter(timeout.Value);

        // Killed inside Cancel() itself, not in the continuation below: when the app is closing, nothing after Cancel() may run.
        var killed = false;
        void Kill()
        {
            try
            {
                if (process.HasExited) return;
                killed = true;
                process.Kill(entireProcessTree: true); // yt-dlp and any downloader or ffmpeg children
            }
            catch { /* ignore teardown errors */ }
        }
        using var onCancel = cts.Token.Register(Kill);

        try
        {
            await process.WaitForExitAsync(cts.Token);
            await output.WaitAsync(cts.Token); // the last lines
            if (killed) throw new OperationCanceledException(); // it ended because of the kill
            
            return new ProcessResult(process.ExitCode, stdout.ToString(), stderr.ToString(), false, false);
        }
        catch (OperationCanceledException)
        {
            Kill();
            try
            {
                // Watchdog: confirm the kill landed, so a stuck child is at least visible in the log.
                if (!process.WaitForExit(3000))
                    Log.Warning("[ProcessRunner] {Exe} still running 3 s after kill", executable);
            }
            catch { /* ignore teardown errors */ }
            await Task.WhenAny(output, Task.Delay(1000)); // the last lines; a text that is still being written must not be read
            if (!output.IsCompleted) { stdout = new(); stderr = new(); }
            
            bool timedOut = timeout.HasValue && !ct.IsCancellationRequested;
            return new ProcessResult(-1, stdout.ToString(), stderr.ToString(), timedOut, !timedOut);
        }
    }

    /// <summary>
    /// The Quick Check. Fire-and-forget, discards output, just checks exit code.
    /// </summary>
    public static async Task<bool> CheckExistsAsync(
        string executable,
        IList<string>? arguments = null,
        int timeoutMs = 3000)
    {
        var result = await RunAsync(
            executable, 
            arguments ?? new[] { "--version" },
            TimeSpan.FromMilliseconds(timeoutMs), 
            CancellationToken.None, 
            resolveViaPath: true);
            
        return !result.TimedOut && !result.Canceled && result.ExitCode == 0;
    }
}