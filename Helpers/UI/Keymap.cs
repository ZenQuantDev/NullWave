using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Avalonia.Input;
using Serilog;

namespace NullWave.Helpers;

/// <summary>Where a shortcut is listened for. Conflicts are checked inside one scope only.</summary>
public enum KeyScope { Main, Queue, Settings }

/// <summary>One Help tab line: the gestures and the localized action name.</summary>
public sealed record ShortcutRow(string Keys, string Label);

/// <summary>Stable shortcut ids: the names are the keys in keymap.json and the "Shortcut_" locale keys.</summary>
public enum KeyAction
{
    PlayPause, NextTrack, PreviousTrack, SeekBack, SeekForward, SeekBack30, SeekForward30,
    VolumeUp, VolumeDown, Mute,
    FocusSearch, ClearSearch, ToggleSidebar, ToggleMenuBar, Fullscreen, PerfOverlay, CommandPalette,
    OpenSettings, ShowShortcuts, ToggleQueue,
    ShowLibrary, ShowPlaylists, ShowRadio, ShowAudiobooks, ShowFileBrowser,
    QueueMoveUp, QueueMoveDown, QueueRemove, QueueSave,
    SettingsNextTab, SettingsPrevTab,
}

/// <summary>
/// Keyboard shortcuts: defaults in code, overrides from keymap.json (read once at start-up).
/// Bad entries keep the default and log a warning; when two actions share a gesture the first keeps it.
/// </summary>
public sealed class Keymap
{
    private sealed record Def(KeyAction Action, KeyScope Scope, bool InText, string[] Gestures);

    // Table order is the Help tab order. InText: also fires while a text box has focus.
    private static readonly Def[] Defaults =
    [
        new(KeyAction.PlayPause, KeyScope.Main, false, ["Space"]),
        new(KeyAction.NextTrack, KeyScope.Main, false, ["N", "Ctrl+Right"]),
        new(KeyAction.PreviousTrack, KeyScope.Main, false, ["P", "Ctrl+Left"]),
        new(KeyAction.SeekBack, KeyScope.Main, false, ["Left"]),
        new(KeyAction.SeekForward, KeyScope.Main, false, ["Right"]),
        new(KeyAction.SeekBack30, KeyScope.Main, false, ["Shift+Left"]),
        new(KeyAction.SeekForward30, KeyScope.Main, false, ["Shift+Right"]),
        new(KeyAction.VolumeUp, KeyScope.Main, false, ["Ctrl+Up"]),
        new(KeyAction.VolumeDown, KeyScope.Main, false, ["Ctrl+Down"]),
        new(KeyAction.Mute, KeyScope.Main, false, ["M"]),
        new(KeyAction.FocusSearch, KeyScope.Main, true, ["Ctrl+L", "Ctrl+F"]),
        new(KeyAction.ClearSearch, KeyScope.Main, true, ["Escape"]),
        new(KeyAction.ToggleSidebar, KeyScope.Main, true, ["Ctrl+B"]),
        new(KeyAction.ToggleMenuBar, KeyScope.Main, true, ["LeftAlt", "RightAlt", "F10", "Alt+F10"]),
        new(KeyAction.Fullscreen, KeyScope.Main, true, ["F11", "Alt+Enter"]),
        new(KeyAction.PerfOverlay, KeyScope.Main, true, ["F3"]),
        new(KeyAction.CommandPalette, KeyScope.Main, true, ["Ctrl+K", "Ctrl+Shift+P"]),
        new(KeyAction.OpenSettings, KeyScope.Main, true, ["Ctrl+OemComma"]),
        new(KeyAction.ShowShortcuts, KeyScope.Main, true, ["F1"]),
        new(KeyAction.ShowLibrary, KeyScope.Main, false, ["Ctrl+1"]),
        new(KeyAction.ShowPlaylists, KeyScope.Main, false, ["Ctrl+3"]),
        new(KeyAction.ShowRadio, KeyScope.Main, false, ["Ctrl+4"]),
        new(KeyAction.ShowAudiobooks, KeyScope.Main, false, ["Ctrl+5"]),
        new(KeyAction.ShowFileBrowser, KeyScope.Main, false, ["Ctrl+6"]),
        new(KeyAction.ToggleQueue, KeyScope.Main, false, ["Ctrl+2"]),
        new(KeyAction.QueueMoveUp, KeyScope.Queue, false, ["Alt+Up"]),
        new(KeyAction.QueueMoveDown, KeyScope.Queue, false, ["Alt+Down"]),
        new(KeyAction.QueueRemove, KeyScope.Queue, false, ["Delete"]),
        new(KeyAction.QueueSave, KeyScope.Queue, false, ["Ctrl+S"]),
        new(KeyAction.SettingsNextTab, KeyScope.Settings, true, ["Ctrl+Tab"]),
        new(KeyAction.SettingsPrevTab, KeyScope.Settings, true, ["Ctrl+Shift+Tab"]),
    ];

