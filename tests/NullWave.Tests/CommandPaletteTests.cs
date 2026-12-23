using System.Collections.Generic;
using System.Linq;
using NullWave.ViewModels.Dialogs;
using Xunit;

namespace NullWave.Tests;

public class CommandPaletteTests
{
    private static PaletteItem Cmd(string label) => new(label, "", () => { });
    private static readonly List<PaletteItem> Commands = [Cmd("Play / Pause"), Cmd("Open settings"), Cmd("Library")];

    [Fact]
    public void Empty_text_lists_all_commands_and_no_tracks()
    {
        var called = false;
        var rows = CommandPaletteViewModel.Filter(Commands, "", _ => { called = true; return []; });
        Assert.Equal(3, rows.Count);
        Assert.False(called);
    }

    [Fact]
    public void Every_word_must_match_in_any_case_and_tracks_follow_the_commands()
    {
        var track = new PaletteItem("Open Road - Band", "", () => { }, IsTrack: true);
        var rows = CommandPaletteViewModel.Filter(Commands, "OPEN set", _ => [track]);
        Assert.Equal(["Open settings", "Open Road - Band"], rows.Select(r => r.Label));
    }

    [Fact]
    public void Selection_starts_on_the_first_row_and_stays_inside_the_list()
    {
        var vm = new CommandPaletteViewModel(Commands, _ => []);
        Assert.Equal("Play / Pause", vm.Selected!.Label);
        vm.Move(-1); Assert.Equal("Play / Pause", vm.Selected!.Label);
        vm.Move(10); Assert.Equal("Library", vm.Selected!.Label);
        vm.Query = "lib"; Assert.Equal("Library", vm.Selected!.Label);
    }

    [Fact]
    public void Only_the_first_row_of_each_group_shows_its_heading()
    {
        PaletteItem In(string label, string group) => new(label, "", () => { }, Group: group);
        List<PaletteItem> commands = [In("Play", "Playback"), In("Mute", "Playback"), In("Library", "Go to")];
        var track = new PaletteItem("Play Song - Band", "", () => { }, IsTrack: true, Group: "Songs");
        var rows = CommandPaletteViewModel.Filter(commands, "", _ => []);
        Assert.Equal([true, false, true], rows.Select(r => r.FirstOfGroup));
        rows = CommandPaletteViewModel.Filter(commands, "pla", _ => [track]);
        Assert.Equal([true, true], rows.Select(r => r.FirstOfGroup));
    }

    [Fact]
    public void Online_search_row_stays_last_and_is_never_cut_off()
    {
        // The most rows the main window can offer: every command, one easter egg, 5 playlists, 3 searches, 15 songs, then the online row.
        var many = Enumerable.Range(0, 16).Select(i => Cmd($"a{i}")).ToList();
        var found = Enumerable.Range(0, 24).Select(i => Cmd($"song a{i}")).Append(Cmd("online"));
        Assert.Equal("online", CommandPaletteViewModel.Filter(many, "a", _ => found)[^1].Label);
    }

    [Theory]
    [InlineData("N  /  Ctrl+→ Right", "N|Ctrl,→")]
    [InlineData("Ctrl+K  /  Ctrl+L", "Ctrl,K|Ctrl,L")]
    [InlineData("Left Alt  /  Alt+F10", "Left Alt|Alt,F10")]
    [InlineData("Ctrl+,", "Ctrl,,")]
    [InlineData("Ctrl++", "Ctrl,+")]
    [InlineData("Ctrl+/  /  /", "Ctrl,/|/")]
    [InlineData("-", "")]
    [InlineData("", "")]
    public void Shortcut_text_becomes_key_badges(string text, string expected)
    {
        var parsed = NullWave.Views.Controls.KeyCapsView.Parse(text);
        Assert.Equal(expected, string.Join("|", parsed.Select(c => string.Join(",", c))));
    }
}
