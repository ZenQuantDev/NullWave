using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;

namespace NullWave.Services;

/// <summary>Makes every UI animation shorter or longer by one factor (0 = no animation, 1 = as designed, 1.5 = relaxed).
/// The Duration tokens in Motion.axaml are the single source; this rewrites them in the app resources, and
/// {DynamicResource} users pick the change up at once.</summary>
public static class MotionScale
{
    public const double Reduced = 0, Normal = 1, Relaxed = 1.5;

    /// <summary>The token keys scaled. Limits (the Doherty ceiling, the stagger count) are not animations and stay.</summary>
    private static readonly string[] Keys =
    [
        "DurationDip", "DurationMicro", "DurationPress", "DurationHoverReveal", "DurationFast", "DurationPage",
        "DurationBase", "DurationPanel", "DurationToast", "DurationProgress", "DurationDim", "DurationStagger"
    ];

    private static Dictionary<string, TimeSpan>? _designed;

    /// <summary>Multiplies a designed duration by the factor (never below zero).</summary>
    public static TimeSpan Scale(TimeSpan designed, double factor) => TimeSpan.FromTicks((long)(designed.Ticks * Math.Max(0, factor)));

    /// <summary>"system" follows the OS animation switch (Windows); an unknown value counts as normal.</summary>
    public static double FromMode(string? mode) => mode?.ToLowerInvariant() switch
    {
        "reduced" => Reduced,
        "relaxed" => Relaxed,
        "system" => NullWave.Helpers.SystemMotion.AnimationsEnabled() ? Normal : Reduced,
        _ => Normal
    };

    /// <summary>Applies the factor on the UI thread. The designed values are read once, before the first change.</summary>
    public static void Apply(double factor)
    {
        if (Application.Current is not { } app) return;
        _designed ??= Keys.Where(k => app.TryGetResource(k, null, out var v) && v is TimeSpan)
            .ToDictionary(k => k, k => { app.TryGetResource(k, null, out var v); return (TimeSpan)v!; });
        foreach (var (key, designed) in _designed) app.Resources[key] = Scale(designed, factor);
    }
}
