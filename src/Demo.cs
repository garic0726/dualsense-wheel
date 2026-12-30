using System.Drawing;
using System.Drawing.Imaging;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace DualSenseWheel;

/// <summary>Scripted stick movement rendered offline to PNG files. No controller, window or ChatGPT involved.</summary>
public static class Demo
{
    /// <summary>name, stick script (seconds -> x, y), moments to save.</summary>
    static readonly (string Name, Func<double, (float, float)> Stick, double[] Shots, Buttons Open)[] Scenes =
    [
        ("rest", t => (0, 0), [1.0], Buttons.Up),
        ("slow", t => Polar(t < 0.3 ? t / 0.3 : 1, 360 * t / 4), [1.0, 3.0], Buttons.Up),
        ("flick", t => t < 0.15 ? (0, 0) : Polar(Math.Min(1, (t - 0.15) / 0.05), 200 + 210 * Math.Clamp((t - 0.2) / 0.16, 0, 1)), [0.30, 0.38, 0.55, 0.9], Buttons.Up),
        ("reverse", t => Polar(Math.Min(1, t / 0.05), t < 0.3 ? 200 * t / 0.3 - 60 : 140 - 160 * Math.Min(1, (t - 0.3) / 0.2)), [0.38, 0.5], Buttons.Up),
        ("hold", t => Polar(Math.Min(1, t / 0.08), 60), [0.12, 0.5, 2.0], Buttons.Up),
        ("ripples", t => t < 0.3 ? (0, 0) : Polar(Math.Min(1, (t - 0.3) / 0.06), 60 + 120 * Math.Clamp((t - 0.7) / 0.25, 0, 1)), [0.15, 0.45, 0.6, 0.9, 1.2, 1.8], Buttons.Up),
        ("actions", t => Polar(Math.Min(1, t / 0.08), 60), [0.5], Buttons.Right),
        ("artifacts", t => Polar(Math.Min(1, t / 0.08), 120), [0.5], Buttons.Down),
        ("pages", t => Polar(Math.Min(1, t / 0.08), 0), [0.5], Buttons.Left),
        ("left-sessions", t => Polar(Math.Min(1, t / 0.08), 300), [0.5], Buttons.Up),
        ("left-actions", t => Polar(Math.Min(1, t / 0.08), 240), [0.5], Buttons.Right),
        ("left-artifacts", t => Polar(Math.Min(1, t / 0.08), 180), [0.5], Buttons.Down),
        ("left-pages", t => Polar(Math.Min(1, t / 0.08), 60), [0.5], Buttons.Left),
    ];

    static (float, float) Polar(double r, double deg) =>
        ((float)(r * Math.Sin(deg * Math.PI / 180)), (float)(-r * Math.Cos(deg * Math.PI / 180)));

