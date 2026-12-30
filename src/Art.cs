using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

namespace DualSenseWheel;

/// <summary>Icons and small text, drawn from code. Icon coordinates are in a 64 x 64 box.</summary>
public static class Art
{
    /// <summary>The mark for a slot with nothing in it.</summary>
    public const int Empty = 25;

    public static Bitmap Icon(int index, int px)
    {
        var (bmp, g) = Canvas(px, px);
        using (g)
        {
            g.ScaleTransform(px / 64f, px / 64f);
            switch (index)
            {
                case 0: Code(g); break;
                case 1: RaceCar(g); break;
                case 2: Satellite(g); break;
                case 3: Headphones(g); break;
                case 4: Gamepad(g); break;
                case 5: Mountains(g); break;
                case 7: NewChat(g); break;
                case 8: Magnifier(g); break;
                case 9: Link(g); break;
                case 10: Pin(g); break;
                case 11: Tag(g); break;
                case 12: Camera(g); break;
                case 13: Bolt(g); break;
                case 14: Report(g); break;
                case 15: Table(g); break;
                case 16: Box(g, 8, 34, 12, 22, 2); Box(g, 26, 21, 12, 35, 2); Box(g, 44, 8, 12, 48, 2); break;     // chart
                case 17: Slides(g); break;
                case 18: Picture(g); break;
                case 19: Diagram(g); break;
                case 20: Cube(g); break;
                case 21: Home(g); break;
                case 22: Books(g); break;
                case 23: Box(g, 5, 11, 25, 14, 4); Box(g, 5, 18, 54, 37, 4); break;                                // folder
                case 24: Sliders(g); break;
                case 27: Window(g); break;
                case Empty: Hollow(g); break;
                case 28: Note(g); break;
                case 29: g.FillEllipse(Brushes.White, 5, 27, 25, 25); g.FillEllipse(Brushes.White, 17, 12, 29, 29); g.FillEllipse(Brushes.White, 36, 26, 24, 26); Box(g, 17, 32, 31, 20, 1); break;    // cloud
                case 30: Leaf(g); break;
                case 31: Suitcase(g); break;
                case 32: Mug(g); break;
                case 34: Undo(g); break;
                case 35: Arrow(g, 40, 7, [new(20, 27), new(11, 27), new(11, 57), new(53, 57), new(53, 27), new(44, 27)]); break;     // share
                case 36: Arrow(g, 8, 42, [new(10, 42), new(10, 56), new(54, 56), new(54, 42)]); break;                               // download
                case 37: Solid(g, new(17, 8), new(47, 8), new(47, 56), new(32, 44), new(17, 56)); break;                             // bookmark
                case 38: Clock(g); break;
                case 39: Speaker(g); break;
                case 40: CodeFile(g); break;
                case 41: Film(g); break;
                case 42: Wave(g); break;
                case 43: MapMark(g); break;
                case 44: Checklist(g); break;
                case 45: Archive(g); break;
                case 46: Help(g); break;
                case 47: g.FillEllipse(Brushes.White, 20, 6, 24, 24); g.FillPie(Brushes.White, 8, 35, 48, 46, 180, 180); break;      // profile
                case 48: Bell(g); break;
                case 49: Calendar(g); break;
                case 50: Star(g); break;
                case 51: Shared(g); break;
                case 52: Lines(g, 5.5f, new(27, 13), new(9, 13), new(9, 55), new(51, 55), new(51, 37)); Lines(g, 5.5f, new(29, 35), new(55, 9)); Lines(g, 5.5f, new(38, 9), new(55, 9), new(55, 26)); break;      // open
                case 53: Rows(g, 54, 42, 28, 16); break;                                                                      // summarise
                case 54: Solid(g, new(18, 11), new(52, 32), new(18, 53)); break;                                              // continue
                case 55: Box(g, 6, 10, 23, 44, 4); Box(g, 35, 10, 23, 44, 4); Cut(g, 4, new(13, 22), new(22, 22)); Cut(g, 4, new(13, 32), new(22, 32)); Cut(g, 4, new(42, 22), new(51, 22)); Cut(g, 4, new(42, 32), new(51, 32)); Cut(g, 4, new(42, 42), new(51, 42)); break;   // compare
                case 56: Answer(g); break;
                case 57: Lines(g, 7, new(12, 19), new(12, 11), new(52, 11), new(52, 19)); Lines(g, 7, new(32, 11), new(32, 54)); Lines(g, 6, new(24, 54), new(40, 54)); break;   // text
                case 58: Palette(g); break;
                case 59: Ring(g); Lines(g, 6, new(21, 33), new(29, 41), new(44, 24)); break;                                  // check
                case 60: Lines(g, 6, new(6, 32), new(25, 32)); Lines(g, 6, new(16, 22), new(26, 32), new(16, 42)); Lines(g, 6, new(58, 32), new(39, 32)); Lines(g, 6, new(48, 22), new(38, 32), new(48, 42)); break;   // shorter
                case 61: Arrow(g, 25, 57, []); Rows(g, 40, 24); break;                                                        // deeper
                case 62: Ring(g); g.FillEllipse(Brushes.White, 25, 25, 14, 14); break;                                        // simpler
                case 63: Shield(g); break;
                case 64: Lines(g, 7, new(12, 13), new(30, 32), new(12, 51)); Lines(g, 7, new(34, 13), new(52, 32), new(34, 51)); break;   // faster
                case 65: Lines(g, 5.5f, new(32, 57), new(32, 38), new(12, 22), new(12, 9)); Lines(g, 5.5f, new(32, 38), new(52, 22), new(52, 9)); Lines(g, 5.5f, new(4, 17), new(12, 8), new(20, 17)); Lines(g, 5.5f, new(44, 17), new(52, 8), new(60, 17)); break;   // alternatives
                case 66: Bulb(g); break;
                case 67: Sparkle(g, 27, 36, 23); Sparkle(g, 51, 14, 11); break;                                               // improve
                case 68: Cycle(g); break;
                case 69: Rows(g, 20, 32, 44, 56); break;                                                                      // sort
                case 70: Solid(g, new(8, 11), new(56, 11), new(38, 33), new(38, 54), new(26, 47), new(26, 33)); break;        // filter
                case 71: Box(g, 8, 8, 21, 21, 4); Box(g, 35, 8, 21, 21, 4); Box(g, 8, 35, 21, 21, 4); Box(g, 35, 35, 21, 21, 4); break;   // tidy up
                default: Chats(g); break;
            }
        }
        return bmp;
    }

