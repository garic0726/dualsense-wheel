namespace DualSenseWheel;

/// <summary>
/// Makes one decision out of two wheels. Click a stick with both sides lit to confirm the pair, or click with one side lit
/// to lock that half, let go, and choose the other. No timing and no buttons pressed together.
/// </summary>
public sealed class Pair
{
    readonly Wheel _right, _left;
    readonly List<(Side Side, int Item)> _clicks = [];
    (int, int) _spent = (-1, -1);
    int _turns;
    bool _circle, _swallow, _both = true;

    public Pair(Wheel right, Wheel left)
    {
        (_right, _left) = (right, left);
        right.Confirmed += i => _clicks.Add((Side.Right, i));
        left.Confirmed += i => _clicks.Add((Side.Left, i));
    }

    /// <summary>Both halves chosen and confirmed: left item, right item.</summary>
    public event Action<int, int>? Decided;
    /// <summary>One half locked, waiting for the other.</summary>
    public event Action<Side, int>? Chose;
    /// <summary>With the left wheel switched off, the right one confirms by itself.</summary>
    public event Action<int>? Alone;

    Wheel On(Side side) => side == Side.Right ? _right : _left;

    /// <summary>A locked half stays what it is; bumping that stick does not change it.</summary>
    int Half(Wheel w) => w.Chosen >= 0 ? w.Chosen : w.Selected;
    public (int Left, int Right) Halves => (Half(_left), Half(_right));

    public static string Say(Context c, int left, int right) =>
        $"{(left < 0 ? "…" : c.Left[left]!.Name)} → {(right < 0 ? "…" : c.Right[right]!.Name)}";

    /// <summary>The decision so far, or nothing if there is no pair in the making.</summary>
    public string Sentence
    {
        get
        {
            var (l, r) = Halves;
            if (!_both || !_right.Visible || (_left.Chosen < 0 && _right.Chosen < 0 && (l < 0 || r < 0))) return "";
            string s = Say(_right.Context, l, r);
            return l >= 0 && r >= 0 && !_right.Context.Fits(l, r) ? s + " doesn't fit" : s;
        }
    }

    public void Hide() { _right.Hide(); _left.Hide(); Release(); _clicks.Clear(); }

    void Release() { _right.Chosen = _left.Chosen = -1; Bar(); }

    public void Step(Sample sample, bool active, Settings s)
    {
        _both = s.LeftWheel;
        // Circle first takes back a locked half; only a fresh press closes the wheels.
        bool circle = sample.Connected && (sample.Buttons & Buttons.Circle) != 0;
        if (circle && !_circle && (_right.Chosen >= 0 || _left.Chosen >= 0)) { _swallow = true; Release(); }
        if (!circle) _swallow = false;
        _circle = circle;
        if (_swallow) sample = sample with { Buttons = sample.Buttons & ~Buttons.Circle };

        _right.Step(sample, active, s);
        _left.Step(sample, active, s);
        if (!_right.Visible || _right.Turns != _turns || !_both) Release();
        _turns = _right.Turns;

        if (Halves != _spent) _spent = (-1, -1);
        foreach (var (side, item) in _clicks) if (Click(side, item)) break;     // two clicks at once are one decision
        _clicks.Clear();
        Bar();
    }

    /// <returns>true if that settled the pair.</returns>
    bool Click(Side side, int item)
    {
        if (!_both) { if (side == Side.Right) Alone?.Invoke(item); return true; }
        Wheel mine = On(side), other = On(side == Side.Right ? Side.Left : Side.Right);
        int half = Half(other);
        bool changing = mine.Chosen >= 0 && mine.Chosen != item;                // pointing elsewhere on a locked wheel: only re-lock
        var (l, r) = side == Side.Left ? (item, half) : (half, item);
        if (!changing && half >= 0 && _right.Context.Fits(l, r))
        {
            if ((l, r) == _spent) return true;                                  // the other thumb's click for the same decision
            Release();
            _spent = Halves;
            Decided?.Invoke(l, r);
            return true;
        }
        if (mine.Chosen == item) return false;
        mine.Chosen = item;
        Chose?.Invoke(side, item);
        return false;
    }

    /// <summary>Once one half is locked, items that do not go with it are barred on the other wheel. They keep their places.</summary>
    void Bar()
    {
        int right = 0, left = 0;
        for (int i = 0; i < 6; i++)
        {
            if (_left.Chosen >= 0 && !_right.Context.Fits(_left.Chosen, i)) right |= 1 << i;
            if (_right.Chosen >= 0 && !_right.Context.Fits(i, _right.Chosen)) left |= 1 << i;
        }
        (_right.Barred, _left.Barred) = (right, left);
    }
}

/// <summary>The sentence shown between the wheels.</summary>
public sealed class Phrase
{
    string _said = "", _then = "";
    float _left;

    public string Text { get; private set; } = "";
    public float Opacity { get; private set; }

    /// <summary>Report a decision for a moment.</summary>
    public void Report(string text, Pair pair) { _said = text; _then = pair.Sentence; _left = 2.2f; }

    public bool Advance(Pair pair, bool visible, float dt)
    {
        string now = pair.Sentence;
        if (!visible || (now != "" && now != _then)) _left = 0;     // something new is being chosen
        _left -= dt;
        string want = _left > 0 ? _said : now;
        if (want != "") Text = want;
        float goal = want != "" && visible ? 1 : 0, was = Opacity;
        Opacity += (goal - Opacity) * (1 - MathF.Exp(-dt / 0.05f));
        if (MathF.Abs(goal - Opacity) < 0.004f) Opacity = goal;
        return Opacity != was || _left > 0;
    }
}
