using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Avalonia;
using Avalonia.Media;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using NullWave.Helpers;
using NullWave.Models;
using Serilog;

namespace NullWave.Services;

public partial class ThemeService : ObservableObject
{
    public static ThemeService Instance { get; } = new();

    public record AccentDef(string Name, string Primary, string Secondary)
    {
        public Color PrimaryColor => Color.Parse(Primary);
        public Color SecondaryColor => Color.Parse(Secondary);
        public SolidColorBrush Brush => new SolidColorBrush(PrimaryColor);
        /// <summary>The dot in the colour lists: both colours for a duo and for the edition, else the main one.</summary>
        public IBrush Swatch => this == CodenameAccent || DuotoneAccents.Contains(this) ? SplitGradient : Brush;

        private LinearGradientBrush? _splitGradient;
        public LinearGradientBrush SplitGradient => _splitGradient ??= new()
        {
            StartPoint = new RelativePoint(0, 0.5, RelativeUnit.Relative),
            EndPoint   = new RelativePoint(1, 0.5, RelativeUnit.Relative),
            GradientStops = new GradientStops
            {
                new GradientStop(PrimaryColor, 0),
                new GradientStop(PrimaryColor, 0.5),
                new GradientStop(SecondaryColor, 0.5),
                new GradientStop(SecondaryColor, 1)
            }
        };
    }

    /// <summary>The signature edition of this release (0.7.0): its accent also brings the edition surfaces (ChristmasRoseDark / Light).</summary>
    public static readonly AccentDef CodenameAccent = new("Christmas Rose", "#D4819A", "#B5C43F");

    /// <summary>The 0.6 signature accent, now one of the base colours (the About 14-tap reward still gives it).</summary>
    public static readonly AccentDef OxeyeDaisyAccent = new("Oxeye Daisy", "#EAB308", "#65A30D");

    public record AppearancePresetDef(string Id, string NameKey, string DescriptionKey, string ThemeMode, string AccentColor, string TrackRowStyle, string FontScale, string? SceneId = null, int? WallpaperOpacity = null)
    {
        /// <summary>The dot on its tile: the accent it brings.</summary>
        public IBrush Swatch => Lookup(AccentColor).Swatch;
    }

    public static readonly IReadOnlyList<AppearancePresetDef> AppearancePresets = new[]
    {
        new AppearancePresetDef("OxeyeClassic", "Settings_Appearance_Preset_OxeyeClassic", "Settings_Appearance_Preset_OxeyeClassic_Desc", "Dark", "Oxeye Daisy", "Comfortable", "Medium", "spotlight", 40),
        new AppearancePresetDef("MidnightOled", "Settings_Appearance_Preset_MidnightOled", "Settings_Appearance_Preset_MidnightOled_Desc", "TrueBlack", "Purple", "Compact", "Medium", "dusk", 50),
        new AppearancePresetDef("StudioLight", "Settings_Appearance_Preset_StudioLight", "Settings_Appearance_Preset_StudioLight_Desc", "Light", "Sky", "Comfortable", "Medium", "horizon", 35),
        new AppearancePresetDef("FocusMinimal", "Settings_Appearance_Preset_FocusMinimal", "Settings_Appearance_Preset_FocusMinimal_Desc", "Dark", "Teal", "Compact", "Small", "none", null),
        new AppearancePresetDef("ChristmasRose", "Settings_Appearance_Preset_ChristmasRose", "Settings_Appearance_Preset_ChristmasRose_Desc", "Dark", "Christmas Rose", "Comfortable", "Medium", "frost", 35),
    };

    public static readonly IReadOnlyList<AccentDef> BaseAccents = new[]
    {
        new AccentDef("Purple", "#8B5CF6", "#C4B5FD"),
        new AccentDef("Sky",    "#38BDF8", "#7DD3FC"),
        new AccentDef("Green",  "#34D399", "#6EE7B7"),
        new AccentDef("Amber",  "#FCD34D", "#FDE68A"),
        new AccentDef("Red",    "#F87171", "#FCA5A5"),
        new AccentDef("Pink",   "#F472B6", "#F9A8D4"),
        new AccentDef("Orange", "#FB923C", "#FDBA74"),
        new AccentDef("Teal",   "#2DD4BF", "#5EEAD4"),
        new AccentDef("Lime",   "#A3E635", "#BEF264"),
        OxeyeDaisyAccent,
    };

