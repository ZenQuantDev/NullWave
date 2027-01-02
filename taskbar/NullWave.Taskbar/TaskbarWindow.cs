using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace NullWave.Taskbar;

/// <summary>
/// The window inside the taskbar, and what belongs to it: the larger player, the small window at a song change and the card on the desktop.
/// It is made, moved and removed here; Explorer may remove it too when it restarts.
/// The way of a message: Show (new state) -> Follow (reads the taskbar on another thread) -> Put (makes or moves the window) -> Glide/Move.
/// Every two seconds Check does the same without a message, because Windows does not say when an icon comes or goes.
/// This thread shares its input with Explorer: nothing here may wait, or the whole taskbar stands still.
/// </summary>
internal sealed class TaskbarWindow
{
    private const int WsChild = 0x40000000, WsVisible = 0x10000000, WsClipSiblings = 0x04000000;
    private const int WsExNoActivate = 0x08000000, WsExToolWindow = 0x80;
    private const int WmMouseActivate = 0x21, MaNoActivate = 3, WmMouseMove = 0x200, WmLeftUp = 0x202, WmMiddleUp = 0x208, WmPower = 0x218, PowerSettingChange = 0x8013;
    private const uint SwpNoActivate = 0x10;

    private readonly uint _nullWave;        // process id of NullWave, which may come to the front after a click
    private readonly BlockingCollection<string> _said = new(32); // lines for NullWave that are not written yet
    private readonly DispatcherTimer _timer; // every 2 s, see Check
    private PlayerState _state = new();
    private PlayerView? _view;
    private HwndSource? _source;
    private TaskbarState? _on;              // the taskbar the window was made for
    private (int X, int Width, int Height) _place, _goal; // where it is, and where it glides to
    private readonly DispatcherTimer _glide; // from _glideFrom to _goal when an icon comes or goes
    private (int X, int Width) _glideFrom;
    private readonly Stopwatch _glideTime = new();
    private bool _hiding;                   // fading out; the window is still there
    private double _at;                     // where the user wants it; the newest word is the last drag or a change in the settings
    private bool _reading;                  // the taskbar is being read: one question at a time
    private bool _screenOff;
    private IntPtr _screen;                 // the registration that tells _screenOff
    private IntPtr _front;                  // the program the user works in
    private DesktopCard? _card;
    private AboveWindow? _panel, _song;     // the larger player, and the small window when the song changes
    private readonly Stopwatch _panelClosed = Stopwatch.StartNew();
    private readonly DispatcherTimer _songTimer; // opens the small window, then closes it
    private bool _started;                  // a first state has come

