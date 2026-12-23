using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using NullWave.Helpers;
using NullWave.Models;
using Serilog;

namespace NullWave.Services;

/// <summary>
/// Singleton state for the MainWindow background layer, mirroring the ThemeService
/// pattern: prefs are the source of truth, views bind via x:Static.
/// Renders None / AccentGlow / Scene / BuiltIn / Custom with decode-baked blur.
/// Built-in assets use the same generation-guarded decode path as Custom files.
/// </summary>
public partial class WallpaperService : ObservableObject
{
    public static WallpaperService Instance { get; } = new();

    // Decode at the widest window's pixel width (W4): sharp on 1440p/4K, small on the 1366 px floor machine.
    private const int DefaultDecodeWidth = 1920, MinDecodeWidth = 960, MaxDecodeWidth = 3840, DecodeStep = 480;
    private readonly System.Collections.Generic.Dictionary<object, double> _windowWidths = new();
    private int _targetWidth = DefaultDecodeWidth;

    /// <summary>A window's width in device pixels; 0 when it closes. Re-decodes only when that makes the image
    /// sharper: a smaller window keeps the decoded image (no second decode at start on small screens).</summary>
    public void ReportWindowWidth(object window, double pixels)
    {
        if (pixels > 0) _windowWidths[window] = pixels; else _windowWidths.Remove(window);
        var widest = 0.0;
        foreach (var w in _windowWidths.Values) widest = Math.Max(widest, w);
        var target = TargetDecodeWidth(widest);
        if (target == _targetWidth) return;
        _targetWidth = target;
        if (Image != null && DecodeWidthForBlur(EffectiveBlur, target) > _lastDecodedWidth) BeginDecode();
    }

    /// <summary>Window pixels → decode width: rounded up to 480 px steps (no re-decode on every resize), 960–3840.</summary>
    internal static int TargetDecodeWidth(double windowPixels) =>
        windowPixels <= 0 ? DefaultDecodeWidth
            : Math.Clamp((int)Math.Ceiling(windowPixels / DecodeStep) * DecodeStep, MinDecodeWidth, MaxDecodeWidth);

    [ObservableProperty] private string _style = "None";
    [ObservableProperty] private string _path = string.Empty;
    [ObservableProperty] private int _opacity = 40;
    [ObservableProperty] private int _blur;
    [ObservableProperty] private string _fit = "Fill";
    [ObservableProperty] private double _focalX = 0.5;   // W10: with Fill, how far along the cropped part the picture slides
    [ObservableProperty] private double _focalY = 0.5;
    [ObservableProperty] private string _sceneId = WallpaperScenes.DefaultId;
    [ObservableProperty] private string _builtInId = string.Empty;
    [ObservableProperty] private Bitmap? _image;
    [ObservableProperty] private bool _minimalTier;
    /// <summary>W5: the OS asks for high contrast. Every wallpaper layer hides so text keeps full contrast; prefs stay.</summary>
    [ObservableProperty] private bool _highContrast;
    private CancellationTokenSource? _reloadCts;
    private int _decodeGeneration;
    private bool _customSourceReady;
    private bool _builtInSourceReady;
    private string? _lastDecodedPath;
    private int _lastDecodedWidth;
    private bool _missingCustomWarningShown;

    // Rotation: the timer exists only while an interval is chosen.
    private static readonly TimeSpan CrossfadeDuration = TimeSpan.FromMilliseconds(800);
    private string _rotation = WallpaperRotation.Off;
    private string _slideshowFolder = "";
    private DispatcherTimer? _rotationTimer;
    private DispatcherTimer? _fadeTimer;
    private bool _crossfadeNext;
    private double _fade = 1;
    [ObservableProperty] private Bitmap? _fadingImage;

    public double ImageOpacity => OpacityFraction * _fade;
    public double FadingOpacity => OpacityFraction * (1 - _fade);

    public bool ShowGlow => !HighContrast && Style == "AccentGlow" && _pageArt == null;
    public bool ShowImage => !HighContrast && (Style is "Custom" or "BuiltIn" or "NowPlaying" || _pageArt != null) && Image != null;
    public bool ShowScene => !HighContrast && Style is "Scene" or "Auto" && _pageArt == null && WallpaperScenes.Find(SceneId) != null;
    public bool HasActiveWallpaper => !HighContrast && (ShowGlow || ShowImage || ShowScene || _customSourceReady || _builtInSourceReady);
    public bool ShowFullScenes => !MinimalTier;

