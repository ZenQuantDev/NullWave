using NullWave.Helpers;
using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;

namespace NullWave.Views.Dialogs;

/// <summary>Return value from RelinkDialog. One or both fields may be non-null.</summary>
public struct RelinkResult
{
    public string? Url;
    public string? Path;
    public bool Cancelled => Url == null && Path == null;
}

public partial class RelinkDialog : Window
{
    private string? _chosenPath;

    // Required for Avalonia XAML loader
    public RelinkDialog() : this("") { }

    public RelinkDialog(string initial = "")
    {
        InitializeComponent();
        UrlInput.Text = initial ?? "";
        UrlInput.AttachedToVisualTree += (_, _) => UrlInput.Focus();
    }

    private async void OnChooseFile(object? sender, RoutedEventArgs e)
    {
        var files = await StorageProvider.OpenFilesAsync(new FilePickerOpenOptions
        {
            Title = NullWave.Services.LocalizationService.Instance["Picker_RelinkAudio"],
            AllowMultiple = false,
            FileTypeFilter = new[] { new FilePickerFileType("Audio") { Patterns = NullWave.Helpers.AudioFiles.Patterns } }
        });
        if (files.Count == 0) return;
        _chosenPath = files[0].Path.LocalPath;
        UrlInput.Text = _chosenPath;
    }

    // A link typed over the chosen file wins: what the box shows is what is saved.
    private void OnSave(object? sender, RoutedEventArgs e) =>
        Close(_chosenPath != null && UrlInput.Text == _chosenPath
            ? new RelinkResult { Path = _chosenPath }
            : new RelinkResult { Url = UrlInput.Text?.Trim() });

    private void OnCancel(object? sender, RoutedEventArgs e) =>
        Close(new RelinkResult { Url = null, Path = null });
}