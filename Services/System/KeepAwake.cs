using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Serilog;
using Tmds.DBus.Protocol;

namespace NullWave.Services;

/// <summary>Stops the PC from going to sleep while music plays. Windows and the D-Bus session both drop the
/// request by themselves when NullWave ends, so a crash cannot leave the PC awake.</summary>
public sealed class KeepAwake
{
    private readonly Action<bool> _apply;
    private bool _held;
    private DBusConnection? _inhibitor;

    public KeepAwake() => _apply = OperatingSystem.IsWindows() ? ApplyWindows : OperatingSystem.IsLinux() ? ApplyLinux : _ => { };
    internal KeepAwake(Action<bool> apply) => _apply = apply;

    /// <summary>Call on the UI thread only: Windows ties the request to the calling thread.</summary>
    public void Update(bool enabled, PlaybackState state)
    {
        var hold = enabled && state == PlaybackState.Playing;
        if (hold == _held) return;
        _held = hold;
        _apply(hold);
        Log.Debug("[KeepAwake] {State}", hold ? "on" : "off");
    }

    private const uint Continuous = 0x80000000, SystemRequired = 0x00000001;

    [DllImport("kernel32.dll")]
    private static extern uint SetThreadExecutionState(uint flags);

    private static void ApplyWindows(bool hold)
    {
        // Without ES_DISPLAY_REQUIRED the screen may still turn off.
        if (SetThreadExecutionState(hold ? Continuous | SystemRequired : Continuous) == 0)
            Log.Warning("[KeepAwake] Windows refused the request");
    }

    private void ApplyLinux(bool hold)
    {
        _inhibitor?.Dispose(); // the desktop ends the inhibition when its connection closes
        _inhibitor = null;
        if (!hold || DBusAddress.Session is not { } address) return;
        _ = InhibitAsync(_inhibitor = new DBusConnection(address));
    }

    private static async Task InhibitAsync(DBusConnection connection)
    {
        try
        {
            await connection.ConnectAsync();
            await connection.CallMethodAsync(InhibitMessage(connection));
        }
        catch (Exception ex)
        {
            // Also reached when playback is paused before the desktop has answered.
            Log.Debug("[KeepAwake] the desktop did not accept the request: {Reason}", ex.Message);
        }
    }

    private static MessageBuffer InhibitMessage(DBusConnection connection)
    {
        using var w = connection.GetMessageWriter();
        w.WriteMethodCallHeader("org.freedesktop.ScreenSaver", "/org/freedesktop/ScreenSaver", "org.freedesktop.ScreenSaver", "Inhibit", "ss");
        w.WriteString("NullWave");
        w.WriteString("Playing music");
        return w.CreateMessage();
    }
}
