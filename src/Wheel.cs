namespace DualSenseWheel;

/// <summary>What the stick is pointing at. Six sectors, 0 at 12 o'clock, then clockwise.</summary>
public sealed class Selector
{
    public int Selected { get; private set; } = -1;
    /// <summary>False until the stick has been seen at rest, so an already-tilted stick never picks anything.</summary>
    public bool Armed { get; private set; }

    /// <summary>Clicking the stick can tilt it. A change this recent (seconds) is put down to the click.</summary>
    const double Settle = 0.08;
    int _steady = -1;
    double _steadyUntil = double.MinValue, _since = double.MinValue;

    public void Reset() { Selected = _steady = -1; Armed = false; _since = _steadyUntil = double.MinValue; }

    /// <summary>Pick what a stick click meant: the lit sector, or the one lit just before the click nudged it.</summary>
    public int Click(double time)
    {
        if (Selected >= 0 && _steady >= 0 && time - _since < Settle && time - _steadyUntil < Settle) Selected = _steady;
        return Selected;
    }

    public void Step(float x, float y, double time, Settings s)
    {
        int was = Selected;
        Point(x, y, s);
        if (Selected == was) return;
        if (time - _since >= Settle) { _steady = was; _steadyUntil = time; }
        _since = time;
    }

    void Point(float x, float y, Settings s)
    {
        float mag = MathF.Sqrt(x * x + y * y);
        if (mag < s.ClearAt) { Armed = true; Selected = -1; return; }
        if (!Armed || (Selected < 0 && mag < s.SelectAt)) return;

        float angle = MathF.Atan2(x, -y) * 180 / MathF.PI;      // clockwise from 12 o'clock
        if (Selected >= 0 && MathF.Abs(Wrap(angle - Selected * 60)) <= 30 + s.EdgeToleranceDegrees) return;
        Selected = ((int)MathF.Round(angle / 60) % 6 + 6) % 6;
    }

    static float Wrap(float a) => a - 360 * MathF.Round(a / 360);
}

/// <summary>Turns controller samples into wheel state. No drawing and no Windows calls.</summary>
public sealed class Wheel(Side side = Side.Right, Context[]? contexts = null)
{
    readonly Context[] _contexts = contexts ?? Context.All;
    readonly Selector _selector = new();
    Buttons _held;
    bool _connected, _dpadUsed;

    public Sand Sand { get; } = new();
    public Ambient Ambient { get; } = side == Side.Right ? new() : new(11, -1);
    public Side Side => side;
    float _x, _y;
    public (float X, float Y) Stick => (_x, _y);
    bool _locked;       // the stick is still down after a confirm, so the target stays put

    public void AdvanceSand(float dt, Settings s) { Sand.Advance(dt); Ambient.Advance(dt, _x, _y, s); }
    public bool Visible { get; private set; }
    /// <summary>Which context is open, in D-pad order.</summary>
    public int Current { get; private set; }
    /// <summary>Goes up whenever the wheel is summoned or changes context.</summary>
    public int Turns { get; private set; }
    public Context Context => _contexts[Current];
    public Context[] Contexts => _contexts;
    public Item?[] Items => Context.On(side);
    public int Selected => Visible && _selector.Selected is >= 0 and var i && Open(i) ? i : -1;
    /// <summary>The half of a pair already locked in on this wheel, or -1.</summary>
    public int Chosen { get; set; } = -1;
    /// <summary>One bit per item that cannot be picked just now.</summary>
    public int Barred { get; set; }
    bool Open(int i) => Items[i] != null && (Barred >> i & 1) == 0;
    public event Action? MutePressed;
    /// <summary>This wheel's stick was clicked on a lit sector.</summary>
    public event Action<int>? Confirmed;
    /// <summary>The stick was clicked with nothing lit, so nothing was confirmed. Gives the stick's tilt, 0 to 1.</summary>
    public event Action<float>? Missed;

    public void Hide()
    {
        Visible = _locked = false;
        _x = _y = 0;
        _selector.Reset();
        Sand.Release();
    }

    /// <param name="targetActive">A window the wheels may open over is in front.</param>
    public void Step(in Sample both, bool targetActive, Settings s)
    {
        // From here on, "the stick" and R3 mean this wheel's own.
        var sample = side == Side.Right ? both : both with
        {
            X = both.LX, Y = both.LY,
            Buttons = both.Buttons & ~Buttons.R3 | ((both.Buttons & Buttons.L3) != 0 ? Buttons.R3 : 0),
        };
        // Buttons already down when the controller appears are not presses.
        var pressed = _connected && sample.Connected ? sample.Buttons & ~_held : Buttons.None;
        int turn = Turn(sample, targetActive);
        _held = sample.Buttons;
        _connected = sample.Connected;

        // Privacy control: works whatever is in front.
        if ((pressed & Buttons.Mute) != 0) MutePressed?.Invoke();

        if (!sample.Connected || !targetActive) { if (Visible) Hide(); return; }
        if ((pressed & Buttons.Circle) != 0) { Hide(); return; }
        if (!Visible)
        {
            if (turn < 0) return;
            Visible = true;
            Show(turn);
        }
        else if (turn >= 0 && turn != Current) Show(turn);
        (_x, _y) = (sample.X, sample.Y);
        Sand.Stick(sample.X, sample.Y, sample.Time, s);
        if (_locked && (sample.Buttons & Buttons.R3) != 0) return;
        _locked = false;
        _selector.Step(sample.X, sample.Y, sample.Time, s);
        if ((pressed & Buttons.R3) == 0) return;
        int item = _selector.Click(sample.Time);
        if (item < 0 || !Open(item)) { Missed?.Invoke(MathF.Sqrt(_x * _x + _y * _y)); return; }    // nothing lit, nothing confirmed
        _locked = true;
        Confirmed?.Invoke(item);
    }

    /// <summary>The old target goes with the old context, and the stick must be recentred before it picks again.</summary>
    void Show(int context)
    {
        Current = context;
        Turns++;
        _locked = false;
        _selector.Reset();
    }

    /// <summary>One context per D-pad press, or -1. Rolling the thumb to another direction needs a fresh press.</summary>
    int Turn(in Sample sample, bool targetActive)
    {
        var d = sample.Buttons & Buttons.DPad;
        if (d == 0) { _dpadUsed = false; return -1; }
        if (!_connected || !sample.Connected || !targetActive) _dpadUsed = true;     // already down: not a press
        if (_dpadUsed) return -1;
        int turn = d switch { Buttons.Up => 0, Buttons.Right => 1, Buttons.Down => 2, Buttons.Left => 3, _ => -1 };
        _dpadUsed = turn >= 0;      // a diagonal waits until it settles on one direction
        return turn;
    }
}
