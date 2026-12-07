using System;
using System.Collections.Generic;
using NullWave.Helpers;
using NullWave.Models;

namespace NullWave.Services;

public partial class LibraryService
{
    public void SaveListeningSegment(ListeningSegmentRecord segment) => _db.SaveListeningSegment(segment);

    public Dictionary<DateOnly, double> GetListeningDays() => _db.GetListeningDays(DateTime.UtcNow);

    public ListeningStreaks.Result GetListeningStreak() => ListeningStreaks.Compute(GetListeningDays(), DateTime.UtcNow);
}
