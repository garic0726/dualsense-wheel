namespace DualSenseWheel;

/// <summary>
/// The blue grains. Only stick MOTION creates them; a stick held still, however far out, creates none.
/// Units are wheel radii from the wheel centre, y down.
/// </summary>
public sealed class Sand
{
    public const int Max = 40000;
    public const float InnerRing = 0.27f;

    public struct Grain { public float X, Y, Vx, Vy, Age, Life, Shade; }

    readonly Grain[] _grains = new Grain[Max];
    readonly Random _rng;
    float _qx, _qy, _speed, _carry, _clock;
    double _last, _moved;
    bool _tracking;

    public Sand(int seed = 1) => _rng = new Random(seed);

    public int Count { get; private set; }
    public long TotalCreated { get; private set; }
    public ReadOnlySpan<Grain> Grains => _grains.AsSpan(0, Count);

    /// <summary>Stop following the stick. Grains already in the air live out their time.</summary>
    public void Release() { _tracking = false; _speed = 0; _carry = 0; }

    public void Clear() { Release(); Count = 0; }

    public void Stick(float x, float y, double time, Settings s)
    {
        float mag = MathF.Sqrt(x * x + y * y);
        if (mag > 1) { x /= mag; y /= mag; }
        if (!_tracking) { (_qx, _qy, _last, _tracking) = (x, y, time, true); return; }

        float dt = (float)Math.Clamp(time - _last, 0.0005, 0.05);
        _last = time;

        // The follower trails the stick by StickNoise, so sensor jitter never moves it.
        float dx = x - _qx, dy = y - _qy, d = MathF.Sqrt(dx * dx + dy * dy);
        // Once at rest it takes a clearer push to start again; otherwise jitter at the edge of the slack leaks grains.
        bool resting = time - _moved > 0.05 && d < s.StickNoise * 1.8f;
        float move = resting ? 0 : MathF.Max(0, d - s.StickNoise);
        float blend = 1 - MathF.Exp(-dt / 0.02f);
        _speed += (move / dt - _speed) * blend;
        if (move <= 0) return;
        _moved = time;

        float ux = dx / d, uy = dy / d;
        float ax = _qx, ay = _qy;
        _qx += ux * move; _qy += uy * move;

        float fast = Math.Clamp(_speed / 14f, 0, 1);            // ~2 = slow trace, 14+ = flick
        _carry += move * 2600 * (1 + 2.4f * fast) * s.SandAmount;
        int n = (int)_carry;
        _carry -= n;
        for (int i = 0; i < n; i++)
        {
            float t = _rng.NextSingle();
            Emit(ax + ux * move * t, ay + uy * move * t, ux, uy, fast, s);
        }
    }

    void Emit(float px, float py, float ux, float uy, float fast, Settings s)
    {
        float mag = MathF.Sqrt(px * px + py * py);
        if (mag < 0.12f || Count >= Max) return;                // nothing from around the centre
        float nx = px / mag, ny = py / mag, angle = MathF.Atan2(ny, nx);

        // Uneven along the arc: crests in some places, quiet in others.
        float crest = 0.5f + 0.27f * MathF.Sin(angle * 5 + _clock * 1.3f) + 0.23f * MathF.Sin(angle * 11 - _clock * 2.1f);
        if (_rng.NextSingle() > 0.05f + 1.0f * crest * crest * crest) return;

        // Stick travel maps from the centre ring to the rim, spilling over it on both sides.
        float r = InnerRing + (1 - InnerRing) * MathF.Min(1, mag * 1.02f);
        float spread = 0.018f + (0.03f + 0.075f * crest) * fast;
        r += Gauss() * spread + fast * crest * 0.05f;
        if (r < 0.95f) return;                                  // only at the rim: no strip across the glass behind the thumb

        float push = (0.16f + 1.5f * fast * (0.35f + _rng.NextSingle())) * s.SandThrow;
        float outward = fast * crest * (0.15f + 0.75f * _rng.NextSingle()) * s.SandThrow;
        if (_rng.NextSingle() < 0.04f) outward *= 2.6f;         // a few stray sparks
        // Only movement along the rim throws sand. Pushing straight out or letting go would draw a streak behind the thumb.
        float radial = ux * nx + uy * ny;
        ux -= radial * nx; uy -= radial * ny;
        if (_rng.NextSingle() > ux * ux + uy * uy) return;
        ref var g = ref _grains[Count++];
        g.X = nx * r; g.Y = ny * r;
        g.Vx = ux * push + nx * outward + Gauss() * 0.05f;
        g.Vy = uy * push + ny * outward + Gauss() * 0.05f;
        g.Age = 0;
        g.Life = s.SandLife * (0.35f + 0.65f * _rng.NextSingle());
        g.Shade = _rng.NextSingle();
        TotalCreated++;
    }

    public void Advance(float dt)
    {
        dt = Math.Clamp(dt, 0, 0.05f);
        _clock += dt;
        float drag = MathF.Exp(-3.2f * dt), shake = 0.9f * MathF.Sqrt(dt);
        for (int i = 0; i < Count;)
        {
            ref var g = ref _grains[i];
            g.Age += dt;
            if (g.Age >= g.Life || g.X * g.X + g.Y * g.Y < 0.85f * 0.85f) { g = _grains[--Count]; continue; }
            // Like sand on a vibrating plate: grains gather on the still lines of a standing wave.
            float a = 21 * g.X + 9 * g.Y + 1.7f * _clock, b = 23 * g.Y - 8 * g.X - 1.3f * _clock;
            float wave = MathF.Sin(a) + MathF.Sin(b), ca = MathF.Cos(a), cb = MathF.Cos(b);
            float fx = -wave * (21 * ca - 8 * cb), fy = -wave * (9 * ca + 23 * cb);
            g.Vx = (g.Vx + fx * 0.16f * dt) * drag + (_rng.NextSingle() - 0.5f) * shake * 0.2f;
            g.Vy = (g.Vy + fy * 0.16f * dt) * drag + (_rng.NextSingle() - 0.5f) * shake * 0.2f;
            g.X += g.Vx * dt; g.Y += g.Vy * dt;
            i++;
        }
    }

    float Gauss()
    {
        float u = 1 - _rng.NextSingle(), v = _rng.NextSingle();
        return MathF.Sqrt(-2 * MathF.Log(u)) * MathF.Cos(MathF.Tau * v);
    }
}