    public static readonly IReadOnlyList<AccentDef> DuotoneAccents = new[]
    {
        new AccentDef("Violet & Lime",    "#8B5CF6", "#A3E635"),
        new AccentDef("Navy & Gold",      "#2563EB", "#FCD34D"),
        new AccentDef("Crimson & Ice",    "#EF4444", "#7DD3FC"),
        new AccentDef("Orchid & Mint",    "#A78BFA", "#34D399"),
        new AccentDef("Teal & Coral",     "#14B8A6", "#FB7185"),
        new AccentDef("Magenta & Spring", "#D946EF", "#84CC16"),
        new AccentDef("Amber & Indigo",   "#F59E0B", "#6366F1"),
        new AccentDef("Cyan & Sunset",    "#06B6D4", "#FB923C"),
        new AccentDef("Rose & Jade",      "#F43F5E", "#10B981"),
        new AccentDef("Azure & Peach",    "#3B82F6", "#FDBA74"),
    };

    [ObservableProperty] private double _sidebarWidthPx = 210;
    [ObservableProperty] private double _trackRowHeight = 44;
    [ObservableProperty] private double _rowArtSize = 40;

    public const string DarkHeroArt  = "avares://NullWave/Assets/Art/oxeye_daisy_dark.png";
    public const string LightHeroArt = "avares://NullWave/Assets/Art/oxeye_daisy_light.png";

    [ObservableProperty] private bool _isLightTheme;
    private IImage? _heroArt;
    public IImage? HeroArt => _heroArt;

    //  True Black OLED palette 
    // Applied as ROOT-LEVEL color overrides, not a custom ThemeVariant: Avalonia
    // resolves ThemeDictionaries against built-in variant keys, so an
    // x:Key="TrueBlack" dictionary silently falls back to Dark. Root overrides
    // use the same proven mechanism as accents. TrueBlack rides on the Dark
    // variant for Fluent control styling; only the palette differs.
    private static readonly IReadOnlyDictionary<string, string> TrueBlackPalette = new Dictionary<string, string>
    {
        ["ColorBase"]          = "#000000",
        ["ColorSurface"]       = "#000000",
        ["ColorSurfaceTranslucent"] = "#8C000000",
        ["ColorSurfaceHeavyTranslucent"] = "#73000000",
        ["ColorRowBackdrop"] = "#CC000000",
        ["ColorBaseTranslucent"] = "#E6000000",
        ["ColorWindowScrim"] = "#BF000000",
        ["ColorSurface2"]      = "#0A0A0A",
        ["ColorElevated"]      = "#0A0A0A",
        ["ColorHover"]         = "#141414",
        ["ColorBorder"]        = "#1A1A1A",
        ["ColorBorderSub"]     = "#242424",
        ["ColorSliderGroove"]  = "#1A1A1A",
        ["ColorPlayerIcon"]    = "#A8B4CC",
        ["ColorTextPrimary"]   = "#F0F0F0",
        ["ColorTextSecondary"] = "#9BA3AF",
        ["ColorTextMuted"]     = "#7A8599",  
        ["ColorStarOn"]        = "#F59E0B",
        ["ColorStarOff"]       = "#4B5563",
        ["ColorAmberDark"]     = "#D97706",
        ["ColorInlineCode"]    = "#FCD34D",
        ["ColorAccentDim"]     = "#0F1A2E",
        ["ColorAccentGlow"]    = "#16233D",
        ["ColorBlueDim"]       = "#0F1A2E",
        ["ColorAmberDim"]      = "#2A1A00",
        ["ColorGreenDim"]      = "#02231A",
        ["ColorRedDim"]        = "#2A0505",
        ["ColorShuffle"]       = "#8B7CF6",
        ["ColorShuffleSmart"]  = "#D97706",
    };

