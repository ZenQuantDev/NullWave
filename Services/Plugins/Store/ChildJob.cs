using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using NullWave.Helpers;
using Serilog;

namespace NullWave.Services.Plugins;

/// <summary>
/// Windows Job Object around a plugin child: it dies with the app, cannot start other processes, and cannot grow past a
/// memory ceiling. It does not limit files or the network, so it is a first layer, not a sandbox.
/// Other systems: not applied yet.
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
        var job = JobObject.CreateJobObject(0, null);
        if (job == 0) return Fail("CreateJobObject");
        if (!JobObject.SetLimits(job, JobObject.KillOnClose | JobObject.ActiveProcessLimit | JobObject.ProcessMemoryLimit, activeProcesses: 1, processMemory: (nuint)MemoryLimitBytes)
            || !JobObject.AssignProcessToJobObject(job, process))
        {
            var error = Marshal.GetLastWin32Error();
            JobObject.CloseHandle(job);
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
        if (job != 0) JobObject.CloseHandle(job);
    }
}