    private static readonly Dictionary<KeyAction, Def> DefByAction = Defaults.ToDictionary(d => d.Action);
    private static Keymap? _current;

    private readonly Dictionary<(KeyScope, Key, KeyModifiers), KeyAction> _map = new();
    private readonly Dictionary<KeyAction, List<KeyGesture>> _bindings = new();

    private readonly HashSet<KeyAction> _overridden = new();

    /// <summary>Problems found while loading (each one is also logged).</summary>
    public List<string> Warnings { get; } = new();

    /// <summary>The user's keymap, read once from keymap.json in the data dir (restart to reload).</summary>
    public static Keymap Current => _current ??= Load(NullWavePaths.KeymapPath);

    /// <summary>Loads the shortcuts from keymap.json; a missing or unreadable file gives the defaults.</summary>
    public static Keymap Load(string path)
    {
        string? json = null;
        try { if (File.Exists(path)) json = File.ReadAllText(path); }
        catch (Exception ex) { Log.Warning(ex, "[Keymap] Could not read {Path}; using the default shortcuts", path); }
        return FromJson(json);
    }

    /// <summary>Builds the keymap from JSON: the user's entries first, then the defaults. Unknown actions, repeats and bad values are skipped with a warning, and when two actions want the same key the first one keeps it.</summary>
    public static Keymap FromJson(string? json)
    {
        var km = new Keymap();
        var overrides = new List<(KeyAction Action, List<KeyGesture> Gestures)>();
        if (!string.IsNullOrWhiteSpace(json))
        {
            try
            {
                using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
                if (doc.RootElement.ValueKind == JsonValueKind.Object
                    && doc.RootElement.TryGetProperty("bindings", out var bindings) && bindings.ValueKind == JsonValueKind.Object)
                {
                    foreach (var prop in bindings.EnumerateObject())
                    {
                        if (prop.Name.Length == 0 || !char.IsLetter(prop.Name[0])
                            || !Enum.TryParse<KeyAction>(prop.Name, ignoreCase: true, out var action))
                        { km.Warn($"unknown action '{prop.Name}' skipped"); continue; }
                        if (overrides.Any(o => o.Action == action))
                        { km.Warn($"'{prop.Name}' is listed twice; the first entry is used"); continue; }
                        if (ParseList(prop.Value) is { } gestures) { overrides.Add((action, gestures)); km._overridden.Add(action); }
                        else km.Warn($"'{prop.Name}' needs an array of gestures like [\"Ctrl+L\"]; got {Cut(prop.Value.GetRawText())}; default kept");
                    }
                }
                else km.Warn("no \"bindings\" object; using the default shortcuts");
            }
            catch (JsonException ex) { km.Warn($"keymap.json is not valid JSON ({ex.Message}); using the default shortcuts"); }
        }

        // User overrides claim their gestures first (file order), then the defaults in table order.
        var order = overrides.Select(o => (o.Action, (IEnumerable<KeyGesture>)o.Gestures))
            .Concat(Defaults.Where(d => overrides.All(o => o.Action != d.Action))
                .Select(d => (d.Action, d.Gestures.Select(g => ParseGesture(g)!))));
        foreach (var (action, gestures) in order)
        {
            var scope = DefByAction[action].Scope;
            var kept = new List<KeyGesture>();
            foreach (var g in gestures)
            {
                if (km._map.TryGetValue((scope, g.Key, g.KeyModifiers), out var owner))
                { km.Warn($"{Format(g)} is used by both {owner} and {action}; {owner} keeps it"); continue; }
                km._map[(scope, g.Key, g.KeyModifiers)] = action;
                kept.Add(g);
            }
            km._bindings[action] = kept;
        }
        return km;
    }

