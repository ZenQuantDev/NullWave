using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Serilog;
using Tmds.DBus.Protocol;

namespace NullWave.Services;

/// <summary>Messages of the Linux desktop through D-Bus (org.freedesktop.Notifications). Not tried with a real desktop yet.</summary>
internal sealed class LinuxToastSink(string? address = null, Action? clicked = null) : INativeToastSink
{
    // Stays open: GNOME takes an app's messages away when its connection closes.
    private DBusConnection? _connection;
    private long _leftAloneUntil; // TickCount64, after a desktop that did not answer
    private readonly Queue<uint> _ours = new(); // the desktop's numbers of our last messages
    private const string Name = "org.freedesktop.Notifications", ObjectPath = "/org/freedesktop/Notifications";

    /// <summary>The desktop reads the text as markup.</summary>
    internal static string Escape(string text) => text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    /// <inheritdoc/>
    public bool Show(string title, string text)
    {
        // A silent desktop costs a second once a minute at most; the messages in between are shown in the window.
        if (Environment.TickCount64 < _leftAloneUntil) return false;
        // Off the UI thread, or the answer could not come back to it while it waits.
        var sent = Task.Run(() => NotifyAsync(title, text));
        if (sent.Wait(TimeSpan.FromSeconds(1))) return sent.Result;
        _leftAloneUntil = Environment.TickCount64 + 60_000;
        Close(); // ends the call that still waits
        return false;
    }

    private async Task<bool> NotifyAsync(string title, string text)
    {
        try
        {
            if (_connection == null)
            {
                if ((address ?? DBusAddress.Session) is not { } bus) return false;
                _connection = new DBusConnection(bus); // kept before it connects, so it can always be closed
                await _connection.ConnectAsync();
                if (clicked != null) await ListenForClicksAsync(_connection);
            }
            var id = await _connection.CallMethodAsync(Message(_connection, title, text), static (Message m, object? _) => m.GetBodyReader().ReadUInt32());
            lock (_ours)
            {
                _ours.Enqueue(id);
                if (_ours.Count > 20) _ours.Dequeue();
            }
            return true;
        }
        catch (Exception ex)
        {
            Log.Debug("[SystemNotifications] the desktop did not take the message: {Reason}", ex.Message);
            Close();
            return false;
        }
    }

    // The desktop tells every program about clicks; only those on our own messages count.
    private async Task ListenForClicksAsync(DBusConnection connection) =>
        await connection.AddMatchAsync(
            new MatchRule { Type = MessageType.Signal, Sender = Name, Path = ObjectPath, Interface = Name, Member = "ActionInvoked" },
            static (Message m, object? _) => { var r = m.GetBodyReader(); return (Id: r.ReadUInt32(), Action: r.ReadString()); },
            signal =>
            {
                if (!signal.HasValue || signal.Value.Action != "default") return ValueTask.CompletedTask;
                bool ours;
                lock (_ours) ours = _ours.Contains(signal.Value.Id);
                if (ours) clicked!();
                return ValueTask.CompletedTask;
            },
            emitOnCapturedContext: false, ObserverFlags.None, null);

    private void Close() => Interlocked.Exchange(ref _connection, null)?.Dispose();

    private static MessageBuffer Message(DBusConnection connection, string title, string text)
    {
        using var w = connection.GetMessageWriter();
        w.WriteMethodCallHeader(Name, ObjectPath, Name, "Notify", "susssasa{sv}i");
        w.WriteString("NullWave");
        w.WriteUInt32(0); // a new message, not in place of another
        w.WriteString("nullwave"); // icon
        w.WriteString(title);
        w.WriteString(Escape(text));
        w.WriteArray(new[] { "default", "NullWave" }); // no button: "default" is a click on the message itself
        w.WriteDictionary(new Dictionary<string, VariantValue>());
        w.WriteInt32(-1); // the desktop decides how long
        return w.CreateMessage();
    }
}
