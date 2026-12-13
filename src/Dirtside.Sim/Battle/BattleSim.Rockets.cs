using System.Numerics;

namespace Dirtside.Sim.Battle;

// Build 4, item 5 (N-rockets.md 4.1; critic 2.3): shoulder-fired rockets that really fly. Owned by the blast-rules track.
// A launcher (the AI's Launcher in BattleSim.Men.cs, or the player's RocketAlong in BattleSim.Steer.cs) only asks: an FxKind.Rocket deed with the tube's mouth (X, Y the height in the
// world, Z) and its direction (DX, DY, DZ, already raised by the gunner). Carried out on one thread, the deed sends the Shot happening (W = 2: the picture finds the path with
// RocketPath), lets the bugs see the gun, throws the back-blast, and puts the rocket in a fixed list. Each tick, on one thread after the shells land, every rocket flies one tick
// along RocketPath; the first thing its way meets (the ground or a wall, or any body: a friend who steps into its path too) bursts it there through Blast. After
// launcher.rocket.maxSeconds it bursts in the air. Nothing is allocated.
public sealed partial class BattleSim
{
    /// <summary>A rocket in the air: where and which way it left the tube (Y: height in the world), how long ago, and who fired it (a place in the body list, and his Id).
    /// Kind (Build 5): 0 a launcher's rocket (weapons.json launcher.rocket), 1 the Sower's (weapons.json salvo: its own motor, its burst and the fire it leaves).
    /// v0.3.10 (v0310-strike): 2 an aircraft's (the Sower's motor, its own burst, no fire): Id is then the aircraft's Number, By the man who pointed (-1: nobody).</summary>
    internal struct RocketFlight { public float X, Y, Z, DX, DY, DZ, Age; public int By, Id; public byte Kind; }

    /// <summary>The most rockets in the air at once. A hundred launchers and six Sowers rippling together still fit; past it a rocket fizzles in the tube (counted in <see cref="RocketsLost"/>).</summary>
    internal const int MostRockets = 384;
    /// <summary>Build 5: a Blast's What for the Sower's rocket (BattleSim.Munitions has no name for it: the picture tells it by this number), and the Shot's What when one leaves the rack.</summary>
    internal const byte SalvoRocket = 10, SalvoShot = 11;
    private readonly RocketFlight[] _rockets = new RocketFlight[MostRockets]; private int _rocketN;
    /// <summary>Rockets that found no place in the list (it never should happen; for checks).</summary>
    public int RocketsLost { get; private set; }
    /// <summary>Rockets in the air now (for checks and the save rule).</summary>
    public int RocketsFlying => _rocketN;

    /// <summary>For each body: a launcher stepping aside to clear his back-blast, seconds left (the sign: which side). Written only by the body itself.</summary>
    private readonly float[] _aside;

    private RocketMotor Motor => RocketMotor.Of(_d.Launcher.Rocket);
    /// <summary>Build 5: the Sower's rocket motor (weapons.json salvo.rocket).</summary>
    private RocketMotor SalvoMotor => _d.Salvo?.Rocket is { } r ? new RocketMotor(r.Boost, r.Coast, r.Sustain, r.Burn, r.MaxSeconds) : RocketMotor.Pg7;
    private static readonly BattleData.RocketData NoRocket = new();
    private BattleData.RocketData RocketNumbers => _d.Launcher.Rocket ?? NoRocket;

    /// <summary>The deed of a rocket leaving the tube. One thread (Carry).</summary>
    private void FireRocket(in Fx f)
    {
        ref var b = ref _b[f.A]; if (!b.Alive || b.Gone) return; var dir = new Vector3(f.DX, f.DY, f.DZ); var ground = _g.Walk(f.X, f.Z); Fired(f.A, Rocket); // v0.3.3 (contract; v033-bomber)
        // The Shot as every gun sends it (sound, flash, and the picture's missile: W = 2, its path is RocketPath from here along From). Y as for every Shot: above the drawn ground.
        _h.Add(new Happening(HappeningKind.Shot, f.At, b.Id, f.B < 0 ? -1 : _b[f.B].Id, 2, f.X, f.Z, f.Y - ground + (b.InTrench ? _field.TrenchDepth : 0), dir, f.P)); Tally.Shots++; Fought(f.X, f.Z);
        if (f.V < MostEyes) { _firedNow |= UInt128.One << f.V; _fired[f.V] = _tick; } // the flame behind him shows everybody: bugs see the gun that fired (critic 2.3: no seenFor of its own)
        var r = RocketNumbers; BackBlast(f.A, dir, f.At, r.BackHurt, r.BackFear, r.BackCone, r.BackDamage);
        if (_rocketN == _rockets.Length) { RocketsLost++; return; }
        _rockets[_rocketN++] = new RocketFlight { X = f.X, Y = f.Y, Z = f.Z, DX = dir.X, DY = dir.Y, DZ = dir.Z, Age = 0, By = f.A, Id = b.Id };
    }

