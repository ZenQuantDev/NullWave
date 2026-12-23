using System;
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

    [Theory]
    [InlineData("ru-RU", 1, "трек")]
    [InlineData("ru-RU", 4, "трека")]
    [InlineData("ru-RU", 12, "треков")]
    [InlineData("ru-RU", "3 из 4", "треков")]
    [InlineData("ru-RU", "3 из 21", "трека")]
    [InlineData("en-US", 1, "track")]
    [InlineData("en-US", 4, "tracks")]
    [InlineData("en-US", "0 of 1", "tracks")]
    public void The_word_tracks_fits_the_count(string language, object count, string expected)
    {
        LocalizationService.Instance.SetLanguage(language);
        try { Assert.Equal(expected, NullWave.Helpers.Converters.TrackWordConverter.Instance.Convert(new[] { count, 0 }, typeof(string), null, System.Globalization.CultureInfo.InvariantCulture)); }
        finally { LocalizationService.Instance.SetLanguage("en-US"); }
    }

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

    [Theory]
    [InlineData("ru-RU", "05 дек. 2026", "декабря 2026")]
    [InlineData("en-US", "05 Dec 2026", "December 2026")]
    [InlineData("not a language", "05 Dec 2026", "December 2026")]
    public void Month_names_follow_the_app_language(string language, string day, string month)
    {
        var date = new DateTime(2026, 12, 5);
        string shownDay = "", shownMonth = "";
        try
        {
            LocalizationService.Instance.SetLanguage(language);
            // A new thread: a test thread may carry a culture of its own.
            var thread = new System.Threading.Thread(() =>
            {
                shownDay = date.ToString("dd MMM yyyy");
                shownMonth = LocalizationService.MonthAndYear(date);
            });
            using (System.Threading.ExecutionContext.SuppressFlow()) thread.Start();
            thread.Join();
        }
        finally { LocalizationService.Instance.SetLanguage("en-US"); }
        Assert.Equal((day, month), (shownDay, shownMonth));
    }

    // Avalonia sets a culture on the UI thread, so the default for new threads is not enough there.
    [Fact]
    public Task Month_names_follow_a_switch_on_a_thread_that_already_has_a_culture() => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        var before = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("en-US");
            LocalizationService.Instance.SetLanguage("ru-RU");
            Assert.Equal("декабря 2026", LocalizationService.MonthAndYear(new DateTime(2026, 12, 5)));
        }
        finally
        {
            LocalizationService.Instance.SetLanguage("en-US");
            System.Globalization.CultureInfo.CurrentCulture = before;
        }
    }, CancellationToken.None);

    [Fact]
    public void Stored_dates_are_shown_in_local_time()
    {
        var stored = new DateTime(2026, 12, 5, 23, 30, 0, DateTimeKind.Utc);
        var shown = NullWave.Helpers.Converters.LocalTimeConverter.Instance.Convert(stored, typeof(string), null, System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal(stored.ToLocalTime(), shown);
    }
}
