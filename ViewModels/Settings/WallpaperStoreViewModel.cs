using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using Serilog;

namespace NullWave.ViewModels.Settings;

/// <summary>A picture that can be downloaded.</summary>
public sealed partial class WallpaperStoreRow(WallpaperImage image) : ObservableObject
{
    public WallpaperImage Image => image;
    public string Title => image.Title;
    public string By => $"{image.Author}, {image.Year}";
    public string Source => $"{image.Licence} · {image.SourceUrl}";
    /// <summary>The small picture, once it is saved locally.</summary>
    [ObservableProperty] private string? _preview;
    [ObservableProperty] private bool _isDownloaded;
    [ObservableProperty] private bool _isBusy;
}

/// <summary>"Download more" in the wallpaper settings. Nothing is loaded before the user asks for the list.</summary>
/// <param name="use">Sets a file as the wallpaper.</param>
/// <param name="removed">A file is gone: the list of recent wallpapers may have shown it.</param>
/// <param name="keep">The files that must stay: the wallpaper, and those of the slideshow.</param>
public sealed partial class WallpaperStoreViewModel(WallpaperCatalogClient client, Action<string> use, Func<IReadOnlySet<string>> keep, Action<string, ToastType> tell, Action? removed = null, long maxBytes = WallpaperCatalog.MaxCacheBytes) : ObservableObject
{
    private readonly SemaphoreSlim _previews = new(4);
    private CancellationTokenSource _open = new();
    private List<WallpaperStoreRow> _all = [];
    private WallpaperManifest? _list;
    private bool _savedRead;

    public IReadOnlyList<WallpaperStoreRow> Rows => Filter switch
    {
        "All" => _all,
        "dark" => _all.Where(r => r.Image.Theme is "dark" or "oled").ToList(), // black pictures are dark ones too
        _ => _all.Where(r => r.Image.Theme == Filter).ToList()
    };
    /// <summary>"All", "dark", "bright" or "oled".</summary>
    [ObservableProperty] private string _filter = "All";
    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private string? _status;
    public bool IsOpen => _all.Count > 0;
    /// <summary>The list entry of a downloaded file, for its title and artist.</summary>
    public WallpaperImage? Of(string path)
    {
        if (!_savedRead) (_list, _savedRead) = (_list ?? client.Saved(), true);
        return _list?.Images.FirstOrDefault(i => string.Equals(client.FileOf(i), path, StringComparison.OrdinalIgnoreCase));
    }
    /// <summary>Stops everything that is running: the user left the page.</summary>
    public void Close()
    {
        _open.Cancel();
        _open = new();
    }

    [RelayCommand]
    private async Task Show()
    {
        var ct = _open.Token;
        IsLoading = true;
        Status = null;
        try
        {
            if (await client.LoadAsync(ct) is not { Images.Count: > 0 } list) { Status = LocalizationService.Instance["Wallpaper_Offline"]; return; }
            _list = list;
            _all = list.Images.Select(i => new WallpaperStoreRow(i) { IsDownloaded = File.Exists(client.FileOf(i)) }).ToList();
            OnPropertyChanged(nameof(Rows));
            OnPropertyChanged(nameof(IsOpen));
            IsLoading = false;
            await Task.WhenAll(_all.Select(row => LoadPreviewAsync(row, ct)));
        }
        catch (OperationCanceledException)
        {
            _all = []; // small pictures are missing: "Show" comes back and loads the rest
            OnPropertyChanged(nameof(Rows));
            OnPropertyChanged(nameof(IsOpen));
        }
        finally { IsLoading = false; }
    }

    private async Task LoadPreviewAsync(WallpaperStoreRow row, CancellationToken ct)
    {
        await _previews.WaitAsync(ct);
        try { row.Preview = await client.PreviewAsync(row.Image, ct); }
        finally { _previews.Release(); }
    }

    [RelayCommand] private void SetFilter(string filter) => Filter = filter;
    partial void OnFilterChanged(string value) => OnPropertyChanged(nameof(Rows));

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task Get(WallpaperStoreRow row)
    {
        if (row.IsBusy) return;
        var ct = _open.Token;
        row.IsBusy = true;
        try
        {
            var file = await client.GetAsync(row.Image, ct);
            ct.ThrowIfCancellationRequested();
            File.SetLastWriteTimeUtc(file, DateTime.UtcNow); // the limit removes the one that was set longest ago
            use(file);
            client.Prune(maxBytes, keep());
            foreach (var r in _all) r.IsDownloaded = File.Exists(client.FileOf(r.Image));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (Exception ex)
        {
            Log.Warning("[Wallpaper] Download failed: {Error}", ex.GetType().Name);
            tell(LocalizationService.Instance["Wallpaper_Failed"], ToastType.Warning);
        }
        finally { row.IsBusy = false; }
    }

    // Not through the recycle bin: it can be downloaded again.
    [RelayCommand]
    private void Remove(WallpaperStoreRow row)
    {
        var file = client.FileOf(row.Image);
        if (keep().Contains(file)) { tell(LocalizationService.Instance["Wallpaper_InUse"], ToastType.Info); return; }
        try { File.Delete(file); ThumbSidecar.DeleteFor(file); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log.Warning("[Wallpaper] Could not remove a download: {Error}", ex.GetType().Name); }
        row.IsDownloaded = File.Exists(file);
        removed?.Invoke();
    }
}
