using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.10 (v0310-hangar, issue 77; docs/v0310/20-aircraft-plan.md 4.5): the hangar as a building: where it may stand, its ground, its walls, its crew and its own store. Its bays, the aircraft made
// in them and an aircraft's way to its bay: BattleSim.War.HangarBays.cs.
// A hangar is an ordinary building of ours (Purpose.Hangar, placed with Build) with a HangarSlot of the same Number beside it. It snaps to the long side of an airstrip, one to a piece, its open front
// toward the strip: lane, apron and floor lie in the strip's own plane. When work on it begins the lane is laid to it from the home end, a piece at a time (LaneGrows), then its own ground is levelled
// in one operation of the length of one piece, and only then do its walls stand. Which piece and side it has is worked out from where it stands: pieces count anew when a strip grows at its home end.
// One thread, except the readers marked "any thread". Nothing is made while the war runs.
public sealed partial class BattleSim
{
    private const string PutOnStrip = "Put it beside an airstrip", LayFirst = "Lay the airstrip here first", StripComesDown = "That is coming down";

    // ---- The model's own places (assets/places/hangar.place), metres in the hangar's frame: +Z out of its open front, +X to the left of a man who looks in. Bay 0 is at -X. They go with the model, so they are no settings.
    /// <summary>A bay's middle line lies so far to each side.</summary>
    private const float BayAside = 7.3f;
    /// <summary>Where an aircraft's middle stands in its bay, its nose out (the head's parkZ).</summary>
    private static float ParkAt(CraftKind kind) => kind switch { CraftKind.Sparrow => 2.5f, CraftKind.Billygoat => 3.35f, _ => 0.88f };
    /// <summary>Its earth walls: between the bays, the two sides, the bank behind. The bays are open in front: men, bugs, shots and looks go in there.</summary>
    private const int HangarWalls = 4; private const float HangarWallHigh = 4;
    private static (float X, float Z, float HalfWide, float HalfDeep) HangarWall(int j) => j switch { 0 => (0, 0.65f, 0.8f, 9.25f), 1 => (-14.4f, 0.65f, 0.6f, 9.25f), 2 => (14.4f, 0.65f, 0.6f, 9.25f), _ => (0, -9.8f, 15, 1.2f) };
    /// <summary>Its walls but the first stand by keys of their own in the Footing, as a wall's cribs do (the first by the building's place).</summary>
    private const int HangarKeys = WreckKeys + WarState.MostWrecks;

    private static bool IsHangar(BattleData.BuildingData d) => d.Does == Purpose.Hangar;
    /// <summary>The building of hangar slot h, or null (its place was used again). Any thread.</summary>
    private Structure? HangarOf(int h) { ref readonly var g = ref _hangars[h]; var all = _w!.Buildings; return g.Number != 0 && (uint)g.At < (uint)all.Count && all[g.At].Number == g.Number ? all[g.At] : null; }
    /// <summary>A point of hangar h: u metres to its +X, v out of its front. Any thread.</summary>
    private static Vector2 HangarPoint(in HangarSlot g, float u, float v) { float c = MathF.Cos(g.Yaw), n = MathF.Sin(g.Yaw); return new(g.X + u * c + v * n, g.Z - u * n + v * c); }
    /// <summary>Where x, z lies in hangar h's frame. Any thread.</summary>
    private static void HangarFrom(in HangarSlot g, float x, float z, out float u, out float v) { float c = MathF.Cos(g.Yaw), n = MathF.Sin(g.Yaw), dx = x - g.X, dz = z - g.Z; u = dx * c - dz * n; v = dx * n + dz * c; }
    /// <summary>How far out of its front the middle of its apron lies, from the middle of its floor (m).</summary>
    private float ApronOut => (_d.Hangar.Deep + _d.Hangar.Apron) / 2;

