using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Win32.SafeHandles;

namespace DualSenseWheel;

public interface IPad : IDisposable
{
    ConcurrentQueue<Sample> Samples { get; }
    void SetMuteLight(bool on);
}

public static class Clock
{
    public static double Now => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
}

/// <summary>Reads a DualSense over USB. The device is opened shared, so games and Steam keep working (and keep seeing it).</summary>
public sealed class UsbPad : IPad
{
    readonly AutoResetEvent _wake;
    readonly Thread _thread;
    readonly ManualResetEventSlim _stop = new();
    readonly object _gate = new();
    FileStream? _stream;
    bool _light;

    public ConcurrentQueue<Sample> Samples { get; } = new();
    public long Reports;                    // for --pad-check

    public UsbPad(AutoResetEvent wake)
    {
        _wake = wake;
        _thread = new Thread(Loop) { IsBackground = true, Name = "pad" };
        _thread.Start();
    }

    /// <summary>Output report that changes the mute light and nothing else (no triggers, rumble or colours).</summary>
    public static byte[] MuteLightReport(bool on)
    {
        var r = new byte[48];
        r[0] = 0x02;
        r[2] = 0x01;                        // "mute light" is the only field marked as valid
        r[9] = (byte)(on ? 1 : 0);
        return r;
    }

    public void SetMuteLight(bool on)
    {
        lock (_gate)
        {
            _light = on;
            try { _stream?.Write(MuteLightReport(on)); }
            catch (IOException e) { Log.Once("light", "Mute light not set: " + e.Message); }
        }
    }

    void Loop()
    {
        var buffer = new byte[64];
        while (!_stop.IsSet)
        {
            FileStream? s = null;
            try
            {
                s = Open();
                if (s == null) { _stop.Wait(1000); continue; }
                bool light;
                lock (_gate) { _stream = s; light = _light; }
                Log.Write("Controller connected");
                SetMuteLight(light);
                Sample? last = null;
                while (!_stop.IsSet)
                {
                    var read = s.ReadAsync(buffer, 0, 64);
                    if (!read.Wait(1000)) throw new IOException("the controller stopped reporting");
                    Interlocked.Increment(ref Reports);
                    if (Sample.Parse(buffer.AsSpan(0, read.Result), Clock.Now) is not { } sample) continue;
                    if (last is { } l && l with { Time = 0 } == sample with { Time = 0 }) continue;
                    last = sample;
                    Samples.Enqueue(sample);
                    _wake.Set();
                }
            }
            catch (Exception e) when (e is IOException or AggregateException or UnauthorizedAccessException or ObjectDisposedException)
            {
                Log.Write("Controller lost: " + (e.InnerException ?? e).Message);
            }
            finally
            {
                lock (_gate) _stream = null;
                try { s?.Dispose(); } catch (IOException) { }
                if (s != null) { Samples.Enqueue(Sample.Disconnected(Clock.Now)); _wake.Set(); }
            }
        }
    }

    static FileStream? Open()
    {
        foreach (var path in Paths())
        {
            var h = Native.CreateFile(path, 0xC0000000, 3, 0, 3, 0x40000000, 0);    // read+write, shared, overlapped
            if (h.IsInvalid) { h.Dispose(); continue; }
            var a = new Native.HIDATTR { Size = 12 };
            if (!Native.HidD_GetAttributes(h, ref a) || a.Vid != 0x054C || a.Pid is not (0x0CE6 or 0x0DF2)) { h.Dispose(); continue; }
            // Bluetooth uses a different report layout, which this version does not read.
            if (path.Contains("00001124-0000-1000-8000-00805f9b34fb", StringComparison.OrdinalIgnoreCase))
            {
                Log.Once("bt", "A DualSense is connected by Bluetooth; connect it by USB");
                h.Dispose(); continue;
            }
            return new FileStream(h, FileAccess.ReadWrite, 0, true);
        }
        return null;
    }

    static unsafe List<string> Paths()
    {
        var found = new List<string>();
        Native.HidD_GetHidGuid(out var guid);
        nint set = Native.SetupDiGetClassDevs(ref guid, null, 0, 0x12);
        if (set == -1) return found;
        var d = new Native.DEVIFACE { cbSize = sizeof(Native.DEVIFACE) };
        var detail = new byte[2048];
        fixed (byte* p = detail)
            for (int i = 0; Native.SetupDiEnumDeviceInterfaces(set, 0, ref guid, i, ref d); i++)
            {
                *(int*)p = 8;
                if (!Native.SetupDiGetDeviceInterfaceDetail(set, ref d, p, detail.Length, out _, 0)) continue;
                var path = new string((char*)(p + 4));
                if (path.Contains("054c", StringComparison.OrdinalIgnoreCase)) found.Add(path);
            }
        Native.SetupDiDestroyDeviceInfoList(set);
        return found;
    }

    public void Dispose()
    {
        SetMuteLight(false);        // the light must not claim "muted" once nobody is checking
        _stop.Set();
        _thread.Join(1500);
    }
}