    // Christmas Rose edition surfaces (FUTURE-DESIGN 18c), laid on Light or Dark the same way as
    // TrueBlack; TrueBlack wins when both apply. Accent keys come from AccentPalette.
    internal static readonly IReadOnlyDictionary<string, string> ChristmasRoseDark = new Dictionary<string, string>
    {
        ["ColorBase"] = "#0F1A1C", ["ColorSurface"] = "#16252A",
        ["ColorSurfaceTranslucent"] = "#8C16252A", ["ColorSurfaceHeavyTranslucent"] = "#7316252A",
        ["ColorRowBackdrop"] = "#CC16252A", ["ColorBaseTranslucent"] = "#E60F1A1C", ["ColorWindowScrim"] = "#BF0F1A1C",
        ["ColorSurface2"] = "#1D3036", ["ColorElevated"] = "#243A41", ["ColorHover"] = "#2C4750",
        ["ColorBorder"] = "#2A4248", ["ColorBorderSub"] = "#34515A", ["ColorSliderGroove"] = "#2A4248",
        ["ColorPlayerIcon"] = "#B7C8D0",
        ["ColorTextPrimary"] = "#F3EEF0", ["ColorTextSecondary"] = "#B7C8D0", ["ColorTextMuted"] = "#A3B6C0",
        ["ColorStarOn"] = "#F2C46D", ["ColorStarOff"] = "#6E838C", ["ColorAmberDark"] = "#F2C46D", ["ColorInlineCode"] = "#F2C46D",
        ["ColorRed"] = "#FF9580", ["ColorBlue"] = "#94BEDD", ["ColorAmber"] = "#F2C46D", ["ColorGreen"] = "#9BD48F",
        ["ColorShuffle"] = "#C8A7E6", ["ColorShuffleSmart"] = "#F2C46D",
        ["ColorBlueDim"] = "#1A3346", ["ColorAmberDim"] = "#3D2C0C", ["ColorGreenDim"] = "#173A26", ["ColorRedDim"] = "#43201C",
        ["ColorRowHover"] = "#14D4819A",
    };

    internal static readonly IReadOnlyDictionary<string, string> ChristmasRoseLight = new Dictionary<string, string>
    {
        ["ColorBase"] = "#FCF9F9", ["ColorSurface"] = "#F4F6F7",
        ["ColorSurfaceTranslucent"] = "#B3F4F6F7", ["ColorSurfaceHeavyTranslucent"] = "#99F4F6F7",
        ["ColorRowBackdrop"] = "#E6F4F6F7", ["ColorBaseTranslucent"] = "#E6FCF9F9", ["ColorWindowScrim"] = "#E6FCF9F9",
        ["ColorSurface2"] = "#ECF1F3", ["ColorElevated"] = "#FFFFFF", ["ColorHover"] = "#E3EAED",
        ["ColorBorder"] = "#DCE3E6", ["ColorBorderSub"] = "#C5D0D5", ["ColorSliderGroove"] = "#C5D0D5",
        ["ColorPlayerIcon"] = "#3C525C",
        ["ColorTextPrimary"] = "#14261F", ["ColorTextSecondary"] = "#3C525C", ["ColorTextMuted"] = "#4F626B",
        ["ColorStarOn"] = "#B7791F", ["ColorStarOff"] = "#7D8E95", ["ColorAmberDark"] = "#B7791F", ["ColorInlineCode"] = "#7E5200",
        ["ColorRed"] = "#A8322C", ["ColorBlue"] = "#285A80", ["ColorAmber"] = "#7E5200", ["ColorGreen"] = "#2D622D",
        ["ColorShuffle"] = "#653C98", ["ColorShuffleSmart"] = "#7E5200",
        ["ColorBlueDim"] = "#DDEAF3", ["ColorAmberDim"] = "#F8EDD3", ["ColorGreenDim"] = "#E0EFDC", ["ColorRedDim"] = "#F8E1DE",
        ["ColorRowHover"] = "#14D4819A",
    };

    /// <summary>The surface colours laid over the XAML theme: TrueBlack wins, then the Christmas Rose edition, else none.</summary>
    internal static IReadOnlyDictionary<string, string>? SurfacePaletteFor(string mode, string? accentName, bool light) =>
        mode == "TrueBlack" ? TrueBlackPalette
        : string.Equals(accentName, CodenameAccent.Name, StringComparison.OrdinalIgnoreCase) ? (light ? ChristmasRoseLight : ChristmasRoseDark)
        : null;

    private IReadOnlyDictionary<string, string>? _surfacePalette;

    /// <summary>Swaps the surface overrides to match the mode, accent and current light/dark variant; returns true when they changed.</summary>
    private bool ApplySurfacePalette()
    {
        var light = Application.Current?.ActualThemeVariant == Avalonia.Styling.ThemeVariant.Light;
        var next = SurfacePaletteFor(_currentMode, _lastAccentName, light);
        if (ReferenceEquals(next, _surfacePalette)) return false;
        if (_surfacePalette != null)
            foreach (var key in _surfacePalette.Keys) RemoveColor(key);
        if (next != null)
            foreach (var kv in next) SetColor(kv.Key, Color.Parse(kv.Value));
        _surfacePalette = next;
        _paletteWasRewritten = true;
        return true;
    }

    /// <summary>The page the accent text must stay readable on: the edition's hover colour, else null (AccentPalette's default page).</summary>
    private Color? AccentPage() =>
        _surfacePalette != null && !ReferenceEquals(_surfacePalette, TrueBlackPalette) ? Color.Parse(_surfacePalette["ColorHover"]) : null;

