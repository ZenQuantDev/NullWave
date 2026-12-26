using SQLite;

namespace NullWave.Models;

/// <summary>A game NullWave has seen running, and what the user wants with it.</summary>
[Table("Games")]
public class GameRecord
{
    /// <summary>"steam:805550".</summary>
    [PrimaryKey] public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public long LastSeenUtcMs { get; set; }
    /// <summary>The user's own choice of playlist; null: the learned mix.</summary>
    public string? PlaylistId { get; set; }
    public bool StartByItself { get; set; }
    /// <summary>Never offer music for this game.</summary>
    public bool Never { get; set; }
}
