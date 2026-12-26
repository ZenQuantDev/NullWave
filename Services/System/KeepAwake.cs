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
    private readonly Action<bool, bool> _apply;
    private bool _held, _screenHeld;
    private DBusConnection? _inhibitor;

    public KeepAwake() => _apply = OperatingSystem.IsWindows() ? ApplyWindows : OperatingSystem.IsLinux() ? ApplyLinux : (_, _) => { };
    internal KeepAwake(Action<bool, bool> apply) => _apply = apply;

    /// <summary>Call on the UI thread only: Windows ties the request to the calling thread.</summary>
    /// <param name="screen">The full-screen player is open: the screen stays on too, whatever the setting says.</param>
    public void Update(bool enabled, PlaybackState state, bool screen = false)
    {
        var playing = state == PlaybackState.Playing;
        var (hold, holdScreen) = (playing && (enabled || screen), playing && screen);
        if (hold == _held && holdScreen == _screenHeld) return;
        (_held, _screenHeld) = (hold, holdScreen);
        _apply(hold, holdScreen);
        Log.Debug("[KeepAwake] {State}", holdScreen ? "on, with the screen" : hold ? "on" : "off");
    }

    private const uint Continuous = 0x80000000, SystemRequired = 0x00000001, DisplayRequired = 0x00000002;

    [DllImport("kernel32.dll")]
    private static extern uint SetThreadExecutionState(uint flags);

    private static void ApplyWindows(bool hold, bool screen)
    {
        // Without DisplayRequired the screen may still turn off.
        if (SetThreadExecutionState(Continuous | (hold ? SystemRequired : 0) | (screen ? DisplayRequired : 0)) == 0)
            Log.Warning("[KeepAwake] Windows refused the request");
    }

    private void ApplyLinux(bool hold, bool screen) // the desktop keeps the screen on with every request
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
