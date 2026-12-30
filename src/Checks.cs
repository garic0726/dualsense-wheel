using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;

namespace DualSenseWheel;

/// <summary>Self-checks that need the real desktop, microphones or controller.</summary>
public static class Checks
{
    static int _failed;
    static void Expect(bool ok, string what) { Console.WriteLine((ok ? "PASS  " : "FAIL  ") + what); if (!ok) _failed++; }

    /// <summary>Runs the real overlay over the stand-in window for about 6 seconds with scripted input.</summary>
    public static int Overlay(string folder)
    {
        Directory.CreateDirectory(folder);
        Native.timeBeginPeriod(1);
        var wake = new AutoResetEvent(false);
        using var sim = new Simulator(wake) { TopMost = true };
        nint h = sim.Handle;
        bool active = true;
        var app = new App(sim, () => new FakeMics(), null, wake, () => active ? h : 0) { FrameTimes = [] };
        var loop = new Thread(app.Run); loop.SetApartmentState(ApartmentState.STA); loop.Start();

        void Send(float x, float y, Buttons b = 0, float lx = 0, float ly = 0) { sim.Samples.Enqueue(new Sample(Clock.Now, true, x, y, b, lx, ly)); wake.Set(); }
        void Pump(double seconds, Action<double>? each = null)
        {
            for (var w = Stopwatch.StartNew(); w.Elapsed.TotalSeconds < seconds;) { each?.Invoke(w.Elapsed.TotalSeconds); Application.DoEvents(); Thread.Sleep(4); }
        }
        void Shot(string name)
        {
            var r = sim.Bounds;
            using var b = new Bitmap(r.Width, r.Height);
            using (var g = Graphics.FromImage(b)) g.CopyFromScreen(r.Location, Point.Empty, r.Size);
            b.Save(Path.Combine(folder, name + ".png"), ImageFormat.Png);
        }

        sim.Show();
        Pump(0.8);
        nint before = Native.GetForegroundWindow();
        long idle = app.Frames;
        Expect(idle == 0, "nothing is drawn before the wheel is summoned");
        Send(0, 0); Send(0, 0, Buttons.Up); Send(0, 0);
        Pump(0.5);
        Expect(app.Wheel.Visible, "D-pad shows the wheel");
        Expect(app.SeesWindow, "the glass has a live picture of the window behind it");
        Native.DwmGetWindowAttribute(h, 9, out var rc, 16);
        var (cx, cy, r) = DualSenseWheel.Overlay.Layout(rc.L, rc.T, rc.W, rc.H, new Settings());
        var under = Native.GetAncestor(Native.WindowFromPoint(new Native.POINT { X = (int)(cx + r * 0.65f), Y = (int)cy + 20 }), 2);
        Expect(under == h, "the mouse reaches the window behind the wheel");
        Expect(Native.GetForegroundWindow() == before, "keyboard focus did not move");
        app.FrameTimes!.Clear(); long f0 = app.Frames;
        Pump(1.5, t => { double a = 14 * t; Send((float)Math.Sin(a), (float)-Math.Cos(a), 0, (float)-Math.Sin(a), (float)-Math.Cos(a)); });
        double fps = (app.Frames - f0) / 1.5;
        Shot("sweeping");
        Console.WriteLine($"      {fps:0} frames per second while sweeping, {app.Wheel.Sand.Count} grains");
        Send(0.87f, -0.5f);
        Pump(2.0);
        Expect(app.Wheel.Selected == 1, "holding at two o'clock keeps the race car selected");
        Expect(app.Wheel.Sand.Count == 0, "thrown sand has faded after holding still");
        Expect(app.Wheel.Ambient.Count > 10000, "sand still surrounds the wheel");
        using var me = Process.GetCurrentProcess(); var cpu = me.TotalProcessorTime; long still = app.Frames; Pump(1);
        me.Refresh(); Console.WriteLine($"      holding: {app.Frames - still} frames per second, {(me.TotalProcessorTime - cpu).TotalMilliseconds / 10:0}% of one core (including the simulator)");
        Send(0.87f, -0.5f, Buttons.Mute); Send(0.87f, -0.5f); Pump(0.5);
        Expect(app.View.Mic == MicState.Muted && sim.MuteLight, "mute button turns the indicator and light on (pretend microphones)");
        Shot("holding");
        Send(0.87f, -0.5f, Buttons.R3); Send(0.87f, -0.5f); Pump(0.1); Send(0, 0); Pump(0.3);
        Expect(app.Wheel.Chosen == 1 && app.Phrase.Text == "… → Frame pacing" && app.Phrase.Opacity > 0.9f, "R3 with one side lit locks that half and shows the unfinished sentence");
        Shot("locked");
        Send(0, 0, 0, 0.87f, -0.5f); Pump(0.3);
        Expect(app.Phrase.Text == "Summarise → Frame pacing", "pointing the left stick completes the sentence");
        Shot("sentence");
        Send(0, 0, Buttons.L3, 0.87f, -0.5f); Send(0, 0, 0, 0.87f, -0.5f); Pump(0.15);
        Expect(app.Phrase.Text == "Summarise → Frame pacing (preview only)" && app.Wheel.Chosen < 0, "L3 confirms the pair and says it is only a preview");
        Shot("decided");
        Send(0, 0); Send(0.87f, -0.5f); Pump(0.2);
        Send(0.87f, -0.5f, Buttons.Right); Send(0.87f, -0.5f); Pump(0.04); Shot("switching"); Pump(0.3);
        Expect(app.Wheel.Current == 1 && app.Wheel.Selected == -1 && app.View.Label == "Actions", "D-pad right opens Actions and drops the old target");
        Send(0.87f, -0.5f, Buttons.R3); Send(0.87f, -0.5f); Pump(0.1);
        Expect(app.View.Label == "Actions", "R3 does nothing until the stick is recentred");
        Send(0, 0); Send(0.87f, -0.5f); Pump(0.3);
        Expect(app.View.Label == "Plan" && app.Wheel.Ambient.Count > 10000, "after recentring it picks from Actions, still surrounded by sand");
        Shot("actions");
        Send(0.87f, -0.5f, 0, -0.87f, 0.5f); Pump(0.3);
        Expect(app.Wheel.Selected == 1 && app.LeftWheel.Selected == 4 && app.LeftView.Label == "Faster", "each stick picks on its own wheel");
        Send(0.87f, -0.5f, Buttons.R3 | Buttons.L3, -0.87f, 0.5f); Send(0.87f, -0.5f, 0, -0.87f, 0.5f); Pump(0.1);
        Expect(app.Phrase.Text == "Faster → Plan (preview only)", "with both sides lit one click confirms the pair");
        Shot("both");
        active = false; wake.Set(); Pump(0.3);
        Expect(!app.Wheel.Visible && !app.LeftWheel.Visible, "losing the window hides both wheels");
        long hidden = app.Frames; Pump(0.3);
        Expect(app.Frames == hidden, "nothing is drawn while hidden");
        Expect(!app.Watching, "it stops looking at the window while hidden");
        active = true; wake.Set(); Pump(0.2);
        Expect(!app.Wheel.Visible, "it does not come back by itself");
        app.Quit(); loop.Join(3000);
        sim.Close();
        return _failed;
    }