    private string _currentMode = "Dark";

    // FIX (accents only applied on theme flip): separate the REQUESTED accent
    // (_lastAccentName, re-applied on theme/variant changes) from the accent
    // actually WRITTEN to resources (_appliedAccentName + _appliedAccentMode).
    // The old guard compared the requested name, which the string overload sets
    // before delegating - so it was always "equal" and swallowed every click.
    private string _lastAccentName = "Christmas Rose"; // as in Preferences; CodenameAccent is not there yet when Instance is made
    private AccentDef? _currentAccent; // what is on screen: the saved accent or the music tint
    /// <summary>The accent in use now, also while it follows the music.</summary>
    public Color Accent => (_currentAccent ?? Lookup(_lastAccentName)).PrimaryColor;
    private string _appliedAccentName = string.Empty;
    private string _appliedAccentMode = string.Empty;
    private bool _paletteWasRewritten;

    // FIX (profile frame stale brush): remember the requested frame style so every
    // accent/theme remix can re-resolve its brush from the live resources.
    private string _currentProfileFrame = "None";

    /// <summary>Applies the saved look and re-applies art and accent when the OS flips light/dark (only while the mode is "System"; an explicit mode already does this itself).</summary>
    public void Initialize(Preferences prefs)
    {
        if (Application.Current != null)
            Application.Current.ActualThemeVariantChanged += (_, _) =>
            {
                // DEDUPE: this event also fires when *we* assign RequestedThemeVariant
                // inside ApplyThemeMode - and ApplyThemeMode already re-runs
                // UpdateThemeDependentArt() + ApplyAccent() explicitly at the end.
                // Reacting here doubled the hero-art decode and accent remix on every
                // Dark<->Light click (TrueBlack maps to the Dark variant, so only
                // clicks crossing the Light/Dark boundary triggered the double work).
                // Any variant change while an explicit mode is active is self-inflicted;
                // only OS-driven flips under System mode are genuinely external.
                if (!string.Equals(_currentMode, "System", StringComparison.OrdinalIgnoreCase)) return;
                ApplySurfacePalette(); // the edition has its own light and dark surfaces
                UpdateThemeDependentArt();
                ApplyAccentCore(_currentAccent ?? Lookup(_lastAccentName));
            };
        ApplyAll(prefs);
    }

