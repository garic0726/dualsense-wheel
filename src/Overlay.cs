using System.ComponentModel;
using System.Runtime.InteropServices;
using Vortice.Direct3D11;
using Vortice.DirectComposition;
using Vortice.DXGI;

namespace DualSenseWheel;

/// <summary>A see-through window that mouse and keyboard pass straight through.</summary>
public sealed class Overlay : IDisposable
{
    const string Class = "DualSenseWheelOverlay";
    static readonly Native.WndProc Proc = Native.DefWindowProc;
    static bool _registered;

    readonly Renderer _renderer = new();
    readonly IDXGISwapChain1 _swap;
    readonly IDCompositionDevice _comp;
    readonly IDCompositionTarget _target;
    readonly IDCompositionVisual _visual;
    ID3D11RenderTargetView? _rtv;
    int _w = 64, _h = 64;
    (int, int, int, int) _place;
    bool _shown;
    Capture? _capture;
    nint _refused;
    (int, int, int, int, int, int) _copied;
    double _asked;

    public nint Handle { get; }

    public Overlay()
    {
        nint inst = Marshal.GetHINSTANCE(typeof(Overlay).Module);
        if (!_registered)
        {
            var wc = new Native.WNDCLASSEX { cbSize = Marshal.SizeOf<Native.WNDCLASSEX>(), lpfnWndProc = Marshal.GetFunctionPointerForDelegate(Proc), hInstance = inst, lpszClassName = Class };
            if (Native.RegisterClassEx(ref wc) == 0) throw new Win32Exception();
            _registered = true;
        }
        Handle = Native.CreateWindowEx(
            Native.EX_TOPMOST | Native.EX_TRANSPARENT | Native.EX_LAYERED | Native.EX_NOACTIVATE | Native.EX_TOOLWINDOW | Native.EX_NOREDIRECTIONBITMAP,
            Class, "DualSense Wheel", Native.WS_POPUP, 0, 0, _w, _h, 0, 0, inst, 0);
        if (Handle == 0) throw new Win32Exception();
        Native.SetLayeredWindowAttributes(Handle, 0, 255, 2);

        using var dxgi = _renderer.Device.QueryInterface<IDXGIDevice1>();
        dxgi.MaximumFrameLatency = 1;
        using var adapter = dxgi.GetParent<IDXGIAdapter>();
        using var factory = adapter.GetParent<IDXGIFactory2>();
        _swap = factory.CreateSwapChainForComposition(_renderer.Device, new SwapChainDescription1((uint)_w, (uint)_h,
            swapEffect: SwapEffect.FlipSequential, alphaMode: Vortice.DXGI.AlphaMode.Premultiplied), null);
        _comp = DComp.DCompositionCreateDevice<IDCompositionDevice>(dxgi);
        _comp.CreateTargetForHwnd(Handle, true, out _target!).CheckError();
        _visual = _comp.CreateVisual();
        _visual.SetContent(_swap).CheckError();
        _target.SetRoot(_visual).CheckError();
        _comp.Commit().CheckError();
    }

    /// <summary>Where a wheel goes over a window. The disc is kept fully inside it, and the two never overlap.</summary>
    public static (float Cx, float Cy, float R) Layout(int left, int top, int width, int height, Settings s, Side side = Side.Right)
    {
        float r = MathF.Min(height * s.Diameter, width * 0.9f) / 2;
        if (s.LeftWheel) r = MathF.Min(r, width / 4.7f);
        float cx = Math.Clamp(width * (side == Side.Right ? s.CentreX : s.LeftCentreX), r * 1.06f, MathF.Max(r * 1.06f, width - r * 1.06f));
        if (s.LeftWheel) cx = side == Side.Right ? MathF.Max(cx, width / 2f + r * 1.12f) : MathF.Min(cx, width / 2f - r * 1.12f);
        float cy = Math.Clamp(height * s.CentreY, r * 1.06f, MathF.Max(r * 1.06f, height - r * 1.06f));
        return (left + cx, top + cy, r);
    }

    /// <summary>Start or stop looking at the window behind the glass (0 = none). Without it the glass is only tinted.</summary>
    public void Watch(nint window)
    {
        if ((_capture?.Window ?? 0) == window || (window != 0 && window == _refused)) return;
        _capture?.Dispose(); _capture = null; _renderer.ClearBackdrop(); _refused = 0;
        if (window == 0) return;
        try { _capture = new Capture(_renderer.Device, window); _asked = Clock.Now; }
        catch (Exception e) when (e is COMException or EntryPointNotFoundException or DllNotFoundException or InvalidCastException or ArgumentException or UnauthorizedAccessException or NotImplementedException)
        { _refused = window; Log.Once("capture", "No live picture of the window; plain tinted glass instead: " + e.Message); }
    }
    public bool Watching => _capture != null;
    public bool HasBackdrop => _renderer.HasBackdrop;
    bool _fresh;

