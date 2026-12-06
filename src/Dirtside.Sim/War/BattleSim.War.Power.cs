using System.Numerics;
using Dirtside.Sim.Factory;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// Build 4 power, like Factorio's (C0 contract, EXEC4.md section 0; the owner: "Power: like Factorio"). Owned by the power track.
// Poles are war-level (WarState.Power, War/Build4State.cs), not buildings and not in yards: they reach the front, where the sonic fence's posts need power.
// Two standing poles link when each is within the other's wire reach; linked poles form one grid. Grids are formed again only when a pole is added or lost (Version), never each tick.
// A powered building is on a grid when a supply square of that grid's poles touches its footprint. Every half second each grid weighs what its steam engines give against what was
// asked and everything on it runs at that share (brownout): the same rules as the factory's posts (PowerGrid in Factory/Works.Power.cs), one set of rules for both nets.
// The steam chain, Factorio's way: offshore pump (on the shore) -> pipe -> boilers (coal from their own store, which trucks fill) -> steam engines -> the grid of a pole beside them.
// Pumps, pipes, boilers and engines join by touching or by pipe; water and steam are sums for each joined net every half second, not a fluid in each cell.
// The rules read power only through PowerShare / PowerShareAt (and AskPowerAt for things that are not buildings). Nothing here allocates once the war runs.
public sealed partial class BattleSim
{
    /// <summary>What <see cref="OrderKind.Remove"/> carries in What, with Group -1 and X, Z on the ground, to take down the pole nearest that place (poles are not buildings).</summary>
    public const int TakeDownPole = 1;
    /// <summary>Most poles placed by one order (a dragged line).</summary>
    private const int LineMost = 64;

    private PowerNet P => _w!.Power;
    /// <summary>Build 5 (place-rules W3), by pole place: placed before it was paid (item 9: it rises once paid), and marked for Deconstruct (item 11: workers take it down).</summary>
    private readonly bool[] _poleUnpaid = new bool[PowerNet.Poles], _poleDoomed = new bool[PowerNet.Poles];
    private BattleData.PoleData PoleOf(int size) => size switch { 1 => _d.Power.MediumPole, 2 => _d.Power.BigPole, _ => _d.Power.SmallPole };
    private static byte SizeOf(BattleData.BuildingData d) => d.Name switch { "medium_pole" => 1, "big_pole" => 2, _ => 0 };
    private float Wire(int pole) => MathF.Max(0.5f, PoleOf(P.PoleSize[pole]).Wire);
    private float SupplyHalf(int pole) => MathF.Max(0, PoleOf(P.PoleSize[pole]).Supply) / 2;
    private float MostSupplyHalf => MathF.Max(_d.Power.SmallPole.Supply, MathF.Max(_d.Power.MediumPole.Supply, _d.Power.BigPole.Supply)) / 2;
    private int PoleLimit => Math.Clamp(_d.Power.Poles, 1, PowerNet.Poles);

    // ---- What the rules ask

    /// <summary>The share of its power a building gets now, 0..1 (0: unpowered, or not standing). A building that needs no power: 1.
    /// Buildings that need power (electric mine, electric furnace, sonic fence) are asked for by the power step itself at their full kW; their grid is the one a pole's supply square
    /// round their footprint belongs to, as the last half second found it.</summary>
    private float PowerShare(Structure building)
    {
        if (!NeedsPower(KindOf(building).Does)) return 1; if (_w is null || !building.Stands) return 0; var p = P; var g = (uint)building.Slot < (uint)p.BuildingGrid.Length ? p.BuildingGrid[building.Slot] : -1;
        return (uint)g < (uint)p.GridN ? p.Share[g] : 0;
    }

    /// <summary>The share of power at a place (belt runs, arms, thump posts), 0..1: the share of the grid whose pole's supply square holds the place, 0 where no standing pole reaches.</summary>
    private float PowerShareAt(float x, float z) { if (_w is null) return 0; var g = GridTouching(x, z, 0, 0); return g >= 0 ? P.Share[g] : 0; }

    /// <summary>Something that is not a building (a belt run, an arm) asks for kW at a place for so many ticks; it gets the share of the grid there (0: none reaches).
    /// What was asked is counted into that grid's demand at the next half second (kW times ticks over the ticks of half a second), as the factory's posts count it. One thread.</summary>
    private float AskPowerAt(float x, float z, float kw, int ticks = 1)
    {
        if (_w is null) return 0; var g = GridTouching(x, z, 0, 0); if (g < 0) return 0; if (kw > 0) P.Asked[g] += kw * Math.Max(1, ticks); return P.Share[g];
    }

