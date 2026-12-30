using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Vortice.D3DCompiler;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Vortice.Mathematics;
using Color = System.Drawing.Color;

namespace DualSenseWheel;

/// <summary>Draws the wheel into any premultiplied-alpha render target.</summary>
public sealed class Renderer : IDisposable
{
    /// <summary>Drawn area, in wheel radii either side of the centre.</summary>
    public const float Reach = 1.6f;

    [StructLayout(LayoutKind.Sequential)]
    struct Frame
    {
        public float W, H, Cx, Cy, R, Opacity, Glass, Glow;
        public float LightX, LightY, Crest, HasBack;
        public float DropAngle, DropHalf, Drop, Frost;
        public float GrainPx, Highlight, Focus, Bend;
        public float Feather, Ox, Oy, Line;
        public float Ripples, Span, LockAngle, Lock;
    }
    [StructLayout(LayoutKind.Sequential)] struct SpriteData { public float X, Y, W, H, R, G, B, A, Adapt, Lit, P0, P1; }
    [StructLayout(LayoutKind.Sequential)] struct GpuGrain { public float X, Y, Alpha, Shade; }
    sealed record Tex(ID3D11Texture2D Texture, ID3D11ShaderResourceView View, int W, int H) : IDisposable
    {
        public void Dispose() { View.Dispose(); Texture.Dispose(); }
    }

    public ID3D11Device Device { get; }
    public ID3D11DeviceContext Context { get; }
    readonly ID3D11VertexShader _discVs, _grainVs, _spriteVs, _pillVs;
    readonly ID3D11PixelShader _discPs, _grainPs, _spritePs, _pillPs;
    readonly ID3D11Buffer _frame, _sprite, _grains;
    readonly ID3D11ShaderResourceView _grainView, _waterView;
    readonly ID3D11Texture2D _water;
    readonly ID3D11BlendState _blend;
    readonly ID3D11SamplerState _sampler;
    readonly ID3D11RasterizerState _raster;
    readonly Dictionary<string, Tex> _sprites = [];
    readonly GpuGrain[] _upload = new GpuGrain[AllGrains];
    const int AllGrains = Sand.Max + DualSenseWheel.Ambient.Max;
    int _spriteScale;
    /// <summary>The page behind each wheel.</summary>
    sealed class Behind { public ID3D11Texture2D? Tex; public ID3D11ShaderResourceView? View; public int Size; public bool Has; }
    readonly Behind[] _behind = [new(), new(), new()];       // the third is the sentence's
    public bool HasBackdrop => _behind[0].Has;

