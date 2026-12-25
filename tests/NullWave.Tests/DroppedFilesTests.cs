using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using NullWave.Views;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")]
public sealed class DroppedFilesTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)] // the sidebar marks every drop as handled
    public Task Files_from_another_program_can_be_dropped_anywhere(bool childHandlesDrops) => SettingsViewBindingTests.Session.Dispatch(async () =>
    {
        var child = new Border { Background = Brushes.Red };
        if (childHandlesDrops) DragDrop.AddDropHandler(child, (_, e) => e.Handled = true);
        var root = new Panel { Children = { child } };
        DragDrop.SetAllowDrop(root, true);
        string[]? got = null;
        MainWindow.AcceptDroppedFiles(root, paths => got = paths);
        var window = new Window { Width = 200, Height = 200, Content = root };
        window.Show();
        var song = Path.Combine(Path.GetTempPath(), "nw-drop-" + Guid.NewGuid().ToString("N") + ".mp3");
        File.WriteAllText(song, "x");
        try
        {
            var data = new DataTransfer();
            data.Add(DataTransferItem.CreateFile(await window.StorageProvider.TryGetFileFromPathAsync(song)));
            foreach (var step in new[] { RawDragEventType.DragEnter, RawDragEventType.DragOver, RawDragEventType.Drop })
                window.DragDrop(new Point(100, 100), step, data, DragDropEffects.Copy);
            Assert.Equal(song, Assert.Single(got!));
        }
        finally { window.Close(); File.Delete(song); }
        return true;
    }, CancellationToken.None);

    [Fact]
    public Task Moving_something_inside_the_app_is_not_an_import() => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        var root = new Panel { Background = Brushes.Red };
        DragDrop.SetAllowDrop(root, true);
        var called = false;
        MainWindow.AcceptDroppedFiles(root, _ => called = true);
        var window = new Window { Width = 200, Height = 200, Content = root };
        window.Show();
        var data = new DataTransfer();
        data.Add(DataTransferItem.Create(DataFormat.Text, "a track id"));
        foreach (var step in new[] { RawDragEventType.DragEnter, RawDragEventType.Drop })
            window.DragDrop(new Point(100, 100), step, data, DragDropEffects.Move);
        Assert.False(called);
        window.Close();
    }, CancellationToken.None);
}
