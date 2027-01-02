using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using NullWave.Models;

namespace NullWave.ViewModels;

/// <summary>
/// Settings > Taskbar and desktop: the player in the Windows taskbar, the card on the desktop and the small window when the song changes.
/// Services.TaskbarPlayer listens to these properties by their names and sends the small program what changed.
/// </summary>
public partial class SettingsViewModel
{
    /// <summary>Windows only, and hidden until the feature is ready (DevMode).</summary>
    public bool ShowTaskbarPlayer => Services.TaskbarPlayer.IsAvailable;

    /// <summary>The settings that the player in the taskbar and the card on the desktop share.</summary>
    public bool ShowTaskbarLooks => TaskbarPlayer || DesktopCard;

    /// <summary>The song and its buttons in the Windows taskbar.</summary>
    public bool TaskbarPlayer
    {
        get => _prefsService.Current.TaskbarPlayer;
        set { _prefsService.Update(p => p.TaskbarPlayer = value); OnPropertyChanged(); OnPropertyChanged(nameof(ShowTaskbarLooks)); }
    }

    /// <summary>Right or left end; "at" below is the exact place, which a drag can change too.</summary>
    public bool TaskbarPlayerRight
    {
        get => TaskbarPlayerAt > 0.5;
        set { if (value != TaskbarPlayerRight) TaskbarPlayerAt = value ? 1 : 0; } // else a dragged player would jump to the end
    }

    /// <summary>0 = left end of the taskbar, 1 = right end.</summary>
    public double TaskbarPlayerAt
    {
        get => _prefsService.Current.TaskbarPlayerAt;
        set
        {
            _prefsService.Update(p => p.TaskbarPlayerAt = Math.Clamp(value, 0, 1));
            OnPropertyChanged();
            OnPropertyChanged(nameof(TaskbarPlayerRight));
        }
    }

    public bool TaskbarPlayerHidePaused
    {
        get => _prefsService.Current.TaskbarPlayerHidePaused;
        set { _prefsService.Update(p => p.TaskbarPlayerHidePaused = value); OnPropertyChanged(); }
    }

    // Boxes with a choice: the file keeps a word, the box only knows a number. The lists are in the order of the boxes in DesktopTab.axaml.
    // The small program gets the words (taskbar/NullWave.Taskbar/PlayerState.cs).
    private static readonly string[] TaskbarCovers = ["square", "round", "record", "none"], TaskbarButtons = ["all", "favorite", "play", "none"],
        TaskbarLines = ["wave", "plain", "none"], TaskbarBacks = ["none", "card", "cover"], TaskbarMotions = ["normal", "slow", "off"],
        TaskbarScreens = ["main", "second", "third", "fourth"], TaskbarColours = ["cover", "nullwave", "windows", "plain"],
        CardSizes = ["small", "normal", "large"], CardBacks = ["solid", "glass", "cover", "none"];
    private static readonly int[] SongWindowTimes = [3, 5, 8, 12];

    public int TaskbarPlayerCover { get => Place(TaskbarCovers, _prefsService.Current.TaskbarPlayerCover); set => Choose(TaskbarCovers, value, (p, v) => p.TaskbarPlayerCover = v); }
    public int TaskbarPlayerButtons { get => Place(TaskbarButtons, _prefsService.Current.TaskbarPlayerButtons); set => Choose(TaskbarButtons, value, (p, v) => p.TaskbarPlayerButtons = v); }
    public int TaskbarPlayerLine { get => Place(TaskbarLines, _prefsService.Current.TaskbarPlayerLine); set => Choose(TaskbarLines, value, (p, v) => p.TaskbarPlayerLine = v); }
    public int TaskbarPlayerBack { get => Place(TaskbarBacks, _prefsService.Current.TaskbarPlayerBack); set => Choose(TaskbarBacks, value, (p, v) => p.TaskbarPlayerBack = v); }
    public int TaskbarPlayerMotion { get => Place(TaskbarMotions, _prefsService.Current.TaskbarPlayerMotion); set => Choose(TaskbarMotions, value, (p, v) => p.TaskbarPlayerMotion = v); }
    public int TaskbarPlayerScreen { get => Place(TaskbarScreens, _prefsService.Current.TaskbarPlayerScreen); set => Choose(TaskbarScreens, value, (p, v) => p.TaskbarPlayerScreen = v); }
    public int TaskbarPlayerColour { get => Place(TaskbarColours, _prefsService.Current.TaskbarPlayerColour); set => Choose(TaskbarColours, value, (p, v) => p.TaskbarPlayerColour = v); }
    public int DesktopCardBack { get => Place(CardBacks, _prefsService.Current.DesktopCardBack); set => Choose(CardBacks, value, (p, v) => p.DesktopCardBack = v); }
    public int DesktopCardSize { get => Place(CardSizes, _prefsService.Current.DesktopCardSize); set => Choose(CardSizes, value, (p, v) => p.DesktopCardSize = v); }
    public int SongWindowTime { get => Place(SongWindowTimes, _prefsService.Current.SongWindowSeconds); set => Choose(SongWindowTimes, value, (p, v) => p.SongWindowSeconds = v); }

