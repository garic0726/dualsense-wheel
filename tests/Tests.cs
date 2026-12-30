using System.Reflection;
using DualSenseWheel;

int failed = 0, run = 0;
foreach (var m in typeof(T).GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.DeclaredOnly))
{
    run++;
    try { m.Invoke(null, null); Console.WriteLine("PASS  " + m.Name.Replace('_', ' ')); }
    catch (TargetInvocationException e) { failed++; Console.WriteLine($"FAIL  {m.Name.Replace('_', ' ')}: {e.InnerException!.Message}"); }
}
Console.WriteLine($"{run - failed}/{run} passed");
return failed;

static class T
{
    static readonly Settings S = new();
    static void Is(bool ok, string why) { if (!ok) throw new Exception(why); }
    static (float X, float Y) At(double deg, double r = 1) => ((float)(r * Math.Sin(deg * Math.PI / 180)), (float)(-r * Math.Cos(deg * Math.PI / 180)));

    sealed class Rig
    {
        public readonly Wheel W; public int Mutes; public List<int> Confirms = []; public double Time = 1; public bool Active = true;
        public Rig(bool summon = true, Wheel? wheel = null) { W = wheel ?? new(); W.MutePressed += () => Mutes++; W.Confirmed += Confirms.Add; Go(0, 0); if (summon) { Go(0, 0, Buttons.Up); Go(0, 0); } }
        public void Go(float x, float y, Buttons b = 0) => W.Step(new Sample(Time += 0.004, true, x, y, b), Active, S);
        public void Point(double deg, double r = 1, Buttons b = 0) { var (x, y) = At(deg, r); Go(x, y, b); }
        public void Unplug() => W.Step(Sample.Disconnected(Time += 0.004), Active, S);
    }

