using System;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Media;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullWave.Services;
using NullWave.Services.SmartSorting;
using NullWave.Services.Plugins;
using NullWave.Plugins.Contracts;
using Serilog;

namespace NullWave.ViewModels;

public partial class SettingsViewModel
{
    [ObservableProperty] private string _hardwareInfo = LocalizationService.Instance["Settings_Dynamic_HW_NotDetected"];
    /// <summary>CPU, RAM and GPU as short chips; empty until detection succeeds.</summary>
    [ObservableProperty] private System.Collections.Generic.IReadOnlyList<string> _hardwareChips = Array.Empty<string>();
    private long _gpuVramGB; // from the last hardware detection; 0 = unknown

    private string? _recommendedModel; // from the last hardware detection

    /// <summary>A model size step as a card: how much of the GPU memory it fills, recommended, selected.</summary>
    public sealed record ModelCard(string Id, string Name, bool HasFit, double FitPercent, bool Fits, string Note, bool IsRecommended, bool IsSelected);

    public System.Collections.Generic.IReadOnlyList<ModelCard> ModelCards => AIModelCatalog.Ladder.Select(m =>
    {
        var fit = AIModelCatalog.GpuFit(m.OllamaId, _gpuVramGB);
        var note = fit is { } f
            ? string.Format(L(f.Fits ? "Settings_Smart_Fit_Ok" : "Settings_Smart_Fit_TooBig"), m.WeightSizeGB, Math.Round(f.Fraction * 100), _gpuVramGB)
            : string.Format(L("Settings_Smart_Fit_Size"), m.WeightSizeGB);
        return new ModelCard(m.OllamaId, m.DisplayName, fit != null, Math.Min(100, (fit?.Fraction ?? 0) * 100), fit?.Fits != false,
            note, m.OllamaId == _recommendedModel, m.OllamaId == SelectedModel);
    }).ToList();

    [RelayCommand] private void PickModel(string id) => SelectedModel = id;

    /// <summary>The model in use is one the cards do not show (picked from the full list): say so instead of leaving every card unselected.</summary>
    public bool ModelIsOffLadder => !AIModelCatalog.Ladder.Any(m => m.OllamaId == SelectedModel);
    public string ModelOffLadderText => string.Format(L("Settings_Smart_ModelOffLadder"), SelectedModel);

