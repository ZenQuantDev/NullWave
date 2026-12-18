using NullWave.Views.Windows;
using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NullWave.Helpers;
using NullWave.Services;
using NullWave.ViewModels;

namespace NullWave.Views;

/// <summary>Applies controller commands to the active app window; nothing happens while NullWave is in the background.</summary>
public static class GamepadRouter
{
    private static readonly string[] Sections = ["Library", "Playlists", "Radio", "Audiobooks", "FileBrowser"];

    /// <summary>Raised on the UI thread for every controller command and when a controller connects (shows the button hints).</summary>
    public static event Action? Used;

    /// <summary>Connects controller commands to the active window; each command is handled on the UI thread and raises Used (which shows the button hints).</summary>
    public static void Attach(IClassicDesktopStyleApplicationLifetime desktop, MainWindow main)
    {
        GamepadService.Shared.Command += command => Dispatcher.UIThread.Post(() =>
        {
            if (desktop.Windows.FirstOrDefault(w => w.IsActive) is { } active) Apply(command, active, main);
            Used?.Invoke();
        });
        GamepadService.Shared.ControllersChanged += () => Dispatcher.UIThread.Post(() =>
        {
            if (GamepadService.Shared.ControllerName != null) Used?.Invoke();
        });
        desktop.Exit += (_, _) => GamepadService.Shared.SetEnabled(false);
        GamepadService.Shared.SetEnabled(PreferencesService.Shared.Current.ControllerEnabled);
    }

    /// <summary>Runs one controller command: Activate sends Enter, Back sends Escape (and closes a non-main window if nothing used it), directions move focus, shoulder buttons switch section, and shortcuts run on the main window (queue and settings only from there).</summary>
    internal static void Apply(PadCommand command, Window window, MainWindow? main)
    {
        switch (command.Nav)
        {
            case PadNav.Activate: PressKey(window, Key.Enter); break;
            // Back closes Settings, Profile and dialogs unless something inside used it (an open dropdown, an editor).
            case PadNav.Back: if (!PressKey(window, Key.Escape) && window is not MainWindow) window.Close(); break;
            case PadNav.Up: Move(window, Key.Up, NavigationDirection.Up); break;
            case PadNav.Down: Move(window, Key.Down, NavigationDirection.Down); break;
            case PadNav.Left: Move(window, Key.Left, NavigationDirection.Left); break;
            case PadNav.Right: Move(window, Key.Right, NavigationDirection.Right); break;
            case PadNav.PreviousSection: SwitchSection(window, -1); break;
            case PadNav.NextSection: SwitchSection(window, 1); break;
        }

        if (command.Action is not { } action || main == null) return;
        // Queue and Settings only make sense from the main window; playback works from any app window.
        if (action is KeyAction.ToggleQueue or KeyAction.OpenSettings && window != main) return;
        main.RunShortcut(action);
    }

    private static Interactive Focused(Window window) => window.FocusManager?.GetFocusedElement() as Interactive ?? window;

    /// <summary>KeyDown + KeyUp on the focused element, the same routes real keyboard input takes.</summary>
    private static bool PressKey(Window window, Key key)
    {
        var target = Focused(window);
        var down = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key, Source = target };
        target.RaiseEvent(down);
        target.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = key, Source = target });
        return down.Handled;
    }

    private static void Move(Window window, Key key, NavigationDirection direction)
    {
        var focused = Focused(window);
        // Left/Right are seek shortcuts in the main window, so only controls that use them get the key.
        var sendKey = key is Key.Up or Key.Down
            || (focused as Visual)?.GetSelfAndVisualAncestors().Any(a => a is Slider or ComboBox or MenuItem) == true;
        if (focused != window && sendKey && PressKey(window, key)) return;
        if (window.FocusManager is not FocusManager focus) return;
        if (focused == window) { if (!FocusMainList(window)) focus.TryMoveFocus(NavigationDirection.Next); }
        else focus.TryMoveFocus(direction, new FindNextElementOptions { SearchRoot = TopLevel.GetTopLevel((Visual)focused) });
    }

    // Nothing focused yet: start on the biggest list in view (the tracks), at the selected row, instead of the first tab stop.
    /// <summary>Focuses the biggest visible list with items (the track list) at its selected row; false when there is none.</summary>
    internal static bool FocusMainList(Window window)
    {
        var list = window.GetVisualDescendants().OfType<ListBox>()
            .Where(l => l.IsEffectivelyVisible && l.ItemCount > 0)
            .MaxBy(l => l.Bounds.Width * l.Bounds.Height);
        if (list is null) return false;
        var index = Math.Max(0, list.SelectedIndex);
        list.ScrollIntoView(index);
        return list.ContainerFromIndex(index)?.Focus(NavigationMethod.Directional) == true;
    }

    private static void SwitchSection(Window window, int step)
    {
        if (window is SettingsWindow settings) { settings.SwitchTab(step); return; }
        // Other windows with tabs (Profile): the shoulders switch tabs.
        if (window is not MainWindow && window.GetVisualDescendants().OfType<TabControl>().FirstOrDefault() is { ItemCount: > 0 } tabs)
        {
            tabs.SelectedIndex = (tabs.SelectedIndex + step + tabs.ItemCount) % tabs.ItemCount;
            return;
        }
        if (window.DataContext is not MainViewModel vm || window is not MainWindow main) return;
        var index = Math.Max(0, Array.IndexOf(Sections, vm.CurrentPage));
        main.RunShortcut(Sections[(index + step + Sections.Length) % Sections.Length] switch
        {
            "Playlists" => KeyAction.ShowPlaylists,
            "Radio" => KeyAction.ShowRadio,
            "Audiobooks" => KeyAction.ShowAudiobooks,
            "FileBrowser" => KeyAction.ShowFileBrowser,
            _ => KeyAction.ShowLibrary,
        });
    }
}
