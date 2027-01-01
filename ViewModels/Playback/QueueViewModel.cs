using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows.Input;
using Avalonia.Threading;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using NullWave.ViewModels.Base;

namespace NullWave.ViewModels;

public class QueueViewModel : ViewModelBase
{
    private readonly LibraryService _library;
    private bool _isOpen;
    private int _refreshPending;

    public bool IsOpen
    {
        get => _isOpen;
        set
        {
            _isOpen = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(PanelWidth));
            OnPropertyChanged(nameof(PanelOpacity));
        }
    }

    public double PanelWidth => _isOpen ? 320 : 0;
    public double PanelOpacity => _isOpen ? 1.0 : 0.0;
    public bool HasTracks => Tracks.Count > 0;

    public BulkObservableCollection<QueueEntry> Tracks { get; } = new();

    public ICommand CloseCommand { get; }
    public ICommand ClearQueueCommand { get; }
    public ICommand RemoveFromQueueCommand { get; }
    public ICommand MoveUpCommand { get; }
    public ICommand MoveDownCommand { get; }
    public ICommand PlayNowCommand { get; }

    /// <summary>Plays the track; true when it became the current one (not while it is still downloading).</summary>
    public Func<Track, bool>? PlayTrackRequested { get; set; }
    public event Action<Track>? TrackDetailRequested;

    public void OpenTrackDetail(Track track) => TrackDetailRequested?.Invoke(track);

    public QueueViewModel(LibraryService library)
    {
        _library = library;
        _library.QueueChanged += (_, _) => ScheduleRefresh();
        Refresh();

        CloseCommand = new RelayCommand(() => IsOpen = false);
        ClearQueueCommand = new RelayCommand(() =>
        {
            var snapshot = _library.GetQueue().ToList();
            if (snapshot.Count == 0) return;
            _library.ClearQueue();
            ToastService.Instance.Show(
                message: string.Format(LocalizationService.Instance["Toast_Queue_Cleared"], snapshot.Count),
                type: ToastType.Warning,
                durationMs: 6000,
                actionText: LocalizationService.Instance["Common_Undo"],
                actionCallback: () => _library.RestoreQueue(snapshot),
                scope: "queue-clear");
        });

        RemoveFromQueueCommand = new RelayCommand<QueueEntry>(e =>
        {
            if (e != null) _library.RemoveFromQueue(e);
        });

        MoveUpCommand = new RelayCommand<QueueEntry>(e => Move(e, -1));
        MoveDownCommand = new RelayCommand<QueueEntry>(e => Move(e, 1));
        PlayNowCommand = new RelayCommand<QueueEntry>(e =>
        {
            // The entry leaves the queue once its song is the current one, so it does not play a second time.
            if (e != null && PlayTrackRequested?.Invoke(e.Track) == true) _library.RemoveFromQueue(e, byHand: false);
        });
    }

    private void ScheduleRefresh()
    {
        if (Interlocked.Exchange(ref _refreshPending, 1) == 1) return;
        Dispatcher.UIThread.Post(() => { Volatile.Write(ref _refreshPending, 0); Refresh(); }, DispatcherPriority.Background);
    }

    // By reference: the same song can be queued twice.
    public void MoveTrackTo(QueueEntry entry, int newIndex)
    {
        var current = _library.GetQueue().ToList();
        var oldIndex = current.FindIndex(e => ReferenceEquals(e, entry));
        if (oldIndex < 0 || newIndex < 0 || newIndex >= current.Count || oldIndex == newIndex) return;
        _library.MoveQueueItem(oldIndex, newIndex);
    }

    private void Refresh()
    {
        Tracks.ReplaceAll(_library.GetQueue());
        OnPropertyChanged(nameof(HasTracks));
    }

    private void Move(QueueEntry? entry, int delta)
    {
        if (entry == null) return;
        var current = _library.GetQueue().ToList();
        var index = current.FindIndex(e => ReferenceEquals(e, entry));
        if (index < 0) return;
        _library.MoveQueueItem(index, index + delta);
    }
}