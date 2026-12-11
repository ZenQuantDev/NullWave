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
}
