using System;
using System.Linq;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")] // shares the toast list and the language with other tests
public class ImportTallyTests
{
    [Fact]
    public async System.Threading.Tasks.Task Zero_counts_are_left_out_and_only_missing_songs_offer_the_copy_button()
    {
        await SettingsViewBindingTests.Session.Dispatch(() => LocalizationService.Instance.SetLanguage("en-US"), System.Threading.CancellationToken.None);
        ToastService.Instance.IsTypeEnabled = _ => true;
        ToastService.Instance.ActiveToasts.Clear();

        Assert.Equal("New: 3 · Missing: 2", ImportTally.Counts(3, 0, 2));
        Assert.Equal("New: 0", ImportTally.Counts(0, 0, 0));

        ImportTally.Show("Mix", 1, 1, []);
        Assert.False(ToastService.Instance.ActiveToasts.Single().ShowActionButton);

        ImportTally.Show("Mix", 1, 0, ["A - One"]);
        var toast = ToastService.Instance.ActiveToasts.Single(); // the same message is updated
        Assert.True(toast.ShowActionButton);
        Assert.Equal("Imported \"Mix\". New: 1 · Missing: 1", toast.Message);
        ToastService.Instance.ActiveToasts.Clear();
    }

    [Theory]
    [InlineData("A", "One", "x", "A - One")]
    [InlineData(null, "One", "x", "One")]
    [InlineData("A", " ", "C:/x.mp3", "C:/x.mp3")]
    [InlineData(null, null, null, "")]
    public void A_line_names_the_song_or_else_its_address(string? artist, string? title, string? address, string expected) =>
        Assert.Equal(expected, ImportTally.Line(artist, title, address));
}
