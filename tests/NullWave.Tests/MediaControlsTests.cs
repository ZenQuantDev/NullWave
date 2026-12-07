using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using CommunityToolkit.Mvvm.Input;
using NullWave.Models;
using NullWave.Services;
using Tmds.DBus.Protocol;
using Xunit;

namespace NullWave.Tests;

public class MediaControlsTests
{
    private static readonly Guid Id = Guid.Parse("0f8fad5b-d9cb-469f-a165-70867728950e");

    private static Track Song(MediaType type = MediaType.Music) => new()
    {
        Id = Id, Title = "Song", Artist = "Band", Album = "Record", Duration = TimeSpan.FromMinutes(4), MediaType = type,
    };

    [Fact]
    public void Snapshot_maps_track_state_and_position()
    {
        var s = MediaControlsMap.Snapshot(Song(), PlaybackState.Playing, 0.5f, null, null, "/covers/a.jpg");
        Assert.Equal(Id, s.TrackId);
        Assert.Equal(("Song", "Band", "Record"), (s.Title, s.Artist, s.Album));
        Assert.Equal(TimeSpan.FromMinutes(2), s.Position);
        Assert.True(s.CanSeek);
        Assert.Equal(3, MediaControlsMap.SmtcStatus(s)); // Playing
        Assert.Equal(4, MediaControlsMap.SmtcStatus(s with { State = PlaybackState.Paused }));
        Assert.Equal(2, MediaControlsMap.SmtcStatus(s with { State = PlaybackState.Stopped }));
    }

    [Fact]
    public void Snapshot_without_track_is_empty_and_closed()
    {
        var s = MediaControlsMap.Snapshot(null, PlaybackState.Stopped, 0, null, null, null);
        Assert.False(s.HasTrack);
        Assert.Equal(0, MediaControlsMap.SmtcStatus(s)); // Closed
    }

    [Fact]
    public void Radio_shows_now_playing_and_cannot_seek()
    {
        var radio = Song(MediaType.Radio);
        radio.Duration = TimeSpan.Zero;
        var s = MediaControlsMap.Snapshot(radio, PlaybackState.Playing, 0.3f, "On Air", "DJ", null);
        Assert.Equal(("On Air", "DJ", "Song"), (s.Title, s.Artist, s.Album));
        Assert.False(s.CanSeek);
        Assert.Equal(TimeSpan.Zero, s.Position);
    }

    [Theory]
    [InlineData(MediaButton.Play, false, "pp")]
    [InlineData(MediaButton.Play, true, null)]
    [InlineData(MediaButton.Pause, true, "pp")]
    [InlineData(MediaButton.Pause, false, null)]
    [InlineData(MediaButton.PlayPause, true, "pp")]
    [InlineData(MediaButton.Stop, true, "stop")]
    [InlineData(MediaButton.Next, false, "next")]
    [InlineData(MediaButton.Previous, false, "prev")]
    public void Button_runs_the_matching_player_command(MediaButton button, bool playing, string? expected)
    {
        RelayCommand pp = new(() => { }), stop = new(() => { }), next = new(() => { }), prev = new(() => { });
        var picked = MediaControlsMap.CommandFor(button, playing, pp, stop, next, prev);
        var name = picked == null ? null : picked == pp ? "pp" : picked == stop ? "stop" : picked == next ? "next" : "prev";
        Assert.Equal(expected, name);
    }

    [Theory]
    [InlineData(0, MediaButton.Play)]
    [InlineData(1, MediaButton.Pause)]
    [InlineData(2, MediaButton.Stop)]
    [InlineData(6, MediaButton.Next)]
    [InlineData(7, MediaButton.Previous)]
    [InlineData(3, null)] // Record
    public void Smtc_buttons_map(int smtcButton, MediaButton? expected) => Assert.Equal(expected, MediaControlsMap.FromSmtcButton(smtcButton));

    [Theory]
    [InlineData("PlayPause", MediaButton.PlayPause)]
    [InlineData("Next", MediaButton.Next)]
    [InlineData("Previous", MediaButton.Previous)]
    [InlineData("Stop", MediaButton.Stop)]
    [InlineData("Seek", null)]
    public void Mpris_methods_map(string member, MediaButton? expected) => Assert.Equal(expected, MediaControlsMap.FromMprisMethod(member));

    [Fact]
    public void Mpris_status_strings() =>
        Assert.Equal(new[] { "Playing", "Paused", "Stopped" },
            new[] { PlaybackState.Playing, PlaybackState.Paused, PlaybackState.Stopped }.Select(MediaControlsMap.MprisStatus));

