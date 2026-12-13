using System.Numerics;
using Dirtside.Audio;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>Where the live game's sounds go: the sound thread in the game (<see cref="LiveOut"/>), a mixer of its own in checks (<see cref="MixerOut"/>).</summary>
public interface ISoundOut
{
    void Add(ReadOnlySpan<Cue> cues);
    LoopHandle StartLoop(Cue c);
    /// <summary>A one-shot that rides on something moving, or a recorded pass (<see cref="Mixer.Ride"/>): moved and ended as a loop is.</summary>
    LoopHandle Ride(Cue c);
    void MoveLoop(LoopHandle h, Vector3 position, float gainDb, float pitch, Vector3 velocity = default, float at = float.NaN);
    void StopLoop(LoopHandle h);
    /// <summary>It is still to come or is heard. False once it has ended, also when the mixer ended it by itself (<see cref="Mixer.Sounding"/>).</summary>
    bool Sounding(LoopHandle h);
    /// <summary>An interface sound now (a click, an order's answer), heard through a pause.</summary>
    bool Ui(SoundDef def, float extraDb = 0f);
}

public sealed class LiveOut(LiveAudio audio) : ISoundOut
{
    public void Add(ReadOnlySpan<Cue> cues) => audio.Add(cues);
    public LoopHandle StartLoop(Cue c) => audio.StartLoop(c);
    public LoopHandle Ride(Cue c) => audio.Ride(c);
    public void MoveLoop(LoopHandle h, Vector3 position, float gainDb, float pitch, Vector3 velocity = default, float at = float.NaN) => audio.MoveLoop(h, position, gainDb, pitch, velocity, at);
    public void StopLoop(LoopHandle h) => audio.StopLoop(h);
    public bool Sounding(LoopHandle h) => audio.Sounding(h);
    public bool Ui(SoundDef def, float extraDb = 0f) => audio.Ui(def, extraDb);
}

/// <summary>Straight into a mixer on the caller's thread (checks). Interface sounds are counted.</summary>
public sealed class MixerOut(Mixer mixer) : ISoundOut
{
    public Mixer Mixer => mixer;
    public int UiSounds { get; private set; }
    /// <summary>One-shots sent so far.</summary>
    public long Sent { get; private set; }
    public void Add(ReadOnlySpan<Cue> cues) { Sent += cues.Length; foreach (var c in cues) mixer.Add(c); }
    public LoopHandle StartLoop(Cue c) => mixer.StartLoop(c);
    public LoopHandle Ride(Cue c) => mixer.Ride(c);
    public void MoveLoop(LoopHandle h, Vector3 position, float gainDb, float pitch, Vector3 velocity = default, float at = float.NaN) => mixer.MoveLoop(h, position, gainDb, pitch, velocity, at);
    public void StopLoop(LoopHandle h) => mixer.StopLoop(h);
    public bool Sounding(LoopHandle h) => mixer.Sounding(h);
    public bool Ui(SoundDef def, float extraDb = 0f) { UiSounds++; return true; }
}

/// <summary>
/// A few live loops kept by key (a body, a building, a cell of the swarm grid): each refresh says which keys should sound now and where;
/// new ones start, kept ones move, the rest fade out (their sound's fadeOut). Fixed slots: nothing is allocated after it is made.
/// </summary>
public sealed class LoopSet
{
    private readonly long[] _key; private readonly LoopHandle[] _h; private readonly SoundDef?[] _def; private readonly bool[] _seen, _used;
    private readonly Cue _cue;
    public LoopSet(int slots, SoundDef any)
    {
        _key = new long[slots]; _h = new LoopHandle[slots]; _def = new SoundDef?[slots]; _seen = new bool[slots]; _used = new bool[slots];
        _cue = new Cue(any, 0, Vector3.Zero, 0, "loop") { FadeIn = 0.6f };
    }

    public int Slots => _key.Length;
    /// <summary>Loops kept now.</summary>
    public int Count { get { var n = 0; foreach (var u in _used) if (u) n++; return n; } }

    public void Begin() => Array.Clear(_seen);

    /// <summary>This key should sound now, here. False: every slot is taken by others. v0.3.10: something that moves says how fast (<paramref name="velocity"/>, m/s) and the
    /// battle time it was here (<paramref name="when"/>), so it glides between ticks and its pitch falls as it goes past; <paramref name="arrives"/>: it begins and ends as it
    /// happens, so both reach the ears late. Its <paramref name="seed"/> is its own for good: the same take, starting point and small change of pitch each time it is heard.</summary>
    public bool Want(ISoundOut o, long key, SoundDef def, Vector3 at, float gainDb = 0f, float pitch = 1f, bool positional = true, int seed = 0, Vector3 velocity = default, float when = float.NaN, bool arrives = false)
    {
        var free = -1;
        for (var i = 0; i < _key.Length; i++)
        {
            if (_used[i] && _key[i] == key && ReferenceEquals(_def[i], def)) { _seen[i] = true; o.MoveLoop(_h[i], at, gainDb, pitch, velocity, when); return true; }
            if (!_used[i] && free < 0) free = i;
        }
        if (free < 0) return false;
        _cue.Def = def; _cue.Position = at; _cue.GainDb = gainDb; _cue.Pitch = pitch; _cue.Positional = positional; _cue.Pan = 0; _cue.Seed = seed; _cue.Label = def.Name; _cue.Velocity = velocity; _cue.At = when; _cue.Arrives = arrives;
        (_key[free], _def[free], _used[free], _seen[free]) = (key, def, true, true);
        _h[free] = o.StartLoop(_cue);
        o.MoveLoop(_h[free], at, gainDb, pitch, velocity, when);
        return true;
    }

