using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;
using Serilog;

namespace NullWave.Services.Plugins.Store;

/// <summary>
/// A plugin host started in a Windows AppContainer (the confinement Edge and Chrome use for their renderers), inside the job
/// of <see cref="ChildJob"/>. With no capabilities it has no network and can read only folders granted to it: the app's
/// own, and the plugin's. It cannot read the key store, the library, or other plugins. Windows only, 8+.
/// </summary>
[SupportedOSPlatform("windows")]
internal sealed class AppContainerProcess : IChildProcess
{
    private readonly nint _process;
    private readonly ChildJob _job;

    public Stream Input { get; }
    public Stream Output { get; }
    public Stream Error { get; }
    public ConfinementTier Tier => ConfinementTier.AppContainer;

    private AppContainerProcess(nint process, ChildJob job, Stream input, Stream output, Stream error)
    {
        _process = process; _job = job; Input = input; Output = output; Error = error;
    }

    /// <summary>Starts the plugin host in a Windows AppContainer: grants read rights only on the app folder and the plugin folder, wires stdin/stdout/stderr pipes and puts it in a job object.</summary>
    public static AppContainerProcess Start(LaunchSpec spec, Dictionary<string, string> environment)
    {
        var sidPtr = ProfileSid(spec.ProfileName);
        var sid = new SecurityIdentifier(sidPtr);
        // The app folder: AppContainers may read it only if "ALL APPLICATION PACKAGES" can (true under Program Files).
        GrantRead(Path.GetDirectoryName(typeof(AppContainerProcess).Assembly.Location)!, new SecurityIdentifier("S-1-15-2-1"));
        GrantRead(spec.PluginDir, sid);

        CreatePipe(out var inRead, out var inWrite);
        CreatePipe(out var outRead, out var outWrite);
        CreatePipe(out var errRead, out var errWrite);
        // Only the child's ends are inherited, and only the three listed handles reach the child.
        SetHandleInformation(inWrite, HandleFlagInherit, 0);
        SetHandleInformation(outRead, HandleFlagInherit, 0);
        SetHandleInformation(errRead, HandleFlagInherit, 0);

        var capabilities = Marshal.AllocHGlobal(Marshal.SizeOf<SecurityCapabilities>());
        var handles = Marshal.AllocHGlobal(3 * nint.Size);
        var attributes = nint.Zero;
        try
        {
            Marshal.StructureToPtr(new SecurityCapabilities { AppContainerSid = sidPtr }, capabilities, false);
            Marshal.WriteIntPtr(handles, 0, inRead);
            Marshal.WriteIntPtr(handles, nint.Size, outWrite);
            Marshal.WriteIntPtr(handles, 2 * nint.Size, errWrite);

            nint size = 0;
            InitializeProcThreadAttributeList(0, 2, 0, ref size);
            attributes = Marshal.AllocHGlobal(size);
            if (!InitializeProcThreadAttributeList(attributes, 2, 0, ref size)) throw Fail("InitializeProcThreadAttributeList");
            if (!UpdateProcThreadAttribute(attributes, 0, AttributeSecurityCapabilities, capabilities, Marshal.SizeOf<SecurityCapabilities>(), 0, 0)
                || !UpdateProcThreadAttribute(attributes, 0, AttributeHandleList, handles, 3 * nint.Size, 0, 0))
                throw Fail("UpdateProcThreadAttribute");

            var startup = new StartupInfoEx { AttributeList = attributes };
            startup.StartupInfo.cb = Marshal.SizeOf<StartupInfoEx>();
            startup.StartupInfo.flags = UseStdHandles;
            startup.StartupInfo.stdInput = inRead; startup.StartupInfo.stdOutput = outWrite; startup.StartupInfo.stdError = errWrite;

            var exe = Path.IsPathRooted(spec.Exe) ? spec.Exe : OnPath(spec.Exe);
            var commandLine = string.Join(' ', new[] { exe }.Concat(spec.Args).Select(Quote));
            var block = EnvironmentBlock(environment);
            try
            {
            // Suspended, so the job is in place before the first instruction runs.
            const uint flags = ExtendedStartupInfoPresent | CreateSuspended | CreateUnicodeEnvironment | CreateNoWindow;
            if (!CreateProcess(exe, commandLine, 0, 0, true, flags, block, spec.WorkingDir, ref startup, out var info))
                throw Fail("CreateProcess");
            try
            {
                var job = ChildJob.TryAttach(info.Process) ?? throw new InvalidOperationException("The plugin process could not be put in a job.");
                if (ResumeThread(info.Thread) == uint.MaxValue) throw Fail("ResumeThread");
                CloseHandle(info.Thread);
                return new AppContainerProcess(info.Process, job,
                    new FileStream(new SafeFileHandle(inWrite, true), FileAccess.Write, 1),
                    new FileStream(new SafeFileHandle(outRead, true), FileAccess.Read, 1),
                    new FileStream(new SafeFileHandle(errRead, true), FileAccess.Read, 1));
            }
            catch
            {
                TerminateProcess(info.Process, 1);
                CloseHandle(info.Process); CloseHandle(info.Thread);
                CloseHandle(inWrite); CloseHandle(outRead); CloseHandle(errRead);
                throw;
            }
            }
            finally { Marshal.FreeHGlobal(block); }
        }
        finally
        {
            CloseHandle(inRead); CloseHandle(outWrite); CloseHandle(errWrite);   // the child has its own copies
            if (attributes != 0) { DeleteProcThreadAttributeList(attributes); Marshal.FreeHGlobal(attributes); }
            Marshal.FreeHGlobal(capabilities); Marshal.FreeHGlobal(handles);
        }
    }

