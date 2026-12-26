using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.Time.Testing;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public sealed class NativeToastQueueTests : IDisposable
{
    private sealed class Sink : INativeToastSink
    {
        public bool Accepts = true;
        public readonly List<(string Title, string Text)> Shown = [];
        public IEnumerable<string> Texts => Shown.Select(s => s.Text);
        public bool Show(string title, string text) { if (Accepts) Shown.Add((title, text)); return Accepts; }
    }

    private readonly Sink _sink = new();
    private readonly FakeTimeProvider _clock = new();
    private readonly List<string> _refused = [];
    private readonly NativeToastQueue _queue;

    public NativeToastQueueTests() =>
        _queue = new NativeToastQueue(_sink, _clock, (finished, failed) => $"{finished} finished, {failed} failed", (_, text) => _refused.Add(text));

    public void Dispose() => _queue.Dispose();

    private void Wait(double seconds) => _clock.Advance(TimeSpan.FromSeconds(seconds));

    [Fact]
    public void Many_results_become_two_messages()
    {
        for (var i = 0; i < 5; i++) Assert.True(_queue.Offer("Download", $"Song {i}"));
        Assert.Equal(["Song 0"], _sink.Texts);
        Wait(10);
        Assert.Equal(["Song 0", "4 finished, 0 failed"], _sink.Texts);
    }

    [Fact]
    public void A_single_late_message_keeps_its_own_text()
    {
        _queue.Offer("A", "one");
        _queue.Offer("B", "two");
        Wait(10);
        Assert.Equal([("A", "one"), ("B", "two")], _sink.Shown);
    }

    [Fact]
    public void After_a_collected_message_ten_new_seconds_begin()
    {
        _queue.Offer("A", "one");
        _queue.Offer("A", "two");
        Wait(10);
        _queue.Offer("A", "three");
        Wait(9.9);
        Assert.Equal(["one", "two"], _sink.Texts);
        Wait(0.1);
        Assert.Equal(["one", "two", "three"], _sink.Texts);
        Wait(10); // nothing came: the next one goes out at once again
        _queue.Offer("A", "four");
        Assert.Equal(["one", "two", "three", "four"], _sink.Texts);
    }

    [Fact]
    public void A_refused_message_is_told_to_the_caller()
    {
        _sink.Accepts = false;
        Assert.False(_queue.Offer("A", "one"));
        Assert.False(_queue.Offer("A", "two")); // a refused one starts no pause
        Assert.Empty(_refused);
    }

    [Fact]
    public void A_collected_message_that_is_refused_is_handed_back()
    {
        _queue.Offer("A", "one");
        _queue.Offer("A", "two");
        _sink.Accepts = false; // switched off in the system meanwhile
        Wait(10);
        Assert.Equal(["two"], _refused);
    }

    [Fact]
    public void Refused_messages_the_window_shows_already_are_not_shown_twice()
    {
        _queue.Offer("A", "one");
        _queue.Offer("A", "broken", failed: true, inWindow: true);
        _queue.Offer("A", "broken too", failed: true, inWindow: true);
        _sink.Accepts = false;
        Wait(10);
        Assert.Empty(_refused);
    }

    [Fact]
    public void Failures_are_counted_apart()
    {
        _queue.Offer("A", "first");
        for (var i = 0; i < 4; i++) _queue.Offer("A", "x");
        _queue.Offer("A", "y", failed: true);
        Wait(10);
        Assert.Equal(["first", "4 finished, 1 failed"], _sink.Texts);
    }

    [Fact]
    public void Closing_sends_what_is_waiting()
    {
        _queue.Offer("A", "one");
        _queue.Offer("A", "two");
        _queue.Dispose();
        Assert.Equal(["one", "two"], _sink.Texts);
        Assert.False(_queue.Offer("A", "three"));
        Wait(60);
        Assert.Equal(2, _sink.Shown.Count);
    }

    [Fact]
    public void Long_and_odd_text_is_made_fit()
    {
        _queue.Offer("bell\a", new string('x', 199) + "\U0001F600 tail");
        var (title, text) = Assert.Single(_sink.Shown);
        Assert.Equal("bell", title);
        Assert.Equal(new string('x', 199) + "…", text); // no half emoji
    }
}