    private void UpdateThemeDependentArt()
    {
        RunOnUi(() =>
        {
            var light = Application.Current?.ActualThemeVariant == Avalonia.Styling.ThemeVariant.Light;
            IsLightTheme = light;
            try
            {
                using var stream = Avalonia.Platform.AssetLoader.Open(new Uri(light ? LightHeroArt : DarkHeroArt));
                _heroArt = new Avalonia.Media.Imaging.Bitmap(stream);
                OnPropertyChanged(nameof(HeroArt));
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "[ThemeService] Failed to load Oxeye Daisy hero art");
            }
        });
    }

    /// <summary>Bumped when the logo must be drawn again: the accent or the logo look changed.</summary>
    [ObservableProperty] private int _logoVersion;
    private string _logoLook = Helpers.Imaging.LogoPalette.Graphite;
    public string LogoLook => _logoLook;
    public Helpers.Imaging.LogoColors LogoColors => ChristmasLogo ? Helpers.Imaging.LogoPalette.ChristmasRose : Helpers.Imaging.LogoPalette.Resolve(_logoLook, _lastAccentName);

    private readonly ChristmasLogoEgg _logoEgg = new();

    /// <summary>True after the December logo egg for the rest of this session; never saved.</summary>
    public bool ChristmasLogo { get; private set; }

    /// <summary>True after a song was started in the hour after midnight, until NullWave closes: the sidebar logo wears a small moon. Never saved.</summary>
    public bool MoonLogo { get; private set; }

    /// <summary>Puts the small moon on the logo until the app closes.</summary>
    public void ShowMoon()
    {
        if (MoonLogo) return;
        MoonLogo = true;
        LogoVersion++;
    }

    /// <summary>Counts a click on the sidebar logo; true when it turns on the Christmas Rose logo.</summary>
    public bool OnLogoClicked()
    {
        var now = DateTime.UtcNow;
        if (ChristmasLogo || !_logoEgg.Click(now, now.ToLocalTime().Month)) return false;
        ChristmasLogo = true;
        LogoVersion++;
        return true;
    }

    /// <summary>Sets the logo colour look (graphite or white) and bumps LogoVersion so the logo is drawn again.</summary>
    public void SetLogoLook(string look)
    {
        _logoLook = NormalizeLook(look);
        LogoVersion++;
    }

    private static string NormalizeLook(string? look) =>
        string.Equals(look, Helpers.Imaging.LogoPalette.White, StringComparison.OrdinalIgnoreCase)
            ? Helpers.Imaging.LogoPalette.White : Helpers.Imaging.LogoPalette.Graphite;

    /// <summary>Applies every look setting from the preferences: theme mode, accent, font scale, density, sidebar width and profile frame.</summary>
    public void ApplyAll(Preferences p)
    {
        _logoLook = NormalizeLook(p.LogoLook);
        ApplyThemeMode(p.ThemeMode);
        ApplyAccent(p.AccentColor);
        ApplyFontScale(p.FontScale);
        ApplyDensity(p);
        ApplySidebarWidth(p.SidebarWidth);
        ApplyProfileFrame(p.ProfileFrameStyle);
    }

    /// <summary>Applies an accent by name (unknown names fall back through Lookup) and redraws the logo.</summary>
    public void ApplyAccent(string name)
    {
        _lastAccentName = name;
        ApplySurfacePalette(); // choosing or leaving Christmas Rose swaps the surfaces
        ApplyAccentCore(Lookup(name));
        LogoVersion++;
    }

    /// <summary>Applies a ready-made accent without remembering its name.</summary>
    public void ApplyAccent(AccentDef def) => ApplyAccentCore(def);

    /// <summary>The accent with this name; an unknown one (from an old or edited settings file) falls back to the default accent.</summary>
    internal static AccentDef Lookup(string name)
    {
        if (string.Equals(name, CodenameAccent.Name, StringComparison.OrdinalIgnoreCase)) return CodenameAccent;
        foreach (var a in BaseAccents) if (string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase)) return a;
        foreach (var a in DuotoneAccents) if (string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase)) return a;
        return CodenameAccent;
    }

    private string AccentModeKey(bool light) =>
        light ? "Light" : _currentMode == "TrueBlack" ? "TrueBlack" : "Dark";

    private void ApplyAccentCore(AccentDef def)
    {
        _currentAccent = def;
        OnPropertyChanged(nameof(Accent));
        var primary   = Color.Parse(def.Primary);
        var secondary = Color.Parse(def.Secondary);

        var theme = Application.Current?.ActualThemeVariant ?? Application.Current?.RequestedThemeVariant;
        bool light = theme == Avalonia.Styling.ThemeVariant.Light;
        var modeKey = AccentModeKey(light);

        // A change of theme or mode is drawn at once; only a new accent on the same palette fades.
        var fade = !_paletteWasRewritten && _appliedAccentMode == modeKey;

        // Skip only TRUE no-ops: same accent already written for the same mode.
        if (!ThemeGuard.ShouldRemixAccent(_appliedAccentName, _appliedAccentMode, def.Name, modeKey, _paletteWasRewritten)) return;
        _appliedAccentName = def.Name;
        _appliedAccentMode = modeKey;
        _paletteWasRewritten = false;

        var kind = light ? ThemeKind.Light : _currentMode == "TrueBlack" ? ThemeKind.TrueBlack : ThemeKind.Dark;
        ShowAccent(primary, secondary, kind, fade);

        // FIX (profile frame stale brush): Ring/Glow capture a brush reference; re-resolve
        // it after every remix so frames never keep a pre-flip brush instance.
        ApplyProfileFrame(_currentProfileFrame);

        Log.Debug("[ThemeService] Accent applied: {Accent} ({Mode})", def.Name, modeKey);
    }

    private static readonly TimeSpan FadeTime = TimeSpan.FromMilliseconds(350);
    private (Color Primary, Color Secondary)? _shown; // what the resources hold now
    private DispatcherTimer? _fade;

    /// <summary>Low-effects tier: accent changes are drawn at once.</summary>
    public bool MinimalTier { get; set; }

    private void ShowAccent(Color primary, Color secondary, ThemeKind kind, bool fade)
    {
        _fade?.Stop();
        _fade = null;
        if (!fade || MinimalTier || _shown is not { } from || Application.Current == null || !Dispatcher.UIThread.CheckAccess())
        {
            WriteAccent(primary, secondary, kind);
            return;
        }

        // Starts from the colors on screen, so a change during a fade does not jump.
        var clock = Stopwatch.StartNew();
        var spent = TimeSpan.Zero;
        var frames = 0;
        _fade = new DispatcherTimer(TimeSpan.FromMilliseconds(30), DispatcherPriority.Render, (_, _) =>
        {
            var t = Math.Min(1, clock.Elapsed / FadeTime);
            var eased = t * t * (3 - 2 * t);
            var started = clock.Elapsed;
            WriteAccent(AccentPalette.Mix(from.Primary, primary, eased), AccentPalette.Mix(from.Secondary, secondary, eased), kind);
            spent += clock.Elapsed - started;
            frames++;
            if (t < 1) return;
            _fade?.Stop();
            _fade = null;
            Log.Debug("[ThemeService] Accent fade: {Frames} frames, {Ms:F1} ms each", frames, spent.TotalMilliseconds / frames);
        });
        _fade.Start();
    }

    private void WriteAccent(Color primary, Color secondary, ThemeKind kind)
    {
        _shown = (primary, secondary);
        var palette = AccentPalette.Compute(primary, secondary, kind, AccentPage());

        if (Application.Current?.Resources is not Avalonia.Controls.ResourceDictionary res) return;
        var values = new Dictionary<object, object?>
        {
            ["ColorAccent"] = palette.Accent,
            ["ColorAccentHover"] = palette.AccentHover,
            ["ColorAccentDim"] = palette.AccentDim,
            ["ColorAccentGlow"] = palette.AccentGlow,
            ["ColorAccent2"] = palette.Accent2,
            ["ColorAccent2Dim"] = palette.Accent2Dim,
            ["ColorAccent2Glow"] = palette.Accent2Glow,
            ["ColorTextOnAccent"] = palette.TextOnAccent,
            ["ColorAccentText"] = palette.AccentText,
            // Fluent draws radio buttons, check boxes and list selection with the Windows accent unless told otherwise.
            ["SystemAccentColor"] = palette.Accent,
            ["SystemAccentColorLight1"] = AccentPalette.Mix(palette.Accent, Colors.White, 0.15),
            ["SystemAccentColorLight2"] = AccentPalette.Mix(palette.Accent, Colors.White, 0.3),
            ["SystemAccentColorLight3"] = AccentPalette.Mix(palette.Accent, Colors.White, 0.45),
            ["SystemAccentColorDark1"] = AccentPalette.Mix(palette.Accent, Colors.Black, 0.15),
            ["SystemAccentColorDark2"] = AccentPalette.Mix(palette.Accent, Colors.Black, 0.3),
            ["SystemAccentColorDark3"] = AccentPalette.Mix(palette.Accent, Colors.Black, 0.45),
            ["RadioButtonCheckGlyphFill"] = new SolidColorBrush(palette.TextOnAccent),
            ["CheckBoxCheckGlyphForegroundChecked"] = new SolidColorBrush(palette.TextOnAccent),
        };
        // One change notification: setting 15 keys one by one repaints the window 15 times.
        RunOnUi(() => res.SetItems(values));
    }

    private static readonly (string Key, double Base)[] FontScaleTable =
    {
        ("FontSizeXs", 11), ("FontSizeSm", 12), ("FontSizeBase", 14), ("FontSizeMd", 15),
        ("FontSizeLg", 17), ("FontSizeXl", 20), ("FontSize2xl", 24), ("FontSize3xl", 30),
        ("FontSizeLabel", 11), ("FontSizeBody", 14), ("FontSizeBodyLarge", 15),
        ("FontSizeSubtitle", 17), ("FontSizeTitle", 20), ("FontSizeHeading", 24)
    };

    /// <summary>Scales every font-size resource from its base size: Small x0.92, Large x1.10, anything else x1.0.</summary>
    public void ApplyFontScale(string scale)
    {
        double mult = scale switch { "Small" => 0.92, "Large" => 1.10, _ => 1.0 };
        foreach (var (key, basis) in FontScaleTable)
            SetRes(key, Math.Round(basis * mult, 1));
        // Row fonts come from the density table and follow the same multiplier.
        _fontMultiplier = mult;
        foreach (var (key, _) in DensityFontTable)
            SetRes(key, DensityValues(_density, mult)[key]!);
    }

    /// <summary>Density levels from the two settings: the super-compact switch, then the row style.</summary>
    public enum DensityLevel { SuperCompact, Compact, Comfortable, Relaxed }

    /// <summary>The density level that belongs to these settings; the super-compact switch wins.</summary>
    public static DensityLevel DensityOf(Preferences p) => p.CompactMode
        ? DensityLevel.SuperCompact
        : p.TrackRowStyle switch { "Compact" => DensityLevel.Compact, "Cozy" => DensityLevel.Relaxed, _ => DensityLevel.Comfortable };

    private static object[] D(double a, double b, double c, double d) => [a, b, c, d];
    private static object[] T(string a, string b, string c, string d) => [Thickness.Parse(a), Thickness.Parse(b), Thickness.Parse(c), Thickness.Parse(d)];

    /// <summary>Every density key with its value per level (SuperCompact, Compact, Comfortable, Relaxed); docs/FUTURE-DESIGN.md section 17.
    /// Shapes.axaml holds the Comfortable values as defaults.</summary>
    internal static readonly (string Key, object[] Values)[] DensityTable =
    {
        ("TrackRowHeight", D(28, 32, 44, 56)),
        ("RowMargin", T("8,1", "8,2", "8,4", "8,8")),
        ("RowTextSpacing", D(0, 2, 2, 2)),
        ("RowArtSize", D(24, 28, 40, 48)),
        ("CollectionCardSize", D(120, 136, 156, 184)),
        ("CollectionCardWidth", D(140, 156, 176, 204)),
        ("QueueRowHeight", D(32, 40, 48, 56)),
        ("QueueArtSize", D(24, 32, 40, 48)),
        ("DetailArtHeight", D(140, 180, 220, 260)),
        ("MiniPlayerHeight", D(76, 84, 92, 100)),
        ("MiniArtSize", D(44, 48, 52, 60)),
        ("NavTileSize", D(28, 32, 36, 40)),
        ("NavIconSize", D(16, 16, 20, 24)),
        ("SidebarNavPadding", T("8,0", "12,0", "12,4", "12,8")),
        ("NavPadding", T("8,4", "12,4", "12,8", "12,12")),
        ("CardPadding", T("12", "16", "20", "24")),
        ("CardRowPadding", T("12,8", "16,10", "20,14", "24,18")),
        ("CardMargin", T("0,0,0,8", "0,0,0,12", "0,0,0,16", "0,0,0,20")),
        ("SectionLabelMargin", T("0,16,0,8", "0,20,0,8", "0,24,0,12", "0,28,0,16")),
        ("SettingsHeaderHeight", D(64, 72, 84, 96)),
        ("ButtonPadding", T("10,4", "12,6", "16,8", "20,12")),
        ("GhostButtonPadding", T("8,4", "10,6", "14,7", "18,10")),
        ("DangerButtonPadding", T("12,4", "14,6", "18,9", "22,12")),
        ("ChipPadding", T("8,2", "10,4", "12,6", "16,8")),
        ("InputPadding", T("8,2", "8,4", "10,7", "12,10")),
        ("ListItemPadding", T("8,4", "8,6", "10,8", "12,12")),
        ("MenuItemPadding", T("6,2", "8,4", "8,6", "12,8")),
        ("MenuItemMinHeight", D(24, 28, 32, 40)),
        ("TabItemPadding", T("12,6", "12,8", "16,10", "20,12")),
        ("IconButtonSize", D(28, 28, 32, 36)),
        ("PlayButtonSize", D(36, 40, 40, 48)),
        ("BannerPadding", T("8,6", "12,8", "14,12", "16,16")),
        ("SeparatorMargin", T("0,8", "0,10", "0,14", "0,18")),
        ("PanelHeaderMargin", T("12,12,12,0", "12,12,12,0", "16,16,16,0", "20,20,20,0")),
        ("DialogPadding", T("12", "16", "20", "24")),
        ("DialogPaddingTight", T("8", "12", "16", "20")),
        ("PagePadding", T("12,8", "16,12", "24,20", "32,28")),
    };

    /// <summary>Row title and secondary text per level, before the Font size multiplier; never below <see cref="MinFontSize"/>.</summary>
    internal static readonly (string Key, double[] Values)[] DensityFontTable =
    {
        ("RowTitleSize", [12, 13, 15, 16]),
        ("RowSubSize", [11, 11, 12, 13]),
    };

    internal const double MinFontSize = 11;
    private DensityLevel _density = DensityLevel.Comfortable;
    private double _fontMultiplier = 1.0;

    /// <summary>Every density key for one level, row fonts scaled by the font multiplier.</summary>
    internal static Dictionary<object, object?> DensityValues(DensityLevel level, double fontMultiplier)
    {
        var i = (int)level;
        var values = new Dictionary<object, object?>();
        foreach (var (key, v) in DensityTable) values[key] = v[i];
        foreach (var (key, v) in DensityFontTable) values[key] = Math.Max(MinFontSize, Math.Round(v[i] * fontMultiplier));
        return values;
    }

    /// <summary>Applies the density level to every window at once (one resource change, so one layout pass).</summary>
    public void ApplyDensity(Preferences p)
    {
        _density = DensityOf(p);
        var values = DensityValues(_density, _fontMultiplier);
        TrackRowHeight = (double)values["TrackRowHeight"]!;
        RowArtSize = (double)values["RowArtSize"]!;
        RunOnUi(() => (Application.Current?.Resources as Avalonia.Controls.ResourceDictionary)?.SetItems(values));
        Log.Debug("[ThemeService] Density applied: {Level}", _density);
    }

    /// <summary>Sets the sidebar width: Narrow 180, Wide 300, otherwise 240 pixels.</summary>
    public void ApplySidebarWidth(string width)
    {
        SidebarWidthPx = width switch { "Narrow" => 180, "Wide" => 300, _ => 240 };
        SetRes("SidebarWidth", SidebarWidthPx);
    }

    private Thickness _avatarFrameThickness;
    public Thickness AvatarFrameThickness
    {
        get => _avatarFrameThickness;
        set { _avatarFrameThickness = value; OnPropertyChanged(); }
    }

    private BoxShadows _avatarFrameGlow;
    /// <summary>The glow around the avatar when the frame style is Glow; empty otherwise. Used by every avatar in the app.</summary>
    public BoxShadows AvatarFrameGlow
    {
        get => _avatarFrameGlow;
        set { _avatarFrameGlow = value; OnPropertyChanged(); }
    }

    private IBrush _avatarFrameBrush = Avalonia.Media.Brushes.Transparent;
    public IBrush AvatarFrameBrush
    {
        get => _avatarFrameBrush;
        set { _avatarFrameBrush = value; OnPropertyChanged(); }
    }

    /// <summary>Sets the avatar frame: Ring (accent border), Glow (glow border) or none. The style is kept so accent changes can redo the brush.</summary>
    public void ApplyProfileFrame(string style)
    {
        _currentProfileFrame = style;
        RunOnUi(() =>
        {
            switch (style)
            {
                case "Ring":
                    AvatarFrameThickness = new Thickness(3);
                    AvatarFrameBrush = (IBrush)Application.Current!.Resources["BrushAccent"]!;
                    AvatarFrameGlow = default;
                    break;
                case "Glow":
                    AvatarFrameThickness = new Thickness(0);   // a glow is the frame; no ring on top of it
                    AvatarFrameBrush = Avalonia.Media.Brushes.Transparent;
                    AvatarFrameGlow = (BoxShadows)NullWave.Helpers.Converters.FrameGlowConverter.Instance.Convert("Glow", typeof(BoxShadows), null, System.Globalization.CultureInfo.InvariantCulture)!;
                    break;
                default:
                    AvatarFrameThickness = new Thickness(0);
                    AvatarFrameBrush = Avalonia.Media.Brushes.Transparent;
                    AvatarFrameGlow = default;
                    break;
            }
            Log.Debug("[ThemeService] Profile frame applied: {Style}", style);
        });
    }

    private static void SetColor(string key, Color color) =>
        RunOnUi(() => { if (Application.Current != null) Application.Current.Resources[key] = color; });

    private static void RemoveColor(string key) =>
        RunOnUi(() => { if (Application.Current != null) Application.Current.Resources.Remove(key); });

    private static void SetRes(string key, object value) =>
        RunOnUi(() => { if (Application.Current != null) Application.Current.Resources[key] = value; });

    private static void RunOnUi(Action action)
    {
        if (Dispatcher.UIThread.CheckAccess()) action();
        else Dispatcher.UIThread.Post(action);
    }

    /// <summary>Switches between System, Light, Dark and TrueBlack (TrueBlack uses the Dark variant with black surfaces).</summary>
    public void ApplyThemeMode(string mode)
    {
        _currentMode = mode;

        var variant = mode switch
        {
            "Light"     => Avalonia.Styling.ThemeVariant.Light,
            "Dark"      => Avalonia.Styling.ThemeVariant.Dark,
            "TrueBlack" => Avalonia.Styling.ThemeVariant.Dark,
            _           => Avalonia.Styling.ThemeVariant.Default
        };

        if (Application.Current != null)
        {
            Application.Current.RequestedThemeVariant = variant;

            // Swap the TrueBlack or edition overrides; removing the old ones restores the XAML palette exactly.
            ApplySurfacePalette();

            _paletteWasRewritten = true;
            UpdateThemeDependentArt();
            ApplyAccentCore(_currentAccent ?? Lookup(_lastAccentName)); // re-mix accent tints for the new mode (also re-resolves profile frame)
        }
        Log.Information("[ThemeService] Theme mode applied: {Mode}", mode);
    }
}