    private static bool NeedsPower(Purpose p) => p is Purpose.ElectricMine or Purpose.ElectricFurnace or Purpose.AdvancedFurnace or Purpose.Fence;
    private static bool SteamKind(Purpose p) => p is Purpose.Pump or Purpose.Pipe or Purpose.Boiler or Purpose.SteamEngine;

    // ---- Every half second

    /// <summary>Every half second from the supply step: poles rise, grids are formed again if a pole changed, the steam chain runs, supply is shared against demand.</summary>
    private void StepPower()
    {
        if (_w is null) return; var p = P; var dt = 10 * Dt; RisePoles(dt); if (p.Version != p.FormedVersion) FormGrids(); FormSteam();
        for (var g = 0; g < p.GridN; g++) { p.Supply[g] = 0; p.Demand[g] = p.Asked[g] / 10; p.Asked[g] = 0; } // asked as kW times ticks: over the ten ticks of half a second
        Array.Fill(p.BuildingGrid, -1);
        foreach (var s in _w.Buildings)
        {
            if (s.Side != Side.Humans || !s.Stands) continue; var d = KindOf(s); if (!NeedsPower(d.Does) || (uint)s.Slot >= (uint)p.BuildingGrid.Length) continue;
            if (d.Does == Purpose.Fence) { FenceDemand(s); continue; }
            var (ex, ez) = Extent(s); var g = GridTouching(s.X, s.Z, ex, ez); p.BuildingGrid[s.Slot] = g; if (g >= 0) p.Demand[g] += KwOf(d.Does);
        }
        Steam(dt);
        foreach (var s in _w.Buildings) // the amber "!" on powered buildings without power; their own steps may say more
        {
            if (s.Side != Side.Humans || !s.Stands || !NeedsPower(KindOf(s).Does) || (uint)s.Slot >= (uint)p.BuildingGrid.Length) continue; var g = p.BuildingGrid[s.Slot];
            var why = g < 0 ? NoPole : p.Share[g] <= 0.001f ? NoPower : p.Share[g] < 0.995f ? Brownout[(int)(p.Share[g] * 100)] : ""; if (s.Why == "" || PowerWords(s.Why)) s.Why = why;
        }
    }

    private const string NoPole = "No power: no pole reaches it", NoPower = "No power: the grid gives nothing";
    /// <summary>"Too little power: 0%" .. "100%", made once so the half-second step allocates nothing.</summary>
    private static readonly string[] Brownout = Enumerable.Range(0, 101).Select(n => $"Too little power: {n}%").ToArray();
    private static bool PowerWords(string why) => why.StartsWith("No power", StringComparison.Ordinal) || why.StartsWith("Too little power", StringComparison.Ordinal);

    private float KwOf(Purpose p) => p switch { Purpose.ElectricMine => _d.Works.ElectricMine.Kw, Purpose.ElectricFurnace => _d.Works.ElectricFurnace.Kw, Purpose.AdvancedFurnace => _d.Works.AdvancedFurnace?.Kw ?? 0, Purpose.Fence => _d.Fence.Kw, _ => 0 };

    /// <summary>The sonic fence asks for fence.kw at each of its posts, on the grid there. Its building's grid is that of the first post a pole reaches.</summary>
    private void FenceDemand(Structure s)
    {
        var p = P; var n = FencePosts(s); var kw = KwOf(Purpose.Fence); for (var k = 0; k < n; k++)
        {
            var at = FencePost(s, k, n); var g = GridTouching(at.X, at.Y, 0.6f, 0.6f); if (g < 0) continue; p.Demand[g] += kw; if (p.BuildingGrid[s.Slot] < 0) p.BuildingGrid[s.Slot] = g;
        }
    }
    /// <summary>How many thump posts a fence line has: one every fence.poleEvery metres, both ends included. For the fence track as for the power step.</summary>
    internal int FencePosts(Structure s) => Math.Max(2, (int)MathF.Ceiling(s.Long / MathF.Max(1, _d.Fence.PoleEvery) - 0.001f) + 1);
    /// <summary>Where post k of n of a fence line stands.</summary>
    internal Vector2 FencePost(Structure s, int k, int n) => LineStart(s) + Along(s) * (s.Long * k / Math.Max(1, n - 1));

