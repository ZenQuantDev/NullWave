using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Serilog;

namespace NullWave.Helpers;

/// <summary>
/// A Windows job object that ends its processes when NullWave ends, however it ends (closed, crashed or killed). yt-dlp
/// starts ffmpeg and aria2c itself; those join the job on their own.
/// shortcut: Windows only, on Linux a download running during a crash finishes on its own; add prctl(PR_SET_PDEATHSIG) if it matters.
/// </summary>
[SupportedOSPlatform("windows")]
internal static class ChildProcessJob
{
    private const int ExtendedLimitInformation = 9;
    private const uint KillOnJobClose = 0x2000;

    // Never closed on purpose: Windows closes it with the process, and that is what ends the children.
    private static readonly Lazy<IntPtr> Job = new(Create);

    /// <summary>Ties a started program to NullWave, so it ends together with it.</summary>
    public static void Add(Process process)
    {
        try
        {
            if (Job.Value != IntPtr.Zero && !AssignProcessToJobObject(Job.Value, process.Handle) && !process.HasExited)
                Log.Debug("[ChildProcessJob] Could not tie {Pid} to NullWave (error {Error})", process.Id, Marshal.GetLastWin32Error());
        }
        catch (InvalidOperationException) { /* already gone */ }
    }

    private static IntPtr Create()
    {
        var job = CreateJobObject(IntPtr.Zero, null);
        if (job == IntPtr.Zero) return job;
        var info = new ExtendedLimits { Basic = new BasicLimits { LimitFlags = KillOnJobClose } };
        if (SetInformationJobObject(job, ExtendedLimitInformation, ref info, (uint)Marshal.SizeOf<ExtendedLimits>())) return job;
        Log.Debug("[ChildProcessJob] Could not set up the job (error {Error})", Marshal.GetLastWin32Error());
        return IntPtr.Zero;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BasicLimits
    {
        public long PerProcessUserTimeLimit, PerJobUserTimeLimit;
        public uint LimitFlags;
        public UIntPtr MinimumWorkingSetSize, MaximumWorkingSetSize;
        public uint ActiveProcessLimit;
        public UIntPtr Affinity;
        public uint PriorityClass, SchedulingClass;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ExtendedLimits
    {
        public BasicLimits Basic;
        public ulong ReadOperations, WriteOperations, OtherOperations, ReadBytes, WriteBytes, OtherBytes;
        public UIntPtr ProcessMemoryLimit, JobMemoryLimit, PeakProcessMemoryUsed, PeakJobMemoryUsed;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateJobObject(IntPtr attributes, string? name);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetInformationJobObject(IntPtr job, int infoClass, ref ExtendedLimits info, uint length);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
}
