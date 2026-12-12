using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v034-walls (B01, B02, B07, B08; E:/Dirtside-data/v034-prep/plan-v034-walls.md): the solid-line core for both sides, walls and ridges, gates, and the bugs' answers to walls.
// - The Wall: a line drawn like wire; its book pieces are 3 m iron cribs (walls.every), each a Footing block while it stands (keyed WarState.Most + place x 128 + its piece, owned by the
//   line's place, so OwnerAt answers the wall and every bite, round and charge at it lands on a crib). As each stretch is built a bare ditch is cut walls.ditchAt outside (Out, decided
//   once when placed: away from our nearest building) and a fire step heaped walls.stepAt inside; men stand on the step by the ground itself. A crib is laid, mended or stood again only
//   with no body in its box: nobody is ever walled in. A crib under a building of ours (a gate, a tower) is a Gap, never laid and never a breach.
// - The Gate: an ordinary building set across a wall (CanGate snaps it onto the axis). Twice a second (StepGates) it wants shut when a bug is within gate.shut, whoever of ours is outside,
//   else open when one of ours within gate.open heads for it or stands held there; it changes at most once every gate.hold seconds, swings over gate.swing seconds, and never shuts on a
//   body in its span. Its Footing block is a Door: it stops bodies while shut, but every way map sees open ground there, so the bugs path to it and ours walk up to it. Glue resin seals
//   it shut until Engineers clean it.
// - The Ridge: the bugs' grown bank, a line of 3 m pieces of raised earth (each a mound, no block): cover for bugs from the ground itself, no crossing for our wheels (LineBlocks,
//   RidgeAt), our men slowed on it; a piece that falls unburnt is turf again, burnt a low charred hump. Masons grow it from its start (its front), the computer Hive in front of a
//   threatened place (HiveRidges), the bug player by drawing it (CanRidge, RidgeBuild).
// - The bugs answer walls with what they have: the way maps price cribs and see gates and breaches as open (round), they cut what stops them (Biters walls.bite, gate.bite), the Hill
//   bug walks the wall grinding cribs and filling the ditch, Shield bugs fill the ditch, a known wall makes a tunnel raid likelier (walls.under) and raises the Hive's need (walls.need).
// One thread (the war's step), except the readers marked "any thread".
public sealed partial class BattleSim
{
    private BattleData.WallsData Wl => _d.Walls ?? NoWalls; private static readonly BattleData.WallsData NoWalls = new();
    private BattleData.GateData Gt => _d.Gate ?? NoGate; private static readonly BattleData.GateData NoGate = new();
    private BattleData.RidgeData Rd => _d.Ridge ?? NoRidge; private static readonly BattleData.RidgeData NoRidge = new();
    private BattleData.HiveRidgesData Hrd => _d.Ridges ?? NoHiveRidges; private static readonly BattleData.HiveRidgesData NoHiveRidges = new();

    /// <summary>A standing piece of this line kind stops a body of that side: wheels (true) or feet. A wall stops everybody but at an open gate (its cribs are blocks); a Ridge our wheels
    /// (and slows our feet: DefenceSlow).</summary>
    internal static bool LineBlocks(Purpose p, Side side, bool wheels) => p == Purpose.Wall || p == Purpose.Ridge && side == Side.Humans && wheels;

    /// <summary>Deeds on a crib (HurtPiece's by): a Hill bug's blade, a hit through HurtWall (its armour counted there).</summary>
    private const ushort ByBlade = 10, ByWall = 11;
    /// <summary>The computer player's seat key for its gate (beside KeyDefence + the wall's place in its list).</summary>
    private const int KeyWallGate = 10960;
    /// <summary>v0.3.5 (v035-shipai, C04): its seat keys for a gun tower at its wall's first and last end (KeyWallGate + 1 + end).</summary>
    private const int KeyWallTower = KeyWallGate + 1;

    // ---- The rows, found once (and again when the numbers change)
    [Save.Made("found again from the rows")] private BattleData? _wallRowsOf; [Save.Made("found again from the rows")] private int _wallRow = -1, _gateRow = -1, _ridgeRow = -1;
    private void WallRows()
    {
        if (ReferenceEquals(_wallRowsOf, _d)) return; _wallRowsOf = _d; _wallRow = _gateRow = _ridgeRow = -1;
        for (var k = 0; k < _d.Buildings.Length; k++) { var d = _d.Buildings[k]; if (d.Does == Purpose.Wall && _wallRow < 0) _wallRow = k; else if (d.Does == Purpose.Gate && _gateRow < 0) _gateRow = k; else if (d.Does == Purpose.Ridge && _ridgeRow < 0) _ridgeRow = k; }
    }
    private int RidgeRow { get { WallRows(); return _ridgeRow; } }
    private int WallRow { get { WallRows(); return _wallRow; } }
    private int GateRow { get { WallRows(); return _gateRow; } }

    private bool IsWallLine(Structure s) => s.Long > 0 && KindOf(s).Does == Purpose.Wall && s.Improves < 0; // v0.3.5 (contract; v035-siege, C14): a plating outline over a wall is not a wall
    private bool IsRidgeLine(Structure s) => s.Long > 0 && KindOf(s).Does == Purpose.Ridge;
    /// <summary>Where a man stands on the wall's fire step at metre t (walls.stepAt inside).</summary>
    private Vector2 WallStep(Structure s, float t) => LinePoint(s, t, -s.Out * Wl.StepAt);
    /// <summary>The middle of the wall's ditch at metre t (walls.ditchAt outside).</summary>
    private Vector2 WallDitch(Structure s, float t) => LinePoint(s, t, s.Out * Wl.DitchAt);
    /// <summary>Which way is out from wall s (a unit: LinePoint's aside times Out).</summary>
    private static Vector2 WallOut(Structure s) { var d = Along(s); return new Vector2(d.Y, -d.X) * s.Out; }
    /// <summary>The aside a Construction Vehicle keeps from a line it works on: a wall's ditch line (it never drives into its own cribs), else the axis.</summary>
    private float WallAside(Structure s) => IsWallLine(s) ? s.Out * Wl.DitchAt : 0;
    /// <summary>Where men fall back to at line s (the flag, Steady): a wall's fire step in its middle (the nearest metre of it clear of a gateway), else its middle.</summary>
    private Vector2 FallAt(Structure s) => IsWallLine(s) ? WallStep(s, StepClear(s, s.Long / 2)) : new Vector2(s.X, s.Z);
    /// <summary>The metre of wall s nearest t (a metre at a time, outward) that is not in a gateway, so men put there never hold the gate open. None: t.</summary>
    private float StepClear(Structure s, float t)
    {
        for (var k = 0; k <= (int)s.Long + 1; k++) { float hi = t + k, lo = t - k; if (hi <= s.Long && !InGateway(s, hi)) return hi; if (k > 0 && lo >= 0 && !InGateway(s, lo)) return lo; }
        return t;
    }

    /// <summary>Metre t of wall s lies in the way through a finished gate of ours on it: within the gate's half width and gate.causeway of its middle. No ditch is dug there, no step
    /// heaped, no man posted (he would hold the leaves open).</summary>
    private bool InGateway(Structure s, float t)
    {
        var more = MathF.Max(0, Gt.Causeway);
        foreach (var g in _w!.Buildings) { if (g.GateAt != s.Number || !g.Stands || g.Long > 0 || g.Side != Side.Humans) continue; var d = KindOf(g); if (d.Does == Purpose.Gate && MathF.Abs(Metre(s, g.X, g.Z) - t) <= d.HalfWide + more) return true; }
        return false;
    }

    /// <summary>A crib of wall s is breached (laid, not standing, not a gap): Engineers are wanted there before anything else.</summary>
    private bool Breached(Structure s)
    {
        if (_def is not { } bk || !IsWallLine(s) || bk.Owner[s.Slot] != s.Number) return false;
        for (var p = bk.First[s.Slot]; p < bk.First[s.Slot] + bk.Count[s.Slot]; p++) if (bk.State[p] is not (DefenceBook.Unlaid or DefenceBook.Gap) && !Standing(bk, p)) return true;
        return false;
    }

    // ---- Placing