    /// <summary>The strip hangar h stands beside (its slot), the piece from the home end and the side (1 right, -1 left). Any thread.</summary>
    private bool HangarBeside(in HangarSlot g, out int k, out int n, out int side)
    {
        n = side = 0; k = StripAt(g.Strip); if (k < 0) return false; ref readonly var t = ref _strips[k]; StripFrom(t, g.X, g.Z, out var at, out var aside, out _); n = Math.Clamp((int)MathF.Floor(at / MathF.Max(1, t.Piece)), 0, StripPieces - 1); side = aside >= 0 ? 1 : -1; return true;
    }
    /// <summary>The hangar (or its outline) beside piece p of a strip on that side: its slot, or -1. Any thread.</summary>
    private int HangarOn(int strip, int p, int side) { for (var h = 0; h < _hangars.Length; h++) if (_hangars[h].Number != 0 && _hangars[h].Strip == strip && HangarBeside(_hangars[h], out _, out var n, out var s) && n == p && s == side) return h; return -1; }

    // ---- Placing it

    /// <summary>The place beside a strip that the pointer at x, z means: the strip (its slot), the piece and the side. Between two strips: the one whose place is nearest, so a place that was found is found again
    /// when it is asked for by its own middle. False: no strip near (hangar.snap).</summary>
    private bool HangarSnap(float x, float z, out int k, out int n, out int side)
    {
        k = -1; n = side = 0; var best = float.MaxValue; var (lot, half) = HangarLot; var snap = MathF.Max(1, _d.Hangar.Snap);
        for (var j = 0; j < _strips.Length; j++)
        {
            ref readonly var t = ref _strips[j]; if (t.Number == 0) continue; StripFrom(t, x, z, out var at, out var aside, out var length); var past = MathF.Max(0, MathF.Max(-at, at - length)); var off = MathF.Abs(aside); if (past > snap || off > lot + half + snap) continue;
            var pieces = Math.Clamp((int)MathF.Round(length / MathF.Max(1, t.Piece)), 1, StripPieces); var p = Math.Clamp((int)MathF.Floor(at / MathF.Max(1, t.Piece)), 0, pieces - 1); var beside = aside >= 0 ? 1 : -1; HangarSpot(j, p, beside, out var sx, out var sz, out _);
            var d = Dist(x, z, sx, sz); if (d >= best) continue; best = d; k = j; n = p; side = beside;
        }
        return k >= 0;
    }

    /// <summary>CanBuild for a hangar: the pointer (o.X, o.Z) snaps to the nearest piece and side, and the answer carries the spot (SnapX, SnapZ, SnapYaw) for the ghost. Influence isn't asked: it needs only the strip.</summary>
    private BuildGuess CanHangar(in Told o, BattleData.BuildingData d)
    {
        var pay = CanPay(Side.Humans, d.Cost); if (!HangarSnap(o.X, o.Z, out var k, out var n, out var side)) return new BuildGuess(false, PutOnStrip, -1, d.Seconds, pay);
        HangarSpot(k, n, side, out var x, out var z, out var yaw); float earth = 0; var by = -1; var have = 0; for (var h = 0; h < _hangars.Length; h++) if (_hangars[h].Number != 0) have++;
        var why = have >= Math.Min(_d.Hangar.Most, MostHangars) || !Room() ? StripNoRoom : Find(_strips[k].Number) is not { Doomed: false, Ruin: false } ? StripComesDown : (_strips[k].Laid >> n & 1) == 0 ? LayFirst : HangarWhy(k, n, side, out earth, out by);
        return new BuildGuess(why == "", why, -1, d.Seconds + EarthWork(earth), pay, Blocker: by, Snapped: true, SnapX: x, SnapZ: z, SnapYaw: yaw);
    }

    /// <summary>GiveWar's Build of a hangar: the order as it is carried out, moved to the place it snaps to. False: it is there already, or it is no such order.</summary>
    private bool HangarSnapped(in Told o, in BuildGuess g, out Told there)
    {
        there = o; if (!g.Snapped || !IsHangar(_d.Buildings[o.What]) || Dist(o.X, o.Z, g.SnapX, g.SnapZ) < 0.05f && MathF.Abs(Angle(Faces(o), g.SnapYaw)) < 0.01f) return false;
        there = o with { X = g.SnapX, Z = g.SnapZ, ToX = g.SnapX + MathF.Sin(g.SnapYaw) * 10, ToZ = g.SnapZ + MathF.Cos(g.SnapYaw) * 10 }; return true;
    }