    /// <summary>Half the width and depth of a building's footprint along x and z, turned as it stands.</summary>
    private (float X, float Z) Extent(Structure s) { var d = KindOf(s); var (sy, cy) = MathF.SinCos(s.Yaw); float c = MathF.Abs(cy), n = MathF.Abs(sy); return (d.HalfWide * c + d.HalfDeep * n, d.HalfWide * n + d.HalfDeep * c); }

    // ---- Poles

    /// <summary>Outlines of poles rise by themselves in their build seconds (their war.json row), then stand and join the grid.</summary>
    private void RisePoles(float dt)
    {
        var p = P; for (var i = 0; i < p.PoleN; i++)
        {
            if (!p.PoleUsed[i] || p.PoleUp[i]) continue; if (_poleUnpaid[i]) { if (_tick % ISimView.TicksPerSecond != 0 || !Pay(Side.Humans, _d.Buildings[p.PoleKind[i]].Cost)) continue; _poleUnpaid[i] = false; } /* Build 5 (item 9): a pole rises once it is paid */ var seconds = _d.Buildings[p.PoleKind[i]].Seconds; p.PoleBuilt[i] = seconds <= 0 ? 1 : MathF.Min(1, p.PoleBuilt[i] + dt / seconds);
            if (p.PoleBuilt[i] >= 1) { p.PoleUp[i] = true; p.Version++; }
        }
    }

    private static int CellOf(float v) => (int)MathF.Floor(v / PowerNet.Cell);
    private static int Bucket(int cx, int cz) => (int)((uint)(cx * 73856093 ^ cz * 19349663) & (PowerNet.Buckets - 1));

    /// <summary>The poles (standing ones only, if asked) whose middle lies within r along x and z of a place, as many as fit. No allocation.</summary>
    private int PolesNear(float x, float z, float r, Span<int> into, bool standing)
    {
        var p = P; var n = 0; int x0 = CellOf(x - r), x1 = CellOf(x + r), z0 = CellOf(z - r), z1 = CellOf(z + r); Span<int> seen = stackalloc int[64]; var seenN = 0;
        for (var cz = z0; cz <= z1; cz++) for (var cx = x0; cx <= x1; cx++)
        {
            var b = Bucket(cx, cz); var again = false; for (var k = 0; k < seenN; k++) if (seen[k] == b) { again = true; break; } if (again) continue; if (seenN < seen.Length) seen[seenN++] = b;
            for (var i = p.Head[b]; i >= 0; i = p.Next[i])
            {
                if (!p.PoleUsed[i] || standing && !p.PoleUp[i] || MathF.Abs(p.PoleX[i] - x) > r || MathF.Abs(p.PoleZ[i] - z) > r) continue; if (n < into.Length) into[n++] = i;
            }
        }
        return n;
    }

    /// <summary>The grid whose standing poles' supply squares touch a footprint (its middle and half extents along x and z), or -1.</summary>
    private int GridTouching(float x, float z, float ex, float ez)
    {
        var p = P; if (p.GridN == 0) return -1; Span<int> near = stackalloc int[96]; var n = PolesNear(x, z, MathF.Max(ex, ez) + MostSupplyHalf, near, true);
        for (var k = 0; k < n; k++) { var i = near[k]; var g = p.PoleGrid[i]; if (g < 0) continue; var h = SupplyHalf(i); if (MathF.Abs(p.PoleX[i] - x) <= ex + h && MathF.Abs(p.PoleZ[i] - z) <= ez + h) return g; }
        return -1;
    }

    /// <summary>The buckets made again from the poles there are (after one is taken down).</summary>
    private void Rehash()
    {
        var p = P; Array.Fill(p.Head, -1); Array.Fill(p.Next, -1);
        for (var i = 0; i < p.PoleN; i++) { if (!p.PoleUsed[i]) continue; var b = Bucket(CellOf(p.PoleX[i]), CellOf(p.PoleZ[i])); p.Next[i] = p.Head[b]; p.Head[b] = i; }
    }