    /// <summary>The flame out of the back of the tube: everybody of ours in the cone behind it within launcher.rocket.backHurt is hurt and thrown back; out to backFear they flinch.
    /// The player's own launcher too (he can hurt his own men). In a trench the cone still counts: men stand beside him there. One thread.</summary>
    private void BackBlast(int i, Vector3 dir, float at, float backHurt, float backFear, float backCone, float backDamage)
    {
        var reach = MathF.Max(backHurt, backFear); if (reach <= 0) return; ref var a = ref _b[i];
        float bx = -dir.X, bz = -dir.Z, bl = MathF.Sqrt(bx * bx + bz * bz); if (bl < 1e-3f) return; bx /= bl; bz /= bl; var cone = MathF.Cos(backCone * 0.5f * MathF.PI / 180);
        var half = _g.Half; int x0 = HashAxis(a.X - reach, half), x1 = HashAxis(a.X + reach, half); var was = _blasting; _blasting = true;
        for (var cz = HashAxis(a.Z - reach, half); cz <= HashAxis(a.Z + reach, half); cz++)
            for (var cx = x0; cx <= x1;) { var from = Along(cz, ref cx, x1, out var to); for (var e = from; e < to; e++)
            {
                var n = _hashAt[e].I; if (n == i) continue; ref var m = ref _b[n]; if (m.Side != Side.Humans || !m.Alive || m.Gone || m.Riding || m.Within >= 0) continue;
                float dx = m.X - a.X, dz = m.Z - a.Z, d = MathF.Sqrt(dx * dx + dz * dz); if (d > reach || d < 0.05f || (dx * bx + dz * bz) / d < cone) continue;
                if (d <= backHurt)
                {
                    var hurt = backDamage * (1 - 0.5f * d / MathF.Max(0.1f, backHurt)) * m.Dice.Range(0.7f, 1.3f); var push = new Vector3(bx, 0.5f, bz) * 3;
                    _h.Add(new Happening(HappeningKind.Hit, at, m.Id, a.Id, 255, m.X, m.Z, 1, push, MathF.Min(1, hurt / m.Full))); Tally.FriendlyHits++; HurtPerson(n, hurt, push, 0.2f, at, _d.People.DownBlast, 0, LossCause.OwnFire);
                }
                else if (d <= backFear) { m.Press = MathF.Min(1.4f, m.Press + 0.4f); m.Nerve -= 5; }
            } }
        _blasting = was;
    }

    /// <summary>Whether a man of ours stands within launcher.rocket.backHurt in the cone behind a tube pointing along yaw from X, Z. Reads the table only: any thread.</summary>
    private bool FriendBehind(int i, float x, float z, float yaw)
    {
        var r = RocketNumbers; var reach = r.BackHurt; if (reach <= 0) return false; float bx = -MathF.Sin(yaw), bz = -MathF.Cos(yaw); var cone = MathF.Cos(r.BackCone * 0.5f * MathF.PI / 180);
        var half = _g.Half; int x0 = HashAxis(x - reach, half), x1 = HashAxis(x + reach, half);
        for (var cz = HashAxis(z - reach, half); cz <= HashAxis(z + reach, half); cz++)
            for (var cx = x0; cx <= x1;) { var from = Along(cz, ref cx, x1, out var to); for (var e = from; e < to; e++)
            {
                ref var n = ref _hashAt[e]; if (n.I == i || n.Side != Side.Humans || n.Inside) continue; float dx = n.X - x, dz = n.Z - z, d = MathF.Sqrt(dx * dx + dz * dz);
                if (d <= reach && d > 0.05f && (dx * bx + dz * bz) / d >= cone) return true;
            } }
        return false;
    }

    /// <summary>Every rocket flies one tick (Dt) along its path; the first thing met bursts it. One thread, after the shells land.</summary>
    private void Rockets()
    {
        if (_rocketN == 0) return; var launcher = Motor; var salvo = SalvoMotor; var edge = _g.Half - 1; var k = 0;
        while (k < _rocketN)
        {
            ref var r = ref _rockets[k]; var m = r.Kind >= 1 ? salvo : launcher; var from = new Vector3(r.X, r.Y, r.Z); var dir = new Vector3(r.DX, r.DY, r.DZ); float t0 = r.Age, t1 = r.Age + Dt; var last = t1 >= m.MaxSeconds; if (last) t1 = MathF.Max(t0, m.MaxSeconds);
            var p0 = RocketPath.At(m, from, dir, t0); var p1 = RocketPath.At(m, from, dir, t1); var seg = p1 - p0; var len = seg.Length();
            if (len > 1e-4f && Flies(ref r, p0, seg / len, len, t0)) { _rockets[k] = _rockets[--_rocketN]; continue; } // burst: the last one takes its place
            if (last || MathF.Abs(p1.X) >= edge || MathF.Abs(p1.Z) >= edge) // past its time it bursts in the air (as a PG-7 does); off the map it is gone
            {
                if (last && MathF.Abs(p1.X) < edge && MathF.Abs(p1.Z) < edge) Burst(in r, p1.X, p1.Z, MathF.Max(0.1f, p1.Y - _g.Walk(p1.X, p1.Z)), -1, 0.99f);
                _rockets[k] = _rockets[--_rocketN]; continue;
            }
            r.Age = t1; k++;
        }
    }

