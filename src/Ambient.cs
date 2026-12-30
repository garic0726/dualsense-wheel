namespace DualSenseWheel;

/// <summary>
/// The sand that always surrounds the wheel: a thin layer all round the rim, one tall crest that leans toward
/// the stick, a smaller one opposite and a few far sparks. None of it lies on the glass.
/// Moving the stick drags and swells it; <see cref="Sand"/> adds the thrown grains on top.
/// </summary>
public sealed class Ambient
{
    public const int Max = 34000;
    public struct Dot { public float X, Y, Alpha, Shade; }
    struct Seed { public float U, V, Spray, Phase, Shade; }

    const int Bins = 360;
    readonly Seed[] _seeds = new Seed[Max];
    readonly Dot[] _dots = new Dot[Max];
    readonly float[] _cdf = new float[Bins + 1];
    readonly float[] _height = new float[Bins + 1];
    float _angle = 0.75f, _spin, _swell, _time;

    float _lively;

    /// <param name="side">Which way the crest leans before the stick is first moved: 1 right, -1 left.</param>
    public Ambient(int seed = 7, int side = 1)
    {
        _angle *= side;
        var r = new Random(seed);
        for (int i = 0; i < Max; i++)
            _seeds[i] = new Seed { U = r.NextSingle(), V = r.NextSingle(), Spray = r.NextSingle(), Phase = r.NextSingle(), Shade = r.NextSingle() };
    }

    public int Count { get; private set; }
    public ReadOnlySpan<Dot> Dots => _dots.AsSpan(0, Count);
    /// <summary>Where the tall crest is, clockwise from 12 o'clock.</summary>
    public float CrestAngle => _angle;

    static float Wrap(float a) => a - MathF.Tau * MathF.Round(a / MathF.Tau);

    public void Advance(float dt, float x, float y, Settings s)
    {
        dt = Math.Clamp(dt, 0, 0.05f);
        // Everything the sand does runs on this clock, so it is lively at rest and quickens with the thumb.
        _lively = s.SandActivity;
        _time += dt * (1 + _lively * (1.3f + 2.2f * _swell));
        float mag = MathF.Sqrt(x * x + y * y);
        if (mag > s.ClearAt)
        {
            // Critically damped: follows the thumb closely without wobbling past it.
            const float k = 20;
            for (int i = 0; i < 4; i++)
            {
                float h = dt / 4;
                _spin += (Wrap(MathF.Atan2(x, -y) - _angle) * k * k - 2 * k * _spin) * h;
                _angle += _spin * h;
            }
        }
        else
        {
            _spin += (0.10f - _spin) * (1 - MathF.Exp(-dt * 3));        // unhurried drift at rest
            _angle += _spin * dt;
        }
        _angle = Wrap(_angle);
        _swell += (Math.Clamp(MathF.Abs(_spin) / 9, 0, 1) - _swell) * (1 - MathF.Exp(-dt * 7));

        Shape();
        Count = (int)Math.Clamp(24000 * s.SandAround, 0, Max);
        int sparks = Math.Min(12, Count);
        for (int i = 0; i < Count; i++)
        {
            ref readonly var g = ref _seeds[i];
            float px, py, alpha = 0.6f + 0.4f * g.Shade, shade = g.Shade;
            if (i < sparks)
            {
                float a = g.U * MathF.Tau + 0.05f * _time, r = 1.16f + 0.3f * g.V;
                (px, py) = (r * MathF.Sin(a), -r * MathF.Cos(a));
                (alpha, shade) = (0.5f + 0.5f * MathF.Sin(_time * 1.3f + g.Phase * 6.28f), 1.25f);
            }
            else (px, py) = Rim(g, ref shade);

            // The plate is always humming.
            float hum = 0.0022f * (1 + 0.6f * _lively + 2 * _swell);
            px += hum * MathF.Sin(_time * 31 + g.Phase * 97);
            py += hum * MathF.Cos(_time * 27 + g.Phase * 61);
            _dots[i] = new Dot { X = px, Y = py, Alpha = alpha, Shade = shade };
        }
    }

