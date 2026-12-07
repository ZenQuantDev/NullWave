using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using NullWave.Views.Dialogs;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")] // the headless app session is shared and must not run beside tests that expect no app
public sealed class MixImportDialogTests
{
    [Fact]
    public Task Picker_offers_the_counts_defaults_to_50_and_warns_only_for_all() => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        var dialog = new MixImportDialog(offerSingleSong: true);
        dialog.Show();
        Dispatcher.UIThread.RunJobs();
        var chips = dialog.FindControl<WrapPanel>("Counts")!.Children.OfType<Button>().ToList();
        var warning = dialog.FindControl<Border>("AllWarning")!;

        Assert.Equal(new object?[] { 25, 50, 100, 200, MixImport.All }, chips.Select(c => c.Tag));
        Assert.Equal(50, Assert.Single(chips, c => c.Classes.Contains("active")).Tag);
        Assert.False(warning.IsVisible);

        chips[^1].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.True(warning.IsVisible);
        Assert.Equal(MixImport.All, Assert.Single(chips, c => c.Classes.Contains("active")).Tag);
        dialog.Close();
    }, CancellationToken.None);
}
