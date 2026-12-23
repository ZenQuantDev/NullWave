using System;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using NullWave.Helpers;
using NullWave.Services;
using Serilog;

namespace NullWave.ViewModels;

/// <summary>The "Finish setting up" card on top of Library: what is still open after setup, worked out from the real state.</summary>
public partial class SettingsViewModel
{
    private bool _setupListChecked; // the tools and the AI app were looked at once
    private bool _hasSongs;

    /// <summary>Raised to open the settings window on a page.</summary>
    public event Action<string>? OpenPageRequested;

    public bool SetupNeedsMusic => !_hasSongs;
    public bool SetupNeedsTools => SetupMissingTools.Length > 0;
    public string SetupMissingTools => string.Join(", ", new[] { ("yt-dlp", YtDlpStatus), ("FFmpeg", FfmpegStatus), ("VLC", VlcStatus) }
        .Where(t => t.Item2 == "Not installed").Select(t => t.Item1));
    public string SetupToolsText => string.Format(L("Setup_Tools"), SetupMissingTools);
    public bool SetupNeedsAi => AIFeaturesEnabled && AiServiceState is AIServiceState.Stopped or AIServiceState.Error;

    public bool ShowSetupList => DevMode.ShowV07Features && _prefsService.Current.SetupListOpen && _setupListChecked
        && (SetupNeedsMusic || SetupNeedsTools || SetupNeedsAi);

    /// <summary>Ticks "add music" in the setup list once the library has a song.</summary>
    public void SetHasSongs(bool value)
    {
        if (_hasSongs == value) return;
        _hasSongs = value;
        UpdateSetupList();
    }

    /// <summary>Looks at the tools and the AI app once; does nothing when the card was closed or everything was solved.</summary>
    public async Task CheckSetupListAsync()
    {
        if (!DevMode.ShowV07Features || !_prefsService.Current.SetupListOpen) return;
        if (string.IsNullOrEmpty(YtDlpStatus)) await CheckDependenciesCommand.ExecuteAsync(null);
        await ProbeOllamaOnStartupAsync();
        _setupListChecked = true;
        UpdateSetupList();
    }

    private void UpdateSetupList()
    {
        // Everything solved: closed for good, so later starts do not check the tools again.
        if (_setupListChecked && _prefsService.Current.SetupListOpen && !IsDepsChecking && AiServiceState != AIServiceState.Starting
            && !SetupNeedsMusic && !SetupNeedsTools && !SetupNeedsAi)
            _prefsService.Update(p => p.SetupListOpen = false);
        foreach (var name in new[] { nameof(ShowSetupList), nameof(SetupNeedsMusic), nameof(SetupNeedsTools), nameof(SetupToolsText), nameof(SetupNeedsAi) })
            OnPropertyChanged(name);
    }

    [RelayCommand]
    private void CloseSetupList()
    {
        _prefsService.Update(p => p.SetupListOpen = false);
        Log.Information("[ACTION] Setup list closed");
        UpdateSetupList();
    }

    [RelayCommand] private void OpenSetupTools() => OpenPageRequested?.Invoke("Updates");
    [RelayCommand] private void TurnAiOff() => AIFeaturesEnabled = false;

    [RelayCommand]
    private void SetUpAi()
    {
        if (ShowAdvancedFeatures) OpenPageRequested?.Invoke("SmartFeatures");
        else ShellHelper.OpenUrl("https://github.com/ZenQuantDev/NullWave/blob/main/docs/GUIDE.md"); // the AI page is hidden without experimental features
    }
}