    public static void Report_bytes_decode()
    {
        var r = new byte[64]; r[0] = 1; r[3] = 255; r[4] = 0; r[8] = 0x40 | 2; r[1] = 255; r[2] = 0; r[9] = 0xC2; r[10] = 4;
        var s = Sample.Parse(r, 0)!.Value;
        Is(s.X == 1 && s.Y == -1, $"stick {s.X},{s.Y}"); Is(s.LX == 1 && s.LY == -1, $"left stick {s.LX},{s.LY}");
        Is(s.Buttons == (Buttons.Circle | Buttons.Right | Buttons.R1 | Buttons.L3 | Buttons.R3 | Buttons.Mute), s.Buttons.ToString());
        r[8] = 8; r[3] = r[4] = 128; r[9] = r[10] = 0;
        Is(Sample.Parse(r, 0)!.Value is { X: 0, Y: 0, Buttons: Buttons.None }, "rest is not neutral");
        r[0] = 2; Is(Sample.Parse(r, 0) == null, "accepted another report type");
    }
    public static void Mute_light_report_touches_nothing_else()
    {
        var r = UsbPad.MuteLightReport(true);
        Is(r.Length == 48 && r[0] == 2 && r[2] == 1 && r[9] == 1 && r.Sum(b => b) == 4, "unexpected bytes");
    }
    public static void All_six_sectors_reachable()
    {
        var g = new Rig();
        for (int i = 0; i < 6; i++) { g.Point(i * 60); Is(g.W.Selected == i, $"{i * 60} degrees gave {g.W.Selected}"); }
        for (int i = 0; i < 6; i++) { g.Go(0, 0); g.Point(i * 60); Is(g.W.Selected == i, $"direct {i} gave {g.W.Selected}"); }
    }
    public static void Edge_jitter_does_not_flicker()
    {
        var g = new Rig(); g.Point(20); var rng = new Random(3); int changes = 0, was = g.W.Selected;
        for (int i = 0; i < 2000; i++) { g.Point(30 + (rng.NextDouble() - 0.5) * 8); if (g.W.Selected != was) { changes++; was = g.W.Selected; } }
        Is(changes == 0, $"{changes} changes");
    }
    public static void Dead_zone_has_two_thresholds()
    {
        var g = new Rig(); g.Point(60, 0.30); Is(g.W.Selected == -1, "selected at 30%");
        g.Point(60, 0.40); Is(g.W.Selected == 1, "not selected at 40%");
        g.Point(60, 0.30); Is(g.W.Selected == 1, "dropped at 30%");
        g.Point(60, 0.20); Is(g.W.Selected == -1, "kept at 20%");
    }
    public static void Summon_while_tilted_needs_recentring()
    {
        var g = new Rig(false); g.Point(60); g.Point(60, 1, Buttons.Up); g.Point(60);
        Is(g.W.Visible && g.W.Selected == -1, "picked an old direction");
        g.Go(0, 0); g.Point(60); Is(g.W.Selected == 1, "never armed");
    }
    public static void Unplug_clears_and_reconnect_is_neutral()
    {
        var g = new Rig(); g.Point(60); g.Unplug(); Is(!g.W.Visible && g.W.Selected == -1, "still showing");
        g.Point(60, 1, Buttons.Up | Buttons.Mute); Is(!g.W.Visible && g.Mutes == 0, "held buttons counted as presses on reconnect");
    }
    public static void Losing_the_window_hides()
    {
        var g = new Rig(); g.Point(60); g.Active = false; g.Point(60); Is(!g.W.Visible, "visible");
        g.Go(0, 0, Buttons.Up); Is(!g.W.Visible, "summoned over another program");
        g.Active = true; g.Go(0, 0, Buttons.Up); Is(!g.W.Visible, "a held button summoned it");
    }
    public static void Circle_dismisses() { var g = new Rig(); g.Point(60); g.Point(60, 1, Buttons.Circle); Is(!g.W.Visible, "visible"); }
    static readonly Buttons[] Pad = [Buttons.Up, Buttons.Right, Buttons.Down, Buttons.Left];
    public static void Each_direction_opens_its_context()
    {
        for (int i = 0; i < 4; i++)
        {
            var g = new Rig(false); g.Go(0, 0, Pad[i]); Is(g.W.Visible && g.W.Current == i, $"summon {Pad[i]} gave {g.W.Current}");
            for (int j = 0; j < 4; j++) { g.Go(0, 0); g.Go(0, 0, Pad[j]); Is(g.W.Current == j, $"{Pad[j]} gave {g.W.Current}"); }
        }
        Is(Context.All.Length == 4 && Context.All.All(c => c.Right.Length == 6 && c.Left.Length == 6), "every wheel needs six slots");
        Is(Context.All.All(c => c.Right.Concat(c.Left).All(i => i != null)), "a shipped slot is empty");
    }
    public static void Changing_context_drops_the_target_until_recentred()
    {
        var g = new Rig(); for (int i = 0; i < 50; i++) g.Point(60);
        g.Point(60, 1, Buttons.Right | Buttons.R3); Is(g.W.Current == 1 && g.W.Selected == -1 && g.Confirms.Count == 0, "same report: " + Got(g));
        for (int i = 0; i < 50; i++) g.Point(60 + i);
        g.Point(60, 1, Buttons.R3); Is(g.W.Selected == -1 && g.Confirms.Count == 0, "picked without recentring");
        g.Go(0, 0); g.Point(60); g.Point(60, 1, Buttons.R3); Is(g.Confirms.SequenceEqual([1]), Got(g));
        g.Point(60, 1, Buttons.R3 | Buttons.Down); g.Point(60, 1, Buttons.R3); Is(g.W.Selected == -1 && g.Confirms.Count == 1, "R3 held through a change");
    }
    public static void Pressing_the_open_context_again_keeps_the_target()
    {
        var g = new Rig(); g.Point(60); int turns = g.W.Turns; g.Point(60, 1, Buttons.Up); g.Point(60);
        Is(g.W.Selected == 1 && g.W.Turns == turns, "target lost");
    }
    public static void Rolling_across_the_DPad_changes_once()
    {
        var g = new Rig(); g.Go(0, 0, Buttons.Right); g.Go(0, 0, Buttons.Right | Buttons.Down); g.Go(0, 0, Buttons.Down);
        Is(g.W.Current == 1, $"rolled to {g.W.Current}");
        g.Go(0, 0); g.Go(0, 0, Buttons.Down | Buttons.Left); Is(g.W.Current == 1, "a diagonal chose"); g.Go(0, 0, Buttons.Left); Is(g.W.Current == 3, "never settled");
    }
    public static void Empty_slots_cannot_be_lit_or_confirmed()
    {
        Item?[] few = [new("A", 0), new("B", 1), null, null, null, null];
        var g = new Rig(true, new Wheel(Side.Right, [new("Few", 6, few, few)]));
        for (int i = 0; i < 50; i++) g.Point(240);
        g.Point(240, 1, Buttons.R3); Is(g.W.Selected == -1 && g.Confirms.Count == 0, Got(g));
        g.Point(0); Is(g.W.Selected == 0, "neighbour unreachable");
    }
    public static void Left_wheel_uses_only_the_left_stick()
    {
        Wheel l = new(Side.Left), r = new(); var got = new List<string>(); double t = 1;
        l.Confirmed += i => got.Add("L" + i); r.Confirmed += i => got.Add("R" + i);
        void Go(double? left, double? right, Buttons b = 0)
        {
            var (lx, ly) = left is { } a ? At(a) : (0, 0); var (x, y) = right is { } c ? At(c) : (0, 0);
            foreach (var w in new[] { l, r }) w.Step(new Sample(t += 0.004, true, x, y, b, lx, ly), true, S);
        }
        Go(null, null); Go(null, null, Buttons.Down); Go(null, null);
        Is(l.Visible && r.Visible && l.Current == 2 && r.Current == 2, "the D-pad did not open both");
        Go(120, null); Is(l.Selected == 2 && r.Selected == -1, "left stick"); Go(120, 300); Is(l.Selected == 2 && r.Selected == 5, "both sticks");
        Go(120, 300, Buttons.L3); Go(120, 300); Go(120, 300, Buttons.R3); Go(120, 300);
        Is(got.SequenceEqual(["L2", "R5"]), string.Join(",", got));
        int missed = 0; l.Missed += _ => missed++; Go(null, 300); Go(null, 300, Buttons.L3); Go(null, 300);
        Is(got.Count == 2 && missed == 1, "L3 with the left stick centred");
        Go(120, 300, Buttons.Circle); Is(!l.Visible && !r.Visible, "Circle left one open");
    }
    sealed class Duo
    {
        public readonly Wheel R = new(), L = new(Side.Left); public readonly Pair P; public List<string> Log = []; double _t = 1; public Settings Set = new();
        public Duo(Buttons open = Buttons.Up)
        {
            P = new(R, L); P.Decided += (l, r) => Log.Add(Pair.Say(R.Context, l, r)); P.Chose += (s, i) => Log.Add($"lock {s} {i}"); P.Alone += i => Log.Add($"alone {i}");
            Go(-1, -1); Go(-1, -1, open); Go(-1, -1);
        }
        /// <summary>Hold both sticks for 100 ms, buttons on the last report only. Sectors, or -1 for centred.</summary>
        public void Go(int left, int right, Buttons b = 0)
        {
            var (lx, ly) = left < 0 ? (0, 0) : At(left * 60); var (x, y) = right < 0 ? (0, 0) : At(right * 60);
            for (int i = 0; i < 25; i++) P.Step(new Sample(_t += 0.004, true, x, y, i == 24 ? b : 0, lx, ly), true, Set);
        }
        public void Is(string why, params string[] want) { T.Is(Log.SequenceEqual(want), $"{why}: got [{string.Join(", ", Log)}]"); }
    }
    public static void Pair_both_lit_one_click_confirms()
    {
        foreach (var b in new[] { Buttons.L3, Buttons.R3, Buttons.L3 | Buttons.R3 }) { var d = new Duo(); d.Go(1, 1, b); d.Is(b.ToString(), "Summarise → Frame pacing"); }
    }
    public static void Pair_both_thumbs_make_one_decision()
    {
        var d = new Duo(); d.Go(1, 1, Buttons.L3); d.Go(1, 1, Buttons.R3); d.Is("second thumb", "Summarise → Frame pacing");
        d.Go(1, 2, Buttons.R3); d.Is("a new pair", "Summarise → Frame pacing", "Summarise → Radio tracker");
    }
    public static void Pair_one_half_at_a_time_in_either_order()
    {
        var d = new Duo(); d.Go(1, -1, Buttons.L3); d.Go(-1, -1); Is(d.P.Sentence == "Summarise → …", d.P.Sentence);
        d.Go(-1, 1); Is(d.P.Sentence == "Summarise → Frame pacing", d.P.Sentence); d.Go(-1, 1, Buttons.R3); d.Is("left first", "lock Left 1", "Summarise → Frame pacing");
        Is(d.L.Chosen < 0 && d.R.Chosen < 0, "still locked afterwards");
        d = new Duo(); d.Go(-1, 1, Buttons.R3); d.Go(1, -1, Buttons.L3); d.Is("right first", "lock Right 1", "Summarise → Frame pacing");
    }
    public static void Pair_a_bump_cannot_change_a_locked_half()
    {
        var d = new Duo(); d.Go(1, -1, Buttons.L3); d.Go(4, 1); Is(d.P.Sentence == "Summarise → Frame pacing", d.P.Sentence);
        d.Go(4, 1, Buttons.R3); d.Is("bumped", "lock Left 1", "Summarise → Frame pacing");
        d = new Duo(); d.Go(1, -1, Buttons.L3); d.Go(4, 1, Buttons.L3); d.Is("clicking elsewhere only re-locks", "lock Left 1", "lock Left 4");
    }
    public static void Pair_Circle_takes_back_the_half_then_closes()
    {
        var d = new Duo(); d.Go(1, -1, Buttons.L3); d.Go(-1, -1, Buttons.Circle);
        for (int i = 0; i < 20; i++) d.P.Step(new Sample(50 + i * 0.004, true, 0, 0, Buttons.Circle), true, S);
        Is(d.R.Visible && d.L.Visible && d.L.Chosen < 0, "holding Circle closed the wheels or kept the lock");
        d.P.Step(new Sample(60, true, 0, 0, 0), true, S); d.P.Step(new Sample(61, true, 0, 0, Buttons.Circle), true, S); Is(!d.R.Visible && !d.L.Visible, "second press did not close");
    }
    public static void Pair_context_change_focus_loss_and_unplug_drop_the_half()
    {
        var d = new Duo(); d.Go(1, -1, Buttons.L3); d.Go(-1, -1, Buttons.Right); d.Go(-1, 1, Buttons.R3); d.Is("context", "lock Left 1", "lock Right 1");
        d = new Duo(); d.Go(1, -1, Buttons.L3); d.P.Step(new Sample(90, true, 0, 0, 0), false, S); Is(d.L.Chosen < 0 && d.P.Sentence == "", "focus loss");
        d = new Duo(); d.Go(1, -1, Buttons.L3); d.P.Step(Sample.Disconnected(90), true, S); Is(d.L.Chosen < 0 && d.P.Sentence == "", "unplugged");
    }
    public static void Pair_that_does_not_fit_cannot_be_confirmed()
    {
        var d = new Duo(Buttons.Left); d.Go(3, -1, Buttons.L3); d.Go(-1, 0, Buttons.R3); Is(d.R.Selected < 0, "Home lit for Sort"); d.Is("Sort Home", "lock Left 3");
        d.Go(-1, 1, Buttons.R3); d.Is("Sort Library", "lock Left 3", "Sort → Library");
        d = new Duo(Buttons.Left); d.Go(3, 0, Buttons.R3); d.Is("both lit but unfit only locks", "lock Right 0");
        foreach (var c in Context.All) for (int i = 0; i < 6; i++) Is(Enumerable.Range(0, 6).Any(j => c.Fits(i, j)) && Enumerable.Range(0, 6).Any(j => c.Fits(j, i)), $"{c.Name} {i} fits nothing");
    }
    public static void Pair_right_wheel_alone_still_confirms()
    {
        var d = new Duo { Set = new Settings { LeftWheel = false } }; d.Go(1, 1, Buttons.R3); d.Go(2, 1, Buttons.L3); d.Is("left off", "alone 1");
    }
    static string Got(Rig g) => "confirmed [" + string.Join(",", g.Confirms) + "]";
    public static void R3_confirms_once_per_press()
    {
        var g = new Rig(); for (int i = 0; i < 50; i++) g.Point(60);
        for (int i = 0; i < 50; i++) g.Point(60, 1, Buttons.R3);
        Is(g.Confirms.SequenceEqual([1]) && g.W.Visible, Got(g));
        g.Point(60); g.Point(60, 1, Buttons.R3); Is(g.Confirms.Count == 2, Got(g));
        g.Point(60); g.Point(60, 1, Buttons.R1); Is(g.Confirms.Count == 2, "R1 confirmed");
    }
    public static void Clicking_the_stick_cannot_shift_the_target()
    {
        var g = new Rig(); for (int i = 0; i < 50; i++) g.Point(60);
        for (int i = 0; i < 8; i++) g.Point(100);                       // tilted over the edge for 32 ms by the push
        g.Point(100, 1, Buttons.R3); Is(g.Confirms.SequenceEqual([1]) && g.W.Selected == 1, Got(g));
        for (int i = 0; i < 50; i++) { g.Point(180, 1, Buttons.R3); Is(g.W.Selected == 1, "moved while held"); }
        g.Point(180); Is(g.W.Selected == 3 && g.Confirms.Count == 1, "stuck after letting go");
        for (int i = 0; i < 25; i++) g.Point(180);                      // 100 ms is a real move
        g.Point(180, 1, Buttons.R3); Is(g.Confirms.SequenceEqual([1, 3]), Got(g));
    }
    public static void R3_does_nothing_without_a_lit_sector()
    {
        var g = new Rig(false); g.Point(60, 1, Buttons.R3); g.Go(0, 0); Is(g.Confirms.Count == 0, "wheel hidden");
        g.Go(0, 0, Buttons.Up); g.Go(0, 0, Buttons.R3); for (int i = 0; i < 50; i++) g.Point(60, 1, Buttons.R3);
        Is(g.Confirms.Count == 0, "pressed at the centre, then moved");
        g.Go(0, 0); g.Point(60); g.Point(60, 1, Buttons.R3 | Buttons.Circle); Is(g.Confirms.Count == 0, "dismiss lost to confirm");
        g = new Rig(); g.Point(60); g.Unplug(); g.Point(60, 1, Buttons.R3); Is(g.Confirms.Count == 0, "reconnect");
        g = new Rig(); g.Point(60); g.Active = false; g.Point(60, 1, Buttons.R3); Is(g.Confirms.Count == 0, "another program in front");
    }
    public static void Mute_works_anywhere_once_per_press()
    {
        var g = new Rig(false) { Active = false };
        for (int i = 0; i < 50; i++) g.Go(0, 0, Buttons.Mute);
        g.Go(0, 0); g.Go(0, 0, Buttons.Mute); Is(g.Mutes == 2, $"{g.Mutes}");
    }