    /// <summary>GiveWar, after a building of ours was placed: a wall decides its inside (where our nearest building stands; none: the ship) once and for good; a building over a wall
    /// (a gate, a tower) turns the cribs under it into a gap; a gate notes the wall it stands on. v0.3.5 (v035-shipai, C03): the ship's computer player's wall has the ship inside
    /// (its walls go round its base; a person's wall keeps the nearest building, for outposts).</summary>
    private void WallPlaced(Structure s)
    {
        var d = KindOf(s);
        if (d.Does == Purpose.Wall && s.Long > 0)
        {
            var a = LineStart(s); var b = a + Along(s) * s.Long; var mid = (a + b) / 2; var near = new Vector2(_w!.Ship.X, _w.Ship.Z); var bd = float.MaxValue;
            if (PlayedByPerson(Side.Humans)) foreach (var o in _w.Buildings) { if (o == s || o.Side != Side.Humans || o.Ruin || o.Long > 0) continue; var od = KindOf(o).Does; if (od is Purpose.Pile or Purpose.Gate or Purpose.Crate) continue; var dd = Vector2.DistanceSquared(new Vector2(o.X, o.Z), mid); if (dd < bd) { bd = dd; near = new Vector2(o.X, o.Z); } }
            s.Out = (sbyte)-WallMath.Inside(a, b, near); return;
        }
        if (s.Long > 0) return; if (d.Does == Purpose.Gate) { var host = WallUnder(s.X, s.Z, MathF.Max(0.5f, Gt.Snap), out _, out _); s.GateAt = host?.Number ?? -1; }
        GapsUnder(s);
    }

    /// <summary>Our wall line (any built share, not a ruin, not marked to come down) whose axis is within snap of x, z: the nearest; its metre there and the distance. Null: none.</summary>
    private Structure? WallUnder(float x, float z, float snap, out float t, out float off)
    {
        t = 0; off = snap; Structure? best = null; var p = new Vector2(x, z);
        foreach (var s in _w!.Buildings)
        {
            if (s.Side != Side.Humans || s.Ruin || s.Doomed || !IsWallLine(s)) continue; if (Vector2.Distance(new Vector2(s.X, s.Z), p) > s.Long / 2 + snap) continue;
            var a = LineStart(s); var dir = Along(s); var m = Math.Clamp(Vector2.Dot(p - a, dir), 0, s.Long); var d = Vector2.Distance(a + dir * m, p); if (d <= off) { off = d; t = m; best = s; }
        }
        return best;
    }

    /// <summary>The cribs of every wall of ours under building s's box (+ walls.jointClear) become a gap (a standing one comes down quietly, no breach).</summary>
    private void GapsUnder(Structure s)
    {
        if (_def is not { } bk || s.Side != Side.Humans || s.Long > 0) return; var d = KindOf(s); if (!Joint(d)) return; var clear = MathF.Max(0, Wl.JointClear) + (d.Does == Purpose.Gate ? MathF.Max(0, Gt.Gap) : 0); var all = _w!.Buildings;
        for (var bi = 0; bi < all.Count; bi++) /* v0.3.6 (contract, D01): by index; LineHealth can wreck */
        {
            var l = all[bi]; if (l.Ruin || !IsWallLine(l) || bk.Owner[l.Slot] != l.Number) continue; if (Vector2.Distance(new Vector2(l.X, l.Z), new Vector2(s.X, s.Z)) > l.Long / 2 + d.HalfWide + d.HalfDeep + 4) continue;
            var any = false; for (var p = bk.First[l.Slot]; p < bk.First[l.Slot] + bk.Count[l.Slot]; p++) if (bk.State[p] != DefenceBook.Gap && Inside(s, d, bk.X[p], bk.Z[p], clear + bk.Len[p] * 0.5f)) { if (Standing(bk, p)) StandCrib(bk, p, l, false); bk.State[p] = DefenceBook.Gap; bk.Hp[p] = 0; any = true; }
            if (any) LineHealth(bk, l);
        }
    }

    /// <summary>A building of this kind may stand across a wall as a joint (it has a box, and is not a pile or a crate).</summary>
    private static bool Joint(BattleData.BuildingData d) => d.HalfWide > 0 && !d.Does.IsLine() && d.Does is not (Purpose.Pile or Purpose.Crate or Purpose.KitCrate);

    /// <summary>x, z lies within building s's box grown by more.</summary>
    private static bool Inside(Structure s, BattleData.BuildingData d, float x, float z, float more)
    {
        float c = MathF.Cos(s.Yaw), n = MathF.Sin(s.Yaw), dx = x - s.X, dz = z - s.Z; return MathF.Abs(dx * c - dz * n) <= d.HalfWide + more && MathF.Abs(dx * n + dz * c) <= d.HalfDeep + more;
    }

    /// <summary>A crib's middle lies under a building of ours that stands or is rising (not gone): it is a gap. not: one building left out (one that just fell).</summary>
    private bool UnderBuilding(float x, float z, float half, Structure? not = null)
    {
        foreach (var s in _w!.Buildings)
        {
            if (s == not || s.Side != Side.Humans || s.Ruin || s.Long > 0) continue; var d = KindOf(s); if (!Joint(d)) continue; if (MathF.Abs(s.X - x) > d.HalfWide + d.HalfDeep + 4 || MathF.Abs(s.Z - z) > d.HalfWide + d.HalfDeep + 4) continue;
            if (Inside(s, d, x, z, MathF.Max(0, Wl.JointClear) + half + (d.Does == Purpose.Gate ? MathF.Max(0, Gt.Gap) : 0))) return true;
        }
        return false;
    }

    /// <summary>A gate (or a building that may stand on a wall) put down at o: onto our wall nearest the point within gate.snap, its middle on the axis, across it, facing out; at least
    /// its half width from both ends of the line and gate.apart from another gate on it; then the usual tests for price, lock and room (its ground is the wall's). Off a wall: "Put it on
    /// a wall" (a gate), or the usual tests (a tower, onWall 1, may stand alone).</summary>
    private BuildGuess CanGate(in Told o, int ignore)
    {
        var d = _d.Buildings[o.What]; var pay = CanPay(d.Whose, d.Cost); var host = WallUnder(o.X, o.Z, MathF.Max(0.5f, Gt.Snap), out var t, out _);
        if (host is null) return d.OnWall >= 2 ? new BuildGuess(false, PutOnWall, -1, d.Seconds, pay) : CanBuild(o, ignore, false, true);
        if (d.OnWall >= 2 && (t < d.HalfWide || t > host.Long - d.HalfWide)) return new BuildGuess(false, NotAtWallEnd, -1, d.Seconds, pay, Blocker: host.Number); // a tower (onWall 1) may stand at a wall's end: a corner
        var at = LinePoint(host, t, 0);
        if (d.Does == Purpose.Gate) foreach (var g in _w!.Buildings) if (!g.Ruin && g.Number != ignore && g.GateAt == host.Number && KindOf(g).Does == Purpose.Gate && Vector2.Distance(new Vector2(g.X, g.Z), at) < MathF.Max(d.HalfWide * 2, Gt.Apart)) return new BuildGuess(false, GatesApart, -1, d.Seconds, pay, Blocker: g.Number);
        var yaw = host.Yaw + host.Out * MathF.PI / 2; var snapped = o with { X = at.X, Z = at.Y, ToX = at.X + MathF.Sin(yaw) * 10, ToZ = at.Y + MathF.Cos(yaw) * 10 };
        return CanBuild(snapped, ignore, true, true) with { Snapped = true, SnapX = at.X, SnapZ = at.Y, SnapYaw = yaw }; // where the host puts it (the window's ghost may stand there)
    }
    private const string SealedWords = "Sealed"; // its label while resin holds it shut (Engineers clean it)
    private const string PutOnWall = "Put it on a wall", NotAtWallEnd = "Too near the wall's end", GatesApart = "Too near another gate";

    /// <summary>GiveWar's Build for a kind that stands on a wall: the order as the host takes it, snapped onto the wall (the window's ghost snaps the same way with WallMath). False: as told.</summary>
    private bool OnWallOrder(in Told o, out Told snapped)
    {
        snapped = o; if ((uint)o.What >= (uint)_d.Buildings.Length || o.Force) return false; var d = _d.Buildings[o.What]; if (d.OnWall <= 0 || d.Whose != Side.Humans) return false;
        var host = WallUnder(o.X, o.Z, MathF.Max(0.5f, Gt.Snap), out var t, out _); if (host is null) return false; var at = LinePoint(host, t, 0); var yaw = host.Yaw + host.Out * MathF.PI / 2;
        snapped = o with { X = at.X, Z = at.Y, ToX = at.X + MathF.Sin(yaw) * 10, ToZ = at.Y + MathF.Cos(yaw) * 10 }; return true;
    }

