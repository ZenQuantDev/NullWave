using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Headless;
using Avalonia.Threading;
using NullWave.Helpers.Logging;
using NullWave.Models;
using NullWave.ViewModels.Dialogs;
using NullWave.Views.Dialogs;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Xunit;

namespace NullWave.Tests;

public class DuplicateResolverDialogViewTests
{
    // The headless session runs the UI on its own thread; the test has to wait for it.
#pragma warning disable xUnit1031
    [Fact]
    public void The_dialog_renders_its_groups_without_binding_errors()
        => Assert.Empty(SettingsViewBindingTests.Session.Dispatch(() =>
        {
            var events = new List<LogEvent>();
            var previous = Avalonia.Logging.Logger.Sink;
            Avalonia.Logging.Logger.Sink = new AvaloniaBindingLogSink(new LoggerConfiguration().WriteTo.Sink(new ListSink(events)).CreateLogger());
            try
            {
                var a = new Track { Title = "Song", Artist = "Artist", Duration = TimeSpan.FromSeconds(100) };
                var b = new Track { Title = "Song", Artist = "Artist", Duration = TimeSpan.FromSeconds(101), PlayCount = 3 };
                var vm = new DuplicateResolverViewModel(null!, new[] { (IReadOnlyList<Track>)new[] { a, b } });
                var dialog = new DuplicateResolverDialog { DataContext = vm };
                dialog.Show();
                Dispatcher.UIThread.RunJobs();
                dialog.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
                dialog.Close();
                return events.Select(e => e.RenderMessage()).ToList();
            }
            finally { Avalonia.Logging.Logger.Sink = previous; }
        }, default).GetAwaiter().GetResult());
#pragma warning restore xUnit1031

    private sealed class ListSink(List<LogEvent> events) : ILogEventSink
    {
        public void Emit(LogEvent logEvent) => events.Add(logEvent);
    }
}
