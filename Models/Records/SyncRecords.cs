using SQLite;

namespace NullWave.Models;

// The tables of library sync (docs/guides/14-library-sync.md). They are empty until the user switches sync on.

/// <summary>One synced thing: a favorite, a playlist, a song's place in one, a deleted song, a group of settings.</summary>
[Table("SyncItems")]
public class SyncItemRecord
{
    [PrimaryKey] public string Key { get; set; } = "";
    public string? Value { get; set; }
    public string Versions { get; set; } = "";
    public long AtUtcMs { get; set; }
    public bool Away { get; set; }
}

/// <summary>How often a song was played on one device.</summary>
[Table("SyncPlays")]
public class SyncPlayRecord
{
    /// <summary>Song + "|" + Device.</summary>
    [PrimaryKey] public string Key { get; set; } = "";
    public int Count { get; set; }
}

/// <summary>A song id that counts for another one since two copies became one.</summary>
[Table("SyncJoined")]
public class SyncJoinedRecord
{
    [PrimaryKey] public string Key { get; set; } = "";
    public string Kept { get; set; } = "";
}

/// <summary>A song or playlist of another device that is one of ours.</summary>
[Table("SyncLinks")]
public class SyncLinkRecord
{
    /// <summary>Device + "|" + their id.</summary>
    [PrimaryKey] public string Key { get; set; } = "";
    public string OurId { get; set; } = "";
}

/// <summary>What the user has to decide, or what was decided by time and can be taken back.</summary>
[Table("SyncQuestions")]
public class SyncQuestionRecord
{
    [PrimaryKey] public string Id { get; set; } = "";
    public string Key { get; set; } = "";
    public string Device { get; set; } = "";
    public string? Value { get; set; }
    public string Versions { get; set; } = "";
    public long AtUtcMs { get; set; }
    public long AskedUtcMs { get; set; }
    public long DecidedUtcMs { get; set; }
}

/// <summary>This device in sync: one row.</summary>
[Table("SyncDevice")]
public class SyncDeviceRecord
{
    [PrimaryKey] public int Id { get; set; } = 1;
    public string Me { get; set; } = "";
    public string PlaysId { get; set; } = "";
    public long Counter { get; set; }
}