    // ---- The book's cribs and ridge pieces

    /// <summary>A crib stands (on) or no longer does: its Footing block, and the way maps told (merged). Laid only where no body stands in its box: false, it waits.</summary>
    private bool StandCrib(DefenceBook bk, int p, Structure s, bool on)
    {
        var w = Wl; var half = MathF.Max(0.2f, w.Half); var len = bk.Len[p] * 0.5f;
        var clear = MathF.Max(0, w.Clear); if (on && AnyBodyIn(bk.X[p], bk.Z[p], bk.DX[p], bk.DZ[p], len + clear, half + clear)) return false; // only a body in the crib's own box (walls.clear): a man on the step (walls.stepAt) never stops it
        var key = WarState.Most + s.Slot * 128 + Math.Clamp(p - bk.First[s.Slot], 0, 127); var block = new Block("wall", bk.X[p], bk.Z[p], MathF.Atan2(bk.DX[p], bk.DZ[p]), half, len, MathF.Max(0.5f, w.Height));
        _g.Stand(block, on, key, s.Slot); WayChanged(bk, bk.X[p], bk.Z[p]); return true;
    }

    /// <summary>Somebody (any side, not in the air) stands within along metres along the way (ux, uz) and across metres across it of x, z, by his edge. Any thread: reads the table.</summary>
    private bool AnyBodyIn(float x, float z, float ux, float uz, float along, float across)
    {
        var half = _g.Half; var r = MathF.Sqrt(along * along + across * across) + 2; int x0 = HashAxis(x - r, half), x1 = HashAxis(x + r, half), z0 = HashAxis(z - r, half), z1 = HashAxis(z + r, half);
        for (var cz = z0; cz <= z1; cz++)
            for (var cx = x0; cx <= x1;)
            {
                var from = Along(cz, ref cx, x1, out var to);
                for (var e = from; e < to; e++) { ref var n = ref _hashAt[e]; if (n.Up) continue; float dx = n.X - x, dz = n.Z - z; if (MathF.Abs(dx * ux + dz * uz) - n.R < along && MathF.Abs(dx * uz - dz * ux) - n.R < across) return true; }
            }
        return false;
    }

    /// <summary>FormPieces: piece p of line s is laid now. A crib under a building of ours is a gap; one with a body in its box waits; a Ridge piece raises its bank. False: not yet.</summary>
    private bool LayWallPiece(DefenceBook bk, int p, Structure s)
    {
        if (bk.Kind[p] == DefenceBook.WallKind)
        {
            if (UnderBuilding(bk.X[p], bk.Z[p], bk.Len[p] * 0.5f)) { bk.State[p] = DefenceBook.Gap; bk.Hp[p] = 0; return false; }
            return StandCrib(bk, p, s, true);
        }
        if (bk.Kind[p] == DefenceBook.RidgeKind) RaiseRidge(bk.X[p], bk.Z[p]);
        return true;
    }

    /// <summary>A Ridge piece's bank rises (or rises again when mended).</summary>
    private void RaiseRidge(float x, float z)
    {
        var r = Rd; GroundMound(x, z, MathF.Max(0.5f, r.Radius), MathF.Max(0.2f, r.Height), Side.Bugs); _h.Add(new Happening(HappeningKind.Ground, 0, -1, -1, (ushort)GroundShape.Mound, x, z, r.Height, default, r.Radius)); _w!.CoverVersion++;
    }

    /// <summary>A piece has fallen (HurtPiece, WallFell). A crib's block goes (a breach, its earth spilt outward); a Ridge piece unburnt goes back to turf, burnt stays a low charred hump.</summary>
    private void WallPieceDown(DefenceBook bk, int p, Structure s, bool quiet = false)
    {
        if (bk.Kind[p] == DefenceBook.WallKind) { StandCrib(bk, p, s, false); if (!quiet) { var o = WallOut(s); var sp = MathF.Max(0, Wl.Spill); _h.Add(new Happening(HappeningKind.Ground, 0, -1, -1, (ushort)GroundShape.Fill, bk.X[p] + o.X * sp, bk.Z[p] + o.Y * sp, 0, default, MathF.Max(0.3f, sp))); } _w!.CoverVersion++; return; }
        if (bk.Kind[p] != DefenceBook.RidgeKind) return; var r = MathF.Max(0.5f, Rd.Radius); float x = bk.X[p], z = bk.Z[p];
        if (bk.State[p] == DefenceBook.Charred)
        {
            GroundFill(x, z, r, Side.Bugs); GroundMound(x, z, r * Math.Clamp(Rd.CharredR, 0.1f, 1), MathF.Max(0.1f, Rd.Height * Math.Clamp(Rd.CharredH, 0, 1)), Side.Bugs); if (_field.Land is { } land) GroundScorch(land, x, z, r, Side.Nobody);
            _h.Add(new Happening(HappeningKind.Ground, 0, -1, -1, (ushort)GroundShape.Fill, x, z, 0, default, r));
        }
        else { GroundFill(x, z, r, Side.Bugs, turf: true); _h.Add(new Happening(HappeningKind.Ground, 0, -1, -1, (ushort)GroundShape.Fill, x, z, 0, new Vector3(0, 1, 0), r)); } // the ground given back
        _w!.CoverVersion++;
    }

    /// <summary>A building's hurt at x, z goes to its line's standing piece nearest there, when it is a wall or a Ridge (HurtWall's first line). Bugs' teeth count walls.teeth of the bite
    /// against the crib's armour, Biters walls.bite times; rounds and charges as at any building. True: it was such a line.</summary>
    private bool WallPieceHurt(Structure s, float damage, float x, float z, float pen, int from)
    {
        if (_def is not { } bk || s.Long <= 0) return false; var d = KindOf(s); if (d.Does is not (Purpose.Wall or Purpose.Ridge)) return false; if (bk.Owner[s.Slot] != s.Number || bk.Count[s.Slot] == 0) return true;
        var best = -1; var bd = float.MaxValue; for (var p = bk.First[s.Slot]; p < bk.First[s.Slot] + bk.Count[s.Slot]; p++) { if (!Standing(bk, p)) continue; var e = (bk.X[p] - x) * (bk.X[p] - x) + (bk.Z[p] - z) * (bk.Z[p] - z); if (e < bd) { bd = e; best = p; } }
        if (best < 0) return true; var bug = (uint)from < (uint)_b.Length && _b[from].Side == Side.Bugs; var plated = bk.Kind[best] == DefenceBook.WallKind && bk.Plated[best]; var armour = plated ? PlatedArmour(d) : d.Armour; var hurt = damage * Math.Clamp(0.55f + (pen - armour) * 0.25f, 0.02f, 1); // v0.3.5 (v035-siege, C14): a plated crib's armour is the plated row's
        if (bug && pen < Sure) hurt *= MathF.Max(0, plated ? Wl.PlateTeeth : Wl.Teeth) * (_b[from].Role == Role.Biter ? MathF.Max(0, Wl.Bite) : 1); // v0.3.5 (v035-siege, C14): walls.plateTeeth of a bite against a plated crib
        HurtPiece(bk, best, hurt, ByWall, from); return true;
    }

    /// <summary>A Biter at a gate counts gate.bite times (HurtWall).</summary>
    private float GateBite(Structure s, int from) => KindOf(s).Does == Purpose.Gate && (uint)from < (uint)_b.Length && _b[from].Side == Side.Bugs && _b[from].Role == Role.Biter ? MathF.Max(0, Gt.Bite) : 1;

    /// <summary>The cribs standing on line s, in metres (for the Hill bug's choice).</summary>
    private float WallStandingMetres(Structure s) { if (_def is not { } bk || bk.Owner[s.Slot] != s.Number) return 0; var m = 0f; for (var p = bk.First[s.Slot]; p < bk.First[s.Slot] + bk.Count[s.Slot]; p++) if (Standing(bk, p)) m += bk.Len[p]; return m; }
    /// <summary>A crib still stands on line s from 2 m behind metre at onward, the way dir (the Hill bug turns at the end instead of walking back and forth).</summary>
    private bool WallBeyond(Structure s, float at, int dir) { if (_def is not { } bk || bk.Owner[s.Slot] != s.Number) return false; for (var p = bk.First[s.Slot]; p < bk.First[s.Slot] + bk.Count[s.Slot]; p++) if (Standing(bk, p) && (dir > 0 ? bk.At[p] > at - 2 : bk.At[p] < at + 2)) return true; return false; }

