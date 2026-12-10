using System.Numerics;

namespace Dirtside.Sim.Battle;

// v0.3.2 (v032-field, G16; plan-v032-field.md 3). Flares at night. The sergeant lands with two (items.json item_flare) and takes more from our dead; with him gone the man who takes the lead
// does. When it is dark (night past flares.dark) and his squad hears bugs it can't see, or sees bugs only at the night's short reach, he fires one towards them: flares.near..flares.far m
// out over the heard bugs (else the seen). Not where it is lit already, not within flares.spacing m of one of ours burning, once in flares.every s a squad, never under Hold fire (an
// ambush stays dark). Every squad on foot does it, whoever commands it. Kit-driven: no button.
// The flare leaves the tube flares.ready s after he raises it (Act.Flare), rises flares.rise s on a slight arc to flares.height m over its spot, then hangs under its chute and sinks at
// flares.sink m/s, burning flares.burn s, the last flares.fade s dimming. It lights flares.radius m of ground (shrinking as it dims), where our men see bugs at their day reach
// (Night.cs LitAt), but it is no eye by itself: men still need line of sight. Bugs see by night as by day already. It shows where we are too. No sound.
public sealed partial class BattleSim
{
    private static readonly BattleData.FlaresData NoFlares = new();
    /// <summary>war.json flares.</summary>
    private BattleData.FlaresData Fld => _d.Flares ?? NoFlares;

    /// <summary>The flares in the sky: a fixed table of 64 (the oldest burnt-out place is used again; none free, the oldest). From: where it left the tube (Y absolute); X, Z: the spot it hangs
    /// over; Born, Peak, Until: ticks it leaves the tube, tops out, burns out. Written in the deed pass (one thread).</summary>
    private const int MostFlares = 64;
    private readonly float[] _flX = new float[MostFlares], _flZ = new float[MostFlares], _flFromX = new float[MostFlares], _flFromZ = new float[MostFlares], _flFromY = new float[MostFlares];
    private readonly int[] _flBorn = new int[MostFlares], _flPeak = new int[MostFlares], _flUntil = new int[MostFlares];
    /// <summary>By squad: its last flare (tick), the man told to fire one now (-1 none) and where it goes.</summary>
    private int[] _sgFlareAt = [], _sgFlareBy = []; private float[] _sgFlareX = [], _sgFlareZ = [];

    /// <summary>The sergeant's look (many threads, its own squad only): a flare over bugs heard or barely seen in the dark (see the file's head).</summary>
    private void Flare(Squad q)
    {
        var k = q.I; if ((uint)k >= (uint)_sgFlareBy.Length) return; _sgFlareBy[k] = -1; var f = Fld;
        if (_w is null || _itFlare <= 0 || _dark < f.Dark || HoldsFire(q) || _tick - _sgFlareAt[k] < f.Every * ISimView.TicksPerSecond) return;
        float tx, tz; if (q.Heard > 0) { tx = q.HeardX; tz = q.HeardZ; }
        else
        {
            if (q.SeenN == 0 || _sightNow > 0.9f) return; float sx = 0, sz = 0; var n = 0; for (var m = 0; m < q.SeenN; m++) { ref var s = ref _s[q.Seen[m]]; if (!s.Alive) continue; sx += s.X; sz += s.Z; n++; }
            if (n == 0) return; tx = sx / n; tz = sz / n;
        }
        var from = new Vector2(q.X, q.Z); var way = new Vector2(tx, tz) - from; var d = way.Length(); if (d < 1) return; way /= d; var at = from + way * Math.Clamp(d, MathF.Max(0, f.Near), MathF.Max(f.Near, f.Far));
        if (LitAt(at.X, at.Y) || FlareNear(at.X, at.Y, MathF.Max(0, f.Spacing))) return;
        var man = -1; for (var i = q.First; i < q.First + q.Count && man < 0; i++) { ref var b = ref _b[i]; if (b.Role == Role.Leader && FlareMan(i, b)) man = i; }
        for (var i = q.First; i < q.First + q.Count && man < 0; i++) if (FlareMan(i, _b[i])) man = i; if (man < 0) return;
        _sgFlareBy[k] = man; _sgFlareX[k] = at.X; _sgFlareZ[k] = at.Y; _sgFlareAt[k] = (int)_tick;
    }
    private bool FlareMan(int i, in Body b) => b.Able && !b.Broken && !b.Riding && b.Within < 0 && b.Grenade <= 0 && Kitted(i) && Count(i, _itFlare) > 0;

    /// <summary>One of our flares is burning (or rising) within r of x, z. Any thread: reads only.</summary>
    private bool FlareNear(float x, float z, float r)
    {
        var now = (int)_tick; for (var k = 0; k < MostFlares; k++) { if (_flUntil[k] <= now) continue; float dx = _flX[k] - x, dz = _flZ[k] - z; if (dx * dx + dz * dz < r * r) return true; } return false;
    }

