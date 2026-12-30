namespace DualSenseWheel;

/// <summary>
/// The surface of the glass, behaving like shallow water: a height field on a small grid, with real waves that spread, cross and die away.
/// Positions are in wheel radii from the centre, y down.
/// </summary>
public sealed class Water(int seed = 3)
{
    public const int N = 128;
    /// <summary>The grid runs from -Span to Span.</summary>
    public const float Span = 1.2f;
    const float Cell = 2 * Span / N, Speed = 1.15f, Step = 1 / 240f, Size = 0.050f;

    float[] _h = new float[N * N];
    readonly float[] _v = new float[N * N];
    static readonly float[] Keep = Damping();
    readonly Random _random = new(seed);
    readonly List<(float X, float Y, float Strength, float Age)> _splashes = [];
    float _left, _idle = 1.2f, _x, _y;

    /// <summary>Slope x, slope y, height, curvature; one set per grid point.</summary>
    public Half[] Surface { get; } = new Half[N * N * 4];

    /// <summary>Waves fade slowly in the middle and are swallowed at the rim, so nothing bounces back.</summary>
    static float[] Damping()
    {
        var keep = new float[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float px = (x + 0.5f) * Cell - Span, py = (y + 0.5f) * Cell - Span, over = Math.Clamp((MathF.Sqrt(px * px + py * py) - 0.88f) / 0.28f, 0, 1);
                keep[y * N + x] = MathF.Exp(-Step * (0.9f + 40 * over * over));
            }
        return keep;
    }

    public void Clear() { Array.Clear(_h); Array.Clear(_v); Array.Clear(Surface); _splashes.Clear(); (_left, _x, _y, _idle) = (0, 0, 0, 1.2f); }

    /// <summary>Let something fall in. The surface there bobs a few times, and each bob sends out a ring.</summary>
    public void Drop(float x, float y, float strength)
    {
        if (_splashes.Count >= 8) _splashes.RemoveAt(0);
        _splashes.Add((x, y, strength, 0));
    }

    void Bob()
    {
        const float beat = MathF.Tau * 5.0f, fade = 0.26f;
        for (int i = _splashes.Count - 1; i >= 0; i--)
        {
            var s = _splashes[i];
            Dent(_v, s.X, s.Y, -24f * s.Strength * MathF.Sin(beat * s.Age) * MathF.Exp(-s.Age / fade) * Step);
            s.Age += Step;
            if (s.Age > 4 * fade) _splashes.RemoveAt(i); else _splashes[i] = s;
        }
    }

    static void Dent(float[] field, float x, float y, float amount)
    {
        int cx = (int)((x + Span) / Cell), cy = (int)((y + Span) / Cell), reach = (int)(3 * Size / Cell) + 1;
        for (int j = Math.Max(1, cy - reach); j <= Math.Min(N - 2, cy + reach); j++)
            for (int i = Math.Max(1, cx - reach); i <= Math.Min(N - 2, cx + reach); i++)
            {
                float dx = (i + 0.5f) * Cell - Span - x, dy = (j + 0.5f) * Cell - Span - y;
                field[j * N + i] += amount * MathF.Exp(-(dx * dx + dy * dy) / (2 * Size * Size));
            }
    }

    /// <param name="x">Where the thumb is in the water.</param>
    /// <param name="pace">How fast the water moves: 1 = lively, 0.5 = half as fast. The thumb is always followed at once.</param>
    public void Advance(float dt, float x, float y, float pace = 1)
    {
        // The thumb ploughs a wake; resting or trembling makes none.
        float mx = x - _x, my = y - _y, far = MathF.Sqrt(mx * mx + my * my), speed = far / MathF.Max(dt, 1e-3f);
        if (speed > 0.35f)
        {
            int parts = Math.Clamp((int)(far / Size) + 1, 1, 12);
            for (int i = 1; i <= parts; i++) Dent(_v, _x + mx * i / parts, _y + my * i / parts, -0.42f * pace * MathF.Min(far, 0.5f) / (parts * Size));
        }
        (_x, _y) = (x, y);

        // Now and then a small drop, so the surface is never quite dead.
        _idle -= dt;
        if (_idle <= 0)
        {
            float a = _random.NextSingle() * MathF.Tau, r = 0.75f * MathF.Sqrt(_random.NextSingle());
            Drop(r * MathF.Sin(a), r * MathF.Cos(a), 0.4f);
            _idle = (1.4f + 1.6f * _random.NextSingle()) / MathF.Max(pace, 0.2f);
        }

        _left = MathF.Min(_left + dt * pace, 0.05f);
        for (; _left >= Step; _left -= Step) { Bob(); Tick(); }
        Publish();
    }

    void Tick()
    {
        const float pull = Speed * Speed / (Cell * Cell) * Step;
        var h = _h; var v = _v;
        for (int y = 1; y < N - 1; y++)
            for (int i = y * N + 1, end = i + N - 2; i < end; i++)
            {
                float around = 0.2f * (h[i - 1] + h[i + 1] + h[i - N] + h[i + N]) + 0.05f * (h[i - N - 1] + h[i - N + 1] + h[i + N - 1] + h[i + N + 1]);
                v[i] = (v[i] + (around - h[i]) * (pull * 10 / 3) - h[i] * (6 * Step)) * Keep[i];
            }
        for (int i = 0; i < h.Length; i++) h[i] += v[i] * Step;
    }

    void Publish()
    {
        for (int y = 1; y < N - 1; y++)
            for (int x = 1; x < N - 1; x++)
            {
                int i = y * N + x, o = i * 4;
                Surface[o] = (Half)((_h[i + 1] - _h[i - 1]) / (2 * Cell));
                Surface[o + 1] = (Half)((_h[i + N] - _h[i - N]) / (2 * Cell));
                Surface[o + 2] = (Half)_h[i];
                Surface[o + 3] = (Half)((_h[i - 1] + _h[i + 1] + _h[i - N] + _h[i + N] - 4 * _h[i]) / (Cell * Cell));
            }
    }

    /// <summary>Steepest slope anywhere: how disturbed the surface is.</summary>
    public float Steepest()
    {
        float most = 0;
        for (int i = 0; i < Surface.Length; i += 4) most = MathF.Max(most, MathF.Max(MathF.Abs((float)Surface[i]), MathF.Abs((float)Surface[i + 1])));
        return most;
    }
}