    /// <summary>Text with room for the glass capsule the renderer draws under it.</summary>
    public static Bitmap Label(string text, float textPx, Color colour, MicState? mic = null)
    {
        using var font = new Font("Segoe UI Semibold", textPx, FontStyle.Regular, GraphicsUnit.Pixel);
        SizeF size;
        using (var probe = new Bitmap(1, 1))
        using (var pg = Graphics.FromImage(probe)) size = pg.MeasureString(text, font, 9999, StringFormat.GenericTypographic);
        float padX = textPx * 0.75f, icon = mic == null ? 0 : textPx * 1.35f;
        int w = (int)MathF.Ceiling(size.Width + padX * 2 + icon), h = (int)MathF.Ceiling(textPx * 1.9f);
        var (bmp, g) = Canvas(w, h);
        using (g)
        {
            using var brush = new SolidBrush(colour);
            if (mic != null) MicMark(g, padX, (h - textPx * 1.1f) / 2, textPx * 1.1f, colour, mic == MicState.Muted);
            g.DrawString(text, font, brush, padX + icon, (h - size.Height) / 2, StringFormat.GenericTypographic);
        }
        return bmp;
    }

    static (Bitmap, Graphics) Canvas(int w, int h)
    {
        var bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
        var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.AntiAlias;
        return (bmp, g);
    }

    static GraphicsPath Round(float x, float y, float w, float h, float r)
    {
        var p = new GraphicsPath();
        r = MathF.Max(0.1f, MathF.Min(r, MathF.Min(w, h) / 2));
        p.AddArc(x, y, 2 * r, 2 * r, 180, 90);
        p.AddArc(x + w - 2 * r, y, 2 * r, 2 * r, 270, 90);
        p.AddArc(x + w - 2 * r, y + h - 2 * r, 2 * r, 2 * r, 0, 90);
        p.AddArc(x, y + h - 2 * r, 2 * r, 2 * r, 90, 90);
        p.CloseFigure();
        return p;
    }

