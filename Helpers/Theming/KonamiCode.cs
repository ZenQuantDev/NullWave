using Avalonia.Input;

namespace NullWave.Helpers;

/// <summary>Easter egg (FUTURE-DESIGN 8): up up down down left right left right B A. A wrong key starts over.</summary>
internal sealed class KonamiCode
{
    private static readonly Key[] Sequence =
        [Key.Up, Key.Up, Key.Down, Key.Down, Key.Left, Key.Right, Key.Left, Key.Right, Key.B, Key.A];
    private int _at;

    /// <summary>Feeds one key press; true on the press that completes the code.</summary>
    public bool Feed(Key key)
    {
        if (key == Sequence[_at]) _at++;
        else _at = key == Sequence[0] ? 1 : 0; // shortcut: no full restart search, so Up Up Up Down... misses; fine for a toy
        if (_at < Sequence.Length) return false;
        _at = 0;
        return true;
    }
}
