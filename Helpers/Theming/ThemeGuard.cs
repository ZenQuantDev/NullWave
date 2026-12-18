using System;

namespace NullWave.Helpers;

internal static class ThemeGuard
{
    /// <summary>True when the accent colours must be recalculated: the palette was rewritten, nothing was applied yet, or the name or mode differs from what is applied.</summary>
    public static bool ShouldRemixAccent(
        string? appliedName,
        string? appliedMode,
        string requestedName,
        string requestedMode,
        bool paletteWasRewritten)
    {
        if (paletteWasRewritten) return true;
        if (string.IsNullOrEmpty(appliedName) || string.IsNullOrEmpty(appliedMode)) return true;

        return !string.Equals(appliedName, requestedName, StringComparison.OrdinalIgnoreCase) ||
               !string.Equals(appliedMode, requestedMode, StringComparison.OrdinalIgnoreCase);
    }
}