using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Threading;
using NullWave.Models;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")]
public sealed class BackgroundTrackUpdateTests
{
    // Maintenance tasks change tracks on a worker thread while rows are bound to them.
    [Fact]
    public Task A_bound_row_takes_changes_made_off_the_ui_thread() => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        var track = new Track { Title = "Before" };
        var text = new TextBlock { DataContext = track };
        text.Bind(TextBlock.TextProperty, new Binding(nameof(Track.PlayCount)));
        var window = new Window { Content = text };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        System.Exception? error = null;
        var worker = new Thread(() => { try { track.PlayCount = 5; } catch (System.Exception ex) { error = ex; } });
        worker.Start();
        worker.Join();
        Dispatcher.UIThread.RunJobs();

        Assert.Null(error);
        Assert.Equal("5", text.Text);
        window.Close();
    }, CancellationToken.None);
}