    public static void Holding_still_throws_no_sand()
    {
        var g = new Rig(); g.Point(60); var rng = new Random(5);
        for (int i = 0; i < 250; i++) g.Point(60);
        long n = g.W.Sand.TotalCreated;
        for (int i = 0; i < 2500; i++) { var (x, y) = At(60); g.Go(x + (rng.Next(3) - 1) / 127f, y + (rng.Next(3) - 1) / 127f); }
        Is(g.W.Sand.TotalCreated == n, $"{g.W.Sand.TotalCreated - n} grains from jitter");
        for (int i = 0; i < 150; i++) g.W.Sand.Advance(1 / 120f);
        Is(g.W.Sand.Count == 0, "grains never faded");
    }
    public static void Drift_at_rest_makes_no_sand()
    {
        var g = new Rig(); for (int i = 0; i < 5000; i++) { var (x, y) = At(i, 0.08); g.Go(x, y); }
        Is(g.W.Sand.TotalCreated == 0, $"{g.W.Sand.TotalCreated}");
    }
    public static void Sand_always_surrounds_the_rim()
    {
        foreach (double mag in new[] { 0.0, 1.0 })
        {
            var g = new Rig(); for (int i = 0; i < 300; i++) { g.Point(60, mag); g.W.AdvanceSand(1 / 120f, S); }
            var bins = new int[12];
            foreach (var d in g.W.Ambient.Dots) { float r = MathF.Sqrt(d.X * d.X + d.Y * d.Y); if (r is > 0.9f and < 1.5f) bins[(int)((MathF.Atan2(d.X, -d.Y) / MathF.Tau + 1) % 1 * 12) % 12]++; }
            Is(bins.Min() > 150, $"stick {mag}: gap, " + string.Join(",", bins));
            Is(bins.Max() > bins.Min() * 4, $"stick {mag}: a uniform halo, " + string.Join(",", bins));
        }
    }
    public static void No_sand_follows_the_thumb_across_the_glass()
    {
        var g = new Rig(); var rng = new Random(9); int stray = 0, seen = 0; double deg = 0, mag = 0;
        for (int i = 0; i < 4000; i++)
        {
            if (i % 60 == 0) deg = rng.NextDouble() * 360;
            mag = i % 60 < 30 ? Math.Min(1, mag + 0.1) : Math.Max(0, mag - 0.1);
            g.Point(deg + (i % 60) * 4, mag);
            if (i % 2 == 0) g.W.AdvanceSand(1 / 120f, S);
            if (i % 40 != 0) continue;
            foreach (var s in g.W.Sand.Grains) { seen++; if (s.X * s.X + s.Y * s.Y < 0.8f * 0.8f) stray++; }
            foreach (var d in g.W.Ambient.Dots) if (d.X * d.X + d.Y * d.Y < 0.8f * 0.8f) stray++;
        }
        var o = new Rig(); for (int i = 0; i < 100; i++) o.Point(200);
        for (int i = 0; i < 400; i++) o.W.Sand.Advance(0.01f);
        long still = o.W.Sand.TotalCreated;
        for (int n = 0; n < 5; n++) { for (int i = 20; i >= 0; i--) o.Point(200, i / 20.0); for (int i = 0; i <= 20; i++) o.Point(200, i / 20.0); }
        Is(o.W.Sand.TotalCreated - still < 5, $"{o.W.Sand.TotalCreated - still} grains from pushing straight in and out");
        Is(seen > 1000, $"only {seen} thrown grains"); Is(stray == 0, $"{stray} grains on the glass");
    }
    public static void Sand_is_lively_even_at_rest()
    {
        float Pace(float activity)
        {
            var s = new Settings { SandActivity = activity }; var a = new Ambient(); for (int i = 0; i < 300; i++) a.Advance(1 / 120f, 0, 0, s);
            var was = a.Dots.ToArray(); for (int i = 0; i < 12; i++) a.Advance(1 / 120f, 0, 0, s);
            return was.Zip(a.Dots.ToArray(), (p, q) => MathF.Sqrt((p.X - q.X) * (p.X - q.X) + (p.Y - q.Y) * (p.Y - q.Y))).Average() / 0.1f;
        }
        float calm = Pace(0), lively = Pace(1); Is(lively > calm * 2 && lively < 0.6f, $"calm {calm}, lively {lively}");
    }
    public static void Crest_follows_the_stick()
    {
        var g = new Rig();
        foreach (int deg in new[] { 60, 180, -60 })
        {
            for (int i = 0; i < 60; i++) { g.Point(deg); g.W.AdvanceSand(1 / 120f, S); }
            float off = g.W.Ambient.CrestAngle * 180 / MathF.PI - deg; off -= 360 * MathF.Round(off / 360);
            Is(MathF.Abs(off) < 5, $"{off} degrees away from {deg}");
        }
    }
    static (long Made, float Reach) Sweep(double seconds)
    {
        var g = new Rig(); int n = (int)(seconds / 0.004); float reach = 0;
        for (int i = 0; i <= 20; i++) g.Point(0, i / 20.0);
        for (int i = 0; i < 100; i++) g.Point(0);
        g.W.Sand.Clear(); g.Point(0); long before = g.W.Sand.TotalCreated;
        for (int i = 0; i <= n; i++) { g.Point(360.0 * i / n); g.W.Sand.Advance(0.004f); }
        for (int i = 0; i < 60; i++) { g.W.Sand.Advance(0.004f); foreach (var s in g.W.Sand.Grains) reach = MathF.Max(reach, MathF.Sqrt(s.X * s.X + s.Y * s.Y)); }
        return (g.W.Sand.TotalCreated - before, reach);
    }
    public static void Faster_sweeps_throw_more_and_farther()
    {
        var slow = Sweep(4); var fast = Sweep(0.35);
        Is(slow.Made > 100, $"slow made only {slow.Made}");
        Is(fast.Made > slow.Made * 1.8 && fast.Reach > slow.Reach + 0.1f, $"slow {slow}, fast {fast}");
    }
    public static void Reversal_leaves_a_wake_the_old_way()
    {
        var g = new Rig(); for (int i = 0; i <= 50; i++) g.Point(i * 3.0);
        double before = g.W.Sand.Grains.ToArray().Average(s => (s.X * s.Vy - s.Y * s.Vx));
        long old = g.W.Sand.Count; g.Point(149); g.W.Sand.Advance(0.01f);
        double after = g.W.Sand.Grains.ToArray().Take((int)old).Average(s => (s.X * s.Vy - s.Y * s.Vx));
        Is(before > 0.1 && after > 0.1, $"{before} then {after}");
    }
    public static void Sand_never_overflows()
    {
        var g = new Rig(); for (int i = 0; i < 20000; i++) g.Point(i * 40.0);
        Is(g.W.Sand.Count <= Sand.Max, "overflow");
    }

