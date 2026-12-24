using System;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using NullWave.Services.Security;
using NullWave.ViewModels;
using NullWave.Views.Dialogs;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")]
public sealed class ProfileAndDetailTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("nw-profile-").FullName;
    public void Dispose() { try { Directory.Delete(_dir, true); } catch (IOException) { } }

    private PreferencesService Prefs() => new(Path.Combine(_dir, "prefs.json"));
    private IdentityService Identity() => new(new KeyStoreService(Path.Combine(_dir, "keys.enc"), new byte[32], new AesGcmProtector(2, "os", new byte[32])));

    [Fact]
    public Task A_song_never_loses_its_title_in_the_details_panel() => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        using var prefs = Prefs();
        using var db = new DatabaseService(prefs);
        var library = new LibraryService(db, null, prefs, startBackgroundWork: false);
        var track = new Track { Title = "Clair de lune", Artist = "Debussy", MediaType = MediaType.Radio }; // radio: no artist lookup
        library.Add(track);
        var detail = new TrackDetailViewModel(library, null!, null!, prefs);
        detail.OpenFor(track);

        detail.EditTitle = "  ";
        detail.EditArtist = "Claude Debussy";
        detail.SaveCommand.Execute(null);

        Assert.Equal("Clair de lune", track.Title);
        Assert.Equal("Clair de lune", detail.EditTitle); // the box shows it again
        Assert.Equal("Claude Debussy", track.Artist);
    }, default);

    [Fact]
    public Task A_name_typed_just_before_quitting_is_saved() => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        using var prefs = Prefs();
        using var profile = new UserProfileViewModel(null, prefs, Identity());
        var name = "Late " + Guid.NewGuid().ToString("N");
        profile.Username = name;
        Assert.DoesNotContain(name, File.Exists(NullWavePaths.ProfilePath) ? File.ReadAllText(NullWavePaths.ProfilePath) : "");

        profile.SaveNow();

        Assert.Contains(name, File.ReadAllText(NullWavePaths.ProfilePath));
        Assert.False(profile.IsDirty);
    }, default);

    [Theory]
    [InlineData(true)]  // the keyboard moves to another button
    [InlineData(false)] // Alt+Tab to another window
    public Task Comparing_a_cover_ends_when_the_key_is_let_go_elsewhere(bool focus) => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        using var prefs = Prefs();
        using var db = new DatabaseService(prefs);
        var editor = new CoverEditorDialog(new Track { Title = "Song", Artist = "Artist" }, new LibraryService(db, null, prefs, startBackgroundWork: false));
        editor.Show();
        bool Comparing() => (bool)typeof(CoverEditorDialog).GetField("_comparing", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(editor)!;
        var compare = editor.FindControl<Button>("CompareButton")!;
        compare.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Space });
        Assert.True(Comparing());

        if (focus) compare.RaiseEvent(new FocusChangedEventArgs(InputElement.LostFocusEvent));
        else
        {
            var system = editor.PlatformImpl!;
            ((Action?)system.GetType().GetProperty("Deactivated")!.GetValue(system))!();
        }

        Assert.False(Comparing());
        editor.Close();
    }, default);

    [Fact]
    public Task The_share_picture_follows_the_name() => SettingsViewBindingTests.Session.Dispatch(() =>
    {
        using var prefs = Prefs();
        using var profile = new UserProfileViewModel(null, prefs, Identity());
        profile.EnsureShareAssets();
        var before = profile.ShareQrBitmap;
        Assert.NotNull(before);

        profile.Username = "Somebody else";
        profile.EnsureShareAssets(); // as "Save pass" does

        Assert.NotSame(before, profile.ShareQrBitmap);
    }, default);
}