    /// <summary>How much sand lies at each angle, and how high it is piled.</summary>
    void Shape()
    {
        float sum = 0;
        for (int i = 0; i <= Bins; i++)
        {
            float a = i * MathF.Tau / Bins, d = Wrap(a - _angle), o = Wrap(a - _angle - 3.0f);
            float width = 0.46f + 0.35f * _swell * (d * _spin < 0 ? 1 : 0);     // drags a tail behind it
            float main = MathF.Exp(-d * d / (width * width)), second = MathF.Exp(-o * o / 0.34f);
            float lumps = 1 + 0.22f * MathF.Sin(5 * a + _time * 0.7f) + 0.16f * MathF.Sin(13 * a - _time * 1.1f);
            _height[i] = (0.030f + 0.135f * main + 0.065f * second) * lumps * (1 + 0.7f * _swell) * (1 + 0.20f * _lively * MathF.Sin(7 * a - 1.9f * _time));     // swells running round
            _cdf[i] = sum;
            sum += (0.36f + 7.5f * main + 1.6f * second) * lumps;
        }
        float last = _cdf[Bins];
        for (int i = 0; i <= Bins; i++) _cdf[i] /= last;
    }

    (float, float) Rim(in Seed g, ref float shade)
    {
        float u = (g.U + _time * (0.004f + 0.016f * _lively * (0.3f + g.Shade))) % 1;      // streaming round the rim, each at its own speed
        int lo = 0, hi = Bins;
        while (hi - lo > 1) { int mid = (lo + hi) / 2; if (_cdf[mid] <= u) lo = mid; else hi = mid; }
        float f = (u - _cdf[lo]) / MathF.Max(1e-6f, _cdf[hi] - _cdf[lo]);
        float a = (lo + f) * MathF.Tau / Bins, h = _height[lo] + (_height[hi] - _height[lo]) * f;

        // Mostly a pile resting on the rim, a little inside it, and loose spray above.
        float up = g.Spray < 0.86f ? -0.14f + 1.0f * MathF.Pow(g.V, 0.95f) : 0.5f - 0.55f * MathF.Log(1 - 0.97f * g.V);
        float r = 1 + h * up;
        // Two in five hop off the pile, over and over, each to its own beat.
        float beat = g.Phase * 7.3f % 1;
        if (beat < 0.4f)
        {
            float t = (_time * (0.45f + 0.5f * g.Shade) + g.V * 13) % 1;
            r += 4 * t * (1 - t) * (0.02f + 0.55f * h) * (0.4f + 1.5f * beat) * _lively * (1 + 0.8f * _swell);
        }
        float x = r * MathF.Sin(a), y = -r * MathF.Cos(a);
        if (g.Spray >= 0.86f) return (x, y);

        // Just over half the pile is its dark body. The rest gathers into thin bright threads that wind through it.
        if (g.Phase < 0.55f) { shade *= 0.35f; return (x, y); }
        shade = 0.55f + 0.45f * shade;
        for (int i = 0; i < 2; i++)
        {
            float wx = x + 0.050f * MathF.Sin(17 * y + 0.4f * _time) + 0.022f * MathF.Sin(41 * y - 23 * x);
            float wy = y + 0.050f * MathF.Sin(19 * x - 0.3f * _time) + 0.022f * MathF.Sin(37 * x + 29 * y);
            const float n = 74;
            float wave = MathF.Sin(n * (0.80f * wx + 0.60f * wy)) + 0.7f * MathF.Sin(n * 0.62f * (0.35f * wx - 0.94f * wy) + 1.3f);
            float c1 = n * MathF.Cos(n * (0.80f * wx + 0.60f * wy)), c2 = 0.7f * n * 0.62f * MathF.Cos(n * 0.62f * (0.35f * wx - 0.94f * wy) + 1.3f);
            float gx = 0.80f * c1 + 0.35f * c2, gy = 0.60f * c1 - 0.94f * c2;
            float pull = 0.55f * wave / (gx * gx + gy * gy + n * n * 0.18f);
            x -= pull * gx; y -= pull * gy;
        }
        return (x, y);
    }
}
