using System.Numerics;

namespace Dirtside.Sim.Battle;

// v0.3.10 (v0310-lift, issue 82; docs/v0310/20-aircraft-plan.md 5.5): where a Lifter Mach 1 may come down or hang over its ropes.
// To land: a level square (lifting.square), no water, no tree, no wall, wire, trench or building, nobody lying there, not on a strip or before a hangar, and not where another trip goes. For the ropes: a hole
// between the trees (lifting.hole) with nothing tall beside it; a wall's step, a trench's floor and a wood are all good: that is what ropes are for. The four ropes' feet are looked at one by one, each way it could
// turn, as nobody may come down on top of a wall.
// Several trips to one spot find room side by side if there is any; if not, they have the same place and use it in turn (TripRoom).
// The nearest place to the one asked for, within lifting.reach. One thread, or a question between two steps. Nothing is made but the lists of trees, once.
public sealed partial class BattleSim
{
    /// <summary>Beside: a place no other trip has, and where nobody of ours stands but this trip's men. InTurn: other trips may have it too, and their aircraft may stand there, as they leave again soon; men on their feet step aside.
    /// Now: may it come down this moment: no other aircraft stands there, comes down there, hangs there or rises from there.</summary>
    private enum TripRoom : byte { Beside, InTurn, Now }

    private const string LiftNoRoom = "No room to land", LiftTrees = "Trees in the way", LiftNoHole = "No room for ropes";

    /// <summary>Trees by square of ILand.TreeCell metres: they come from the seed, so each square is asked once while it is kept here.</summary>
    [Save.Made("the planet's trees, asked again")] private readonly List<LandTree>?[] _tripTrees = new List<LandTree>?[16]; [Save.Made("which squares those are")] private readonly (int X, int Z, bool Any)[] _tripTreesOf = new (int, int, bool)[16]; [Save.Made("the next to be given up")] private int _tripTreesAt;

    private List<LandTree>? TreesOf(int cx, int cz)
    {
        if (_field.Land?.Land is not { } land) return null; for (var k = 0; k < _tripTreesOf.Length; k++) if (_tripTreesOf[k] is { Any: true } o && o.X == cx && o.Z == cz) return _tripTrees[k];
        var at = _tripTreesAt++ % _tripTrees.Length; var list = _tripTrees[at] ??= new List<LandTree>(64); list.Clear(); land.Trees(cx, cz, list); _tripTreesOf[at] = (cx, cz, true); return list;
    }

    /// <summary>A tree stands within r metres of x, z. Burnt ones still stand; those on a laid strip or a hangar's ground are gone, but nobody lands there anyway.</summary>
    private bool TreeWithin(float x, float z, float r)
    {
        const double cell = ILand.TreeCell; int x0 = (int)Math.Floor((x - r) / cell), x1 = (int)Math.Floor((x + r) / cell), z0 = (int)Math.Floor((z - r) / cell), z1 = (int)Math.Floor((z + r) / cell);
        for (var cz = z0; cz <= z1; cz++) for (var cx = x0; cx <= x1; cx++) { if (TreesOf(cx, cz) is not { } list) return false; foreach (var t in list) { double dx = t.X - x, dz = t.Z - z; if (dx * dx + dz * dz < r * r) return true; } } return false;
    }

