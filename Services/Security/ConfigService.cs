using NullWave.Services.Security;
using System;
using NullWave.Services;

namespace NullWave.Services;

public class ConfigService
{
    private readonly KeyStoreService _keyStore;

    public ConfigService(KeyStoreService keyStore)
    {
        _keyStore = keyStore;
    }

    /// <summary>The YouTube key from the key store, else the NULLWAVE_YOUTUBE_KEY environment variable, else empty.</summary>
    public string GetYouTubeApiKey()
        => _keyStore.GetKey("YouTube")
        ?? Environment.GetEnvironmentVariable("NULLWAVE_YOUTUBE_KEY")
        ?? string.Empty;

    /// <summary>The Spotify client id from the key store, else the environment variable, else empty.</summary>
    public string GetSpotifyClientId()
        => _keyStore.GetKey("Spotify:ClientId")
        ?? Environment.GetEnvironmentVariable("NULLWAVE_SPOTIFY_CLIENT_ID")
        ?? string.Empty;

    /// <summary>The Spotify client secret from the key store, else the environment variable, else empty.</summary>
    public string GetSpotifyClientSecret()
        => _keyStore.GetKey("Spotify:ClientSecret")
        ?? Environment.GetEnvironmentVariable("NULLWAVE_SPOTIFY_CLIENT_SECRET")
        ?? string.Empty;

    /// <summary>The SoundCloud client id from the key store, else the environment variable, else empty.</summary>
    public string GetSoundCloudClientId()
        => _keyStore.GetKey("SoundCloud")
        ?? Environment.GetEnvironmentVariable("NULLWAVE_SOUNDCLOUD_CLIENT_ID")
        ?? string.Empty;
}
