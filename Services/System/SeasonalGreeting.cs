using System;

namespace NullWave.Services;

/// <summary>A one-time greeting around Christmas and New Year. Pure date logic so it can be tested; the toast itself is shown by MainViewModel.</summary>
public static class SeasonalGreeting
{
    /// <summary>
    /// The greeting for a day, or null on an ordinary day. <c>Id</c> names the season and year ("christmas-2026"), so the
    /// caller can show each greeting once. Christmas: 24-26 December. New Year: 31 December to 2 January (the id uses the new year).
    /// </summary>
    public static (string Key, string Id)? For(DateOnly day) => (day.Month, day.Day) switch
    {
        (12, >= 24 and <= 26) => ("Toast_Season_Christmas", $"christmas-{day.Year}"),
        (12, 31) => ("Toast_Season_NewYear", $"newyear-{day.Year + 1}"),
        (1, <= 2) => ("Toast_Season_NewYear", $"newyear-{day.Year}"),
        _ => null,
    };
}