    /// <summary>A standing crib lies between a and b (the bug's blow and the man it wants): which wall (its place). Any thread: reads the ground.</summary>
    private bool CribBetween(float ax, float az, float bx, float bz, out int slot)
    {
        slot = -1; if (_w is null) return false;
        for (var k = 1; k <= 3; k++) { float t = k / 4f, x = ax + (bx - ax) * t, z = az + (bz - az) * t; if (MathF.Abs(x) >= _g.Half - 1 || MathF.Abs(z) >= _g.Half - 1) continue; var o = _g.OwnerAt(x, z); if (o == 0 || (uint)(o - 1) >= (uint)_w.Buildings.Count) continue; var s = _w.Buildings[o - 1]; if (s.Long > 0 && KindOf(s).Does == Purpose.Wall) { slot = o - 1; return true; } }
        return false;
    }

    /// <summary>A bug held off by a crib from the man it wants: it cuts at the crib (as Gnaws; a Biter's cut is its work). Any thread: itself and a deed. True: that was its tick.</summary>
    private bool GnawCrib(int i, ref Body b, BattleData.KindData k, int slot, float x, float z, FxList fx)
    {
        Move(i, ref b, 0, 0, false); b.Yaw = b.AimYaw = Turn(b.Yaw, MathF.Atan2(x - b.X, z - b.Z), k.Turn * Dt); var act = b.Role == Role.Biter ? Act.Work : Act.Strike; if (b.Cool > 0) { if (b.Act != act || b.ActTime > 0.8f) Do(ref b, b.Role == Role.Biter ? Act.Work : Act.Idle); return true; }
        b.Cool = k.Pause * b.Dice.Range(0.8f, 1.3f); b.Act = act; b.ActTime = 0; ref var f = ref fx.Add(FxKind.Wall, i); f.P = slot; f.Q = k.Strike; f.Y = k.Front + 4; f.X = x; f.Z = z; f.At = 0.4f; return true;
    }

    // ---- The ditch

    /// <summary>LayPiece: a piece of wall from metre t0 to t1 goes in: its bare ditch outside (unless that stretch was filled), its fire step inside (a heap every metre, so it is even).</summary>
    private void LayWall(Structure s, float t0, float t1)
    {
        if (s.Improves >= 0) { PlateStretch(s, t0, t1); return; } // v0.3.5 (v035-siege, C14): a plating outline digs no ditch and heaps no step: it plates its wall's cribs there (BattleSim.War.Plating.cs)
        float lo = MathF.Min(t0, t1), hi = MathF.Max(t0, t1); var w = Wl; if (hi - lo < 0.01f) return;
        if ((s.Ditch >> StretchOfMetre(s, (lo + hi) / 2) & 1) == 0) DigDitch(s, lo, hi);
        var r = MathF.Max(0.5f, w.StepWide); var h = MathF.Max(0.1f, w.Step) / 1.6f; var any = false; // heaps a metre apart overlap: 1/1.6 of the step each sums to about the step's height (the shape of the heaps, not a game number)
        for (var m = MathF.Floor(lo) + 0.5f; m < hi; m += 1) { if (m < lo || InGateway(s, m)) continue; var at = WallStep(s, m); GroundMound(at.X, at.Y, r, h, Side.Humans); any = true; } // no step across a gateway: the leaves swing there
        if (any) { var mid = WallStep(s, (lo + hi) / 2); _h.Add(new Happening(HappeningKind.Ground, 0, -1, -1, (ushort)GroundShape.Mound, mid.X, mid.Y, w.Step, default, r)); }
    }

    /// <summary>Wall s's bare ditch dug from metre lo to hi, in runs that leave out every gateway (its causeway is never cut again).</summary>
    private void DigDitch(Structure s, float lo, float hi)
    {
        var from = -1f;
        for (var m = lo; ; m += 0.5f)
        {
            var end = m >= hi; var at = MathF.Min(m, hi); var open = !end && !InGateway(s, at);
            if (open && from < 0) from = at;
            if ((!open || end) && from >= 0) { if (at - from > 0.05f) { var p = WallDitch(s, from); var q = WallDitch(s, at); GroundTrench(p.X, p.Y, q.X, q.Y, Side.Humans, bare: true); _h.Add(new Happening(HappeningKind.Ground, 0, -1, -1, (ushort)GroundShape.Trench, p.X, p.Y, 0, new Vector3(q.X - p.X, 0, q.Y - p.Y), 0.6f)); _w!.CoverVersion++; } from = -1; }
            if (end) break;
        }
    }

    /// <summary>Stretch st of wall s's ditch is filled (Shield bugs; ground false: a Hill bug's blade has filled it already): the earth put back along it, its Ditch bit set. The cribs stand.</summary>
    private void FillDitch(Structure s, int st, bool turf, bool ground = true)
    {
        if (st < 0 || st >= 64 || !LaidSpan(s, st, out var lo, out var hi)) return; s.Ditch |= 1UL << st; s.Version++; _w!.CoverVersion++;
        var fr = MathF.Max(0.5f, Wl.Fill); if (ground) for (var t = lo; t <= hi + 0.01f; t += 2) { var p = WallDitch(s, MathF.Min(t, hi)); GroundFill(p.X, p.Y, fr, s.Side, turf); _h.Add(new Happening(HappeningKind.Ground, 0, -1, -1, (ushort)GroundShape.Fill, p.X, p.Y, 0, turf ? new Vector3(0, 1, 0) : default, fr)); }
        var mid = WallDitch(s, (lo + hi) / 2); _w.Ways.Changed(mid.X, mid.Y, (hi - lo) / 2 + 4);
    }

    /// <summary>Wall s wants Engineers beyond its health: a breach (however long the wall), a filled ditch stretch to dig again. A gate: resin to clean off.</summary>
    private bool WallWants(Structure s) => s.Built >= 1 && (IsWallLine(s) && (s.Ditch != 0 || Breached(s)) || s.Sealed);

    /// <summary>MendBy, first: Engineers on a sealed gate clean it (gate.clean team-seconds); on a wall with a filled ditch, dig one stretch again (walls.redig team-seconds a stretch;
    /// Clean counts it). True: the team's work went there.</summary>
    private bool WallMend(Structure s, float team)
    {
        if (s.Sealed) { s.Clean += team; if (s.Clean >= MathF.Max(0.5f, Gt.Clean)) { s.Sealed = false; s.Clean = 0; if (ReferenceEquals(s.Why, SealedWords)) s.Why = ""; s.Version++; } return true; }
        if (!IsWallLine(s) || s.Ditch == 0 || s.Built < 1 || Breached(s)) return false; s.Clean += team; if (s.Clean < MathF.Max(0.5f, Wl.Redig)) return true; s.Clean = 0; // a breach is mended first (MendPieces)
        var st = BitOperations.TrailingZeroCount(s.Ditch); s.Ditch &= ~(1UL << st); s.Version++;
        if (LaidSpan(s, st, out var lo, out var hi)) DigDitch(s, lo, hi); // never through a gate's causeway
        return true;
    }

    // ---- Gates

    [Save.Made("found again twice a second")] private readonly int[] _gateSlots = new int[64]; [Save.Made("found again twice a second")] private int _gateN;
    [Save.Made("decided again twice a second")] private byte[] _gateWant = []; [Save.Made("decided again; a load lets a gate change at once")] private int[] _gateAt = [];