    public static void Water_moves_spreads_and_settles()
    {
        var w = new Water(); w.Drop(0, 0, 1); w.Advance(1 / 120f, 0, 0);
        float Height(float x) => (float)w.Surface[(Water.N / 2 * Water.N + (int)((x + Water.Span) / (2 * Water.Span) * Water.N)) * 4 + 2];
        Is(MathF.Abs(Height(0.6f)) < 1e-5f, "reached the icons at once"); float most = 0;
        for (int i = 0; i < 100; i++) { w.Advance(1 / 120f, 0, 0); most = MathF.Max(most, MathF.Abs(Height(0.6f))); }
        Is(most > 2e-4f, $"the ring never arrived ({most})");
        var g = new Water(); for (int i = 0; i < 3000; i++) { float a = i * 0.3f; g.Advance(1 / 120f, 0.65f * MathF.Sin(a), 0.65f * MathF.Cos(a)); if (i % 20 == 0) g.Drop(0.3f, 0, 2.4f); }
        float wild = g.Steepest(); Is(float.IsFinite(wild) && wild < 6, $"unstable: {wild}");
        for (int i = 0; i < 480; i++) g.Advance(1 / 120f, 0, 0);
        Is(g.Steepest() < 0.3f, $"never calmed: {g.Steepest()}");
    }
    public static void Slower_water_travels_slower()
    {
        float Reach(float pace)
        {
            var w = new Water(); w.Drop(0, 0, 1); for (int i = 0; i < 36; i++) w.Advance(1 / 120f, 0, 0, pace);
            float far = 0;
            for (int x = Water.N / 2; x < Water.N; x++) if (MathF.Abs((float)w.Surface[(Water.N / 2 * Water.N + x) * 4 + 2]) > 5e-4f) far = (x + 0.5f) * 2 * Water.Span / Water.N - Water.Span;
            return far;
        }
        float fast = Reach(1), slow = Reach(0.45f); Is(slow > 0.05f && slow < fast * 0.75f, $"fast {fast}, slow {slow}");
    }
    public static void Ripples_never_move_a_target()
    {
        var g = new Rig(); var v = new DualSenseWheel.View(); g.Point(60);
        for (int i = 0; i < 400; i++) { g.Point(60); v.Confirm("x", 1); v.Advance(g.W, 1 / 120f, S); Is(g.W.Selected == 1, "selection changed"); }
    }

