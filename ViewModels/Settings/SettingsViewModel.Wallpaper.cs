using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.Input;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using Serilog;

namespace NullWave.ViewModels;

/// <summary>One card in the unified Background Scenes gallery.
/// AssetPath == null means "procedural preview keyed by Id".</summary>
public record WallpaperGalleryItem(string Id, string Name, string Description, string? AssetPath, bool OledSafe);

public partial class SettingsViewModel
{
    public string WallpaperStyle
    {
        get => _prefsService.Current.WallpaperStyle;
        set { _prefsService.Update(p => p.WallpaperStyle = value); OnPropertyChanged(); OnPropertyChanged(nameof(WallpaperSelectionKey)); OnPropertyChanged(nameof(WallpaperStatusLabel)); OnPropertyChanged(nameof(ShowWallpaperTrueBlackWarning)); OnPropertyChanged(nameof(IsAutoWallpaper)); WallpaperService.Instance.ApplyFrom(_prefsService.Current); }
    }
    public string WallpaperFit
    {
        get => _prefsService.Current.WallpaperFit;
        set { _prefsService.Update(p => p.WallpaperFit = value); OnPropertyChanged(); OnPropertyChanged(nameof(IsFocalPickable)); WallpaperService.Instance.ApplyFrom(_prefsService.Current); }
    }
    public int WallpaperOpacity
    {
        get => _prefsService.Current.WallpaperOpacity;
        set { _prefsService.Update(p => p.WallpaperOpacity = value); OnPropertyChanged(); WallpaperService.Instance.ApplyFrom(_prefsService.Current); }
    }
    public int WallpaperBlur
    {
        get => _prefsService.Current.WallpaperBlur;
        set { _prefsService.Update(p => p.WallpaperBlur = value); OnPropertyChanged(); OnPropertyChanged(nameof(WallpaperSoftness)); WallpaperService.Instance.ApplyFrom(_prefsService.Current); }
    }
    public int WallpaperSoftness
    {
        get => WallpaperGuard.SoftnessForBlur(WallpaperBlur);
        set => WallpaperBlur = WallpaperGuard.BlurForSoftness(value);
    }
    public string WallpaperPath => _prefsService.Current.WallpaperPath;
    public string WallpaperSceneId
    {
        get => _prefsService.Current.WallpaperSceneId;
        set
        {
            _prefsService.Update(p => p.WallpaperSceneId = value);
            OnPropertyChanged();
            OnPropertyChanged(nameof(WallpaperSelectionKey));
            OnPropertyChanged(nameof(WallpaperStatusLabel));
            OnPropertyChanged(nameof(ShowWallpaperTrueBlackWarning));
            WallpaperService.Instance.ApplyFrom(_prefsService.Current);

        }
    }
    public string WallpaperBuiltInId => _prefsService.Current.WallpaperBuiltInId;
    public string WallpaperRotationMode
    {
        get => _prefsService.Current.WallpaperRotation;
        set { _prefsService.Update(p => p.WallpaperRotation = value); OnPropertyChanged(); WallpaperService.Instance.ApplyFrom(_prefsService.Current); }
    }
    [RelayCommand] private void SetWallpaperRotation(string mode) => WallpaperRotationMode = mode;

    private WallpaperImage? CurrentPainting => WallpaperStyle switch
    {
        "BuiltIn" => WallpaperManifest.Bundled.Find(WallpaperBuiltInId),
        "Custom" => WallpaperStore?.Of(WallpaperPath),
        _ => null
    };

    /// <summary>Downloadable wallpapers; null while there is no list to load.</summary>
    public Settings.WallpaperStoreViewModel? WallpaperStore => _wallpaperStore.Value;
    private readonly Lazy<Settings.WallpaperStoreViewModel?> _wallpaperStore;

