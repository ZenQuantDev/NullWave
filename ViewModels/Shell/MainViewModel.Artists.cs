using System;
using Avalonia.Threading;
using NullWave.Plugins.Contracts;
using NullWave.Services;
using NullWave.Services.Metadata;

namespace NullWave.ViewModels;

public partial class MainViewModel
{
    private ArtistWatchService? _artistWatch;

    /// <summary>Asks the window for the online search with a text; the action runs when something was added.</summary>
    public event Action<string, Action>? OnlineSearchRequested;

    private void WireArtistWatch()
    {
        if (_artistWatch == null) return;
        var watch = new ArtistWatchViewModel(_artistWatch, vm => DialogService.Instance.ShowDialogAsync<ArtistHit>(() => new Views.Dialogs.ArtistPickDialog(vm)),
            (query, added) => OnlineSearchRequested?.Invoke(query, added), (text, type) => ToastService.Instance.Show(text, type, scope: "Artists"), ThumbnailDownloader.FetchAsync);
        _artistWatch.Changed += () => Dispatcher.UIThread.Post(watch.Refresh);
        (Library.Watch, Artists.Watch) = (watch, watch);
        watch.Refresh();
        _artistWatch.Start();
    }
}