    /// <summary>Grids formed again: standing poles within each other's wire reach are one grid (PowerGrid's union of roots); wires are drawn to at most power.wiresAPole of them.
    /// Only when a pole was added or lost.</summary>
    private void FormGrids()
    {
        var p = P; p.FormedVersion = p.Version; p.LinkN = 0; p.GridN = 0; Array.Clear(p.GridPoles); Array.Clear(p.Asked); var most = Math.Clamp(_d.Power.WiresAPole, 1, 255);
        for (var i = 0; i < p.PoleN; i++) { p.Up[i] = i; p.Named[i] = -1; p.PoleWires[i] = 0; p.PoleGrid[i] = -1; }
        Span<int> near = stackalloc int[128];
        for (var i = 0; i < p.PoleN; i++)
        {
            if (!p.PoleUsed[i] || !p.PoleUp[i]) continue; var wi = Wire(i); var n = PolesNear(p.PoleX[i], p.PoleZ[i], wi, near, true);
            for (var k = 0; k < n; k++)
            {
                var j = near[k]; if (j <= i) continue; var reach = MathF.Min(wi, Wire(j)); float dx = p.PoleX[j] - p.PoleX[i], dz = p.PoleZ[j] - p.PoleZ[i]; if (dx * dx + dz * dz > reach * reach) continue;
                PowerGrid.Join(p.Up, i, j); if (p.LinkN < PowerNet.Links && p.PoleWires[i] < most && p.PoleWires[j] < most) { p.LinkA[p.LinkN] = i; p.LinkB[p.LinkN] = j; p.LinkN++; p.PoleWires[i]++; p.PoleWires[j]++; }
            }
        }
        for (var i = 0; i < p.PoleN; i++)
        {
            if (!p.PoleUsed[i] || !p.PoleUp[i]) continue; var r = PowerGrid.Root(p.Up, i); if (p.Named[r] == -1) p.Named[r] = p.GridN < PowerNet.Grids ? p.GridN++ : -2; var g = p.Named[r];
            p.PoleGrid[i] = g >= 0 ? g : -1; if (g >= 0) { p.GridPoles[g]++; p.Share[g] = 1; }
        }
    }

    /// <summary>Where poles go for a build order: one at X, Z, or a line from X, Z to ToX, ToZ spaced at the pole's wire reach (both ends included), as many as fit.</summary>
    public static int PolesAlong(Vector2 a, Vector2 b, float spacing, Span<Vector2> into)
    {
        if (into.Length == 0) return 0; var len = Vector2.Distance(a, b); if (len < 1) { into[0] = a; return 1; } var n = Math.Min(into.Length - 1, Math.Max(1, (int)MathF.Ceiling(len / MathF.Max(0.5f, spacing) - 0.001f)));
        for (var k = 0; k <= n; k++) into[k] = Vector2.Lerp(a, b, k / (float)n); return n + 1;
    }
    /// <summary>The spacing of a dragged line of poles of this kind: a little under its wire reach, so each links to the next.</summary>
    public float PoleSpacing(int kind) => (uint)kind < (uint)_d.Buildings.Length ? MathF.Max(0.5f, PoleOf(SizeOf(_d.Buildings[kind])).Wire) * 0.98f : 10;

    /// <summary>The places of a pole order and how many of them are new (a place within a metre of a pole that is there already uses that pole; its place is NaN).</summary>
    private int PolePlaces(in Told o, BattleData.BuildingData d, Span<Vector2> at, out int fresh)
    {
        var n = PolesAlong(new(o.X, o.Z), new(o.ToX, o.ToZ), PoleSpacing(o.What), at); fresh = 0; Span<int> near = stackalloc int[4];
        for (var k = 0; k < n; k++) { if (PolesNear(at[k].X, at[k].Y, 1, near, false) > 0) at[k] = new Vector2(float.NaN); else fresh++; } return n;
    }

    private int FreePoles() { var p = P; var n = PoleLimit - p.PoleN; for (var i = 0; i < p.PoleN; i++) if (!p.PoleUsed[i]) n++; return Math.Max(0, n); }
    private static Cost Times(in Cost c, int n) => new(c.Iron * n, c.Copper * n, c.Coal * n, c.Food * n);

