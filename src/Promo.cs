using System.Drawing;
using System.Drawing.Imaging;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace DualSenseWheel;

/// <summary>Renders the readme animation: both wheels over a made-up page, with scripted sticks. Run with --promo folder.</summary>
public static class Promo
{
    const int W = 1600, H = 860, Fps = 30;
    const float R = 235, Y = 500;

    public static unsafe void Run(string folder)
    {
        Directory.CreateDirectory(folder);
        using var renderer = new Renderer();
        var s = new Settings();
        using var tex = renderer.Device.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, W, H, 1, 1, BindFlags.RenderTarget));
        using var rtv = renderer.Device.CreateRenderTargetView(tex);
        using var staging = renderer.Device.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, W, H, 1, 1, BindFlags.None, ResourceUsage.Staging, CpuAccessFlags.Read));
        using var page = Page();

        int size = (int)(R * Renderer.Reach * 2);
        (int X, int Y) Corner(float x, float y) => ((int)x - size / 2, (int)y - size / 2);
        (int X, int Y)[] at = [Corner(W * 0.79f, Y), Corner(W * 0.21f, Y), Corner(W / 2f, Y - 1.32f * R)];
        var bits = page.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
        using (var behind = renderer.Device.CreateTexture2D(new ReadOnlySpan<uint>((void*)bits.Scan0, W * H).ToArray(), Format.B8G8R8A8_UNorm, W, H, 1, 1, BindFlags.ShaderResource))
            for (int i = 0; i < 3; i++) renderer.SetBackdrop(i, behind, at[i].X, at[i].Y, size);
        page.UnlockBits(bits);

        Wheel[] wheels = [new(), new(Side.Left)];
        View[] views = [new(), new(mic: false)];
        var pair = new Pair(wheels[0], wheels[1]);
        var phrase = new Phrase();
        views[0].SetMic(MicState.Live, false);
        pair.Chose += (side, i) => views[side == Side.Right ? 0 : 1].Flash(i, 0.5f);
        pair.Decided += (l, r) => { views[0].Flash(r, 1); views[1].Flash(l, 1); phrase.Report(Pair.Say(wheels[0].Context, l, r) + " (preview only)", pair); };

        for (int frame = 0; frame < 8.6 * Fps; frame++)
        {
            for (int k = 0; k < 8; k++)
            {
                double t = (frame + k / 8.0) / Fps;
                var (x, y) = Right(t); var (lx, ly) = Left(t);
                pair.Step(new Sample(1 + t, true, x, y, Press(t), lx, ly), true, s);
                if (k % 2 == 1) { for (int i = 0; i < 2; i++) views[i].Advance(wheels[i], 1f / Fps / 4, s); phrase.Advance(pair, wheels[0].Visible, 1f / Fps / 4); }
            }
            renderer.Begin(rtv);
            for (int i = 0; i < 2; i++) renderer.Draw(i, at[i].X, at[i].Y, size, R, views[i], wheels[i], s);
            if (phrase.Opacity > 0) renderer.DrawPhrase(at[2].X, at[2].Y, size, R, phrase.Text, phrase.Opacity * views[0].Opacity, s);
            renderer.Context.CopyResource(staging, tex);
            var map = renderer.Context.Map(staging, 0, MapMode.Read, Vortice.Direct3D11.MapFlags.None);
            using (var layer = new Bitmap(W, H, (int)map.RowPitch, PixelFormat.Format32bppPArgb, map.DataPointer))
            using (var shot = new Bitmap(page))
            {
                using (var g = Graphics.FromImage(shot)) g.DrawImageUnscaled(layer, 0, 0);
                shot.Save(Path.Combine(folder, $"{frame:000}.png"), ImageFormat.Png);
            }
            renderer.Context.Unmap(staging, 0);
        }
    }

    // One half at a time in Sessions, then both sticks together in Actions, then close.
    static Buttons Press(double t) => t switch
    {
        > 0.15 and < 0.25 => Buttons.Up,
        > 1.5 and < 1.6 => Buttons.L3,
        > 3.2 and < 3.3 => Buttons.R3,
        > 4.9 and < 5.0 => Buttons.Right,
        > 6.5 and < 6.6 => Buttons.R3,
        > 8.2 and < 8.3 => Buttons.Circle,
        _ => Buttons.None,
    };
    static (float, float) Left(double t) => t < 3 ? Hold(t, 0.8, 1.9, 60, 60) : Hold(t, 5.4, 7.6, 180, 240);
    static (float, float) Right(double t) => t < 4.5 ? Hold(t, 2.1, 4.1, -60, 60) : Hold(t, 5.6, 7.6, 0, 60);

    /// <summary>Push out at one angle, sweep to another, hold, let go.</summary>
    static (float, float) Hold(double t, double from, double to, double a, double b)
    {
        double r = Math.Clamp((t - from) / 0.08, 0, 1) * Math.Clamp((to - t) / 0.08, 0, 1), k = Math.Clamp((t - from - 0.15) / 0.45, 0, 1);
        double angle = (a + (b - a) * k * k * (3 - 2 * k)) * Math.PI / 180;
        return ((float)(r * Math.Sin(angle)), (float)(-r * Math.Cos(angle)));
    }

    static Bitmap Page()
    {
        var page = new Bitmap(W, H, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(page);
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
        g.Clear(Color.FromArgb(18, 18, 24));
        using var body = new Font("Segoe UI", 23, GraphicsUnit.Pixel); using var ink = new SolidBrush(Color.FromArgb(196, 198, 208));
        string[] lines =
        [
            "Sample page. Everything here is made up to show how the glass bends what lies behind it.",
            "The left stick chooses what to do. The right stick chooses what to do it to.",
            "Click a stick to lock its half, let go, then finish the sentence with the other thumb.",
            "Or point both sticks at once and click either one.",
        ];
        for (int i = 0; i < 22; i++) g.DrawString(lines[i % lines.Length] + "  " + lines[(i + 1) % lines.Length], body, ink, 48, 26 + i * 39);
        return page;
    }
}
