using System;
using NullWave.Helpers;
using NullWave.Services;
using NullWave.ViewModels.Settings;

namespace NullWave.ViewModels;

public partial class MainViewModel
{
    private VoiceDucker? _ducker;

    /// <summary>Quieter music while friends talk. Only Windows says how loud other apps are.</summary>
    private void WireVoiceDucking()
    {
        if (!DevMode.ShowFutureFeatures || !OperatingSystem.IsWindows()) return;
        var levels = new AppSoundLevels();
        var ducker = _ducker = new VoiceDucker(levels, _playbackService, _prefsService, TimeProvider.System);
        Settings.VoiceDuck = new VoiceDuckViewModel(levels, _prefsService, () => ducker.Update(Player.State));
        _prefsService.Reset += () => ducker.Update(Player.State);
        Player.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(PlayerViewModel.State)) ducker.Update(Player.State); };
    }
}
