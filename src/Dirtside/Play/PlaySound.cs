using System.Numerics;
using Dirtside.Audio;
using Dirtside.Live;
using Dirtside.Scene;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

/// <summary>
/// The battle's sound, from what happened in each tick, and the soundtrack. Only the loudest of a tick are passed on (where the ears are, which is above the
/// place looked at and further off when zoomed out), and the mixer plays each when its sound arrives, duller with distance, and lets the quietest give way.
/// Sounds by name from data/audio.json. The cues are this class's own few, filled again each tick (the mixer copies them): nothing is allocated per tick.
/// </summary>
public sealed class PlaySound : IDisposable
{
    private const int Shots = 9, Blasts = 6, Hits = 3;
    private sealed class Slot { public readonly Cue Cue = new(AudioData.Current.Sound("rifle"), 0, Vector3.Zero, 0, "battle"); public float Loud; public bool Used; }
    private readonly LiveAudio _audio; private readonly SoundBank _bank;
    private readonly Slot[] _shots = Make(Shots), _blasts = Make(Blasts), _hits = Make(Hits), _debris = Make(Blasts);
    private readonly Cue[] _send = new Cue[Shots + Blasts * 2 + Hits]; private int _seed; private double _wasTime; private float _rate; private int _epoch; private Listener _ears;
    private readonly SoundDef _rifle, _gun, _launcher, _howitzer, _mortar, _blast155, _blast81, _grenade, _hit, _debrisAfter;
    private readonly DuckData _duck;
    /// <summary>The last time (battle seconds) a shot or a blast was heard: the soundtrack's "fighting" outside a war.</summary>
    private double _foughtAt = double.NegativeInfinity;
    public long Heard { get; private set; }
    public LiveAudio Audio => _audio;

    private static Slot[] Make(int n) { var s = new Slot[n]; for (var i = 0; i < n; i++) s[i] = new Slot(); return s; }

    public PlaySound(SoundBank bank, OrbitCamera camera, float aspect, float volume, bool silent)
    {
        var d = AudioData.Current; _bank = bank; _duck = d.Duck;
        (_rifle, _gun, _launcher, _howitzer, _mortar) = (d.Sound("rifle"), d.Sound("machine_gun"), d.Sound("launcher"), d.Sound("howitzer_fire"), d.Sound("mortar_fire"));
        (_blast155, _blast81, _grenade, _hit, _debrisAfter) = (d.Sound("blast_155"), d.Sound("blast_81"), d.Sound("blast_grenade"), d.Sound("hit_body"), d.Sound("debris_after"));
        var wind = new List<Cue>(); for (var side = 0; side < 2; side++) wind.Add(new Cue(d.Sound("wind"), 0, Vector3.Zero, side, "wind") { Positional = false, Pan = side == 0 ? -0.7f : 0.7f, Persistent = true, FadeIn = 1.5f });
        _ears = Listener.From(camera, aspect); _audio = LiveAudio.Start(bank, wind, _ears, 0, silent, volume, muted: false, live: true, music: new MusicPlayer(d.Music));
    }

    public float Volume { set => _audio.Volume = value; }

    /// <summary>The soundtrack, once a frame: <paramref name="fighting"/> is the war's "not quiet" (outside a war: shots or blasts in the last few seconds,
    /// <see cref="FoughtLately"/>), <paramref name="menu"/> the main menu (calm songs, quieter), <paramref name="volume"/> the Music slider.</summary>
    public void Music(bool fighting, bool menu, float volume) => _audio.Music(fighting, menu, volume);

    /// <summary>A shot or a blast was heard in the last few seconds of battle time (data/audio.json music.fightingWithin). A clock that went back (a new battle) forgets the old one's fighting.</summary>
    public bool FoughtLately(double now) { var d = now - _foughtAt; if (d < 0) { _foughtAt = double.NegativeInfinity; return false; } /* a new battle: its clock began again */ return d < AudioData.Current.Music.FightingWithin; }