    public TaskbarWindow(uint nullWave)
    {
        _nullWave = nullWave;
        new Thread(WriteAll) { IsBackground = true }.Start();
        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(2) };
        _timer.Tick += (_, _) => Check();
        _glide = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(15) };
        _glide.Tick += (_, _) => Glide();
        _songTimer = new DispatcherTimer();
        _songTimer.Tick += (_, _) => { if (_song == null) OpenSong(); else CloseSong(); };
    }

    /// <summary>A new state from NullWave: gives it to every window that is open, and opens or closes windows if the state says so.</summary>
    public void Show(PlayerState state)
    {
        var moved = state.At != _state.At; // a message sent before a drag was known says the old place again: no change
        var again = state.Shown != _state.Shown || moved || state.Looks.Screen != _state.Looks.Screen || (state.Looks.Width, state.Looks.ButtonCount) != (_state.Looks.Width, _state.Looks.ButtonCount);
        var newSong = _started && state.Song != null && state.Song != _state.Song; // not the one that already plays when this program starts
        if (moved) _at = state.At;
        (_state, _started) = (state, true);
        Motion.Choose(state.Looks.Motion);
        if (state.Card is { } card && state.Song != null)
            (_card ??= new DesktopCard(new PlayerView(Look.Card, Send, by => Send("volume", "by", by), at => Send("seek", "at", at)),
                () => Send("open"), (x, y) => Write($"{{\"do\":\"place\",\"x\":{x},\"y\":{y}}}"), Screen)).Show(state, card);
        else
        {
            _card?.Close();
            _card = null;
            if (_source == null) _screenOff = false; // nobody tells it any more
        }
        _timer.IsEnabled = state.Shown || _card != null;
        if (!state.Shown) Hide();
        else
        {
            _view?.Show(state);
            _panel?.View.Show(state);
            if (again) Follow();
        }
        _song?.View.Show(state);
        if (state.Song == null) CloseSong();
        else if (newSong && state.Announce)
        {
            // A moment later: the cover and the next song are known then, and who skips through songs sees only the last one.
            _songTimer.Interval = _song == null ? TimeSpan.FromMilliseconds(300) : TimeSpan.FromSeconds(state.Seconds);
            _songTimer.Stop();
            _songTimer.Start();
        }
    }

    /// <summary>Every two seconds: did the taskbar or the desktop change, can it be seen at all?</summary>
    private void Check()
    {
        if (_state.Shown) Follow(); else LookAround();
        _card?.Look();
    }

    /// <summary>The screen was switched off or on.</summary>
    private void Screen(bool off)
    {
        _screenOff = off;
        Check();
    }

    /// <summary>The small window when the song changes. Not over a full-screen program, and not while the larger player is open.</summary>
    private async void OpenSong()
    {
        _songTimer.Stop();
        if (_screenOff || _panel != null || !_state.Announce || LookAround() < 5) return;
        var second = _state.Looks.Screen == "second";
        var taskbar = _on ?? await Task.Run(() => Taskbar.Read(second));
        if (taskbar == null || taskbar.Height > taskbar.Width || _song != null || _panel != null || _state.Song == null || !_state.Announce) return;
        var window = _song = new AboveWindow(new PlayerView(Look.Song, Send, by => Send("volume", "by", by), _ => { }), 320, focus: false) { Light = taskbar.Light };
        window.View.Show(_state);
        window.View.Root.MouseLeftButtonUp += (_, _) => { CloseSong(read: true); Send("open"); };
        window.Open(taskbar.Window, taskbar.Scale, Left(taskbar));
        _songTimer.Interval = TimeSpan.FromSeconds(Math.Max(1, _state.Seconds));
        _songTimer.Start();
    }

    private void CloseSong(bool read = false)
    {
        if (!read && _song is { Window.IsMouseOver: true } && _state.Song != null) { _songTimer.Interval = TimeSpan.FromSeconds(1); return; } // it is being read
        _songTimer.Stop();
        var song = _song;
        _song = null;
        song?.Close();
    }

    /// <summary>Above the player; without one, where it would be.</summary>
    private Func<int, int> Left(TaskbarState on) => width =>
        GetWindowRect(_source?.Handle ?? IntPtr.Zero, out var player) ? player.Left
        : GetWindowRect(on.Window, out var bar) ? bar.Left + (int)(_at * (bar.Right - bar.Left - width)) : 0;

    /// <summary>May anything move now? 1 = locked, 2 to 4 = something fills the screen or Windows is set to "presentation", and then the taskbar may be seen all the same.</summary>
    private int LookAround()
    {
        if (SHQueryUserNotificationState(out var busy) != 0) busy = 5;
        var saving = GetSystemPowerStatus(out var power) && power.BatterySaver == 1;
        Motion.Still = _screenOff || saving || busy < 5;
        return busy;
    }

    /// <summary>Reads the taskbar on another thread and puts the player where there is room now.</summary>
    private async void Follow()
    {
        if (_reading) return;
        var busy = LookAround();
        foreach (var view in new[] { _view, _panel?.View, _song?.View }) if (view != null) view.Still = Motion.Still;
        if (_view != null && (_screenOff || busy == 1)) return;
        _reading = true;
        try
        {
            var (at, second) = (_at, _state.Looks.Screen == "second");
            var taskbar = await Task.Run(() => Taskbar.Read(second));
            if (!_state.Shown) return;
            if (taskbar != null) Put(taskbar); // not readable just now: stay as it is
            // Dragged, or another screen chosen, while it was read: once more with the new wish.
            if (at != _at || second != (_state.Looks.Screen == "second")) _ = Dispatcher.CurrentDispatcher.BeginInvoke(Follow);
        }
        catch (Exception ex) { _ = Task.Run(() => Console.Error.WriteLine(ex.Message)); Remove(); } // tried again at the next tick
        finally { _reading = false; }
    }

    private (int Wanted, int Least) Widths => Placement.Widths(_state.Looks.Width, _state.Looks.ButtonCount);

    /// <summary>Makes the window if there is none for this taskbar, and moves it to its place. No room: it goes.</summary>
    private void Put(TaskbarState taskbar, bool dragged = false)
    {
        if (taskbar.Edges is not { } edges || Placement.Place(edges, taskbar.Width, taskbar.Scale, _at, Widths) is not { } free) { Hide(); return; }
        var place = (free.X, free.Width, taskbar.Height);
        if (_source is not { IsDisposed: false } || _on is not { } on || on.Window != taskbar.Window || on.Scale != taskbar.Scale)
        {
            Remove();
            _source = new HwndSource(new HwndSourceParameters("NullWave", free.Width, taskbar.Height)
            {
                ParentWindow = taskbar.Window, PositionX = free.X, PositionY = 0, UsesPerPixelTransparency = true,
                WindowStyle = WsChild | WsVisible | WsClipSiblings, ExtendedWindowStyle = WsExNoActivate | WsExToolWindow,
            });
            _source.AddHook(OnMessage);
            _screen = WatchScreen(_source, Screen);
            _view = new PlayerView(Look.Small, Send, by => Send("volume", "by", by), at => Send("seek", "at", at));
            _view.Movable(Drag, () => Send("move", "at", _at), cover => { if (cover) Send("open"); else OpenPanel(); });
            _view.Light = taskbar.Light;
            _view.Show(_state);
            var rise = new TranslateTransform();
            _view.Root.RenderTransform = rise;
            _source.RootVisual = _view.Root;
            _place = _goal = default;
            Motion.To(_view.Root, UIElement.OpacityProperty, 1, Motion.Come, Motion.Even, from: 0);
            Motion.To(rise, TranslateTransform.YProperty, 0, Motion.Come, from: 12);
        }
        else if (_hiding) // it was on its way out
        {
            _hiding = false;
            Motion.To(_view!.Root, UIElement.OpacityProperty, 1, Motion.Leave, Motion.Even);
        }
        _on = taskbar;
        _view!.Light = taskbar.Light;
        if (_panel != null) _panel.Light = taskbar.Light;
        if (_song != null) _song.Light = taskbar.Light;
        if (place == _goal) return;
        _goal = place;
        _glideFrom = (_place.X, _place.Width);
        _glideTime.Restart();
        _glide.IsEnabled = Motion.On && !dragged && _place.Height == place.Height && Placement.SameSide(edges, _place.X, place.X);
        if (!_glide.IsEnabled) Move(place);
    }

    /// <summary>One step of the way to _goal. Windows moves this window, so WPF cannot animate it.</summary>
    private void Glide()
    {
        var part = Math.Min(1, _glideTime.Elapsed.TotalMilliseconds / Motion.Time(Motion.Come).TotalMilliseconds);
        var eased = 1 - Math.Pow(1 - part, 3);
        int Between(int from, int to) => (int)Math.Round(from + (to - from) * eased);
        if (part >= 1 || _source == null) _glide.Stop();
        if (_source != null) Move((Between(_glideFrom.X, _goal.X), Between(_glideFrom.Width, _goal.Width), _goal.Height));
    }

    private void Move((int X, int Width, int Height) place)
    {
        _place = place;
        SetWindowPos(_source!.Handle, IntPtr.Zero, place.X, 0, place.Width, place.Height, SwpNoActivate); // and above the taskbar's own content
    }

    /// <summary>Fades out, then the window goes.</summary>
    private void Hide()
    {
        if (_view is not { } view || _hiding) return;
        ClosePanel();
        _hiding = true;
        Motion.To(view.Root, UIElement.OpacityProperty, 0, Motion.Leave, Motion.Even, done: () => { if (_hiding && _view == view) Remove(); });
    }

    /// <summary>The larger player above the taskbar, for moving inside the song and for the compact player, which has no buttons.</summary>
    private void OpenPanel()
    {
        if (_panel != null) { ClosePanel(back: true); return; }
        if (_on is not { } on || _source == null || _panelClosed.ElapsedMilliseconds < 400) return; // this very click has closed it
        CloseSong();
        var view = new PlayerView(Look.Large, Send, by => Send("volume", "by", by), at => Send("seek", "at", at));
        view.Root.MouseLeftButtonUp += (_, e) => { if (view.IsCover(e.OriginalSource as DependencyObject)) Send("open"); };
        view.Show(_state);
        _panel = new AboveWindow(view, 340, focus: true) { Light = on.Light };
        var window = _panel.Window;
        window.PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) ClosePanel(back: true); };
        window.Closing += (_, e) => // Alt+F4; a window that is closing already must not be closed again when it loses the focus
        {
            if (_panel?.Window != window) return;
            e.Cancel = true;
            window.Dispatcher.BeginInvoke(() => ClosePanel(back: true));
        };
        _panel.Open(on.Window, on.Scale, Left(on));
        window.Activate();
        window.Deactivated += (_, _) => { if (_panel?.Window == window) ClosePanel(); }; // a click anywhere else; only from now on, it can lose the focus while it opens
    }

    /// <summary>back: closed by the user here, so the program from before comes to the front again.</summary>
    private void ClosePanel(bool back = false, bool atOnce = false)
    {
        var panel = _panel;
        _panel = null; // closing it makes it inactive, which comes back here
        if (panel == null) return;
        _panelClosed.Restart();
        panel.Close(atOnce);
        if (back && _front != IntPtr.Zero) SetForegroundWindow(_front);
    }

    /// <summary>Takes the player away at once. The small window stays: it needs no player.</summary>
    public void Remove()
    {
        ClosePanel(atOnce: true);
        _glide.Stop();
        _view?.Stop();
        if (_screen != IntPtr.Zero) UnregisterPowerSettingNotification(_screen);
        _screen = IntPtr.Zero;
        _source?.Dispose();
        (_source, _view, _on, _hiding) = (null, null, null, false);
        _screenOff &= _card != null; // the next window is told again whether the screen is off; the card knows it still
    }

    /// <summary>Says now and at each change whether the screen is off. Give the answer to UnregisterPowerSettingNotification at the end.</summary>
    internal static IntPtr WatchScreen(HwndSource source, Action<bool> off)
    {
        source.AddHook((IntPtr _, int message, IntPtr wParam, IntPtr lParam, ref bool _) =>
        {
            if (message == WmPower && wParam == (IntPtr)PowerSettingChange && Marshal.PtrToStructure<PowerSetting>(lParam) is var setting && setting.Kind == ScreenState) off(setting.Value == 0);
            return IntPtr.Zero;
        });
        return RegisterPowerSettingNotification(source.Handle, ref ScreenState, 0);
    }

    // A click must not take the focus from the program the user works in. In the taskbar Windows takes it away before it asks
    // (WmMouseActivate), so it is given back after the click.
    private IntPtr OnMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == WmMouseMove && wParam == IntPtr.Zero && GetForegroundWindow() is var front && front != IntPtr.Zero && _panel == null) _front = front;
        if (message is WmLeftUp or WmMiddleUp) Dispatcher.CurrentDispatcher.BeginInvoke(() => { if (_front != IntPtr.Zero && _panel == null) SetForegroundWindow(_front); });
        if (message != WmMouseActivate) return IntPtr.Zero;
        handled = true;
        return (IntPtr)MaNoActivate;
    }

    /// <summary>It follows the mouse, but never onto an icon. Says where the drag started, in real pixels.</summary>
    private int Drag(int? to)
    {
        if (to is { } x && _on is { } on && _source is { IsDisposed: false }) // Explorer may end during a drag
        {
            _at = Math.Max(0, Math.Min(1, x / (on.Width - Widths.Wanted * on.Scale)));
            Put(on, dragged: true);
        }
        return _place.X;
    }

    // --- To NullWave: one line of JSON for each click, for example {"do":"next"} or {"do":"seek","at":0.5}. Read in TaskbarPlayer.RunOnceAsync. ---

    private void Send(string command, string name, double value) =>
        Write(string.Format(CultureInfo.InvariantCulture, "{{\"do\":\"{0}\",\"{1}\":{2}}}", command, name, value));

    private void Send(string command)
    {
        if (command is "open" or "menu")
        {
            AllowSetForegroundWindow(_nullWave); // else Windows lets NullWave only blink
            _front = IntPtr.Zero;
        }
        Write($"{{\"do\":\"{command}\"}}");
    }

    /// <summary>Never waits: this thread shares its input with the taskbar, and a hanging NullWave stops reading. Then clicks are lost, nothing else.</summary>
    private void Write(string line) => _said.TryAdd(line);

    /// <summary>The thread that writes, see Write.</summary>
    private void WriteAll()
    {
        try
        {
            using var output = Console.OpenStandardOutput();
            foreach (var line in _said.GetConsumingEnumerable())
            {
                var bytes = Encoding.UTF8.GetBytes(line + "\n");
                output.Write(bytes, 0, bytes.Length);
                output.Flush();
            }
        }
        catch (IOException) { } // NullWave is closing; the input ends too
    }

    // --- Windows ---

    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out Rect rect);
    private static Guid ScreenState = new("6fe69556-704a-47a0-8f24-c28d936fda47"); // GUID_CONSOLE_DISPLAY_STATE: 0 off, 1 on, 2 dimmed
    [StructLayout(LayoutKind.Sequential)] private struct PowerSetting { public Guid Kind; public int Length; public byte Value; }
    [StructLayout(LayoutKind.Sequential)] private struct PowerStatus { public byte Plugged, Battery, Percent, BatterySaver; public int Left, Full; }
    [DllImport("user32.dll")] private static extern IntPtr RegisterPowerSettingNotification(IntPtr window, ref Guid setting, int flags);
    [DllImport("user32.dll")] internal static extern bool UnregisterPowerSettingNotification(IntPtr registration);
    [DllImport("kernel32.dll")] private static extern bool GetSystemPowerStatus(out PowerStatus status);
    [DllImport("shell32.dll")] private static extern int SHQueryUserNotificationState(out int state);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] private static extern bool AllowSetForegroundWindow(uint process);
}
