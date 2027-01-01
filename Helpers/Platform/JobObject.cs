using System.Runtime.InteropServices;

namespace NullWave.Helpers;

/// <summary>The Windows calls for a job object, a group of processes with common limits. Windows only.</summary>
internal static class JobObject
{
    public const uint ActiveProcessLimit = 0x8, ProcessMemoryLimit = 0x100, KillOnClose = 0x2000;
    private const int ExtendedLimitInformation = 9;

    /// <summary>Sets the limits named in <paramref name="flags"/>. False: see <see cref="Marshal.GetLastWin32Error"/>.</summary>
    public static bool SetLimits(nint job, uint flags, uint activeProcesses = 0, nuint processMemory = 0)
    {
        var info = new ExtendedLimits { Basic = new BasicLimits { LimitFlags = flags, ActiveProcessLimit = activeProcesses }, ProcessMemoryLimit = processMemory };
        return SetInformationJobObject(job, ExtendedLimitInformation, ref info, (uint)Marshal.SizeOf<ExtendedLimits>());
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BasicLimits
    {
        public long PerProcessUserTimeLimit, PerJobUserTimeLimit;
        public uint LimitFlags;
        public nuint MinimumWorkingSetSize, MaximumWorkingSetSize;
        public uint ActiveProcessLimit;
        public nuint Affinity;
        public uint PriorityClass, SchedulingClass;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ExtendedLimits
    {
        public BasicLimits Basic;
        public ulong ReadOperations, WriteOperations, OtherOperations, ReadBytes, WriteBytes, OtherBytes;
        public nuint ProcessMemoryLimit, JobMemoryLimit, PeakProcessMemoryUsed, PeakJobMemoryUsed;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern nint CreateJobObject(nint attributes, string? name);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetInformationJobObject(nint job, int infoClass, ref ExtendedLimits info, uint length);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool AssignProcessToJobObject(nint job, nint process);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool CloseHandle(nint handle);
}
