using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace NullWave.Models;

public class Playlist : NotifyBase
{
    private bool _isPinned;
    private Guid? _folderId;
    private string? _customArtPath;
    private string _name = string.Empty;

    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name
    {
        get => _name;
        set
        {
            if (!SetField(ref _name, value)) return;
            OnPropertyChanged(nameof(IconKind)); // a playlist named "Null" looks different
            OnPropertyChanged(nameof(ArtPath));
        }
    }
    public string? Description { get; set; }
    public DateTime DateCreated { get; set; } = DateTime.UtcNow;
    
    public ObservableCollection<Track> Tracks { get; set; } = new();
    public Dictionary<Guid, DateTime> TrackDateAdded { get; set; } = new();

    /// <summary>When the track was added to this playlist; the playlist's creation date if it is not recorded.</summary>
    public DateTime GetDateAdded(Guid trackId) =>
        TrackDateAdded.TryGetValue(trackId, out var d) && d != default ? d : DateCreated;

    public string? CustomArtPath
    {
        get => _customArtPath;
        set { if (SetField(ref _customArtPath, value)) OnPropertyChanged(nameof(ArtPath)); }
    }

    /// <summary>True for the built-in smart playlists (Recently Added, Most Played, Forgotten Favorites).</summary>
    public bool IsSmart => NullWave.Services.SmartPlaylistIds.ToDefId(Id) != null;

    /// <summary>Easter egg (FUTURE-DESIGN 8): a playlist named exactly "Null" shows its own glyph instead of a track cover (a cover the user picked still wins).</summary>
    public bool IsNullCover => Name == "Null";

    /// <summary>Icon shown when there is no cover. Smart playlists never use a track cover, so each has its own icon.</summary>
    public Material.Icons.MaterialIconKind IconKind => IsNullCover ? Material.Icons.MaterialIconKind.CircleOffOutline : NullWave.Services.SmartPlaylistIds.IconFor(NullWave.Services.SmartPlaylistIds.ToDefId(Id));

    // First track WITH a cover: the newest track is often still downloading its art.
    public string? ArtPath => IsSmart ? null : CustomArtPath ?? (IsNullCover ? null : Tracks.FirstOrDefault(t => !string.IsNullOrEmpty(t.AlbumArtPath))?.AlbumArtPath);

    /// <summary>Call after a song in it got its cover later: <see cref="ArtPath"/> is worked out from the songs, so nothing else announces the change.</summary>
    public void CoverChanged() => OnPropertyChanged(nameof(ArtPath));

    public bool IsPinned
    {
        get => _isPinned;
        set => SetField(ref _isPinned, value);
    }

    public Guid? FolderId
    {
        get => _folderId;
        set => SetField(ref _folderId, value);
    }
}