namespace NullWave.Plugins.Contracts;

/// <summary>What a provider does. Persisted by name: append new values, never rename.</summary>
public enum ProviderKind
{
    Download,
    Metadata,
    Search,
    PlaylistImport,
    Radio,
    Mood,
    Weather,
    Scrobble,
    Lyrics,
    Discovery
}
