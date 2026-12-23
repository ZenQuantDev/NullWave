using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using NullWave.Helpers;
using SDL;
using Serilog;
using static SDL.SDL3;

namespace NullWave.Services;

/// <summary>
/// SDL gamepad subsystem on its own thread (init, events and quit all happen there). Events are raised on
/// that thread. If the SDL native library is missing or fails, one warning is logged and there is no gamepad.
/// </summary>
public sealed class GamepadService
{
    public static GamepadService Shared { get; } = new();

    private static bool _warned;
    private Thread? _thread;
    private CancellationTokenSource? _stop;

    internal GamepadService(Action<CancellationToken>? run = null) => _run = run;
    private readonly Action<CancellationToken>? _run;

    public event Action<PadCommand>? Command;
    public event Action? ControllersChanged;

    /// <summary>Name of the first connected controller, or null.</summary>
    public string? ControllerName { get; private set; }

    /// <summary>Starts or stops the thread that reads the gamepad.</summary>
    public void SetEnabled(bool enabled)
    {
        if (enabled == (_thread != null)) return;
        if (enabled)
        {
            var stop = _stop = new CancellationTokenSource();
            _thread = new Thread(() => Run(stop.Token)) { IsBackground = true, Name = "Gamepad" };
            _thread.Start();
            return;
        }
        _stop!.Cancel();
        if (!_thread!.Join(2000)) Log.Warning("[Gamepad] The input thread did not stop in time");
        _thread = null;
        SetName(null);
    }

    private void Run(CancellationToken stop)
    {
        try { (_run ?? RunSdl)(stop); }
        catch (Exception ex) { Unavailable(ex.Message); } // DllNotFoundException where no native ships
    }

    private static void Unavailable(string reason)
    {
        if (_warned) return;
        _warned = true;
        Log.Warning("[Gamepad] SDL is not available, controller input is off: {Reason}", reason);
    }

    private unsafe void RunSdl(CancellationToken stop)
    {
        // shortcut: macOS wants SDL on the main thread, move the pump there if macOS gets controller support.
        if (OperatingSystem.IsMacOS()) { Unavailable("not supported on macOS"); return; }

        SDL_SetHint(SDL_HINT_NO_SIGNAL_HANDLERS, "1"); // leave Ctrl+C / SIGTERM to .NET
        SDL_SetHint(SDL_HINT_JOYSTICK_ALLOW_BACKGROUND_EVENTS, "1"); // no SDL window; the app checks focus itself
        if (!SDL_Init(SDL_InitFlags.SDL_INIT_GAMEPAD)) { Unavailable(SDL_GetError() ?? "SDL_Init failed"); return; }
        Log.Information("[Gamepad] SDL gamepad subsystem initialised");

        var pads = new Dictionary<SDL_JoystickID, (nint Handle, string Name, GamepadMapper Mapper)>();
        try
        {
            SDL_Event e;
            while (!stop.IsCancellationRequested)
            {
                // Wait for one event (or 20 ms for the repeat tick), then drain the queue.
                for (var more = (bool)SDL_WaitEventTimeout(&e, 20); more; more = SDL_PollEvent(&e))
                    Handle(e, pads);
                var now = Environment.TickCount64;
                foreach (var pad in pads.Values) pad.Mapper.Tick(now);
            }
        }
        finally
        {
            foreach (var pad in pads.Values) SDL_CloseGamepad((SDL_Gamepad*)pad.Handle);
            SDL_Quit();
            Log.Information("[Gamepad] SDL shut down");
        }
    }