    /// <summary>Twice a second: what each gate of ours wants. Shut when a bug stands within gate.shut (our men outside or not) or resin seals it; open when one of ours within gate.open
    /// heads for it or stands held there; else shut. A change waits gate.hold seconds after the last.</summary>
    private void StepGates()
    {
        var w = _w!; if (_gateWant.Length < WarState.Most) { _gateWant = new byte[WarState.Most]; _gateAt = new int[WarState.Most]; Array.Fill(_gateAt, -100000); for (var k = 0; k < w.Buildings.Count; k++) _gateWant[k] = w.Buildings[k].Open >= 0.5f ? (byte)1 : (byte)0; } _gateN = 0; var g = Gt;
        foreach (var s in w.Buildings)
        {
            if (s.Side != Side.Humans || !s.Stands || KindOf(s).Does != Purpose.Gate) continue; if (_gateN < _gateSlots.Length) _gateSlots[_gateN++] = s.Slot; var k = s.Slot;
            var want = s.Sealed || Closest(s.X, s.Z, MathF.Max(0, g.Shut), Side.Bugs, false) >= 0 ? (byte)0 : OursAtGate(s, MathF.Max(0, g.Open)) ? (byte)1 : (byte)0;
            if (want != _gateWant[k] && (_tick - _gateAt[k]) * Dt >= MathF.Max(0, g.Hold)) { _gateWant[k] = want; _gateAt[k] = _tick; }
        }
    }

    /// <summary>One of ours (a man on his feet or a vehicle) within reach of gate s heads for it, or stands held there (Held over half a second). Reads the table.</summary>
    private bool OursAtGate(Structure s, float reach)
    {
        var fast = MathF.Max(0, Gt.FastReach); var held = MathF.Max(0, Gt.Held); var heading = Math.Clamp(Gt.Heading, -1, 1); var far = reach + fast; var swing = MathF.Max(0.1f, Gt.Swing); var half = _g.Half; int x0 = HashAxis(s.X - far, half), x1 = HashAxis(s.X + far, half), z0 = HashAxis(s.Z - far, half), z1 = HashAxis(s.Z + far, half);
        for (var cz = z0; cz <= z1; cz++)
            for (var cx = x0; cx <= x1;)
            {
                var from = Along(cz, ref cx, x1, out var to);
                for (var e = from; e < to; e++)
                {
                    ref var n = ref _hashAt[e]; if (n.Side != Side.Humans || n.Down || n.Up) continue; float dx = s.X - n.X, dz = s.Z - n.Z, d2 = dx * dx + dz * dz; if (d2 > far * far) continue;
                    var v2 = n.VX * n.VX + n.VZ * n.VZ; var near = reach + MathF.Min(fast, MathF.Sqrt(v2) * swing); if (d2 > near * near) continue; // a fast truck is met further out: the leaves are open when it gets there
                    if (_b[n.I].Held > held) return true; if (v2 > 0.25f && dx * n.VX + dz * n.VZ > heading * MathF.Sqrt(v2 * d2)) return true;
                }
            }
        return false;
    }

    /// <summary>Every tick: the gates' leaves swing towards what they want (gate.swing seconds end to end), never shutting on a body in the span; the leaves stop bodies while more shut
    /// than open (the Door block stands under half open).</summary>
    private void SwingGates()
    {
        if (_gateWant.Length == 0) return; var w = _w!; var g = Gt; var step = Dt / MathF.Max(0.1f, g.Swing);
        for (var j = 0; j < _gateN; j++)
        {
            var k = _gateSlots[j]; if ((uint)k >= (uint)w.Buildings.Count) continue; var s = w.Buildings[k]; if (!s.Stands || KindOf(s).Does != Purpose.Gate) continue; var want = (float)_gateWant[k]; if (s.Open == want) continue;
            var was = s.Open; var d = KindOf(s);
            if (want > s.Open) s.Open = MathF.Min(want, s.Open + step);
            else { if (AnyBodyIn(s.X, s.Z, MathF.Cos(s.Yaw), -MathF.Sin(s.Yaw), d.HalfWide + MathF.Max(0, g.Gap), d.HalfDeep + MathF.Max(0, g.Gap))) continue; s.Open = MathF.Max(want, s.Open - step); } // somebody in the gap: it waits
            if (was < 0.5f != s.Open < 0.5f) { _g.Stand(GateBlock(s, d), s.Open < 0.5f, s.Slot); w.CoverVersion++; }
            if (s.Open != was && (s.Open == want || (int)(s.Open * LeafSteps) != (int)(was * LeafSteps))) s.Version++; // the far PC hears of the leaves in tenths and at rest (NetHost sends a place again when its Version changes)
        }
    }

    private const int LeafSteps = 10;
    private static Block GateBlock(Structure s, BattleData.BuildingData d) => new(d.Name, s.X, s.Z, s.Yaw, d.HalfWide, d.HalfDeep, d.Height) { Door = true };

    /// <summary>Finish: a gate's ditch under its span is filled, a causeway (pressed earth, not turf), so our trucks get out; it stands shut. Any building of ours finished across a wall
    /// (a tower) makes the cribs under it a gap.</summary>
    partial void GateFinished(Structure s)
    {
        if (s.Side != Side.Humans || s.Long > 0) return; var d = KindOf(s); GapsUnder(s); if (d.Does != Purpose.Gate) return; s.Open = 0; if (_gateWant.Length > s.Slot) _gateWant[s.Slot] = 0;
        if (Find(s.GateAt) is { } host && IsWallLine(host))
        {
            var t = Metre(host, s.X, s.Z); var cr = MathF.Max(0.5f, Gt.Causeway); var sr = MathF.Max(0.5f, Wl.StepWide);
            for (var m = t - d.HalfWide; m <= t + d.HalfWide + 0.01f; m += 2)
            {
                var at = Math.Clamp(m, 0, host.Long); var p = WallDitch(host, at); GroundFill(p.X, p.Y, cr, Side.Humans); _h.Add(new Happening(HappeningKind.Ground, 0, -1, -1, (ushort)GroundShape.Fill, p.X, p.Y, 0, default, cr));
                var q = WallStep(host, at); GroundFill(q.X, q.Y, sr, Side.Humans); _h.Add(new Happening(HappeningKind.Ground, 0, -1, -1, (ushort)GroundShape.Fill, q.X, q.Y, 0, default, sr)); // the step levelled where the leaves swing
            }
            _w!.Ways.Changed(s.X, s.Z, d.HalfWide + 6); _w.CoverVersion++;
        }
    }

    /// <summary>The resin of a Glue bug's throw lands at x, z (ResinBurst): a gate of ours within the splash is sealed shut.</summary>
    private void SealGates(float x, float z)
    {
        var r = MathF.Max(1, _d.Spray.Splash * MathF.Max(0, Gt.Seal));
        foreach (var s in _w!.Buildings) { if (!s.Stands || s.Side != Side.Humans || KindOf(s).Does != Purpose.Gate) continue; var d = KindOf(s); if (MathF.Abs(s.X - x) > d.HalfWide + r || MathF.Abs(s.Z - z) > d.HalfWide + r || !Inside(s, d, x, z, r)) continue; if (!s.Sealed) { s.Sealed = true; s.Clean = 0; s.Why = SealedWords; s.Version++; } }
    }

    /// <summary>A Glue bug of an attack, day or night: a gate of ours within its throw gets its resin. True: thrown. Any thread: itself and a deed.</summary>
    private bool ResinAtGate(int i, ref Body b, FxList fx)
    {
        var sp = _d.Spray; var sees = MathF.Min(BugSight(b), sp.Reach); var best = -1; var bd = sees * sees; var all = _w!.Buildings;
        for (var j = 0; j < _gateN; j++) { var k = _gateSlots[j]; if ((uint)k >= (uint)all.Count) continue; var s = all[k]; if (!s.Stands || s.Sealed || KindOf(s).Does != Purpose.Gate) continue; float dx = s.X - b.X, dz = s.Z - b.Z, d = dx * dx + dz * dz; if (d < bd && d > sp.Least * sp.Least) { bd = d; best = k; } }
        if (best < 0) return false; var g = all[best]; b.Cool = sp.Pause * b.Dice.Range(0.8f, 1.4f); b.Yaw = b.AimYaw = MathF.Atan2(g.X - b.X, g.Z - b.Z); b.Act = Act.Fire; b.ActTime = 0; Move(i, ref b, 0, 0, false);
        ref var f = ref fx.Add(FxKind.Throw, i); f.W = Resin; f.X = g.X + Bell(ref b.Dice) * 1.2f; f.Z = g.Z + Bell(ref b.Dice) * 1.2f; f.P = MathF.Max(0.2f, sp.Fly); f.Q = 0; f.At = 0.3f; return true;
    }

    // ---- Falls and taking back

