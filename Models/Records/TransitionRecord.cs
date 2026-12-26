using SQLite;

namespace NullWave.Models;

/// <summary>How one song goes into another one, set by the user. In milliseconds.</summary>
[Table("Transitions")]
public class TransitionRecord
{
    /// <summary>FromId + ">" + ToId.</summary>
    [PrimaryKey] public string Key { get; set; } = "";
    public string FromId { get; set; } = "";
    public string ToId { get; set; } = "";
    public long FromEndMs { get; set; }
    public long ToStartMs { get; set; }
    public long FadeMs { get; set; }
    /// <summary>The lengths of both songs when it was saved: another length means another file.</summary>
    public long FromLengthMs { get; set; }
    public long ToLengthMs { get; set; }
}