    /// <summary>Whether poles can go where the order says (unlocking was asked before): not too long, not in water, room for them, and the price of the new ones.</summary>
    private BuildGuess CanPole(in Told o, BattleData.BuildingData d)
    {
        Span<Vector2> at = stackalloc Vector2[LineMost]; var len = Vector2.Distance(new(o.X, o.Z), new(o.ToX, o.ToZ)); var n = PolePlaces(o, d, at, out var fresh); var pay = CanPay(d.Whose, Times(d.Cost, fresh));
        BuildGuess No(string why) => new(false, why, -1, d.Seconds, pay);
        if (len > _d.Builders.Longest) return No($"Too long: at most {_d.Builders.Longest:0} m"); if (fresh == 0) return No("A pole stands there already"); if (fresh > FreePoles()) return No($"Most poles: {PoleLimit}");
        for (var k = 0; k < n; k++) if (!float.IsNaN(at[k].X) && Wet(at[k].X, at[k].Y)) return No("Not in the water");
        return new BuildGuess(true, "", -1, d.Seconds, pay);
    }

    /// <summary>Puts the poles of a build order down as outlines; they rise by themselves. One thread.</summary>
    private void PlacePoles(in Told o, BattleData.BuildingData d)
    {
        Span<Vector2> at = stackalloc Vector2[LineMost]; var n = PolePlaces(o, d, at, out var fresh); if (fresh == 0 || fresh > FreePoles()) return; // Build 5 (item 9): nothing paid now; each pole is paid when it starts to rise (RisePoles)
        for (var k = 0; k < n; k++) if (!float.IsNaN(at[k].X) && AddPole(o.What, at[k].X, at[k].Y, 0) is >= 0 and var i) _poleUnpaid[i] = !Free(d.Cost);
    }

    /// <summary>A pole in the first free slot: an outline (built 0) or standing (1). -1: no room.</summary>
    private int AddPole(int kind, float x, float z, float built)
    {
        var p = P; var i = -1; for (var k = 0; k < p.PoleN; k++) if (!p.PoleUsed[k]) { i = k; break; } if (i < 0) { if (p.PoleN >= PoleLimit) return -1; i = p.PoleN++; }
        p.PoleUsed[i] = true; p.PoleX[i] = x; p.PoleZ[i] = z; p.PoleKind[i] = kind; p.PoleSize[i] = SizeOf(_d.Buildings[kind]); p.PoleSide[i] = Side.Humans; p.PoleBuilt[i] = Math.Clamp(built, 0, 1);
        p.PoleUp[i] = built >= 1; p.PoleGrid[i] = -1; p.PoleWires[i] = 0; var b = Bucket(CellOf(x), CellOf(z)); p.Next[i] = p.Head[b]; p.Head[b] = i; if (p.PoleUp[i]) p.Version++; return i;
    }

    /// <summary>The pole nearest a place (within 3 m) is taken down: its price back as for a building (all of it for an outline). One thread.</summary>
    private void TakeDownPoleAt(float x, float z)
    {
        var p = P; Span<int> near = stackalloc int[16]; var n = PolesNear(x, z, 3, near, false); var best = -1; var bd = float.MaxValue;
        for (var k = 0; k < n; k++) { var i = near[k]; var d2 = (p.PoleX[i] - x) * (p.PoleX[i] - x) + (p.PoleZ[i] - z) * (p.PoleZ[i] - z); if (d2 < bd) { bd = d2; best = i; } }
        if (best < 0) return; if (!_poleUnpaid[best]) PayBack(Side.Humans, _d.Buildings[p.PoleKind[best]].Cost, p.PoleUp[best] ? _d.Builders.TakenDown : 1); CutPole(best); // Build 5: a pole never paid gives nothing back
    }

    /// <summary>A pole is gone (taken down, or broken): its grid is formed again at the next half second.</summary>
    private void CutPole(int i) { var p = P; if (!p.PoleUsed[i]) return; _poleUnpaid[i] = false; _poleDoomed[i] = false; var stood = p.PoleUp[i]; p.PoleUsed[i] = false; p.PoleUp[i] = false; p.PoleBuilt[i] = 0; p.PoleGrid[i] = -1; Rehash(); if (stood) p.Version++; }

    /// <summary>Breaks every pole within r of a blast (for BreakWorks, the belt-bugs track): their grids split at the next half second. How many fell.</summary>
    internal int CutPolesNear(float x, float z, float r)
    {
        if (_w is null) return 0; var p = P; Span<int> near = stackalloc int[64]; var n = PolesNear(x, z, r, near, false); var cut = 0;
        for (var k = 0; k < n; k++) { var i = near[k]; if ((p.PoleX[i] - x) * (p.PoleX[i] - x) + (p.PoleZ[i] - z) * (p.PoleZ[i] - z) > r * r) continue; CutPole(i); cut++; } return cut;
    }