    /// <summary>Completes when the process exits, without blocking a thread; cancellable.</summary>
    public Task WaitForExitAsync(CancellationToken ct)
    {
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var wait = new ManualResetEvent(false) { SafeWaitHandle = new SafeWaitHandle(_process, ownsHandle: false) };
        var registration = ThreadPool.RegisterWaitForSingleObject(wait, (_, _) => done.TrySetResult(), null, Timeout.Infinite, true);
        ct.Register(() => { registration.Unregister(null); done.TrySetCanceled(ct); });
        return done.Task;
    }

    /// <summary>Terminates the process and closes its job object, which also ends anything it started.</summary>
    public void Kill()
    {
        TerminateProcess(_process, 1);
        _job.Dispose();   // also ends anything the job still holds
    }

    private int _disposed;

    /// <summary>Kills the process and closes all handles. Safe to call twice (a second close could hit a handle Windows has reused).</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1) return;   // a second CloseHandle could close a handle Windows has since given to something else
        Kill();
        Input.Dispose(); Output.Dispose(); Error.Dispose();
        CloseHandle(_process);
    }

    // --- profile and folder rights ---

    private static nint ProfileSid(string name)
    {
        var hr = CreateAppContainerProfile(name, name, "NullWave plugin", 0, 0, out var sid);
        if (hr == 0) return sid;
        if (hr == AlreadyExists && DeriveAppContainerSidFromAppContainerName(name, out sid) == 0) return sid;
        throw new InvalidOperationException($"CreateAppContainerProfile failed (0x{hr:X}).");
    }

    /// <summary>Read and run rights for <paramref name="who"/> on a folder, added once. Fails (throws) when the folder's ACL cannot be changed.</summary>
    private static void GrantRead(string folder, SecurityIdentifier who)
    {
        var directory = new DirectoryInfo(folder);
        var acl = directory.GetAccessControl();
        var has = acl.GetAccessRules(true, true, typeof(SecurityIdentifier)).OfType<FileSystemAccessRule>()
            .Any(r => r.IdentityReference == who && r.AccessControlType == AccessControlType.Allow
                      && (r.FileSystemRights & FileSystemRights.ReadAndExecute) == FileSystemRights.ReadAndExecute);
        if (has) return;
        acl.AddAccessRule(new FileSystemAccessRule(who, FileSystemRights.ReadAndExecute,
            InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
        directory.SetAccessControl(acl);
        Log.Information("[PluginProcess] Gave plugin processes read access to {Folder}", folder);
    }

    private static string OnPath(string name) =>
        (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(dir => Path.Combine(dir.Trim('"'), name + ".exe")).FirstOrDefault(File.Exists)
        ?? throw new FileNotFoundException($"{name}.exe is not on PATH");

    private static string Quote(string arg) => "\"" + arg.Replace("\"", "\\\"").TrimEnd('\\') + "\"";

    private static nint EnvironmentBlock(Dictionary<string, string> environment)
    {
        var text = string.Concat(environment.OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase).Select(p => $"{p.Key}={p.Value}\0")) + "\0";
        return Marshal.StringToHGlobalUni(text);
    }

    private static Exception Fail(string call) =>
        new InvalidOperationException($"{call} failed (Win32 error {Marshal.GetLastWin32Error()}).");

    private const int AlreadyExists = unchecked((int)0x800700B7);
    private const uint HandleFlagInherit = 1, UseStdHandles = 0x100;
    private const uint ExtendedStartupInfoPresent = 0x80000, CreateSuspended = 4, CreateUnicodeEnvironment = 0x400, CreateNoWindow = 0x08000000;
    private const nint AttributeSecurityCapabilities = 0x20009, AttributeHandleList = 0x20002;

    private static void CreatePipe(out nint read, out nint write)
    {
        var attributes = new SecurityAttributes { Length = Marshal.SizeOf<SecurityAttributes>(), InheritHandle = true };
        if (!CreatePipe(out read, out write, ref attributes, 0)) throw Fail("CreatePipe");
    }

    [StructLayout(LayoutKind.Sequential)] private struct SecurityAttributes { public int Length; public nint Descriptor; public bool InheritHandle; }
    [StructLayout(LayoutKind.Sequential)] private struct SecurityCapabilities { public nint AppContainerSid, Capabilities; public uint CapabilityCount, Reserved; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct StartupInfo
    {
        public int cb; public string? reserved, desktop, title;
        public int x, y, xSize, ySize, xChars, yChars, fillAttribute; public uint flags;
        public short showWindow, reserved2; public nint reserved2Ptr, stdInput, stdOutput, stdError;
    }
    [StructLayout(LayoutKind.Sequential)] private struct StartupInfoEx { public StartupInfo StartupInfo; public nint AttributeList; }
    [StructLayout(LayoutKind.Sequential)] private struct ProcessInformation { public nint Process, Thread; public int ProcessId, ThreadId; }

    [DllImport("userenv.dll", CharSet = CharSet.Unicode)]
    private static extern int CreateAppContainerProfile(string name, string display, string description, nint capabilities, uint count, out nint sid);
    [DllImport("userenv.dll", CharSet = CharSet.Unicode)]
    private static extern int DeriveAppContainerSidFromAppContainerName(string name, out nint sid);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CreatePipe(out nint read, out nint write, ref SecurityAttributes attributes, uint size);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetHandleInformation(nint handle, uint mask, uint flags);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool InitializeProcThreadAttributeList(nint list, int count, int flags, ref nint size);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool UpdateProcThreadAttribute(nint list, uint flags, nint attribute, nint value, nint size, nint previous, nint returned);
    [DllImport("kernel32.dll")]
    private static extern void DeleteProcThreadAttributeList(nint list);
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CreateProcess(string app, string commandLine, nint processAttributes, nint threadAttributes, bool inherit,
        uint flags, nint environment, string? directory, ref StartupInfoEx startup, out ProcessInformation info);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern uint ResumeThread(nint thread);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool TerminateProcess(nint process, uint code);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool CloseHandle(nint handle);
}
