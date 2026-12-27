using System;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.Input;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using Serilog;

namespace NullWave.ViewModels;

/// <summary>Save the settings to a .nwsettings file, or load one after saying how many settings change.</summary>
public partial class SettingsViewModel
{
    private static readonly FilePickerFileType SettingsFileType = new("NullWave settings") { Patterns = new[] { "*" + SettingsFile.Extension } };

    [RelayCommand]
    private async Task ExportSettingsFileAsync()
    {
        if (Storage is not { } storage) return;
        var file = await storage.SaveFileAsync(new FilePickerSaveOptions
        {
            Title = L("Settings_File_Export"),
            SuggestedFileName = "my-settings" + SettingsFile.Extension,
            DefaultExtension = SettingsFile.Extension,
            FileTypeChoices = new[] { SettingsFileType },
        });
        if (file == null) return;
        try
        {
            await using var stream = await file.OpenWriteAsync();
            stream.SetLength(0);
            await stream.WriteAsync(Encoding.UTF8.GetBytes(SettingsFile.Write(_prefsService.Current)));
            ToastService.Instance.Show(L("Settings_File_Saved"), ToastType.Success);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[Settings] Settings export failed");
            ToastService.Instance.Show(L("Settings_File_WriteFailed"), ToastType.Error);
        }
    }

    [RelayCommand]
    private async Task ImportSettingsFileAsync()
    {
        if (Storage is not { } storage) return;
        var files = await storage.OpenFilesAsync(new FilePickerOpenOptions { Title = L("Settings_File_Import"), AllowMultiple = false, FileTypeFilter = new[] { SettingsFileType } });
        if (files.Count == 0) return;

        string text;
        try
        {
            await using var stream = await files[0].OpenReadAsync();
            if (stream.Length > SettingsFile.MaxFileBytes) { ToastService.Instance.Show(L("Settings_File_Wrong"), ToastType.Error); return; }
            using var reader = new StreamReader(stream);
            text = await reader.ReadToEndAsync();
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[Settings] Settings file unreadable");
            ToastService.Instance.Show(L("Settings_File_Wrong"), ToastType.Error);
            return;
        }
        await LoadSettingsTextAsync(text);
    }

    private async Task LoadSettingsTextAsync(string text)
    {
        if (SettingsFile.Read(text) is not { } values) { ToastService.Instance.Show(L("Settings_File_Wrong"), ToastType.Error); return; }

        var tryOut = _prefsService.Read(p => JsonSerializer.Deserialize<Preferences>(JsonSerializer.Serialize(p))!);
        var count = SettingsFile.Apply(values, tryOut);
        if (count == 0) { ToastService.Instance.Show(L("Settings_File_Same"), ToastType.Info); return; }
        if (!await DialogService.Instance.ShowDialogAsync<bool>(() => new Views.ConfirmDialog(L("Settings_File_Import"), string.Format(L("Settings_File_Ask"), count)))) return;

        try
        {
            Directory.CreateDirectory(NullWavePaths.BackupsDir);
            await File.WriteAllTextAsync(Path.Combine(NullWavePaths.BackupsDir, $"settings-before-import-{UtcTime.FileStamp()}{SettingsFile.Extension}"), SettingsFile.Write(_prefsService.Current));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Error(ex, "[Settings] Could not save the current settings, nothing was loaded");
            ToastService.Instance.Show(L("Settings_File_WriteFailed"), ToastType.Error);
            return;
        }

        var before = _prefsService.Read(SettingsFile.Take);
        UseSettings(values);
        ToastService.Instance.Show(L("Settings_File_Done"), ToastType.Success, 10000, actionText: L("Common_Undo"), actionCallback: () => UseSettings(before));
    }

    internal void UseSettings(System.Collections.Generic.IReadOnlyDictionary<string, object?> values)
    {
        _prefsService.Update(p => SettingsFile.Apply(values, p));
        OnPropertyChanged((string?)null); // all of them
        ShowEqualizerBands(); // the sliders are their own objects
        if (values.ContainsKey(nameof(Preferences.EffectsTier)) || values.ContainsKey(nameof(Preferences.AutoEffectsTier))) EffectsTierPreferencesChanged?.Invoke();
        ThemeService.Instance.ApplyAll(_prefsService.Current);
        WallpaperService.Instance.ApplyFrom(_prefsService.Current);
        MotionScale.Apply(MotionScale.FromMode(_prefsService.Current.MotionMode));
    }
}
