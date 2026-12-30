using System.Runtime.InteropServices;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace DualSenseWheel;

/// <summary>
/// A live picture of one window, for the glass to bend. It stays in graphics memory, is never saved or sent,
/// and only runs while the wheel is open. Windows.Graphics.Capture is called directly, so no extra package is needed.
/// </summary>
public sealed unsafe class Capture : IDisposable
{
    [DllImport("combase.dll")] static extern int WindowsCreateString([MarshalAs(UnmanagedType.LPWStr)] string s, int length, out nint h);
    [DllImport("combase.dll")] static extern int WindowsDeleteString(nint h);
    [DllImport("combase.dll")] static extern int RoGetActivationFactory(nint name, in Guid iid, out nint factory);
    [DllImport("d3d11.dll")] static extern int CreateDirect3D11DeviceFromDXGIDevice(nint dxgi, out nint device);

    static readonly Guid ItemInterop = new("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356"), Item = new("79C3F95B-31F7-4EC2-A464-632EF5D30760"),
        PoolStatics2 = new("589B103F-6BBC-5DF5-A991-02E28B3B66D5"), Device = new("A37624AB-8D5F-4650-9D3E-9EAE3D9BC670"),
        Session2 = new("2C39AE40-7D2E-5044-804E-8B6799D4CF9E"), Session3 = new("F2CDD966-22AE-5EA1-9596-3A289344C3BE"),
        SurfaceAccess = new("A9B3D012-3DF2-4EE3-B8D1-8695F457D3C1"), Texture = new("6F15AAF2-D208-4E89-9AB4-489535D34F9C"),
        Closable = new("30D5A829-7FA4-4026-83BB-D75BAE4EA99E");
    const int Bgra8 = 87;

    nint _device, _item, _pool, _session, _frame;
    long _size;                 // width in the low half, height in the high half

    public nint Window { get; }
    public ID3D11Texture2D? Latest { get; private set; }

    static void Ok(int hr) => Marshal.ThrowExceptionForHR(hr);
    static void** Table(nint p) => *(void***)p;
    static nint As(nint p, in Guid iid) { Ok(Marshal.QueryInterface(p, in iid, out nint q)); return q; }
    static void Drop(ref nint p) { if (p != 0) Marshal.Release(p); p = 0; }
    static nint Factory(string name, in Guid iid)
    {
        Ok(WindowsCreateString(name, name.Length, out nint h));
        try { Ok(RoGetActivationFactory(h, in iid, out nint f)); return f; } finally { WindowsDeleteString(h); }
    }

    public Capture(ID3D11Device device, nint window)
    {
        Window = window;
        nint interop = 0, statics = 0, raw = 0;
        try
        {
            using (var mt = device.QueryInterface<ID3D11Multithread>()) mt.SetMultithreadProtected(true);
            using (var dxgi = device.QueryInterface<IDXGIDevice>()) Ok(CreateDirect3D11DeviceFromDXGIDevice(dxgi.NativePointer, out raw));
            _device = As(raw, Device);
            interop = Factory("Windows.Graphics.Capture.GraphicsCaptureItem", ItemInterop);
            nint item; var iid = Item;
            Ok(((delegate* unmanaged<nint, nint, Guid*, nint*, int>)Table(interop)[3])(interop, window, &iid, &item)); _item = item;
            long size; Ok(((delegate* unmanaged<nint, long*, int>)Table(_item)[7])(_item, &size)); _size = size;
            statics = Factory("Windows.Graphics.Capture.Direct3D11CaptureFramePool", PoolStatics2);
            nint pool; Ok(((delegate* unmanaged<nint, nint, int, int, long, nint*, int>)Table(statics)[6])(statics, _device, Bgra8, 2, _size, &pool)); _pool = pool;
            nint session; Ok(((delegate* unmanaged<nint, nint, nint*, int>)Table(_pool)[10])(_pool, _item, &session)); _session = session;
            Switch(Session2, "mouse pointer");
            Switch(Session3, "capture border");
            Ok(((delegate* unmanaged<nint, int>)Table(_session)[6])(_session));
        }
        catch { Dispose(); throw; }
        finally { Drop(ref interop); Drop(ref statics); Drop(ref raw); }
    }

    /// <summary>Turn off one optional extra. Older Windows versions may not offer the switch.</summary>
    void Switch(in Guid iid, string what)
    {
        if (Marshal.QueryInterface(_session, in iid, out nint s) != 0) return;
        int hr = ((delegate* unmanaged<nint, byte, int>)Table(s)[7])(s, 0);
        if (hr != 0) Log.Once("capture " + what, $"Windows kept the {what} on (0x{hr:X8})");
        Marshal.Release(s);
    }

    /// <summary>Take the newest frame, if the window has changed. True when <see cref="Latest"/> is new.</summary>
    public bool Update()
    {
        bool fresh = false;
        while (true)
        {
            nint next; Ok(((delegate* unmanaged<nint, nint*, int>)Table(_pool)[7])(_pool, &next));
            if (next == 0) return fresh;
            CloseFrame();
            _frame = next; fresh = true;
            nint surface; Ok(((delegate* unmanaged<nint, nint*, int>)Table(_frame)[6])(_frame, &surface));
            nint access = 0;
            try
            {
                access = As(surface, SurfaceAccess);
                nint tex; var iid = Texture;
                Ok(((delegate* unmanaged<nint, Guid*, nint*, int>)Table(access)[3])(access, &iid, &tex));
                Latest = new ID3D11Texture2D(tex);
            }
            finally { Drop(ref access); Drop(ref surface); }
            long size; Ok(((delegate* unmanaged<nint, long*, int>)Table(_frame)[8])(_frame, &size));
            if (size != _size && (int)size > 0 && (int)(size >> 32) > 0)
            {
                _size = size;
                Ok(((delegate* unmanaged<nint, nint, int, int, long, int>)Table(_pool)[6])(_pool, _device, Bgra8, 2, _size));
            }
        }
    }

    static void Close(nint p)
    {
        if (p == 0 || Marshal.QueryInterface(p, in Closable, out nint c) != 0) return;
        ((delegate* unmanaged<nint, int>)Table(c)[6])(c);
        Marshal.Release(c);
    }
    void CloseFrame() { Latest?.Dispose(); Latest = null; Close(_frame); Drop(ref _frame); }

    public void Dispose()
    {
        CloseFrame();
        Close(_session); Drop(ref _session);
        Close(_pool); Drop(ref _pool);
        Drop(ref _item); Drop(ref _device);
    }
}
