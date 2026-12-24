using System;
using System.IO;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using NullWave.Services.Security;
using NullWave.ViewModels;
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