    /// <summary>Keys not wanted since <see cref="Begin"/> fade out.</summary>
    public void End(ISoundOut o)
    {
        for (var i = 0; i < _key.Length; i++)
            if (_used[i] && !_seen[i]) { o.StopLoop(_h[i]); _used[i] = false; _def[i] = null; }
    }

    public void StopAll(ISoundOut o) { Begin(); End(o); }
}

/// <summary>
/// The bugs' sound. Never one voice per bug: the ground around the ears is split into a small grid (data/audio.json swarm.grid, 3 x 3),
/// and each cell with bugs gets one swarm bed, placed at the middle of its bugs, louder by a few dB for every doubling of their count.
/// Over that, chitter from the nearest bugs only (a few a second, close, zoomed in), which stops for a moment when one of them dies
/// nearby: they notice. Under bug land, the link tone at the nearest towers, the Hive and the Psybugs that carry it; when a link is lost,
/// its tone fades away. Bug deaths are quiet, and when many die together one mass take stands for them all (PlaySound sends those).
/// v0.3.1 (plan 04): the chitter comes at most swarm.chitterPerSecond a second, never again within its cooldown near the same place (bug_chitter
/// "cooldown"; the mixer also rests each take, "takeCooldown"). v0.3.1 (plan 07): while a big bug braces for a charge, no chitter comes from within
/// hooks.braceHush metres of it: the silence is the warning (a fixed list of at most 64 bracing bugs a tick).
/// Fed one body at a time by PlaySound's single pass over the bodies; nothing is allocated per tick.
/// </summary>
public sealed class PlayBugSound
{
    private readonly ISoundOut _out; private readonly SwarmData _s; private readonly HookData _k;
    private readonly SoundDef _swarm, _chitter, _link;
    private readonly int _g; private readonly int[] _count; private readonly double[] _sumX, _sumZ;
    private readonly LoopSet _beds, _links;
    private readonly Cue[] _one = new Cue[1];
    private readonly Random _random = new(11);
    private double _cx, _cz, _cell, _now; private Listener _ears;
    private float _budget; private double _quietUntil;
    private int _seen; private double _pickX, _pickZ; private bool _picked;
    // v0.3.1: the chitter's cooldown near the same place; bugs bracing for a charge this tick and the last (x, z), at most 64 each.
    private readonly Rests _rests = new(32);
    private const int BracesMost = 64;
    private Vector2[] _braceNow = new Vector2[BracesMost], _braceWas = new Vector2[BracesMost]; private int _braceNowN, _braceWasN;
    // Link sources: the nearest few, kept sorted by distance.
    private readonly long[] _linkKey; private readonly Vector3[] _linkAt; private readonly float[] _linkD; private int _linkN;

    public PlayBugSound(ISoundOut output)
    {
        var d = AudioData.Current; _out = output; _s = d.Swarm; _k = d.Hooks;
        (_swarm, _chitter, _link) = (d.Sound("bug_swarm"), d.Sound("bug_chitter"), d.Sound("link_tone"));
        _g = Math.Max(1, _s.Grid); _count = new int[_g * _g]; _sumX = new double[_g * _g]; _sumZ = new double[_g * _g];
        _beds = new LoopSet(_g * _g, _swarm); _links = new LoopSet(Math.Max(1, _k.Links), _link);
        _linkKey = new long[Math.Max(1, _k.Links)]; _linkAt = new Vector3[_linkKey.Length]; _linkD = new float[_linkKey.Length];
        _one[0] = new Cue(_chitter, 0, Vector3.Zero, 0, "bugs");
    }

    /// <summary>Swarm beds and link tones sounding now (checks).</summary>
    public int Loops => _beds.Count + _links.Count;
    public long Chitters { get; private set; }

    /// <summary>Before the pass over the bodies.</summary>
    public void Begin(Listener ears, float groundUnderEars, double now)
    {
        _ears = ears; _now = now; _cx = ears.Position.X; _cz = ears.Position.Z;
        _cell = Math.Clamp((ears.Position.Y - groundUnderEars) * 0.8, _k.SwarmCellLeast, _k.SwarmCellMost);
        Array.Clear(_count); Array.Clear(_sumX); Array.Clear(_sumZ);
        _seen = 0; _picked = false; _linkN = 0;
        (_braceNow, _braceWas) = (_braceWas, _braceNow); _braceWasN = _braceNowN; _braceNowN = 0;
    }