    /// <summary>The first picture is still on its way. Waiting a few milliseconds avoids a flash of plain glass.</summary>
    public bool Waiting()
    {
        if (_capture == null) return false;
        _fresh |= _capture.Update();
        return _capture.Latest == null && Clock.Now - _asked < 0.15;
    }

    /// <param name="left">Left edge of the window behind, on the screen.</param>
    /// <param name="top">Its top edge.</param>
    public void Draw(ReadOnlySpan<(float Cx, float Cy, float R)> at, int left, int top, View[] views, Wheel[] wheels, Phrase phrase, Settings s)
    {
        // One window spans both wheels, so they always move and appear together.
        Span<(int X, int Y, int Size)> box = stackalloc (int, int, int)[at.Length];
        int x0 = int.MaxValue, y0 = int.MaxValue, x1 = int.MinValue, y1 = int.MinValue;
        for (int i = 0; i < at.Length; i++)
        {
            int size = Math.Max(64, (int)MathF.Ceiling(at[i].R * Renderer.Reach * 2));
            box[i] = ((int)MathF.Round(at[i].Cx - size / 2f), (int)MathF.Round(at[i].Cy - size / 2f), size);
            x0 = Math.Min(x0, box[i].X); y0 = Math.Min(y0, box[i].Y);
            x1 = Math.Max(x1, box[i].X + size); y1 = Math.Max(y1, box[i].Y + size);
        }
        int w = x1 - x0, h = y1 - y0;
        if (w != _w || h != _h || _rtv == null)
        {
            _rtv?.Dispose(); _rtv = null;
            _renderer.Context.OMSetRenderTargets((ID3D11RenderTargetView?)null!);
            _renderer.Context.Flush();
            _swap.ResizeBuffers(2, (uint)w, (uint)h, Format.Unknown, SwapChainFlags.None).CheckError();
            using var back = _swap.GetBuffer<ID3D11Texture2D>(0);
            _rtv = _renderer.Device.CreateRenderTargetView(back);
            (_w, _h) = (w, h);
        }
        // The sentence goes between the wheels, or above them when the longest one would not fit there.
        // Decided by the window alone, so it never jumps while you choose.
        bool say = phrase.Opacity > 0 && at.Length > 1;
        (int X, int Y, int Size) word = default;
        if (say)
        {
            float r = at[0].R, gap = at[0].Cx - at[1].Cx - 2.3f * r, midY = at[0].Cy;
            if (gap < 2.5f * r) midY = MathF.Max(top + 0.15f * r, midY - 1.32f * r);
            word = ((int)MathF.Round((at[0].Cx + at[1].Cx) / 2) - box[0].Size / 2, (int)MathF.Round(midY) - box[0].Size / 2, box[0].Size);
        }
        if (_capture != null)
        {
            _fresh |= _capture.Update();
            var part = (x0 - left, y0 - top, w, h, at.Length, say ? word.Y : int.MinValue);
            if (_capture.Latest is { } page && (_fresh || part != _copied || !_renderer.HasBackdrop))
            {
                for (int i = 0; i < at.Length; i++) _renderer.SetBackdrop(i, page, box[i].X - left, box[i].Y - top, box[i].Size);
                if (say) _renderer.SetBackdrop(2, page, word.X - left, word.Y - top, word.Size);
                _copied = part; _fresh = false;
            }
        }
        _renderer.Begin(_rtv);
        for (int i = 0; i < at.Length; i++) _renderer.Draw(i, box[i].X - x0, box[i].Y - y0, box[i].Size, at[i].R, views[i], wheels[i], s);
        if (say) _renderer.DrawPhrase(word.X - x0, word.Y - y0, word.Size, at[0].R, phrase.Text, phrase.Opacity * views[0].Opacity, s);
        _swap.Present(1, PresentFlags.None).CheckError();

        var place = (x0, y0, w, h);
        if (!_shown || place != _place)
        {
            Native.SetWindowPos(Handle, -1, x0, y0, w, h, Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW);
            _place = place; _shown = true;
        }
    }

    public void Hide()
    {
        if (!_shown) return;
        Native.ShowWindow(Handle, 0);
        _shown = false;
    }

    public void Dispose()
    {
        _capture?.Dispose();
        _rtv?.Dispose(); _visual.Dispose(); _target.Dispose(); _comp.Dispose(); _swap.Dispose(); _renderer.Dispose();
        Native.DestroyWindow(Handle);
    }
}
