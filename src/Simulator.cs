using System.Collections.Concurrent;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace DualSenseWheel;

/// <summary>
/// A stand-in chat window with an on-screen stick and buttons. Everything in it is sample content.
/// </summary>
public sealed class Simulator : Form, IPad
{
    readonly AutoResetEvent _wake;
    readonly System.Windows.Forms.Timer _timer = new() { Interval = 8 };
    readonly Panel[] _sticks = new Panel[2];       // left, right
    readonly TextBox _composer;
    readonly PointF[] _pos = new PointF[2];
    int _drag = -1;
    bool _connected = true;
    Buttons _buttons;

    public ConcurrentQueue<Sample> Samples { get; } = new();
    public bool MuteLight { get; private set; }

    public Simulator(AutoResetEvent wake)
    {
        _wake = wake;
        Text = "DualSense Wheel simulator (sample content, pretend microphones)";
        AutoScaleMode = AutoScaleMode.None;          // sizes below are scaled by hand
        float k = DeviceDpi / 96f;
        int D(int v) => (int)(v * k);
        Rectangle Box(int x, int y, int w, int h) => new(D(x), D(y), D(w), D(h));
        BackColor = Color.FromArgb(3, 3, 14); ForeColor = Color.Gainsboro;
        Font = new Font("Segoe UI", 10);
        ClientSize = new Size(D(1100), D(660));
        StartPosition = FormStartPosition.CenterScreen;

        var side = new Panel { Dock = DockStyle.Left, Width = D(270), BackColor = Color.FromArgb(10, 10, 24) };
        side.Controls.Add(new Label { Text = "Left mouse button moves a stick. Right-click while holding = L3 or R3.", Bounds = Box(20, 16, 230, 50) });
        for (int n = 0; n < 2; n++)
        {
            int i = n; var click = i == 0 ? Buttons.L3 : Buttons.R3;
            var stick = _sticks[i] = new Panel { Bounds = Box(8 + 128 * i, 90, 126, 126) };
            typeof(Panel).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.SetValue(stick, true);
            stick.Paint += (_, e) => PaintStick(i, e.Graphics);
            stick.MouseDown += (_, e) => { if (e.Button == MouseButtons.Right) _buttons |= click; else _drag = i; Follow(i, e.Location); };
            stick.MouseMove += (_, e) => { if (_drag == i) Follow(i, e.Location); };
            stick.MouseUp += (_, e) => { if (e.Button == MouseButtons.Right) _buttons &= ~click; else _drag = -1; Send(); };
            side.Controls.Add(stick);
        }
        int y = 240;
        void Add(string text, Buttons b, int x = 25, int w = 220, bool last = true)
        {
            var c = new Button { Text = text, Bounds = Box(x, y, w, 36), FlatStyle = FlatStyle.Flat };
            c.MouseDown += (_, _) => { _buttons |= b; Send(); };
            c.MouseUp += (_, _) => { _buttons &= ~b; Send(); };
            side.Controls.Add(c); if (last) y += 44;
        }
        Add("↑ Sessions", Buttons.Up, 25, 106, false); Add("→ Actions", Buttons.Right, 139, 106);
        Add("↓ Artifacts", Buttons.Down, 25, 106, false); Add("← Pages", Buttons.Left, 139, 106);
        Add("Circle  (dismiss)", Buttons.Circle);
        Add("Mute button", Buttons.Mute);
        var plug = new CheckBox { Text = "Controller plugged in", Checked = true, Bounds = Box(27, y + 4, 220, 30) };
        plug.CheckedChanged += (_, _) => { _connected = plug.Checked; if (!_connected) { _buttons = 0; Array.Clear(_pos); } Send(); };
        side.Controls.Add(plug);

        var chat = new RichTextBox
        {
            Dock = DockStyle.Fill, ReadOnly = true, ScrollBars = RichTextBoxScrollBars.Vertical, BorderStyle = BorderStyle.None, BackColor = BackColor, ForeColor = ForeColor, Font = new Font("Segoe UI", 13),
            Text = string.Join("\n\n", Enumerable.Range(1, 40).Select(i => $"Sample paragraph {i}. Scroll here, behind the wheel, to check that the conversation stays readable and keeps working.")),
        };
        _composer = new TextBox { Dock = DockStyle.Bottom, Font = new Font("Segoe UI", 14), PlaceholderText = "Type here to check the wheel takes no focus", BackColor = Color.FromArgb(22, 22, 38), ForeColor = Color.White };
        Controls.Add(chat); Controls.Add(_composer); Controls.Add(side);

        _timer.Tick += (_, _) =>
        {
            bool moved = false;
            for (int i = 0; i < 2; i++)
            {
                if (_drag == i || _pos[i] == default) continue;
                _pos[i] = new(_pos[i].X * 0.45f, _pos[i].Y * 0.45f);                 // spring back
                if (Math.Abs(_pos[i].X) + Math.Abs(_pos[i].Y) < 0.02f) _pos[i] = default;
                moved = true;
            }
            if (moved) Send();
        };
        _timer.Start();
        Shown += (_, _) => Send();
    }

    void Follow(int i, Point p)
    {
        float w = _sticks[i].Width, r = w * 0.38f, x = (p.X - w / 2) / r, y = (p.Y - w / 2) / r, m = MathF.Sqrt(x * x + y * y);
        _pos[i] = m > 1 ? new(x / m, y / m) : new(x, y);
        Send();
    }

    void Send()
    {
        Samples.Enqueue(_connected ? new Sample(Clock.Now, true, _pos[1].X, _pos[1].Y, _buttons, _pos[0].X, _pos[0].Y) : Sample.Disconnected(Clock.Now));
        foreach (var p in _sticks) p.Invalidate();
        _wake.Set();
    }

    void PaintStick(int i, Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float w = _sticks[i].Width, r = w * 0.38f, k = w * 0.13f;
        using var rim = new Pen(Color.FromArgb(120, 125, 150), 2);
        g.DrawEllipse(rim, w / 2 - r, w / 2 - r, 2 * r, 2 * r);
        g.FillEllipse(Brushes.Gainsboro, w / 2 + _pos[i].X * r - k, w / 2 + _pos[i].Y * r - k, 2 * k, 2 * k);
        if (MuteLight && i == 1) g.FillEllipse(Brushes.Orange, w - 22, 6, 14, 14);
    }

    public void SetMuteLight(bool on) { MuteLight = on; if (IsHandleCreated && !IsDisposed) BeginInvoke(_sticks[1].Invalidate); }
}