    /// <summary>v0.3.1 (plan 07): a big bug braces for a charge here: the chitter near it stops (from the next tick's pick on, and this tick's chitter if it is near).</summary>
    public void Brace(double x, double z)
    {
        if (_braceNowN < BracesMost) _braceNow[_braceNowN++] = new Vector2((float)x, (float)z);
    }

    /// <summary>Within hooks.braceHush metres of a bracing bug in the list <paramref name="at"/>.</summary>
    private bool Hushed(double x, double z, Vector2[] at, int n)
    {
        var r2 = _k.BraceHush * _k.BraceHush;
        for (var i = 0; i < n; i++) { var dx = (float)x - at[i].X; var dz = (float)z - at[i].Y; if (dx * dx + dz * dz <= r2) return true; }
        return false;
    }

    /// <summary>One living bug (not a building).</summary>
    public void Bug(in BodyView b)
    {
        var gx = (int)Math.Floor((b.X - _cx) / _cell + _g / 2.0); var gz = (int)Math.Floor((b.Z - _cz) / _cell + _g / 2.0);
        if ((uint)gx < (uint)_g && (uint)gz < (uint)_g) { var i = gz * _g + gx; _count[i]++; _sumX[i] += b.X; _sumZ[i] += b.Z; }
        var dx = b.X - _cx; var dz = b.Z - _cz;
        if (dx * dx + dz * dz <= _s.ChitterWithin * _s.ChitterWithin && !Hushed(b.X, b.Z, _braceWas, _braceWasN) && _random.Next(++_seen) == 0) { _pickX = b.X; _pickZ = b.Z; _picked = true; } // one of the near ones, each as likely (none hushed by a brace)
    }

    /// <summary>Something that carries the hive's link (a tower, the Hive, a Psybug). Key: different for every source.</summary>
    public void Link(long key, Vector3 at)
    {
        var d = Vector3.Distance(at, _ears.Position); if (d > _k.LinkWithin) return;
        var n = _linkN; if (n == _linkKey.Length && d >= _linkD[n - 1]) return; if (n < _linkKey.Length) _linkN++; else n--;
        while (n > 0 && _linkD[n - 1] > d) { _linkKey[n] = _linkKey[n - 1]; _linkAt[n] = _linkAt[n - 1]; _linkD[n] = _linkD[n - 1]; n--; }
        (_linkKey[n], _linkAt[n], _linkD[n]) = (key, at, d);
    }

    /// <summary>A bug died near here: the chitter around stops for a moment.</summary>
    public void Died(Vector3 at)
    {
        if (Vector3.Distance(at, _ears.Position) <= _s.ChitterWithin * 1.5f) _quietUntil = _now + _k.ChitterQuietAfterDeath;
    }

    /// <summary>After the pass: beds, chitter, links. <paramref name="ground"/> gives the height of the land.</summary>
    public void End(ISimView sim, float dt)
    {
        _beds.Begin();
        for (var i = 0; i < _count.Length; i++)
        {
            var n = _count[i]; if (n == 0) continue;
            double x = _sumX[i] / n, z = _sumZ[i] / n;
            var db = _k.SwarmDbAtOne + _k.SwarmDbPerDoubling * MathF.Log2(n);
            _beds.Want(_out, i, _swarm, new Vector3((float)x, sim.Ground(x, z) + 0.5f, (float)z), MathF.Min(db, _k.SwarmDbMost), 1f, seed: i);
        }
        _beds.End(_out);
        _links.Begin();
        for (var i = 0; i < _linkN; i++) _links.Want(_out, _linkKey[i], _link, _linkAt[i], 0f, 1f, seed: (int)_linkKey[i]);
        _links.End(_out);
        if (_ears.Zoom > _s.ChitterMaxZoom || _now < _quietUntil) { _budget = 0; return; }
        _budget = MathF.Min(_budget + _s.ChitterPerSecond * dt, 2f);
        if (_budget < 1f || !_picked || Hushed(_pickX, _pickZ, _braceNow, _braceNowN)) return;
        var at = new Vector3((float)_pickX, sim.Ground(_pickX, _pickZ) + 0.4f, (float)_pickZ);
        if (_rests.Resting(_chitter, _now, at, MathF.Max(AudioData.Current.MergeMetres, Vector3.Distance(at, _ears.Position) * AudioData.Current.MergeShare))) return; // v0.3.1 (plan 04): too soon here
        _budget -= 1f;
        var c = _one[0]; c.Def = _chitter; c.Time = (float)_now; c.Position = at; c.Seed = _random.Next(); c.GainDb = 0; c.Pitch = 1;
        _out.Add(_one); Chitters++; _rests.Played(_chitter, _now, at);
    }

    public void StopAll() { _beds.StopAll(_out); _links.StopAll(_out); }
}
