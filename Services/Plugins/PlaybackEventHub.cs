using System;
using System.Reflection;
using System.Threading.Tasks;
using NullWave.Plugins.Contracts;
using Serilog;

namespace NullWave.Services.Plugins;

/// <summary>
/// The player's events for plugins (<see cref="IPluginHost.Events"/>). The app raises them; every handler runs on the
/// thread pool in its own try/catch, so a slow or failing plugin cannot stall the player or the other plugins.
/// </summary>
public sealed class PlaybackEventHub : IPlaybackEvents
{
    public static PlaybackEventHub Shared { get; } = new();

    public event Action<TrackInfo>? TrackStarted;
    public event Action<TrackInfo>? TrackFinished;
    public event Action<TrackInfo>? PlaybackPaused;
    public event Action<TrackInfo>? PlaybackResumed;

    /// <summary>Tells subscribed plugins a track started; one plugin failing doesn't stop the others.</summary>
    public Task RaiseTrackStarted(TrackInfo track) => Raise(TrackStarted, track, nameof(TrackStarted));
    /// <summary>Tells subscribed plugins a track finished.</summary>
    public Task RaiseTrackFinished(TrackInfo track) => Raise(TrackFinished, track, nameof(TrackFinished));
    /// <summary>Tells subscribed plugins playback paused.</summary>
    public Task RaisePaused(TrackInfo track) => Raise(PlaybackPaused, track, nameof(PlaybackPaused));
    /// <summary>Tells subscribed plugins playback resumed.</summary>
    public Task RaiseResumed(TrackInfo track) => Raise(PlaybackResumed, track, nameof(PlaybackResumed));

    /// <summary>Detaches the handlers of an unloaded plugin, whether or not it did so itself.</summary>
    public void Drop(Assembly plugin)
    {
        TrackStarted = Without(TrackStarted, plugin);
        TrackFinished = Without(TrackFinished, plugin);
        PlaybackPaused = Without(PlaybackPaused, plugin);
        PlaybackResumed = Without(PlaybackResumed, plugin);
    }

    private static Action<TrackInfo>? Without(Action<TrackInfo>? handlers, Assembly plugin)
    {
        foreach (var handler in handlers?.GetInvocationList() ?? [])
            if (handler.Method.DeclaringType?.Assembly == plugin)
                handlers -= (Action<TrackInfo>)handler;
        return handlers;
    }

    /// <summary>Returns once every handler has run (tests await it; the app does not).</summary>
    internal static Task Raise(Action<TrackInfo>? handlers, TrackInfo track, string name)
    {
        if (handlers == null) return Task.CompletedTask;
        var tasks = Array.ConvertAll(handlers.GetInvocationList(), handler => Task.Run(() =>
        {
            try { ((Action<TrackInfo>)handler).Invoke(track); }
            catch (Exception ex)
            {
                Log.Warning(ex, "[PlaybackEventHub] {Event} handler in {Assembly} failed",
                    name, handler.Method.DeclaringType?.Assembly.GetName().Name);
            }
        }));
        return Task.WhenAll(tasks);
    }
}
