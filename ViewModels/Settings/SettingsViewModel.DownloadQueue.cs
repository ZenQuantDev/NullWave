using System;
using CommunityToolkit.Mvvm.ComponentModel;

namespace NullWave.ViewModels;

public partial class SettingsViewModel
{
    /// <summary>Held for this session only: an app that starts with a paused queue would look broken.</summary>
    [ObservableProperty] private bool _downloadQueuePaused;

    public event Action<bool>? DownloadQueuePausedChanged;

    partial void OnDownloadQueuePausedChanged(bool value) => DownloadQueuePausedChanged?.Invoke(value);
}