    private const float HalfLong = 7.5f, HullHeight = 4; // lifter.vehicle.json, size: half its length, if there is no row for it; about its height
    /// <summary>Why a Lifter Mach 1 can't come down at x, z, "" when it can; yaw (ropes): the way it must turn. trip: the one that asks (its own men on their feet step aside), -1 none. some: only the buildings of near can be in the way
    /// (Nearby gathered them); else all are looked through.</summary>
    private string TripPlaceWhy(float x, float z, bool ropes, int trip, TripRoom room, ref float yaw, ReadOnlySpan<int> near = default, bool some = false)
    {
        var d = _d.Lifting; var none = ropes ? LiftNoHole : LiftNoRoom; var edge = _g.Half - d.Edge; if (!(MathF.Abs(x) < edge && MathF.Abs(z) < edge)) return CallOffMap; var long2 = LifterRow is { } a ? a.Long / 2 : HalfLong; var half = MathF.Max(2, (ropes ? d.Hole : d.Square) / 2);
        if (room == TripRoom.Beside) for (var k = 0; k < _trips.Length; k++) // as many as there are trips, each has its own place
        {
            ref readonly var o = ref _trips[k]; if (k == trip || o.Number == 0) continue; if ((o.Kind == TripKind.Fetch ? o.Stage != TripStage.Back : o.Stage is >= TripStage.Goes and <= TripStage.Unloads) && Dist(o.ToX, o.ToZ, x, z) < long2 * 2 + d.Apart || o.Stage is TripStage.Comes or TripStage.Lands or TripStage.Boards && Dist(o.FromX, o.FromZ, x, z) < long2 * 2 + d.Apart) return none;
        }
        for (var k = 0; k < _craft.Length; k++)
        {
            ref readonly var c = ref _craft[k]; if (c.Number == 0 || trip >= 0 && _trips[trip].Craft == c.Number) continue; if (!Aloft(c)) { if (Dist(c.X, c.Z, x, z) < CraftKindOf(c).Long / 2 + long2 + d.Parked && (room != TripRoom.InTurn || TripOfCraft(c.Number) < 0)) return none; continue; } if (room != TripRoom.Now) continue;
            if (c.Doing == CraftDoing.Climbing && Dist(c.X, c.Z, x, z) < long2 * 2 + d.Apart || (c.Aim == CraftAim.Land && !NeedsRun(CraftKindOf(c)) || HangsLow(c)) && Dist(c.AimX, c.AimZ, x, z) < long2 * 2 + d.Apart) return none;
        }
        if (!ropes)
        {
            if (WreckAt(x, z, long2)) return none; for (var s = 0; s < _strips.Length; s++) if (_strips[s].Number != 0) { StripFrom(_strips[s], x, z, out var at, out var aside, out var length); if (at > -half - d.StripOff && at < length + half + d.StripOff && MathF.Abs(aside) < HangarLane.Mid + HangarLane.Half + half) return none; } // the strip and its lanes
        }
        var list = _w!.Buildings; for (int n = 0, many = some ? near.Length : list.Count; n < many; n++)
        {
            var s = list[some ? near[n] : n]; if (s.Ruin && !s.Lies) continue; var b = KindOf(s); float dx = x - s.X, dz = z - s.Z, far = 1.42f * MathF.Max(half, long2) + Spread(s, b); /* corner to corner */ if (dx * dx + dz * dz > far * far) continue; /* plainly too far off: before any angles */ if (b.Does == Purpose.Airstrip || Liftable(s) && Lifted(s)) continue; float sn = MathF.Sin(s.Yaw), cs = MathF.Cos(s.Yaw), u = MathF.Abs(dx * cs - dz * sn), v = MathF.Abs(dx * sn + dz * cs);
            if (Lined(b)) { if (!ropes && u < MathF.Max(b.HalfWide, d.LineOff) + half && v < s.Long / 2 + half) return none; continue; } // a wall, wire, traps, mines, a trench: nothing for skids; a man on a rope chooses his spot between them (RopeFeet)
            if (b.HalfWide <= 0) continue; if (ropes) { if (b.Height > d.RopeOver && u < b.HalfWide + long2 && v < b.HalfDeep + long2) return none; } /* the hull hangs five metres up */ else if (u < b.HalfWide + half && v < b.HalfDeep + half + (IsHangar(b) ? _d.Hangar.Apron : 0)) return none;
        }
        if (TreeWithin(x, z, half)) return LiftTrees; if (Underfoot(x, z, half, trip, ropes || room != TripRoom.Beside)) return none; if (ropes) return RopeFeet(x, z, ref yaw) ? "" : none;
        if (!_g.Fits(new Block("", x, z, 0, half, half, HullHeight), MathF.Max(0.01f, d.Steep), out _)) return none; for (var i = -2; i <= 2; i++) for (var j = -2; j <= 2; j++) if (_g.Dug(x + i * half / 2, z + j * half / 2)) return none; return "";
    }

    /// <summary>Somebody of ours would be under it: one who can't walk, whoever he is; or one on his feet who isn't of this trip. moves: those on their feet make room (under ropes, or by KeepsClear).</summary>
    private bool Underfoot(float x, float z, float r, int trip, bool moves)
    {
        var half = _g.Half; int x1 = HashAxis(x + r, half); for (var cz = HashAxis(z - r, half); cz <= HashAxis(z + r, half); cz++)
            for (var cx = HashAxis(x - r, half); cx <= x1;)
            {
                var from = Along(cz, ref cx, x1, out var to); for (var e = from; e < to; e++)
                {
                    ref readonly var b = ref _b[_hashAt[e].I]; if (!b.Alive || b.Gone || b.Side != Side.Humans || b.Where == WhereIs.Aircraft || Dist(b.X, b.Z, x, z) >= r) continue; if (!b.Able || trip < 0 && !moves && (uint)b.Group >= (uint)Infantry) return true; if (moves) continue; // onto a wall or into a trench where ours stand already: they make room
                    if (trip >= 0 && !((uint)b.Group < (uint)_tripOf.Length && _tripOf[b.Group] == _trips[trip].Number)) return true;
                }
            }
        return false;
    }

    /// <summary>Where the foot of rope r hangs for one at x, z turned to yaw.</summary>
    private static Vector2 RopeFoot(float x, float z, float yaw, int r) { var (f, a) = RopeAt(r); float n = MathF.Sin(yaw), s = MathF.Cos(yaw); return new(x + n * f - s * a, z + s * f + n * a); }

