using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Serilog;
using Tmds.DBus.Protocol;

namespace NullWave.Services;

/// <summary>Messages of the Linux desktop through D-Bus (org.freedesktop.Notifications). Not tried on Linux yet.</summary>
internal sealed class LinuxToastSink : INativeToastSink
{
    // Stays open: GNOME takes an app's messages away when its connection closes.
    private DBusConnection? _connection;

    /// <summary>The desktop reads the text as markup.</summary>
    internal static string Escape(string text) => text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    /// <inheritdoc/>
    public bool Show(string title, string text)
    {
        // Off the UI thread, or the answer could not come back to it while it waits. A silent desktop costs at most a second.
        var sent = Task.Run(() => NotifyAsync(title, text));
        return sent.Wait(TimeSpan.FromSeconds(1)) && sent.Result;
    }

    private async Task<bool> NotifyAsync(string title, string text)
    {
        try
        {
            if (_connection == null)
            {
                if (DBusAddress.Session is not { } address) return false;
                var connection = new DBusConnection(address);
                await connection.ConnectAsync();
                _connection = connection;
            }
            await _connection.CallMethodAsync(Message(_connection, title, text));
            return true;
        }
        catch (Exception ex)
        {
            Log.Debug("[SystemNotifications] the desktop did not take the message: {Reason}", ex.Message);
            _connection?.Dispose();
            _connection = null;
            return false;
        }
    }

    private static MessageBuffer Message(DBusConnection connection, string title, string text)
    {
        using var w = connection.GetMessageWriter();
        w.WriteMethodCallHeader("org.freedesktop.Notifications", "/org/freedesktop/Notifications", "org.freedesktop.Notifications", "Notify", "susssasa{sv}i");
        w.WriteString("NullWave");
        w.WriteUInt32(0); // a new message, not in place of another
        w.WriteString("nullwave"); // icon
        w.WriteString(title);
        w.WriteString(Escape(text));
        w.WriteArray(Array.Empty<string>()); // no buttons
        w.WriteDictionary(new Dictionary<string, VariantValue>());
        w.WriteInt32(-1); // the desktop decides how long
        return w.CreateMessage();
    }
}
