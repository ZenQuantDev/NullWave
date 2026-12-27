using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public sealed class SteamGamesTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("nw-steam-").FullName;
    private int _running;
    private int _folderReads;

    public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

    private SteamGames Games() => new(() => _running, () => { _folderReads++; return [Path.Combine(_dir, "one"), Path.Combine(_dir, "two")]; });

    private void Installed(string folder, int id, string name)
    {
        var apps = Directory.CreateDirectory(Path.Combine(_dir, folder, "steamapps")).FullName;
        File.WriteAllText(Path.Combine(apps, $"appmanifest_{id}.acf"), $"\"AppState\"\n{{\n\t\"appid\"\t\t\"{id}\"\n\t\"name\"\t\t\"{name}\"\n\t\"installdir\"\t\t\"x\"\n}}\n");
    }

    [Fact]
    public void No_game_gives_nothing() => Assert.Null(Games().Current());

    [Fact]
    public void A_number_left_behind_by_a_closed_Steam_is_no_game()
    {
        _running = 105600;
        Assert.Null(new SteamGames(() => _running, () => [], () => false).Current());
    }

    [Fact]
    public void The_name_comes_from_the_second_library_folder()
    {
        Installed("two", 805550, "Some Racing Game");
        _running = 805550;
        Assert.Equal(new RunningGame("steam:805550", "Some Racing Game"), Games().Current());
    }

    [Fact]
    public void A_game_without_a_manifest_is_named_by_its_number()
    {
        _running = 805550;
        Assert.Equal("Steam game 805550", Games().Current()!.Name);
    }

    [Theory]
    [InlineData(431960)]
    [InlineData(250820)]
    [InlineData(228980)]
    public void Tools_are_not_games(int id)
    {
        Installed("one", id, "Tool");
        _running = id;
        Assert.Null(Games().Current());
    }

    [Fact]
    public void The_folders_are_read_again_only_for_another_game()
    {
        var games = Games();
        _running = 1;
        games.Current(); games.Current(); games.Current();
        Assert.Equal(1, _folderReads);
        _running = 0;
        Assert.Null(games.Current());
        _running = 2;
        games.Current();
        Assert.Equal(2, _folderReads);
    }

    [Fact]
    public void A_name_with_quotes_is_read_right() =>
        Assert.Equal("The \"Best\" Game", SteamGames.NameFrom("\"name\"\t\t\"The \\\"Best\\\" Game\""));

    [Fact]
    public void Windows_paths_are_read_right() =>
        Assert.Equal([@"C:\Program Files (x86)\Steam", @"D:\Games"],
            SteamGames.FoldersFrom("\"libraryfolders\"\n{\n\t\"0\"\n\t{\n\t\t\"path\"\t\t\"C:\\\\Program Files (x86)\\\\Steam\"\n\t\t\"label\"\t\t\"\"\n\t}\n\t\"1\"\n\t{\n\t\t\"path\"\t\t\"D:\\\\Games\"\n\t}\n}\n").ToArray());

    private string Proc(int pid, string comm, string commandLine, string environ)
    {
        var folder = Directory.CreateDirectory(Path.Combine(_dir, "proc", pid.ToString())).FullName;
        File.WriteAllText(Path.Combine(folder, "comm"), comm + "\n");
        File.WriteAllText(Path.Combine(folder, "cmdline"), commandLine.Replace(' ', '\0') + "\0");
        File.WriteAllText(Path.Combine(folder, "environ"), environ);
        return Path.Combine(_dir, "proc");
    }

    [Fact]
    public void On_Linux_a_running_game_is_the_one_Steam_holds_open()
    {
        Proc(100, "Terraria", "./Terraria.bin.x86_64", "SteamAppId=105600\0");
        var proc = Proc(99, "reaper", "/home/x/.local/share/Steam/ubuntu12_32/reaper SteamLaunch AppId=105600 -- /x/Terraria", "SteamAppId=105600\0");
        Assert.Equal(105600, SteamGames.IdUnder(proc, own: 0));
    }

    [Fact]
    public void A_program_the_game_left_behind_is_no_running_game()
    {
        var proc = Proc(100, "firefox", "firefox https://example.org", "SteamAppId=105600\0");
        Assert.Equal(0, SteamGames.IdUnder(proc, own: 0));
    }

    [Theory]
    [InlineData(431960, 0)]   // a tool
    [InlineData(805550, 805550)] // NullWave itself was started from Steam with this number
    public void A_tool_and_NullWaves_own_start_are_passed_over(int held, int own)
    {
        var proc = Proc(99, "reaper", $"reaper SteamLaunch AppId={held} -- x", "");
        Assert.Equal(0, SteamGames.IdUnder(proc, own));
    }

    [Fact]
    public void The_number_is_found_in_the_command_line_of_Steams_reaper()
    {
        Assert.Equal(805550, SteamGames.IdFrom("/x/reaper\0SteamLaunch\0AppId=805550\0--\0/x/game\0"));
        Assert.Equal(0, SteamGames.IdFrom("/x/game\0AppId=805550\0"));
        Assert.Equal(0, SteamGames.IdFrom("/x/reaper\0SteamLaunch\0AppId=\0"));
        Assert.Equal(0, SteamGames.IdFrom("reaper\0"));
    }
}
