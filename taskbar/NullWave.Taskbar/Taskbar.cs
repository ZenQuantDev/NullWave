using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using Microsoft.Win32;

namespace NullWave.Taskbar;

/// <summary>A taskbar as it is now. Edges is null when the player cannot be there (a taskbar at the side).</summary>
internal sealed record TaskbarState(IntPtr Window, int Width, int Height, double Scale, bool Light, (int, int, int, int)? Edges);

/// <summary>Asks Windows about the taskbar: where it is, how large, light or dark, and where its icons are.</summary>
internal static class Taskbar
{
    /// <summary>Windows' own colours are light.</summary>
    public static bool Light => Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "SystemUsesLightTheme", 0) is 1;

    /// <summary>Call off the UI thread: Explorer may answer slowly. Null: no taskbar, or its icons could not be read just now. screen: 0 = the main one; 1 = the second, and so on, from left to right; the main one when there is no such taskbar.</summary>
    public static TaskbarState? Read(int screen)
    {
        try
        {
            var window = screen > 0 ? Others().ElementAtOrDefault(screen - 1) : IntPtr.Zero;
            if (window == IntPtr.Zero) window = FindWindow("Shell_TrayWnd", null);
            if (window == IntPtr.Zero || !GetWindowRect(window, out var bar)) return null;
            var (width, height) = (bar.Right - bar.Left, bar.Bottom - bar.Top);
            var scale = GetDpiForWindow(window) / 96.0;
            if (height > width) return new(window, width, height, scale, Light, null);

            var trayLeft = GetWindowRect(FindWindowEx(window, IntPtr.Zero, "TrayNotifyWnd", null), out var tray) ? tray.Left - bar.Left : width;
            // The icons have no windows of their own in Windows 11; screen readers can see them, and so can we. All in one question.
            var wanted = new CacheRequest { AutomationElementMode = AutomationElementMode.None };
            wanted.Add(AutomationElement.AutomationIdProperty);
            wanted.Add(AutomationElement.BoundingRectangleProperty);
            // Only the part of Windows 11 with the icons: the whole taskbar holds our own window too and costs four times as much.
            var icons = FindWindowEx(window, IntPtr.Zero, "Windows.UI.Composition.DesktopWindowContentBridge", null);
            using var me = Process.GetCurrentProcess();
            var others = new AndCondition(new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button),
                new NotCondition(new PropertyCondition(AutomationElement.ProcessIdProperty, me.Id))); // our own buttons are no icons
            var bars = AutomationElement.FromHandle(icons == IntPtr.Zero ? window : icons); // before Activate: an element made inside it has no handle to ask with
            AutomationElementCollection found;
            using (wanted.Activate())
                found = bars.FindAll(TreeScope.Descendants, others);
            if (found.Count == 0) return null; // the icons are not known: never guess over them
            var buttons = found.Cast<AutomationElement>().Select(b => b.Cached).Where(b => !b.BoundingRectangle.IsEmpty)
                .Select(b => (b.AutomationId, (int)b.BoundingRectangle.Left - bar.Left, (int)b.BoundingRectangle.Right - bar.Left))
                .Concat(Guests(window, bar, me.Id));
            return Placement.Edges(buttons, trayLeft) is { } edges ? new(window, width, height, scale, Light, edges) : null;
        }
        catch (Exception ex) // Explorer may be starting, ending or hanging, and each fails in its own way; asked again in two seconds
        {
            Console.Error.WriteLine(ex.Message);
            return null;
        }
    }

    /// <summary>The taskbars of the other screens. Windows lists them in any order, so their place decides: the numbers stay when it starts again.</summary>
    private static IEnumerable<IntPtr> Others()
    {
        var found = new List<(IntPtr Window, Rect At)>();
        for (var w = IntPtr.Zero; (w = FindWindowEx(IntPtr.Zero, w, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero;)
            if (GetWindowRect(w, out var at)) found.Add((w, at));
        return found.OrderBy(t => t.At.Left).ThenBy(t => t.At.Top).Select(t => t.Window);
    }

    /// <summary>Windows that other programs (FluentFlyout and the like) have put into the taskbar: they keep their place.</summary>
    private static List<(string, int, int)> Guests(IntPtr taskbar, Rect bar, int me)
    {
        var guests = new List<(string, int, int)>();
        GetWindowThreadProcessId(taskbar, out var explorer);
        for (var w = FindWindowEx(taskbar, IntPtr.Zero, null, null); w != IntPtr.Zero; w = FindWindowEx(taskbar, w, null, null))
        {
            GetWindowThreadProcessId(w, out var owner);
            if (owner == explorer || owner == me || !IsWindowVisible(w) || !GetWindowRect(w, out var place)) continue;
            var (left, right) = (place.Left - bar.Left, place.Right - bar.Left);
            if (GetWindowRgnBox(w, out var seen) > 1) (left, right) = (left + seen.Left, left + seen.Right); // cut to the part that is seen
            if (right > left && right - left < (bar.Right - bar.Left) / 2) guests.Add(("", left, right)); // a cover over the whole taskbar says nothing
        }
        return guests;
    }

    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out int process);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] private static extern int GetWindowRgnBox(IntPtr window, out Rect box);
    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string type, string? name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string? type, string? name);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out Rect rect);
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr window);
}