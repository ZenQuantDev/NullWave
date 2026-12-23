using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;

namespace NullWave.Services;

public sealed record BuiltInDef : INotifyPropertyChanged
{
    public BuiltInDef(string id, string nameKey, string descriptionKey, string assetPath, bool oledSafe, bool exclusive)
    {
        Id = id;
        NameKey = nameKey;
        DescriptionKey = descriptionKey;
        AssetPath = assetPath;
        OledSafe = oledSafe;
        Exclusive = exclusive;
        LocalizationService.Instance.PropertyChanged += OnLanguageChanged;
    }

    public string Id { get; init; }
    public string NameKey { get; init; }
    public string DescriptionKey { get; init; }
    public string AssetPath { get; init; }
    public bool OledSafe { get; init; }
    public bool Exclusive { get; init; }
    public string Name => LocalizationService.Instance[NameKey];
    public string Description => LocalizationService.Instance[DescriptionKey];

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnLanguageChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName is not (null or "Item[]")) return;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Name)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Description)));
    }
}

public static class WallpaperBuiltIns
{
    public const string StarryNightId = "starrynight";

    public static readonly BuiltInDef StarryNight = new(
        StarryNightId,
        "BuiltIn_starrynight",
        "BuiltIn_starrynight_Desc",
        "avares://NullWave/Assets/Art/starry-night.jpg",
        oledSafe: false,
        exclusive: true);

    // Public-domain art and NASA imagery; credits in THIRD-PARTY-NOTICES.md.
    public static readonly BuiltInDef Greatwave = new("greatwave", "BuiltIn_greatwave", "BuiltIn_greatwave_Desc",
        "avares://NullWave/Assets/Art/great-wave.jpg", oledSafe: false, exclusive: false);
    public static readonly BuiltInDef Impression = new("impression", "BuiltIn_impression", "BuiltIn_impression_Desc",
        "avares://NullWave/Assets/Art/impression-sunrise.jpg", oledSafe: false, exclusive: false);
    public static readonly BuiltInDef Starryrhone = new("starryrhone", "BuiltIn_starryrhone", "BuiltIn_starryrhone_Desc",
        "avares://NullWave/Assets/Art/starry-rhone.jpg", oledSafe: false, exclusive: false);
    public static readonly BuiltInDef Temeraire = new("temeraire", "BuiltIn_temeraire", "BuiltIn_temeraire_Desc",
        "avares://NullWave/Assets/Art/temeraire.jpg", oledSafe: false, exclusive: false);
    public static readonly BuiltInDef Earthrise = new("earthrise", "BuiltIn_earthrise", "BuiltIn_earthrise_Desc",
        "avares://NullWave/Assets/Art/earthrise.jpg", oledSafe: true, exclusive: false);

    // Winter, from the Cleveland Museum of Art's Open Access collection (CC0).
    public static readonly BuiltInDef Kambara = new("kambara", "BuiltIn_kambara", "BuiltIn_kambara_Desc",
        "avares://NullWave/Assets/Art/evening-snow-kambara.jpg", oledSafe: false, exclusive: false);
    public static readonly BuiltInDef Dutchwinter = new("dutchwinter", "BuiltIn_dutchwinter", "BuiltIn_dutchwinter_Desc",
        "avares://NullWave/Assets/Art/winter-night-dutch-town.jpg", oledSafe: false, exclusive: false);
    public static readonly BuiltInDef Wintersky = new("wintersky", "BuiltIn_wintersky", "BuiltIn_wintersky_Desc",
        "avares://NullWave/Assets/Art/a-winter-sky.jpg", oledSafe: false, exclusive: false);
    public static readonly BuiltInDef Winterfield = new("winterfield", "BuiltIn_winterfield", "BuiltIn_winterfield_Desc",
        "avares://NullWave/Assets/Art/winter-landscape-post.jpg", oledSafe: false, exclusive: false);

    public static readonly IReadOnlyList<BuiltInDef> All = new[] { Greatwave, Impression, Starryrhone, Temeraire, Earthrise, Kambara, Dutchwinter, Wintersky, Winterfield, StarryNight };

    /// <summary>Looks up a built-in painting by id (case-insensitive); null if unknown.</summary>
    public static BuiltInDef? Find(string? id) =>
        string.IsNullOrWhiteSpace(id)
            ? null
            : All.FirstOrDefault(definition => string.Equals(definition.Id, id, StringComparison.OrdinalIgnoreCase));

    /// <summary>Normal paintings are always available; exclusive ones only once their id is in the unlocked list.</summary>
    public static bool IsUnlocked(BuiltInDef definition, IEnumerable<string> unlocked) =>
        !definition.Exclusive || unlocked.Contains(definition.Id, StringComparer.OrdinalIgnoreCase);

    /// <summary>Gallery-visible entries: locked exclusives are completely hidden, not teased.</summary>
    public static IReadOnlyList<BuiltInDef> Visible(IEnumerable<string> unlocked) =>
        All.Where(definition => IsUnlocked(definition, unlocked)).ToList();

    /// <summary>What the Nth tap on a painting gives: lore on every 7th, the signature accent on the 14th, the exclusive painting on the 21st.</summary>
    public static TapReward RewardFor(int taps) =>
        new(Lore: taps > 0 && taps % 7 == 0, SignatureAccent: taps == 14, ExclusiveUnlock: taps == 21);
}

public record TapReward(bool Lore, bool SignatureAccent, bool ExclusiveUnlock);