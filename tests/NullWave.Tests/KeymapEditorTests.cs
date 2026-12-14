using Avalonia.Input;
using NullWave.Helpers;
using NullWave.ViewModels.Dialogs;

namespace NullWave.Tests;

[Collection("Keymap")]   // the editor swaps the process-wide keymap
public class KeymapEditorTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "nw-keymap-" + Guid.NewGuid().ToString("N"));
    private string KeymapFile => Path.Combine(_dir, "keymap.json");

    public void Dispose()
    {
        Keymap.Reload(NullWavePaths.KeymapPath);
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    private KeymapEditorViewModel Open()
    {
        Keymap.Reload(KeymapFile);
        return new KeymapEditorViewModel(KeymapFile);
    }

    private static void Press(KeymapEditorViewModel vm, KeyAction action, Key key, KeyModifiers mods = KeyModifiers.None)
    {
        vm.ChangeCommand.Execute(vm.Rows.Single(r => r.Action == action));
        Assert.True(vm.Capture(key, mods));
    }

    [Fact]
    public void A_new_key_is_saved_applied_at_once_and_survives_a_restart()
    {
        var vm = Open();
        Press(vm, KeyAction.Mute, Key.F7, KeyModifiers.Control);

        Assert.Equal(KeyAction.Mute, Keymap.Current.Match(KeyScope.Main, Key.F7, KeyModifiers.Control, true, false));
        Assert.Null(Keymap.Current.Match(KeyScope.Main, Key.M, KeyModifiers.None, true, false));   // replaced, not added
        Assert.Equal(KeyAction.Mute, Keymap.Load(KeymapFile).Match(KeyScope.Main, Key.F7, KeyModifiers.Control, true, false));
        Assert.True(vm.Rows.Single(r => r.Action == KeyAction.Mute).CanReset);
    }

    [Fact]
    public void A_key_another_action_uses_is_refused_and_nothing_is_written()
    {
        var vm = Open();
        Press(vm, KeyAction.Mute, Key.Space);   // Space is Play/Pause

        Assert.Contains("Space", vm.Message);
        Assert.True(vm.IsCapturing);              // still waiting, so another key can be tried
        Assert.False(File.Exists(KeymapFile));
        Assert.Equal(KeyAction.PlayPause, Keymap.Current.Match(KeyScope.Main, Key.Space, KeyModifiers.None, true, false));
    }

    [Fact]
    public void Reset_brings_the_default_back_and_keeps_other_changes()
    {
        var vm = Open();
        Press(vm, KeyAction.Mute, Key.F7);
        Press(vm, KeyAction.Fullscreen, Key.F8);

        vm.ResetCommand.Execute(vm.Rows.Single(r => r.Action == KeyAction.Mute));

        Assert.Equal(KeyAction.Mute, Keymap.Current.Match(KeyScope.Main, Key.M, KeyModifiers.None, true, false));
        Assert.Equal(KeyAction.Fullscreen, Keymap.Current.Match(KeyScope.Main, Key.F8, KeyModifiers.None, true, false));
        Assert.False(vm.Rows.Single(r => r.Action == KeyAction.Mute).CanReset);
    }

    [Fact]
    public void A_typing_key_is_refused_for_an_action_that_fires_inside_text_boxes()
    {
        var vm = Open();
        Press(vm, KeyAction.OpenSettings, Key.S);   // would open Settings every time the user types an s
        Assert.NotEmpty(vm.Message);
        Assert.False(File.Exists(KeymapFile));
        Press(vm, KeyAction.Mute, Key.S);            // Mute is not active while typing, so a bare key is fine
        Assert.Equal(KeyAction.Mute, Keymap.Current.Match(KeyScope.Main, Key.S, KeyModifiers.None, true, false));
    }

    [Fact]
    public void Escape_cancels_and_a_lone_modifier_keeps_waiting()
    {
        var vm = Open();
        vm.ChangeCommand.Execute(vm.Rows.Single(r => r.Action == KeyAction.Mute));
        Assert.True(vm.Capture(Key.LeftCtrl, KeyModifiers.Control));
        Assert.True(vm.IsCapturing);
        Assert.True(vm.Capture(Key.Escape, KeyModifiers.None));
        Assert.False(vm.IsCapturing);
        Assert.False(vm.Capture(Key.A, KeyModifiers.None));   // nothing waiting: the window ignores the key
    }

    [Fact]
    public void A_keymap_file_that_is_not_json_is_left_alone()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(KeymapFile, "{ not json");
        var vm = Open();
        Press(vm, KeyAction.Mute, Key.F7);

        Assert.Equal("{ not json", File.ReadAllText(KeymapFile));
        Assert.NotEmpty(vm.Message);
    }

    [Fact]
    public void Every_gesture_the_editor_can_write_reads_back()
    {
        foreach (var (key, mods) in new[] { (Key.D2, KeyModifiers.Control), (Key.OemComma, KeyModifiers.Control), (Key.Left, KeyModifiers.Shift), (Key.F7, KeyModifiers.None), (Key.K, KeyModifiers.Control | KeyModifiers.Alt) })
        {
            var g = new KeyGesture(key, mods);
            var back = Keymap.ParseGesture(g.ToString());
            Assert.True(back != null && back.Key == key && back.KeyModifiers == mods, g.ToString());
        }
    }
}
