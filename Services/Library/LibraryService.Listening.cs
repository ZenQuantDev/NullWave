using System;
using System.Collections.Generic;
using NullWave.Helpers;
using NullWave.Models;

namespace NullWave.Services;

public partial class LibraryService
{
    public void SaveListeningSegment(ListeningSegmentRecord segment) => _db.SaveListeningSegment(segment);

    /// <summary>Seconds of listening per calendar day.</summary>
    public Dictionary<DateOnly, double> GetListeningDays() => _db.GetListeningDays(DateTime.UtcNow);

    /// <summary>How many days in a row music was played, up to today.</summary>
    public ListeningStreaks.Result GetListeningStreak() => ListeningStreaks.Compute(GetListeningDays(), DateTime.UtcNow);
}
