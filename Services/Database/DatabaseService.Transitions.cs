using System;
using System.Collections.Generic;
using NullWave.Models;
using Serilog;

namespace NullWave.Services;

public partial class DatabaseService
{
    /// <summary>All transitions the user set.</summary>
    public List<TransitionRecord> GetTransitions()
    {
        try { lock (_dbLock) return _db.Query<TransitionRecord>("SELECT * FROM Transitions"); }
        catch (Exception ex) { Log.Warning(ex, "[DatabaseService] Could not read the transitions"); return new(); }
    }

    /// <summary>Deletes and saves transitions in one transaction.</summary>
    public void ChangeTransitions(IReadOnlyCollection<string> delete, IReadOnlyCollection<TransitionRecord> save) => RunInTransaction(() =>
    {
        foreach (var key in delete) _db.Delete<TransitionRecord>(key);
        foreach (var record in save) _db.InsertOrReplace(record);
    });
}