    /// <summary>The ground there is a lake or a river.</summary>
    private bool Wet(float x, float z) { if (_field.Land is not { } e) return false; e.Land.Sample(x, z, out var k); return k.Water > 0.5f; }

    /// <summary>An offshore pump stands on the shore: the ring just round its footprint is partly a lake or a river and partly dry land (not out in the water, not inland).</summary>
    private bool Shore(BattleData.BuildingData d, float x, float z)
    {
        var r = MathF.Max(d.HalfWide, d.HalfDeep) + 1.5f; bool wet = false, dry = !Wet(x, z);
        for (var k = 0; k < 16; k++) { var (s, c) = MathF.SinCos(k * MathF.Tau / 16); if (Wet(x + s * r, z + c * r)) wet = true; else dry = true; } return wet && dry;
    }

    /// <summary>Two steam pieces would overlap (the new one at x, z turned yaw, and one there already): they may stand side by side, so that they join by touching.</summary>
    private bool SteamOverlaps(BattleData.BuildingData d, float x, float z, float yaw, Structure s)
    {
        var (sy, cy) = MathF.SinCos(yaw); float c = MathF.Abs(cy), n = MathF.Abs(sy), ax = d.HalfWide * c + d.HalfDeep * n, az = d.HalfWide * n + d.HalfDeep * c; var (bx, bz) = Extent(s);
        return MathF.Abs(x - s.X) < ax + bx + 0.25f && MathF.Abs(z - s.Z) < az + bz + 0.25f;
    }

    // ---- The steam chain

    /// <summary>Steam nets formed again when the standing pumps, pipes, boilers and engines changed: pieces that touch, or a pipe that reaches them, are one net.</summary>
    private void FormSteam()
    {
        var p = P; var w = _w!; var sig = 17; var count = 0;
        foreach (var s in w.Buildings) if (s.Side == Side.Humans && s.Stands && SteamKind(KindOf(s).Does)) { sig = sig * 31 + s.Number; count++; }
        sig = sig * 31 + count; if (sig == p.SteamSig) return; p.SteamSig = sig; p.SteamN = 0;
        foreach (var s in w.Buildings) { if (p.SteamN >= PowerNet.Steam) break; if (s.Side != Side.Humans || !s.Stands || !SteamKind(KindOf(s).Does)) continue; p.SteamBuilding[p.SteamN] = s.Number; p.SteamSlot[p.SteamN] = s.Slot; p.SteamGrid[p.SteamN] = -1; p.SteamN++; }
        var n = p.SteamN; for (var k = 0; k < n; k++) { p.Up[k] = k; p.Named[k] = -1; }
        for (var a = 0; a < n; a++) for (var b = a + 1; b < n; b++) if (Touch(w.Buildings[p.SteamSlot[a]], w.Buildings[p.SteamSlot[b]])) PowerGrid.Join(p.Up, a, b);
        p.SteamNets = 0; for (var k = 0; k < n; k++) { var r = PowerGrid.Root(p.Up, k); if (p.Named[r] < 0) p.Named[r] = p.SteamNets++; p.SteamNet[k] = p.Named[r]; }
    }