    /// <summary>GiveWar's Build, when the outline was put down: its slot beside it.</summary>
    private void HangarPlaced(Structure s, in BuildGuess guess)
    {
        if (!IsHangar(KindOf(s)) || !HangarSnap(s.X, s.Z, out var k, out _, out _)) return; var h = TakeHangar(s, _strips[k].Number); if (h < 0) return;
        ref var g = ref _hangars[h]; g.At = s.Slot; g.X = s.X; g.Z = s.Z; g.Yaw = s.Yaw; g.Earth = MathF.Max(0, guess.Seconds - KindOf(s).Seconds);
    }

    /// <summary>The team-seconds its ground takes, beside its row's (Seconds). Any thread.</summary>
    private float HangarEarth(Structure s) => IsHangar(KindOf(s)) && HangarAt(s.Number) is var h and >= 0 ? _hangars[h].Earth : 0;

    /// <summary>An outline beside that strip whose lane isn't begun yet: a strip made longer at its home end must leave room for it (LaneToo).</summary>
    private bool HangarWaits(int strip, int side) { for (var h = 0; h < _hangars.Length; h++) if (_hangars[h].Number != 0 && _hangars[h].Strip == strip && !_hangars[h].Levelled && HangarBeside(_hangars[h], out _, out _, out var s) && s == side) return true; return false; }
    /// <summary>The lane of strip t on that side, a bit for each piece, as it will be when every hangar drawn there has its own: nothing is built where it will lie (StripUnder). Any thread.</summary>
    private uint LaneToBe(in StripSlot t, int side)
    {
        var lane = side > 0 ? t.Right : t.Left; for (var h = 0; h < _hangars.Length; h++) if (_hangars[h].Number != 0 && _hangars[h].Strip == t.Number && !_hangars[h].Levelled && HangarBeside(_hangars[h], out _, out var n, out var s) && s == side) lane |= uint.MaxValue >> StripPieces - 1 - n; return lane;
    }
    /// <summary>LieWhy: that building is a hangar of the strip asked about. Two of them stand wall to wall, one to a piece.</summary>
    private bool HangarOfStrip(Structure s, int strip) => IsHangar(KindOf(s)) && HangarAt(s.Number) is var h and >= 0 && _hangars[h].Strip == strip;

    /// <summary>StripUnder: a box meets the apron of a hangar whose strip is not but: that strip's Number, or -1. Any thread.</summary>
    private int ApronUnder(float x, float z, float yaw, float halfWide, float halfDeep, int but, float gap)
    {
        for (var h = 0; h < _hangars.Length; h++)
        {
            ref readonly var g = ref _hangars[h]; if (g.Number == 0 || g.Strip == 0 || g.Strip == but) continue; var mid = HangarPoint(g, 0, ApronOut); if (BoxesMeet(mid.X, mid.Y, g.Yaw, _d.Airstrip.Piece / 2, _d.Hangar.Apron / 2, x, z, yaw, halfWide, halfDeep, gap)) return g.Strip;
        }
        return -1;
    }

    // ---- Its ground

    /// <summary>One step of its ground, once work on it has begun: one more piece of lane, or at last its apron and floor. So many small changes over a few ticks, never one large one.</summary>
    private void HangarGrounds(ref HangarSlot g)
    {
        if (g.Levelled || !HangarBeside(g, out var k, out var n, out var side) || !LaneGrows(k, side, n)) return; g.Levelled = true; LotLevel(_strips[k], n, side);
    }
    /// <summary>The apron and the floor beside piece n made part of the strip's plane: one operation, as long as the piece, so it has the strip's slope and a far player's ground does the same.</summary>
    private void LotLevel(in StripSlot t, int n, int side)
    {
        var (mid, half) = HangarLot; StripPlace(t, n * t.Piece, side * mid, out var x0, out var h0, out var z0); StripPlace(t, (n + 1) * t.Piece, side * mid, out var x1, out var h1, out var z1); GroundLevel(x0, z0, x1, z1, half, h0, h1, _d.Airstrip.Bank, Side.Humans);
        var r = t.Piece / 2 + half + _d.Airstrip.Bank; _w!.Ways.Unworn((x0 + x1) / 2, (z0 + z1) / 2, r); _w.Ways.Changed((x0 + x1) / 2, (z0 + z1) / 2, r);
    }
    /// <summary>LaneLevel, when a hole beside piece p was filled: the apron and floor there are level again too.</summary>
    private void LotAgain(in StripSlot t, int p, int side) { if (HangarOn(t.Number, p, side) is var h and >= 0 && _hangars[h].Levelled) LotLevel(t, p, side); }

