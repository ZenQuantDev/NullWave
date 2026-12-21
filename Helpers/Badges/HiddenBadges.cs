using System;
using System.Linq;
using NullWave.Models;
using NullWave.Services;

namespace NullWave.Helpers;

/// <summary>Easter-egg badges (FUTURE-DESIGN 8). Local only and unsigned: stored in preferences, shown in the profile only after unlocking.</summary>
public static class HiddenBadges
{
    public const string ChristmasRose = "christmasrose";
    public const string NightOwl = "nightowl";

    /// <summary>True from 00:00 to 00:59 local time (the Night Owl egg).</summary>
    public static bool IsAfterMidnight(DateTime local) => local.Hour == 0;

    /// <summary>Records the badge and shows one toast the first time. Returns true when newly unlocked; unknown ids are ignored.</summary>
    public static bool Unlock(PreferencesService prefs, string id)
    {
        BadgeCatalog.Load();
        var def = BadgeCatalog.GetById(id);
        if (def is not { Kind: BadgeKind.Hidden }) return false;
        if (prefs.Current.HiddenBadges.Contains(id, StringComparer.OrdinalIgnoreCase)) return false;
        prefs.Update(p => { if (!p.HiddenBadges.Contains(id, StringComparer.OrdinalIgnoreCase)) p.HiddenBadges.Add(id); });
        var loc = LocalizationService.Instance;
        ToastService.Instance.Show(string.Format(loc["Toast_BadgeEarned"], loc[def.NameKey]), ToastType.Success);
        return true;
    }
}
