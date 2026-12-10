using NullWave.Helpers;
using NullWave.Views.Settings;
using Xunit;

namespace NullWave.Tests;

public class HelpShortcutGroupTests
{
    // GroupOf relies on the KeyAction order: a new action added in the wrong place lands in the wrong card.
    [Theory]
    [InlineData(KeyAction.PlayPause, "Help_Keys_Playback")]
    [InlineData(KeyAction.Mute, "Help_Keys_Playback")]
    [InlineData(KeyAction.FocusSearch, "Help_Keys_Window")]
    [InlineData(KeyAction.ShowShortcuts, "Help_Keys_Window")]
    [InlineData(KeyAction.ToggleQueue, "Help_Keys_GoTo")]
    [InlineData(KeyAction.ShowFileBrowser, "Help_Keys_GoTo")]
    [InlineData(KeyAction.QueueMoveUp, "Help_Keys_QueueSettings")]
    [InlineData(KeyAction.SettingsPrevTab, "Help_Keys_QueueSettings")]
    public void Each_shortcut_lands_in_its_card(KeyAction action, string group) =>
        Assert.Equal(group, HelpTab.GroupOf(action));

    [Fact]
    public void Each_key_binding_becomes_its_own_pill() =>
        Assert.Equal(["Ctrl+L", "Ctrl+F"], HelpKeyRow.From("Ctrl+L  /  Ctrl+F", "Search").Keys);
}
