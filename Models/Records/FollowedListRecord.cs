using SQLite;

namespace NullWave.Models;

/// <summary>A NullWave playlist that follows a YouTube playlist.</summary>
[Table("FollowedLists")]
public class FollowedListRecord
{
    [PrimaryKey] public string Id { get; set; } = "";
    public string Url { get; set; } = "";
    /// <summary>YouTube's id of the list.</summary>
    [Indexed(Unique = true)] public string ListId { get; set; } = "";
    public string PlaylistId { get; set; } = "";
    /// <summary>New songs are downloaded without asking.</summary>
    public bool AutoAdd { get; set; }
    /// <summary>The last time the list was read, also when it was too short to be believed.</summary>
    public long LastCheckedUtcMs { get; set; }
    /// <summary>The last try, also a failed one.</summary>
    public long LastTriedUtcMs { get; set; }
    public long LastFailedDayUtcMs { get; set; }
    /// <summary>Days in a row on which the list could not be read. Only for the message.</summary>
    public int FailedDays { get; set; }
    /// <summary>Days in a row on which the list was too short to be believed.</summary>
    public int ShortDays { get; set; }
}

/// <summary>One song of a followed playlist, kept also after YouTube lost it.</summary>
[Table("FollowedItems")]
public class FollowedItemRecord
{
    /// <summary>FollowId + "|" + Url.</summary>
    [PrimaryKey] public string Key { get; set; } = "";
    [Indexed] public string FollowId { get; set; } = "";
    public string Url { get; set; } = "";
    public string Title { get; set; } = "";
    public string Channel { get; set; } = "";
    public long FirstSeenUtcMs { get; set; }
    public long LastSeenUtcMs { get; set; }
    /// <summary>A FollowedState.</summary>
    public int State { get; set; }
    /// <summary>Found, and neither added nor dismissed yet.</summary>
    public bool Pending { get; set; }
    /// <summary>Pending, and in the list: a song that left it is offered again when it comes back.</summary>
    [Ignore] public bool Offered => Pending && State == (int)NullWave.Services.FollowedState.There;
    /// <summary>Failed downloads; after 3 it is not tried by itself any more.</summary>
    public int Tries { get; set; }
}
