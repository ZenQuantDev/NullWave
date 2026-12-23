using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Threading;
using Serilog;

namespace NullWave.Services;

/// <summary>
/// Windows System Media Transport Controls for the main window, over raw COM vtable calls (no Windows TFM, no package).
/// Interface IIDs and vtable slots were checked on 2026-12-07 against C:\Windows\System32\WinMetadata\Windows.Media.winmd
/// and Windows.Storage.winmd (slot = 6 + method index, after IInspectable), the interop IID against Microsoft's
/// CsWinRT projection (Microsoft.Windows.SDK.NET, WinRT.Interop.ISystemMediaTransportControlsInterop), and the two
/// TypedEventHandler IIDs with the WinRT pinterface algorithm, cross-checked with the .NET Framework WinRT projection.
/// All calls run on the UI thread; button events arrive on a system thread and are forwarded as is.
/// </summary>
[SupportedOSPlatform("windows")]
internal sealed unsafe partial class SmtcMediaControls : IMediaControlsBackend
{
    private static readonly Guid IID_SmtcInterop = new("ddb0472d-c911-4a1f-86d9-dc3d71a95f5a");
    private static readonly Guid IID_Smtc = new("99fa3ff4-1742-42a6-902e-087d41f965ec");
    private static readonly Guid IID_Smtc2 = new("ea98d2f6-7f3c-4af2-a586-72889808efb1");
    private static readonly Guid IID_MusicProperties2 = new("00368462-97d3-44b9-b00f-008afcefaf18");
    private static readonly Guid IID_TimelineProperties = new("5125316a-c3a2-475b-8507-93534dc88f15");
    private static readonly Guid IID_RandomAccessStream = new("905a0fe1-bc53-11df-8c49-001e4fc686da");
    private static readonly Guid IID_StreamReferenceStatics = new("857309dc-3fbf-4e7d-986f-ef3b1a07a964");
    // TypedEventHandler<SystemMediaTransportControls, SystemMediaTransportControlsButtonPressedEventArgs>
    internal static readonly Guid IID_ButtonPressedHandler = new("0557e996-7b23-5bae-aa81-ea0d671143a4");
    // TypedEventHandler<SystemMediaTransportControls, PlaybackPositionChangeRequestedEventArgs>
    internal static readonly Guid IID_PositionRequestedHandler = new("44e34f15-bdc0-50a7-ace4-39e91fb753f1");
    private static readonly Guid IID_IUnknown = new("00000000-0000-0000-c000-000000000046");
    private static readonly Guid IID_IAgileObject = new("94ea2b94-e9cc-49e0-c0ff-ee64ca8f5b90");

    private const int MaxCoverBytes = 8 * 1024 * 1024;

    // ISystemMediaTransportControls slots
    private const int Smtc_put_PlaybackStatus = 7, Smtc_get_DisplayUpdater = 8, Smtc_put_IsEnabled = 11, Smtc_put_IsPlayEnabled = 13,
        Smtc_put_IsStopEnabled = 15, Smtc_put_IsPauseEnabled = 17, Smtc_put_IsPreviousEnabled = 25, Smtc_put_IsNextEnabled = 27,
        Smtc_add_ButtonPressed = 32, Smtc_remove_ButtonPressed = 33;
    // ISystemMediaTransportControls2
    private const int Smtc2_UpdateTimelineProperties = 12, Smtc2_add_PositionRequested = 13, Smtc2_remove_PositionRequested = 14;
    // ISystemMediaTransportControlsDisplayUpdater
    private const int Upd_put_Type = 7, Upd_put_Thumbnail = 11, Upd_get_MusicProperties = 12, Upd_ClearAll = 16, Upd_Update = 17;
    // IMusicDisplayProperties / IMusicDisplayProperties2
    private const int Music_put_Title = 7, Music_put_Artist = 11, Music2_put_AlbumTitle = 7;
    // ISystemMediaTransportControlsTimelineProperties
    private const int Tl_put_StartTime = 7, Tl_put_EndTime = 9, Tl_put_MinSeekTime = 11, Tl_put_MaxSeekTime = 13, Tl_put_Position = 15;
    private const int MediaPlaybackType_Music = 1;

    private readonly Action<MediaButton?, TimeSpan?> _onButton;
    private nint _smtc, _smtc2, _updater, _timeline, _buttonHandler, _positionHandler;
    private long _buttonToken, _positionToken;
    private (Guid?, string, string, string?, string?)? _shown;

    /// <summary>Connects to the media controls of Windows. Needs the handle of the main window.</summary>
    public static SmtcMediaControls Create(nint hwnd, Action<MediaButton?, TimeSpan?> onButton)
        => hwnd == 0 ? throw new InvalidOperationException("no main window handle") : new SmtcMediaControls(hwnd, onButton);

