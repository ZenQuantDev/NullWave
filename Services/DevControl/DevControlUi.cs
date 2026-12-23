using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Input;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using NullWave.Helpers;

namespace NullWave.Services.DevControl;

/// <summary>Commands that look at or act on the controls on screen, so a test needs no screenshot and no mouse.</summary>
public sealed partial class DevControlCommands
{
    // Menus and flyouts open in their own top level, which the window list does not contain.
    private static readonly List<WeakReference<PopupRoot>> Popups = new();

    /// <summary>Remembers each menu or flyout that opens, so it can be found and photographed later.</summary>
    public static void TrackPopups() =>
        Control.LoadedEvent.AddClassHandler<PopupRoot>((popup, _) =>
        {
            Popups.RemoveAll(p => !p.TryGetTarget(out var t) || ReferenceEquals(t, popup));
            Popups.Add(new WeakReference<PopupRoot>(popup));
        });

    private static IEnumerable<PopupRoot> OpenPopups() =>
        Popups.Select(r => r.TryGetTarget(out var p) ? p : null).Where(p => p is { IsVisible: true }).Select(p => p!);

    private static IEnumerable<TopLevel> Roots()
    {
        foreach (var window in Windows()) yield return window;
        foreach (var reference in Popups)
            if (reference.TryGetTarget(out var popup) && popup.IsVisible) yield return popup;
    }

    private static List<Control> VisibleControls(IEnumerable<TopLevel> roots) =>
        roots.SelectMany(r => r.GetVisualDescendants().OfType<Control>().Prepend(r))
            .Where(c => c.IsEffectivelyVisible).ToList();

    private static bool IsInteractive(Control c) =>
        c is Button or TextBox or ComboBox or Slider or ListBoxItem or TabItem or MenuItem; // toggles are Buttons

