using System.Diagnostics;
using System.Text.Json;
using NullWave.Services;
using NullWave.Services.Plugins.Store;
using NullWave.Tests.Support;
using Xunit;

namespace NullWave.Tests;

public sealed class TaskbarPlayerTests
{
    [Theory]
    [InlineData(false, false, false, 60, false)] // no song
    [InlineData(true, true, true, 0, true)]
    [InlineData(true, false, false, 60, true)]   // paused: stays, it is meant to be always there
    [InlineData(true, false, true, 60, false)]   // paused, and the user wants it away then
    [InlineData(true, false, true, 0.5, true)]   // the next song starts: it passes through "stopped" for a moment
    public void It_is_shown_while_there_is_a_song(bool hasSong, bool playing, bool hidePaused, double stoppedFor, bool shown) =>
        Assert.Equal(shown, TaskbarPlayer.ShouldShow(hasSong, playing, hidePaused, TimeSpan.FromSeconds(stoppedFor)));

    [Fact]
    public void The_line_moves_in_steps_and_radio_has_none()
    {
        Assert.Equal(-1, TaskbarPlayer.Line(0.5f, radio: true, 200));
        Assert.Equal(0.5, TaskbarPlayer.Line(0.5f, radio: false, 200));
        Assert.Equal(TaskbarPlayer.Line(0.5f, false, 200), TaskbarPlayer.Line(0.501f, false, 200)); // else a message for every tick of the player
        Assert.NotEqual(TaskbarPlayer.Line(0.5f, false, 36000), TaskbarPlayer.Line(0.5001f, false, 36000)); // an audiobook of ten hours: 4 s, not 4 minutes
    }

    [Theory] // the owner of 02-Jan-2027: "one to follow Windows, another one to follow the cover (or NullWave)"
    [InlineData("cover", "#111111", "#111111")]
    [InlineData("cover", null, "#222222")]      // a black-and-white cover, or not looked at yet: never a colour from nowhere
    [InlineData("nullwave", "#111111", "#222222")]
    [InlineData("windows", "#111111", "#333333")]
    [InlineData("plain", "#111111", null)]      // black or white, as the text
    public void The_line_has_the_colour_that_was_chosen(string choice, string? cover, string? line) =>
        Assert.Equal(line, TaskbarPlayer.LineColour(choice, cover, "#222222", "#333333"));

    [Fact] // the small program reads exactly these names
    public void The_message_has_the_agreed_names()
    {
        var looks = new TaskbarLooks("square", "all", "wave", "none", 300, true, true, "normal", true, "main");
        var state = new TaskbarPlayerState("id", "t", "a", null, "#102030", "#405060", true, 0.5, 200, false, true, 0.25, looks, "u", true, 5, 0.45, new("la", 7, 2.5), new(3, null, "normal", "solid", true), new("p", "pp", "n", "f", "o", "up", "v"));
        Assert.Equal("""{"song":"id","title":"t","artist":"a","cover":null,"colour":"#102030","accent":"#405060","playing":true,"progress":0.5,"length":200,"favorite":false,"shown":true,"at":0.25,"looks":{"cover":"square","buttons":"all","line":"wave","back":"none","width":300,"artist":true,"scroll":true,"motion":"normal","hover":true,"screen":"main"},"upNext":"u","announce":true,"seconds":5,"volume":0.45,"lyric":{"text":"la","line":7,"seconds":2.5},"card":{"x":3,"y":null,"size":"normal","back":"solid","locked":true},"texts":{"previous":"p","playPause":"pp","next":"n","favorite":"f","open":"o","upNext":"up","volume":"v"}}""", JsonSerializer.Serialize(state, PluginPipe.Json));
    }

    [Fact] // NullWave closed or crashed: nothing may stay behind
    public async Task The_small_program_ends_with_NullWave()
    {
        if (!OperatingSystem.IsWindows()) return;
        var exe = Directory.GetFiles(Path.Combine(RepoFiles.Root, "taskbar", "NullWave.Taskbar", "bin"), "NullWave.Taskbar.exe", SearchOption.AllDirectories)
            .OrderByDescending(File.GetLastWriteTimeUtc).First();
        using var program = Process.Start(new ProcessStartInfo(exe, Environment.ProcessId.ToString())
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true })!;
        try
        {
            await program.StandardInput.WriteLineAsync("""{"title":"t","shown":false}"""); // not shown: no window on the screen of whoever runs the tests
            Assert.False(program.WaitForExit(1500), "It ended although NullWave is still there.");
            program.StandardInput.Close();
            Assert.True(program.WaitForExit(10_000), "It is still running.");
            Assert.Equal(0, program.ExitCode);
        }
        finally { if (!program.HasExited) program.Kill(); }
    }
}