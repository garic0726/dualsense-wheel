namespace DualSenseWheel;

public enum MicState { Unknown, Live, Muted }

/// <param name="Muted">null when Windows would not say.</param>
public readonly record struct Mic(string Id, string Name, bool? Muted, bool IsDefault);

public interface IMicDevices
{
    IReadOnlyList<Mic> Active();
    void SetMute(string id, bool muted);
}

/// <summary>
/// Decides which microphones to mute. It always reports what Windows says afterwards, never what we asked for.
/// Audio is never opened or recorded.
/// </summary>
public sealed class MicPolicy
{
    readonly IMicDevices devices;
    readonly HashSet<string> _ours;
    HashSet<string> _known;
    bool _holding;          // we muted, and nobody has unmuted since
    bool _restoring;        // we unmuted; a microphone unplugged at the time still needs it

    /// <param name="mutedByUs">What an earlier run left muted. Anything unmuted since then is forgotten, not re-muted.</param>
    public MicPolicy(IMicDevices devices, IEnumerable<string>? mutedByUs = null)
    {
        this.devices = devices;
        _ours = [.. mutedByUs ?? []];
        var mics = devices.Active();
        foreach (var m in mics.Where(m => m.Muted == false)) _ours.Remove(m.Id);
        _known = [.. mics.Select(m => m.Id)];
        State = Judge(mics);
        _holding = State == MicState.Muted && _ours.Count > 0;
    }

    public IReadOnlyCollection<string> MutedByUs => _ours;
    public MicState State { get; private set; }

    public static MicState Judge(IReadOnlyList<Mic> mics) =>
        mics.Count == 0 ? MicState.Unknown
        : mics.Any(m => m.Muted == false) ? MicState.Live
        : mics.Any(m => m.Muted == null) ? MicState.Unknown
        : MicState.Muted;

    public MicState Toggle()
    {
        var mics = devices.Active();
        if (Judge(mics) == MicState.Muted)
        {
            // Restore only ours. If Windows had them muted before us, the button must still do something: the default mic.
            var back = mics.Where(m => _ours.Contains(m.Id)).ToList();
            if (back.Count == 0) back = [.. mics.Where(m => m.IsDefault)];
            foreach (var m in back) { devices.SetMute(m.Id, false); _ours.Remove(m.Id); }
            _holding = false;
            _restoring = true;
        }
        else
        {
            foreach (var m in mics.Where(m => m.Muted != true)) { devices.SetMute(m.Id, true); _ours.Add(m.Id); }
            _holding = true;
            _restoring = false;
        }
        return Refresh();
    }

    /// <summary>Call regularly: notices changes made in Windows and microphones being plugged in.</summary>
    public MicState Refresh()
    {
        var mics = devices.Active();
        bool acted = false;
        foreach (var m in mics)
        {
            bool isNew = !_known.Contains(m.Id);
            if (_holding && isNew && m.Muted == false)
            {
                devices.SetMute(m.Id, true); _ours.Add(m.Id); acted = true;     // plugged in while muted
            }
            else if (_restoring && isNew && m.Muted == true && _ours.Remove(m.Id))
            {
                devices.SetMute(m.Id, false); acted = true;                     // was unplugged when we unmuted
            }
            else if (_holding && !isNew && m.Muted == false && _ours.Remove(m.Id))
            {
                _holding = false;                                               // unmuted in Windows: respect that
            }
        }
        _known = [.. mics.Select(m => m.Id)];
        if (acted) mics = devices.Active();
        return State = Judge(mics);
    }
}