    // The box offers as many screens as this PC has, and one that was chosen while it was plugged in.
    public bool HasThirdScreen => ScreenCount >= 3 || TaskbarPlayerScreen >= 2;
    public bool HasFourthScreen => ScreenCount >= 4 || TaskbarPlayerScreen >= 3;
    private static int ScreenCount => OperatingSystem.IsWindows() ? GetSystemMetrics(Monitors) : 1;
    private const int Monitors = 80;
    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int what);

    /// <summary>The number of a word. Unknown (a file changed by hand): the first.</summary>
    private static int Place<T>(T[] choices, T chosen) => Math.Max(0, Array.IndexOf(choices, chosen));

    /// <summary>Saves the word for a number and tells the page. name: the property that calls this.</summary>
    private void Choose<T>(T[] choices, int index, Action<Preferences, T> set, [CallerMemberName] string? name = null)
    {
        if (index < 0) return; // a box that is being filled
        _prefsService.Update(p => set(p, choices[index]));
        OnPropertyChanged(name);
    }

    public int TaskbarPlayerWidth
    {
        get => Math.Clamp(_prefsService.Current.TaskbarPlayerWidth, 180, 480);
        set { _prefsService.Update(p => p.TaskbarPlayerWidth = Math.Clamp(value, 180, 480)); OnPropertyChanged(); }
    }

    public bool TaskbarPlayerArtist
    {
        get => _prefsService.Current.TaskbarPlayerArtist;
        set { _prefsService.Update(p => p.TaskbarPlayerArtist = value); OnPropertyChanged(); }
    }

    public bool TaskbarPlayerScroll
    {
        get => _prefsService.Current.TaskbarPlayerScroll;
        set { _prefsService.Update(p => p.TaskbarPlayerScroll = value); OnPropertyChanged(); }
    }

    public bool TaskbarPlayerHover
    {
        get => _prefsService.Current.TaskbarPlayerHover;
        set { _prefsService.Update(p => p.TaskbarPlayerHover = value); OnPropertyChanged(); }
    }

    public bool TaskbarPlayerLyrics
    {
        get => _prefsService.Current.TaskbarPlayerLyrics;
        set { _prefsService.Update(p => p.TaskbarPlayerLyrics = value); OnPropertyChanged(); }
    }

    /// <summary>The song on the Windows desktop.</summary>
    public bool DesktopCard
    {
        get => _prefsService.Current.DesktopCard;
        set { _prefsService.Update(p => p.DesktopCard = value); OnPropertyChanged(); OnPropertyChanged(nameof(ShowTaskbarLooks)); }
    }

    public bool DesktopCardLocked
    {
        get => _prefsService.Current.DesktopCardLocked;
        set { _prefsService.Update(p => p.DesktopCardLocked = value); OnPropertyChanged(); }
    }

    /// <summary>The card was dragged there.</summary>
    internal void PlaceDesktopCard(double x, double y)
    {
        _prefsService.Update(p => (p.DesktopCardX, p.DesktopCardY) = (x, y));
        OnPropertyChanged(nameof(DesktopCard));
    }

    /// <summary>The card as the small program wants it; null while it is off.</summary>
    internal Services.TaskbarCard? TaskbarCard => !DesktopCard ? null
        : new(_prefsService.Current.DesktopCardX, _prefsService.Current.DesktopCardY, CardSizes[DesktopCardSize], CardBacks[DesktopCardBack], DesktopCardLocked);

    /// <summary>A small window above the taskbar when the song changes.</summary>
    public bool SongWindow
    {
        get => _prefsService.Current.SongWindow;
        set { _prefsService.Update(p => p.SongWindow = value); OnPropertyChanged(); }
    }

    /// <summary>All choices above, as the small program wants them.</summary>
    internal Services.TaskbarLooks TaskbarLooks => new(TaskbarCovers[TaskbarPlayerCover], TaskbarButtons[TaskbarPlayerButtons], TaskbarLines[TaskbarPlayerLine],
        TaskbarBacks[TaskbarPlayerBack], TaskbarPlayerWidth, TaskbarPlayerArtist, TaskbarPlayerScroll, TaskbarMotions[TaskbarPlayerMotion], TaskbarPlayerHover, TaskbarScreens[TaskbarPlayerScreen]);

    internal int SongWindowSeconds => SongWindowTimes[SongWindowTime];

    /// <summary>The colour of the line as a word; TaskbarPlayer knows the colours themselves.</summary>
    internal string TaskbarLineColour => TaskbarColours[TaskbarPlayerColour];
}
