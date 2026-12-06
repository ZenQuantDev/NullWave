using System;
using System.Linq;
using System.Threading.Tasks;
using NullWave.Models;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")]
public sealed class QueueRemoveTests : IDisposable
{
    private readonly DatabaseService _db = new();
    private readonly LibraryService _library;

    public QueueRemoveTests() => _library = new LibraryService(_db, null, null, startBackgroundWork: false);

    public void Dispose()
    {
        _library.Dispose();
        foreach (var track in _db.LoadAll()) _db.Delete(track.Id);
        _db.Dispose();
    }

    [Fact]
    public void Removes_the_selected_copy_when_a_track_is_queued_twice()
    {
        var track = new Track { Title = "A" };
        var first = new QueueEntry(track, IsManual: false);
        var second = new QueueEntry(track, IsManual: false); // record-equal to first
        _library.RestoreQueue(new[] { first, second });

        _library.RemoveFromQueue(second);

        var queue = _library.GetQueue();
        Assert.Single(queue);
        Assert.Same(first, queue[0]);
    }

    [Fact]
    public async Task Removing_tracks_in_the_background_while_the_ui_uses_the_queue_does_not_throw()
    {
        var tracks = Enumerable.Range(0, 300)
            .Select(i => new Track { Title = $"T{i}", Artist = "A", Url = $"https://example.com/{Guid.NewGuid():N}" })
            .ToList();
        foreach (var t in tracks) Assert.True(_library.Add(t));
        _library.RestoreQueue(tracks.Select(t => new QueueEntry(t, IsManual: false)));

        // Background: bulk remove (like LibraryViewModel.BulkRemove). Foreground: playback and queue UI.
        var remover = Task.Run(() => { foreach (var t in tracks) _library.Remove(t.Id); });
        while (!remover.IsCompleted)
        {
            _ = _library.GetQueue().Count;
            _library.MoveQueueItem(0, 1);
            _library.DequeueNext();
            _library.FillQueue(tracks.Take(5));
        }

        await remover; // rethrows "Collection was modified" if the queue is not locked
        Assert.DoesNotContain(_library.GetAll(), t => tracks.Contains(t));
    }
}
