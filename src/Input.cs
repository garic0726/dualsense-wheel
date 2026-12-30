namespace DualSenseWheel;

[Flags]
public enum Buttons
{
    None = 0, Up = 1, Right = 2, Down = 4, Left = 8, Circle = 16, Cross = 32, Square = 64, Triangle = 128,
    R1 = 256, L1 = 512, Mute = 1024, R3 = 2048, L3 = 4096,
    DPad = Up | Right | Down | Left,
}

/// <summary>One controller report. X, Y is the right stick and LX, LY the left, -1..1 with y pointing DOWN, like the screen.</summary>
public readonly record struct Sample(double Time, bool Connected, float X, float Y, Buttons Buttons, float LX = 0, float LY = 0)
{
    public static Sample Disconnected(double time) => new(time, false, 0, 0, Buttons.None);

    static readonly Buttons[] Hat =
    [
        Buttons.Up, Buttons.Up | Buttons.Right, Buttons.Right, Buttons.Right | Buttons.Down,
        Buttons.Down, Buttons.Down | Buttons.Left, Buttons.Left, Buttons.Left | Buttons.Up,
    ];

    /// <summary>Decode a 64-byte DualSense USB report.</summary>
    public static Sample? Parse(ReadOnlySpan<byte> r, double time)
    {
        if (r.Length != 64 || r[0] != 0x01) return null;
        var b = Buttons.None;
        int hat = r[8] & 0x0F;
        if (hat < 8) b |= Hat[hat];
        if ((r[8] & 0x10) != 0) b |= Buttons.Square;
        if ((r[8] & 0x20) != 0) b |= Buttons.Cross;
        if ((r[8] & 0x40) != 0) b |= Buttons.Circle;
        if ((r[8] & 0x80) != 0) b |= Buttons.Triangle;
        if ((r[9] & 0x01) != 0) b |= Buttons.L1;
        if ((r[9] & 0x02) != 0) b |= Buttons.R1;
        if ((r[9] & 0x40) != 0) b |= Buttons.L3;
        if ((r[9] & 0x80) != 0) b |= Buttons.R3;
        if ((r[10] & 0x04) != 0) b |= Buttons.Mute;
        return new Sample(time, true, Axis(r[3]), Axis(r[4]), b, Axis(r[1]), Axis(r[2]));
    }

    static float Axis(byte v) => Math.Clamp((v - 128) / 127f, -1f, 1f);
}
