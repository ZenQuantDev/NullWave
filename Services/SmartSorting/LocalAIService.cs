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

    private string _batteryModel = "qwen2.5:3b";
    private string _preferredPerformanceModel = "gemma3:4b";

    private volatile string _currentModel = "qwen2.5:3b";
    private volatile PowerState _currentPowerState = PowerState.AC;
    private volatile bool _autoPowerSwitch = true;

    private volatile bool _isReachable = true;
    public bool IsReachable => _isReachable;

    // FIX: Track if we have actually probed Ollama at least once.
    private volatile bool _reachabilityProbed;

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

    public void Shutdown() => _cts.Cancel();

    public void Dispose()
    {
        _cts.Cancel();
        _stateQueue.Writer.TryComplete();
        _cts.Dispose();
    }
}