    /// <summary>Two pieces of the steam chain are joined: their footprints lie within power.joins metres of each other (building keeps a little ground clear round what stands,
    /// so side by side is a gap of a metre or two), or a pipe comes that near the other's footprint, or two pipes meet.</summary>
    private bool Touch(Structure a, Structure b)
    {
        var pa = KindOf(a).Does == Purpose.Pipe; var pb = KindOf(b).Does == Purpose.Pipe; var j = MathF.Max(0, _d.Power.Joins);
        if (pa && pb) { Vector2 a0 = LineStart(a), a1 = a0 + Along(a) * a.Long, b0 = LineStart(b), b1 = b0 + Along(b) * b.Long; return MathF.Min(MathF.Min(Off(a0, b0, b1), Off(a1, b0, b1)), MathF.Min(Off(b0, a0, a1), Off(b1, a0, a1))) <= 1.5f; }
        if (pa || pb)
        {
            var pipe = pa ? a : b; var box = pa ? b : a; var (ex, ez) = Extent(box); var p0 = LineStart(pipe); var p1 = p0 + Along(pipe) * pipe.Long; var mid = new Vector2(box.X, box.Z);
            var ab = p1 - p0; var l2 = ab.LengthSquared(); var q = l2 < 1e-6f ? p0 : p0 + ab * Math.Clamp(Vector2.Dot(mid - p0, ab) / l2, 0, 1);
            return MathF.Min(ToBox(q, mid, ex, ez), MathF.Min(ToBox(p0, mid, ex, ez), ToBox(p1, mid, ex, ez))) <= j;
        }
        var (ax, az) = Extent(a); var (bx, bz) = Extent(b); return MathF.Abs(a.X - b.X) <= ax + bx + j && MathF.Abs(a.Z - b.Z) <= az + bz + j;
    }
    /// <summary>How far a point is from a footprint (its middle and half extents along x and z); 0 inside.</summary>
    private static float ToBox(Vector2 p, Vector2 mid, float ex, float ez) { float dx = MathF.Max(0, MathF.Abs(p.X - mid.X) - ex), dz = MathF.Max(0, MathF.Abs(p.Y - mid.Y) - ez); return MathF.Sqrt(dx * dx + dz * dz); }
    /// <summary>How far a point is from a stretch.</summary>
    private static float Off(Vector2 p, Vector2 a, Vector2 b) { var ab = b - a; var l2 = ab.LengthSquared(); var t = l2 < 1e-6f ? 0 : Math.Clamp(Vector2.Dot(p - a, ab) / l2, 0, 1); return Vector2.Distance(p, a + ab * t); }

    /// <summary>Half a second of the steam chain: pumps give water, boilers with coal turn it into steam as far as their heat goes, engines turn steam into kW on their pole's grid,
    /// then every grid's share is worked out and the engines (and the boilers behind them, and their coal) work as hard as the grid asks.</summary>
    private void Steam(float dt)
    {
        var p = P; var w = _w!; var pump = _d.Power.OffshorePump ?? Pump0; var boil = _d.Power.Boiler ?? Boiler0; var engine = _d.Power.SteamEngine ?? Engine0;
        for (var k = 0; k < p.SteamNets; k++) { p.NetWater[k] = p.NetBoil[k] = p.NetEngine[k] = p.NetUsed[k] = p.NetRatio[k] = 0; p.NetBoilers[k] = p.NetHas[k] = 0; }
        for (var k = 0; k < p.SteamN; k++)
        {
            var s = SteamAt(k); if (s is null) continue; var net = p.SteamNet[k]; switch (KindOf(s).Does)
            {
                case Purpose.Pump: p.NetWater[net] += pump.Water * dt; p.NetHas[net] |= 1; break;
                case Purpose.Boiler: p.NetHas[net] |= 2; if (s.Work > 0 || s.Has[(int)Good.Coal] > 0) { p.NetBoil[net] += boil.Steam * dt; p.NetBoilers[net]++; } break;
                case Purpose.SteamEngine: { p.NetHas[net] |= 4; var (ex, ez) = Extent(s); var g = GridTouching(s.X, s.Z, ex, ez); p.SteamGrid[k] = g; if (g >= 0) p.NetEngine[net] += engine.Steam * dt; break; }
            }
        }
        for (var k = 0; k < p.SteamNets; k++) { var steam = MathF.Min(p.NetWater[k], p.NetBoil[k]); p.NetRatio[k] = p.NetEngine[k] > 0 ? MathF.Min(1, steam / p.NetEngine[k]) : 0; }
        for (var k = 0; k < p.SteamN; k++) if (SteamAt(k) is { } s && KindOf(s).Does == Purpose.SteamEngine && p.SteamGrid[k] >= 0) p.Supply[p.SteamGrid[k]] += engine.Kw * p.NetRatio[p.SteamNet[k]];
        for (var g = 0; g < p.GridN; g++) p.Share[g] = PowerGrid.Share(p.Supply[g], p.Demand[g]);
        for (var k = 0; k < p.SteamN; k++) // engines: as hard as their grid asks
        {
            if (SteamAt(k) is not { } s || KindOf(s).Does != Purpose.SteamEngine) continue; var net = p.SteamNet[k]; var g = p.SteamGrid[k]; var ratio = p.NetRatio[net];
            var load = g >= 0 ? PowerGrid.Load(p.Demand[g], p.Supply[g]) : 0; p.NetUsed[net] += engine.Steam * dt * ratio * load; s.Busy = ratio * load;
            s.Why = g < 0 ? "No pole reaches it: put a pole beside it" : (p.NetHas[net] & 2) == 0 ? "No steam: join a boiler by pipe" : ratio <= 0 ? "No steam" : "";
        }
        for (var k = 0; k < p.SteamN; k++) // boilers burn coal by the steam that was used; pumps and pipes work by the water that went
        {
            if (SteamAt(k) is not { } s) continue; var net = p.SteamNet[k]; switch (KindOf(s).Does)
            {
                case Purpose.Boiler:
                {
                    var fed = s.Work > 0 || s.Has[(int)Good.Coal] > 0; if (!fed) { s.Busy = 0; s.Why = WaitingFor[(int)Good.Coal]; break; }
                    var each = p.NetBoilers[net] > 0 ? p.NetUsed[net] / p.NetBoilers[net] : 0; s.Busy = Math.Clamp(each / MathF.Max(0.001f, boil.Steam * dt), 0, 1); s.Work -= s.Busy * boil.Kw * dt; // kJ of heat
                    while (s.Work <= 0 && s.Has[(int)Good.Coal] > 0) { s.Has[(int)Good.Coal]--; w.Out[1, (int)Good.Coal]++; s.Work += MathF.Max(1, _d.Works.CoalKj); }
                    s.Why = (p.NetHas[net] & 1) == 0 ? "No water: join an offshore pump by pipe" : (p.NetHas[net] & 4) == 0 ? "No steam engine joined to it" : ""; break;
                }
                case Purpose.Pump: s.Busy = p.NetWater[net] > 0 ? Math.Clamp(p.NetUsed[net] / p.NetWater[net], 0, 1) : 0; s.Why = (p.NetHas[net] & 2) == 0 ? "Join it to a boiler by pipe" : ""; break;
                case Purpose.Pipe: s.Busy = p.NetWater[net] > 0 ? Math.Clamp(p.NetUsed[net] / p.NetWater[net], 0, 1) : 0; break;
            }
        }
    }
    private static readonly BattleData.PumpData Pump0 = new(); private static readonly BattleData.BoilerData Boiler0 = new(); private static readonly BattleData.EngineData Engine0 = new();

