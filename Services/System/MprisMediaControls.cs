using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using Serilog;
using Tmds.DBus.Protocol;

namespace NullWave.Services;

/// <summary>
/// MPRIS2 on the D-Bus session bus (Linux desktop media keys, GNOME/KDE media widgets) with Tmds.DBus.Protocol,
/// which Avalonia.FreeDesktop already ships. Minimal surface: no track list, no Raise/Quit; only Volume is writable.
/// Method calls arrive on the D-Bus thread; the snapshot they read is immutable and swapped by the UI thread.
/// </summary>
internal sealed class MprisMediaControls : IMediaControlsBackend, IPathMethodHandler
{
    private const string ObjectPathName = "/org/mpris/MediaPlayer2";
    private const string RootInterface = "org.mpris.MediaPlayer2";
    private const string PlayerInterface = "org.mpris.MediaPlayer2.Player";
    private const string PropertiesInterface = "org.freedesktop.DBus.Properties";
    internal const string BusName = "org.mpris.MediaPlayer2.NullWave";

    private readonly DBusConnection _connection;
    private readonly Action<MediaButton?, TimeSpan?> _onButton;
    private volatile MediaSnapshot _s = MediaSnapshot.Empty;
    private volatile bool _ready;

    /// <summary>The desktop set a volume (0..1); called on the D-Bus thread.</summary>
    public Action<double>? VolumeRequested { get; set; }

    public string Path => ObjectPathName;
    public bool HandlesChildPaths => false;

    /// <summary>Connects to the Linux desktop so its media keys and panel control NullWave. Throws without a D-Bus session.</summary>
    public static MprisMediaControls Create(Action<MediaButton?, TimeSpan?> onButton)
    {
        var address = DBusAddress.Session ?? throw new InvalidOperationException("no D-Bus session bus");
        var mpris = new MprisMediaControls(new DBusConnection(address), onButton);
        _ = mpris.ConnectAsync();
        return mpris;
    }

    private MprisMediaControls(DBusConnection connection, Action<MediaButton?, TimeSpan?> onButton)
    {
        _connection = connection;
        _onButton = onButton;
    }

    private async Task ConnectAsync()
    {
        try
        {
            await _connection.ConnectAsync();
            _connection.AddMethodHandler(this);
            var name = BusName;
            if (!await _connection.TryRequestNameAsync(name, RequestNameOptions.None))
            {
                name = $"{BusName}.instance{Environment.ProcessId}"; // another NullWave owns the plain name
                await _connection.RequestNameAsync(name, RequestNameOptions.None);
            }
            _ready = true;
            Log.Information("[MediaControls] MPRIS registered as {Name}", name);
        }
        catch (Exception ex)
        {
            Log.Warning("[MediaControls] OS media controls are off, the D-Bus session bus is not usable: {Reason}", ex.Message);
        }
    }

    /// <summary>Tells the desktop what is playing. <paramref name="positionOnly"/>: only the time moved on.</summary>
    public void Update(MediaSnapshot s, bool positionOnly, bool seeked)
    {
        _s = s;
        if (!_ready) return;
        try
        {
            if (seeked)
            {
                using var w = _connection.GetMessageWriter();
                w.WriteSignalHeader(null, ObjectPathName, PlayerInterface, "Seeked", "x");
                w.WriteInt64(MediaControlsMap.Microseconds(s.Position));
                _connection.TrySendMessage(w.CreateMessage());
            }
            if (!positionOnly)
            {
                var changed = PlayerProperties(s);
                changed.Remove("Position"); // MPRIS: Position is polled, never sent in PropertiesChanged
                using var w = _connection.GetMessageWriter();
                w.WriteSignalHeader(null, ObjectPathName, PropertiesInterface, "PropertiesChanged", "sa{sv}as");
                w.WriteString(PlayerInterface);
                w.WriteDictionary(changed);
                w.WriteArray(Array.Empty<string>());
                _connection.TrySendMessage(w.CreateMessage());
            }
        }
        catch (Exception ex) { Log.Debug(ex, "[MediaControls] MPRIS signal failed"); }
    }

