using System;
using System.Threading;
using CommunityToolkit.Mvvm.ComponentModel;

namespace NullWave.Models;

/// <summary>One playlist that is being read or downloaded.</summary>
public partial class PlaylistImport(string key, CancellationTokenSource cancellation) : ObservableObject
{
    public string Key { get; } = key;

    [ObservableProperty] private string _status = "";
    /// <summary>The person pressed Stop. Closing the app does not set this: then the list continues at the next start.</summary>
    [ObservableProperty] private bool _isStopped;

    /// <summary>Ends this list for good: the current song is cancelled, the waiting ones are dropped.</summary>
    public void Stop()
    {
        IsStopped = true;
        try { cancellation.Cancel(); }
        catch (ObjectDisposedException) { /* it ended at the same moment */ }
    }
}
