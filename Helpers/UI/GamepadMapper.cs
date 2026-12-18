using System;
using System.Collections.Generic;

namespace NullWave.Helpers;

/// <summary>Buttons by position (SDL's model), so no vendor's printed labels are assumed.</summary>
public enum PadButton
{
    South, East, West, North, Back, Start, LeftShoulder, RightShoulder,
    DpadUp, DpadDown, DpadLeft, DpadRight,
}

/// <summary>Axes in SDL's convention: -1..1, Y positive downwards; triggers 0..1.</summary>
public enum PadAxis { LeftX, LeftY, RightX, RightY, LeftTrigger, RightTrigger }

public enum PadNav { Up, Down, Left, Right, Activate, Back, PreviousSection, NextSection }

/// <summary>Either a focus/navigation command or a keymap action.</summary>
public readonly record struct PadCommand(PadNav? Nav = null, KeyAction? Action = null)
{
    public static implicit operator PadCommand(PadNav nav) => new(Nav: nav);
    public static implicit operator PadCommand(KeyAction action) => new(Action: action);
}

/// <summary>
/// Turns one controller's button and axis changes into commands. Pure: the caller passes the clock in
/// milliseconds. Held directions, seek and volume repeat after <see cref="RepeatDelayMs"/>.
/// </summary>
public sealed class GamepadMapper(Action<PadCommand> emit)
{
    public const float DeadZone = 0.2f; // shortcut: fixed, add a setting when a worn pad drifts past it
    public const long RepeatDelayMs = 400, RepeatIntervalMs = 100;
    private const float StickOn = 0.5f, StickOff = 0.35f, TriggerOn = 0.5f, TriggerOff = 0.3f;

    public static readonly IReadOnlyDictionary<PadButton, PadCommand> Buttons = new Dictionary<PadButton, PadCommand>
    {
        [PadButton.South] = PadNav.Activate,
        [PadButton.East] = PadNav.Back,
        [PadButton.West] = KeyAction.PlayPause,
        [PadButton.North] = KeyAction.ToggleQueue,
        [PadButton.Back] = KeyAction.Mute,
        [PadButton.Start] = KeyAction.OpenSettings,
        [PadButton.LeftShoulder] = PadNav.PreviousSection,
        [PadButton.RightShoulder] = PadNav.NextSection,
        [PadButton.DpadUp] = PadNav.Up,
        [PadButton.DpadDown] = PadNav.Down,
        [PadButton.DpadLeft] = PadNav.Left,
        [PadButton.DpadRight] = PadNav.Right,
    };

    // Held inputs by source: a button number, or one of the negative ids below.
    private const int LeftStick = -1, RightStick = -2, LeftTriggerId = -3, RightTriggerId = -4;
    private readonly Dictionary<int, (PadCommand Command, long NextAt)> _held = new();
    private readonly float[] _axes = new float[6];

    /// <summary>Handles a controller button going down or up and maps it to a command.</summary>
    public void Button(PadButton button, bool down, long now) =>
        Set((int)button, down ? Buttons[button] : null, now);

    /// <summary>Handles a stick or trigger move: the left stick navigates, the right stick seeks and changes volume (with on/off thresholds so it doesn't flicker).</summary>
    public void Axis(PadAxis axis, float value, long now)
    {
        _axes[(int)axis] = value;
        switch (axis)
        {
            case PadAxis.LeftX or PadAxis.LeftY:
                Stick(LeftStick, PadAxis.LeftX, now, PadNav.Left, PadNav.Right, PadNav.Up, PadNav.Down);
                break;
            case PadAxis.RightX or PadAxis.RightY:
                Stick(RightStick, PadAxis.RightX, now, KeyAction.SeekBack, KeyAction.SeekForward, KeyAction.VolumeUp, KeyAction.VolumeDown);
                break;
            case PadAxis.LeftTrigger: Trigger(LeftTriggerId, value, KeyAction.PreviousTrack, now); break;
            case PadAxis.RightTrigger: Trigger(RightTriggerId, value, KeyAction.NextTrack, now); break;
        }
    }

    /// <summary>Emits the repeats that are due. At most one per input per call, so a stall does not burst.</summary>
    public void Tick(long now)
    {
        List<int>? due = null;
        foreach (var (id, held) in _held)
            if (now >= held.NextAt) (due ??= new()).Add(id);
        if (due == null) return;
        foreach (var id in due)
        {
            var command = _held[id].Command;
            _held[id] = (command, now + RepeatIntervalMs);
            emit(command);
        }
    }

    /// <summary>Radial dead zone: zero inside the circle, the rest rescaled to 0..1.</summary>
    public static (float X, float Y) ApplyDeadZone(float x, float y, float deadZone = DeadZone)
    {
        var length = MathF.Sqrt(x * x + y * y);
        if (length <= deadZone) return (0, 0);
        var scale = MathF.Min(1, (length - deadZone) / (1 - deadZone)) / length;
        return (x * scale, y * scale);
    }

    private void Stick(int id, PadAxis xAxis, long now, PadCommand left, PadCommand right, PadCommand up, PadCommand down)
    {
        var (x, y) = ApplyDeadZone(_axes[(int)xAxis], _axes[(int)xAxis + 1]);
        // Hysteresis: a direction starts past StickOn and ends below StickOff.
        var threshold = _held.ContainsKey(id) ? StickOff : StickOn;
        PadCommand? command = MathF.Sqrt(x * x + y * y) < threshold ? null
            : MathF.Abs(x) > MathF.Abs(y) ? (x < 0 ? left : right)
            : (y < 0 ? up : down);
        Set(id, command, now);
    }

    private void Trigger(int id, float value, PadCommand command, long now) =>
        Set(id, value >= (_held.ContainsKey(id) ? TriggerOff : TriggerOn) ? command : null, now);

    private void Set(int id, PadCommand? command, long now)
    {
        if (command is not { } c) { _held.Remove(id); return; }
        if (_held.TryGetValue(id, out var held) && held.Command == c) return;
        _held[id] = (c, Repeats(c) ? now + RepeatDelayMs : long.MaxValue);
        emit(c);
    }

    private static bool Repeats(PadCommand c) =>
        c.Nav is PadNav.Up or PadNav.Down or PadNav.Left or PadNav.Right
        || c.Action is KeyAction.SeekBack or KeyAction.SeekForward or KeyAction.VolumeUp or KeyAction.VolumeDown;
}
