using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace NullWave.Services;

/// <summary>Reads from Windows how loud each app is, on every output device. It reads levels only: no sound, and no process is opened.</summary>
[SupportedOSPlatform("windows")]
public sealed class AppSoundLevels : IAppSoundLevels
{
    private const long ListAgeMs = 5000;
    private const int Render = 0, ActiveDevice = 1, ExpiredSession = 2, ClsCtxAll = 23;

    private readonly object _lock = new();
    private readonly List<(string App, IAudioMeterInformation Meter)> _sessions = [];
    private readonly Dictionary<uint, string> _names = [];
    private long _listed = -ListAgeMs;

    public IReadOnlyList<string> Apps()
    {
        lock (_lock) { List(); return _sessions.Select(s => s.App).Distinct().Order(StringComparer.Ordinal).ToList(); }
    }

    public float Peak(IReadOnlySet<string> apps)
    {
        lock (_lock)
        {
            if (Environment.TickCount64 - _listed >= ListAgeMs) List();
            var loudest = 0f;
            foreach (var (app, meter) in _sessions)
                if (apps.Contains(app) && meter.GetPeakValue(out var peak) >= 0) loudest = Math.Max(loudest, peak); // fails once the app has closed
            return loudest;
        }
    }

    public void Dispose() { lock (_lock) Clear(); }

    private void Clear()
    {
        foreach (var (_, meter) in _sessions) Marshal.ReleaseComObject(meter);
        _sessions.Clear();
    }

    private void List()
    {
        Clear();
        _listed = Environment.TickCount64;
        var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
        Marshal.ThrowExceptionForHR(enumerator.EnumAudioEndpoints(Render, ActiveDevice, out var devices));
        Marshal.ThrowExceptionForHR(devices.GetCount(out var count));
        var found = new List<(uint Pid, IAudioMeterInformation Meter)>();
        for (uint i = 0; i < count; i++)
        {
            var manager2 = typeof(IAudioSessionManager2).GUID;
            // A device can go away while the list is read: then only its apps are missing.
            if (devices.Item(i, out var device) < 0 || device.Activate(ref manager2, ClsCtxAll, 0, out var manager) < 0
                || ((IAudioSessionManager2)manager).GetSessionEnumerator(out var sessions) < 0 || sessions.GetCount(out var n) < 0) continue;
            for (var s = 0; s < n; s++)
                if (sessions.GetSession(s, out var session) >= 0 && session is IAudioSessionControl2 control && session is IAudioMeterInformation meter
                    && control.GetState(out var state) >= 0 && state != ExpiredSession && control.GetProcessId(out var pid) >= 0 && pid != 0 && pid != Environment.ProcessId)
                    found.Add((pid, meter));
        }

        // The names come from the process list, so that no process (a game with anti-cheat) has to be opened.
        foreach (var gone in _names.Keys.Except(found.Select(f => f.Pid)).ToList()) _names.Remove(gone);
        if (found.Any(f => !_names.ContainsKey(f.Pid)))
            foreach (var process in Process.GetProcesses())
                using (process)
                    if (found.Any(f => f.Pid == process.Id)) _names[(uint)process.Id] = process.ProcessName.ToLowerInvariant();
        foreach (var (pid, meter) in found)
            if (_names.TryGetValue(pid, out var name)) _sessions.Add((name, meter));
    }

    // Core Audio (mmdeviceapi.h, audiopolicy.h, endpointvolume.h). Only the methods used here have their real parameters; the others keep the order.
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumerator;

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int dataFlow, int stateMask, out IMMDeviceCollection devices);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceCollection
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int Item(uint index, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int context, nint parameters, [MarshalAs(UnmanagedType.IUnknown)] out object result);
    }

    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionManager2
    {
        void GetAudioSessionControl();
        void GetSimpleAudioVolume();
        [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator sessions);
    }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionEnumerator
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int GetSession(int index, [MarshalAs(UnmanagedType.IUnknown)] out object session);
    }

    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionControl2
    {
        [PreserveSig] int GetState(out int state);
        void GetDisplayName();
        void SetDisplayName();
        void GetIconPath();
        void SetIconPath();
        void GetGroupingParam();
        void SetGroupingParam();
        void RegisterAudioSessionNotification();
        void UnregisterAudioSessionNotification();
        void GetSessionIdentifier();
        void GetSessionInstanceIdentifier();
        [PreserveSig] int GetProcessId(out uint processId);
    }

    [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioMeterInformation
    {
        [PreserveSig] int GetPeakValue(out float peak);
    }
}
