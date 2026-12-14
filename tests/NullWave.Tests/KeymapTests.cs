using Avalonia.Input;
using NullWave.Helpers;

namespace NullWave.Tests;

public class KeymapTests
{
    private static readonly Keymap Defaults = Keymap.FromJson(null);

    private static KeyAction? At(Keymap km, Key key, KeyModifiers mods = KeyModifiers.None, bool letters = true, bool inText = false) =>
        km.Match(KeyScope.Main, key, mods, letters, inText);

    [Fact]
    public void Defaults_reproduce_the_bindings_that_existed_before_the_keymap()
    {
        Assert.Empty(Defaults.Warnings); // no conflicts or bad gestures in the built-in table
        Assert.Equal(KeyAction.PlayPause, At(Defaults, Key.Space));
        Assert.Equal(KeyAction.SeekBack, At(Defaults, Key.Left));
        Assert.Equal(KeyAction.SeekForward, At(Defaults, Key.Right));
        Assert.Equal(KeyAction.Mute, At(Defaults, Key.M));
        Assert.Equal(KeyAction.NextTrack, At(Defaults, Key.N));
        Assert.Equal(KeyAction.PreviousTrack, At(Defaults, Key.P));
        Assert.Equal(KeyAction.FocusSearch, At(Defaults, Key.L, KeyModifiers.Control));
        Assert.Equal(KeyAction.CommandPalette, At(Defaults, Key.K, KeyModifiers.Control));
        Assert.Equal(KeyAction.CommandPalette, At(Defaults, Key.P, KeyModifiers.Control | KeyModifiers.Shift));
        Assert.Equal(KeyAction.ClearSearch, At(Defaults, Key.Escape));
        Assert.Equal(KeyAction.ToggleSidebar, At(Defaults, Key.B, KeyModifiers.Control));
        Assert.Equal(KeyAction.Fullscreen, At(Defaults, Key.F11));
        Assert.Equal(KeyAction.Fullscreen, At(Defaults, Key.Return, KeyModifiers.Alt));
        Assert.Equal(KeyAction.PerfOverlay, At(Defaults, Key.F3));
        // Alt pressed alone arrives as LeftAlt with the Alt modifier already set.
        Assert.Equal(KeyAction.ToggleMenuBar, At(Defaults, Key.LeftAlt, KeyModifiers.Alt));
        Assert.Equal(KeyAction.ToggleMenuBar, At(Defaults, Key.RightAlt, KeyModifiers.Alt));
        Assert.Equal(KeyAction.ToggleMenuBar, At(Defaults, Key.F10, KeyModifiers.Alt));
        Assert.Equal(KeyAction.QueueRemove, Defaults.Match(KeyScope.Queue, Key.Delete, KeyModifiers.None, true, false));
    }

    [Fact]
    public void Text_boxes_only_get_the_chords_that_worked_there_before()
    {
        Assert.Null(At(Defaults, Key.Space, inText: true));
        Assert.Null(At(Defaults, Key.N, inText: true));
        Assert.Null(At(Defaults, Key.Left, inText: true));
        Assert.Null(At(Defaults, Key.Right, KeyModifiers.Control, inText: true)); // caret word-jump stays with the text box
        Assert.Equal(KeyAction.FocusSearch, At(Defaults, Key.L, KeyModifiers.Control, inText: true));
        Assert.Equal(KeyAction.ToggleSidebar, At(Defaults, Key.B, KeyModifiers.Control, inText: true));
        Assert.Equal(KeyAction.ClearSearch, At(Defaults, Key.Escape, inText: true));
    }

    [Fact]
    public void Single_letter_switch_off_drops_bare_printable_keys_but_keeps_chords()
    {
        Assert.Null(At(Defaults, Key.N, letters: false));
        Assert.Null(At(Defaults, Key.P, letters: false));
        Assert.Null(At(Defaults, Key.M, letters: false));
        Assert.Equal(KeyAction.PlayPause, At(Defaults, Key.Space, letters: false)); // Space is not a character key
        Assert.Equal(KeyAction.NextTrack, At(Defaults, Key.Right, KeyModifiers.Control, letters: false));
        Assert.Equal(KeyAction.PreviousTrack, At(Defaults, Key.Left, KeyModifiers.Control, letters: false));
        Assert.Equal(KeyAction.FocusSearch, At(Defaults, Key.L, KeyModifiers.Control, letters: false));
    }