    private SmtcMediaControls(nint hwnd, Action<MediaButton?, TimeSpan?> onButton)
    {
        _onButton = onButton;
        try
        {
            var interop = ActivationFactory("Windows.Media.SystemMediaTransportControls", IID_SmtcInterop);
            try
            {
                var iid = IID_Smtc;
                nint smtc;
                // ISystemMediaTransportControlsInterop::GetForWindow(HWND, REFIID, void**), first method after IInspectable.
                Check(((delegate* unmanaged[Stdcall]<nint, nint, Guid*, nint*, int>)Slot(interop, 6))(interop, hwnd, &iid, &smtc), "GetForWindow");
                _smtc = smtc;
            }
            finally { Release(interop); }

            _updater = GetPtr(_smtc, Smtc_get_DisplayUpdater);
            _smtc2 = QueryInterface(_smtc, IID_Smtc2);

            SetBool(_smtc, Smtc_put_IsEnabled, true);
            SetBool(_smtc, Smtc_put_IsPlayEnabled, true);
            SetBool(_smtc, Smtc_put_IsPauseEnabled, true);
            SetBool(_smtc, Smtc_put_IsStopEnabled, true);

            _buttonHandler = Handler.Create(IID_ButtonPressedHandler, OnButtonPressed);
            _buttonToken = AddHandler(_smtc, Smtc_add_ButtonPressed, _buttonHandler);
            if (_smtc2 != 0)
            {
                _positionHandler = Handler.Create(IID_PositionRequestedHandler, OnPositionRequested);
                _positionToken = AddHandler(_smtc2, Smtc2_add_PositionRequested, _positionHandler);
                _timeline = ActivateInstance("Windows.Media.SystemMediaTransportControlsTimelineProperties", IID_TimelineProperties);
            }
            Log.Information("[MediaControls] SMTC registered for the main window");
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>Tells Windows what is playing. <paramref name="positionOnly"/>: only the time moved on.</summary>
    public void Update(MediaSnapshot s, bool positionOnly, bool seeked)
    {
        if (_smtc == 0) return;
        if (!positionOnly)
        {
            Check(SetInt(_smtc, Smtc_put_PlaybackStatus, MediaControlsMap.SmtcStatus(s)), "PlaybackStatus");
            SetBool(_smtc, Smtc_put_IsNextEnabled, s.HasTrack);
            SetBool(_smtc, Smtc_put_IsPreviousEnabled, s.HasTrack);
            var shown = (s.TrackId, s.Title, s.Artist, s.Album, s.ArtPath);
            if (_shown != shown)
            {
                ShowMetadata(s);
                _shown = shown; // after the calls, so a failed one is retried on the next update
            }
        }
        if (_timeline != 0 && s.HasTrack) UpdateTimeline(s);
    }

    private void ShowMetadata(MediaSnapshot s)
    {
        Check(Call(_updater, Upd_ClearAll), "ClearAll");
        if (s.HasTrack)
        {
            // MusicProperties is only readable once Type is Music, and ClearAll resets Type, so fetch it each time.
            Check(SetInt(_updater, Upd_put_Type, MediaPlaybackType_Music), "Type");
            var music = GetPtr(_updater, Upd_get_MusicProperties);
            var music2 = QueryInterface(music, IID_MusicProperties2);
            try
            {
                SetString(music, Music_put_Title, s.Title);
                SetString(music, Music_put_Artist, s.Artist);
                if (music2 != 0) SetString(music2, Music2_put_AlbumTitle, s.Album ?? "");
            }
            finally { Release(music2); Release(music); }
            var thumb = Thumbnail(s.ArtPath);
            try { if (thumb != 0) Check(SetPtr(_updater, Upd_put_Thumbnail, thumb), "Thumbnail"); }
            finally { Release(thumb); }
        }
        Check(Call(_updater, Upd_Update), "Update");
    }

    private void UpdateTimeline(MediaSnapshot s)
    {
        SetLong(_timeline, Tl_put_StartTime, 0);
        SetLong(_timeline, Tl_put_EndTime, s.Duration.Ticks);
        SetLong(_timeline, Tl_put_MinSeekTime, 0);
        SetLong(_timeline, Tl_put_MaxSeekTime, s.CanSeek ? s.Duration.Ticks : 0);
        SetLong(_timeline, Tl_put_Position, s.Position.Ticks);
        Check(SetPtr(_smtc2, Smtc2_UpdateTimelineProperties, _timeline), "UpdateTimelineProperties");
    }

    /// <summary>The cover as an in-memory IRandomAccessStreamReference (no file handle stays open), or 0.</summary>
    private static nint Thumbnail(string? path)
    {
        try
        {
            if (path == null || !File.Exists(path) || new FileInfo(path).Length is 0 or > MaxCoverBytes) return 0;
            var bytes = File.ReadAllBytes(path);
            nint stream, ras = 0, statics = 0, reference = 0;
            fixed (byte* p = bytes) stream = SHCreateMemStream(p, (uint)bytes.Length); // copies the bytes
            if (stream == 0) return 0;
            try
            {
                var iid = IID_RandomAccessStream;
                Check(CreateRandomAccessStreamOverStream(stream, 0 /*BSOS_DEFAULT*/, &iid, &ras), "CreateRandomAccessStreamOverStream");
                statics = ActivationFactory("Windows.Storage.Streams.RandomAccessStreamReference", IID_StreamReferenceStatics);
                // IRandomAccessStreamReferenceStatics::CreateFromStream
                Check(((delegate* unmanaged[Stdcall]<nint, nint, nint*, int>)Slot(statics, 8))(statics, ras, &reference), "CreateFromStream");
                return reference;
            }
            finally { Release(stream); Release(ras); Release(statics); }
        }
        catch (Exception ex)
        {
            Log.Debug(ex, "[MediaControls] Cover thumbnail skipped for {Path}", path);
            return 0;
        }
    }

    private void OnButtonPressed(nint args)
    {
        int button;
        // ISystemMediaTransportControlsButtonPressedEventArgs::get_Button
        if (((delegate* unmanaged[Stdcall]<nint, int*, int>)Slot(args, 6))(args, &button) < 0) return;
        if (MediaControlsMap.FromSmtcButton(button) is { } b) _onButton(b, null);
    }

    private void OnPositionRequested(nint args)
    {
        long ticks;
        // IPlaybackPositionChangeRequestedEventArgs::get_RequestedPlaybackPosition (TimeSpan = 100 ns ticks)
        if (((delegate* unmanaged[Stdcall]<nint, long*, int>)Slot(args, 6))(args, &ticks) < 0) return;
        _onButton(null, TimeSpan.FromTicks(Math.Max(0, ticks)));
    }

    public void Dispose()
    {
        try
        {
            if (_buttonToken != 0) ((delegate* unmanaged[Stdcall]<nint, long, int>)Slot(_smtc, Smtc_remove_ButtonPressed))(_smtc, _buttonToken);
            if (_positionToken != 0) ((delegate* unmanaged[Stdcall]<nint, long, int>)Slot(_smtc2, Smtc2_remove_PositionRequested))(_smtc2, _positionToken);
            if (_smtc != 0) SetBool(_smtc, Smtc_put_IsEnabled, false);
        }
        catch (Exception ex) { Log.Debug(ex, "[MediaControls] SMTC teardown"); }
        _buttonToken = _positionToken = 0;
        foreach (var p in new[] { _timeline, _updater, _smtc2, _smtc, _buttonHandler, _positionHandler }) Release(p);
        _timeline = _updater = _smtc2 = _smtc = _buttonHandler = _positionHandler = 0;
    }

    // ---- COM helpers ----

    private static void* Slot(nint obj, int index) => (*(void***)obj)[index];

    private static void Check(int hr, string what)
    {
        if (hr < 0) throw new COMException($"{what} failed (0x{hr:X8})", hr);
    }

    private static void Release(nint obj)
    {
        if (obj != 0) ((delegate* unmanaged[Stdcall]<nint, uint>)Slot(obj, 2))(obj);
    }

    private static nint QueryInterface(nint obj, Guid iid)
    {
        nint result;
        return ((delegate* unmanaged[Stdcall]<nint, Guid*, nint*, int>)Slot(obj, 0))(obj, &iid, &result) < 0 ? 0 : result;
    }

    private static int Call(nint obj, int slot) => ((delegate* unmanaged[Stdcall]<nint, int>)Slot(obj, slot))(obj);
    private static int SetInt(nint obj, int slot, int value) => ((delegate* unmanaged[Stdcall]<nint, int, int>)Slot(obj, slot))(obj, value);
    private static int SetPtr(nint obj, int slot, nint value) => ((delegate* unmanaged[Stdcall]<nint, nint, int>)Slot(obj, slot))(obj, value);
    private static void SetLong(nint obj, int slot, long value) => Check(((delegate* unmanaged[Stdcall]<nint, long, int>)Slot(obj, slot))(obj, value), "Timeline");
    // WinRT Boolean is one byte.
    private static void SetBool(nint obj, int slot, bool value) => Check(((delegate* unmanaged[Stdcall]<nint, byte, int>)Slot(obj, slot))(obj, value ? (byte)1 : (byte)0), "Enable flag");

    private static nint GetPtr(nint obj, int slot)
    {
        nint result;
        Check(((delegate* unmanaged[Stdcall]<nint, nint*, int>)Slot(obj, slot))(obj, &result), "Property get");
        return result;
    }

    private static long AddHandler(nint obj, int slot, nint handler)
    {
        long token; // EventRegistrationToken
        Check(((delegate* unmanaged[Stdcall]<nint, nint, long*, int>)Slot(obj, slot))(obj, handler, &token), "Event add");
        return token;
    }

    private static void SetString(nint obj, int slot, string value)
    {
        nint h;
        fixed (char* p = value) Check(WindowsCreateString(p, (uint)value.Length, &h), "WindowsCreateString");
        try { Check(SetPtr(obj, slot, h), "String property"); }
        finally { WindowsDeleteString(h); }
    }

    private static nint ActivationFactory(string className, Guid iid)
    {
        nint h, factory;
        fixed (char* p = className) Check(WindowsCreateString(p, (uint)className.Length, &h), "WindowsCreateString");
        try { Check(RoGetActivationFactory(h, &iid, &factory), "RoGetActivationFactory " + className); }
        finally { WindowsDeleteString(h); }
        return factory;
    }

    private static nint ActivateInstance(string className, Guid iid)
    {
        nint h, inspectable;
        fixed (char* p = className) Check(WindowsCreateString(p, (uint)className.Length, &h), "WindowsCreateString");
        try { Check(RoActivateInstance(h, &inspectable), "RoActivateInstance " + className); }
        finally { WindowsDeleteString(h); }
        try { return QueryInterface(inspectable, iid) is var r and not 0 ? r : throw new InvalidOperationException(className + " QI failed"); }
        finally { Release(inspectable); }
    }

    [LibraryImport("combase.dll")] private static partial int WindowsCreateString(char* source, uint length, nint* hstring);
    [LibraryImport("combase.dll")] private static partial int WindowsDeleteString(nint hstring);
    [LibraryImport("combase.dll")] private static partial int RoGetActivationFactory(nint classId, Guid* iid, nint* factory);
    [LibraryImport("combase.dll")] private static partial int RoActivateInstance(nint classId, nint* instance);
    [LibraryImport("shlwapi.dll")] private static partial nint SHCreateMemStream(byte* data, uint size);
    [LibraryImport("shcore.dll")] private static partial int CreateRandomAccessStreamOverStream(nint stream, int options, Guid* iid, nint* result);

    /// <summary>
    /// A minimal native COM object for a WinRT TypedEventHandler: IUnknown + Invoke, agile (IAgileObject) so the
    /// event source calls it directly from its own thread. Layout: [vtable*][GCHandle to the callback][IID][refcount].
    /// </summary>
    private static class Handler
    {
        private struct Ccw { public void** Vtbl; public nint Callback; public Guid Iid; public int Refs; }

        private static readonly void** Vtbl = CreateVtbl();

        /// <summary>Wraps a C# callback in an object that Windows can call.</summary>
        public static nint Create(Guid iid, Action<nint> invoke)
        {
            var c = (Ccw*)NativeMemory.Alloc((nuint)sizeof(Ccw));
            c->Vtbl = Vtbl;
            c->Callback = GCHandle.ToIntPtr(GCHandle.Alloc(invoke));
            c->Iid = iid;
            c->Refs = 1;
            return (nint)c;
        }

        private static void** CreateVtbl()
        {
            var v = (void**)NativeMemory.Alloc(4, (nuint)sizeof(void*)); // process lifetime
            v[0] = (delegate* unmanaged[Stdcall]<Ccw*, Guid*, nint*, int>)&QueryInterface;
            v[1] = (delegate* unmanaged[Stdcall]<Ccw*, uint>)&AddRef;
            v[2] = (delegate* unmanaged[Stdcall]<Ccw*, uint>)&Release;
            v[3] = (delegate* unmanaged[Stdcall]<Ccw*, nint, nint, int>)&Invoke;
            return v;
        }

        [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
        private static int QueryInterface(Ccw* c, Guid* iid, nint* ppv)
        {
            if (*iid == c->Iid || *iid == IID_IUnknown || *iid == IID_IAgileObject)
            {
                Interlocked.Increment(ref c->Refs);
                *ppv = (nint)c;
                return 0;
            }
            *ppv = 0;
            return unchecked((int)0x80004002); // E_NOINTERFACE
        }

        [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
        private static uint AddRef(Ccw* c) => (uint)Interlocked.Increment(ref c->Refs);

        [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
        private static uint Release(Ccw* c)
        {
            var left = Interlocked.Decrement(ref c->Refs);
            if (left == 0)
            {
                GCHandle.FromIntPtr(c->Callback).Free();
                NativeMemory.Free(c);
            }
            return (uint)left;
        }

        [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
        private static int Invoke(Ccw* c, nint sender, nint args)
        {
            try { ((Action<nint>)GCHandle.FromIntPtr(c->Callback).Target!)(args); }
            catch (Exception ex) { Log.Debug(ex, "[MediaControls] SMTC event handler failed"); }
            return 0;
        }
    }
}
