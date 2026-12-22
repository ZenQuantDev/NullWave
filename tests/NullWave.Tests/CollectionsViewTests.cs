using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using NullWave.Services;
using NullWave.ViewModels;
using NullWave.Views.Controls;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")]
public class CollectionsViewTests
{
    [Fact]
    public Task A_row_holds_only_the_cards_that_fit_at_every_density() =>
        SettingsViewBindingTests.Session.Dispatch(() =>
        {
            var vm = new CollectionsViewModel(false, null!, (_, _) => { });
            vm.Cards.ReplaceAll(Enumerable.Range(1, 30).Select(i =>
                new CollectionCard(new TrackCollection($"a{i}", $"A{i}", "", null, 1), $"A{i}", "", new CornerRadius(8))).ToList());
            var view = new CollectionsView { DataContext = vm };
            var window = new Window { Width = 1040, Height = 600, Content = view };
            window.Show();
            foreach (var width in new[] { 140.0, 156, 176, 204 })
            {
                window.Resources["CollectionCardWidth"] = width;
                Dispatcher.UIThread.RunJobs();
                var row = ((System.Collections.IEnumerable)view.FindControl<ItemsControl>("CardRows")!.ItemsSource!).Cast<CollectionRow>().First();
                var used = row.Cards.Count * (width + 12) + 20;
                Assert.True(used <= view.Bounds.Width, $"{row.Cards.Count} cards of {width} do not fit {view.Bounds.Width}");
                Assert.True(used + width + 12 > view.Bounds.Width, "one more card would fit");
            }
            window.Close();
        }, CancellationToken.None);
}
