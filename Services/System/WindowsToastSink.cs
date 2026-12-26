using System;
using System.Runtime.InteropServices;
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

    private bool _told;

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
            WinRt.Check(WinRt.SetPtr(notifier, Notifier_Show, toast), "Show");
            return null;
        }
        finally { foreach (var p in new[] { toast, factory, io, document, notifier, manager }) WinRt.Release(p); }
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
