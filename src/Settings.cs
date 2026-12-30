using System.Text.Json;

namespace DualSenseWheel;

/// <summary>Everything worth tuning. Read from settings.json, which is re-read whenever it is saved.</summary>
public sealed class Settings
{
    public string[] TargetProcesses { get; set; } = ["ChatGPT"];
    public float CentreX { get; set; } = 0.79f;
    public bool LeftWheel { get; set; } = true;
    public float LeftCentreX { get; set; } = 0.21f;
    public float CentreY { get; set; } = 0.63f;
    public float Diameter { get; set; } = 0.41f;

    public float SelectAt { get; set; } = 0.35f;
    public float ClearAt { get; set; } = 0.25f;
    public float EdgeToleranceDegrees { get; set; } = 5f;

    public float GlassOpacity { get; set; } = 0.52f;
    public float Glow { get; set; } = 1f;
    public float Frost { get; set; } = 0.45f;
    public float Refraction { get; set; } = 1f;
    public float Ripples { get; set; } = 0.55f;
    public float RippleSpeed { get; set; } = 0.45f;
    public float EdgeSoftness { get; set; } = 0.6f;

    public float SandAround { get; set; } = 1f;
    public float Highlight { get; set; } = 1f;
    public float SelectionLine { get; set; } = 1f;
    public float SandActivity { get; set; } = 1f;
    public float SandAmount { get; set; } = 1f;
    public float SandLife { get; set; } = 1.2f;
    public float SandThrow { get; set; } = 1f;
    public float SandGrainSize { get; set; } = 1f;
    public float StickNoise { get; set; } = 0.025f;

    /// <summary>Whether the wheels may open over this program. "*" means every program, and the desktop itself.</summary>
    public bool Covers(string process) => TargetProcesses.Any(t => t == "*" || t.Equals(process, StringComparison.OrdinalIgnoreCase));

    static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true,
        ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true,
    };

    public static Settings Parse(string json)
    {
        var s = JsonSerializer.Deserialize<Settings>(json, Options) ?? new Settings();
        s.TargetProcesses ??= ["ChatGPT"];
        s.CentreX = Math.Clamp(s.CentreX, 0, 1);
        s.LeftCentreX = Math.Clamp(s.LeftCentreX, 0, 1);
        s.CentreY = Math.Clamp(s.CentreY, 0, 1);
        s.Diameter = Math.Clamp(s.Diameter, 0.1f, 0.9f);
        s.SelectAt = Math.Clamp(s.SelectAt, 0.1f, 0.95f);
        s.ClearAt = Math.Clamp(s.ClearAt, 0.05f, s.SelectAt);
        s.EdgeToleranceDegrees = Math.Clamp(s.EdgeToleranceDegrees, 0, 20);
        s.GlassOpacity = Math.Clamp(s.GlassOpacity, 0, 1);
        s.Glow = Math.Clamp(s.Glow, 0, 3);
        s.Frost = Math.Clamp(s.Frost, 0, 1);
        s.Refraction = Math.Clamp(s.Refraction, 0, 2);
        s.EdgeSoftness = Math.Clamp(s.EdgeSoftness, 0, 1);
        s.RippleSpeed = Math.Clamp(s.RippleSpeed, 0.1f, 1.5f);
        s.Ripples = Math.Clamp(s.Ripples, 0, 2);
        s.SandAround = Math.Clamp(s.SandAround, 0, 1.4f);
        s.SelectionLine = Math.Clamp(s.SelectionLine, 0, 1);
        s.Highlight = Math.Clamp(s.Highlight, 0, 1.5f);
        s.SandActivity = Math.Clamp(s.SandActivity, 0, 2);
        s.SandAmount = Math.Clamp(s.SandAmount, 0, 4);
        s.SandLife = Math.Clamp(s.SandLife, 0.1f, 3);
        s.SandThrow = Math.Clamp(s.SandThrow, 0, 4);
        s.SandGrainSize = Math.Clamp(s.SandGrainSize, 0.3f, 4);
        s.StickNoise = Math.Clamp(s.StickNoise, 0, 0.2f);
        return s;
    }

    public string ToJson() => JsonSerializer.Serialize(this, Options);

    /// <summary>settings.json in the program's folder or the nearest folder above it.</summary>
    public static string FindFile()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
        {
            var f = Path.Combine(d.FullName, "settings.json");
            if (File.Exists(f)) return f;
        }
        return Path.Combine(AppContext.BaseDirectory, "settings.json");
    }
}

public sealed class SettingsFile(string path)
{
    DateTime _stamp;
    public Settings Current { get; private set; } = new();

    /// <summary>Re-read if saved since last time. A broken file keeps the last good values.</summary>
    public bool Refresh()
    {
        try
        {
            var stamp = File.GetLastWriteTimeUtc(path);
            if (stamp == _stamp || !File.Exists(path)) return false;
            var parsed = Settings.Parse(File.ReadAllText(path));
            _stamp = stamp;
            Current = parsed;
            return true;
        }
        catch (Exception e) when (e is IOException or System.Text.Json.JsonException or UnauthorizedAccessException)
        {
            Log.Once("settings", $"settings.json not applied: {e.Message}");
            return false;
        }
    }
}
