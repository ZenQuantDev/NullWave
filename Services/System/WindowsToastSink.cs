using System;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.Versioning;
using System.Security;
using NullWave.Helpers;
using Serilog;

namespace NullWave.Services;

/// <summary>
/// Messages in the notification centre of Windows, over raw COM calls. Interface ids and slots were read on 26-Dec-2026
/// from Windows.UI.winmd and Windows.Data.winmd (slot = 6 + method index, after IInspectable).
/// Windows shows them only for an app id with a Start menu shortcut; without one <see cref="Show"/> returns false.
/// </summary>
internal sealed unsafe partial class WindowsToastSink : INativeToastSink
{
    private static readonly Guid IID_ManagerStatics = new("50ac103f-d235-4598-bbef-98fe4d1a3ad4");
    private static readonly Guid IID_ToastFactory = new("04124b20-82c6-4229-b109-fd9ed4662b53");
    private static readonly Guid IID_XmlDocument = new("f7f3a506-1e87-42d6-bcfb-b8c809fa5494");
    private static readonly Guid IID_XmlDocumentIO = new("6cd0e74e-ee65-4489-9ebf-ca43e87ba637");

    private static readonly Guid IID_ShellItem = new("43826d1e-e718-42ee-bc55-a1e261c37bfe");

    private const int NeverSent = unchecked((int)0x80070490); // "Element not found": the answer about an app before its first message
    private const int Manager_CreateToastNotifierWithId = 7, Factory_CreateToastNotification = 6, Notifier_Show = 6, Notifier_get_Setting = 8, XmlIO_LoadXml = 6;

    // ITypedEventHandler<ToastNotification, IInspectable>, the handler of a toast's Activated event.
    private static readonly Guid IID_ActivatedHandler = new("ab54de2d-97d9-5528-b6ad-105afe156530");
    private static readonly Guid IID_Unknown = new("00000000-0000-0000-c000-000000000046");
    private static readonly Guid IID_Agile = new("94ea2b94-e9cc-49e0-c0ff-ee64ca8f5b90");
    private const int Toast_add_Activated = 11, KeptToasts = 20;

    private bool _told;
    private static nint _clickHandler;
    private static readonly Queue<nint> Shown = new();   // a released message may no longer report its click

    /// <summary>Runs when the user clicks a message, on a Windows thread. Only while NullWave is running.</summary>
    internal static Action? Clicked;

    /// <summary>The message in the form Windows wants. Title and text are escaped here.</summary>
    internal static string Xml(string title, string text) =>
        $"<toast><visual><binding template=\"ToastGeneric\"><text>{SecurityElement.Escape(title)}</text><text>{SecurityElement.Escape(text)}</text></binding></visual></toast>";

    /// <inheritdoc/>
    public bool Show(string title, string text)
    {
        if (!OperatingSystem.IsWindows()) return false;
        try
        {
            var reason = AppId() is { } id ? Send(id, Xml(title, text)) : "NullWave has no app id";
            if (reason == null) return true;
            Tell(reason);
        }
        catch (Exception ex) { Tell(ex.Message); }
        return false;
    }

    // Once per run: with notifications switched off in Windows it would be written for every message.
    private void Tell(string reason)
    {
        if (_told) return;
        _told = true;
        Log.Information("[SystemNotifications] Windows does not show them: {Reason}", reason);
    }