    private unsafe void Handle(SDL_Event e, Dictionary<SDL_JoystickID, (nint Handle, string Name, GamepadMapper Mapper)> pads)
    {
        var now = Environment.TickCount64;
        switch (e.Type)
        {
            case SDL_EventType.SDL_EVENT_GAMEPAD_ADDED:
                var id = e.gdevice.which;
                if (pads.ContainsKey(id)) break;
                var handle = SDL_OpenGamepad(id);
                if (handle == null) { Log.Warning("[Gamepad] Could not open controller: {Error}", SDL_GetError()); break; }
                var name = SDL_GetGamepadName(handle) ?? "Gamepad";
                pads[id] = ((nint)handle, name, new GamepadMapper(c => Command?.Invoke(c)));
                Log.Information("[Gamepad] Connected: {Name}", name);
                SetName(pads.Values.First().Name);
                break;
            case SDL_EventType.SDL_EVENT_GAMEPAD_REMOVED:
                if (!pads.Remove(e.gdevice.which, out var gone)) break;
                SDL_CloseGamepad((SDL_Gamepad*)gone.Handle);
                Log.Information("[Gamepad] Disconnected: {Name}", gone.Name);
                SetName(pads.Values.Select(p => p.Name).FirstOrDefault());
                break;
            case SDL_EventType.SDL_EVENT_GAMEPAD_BUTTON_DOWN or SDL_EventType.SDL_EVENT_GAMEPAD_BUTTON_UP:
                if (pads.TryGetValue(e.gbutton.which, out var pressed) && Map((SDL_GamepadButton)e.gbutton.button) is { } button)
                    pressed.Mapper.Button(button, e.Type == SDL_EventType.SDL_EVENT_GAMEPAD_BUTTON_DOWN, now);
                break;
            case SDL_EventType.SDL_EVENT_GAMEPAD_AXIS_MOTION:
                if (pads.TryGetValue(e.gaxis.which, out var moved) && Map((SDL_GamepadAxis)e.gaxis.axis) is { } axis)
                    moved.Mapper.Axis(axis, Math.Max(-1f, e.gaxis.value / 32767f), now);
                break;
        }
    }

    private void SetName(string? name)
    {
        if (ControllerName == name) return;
        ControllerName = name;
        ControllersChanged?.Invoke();
    }

    /// <summary>SDL button to ours; null for buttons NullWave does not use.</summary>
    internal static PadButton? Map(SDL_GamepadButton button) => button switch
    {
        SDL_GamepadButton.SDL_GAMEPAD_BUTTON_SOUTH => PadButton.South,
        SDL_GamepadButton.SDL_GAMEPAD_BUTTON_EAST => PadButton.East,
        SDL_GamepadButton.SDL_GAMEPAD_BUTTON_WEST => PadButton.West,
        SDL_GamepadButton.SDL_GAMEPAD_BUTTON_NORTH => PadButton.North,
        SDL_GamepadButton.SDL_GAMEPAD_BUTTON_BACK => PadButton.Back,
        SDL_GamepadButton.SDL_GAMEPAD_BUTTON_START => PadButton.Start,
        SDL_GamepadButton.SDL_GAMEPAD_BUTTON_LEFT_SHOULDER => PadButton.LeftShoulder,
        SDL_GamepadButton.SDL_GAMEPAD_BUTTON_RIGHT_SHOULDER => PadButton.RightShoulder,
        SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_UP => PadButton.DpadUp,
        SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_DOWN => PadButton.DpadDown,
        SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_LEFT => PadButton.DpadLeft,
        SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_RIGHT => PadButton.DpadRight,
        _ => null, // guide belongs to the OS; stick clicks, paddles and touchpad are unused
    };

    /// <summary>SDL stick or trigger to ours; null for the others.</summary>
    internal static PadAxis? Map(SDL_GamepadAxis axis) => axis switch
    {
        SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTX => PadAxis.LeftX,
        SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTY => PadAxis.LeftY,
        SDL_GamepadAxis.SDL_GAMEPAD_AXIS_RIGHTX => PadAxis.RightX,
        SDL_GamepadAxis.SDL_GAMEPAD_AXIS_RIGHTY => PadAxis.RightY,
        SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFT_TRIGGER => PadAxis.LeftTrigger,
        SDL_GamepadAxis.SDL_GAMEPAD_AXIS_RIGHT_TRIGGER => PadAxis.RightTrigger,
        _ => null,
    };
}
