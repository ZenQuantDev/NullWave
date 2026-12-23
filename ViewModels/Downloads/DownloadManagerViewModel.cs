using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;

namespace NullWave.ViewModels;

public partial class DownloadManagerViewModel : ObservableObject
{
    private const int ShownFailures = 30;   // the rest is counted and retried, but a popup with 500 rows helps nobody
    private DownloadQueueStore? _queue;
    private bool _retrying;

    public ObservableCollection<DownloadJob> Jobs { get; } = new();
    public ObservableCollection<PlaylistImport> Playlists { get; } = new();

    /// <summary>The newest failed downloads. They stay here after a restart until they work or are cleared.</summary>
    [ObservableProperty] private IReadOnlyList<FailedDownload> _failures = [];
    [ObservableProperty] private string _failuresTitle = "";

    public bool HasFailures => Failures.Count > 0;
    // A failed job is listed under the failures, not among the running ones.
    public bool HasJobs => HasFailures || Playlists.Count > 0 || Jobs.Any(j => !j.IsFailed);

    public ICommand StopPlaylistCommand { get; }
    public ICommand RetryCommand { get; }
    public ICommand RetryAllCommand { get; }
    public ICommand ClearFailuresCommand { get; }
    public ICommand FindOtherCommand { get; }

    /// <summary>Downloads a failed track or playlist again; set by the shell.</summary>
    public Func<FailedDownload, Task>? Retry { get; set; }
    /// <summary>Look for the same song somewhere else.</summary>
    public event Action<FailedDownload>? FindOtherRequested;

    public DownloadManagerViewModel()
    {
        StopPlaylistCommand = new RelayCommand<PlaylistImport>(p => p?.Stop());
        RetryCommand = new RelayCommand<FailedDownload>(f => _ = RetryAsync(f));
        RetryAllCommand = new RelayCommand(() => _ = RetryAllAsync());
        ClearFailuresCommand = new RelayCommand(() => _queue?.ClearFailures());
        FindOtherCommand = new RelayCommand<FailedDownload>(f => { if (f != null) FindOtherRequested?.Invoke(f); });
    }

    /// <summary>Connects the list on screen to the running downloads and the saved failures.</summary>
    public void AttachService(DownloadService service, DownloadQueueStore? queue = null)
    {
        Jobs.Clear();
        foreach (var j in service.ActiveJobs) Add(j);
        service.ActiveJobs.CollectionChanged += (_, e) =>
        {
            // Downloads run on background threads; the list on screen may only change on the UI thread.
            if (Dispatcher.UIThread.CheckAccess()) ApplyChange(e);
            else Dispatcher.UIThread.Post(() => ApplyChange(e));
        };
        service.ActivePlaylists.CollectionChanged += (_, e) =>
        {
            if (Dispatcher.UIThread.CheckAccess()) ApplyPlaylists(e);
            else Dispatcher.UIThread.Post(() => ApplyPlaylists(e));
        };

        _queue = queue;
        if (queue == null) return;
        queue.FailuresChanged += () => Dispatcher.UIThread.Post(ShowFailures);
        LocalizationService.Instance.PropertyChanged += (_, e) => { if (e.PropertyName is "Item[]") ShowFailures(); }; // the title is made text
        ShowFailures();
    }

    /// <summary>Removes one failed download from the list.</summary>
    public void Dismiss(FailedDownload failed) => _queue?.RemoveFailure(failed.Url);

    private void ApplyChange(System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems != null) foreach (DownloadJob j in e.NewItems) Add(j);
        if (e.OldItems != null) foreach (DownloadJob j in e.OldItems) { j.PropertyChanged -= OnJobChanged; Jobs.Remove(j); }
        OnPropertyChanged(nameof(HasJobs));
    }

    private void ApplyPlaylists(System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems != null) foreach (PlaylistImport p in e.NewItems) Playlists.Add(p);
        if (e.OldItems != null) foreach (PlaylistImport p in e.OldItems) Playlists.Remove(p);
        OnPropertyChanged(nameof(HasJobs));
    }

    private void Add(DownloadJob job)
    {
        job.PropertyChanged += OnJobChanged;
        Jobs.Add(job);
    }

    private void OnJobChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DownloadJob.IsFailed)) OnPropertyChanged(nameof(HasJobs));
    }

    private void ShowFailures()
    {
        var all = _queue!.Failures;
        Failures = all.Take(ShownFailures).ToList();
        FailuresTitle = string.Format(LocalizationService.Instance["DownloadManager_Failed"], all.Count);
        OnPropertyChanged(nameof(HasFailures));
        OnPropertyChanged(nameof(HasJobs));
    }

    private Task RetryAsync(FailedDownload? failed) => failed != null && Retry != null ? Retry(failed) : Task.CompletedTask;

    /// <summary>One after another, oldest first: a hundred at once would look like an attack to the site.</summary>
    private async Task RetryAllAsync()
    {
        if (_retrying || _queue == null) return;
        _retrying = true;
        try
        {
            foreach (var failed in _queue.Failures.Reverse())
                if (_queue.Failures.Any(f => f.Url == failed.Url)) // not cleared or solved in the meantime
                    await RetryAsync(failed);
        }
        finally { _retrying = false; }
    }
}
