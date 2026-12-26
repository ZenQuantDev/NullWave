using SQLite;

namespace NullWave.Models;

/// <summary>One counted play. Title and artist are kept as they were, so the row stays readable when the song is gone.
/// DayKey (yyyy-MM-dd) is written once and never recomputed.</summary>
[Table("Plays")]
public class PlayRecord
{
    [PrimaryKey]
    public string Id { get; set; } = string.Empty;

    [Indexed]
    public string TrackId { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;
    public string Artist { get; set; } = string.Empty;

    [Indexed]
    public long StartUtcMs { get; set; }

    public double Seconds { get; set; }
    public string DayKey { get; set; } = string.Empty;
    public string Kind { get; set; } = string.Empty;

    /// <summary>The game that ran while it was played ("steam:805550"), or null.</summary>
    [Indexed]
    public string? GameId { get; set; }
}
