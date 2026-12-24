using Avalonia;
using Avalonia.Controls;
using NullWave.Helpers;

namespace NullWave.Tests;

public class ScreenFitTests
{
    [Theory]
    [InlineData(1920, 1032, 1.0, 1280, 780)]   // Full HD: keeps its size
    [InlineData(1920, 1008, 1.5, 1264, 625)]   // the same screen at 150 percent
    [InlineData(1366, 720, 1.0, 1280, 673)]
    [InlineData(1400, 700, 1.25, 1104, 513)]   // less room than the smallest size of the window
    public void The_whole_window_with_its_title_bar_is_on_the_screen(int width, int height, double scale, double w, double h)
    {
        var area = new PixelRect(100, 40, width, height); // a second screen, the taskbar at the top
        var (size, at) = ScreenFit.Place(area, scale, new Size(1280, 780), new Size(1280, 811));
        Assert.Equal(new Size(w, h), size);
        Assert.InRange(at.X, area.X, area.Right);
        Assert.InRange(at.Y, area.Y, area.Bottom);
        Assert.True(at.Y + (size.Height + 31) * scale <= area.Bottom);
        Assert.True(at.X + size.Width * scale <= area.Right);
    }

    [Fact]
    public Task A_window_whose_smallest_size_is_too_big_still_fits() => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        var window = new Window { Width = 9000, Height = 8000, MinWidth = 9000, MinHeight = 8000 };
        window.Show();
        var area = window.Screens.ScreenFromWindow(window)!.WorkingArea;
        ScreenFit.Apply(window, onlyWhenTooBig: true);
        Assert.InRange(window.MinWidth, 1, area.Width / window.RenderScaling);
        Assert.InRange(window.MinHeight, 1, area.Height / window.RenderScaling);
        Assert.Equal(window.MinWidth, window.Width);
        window.Close();
        return true;
    }, default);
}