    /// <param name="line">Overrides selectionLine and renders the ripple scene as video frames, for comparing the two looks.</param>
    public static void Run(string folder, float? line = null)
    {
        Directory.CreateDirectory(folder);
        using var renderer = new Renderer();
        float radius = line == null ? 430 : 260;
        int size = (int)(radius * Renderer.Reach * 2);
        var s = new SettingsFile(Settings.FindFile()); s.Refresh();
        if (line is { } l) s.Current.SelectionLine = l;
        var desc = new Texture2DDescription(Format.B8G8R8A8_UNorm, (uint)size, (uint)size, 1, 1, BindFlags.RenderTarget);
        using var tex = renderer.Device.CreateTexture2D(desc);
        using var rtv = renderer.Device.CreateRenderTargetView(tex);
        using var staging = renderer.Device.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, (uint)size, (uint)size, 1, 1,
            BindFlags.None, ResourceUsage.Staging, CpuAccessFlags.Read));

        foreach (bool pale in new[] { false, true })
        foreach (var (name, stick, stills, open) in Scenes)
        {
            if (line != null && name != "ripples") continue;
            double[] shots = line == null ? stills : [.. Enumerable.Range(0, 84).Select(i => i / 30.0)];
            if (pale && name is not ("hold" or "pages" or "ripples")) continue;
            using var page = Page(size, pale);
            using (var behind = Upload(renderer, page)) renderer.SetBackdrop(0, behind, 0, 0, size);
            var wheel = new Wheel(name.StartsWith("left") ? Side.Left : Side.Right); var view = new View();
            view.SetMic(name == "hold" ? MicState.Muted : MicState.Live, false);
            wheel.Step(new Sample(0, true, 0, 0, Buttons.None), true, s.Current);
            wheel.Step(new Sample(0.004, true, 0, 0, open), true, s.Current);
            for (int i = 0; i < (name == "ripples" ? 12 : 60); i++) view.Advance(wheel, 1 / 120f, s.Current);
            int shot = 0, peak = 0;
            for (int frame = 0; shot < shots.Length; frame++)
            {
                for (int k = 0; k < 2; k++)
                {
                    double t = frame / 120.0 + k / 240.0;
                    var (x, y) = stick(t);
                    wheel.Step(new Sample(1 + t, true, x, y, Buttons.None, x, y), true, s.Current);
                }
                view.Advance(wheel, 1 / 120f, s.Current);
                peak = Math.Max(peak, wheel.Sand.Count);
                if (frame / 120.0 < shots[shot]) continue;
                renderer.Begin(rtv); renderer.Draw(0, 0, 0, size, radius, view, wheel, s.Current);
                string file = Path.Combine(folder, $"{name}{(pale ? "-light" : "")}-{shots[shot]:0.00}s.png");
                Save(renderer, tex, staging, page, file);
                Console.WriteLine($"{Path.GetFileName(file)}  selected={(wheel.Selected < 0 ? "-" : wheel.Items[wheel.Selected]!.Name)}  slope={view.Water.Steepest():0.00}  grains={wheel.Sand.Count}  peak={peak}");
                shot++;
            }
        }
    }

    /// <summary>A pretend conversation with text, code and a chart, to judge the glass against.</summary>
    static Bitmap Page(int size, bool pale)
    {
        var page = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(page);
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
        g.Clear(pale ? Color.White : Color.FromArgb(24, 24, 27));
        using var font = new Font("Segoe UI", 30, GraphicsUnit.Pixel);
        using var ink = new SolidBrush(pale ? Color.FromArgb(30, 30, 34) : Color.FromArgb(225, 225, 230));
        for (int y = 30; y < size; y += 58) g.DrawString("Sample text behind the glass, long enough to run right across the wheel and out again", font, ink, 30, y);
        using var card = new SolidBrush(pale ? Color.FromArgb(240, 241, 246) : Color.FromArgb(38, 39, 46));
        g.FillRectangle(card, size * 0.2f, size * 0.52f, size * 0.7f, size * 0.24f);
        Color[] hues = [Color.OrangeRed, Color.Gold, Color.MediumSeaGreen, Color.DeepSkyBlue, Color.MediumOrchid];
        for (int i = 0; i < 10; i++) { using var b = new SolidBrush(hues[i % 5]); float h = size * (0.06f + 0.13f * ((i * 7) % 5) / 5); g.FillRectangle(b, size * (0.23f + 0.065f * i), size * 0.75f - h, size * 0.045f, h); }
        return page;
    }

    static unsafe ID3D11Texture2D Upload(Renderer r, Bitmap bmp)
    {
        var bits = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
        var tex = r.Device.CreateTexture2D(new ReadOnlySpan<uint>((void*)bits.Scan0, bmp.Width * bmp.Height).ToArray(), Format.B8G8R8A8_UNorm, (uint)bmp.Width, (uint)bmp.Height, 1, 1, BindFlags.ShaderResource);
        bmp.UnlockBits(bits);
        return tex;
    }

    static unsafe void Save(Renderer r, ID3D11Texture2D tex, ID3D11Texture2D staging, Bitmap behind, string file)
    {
        int size = behind.Width;
        r.Context.CopyResource(staging, tex);
        var map = r.Context.Map(staging, 0, MapMode.Read, Vortice.Direct3D11.MapFlags.None);
        using var layer = new Bitmap(size, size, (int)map.RowPitch, PixelFormat.Format32bppPArgb, map.DataPointer);
        using var page = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(page))
        {
            g.DrawImageUnscaled(behind, 0, 0);
            g.DrawImageUnscaled(layer, 0, 0);
        }
        r.Context.Unmap(staging, 0);
        page.Save(file, ImageFormat.Png);
    }
}
