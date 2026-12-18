using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace NullWave.Models;

public sealed record ProfileSharePayload
{
    public int V { get; init; } = 1;
    public string Code { get; init; } = "";
    public string Name { get; init; } = "";
    public string Bio { get; init; } = "";
    public List<string> TopArtists { get; init; } = new();
    public List<string> TopTags { get; init; } = new();
    public List<SharedTrack> TopTracks { get; init; } = new();
    public List<string> Badges { get; init; } = new();
    public int Tracks { get; init; }
    public int Favorites { get; init; }
    public int Hours { get; init; }
    public string Accent { get; init; } = "#F2A33C";
    /// <summary>Signer's public key (SubjectPublicKeyInfo, base64). Only in signed (NW2) payloads.</summary>
    public string PubKey { get; init; } = "";
    /// <summary>Set by Decode after the signature checked out; never read from the payload itself.</summary>
    [JsonIgnore] public bool IsVerified { get; init; }

    /// <summary>A track shown on a shared profile: just title and artist.</summary>
    public sealed record SharedTrack(string Title, string Artist);
}