    /// <summary>Wreck's end: a wall's standing cribs come down (their blocks go); a Ridge's standing pieces go back to turf (taken back or fallen); a gate's (or a tower's) gap in its wall
    /// is cut, so mending closes the wall.</summary>
    partial void WallFell(Structure s, bool stood, bool quiet)
    {
        if (_def is not { } bk) return; var d = KindOf(s);
        if (s.Long > 0 && d.Does is Purpose.Wall or Purpose.Ridge)
        {
            if (bk.Owner[s.Slot] != s.Number) return; for (var p = bk.First[s.Slot]; p < bk.First[s.Slot] + bk.Count[s.Slot]; p++) { if (!Standing(bk, p)) continue; bk.State[p] = DefenceBook.Cut; bk.Hp[p] = 0; WallPieceDown(bk, p, s, quiet); }
            return;
        }
        if (s.Side != Side.Humans || s.Long > 0 || !Joint(d)) return; if (d.Does == Purpose.Gate) { if (_gateWant.Length > s.Slot) _gateWant[s.Slot] = 0; s.Open = 0; s.Sealed = false; if (ReferenceEquals(s.Why, SealedWords)) s.Why = ""; } GapsCut(s);
    }

    /// <summary>The gap a fallen building of ours left in a wall is cut: mending stands the cribs again (unless another building still stands across them).</summary>
    private void GapsCut(Structure s)
    {
        if (_def is not { } bk) return; var d = KindOf(s); var clear = MathF.Max(0, Wl.JointClear) + (d.Does == Purpose.Gate ? MathF.Max(0, Gt.Gap) : 0); var all = _w!.Buildings;
        for (var bi = 0; bi < all.Count; bi++) /* v0.3.6 (contract, D01): by index; LineHealth can wreck */
        {
            var l = all[bi]; if (l.Ruin || !IsWallLine(l) || bk.Owner[l.Slot] != l.Number) continue; if (Vector2.Distance(new Vector2(l.X, l.Z), new Vector2(s.X, s.Z)) > l.Long / 2 + d.HalfWide + d.HalfDeep + 4) continue; var any = false;
            for (var p = bk.First[l.Slot]; p < bk.First[l.Slot] + bk.Count[l.Slot]; p++) if (bk.State[p] == DefenceBook.Gap && Inside(s, d, bk.X[p], bk.Z[p], clear + bk.Len[p] * 0.5f) && !UnderBuilding(bk.X[p], bk.Z[p], bk.Len[p] * 0.5f, s)) { bk.State[p] = DefenceBook.Cut; bk.Hp[p] = 0; any = true; }
            if (any) LineHealth(bk, l);
        }
    }

    /// <summary>BugRemove, before the Wreck: a Ridge taken back is laid back as turf by WallFell (quietly). It cost nothing, so nothing is paid back.</summary>
    partial void BugTakenBack(Structure s) { }

    // ---- The Ridge for the bug player

    /// <summary>A Ridge drawn by the bug player: the line's own tests (length, ground), then each end inside a circle of the Hive's or near a nest carrying a Psybug (bugPlayer.growReach).</summary>
    private BuildGuess CanRidge(in Told o)
    {
        var g = CanBuild(o, -1, false, true); if (!g.Can) return g;
        if (!RidgeReach(o.X, o.Z) || !RidgeReach(o.ToX, o.ToZ)) return g with { Can = false, Why = WhyWords("reach") };
        return g;
    }
    private bool RidgeReach(float x, float z) => InNestRange(x, z) || PsybugNear(x, z, MathF.Max(0, Bp.GrowReach));

    /// <summary>BugGive's Build for a Ridge: placed as an outline its Builder bugs grow from its start. Nothing is paid (Masons' time). True: it was a Ridge.</summary>
    private bool RidgeBuild(in Told o)
    {
        if (!IsRidgeKind(o.What)) return false; var g = CanRidge(o); if (!g.Can) { _bugWhy = g.Why == WhyWords("reach") ? "reach" : "place"; return true; }
        var s = PlaceRidge(o.X, o.Z, o.ToX, o.ToZ); if (s is null) { _bugWhy = "place"; return true; } Think("The person grows a ridge", s.X, s.Z); return true;
    }
    private bool IsRidgeKind(int kind) => kind >= 0 && kind == RidgeRow;

    /// <summary>A Ridge line from a to b, an outline (built 0). Null: no room.</summary>
    private Structure? PlaceRidge(float ax, float az, float bx, float bz)
    {
        var k = RidgeRow; if (k < 0 || !Room()) return null; var len = Math.Clamp(MathF.Sqrt((bx - ax) * (bx - ax) + (bz - az) * (bz - az)), 2, MathF.Max(2, _d.Builders.Longest));
        var s = Place(k, (ax + bx) / 2, (az + bz) / 2, MathF.Atan2(bx - ax, bz - az), 0); if (s is null) return null; s.Long = len; s.Laid = 0; s.Why = ""; return s;
    }

    // ---- The Ridge's growing (HiveOpen.cs asks these)

    /// <summary>Where Builder bugs work on bug work s: a Ridge at its growing front (ridge.front aside, the bug's own side), anything else its middle.</summary>
    private Vector2 GrowSpot(Structure s, float bx, float bz)
    {
        if (!IsRidgeLine(s)) return new Vector2(s.X, s.Z); var t = Math.Clamp(s.Laid + 1, 0, s.Long); var a = LinePoint(s, t, 0); var dir = Along(s); var aside = MathF.Max(0, Rd.Front); var side = Vector2.Dot(new Vector2(bx, bz) - a, new Vector2(dir.Y, -dir.X)) >= 0 ? aside : -aside; return LinePoint(s, t, side);
    }
    /// <summary>How many seconds bug work s takes to grow: a Ridge its row's seconds a metre.</summary>
    private float GrowSeconds(Structure s) => MathF.Max(0.1f, KindOf(s).Seconds) * (IsRidgeLine(s) ? MathF.Max(1, s.Long) : 1);
    /// <summary>A Ridge grows from its start: laid as far as it is grown.</summary>
    private void RidgeGrown(Structure s) { if (IsRidgeLine(s)) s.Laid = MathF.Min(s.Long, s.Built * s.Long); }
    /// <summary>A builder at its work stands near enough to count: within ridge.frontReach of a Ridge's front, else the work's box.</summary>
    private bool AtGrowth(Structure s, float bx, float bz, float reach)
    {
        if (!IsRidgeLine(s)) { var d = KindOf(s); var r = MathF.Max(d.HalfWide, d.HalfDeep) + reach; return (bx - s.X) * (bx - s.X) + (bz - s.Z) * (bz - s.Z) <= r * r || Edge(s, bx, bz, out _) <= reach; /* v0.3.9 (v039-small): or at its wall, so one held at a corner of a begun work still builds */ }
        var f = LinePoint(s, Math.Clamp(s.Laid + 1, 0, s.Long), 0); var rr = MathF.Max(0.5f, Rd.FrontReach) + reach; return (bx - f.X) * (bx - f.X) + (bz - f.Y) * (bz - f.Y) <= rr * rr;
    }

    // ---- Where bodies stand

    /// <summary>A standing Ridge piece's band holds x, z (ridge.half either side of its axis). Any thread: reads the book.</summary>
    private bool RidgeAt(float x, float z) => _def is { Ready: true, N: > 0 } bk && PieceAt(bk, x, z, DefenceBook.RidgeKind) >= 0;