    private const int RopeWays = 12; // so many ways it tries, to a quarter turn each way round: the ropes are the same on both sides
    /// <summary>All four ropes end where a man can stand, whichever way it must turn for that; the way it faces already is tried first.</summary>
    private bool RopeFeet(float x, float z, ref float yaw)
    {
        for (var t = 0; t < RopeWays; t++)
        {
            var way = yaw + (t % 2 == 0 ? 1 : -1) * ((t + 1) / 2) * MathF.PI / RopeWays; var good = true; for (var r = 0; r < RopeMost && good; r++) { var p = RopeFoot(x, z, way, r); good = !_g.Stuck(p.X, p.Y) && _g.Water(p.X, p.Y) < _d.Lifting.RopeWater; } if (!good) continue; yaw = MathF.IEEERemainder(way, MathF.Tau); return true;
        }
        return false;
    }

    /// <summary>At most how far from a building's middle it can be in the way: its corner, with the ground before a hangar, and a metre or so of a line's own width.</summary>
    private float Spread(Structure s, BattleData.BuildingData b) { var wide = MathF.Max(b.HalfWide, _d.Lifting.LineOff); var deep = MathF.Max(b.HalfDeep, s.Long / 2) + (IsHangar(b) ? _d.Hangar.Apron : 0); return MathF.Sqrt(wide * wide + deep * deep) + 1; }
    private const int NearMost = 512;
    /// <summary>The buildings that can be in the way of any place within reach metres of x, z: gathered once for a whole search (some hundred places). More than fit: -1, and each place looks through them all.</summary>
    private int Nearby(float x, float z, float reach, Span<int> near)
    {
        var n = 0; var more = reach + 1.42f * MathF.Max(MathF.Max(2, MathF.Max(_d.Lifting.Hole, _d.Lifting.Square) / 2), LifterRow is { } a ? a.Long / 2 : HalfLong) + 1; var list = _w!.Buildings; for (var i = 0; i < list.Count; i++)
        {
            var s = list[i]; if (s.Ruin && !s.Lies) continue; float dx = x - s.X, dz = z - s.Z, far = more + Spread(s, KindOf(s)); if (dx * dx + dz * dz > far * far) continue; if (n == near.Length) return -1; near[n++] = i;
        }
        return n;
    }

    /// <summary>The nearest good place to x, z, at most reach metres off: one of its own, or else one it has in turn with others. False: none, and why at x, z itself.</summary>
    private bool TripPlace(float x, float z, bool ropes, int trip, float reach, out float px, out float pz, ref float yaw, out string why)
    {
        Span<int> room = stackalloc int[NearMost]; var many = Nearby(x, z, reach, room); ReadOnlySpan<int> near = many < 0 ? default : room[..many]; var some = many >= 0;
        if (PlaceNear(x, z, ropes, trip, TripRoom.Beside, reach, out px, out pz, ref yaw, out why, near, some)) return true; if (why == CallOffMap) return false; var others = trip >= 0; for (var k = 0; k < _trips.Length && !others; k++) others = _trips[k].Number != 0; return others && PlaceNear(x, z, ropes, trip, TripRoom.InTurn, reach, out px, out pz, ref yaw, out why, near, some);
    }
    private const float SpotStep = 4, SpotStepRopes = 2, SpotAlong = 1.5f; private const int SpotLeast = 6, SpotMost = 40; // how finely it looks, ring after ring: m from ring to ring, steps between two places on one, how many on one
    private bool PlaceNear(float x, float z, bool ropes, int trip, TripRoom room, float reach, out float px, out float pz, ref float yaw, out string why, ReadOnlySpan<int> near, bool some)
    {
        px = x; pz = z; why = TripPlaceWhy(x, z, ropes, trip, room, ref yaw, near, some); if (why == "") return true; if (why == CallOffMap) return false; var step = ropes ? SpotStepRopes : SpotStep;
        for (var r = step; r <= reach; r += step)
        {
            var n = Math.Clamp((int)(r * MathF.Tau / (step * SpotAlong)), SpotLeast, SpotMost); for (var k = 0; k < n; k++) { var a = k * MathF.Tau / n + r; px = x + MathF.Sin(a) * r; pz = z + MathF.Cos(a) * r; if (TripPlaceWhy(px, pz, ropes, trip, room, ref yaw, near, some) == "") { why = ""; return true; } }
        }
        px = x; pz = z; return false;
    }
    /// <summary>How far from the place asked for it may look: a squad that is fetched walks over; down the ropes they come where they were told, or nearly.</summary>
    private float TripReach(bool ropes) => MathF.Max(0, ropes ? MathF.Min(_d.Lifting.Reach, MathF.Max(6, _d.Lifting.Hole * _d.Lifting.RopeReach)) : _d.Lifting.Reach);
}