    public static void Mute_covers_all_and_restores_only_ours()
    {
        var d = new FakeMics(); d.SetMute("b", true); var p = new MicPolicy(d);
        Is(p.State == MicState.Live, "start"); Is(p.Toggle() == MicState.Muted, "mute");
        Is(p.Toggle() == MicState.Live, "unmute"); Is(d.List[0].Muted == false && d.List[1].Muted == true, "touched a mic the user had muted");
    }
    public static void Unknown_is_never_shown_as_muted()
    {
        var d = new FakeMics { List = [new("a", "A", true, true), new("b", "B", null, false)] };
        Is(new MicPolicy(d).State == MicState.Unknown, "claimed muted"); d.List.Clear();
        Is(new MicPolicy(d).State == MicState.Unknown, "no mics is not muted");
    }
    sealed class Stubborn : IMicDevices
    {
        public IReadOnlyList<Mic> Active() => [new("a", "A", false, true)];
        public void SetMute(string id, bool muted) { }
    }
    public static void Refused_mute_is_reported_live() => Is(new MicPolicy(new Stubborn()).Toggle() == MicState.Live, "claimed muted");
    public static void Mic_plugged_in_while_muted_is_muted_too()
    {
        var d = new FakeMics(); var p = new MicPolicy(d); p.Toggle(); d.List.Add(new("c", "C", false, false));
        Is(p.Refresh() == MicState.Muted && d.List[2].Muted == true, "new mic stayed live");
    }
    public static void Unmuting_in_Windows_is_respected()
    {
        var d = new FakeMics(); var p = new MicPolicy(d); p.Toggle(); d.SetMute("a", false);
        Is(p.Refresh() == MicState.Live && p.Refresh() == MicState.Live && d.List[0].Muted == false, "fought the user");
    }
    public static void Unplugged_mic_is_restored_later()
    {
        var d = new FakeMics(); var p = new MicPolicy(d); p.Toggle(); var b = d.List[1]; d.List.RemoveAt(1); p.Refresh(); p.Toggle();
        d.List.Add(b); p.Refresh(); Is(d.List[1].Muted == false, "left muted for good");
    }
    public static void Restart_remembers_but_never_remutes()
    {
        var d = new FakeMics(); var p = new MicPolicy(d); p.Toggle();
        var q = new MicPolicy(d, p.MutedByUs); Is(q.State == MicState.Muted && q.Toggle() == MicState.Live && d.List.All(m => m.Muted == false), "did not restore after restart");
        var r = new MicPolicy(d, ["a", "b"]); Is(r.Refresh() == MicState.Live, "re-muted at start");
    }