    /// <summary>One tick of one rocket: from p0 along the unit way for len metres. True: it met something and burst.</summary>
    private bool Flies(ref RocketFlight r, Vector3 p0, Vector3 way, float len, float t0)
    {
        // Ground and walls (what Footing.Top says stands there), every half metre. The first 1.2 m out of the tube are let off, so the lip of his own trench doesn't stop it.
        var first = t0 <= 0; var ground = len + 1; for (var s = first ? 1.2f : 0; s <= len; s += 0.5f) { var p = p0 + way * s; if (MathF.Abs(p.X) >= _g.Half || MathF.Abs(p.Z) >= _g.Half) break; if (_g.Top(p.X, p.Z) > p.Y) { ground = s; break; } }
        // Bodies: any side. A friend shoulder to shoulder with the gunner is let off only in the first tick, as for every round (Meets).
        var back = first ? 0 : 0.4f; var start = p0 - way * back; var far = MathF.Min(len, ground) + back; var by = r.Kind == 2 ? Math.Max(0, r.By) /* v0.3.10 (v0310-strike): nobody pointed: it meets bodies all the same */ : r.By; var struck = (uint)by < (uint)_b.Length ? Meets(by, start.X, start.Y, start.Z, way, far, ref far, -1, first ? 3.2f : 0) : -1;
        if (struck >= 0) { var p = start + way * far; Burst(in r, p.X, p.Z, MathF.Max(0.1f, p.Y - _g.Walk(p.X, p.Z)), struck, Math.Clamp((far - back) / len, 0, 0.99f)); return true; }
        if (ground <= len) { var p = p0 + way * ground; Burst(in r, p.X, p.Z, MathF.Max(0.1f, p.Y - _g.Walk(p.X, p.Z)), -1, Math.Clamp(ground / len, 0, 0.99f)); return true; }
        return false;
    }

    /// <summary>A rocket bursts: a launcher's through Blast as a Rocket; the Sower's through Blast as a SalvoRocket, and it leaves a fire that burns bugs and our men alike (BattleSim.Fires.cs).</summary>
    private void Burst(in RocketFlight r, float x, float z, float up, int struck, float at)
    {
        if (r.Kind == 2) { CraftRocketBursts(x, z, up, r.By, struck, at, r.Id); return; } // v0.3.10 (v0310-strike): an aircraft's
        if (r.Kind != 1) { Blast(x, z, up, Rocket, r.By, struck, at); return; }
        Blast(x, z, up, SalvoRocket, r.By, struck, at); if (up < 3) SalvoFire(x, z, r.By, at); // a burst high in the air leaves no fire on the ground
    }

    /// <summary>Build 5 (the Sower, BattleSim.War.Armed.cs): one rocket leaves the rack of truck <paramref name="truck"/> from <paramref name="from"/> along <paramref name="dir"/>. The Shot (What
    /// SalvoShot: the picture flies it with the salvo motor), the bugs see the launch, the back-blast goes out behind the truck, and the rocket joins the list. One thread.</summary>
    private void FireSalvo(int truck, Vector3 from, Vector3 dir, int lookout)
    {
        ref var b = ref _b[truck]; var ground = _g.Walk(from.X, from.Z); var sv = _d.Salvo; var r = sv?.Rocket;
        _h.Add(new Happening(HappeningKind.Shot, 0, b.Id, -1, SalvoShot, from.X, from.Z, from.Y - ground, dir, 122)); Tally.Shots++; Fought(from.X, from.Z);
        if ((uint)lookout < MostEyes) { _firedNow |= UInt128.One << lookout; _fired[lookout] = _tick; } // the flame and the dust show everybody where it stands
        if (r is not null) BackBlast(truck, dir, 0, r.BackHurt, r.BackFear, r.BackCone, r.BackDamage);
        if (_rocketN == _rockets.Length) { RocketsLost++; return; }
        _rockets[_rocketN++] = new RocketFlight { X = from.X, Y = from.Y, Z = from.Z, DX = dir.X, DY = dir.Y, DZ = dir.Z, Age = 0, By = truck, Id = b.Id, Kind = 1 };
    }
}
