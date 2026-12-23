using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;

namespace NullWave.ViewModels.Dialogs;

/// <summary>One row of the palette: what it says, its shortcut (may be empty), and what Enter does. Group is the heading it sits under; FirstOfGroup is set by Filter for the row that shows that heading.</summary>
public sealed record PaletteItem(string Label, string Hint, Action Run, bool IsTrack = false, string Group = "")
{
    public bool FirstOfGroup { get; init; }
    public bool HasHint => Hint.Length > 0;
}

public sealed partial class CommandPaletteViewModel : ObservableObject
{
    public const int MaxRows = 50; // more than every command plus every kind of match, so the online search row is never cut
    private readonly IReadOnlyList<PaletteItem> _commands;
    private readonly Func<string, IEnumerable<PaletteItem>> _tracks;

    public CommandPaletteViewModel(IReadOnlyList<PaletteItem> commands, Func<string, IEnumerable<PaletteItem>> tracks)
    {
        _commands = commands;
        _tracks = tracks;
        Refresh();
    }

    public List<PaletteItem> Items { get; private set; } = new();
    [ObservableProperty] private string _query = "";
    [ObservableProperty] private PaletteItem? _selected;

    partial void OnQueryChanged(string value) => Refresh();

    /// <summary>Commands whose label holds every typed word (any case), then the tracks found for the text.</summary>
    public static List<PaletteItem> Filter(IReadOnlyList<PaletteItem> commands, string query, Func<string, IEnumerable<PaletteItem>> tracks)
    {
        var words = query.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var result = commands.Where(c => words.All(w => c.Label.Contains(w, StringComparison.CurrentCultureIgnoreCase))).ToList();
        if (words.Length > 0) result.AddRange(tracks(query.Trim()));
        var rows = result.Take(MaxRows).ToList();
        for (var i = 0; i < rows.Count; i++)
            if (rows[i].Group.Length > 0 && (i == 0 || rows[i - 1].Group != rows[i].Group)) rows[i] = rows[i] with { FirstOfGroup = true };
        return rows;
    }

    private void Refresh()
    {
        Items = Filter(_commands, Query, _tracks);
        OnPropertyChanged(nameof(Items));
        Selected = Items.FirstOrDefault();
    }

    /// <summary>Moves the selection up or down and stops at the ends.</summary>
    public void Move(int step)
    {
        if (Items.Count == 0) return;
        var i = Selected == null ? -1 : Items.IndexOf(Selected);
        Selected = Items[Math.Clamp(i + step, 0, Items.Count - 1)];
    }
}
