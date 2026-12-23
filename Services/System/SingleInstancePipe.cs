using System;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Serilog;

namespace NullWave.Services;

/// <summary>
/// Lets a second launch talk to the NullWave that already runs with the same data folder: "show" brings its window back (it
/// may be hidden in the tray), a nullwave: link is opened there. Only the same user can connect.
/// </summary>
public static class SingleInstancePipe
{
    public const string Show = "show";
    private const int MaxLength = 2048;

    /// <summary>The pipe name for a data folder. It is a hash, so two folders never share one and the path is not shown to others.</summary>
    internal static string NameFor(string dataDir) =>
        "nullwave-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(dataDir).TrimEnd('/', '\\').ToLowerInvariant())))[..16];

    /// <summary>Sends one line to the running NullWave. False when it does not answer.</summary>
    public static bool Send(string dataDir, string message)
    {
        try
        {
            using var pipe = new NamedPipeClientStream(".", NameFor(dataDir), PipeDirection.Out, PipeOptions.CurrentUserOnly);
            pipe.Connect(2000);
            if (OperatingSystem.IsWindows()) AllowSetForegroundWindow(-1); // else Windows only flashes the taskbar button
            pipe.Write(Encoding.UTF8.GetBytes(message.Length > MaxLength ? Show : message));
            return true;
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or UnauthorizedAccessException) { return false; }
    }

    /// <summary>Listens until <paramref name="ct"/> is cancelled. <paramref name="received"/> runs on a background thread.</summary>
    public static async Task ListenAsync(string dataDir, Action<string> received, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await using var pipe = new NamedPipeServerStream(NameFor(dataDir), PipeDirection.In, 1,
                    PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await pipe.WaitForConnectionAsync(ct);
                using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
                limit.CancelAfter(TimeSpan.FromSeconds(3)); // a client that connects and says nothing must not block the next one
                var buffer = new byte[MaxLength * 4];
                var length = await pipe.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, limit.Token);
                received(Encoding.UTF8.GetString(buffer, 0, length).Trim());
            }
            catch (OperationCanceledException) { /* closing, or a silent client */ }
            catch (Exception ex)
            {
                Log.Debug(ex, "[SingleInstance] Pipe error");
                try { await Task.Delay(1000, ct); } catch (OperationCanceledException) { }
            }
        }
    }

    [DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(int processId);
}
