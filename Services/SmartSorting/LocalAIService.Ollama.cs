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

    /// <summary>The models the backend has on disk, without embedding models (they cannot answer prompts).</summary>
    public async Task<IReadOnlyList<string>> GetInstalledModelsAsync()
    {
        if (_provider() is not { } provider) return [];
        var all = await ProviderCaller.CallAsync<IReadOnlyList<string>>(provider, async ct => await provider.ListModelsAsync(ct), timeout: QuickCall);
        return all?.Where(m => !m.Contains("embed", StringComparison.OrdinalIgnoreCase)).ToList() ?? [];
    }

    /// <summary>True when <paramref name="installed"/> is the model <paramref name="model"/> names; no tag means any tag.</summary>
    public static bool IsSameModel(string installed, string model) =>
        string.Equals(installed, model, StringComparison.OrdinalIgnoreCase)
        || (!model.Contains(':') && installed.StartsWith(model + ":", StringComparison.OrdinalIgnoreCase));

    /// <summary>The model a request will run on: the wanted one, else the known one that picks best, else any. Null when nothing is installed.</summary>
    public static string? PickInstalled(string wanted, IReadOnlyList<string> installed) =>
        installed.FirstOrDefault(i => IsSameModel(i, wanted))
        ?? AIModelCatalog.All
            .OrderByDescending(m => m.RightPicks).ThenByDescending(m => m.ParametersBillions)
            .Select(m => installed.FirstOrDefault(i => IsSameModel(i, m.OllamaId)))
            .FirstOrDefault(i => i != null)
        ?? installed.FirstOrDefault();

    private async Task<string> ResolveActiveModelAsync()
    {
        var wanted = _currentModel;
        var pick = PickInstalled(wanted, await GetInstalledModelsAsync());
        if (pick == null) Log.Warning("[LocalAI] Configured model '{Model}' not found, no fallbacks.", wanted);
        else if (!IsSameModel(pick, wanted) && pick != _usedModel) Log.Information("[LocalAI] '{Wanted}' is not downloaded, using '{Fallback}'.", wanted, pick);
        return _usedModel = pick ?? wanted;
    }

    /// <summary>Frees the memory of the model used last.</summary>
    public Task UnloadCurrentModelAsync() => UnloadModelAsync(_usedModel ?? _currentModel);

    /// <summary>Asks the AI program to free the memory of this model. Waits half a second at most.</summary>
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