    /// <summary>StripTouched: the pieces beside which a circle touches levelled ground of a hangar, right and left. A hole there counts as one in the lane: the same people fill it, and nothing rolls past till then. Any thread.</summary>
    private void LotsTouched(int strip, float x, float z, float r, out uint right, out uint left)
    {
        right = left = 0; var deep = _d.Hangar.Deep / 2; for (var h = 0; h < _hangars.Length; h++)
        {
            ref readonly var g = ref _hangars[h]; if (g.Number == 0 || g.Strip != strip || !g.Levelled) continue; HangarFrom(g, x, z, out var u, out var v); if (MathF.Abs(u) >= _d.Airstrip.Piece / 2 + r || v <= -deep - r || v >= deep + _d.Hangar.Apron + r || !HangarBeside(g, out _, out var n, out var side)) continue;
            if (side > 0) right |= 1u << n; else left |= 1u << n;
        }
    }

    /// <summary>It is finished (Finish) however it came to be: its ground is done first.</summary>
    private void HangarReady(Structure s) { if (!IsHangar(KindOf(s)) || HangarAt(s.Number) is not (var h and >= 0)) return; for (var n = 0; n <= StripPieces && !_hangars[h].Levelled; n++) HangarGrounds(ref _hangars[h]); }
    /// <summary>Rise: its walls wait until its ground is levelled.</summary>
    private bool HangarWaitsForGround(Structure s) => IsHangar(KindOf(s)) && HangarAt(s.Number) is var h and >= 0 && !_hangars[h].Levelled;

    // ---- Its walls

    /// <summary>The block of a building stands from now on, or no longer does: one box for every kind but a hangar, which is four walls round two open bays.</summary>
    private void StandBlock(Structure s, BattleData.BuildingData d, in Block whole, bool on)
    {
        if (!IsHangar(d)) { _g.Stand(whole, on, s.Slot); return; } float c = MathF.Cos(s.Yaw), n = MathF.Sin(s.Yaw);
        for (var j = 0; j < HangarWalls; j++) { var w = HangarWall(j); _g.Stand(new Block(d.Name, s.X + w.X * c + w.Z * n, s.Z - w.X * n + w.Z * c, s.Yaw, w.HalfWide, w.HalfDeep, MathF.Min(whole.Height, HangarWallHigh)), on, j == 0 ? s.Slot : HangarKeys + s.Slot * HangarWalls + j, s.Slot); }
    }

    // ---- Its crew and its store

    /// <summary>How far out, along the middle wall's line, the first of them wait.</summary>
    private const float NoseStand = 11.4f;
    /// <summary>Where its n-th labourer waits for work: before the end of the wall between the bays, out of every aircraft's way.</summary>
    private static Vector2 HangarStand(Structure s, int n) { float c = MathF.Cos(s.Yaw), q = MathF.Sin(s.Yaw), u = (n % 4 - 1.5f) * 0.7f, v = NoseStand + n / 4 * 0.8f; return new(s.X + u * c + v * q, s.Z - u * q + v * c); }

    /// <summary>Its room for a good (strip.json hangar): shells, coal, and rockets once they can be made.</summary>
    private int HangarRoom(Good g) => Math.Max(0, g switch { Good.Shells => _d.Hangar.Shells, Good.Coal => _d.Hangar.Coal, Good.Rockets => RocketsOpen() ? _d.Hangar.Rockets : 0, _ => 0 });
    private static readonly Good[] HangarGoods = [Good.Shells, Good.Coal, Good.Rockets];

