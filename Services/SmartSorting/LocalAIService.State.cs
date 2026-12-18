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
                    FallbackNotice?.Invoke("Local AI connection restored! AI features are back online.");
                }
            }
        }
    }

    /// <summary>Queues the battery model, the performance model and the auto-switch choice; the change is applied in order with other state changes.</summary>
    public void ConfigurePowerModels(string batteryModel, string performanceModel, bool autoSwitch)
    {
        _stateQueue.Writer.TryWrite(async () =>
        {
            await UpdateStateAndApplyAsync("Configuration Update", () =>
            {
                _batteryModel = batteryModel;
                _preferredPerformanceModel = performanceModel;
                _autoPowerSwitch = autoSwitch;
            });
        });
    }

    public string CurrentModel
    {
        get => _currentModel;
        set
        {
            if (_autoPowerSwitch && _currentPowerState == PowerState.Battery)
            {
                Log.Debug("[LocalAIService] Ignoring CurrentModel override to '{Requested}' because system is on Battery power.", value);
                return;
            }
            var newValue = value?.Trim();
            if (string.IsNullOrEmpty(newValue)) return;
            if (!string.Equals(_currentModel, newValue, StringComparison.OrdinalIgnoreCase))
            {
                var oldModel = _currentModel;
                _currentModel = newValue;
                _stateQueue.Writer.TryWrite(async () =>
                {
                    await _aiEngineLock.WaitAsync();
                    try
                    {
                        await SwapModelAsync("Manual Override", oldModel, newValue);
                    }
                    finally { _aiEngineLock.Release(); }
                });
            }
        }
    }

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
            string? targetModel = (_autoPowerSwitch && _currentPowerState == PowerState.Battery) ? _batteryModel : _preferredPerformanceModel;
            targetModel = targetModel?.Trim();
            if (string.IsNullOrEmpty(targetModel)) return;

            if (!string.Equals(_currentModel, targetModel, StringComparison.OrdinalIgnoreCase))
            {
                // FIX: Only swap if we have actually probed Ollama and it is reachable.
                // Prevents phantom "Swapping models" INF logs on cold start before the first ping completes.
                if (_reachabilityProbed && !_isReachable)
                {
                    Log.Debug("[LocalAIService] [{Source}] Skipping model swap to '{New}' because Ollama is unreachable.", contextSource, targetModel);
                    return;
                }

                var oldModel = _currentModel;
                _currentModel = targetModel;
                await SwapModelAsync(contextSource, oldModel, targetModel);
            }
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