    private static string? TextOf(Control c)
    {
        var text = c switch
        {
            TextBlock block => block.Text,
            TextBox box => box.PasswordChar != default ? "<hidden>" : box.Text,
            ContentControl { Content: string content } => content,
            _ => string.Join(" | ", c.GetVisualDescendants().OfType<TextBlock>()
                    .Where(t => t.IsEffectivelyVisible && !string.IsNullOrWhiteSpace(t.Text)).Select(t => t.Text).Take(4)),
        };
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    /// <summary>A text box that may hold a key or password: its text is neither returned nor overwritten.</summary>
    private bool IsSecretBox(TextBox box) =>
        box.PasswordChar != default
        || (_vm?.Settings.CurrentSettingsPage == "ApiKeys" && TopLevel.GetTopLevel(box) is Views.Windows.SettingsWindow)
        || IsSecretSetting($"{box.Name} {AutomationProperties.GetAutomationId(box)} {AutomationProperties.GetName(box)}");

    private object Controls(string kind, string? filter, string? windowName, int limit)
    {
        var roots = windowName == null ? Roots() : [FindWindow(windowName) ?? throw new DevCommandException($"no open window '{windowName}'")];
        var items = VisibleControls(roots)
            .Where(c => kind switch
            {
                "interactive" => IsInteractive(c),
                "text" => c is TextBlock,
                "image" => c is Image or Material.Icons.Avalonia.MaterialIcon,
                _ => IsInteractive(c) || c is TextBlock or Image || AutomationProperties.GetName(c) != null,
            })
            .Select(c =>
            {
                var top = TopLevel.GetTopLevel(c);
                var origin = top == null ? default : c.TranslatePoint(default, top) ?? default;
                return new
                {
                    type = c.GetType().Name,
                    name = c.Name,
                    automation = AutomationProperties.GetAutomationId(c) ?? AutomationProperties.GetName(c),
                    text = c is TextBox box && IsSecretBox(box) ? "<hidden>" : TextOf(c),
                    tooltip = ToolTip.GetTip(c) as string,
                    enabled = c.IsEffectivelyEnabled,
                    isChecked = (c as ToggleButton)?.IsChecked,
                    window = top?.GetType().Name,
                    bounds = new[] { Math.Round(origin.X), Math.Round(origin.Y), Math.Round(c.Bounds.Width), Math.Round(c.Bounds.Height) },
                    hasSource = c is Image image ? image.Source != null : (bool?)null,
                };
            })
            .Where(i => filter == null || new[] { i.type, i.name, i.automation, i.text, i.tooltip }
                .Any(v => v?.Contains(filter, StringComparison.OrdinalIgnoreCase) == true))
            .ToList();
        return new { total = items.Count, controls = items.Take(limit).ToArray() };
    }

    private object SetText(string target, string text)
    {
        var control = FindControl(target);
        var box = control as TextBox ?? control.GetVisualDescendants().OfType<TextBox>().FirstOrDefault()
                  ?? throw new DevCommandException($"'{target}' has no TextBox");
        if (IsSecretBox(box)) throw new DevCommandException("refused: that box may hold a secret");
        box.Focus();
        box.Text = text;
        return new { target, text = box.Text };
    }

    private static async Task<object?> ResizeWindow(string? windowName, double? width, double? height, string? state)
    {
        var window = (windowName == null ? MainWindow() : FindWindow(windowName))
                     ?? throw new DevCommandException($"no open window '{windowName}'");
        switch (state?.ToLowerInvariant())
        {
            case null: break;
            case "normal": window.WindowState = WindowState.Normal; break;
            case "maximized": window.WindowState = WindowState.Maximized; break;
            case "close": window.Close(); return new { closed = window.GetType().Name };
            default: throw new DevCommandException("state must be normal, maximized or close");
        }
        if (width != null || height != null)
        {
            window.WindowState = WindowState.Normal;
            if (width is { } w) window.Width = w;
            if (height is { } h) window.Height = h;
        }
        await Task.Delay(300); // the OS applies the new size, then layout runs
        return new { window = window.GetType().Name, state = window.WindowState.ToString(), width = window.Bounds.Width, height = window.Bounds.Height };
    }

    /// <summary>Queues what the next file or folder picker returns, instead of opening the OS dialog.</summary>
    private static object Pick(JsonElement args)
    {
        if (!args.TryGetProperty("paths", out var list) || list.ValueKind != JsonValueKind.Array)
            throw new DevCommandException("missing \"paths\" (array; empty = cancel)");
        var paths = list.EnumerateArray().Select(p => Path.GetFullPath(p.GetString() ?? "")).ToArray();
        // A queued path may be written to, so it is held to the same places as screenshots.
        if (paths.Any(p => !IsUnder(p, NullWavePaths.DataDir) && !IsUnder(p, Path.GetTempPath())))
            throw new DevCommandException("pick paths must be under the data dir or the temp dir");
        DevPicker.Enqueue(paths);
        return new { queued = paths };
    }

    private static readonly string[] DestructiveLabels = ["Удал", "Очист", "Сброс", "Стереть"];

    /// <summary>The same check as IsDestructiveName for the text on a button, in English and Russian.</summary>
    internal static bool IsDestructiveLabel(string? label) =>
        label != null && (IsDestructiveName(label) || DestructiveLabels.Any(w => label.Contains(w, StringComparison.OrdinalIgnoreCase)));

    // shortcut: judged by command name and English/Russian label; a destructive control with neither (an icon
    // wired in code-behind) still gets through. Mark such controls if one appears.
    private void RefuseDestructiveClick(Control control, string id)
    {
        if (_isScratchHome()) return;
        var command = (control as ICommandSource)?.Command;
        if (IsDestructiveLabel(id) || IsDestructiveLabel(TextOf(control)) || IsDestructiveLabel(control.Name)
            || IsDestructiveLabel(ToolTip.GetTip(control) as string) || (command != null && IsDestructiveLabel(CommandName(command))))
            throw new DevCommandException(ScratchRefusal);
    }

    /// <summary>The view model property a button is bound to, e.g. "DeleteTrackCommand", whatever the language.</summary>
    private string? CommandName(ICommand command)
    {
        var owners = Vm.GetType().GetProperties().Where(p => p.PropertyType.Name.EndsWith("ViewModel"))
            .Select(p => p.GetValue(Vm)).Prepend(Vm);
        return owners.OfType<object>()
            .SelectMany(o => o.GetType().GetProperties()
                .Where(p => typeof(ICommand).IsAssignableFrom(p.PropertyType) && ReferenceEquals(p.GetValue(o), command)))
            .FirstOrDefault()?.Name;
    }

    private static void DoubleTap(Control control)
    {
        var top = TopLevel.GetTopLevel(control) ?? throw new DevCommandException("control is not on screen");
        var centre = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), top) ?? default;
        var pointer = new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, true);
        var last = new PointerEventArgs(InputElement.PointerMovedEvent, control, pointer, top, centre, 0,
            PointerPointProperties.None, KeyModifiers.None);
        control.RaiseEvent(new TappedEventArgs(InputElement.DoubleTappedEvent, last));
    }
}