    /// <summary>The building of steam piece k, if it still stands (its place may have gone to another since the nets were formed).</summary>
    private Structure? SteamAt(int k) { var p = P; var all = _w!.Buildings; var slot = p.SteamSlot[k]; if ((uint)slot >= (uint)all.Count) return null; var s = all[slot]; return s.Number == p.SteamBuilding[k] && s.Stands ? s : null; }

    // ---- What the player sees (IWar)

    public int CopyPoles(Span<PowerPoleView> into)
    {
        if (_w is null) return 0; var p = P; var n = 0; for (var i = 0; i < p.PoleN && n < into.Length; i++) if (p.PoleUsed[i]) into[n++] = new PowerPoleView(i, p.PoleX[i], p.PoleZ[i], p.PoleSize[i], p.PoleGrid[i], p.PoleWires[i], p.PoleBuilt[i]); return n;
    }
    public int CopyPowerLinks(Span<PowerLink> into) { if (_w is null) return 0; var p = P; var n = Math.Min(p.LinkN, into.Length); for (var k = 0; k < n; k++) into[k] = new PowerLink(p.LinkA[k], p.LinkB[k]); return n; }
    public int CopyGrids(Span<PowerView> into) { if (_w is null) return 0; var p = P; var n = Math.Min(p.GridN, into.Length); for (var g = 0; g < n; g++) into[g] = new PowerView(g, p.Supply[g], p.Demand[g], p.Share[g], p.GridPoles[g]); return n; }
    public int CopySteam(Span<SteamPiece> into)
    {
        if (_w is null) return 0; var p = P; var n = 0; for (var k = 0; k < p.SteamN && n < into.Length; k++) if (SteamAt(k) is { } s) into[n++] = new SteamPiece(s.Number, KindOf(s).Does, s.Busy); return n;
    }
    /// <summary>The grid a building is on now (-1: none): a steam engine by the grid it feeds, a powered building by its own footprint.</summary>
    public int GridOf(int building)
    {
        if (_w is null || Find(building) is not { } s) return -1; var p = P; for (var k = 0; k < p.SteamN; k++) if (p.SteamBuilding[k] == building) return p.SteamGrid[k];
        return (uint)s.Slot < (uint)p.BuildingGrid.Length ? p.BuildingGrid[s.Slot] : -1;
    }
}
