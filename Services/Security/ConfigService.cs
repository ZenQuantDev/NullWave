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
}
