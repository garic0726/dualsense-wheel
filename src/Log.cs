namespace DualSenseWheel;

/// <summary>last-run.log next to the program. Never contains chat text or audio.</summary>
public static class Log
{
    static readonly object Gate = new();
    static readonly HashSet<string> Seen = [];
    static readonly string File_ = Path.Combine(AppContext.BaseDirectory, "last-run.log");

    public static void Start() { lock (Gate) try { File.WriteAllText(File_, ""); } catch (IOException) { } }

    public static void Write(string text)
    {
        lock (Gate)
            try { File.AppendAllText(File_, $"{DateTime.Now:HH:mm:ss.fff} {text}{Environment.NewLine}"); }
            catch (IOException) { }
    }

    public static void Once(string key, string text)
    {
        lock (Gate) if (!Seen.Add(key + text)) return;
        Write(text);
    }
}