    // W12 / W13: slow drift and music-reactive scenes. Both are options (off by default) and only run on the Full tier,
    // which is already off on battery; the renderer also stops while the window is minimized.
    [ObservableProperty] private bool _sceneMotion;
    [ObservableProperty] private bool _sceneReactive;
    /// <summary>The music level now, 0..1 (W13). Set by the scene clock from <see cref="LevelProvider"/>.</summary>
    public double Level { get; set; }
    /// <summary>Set by MainViewModel: the level of the playing track at the playing position, or null when nothing plays.</summary>
    public Func<double?>? LevelProvider { get; set; }
    // "Not Minimal": Standard and Full both run them. Minimal is also what Auto effects picks on battery. Motion also follows
    // the operating system's "show animations" switch, read each time the wallpaper settings are applied.
    private bool _systemAnimations = true;
    public bool MotionAllowed => !MinimalTier && !HighContrast && SceneMotion && _systemAnimations;
    public bool ReactiveAllowed => !MinimalTier && !HighContrast && SceneReactive;
    /// <summary>True when the shown scene is a data scene that follows the music and the settings allow it (W13).</summary>
    public bool WantsLevel => ReactiveAllowed && ShowScene && DataScenes.Get(SceneId)?.IsReactive == true;
    public double OpacityFraction => Opacity / 100.0;

    partial void OnMinimalTierChanged(bool value) => OnPropertyChanged(nameof(ShowFullScenes));
    partial void OnHighContrastChanged(bool value) => NotifyComputed();

    // W7: extra theme-coloured layer over a bright picture so text keeps 4.5:1. Its opacity equals the scrim
    // fraction WallpaperRules.ScrimFor works out (the maths matches a layer drawn over the image).
    private double _imageLuminance;

    public double ScrimOpacity
    {
        get
        {
            if (!ShowImage) return 0;
            // shortcut: light vs dark palette luminance (#FFFFFF/#111827 base, #111827/#F0F4FF text); True Black reads as dark, close enough.
            var light = Application.Current?.ActualThemeVariant == Avalonia.Styling.ThemeVariant.Light;
            return light
                ? WallpaperRules.ScrimFor(_imageLuminance, OpacityFraction, 1.0, 0.012)
                : WallpaperRules.ScrimFor(_imageLuminance, OpacityFraction, 0.012, 0.90);
        }
    }

    // W1: the playing track's cached cover. Kept when the next track has none, so the background doesn't flash off.
    private string? _nowPlayingArt;

    /// <summary>The player's album art changed. Re-decodes (with the cross-fade) only for a new, existing file.</summary>
    public void SetNowPlayingArt(string? path)
    {
        if (string.IsNullOrEmpty(path) || string.Equals(path, _nowPlayingArt, StringComparison.OrdinalIgnoreCase) || !File.Exists(path)) return;
        _nowPlayingArt = path;
        if (Style != "NowPlaying") return;
        _crossfadeNext = true;
        BeginDecode();
    }

    // W14: the open playlist's cover, shown instead of the chosen wallpaper while the playlist page is open (null = none).
    private string? _pageArt;