    /// <summary>For a vehicle's way (DriveWay): squares under a standing Ridge's band are shut to our wheels (1), as ShutWide shuts what stands. Any thread that owns the squares.</summary>
    private void ShutRidges(float x0, float z0, int side, float cell, byte[] squares, float clear)
    {
        if (_def is not { Ready: true, N: > 0 } bk || !LineBlocks(Purpose.Ridge, Side.Humans, true)) return; Span<short> found = stackalloc short[32]; Span<short> done = stackalloc short[128]; var nd = 0; var c = DefenceBook.Cell; var half = MathF.Max(0.1f, Rd.Half) + clear; var far = side * cell;
        for (var gz = z0; gz <= z0 + far + c; gz += c) for (var gx = x0; gx <= x0 + far + c; gx += c)
        {
            var n = bk.PiecesAt(bk.Key(MathF.Min(gx, x0 + far), MathF.Min(gz, z0 + far)), found);
            for (var j = 0; j < n; j++)
            {
                var p = found[j]; if (bk.Kind[p] != DefenceBook.RidgeKind || !Standing(bk, p) || done[..nd].Contains(p)) continue; if (nd < done.Length) done[nd++] = p; var r = bk.Len[p] * 0.5f + half;
                int ax = Math.Max(0, (int)((bk.X[p] - r - x0) / cell)), bx = Math.Min(side - 1, (int)((bk.X[p] + r - x0) / cell)), az = Math.Max(0, (int)((bk.Z[p] - r - z0) / cell)), bz = Math.Min(side - 1, (int)((bk.Z[p] + r - z0) / cell));
                for (var z = az; z <= bz; z++) for (var x = ax; x <= bx; x++) { float dx = x0 + (x + 0.5f) * cell - bk.X[p], dz = z0 + (z + 0.5f) * cell - bk.Z[p]; if (MathF.Abs(dx * bk.DX[p] + dz * bk.DZ[p]) <= bk.Len[p] * 0.5f + clear && MathF.Abs(dx * bk.DZ[p] - dz * bk.DX[p]) <= half) squares[z * side + x] = 1; }
            }
        }
    }

    // ---- The Hive's side

    /// <summary>A wall the Hive knows (its Mind, never the truth) crosses the way from where an attack gathers to its aim (its middle within half its length and 10 m of that way).</summary>
    private bool KnownWallAcross(float ax, float az, float bx, float bz)
    {
        var a = new Vector2(ax, az); var b = new Vector2(bx, bz);
        foreach (var k in _hive.Mind.Buildings) { if (k.Gone || (uint)k.Kind >= (uint)_d.Buildings.Length || _d.Buildings[k.Kind].Does != Purpose.Wall) continue; var s = Find(k.Number); if (HillGap(new Vector2(k.X, k.Z), a, b) < (s?.Long ?? 0) / 2 + 10) return true; }
        return false;
    }

    /// <summary>The computer Hive: a standing place threatened within hive.json ridges.after seconds, with no Ridge of its own within ridges.near, grows ridges.pieces lines of ridges.piece
    /// metres on an arc ridges.out from it, across the way the threat came from (what it knows). Asked by Mend and every five seconds (StepRidges).</summary>
    partial void HiveRidges(HivePlace p, int k)
    {
        if (PersonBugs || RidgeRow < 0 || !_d.Buildings[RidgeRow].CanBuild || p.State != HivePlace.Standing || (_tick - p.ThreatAt) * Dt > MathF.Max(0, Hrd.After)) return; var rings = Math.Clamp(Hrd.Rings, 1, 8); var more = MathF.Max(0, Hrd.OutMore); var len = MathF.Max(4, Hrd.Piece);
        // v0.3.5 (v035-bugs, C09): the ridges may stand on an arc further out (rings, outMore), so "one set a place" must look that far too, or an outer set would be grown again every 5 s.
        var near = MathF.Max(MathF.Max(1, Hrd.Near), MathF.Max(10, Hrd.Out) + (rings - 1) * more + len);
        foreach (var s in _w!.Buildings) if (s.Side == Side.Bugs && !s.Ruin && IsRidgeLine(s) && (s.X - p.X) * (s.X - p.X) + (s.Z - p.Z) * (s.Z - p.Z) < near * near) return;
        float dx = p.ThreatX - p.X, dz = p.ThreatZ - p.Z, l = MathF.Sqrt(dx * dx + dz * dz); if (l < 1) return; var face = MathF.Atan2(dx, dz); var many = Math.Clamp(Hrd.Pieces, 1, 8); var made = 0;
        // v0.3.5 (v035-bugs, C09): a crowded place has no room on the first arc: the next arc out is tried (ridges.rings arcs, each ridges.outMore m further), the first that takes any piece wins.
        for (var ring = 0; ring < rings && made == 0; ring++)
        {
            var r = MathF.Max(10, Hrd.Out) + ring * more; var step = (len + 4) / r;
            for (var j = 0; j < many; j++)
            {
                var a = face + (j - (many - 1) / 2f) * step; var c = new Vector2(p.X + MathF.Sin(a) * r, p.Z + MathF.Cos(a) * r); var along = new Vector2(MathF.Cos(a), -MathF.Sin(a)) * (len / 2);
                var o = new Told(OrderKind.Build, -1, c.X - along.X, c.Y - along.Y, c.X + along.X, c.Y + along.Y, What: RidgeRow); if (!CanBuild(o, -1, false, true).Can) continue; if (PlaceRidge(o.X, o.Z, o.ToX, o.ToZ) is not null) made++;
            }
        }
        if (made > 0) Think($"Ridges grown in front of a threatened place ({made})", p.X, p.Z);
    }

    /// <summary>Every five seconds (StepDefences): each threatened place of the computer Hive looks at its ridges (HiveRidges), whether or not it lacks anything else.</summary>
    private void StepRidges() { if (PersonBugs || _w is null) return; var m = _hive; for (var k = 0; k < m.Places.Count; k++) HiveRidges(m.Places[k], k); }

    // ---- The human computer player

    /// <summary>The ship's computer player: the walls of its defences list round its base on the side the bugs come from, each straight across its bearing, humanAi.wallIn inside the
    /// influence edge, humanAi.wallHalf each side; once half of one is laid, one gate where the way out from the ship crosses it, then gun towers on its free ends. One decision a thought.
    /// v0.3.5 (v035-shipai, C03, C04): the bearing is decided once (HumanWallDir, kept in its mind); the walls go round the ring from it, end to end; a spot whose line would run through
    /// a building of ours (finished or rising: a hole in the wall) is passed over; every wall line counts, a plated one too; towers at its ends (they were said to be the garrison's).</summary>
    partial void HumanWalls(HumanNameTable n)
    {
        var kind = WallRow; if (kind < 0 || !_d.Buildings[kind].CanBuild) return; var many = 0; var at0 = -1; for (var i = 0; i < n.Defences.Length; i++) if (n.Defences[i] == kind) { many = n.DefencesMany[i]; at0 = i; break; } if (many <= 0) return;
        var w = _w!; var have = 0; var pending = 0; foreach (var s in w.Buildings) { if (s.Side != Side.Humans || s.Ruin || !IsWallLine(s)) continue; have++; if (s.Built < 1) pending++; } // every row that is a wall (plated too); never a plating outline
        if (have < many && pending == 0 && Unlocked(_d.Buildings[kind].Needs) && HumanWallLine(kind, KeyDefence + at0, many)) return;
        if (HumanWallGate()) return;
        HumanWallTowers(n);
    }

    /// <summary>v0.3.5 (v035-shipai, C03): the bearing its walls face, a unit from the ship: the one kept in its mind once its first wall was placed; else the way to where it would attack
    /// (the known bug building nearest the ship, else the orbit guess), never a passing bug; else +X.</summary>
    private Vector2 HumanWallDir()
    {
        var m = _humans; if (float.IsFinite(m.WallYaw)) return new Vector2(MathF.Sin(m.WallYaw), MathF.Cos(m.WallYaw));
        var ship = new Vector2(_w!.Ship.X, _w.Ship.Z); if (HumanTarget(out var t)) { var v = t - ship; var l = v.Length(); if (l >= 1) return v / l; } return new Vector2(1, 0);
    }