    private Settings.WallpaperStoreViewModel? CreateWallpaperStore() => !DevMode.ShowFutureFeatures || !WallpaperCatalog.IsAvailable ? null
        : new(new WallpaperCatalogClient(new System.Net.Http.HttpClient { Timeout = TimeSpan.FromMinutes(2) }, System.IO.Path.Combine(NullWavePaths.DataDir, "wallpapers"), WallpaperCatalog.CatalogUrl, Services.Plugins.Store.StoreSignature.PublicKey),
            UseCustomWallpaper, () => WallpaperSlideshow.Images(WallpaperSlideshowFolder).Append(WallpaperPath).ToHashSet(StringComparer.OrdinalIgnoreCase), (text, type) => ToastService.Instance.Show(text, type),
            () => { OnPropertyChanged(nameof(RecentWallpapers)); OnPropertyChanged(nameof(HasRecentWallpapers)); });

    public string WallpaperAttribution => CurrentPainting is { } art
        ? $"{WallpaperBuiltIns.Find(art.Id)?.Name ?? art.Title} · {art.Author}, {art.Year} · {art.Licence}"
        : string.Empty;
    public string WallpaperAttributionSource => CurrentPainting is { } art
        ? string.Format(L("Settings_Appearance_Wallpaper_SourceFmt"), art.Title, art.SourceUrl)
        : string.Empty;
    public bool HasWallpaperAttribution => CurrentPainting != null;
    public bool IsWallpaperCatalogUnavailable => !WallpaperCatalog.IsAvailable;