    /// <summary>Mutes and unmutes the real microphones once, then confirms they are back as they were.</summary>
    public static int Mics()
    {
        var d = new WindowsMics();
        var before = d.Active();
        foreach (var m in before) Console.WriteLine($"      {m.Name}: muted={m.Muted} default={m.IsDefault}");
        if (MicPolicy.Judge(before) != MicState.Live) { Console.WriteLine("SKIP  no microphone is live; leaving everything alone"); return 0; }
        try
        {
            var p = new MicPolicy(d);
            Expect(p.Toggle() == MicState.Muted && d.Active().All(m => m.Muted == true), "one press mutes every microphone");
            Thread.Sleep(300);
            Expect(p.Refresh() == MicState.Muted, "still muted a moment later");
            p.Toggle();
        }
        finally
        {
            foreach (var m in before)
                if (d.Active().FirstOrDefault(x => x.Id == m.Id) is { Id: not null } now && now.Muted != m.Muted && m.Muted is { } was) d.SetMute(m.Id, was);
        }
        Expect(d.Active().OrderBy(m => m.Id).SequenceEqual(before.OrderBy(m => m.Id)), "a second press restores every microphone exactly");
        return _failed;
    }

    /// <summary>Reads the real controller for three seconds and shows the orange light for the middle one.</summary>
    public static int Pad()
    {
        using var pad = new UsbPad(new AutoResetEvent(false));
        Thread.Sleep(1000);
        long n0 = pad.Reports; pad.SetMuteLight(true); Thread.Sleep(1000);
        long n1 = pad.Reports; pad.SetMuteLight(false); Thread.Sleep(1000);
        var got = pad.Samples.ToArray();
        Expect(got.Length > 0 && got[^1].Connected, "controller found and reporting");
        if (got.Length > 0)
        {
            var on = got.Where(s => s.Connected).ToArray();
            Console.WriteLine($"      {n1 - n0} reports per second; stick x {on.Min(s => s.X):0.000}..{on.Max(s => s.X):0.000}, y {on.Min(s => s.Y):0.000}..{on.Max(s => s.Y):0.000}; buttons {on[^1].Buttons}");
            Expect(n1 - n0 > 100, "still reporting while the light is on");
        }
        return _failed;
    }
}
