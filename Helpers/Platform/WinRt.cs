using System;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace NullWave.Helpers;

/// <summary>Raw calls to Windows Runtime objects (no Windows TFM, no package): an object is a pointer, a method its slot in the vtable.</summary>
[SupportedOSPlatform("windows")]
internal static unsafe partial class WinRt
{
    internal static void* Slot(nint obj, int index) => (*(void***)obj)[index];

    internal static void Check(int hr, string what)
    {
        if (hr < 0) throw new COMException($"{what} failed (0x{hr:X8})", hr);
    }

    internal static void Release(nint obj)
    {
        if (obj != 0) ((delegate* unmanaged[Stdcall]<nint, uint>)Slot(obj, 2))(obj);
    }

    internal static nint QueryInterface(nint obj, Guid iid)
    {
        nint result;
        return ((delegate* unmanaged[Stdcall]<nint, Guid*, nint*, int>)Slot(obj, 0))(obj, &iid, &result) < 0 ? 0 : result;
    }

    internal static int Call(nint obj, int slot) => ((delegate* unmanaged[Stdcall]<nint, int>)Slot(obj, slot))(obj);
    internal static int SetInt(nint obj, int slot, int value) => ((delegate* unmanaged[Stdcall]<nint, int, int>)Slot(obj, slot))(obj, value);
    internal static int SetPtr(nint obj, int slot, nint value) => ((delegate* unmanaged[Stdcall]<nint, nint, int>)Slot(obj, slot))(obj, value);
    internal static void SetLong(nint obj, int slot, long value) => Check(((delegate* unmanaged[Stdcall]<nint, long, int>)Slot(obj, slot))(obj, value), "Timeline");
    // WinRT Boolean is one byte.
    internal static void SetBool(nint obj, int slot, bool value) => Check(((delegate* unmanaged[Stdcall]<nint, byte, int>)Slot(obj, slot))(obj, value ? (byte)1 : (byte)0), "Enable flag");

    internal static nint GetPtr(nint obj, int slot)
    {
        nint result;
        Check(((delegate* unmanaged[Stdcall]<nint, nint*, int>)Slot(obj, slot))(obj, &result), "Property get");
        return result;
    }

    /// <summary>A method that takes one text and gives an object.</summary>
    internal static nint GetPtr(nint obj, int slot, string argument)
    {
        nint h, result;
        fixed (char* p = argument) Check(WindowsCreateString(p, (uint)argument.Length, &h), "WindowsCreateString");
        try { Check(((delegate* unmanaged[Stdcall]<nint, nint, nint*, int>)Slot(obj, slot))(obj, h, &result), "Call with a text"); }
        finally { WindowsDeleteString(h); }
        return result;
    }

    internal static void SetString(nint obj, int slot, string value)
    {
        nint h;
        fixed (char* p = value) Check(WindowsCreateString(p, (uint)value.Length, &h), "WindowsCreateString");
        try { Check(SetPtr(obj, slot, h), "String property"); }
        finally { WindowsDeleteString(h); }
    }

    internal static nint ActivationFactory(string className, Guid iid)
    {
        nint h, factory;
        fixed (char* p = className) Check(WindowsCreateString(p, (uint)className.Length, &h), "WindowsCreateString");
        try { Check(RoGetActivationFactory(h, &iid, &factory), "RoGetActivationFactory " + className); }
        finally { WindowsDeleteString(h); }
        return factory;
    }

    internal static nint ActivateInstance(string className, Guid iid)
    {
        nint h, inspectable;
        fixed (char* p = className) Check(WindowsCreateString(p, (uint)className.Length, &h), "WindowsCreateString");
        try { Check(RoActivateInstance(h, &inspectable), "RoActivateInstance " + className); }
        finally { WindowsDeleteString(h); }
        try { return QueryInterface(inspectable, iid) is var r and not 0 ? r : throw new InvalidOperationException(className + " QI failed"); }
        finally { Release(inspectable); }
    }

    [LibraryImport("combase.dll")] internal static partial int WindowsCreateString(char* source, uint length, nint* hstring);
    [LibraryImport("combase.dll")] internal static partial int WindowsDeleteString(nint hstring);
    [LibraryImport("combase.dll")] internal static partial int RoGetActivationFactory(nint classId, Guid* iid, nint* factory);
    [LibraryImport("combase.dll")] internal static partial int RoActivateInstance(nint classId, nint* instance);
}
