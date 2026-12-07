using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Plugins.Contracts;
using NullWave.Services.Plugins;
using Serilog;

namespace NullWave.Services.SmartSorting;

// Talking to the model backend (the Mood provider). Everything goes through ProviderCaller.
public partial class LocalAIService
{
    private static readonly TimeSpan QuickCall = TimeSpan.FromSeconds(5);

    /// <summary>Checks the backend and updates <see cref="IsReachable"/> and the provider's state.</summary>
    public async Task<bool> PingAsync()
    {
        var provider = _provider();
        var up = provider != null &&
                 await ProviderCaller.CallAsync(provider, ct => provider.PingAsync(ct), fallback: false, timeout: QuickCall);

        _isReachable = up;
        _reachabilityProbed = true;
        if (provider != null && provider.IsEnabled)
            provider.State = up ? PluginState.Available : PluginState.Unavailable;
        if (!up) Log.Debug("[LocalAIService] Local AI backend not reachable; AI features stay off until it is");
        return up;
    }

    /// <summary>True when the backend answers right now.</summary>
    public async Task<bool> IsBackendRunningAsync()
    {
        var provider = _provider();
        return provider != null &&
               await ProviderCaller.CallAsync(provider, ct => provider.PingAsync(ct), fallback: false, timeout: QuickCall);
    }

    private async Task<IReadOnlyList<string>> GetInstalledModelsAsync()
    {
        var provider = _provider();
        if (provider == null) return Array.Empty<string>();
        return await ProviderCaller.CallAsync<IReadOnlyList<string>>(provider, async ct => await provider.ListModelsAsync(ct), timeout: QuickCall)
               ?? Array.Empty<string>();
    }

    public async Task<bool> IsModelDownloadedAsync(string model)
    {
        var installed = await GetInstalledModelsAsync();
        var targetModel = model.Contains(':') ? model : $"{model}:latest";
        return installed.Any(i => string.Equals(i, targetModel, StringComparison.OrdinalIgnoreCase) || string.Equals(i, model, StringComparison.OrdinalIgnoreCase) || i.StartsWith(model + ":", StringComparison.OrdinalIgnoreCase));
    }

    private async Task<string> ResolveActiveModelAsync()
    {
        if (await IsModelDownloadedAsync(_currentModel)) return _currentModel;
        var installed = await GetInstalledModelsAsync();
        if (installed.Count == 0) { Log.Warning("[LocalAI] Configured model '{Model}' not found, no fallbacks.", _currentModel); return _currentModel; }

        var catalogMatches = AIModelCatalog.All.Where(m => installed.Any(i => i.StartsWith(m.OllamaId, StringComparison.OrdinalIgnoreCase) || string.Equals(i, m.OllamaId, StringComparison.OrdinalIgnoreCase))).ToList();
        if (catalogMatches.Count > 0)
        {
            var best = catalogMatches.OrderByDescending(m => m.ParametersBillions <= 8 ? 1 : 0).ThenByDescending(m => m.ParametersBillions).First();
            var match = installed.First(i => i.StartsWith(best.OllamaId, StringComparison.OrdinalIgnoreCase) || string.Equals(i, best.OllamaId, StringComparison.OrdinalIgnoreCase));
            Log.Information("[LocalAI] Auto-switching to safe installed model '{Fallback}' ({Params}B).", match, best.ParametersBillions);
            _currentModel = match; return match;
        }
        _currentModel = installed[0]; return installed[0];
    }

    public async Task UnloadModelAsync(string modelName)
    {
        if (string.IsNullOrWhiteSpace(modelName) || !_isModelLoaded || _provider() is not { } provider) return;
        // Short: on exit we do not wait; the backend's keep_alive evicts the model anyway.
        var done = await ProviderCaller.CallAsync(provider, async ct =>
        {
            await provider.UnloadModelAsync(modelName, ct);
            return true;
        }, fallback: false, timeout: TimeSpan.FromMilliseconds(500));
        if (done) _isModelLoaded = false;
    }

    /// <summary>True when the active backend can pull models. Only Ollama can; the OpenAI-compatible apps cannot.</summary>
    public bool CanDownloadModels => _provider()?.Id == "ollama";

    /// <summary>Downloads a model through the backend. Throws when the download did not finish.</summary>
    public async Task DownloadModelAsync(string model, IProgress<double>? progress = null, CancellationToken ct = default)
    {
        if (_provider() is not { } provider)
            throw new InvalidOperationException("No local AI backend is available.");

        var ok = await ProviderCaller.CallAsync(provider, t => provider.PullModelAsync(model, progress, t),
            fallback: false, timeout: Timeout.InfiniteTimeSpan, ct: ct);
        if (!ok) throw new InvalidOperationException($"The download of '{model}' did not finish.");
    }

    /// <summary>One generation through the backend. Null means no answer; a dead backend is then marked unreachable.</summary>
    private async Task<string?> GenerateAsync(ModelRequest request, CancellationToken ct)
    {
        if (_provider() is not { } provider) return null;

        var text = await ProviderCaller.CallAsync(provider, t => provider.GenerateAsync(request, t),
            timeout: Timeout.InfiniteTimeSpan, ct: ct);
        if (text == null)
        {
            await PingAsync(); // a model error is not "the backend is gone"; only a failed ping is
            return null;
        }

        _isModelLoaded = true;
        return text;
    }
}