    // DesktopEntry ties the player to the .desktop file the AppImage writes, so the desktop can name it.
    internal static Dictionary<string, VariantValue> RootProperties() => new()
    {
        ["DesktopEntry"] = VariantValue.String(System.IO.Path.GetFileNameWithoutExtension(NullWave.Helpers.UriSchemeRegistrar.DesktopFileName)),
        ["CanQuit"] = VariantValue.Bool(false),
        ["CanRaise"] = VariantValue.Bool(false),
        ["HasTrackList"] = VariantValue.Bool(false),
        ["Identity"] = VariantValue.String("NullWave"),
        ["SupportedUriSchemes"] = VariantValue.Array(Array.Empty<string>()),
        ["SupportedMimeTypes"] = VariantValue.Array(Array.Empty<string>()),
    };

    /// <summary>Everything the desktop may ask about the player.</summary>
    internal static Dictionary<string, VariantValue> PlayerProperties(MediaSnapshot s) => new()
    {
        ["PlaybackStatus"] = VariantValue.String(MediaControlsMap.MprisStatus(s.State)),
        ["Metadata"] = new Dict<string, VariantValue>(MediaControlsMap.MprisMetadata(s)),
        ["Position"] = VariantValue.Int64(MediaControlsMap.Microseconds(s.Position)),
        ["Rate"] = VariantValue.Double(1),
        ["MinimumRate"] = VariantValue.Double(1),
        ["MaximumRate"] = VariantValue.Double(1),
        ["Volume"] = VariantValue.Double(s.Volume),
        ["CanGoNext"] = VariantValue.Bool(s.HasTrack),
        ["CanGoPrevious"] = VariantValue.Bool(s.HasTrack),
        ["CanPlay"] = VariantValue.Bool(true),
        ["CanPause"] = VariantValue.Bool(true),
        ["CanSeek"] = VariantValue.Bool(s.CanSeek),
        ["CanControl"] = VariantValue.Bool(true),
    };

    /// <summary>Answers a call from the desktop: a button, a jump in the song or a question about the player.</summary>
    public ValueTask HandleMethodAsync(MethodContext context)
    {
        if (context.IsDBusIntrospectRequest)
        {
            context.ReplyIntrospectXml([IntrospectXml], Array.Empty<string>());
            return default;
        }
        var request = context.Request;
        var iface = request.InterfaceAsString;
        var member = request.MemberAsString ?? "";
        var s = _s;
        var reader = request.GetBodyReader();

        if (iface == PropertiesInterface)
        {
            switch (member)
            {
                case "Get":
                {
                    var props = PropertiesOf(reader.ReadString());
                    var name = reader.ReadString();
                    if (props == null || !props.TryGetValue(name, out var value)) { context.ReplyError("org.freedesktop.DBus.Error.InvalidArgs", "No such property"); break; }
                    using var w = context.CreateReplyWriter("v");
                    w.WriteVariant(value);
                    context.Reply(w.CreateMessage());
                    break;
                }
                case "GetAll":
                {
                    var props = PropertiesOf(reader.ReadString()) ?? new();
                    using var w = context.CreateReplyWriter("a{sv}");
                    w.WriteDictionary(props);
                    context.Reply(w.CreateMessage());
                    break;
                }
                case "Set":
                {
                    var target = reader.ReadString();
                    var name = reader.ReadString();
                    if (target != PlayerInterface || name != "Volume") { context.ReplyError("org.freedesktop.DBus.Error.PropertyReadOnly", "Property is read-only"); break; }
                    var value = reader.ReadVariantValue();
                    if (value.Type != VariantValueType.Double) { context.ReplyError("org.freedesktop.DBus.Error.InvalidArgs", "Volume is a double"); break; }
                    VolumeRequested?.Invoke(value.GetDouble());
                    ReplyEmpty(context);
                    break;
                }
                default: context.ReplyUnknownMethodError(); break;
            }
            return default;
        }

        if (iface == RootInterface && member is "Raise" or "Quit") { ReplyEmpty(context); return default; } // CanRaise/CanQuit are false
        if (iface != PlayerInterface) { context.ReplyUnknownMethodError(); return default; }

        if (MediaControlsMap.FromMprisMethod(member) is { } button) _onButton(button, null);
        else if (member == "Seek")
        {
            var target = s.Position + MediaControlsMap.FromMicroseconds(reader.ReadInt64());
            if (s.CanSeek && target > s.Duration) _onButton(MediaButton.Next, null); // MPRIS: seeking past the end acts like Next
            else if (s.CanSeek) _onButton(null, target < TimeSpan.Zero ? TimeSpan.Zero : target);
        }
        else if (member == "SetPosition")
        {
            var track = reader.ReadObjectPathAsString();
            var position = MediaControlsMap.FromMicroseconds(reader.ReadInt64());
            if (s.CanSeek && track == MediaControlsMap.TrackObjectPath(s.TrackId) && position >= TimeSpan.Zero && position <= s.Duration)
                _onButton(null, position);
        }
        else if (member != "OpenUri") { context.ReplyUnknownMethodError(); return default; }
        ReplyEmpty(context);
        return default;

        Dictionary<string, VariantValue>? PropertiesOf(string name) => name switch
        {
            RootInterface => RootProperties(),
            PlayerInterface => PlayerProperties(s),
            _ => null,
        };
    }