    /// <summary>v0.3.5 (v035-shipai, C03): one more wall. Its places go round the ring from the kept bearing, the middle first, then one each side in turn, each a wall's width round with a
    /// tenth of a wall between them (as v0.3.4's walls stood 2.2 halves apart); a place a wall of ours already holds is passed over. At each, spots slide in and out from humanAi.wallIn
    /// inside the edge (humanAi.wireStep a try). True: decided (and the bearing kept).</summary>
    private bool HumanWallLine(int kind, int key, int many)
    {
        var w = _w!; var h = _d.HumanAi; var ship = new Vector2(w.Ship.X, w.Ship.Z); var face = HumanWallDir(); var yaw0 = MathF.Atan2(face.X, face.Y);
        var halfLen = Math.Clamp(h.WallHalf, 4, MathF.Max(4, _d.Builders.Longest / 2)); var r0 = InfluenceEdge(yaw0); if (r0 <= 0) r0 = 100; var rIn = MathF.Max(halfLen, r0 - MathF.Max(0, h.WallIn));
        var step = 2 * MathF.Atan(halfLen * 1.1f / rIn); var tries = Math.Max(1, h.Spiral);
        for (var j = 0; j < many; j++)
        {
            var yaw = yaw0 + (j + 1) / 2 * (j % 2 == 0 ? 1 : -1) * step; if (WallHolds(ship, yaw, step / 2)) continue;
            var dir = new Vector2(MathF.Sin(yaw), MathF.Cos(yaw)); var half = new Vector2(-dir.Y, dir.X) * halfLen; var edge = InfluenceEdge(yaw); if (edge <= 0) edge = 100;
            for (var t = 0; t < tries; t++)
            {
                var at = ship + dir * (edge - MathF.Max(0, h.WallIn) - (t + 1) / 2 * MathF.Max(1, h.WireStep) * (t % 2 == 0 ? 1 : -1)); if (!HumanOnMap(at, 30) || WallLineCrowded(at - half, at + half)) continue;
                var o = new Told(OrderKind.Build, -1, at.X - half.X, at.Y - half.Y, at.X + half.X, at.Y + half.Y, What: kind); var g = CanBuild(o); if (!g.Can || !HumanPays(o)) continue;
                HumanDecide(key, o); if (!float.IsFinite(_humans.WallYaw)) _humans.WallYaw = yaw0; return true;
            }
        }
        return false;
    }

    /// <summary>A wall line of ours stands (or rises) at a bearing from the ship within so many radians of yaw (its middle's bearing).</summary>
    private bool WallHolds(Vector2 ship, float yaw, float within)
    {
        foreach (var s in _w!.Buildings)
        {
            if (s.Side != Side.Humans || s.Ruin || !IsWallLine(s)) continue; var b = MathF.Atan2(s.X - ship.X, s.Z - ship.Y) - yaw; b = MathF.IEEERemainder(b, MathF.Tau); if (MathF.Abs(b) < within) return true;
        }
        return false;
    }

    /// <summary>v0.3.5 (v035-shipai, C03): a wall from a to b would have a crib (every walls.every m) under a building of ours, finished or rising, measured as UnderBuilding does: a gap
    /// in it, or a wall that won't fit; or one still waiting in its seat. Gates and towers are put on afterwards, so they are never in the way yet.</summary>
    private bool WallLineCrowded(Vector2 a, Vector2 b)
    {
        var len = Vector2.Distance(a, b); if (len < 0.01f) return false; var u = (b - a) / len; var every = MathF.Max(1, Wl.Every); var n = Math.Max(1, (int)MathF.Ceiling(len / every));
        foreach (var s in _w!.Buildings)
        {
            if (s.Side != Side.Humans || s.Ruin || s.Long > 0) continue; var d = KindOf(s); if (!Joint(d)) continue;
            var more = MathF.Max(0, Wl.JointClear) + every / 2 + (d.Does == Purpose.Gate ? MathF.Max(0, Gt.Gap) : 0); var reach = MathF.Sqrt(d.HalfWide * d.HalfWide + d.HalfDeep * d.HalfDeep) + more;
            var c = new Vector2(s.X, s.Z); var m = Math.Clamp(Vector2.Dot(c - a, u), 0, len); if (Vector2.DistanceSquared(a + u * m, c) > reach * reach) continue;
            for (var k = 0; k < n; k++) { var p = a + u * (len * (k + 0.5f) / n); if (Vector2.DistanceSquared(p, c) <= reach * reach && Inside(s, d, p.X, p.Y, more)) return true; }
        }
        // review 1: and the buildings still waiting in its seat (decided this thought or the last, not outlines yet: a spotlight there would be a gap). No box yet: its whole round reach.
        var seat = _humans.Seat;
        for (var q = 0; q < seat.Count; q++)
        {
            ref readonly var pe = ref seat.Pending[(seat.Head + q) % Seat.Ring]; var o = pe.Order; if (pe.Group < 0 || o.Kind != OrderKind.Build || o.Force || (uint)o.What >= (uint)_d.Buildings.Length) continue;
            var d = _d.Buildings[o.What]; if (!Joint(d)) continue; var more = MathF.Max(0, Wl.JointClear) + every / 2 + (d.Does == Purpose.Gate ? MathF.Max(0, Gt.Gap) : 0);
            var reach = MathF.Sqrt(d.HalfWide * d.HalfWide + d.HalfDeep * d.HalfDeep) + more; var c = new Vector2(o.X, o.Z); var m = Math.Clamp(Vector2.Dot(c - a, u), 0, len);
            if (Vector2.DistanceSquared(a + u * m, c) <= reach * reach) return true;
        }
        return false;
    }

    /// <summary>Once half of a wall is laid, one gate where the way out from the ship crosses it. True: decided.</summary>
    private bool HumanWallGate()
    {
        var gate = GateRow; if (gate < 0 || !_d.Buildings[gate].CanBuild || Rising(gate) || !HumanAfford(_d.Buildings[gate].Cost)) return false; var gd = _d.Buildings[gate]; var w = _w!; var ship = new Vector2(w.Ship.X, w.Ship.Z);
        foreach (var s in w.Buildings)
        {
            if (s.Side != Side.Humans || s.Ruin || !IsWallLine(s) || s.Laid < s.Long * 0.5f || s.Long < gd.HalfWide * 2 + 2) continue; var hasGate = false; foreach (var g2 in w.Buildings) if (!g2.Ruin && g2.GateAt == s.Number) { hasGate = true; break; } if (hasGate) continue;
            var t = Math.Clamp(Metre(s, ship.X, ship.Y), gd.HalfWide + 1, s.Long - gd.HalfWide - 1); var at = LinePoint(s, t, 0);
            var o = new Told(OrderKind.Build, -1, at.X, at.Y, at.X + 1, at.Y, What: gate); var g = CanBuild(o); if (!g.Can || !HumanPays(o)) continue; HumanDecide(KeyWallGate, o); return true;
        }
        return false;
    }

    /// <summary>v0.3.5 (v035-shipai, C04): a kind of its defences list that may stand on a wall (onWall 1: the gun tower), while fewer than its many stand and none rises or waits in its
    /// seat: onto a free end of a half-laid wall of ours (HumanTowerEnd). True: decided.</summary>
    private bool HumanWallTowers(HumanNameTable n)
    {
        for (var i = 0; i < n.Defences.Length; i++)
        {
            var k = n.Defences[i]; if (k < 0) continue; var d = _d.Buildings[k]; if (d.OnWall != 1 || !d.CanBuild || !Unlocked(d.Needs)) continue;
            if (Ours(k, out var pending) >= n.DefencesMany[i] || pending > 0 || SeatBuilds(k) || !HumanAfford(d.Cost) || !HumanTowerEnd(k, out var o, out var end)) continue;
            HumanDecide(KeyWallTower + end, o); return true;
        }
        return false;
    }

    /// <summary>v0.3.5 (v035-shipai, C04): the first end of a half-laid wall of ours with no building of ours within twice the kind's half width, where the rules would build it now
    /// (CanBuild sends it through CanGate, which snaps it onto the axis, across the wall: a corner). Its order, and which end (0 the first, 1 the last). False: none.</summary>
    private bool HumanTowerEnd(int kind, out Told order, out int end)
    {
        order = default; end = 0; var d = _d.Buildings[kind]; var clear = d.HalfWide * 2; var w = _w!;
        foreach (var s in w.Buildings)
        {
            if (s.Side != Side.Humans || s.Ruin || s.Doomed || !IsWallLine(s) || s.Laid < s.Long * 0.5f || s.Long < (d.HalfWide + 0.5f) * 2 + 2) continue;
            for (var e = 0; e < 2; e++)
            {
                var at = LinePoint(s, e == 0 ? d.HalfWide + 0.5f : s.Long - d.HalfWide - 0.5f, 0); var taken = false;
                foreach (var b in w.Buildings) { if (b.Side != Side.Humans || b.Ruin || b.Long > 0) continue; var bd = KindOf(b); var r = clear + MathF.Max(bd.HalfWide, bd.HalfDeep); if (Vector2.DistanceSquared(new Vector2(b.X, b.Z), at) < r * r) { taken = true; break; } }
                if (taken) continue; var o = new Told(OrderKind.Build, -1, at.X, at.Y, at.X + 1, at.Y, What: kind); if (!CanBuild(o).Can) continue; order = o; end = e; return true;
            }
        }
        return false;
    }
}