    static Pen Stroke(float w, Color? c = null) =>
        new(c ?? Color.White, w) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };

    static void Box(Graphics g, float x, float y, float w, float h, float r = 1.5f)
    {
        using var p = Round(x, y, w, h, r);
        g.FillPath(Brushes.White, p);
    }

    static void Erase(Graphics g, Action draw)
    {
        g.CompositingMode = CompositingMode.SourceCopy;
        draw();
        g.CompositingMode = CompositingMode.SourceOver;
    }

    static void Code(Graphics g)
    {
        using var p = Stroke(6);
        g.DrawLines(p, [new PointF(23, 16), new(8, 32), new(23, 48)]);
        g.DrawLines(p, [new PointF(41, 16), new(56, 32), new(41, 48)]);
    }

    static void RaceCar(Graphics g)     // single-seater from the front
    {
        Box(g, 1, 32, 14, 21, 4); Box(g, 49, 32, 14, 21, 4);            // tyres
        Box(g, 17, 13, 30, 4.5f, 1.5f);                                // rear wing
        Box(g, 19, 13, 3, 13, 1); Box(g, 42, 13, 3, 13, 1);
        g.FillEllipse(Brushes.White, 26.5f, 19, 11, 12);               // helmet
        g.FillPolygon(Brushes.White, [new PointF(25, 31), new(39, 31), new(45, 38), new(42, 49), new(22, 49), new(19, 38)]);
        using var arm = Stroke(2.6f);
        g.DrawLine(arm, 14, 38, 23, 36); g.DrawLine(arm, 50, 38, 41, 36);
        g.DrawLine(arm, 14, 46, 23, 44); g.DrawLine(arm, 50, 46, 41, 44);
        Box(g, 14, 50.5f, 36, 4.5f, 1.5f);                             // front wing
        Erase(g, () => { using var cut = Stroke(2, Color.Transparent); g.DrawLine(cut, 28, 25, 36, 25); g.DrawLine(cut, 26, 34, 38, 34); });
    }

    static void Satellite(Graphics g)
    {
        var old = g.Save();
        g.TranslateTransform(30, 30); g.RotateTransform(-45);
        Box(g, -7, -8, 14, 16, 2);
        foreach (int side in new[] { -1, 1 })
        {
            float x = side < 0 ? -31 : 11;
            Box(g, x, -6.5f, 20, 13, 1.5f);
            using var bar = Stroke(3); g.DrawLine(bar, side * 7, 0, side * 12, 0);
            Erase(g, () => { using var cut = Stroke(1.8f, Color.Transparent); g.DrawLine(cut, x + 6.7f, -8, x + 6.7f, 8); g.DrawLine(cut, x + 13.4f, -8, x + 13.4f, 8); });
        }
        g.Restore(old);
        using var wave = Stroke(3.4f);
        g.DrawArc(wave, 27, 27, 22, 22, 5, 80);
        g.DrawArc(wave, 20, 20, 36, 36, 5, 80);
    }

    static void Headphones(Graphics g)
    {
        using var p = Stroke(5);
        using var band = new GraphicsPath();
        band.AddLine(9, 44, 9, 33);
        band.AddArc(9, 9, 46, 46, 180, 180);
        band.AddLine(55, 33, 55, 44);
        g.DrawPath(p, band);
        Box(g, 13, 35, 9, 21, 3.5f); Box(g, 42, 35, 9, 21, 3.5f);
    }

    static void Gamepad(Graphics g)
    {
        using var body = new GraphicsPath();
        body.AddBezier(17, 15, 24, 14, 26, 18, 32, 18);
        body.AddBezier(32, 18, 38, 18, 40, 14, 47, 15);
        body.AddBezier(47, 15, 57, 16, 61, 34, 62, 43);
        body.AddBezier(62, 43, 63, 53, 52, 55, 47, 46);
        body.AddBezier(47, 46, 44, 41, 42, 40, 38, 40);
        body.AddLine(38, 40, 26, 40);
        body.AddBezier(26, 40, 22, 40, 20, 41, 17, 46);
        body.AddBezier(17, 46, 12, 55, 1, 53, 2, 43);
        body.AddBezier(2, 43, 3, 34, 7, 16, 17, 15);
        g.FillPath(Brushes.White, body);
        Erase(g, () =>
        {
            using var cut = Stroke(3.4f, Color.Transparent); using var hole = new SolidBrush(Color.Transparent);
            g.DrawLine(cut, 14, 28, 24, 28); g.DrawLine(cut, 19, 23, 19, 33);
            foreach (var (x, y) in new[] { (45f, 23f), (45f, 33f), (40f, 28f), (50f, 28f) }) g.FillEllipse(hole, x - 2.3f, y - 2.3f, 4.6f, 4.6f);
        });
    }

    static void Mountains(Graphics g)
    {
        using var line = Stroke(2.5f);
        PointF[] shape = [new(3, 50), new(27, 14), new(37, 29), new(43, 22), new(61, 50)];
        g.FillPolygon(Brushes.White, shape);
        g.DrawPolygon(line, shape);
        Erase(g, () =>
        {
            using var cut = Stroke(2.6f, Color.Transparent);
            g.DrawLines(cut, [new PointF(17, 31), new(22, 27), new(26, 32), new(31, 27), new(36, 32)]);
        });
    }

    static void NewChat(Graphics g)
    {
        using var p = Stroke(5); using var page = Round(8, 14, 42, 42, 8);
        g.DrawPath(p, page);
        Erase(g, () => { using var gap = Stroke(17, Color.Transparent); g.DrawLine(gap, 31, 33, 56, 8); });
        using var pen = Stroke(7.5f); g.DrawLine(pen, 33, 31, 54, 10);
        g.FillPolygon(Brushes.White, [new PointF(25, 39), new(28, 29), new(35, 36)]);
    }

    static void Magnifier(Graphics g)
    {
        using var p = Stroke(6); g.DrawEllipse(p, 9, 9, 33, 33);
        using var grip = Stroke(8); g.DrawLine(grip, 41, 41, 54, 54);
    }

    static void Link(Graphics g)
    {
        var old = g.Save();
        g.TranslateTransform(32, 32); g.RotateTransform(-45);
        using var p = Stroke(5.5f); using var a = Round(-31, -9, 28, 18, 9); using var b = Round(3, -9, 28, 18, 9);
        g.DrawPath(p, a); g.DrawPath(p, b);
        Erase(g, () => { using var gap = Stroke(12, Color.Transparent); g.DrawLine(gap, -11, 0, 11, 0); });
        g.DrawLine(p, -12, 0, 12, 0);
        g.Restore(old);
    }

    static void Pin(Graphics g)
    {
        var old = g.Save();
        g.TranslateTransform(32, 32); g.RotateTransform(35); g.TranslateTransform(-32, -32);
        Box(g, 19, 4, 26, 7, 2);
        g.FillPolygon(Brushes.White, [new PointF(24, 10), new(40, 10), new(43, 30), new(21, 30)]);
        Box(g, 14, 29, 36, 7, 3);
        using var p = Stroke(4); g.DrawLine(p, 32, 36, 32, 58);
        g.Restore(old);
    }

    static void Tag(Graphics g)
    {
        using var p = Stroke(4); PointF[] shape = [new(9, 9), new(33, 9), new(56, 32), new(32, 56), new(9, 33)];
        g.FillPolygon(Brushes.White, shape); g.DrawPolygon(p, shape);
        Erase(g, () => { using var hole = new SolidBrush(Color.Transparent); g.FillEllipse(hole, 16, 16, 10, 10); });
    }

    static void Camera(Graphics g)
    {
        Box(g, 21, 9, 22, 16, 4); Box(g, 4, 17, 56, 38, 7);
        Erase(g, () => { using var hole = new SolidBrush(Color.Transparent); g.FillEllipse(hole, 19.5f, 23.5f, 25, 25); });
        g.FillEllipse(Brushes.White, 25, 29, 14, 14);
    }

    static void Bolt(Graphics g)
    {
        using var p = Stroke(4);
        g.DrawPolygon(p, [new PointF(37, 6), new(13, 36), new(30, 36), new(26, 58), new(51, 27), new(34, 27)]);
    }

    static void Report(Graphics g)
    {
        Box(g, 12, 5, 40, 54, 5);
        Erase(g, () => { using var cut = Stroke(4, Color.Transparent); g.DrawLine(cut, 21, 20, 43, 20); g.DrawLine(cut, 21, 32, 43, 32); g.DrawLine(cut, 21, 44, 34, 44); });
    }

    static void Table(Graphics g)
    {
        Box(g, 5, 10, 54, 44, 5);
        Erase(g, () =>
        {
            using var cut = new Pen(Color.Transparent, 3.4f);
            g.DrawLine(cut, 5, 24, 59, 24); g.DrawLine(cut, 5, 39, 59, 39); g.DrawLine(cut, 23, 24, 23, 54); g.DrawLine(cut, 41, 24, 41, 54);
        });
    }

    static void Slides(Graphics g)
    {
        Box(g, 5, 8, 54, 36, 4);
        Erase(g, () => { using var hole = new SolidBrush(Color.Transparent); g.FillPolygon(hole, [new PointF(26, 16), new(41, 26), new(26, 36)]); });
        using var p = Stroke(4.5f); g.DrawLines(p, [new PointF(19, 57), new(32, 46), new(45, 57)]);
    }

    static void Picture(Graphics g)
    {
        using var p = Stroke(5); using var frame = Round(6, 10, 52, 44, 6);
        g.DrawPath(p, frame);
        g.FillEllipse(Brushes.White, 39, 18, 9, 9);
        g.FillPolygon(Brushes.White, [new PointF(12, 48), new(25, 26), new(35, 40), new(41, 34), new(52, 48)]);
    }

    static void Diagram(Graphics g)
    {
        using var p = Stroke(4);
        g.DrawLine(p, 32, 20, 32, 32); g.DrawLines(p, [new PointF(15, 44), new(15, 32), new(49, 32), new(49, 44)]);
        Box(g, 21, 5, 22, 17, 4); Box(g, 4, 42, 22, 17, 4); Box(g, 38, 42, 22, 17, 4);
    }

    static void Cube(Graphics g)
    {
        using var p = Stroke(4);
        g.DrawPolygon(p, [new PointF(32, 6), new(55, 19), new(55, 45), new(32, 58), new(9, 45), new(9, 19)]);
        g.DrawLines(p, [new PointF(9, 19), new(32, 32), new(55, 19)]); g.DrawLine(p, 32, 32, 32, 58);
    }

    static void Home(Graphics g)
    {
        using var p = Stroke(4); PointF[] shape = [new(32, 9), new(58, 32), new(50, 32), new(50, 55), new(14, 55), new(14, 32), new(6, 32)];
        g.FillPolygon(Brushes.White, shape); g.DrawPolygon(p, shape);
        Erase(g, () => { using var hole = new SolidBrush(Color.Transparent); g.FillRectangle(hole, 26, 38, 12, 20); });
    }

    static void Books(Graphics g)
    {
        Box(g, 7, 9, 12, 47, 2.5f); Box(g, 22, 9, 12, 47, 2.5f);
        var old = g.Save(); g.TranslateTransform(47, 33); g.RotateTransform(-14); Box(g, -6, -23, 12, 46, 2.5f); g.Restore(old);
    }

    static void Sliders(Graphics g)
    {
        using var p = Stroke(5);
        foreach (var (y, x) in new[] { (15f, 42f), (32f, 21f), (49f, 38f) }) { g.DrawLine(p, 7, y, 57, y); g.FillEllipse(Brushes.White, x - 7.5f, y - 7.5f, 15, 15); }
    }

    static void Window(Graphics g)
    {
        using var p = Stroke(4); using var frame = Round(7, 11, 50, 42, 6);
        g.DrawPath(p, frame); g.DrawLine(p, 7, 24, 57, 24); g.DrawLine(p, 24, 24, 24, 53);
    }

    static void Solid(Graphics g, params PointF[] shape)
    {
        using var p = Stroke(4); g.FillPolygon(Brushes.White, shape); g.DrawPolygon(p, shape);
    }

    static void Cut(Graphics g, float width, params PointF[] line) =>
        Erase(g, () => { using var cut = Stroke(width, Color.Transparent); g.DrawLines(cut, line); });

    static void Hole(Graphics g, float x, float y, float w, float h) =>
        Erase(g, () => { using var hole = new SolidBrush(Color.Transparent); g.FillEllipse(hole, x, y, w, h); });

    static void Lines(Graphics g, float width, params PointF[] line) { using var p = Stroke(width); g.DrawLines(p, line); }

    /// <summary>Centred bars from the top down, one per length.</summary>
    static void Rows(Graphics g, params float[] lengths)
    {
        for (int i = 0; i < lengths.Length; i++) { float y = 9 + i * (lengths.Length == 2 ? 11 : 15); Lines(g, 6, new(32 - lengths[i] / 2 + 3, y), new(32 + lengths[i] / 2 - 3, y)); }
    }

    static void Ring(Graphics g) { using var p = Stroke(5); g.DrawEllipse(p, 7, 7, 50, 50); }

    static void Answer(Graphics g)
    {
        using var bubble = Bubble(5, 8, 54, 40, 15, 42, 12, 59, 30, 48);
        g.FillPath(Brushes.White, bubble);
        Cut(g, 4.5f, new(19, 23), new(45, 23)); Cut(g, 4.5f, new(19, 34), new(37, 34));
    }

    static void Palette(Graphics g)
    {
        g.FillEllipse(Brushes.White, 6, 9, 52, 46);
        Hole(g, 15, 25, 9, 9); Hole(g, 25, 15, 9, 9); Hole(g, 39, 18, 9, 9); Hole(g, 34, 35, 17, 15);
    }

    static void Shield(Graphics g)
    {
        using var path = new GraphicsPath(); using var p = Stroke(3);
        path.AddLines([new PointF(32, 7), new(54, 15), new(54, 31)]); path.AddBezier(54, 31, 54, 45, 44, 53, 32, 58); path.AddBezier(32, 58, 20, 53, 10, 45, 10, 31); path.AddLine(10, 31, 10, 15); path.CloseFigure();
        g.FillPath(Brushes.White, path); g.DrawPath(p, path);
        Cut(g, 5, new(22, 32), new(30, 40), new(43, 24));
    }

    static void Bulb(Graphics g)
    {
        g.FillEllipse(Brushes.White, 13, 5, 38, 38); g.FillPolygon(Brushes.White, [new PointF(19, 35), new(45, 35), new(40, 46), new(24, 46)]);
        Lines(g, 4.5f, new(25, 52), new(39, 52)); Lines(g, 4.5f, new(29, 59), new(35, 59));
    }

    static void Sparkle(Graphics g, float x, float y, float r)
    {
        using var path = new GraphicsPath(); float k = r * 0.16f;
        path.AddBezier(x, y - r, x + k, y - k, x + k, y - k, x + r, y); path.AddBezier(x + r, y, x + k, y + k, x + k, y + k, x, y + r);
        path.AddBezier(x, y + r, x - k, y + k, x - k, y + k, x - r, y); path.AddBezier(x - r, y, x - k, y - k, x - k, y - k, x, y - r);
        using var p = Stroke(2.5f); g.FillPath(Brushes.White, path); g.DrawPath(p, path);
    }

    static void Cycle(Graphics g)
    {
        using var p = Stroke(6); g.DrawArc(p, 11, 11, 42, 42, 195, 125); g.DrawArc(p, 11, 11, 42, 42, 15, 125);
        g.FillPolygon(Brushes.White, [new PointF(58, 12), new(56, 32), new(39, 23)]); g.FillPolygon(Brushes.White, [new PointF(6, 52), new(8, 32), new(25, 41)]);
    }

    static void Note(Graphics g)
    {
        g.FillEllipse(Brushes.White, 7, 43, 18, 14); g.FillEllipse(Brushes.White, 37, 37, 18, 14);
        using var p = Stroke(4.5f); g.DrawLine(p, 22.7f, 50, 22.7f, 14); g.DrawLine(p, 52.7f, 44, 52.7f, 9);
        g.FillPolygon(Brushes.White, [new PointF(20.5f, 13), new(55, 5), new(55, 16), new(20.5f, 24)]);
    }

    static void Leaf(Graphics g)
    {
        using var path = new GraphicsPath();
        path.AddBezier(14, 50, 4, 24, 26, 9, 56, 9); path.AddBezier(56, 9, 58, 39, 40, 59, 14, 50);
        g.FillPath(Brushes.White, path);
        Cut(g, 3.5f, new(12, 52), new(40, 25));
        using var p = Stroke(4.5f); g.DrawLine(p, 7, 58, 15, 49.5f);
    }

    static void Suitcase(Graphics g)
    {
        using var p = Stroke(4.5f); using var grip = Round(22, 9, 20, 20, 5);
        g.DrawPath(p, grip); Box(g, 5, 19, 54, 37, 6);
        Cut(g, 3, new(17, 17), new(17, 58)); Cut(g, 3, new(47, 17), new(47, 58));
    }

    static void Mug(Graphics g)
    {
        using var p = Stroke(5); g.DrawEllipse(p, 35, 28, 20, 18);
        Box(g, 9, 22, 36, 35, 7);
        using var steam = Stroke(4); g.DrawLine(steam, 20, 7, 20, 14); g.DrawLine(steam, 34, 7, 34, 14);
    }

    static void Undo(Graphics g)
    {
        using var p = Stroke(6); g.DrawArc(p, 13, 15, 40, 40, -140, 250);
        Solid(g, new(8, 12), new(9, 31), new(26, 25));
    }

    static void Arrow(Graphics g, float from, float to, PointF[] tray)
    {
        using var p = Stroke(5.5f); float back = to < from ? 11 : -11;
        if (tray.Length > 1) g.DrawLines(p, tray);
        g.DrawLine(p, 32, from, 32, to); g.DrawLines(p, [new PointF(21, to + back), new(32, to), new(43, to + back)]);
    }

    static void Clock(Graphics g)
    {
        using var p = Stroke(5.5f); g.DrawEllipse(p, 8, 8, 48, 48); g.DrawLines(p, [new PointF(32, 19), new(32, 33), new(42, 39)]);
    }

    static void Speaker(Graphics g)
    {
        Solid(g, new(7, 25), new(16, 25), new(30, 13), new(30, 51), new(16, 39), new(7, 39));
        using var p = Stroke(5); g.DrawArc(p, 25, 22, 20, 20, -50, 100); g.DrawArc(p, 17, 12, 40, 40, -50, 100);
    }

    static void CodeFile(Graphics g)
    {
        Box(g, 11, 5, 42, 54, 5);
        Cut(g, 4, new(27, 22), new(19, 32), new(27, 42)); Cut(g, 4, new(37, 22), new(45, 32), new(37, 42));
    }

    static void Film(Graphics g)
    {
        Box(g, 5, 10, 54, 44, 5);
        Erase(g, () =>
        {
            using var hole = new SolidBrush(Color.Transparent);
            for (int i = 0; i < 4; i++) { g.FillRectangle(hole, 10 + 12.6f * i, 14, 6, 5.5f); g.FillRectangle(hole, 10 + 12.6f * i, 44.5f, 6, 5.5f); }
            g.FillPolygon(hole, [new PointF(26, 23), new(41, 32), new(26, 41)]);
        });
    }

    static void Wave(Graphics g)
    {
        using var p = Stroke(6); float[] tall = [5, 14, 24, 11, 19, 6];
        for (int i = 0; i < 6; i++) g.DrawLine(p, 7 + 10 * i, 32 - tall[i], 7 + 10 * i, 32 + tall[i]);
    }

    static void MapMark(Graphics g)
    {
        g.FillEllipse(Brushes.White, 13, 5, 38, 38); g.FillPolygon(Brushes.White, [new PointF(16, 34), new(48, 34), new(32, 61)]);
        Hole(g, 24.5f, 16.5f, 15, 15);
    }

    static void Checklist(Graphics g)
    {
        using var p = Stroke(5);
        foreach (float y in new[] { 14f, 33, 52 }) { g.DrawLine(p, 31, y, 57, y); g.DrawLines(p, [new PointF(7, y), new(12, y + 5), new(20, y - 5)]); }
    }

    static void Archive(Graphics g) { Box(g, 5, 9, 54, 15, 3); Box(g, 9, 28, 46, 29, 4); Cut(g, 5, new(25, 38), new(39, 38)); }

    static void Help(Graphics g)
    {
        using var p = Stroke(5); g.DrawEllipse(p, 7, 7, 50, 50);
        using var mark = new GraphicsPath(); mark.AddArc(24, 18, 16, 16, 180, 230); mark.AddLine(mark.GetLastPoint(), new PointF(32, 38));
        g.DrawPath(p, mark); g.FillEllipse(Brushes.White, 29, 43, 6, 6);
    }

    static void Bell(Graphics g)
    {
        using var path = new GraphicsPath(); using var p = Stroke(4);
        path.AddArc(16, 8, 32, 32, 180, 180); path.AddLines([new PointF(48, 38), new(55, 47), new(9, 47), new(16, 38)]); path.CloseFigure();
        g.FillPath(Brushes.White, path); g.DrawPath(p, path); g.FillPie(Brushes.White, 24, 45, 16, 16, 0, 180);
    }

    static void Calendar(Graphics g)
    {
        Box(g, 7, 11, 50, 46, 6); Cut(g, 3.5f, new(5, 25), new(59, 25));
        Box(g, 18, 5, 5.5f, 12, 2.5f); Box(g, 40.5f, 5, 5.5f, 12, 2.5f);
        foreach (float y in new[] { 33f, 44 }) foreach (float x in new[] { 16f, 29, 42 }) Hole(g, x, y, 6, 6);
    }

    static void Star(Graphics g)
    {
        var shape = new PointF[10];
        for (int i = 0; i < 10; i++) { float a = i * MathF.PI / 5, r = i % 2 == 0 ? 25 : 11.5f; shape[i] = new(32 + r * MathF.Sin(a), 34 - r * MathF.Cos(a)); }
        Solid(g, shape);
    }

    static void Shared(Graphics g)
    {
        using var p = Stroke(4.5f); g.DrawLines(p, [new PointF(47, 14), new(16, 32), new(47, 50)]);
        foreach (var (x, y) in new[] { (47f, 14f), (16f, 32f), (47f, 50f) }) g.FillEllipse(Brushes.White, x - 9, y - 9, 18, 18);
    }

    static void Hollow(Graphics g) { using var p = Stroke(3, Color.FromArgb(110, 255, 255, 255)); g.DrawEllipse(p, 26, 26, 12, 12); }

    static void Chats(Graphics g)
    {
        using var p = Stroke(3.6f);
        using var back = Bubble(4, 8, 38, 28, 12, 34, 9, 44, 22, 36);
        using var front = Bubble(25, 26, 35, 25, 44, 49, 54, 58, 54, 47);
        g.DrawPath(p, back);
        Erase(g, () => { using var hole = new SolidBrush(Color.Transparent); using var edge = Stroke(9, Color.Transparent); g.FillPath(hole, front); g.DrawPath(edge, front); });
        g.DrawPath(p, front);
    }

    /// <summary>An ellipse whose outline detours through a tail tip.</summary>
    static GraphicsPath Bubble(float x, float y, float w, float h, float ax, float ay, float tx, float ty, float bx, float by)
    {
        float cx = x + w / 2, cy = y + h / 2;
        float Angle(float px, float py) => MathF.Atan2((py - cy) / h, (px - cx) / w) * 180 / MathF.PI;
        float a = Angle(ax, ay), b = Angle(bx, by);
        // Sweep the long way round, from one side of the tail to the other.
        float sweep = ((b - a) % 360 + 360) % 360;
        if (sweep < 180) sweep -= 360;
        var p = new GraphicsPath();
        p.AddArc(x, y, w, h, a, sweep);
        p.AddLine(p.GetLastPoint(), new PointF(tx, ty));
        p.CloseFigure();
        return p;
    }

    static void MicMark(Graphics g, float x, float y, float s, Color c, bool slashed)
    {
        var old = g.Save();
        g.TranslateTransform(x, y); g.ScaleTransform(s / 24, s / 24);
        using var b = new SolidBrush(c); using var p = Stroke(2.2f, c);
        using var head = Round(8, 1, 8, 13, 4);
        g.FillPath(b, head);
        g.DrawArc(p, 4.5f, 3, 15, 15, 10, 160);
        g.DrawLine(p, 12, 18, 12, 22);
        if (slashed) g.DrawLine(p, 3, 2, 21, 21);
        g.Restore(old);
    }
}
