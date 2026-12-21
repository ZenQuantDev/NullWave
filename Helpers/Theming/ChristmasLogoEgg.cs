using System;

namespace NullWave.Helpers;

/// <summary>Easter egg (FUTURE-DESIGN 8 and 18f): five clicks on the logo within three seconds, in December, give the logo the Christmas Rose colours for this session.</summary>
internal sealed class ChristmasLogoEgg
{
    private const int ClicksNeeded = 5;
    private static readonly TimeSpan Window = TimeSpan.FromSeconds(3);
    private readonly DateTime[] _clicks = new DateTime[ClicksNeeded];
    private int _count;

    /// <summary>Records a click at <paramref name="utcNow"/>; true on the click that completes the egg. <paramref name="localMonth"/> is passed in so tests can choose the month.</summary>
    public bool Click(DateTime utcNow, int localMonth)
    {
        _clicks[_count % ClicksNeeded] = utcNow;
        _count++;
        if (localMonth != 12 || _count < ClicksNeeded) return false;
        var oldest = _clicks[_count % ClicksNeeded]; // the click five back
        if (utcNow - oldest > Window) return false;
        _count = 0;
        return true;
    }
}