    /// <summary>The action for a key press, or null. Single-letter keys are skipped when the switch is off;
    /// inside a text box only modifier chords and function keys that are safe there fire.</summary>
    public KeyAction? Match(KeyScope scope, Key key, KeyModifiers modifiers, bool singleLetterShortcuts, bool inTextInput)
    {
        modifiers = Normalize(key, modifiers);
        if (!_map.TryGetValue((scope, key, modifiers), out var action)) return null;
        if (!singleLetterShortcuts && IsSingleCharacter(key, modifiers)) return null;
        if (inTextInput && !DefByAction[action].InText) return null;
        return action;
    }

    /// <summary>True when the action also fires while a text box has focus, so it must not be a bare typing key.</summary>
    public static bool FiresInText(KeyAction action) => DefByAction[action].InText;

    /// <summary>The keys that trigger an action.</summary>
    public IReadOnlyList<KeyGesture> GesturesFor(KeyAction action) => _bindings[action];

    /// <summary>Every action in Help tab order, including ones whose keys were all removed.</summary>
    public static IEnumerable<KeyAction> Actions => Defaults.Select(d => d.Action);

    /// <summary>True when keymap.json sets this action (so Reset has something to undo).</summary>
    public bool IsOverridden(KeyAction action) => _overridden.Contains(action);

    /// <summary>The other action in the same scope that already uses this gesture, or null.</summary>
    public KeyAction? OwnerOf(KeyAction action, KeyGesture gesture) =>
        _map.TryGetValue((DefByAction[action].Scope, gesture.Key, Normalize(gesture.Key, gesture.KeyModifiers)), out var owner) && owner != action ? owner : null;

    /// <summary>Makes a freshly read keymap the current one (after the editor wrote the file).</summary>
    public static void Reload(string path) => _current = Load(path);

    /// <summary>Writes one action's keys into keymap.json (null puts it back to the default). Other entries stay; comments in the file are lost.
    /// Returns false, writing nothing, when the existing file is not valid JSON.</summary>
    public static bool SetOverride(string path, KeyAction action, KeyGesture? gesture)
    {
        try
        {
            JsonObject root = new();
            if (File.Exists(path))
                root = JsonNode.Parse(File.ReadAllText(path), documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }) as JsonObject ?? new();
            var bindings = root["bindings"] as JsonObject ?? new JsonObject();
            foreach (var key in bindings.Select(p => p.Key).Where(k => string.Equals(k, action.ToString(), StringComparison.OrdinalIgnoreCase)).ToList())
                bindings.Remove(key);
            if (gesture != null) bindings[action.ToString()] = new JsonArray(JsonValue.Create(gesture.ToString()));
            root.Remove("bindings");
            root["version"] ??= 1;
            root["bindings"] = bindings;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var temp = path + ".tmp";
            File.WriteAllText(temp, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temp, path, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            Log.Warning(ex, "[Keymap] Could not update {Path}", path);
            return false;
        }
    }

    /// <summary>Every action with its gestures, in Help tab order.</summary>
    public IEnumerable<(KeyAction Action, string Keys)> Rows() =>
        Defaults.Where(d => _bindings[d.Action].Count > 0)
            .Select(d => (d.Action, string.Join("  /  ", _bindings[d.Action].Select(Format))));

