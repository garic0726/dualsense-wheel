using System.Diagnostics;

namespace DualSenseWheel;

/// <summary>The live loop: controller in, wheel out. Sleeps whenever nothing is changing.</summary>
public sealed class App(IPad pad, Func<IMicDevices> mics, string? micMemory, AutoResetEvent wake, Func<nint>? fixedTarget = null)
{
    readonly SettingsFile _settings = new(Settings.FindFile());
    /// <summary>The right stick's wheel, then the left's.</summary>
    readonly Wheel[] _wheels = [new(), new(Side.Left)];
    readonly View[] _views = [new(), new(mic: false)];
    readonly Phrase _phrase = new();
    readonly object _micGate = new();
    (MicState State, bool Announce)? _micNews;
    volatile bool _quit;
    (nint Window, bool Is) _seen;

    public Wheel Wheel => _wheels[0];
    public View View => _views[0];
    public Wheel LeftWheel => _wheels[1];
    public View LeftView => _views[1];
    public Phrase Phrase => _phrase;
    public nint OverlayHandle { get; private set; }
    public List<double>? FrameTimes;
    public long Frames;
    /// <summary>The glass is showing the live window.</summary>
    public bool SeesWindow { get; private set; }
    public bool Watching { get; private set; }

    public void Quit() { _quit = true; wake.Set(); }

    /// <summary>The window in front, if the wheels may open over it.</summary>
    nint Target()
    {
        nint w = Native.GetForegroundWindow();
        if (fixedTarget != null) return fixedTarget();
        if (w == 0 || Native.IsIconic(w)) return 0;
        if (w != _seen.Window)
        {
            bool match = false;
            Native.GetWindowThreadProcessId(w, out uint pid);
            try
            {
                using var p = Process.GetProcessById((int)pid);
                match = _settings.Current.Covers(p.ProcessName);
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException) { }
            _seen = (w, match);
        }
        return _seen.Is ? w : 0;
    }

    public unsafe void Run()
    {
        _settings.Refresh();
        Overlay? overlay = new();
        OverlayHandle = overlay.Handle;
        using var worker = new MicWorker(mics, micMemory, (state, announce) =>
        {
            pad.SetMuteLight(state == MicState.Muted);      // orange only when Windows confirms every mic
            lock (_micGate) _micNews = (state, announce || _micNews?.Announce == true);
            wake.Set();
        });
        Wheel.MutePressed += worker.Toggle;             // one of them is enough
        foreach (var wheel in _wheels)
            wheel.Missed += tilt => Log.Write($"{(wheel.Side == Side.Right ? "R3" : "L3")} pressed with nothing lit (stick tilt {tilt:0.00}); nothing confirmed");
        var pair = new Pair(Wheel, LeftWheel);
        pair.Decided += (l, r) =>
        {
            string words = Pair.Say(Wheel.Context, l, r);
            View.Flash(r, 1); LeftView.Flash(l, 1);
            _phrase.Report(words + " (preview only)", pair);
            Log.Write($"Confirmed {Wheel.Context.Name}: {words} (preview only, nothing opened)");
        };
        pair.Chose += (side, i) =>
        {
            _views[side == Side.Right ? 0 : 1].Flash(i, 0.5f);
            Log.Write($"{(side == Side.Right ? "R3" : "L3")} locked {Wheel.Context.On(side)[i]!.Name}");
        };
        pair.Alone += i =>
        {
            View.Confirm(Wheel.Items[i]!.Name, i);
            Log.Write($"R3 on {Wheel.Context.Name} / {Wheel.Items[i]!.Name} (preview only, nothing opened)");
        };

        double last = Clock.Now, checkedSettings = last;
        bool animating = false;
        nint handle = wake.SafeWaitHandle.DangerousGetHandle();
        var place = new (float Cx, float Cy, float R)[2];
        int turns = 0;
        (int L, int T) corner = default;
        while (!_quit)
        {
            if (!animating)
            {
                Native.MsgWaitForMultipleObjectsEx(1, &handle, _views.Any(v => v.Showing) ? 15u : 100u, 0x04FF, 4);
                last = Clock.Now;
            }
            while (Native.PeekMessage(out var m, 0, 0, 0, 1)) Native.DispatchMessage(ref m);

            double now = Clock.Now;
            bool redraw = false;
            if (now - checkedSettings > 0.5) { checkedSettings = now; redraw = _settings.Refresh(); if (redraw) _seen = default; }
            var s = _settings.Current;

            nint target = Target();
            bool active = target != 0;
            bool any = false;
            while (pad.Samples.TryDequeue(out var sample)) { pair.Step(sample, active, s); any = true; }
            if (!active && Wheel.Visible) { pair.Hide(); any = true; }
            if (Wheel.Turns != turns) { turns = Wheel.Turns; Log.Write("Opened " + Wheel.Context.Name); }

            lock (_micGate)
                if (_micNews is { } news) { View.SetMic(news.State, news.Announce && active); _micNews = null; any = true; }

            if (active && Native.DwmGetWindowAttribute(target, 9, out var rc, 16) == 0 && rc.W > 0)
            {
                for (int i = 0; i < 2; i++)
                {
                    var next = Overlay.Layout(rc.L, rc.T, rc.W, rc.H, s, _wheels[i].Side);
                    if (next != place[i]) { place[i] = next; redraw = true; }
                }
                corner = (rc.L, rc.T);
            }

            float dt = (float)Math.Clamp(now - last, 1 / 1000.0, 0.05);
            last = now;
            // The window is only looked at while the wheel is on screen.
            if (!active) overlay.Watch(0);
            else if (Wheel.Visible) overlay.Watch(target);
            else if (View.Opacity == 0) overlay.Watch(0);
            Watching = overlay.Watching;
            if (View.Opacity == 0 && Wheel.Visible && overlay.Waiting()) { animating = true; Thread.Sleep(2); continue; }

            // Each wheel moves tens of thousands of grains, so they take a processor core each.
            bool right = false, left = false;
            if (s.LeftWheel && Wheel.Visible) Parallel.Invoke(() => right = _views[0].Advance(_wheels[0], dt, s), () => left = _views[1].Advance(_wheels[1], dt, s));
            else { right = _views[0].Advance(_wheels[0], dt, s); left = _views[1].Advance(_wheels[1], dt, s); }
            animating = right || left;
            animating |= _phrase.Advance(pair, Wheel.Visible, dt);
            if (!_views.Any(v => v.Showing) || place[0].R < 20) { overlay.Hide(); animating = false; continue; }
            // Never linger over another program while fading out.
            if (!active) { overlay.Hide(); continue; }
            if (!animating && !redraw && !any) continue;
            try
            {
                double t0 = Clock.Now;
                overlay.Draw(place.AsSpan(0, s.LeftWheel ? 2 : 1), corner.L, corner.T, _views, _wheels, _phrase, s);
                SeesWindow = overlay.HasBackdrop;
                Frames++;
                FrameTimes?.Add(Clock.Now - t0);
            }
            catch (SharpGen.Runtime.SharpGenException e)
            {
                Log.Write("Graphics restarted: " + e.Message);      // driver update, GPU switch, etc.
                overlay.Dispose();
                Thread.Sleep(500);
                overlay = new Overlay();
                OverlayHandle = overlay.Handle;
                animating = true;
            }
        }
        overlay.Dispose();
    }
}
