using System.Runtime.Serialization;

namespace NullWave.Taskbar;

// What NullWave sends: one line of JSON for every change, always the whole state and never only what is new. So a lost or late line does no harm.
// The same records are in NullWave, in Services/System/TaskbarPlayer.cs (TaskbarPlayerState and below). A new value has to be added on both sides.

/// <summary>Everything NullWave says: always the whole state (see TaskbarPlayerState in NullWave).</summary>
[DataContract]
internal sealed class PlayerState
{
    [DataMember(Name = "song")] public string? Song { get; set; }          // its id, to see that another one plays; null = nothing is loaded
    [DataMember(Name = "title")] public string? Title { get; set; }
    [DataMember(Name = "artist")] public string? Artist { get; set; }
    [DataMember(Name = "cover")] public string? Cover { get; set; }        // path of the picture; null = a note is shown
    [DataMember(Name = "colour")] public string? Colour { get; set; }      // main colour of the cover, "#RRGGBB"
    [DataMember(Name = "accent")] public string? Accent { get; set; }      // of the line, as the user chose it; null = as the text
    [DataMember(Name = "playing")] public bool Playing { get; set; }
    [DataMember(Name = "progress")] public double Progress { get; set; }   // 0 to 1; below 0 = radio, no line
    [DataMember(Name = "length")] public double Length { get; set; }       // in seconds
    [DataMember(Name = "favorite")] public bool Favorite { get; set; }
    [DataMember(Name = "shown")] public bool Shown { get; set; }           // the player in the taskbar; the card and the small window do not need it
    [DataMember(Name = "at")] public double At { get; set; }               // 0 = left end of the taskbar, 1 = right end
    [DataMember(Name = "looks")] public PlayerLooks Looks { get; set; } = new();
    [DataMember(Name = "upNext")] public string? UpNext { get; set; }      // title of the next song, for the small window
    [DataMember(Name = "announce")] public bool Announce { get; set; }     // a new song may open the small window
    [DataMember(Name = "seconds")] public int Seconds { get; set; }        // and it stays this long
    [DataMember(Name = "volume")] public double Volume { get; set; }
    [DataMember(Name = "lyric")] public SungLine? Lyric { get; set; }      // null = not wanted
    [DataMember(Name = "card")] public CardLooks? Card { get; set; }       // null = no card on the desktop
    [DataMember(Name = "texts")] public PlayerTexts Texts { get; set; } = new();
    [OnDeserialized] private void Complete(StreamingContext _) => (Looks, Texts) = (Looks ?? new(), Texts ?? new()); // the reader skips what stands above
}

/// <summary>What the user chose in Settings > Taskbar and desktop. The words are in SettingsViewModel.Taskbar.cs; NullWave sends no others.</summary>
[DataContract]
internal sealed class PlayerLooks
{
    [DataMember(Name = "cover")] public string? Cover { get; set; }
    [DataMember(Name = "buttons")] public string? Buttons { get; set; }
    [DataMember(Name = "line")] public string? Line { get; set; }
    [DataMember(Name = "back")] public string? Back { get; set; }
    [DataMember(Name = "width")] public int Width { get; set; }
    [DataMember(Name = "artist")] public bool Artist { get; set; }
    [DataMember(Name = "scroll")] public bool Scroll { get; set; }
    [DataMember(Name = "motion")] public string? Motion { get; set; }
    [DataMember(Name = "hover")] public bool Hover { get; set; }
    [DataMember(Name = "screen")] public string? Screen { get; set; }
    public int ScreenNumber => Screen switch { "second" => 1, "third" => 2, "fourth" => 3, _ => 0 };
    public int ButtonCount => Buttons switch { "none" => 0, "play" => 1, "favorite" => 4, _ => 3 };
}

/// <summary>The card on the desktop. X and Y: its upper left corner in real pixels, null = never dragged.</summary>
[DataContract]
internal sealed class CardLooks
{
    [DataMember(Name = "x")] public double? X { get; set; }
    [DataMember(Name = "y")] public double? Y { get; set; }
    [DataMember(Name = "size")] public string? Size { get; set; }
    [DataMember(Name = "back")] public string? Back { get; set; }
    [DataMember(Name = "locked")] public bool Locked { get; set; }
}

/// <summary>The words that are sung now; an empty text = nothing just now. Line: its number in the song. Seconds: until the next line, 0 = nothing follows.</summary>
[DataContract]
internal sealed class SungLine
{
    [DataMember(Name = "text")] public string? Text { get; set; }
    [DataMember(Name = "line")] public int Line { get; set; }
    [DataMember(Name = "seconds")] public double Seconds { get; set; }
}

/// <summary>The words on the buttons, in the language of NullWave: this program has no texts of its own.</summary>
[DataContract]
internal sealed class PlayerTexts
{
    [DataMember(Name = "previous")] public string? Previous { get; set; }
    [DataMember(Name = "playPause")] public string? PlayPause { get; set; }
    [DataMember(Name = "next")] public string? Next { get; set; }
    [DataMember(Name = "favorite")] public string? Favorite { get; set; }
    [DataMember(Name = "open")] public string? Open { get; set; }
    [DataMember(Name = "upNext")] public string? UpNext { get; set; }
    [DataMember(Name = "volume")] public string? Volume { get; set; }
}
