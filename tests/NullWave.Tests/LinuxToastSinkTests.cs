using System;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Threading.Tasks;
using Tmds.DBus.Protocol;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public sealed class LinuxToastSinkTests
{
    [Fact]
    public async Task A_click_on_our_message_is_reported()
    {
        if (!OperatingSystem.IsLinux() || !File.Exists("/usr/bin/dbus-daemon")) return;
        // A bus of its own with a made-up desktop on it: nothing is shown anywhere.
        using var bus = Process.Start(new ProcessStartInfo("/usr/bin/dbus-daemon", "--session --nofork --print-address") { RedirectStandardOutput = true })!;
        try
        {
            var address = (await bus.StandardOutput.ReadLineAsync())!;
            using var desktop = new DBusConnection(address);
            await desktop.ConnectAsync();
            var fake = new FakeDesktop();
            desktop.AddMethodHandler(fake);
            await desktop.RequestNameAsync("org.freedesktop.Notifications");
            var clicks = 0;
            var clicked = new TaskCompletionSource();
            var sink = new LinuxToastSink(address, () => { clicks++; clicked.TrySetResult(); });

            Assert.True(await Task.Run(() => sink.Show("Title", "Text"))); // off the test thread: the made-up desktop may answer on it
            Assert.Contains("default", fake.Actions); // without it a click on the message does nothing
            Invoke(desktop, 99); // another message than ours
            Invoke(desktop, FakeDesktop.Id);

            await clicked.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal(1, clicks);
        }
        finally { bus.Kill(); }
    }

    private static void Invoke(DBusConnection desktop, uint id)
    {
        using var w = desktop.GetMessageWriter();
        w.WriteSignalHeader(null, "/org/freedesktop/Notifications", "org.freedesktop.Notifications", "ActionInvoked", "us");
        w.WriteUInt32(id);
        w.WriteString("default");
        desktop.TrySendMessage(w.CreateMessage());
    }

    private sealed class FakeDesktop : IPathMethodHandler
    {
        public const uint Id = 7;
        public string[] Actions { get; private set; } = [];
        public string Path => "/org/freedesktop/Notifications";
        public bool HandlesChildPaths => false;

        public ValueTask HandleMethodAsync(MethodContext context)
        {
            var reader = context.Request.GetBodyReader();
            reader.ReadString();
            reader.ReadUInt32();
            reader.ReadString();
            reader.ReadString();
            reader.ReadString();
            Actions = reader.ReadArrayOfString();
            using var w = context.CreateReplyWriter("u");
            w.WriteUInt32(Id);
            context.Reply(w.CreateMessage());
            return default;
        }
    }

    [Fact]
    public async Task A_desktop_that_does_not_answer_is_hung_up_on_and_left_alone_for_a_while()
    {
        if (OperatingSystem.IsWindows()) return;
        var dir = Directory.CreateTempSubdirectory("nw-bus-").FullName;
        try
        {
            using var listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            listener.Bind(new UnixDomainSocketEndPoint(Path.Combine(dir, "bus")));
            listener.Listen(2);
            var address = "unix:path=" + Path.Combine(dir, "bus");
            var sink = new LinuxToastSink(address);

            var first = Stopwatch.StartNew();
            var show = Task.Run(() => sink.Show("Title", "Text"));
            if (await Task.WhenAny(show, Task.Delay(10_000)) != show) Assert.Fail("Show itself does not come back. " + await WhyAsync(address));
            Assert.False(await show);
            first.Stop();

            // Accept alone would wait for ever if NullWave never called.
            if (!listener.Poll(TimeSpan.FromSeconds(5), SelectMode.SelectRead))
                Assert.Fail($"NullWave did not call the desktop; Show took {first.Elapsed}. " + await WhyAsync(address));
            using var desktop = listener.Accept();
            desktop.ReceiveTimeout = 5000; // throws while NullWave keeps the connection open
            var buffer = new byte[256];
            while (desktop.Receive(buffer) > 0) { }

            var second = Stopwatch.StartNew();
            Assert.False(sink.Show("Title", "Text"));
            Assert.True(second.Elapsed < TimeSpan.FromMilliseconds(500), $"the window waited again: {second.Elapsed}");
        }
        finally { Directory.Delete(dir, true); }
    }

    /// <summary>What the D-Bus library says about this address, each step with its time.</summary>
    private static async Task<string> WhyAsync(string address)
    {
        var (time, connection) = (Stopwatch.StartNew(), new DBusConnection(address));
        var problem = await Record.ExceptionAsync(() => connection.ConnectAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(3)));
        var connected = time.Elapsed;
        var closing = Task.Run(connection.Dispose);
        var closed = await Task.WhenAny(closing, Task.Delay(3000)) == closing;
        return $"Connecting: {connected}, {problem?.ToString() ?? "no error"}; closing {(closed ? "works" : "hangs")}.";
    }
}
