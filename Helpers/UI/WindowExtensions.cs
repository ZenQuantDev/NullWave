using System;
using Avalonia.Controls;

namespace NullWave.Helpers;

public static class WindowExtensions
{
    /// <summary>Runs once, on the first opening. Opened itself comes again each time a hidden window is shown.</summary>
    public static void OnFirstOpened(this Window window, Action action)
    {
        void Handler(object? sender, EventArgs e)
        {
            window.Opened -= Handler;
            action();
        }
        window.Opened += Handler;
    }
}