    /// <summary>Sets the art used as the page background (ignored if missing or unchanged) and starts decoding it with a crossfade.</summary>
    public void SetPageArt(string? path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) path = null;
        if (string.Equals(path, _pageArt, StringComparison.OrdinalIgnoreCase)) return;
        _pageArt = path;
        _crossfadeNext = true;
        BeginDecode();
        NotifyComputed();
    }

    // W6: Auto picks a scene by time of day (and, if allowed, the cached weather), checked every 15 minutes.
    // The picked scene is never saved: choosing a scene by hand switches the style to Scene, which ends Auto.
    private DispatcherTimer? _autoTimer;
    private bool _autoWeather;

    /// <summary>Set by MainViewModel: the current weather condition ("Rain", "Clear"…), or null when unknown.</summary>
    public Func<Task<string?>>? WeatherCondition { get; set; }

    private void ConfigureAuto(bool useWeather)
    {
        _autoWeather = useWeather;
        if (Style != "Auto")
        {
            _autoTimer?.Stop();
            return;
        }
        _autoTimer ??= new DispatcherTimer(TimeSpan.FromMinutes(15), DispatcherPriority.Background, (_, _) => _ = RefreshAutoAsync());
        _autoTimer.Start();
        _ = RefreshAutoAsync();
    }

    private async Task RefreshAutoAsync()
    {
        string? weather = null;
        if (_autoWeather && WeatherCondition is { } get)
        {
            try { weather = await get(); }
            catch (Exception ex) { Log.Debug(ex, "[Wallpaper] Auto: weather unavailable, using time of day"); }
        }
        if (Style != "Auto") return;
        var scene = WallpaperRules.AutoScene(TimeProvider.System.GetLocalNow().DateTime.Hour, weather);
        if (scene == SceneId) return;
        SceneId = scene;
        NotifyComputed();
    }

    /// <summary>Theme changed (light/dark): the scrim needs working out again.</summary>
    public void RefreshReadability() => OnPropertyChanged(nameof(ScrimOpacity));

    /// <summary>Mean luminance of a 32 px decode of the picture; 0 when it can't be read (no scrim then).</summary>
    private static double SampleLuminance(string key) => SamplePixels(key) is { } px ? WallpaperRules.MeanLuminance(px) : 0;

    /// <summary>BGRA pixels of a 32 px wide decode (W7 brightness, W2 cover colour); null when unreadable.</summary>
    internal static byte[]? SamplePixels(string key)
    {
        try
        {
            using var stream = OpenSource(key);
            using var small = Bitmap.DecodeToWidth(stream, 32);
            var size = small.PixelSize;
            var stride = size.Width * 4;
            var pixels = new byte[stride * size.Height];
            unsafe { fixed (byte* p = pixels) small.CopyPixels(new PixelRect(size), (IntPtr)p, pixels.Length, stride); }
            return pixels;
        }
        catch (Exception ex)
        {
            Log.Debug(ex, "[Wallpaper] pixel sample skipped for {Path}", key);
            return null;
        }
    }
    public Stretch Stretch => Fit switch
    {
        "Fit"     => Stretch.Uniform,
        "Stretch" => Stretch.Fill,
        _         => Stretch.UniformToFill,   // "Fill" = cover
    };

    /// <summary>Shows the wallpaper from the settings. A missing picture or unknown scene is corrected in the settings first.</summary>
    public void ApplyFrom(Preferences p)
    {
        p.UnlockedExclusiveWallpapers ??= new();
        // The shown slideshow image was deleted: go on with the folder instead of switching the wallpaper off.
        if (p.WallpaperStyle == "Custom" && !File.Exists(p.WallpaperPath)
            && WallpaperSlideshow.Next(p.WallpaperSlideshowFolder, p.WallpaperPath) is { } next)
            p.WallpaperPath = next;
        var normalizedStyle = WallpaperGuard.NormalizeStyle(p.WallpaperStyle, p.WallpaperPath, File.Exists(p.WallpaperPath));
        var scene = WallpaperScenes.Find(p.WallpaperSceneId);
        if (string.Equals(normalizedStyle, "Scene", StringComparison.OrdinalIgnoreCase) && scene == null)
            normalizedStyle = "None";

        p.WallpaperSceneId = scene?.Id ?? WallpaperScenes.DefaultId;
        var builtIn = WallpaperBuiltIns.Find(p.WallpaperBuiltInId);
        if (string.Equals(normalizedStyle, "BuiltIn", StringComparison.OrdinalIgnoreCase) &&
            (builtIn == null || !WallpaperBuiltIns.IsUnlocked(builtIn, p.UnlockedExclusiveWallpapers)))
            normalizedStyle = "None";
        if (string.Equals(normalizedStyle, "BuiltIn", StringComparison.OrdinalIgnoreCase))
            p.WallpaperPath = string.Empty;
        p.WallpaperBuiltInId = builtIn?.Id ?? string.Empty;
        if (!string.Equals(normalizedStyle, p.WallpaperStyle, StringComparison.Ordinal))
        {
            var missingCustom = string.Equals(p.WallpaperStyle, "Custom", StringComparison.OrdinalIgnoreCase) &&
                                !File.Exists(p.WallpaperPath);
            p.WallpaperStyle = normalizedStyle;
            p.WallpaperPath = string.Empty;
            if (missingCustom && !_missingCustomWarningShown)
            {
                _missingCustomWarningShown = true;
                Log.Warning("[Wallpaper] Custom wallpaper is missing; disabling wallpaper");
                ToastService.Instance.Show(LocalizationService.Instance["Settings_Appearance_Wallpaper_Missing"], ToastType.Warning);
            }
            else
            {
                Log.Debug("[Wallpaper] Unknown wallpaper style or scene normalized to {Style}", normalizedStyle);
            }
        }

        bool sourceChanged = p.WallpaperPath != Path || p.WallpaperStyle != Style || p.WallpaperBuiltInId != BuiltInId;
        bool blurChanged = p.WallpaperBlur != Blur;
        bool sceneChanged = p.WallpaperSceneId != SceneId;
        Opacity = p.WallpaperOpacity;
        Blur = p.WallpaperBlur;
        Fit = p.WallpaperFit;
        FocalX = p.WallpaperFocalX;
        FocalY = p.WallpaperFocalY;
        _systemAnimations = NullWave.Helpers.SystemMotion.AnimationsEnabled();
        SceneMotion = p.SceneMotion;
        SceneReactive = p.SceneReactive;
        if (sceneChanged && p.WallpaperStyle != "Auto") SceneId = p.WallpaperSceneId; // Auto sets its own scene
        if (sourceChanged)
        {
            _reloadCts?.Cancel();
            Path = p.WallpaperPath;
            Style = p.WallpaperStyle;
            BuiltInId = p.WallpaperBuiltInId;
            _customSourceReady = Style == "Custom" && !string.IsNullOrEmpty(Path) && File.Exists(Path);
            _builtInSourceReady = Style == "BuiltIn" && WallpaperBuiltIns.Find(BuiltInId) != null;
            BeginDecode();
        }
        else if (blurChanged && (ShowImage || _customSourceReady || _builtInSourceReady))
        {
            ScheduleReload();
        }
        _slideshowFolder = p.WallpaperSlideshowFolder ?? "";
        ConfigureRotation(p.WallpaperRotation, restart: sourceChanged);
        ConfigureAuto(p.AutoSceneWeather);
        NotifyComputed();
    }

    private bool SlideshowActive => Style == "Custom" && !string.IsNullOrEmpty(_slideshowFolder);

    private void ConfigureRotation(string? option, bool restart)
    {
        _rotation = option ?? WallpaperRotation.Off;
        var interval = Style == "BuiltIn" || SlideshowActive ? WallpaperRotation.Interval(_rotation) : null;
        if (interval == null)
        {
            _rotationTimer?.Stop();
            return;
        }

        if (_rotationTimer == null)
        {
            _rotationTimer = new DispatcherTimer(DispatcherPriority.Background);
            _rotationTimer.Tick += (_, _) => Rotate();
        }
        // A new painting gets a full interval; unrelated changes (opacity, fit) leave the countdown alone.
        if (restart) _rotationTimer.Stop();
        if (_rotationTimer.Interval != interval.Value) _rotationTimer.Interval = interval.Value;
        _rotationTimer.Start();
    }

    /// <summary>Call on every new track; advances only with the "on track change" option.</summary>
    public void OnTrackChanged()
    {
        if (_rotation == WallpaperRotation.Track) Rotate();
    }

    /// <summary>"Next painting": the next one now, with the same crossfade (ApplyFrom restarts the countdown).</summary>
    public void RotateNow() => Rotate();

    private void Rotate()
    {
        var prefs = PreferencesService.Shared;
        var slideshow = prefs.Current.WallpaperStyle == "Custom" && !string.IsNullOrEmpty(prefs.Current.WallpaperSlideshowFolder);
        if (prefs.Current.WallpaperStyle != "BuiltIn" && !slideshow) return;
        // Nothing to see while minimized or in the tray: skip the decode and the fade.
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime { MainWindow: { } window } &&
            (!window.IsVisible || window.WindowState == WindowState.Minimized))
            return;

        if (slideshow)
        {
            if (WallpaperSlideshow.Next(prefs.Current.WallpaperSlideshowFolder, prefs.Current.WallpaperPath) is not { } image) return;
            prefs.Update(p => p.WallpaperPath = image);
            _crossfadeNext = true;
            ApplyFrom(prefs.Current);
            return;
        }

        var next = WallpaperRotation.NextId(prefs.Current.WallpaperBuiltInId, prefs.Current.UnlockedExclusiveWallpapers ?? new());
        prefs.Update(p => p.WallpaperBuiltInId = next);
        _crossfadeNext = true;
        ApplyFrom(prefs.Current);
    }

    private void StartCrossfade(Bitmap old)
    {
        FadingImage = old;
        SetFade(0);
        var clock = Stopwatch.StartNew();
        _fadeTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(33), DispatcherPriority.Render, (_, _) =>
        {
            SetFade(Math.Min(1, clock.Elapsed / CrossfadeDuration));
            if (_fade >= 1) EndCrossfade();
        });
        _fadeTimer.Start();
    }

    private void EndCrossfade()
    {
        _fadeTimer?.Stop();
        _fadeTimer = null;
        SetFade(1);
        var old = FadingImage;
        FadingImage = null;
        DisposeLater(old);
    }

    private void SetFade(double value)
    {
        _fade = value;
        OnPropertyChanged(nameof(ImageOpacity));
        OnPropertyChanged(nameof(FadingOpacity));
    }

    private void ScheduleReload()
    {
        _reloadCts?.Cancel();
        _reloadCts?.Dispose();
        _reloadCts = new CancellationTokenSource();
        var token = _reloadCts.Token;
        _ = DebounceReloadAsync(token);
    }

    private async Task DebounceReloadAsync(CancellationToken token)
    {
        try
        {
            await Task.Delay(150, token);
            Dispatcher.UIThread.Post(() =>
            {
                if (!token.IsCancellationRequested) BeginDecode();
            }, DispatcherPriority.Background);
        }
        catch (OperationCanceledException) { }
    }

    // A sharp cover stretched over the window puts its lettering behind the track list, so album art is always softened.
    private int EffectiveBlur => Style == "NowPlaying" || _pageArt != null ? Math.Max(Blur, 30) : Blur;

    /// <summary>A blurred picture needs fewer pixels, so it is loaded smaller.</summary>
    internal static int DecodeWidthForBlur(int blur, int targetWidth = DefaultDecodeWidth) =>
        blur <= 0 ? targetWidth : Math.Max(160, targetWidth / (1 + blur / 10));

    private string? ResolveSourceKey()
    {
        if (_pageArt != null) return _pageArt;
        if (Style == "Custom" && !string.IsNullOrEmpty(Path) && File.Exists(Path)) return Path;
        if (Style == "BuiltIn") return WallpaperBuiltIns.Find(BuiltInId)?.AssetPath;
        if (Style == "NowPlaying") return _nowPlayingArt;
        return null;
    }

    private static Stream OpenSource(string key) =>
        key.StartsWith("avares://", StringComparison.OrdinalIgnoreCase)
            ? AssetLoader.Open(new Uri(key))
            : File.OpenRead(key);

    private void BeginDecode()
    {
        var sourceKey = ResolveSourceKey();
        if (sourceKey == null)
        {
            _decodeGeneration++;
            EndCrossfade();
            _customSourceReady = false;
            _builtInSourceReady = false;
            var dropped = Image;
            Image = null;
            NotifyComputed();
            DisposeLater(dropped);
            return;
        }

        var generation = ++_decodeGeneration; // also before the skip: a decode still running is now stale
        var key = sourceKey;
        var width = DecodeWidthForBlur(EffectiveBlur, _targetWidth);
        if (Image != null && WallpaperGuard.ShouldSkipDecode(_lastDecodedPath, _lastDecodedWidth, key, width))
        {
            _customSourceReady = false;
            NotifyComputed();
            return;
        }

        _ = Task.Run(() =>
        {
            var stopwatch = Stopwatch.StartNew();
            Bitmap? decoded = null;
            double luminance = 0;
            try
            {
                using var stream = OpenSource(key);
                decoded = Bitmap.DecodeToWidth(stream, width);
                luminance = SampleLuminance(key);
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "[Wallpaper] Failed to decode {Path}", key);
            }
            stopwatch.Stop();

            Dispatcher.UIThread.Post(() =>
            {
                if (generation != _decodeGeneration)
                {
                    decoded?.Dispose();
                    return;
                }

                if (decoded == null)
                {
                    _customSourceReady = false;
                    _builtInSourceReady = false;
                    NotifyComputed();
                    return;
                }

                EndCrossfade();
                var old = Image;
                var fade = _crossfadeNext && !MinimalTier && old != null;
                _crossfadeNext = false;
                if (fade) SetFade(0);
                Image = decoded;
                _imageLuminance = luminance;
                _lastDecodedPath = key;
                _lastDecodedWidth = width;
                _customSourceReady = false;
                _builtInSourceReady = false;
                NotifyComputed();
                Log.Debug("[Wallpaper] decoded {Path} at {Width}px in {Ms}ms", key, width, stopwatch.ElapsedMilliseconds);
                if (fade) StartCrossfade(old!);
                else DisposeLater(old);
            });
        });
    }

    private void NotifyComputed()
    {
        OnPropertyChanged(nameof(OpacityFraction));
        OnPropertyChanged(nameof(ImageOpacity));
        OnPropertyChanged(nameof(FadingOpacity));
        OnPropertyChanged(nameof(Stretch));
        OnPropertyChanged(nameof(ShowGlow));
        OnPropertyChanged(nameof(ShowImage));
        OnPropertyChanged(nameof(ShowScene));
        OnPropertyChanged(nameof(HasActiveWallpaper));
        OnPropertyChanged(nameof(ScrimOpacity));
    }

    private static void DisposeLater(Bitmap? bitmap)
    {
        if (bitmap != null)
            Dispatcher.UIThread.Post(bitmap.Dispose, DispatcherPriority.Background);
    }

    /// <summary>A file name in the cover cache that is not taken yet.</summary>
    internal static string ReserveCachePath(string extension)
    {
        var directory = NullWavePaths.ArtCacheDir;
        Directory.CreateDirectory(directory);
        var stamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        string candidate;
        do
        {
            candidate = System.IO.Path.Combine(directory, $"wallpaper-{stamp}{extension}");
            stamp++;
        }
        while (File.Exists(candidate));
        return candidate;
    }

    public const int MaxRecentWallpapers = 8;

    /// <summary>The recent list with <paramref name="path"/> moved to the front, no duplicates, at most 8 (W3).</summary>
    internal static List<string> PushRecent(IEnumerable<string> recent, string path) =>
        recent.Where(p => !string.IsNullOrEmpty(p) && !string.Equals(p, path, StringComparison.OrdinalIgnoreCase))
              .Prepend(path).Take(MaxRecentWallpapers).ToList();

    /// <summary>Renames an imported file to wallpaper-&lt;content hash&gt;.ext, so importing the same picture twice keeps
    /// one copy in the recent list. Returns the path to use.</summary>
    internal static string KeepOneCopy(string path)
    {
        try
        {
            string hash;
            using (var stream = File.OpenRead(path))
                hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream))[..16].ToLowerInvariant();
            var target = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path)!, $"wallpaper-{hash}{System.IO.Path.GetExtension(path)}");
            if (string.Equals(target, path, StringComparison.OrdinalIgnoreCase)) return path;
            if (File.Exists(target)) File.Delete(path); else File.Move(path, target);
            return target;
        }
        catch (Exception ex)
        {
            Log.Debug(ex, "[Wallpaper] could not name {Path} by content; kept as is", path);
            return path;
        }
    }

    /// <summary>Deletes every cached wallpaper file except <paramref name="keep"/> (the current one and the recent list).</summary>
    internal static void PruneWallpaperCache(params string[] keep)
    {
        try
        {
            foreach (var file in Directory.GetFiles(NullWavePaths.ArtCacheDir, "wallpaper*.*"))
            {
                if (keep.Any(k => string.Equals(file, k, StringComparison.OrdinalIgnoreCase))) continue;
                try { File.Delete(file); } catch { }
            }
        }
        catch (Exception ex)
        {
            Log.Debug(ex, "[Wallpaper] cache prune skipped");
        }
    }
}