namespace NullWave.ViewModels;

/// <summary>How long the pages wait before they show a change of the library: a moment for a click, and a second while changes keep coming.
/// An import changes the library several times a second, and each refresh costs the window 60 to 100 ms.</summary>
internal sealed class RefreshPace
{
    private const int Moment = 120, Stream = 1000;
    private long _last = long.MinValue / 2;
    private int _inARow;

    /// <param name="nowMs">A clock that never goes back, in milliseconds.</param>
    /// <returns>Milliseconds to wait.</returns>
    public int Next(long nowMs)
    {
        _inARow = nowMs - _last < 600 ? _inARow + 1 : 0;
        _last = nowMs;
        return _inARow < 3 ? Moment : Stream;
    }
}
