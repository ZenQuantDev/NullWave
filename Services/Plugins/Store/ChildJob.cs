using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Serilog;

namespace NullWave.Services.Plugins;

/// <summary>
/// Windows Job Object around a plugin child: it dies with the app, cannot start other processes, and cannot grow past a
/// memory ceiling. It does not limit files or the network, so it is a first layer, not a sandbox.
/// Other systems: not applied yet (see docs/research/13-plugin-sandbox.md for Linux and macOS).
/// </summary>
internal sealed class ChildJob : IDisposable
{
    public const long MemoryLimitBytes = 1L << 30;   // 1 GiB committed; a metadata plugin needs a small fraction

    private nint _job;

    private ChildJob(nint job) => _job = job;

    /// <summary>Puts <paramref name="process"/> in a new job. Null (logged) on other systems or when Windows refuses.</summary>
    public static ChildJob? TryAttach(Process process) => TryAttach(process.Handle);

    /// <summary>Same, for a process handle that .NET did not create.</summary>
    public static ChildJob? TryAttach(nint process)
    {
        if (!OperatingSystem.IsWindows()) return null;
        var job = CreateJobObject(0, null);
        if (job == 0) return Fail("CreateJobObject");
        var info = new JobObjectExtendedLimitInformation
        {
            BasicLimitInformation = new JobObjectBasicLimitInformation
            {
                LimitFlags = LimitKillOnJobClose | LimitActiveProcess | LimitProcessMemory,
                ActiveProcessLimit = 1,
            },
            ProcessMemoryLimit = (nuint)MemoryLimitBytes,
        };
        if (!SetInformationJobObject(job, ExtendedLimitInformation, ref info, (uint)Marshal.SizeOf<JobObjectExtendedLimitInformation>())
            || !AssignProcessToJobObject(job, process))
        {
            var error = Marshal.GetLastWin32Error();
            CloseHandle(job);
            Log.Warning("[PluginProcess] Could not confine the plugin process (Win32 error {Error})", error);
            return null;
        }
        return new ChildJob(job);
    }

    private static ChildJob? Fail(string call)
    {
        Log.Warning("[PluginProcess] {Call} failed (Win32 error {Error}); the plugin process runs unconfined", call, Marshal.GetLastWin32Error());
        return null;
    }

    /// <summary>Closing the last handle ends every process still in the job.</summary>
    public void Dispose()
    {
        var job = _job;
        _job = 0;
        if (job != 0) CloseHandle(job);
    }

    private const uint LimitActiveProcess = 0x8, LimitProcessMemory = 0x100, LimitKillOnJobClose = 0x2000;
    private const int ExtendedLimitInformation = 9;

    [StructLayout(LayoutKind.Sequential)]
    private struct JobObjectBasicLimitInformation
    {
        public long PerProcessUserTimeLimit, PerJobUserTimeLimit;
        public uint LimitFlags;
        public nuint MinimumWorkingSetSize, MaximumWorkingSetSize;
        public uint ActiveProcessLimit;
        public nuint Affinity;
        public uint PriorityClass, SchedulingClass;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IoCounters { public ulong Read, Write, Other, ReadBytes, WriteBytes, OtherBytes; }

    [StructLayout(LayoutKind.Sequential)]
    private struct JobObjectExtendedLimitInformation
    {
        public JobObjectBasicLimitInformation BasicLimitInformation;
        public IoCounters IoInfo;
        public nuint ProcessMemoryLimit, JobMemoryLimit, PeakProcessMemoryUsed, PeakJobMemoryUsed;
    }

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern nint CreateJobObject(nint attributes, string? name);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetInformationJobObject(nint job, int infoClass, ref JobObjectExtendedLimitInformation info, uint size);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AssignProcessToJobObject(nint job, nint process);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(nint handle);
}
