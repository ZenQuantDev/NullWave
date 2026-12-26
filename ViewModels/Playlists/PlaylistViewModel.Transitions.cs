using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia.Threading;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;

namespace NullWave.ViewModels;

/// <summary>The user's own transitions between two songs that follow each other in the open playlist.</summary>
public partial class PlaylistViewModel
{
    private TransitionService? _transitions;

    /// <summary>The songs that go into the next one in the user's own way; empty while the page shows another order.</summary>
    public IReadOnlyList<Guid> OwnTransitions { get; private set; } = [];

    public void AttachTransitions(TransitionService transitions)
    {
        _transitions = transitions;
        transitions.Changed += () => Dispatcher.UIThread.Post(RefreshTransitions);
        RefreshTransitions();
    }

    /// <summary>The song after this one, when the user can set how it goes into it: both are music with a file, in the playlist's own order.</summary>
    public Track? NextForTransition(Track track)
    {
        if (!DevMode.ShowFutureFeatures || _transitions == null || !IsDragReorderEnabled) return null;
        var at = FilteredTracks.IndexOf(track);
        return at >= 0 && at < FilteredTracks.Count - 1 && FilteredTracks[at + 1] is var next && Usable(track) && Usable(next) ? next : null;
    }

    private static bool Usable(Track t) => t.MediaType == MediaType.Music && t.Duration > TimeSpan.Zero && File.Exists(t.FilePath);

    private void RefreshTransitions()
    {
        IReadOnlyList<Guid> own = _transitions == null || !IsDragReorderEnabled ? []
            : FilteredTracks.Zip(FilteredTracks.Skip(1)).Where(p => _transitions.Find(p.First, p.Second) != null).Select(p => p.First.Id).ToList();
        if (own.SequenceEqual(OwnTransitions)) return;
        OwnTransitions = own;
        OnPropertyChanged(nameof(OwnTransitions));
    }
}
