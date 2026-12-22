using System;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Models;
using Serilog;

namespace NullWave.Services.SmartSorting;

public partial class LocalAIService
{
    private async Task StartQueueProcessorAsync()
    {
        var reader = _stateQueue.Reader;
        while (await reader.WaitToReadAsync())
        {
            while (reader.TryRead(out var stateMutationTask))
            {
                try { await stateMutationTask(); }
                catch (Exception ex) { Log.Error(ex, "[LocalAIService] Critical error during sequential state execution pipeline."); }
            }
        }
    }

    private async Task StartHealingPingAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try { await Task.Delay(TimeSpan.FromMinutes(5), ct); }
            catch (TaskCanceledException) { break; }

            if (!_isReachable)
            {
                Log.Debug("[LocalAIService] Running background healing ping...");
                var isUp = await PingAsync();
                if (isUp)
                {
                    Log.Information("[LocalAIService] Healing ping succeeded. Local AI is back online.");
                    FallbackNotice?.Invoke(LocalizationService.Instance["Toast_Ai_Restored"]);
                }
            }
        }
    }

    /// <summary>Queues the picked model, the battery model and whether to switch on battery; applied in order with power changes.</summary>
    public void ConfigureModels(string model, string batteryModel, bool switchOnBattery)
    {
        _stateQueue.Writer.TryWrite(async () =>
        {
            await UpdateStateAndApplyAsync("Configuration Update", () =>
            {
                _pickedModel = model;
                _batteryModel = batteryModel;
                _autoPowerSwitch = switchOnBattery;
            });
        });
    }

    /// <summary>The model that should be used now: the picked one, or the battery model while on battery with switching on.</summary>
    public string CurrentModel => _currentModel;

    /// <summary>Queues a power-state change so the model can switch when auto-switch is on.</summary>
    public void OnPowerStateChanged(PowerState state)
    {
        _stateQueue.Writer.TryWrite(async () =>
        {
            await UpdateStateAndApplyAsync($"Power Shift to {state}", () => _currentPowerState = state);
        });
    }

    private async Task UpdateStateAndApplyAsync(string contextSource, Action stateMutation)
    {
        await _aiEngineLock.WaitAsync();
        try
        {
            stateMutation();
            var target = (_autoPowerSwitch && _currentPowerState == PowerState.Battery ? _batteryModel : _pickedModel)?.Trim();
            if (string.IsNullOrEmpty(target) || string.Equals(_currentModel, target, StringComparison.OrdinalIgnoreCase)) return;

            var loaded = _usedModel ?? _currentModel; // may be a stand-in for a model that is not downloaded
            _currentModel = target;
            _usedModel = null;
            await SwapModelAsync(contextSource, loaded, target);
        }
        finally { _aiEngineLock.Release(); }
    }

    // Only a loaded model is really swapped (evicted). Before the first generation nothing is loaded,
    // so a startup model choice is a quiet selection, not an INF "Swapping models" line.
    internal async Task<bool> SwapModelAsync(string source, string? oldModel, string newModel)
    {
        if (!_isModelLoaded || string.IsNullOrWhiteSpace(oldModel))
        {
            Log.Debug("[LocalAIService] [{Source}] Model set to '{New}' (no model loaded yet).", source, newModel);
            return false;
        }
        Log.Information("[LocalAIService] [{Source}] Swapping models from '{Old}' to '{New}'", source, oldModel, newModel);
        await UnloadModelAsync(oldModel);
        return true;
    }
}