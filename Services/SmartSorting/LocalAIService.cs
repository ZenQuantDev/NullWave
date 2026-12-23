using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using NullWave.Models;
using NullWave.Plugins.Contracts;
using Serilog;

namespace NullWave.Services.SmartSorting;

/// <summary>
/// NullWave's local AI: prompts, answer parsing, keyword fallback, model choice by power state. The model
/// itself runs in the active Mood provider (the bundled Ollama plugin); every call to it goes through
/// ProviderCaller. No provider means the keyword fallbacks are used.
/// </summary>
public partial class LocalAIService : IDisposable
{
    private static readonly SemaphoreSlim _aiEngineLock = new(1, 1);

    private readonly Func<IMoodProvider?> _provider;

    private readonly Channel<Func<Task>> _stateQueue = Channel.CreateUnbounded<Func<Task>>(new UnboundedChannelOptions
    {
        SingleReader = true,
        AllowSynchronousContinuations = false
    });

    private string _batteryModel = "qwen3.5:2b";
    private string _pickedModel = "qwen3.5:4b";

    private volatile string _currentModel = "qwen3.5:4b";
    private volatile string? _usedModel; // what the last request really ran on; null before the first
    private volatile PowerState _currentPowerState = PowerState.AC;
    private volatile bool _autoPowerSwitch;

    private volatile bool _isReachable = true;
    public bool IsReachable => _isReachable;

    private volatile bool _isModelLoaded;
    public bool IsModelLoaded => _isModelLoaded;

    public event Action<string>? FallbackNotice;

    private readonly CancellationTokenSource _cts = new();

    /// <summary>No backend: every AI feature uses its keyword fallback.</summary>
    public LocalAIService() : this(() => null) { }

    /// <param name="provider">The enabled Mood provider, whatever its current state (the healing ping brings it back).</param>
    public LocalAIService(Func<IMoodProvider?> provider)
    {
        _provider = provider;

        _ = StartQueueProcessorAsync();
        _ = StartHealingPingAsync(_cts.Token);
    }

    /// <summary>Cancels every AI request that is still running, when the app closes.</summary>
    public void Shutdown() => _cts.Cancel();

    public void Dispose()
    {
        _cts.Cancel();
        _stateQueue.Writer.TryComplete();
        _cts.Dispose();
    }
}