    public static void Settings_file_parses_and_clamps()
    {
        var s = Settings.Parse(File.ReadAllText(Settings.FindFile())); var d = new Settings();
        Is(s.ToJson() == d.ToJson(), "settings.json differs from the built-in defaults");
        Is(Settings.Parse("{\"sandLife\":99,\"clearAt\":0.9}") is { SandLife: 3, ClearAt: 0.35f }, "not clamped");
    }
    public static void Target_can_be_named_programs_or_everything()
    {
        Is(S.Covers("chatgpt") && !S.Covers("explorer"), "default"); var s = Settings.Parse("{\"targetProcesses\":[\"Code\",\"explorer\"]}");
        Is(s.Covers("Explorer") && !s.Covers("ChatGPT"), "list"); Is(Settings.Parse("{\"targetProcesses\":[\"*\"]}").Covers("anything"), "everything");
    }
    public static void Wheel_stays_inside_small_windows()
    {
        foreach (var (w, h) in new[] { (3840, 2100), (1200, 1900), (500, 900), (900, 400) })
        {
            var (cx, cy, r) = Overlay.Layout(0, 0, w, h, S);
            Is(cx - r >= 0 && cx + r <= w && cy - r >= 0 && cy + r <= h, $"{w}x{h}: {cx},{cy},{r}");
            var (lx, ly, lr) = Overlay.Layout(0, 0, w, h, S, Side.Left);
            Is(lx - lr >= 0 && ly == cy && lr == r && lx + lr < cx - r, $"{w}x{h}: left {lx},{ly},{lr} against {cx}");
        }
    }
}