    private static void ReplyEmpty(MethodContext context)
    {
        if (context.NoReplyExpected) return;
        using var w = context.CreateReplyWriter(null!);
        context.Reply(w.CreateMessage());
    }

    private static readonly ReadOnlyMemory<byte> IntrospectXml = Encoding.UTF8.GetBytes("""
        <interface name="org.mpris.MediaPlayer2">
          <method name="Raise"/><method name="Quit"/>
          <property name="CanQuit" type="b" access="read"/><property name="CanRaise" type="b" access="read"/>
          <property name="HasTrackList" type="b" access="read"/><property name="Identity" type="s" access="read"/>
          <property name="DesktopEntry" type="s" access="read"/>
          <property name="SupportedUriSchemes" type="as" access="read"/><property name="SupportedMimeTypes" type="as" access="read"/>
        </interface>
        <interface name="org.mpris.MediaPlayer2.Player">
          <method name="Next"/><method name="Previous"/><method name="Pause"/><method name="PlayPause"/><method name="Stop"/><method name="Play"/>
          <method name="Seek"><arg direction="in" name="Offset" type="x"/></method>
          <method name="SetPosition"><arg direction="in" name="TrackId" type="o"/><arg direction="in" name="Position" type="x"/></method>
          <method name="OpenUri"><arg direction="in" name="Uri" type="s"/></method>
          <signal name="Seeked"><arg name="Position" type="x"/></signal>
          <property name="PlaybackStatus" type="s" access="read"/><property name="Metadata" type="a{sv}" access="read"/>
          <property name="Position" type="x" access="read"/><property name="Rate" type="d" access="read"/>
          <property name="MinimumRate" type="d" access="read"/><property name="MaximumRate" type="d" access="read"/>
          <property name="Volume" type="d" access="readwrite"/>
          <property name="CanGoNext" type="b" access="read"/><property name="CanGoPrevious" type="b" access="read"/>
          <property name="CanPlay" type="b" access="read"/><property name="CanPause" type="b" access="read"/>
          <property name="CanSeek" type="b" access="read"/><property name="CanControl" type="b" access="read"/>
        </interface>
        """);

    public void Dispose()
    {
        _ready = false;
        _connection.Dispose();
    }
}