    // Rotation changes the painting behind the page's back; selection changes land here too.
    private void OnWallpaperServicePropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not (nameof(WallpaperService.BuiltInId) or nameof(WallpaperService.Style) or nameof(WallpaperService.SceneId) or nameof(WallpaperService.ShowImage))) return;
        OnPropertyChanged(nameof(IsFocalPickable));
        OnPropertyChanged(nameof(WallpaperStyle)); OnPropertyChanged(nameof(IsAutoWallpaper)); OnPropertyChanged(nameof(HasSlideshow));
        OnPropertyChanged(nameof(WallpaperBuiltInId));
        OnPropertyChanged(nameof(WallpaperSelectionKey));
        OnPropertyChanged(nameof(WallpaperStatusLabel));
        OnPropertyChanged(nameof(ShowWallpaperTrueBlackWarning));
        OnPropertyChanged(nameof(WallpaperAttribution));
        OnPropertyChanged(nameof(WallpaperAttributionSource));
        OnPropertyChanged(nameof(HasWallpaperAttribution));
    }

    public string WallpaperSelectionKey =>
        WallpaperGuard.SelectionKey(WallpaperStyle, WallpaperSceneId, WallpaperBuiltInId);
    public IReadOnlyList<WallpaperGalleryItem> GalleryItems => BuildGalleryItems();

    /// <summary>Gallery filter: "All", "Scenes" or "Paintings". View state only, not saved.</summary>
    public string WallpaperGalleryFilter { get; private set; } = "All";
    [RelayCommand]
    private void SetWallpaperGalleryFilter(string filter)
    {
        WallpaperGalleryFilter = filter;
        OnPropertyChanged(nameof(WallpaperGalleryFilter));
        RefreshDataScenes();
    }

    public string WallpaperSlideshowFolder => _prefsService.Current.WallpaperSlideshowFolder;
    public bool HasSlideshow => WallpaperStyle == "Custom" && !string.IsNullOrEmpty(WallpaperSlideshowFolder); // it rests while a scene or painting is shown

    private void SlideshowChanged()
    {
        OnPropertyChanged(nameof(WallpaperSlideshowFolder)); OnPropertyChanged(nameof(HasSlideshow));
        OnPropertyChanged(nameof(WallpaperPath)); OnPropertyChanged(nameof(WallpaperStyle)); OnPropertyChanged(nameof(WallpaperRotationMode));
        OnPropertyChanged(nameof(WallpaperSelectionKey)); OnPropertyChanged(nameof(WallpaperStatusLabel));
        WallpaperService.Instance.ApplyFrom(_prefsService.Current);
    }

    /// <summary>W11: pick a folder; its images become the background in name order, changing on the rotation schedule (15 minutes unless one is set).</summary>
    [RelayCommand]
    private async Task ChooseSlideshowFolderAsync()
    {
        if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop || desktop.MainWindow == null) return;
        var folders = await desktop.MainWindow.StorageProvider.OpenFoldersAsync(new FolderPickerOpenOptions { Title = L("Settings_Appearance_Slideshow_Pick") });
        if (folders.Count == 0) return;
        var folder = folders[0].Path.LocalPath;
        var images = WallpaperSlideshow.Images(folder);
        if (images.Count == 0) { ToastService.Instance.Show(L("Settings_Appearance_Slideshow_Empty"), ToastType.Warning); return; }
        _prefsService.Update(p =>
        {
            p.WallpaperSlideshowFolder = folder;
            p.WallpaperPath = images[0];
            p.WallpaperStyle = "Custom";
            if (p.WallpaperRotation == WallpaperRotation.Off) p.WallpaperRotation = "15";
        });
        _prefsService.Save();
        SlideshowChanged();
        ToastService.Instance.Show(string.Format(L("Settings_Appearance_Slideshow_Started"), images.Count), ToastType.Success);
    }

    [RelayCommand]
    private void StopSlideshow()
    {
        _prefsService.Update(p => p.WallpaperSlideshowFolder = string.Empty);   // the image on screen stays
        SlideshowChanged();
    }

    [RelayCommand] private void NextWallpaper() => WallpaperService.Instance.RotateNow();
    public bool IsExclusiveWallpaperUnlocked =>
        WallpaperBuiltIns.IsUnlocked(WallpaperBuiltIns.StarryNight, _prefsService.Current.UnlockedExclusiveWallpapers);

    private IReadOnlyList<WallpaperGalleryItem> BuildGalleryItems()
    {
        var loc = LocalizationService.Instance;
        var items = new List<WallpaperGalleryItem>(WallpaperScenes.All.Count + WallpaperBuiltIns.All.Count);
        if (WallpaperGalleryFilter != "Paintings")
        {
            foreach (var scene in WallpaperScenes.All)
                items.Add(new WallpaperGalleryItem(scene.Id, loc[scene.NameKey], loc[scene.DescriptionKey], null, scene.OledSafe));
            foreach (var scene in DataScenes.All)
                items.Add(new WallpaperGalleryItem(scene.Id, scene.Name, scene.LiteralName == null ? scene.Description : loc["Scene_Data_Desc"], null, scene.OledSafe));
        }
        if (WallpaperGalleryFilter != "Scenes")
        foreach (var builtIn in WallpaperBuiltIns.Visible(_prefsService.Current.UnlockedExclusiveWallpapers))
            items.Add(new WallpaperGalleryItem(builtIn.Id, loc[builtIn.NameKey], loc[builtIn.DescriptionKey], builtIn.AssetPath, builtIn.OledSafe));
        return items;
    }

    public string WallpaperStatusLabel
    {
        get
        {
            var scene = WallpaperScenes.Find(ShownSceneId);
            var builtIn = WallpaperBuiltIns.Find(WallpaperBuiltInId);
            var status = WallpaperStatus.Describe(
                WallpaperStyle,
                scene?.Name,
                builtIn == null ? null : L(builtIn.NameKey));
            var arg = status.Arg is "Custom" or "AccentGlow" ? L("Settings_Appearance_Wallpaper_Mode_" + status.Arg) : status.Arg;
            return arg == null ? L(status.FormatKey) : string.Format(L(status.FormatKey), arg);
        }
    }

    private bool ActiveWallpaperOledSafe => WallpaperStyle switch
    {
        "Scene" or "Auto" => WallpaperScenes.Find(ShownSceneId)?.OledSafe == true,
        "BuiltIn" => WallpaperBuiltIns.Find(WallpaperBuiltInId)?.OledSafe == true,
        _ => false
    };

    public bool ShowWallpaperTrueBlackWarning => WallpaperGuard.TrueBlackWarning(
        ThemeMode,
        WallpaperStyle,
        ActiveWallpaperOledSafe);

    [RelayCommand]
    private async Task SetWallpaperStyle(string style)
    {
        if (style == "Custom" && !System.IO.File.Exists(WallpaperPath)) await SelectWallpaperAsync();
        else WallpaperStyle = style;
    }
    public double WallpaperFocalX => _prefsService.Current.WallpaperFocalX;
    public double WallpaperFocalY => _prefsService.Current.WallpaperFocalY;
    /// <summary>The focal dot only makes sense when a picture is cropped to fill the window.</summary>
    public bool IsFocalPickable => WallpaperFit == "Fill" && WallpaperService.Instance.ShowImage;

    /// <summary>W10: where along the cropped part the picture slides, 0 to 1 on each side (0.5 = centred).</summary>
    public void SetWallpaperFocal(double x, double y)
    {
        x = Math.Round(Math.Clamp(x, 0, 1), 3); y = Math.Round(Math.Clamp(y, 0, 1), 3);
        _prefsService.Update(p => { p.WallpaperFocalX = x; p.WallpaperFocalY = y; });
        OnPropertyChanged(nameof(WallpaperFocalX)); OnPropertyChanged(nameof(WallpaperFocalY));
        WallpaperService.Instance.ApplyFrom(_prefsService.Current);
    }

    [RelayCommand] private void ResetWallpaperFocal() => SetWallpaperFocal(0.5, 0.5);
    [RelayCommand] private void SetWallpaperFit(string fit) => WallpaperFit = fit;

    [RelayCommand]
    private void SelectWallpaperScene(string sceneId)
    {
        if (string.IsNullOrWhiteSpace(sceneId)) return;
        
        // Atomically switch to Scene mode and set the ID
        _prefsService.Update(p =>
        {
            p.WallpaperStyle = "Scene";
            p.WallpaperSceneId = sceneId;
        });
        
        OnPropertyChanged(nameof(WallpaperStyle));
        OnPropertyChanged(nameof(WallpaperSceneId));
        OnPropertyChanged(nameof(WallpaperSelectionKey));
        OnPropertyChanged(nameof(WallpaperStatusLabel));
        OnPropertyChanged(nameof(ShowWallpaperTrueBlackWarning));

        WallpaperService.Instance.ApplyFrom(_prefsService.Current);
    }

    [RelayCommand]
    private void SelectWallpaperBuiltIn(string id)
    {
        var definition = WallpaperBuiltIns.Find(id);
        if (definition == null) return;
        if (!WallpaperBuiltIns.IsUnlocked(definition, _prefsService.Current.UnlockedExclusiveWallpapers))
        {
            ToastService.Instance.Show(L("Settings_Appearance_BuiltIn_Locked"), ToastType.Info, durationMs: 6000);
            return;
        }

        _prefsService.Update(p =>
        {
            p.WallpaperStyle = "BuiltIn";
            p.WallpaperPath = string.Empty;
            p.WallpaperBuiltInId = definition.Id;
        });
        OnPropertyChanged(nameof(WallpaperStyle));
        OnPropertyChanged(nameof(WallpaperPath));
        OnPropertyChanged(nameof(WallpaperBuiltInId));
        OnPropertyChanged(nameof(WallpaperSelectionKey));
        OnPropertyChanged(nameof(WallpaperStatusLabel));
        OnPropertyChanged(nameof(ShowWallpaperTrueBlackWarning));

        WallpaperService.Instance.ApplyFrom(_prefsService.Current);
    }

    [RelayCommand]
    private void SelectWallpaperGallery(string id)
    {
        if (WallpaperScenes.Find(id) != null) { SelectWallpaperScene(id); return; }
        if (WallpaperBuiltIns.Find(id) != null) { SelectWallpaperBuiltIn(id); return; }
    }

    /// <summary>Unlocks the hidden painting. The second time it only shows the message again.</summary>
    public void UnlockExclusiveWallpaper()
    {
        if (IsExclusiveWallpaperUnlocked)
        {
            ToastService.Instance.Show(L("Settings_Appearance_BuiltIn_UnlockToast"), ToastType.Info);
            return;
        }

        _prefsService.Update(p => p.UnlockedExclusiveWallpapers.Add(WallpaperBuiltIns.StarryNight.Id));
        OnPropertyChanged(nameof(IsExclusiveWallpaperUnlocked));
        OnPropertyChanged(nameof(GalleryItems));

        ToastService.Instance.Show(L("Settings_Appearance_BuiltIn_UnlockToast"), ToastType.Success, durationMs: 8000);
    }

    [RelayCommand]
    private async Task SelectWallpaperAsync()
    {
        if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop || desktop.MainWindow == null) return;
        var files = await desktop.MainWindow.StorageProvider.OpenFilesAsync(new FilePickerOpenOptions
        {
            Title = L("Settings_Appearance_Wallpaper_Browse"),
            AllowMultiple = false,
            FileTypeFilter = new[] { new FilePickerFileType("Images") { Patterns = new[] { "*.png", "*.jpg", "*.jpeg", "*.webp" } } }
        });
        if (files.Count == 0) return;

        try
        {
            await using var source = await files[0].OpenReadAsync();
            var result = await WallpaperImport.ImportAsync(source, WallpaperService.ReserveCachePath, DecodesAsImage);

            if (!result.Ok || result.Path == null)
            {
                var errorKey = result.Status switch
                {
                    WallpaperImportStatus.TooLarge => "Settings_Appearance_Wallpaper_Error_TooLarge",
                    WallpaperImportStatus.UnsupportedFormat => "Settings_Appearance_Wallpaper_Error_Format",
                    WallpaperImportStatus.DecodeFailed => "Settings_Appearance_Wallpaper_Error_Decode",
                    _ => "Settings_Appearance_Wallpaper_Error_Unknown"
                };
                ToastService.Instance.Show(L(errorKey), ToastType.Error);
                return;
            }

            UseCustomWallpaper(WallpaperService.KeepOneCopy(result.Path));
            ToastService.Instance.Show(L("Settings_Appearance_Wallpaper_Set"), ToastType.Success);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[Settings] Wallpaper picker failed");
            ToastService.Instance.Show(L("Settings_Appearance_Wallpaper_Error_Unknown"), ToastType.Error);
        }
    }

    /// <summary>W3: recent custom images that still exist, newest first.</summary>
    public IReadOnlyList<string> RecentWallpapers =>
        _prefsService.Current.RecentWallpapers.Where(System.IO.File.Exists).ToList();

    public bool HasRecentWallpapers => RecentWallpapers.Count > 0;

    [RelayCommand]
    private void UseRecentWallpaper(string? path)
    {
        if (string.IsNullOrEmpty(path) || !System.IO.File.Exists(path)) { RemoveRecentWallpaper(path); return; }
        UseCustomWallpaper(path);
    }

    [RelayCommand]
    private void RemoveRecentWallpaper(string? path)
    {
        if (string.IsNullOrEmpty(path)) return;
        _prefsService.Update(p => p.RecentWallpapers = p.RecentWallpapers
            .Where(r => !string.Equals(r, path, StringComparison.OrdinalIgnoreCase)).ToList());
        var current = _prefsService.Current;
        if (_prefsService.Save()) WallpaperService.PruneWallpaperCache([current.WallpaperPath, .. current.RecentWallpapers]); // keeps the one in use
        OnPropertyChanged(nameof(RecentWallpapers)); OnPropertyChanged(nameof(HasRecentWallpapers));
    }

    private static bool DecodesAsImage(System.IO.Stream stream)
    {
        using (var data = SkiaSharp.SKData.Create(stream))
        using (var codec = SkiaSharp.SKCodec.Create(data))
            if (!ImageLoad.Fits(codec)) return false; // a look file from someone else brings its own picture
        stream.Position = 0;
        using var bitmap = Bitmap.DecodeToWidth(stream, 64);
        return bitmap.PixelSize.Width > 0 && bitmap.PixelSize.Height > 0;
    }

    /// <summary>Shows a cached custom image and moves it to the front of the recent list.</summary>
    private void UseCustomWallpaper(string path)
    {
        _prefsService.Update(p =>
        {
            // First import after updating: the image already in use joins the list too.
            IEnumerable<string> before = p.RecentWallpapers.Count == 0 && p.WallpaperPath.Length > 0 ? [p.WallpaperPath] : p.RecentWallpapers;
            p.RecentWallpapers = WallpaperService.PushRecent(before, path);
            p.WallpaperPath = path;
            p.WallpaperStyle = "Custom";
            p.WallpaperSlideshowFolder = string.Empty;   // one chosen image ends a slideshow
        });
        if (_prefsService.Save())
            WallpaperService.PruneWallpaperCache([.. _prefsService.Current.RecentWallpapers]);
        OnPropertyChanged(nameof(RecentWallpapers)); OnPropertyChanged(nameof(HasRecentWallpapers));
        SlideshowChanged();
        OnPropertyChanged(nameof(WallpaperAttribution)); OnPropertyChanged(nameof(WallpaperAttributionSource)); OnPropertyChanged(nameof(HasWallpaperAttribution));
    }

    /// <summary>The scene on screen: Auto's pick (not saved) or the chosen scene.</summary>
    private string ShownSceneId => WallpaperStyle == "Auto" ? WallpaperService.Instance.SceneId : WallpaperSceneId;

    /// <summary>W12: slow drift on data scenes (Full effects only).</summary>
    public bool SceneMotion
    {
        get => _prefsService.Current.SceneMotion;
        set { _prefsService.Update(p => p.SceneMotion = value); OnPropertyChanged(); WallpaperService.Instance.ApplyFrom(_prefsService.Current); }
    }

    public bool SceneReactive
    {
        get => _prefsService.Current.SceneReactive;
        set { _prefsService.Update(p => p.SceneReactive = value); OnPropertyChanged(); WallpaperService.Instance.ApplyFrom(_prefsService.Current); }
    }

    [RelayCommand]
    private void OpenScenesFolder()
    {
        System.IO.Directory.CreateDirectory(NullWavePaths.ScenesDir);
        ShellHelper.OpenFolder(NullWavePaths.ScenesDir);
        RefreshDataScenes();
    }

    /// <summary>Re-reads the scenes folder (not on every gallery read: that is a disk scan). Called when the folder is opened and when a gallery filter is picked.</summary>
    private void RefreshDataScenes()
    {
        DataScenes.Reload();
        OnPropertyChanged(nameof(GalleryItems));
    }

    public bool WallpaperPlaylistArt
    {
        get => _prefsService.Current.WallpaperPlaylistArt;
        set { _prefsService.Update(p => p.WallpaperPlaylistArt = value); OnPropertyChanged(); }
    }

    /// <summary>W2: tint the accent with the playing cover's colour.</summary>
    public bool AccentFollowsMusic
    {
        get => _prefsService.Current.AccentFollowsMusic;
        set { _prefsService.Update(p => p.AccentFollowsMusic = value); OnPropertyChanged(); }
    }

    /// <summary>W6: in Auto, let the weather change the daytime scene.</summary>
    public bool AutoSceneWeather
    {
        get => _prefsService.Current.AutoSceneWeather;
        set { _prefsService.Update(p => p.AutoSceneWeather = value); OnPropertyChanged(); WallpaperService.Instance.ApplyFrom(_prefsService.Current); }
    }

    public bool IsAutoWallpaper => WallpaperStyle == "Auto";
}
