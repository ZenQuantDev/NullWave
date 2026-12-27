using System.Collections.Generic;

namespace NullWave.Helpers;

public record NetworkHost(string Host, string Purpose, string? PluginId = null, bool RequiresKey = false);

public static class NetworkHosts
{
    public static readonly IReadOnlyList<NetworkHost> All = new NetworkHost[]
    {
        new("api.openweathermap.org", "Weather data for mood playlists", "openweather", RequiresKey: true),
        new("ws.audioscrobbler.com", "Last.fm metadata and scrobbling", "lastfm", RequiresKey: true),
        new("www.googleapis.com", "YouTube metadata", "youtube", RequiresKey: true),
        new("img.youtube.com", "YouTube thumbnails", "youtube"),
        new("youtube.com", "Playlists you follow (read by yt-dlp)", "yt-dlp"),
        new("lrclib.net", "LRCLIB lyrics", "lrclib"),
        new("musicbrainz.org", "MusicBrainz metadata, and new releases of artists you follow", "musicbrainz"),
        new("api.acoustid.org", "Finds out what a song is by its sound, only when you press Identify", null, RequiresKey: true),
        new("wikipedia.org", "Artist biography and photo when no other source has them (en and ru sites)", null),
        new("wikimedia.org", "The artist's photo from Wikipedia, with its author and licence", null),
        new("coverartarchive.org", "Album covers for MusicBrainz matches and new releases", "musicbrainz"),
        new("api.listenbrainz.org", "ListenBrainz scrobbling, and genre tags for the MusicBrainz plugin (no key)", "listenbrainz"),
        new("labs.api.listenbrainz.org", "Finds a song or similar artists for the MusicBrainz plugin", "musicbrainz"),
        new("libre.fm", "Libre.fm scrobbling", "librefm"),
        new("dataservice.accuweather.com", "AccuWeather weather", "accuweather", RequiresKey: true),
        new("api.weatherapi.com", "WeatherAPI.com weather", "weatherapi", RequiresKey: true),
        new("api.open-meteo.com", "Open-Meteo weather", "openmeteo"),
        new("geocoding-api.open-meteo.com", "City search for the weather location, only when you press Search", null),
        new("api.met.no", "MET Norway weather", "metnorway"),
        new("radio-browser.info", "Radio station directory", "radio"),
        new("somafm.com", "SomaFM radio streams, and its channel list with the SomaFM store plugin", "radio"),
        new("laut.fm", "laut.fm stations and streams, only with the laut.fm store plugin", "lautfm"),
        new("open.spotify.com", "Spotify page metadata (scraping)", "spotify"),
        new("github.com", "Update checks", null),
        new("raw.githubusercontent.com", "Plugin store list (signed), only when you open the store", null),
        new("ollama.ai", "Local AI model downloads", "ollama"),
        // NEW: No-API-Key sources
        new("bandcamp.com", "Bandcamp audio downloads and metadata", "yt-dlp"),
        new("audiomack.com", "Audiomack audio downloads and metadata", "yt-dlp"),
        new("archive.org", "Internet Archive audio downloads", "yt-dlp"),
        new("mixcloud.com", "Mixcloud audio downloads", "yt-dlp"),
        new("on.soundcloud.com", "Where a pasted SoundCloud short link leads", null),
    };
}