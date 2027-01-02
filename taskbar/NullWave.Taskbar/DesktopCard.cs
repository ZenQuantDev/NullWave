using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace NullWave.Taskbar;

/// <summary>
/// The song on the Windows desktop, behind all windows. Its window is owned by the desktop's (Progman): so it stays when the user presses Win+D,
/// where every other window goes away. It shares its input with Explorer then, so nothing here may be slow.
/// </summary>
internal sealed class DesktopCard
{
    private readonly PlayerView _view;
    private readonly Window _window;
    private readonly Border _border;
    private readonly ScaleTransform _size = new();
    private readonly IntPtr _watch; // the registration that tells whether the screen is off
    private readonly SolidColorBrush _back = new(Colors.Transparent), _edge = new(Colors.Transparent);
    private CardLooks _looks = new();
    private string? _colour; // of the cover
    private List<(int Left, int Top, int Right, int Bottom)> _icons = [], _screens = []; // as last seen
    private int _seen;       // calls of Look
    private (double? X, double? Y) _at; // the newest word is the last drag or a change in NullWave
    private bool _dragging, _closed, _light;

    /// <summary>placed: where it was dragged, in real pixels. off: the screen is switched off or on.</summary>
    public DesktopCard(PlayerView view, Action open, Action<int, int> placed, Action<bool> off)
    {
        _view = view;
        _border = new Border
        {
            Width = 340, CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), LayoutTransform = _size,
            Background = _back, BorderBrush = _edge, Child = view.Root,
        };
        _window = new Window
        {
            Title = "NullWave card", WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, ShowInTaskbar = false,
            ResizeMode = ResizeMode.NoResize, SizeToContent = SizeToContent.WidthAndHeight, Left = -20000, Top = 0, Content = _border, ShowActivated = false, Opacity = 0,
        };
        _window.SourceInitialized += (_, _) => SetWindowLongPtr(Handle, ExtendedStyle, (IntPtr)(GetWindowLongPtr(Handle, ExtendedStyle).ToInt64() | NoActivate | ToolWindow));
        _window.SizeChanged += (_, _) => _window.Dispatcher.BeginInvoke(Place);
        view.Root.MouseLeftButtonDown += (_, e) =>
        {
            var cover = view.IsCover(e.OriginalSource as DependencyObject);
            if (!_looks.Locked && Drag() is { } to) placed(to.X, to.Y);
            else if (cover && !_closed) open();
        };
        new WindowInteropHelper(_window).EnsureHandle();
        _watch = TaskbarWindow.WatchScreen(HwndSource.FromHwnd(Handle)!, off);
    }

    private IntPtr Handle => new WindowInteropHelper(_window).Handle;

    /// <summary>A new state from NullWave; the first one opens the card.</summary>
    public void Show(PlayerState state, CardLooks looks)
    {
        if ((looks.X, looks.Y) != (_looks.X, _looks.Y) || !_window.IsVisible) _at = (looks.X, looks.Y); // a message sent before a drag was known says the old place again
        var again = looks.Back != _looks.Back || state.Colour != _colour || !_window.IsVisible;
        (_looks, _colour) = (looks, state.Colour);
        _size.ScaleX = _size.ScaleY = looks.Size switch { "small" => 0.85, "large" => 1.3, _ => 1 };
        if (again) Colours();
        _view.Show(state);
        if (_window.IsVisible) { Place(); return; }
        _window.Show();
        Look();
        _view.Still = Motion.Still; // Windows does not find it while it is still transparent
        Appear();
    }

    /// <summary>It waits for the icons, so that it does not come up over them and jump away; but not for an Explorer that hangs.</summary>
    private async void Appear()
    {
        await Task.WhenAny(ReadIcons(), Task.Delay(1000));
        if (!_closed) Motion.To(_window, UIElement.OpacityProperty, 1, Motion.Come, Motion.Even, from: 0);
    }

    private async Task ReadIcons()
    {
        _icons = await DesktopIcons.ReadAsync();
        Place();
    }

    /// <summary>Every two seconds: is it where it belongs, and can it be seen at all?</summary>
    public void Look()
    {
        if (_closed || _dragging) return;
        var desktop = FindWindow("Progman", null);
        if (desktop != IntPtr.Zero && GetWindow(Handle, Owner) != desktop) // new, or Explorer was started again
        {
            SetWindowLongPtr(Handle, OwnerOf, desktop);
            Down();
        }
        if (_light != Taskbar.Light) Colours();
        Place();
        var covered = Covered();
        _view.Still = Motion.Still || covered;
        if (++_seen % 30 == 0 && !covered) _ = ReadIcons(); // once a minute: Windows does not say that there is a new icon
    }

    /// <summary>Fades out, then the window goes.</summary>
    public void Close()
    {
        if (_closed) return;
        _closed = true;
        TaskbarWindow.UnregisterPowerSettingNotification(_watch);
        _window.IsHitTestVisible = false;
        Motion.To(_window, UIElement.OpacityProperty, 0, Motion.Leave, Motion.Even, done: () => { _view.Stop(); _window.Close(); });
    }

    /// <summary>Light or dark as the taskbar, and the background the user chose. Without one the text is white with a shadow, which can be read on any wallpaper.</summary>
    private void Colours()
    {
        _light = Taskbar.Light;
        var bare = _looks.Back == "none";
        (_view.Light, _view.Bare) = (_light && !bare, bare);
        var plain = (byte)(_light ? 0xF3 : 0x2B);
        byte Mix(byte part) => (byte)(plain * 0.65 + part * 0.35);
        Motion.To(_back, _looks.Back switch
        {
            "none" => Color.FromArgb(1, 0x80, 0x80, 0x80), // nearly invisible: a fully transparent place lets the click through
            "glass" => Color.FromArgb(0x99, plain, plain, plain),
            "cover" when PlayerView.Colour(_colour) is { } c => Color.FromRgb(Mix(c.R), Mix(c.G), Mix(c.B)),
            _ => Color.FromRgb(plain, plain, plain),
        }, Motion.Blend);
        Motion.To(_edge, Color.FromArgb((byte)(bare ? 0 : 0x40), 0x80, 0x80, 0x80), Motion.Blend);
    }

    /// <summary>Windows moves it until the button is released. Null: it was only a click.</summary>
    private (int X, int Y)? Drag()
    {
        if (!GetWindowRect(Handle, out var before)) return null;
        _dragging = true;
        try { _window.DragMove(); }
        catch (InvalidOperationException) { } // the button is up already
        finally { _dragging = false; }
        if (_closed || !GetWindowRect(Handle, out var after) || (after.Left, after.Top) == (before.Left, before.Top)) return null;
        _at = (after.Left, after.Top);
        Down();
        Place();
        if (!GetWindowRect(Handle, out var end)) return null;
        _at = (end.Left, end.Top);
        _ = ReadIcons(); // they may have changed since the last look
        return (end.Left, end.Top);
    }

    /// <summary>Behind all other windows.</summary>
    private void Down() => SetWindowPos(Handle, Bottom, 0, 0, 0, 0, NoSize | NoMove | DoNotActivate);

    /// <summary>Where the user left it, wholly on a screen and not over an icon, else the nearest such place. When its screen is back, or the icon gone, there again.</summary>
    private void Place()
    {
        if (_closed || _dragging || !GetWindowRect(Handle, out var now)) return;
        var screens = Screens();
        if (screens.Count == 0) return;
        if (!screens.SequenceEqual(_screens)) // Windows moves the icons then
        {
            var first = _screens.Count == 0;
            _screens = screens;
            if (!first) _ = ReadIcons();
        }
        var scale = VisualTreeHelper.GetDpi(_window).DpiScaleX;
        var (width, height, gap) = (now.Right - now.Left, now.Bottom - now.Top, (int)(24 * scale));
        var (x, y) = _at is { X: { } left, Y: { } top } ? (Whole(left), Whole(top)) : (screens[0].Right - width - gap, screens[0].Top + gap);
        var to = Placement.Clear(x, y, width, height, (int)(8 * scale), screens, _icons);
        if (to != (now.Left, now.Top)) SetWindowPos(Handle, IntPtr.Zero, to.X, to.Y, 0, 0, NoSize | NoOrder | DoNotActivate);
    }

    private static int Whole(double pixels) => (int)Math.Max(-100000, Math.Min(100000, pixels)); // from a file the user can change

    /// <summary>Other windows lie over all of nine places of it: then nothing moves here, which saves power.</summary>
    private bool Covered()
    {
        if (!GetWindowRect(Handle, out var r)) return true;
        const int edge = 14; // the corners are round
        foreach (var x in new[] { r.Left + edge, (r.Left + r.Right) / 2, r.Right - edge })
            foreach (var y in new[] { r.Top + edge, (r.Top + r.Bottom) / 2, r.Bottom - edge })
                if (WindowFromPoint(new Point32 { X = x, Y = y }) == Handle) return false;
        return true;
    }

    /// <summary>The main screen first. Its place does not tell it: with the taskbar at the top or left, the free part starts beside 0,0.</summary>
    private static List<(int Left, int Top, int Right, int Bottom)> Screens()
    {
        var found = new List<(int, int, int, int)>();
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (screen, _, _, _) =>
        {
            var info = new ScreenInfo { Size = Marshal.SizeOf<ScreenInfo>() };
            if (GetMonitorInfo(screen, ref info)) found.Insert((info.Flags & 1) != 0 ? 0 : found.Count, (info.Work.Left, info.Work.Top, info.Work.Right, info.Work.Bottom));
            return true;
        }, IntPtr.Zero);
        return found;
    }

    private const int ExtendedStyle = -20, OwnerOf = -8;
    private const long NoActivate = 0x08000000, ToolWindow = 0x80;
    private const uint NoSize = 0x1, NoMove = 0x2, NoOrder = 0x4, DoNotActivate = 0x10, Owner = 4;
    private static readonly IntPtr Bottom = (IntPtr)1;
    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct Point32 { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] private struct ScreenInfo { public int Size; public Rect Screen, Work; public uint Flags; }
    private delegate bool ScreenFound(IntPtr screen, IntPtr context, IntPtr rect, IntPtr data);
    [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(IntPtr context, IntPtr clip, ScreenFound found, IntPtr data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(IntPtr screen, ref ScreenInfo info);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out Rect rect);
    [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(Point32 at);
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr window, uint which);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string type, string? name);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr(IntPtr window, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern IntPtr SetWindowLongPtr(IntPtr window, int index, IntPtr value);
}