    [Fact]
    public void Mpris_metadata_has_trackid_length_in_microseconds_and_file_art_url()
    {
        var art = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "cover art.jpg");
        var s = MediaControlsMap.Snapshot(Song(), PlaybackState.Paused, 0, null, null, art);
        var m = MediaControlsMap.MprisMetadata(s);
        Assert.Equal("/org/nullwave/track/0f8fad5bd9cb469fa16570867728950e", m["mpris:trackid"].GetObjectPathAsString());
        Assert.Equal(240_000_000L, m["mpris:length"].GetInt64());
        Assert.Equal("Song", m["xesam:title"].GetString());
        Assert.Equal(new[] { "Band" }, m["xesam:artist"].GetArray<string>());
        Assert.Equal("Record", m["xesam:album"].GetString());
        var url = m["mpris:artUrl"].GetString();
        Assert.StartsWith("file://", url);
        Assert.Contains("cover%20art.jpg", url);
    }

    [Fact]
    public void Mpris_metadata_without_track_is_only_the_no_track_id()
    {
        var m = MediaControlsMap.MprisMetadata(MediaSnapshot.Empty);
        Assert.Single(m);
        Assert.Equal("/org/mpris/MediaPlayer2/TrackList/NoTrack", m["mpris:trackid"].GetObjectPathAsString());
    }

    [Fact]
    public void Mpris_player_properties_are_typed_for_the_spec()
    {
        var p = MprisMediaControls.PlayerProperties(MediaControlsMap.Snapshot(Song(), PlaybackState.Playing, 0.25f, null, null, null));
        Assert.Equal("Playing", p["PlaybackStatus"].GetString());
        Assert.Equal(60_000_000L, p["Position"].GetInt64());
        Assert.Equal(VariantValueType.Dictionary, p["Metadata"].Type); // a{sv}
        Assert.Equal(VariantValueType.Variant, p["Metadata"].ValueType);
        Assert.True(p["CanSeek"].GetBool());
        Assert.True(p["CanGoNext"].GetBool());
        Assert.Equal("NullWave", MprisMediaControls.RootProperties()["Identity"].GetString());
    }

    [Fact]
    public void Mpris_volume_is_the_players_volume_even_with_nothing_loaded()
    {
        var p = MprisMediaControls.PlayerProperties(MediaControlsMap.Snapshot(null, PlaybackState.Stopped, 0, null, null, null, 0.4f));
        Assert.Equal(0.4, p["Volume"].GetDouble(), 3);
    }

    [Fact]
    public void Microseconds_round_trip() =>
        Assert.Equal(TimeSpan.FromSeconds(1.5), MediaControlsMap.FromMicroseconds(MediaControlsMap.Microseconds(TimeSpan.FromSeconds(1.5))));

    [Theory]
    [InlineData(10, 11, 1, true, false)]  // normal playback
    [InlineData(10, 60, 1, true, true)]   // seek forward
    [InlineData(10, 10, 5, false, false)] // paused
    [InlineData(10, 0, 1, false, true)]   // seek back while paused
    public void Jump_detection(double before, double after, double elapsed, bool playing, bool jump) =>
        Assert.Equal(jump, MediaControlsMap.IsJump(TimeSpan.FromSeconds(before), TimeSpan.FromSeconds(after), TimeSpan.FromSeconds(elapsed), playing));

    /// <summary>The WinRT parameterised-interface IID algorithm (SHA-1 over a namespace GUID + type signature).</summary>
    private static Guid PinterfaceIid(string signature)
    {
        var ns = new Guid("11f47ad5-7b73-42c0-abae-878b1e16adee").ToByteArray();
        Array.Reverse(ns, 0, 4); Array.Reverse(ns, 4, 2); Array.Reverse(ns, 6, 2);
        var g = SHA1.HashData([.. ns, .. Encoding.UTF8.GetBytes(signature)])[..16];
        g[6] = (byte)((g[6] & 0x0F) | 0x50);
        g[8] = (byte)((g[8] & 0x3F) | 0x80);
        Array.Reverse(g, 0, 4); Array.Reverse(g, 4, 2); Array.Reverse(g, 6, 2);
        return new Guid(g);
    }

    [Fact]
    public void Smtc_event_handler_iids_match_the_pinterface_algorithm()
    {
        const string handler = "pinterface({9de1c534-6ae1-11e0-84e1-18a905bcc53f};rc(Windows.Media.SystemMediaTransportControls;{99fa3ff4-1742-42a6-902e-087d41f965ec});";
        Assert.Equal(new Guid("98b9acc1-4b56-532e-ac73-03d5291cca90"), PinterfaceIid("pinterface({913337e9-11a1-4345-a3a2-4e7f956e222d};string)")); // IVector<String>, known
#pragma warning disable CA1416 // reads static Guid fields only
        Assert.Equal(SmtcMediaControls.IID_ButtonPressedHandler,
            PinterfaceIid(handler + "rc(Windows.Media.SystemMediaTransportControlsButtonPressedEventArgs;{b7f47116-a56f-4dc8-9e11-92031f4a87c2}))"));
        Assert.Equal(SmtcMediaControls.IID_PositionRequestedHandler,
            PinterfaceIid(handler + "rc(Windows.Media.PlaybackPositionChangeRequestedEventArgs;{b4493f88-eb28-4961-9c14-335e44f3e125}))"));
#pragma warning restore CA1416
    }

    [Fact]
    public void A_failing_backend_does_not_throw_and_leaves_media_controls_off()
    {
        using var service = new MediaControlsService(_ => throw new InvalidOperationException("boom"));
        Assert.False(service.IsActive);
    }

    [Fact]
    public void Platform_backend_without_a_window_fails_quietly()
    {
        // Windows: SMTC needs a real HWND; elsewhere: no backend at all. Either way construction must not throw.
        using var service = new MediaControlsService(cb => OperatingSystem.IsWindows() ? SmtcMediaControls.Create(0, cb) : null);
        Assert.False(service.IsActive);
    }
}
