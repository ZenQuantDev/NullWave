using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.Input;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using Serilog;

namespace NullWave.ViewModels;

/// <summary>W8: save the current look to a .nwlook file, or apply one after showing what it changes.</summary>
public partial class SettingsViewModel
{
    private static IStorageProvider? Storage =>
        Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime { MainWindow: { } w } ? w.StorageProvider : null;

    private static readonly FilePickerFileType LookFileType = new("NullWave look") { Patterns = new[] { "*" + LookFile.Extension } };

    [RelayCommand]
    private async Task ExportLookAsync()
    {
        if (Storage is not { } storage) return;
        var file = await storage.SaveFileAsync(new FilePickerSaveOptions
        {
            Title = L("Settings_Appearance_Look_Export"),
            SuggestedFileName = "my-look" + LookFile.Extension,
            DefaultExtension = LookFile.Extension,
            FileTypeChoices = new[] { LookFileType },
        });
        if (file == null) return;

        var p = _prefsService.Current;
        byte[]? image = null;
        var imageLeftOut = false;
        try
        {
            if (p.WallpaperStyle == "Custom" && File.Exists(p.WallpaperPath))
            {
                if (new FileInfo(p.WallpaperPath).Length <= LookFile.MaxImageBytes) image = await File.ReadAllBytesAsync(p.WallpaperPath);
                else imageLeftOut = true; // shortcut: no re-encode to fit 5 MB; such looks save without the picture
            }
            await using var stream = await file.OpenWriteAsync();
            stream.SetLength(0);
            await stream.WriteAsync(Encoding.UTF8.GetBytes(LookFile.Export(p, image)));
            ToastService.Instance.Show(L(imageLeftOut ? "Settings_Appearance_Look_SavedNoImage" : "Settings_Appearance_Look_Saved"),
                imageLeftOut ? ToastType.Warning : ToastType.Success);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[Settings] Look export failed");
            ToastService.Instance.Show(L("Settings_Appearance_Look_Error_Write"), ToastType.Error);
        }
    }

    [RelayCommand]
    private async Task ImportLookAsync()
    {
        if (Storage is not { } storage) return;
        var files = await storage.OpenFilesAsync(new FilePickerOpenOptions
        {
            Title = L("Settings_Appearance_Look_Import"),
            AllowMultiple = false,
            FileTypeFilter = new[] { LookFileType },
        });
        if (files.Count == 0) return;

        string json;
        try
        {
            await using var stream = await files[0].OpenReadAsync();
            if (stream.Length > LookFile.MaxFileBytes) { ToastService.Instance.Show(L("Settings_Appearance_Look_Error_Invalid"), ToastType.Error); return; }
            using var reader = new StreamReader(stream);
            json = await reader.ReadToEndAsync();
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[Settings] Look file unreadable");
            ToastService.Instance.Show(L("Settings_Appearance_Look_Error_Invalid"), ToastType.Error);
            return;
        }

        var p = _prefsService.Current;
        var look = LookFile.Parse(json, p.UnlockedExclusiveWallpapers, out var dropped);
        if (look == null) { ToastService.Instance.Show(L("Settings_Appearance_Look_Error_Invalid"), ToastType.Error); return; }

        var changes = LookFile.Changes(look, p);
        if (changes.Count == 0) { ToastService.Instance.Show(L("Settings_Appearance_Look_NoChanges"), ToastType.Info); return; }

        var message = new StringBuilder(L("Settings_Appearance_Look_Preview")).AppendLine().AppendLine();
        foreach (var (field, now, after) in changes)
            message.AppendLine(field == "Image"
                ? "• " + L("Look_Field_Image")
                : $"• {L("Look_Field_" + field)}: {LookValue(field, now)} → {LookValue(field, after)}");
        if (dropped.Count > 0)
            message.AppendLine().Append(string.Format(L("Settings_Appearance_Look_SkippedFmt"), string.Join(", ", dropped.Select(f => L("Look_Field_" + f)))));

        if (!await DialogService.Instance.ShowDialogAsync<bool>(() => new Views.ConfirmDialog(L("Settings_Appearance_Look_Import"), message.ToString()))) return;
        await ApplyLookAsync(look);
    }

    private async Task ApplyLookAsync(Look look)
    {
        if (look.ThemeMode != null) ThemeMode = look.ThemeMode;
        if (look.Accent != null) AccentColor = look.Accent;
        if (look.RowStyle != null) TrackRowStyle = look.RowStyle;
        if (look.FontScale != null) FontScale = look.FontScale;
        if (look.Compact is { } compact) CompactMode = compact;
        if (look.SidebarWidth != null) SidebarWidth = look.SidebarWidth;
        if (look.Opacity is { } opacity) WallpaperOpacity = opacity;
        if (look.Softness is { } softness) WallpaperSoftness = softness;
        if (look.Fit != null) WallpaperFit = look.Fit;

        switch (look.WallpaperStyle)
        {
            case "Custom" when look.Image != null && LookFile.TryImage(look.Image, out var bytes):
                // The same checks as picking a file: format sniffed, decoded once, stored in the wallpaper cache.
                var result = await WallpaperImport.ImportAsync(new MemoryStream(bytes), WallpaperService.ReserveCachePath, DecodesAsImage);
                if (result.Ok && result.Path != null) UseCustomWallpaper(WallpaperService.KeepOneCopy(result.Path));
                else ToastService.Instance.Show(L("Settings_Appearance_Wallpaper_Error_Decode"), ToastType.Warning);
                break;
            case "Scene" when look.SceneId != null:
                SelectWallpaperScene(look.SceneId);
                break;
            case "BuiltIn" when look.BuiltInId != null:
                SelectWallpaperBuiltIn(look.BuiltInId);
                break;
            case { } style:
                WallpaperStyle = style;
                break;
        }
        ToastService.Instance.Show(L("Settings_Appearance_Look_Applied"), ToastType.Success);
    }

    /// <summary>A look value as the user knows it: scene and painting names, wallpaper source labels.</summary>
    private static string LookValue(string field, string value) => field switch
    {
        "SceneId" => WallpaperScenes.Find(value)?.Name ?? value,
        "BuiltInId" => WallpaperBuiltIns.Find(value) is { } b ? LocalizationService.Instance[b.NameKey] : value,
        "WallpaperStyle" => L("Settings_Appearance_Wallpaper_Mode_" + (value == "NowPlaying" ? "AlbumArt" : value)),
        "Compact" => L(value == bool.TrueString ? "Look_On" : "Look_Off"),
        "Opacity" => value + "%",
        _ => value,
    };
}
