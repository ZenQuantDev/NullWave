using System;
using System.Collections.Generic;
using System.Linq;
using NullWave.Models;
using NullWave.Plugins.Contracts;

namespace NullWave.Services.Plugins.Store;

/// <summary>One of NullWave's own plugins, known without asking the store: its text is the translated description of its id.</summary>
public sealed record StarterPlugin(string Id, string Name, ProviderKind Kind);

/// <summary>
/// NullWave's own plugins come from the store and not with the app. This decides which of them to offer: a good first set
/// to a new user, and to everyone else the ones they had on when the plugins still came with the app.
/// </summary>
public static class StarterPlugins
{
    /// <summary>Every plugin of NullWave itself except yt-dlp, which is part of the app. A test keeps this in step with <see cref="PluginTrust.BuiltInIds"/>.</summary>
    public static readonly IReadOnlyList<StarterPlugin> All =
    [
        new("musicbrainz", "MusicBrainz", ProviderKind.Metadata),
        new("deezer", "Deezer", ProviderKind.Metadata),
        new("lrclib", "LRCLIB", ProviderKind.Lyrics),
        new("radiobrowser", "Radio Browser", ProviderKind.Radio),
        new("openmeteo", "Open-Meteo", ProviderKind.Weather),
        new("metnorway", "MET Norway (Yr)", ProviderKind.Weather),
        new("openweather", "OpenWeather", ProviderKind.Weather),
        new("accuweather", "AccuWeather", ProviderKind.Weather),
        new("weatherapi", "WeatherAPI.com", ProviderKind.Weather),
        new("ollama", "Ollama Local AI", ProviderKind.Mood),
        new("lmstudio", "LM Studio", ProviderKind.Mood),
        new("llamacpp", "llama.cpp", ProviderKind.Mood),
        new("koboldcpp", "KoboldCpp", ProviderKind.Mood),
        new("jan", "Jan", ProviderKind.Mood),
        new("lastfm", "Last.fm", ProviderKind.Metadata),
        new("listenbrainz", "ListenBrainz", ProviderKind.Scrobble),
        new("librefm", "Libre.fm", ProviderKind.Scrobble),
    ];

    // Free, without a key and useful to everybody.
    private static readonly HashSet<string> FirstSet = new(StringComparer.OrdinalIgnoreCase)
        { "musicbrainz", "deezer", "lrclib", "radiobrowser", "openmeteo" };

    /// <summary>The plugins to offer, and whether each starts ticked. Empty when nothing useful is missing.</summary>
    /// <param name="present">Ids that are on this computer already, in the app or in the plugins folder.</param>
    /// <param name="afterSetup">True right after the first-run setup: the first set is ticked too.</param>
    /// <param name="hasOpenWeatherKey">OpenWeather was on for everybody and does nothing without a key.</param>
    public static IReadOnlyList<(StarterPlugin Plugin, bool Ticked)> Offer(Preferences prefs, IReadOnlySet<string> present, bool afterSetup, bool hasOpenWeatherKey)
    {
        bool WasOn(string id) => id switch
        {
            "ollama" => prefs.AIFeaturesEnabled && PluginEnabledState.Resolve(prefs, id),
            "openweather" => hasOpenWeatherKey && PluginEnabledState.Resolve(prefs, id),
            _ => PluginEnabledState.Resolve(prefs, id, byDefault: id is "musicbrainz" or "openmeteo" or "radiobrowser"),
        };

        var offer = All.Where(p => !present.Contains(p.Id))
            .Select(p => (Plugin: p, Ticked: WasOn(p.Id) || (afterSetup && FirstSet.Contains(p.Id))))
            .Where(x => x.Ticked || FirstSet.Contains(x.Plugin.Id))
            .ToList();
        return offer.Any(x => x.Ticked) ? offer : [];
    }
}