    /// <summary>Null when Windows took the message, otherwise why not.</summary>
    [SupportedOSPlatform("windows")]
    internal static string? Send(string appId, string xml)
    {
        // The setting below answers the same for "no shortcut" and "never sent a message", so look for the shortcut first.
        if (!InStartMenu(appId)) return "no Start menu shortcut for " + appId;
        nint manager = 0, notifier = 0, document = 0, io = 0, factory = 0, toast = 0;
        try
        {
            manager = WinRt.ActivationFactory("Windows.UI.Notifications.ToastNotificationManager", IID_ManagerStatics);
            notifier = WinRt.GetPtr(manager, Manager_CreateToastNotifierWithId, appId);
            int setting; // 0 = enabled
            var known = ((delegate* unmanaged[Stdcall]<nint, int*, int>)WinRt.Slot(notifier, Notifier_get_Setting))(notifier, &setting);
            if (known != NeverSent)
            {
                WinRt.Check(known, "Setting");
                if (setting != 0) return $"switched off (setting {setting})";
            }

            document = WinRt.ActivateInstance("Windows.Data.Xml.Dom.XmlDocument", IID_XmlDocument);
            io = WinRt.QueryInterface(document, IID_XmlDocumentIO);
            if (io == 0) return "no XML document";
            WinRt.SetString(io, XmlIO_LoadXml, xml);
            factory = WinRt.ActivationFactory("Windows.UI.Notifications.ToastNotification", IID_ToastFactory);
            WinRt.Check(((delegate* unmanaged[Stdcall]<nint, nint, nint*, int>)WinRt.Slot(factory, Factory_CreateToastNotification))(factory, document, &toast), "CreateToastNotification");
            long token;
            var listening = ((delegate* unmanaged[Stdcall]<nint, nint, long*, int>)WinRt.Slot(toast, Toast_add_Activated))(toast, ClickHandler(), &token);
            if (listening < 0) Log.Debug("[SystemNotifications] clicks are not reported: 0x{Result:X8}", listening);
            WinRt.Check(WinRt.SetPtr(notifier, Notifier_Show, toast), "Show");
            lock (Shown)
            {
                Shown.Enqueue(toast);
                toast = 0;   // kept, released when it drops out of the queue
                if (Shown.Count > KeptToasts) WinRt.Release(Shown.Dequeue());
            }
            return null;
        }
        finally { foreach (var p in new[] { toast, factory, io, document, notifier, manager }) WinRt.Release(p); }
    }

    /// <summary>The one COM object Windows calls on a click. It lives as long as the process, so it counts no references.</summary>
    internal static nint ClickHandler()
    {
        lock (Shown)
        {
            if (_clickHandler != 0) return _clickHandler;
            var memory = (nint*)NativeMemory.Alloc(5, (nuint)sizeof(nint));   // the object (its table pointer), then the table
            memory[0] = (nint)(memory + 1);
            memory[1] = (nint)(delegate* unmanaged[Stdcall]<nint, Guid*, nint*, int>)&QueryInterfaceHandler;
            memory[2] = (nint)(delegate* unmanaged[Stdcall]<nint, uint>)&AddRefHandler;
            memory[3] = (nint)(delegate* unmanaged[Stdcall]<nint, uint>)&ReleaseHandler;
            memory[4] = (nint)(delegate* unmanaged[Stdcall]<nint, nint, nint, int>)&OnActivated;
            return _clickHandler = (nint)memory;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int QueryInterfaceHandler(nint self, Guid* iid, nint* result)
    {
        var known = *iid == IID_Unknown || *iid == IID_Agile || *iid == IID_ActivatedHandler;
        *result = known ? self : 0;
        return known ? 0 : unchecked((int)0x80004002);   // E_NOINTERFACE
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static uint AddRefHandler(nint self) => 1;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static uint ReleaseHandler(nint self) => 1;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int OnActivated(nint self, nint sender, nint args)
    {
        try { Clicked?.Invoke(); }
        catch (Exception ex) { Log.Warning(ex, "[SystemNotifications] the click could not be handled"); } // nothing may escape into Windows
        return 0;
    }

    [SupportedOSPlatform("windows")]
    private static bool InStartMenu(string appId)
    {
        var iid = IID_ShellItem;
        nint item;
        if (SHCreateItemFromParsingName("shell:AppsFolder\\" + appId, 0, &iid, &item) < 0) return false;
        WinRt.Release(item);
        return true;
    }

    // Set by the installer's start code or by WindowsAppName; a run with a scratch folder has none.
    private static string? AppId()
    {
        nint id;
        if (GetCurrentProcessExplicitAppUserModelID(&id) < 0) return null;
        try { return Marshal.PtrToStringUni(id); }
        finally { Marshal.FreeCoTaskMem(id); }
    }

    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int SHCreateItemFromParsingName(string path, nint context, Guid* iid, nint* item);
    [LibraryImport("shell32.dll")] private static partial int GetCurrentProcessExplicitAppUserModelID(nint* id);
}
