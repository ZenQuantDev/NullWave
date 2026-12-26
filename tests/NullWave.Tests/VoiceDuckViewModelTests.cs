using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NullWave.Services;
using NullWave.ViewModels.Settings;
using Xunit;

namespace NullWave.Tests;

public sealed class VoiceDuckViewModelTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("nw-duckvm-").FullName;
    private readonly PreferencesService _prefs;
    private readonly Levels _levels = new();
    private readonly VoiceDuckViewModel _vm;
    private int _changed;

    public VoiceDuckViewModelTests()
    {
        _prefs = new PreferencesService(Path.Combine(_dir, "prefs.json"));
        _vm = new VoiceDuckViewModel(_levels, _prefs, () => _changed++);
    }

    public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

    private sealed class Levels : IAppSoundLevels
    {
        public string[] Open = [];
        public bool Broken;
        public IReadOnlyList<string> Apps() => Broken ? throw new IOException("no sound device") : Open;
        public float Peak(IReadOnlySet<string> apps) => 0;
        public void Dispose() { }
    }

    [Fact]
    public async Task Voice_apps_come_first_and_the_others_that_make_sound_after()
    {
        _levels.Open = ["chrome", "discord", "terraria"];
        await _vm.RefreshAsync();
        Assert.Equal("Discord", _vm.VoiceApps[0].Name);
        Assert.Contains(_vm.VoiceApps, a => a.Name == "Mumble"); // also when it does not run
        Assert.Equal(["chrome", "terraria"], _vm.OtherApps.Select(a => a.Name));
    }

    [Fact]
    public async Task Choosing_apps_is_saved()
    {
        _levels.Open = ["chrome"];
        await _vm.RefreshAsync();
        _vm.OtherApps[0].IsChosen = true;
        _vm.VoiceApps[0].IsChosen = true;
        Assert.Equal(["chrome", "discord"], _prefs.Current.DuckApps);
        Assert.True(_vm.DiscordChosen);
        _vm.OtherApps[0].IsChosen = false;
        Assert.Equal(["discord"], _prefs.Current.DuckApps);
        Assert.Equal(3, _changed);
    }

    [Fact]
    public async Task A_chosen_app_that_is_closed_stays_in_the_list()
    {
        _prefs.Update(p => p.DuckApps = ["skype"]);
        await _vm.RefreshAsync();
        Assert.True(Assert.Single(_vm.OtherApps).IsChosen);
    }

    [Fact]
    public async Task Switching_on_for_the_first_time_chooses_Discord()
    {
        await _vm.RefreshAsync();
        _vm.IsOn = true;
        await _vm.RefreshAsync(); // the switch looks for the apps too, without waiting
        Assert.True(_prefs.Current.DuckForVoice);
        Assert.Equal(["discord"], _prefs.Current.DuckApps);
        Assert.True(_vm.VoiceApps[0].IsChosen);
        Assert.True(_changed > 0);
        _vm.VoiceApps[0].IsChosen = false;
        Assert.Empty(_prefs.Current.DuckApps);
    }

    [Fact]
    public async Task Without_a_sound_device_the_voice_apps_are_still_there()
    {
        _levels.Broken = true;
        await _vm.RefreshAsync();
        Assert.NotEmpty(_vm.VoiceApps);
        Assert.Empty(_vm.OtherApps);
    }
}