    /// <summary>KitDeeds (his own tick, many threads): the man told to fire raises the tube, faces the spot and fires (one flare from his kit). He stands while he does. True: that was his tick.</summary>
    private bool FlareKit(int i, ref Body b, Squad q, FxList fx)
    {
        if (b.Act == Act.Flare && b.ActTime < Fld.Ready + MathF.Max(0, Fld.Hold)) { Move(i, ref b, 0, 0, false); return true; } // the tube up until it has gone
        if ((uint)q.I >= (uint)_sgFlareBy.Length || _sgFlareBy[q.I] != i || b.Act == Act.Throw || b.Grenade > 0 || _itFlare <= 0 || Count(i, _itFlare) <= 0) return false;
        _sgFlareBy[q.I] = -1; float x = _sgFlareX[q.I], z = _sgFlareZ[q.I]; TakeFrom(i, _itFlare, 1); Restow(i);
        Move(i, ref b, 0, 0, false); b.Up = b.InTrench; b.Act = Act.Flare; b.ActTime = 0; b.Grenade = Fld.Ready + MathF.Max(0, Fld.After); b.Yaw = b.AimYaw = MathF.Atan2(x - b.X, z - b.Z);
        ref var f = ref fx.Add(FxKind.Flare, i); f.X = x; f.Z = z; f.At = 0.5f; fx.Decide(i, false, Choice.Flare, q.Heard > 0 ? Why.HeardThem : Why.Unseen, x, z); return true;
    }

    /// <summary>The deed pass (one thread): a flare leaves man A's tube for X, Z; it is in the sky from flares.ready s on.</summary>
    partial void FlareDeed(in Fx f)
    {
        if (_w is null || (uint)f.A >= (uint)_b.Length) return; var fl = Fld; var now = (int)_tick; var slot = -1; var oldest = int.MaxValue;
        for (var k = 0; k < MostFlares; k++) { if (_flUntil[k] <= now) { slot = k; break; } if (_flBorn[k] < oldest) { oldest = _flBorn[k]; slot = k; } }
        ref readonly var b = ref _b[f.A]; var t = ISimView.TicksPerSecond; _flX[slot] = f.X; _flZ[slot] = f.Z; _flFromX[slot] = b.X; _flFromZ[slot] = b.Z; _flFromY[slot] = _g.Walk(b.X, b.Z) + 1.7f;
        _flBorn[slot] = now + (int)(MathF.Max(0, fl.Ready) * t); _flPeak[slot] = _flBorn[slot] + Math.Max(1, (int)(MathF.Max(0.1f, fl.Rise) * t)); _flUntil[slot] = _flPeak[slot] + Math.Max(1, (int)(MathF.Max(0.1f, fl.Burn) * t));
    }

    /// <summary>Where flare k is at tick now (Y absolute): rising on a slight arc from the tube, then hanging and sinking over its spot (never below 8 m over the ground there).</summary>
    private Vector3 FlareAt(int k, int now)
    {
        var fl = Fld; var ground = _g.Walk(_flX[k], _flZ[k]); var top = ground + MathF.Max(10, fl.Height);
        if (now < _flPeak[k])
        {
            var s = Math.Clamp((now - _flBorn[k]) / (float)Math.Max(1, _flPeak[k] - _flBorn[k]), 0, 1); var up = 1 - (1 - s) * (1 - s);
            return new Vector3(_flFromX[k] + (_flX[k] - _flFromX[k]) * s, _flFromY[k] + (top - _flFromY[k]) * up, _flFromZ[k] + (_flZ[k] - _flFromZ[k]) * s);
        }
        var y = MathF.Max(ground + 8, top - MathF.Max(0, fl.Sink) * (now - _flPeak[k]) * Dt); return new Vector3(_flX[k], y, _flZ[k]);
    }
    /// <summary>How bright flare k burns at tick now (1 burning, dimming over the last flares.fade s; rising: its tail only).</summary>
    private float FlareBurn(int k, int now)
    {
        if (now < _flBorn[k] || now >= _flUntil[k]) return 0; if (now < _flPeak[k]) return 0.35f; var left = (_flUntil[k] - now) * Dt; var fade = MathF.Max(0.01f, Fld.Fade); return Math.Clamp(left / fade, 0, 1);
    }

    /// <summary>MakeLit (twice a second at night, one thread): each burning flare lights flares.radius m of ground round the foot of it, shrinking as it dims.</summary>
    private void FlareLit(int most)
    {
        var now = (int)_tick; var r = MathF.Max(0, Fld.Radius);
        for (var k = 0; k < MostFlares && _litN < most; k++) { if (now < _flPeak[k] || now >= _flUntil[k]) continue; var burn = FlareBurn(k, now); if (burn > 0.05f) Lit(_flX[k], _flZ[k], r * MathF.Sqrt(burn), LitFlare); }
    }

    /// <summary>The flares in the sky now, for the picture (and online, panel 37). Everybody sees a flare: no fog. Nothing allocated.</summary>
    public int CopyFlares(Span<FlareView> into)
    {
        if (_w is null) return 0; var now = (int)_tick; var n = 0;
        for (var k = 0; k < MostFlares && n < into.Length; k++) { if (now < _flBorn[k] || now >= _flUntil[k]) continue; var at = FlareAt(k, now); into[n++] = new FlareView(at.X, at.Z, at.Y, FlareBurn(k, now), now < _flPeak[k]); }
        return n;
    }
}