    /// <summary>PlanCarries, after the repair depots: labourers fill the hangars' own stores from the nearest store of ours that has the good: shells and rockets from a supply depot, a Magazine or the ship, coal from
    /// wherever the shared stock lies. One walks for less than a whole load only when the store is under half.</summary>
    private void PlanHangarCarries()
    {
        var all = _w!.Buildings; for (var h = 0; h < _hangars.Length; h++)
        {
            if (HangarOf(h) is not { Stands: true, Doomed: false } to) continue; foreach (var g in HangarGoods)
            {
                var room = HangarRoom(g); var need = room - (to.Has[(int)g] - to.Going[(int)g]) - to.Coming[(int)g]; var load = LoadOf(g);
                while (need > 0 && (need >= load || (room - need) * 2 < room))
                {
                    Structure? from = null; var bd = float.MaxValue; for (var o = 0; o < all.Count; o++) { var x = all[o]; if (x.Side != Side.Humans || !x.Stands || KindOf(x).Does is not (Purpose.Depot or Purpose.Headquarters) && !(Ammo(g) && KindOf(x).Does == Purpose.Magazine) || Spare(x, g) <= 0 || Shunned(x.Number, to.Number)) continue; var a = Apart(x, to); if (a < bd) { bd = a; from = x; } }
                    if (from is null) break; var many = Math.Min(Math.Min(need, load), Spare(from, g)); if (many <= 0 || !Send(from, to, g, many)) break; need -= many;
                }
            }
        }
    }

    /// <summary>CarrySpot: carriers tip from behind the bank, at the coal's or the shells' end (the model's fillAt), each a step beside the last.</summary>
    private Vector2 HangarFill(Structure s, int u) { float c = MathF.Cos(s.Yaw), n = MathF.Sin(s.Yaw), x = ((u & 1) == 0 ? 1 : -1) * (11.6f - u / 2 % 4 * 0.8f), v = -_d.Hangar.Deep / 2 - MathF.Max(0.5f, _d.Carry.EdgeGap); return new(s.X + x * c + v * n, s.Z - x * n + v * c); }
    /// <summary>ByStore: he stands behind it, not at its open front. Any other building: yes.</summary>
    private bool BehindHangar(Structure s, float x, float z) => !IsHangar(KindOf(s)) || (x - s.X) * MathF.Sin(s.Yaw) + (z - s.Z) * MathF.Cos(s.Yaw) < -_d.Hangar.Deep / 2 + 0.5f;

    // ---- Each tick, and its end

    partial void StepHangars()
    {
        var second = _tick % ISimView.TicksPerSecond == 9; for (var h = 0; h < _hangars.Length; h++)
        {
            ref var g = ref _hangars[h]; if (g.Number == 0) continue; if (HangarOf(h) is not { Ruin: false } s) { FreeHangar(h); continue; }
            if (!g.Levelled && s.Built > 0 && (_tick + h) % 4 == 0) HangarGrounds(ref g); if (!s.Stands) continue; BayIsPaid(h, s); if (!second) continue; s.Why = s.Doomed ? "" : CrewWhy(s); BaysNow(h); HangarWorks(h, s); if (s.Alight > 0) HangarBurns(h, s); // last: it may fall
        }
        if (second) { YardWrecks(); FieldMends(); for (var k = 0; k < _strips.Length; k++) if (_strips[k].Number != 0) { UrgentFirst(k); BesideTurn(k); } BaysGiven(); } for (var k = 0; k < _craft.Length; k++) if (_craft[k].Number != 0 && _craft[k].Goes != CraftGoes.Nowhere) GoesIn(k);
    }

    /// <summary>It fell or was taken down. What stands in its bays is hurt with it (hangar.falls), usually lost; what is on its apron or out lives, and looks for another bay. Its slot is free at once; its ground stays level.</summary>
    partial void HangarFell(Structure s, bool quiet)
    {
        var h = HangarAt(s.Number); if (h < 0) return; if (s.Built >= 1 && !quiet) for (var b = 0; b < 2; b++) if (CraftAt(_bays[h * 2 + b].Craft) is var k and >= 0 && InBay(_craft[k], _hangars[h])) HurtCraft(k, _d.Hangar.Falls); FreeHangar(h);
    }

    /// <summary>It is never taken down with an aircraft in it, on its way in, or being made there (plan 4.6).</summary>
    private bool HangarHeld(Structure s)
    {
        if (!IsHangar(KindOf(s)) || HangarAt(s.Number) is not (var h and >= 0)) return false;
        for (var b = 0; b < 2; b++) { ref readonly var y = ref _bays[h * 2 + b]; if (y.State == BayState.Building || CraftAt(y.Craft) is var k and >= 0 && (GoesInside(_craft[k].Goes) || _craft[k].Goes is CraftGoes.Aside or CraftGoes.Out || InBay(_craft[k], _hangars[h]))) return true; } return false;
    }
}
