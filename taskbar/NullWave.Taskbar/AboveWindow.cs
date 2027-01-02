using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace NullWave.Taskbar;

/// <summary>A window above the taskbar: the larger player, and the small window when the song changes. It rises out of the taskbar and sinks back.</summary>
internal sealed class AboveWindow
{
    private const int Gap = 12; // at 100%; part of the window, so that it has room to rise
    private readonly Border _border;
    private readonly TranslateTransform _move = new();

    /// <summary>focus: false = it never takes the keyboard from the program the user works in.</summary>
    public AboveWindow(PlayerView view, double width, bool focus)
    {
        View = view;
        _border = new Border
        {
            Width = width, CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Margin = new Thickness(0, Gap, 0, Gap), RenderTransform = _move,
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x40, 0x80, 0x80, 0x80)), Child = view.Root,
        };
        Window = new Window
        {
            Title = "NullWave", WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, ShowInTaskbar = false, Topmost = true,
            ResizeMode = ResizeMode.NoResize, SizeToContent = SizeToContent.WidthAndHeight, Left = -20000, Top = 0, Content = _border, ShowActivated = focus, Opacity = 0,
        };
        if (!focus) Window.SourceInitialized += (_, _) => SetWindowLong(Handle, ExtendedStyle, GetWindowLong(Handle, ExtendedStyle) | NoActivate | ToolWindow);
    }

    public PlayerView View { get; }
    public Window Window { get; }
    private IntPtr Handle => new WindowInteropHelper(Window).Handle;

    /// <summary>The taskbar is light: dark text on a light window.</summary>
    public bool Light
    {
        set
        {
            View.Light = value;
            _border.Background = new SolidColorBrush(value ? Color.FromRgb(0xF3, 0xF3, 0xF3) : Color.FromRgb(0x2B, 0x2B, 0x2B));
        }
    }

    /// <summary>left: where it should begin, from the width of this window; it stays on the screen of the taskbar.</summary>
    public void Open(IntPtr taskbar, double scale, Func<int, int> left)
    {
        void Place()
        {
            if (!GetWindowRect(taskbar, out var bar) || !GetWindowRect(Handle, out var size)) return;
            var (gap, width, height) = ((int)(Gap * scale), size.Right - size.Left, size.Bottom - size.Top);
            var y = bar.Top - height >= 0 ? bar.Top - height : bar.Bottom; // below a taskbar that is at the top
            SetWindowPos(Handle, IntPtr.Zero, Math.Max(bar.Left + gap, Math.Min(left(width), bar.Right - gap - width)), y, 0, 0, NoSize | DoNotActivate);
            Window.UpdateLayout();
        }
        Window.Show();
        Place();
        Place(); // on the way to this screen it can change its size, when the screens have different scales
        Window.SizeChanged += (_, _) => Window.Dispatcher.BeginInvoke(Place); // after the radio comes a song: the line needs room
        Motion.To(Window, UIElement.OpacityProperty, 1, Motion.Leave, Motion.Even, from: 0);
        Motion.To(_move, TranslateTransform.YProperty, 0, Motion.Come, from: Gap);
    }

    /// <summary>Sinks back and goes. atOnce: without the movement, when this program ends or the taskbar is gone.</summary>
    public void Close(bool atOnce = false)
    {
        void End() { View.Stop(); Window.Close(); }
        if (atOnce) { End(); return; }
        Window.IsHitTestVisible = false;
        Motion.To(_move, TranslateTransform.YProperty, Gap / 2.0, Motion.Leave);
        Motion.To(Window, UIElement.OpacityProperty, 0, Motion.Leave, Motion.Even, done: End);
    }

    private const int ExtendedStyle = -20, NoActivate = 0x08000000, ToolWindow = 0x80;
    private const uint NoSize = 0x1, DoNotActivate = 0x10;
    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out Rect rect);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr window, int index);
    [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr window, int index, int value);
}
