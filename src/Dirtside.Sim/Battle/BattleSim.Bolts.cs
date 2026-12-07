using System.Numerics;

namespace Dirtside.Sim.Battle;

// v0.1.2 (lasers W2, plan B16 2.2): laser bolts fly. The hit is still decided when a man fires (today's roll), but it lands when the bolt gets there: range / speed later.
// Men fire on many threads into their own deed lists; the bolts in flight are kept here, written only in Carry (one thread, fixed order), in a list sized once
// (weapons.json boltsMost) that is saved with the war. Nothing allocated a tick.
public sealed partial class BattleSim
{
    /// <summary>A bolt on its way: the round it carries (as Round will strike it), the tick it lands in, the numbers of the shooter and the body it was fired at (a place in the
    /// body list may hold somebody else by then), and how far it would still fly to the ground if that body is gone when it arrives (0: another bolt of the same pull goes on).</summary>
    internal struct BoltFlight { public Fx Round; public int Due, ShooterId, TargetId; public float Rest; }

    private BoltFlight[] _bolts = []; private int _boltN; private long _boltsEarly;
    /// <summary>The flight being read in Carry: its shooter's place (-1 none), where it left (picture's place: X, Z, Lift above the ground), the way it goes and its speed (m/s).</summary>
    [Save.Made("scratch of one step: set by each Bolt deed for the Round deeds after it")] private int _flyA = -1;
    [Save.Made("scratch of one step")] private float _flyX, _flyZ, _flyFlat, _flySpeed, _flyGround; [Save.Made("scratch of one step")] private Vector3 _flyDir; [Save.Made("scratch of one step")] private ushort _flyWhat;
    /// <summary>The tick whose bolts have landed.</summary>
    private int _boltsLanded = -1;

    /// <summary>Bolts in flight now.</summary>
    public int BoltsInFlight => _boltN;
    /// <summary>Bolts that landed before their time because the list was full (counted, never silent).</summary>
    public long BoltsEarly => _boltsEarly;

    /// <summary>What a Shot, a Bolt and a laser Death say the weapon was (<see cref="Happening.What"/>): 0 laser rifle, 1 laser machine gun, 12 marksman's laser, 13 laser short gun,
    /// 14 the sergeant's laser pistol (2 to 6, 10 and 11 are rockets and others).</summary>
    internal static ushort WeaponWhat(Role role) => role switch { Role.Gunner => 1, Role.Marksman => 12, Role.Shortgun => 13, Role.Leader => 14, _ => 0 };
    /// <summary>The Bolt happening's What bit for a bolt that struck a body (Body = the body struck, Other = the shooter, Size = the part, Lift its height above the ground).</summary>
    public const ushort BoltLanded = 0x100;
    /// <summary>A Death's What when a bolt killed it.</summary>
    public const ushort ByBolt = 1;

    /// <summary>The Bolt deed: the flight as the picture sees it (Body = shooter, Other = the last body it strikes or -1, What = the weapon, X, Z, Lift = the muzzle, From = the way times
    /// the metres to the ground, Size = the metres to where it ends). Remembers it for the Round deeds after it.</summary>
    private void BoltOut(in Fx f)
    {
        var dir = new Vector3(f.DX, f.DY, f.DZ); _h.Add(new Happening(HappeningKind.Bolt, f.At, _b[f.A].Id, f.B < 0 ? -1 : _b[f.B].Id, f.W, f.X, f.Z, f.Y, dir * f.Q, f.P));
        _flyA = f.V > 0 ? f.A : -1; _flyX = f.X; _flyZ = f.Z; _flyDir = dir; _flyFlat = MathF.Max(1e-4f, MathF.Sqrt(dir.X * dir.X + dir.Z * dir.Z)); _flySpeed = f.V; _flyGround = f.Q; _flyWhat = f.W;
    }

    /// <summary>A Round deed of a bolt: it lands now if it gets there within this tick, else it waits in the list for its tick. A full list lands its soonest bolt at once first.</summary>
    private void Fly(in Fx f)
    {
        float dx = f.X - _flyX, dz = f.Z - _flyZ; var metres = MathF.Sqrt(dx * dx + dz * dz) / _flyFlat; var when = f.At + metres / _flySpeed / Dt; var ticks = (int)MathF.Floor(when);
        var last = (f.V & 0x100) != 0; var rest = last ? MathF.Max(0, _flyGround - metres) : 0; var round = f; round.At = when - ticks; round.W = _flyWhat;
        if (ticks <= 0) { if (!Round(round, _flyWhat) && rest > 0.5f) GoesOn(round, rest, _flyWhat); return; }
        if (_bolts.Length != Math.Max(16, _d.BoltsMost)) Size(Math.Max(16, _d.BoltsMost)); // sized once (and again only if the number is changed in F1)
        if (_boltN >= _bolts.Length) { var soon = 0; for (var k = 1; k < _boltN; k++) if (_bolts[k].Due < _bolts[soon].Due) soon = k; var early = _bolts[soon]; _bolts[soon] = _bolts[--_boltN]; _boltsEarly++; Lands(early); }
        _bolts[_boltN++] = new BoltFlight { Round = round, Due = _tick + ticks, ShooterId = _b[f.A].Id, TargetId = f.B >= 0 ? _b[f.B].Id : -1, Rest = rest };
    }

    /// <summary>Every bolt whose tick has come lands, in the order they were fired (the list keeps its order). Once a tick, before anything else is carried out.</summary>
    private void LandBolts()
    {
        if (_boltsLanded == _tick) return; _boltsLanded = _tick; var kept = 0;
        for (var k = 0; k < _boltN; k++) { if (_bolts[k].Due > _tick) { _bolts[kept++] = _bolts[k]; continue; } Lands(_bolts[k]); }
        _boltN = kept;
    }

    /// <summary>The list made <paramref name="most"/> long (once, or after F1 or a loaded war changed the number). Made shorter, the soonest beyond it land at once first,
    /// counted as early (review: a shorter list once cut off bolts past its end and read beyond it).</summary>
    private void Size(int most)
    {
        while (_boltN > most) { var soon = 0; for (var k = 1; k < _boltN; k++) if (_bolts[k].Due < _bolts[soon].Due) soon = k; var early = _bolts[soon]; _bolts[soon] = _bolts[--_boltN]; _boltsEarly++; Lands(early); }
        Array.Resize(ref _bolts, most);
    }

    private void Lands(in BoltFlight fl)
    {
        var f = fl.Round; if ((uint)f.B >= (uint)_b.Length || _b[f.B].Id != fl.TargetId) { if (fl.Rest > 0.5f) GoesOn(f, fl.Rest, f.W); return; } // the one it was fired at is gone: it flies on
        var credit = (uint)f.A < (uint)_b.Length && _b[f.A].Id == fl.ShooterId; if (!Round(f, f.W, credit) && fl.Rest > 0.5f) GoesOn(f, fl.Rest, f.W);
    }

    /// <summary>A bolt whose body was gone (or ducked) when it arrived flies on from there to the ground: a Bolt happening from that point (nobody struck).</summary>
    private void GoesOn(in Fx f, float rest, ushort what)
    {
        var dir = new Vector3(f.DX, f.DY, f.DZ); var y = _g.Walk(f.X, f.Z) + MathF.Max(0.2f, f.Y); var lift = y - _g.Walk(f.X, f.Z); var by = (uint)f.A < (uint)_b.Length ? _b[f.A].Id : -1;
        _h.Add(new Happening(HappeningKind.Bolt, f.At, by, -1, (ushort)(what & 0xFF), f.X, f.Z, lift, dir * rest, rest));
    }
}
