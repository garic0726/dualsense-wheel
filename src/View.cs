namespace DualSenseWheel;

/// <summary>Eases the wheel's state into what is drawn. Shared by the live overlay and the offline renders.</summary>
/// <param name="mic">Whether this wheel carries the microphone label.</param>
public sealed class View(bool mic = true)
{
    public float Opacity { get; private set; }
    public float[] Lit { get; } = new float[6];
    /// <summary>Text under the wheel: the context just opened, the lit item, or a confirm.</summary>
    public string Label { get; private set; } = "";
    public int Current { get; private set; }
    public int Previous { get; private set; }
    /// <summary>Cross-fade from the previous context's icons to the current ones, 0 to 1. Nothing moves.</summary>
    public float Swap { get; private set; } = 1;
    /// <summary>How far the unselected sectors have stepped back.</summary>
    public float Focus { get; private set; }
    public float LabelOpacity { get; private set; }
    public float MicOpacity { get; private set; }
    public MicState Mic { get; private set; }

    /// <summary>Brief flash of the sector just confirmed, 1 fading to 0.</summary>
    public float Pulse { get; private set; }

    /// <summary>The glow marking the selection: where it is, half its width, and how present it is (Focus).</summary>
    public float DropAngle { get; private set; }
    public float DropHalf { get; private set; } = MathF.PI / 6;
    /// <summary>Direction of the light the glass reflects. The stick tips it a little.</summary>
    public (float X, float Y) Light { get; private set; } = (-0.55f, -0.835f);

    public Water Water { get; } = new(mic ? 3 : 8);
    int _rippled = -1;
    float _dropSpin;
    float _micFlash, _notice;       // seconds left
    int _turns, _noticeItem;

    /// <summary>The locked half of a pair: which item, and how present its calmer outline is.</summary>
    public int Locked { get; private set; } = -1;
    public float Lock { get; private set; }
    /// <summary>How far each barred item has faded.</summary>
    public float[] Barred { get; } = new float[6];

    /// <summary>Flash and splash without changing the label.</summary>
    public void Flash(int item, float strength) { Pulse = strength; Splash(item, 2.4f * strength); }

    public void Confirm(string name, int item) { Notice(name + " (preview only)", item); Pulse = 1; Splash(item, 2.4f); }

    void Splash(int item, float strength)
    {
        float a = item * MathF.PI / 3;
        Water.Drop(0.65f * MathF.Sin(a), -0.65f * MathF.Cos(a), strength);
    }

    void Notice(string text, int item) { Label = text; _noticeItem = item; _notice = 1.4f; }

    public void SetMic(MicState state, bool announce)
    {
        if (announce) _micFlash = 1.8f;
        Mic = state;
    }

    public bool Showing => Opacity > 0 || MicOpacity > 0;

    /// <returns>true while something is still changing and another frame is needed.</returns>
    public bool Advance(Wheel wheel, float dt, Settings s)
    {
        bool moving = false;
        float Ease(float now, float goal, float seconds)
        {
            if (now == goal) return now;
            moving = true;
            float next = now + (goal - now) * (1 - MathF.Exp(-dt / seconds));
            return MathF.Abs(next - goal) < 0.004f ? goal : next;
        }

        Opacity = Ease(Opacity, wheel.Visible ? 1 : 0, 0.05f);
        if (_turns != wheel.Turns)
        {
            _turns = wheel.Turns;
            Previous = Opacity > 0.1f ? Current : wheel.Current;
            Current = wheel.Current;
            Swap = Previous == Current ? 1 : 0;
            if (Opacity <= 0.1f) Water.Clear();
            Water.Drop(0, 0, 2.2f);
            Pulse = 0;
            Notice(wheel.Context.Name, -1);
        }
        Swap = Ease(Swap, 1, 0.05f);
        int sel = wheel.Selected;
        for (int i = 0; i < 6; i++) Lit[i] = Ease(Lit[i], i == sel ? 1 : 0, 0.035f);
        Pulse = Ease(Pulse, 0, 0.12f);
        if (wheel.Chosen >= 0) Locked = wheel.Chosen;
        Lock = Ease(Lock, wheel.Chosen >= 0 ? 1 : 0, 0.05f);
        for (int i = 0; i < 6; i++) Barred[i] = Ease(Barred[i], wheel.Barred >> i & 1, 0.06f);
        if (!wheel.Visible) _notice = 0;
        if (_notice > 0) { _notice -= dt; moving = true; }
        if (sel >= 0 && (sel != _noticeItem || _notice <= 0)) { Label = wheel.Items[sel]!.Name; _notice = 0; }
        if (sel >= 0)
        {
            float goal = sel * MathF.PI / 3;
            if (Focus < 0.05f) (DropAngle, _dropSpin) = (goal, 0);      // appears in place, then flows
            const float k = 38;                                         // critically damped: no wobble past the target
            for (int i = 0; i < 4; i++)
            {
                float h = dt / 4, off = goal - DropAngle;
                off -= MathF.Tau * MathF.Round(off / MathF.Tau);
                _dropSpin += (off * k * k - 2 * k * _dropSpin) * h;
                DropAngle += _dropSpin * h;
            }
        }
        else _dropSpin = 0;
        DropHalf = MathF.PI / 6 + MathF.Min(0.30f, MathF.Abs(_dropSpin) * 0.022f);
        var (sx, sy) = wheel.Stick;
        float lx = -0.55f + 0.8f * sx, ly = -0.835f + 0.8f * sy, len = MathF.Max(0.2f, MathF.Sqrt(lx * lx + ly * ly)), mix = 1 - MathF.Exp(-dt / 0.09f);
        Light = (Light.X + (lx / len - Light.X) * mix, Light.Y + (ly / len - Light.Y) * mix);
        Focus = Ease(Focus, sel >= 0 ? 1 : 0, 0.05f);
        LabelOpacity = Ease(LabelOpacity, sel >= 0 || _notice > 0 ? 1 : 0, 0.05f);

        if (_micFlash > 0) { _micFlash -= dt; moving = true; }
        MicOpacity = Ease(MicOpacity, mic && (wheel.Visible || _micFlash > 0) ? 1 : 0, 0.06f);

        // The surrounding sand never rests while the wheel is up; hidden, nothing runs.
        if (Opacity > 0)
        {
            moving = true;
            wheel.AdvanceSand(dt, s);
            if (sel >= 0 && sel != _rippled) Splash(sel, 1.1f);
            _rippled = sel;
            if (s.Ripples > 0) Water.Advance(dt, 0.65f * sx, 0.65f * sy, s.RippleSpeed);
        }
        else wheel.Sand.Clear();
        return moving;
    }
}