    [Theory]
    [InlineData(Key.N, KeyModifiers.None, true)]
    [InlineData(Key.N, KeyModifiers.Shift, true)]       // WCAG 2.1.4 covers Shift+letter too
    [InlineData(Key.D5, KeyModifiers.None, true)]
    [InlineData(Key.OemComma, KeyModifiers.None, true)]
    [InlineData(Key.NumPad3, KeyModifiers.None, true)]
    [InlineData(Key.N, KeyModifiers.Control, false)]
    [InlineData(Key.N, KeyModifiers.Alt, false)]
    [InlineData(Key.Space, KeyModifiers.None, false)]
    [InlineData(Key.F1, KeyModifiers.None, false)]
    [InlineData(Key.Delete, KeyModifiers.None, false)]
    [InlineData(Key.Left, KeyModifiers.None, false)]
    public void Single_character_detection(Key key, KeyModifiers mods, bool expected) =>
        Assert.Equal(expected, Keymap.IsSingleCharacter(key, mods));

    [Fact]
    public void Modifiers_must_match_exactly()
    {
        Assert.Equal(KeyAction.VolumeUp, At(Defaults, Key.Up, KeyModifiers.Control));
        Assert.Null(At(Defaults, Key.Up));                                          // plain Up is list navigation
        Assert.Null(At(Defaults, Key.Up, KeyModifiers.Control | KeyModifiers.Shift));
        Assert.Equal(KeyAction.SeekBack30, At(Defaults, Key.Left, KeyModifiers.Shift));
        Assert.Null(At(Defaults, Key.Space, KeyModifiers.Control));
        Assert.Equal(KeyAction.QueueMoveUp, Defaults.Match(KeyScope.Queue, Key.Up, KeyModifiers.Alt, true, false));
        Assert.Null(At(Defaults, Key.Up, KeyModifiers.Alt));                         // queue key, not global
        Assert.Equal(KeyAction.SettingsNextTab, Defaults.Match(KeyScope.Settings, Key.Tab, KeyModifiers.Control, true, false));
        Assert.Equal(KeyAction.SettingsPrevTab, Defaults.Match(KeyScope.Settings, Key.Tab, KeyModifiers.Control | KeyModifiers.Shift, true, false));
        Assert.Equal(KeyAction.OpenSettings, At(Defaults, Key.OemComma, KeyModifiers.Control));
        Assert.Equal(KeyAction.ShowLibrary, At(Defaults, Key.D1, KeyModifiers.Control));
    }

    [Fact]
    public void Valid_override_replaces_the_default_and_frees_the_old_key()
    {
        var km = Keymap.FromJson("""{ "version": 1, "bindings": { "nexttrack": ["Ctrl+Shift+N"], "Mute": [] } }""");
        Assert.Empty(km.Warnings);
        Assert.Equal(KeyAction.NextTrack, At(km, Key.N, KeyModifiers.Control | KeyModifiers.Shift));
        Assert.Null(At(km, Key.N));
        Assert.Null(At(km, Key.M)); // empty array disables the action
        Assert.Equal(KeyAction.PlayPause, At(km, Key.Space)); // untouched actions keep their defaults
    }

    [Fact]
    public void Invalid_entries_and_unknown_actions_keep_the_defaults_and_warn()
    {
        var km = Keymap.FromJson("""
        {
          // comments are allowed
          "bindings": {
            "PlayPause": ["NotAKey"],
            "Mute": "M",
            "DoTheDishes": ["Ctrl+D"],
            "3": ["Ctrl+J"],
          }
        }
        """);
        Assert.Equal(KeyAction.PlayPause, At(km, Key.Space));
        Assert.Equal(KeyAction.Mute, At(km, Key.M));
        Assert.Null(At(km, Key.D, KeyModifiers.Control));
        Assert.Null(At(km, Key.J, KeyModifiers.Control));
        Assert.Equal(4, km.Warnings.Count);
        Assert.Contains(km.Warnings, w => w.Contains("DoTheDishes"));
    }

    [Theory]
    [InlineData("not json at all")]
    [InlineData("[1,2,3]")]
    [InlineData("""{"bindings": 5}""")]
    public void Broken_file_falls_back_to_all_defaults(string json)
    {
        var km = Keymap.FromJson(json);
        Assert.Single(km.Warnings);
        Assert.Equal(KeyAction.PlayPause, At(km, Key.Space));
        Assert.Equal(KeyAction.NextTrack, At(km, Key.N));
    }