    /// <summary>Right after a tick, with its happenings.</summary>
    public void Tick(LiveContext c)
    {
        Clear(_shots); Clear(_blasts); Clear(_hits);
        foreach (ref readonly var h in c.Sim.Happenings)
            switch (h.Kind)
            {
                case HappeningKind.Shot:
                    _foughtAt = c.TickTime;
                    if (h.Size is >= 5 and < 10) Offer(_shots, c, h, _rifle); else if (h.Size is >= 10 and < 25) Offer(_shots, c, h, _gun); else if (h.Size is > 85 and < 100) Offer(_shots, c, h, _launcher); else if (h.Size >= 120) Offer(_blasts, c, h, _howitzer); else if (h.Size is >= 75 and <= 85) Offer(_shots, c, h, _mortar); break;
                case HappeningKind.Blast:
                    _foughtAt = c.TickTime;
                    var name = h.What < BattleSim.Munitions.Length ? BattleSim.Munitions[h.What] : ""; if (name is "resin" or "fuel_fire") break; // theirs: silent until the bugs get their sounds
                    Offer(_blasts, c, h, h.Size > 3 ? _blast155 : h.Size > 0.7f ? _blast81 : _grenade, ducks: h.Size >= _duck.TriggerKg); break;
                case HappeningKind.Hit: Offer(_hits, c, h, _hit); break;
            }
        var n = 0; foreach (var s in _shots) if (s.Used) _send[n++] = s.Cue; foreach (var s in _hits) if (s.Used) _send[n++] = s.Cue;
        // Falling dirt after a blast, until the blast's own layers play it (data: blast layers "debris_dirt"; a blast still on its fallback plays no layers).
        var dirtLayer = _bank.Has("debris_dirt");
        for (var i = 0; i < _blasts.Length; i++)
        {
            var s = _blasts[i]; if (!s.Used) continue; _send[n++] = s.Cue;
            if (!(dirtLayer && !s.Cue.Def.Standing) && (ReferenceEquals(s.Cue.Def, _blast155) || ReferenceEquals(s.Cue.Def, _blast81))) { var dirt = _debris[i].Cue; dirt.CopyFrom(s.Cue); dirt.Def = _debrisAfter; dirt.Time = s.Cue.Time + _debrisAfter.After; dirt.Seed = s.Cue.Seed + 7; dirt.GainDb = ReferenceEquals(s.Cue.Def, _blast155) ? 0 : -7; dirt.Ducks = false; dirt.Label = "earth"; _send[n++] = dirt; }
        }
        if (n > 0) { _audio.Add(_send.AsSpan(0, n)); Heard += n; }
    }

    private static void Clear(Slot[] slots) { foreach (var s in slots) { s.Used = false; s.Loud = 0; } }

    private void Offer(Slot[] best, LiveContext c, in Happening h, SoundDef def, bool ducks = false)
    {
        var at = new Vector3((float)h.X, c.Sim.Ground(h.X, h.Z) + MathF.Max(h.Lift, 0.5f), (float)h.Z); /* map metres: the picture's origin moves */ var distance = Vector3.Distance(at, _ears.Position); var loud = Spatial.Gain(def, 0, distance, _ears.Zoom); if (loud < 0.0008f) return;
        var k = 0; for (var i = 1; i < best.Length; i++) if (best[i].Loud < best[k].Loud) k = i; if (best[k].Used && best[k].Loud >= loud) return;
        var s = best[k]; s.Used = true; s.Loud = loud; var cue = s.Cue;
        cue.Def = def; cue.Time = (float)c.TickTime + h.At / ISimView.TicksPerSecond; cue.Position = at; cue.Seed = _seed++ & 0xFFFFFF; cue.Label = "battle"; cue.GainDb = 0; cue.Pitch = 1; cue.Ducks = ducks && distance <= _duck.Within;
    }

    /// <summary>Once a frame: the clock as the battle really runs (a PC that can't keep up plays slower, the sound with it) and where the ears are.</summary>
    public void Frame(double time, float dt, bool stands, OrbitCamera camera, float aspect, double originX = 0, double originZ = 0)
    {
        _ears = Listener.From(camera, aspect); _ears = _ears with { Position = _ears.Position + new Vector3((float)originX, 0, (float)originZ) }; var now = dt > 0 ? (float)((time - _wasTime) / dt) : 0; if (time < _wasTime || time > _wasTime + 2) { _epoch++; now = _rate; } _wasTime = time; _rate = stands ? 0 : _rate <= 0 ? now : _rate + (Math.Clamp(now, 0, 6) - _rate) * Math.Clamp(dt * 4, 0, 1); _audio.Update((float)time, _rate, _epoch, _ears);
    }

    public void Dispose() => _audio.Dispose();
}
