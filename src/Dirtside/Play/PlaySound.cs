using System.Numerics;
using Dirtside.Audio;
using Dirtside.Live;
using Dirtside.Scene;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

/// <summary>
/// The battle's sound, from what happened in each tick. Only the loudest of a tick are passed on (where the ears are, which is above the place looked at and further off
/// when zoomed out), and the mixer plays each when its sound arrives, duller with distance, and lets the quietest give way. The bugs have no voices yet.
/// </summary>
public sealed class PlaySound : IDisposable
{
    private const int Shots = 9, Blasts = 6, Hits = 3; private readonly LiveAudio _audio; private readonly (Cue? Cue, float Loud)[] _shots = new (Cue?, float)[Shots], _blasts = new (Cue?, float)[Blasts], _hits = new (Cue?, float)[Hits]; private readonly Cue[] _send = new Cue[Shots + Blasts * 2 + Hits]; private int _seed; private double _wasTime; private float _rate; private int _epoch; private Listener _ears;
    private static readonly SoundDef Rifle = SoundTable.Weapons["kar98k"].Shot, Gun = SoundTable.Weapons["hmg_127"].Shot, Rocket = SoundTable.Launchers["rpg_pg7"], Howitzer = SoundTable.Launchers["tank_125_he"], Mortar = SoundTable.Launchers["gun_75"];
    public long Heard { get; private set; }
    public LiveAudio Audio => _audio;

    public PlaySound(SoundBank bank, OrbitCamera camera, float aspect, float volume, bool silent)
    {
        var wind = new List<Cue>(); for (var side = 0; side < 2; side++) wind.Add(new Cue(SoundTable.Wind, 0, Vector3.Zero, side, "wind") { Positional = false, Pan = side == 0 ? -0.7f : 0.7f, Persistent = true, FadeIn = 1.5f });
        _ears = Listener.From(camera, aspect); _audio = LiveAudio.Start(bank, wind, _ears, 0, silent, volume, muted: false, live: true);
    }

    public float Volume { set => _audio.Volume = value; }

    /// <summary>Right after a tick, with its happenings.</summary>
    public void Tick(LiveContext c)
    {
        Array.Clear(_shots); Array.Clear(_blasts); Array.Clear(_hits);
        foreach (ref readonly var h in c.Sim.Happenings)
            switch (h.Kind)
            {
                case HappeningKind.Shot:
                    if (h.Size is >= 5 and < 10) Offer(_shots, c, h, Rifle, 0); else if (h.Size is >= 10 and < 25) Offer(_shots, c, h, Gun, 0); else if (h.Size is > 85 and < 100) Offer(_shots, c, h, Rocket, 0); else if (h.Size >= 120) Offer(_blasts, c, h, Howitzer, 2); else if (h.Size is >= 75 and <= 85) Offer(_shots, c, h, Mortar, -5); break;
                case HappeningKind.Blast:
                    var name = h.What < BattleSim.Munitions.Length ? BattleSim.Munitions[h.What] : ""; if (name is "resin" or "fuel_fire") break; // theirs: silent until the bugs get their sounds
                    Offer(_blasts, c, h, SoundTable.Munitions.GetValueOrDefault(name) ?? SoundTable.Munitions[h.Size > 3 ? "howitzer_155_he" : h.Size > 0.7f ? "mortar_81_he" : "grenade_m67"], 0); break;
                case HappeningKind.Hit: Offer(_hits, c, h, SoundTable.Strike, 0); break;
            }
        var n = 0; foreach (var (cue, _) in _shots) if (cue is not null) _send[n++] = cue; foreach (var (cue, _) in _hits) if (cue is not null) _send[n++] = cue;
        foreach (var (cue, _) in _blasts) if (cue is not null) { _send[n++] = cue; if (cue.Def.Near is "exp_155_near" or "exp_81_near") _send[n++] = new Cue(SoundTable.DebrisEarth, cue.Time + 0.7f, cue.Position, cue.Seed + 7, "earth") { GainDb = cue.Def.Near == "exp_155_near" ? 0 : -7 }; }
        if (n > 0) { _audio.Add(_send.AsSpan(0, n)); Heard += n; }
    }

    private void Offer((Cue? Cue, float Loud)[] best, LiveContext c, in Happening h, SoundDef def, float gain)
    {
        var at = new Vector3((float)h.X, c.Sim.Ground(h.X, h.Z) + MathF.Max(h.Lift, 0.5f), (float)h.Z); /* map metres: the picture's origin moves */ var loud = Spatial.Gain(def, gain, Vector3.Distance(at, _ears.Position), _ears.Zoom); if (loud < 0.0008f) return; var k = 0; for (var i = 1; i < best.Length; i++) if (best[i].Loud < best[k].Loud) k = i; if (best[k].Loud >= loud) return;
        best[k] = (new Cue(def, (float)c.TickTime + h.At / ISimView.TicksPerSecond, at, _seed++ & 0xFFFFFF, "battle") { GainDb = gain }, loud);
    }

    /// <summary>Once a frame: the clock as the battle really runs (a PC that can't keep up plays slower, the sound with it) and where the ears are.</summary>
    public void Frame(double time, float dt, bool stands, OrbitCamera camera, float aspect, double originX = 0, double originZ = 0)
    {
        _ears = Listener.From(camera, aspect); _ears = _ears with { Position = _ears.Position + new Vector3((float)originX, 0, (float)originZ) }; var now = dt > 0 ? (float)((time - _wasTime) / dt) : 0; if (time < _wasTime || time > _wasTime + 2) { _epoch++; now = _rate; } _wasTime = time; _rate = stands ? 0 : _rate <= 0 ? now : _rate + (Math.Clamp(now, 0, 6) - _rate) * Math.Clamp(dt * 4, 0, 1); _audio.Update((float)time, _rate, _epoch, _ears);
    }

    public void Dispose() => _audio.Dispose();
}