    [Fact]
    public void Conflict_keeps_the_first_claim_and_warns()
    {
        // The user's binding claims Space first; PlayPause keeps nothing it lost but stays otherwise intact.
        var km = Keymap.FromJson("""{ "bindings": { "Mute": ["Space"], "VolumeUp": ["Space", "Ctrl+Up"] } }""");
        Assert.Equal(KeyAction.Mute, At(km, Key.Space));
        Assert.Equal(KeyAction.VolumeUp, At(km, Key.Up, KeyModifiers.Control));
        Assert.Equal(2, km.Warnings.Count); // VolumeUp loses Space to Mute; PlayPause loses Space to Mute
        Assert.Empty(km.GesturesFor(KeyAction.PlayPause));
    }

    [Theory]
    [InlineData("Ctrl+2", Key.D2, KeyModifiers.Control)] // Avalonia alone would read "2" as Key value 2 (Backspace)
    [InlineData("7", Key.D7, KeyModifiers.None)]
    [InlineData("Ctrl+Shift+Tab", Key.Tab, KeyModifiers.Control | KeyModifiers.Shift)]
    [InlineData("Ctrl+OemComma", Key.OemComma, KeyModifiers.Control)]
    [InlineData(" alt+up ", Key.Up, KeyModifiers.Alt)]
    public void Gesture_text_parses_to_the_expected_key(string text, Key key, KeyModifiers mods)
    {
        var g = Keymap.ParseGesture(text);
        Assert.NotNull(g);
        Assert.Equal(key, g!.Key);
        Assert.Equal(mods, g.KeyModifiers);
    }

    [Fact]
    public void Same_gesture_in_different_scopes_is_not_a_conflict()
    {
        var km = Keymap.FromJson("""{ "bindings": { "QueueMoveUp": ["Ctrl+Up"] } }""");
        Assert.Empty(km.Warnings);
        Assert.Equal(KeyAction.VolumeUp, At(km, Key.Up, KeyModifiers.Control));
        Assert.Equal(KeyAction.QueueMoveUp, km.Match(KeyScope.Queue, Key.Up, KeyModifiers.Control, true, false));
    }

    [Fact]
    public void Written_defaults_parse_back_to_the_same_keymap()
    {
        var km = Keymap.FromJson(Keymap.DefaultsJson());
        Assert.Empty(km.Warnings);
        foreach (var action in Enum.GetValues<KeyAction>())
            Assert.Equal(Defaults.GesturesFor(action).Select(Keymap.Format), km.GesturesFor(action).Select(Keymap.Format));
    }

    [Fact]
    public void Defaults_file_is_written_only_when_missing()
    {
        var dir = Path.Combine(Path.GetTempPath(), "nw-keymap-" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(dir, "keymap.json");
        try
        {
            Keymap.WriteDefaultsIfMissing(path);
            Assert.True(File.Exists(path));
            File.WriteAllText(path, """{"bindings":{"Mute":["Ctrl+M"]}}""");
            Keymap.WriteDefaultsIfMissing(path);
            Assert.Equal(KeyAction.Mute, At(Keymap.Load(path), Key.M, KeyModifiers.Control));
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Theory]
    [InlineData("Left", "← Left")]
    [InlineData("Ctrl+Right", "Ctrl+→ Right")]
    [InlineData("Alt+Up", "Alt+↑ Up")]
    [InlineData("Ctrl+Down", "Ctrl+↓ Down")]
    [InlineData("Ctrl+Shift+Tab", "Ctrl+Shift+Tab")]
    [InlineData("Space", "Space")]
    [InlineData("PageUp", "Page Up")]
    [InlineData("Ctrl+PageDown", "Ctrl+Page Down")]
    [InlineData("Alt+Enter", "Alt+Enter")]
    [InlineData("LeftAlt", "Left Alt")]
    public void Key_labels_show_arrows_with_text(string gesture, string expected) =>
        Assert.Equal(expected, Keymap.Format(Keymap.ParseGesture(gesture)!));

    [Fact]
    public void Help_rows_list_every_bound_action()
    {
        var rows = Defaults.Rows().ToList();
        Assert.Equal(Enum.GetValues<KeyAction>().Length, rows.Count);
        Assert.All(rows, r => Assert.False(string.IsNullOrWhiteSpace(r.Keys)));
    }
}
