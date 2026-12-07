using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public class GamepadTests
{
    private readonly List<PadCommand> _out = new();
    private GamepadMapper Mapper() => new(_out.Add);

    [Theory]
    [InlineData(PadButton.South, PadNav.Activate, null)]
    [InlineData(PadButton.East, PadNav.Back, null)]
    [InlineData(PadButton.West, null, KeyAction.PlayPause)]
    [InlineData(PadButton.North, null, KeyAction.ToggleQueue)]
    [InlineData(PadButton.Back, null, KeyAction.Mute)]
    [InlineData(PadButton.Start, null, KeyAction.OpenSettings)]
    [InlineData(PadButton.LeftShoulder, PadNav.PreviousSection, null)]
    [InlineData(PadButton.RightShoulder, PadNav.NextSection, null)]
    [InlineData(PadButton.DpadUp, PadNav.Up, null)]
    [InlineData(PadButton.DpadDown, PadNav.Down, null)]
    [InlineData(PadButton.DpadLeft, PadNav.Left, null)]
    [InlineData(PadButton.DpadRight, PadNav.Right, null)]
    public void Default_button_mapping(PadButton button, PadNav? nav, KeyAction? action)
    {
        var mapper = Mapper();
        mapper.Button(button, true, 0);
        mapper.Button(button, false, 10);
        Assert.Equal(new PadCommand(nav, action), Assert.Single(_out));
    }

    [Fact]
    public void Every_button_has_a_mapping() =>
        Assert.Equal(Enum.GetValues<PadButton>(), GamepadMapper.Buttons.Keys.OrderBy(b => b));

    [Theory]
    [InlineData(PadAxis.LeftX, -1f, PadNav.Left, null)]
    [InlineData(PadAxis.LeftX, 1f, PadNav.Right, null)]
    [InlineData(PadAxis.LeftY, -1f, PadNav.Up, null)]
    [InlineData(PadAxis.LeftY, 1f, PadNav.Down, null)]
    [InlineData(PadAxis.RightX, -1f, null, KeyAction.SeekBack)]
    [InlineData(PadAxis.RightX, 1f, null, KeyAction.SeekForward)]
    [InlineData(PadAxis.RightY, -1f, null, KeyAction.VolumeUp)]
    [InlineData(PadAxis.RightY, 1f, null, KeyAction.VolumeDown)]
    [InlineData(PadAxis.LeftTrigger, 1f, null, KeyAction.PreviousTrack)]
    [InlineData(PadAxis.RightTrigger, 1f, null, KeyAction.NextTrack)]
    public void Default_axis_mapping(PadAxis axis, float value, PadNav? nav, KeyAction? action)
    {
        Mapper().Axis(axis, value, 0);
        Assert.Equal(new PadCommand(nav, action), Assert.Single(_out));
    }

    [Fact]
    public void Dead_zone_is_radial_and_rescaled()
    {
        Assert.Equal((0f, 0f), GamepadMapper.ApplyDeadZone(0.14f, 0.14f)); // length 0.198
        var (x, y) = GamepadMapper.ApplyDeadZone(0.15f, 0.15f);            // each axis inside, length outside
        Assert.True(x > 0 && y > 0);
        Assert.Equal(0.5f, GamepadMapper.ApplyDeadZone(0.6f, 0).X, 3);
        Assert.Equal(1f, GamepadMapper.ApplyDeadZone(1f, 0).X, 3);
    }

    [Fact]
    public void Drift_does_not_move_and_stick_has_hysteresis()
    {
        var mapper = Mapper();
        mapper.Axis(PadAxis.LeftX, 0.3f, 0);
        Assert.Empty(_out);
        mapper.Axis(PadAxis.LeftX, 0.7f, 1);
        mapper.Axis(PadAxis.LeftX, 0.55f, 2); // between off and on: still held
        mapper.Axis(PadAxis.LeftX, 0.7f, 3);
        Assert.Single(_out);
        mapper.Axis(PadAxis.LeftX, 0f, 4);
        mapper.Axis(PadAxis.LeftX, 0.7f, 5);
        Assert.Equal(2, _out.Count);
    }

    [Fact]
    public void Held_direction_repeats_after_the_delay_at_the_rate_until_released()
    {
        var mapper = Mapper();
        mapper.Button(PadButton.DpadDown, true, 1000);
        mapper.Tick(1399);
        Assert.Single(_out);
        mapper.Tick(1400);
        mapper.Tick(1499);
        Assert.Equal(2, _out.Count);
        mapper.Tick(1500);
        mapper.Tick(5000); // a stall gives one repeat, not a burst
        Assert.Equal(4, _out.Count);
        mapper.Button(PadButton.DpadDown, false, 5001);
        mapper.Tick(9000);
        Assert.Equal(4, _out.Count);
    }

    [Fact]
    public void Non_navigation_buttons_do_not_repeat()
    {
        var mapper = Mapper();
        mapper.Button(PadButton.West, true, 0);
        mapper.Axis(PadAxis.RightTrigger, 1f, 0);
        mapper.Tick(5000);
        Assert.Equal(2, _out.Count);
    }

    [Fact]
    public void Controller_is_off_by_default() => Assert.False(new Preferences().ControllerEnabled);

    [Fact]
    public void Missing_sdl_does_not_throw()
    {
        using var ran = new ManualResetEventSlim();
        var service = new GamepadService(_ => { ran.Set(); throw new DllNotFoundException("SDL3"); });
        service.SetEnabled(true);
        Assert.True(ran.Wait(TimeSpan.FromSeconds(5)));
        service.SetEnabled(false); // an unhandled exception on the thread would kill the test host
        Assert.Null(service.ControllerName);
    }
}