    /// <summary>A printable character without Ctrl/Alt/Meta (WCAG 2.1.4 "character key shortcut").</summary>
    public static bool IsSingleCharacter(Key key, KeyModifiers modifiers) =>
        (modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta)) == 0
        && (key is >= Key.A and <= Key.Z or >= Key.D0 and <= Key.D9 or >= Key.NumPad0 and <= Key.Divide
            or Key.OemSemicolon or Key.OemPlus or Key.OemComma or Key.OemMinus or Key.OemPeriod or Key.OemQuestion
            or Key.OemTilde or Key.OemOpenBrackets or Key.OemPipe or Key.OemCloseBrackets or Key.OemQuotes
            or Key.Oem8 or Key.OemBackslash);

    /// <summary>Writes the default keymap for the user to edit; never overwrites an existing file.</summary>
    public static void WriteDefaultsIfMissing(string path)
    {
        if (File.Exists(path)) return;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, DefaultsJson());
        Log.Information("[Keymap] Wrote the default keymap to {Path}", path);
    }

    /// <summary>The standard keys as JSON, in the form of the key file a user can write.</summary>
    public static string DefaultsJson() => JsonSerializer.Serialize(
        new { version = 1, bindings = Defaults.ToDictionary(d => d.Action.ToString(), d => d.Gestures) },
        new JsonSerializerOptions { WriteIndented = true });

    /// <summary>Display text for a gesture: Avalonia's platform names, with arrows shown as "← Left" and "Page Up".</summary>
    public static string Format(KeyGesture g)
    {
        var text = g.ToString("p", null);
        var name = g.Key switch
        {
            Key.Left => "← Left", Key.Right => "→ Right", Key.Up => "↑ Up", Key.Down => "↓ Down",
            Key.PageUp => "Page Up", Key.PageDown => "Page Down", Key.Return => "Enter",
            Key.LeftAlt => "Left Alt", Key.RightAlt => "Right Alt", _ => null,
        };
        return name == null ? text : text[..(text.LastIndexOf('+') + 1)] + name; // modifiers come first, joined by '+'
    }

    // A modifier key reports its own modifier while held (Alt down = LeftAlt + Alt); bindings name the key alone.
    private static KeyModifiers Normalize(Key key, KeyModifiers m) => key switch
    {
        Key.LeftAlt or Key.RightAlt => m & ~KeyModifiers.Alt,
        Key.LeftCtrl or Key.RightCtrl => m & ~KeyModifiers.Control,
        Key.LeftShift or Key.RightShift => m & ~KeyModifiers.Shift,
        Key.LWin or Key.RWin => m & ~KeyModifiers.Meta,
        _ => m,
    };

    private static List<KeyGesture>? ParseList(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Array) return null;
        var list = new List<KeyGesture>();
        foreach (var item in value.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String || ParseGesture(item.GetString()!) is not { } g) return null;
            list.Add(g);
        }
        return list;
    }

    /// <summary>Parses a typed shortcut like "Ctrl+2" (a bare digit means the digit key); null if it isn't valid.</summary>
    public static KeyGesture? ParseGesture(string text)
    {
        try
        {
            text = text.Trim();
            // KeyGesture.Parse reads a bare digit as the enum number ("Ctrl+2" = Ctrl+Backspace); users mean the digit key.
            if (text.Length > 0 && char.IsAsciiDigit(text[^1]) && (text.Length == 1 || text[^2] == '+'))
                text = text[..^1] + "D" + text[^1];
            var g = KeyGesture.Parse(text);
            return g.Key == Key.None ? null : g;
        }
        catch (Exception) { return null; } // Parse throws ArgumentException/FormatException on unknown keys
    }

    private void Warn(string message)
    {
        Warnings.Add(message);
        Log.Warning("[Keymap] {Message}", message);
    }

    private static string Cut(string s) => s.Length <= 60 ? s : s[..60] + "...";
}
