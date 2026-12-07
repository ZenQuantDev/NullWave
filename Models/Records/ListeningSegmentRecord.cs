using SQLite;

namespace NullWave.Models;

/// <summary>One stretch of audible playback. DayKey (yyyy-MM-dd) is written once and never recomputed.</summary>
[Table("ListeningSegments")]
public class ListeningSegmentRecord
{
    [PrimaryKey]
    public string Id { get; set; } = string.Empty;

    public long StartUtcMs { get; set; }
    public long EndUtcMs { get; set; }
    public double Seconds { get; set; }

    [Indexed]
    public string DayKey { get; set; } = string.Empty;

    public string ZoneId { get; set; } = string.Empty;
    public string Kind { get; set; } = string.Empty;
}
