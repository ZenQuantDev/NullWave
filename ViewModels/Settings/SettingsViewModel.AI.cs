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
    private HardwareInfo? _hardware; // from the last detection
    private string? _hardwareError;

    /// <summary>This PC in one line: memory, processor, graphics card.</summary>
    public string HardwareLine => _hardwareError != null ? string.Format(L("Settings_Dynamic_HW_Failed"), _hardwareError)
        : _hardware is not { } hw ? L("Settings_Dynamic_HW_NotDetected")
        : string.Join("  ·  ", new[]
        {
            string.Format(L("Settings_Dynamic_HW_Ram"), hw.RamGB),
            string.Format(L("Settings_Dynamic_HW_Cores"), hw.CpuCores),
            hw.GpuVramGB > 0 ? string.Format(L("Settings_Dynamic_HW_Gpu"), hw.GpuType, hw.GpuVramGB) : null,
            hw.RecommendedModel == null ? L("Settings_Smart_NoAvx") : null,
        }.Where(x => x != null));

    /// <summary>One model in the list: what it is, how it runs here, and the one thing you can do with it.</summary>
    public sealed record ModelRow(string Id, string Name, string Detail, bool IsSlow, bool IsRecommended, bool IsDownloaded,
        bool IsInUse, bool IsPicked, bool CanUse, bool CanDownload)
    {
        public bool IsOnlyPicked => IsPicked && !IsInUse && !CanDownload;
    }

    private System.Collections.Generic.IReadOnlyList<string>? _installedModels; // null = not known (the AI app has not answered)

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ModelRows), nameof(ShowAllModelsLabel))]
    private bool _showAllModels;
    public string ShowAllModelsLabel => L(ShowAllModels ? "Settings_Smart_ShowFewer" : "Settings_Smart_ShowAll");
    [RelayCommand] private void ToggleAllModels() => ShowAllModels = !ShowAllModels;

    private string WantedModel => AutoPowerModelSwitch && PowerStateService.ReadPowerState() == PowerState.Battery ? BatteryModel : SelectedModel;
    private string? ModelInUse => AIFeaturesEnabled && AiServiceState == AIServiceState.Running && _installedModels != null
        ? LocalAIService.PickInstalled(WantedModel, _installedModels) : null;

    /// <summary>An app that loads its models itself has nothing to choose from until it answers.</summary>
    public bool ShowModels => CanDownloadModel || _installedModels is { Count: > 0 };

    public System.Collections.Generic.IReadOnlyList<ModelRow> ModelRows =>
        BuildModelRows(_installedModels, SelectedModel, ModelInUse, _hardware, CanDownloadModel, ShowAllModels, L);

    /// <summary>The rows of the AI model list: known models that fit, plus the ones installed or picked, each once.</summary>
    internal static System.Collections.Generic.IReadOnlyList<ModelRow> BuildModelRows(System.Collections.Generic.IReadOnlyList<string>? installed,
        string picked, string? inUse, HardwareInfo? hw, bool canDownload, bool all, Func<string, string> loc)
    {
        bool Has(string id) => installed?.Any(i => LocalAIService.IsSameModel(i, id)) == true;
        var known = (all ? AIModelCatalog.All : AIModelCatalog.Ladder).Select(m => m.OllamaId)
            .Concat(AIModelCatalog.All.Select(m => m.OllamaId).Where(id => Has(id) || id == picked))
            .Append(picked)
            .Where(id => installed == null || canDownload || Has(id)); // an app that cannot download: only what it has
        var others = (installed ?? []).Where(i => !AIModelCatalog.All.Any(m => LocalAIService.IsSameModel(i, m.OllamaId)));
        return known.Concat(others).Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(id => (Id: id, Model: AIModelCatalog.All.FirstOrDefault(m => m.OllamaId == id)))
            .OrderBy(x => x.Model?.WeightSizeGB ?? double.MaxValue)
            .Select(x =>
            {
                var fit = AIModelCatalog.FitOn(x.Model, hw);
                var isPicked = string.Equals(x.Id, picked, StringComparison.OrdinalIgnoreCase);
                var has = Has(x.Id);
                var detail = string.Join("  ·  ", new[]
                {
                    x.Model == null ? null : string.Format(loc("Settings_Smart_Fit_Size"), x.Model.WeightSizeGB),
                    fit == ModelFit.Unknown ? null : loc("Settings_Smart_Fit_" + fit),
                    has ? loc("Settings_Smart_Downloaded") : null,
                }.Where(t => t != null));
                return new ModelRow(x.Id, x.Model?.DisplayName ?? x.Id, detail, fit is ModelFit.Slow or ModelFit.TooBig,
                    x.Id == hw?.RecommendedModel, has, inUse != null && LocalAIService.IsSameModel(inUse, x.Id), isPicked,
                    CanUse: !isPicked && (has || installed == null), CanDownload: installed != null && !has && canDownload);
            }).ToList();
    }

    private static string ModelName(string id) => AIModelCatalog.All.FirstOrDefault(m => LocalAIService.IsSameModel(id, m.OllamaId))?.DisplayName ?? id;

    [RelayCommand] private void PickModel(string id) => SelectedModel = id;

    [ObservableProperty] private string _otherModel = string.Empty;
    [ObservableProperty] private string _otherModelNote = string.Empty; // under the box: the download line is at the top of the page

    /// <summary>Uses the typed model; downloads it first when it is not on this PC.</summary>
    [RelayCommand]
    private async Task UseOtherModelAsync()
    {
        var name = OtherModel.Trim();
        if (name.Length == 0 || IsDownloadingModel) return;
        OtherModelNote = IsModelName(name) ? string.Empty : L("Settings_Smart_Other_Bad");
        if (OtherModelNote.Length > 0) return;
        if (_installedModels?.FirstOrDefault(i => LocalAIService.IsSameModel(i, name)) is { } here) PickModel(here);
        else await DownloadModelAsync(name);
        if (LocalAIService.IsSameModel(SelectedModel, name)) OtherModel = string.Empty;
        else OtherModelNote = L("Settings_Smart_Other_Failed");
    }

    /// <summary>"gemma3", "gemma3:12b", "someone/model:tag" or "hf.co/someone/model:tag".</summary>
    internal static bool IsModelName(string name) =>
        name.Length <= 200 && System.Text.RegularExpressions.Regex.IsMatch(name, @"^[A-Za-z0-9][\w.-]*(/[\w.-]+){0,3}(:[\w.-]+)?$");

    /// <summary>Models to choose from for battery use: the downloaded ones, plus the saved choice.</summary>
    public System.Collections.Generic.IReadOnlyList<string> BatteryModelOptions =>
        (_installedModels ?? []).Append(BatteryModel).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    public bool HasBattery { get; } = PowerStateService.HasBattery();

    private void RaiseModels()
    {
        foreach (var name in new[] { nameof(ShowModels), nameof(ModelRows), nameof(AIStatusText), nameof(AIStatusDotBrush), nameof(CanDownloadWanted), nameof(DownloadWantedLabel) })
            OnPropertyChanged(name);
    }

    /// <summary>On battery another model may be in use.</summary>
    public void OnPowerStateChanged() => RaiseModels();

    private async Task RefreshModelsAsync()
    {
        _installedModels = AiServiceState == AIServiceState.Running ? await _localAI.GetInstalledModelsAsync() : null;
        OnPropertyChanged(nameof(BatteryModelOptions));
        OnPropertyChanged(nameof(BatteryModel)); // the dropdown lost its choice with the old list
        RaiseModels();
    }

    partial void OnAiServiceStateChanged(AIServiceState value)
    {
        _ = RefreshModelsAsync();
        UpdateSetupList();
    }

    [ObservableProperty] private bool _isDetectingHardware;
    [ObservableProperty] private bool _isDownloadingModel;
    [ObservableProperty] private double _modelDownloadProgress;
    [ObservableProperty] private string _modelDownloadStatus = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanDownloadModel))]
    private AIServiceState _aiServiceState = AIServiceState.Stopped;

    /// <summary>Only a backend that can pull models (Ollama) offers downloads. Re-read on every status change.</summary>
    public bool CanDownloadModel => _localAI.CanDownloadModels;

    private bool IsWantedMissing => AiServiceState == AIServiceState.Running && CanDownloadModel && _installedModels?.Any(i => LocalAIService.IsSameModel(i, WantedModel)) == false;
    public bool CanDownloadWanted => IsWantedMissing;
    public string DownloadWantedLabel => AIModelCatalog.All.FirstOrDefault(m => m.OllamaId == WantedModel) is { } m
        ? string.Format(L("Settings_Smart_DownloadSize"), m.WeightSizeGB) : L("Settings_Smart_Download");

    /// <summary>What is going on, in one sentence.</summary>
    public string AIStatusText => !AIFeaturesEnabled ? L("Settings_Dynamic_AI_Desc_Stopped") : AiServiceState switch
    {
        AIServiceState.Running when _installedModels == null => L("Settings_Dynamic_AI_Desc_Loading"),
        AIServiceState.Running when ModelInUse == null => L("Settings_Smart_Status_NoModel"),
        AIServiceState.Running when IsWantedMissing && ModelInUse is { } used => string.Format(L("Settings_Smart_Status_Instead"), ModelName(WantedModel), ModelName(used)),
        AIServiceState.Running when ModelInUse is { } used => string.Format(L("Settings_Smart_Status_InUse"), ModelName(used)),
        AIServiceState.Starting => L("Settings_Dynamic_AI_Desc_Loading"),
        _ when SelectedAiApp is { Manifest.Id: "jan" } jan && jan.SecretSettings.All(s => !s.HasStoredSecret) => L("Settings_Smart_Status_JanKey"), // it refuses every call without one
        _ => string.Format(L("Settings_Dynamic_AI_Desc_Error"), SelectedAiApp?.Name ?? "Ollama")
    };

    // Looked up for the current theme variant: the plain indexer misses colours that differ between light and dark, which left the dot invisible.
    internal static IBrush ThemeBrush(string key) =>
        Application.Current is { } app && app.TryGetResource(key, app.ActualThemeVariant, out var v) && v is IBrush b ? b : Brushes.Gray;

    public IBrush AIStatusDotBrush => ThemeBrush((AIFeaturesEnabled ? AiServiceState : AIServiceState.Stopped) switch
    {
        AIServiceState.Running => IsWantedMissing ? "BrushAmber" : "BrushGreen",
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
            _hardware = info;
            _hardwareError = null;
            RaiseModels();

            var currentPrefs = _prefsService.Current;
            if (string.IsNullOrEmpty(currentPrefs.SelectedAIModel))
                SelectedModel = info.RecommendedModel ?? AIModelCatalog.Ladder[0].OllamaId;
            else
                OnPropertyChanged(nameof(SelectedModel));

            var batteryModel = AIModelCatalog.SuggestBatteryModel(info.RamGB);

            if (string.IsNullOrEmpty(currentPrefs.BatteryModel)) BatteryModel = batteryModel;
            else OnPropertyChanged(nameof(BatteryModel));
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[Settings] Hardware detection failed");
            _hardwareError = ex.Message;
        }
        finally
        {
            IsDetectingHardware = false;
            OnPropertyChanged(nameof(HardwareLine));
        }
    }

    /// <summary>Downloads a model from the list and uses it; without an id, the one that is wanted but missing.</summary>
    [RelayCommand]
    private async Task DownloadModelAsync(string? id)
    {
        if (IsDownloadingModel) return;
        var model = id ?? WantedModel;

        IsDownloadingModel = true;
        ModelDownloadProgress = 0;
        ModelDownloadStatus = string.Format(L("Settings_Dynamic_Model_Downloading"), ModelName(model));
        try
        {
            var progress = new Progress<double>(percentage =>
            {
                ModelDownloadProgress = percentage * 100;
                ModelDownloadStatus = string.Format(
                    L("Settings_Dynamic_Model_DownloadingPct"), ModelName(model), percentage);
            });
            await _localAI.DownloadModelAsync(model, progress);
            ModelDownloadStatus = string.Format(L("Settings_Dynamic_Model_Success"), ModelName(model));
            if (id != null) SelectedModel = id;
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
            var reachable = await _localAI.PingAsync();
            AiServiceState = reachable ? AIServiceState.Running : AIServiceState.Error;
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[Settings] AI connection check failed");
            AiServiceState = AIServiceState.Error;
        }
    }

    /// <summary>Checks once at start whether the AI program answers.</summary>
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

    /// <summary>Checks every 30 seconds whether the AI program still answers.</summary>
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
            if (!AIFeaturesEnabled) return;

            var reachable = await _localAI.PingAsync();
            // One that was never there is still just "stopped"; it may have been started since.
            Dispatcher.UIThread.Post(() => AiServiceState = reachable ? AIServiceState.Running
                : AiServiceState == AIServiceState.Stopped ? AIServiceState.Stopped : AIServiceState.Error);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[Settings] AI health check failed");
            Dispatcher.UIThread.Post(() => AiServiceState = AIServiceState.Error);
        }
    }

    /// <summary>Ends the 30-second check.</summary>
    public void StopHealthCheck()
    {
        _aiHealthTimer?.Dispose();
        _aiHealthTimer = null;
    }

    /// <summary>Changes the AI state shown in Settings; may be called from any thread.</summary>
    public void SetAIServiceState(AIServiceState state)
    {
        if (Dispatcher.UIThread.CheckAccess()) AiServiceState = state;
        else Dispatcher.UIThread.Post(() => AiServiceState = state);
    }
}