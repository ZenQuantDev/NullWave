using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Data;
using NullWave.Helpers.Localization;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")]
public sealed class LanguageSwitchTests
{
    [Fact]
    public Task Text_from_xaml_follows_a_language_change() => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        var text = new TextBlock();
        text.Bind(TextBlock.TextProperty, (BindingBase)new LocExtension("Settings_Nav_General").ProvideValue(null!));
        var window = new Window { Content = text };
        window.Show();
        try
        {
            LocalizationService.Instance.SetLanguage("en-US");
            Assert.Equal("General", text.Text);
            LocalizationService.Instance.SetLanguage("ru-RU");
            Assert.Equal("Общие", text.Text);
        }
        finally
        {
            LocalizationService.Instance.SetLanguage("en-US");
            window.Close();
        }
    }, CancellationToken.None);

    // The value (a sort field) does not change with the language, so the text needs a second reason to be made again.
    [Fact]
    public Task Sort_names_follow_a_language_change() => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        var text = new TextBlock { DataContext = SortField.Title };
        text.Bind(TextBlock.TextProperty, new MultiBinding
        {
            Converter = new NullWave.Helpers.Converters.SortFieldDisplayConverter(),
            Bindings = { new Binding(), new Binding("Version") { Source = LocalizationService.Instance } },
        });
        var window = new Window { Content = text };
        window.Show();
        try
        {
            LocalizationService.Instance.SetLanguage("en-US");
            var english = text.Text;
            LocalizationService.Instance.SetLanguage("ru-RU");
            Assert.Equal(LocalizationService.Instance["Sort_Title"], text.Text);
            Assert.NotEqual(english, text.Text);
        }
        finally
        {
            LocalizationService.Instance.SetLanguage("en-US");
            window.Close();
        }
    }, CancellationToken.None);
}
