using System.Runtime.InteropServices;
using System.Text.Json;

namespace DualSenseWheel;

/// <summary>Windows' own mute switch for each microphone. Never opens a recording stream.</summary>
public sealed class WindowsMics : IMicDevices
{
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class EnumeratorClass { }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int flow, int mask, out ICollection c);
        [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IDevice d);
        [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IDevice d);
    }
    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICollection { [PreserveSig] int GetCount(out int n); [PreserveSig] int Item(int i, out IDevice d); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int ctx, nint p, [MarshalAs(UnmanagedType.IUnknown)] out object o);
        [PreserveSig] int OpenPropertyStore(int access, out IStore s);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }
    [StructLayout(LayoutKind.Sequential)] struct Key { public Guid Id; public int Pid; }
    [StructLayout(LayoutKind.Sequential)] struct Variant { public ushort Type, A, B, C; public nint P, Q; }
    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IStore
    {
        [PreserveSig] int GetCount(out int n); [PreserveSig] int GetAt(int i, out Key k); [PreserveSig] int GetValue(ref Key k, out Variant v);
    }
    [DllImport("ole32")] static extern int PropVariantClear(ref Variant v);
    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IVolume
    {
        void Slot3(); void Slot4(); void Slot5(); void Slot6(); void Slot7(); void Slot8(); void Slot9(); void Slot10(); void Slot11(); void Slot12(); void Slot13();
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, nint context);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }

    readonly IEnumerator _all = (IEnumerator)new EnumeratorClass();

    static IVolume? Volume(IDevice d)
    {
        var iid = typeof(IVolume).GUID;
        return d.Activate(ref iid, 23, 0, out var o) == 0 ? (IVolume)o : null;
    }

    public IReadOnlyList<Mic> Active()
    {
        var list = new List<Mic>();
        string fallback = "";
        if (_all.GetDefaultAudioEndpoint(1, 0, out var def) == 0) def.GetId(out fallback);
        if (_all.EnumAudioEndpoints(1, 1, out var c) != 0 || c.GetCount(out int n) != 0) return list;
        for (int i = 0; i < n; i++)
        {
            if (c.Item(i, out var d) != 0 || d.GetId(out var id) != 0) continue;
            bool? muted = Volume(d) is { } v && v.GetMute(out bool m) == 0 ? m : null;
            list.Add(new Mic(id, Name(d), muted, id == fallback));
        }
        return list;
    }

    static string Name(IDevice d)
    {
        if (d.OpenPropertyStore(0, out var s) != 0) return "Microphone";
        var key = new Key { Id = new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), Pid = 14 };
        if (s.GetValue(ref key, out var v) != 0) return "Microphone";
        string name = v.Type == 31 ? Marshal.PtrToStringUni(v.P) ?? "Microphone" : "Microphone";
        PropVariantClear(ref v);
        return name;
    }

    public void SetMute(string id, bool muted)
    {
        if (_all.GetDevice(id, out var d) != 0 || Volume(d) is not { } v || v.SetMute(muted, 0) < 0)
            Log.Write($"Windows refused to {(muted ? "mute" : "unmute")} a microphone");
    }
}

/// <summary>Two pretend microphones for the simulator.</summary>
public sealed class FakeMics : IMicDevices
{
    public List<Mic> List = [new("a", "Pretend A", false, true), new("b", "Pretend B", false, false)];
    public IReadOnlyList<Mic> Active() => [.. List];
    public void SetMute(string id, bool muted)
    {
        int i = List.FindIndex(m => m.Id == id);
        if (i >= 0) List[i] = List[i] with { Muted = muted };
    }
}

/// <summary>Runs the microphone work on its own thread, so a slow audio driver cannot stall the wheel.</summary>
public sealed class MicWorker : IDisposable
{
    readonly BlockingGate _gate = new();
    readonly Thread _thread;
    readonly Action<MicState, bool> _report;
    readonly string? _memory;

    /// <param name="memory">File remembering which microphones we muted, so a restart can restore the same ones.</param>
    public MicWorker(Func<IMicDevices> devices, string? memory, Action<MicState, bool> report)
    {
        (_memory, _report) = (memory, report);
        _thread = new Thread(() => Loop(devices)) { IsBackground = true, Name = "microphones" };
        _thread.SetApartmentState(ApartmentState.MTA);
        _thread.Start();
    }

    public void Toggle() => _gate.Press();

    void Loop(Func<IMicDevices> devices)
    {
        MicPolicy? policy = null;
        MicState? told = null;
        while (true)
        {
            int presses = policy == null ? 0 : _gate.Wait(400);
            if (presses < 0) return;
            MicState now;
            try
            {
                policy ??= new MicPolicy(devices(), Load());
                now = policy.State;
                for (int i = 0; i < presses; i++) now = policy.Toggle();
                if (presses == 0) now = policy.Refresh();
                if (_memory != null) Save(policy.MutedByUs);
            }
            catch (Exception e) when (e is COMException or InvalidCastException or IOException or UnauthorizedAccessException)
            {
                Log.Once("mic", "Microphone state unavailable: " + e.Message);
                now = MicState.Unknown;
                if (policy == null && _gate.Wait(1000) < 0) return;
            }
            if (now == told && presses == 0) continue;
            if (now != told) Log.Write("Microphones: " + now);
            told = now;
            _report(now, presses > 0);
        }
    }

    string _saved = "";
    string[] Load()
    {
        try { return _memory != null && File.Exists(_memory) ? JsonSerializer.Deserialize<string[]>(_saved = File.ReadAllText(_memory)) ?? [] : []; }
        catch (JsonException) { return []; }
    }
    void Save(IReadOnlyCollection<string> ids)
    {
        string text = JsonSerializer.Serialize(ids);
        if (text == _saved) return;
        File.WriteAllText(_memory!, text);
        _saved = text;
    }

    public void Dispose() { _gate.Close(); _thread.Join(1500); }

    sealed class BlockingGate
    {
        readonly object _lock = new();
        int _presses; bool _closed;
        public void Press() { lock (_lock) { _presses++; Monitor.Pulse(_lock); } }
        public void Close() { lock (_lock) { _closed = true; Monitor.PulseAll(_lock); } }
        /// <returns>number of presses, 0 on timeout, -1 when closing.</returns>
        public int Wait(int ms)
        {
            lock (_lock)
            {
                if (_presses == 0 && !_closed) Monitor.Wait(_lock, ms);
                if (_closed) return -1;
                int n = _presses; _presses = 0; return n;
            }
        }
    }
}