    private void RaiseModelFit()
    {
        OnPropertyChanged(nameof(ModelCards));
        OnPropertyChanged(nameof(ModelIsOffLadder));
        OnPropertyChanged(nameof(ModelOffLadderText));
    }
    [ObservableProperty] private bool _isDetectingHardware;
    [ObservableProperty] private string _powerStateLabel = LocalizationService.Instance["Settings_Dynamic_Power_Detecting"];
    [ObservableProperty] private bool _isDownloadingModel;
    [ObservableProperty] private double _modelDownloadProgress;
    [ObservableProperty] private string _modelDownloadStatus = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AIStatusLabel))]
    [NotifyPropertyChangedFor(nameof(AIStatusDescription))]
    [NotifyPropertyChangedFor(nameof(AIStatusDotBrush))]
    [NotifyPropertyChangedFor(nameof(CanDownloadModel))]
    private AIServiceState _aiServiceState = AIServiceState.Stopped;

    /// <summary>Only a backend that can pull models (Ollama) shows Download Model. Re-read on every status change.</summary>
    public bool CanDownloadModel => _localAI.CanDownloadModels;

    public string AIStatusLabel => AiServiceState switch
    {
        AIServiceState.Running => L("Settings_Dynamic_AI_Active"),
        AIServiceState.Starting => L("Settings_Dynamic_AI_Starting"),
        AIServiceState.Error => L("Settings_Dynamic_AI_Error"),
        _ => L("Settings_Dynamic_AI_Stopped")
    };

    public string AIStatusDescription => AiServiceState switch
    {
        AIServiceState.Running => string.Format(L("Settings_Dynamic_AI_Desc_Ready"), SelectedModel),
        AIServiceState.Starting => L("Settings_Dynamic_AI_Desc_Loading"),
        AIServiceState.Error => L("Settings_Dynamic_AI_Desc_Error"),
        _ => L("Settings_Dynamic_AI_Desc_Stopped")
    };

    // Looked up for the current theme variant: the plain indexer misses colours that differ between light and dark, which left the dot invisible.
    private static IBrush ThemeBrush(string key) =>
        Application.Current is { } app && app.TryGetResource(key, app.ActualThemeVariant, out var v) && v is IBrush b ? b : Brushes.Gray;

    public IBrush AIStatusDotBrush => ThemeBrush(AiServiceState switch
    {
        AIServiceState.Running => "BrushGreen",
        AIServiceState.Starting => "BrushAmber",
        AIServiceState.Error => "BrushRed",
        _ => "BrushTextMuted"
    });

    [RelayCommand]
    private async Task DetectHardwareAsync()
    {
        IsDetectingHardware = true;
        try
        {
            var info = await HardwareDetector.RefreshAsync();
            var recommendedModel = info.RecommendedModel ?? "none";
            _gpuVramGB = info.GpuVramGB;
            _recommendedModel = info.RecommendedModel;
            RaiseModelFit();
            HardwareChips =
            [
                string.Format(L("Settings_Dynamic_HW_Cores"), info.CpuCores),
                string.Format(L("Settings_Dynamic_HW_Ram"), info.RamGB),
                string.Format(L("Settings_Dynamic_HW_Gpu"), info.GpuType, info.GpuVramGB),
            ];
            HardwareInfo = string.Format(L("Settings_Dynamic_HW_Recommended"), recommendedModel, info.RecommendationReason);

            var currentPrefs = _prefsService.Current;
            if (string.IsNullOrEmpty(currentPrefs.SelectedAIModel))
                SelectedModel = info.RecommendedModel ?? "qwen2.5:0.5b";
            else
                OnPropertyChanged(nameof(SelectedModel));

            var batteryModel = AIModelCatalog.SuggestBatteryModel(info.RamGB);
            var performanceModel = AIModelCatalog.SuggestPerformanceModel(
                info.RamGB,
                info.GpuVramGB,
                info.HasNvidia || info.HasAmd,
                info.HasAvx,
                info.HasAvx2,
                info.IsArm64) ?? "qwen2.5:0.5b";

            if (string.IsNullOrEmpty(currentPrefs.BatteryModel)) BatteryModel = batteryModel;
            else OnPropertyChanged(nameof(BatteryModel));
            if (string.IsNullOrEmpty(currentPrefs.PerformanceModel)) PerformanceModel = performanceModel;
            else OnPropertyChanged(nameof(PerformanceModel));

            UpdatePowerState();
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[Settings] Hardware detection failed");
            HardwareChips = Array.Empty<string>();
            HardwareInfo = string.Format(L("Settings_Dynamic_HW_Failed"), ex.Message);
        }
        finally
        {
            IsDetectingHardware = false;
        }
    }

    [RelayCommand]
    private async Task DownloadModelAsync()
    {
        if (IsDownloadingModel) return;

        IsDownloadingModel = true;
        ModelDownloadProgress = 0;
        ModelDownloadStatus = string.Format(L("Settings_Dynamic_Model_Downloading"), SelectedModel);
        try
        {
            var progress = new Progress<double>(percentage =>
            {
                ModelDownloadProgress = percentage * 100;
                ModelDownloadStatus = string.Format(
                    L("Settings_Dynamic_Model_DownloadingPct"), SelectedModel, percentage);
            });
            await _localAI.DownloadModelAsync(SelectedModel, progress);
            ModelDownloadStatus = string.Format(L("Settings_Dynamic_Model_Success"), SelectedModel);
            await CheckAIConnectionAsync();
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[Settings] Model download failed");
            ModelDownloadStatus = string.Format(L("Settings_Dynamic_Model_Failed"), ex.Message);
        }
        finally
        {
            IsDownloadingModel = false;
        }
    }

    /// <summary>Pings the active AI backend and shows the result. NullWave does not start or stop the backend app.</summary>
    [RelayCommand]
    private async Task CheckAIConnectionAsync()
    {
        if (!AIFeaturesEnabled)
        {
            AiServiceState = AIServiceState.Stopped;
            return;
        }

        AiServiceState = AIServiceState.Starting;
        try
        {
            _localAI.CurrentModel = SelectedModel;
            var reachable = await _localAI.PingAsync();
            AiServiceState = reachable ? AIServiceState.Running : AIServiceState.Error;
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[Settings] AI connection check failed");
            AiServiceState = AIServiceState.Error;
        }
    }

    public async Task ProbeOllamaOnStartupAsync()
    {
        try
        {
            if (!AIFeaturesEnabled)
            {
                AiServiceState = AIServiceState.Stopped;
                return;
            }

            var reachable = await _localAI.PingAsync();
            if (AiServiceState == AIServiceState.Stopped)
                AiServiceState = reachable ? AIServiceState.Running : AIServiceState.Stopped;
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[Settings] Ollama startup probe failed");
        }
    }

    public void StartAIHealthCheck()
    {
        StopHealthCheck();
        _aiHealthTimer = new System.Threading.Timer(
            async _ => await HealthCheckTickAsync(),
            null,
            TimeSpan.FromSeconds(30),
            TimeSpan.FromSeconds(30));
    }

    private async Task HealthCheckTickAsync()
    {
        try
        {
            if (!AIFeaturesEnabled || AiServiceState == AIServiceState.Stopped) return;

            var reachable = await _localAI.PingAsync();
            var newState = reachable ? AIServiceState.Running : AIServiceState.Error;
            Dispatcher.UIThread.Post(() => AiServiceState = newState);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[Settings] AI health check failed");
            Dispatcher.UIThread.Post(() => AiServiceState = AIServiceState.Error);
        }
    }

    private void UpdatePowerState()
    {
        try
        {
            var state = PowerStateService.ReadPowerState();
            PowerStateLabel = state == PowerState.Battery
                ? L("Settings_Dynamic_Power_Battery")
                : L("Settings_Dynamic_Power_AC_Connected");
        }
        catch (Exception ex)
        {
            Log.Debug(ex, "[Settings] Power state detection failed");
            PowerStateLabel = L("Settings_Dynamic_Power_Unknown");
        }
    }

    public void StopHealthCheck()
    {
        _aiHealthTimer?.Dispose();
        _aiHealthTimer = null;
    }

    public void SetAIServiceState(AIServiceState state)
    {
        if (Dispatcher.UIThread.CheckAccess()) AiServiceState = state;
        else Dispatcher.UIThread.Post(() => AiServiceState = state);
    }
}