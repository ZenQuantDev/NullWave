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

    /// <summary>The user's own transitions on this page, by the song they lead to; empty while the page shows another order.</summary>
    public IReadOnlyDictionary<Guid, Transition> OwnTransitions { get; private set; } = new Dictionary<Guid, Transition>();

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

    /// <summary>The song before this one, when <see cref="NextForTransition"/> gives this one for it.</summary>
    public Track? BeforeTransition(Track track) =>
        FilteredTracks.IndexOf(track) is > 0 and var at && NextForTransition(FilteredTracks[at - 1]) == track ? FilteredTracks[at - 1] : null;

    private static bool Usable(Track t) => t.MediaType == MediaType.Music && t.Duration > TimeSpan.Zero && File.Exists(t.FilePath);

    private void RefreshTransitions()
    {
        var own = new Dictionary<Guid, Transition>();
        if (_transitions != null && IsDragReorderEnabled)
            foreach (var (from, to) in FilteredTracks.Zip(FilteredTracks.Skip(1)))
                if (_transitions.Find(from, to) is { } transition) own[to.Id] = transition;
        if (own.Count == OwnTransitions.Count && !own.Except(OwnTransitions).Any()) return;
        OwnTransitions = own;
        OnPropertyChanged(nameof(OwnTransitions));
    }
}