    /// <summary>Copy the part of the window that lies under one wheel. (x, y) is that wheel's top left corner within it.</summary>
    public void SetBackdrop(int slot, ID3D11Texture2D source, int x, int y, int size)
    {
        var v = _behind[slot];
        if (v.Size != size)
        {
            v.View?.Dispose(); v.Tex?.Dispose();
            v.Tex = Device.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, (uint)size, (uint)size, 1, 0,
                BindFlags.ShaderResource | BindFlags.RenderTarget, miscFlags: ResourceOptionFlags.GenerateMips));
            v.View = Device.CreateShaderResourceView(v.Tex);
            v.Size = size;
        }
        var d = source.Description;
        int l = Math.Max(0, x), t = Math.Max(0, y), r = Math.Min((int)d.Width, x + size), b = Math.Min((int)d.Height, y + size);
        v.Has = r > l && b > t;
        if (!v.Has) return;
        Context.PSUnsetShaderResource(2); Context.VSUnsetShaderResource(2);
        Context.CopySubresourceRegion(v.Tex!, 0, (uint)(l - x), (uint)(t - y), 0, source, 0, new Box(l, t, 0, r, b, 1));
        Context.GenerateMips(v.View!);
    }

    public void ClearBackdrop() { foreach (var v in _behind) v.Has = false; }

    public unsafe Renderer(bool software = false)
    {
        D3D11.D3D11CreateDevice((IDXGIAdapter?)null, software ? DriverType.Warp : DriverType.Hardware, DeviceCreationFlags.BgraSupport,
            [FeatureLevel.Level_11_1, FeatureLevel.Level_11_0], out ID3D11Device? device, out ID3D11DeviceContext? context).CheckError();
        Device = device!; Context = context!;

        using var stream = typeof(Renderer).Assembly.GetManifestResourceStream("Shaders.hlsl")!;
        string source = new StreamReader(stream).ReadToEnd();
        byte[] Build(string entry, string profile) =>
            Compiler.Compile(source, entry, "Shaders.hlsl", profile, ShaderFlags.OptimizationLevel3, EffectFlags.None).ToArray();
        _discVs = Device.CreateVertexShader(Build("DiscVS", "vs_5_0")); _discPs = Device.CreatePixelShader(Build("DiscPS", "ps_5_0"));
        _grainVs = Device.CreateVertexShader(Build("GrainVS", "vs_5_0")); _grainPs = Device.CreatePixelShader(Build("GrainPS", "ps_5_0"));
        _spriteVs = Device.CreateVertexShader(Build("SpriteVS", "vs_5_0")); _spritePs = Device.CreatePixelShader(Build("SpritePS", "ps_5_0"));
        _pillVs = Device.CreateVertexShader(Build("PillVS", "vs_5_0")); _pillPs = Device.CreatePixelShader(Build("PillPS", "ps_5_0"));

        _frame = Device.CreateBuffer(new BufferDescription((uint)sizeof(Frame), BindFlags.ConstantBuffer));
        _sprite = Device.CreateBuffer(new BufferDescription((uint)sizeof(SpriteData), BindFlags.ConstantBuffer));
        _grains = Device.CreateBuffer(new BufferDescription((uint)(sizeof(GpuGrain) * AllGrains), BindFlags.ShaderResource,
            ResourceUsage.Dynamic, CpuAccessFlags.Write, ResourceOptionFlags.BufferStructured, (uint)sizeof(GpuGrain)));
        _grainView = Device.CreateShaderResourceView(_grains);
        _water = Device.CreateTexture2D(new Texture2DDescription(Format.R16G16B16A16_Float, Water.N, Water.N, 1, 1, BindFlags.ShaderResource, ResourceUsage.Dynamic, CpuAccessFlags.Write));
        _waterView = Device.CreateShaderResourceView(_water);
        _blend = Device.CreateBlendState(new BlendDescription(Blend.One, Blend.InverseSourceAlpha, Blend.One, Blend.InverseSourceAlpha));
        _sampler = Device.CreateSamplerState(new SamplerDescription(Filter.MinMagMipLinear, TextureAddressMode.Clamp));
        _raster = Device.CreateRasterizerState(new RasterizerDescription(CullMode.None, FillMode.Solid));
    }

    public void Begin(ID3D11RenderTargetView target)
    {
        Context.ClearRenderTargetView(target, new Color4(0, 0, 0, 0));
        Context.OMSetRenderTargets(target);
    }

    /// <summary>Draw one wheel in the middle of a square whose top left corner is (left, top) in the target.</summary>
    public unsafe void Draw(int slot, int left, int top, int size, float radius, View view, Wheel wheel, Settings s)
    {
        var c = Context;
        float cx = size / 2f, cy = cx;
        var behind = _behind[slot];
        if (!view.Showing) return;

        var f = new Frame
        {
            Ox = left, Oy = top, W = size, H = size, Cx = cx, Cy = cy, R = radius, Opacity = view.Opacity, Glass = s.GlassOpacity, Glow = s.Glow,
            LightX = view.Light.X, LightY = view.Light.Y, Crest = wheel.Ambient.CrestAngle, HasBack = behind.Has ? 1 : 0,
            DropAngle = view.DropAngle, DropHalf = view.DropHalf, Drop = view.Focus, Frost = s.Frost, Bend = s.Refraction, Line = s.SelectionLine, Ripples = s.Ripples, Span = Water.Span,
            LockAngle = view.Locked * MathF.PI / 3, Lock = view.Lock, Feather = 0.12f * s.EdgeSoftness,
            GrainPx = MathF.Max(0.6f, radius * 0.0031f * s.SandGrainSize), Highlight = s.Highlight * (1 + 0.7f * view.Pulse), Focus = view.Focus,
        };
        c.UpdateSubresource(in f, _frame);
        c.RSSetViewport(left, top, size, size);
        c.RSSetState(_raster);
        c.OMSetBlendState(_blend);
        c.VSSetConstantBuffer(0, _frame); c.PSSetConstantBuffer(0, _frame);
        c.VSSetConstantBuffer(1, _sprite); c.PSSetConstantBuffer(1, _sprite);
        c.PSSetSampler(0, _sampler); c.VSSetSampler(0, _sampler);
        if (behind.Has) { c.PSSetShaderResource(2, behind.View!); c.VSSetShaderResource(2, behind.View!); }

        if (view.Opacity > 0)
        {
            var wet = c.Map(_water, 0, MapMode.WriteDiscard, Vortice.Direct3D11.MapFlags.None);
            for (int y = 0; y < Water.N; y++) view.Water.Surface.AsSpan(y * Water.N * 4, Water.N * 4).CopyTo(new Span<Half>((byte*)wet.DataPointer + y * wet.RowPitch, Water.N * 4));
            c.Unmap(_water, 0);
            c.PSSetShaderResource(3, _waterView);
            c.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
            c.VSSetShader(_discVs); c.PSSetShader(_discPs);
            c.DrawInstanced(3, 1, 0, 0);
        }
        c.IASetPrimitiveTopology(PrimitiveTopology.TriangleStrip);
        int total = wheel.Ambient.Count + wheel.Sand.Count;
        if (view.Opacity > 0 && total > 0)
        {
            var dots = wheel.Ambient.Dots;
            for (int i = 0; i < dots.Length; i++) _upload[i] = new GpuGrain { X = dots[i].X, Y = dots[i].Y, Alpha = dots[i].Alpha, Shade = dots[i].Shade };
            var grains = wheel.Sand.Grains;
            for (int i = 0; i < grains.Length; i++)
            {
                ref readonly var g = ref grains[i];
                float t = g.Age / g.Life;
                _upload[dots.Length + i] = new GpuGrain { X = g.X, Y = g.Y, Alpha = MathF.Min(1, (1 - t) * 1.7f) * (0.55f + 0.45f * g.Shade), Shade = g.Shade };
            }
            var map = c.Map(_grains, MapMode.WriteDiscard, Vortice.Direct3D11.MapFlags.None);
            _upload.AsSpan(0, total).CopyTo(new Span<GpuGrain>((void*)map.DataPointer, AllGrains));
            c.Unmap(_grains);
            c.VSSetShader(_grainVs); c.PSSetShader(_grainPs);
            c.VSSetShaderResource(0, _grainView);
            c.DrawInstanced(4, (uint)total, 0, 0);
        }

        c.VSSetShader(_spriteVs); c.PSSetShader(_spritePs);
        int icon = Math.Max(16, (int)MathF.Round(radius * 0.32f));
        if (icon != _spriteScale) { DropSprites(); _spriteScale = icon; }
        if (view.Opacity > 0)
        {
            for (int i = 0; i < 6; i++)
            {
                float a = i * MathF.PI / 3, lit = i == view.Locked ? MathF.Max(view.Lit[i], view.Lock) : view.Lit[i];
                float focus = MathF.Max(view.Focus, 0.6f * view.Lock);
                Pair(p => p.On(wheel.Side)[i]?.Icon ?? Art.Empty, cx + 0.65f * radius * MathF.Sin(a), cy - 0.65f * radius * MathF.Cos(a),
                    view.Opacity * (0.94f + 0.06f * lit - 0.36f * focus * (1 - lit)) * (1 - 0.74f * view.Barred[i]), 0.92f / 2, lit);
            }
            Pair(p => p.Emblem, cx, cy, view.Opacity * 0.95f, 0.80f / 2, 0);

            void Pair(Func<Context, int> which, float x, float y, float opacity, float scale, float lit)
            {
                if (view.Swap < 1) One(view.Previous, 1 - view.Swap);
                One(view.Current, view.Swap);
                void One(int context, float share)
                {
                    int id = which(wheel.Contexts[context]);
                    Sprite("icon" + id, () => Art.Icon(id, icon * 2), x, y, opacity * share, scale, 1, lit);
                }
            }
        }
        float text = MathF.Max(12, radius * 0.088f);
        if (view.LabelOpacity > 0 && view.Label != "")
            Pill("label " + view.Label, () => Art.Label(view.Label, text, Color.White),
                cx, cy + radius * 1.17f, view.LabelOpacity * view.Opacity, 1);
        if (view.MicOpacity > 0)
        {
            var (words, colour) = view.Mic switch
            {
                MicState.Muted => ("Muted", Color.FromArgb(255, 150, 40)),
                MicState.Live => ("Live", Color.White),
                _ => ("Unknown", Color.White),
            };
            Pill("mic" + view.Mic, () => Art.Label(words, text * 0.82f, colour, view.Mic), cx + radius * 1.02f, cy + radius * 1.02f, view.MicOpacity, view.Mic == MicState.Muted ? 0.3f : 1);     // orange only deepens on a light page
        }
    }

    static float PhraseText(float radius) => MathF.Max(14, radius * 0.115f);

    /// <summary>The sentence on its own capsule, in the middle of a square at (left, top).</summary>
    public void DrawPhrase(int left, int top, int size, float radius, string text, float opacity, Settings s)
    {
        var c = Context; var behind = _behind[2];
        var f = new Frame { Ox = left, Oy = top, W = size, H = size, Cx = size / 2f, Cy = size / 2f, R = radius, Opacity = 1, Glass = s.GlassOpacity, Glow = s.Glow,
            LightX = -0.55f, LightY = -0.835f, HasBack = behind.Has ? 1 : 0, Frost = s.Frost, Bend = s.Refraction };
        c.UpdateSubresource(in f, _frame);
        c.RSSetViewport(left, top, size, size);
        if (behind.Has) { c.PSSetShaderResource(2, behind.View!); c.VSSetShaderResource(2, behind.View!); }
        Pill("phrase " + text, () => Art.Label(text, PhraseText(radius), Color.White), size / 2f, size / 2f, opacity, 1);
    }

    /// <summary>A label on its glass capsule.</summary>
    void Pill(string key, Func<Bitmap> make, float cx, float cy, float opacity, float adapt)
    {
        Context.VSSetShader(_pillVs); Context.PSSetShader(_pillPs);
        Sprite(key, make, cx, cy, opacity, 1, adapt, 0);
        Context.VSSetShader(_spriteVs); Context.PSSetShader(_spritePs);
        Sprite(key, make, cx, cy, opacity, 1, adapt, 0);
    }

    void Sprite(string key, Func<Bitmap> make, float cx, float cy, float opacity, float scale, float adapt, float lit)
    {
        var t = Make(key, make);
        float w = t.W * scale, h = t.H * scale;
        // Whole pixels keep unscaled text sharp.
        var d = new SpriteData { X = MathF.Round(cx - w / 2), Y = MathF.Round(cy - h / 2), W = w, H = h, R = opacity, G = opacity, B = opacity, A = opacity, Adapt = adapt, Lit = lit };
        Context.UpdateSubresource(in d, _sprite);
        Context.PSSetShaderResource(1, t.View);
        Context.DrawInstanced(4, 1, 0, 0);
    }

    Tex Make(string key, Func<Bitmap> make)
    {
        if (_sprites.TryGetValue(key, out var t)) return t;
        using var bmp = make();
        return _sprites[key] = Upload(bmp);
    }

    unsafe Tex Upload(Bitmap bmp)
    {
        int w = bmp.Width, h = bmp.Height;
        var data = new uint[w * h];
        var bits = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
        for (int y = 0; y < h; y++) new ReadOnlySpan<uint>((byte*)bits.Scan0 + y * bits.Stride, w).CopyTo(data.AsSpan(y * w));
        bmp.UnlockBits(bits);
        var tex = Device.CreateTexture2D(data, Format.B8G8R8A8_UNorm, (uint)w, (uint)h, 1, 1, BindFlags.ShaderResource,
            ResourceOptionFlags.None, ResourceUsage.Immutable, CpuAccessFlags.None);
        return new Tex(tex, Device.CreateShaderResourceView(tex), w, h);
    }

    void DropSprites()
    {
        foreach (var t in _sprites.Values) t.Dispose();
        _sprites.Clear();
    }

    public void Dispose()
    {
        DropSprites();
        foreach (var v in _behind) { v.View?.Dispose(); v.Tex?.Dispose(); }
        foreach (IDisposable d in new IDisposable[] { _raster, _sampler, _blend, _waterView, _water, _grainView, _grains, _sprite, _frame, _discVs, _discPs, _grainVs, _grainPs, _spriteVs, _spritePs, _pillVs, _pillPs, Context, Device }) d.Dispose();
    }
}
