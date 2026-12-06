using System.Numerics;
using Dirtside.Sim.Factory;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// Build 4 yards (item 8, stages 3-4; the owner: "a Factorio-style production chain", "handle items on the belts in the same way factorio does ... so we can remain performant").
// A yard is a square of grid (works.json yards.cells cells of 1.5 m: 768 m) with the old colony's factory in it, used as it was wherever it could be: Factory.Map and Factory.Works.
// Belts are Works belts: runs of up to 32 tiles, each lane keeping the gaps between its items, not their places (Factorio's own method), so items moving together cost nothing each.
// Arms are Works arms: asleep on a timing wheel until something may be there. Belts and arms live only in the yard, not as war buildings (they would blow the 1,200 limit).
// Every war building in a yard (electric mine and furnace, hand furnace, boiler, supply depot, works, the ship) is also a store of the yard over its own Has[] (and Going, Coming):
// one number, two readers, so arms and trucks both use it. The machines themselves stay war buildings (health, Engineers, words, ruins, saves as before).
// Belts and arms ask the war's power net (BattleSim.War.Power.cs) every half second, by run and by arm; Works' own posts are not used. Engineers build each ghost.
// The first grid piece founds a yard centred on it; yards never overlap; belts never cross a yard's edge (trucks join yards).
// Why Factory/Blueprint.cs is not used: it is the colony's town planner, which lays out a whole town by itself on a dense map. Here the player lays out the yard, as in Factorio.
public sealed partial class BattleSim
{
    /// <summary>What <see cref="OrderKind.Remove"/> carries in What, with Group -1, to take up the belts and arms on the cells from X, Z to ToX, ToZ (a yard's take-up tool).</summary>
    public const int TakeUpGrid = 2;
    /// <summary>Most tiles one belt order lays (one straight piece).</summary>
    private const int PieceMost = 256;
    /// <summary>A yard's cell, in metres (the factory's tile).</summary>
    private const float YardCell = Factory.Map.Tile;

    private YardBook Y => _w!.Yards;
    private int YardCells => Math.Clamp(_d.Works.Yards.Cells, 16, 4096);
    private int YardsMost => Math.Clamp(_d.Works.Yards.Most, 0, YardBook.Most);
    private static bool OnGrid(Purpose p) => p is Purpose.Belt or Purpose.Arm or Purpose.ElectricMine or Purpose.ElectricFurnace or Purpose.AdvancedFurnace;
    /// <summary>Lives only in a yard: belts and arms.</summary>
    private static bool GridOnly(Purpose p) => p is Purpose.Belt or Purpose.Arm;
    /// <summary>The order's direction (0 +Z, 1 +X, 2 -Z, 3 -X) as the factory's (0 east, 1 south, 2 west, 3 north), and back: the same sum both ways.</summary>
    private static int Turned(int dir) => (5 - dir) & 3;
    /// <summary>The order's direction nearest a yaw.</summary>
    private static int QuarterOf(float yaw) => ((int)MathF.Round(yaw / (MathF.PI / 2)) % 4 + 4) % 4;

    // ---- Where yards are

    /// <summary>The yard whose square holds a place, or -1.</summary>
    private int YardAt(float x, float z) { var y = Y; for (var k = 0; k < y.Count; k++) { ref var r = ref y.Yards[k]; if (r.Used && MathF.Abs(x - r.X) < r.Half && MathF.Abs(z - r.Z) < r.Half) return k; } return -1; }
    private YardGrid? Grid(int yard) => (uint)yard < (uint)YardBook.Most ? Y.Grids[yard] : null;
    private (float X, float Z) Corner(int yard) { ref var r = ref Y.Yards[yard]; return (r.X - r.Half, r.Z - r.Half); }
    /// <summary>The middle of a cell of a yard, in metres.</summary>
    private Vector2 CellMid(int yard, int cx, int cz) { var (x0, z0) = Corner(yard); return new(x0 + (cx + 0.5f) * YardCell, z0 + (cz + 0.5f) * YardCell); }

    /// <summary>Where a new yard holding a place would go: centred on it (on the 1.5 m grid), or, if that overlaps a yard, the square beside that yard that holds it. False: none fits.</summary>
    private bool CanFound(float x, float z, out Vector2 centre, out string why)
    {
        var y = Y; centre = default; why = ""; var used = 0; for (var k = 0; k < y.Count; k++) if (y.Yards[k].Used) used++;
        if (used >= YardsMost) { why = $"Most yards: {YardsMost}. Build inside one"; return false; }
        var half = YardCells * YardCell / 2; var c = new Vector2(MathF.Round(x / YardCell) * YardCell, MathF.Round(z / YardCell) * YardCell);
        if (Free(c)) { centre = c; return true; }
        for (var k = 0; k < y.Count; k++)
        {
            ref var r = ref y.Yards[k]; if (!r.Used) continue; var step = r.Half + half;
            var b = new Vector2(r.X + MathF.Round((x - r.X) / step) * step, r.Z + MathF.Round((z - r.Z) / step) * step);
            if (MathF.Abs(x - b.X) < half && MathF.Abs(z - b.Y) < half && Free(b)) { centre = b; return true; }
        }
        why = "Too near another yard: build inside it"; return false;
        bool Free(Vector2 p) { for (var k = 0; k < y.Count; k++) { ref var r = ref y.Yards[k]; if (r.Used && MathF.Abs(p.X - r.X) < r.Half + half - 0.01f && MathF.Abs(p.Y - r.Z) < r.Half + half - 0.01f) return false; } return true; }
    }

    /// <summary>A yard is founded there (its grid and works made; the clock and catalog with the first), and the war's buildings standing in its square are taken in. One thread.</summary>
    private int FoundYard(Vector2 centre)
    {
        var y = Y; var k = -1; for (var i = 0; i < y.Count; i++) if (!y.Yards[i].Used) { k = i; break; } if (k < 0) { if (y.Count >= YardBook.Most) return -1; k = y.Count++; }
        var cells = YardCells; y.World ??= new World(1, _g.Half); y.Cat ??= Catalog.ForWar(Enum.GetNames<Good>(), _d.Works.Arm.Swing);
        y.Yards[k] = new Yard { Number = k + 1, X = centre.X, Z = centre.Y, Half = cells * YardCell / 2, Side = Side.Humans, Used = true }; y.Grids[k] = new YardGrid(y.World, y.Cat, cells);
        foreach (var s in _w!.Buildings) TakeIn(s); Tell(NewsKind.Good, "A yard is marked out: belts and inserters go on its grid", centre.X, centre.Y); return k;
    }

    /// <summary>Where a building goes in a yard: the yard (-1: founded at Centre), its middle and yaw on the grid, and its cells.</summary>
    private readonly record struct YardSpot(int Yard, float X, float Z, float Yaw, int CX, int CZ, int W, int H, Vector2 Centre);

    /// <summary>A grid kind's order (electric mine, electric furnace): snapped to the cells of a yard and turned N, E, S or W by the order's Dir. Other buildings keep their free
    /// place and angle (a trench, a bunker, a mine), and are taken into a yard as they stand (<see cref="TakeIn"/>).
    /// Null: not a grid kind. "": on the grid (<paramref name="at"/>). Else why it can't: a grid kind needs a yard, which may be founded here.</summary>
    private string? Snap(in Told o, BattleData.BuildingData d, out YardSpot at)
    {
        at = default; if (_w is null || d.Whose != Side.Humans || !OnGrid(d.Does) || GridOnly(d.Does) || d.HalfWide <= 0) return null; var k = YardAt(o.X, o.Z); Vector2 c; float half;
        if (k >= 0) { c = new(Y.Yards[k].X, Y.Yards[k].Z); half = Y.Yards[k].Half; } else { if (!CanFound(o.X, o.Z, out c, out var why)) return why; half = YardCells * YardCell / 2; }
        var od = o.Dir & 3; float ex = (od & 1) == 0 ? d.HalfWide : d.HalfDeep, ez = (od & 1) == 0 ? d.HalfDeep : d.HalfWide;
        int w = Math.Max(1, (int)MathF.Round(2 * ex / YardCell)), h = Math.Max(1, (int)MathF.Round(2 * ez / YardCell)); float left = c.X - half, top = c.Y - half;
        int cx = (int)MathF.Round((o.X - left) / YardCell - w / 2f), cz = (int)MathF.Round((o.Z - top) / YardCell - h / 2f); var cells = (int)MathF.Round(2 * half / YardCell);
        if (cx < 1 || cz < 1 || cx + w >= cells || cz + h >= cells) return "Too near the edge of the yard";
        if (k >= 0 && Grid(k) is { } g && !g.Map.Clear(cx, cz, w, h)) return "Something of the yard stands there";
        at = new YardSpot(k, left + (cx + w / 2f) * YardCell, top + (cz + h / 2f) * YardCell, od * MathF.PI / 2, cx, cz, w, h, c); return "";
    }

    /// <summary>A building that keeps its free place, put down in a yard: whether belts, arms or the yard's buildings stand on the cells under it (its box along x and z).</summary>
    private bool YardBlocked(BattleData.BuildingData d, float x, float z, float yaw)
    {
        var k = YardAt(x, z); if (Grid(k) is not { } g || Lined(d) || d.HalfWide <= 0) return false; var (sy, cy) = MathF.SinCos(yaw); float c = MathF.Abs(cy), n = MathF.Abs(sy), ex = d.HalfWide * c + d.HalfDeep * n, ez = d.HalfWide * n + d.HalfDeep * c;
        var (x0, z0) = Corner(k); int ax = (int)MathF.Round((x - ex - x0) / YardCell), az = (int)MathF.Round((z - ez - z0) / YardCell), bx = (int)MathF.Round((x + ex - x0) / YardCell), bz = (int)MathF.Round((z + ez - z0) / YardCell);
        for (var j = Math.Max(0, az); j < Math.Min(g.Map.N, Math.Max(bz, az + 1)); j++) for (var i = Math.Max(0, ax); i < Math.Min(g.Map.N, Math.Max(bx, ax + 1)); i++) if (g.Map.Top[g.Map.At(i, j)] != 0) return true;
        return false;
    }

    /// <summary>A building is a store of that yard now.</summary>
    private bool InYard(Structure s, int yard) { var y = Y; var slot = s.Slot; return (uint)slot < (uint)y.Number.Length && y.YardOf[slot] == yard && y.Number[slot] == s.Number && y.ThingOf[slot] >= 0; }

    // ---- War buildings as stores of a yard

    /// <summary>A building of ours whose middle lies in a yard becomes a store of it (its tiles taken; it opens once the building stands). Nothing if it is in one already, or is a line.</summary>
    private void TakeIn(Structure s)
    {
        var y = Y; var slot = s.Slot; if ((uint)slot >= (uint)y.Number.Length || y.ThingOf[slot] >= 0 && y.Number[slot] == s.Number) return; var d = KindOf(s);
        if (s.Side != Side.Humans || s.Ruin || Lined(d) || GridOnly(d.Does) || d.HalfWide <= 0) return; var k = YardAt(s.X, s.Z); if (Grid(k) is not { } g) return;
        var (ex, ez) = Extent(s); var (x0, z0) = Corner(k); int cx = (int)MathF.Round((s.X - ex - x0) / YardCell), cz = (int)MathF.Round((s.Z - ez - z0) / YardCell);
        int w = Math.Max(1, (int)MathF.Round((s.X + ex - x0) / YardCell) - cx), h = Math.Max(1, (int)MathF.Round((s.Z + ez - z0) / YardCell) - cz);
        if (y.ThingOf[slot] >= 0) Let(slot); y.Number[slot] = s.Number; y.YardOf[slot] = k; y.ThingOf[slot] = g.Works.Adopt(cx, cz, w, h, Turned(QuarterOf(s.Yaw)), s.Number);
        if (d.Does == Purpose.ElectricMine && s.Patch < 0) s.Patch = PatchAt(s.X, s.Z, d.Reach);
    }
    /// <summary>The store a building place had in a yard is given up (the building fell, was taken down, or its place went to another).</summary>
    private void Let(int slot) { var y = Y; if (Grid(y.YardOf[slot]) is { } g && y.ThingOf[slot] >= 0) g.Works.Remove(y.ThingOf[slot]); y.Number[slot] = y.YardOf[slot] = y.ThingOf[slot] = -1; }

    /// <summary>Once a second: buildings that fell let go of their stores, those that came to stand open them, new ones in a yard are taken in, and each store's shelves are set
    /// (what arms may bring and take: the same rules as the trucks').</summary>
    private void SyncYards()
    {
        var y = Y; var all = _w!.Buildings;
        for (var k = 0; k < y.Number.Length; k++)
        {
            if (y.ThingOf[k] < 0) continue; if (k >= all.Count || all[k].Number != y.Number[k] || all[k].Ruin) { Let(k); continue; } if (Grid(y.YardOf[k]) is not { } g) continue; var s = all[k];
            ref var t = ref g.Works.Things[y.ThingOf[k]]; if (!t.Live && s.Stands) g.Works.FinishStore(y.ThingOf[k], s.Has, s.Going, s.Coming); if (t.Live && t.Slot >= 0) Shelves(s, g.Works.Stores[t.Slot]);
        }
        foreach (var s in all) if (s.Side == Side.Humans && !s.Ruin && ((uint)s.Slot >= (uint)y.ThingOf.Length || y.ThingOf[s.Slot] < 0)) TakeIn(s);
    }

    /// <summary>What an arm may put into a building's store (room by goods: the headquarters and supply depots take anything they keep; a maker what it uses) and take out
    /// (stores give anything; a mine what it digs; a farm food; a maker what it makes).</summary>
    private void Shelves(Structure s, Store st)
    {
        if (st.Room is not { } room || st.Gives is not { } gives) return; var p = KindOf(s).Does; var store = p is Purpose.Headquarters or Purpose.Depot or Purpose.RepairDepot; /* Build 5: the repair depot takes and gives rockets (MostOf) */ var maker = Maker(s); var made = MadeBy(s);
        for (var g = 1; g < WarState.Goods && g < room.Length; g++)
        {
            room[g] = store || maker && InEach(s, (Good)g) > 0 ? Math.Max(0, MostOf(s, (Good)g)) : 0;
            gives[g] = store || (p is Purpose.Mine or Purpose.ElectricMine ? s.Patch >= 0 && DugAt(s) == (Good)g : p == Purpose.Farm ? g == (int)Good.Food : maker && made == (Good)g);
        }
    }

    // ---- Each tick

    /// <summary>Once a tick, from the supply step: every yard's belts, arms and stores move (Works.Step, one thread). Every half second the belts and arms ask the war's power net first,
    /// and diggers in a yard put what they dug on the belt in front of them; every second the buildings are matched to their stores and what the yards gave back goes to the ship.</summary>
    private void StepYards()
    {
        var y = Y; if (y.World is null) return; y.World.Begin(); var half = _tick % 10 == 5; if (_tick % 20 == 3) SyncYards();
        for (var k = 0; k < y.Count; k++)
        {
            if (!y.Yards[k].Used || y.Grids[k] is not { } g) continue; if (half) PowerYard(k, g); g.Works.Step();
            if (_tick % 20 == 3) for (var i = 1; i < WarState.Goods && i < g.Works.Returned.Length; i++) if (g.Works.Returned[i] > 0) { _w!.Ship.Has[i] += g.Works.Returned[i]; g.Works.Returned[i] = 0; }
        }
        if (half) PushOut();
    }

    /// <summary>Half a second of power for a yard: each run of belt asks for its tiles' kW over its box (one pole touching any of it powers the whole run: belt power by run), each arm for
    /// its own; each moves at its grid's share (a run also at the belts' speed). Nothing is allocated.</summary>
    private void PowerYard(int yard, YardGrid g)
    {
        var w = g.Works; var belt = _d.Works.Belt; var arm = _d.Works.Arm; w.ArmTicks = arm.Swing; var (x0, z0) = Corner(yard); var speed = MathF.Max(0, belt.Speed);
        for (var r = 0; r < w.RunSlots; r++)
        {
            if (!w.RunUsed(r)) continue; var (a, b, c, d) = w.RunBox(r); float ex = (c - a + 1) * YardCell / 2, ez = (d - b + 1) * YardCell / 2;
            w.SetRunPower(r, AskOver(x0 + a * YardCell + ex, z0 + b * YardCell + ez, ex, ez, belt.Kw * w.RunTiles(r)) * speed);
        }
        var things = w.Things; foreach (ref var m in w.Arms) { if (m.Gone) continue; ref var t = ref things[m.Thing]; m.Power = AskOver(x0 + (t.X + 0.5f) * YardCell, z0 + (t.Z + 0.5f) * YardCell, YardCell / 2, YardCell / 2, arm.Kw); }
    }

    /// <summary>Asks the grid whose supply square touches a footprint for kW over the next half second (counted into its demand as <see cref="AskPowerAt"/> does); its share now, 0 if none reaches.</summary>
    private float AskOver(float x, float z, float ex, float ez, float kw) { var g = GridTouching(x, z, ex, ez); if (g < 0) return 0; if (kw > 0) P.Asked[g] += kw * 10; return P.Share[g]; }

    /// <summary>Mines and electric mines in a yard put what they dug on the belt in front of them (their outlet side), as much as it takes.</summary>
    private void PushOut()
    {
        var y = Y; var all = _w!.Buildings;
        for (var k = 0; k < y.ThingOf.Length && k < all.Count; k++)
        {
            if (y.ThingOf[k] < 0 || Grid(y.YardOf[k]) is not { } g) continue; var s = all[k]; if (!s.Stands || s.Patch < 0 || KindOf(s).Does is not (Purpose.Mine or Purpose.ElectricMine)) continue;
            var good = (int)DugAt(s); var n = g.Works.PushOut(y.ThingOf[k], good, Math.Min(8, s.Has[good] - s.Going[good])); s.Has[good] -= n;
        }
    }

    // ---- Belts and arms by order (Build with a belt or arm; Remove with TakeUpGrid)

    /// <summary>The cells of a belt or arm order: one straight piece along the longer way from X, Z towards ToX, ToZ (a single cell for an arm, or when they meet), its direction (factory's),
    /// and the yard (-1: one is founded at <paramref name="centre"/>). Returns how many cells, or 0 with why.</summary>
    private int GridCells(in Told o, BattleData.BuildingData d, Span<int> cx, Span<int> cz, out int yard, out Vector2 centre, out int dir, out string why)
    {
        why = ""; centre = default; dir = Turned(o.Dir & 3); yard = YardAt(o.X, o.Z); if (yard < 0 && !CanFound(o.X, o.Z, out centre, out why)) return 0;
        var half = yard >= 0 ? Y.Yards[yard].Half : YardCells * YardCell / 2; float left = (yard >= 0 ? Y.Yards[yard].X : centre.X) - half, top = (yard >= 0 ? Y.Yards[yard].Z : centre.Y) - half;
        int ax = (int)MathF.Floor((o.X - left) / YardCell), az = (int)MathF.Floor((o.Z - top) / YardCell), bx = (int)MathF.Floor((o.ToX - left) / YardCell), bz = (int)MathF.Floor((o.ToZ - top) / YardCell);
        var n = 1; int sx = 0, sz = 0;
        if (d.Does == Purpose.Belt && (ax != bx || az != bz))
        {
            if (Math.Abs(bx - ax) >= Math.Abs(bz - az)) { sx = Math.Sign(bx - ax); n = Math.Abs(bx - ax) + 1; dir = sx > 0 ? 0 : 2; } else { sz = Math.Sign(bz - az); n = Math.Abs(bz - az) + 1; dir = sz > 0 ? 1 : 3; }
        }
        var most = Math.Min(Math.Min(cx.Length, cz.Length), Math.Max(1, (int)(_d.Builders.Longest / YardCell))); if (n > most) { why = $"Too long: at most {most} tiles"; return 0; }
        var cells = (int)MathF.Round(2 * half / YardCell);
        for (var i = 0; i < n; i++)
        {
            cx[i] = ax + sx * i; cz[i] = az + sz * i; if (cx[i] < 1 || cz[i] < 1 || cx[i] >= cells - 1 || cz[i] >= cells - 1) { why = d.Does == Purpose.Belt ? "Belts can't cross the edge of a yard" : "Too near the edge of the yard"; return 0; }
            float x = left + (cx[i] + 0.5f) * YardCell, z = top + (cz[i] + 0.5f) * YardCell; if (MathF.Abs(x) > _g.Half - 6 || MathF.Abs(z) > _g.Half - 6) { why = "Too near the edge of the map"; return 0; }
            if (Wet(x, z)) { why = "Not in the water"; return 0; }
        }
        return n;
    }

    /// <summary>Of the cells of an order, how many are new (a belt already there running the same way is kept and costs nothing); "" or why it can't go there.</summary>
    private string GridFree(in Told o, BattleData.BuildingData d, ReadOnlySpan<int> cx, ReadOnlySpan<int> cz, int n, int yard, Vector2 centre, int dir, out int fresh)
    {
        fresh = 0; var g = Grid(yard); var half = yard >= 0 ? Y.Yards[yard].Half : YardCells * YardCell / 2; float left = (yard >= 0 ? Y.Yards[yard].X : centre.X) - half, top = (yard >= 0 ? Y.Yards[yard].Z : centre.Y) - half;
        for (var i = 0; i < n; i++)
        {
            float x = left + (cx[i] + 0.5f) * YardCell, z = top + (cz[i] + 0.5f) * YardCell;
            if (g is not null)
            {
                var id = g.Map.Top[g.Map.At(cx[i], cz[i])] - 1;
                if (id >= 0)
                {
                    ref var t = ref g.Works.Things[id]; var on = g.Works.Of(id);
                    if (d.Does != Purpose.Belt || on.Name != Catalog.Belt) return on.Name == Catalog.WarStore ? "A building stands there" : "Something of the yard stands there";
                    if (t.Dir == dir) continue; // the same belt, the same way: kept
                    fresh++; continue;
                }
            }
            // The ground's walls (slot + 1): a store of this yard is on its grid already (its walls reach a little past its cells, so a belt or arm may stand right beside it);
            // anything else stands in the way, also inside a yard: trench and bank lines, the Hive's buildings.
            var own = _g.OwnerAt(x, z) - 1; if (own >= 0 && !(g is not null && (uint)own < (uint)_w!.Buildings.Count && InYard(_w.Buildings[own], yard))) return "A building stands there"; fresh++;
        }
        return fresh == 0 ? d.Does == Purpose.Belt ? "That belt is there already" : "Something of the yard stands there" : "";
    }

    private (int Belts, int Arms) GridLimits => (Math.Max(0, _d.Works.Limits.BeltTiles), Math.Max(0, _d.Works.Limits.Arms));

    /// <summary>Whether a belt piece or an arm can go where the order says (unlocking was asked before), and its price (new tiles only).</summary>
    private BuildGuess CanGrid(in Told o, BattleData.BuildingData d)
    {
        Span<int> cx = stackalloc int[PieceMost], cz = stackalloc int[PieceMost]; var n = GridCells(o, d, cx, cz, out var yard, out var centre, out var dir, out var why);
        BuildGuess No(string w, bool pay) => new(false, w, -1, d.Seconds, pay); if (n == 0) return No(why, CanPay(d.Whose, d.Cost));
        var free = GridFree(o, d, cx, cz, n, yard, centre, dir, out var fresh); var price = Times(d.Cost, Math.Max(1, fresh)); var pay = CanPay(d.Whose, price); if (free != "") return No(free, pay);
        var (belts, arms) = GridLimits; if (d.Does == Purpose.Belt && Y.BeltTiles + fresh > belts) return No($"Most belt tiles: {belts}", pay); if (d.Does == Purpose.Arm && Y.Arms + fresh > arms) return No($"Most inserters: {arms}", pay);
        return new BuildGuess(true, "", -1, d.Seconds * fresh, pay);
    }

    /// <summary>Lays the ghosts of a belt piece or an arm (paid now; Engineers build each). A belt running another way on a cell of the piece is taken up for the new one. One thread.</summary>
    private void PlaceGrid(in Told o, BattleData.BuildingData d)
    {
        Span<int> cx = stackalloc int[PieceMost], cz = stackalloc int[PieceMost]; var n = GridCells(o, d, cx, cz, out var yard, out var centre, out var dir, out _); if (n == 0) return;
        if (GridFree(o, d, cx, cz, n, yard, centre, dir, out var fresh) != "") return; if (yard < 0) yard = FoundYard(centre); if (Grid(yard) is not { } g) return; // Build 5 (item 9): nothing paid now; each ghost is paid when Engineers start on it
        var y = Y; var b = y.Cat!.Building(d.Does == Purpose.Belt ? Catalog.Belt : Catalog.Arm); var group = y.Orders++;
        for (var i = 0; i < n; i++)
        {
            var tile = g.Map.At(cx[i], cz[i]); var id = g.Map.Top[tile] - 1; if (id >= 0) { if (g.Works.Things[id].Dir == dir) continue; TakeUp(g, id); }
            if (!g.Works.Fits(b, cx[i], cz[i], dir)) continue; var t = g.Works.Plan(b, cx[i], cz[i], dir, 0, group, ""); g.Pending.Add(t); if (!Free(d.Cost)) g.Unpaid.Add(t); if (d.Does == Purpose.Belt) y.BeltTiles++; else y.Arms++;
        }
    }

    /// <summary>A belt or arm is taken up (built or not), and the count of them goes down. What rode on a belt or an arm's load goes back to the ship.</summary>
    private void TakeUp(YardGrid g, int thing)
    {
        if (!g.Works.Remove(thing)) return; g.Pending.Remove(thing); g.Unpaid.Remove(thing); g.Doomed.Remove(thing); /* Build 5: an unpaid ghost or a mark goes with it */ if (g.Works.Of(thing).Name == Catalog.Belt) Y.BeltTiles = Math.Max(0, Y.BeltTiles - 1); else Y.Arms = Math.Max(0, Y.Arms - 1);
    }

    /// <summary>The take-up tool: belts and arms on the cells from X, Z to ToX, ToZ of the yard at X, Z, their price back (all of it for a ghost, builders.takenDown of it for one that stood).</summary>
    private void TakeUpGridAt(in Told o)
    {
        var k = YardAt(o.X, o.Z); if (Grid(k) is not { } g) return; var (x0, z0) = Corner(k); int ax = (int)MathF.Floor((o.X - x0) / YardCell), az = (int)MathF.Floor((o.Z - z0) / YardCell);
        int bx = (int)MathF.Floor((o.ToX - x0) / YardCell), bz = (int)MathF.Floor((o.ToZ - z0) / YardCell); if (!float.IsFinite(o.ToX + o.ToZ) || o.ToX == 0 && o.ToZ == 0) { bx = ax; bz = az; }
        int lx = Math.Max(0, Math.Min(ax, bx)), hx = Math.Min(g.Map.N - 1, Math.Max(ax, bx)), lz = Math.Max(0, Math.Min(az, bz)), hz = Math.Min(g.Map.N - 1, Math.Max(az, bz));
        hx = Math.Min(hx, lx + 128); hz = Math.Min(hz, lz + 128); // a bigger drag takes up its first 129 x 129 cells (it used to take up nothing, without a word)
        var belt = BuildingKind("belt"); var arm = BuildingKind("arm");
        for (var z = lz; z <= hz; z++) for (var x = lx; x <= hx; x++)
        {
            var id = g.Map.Top[g.Map.At(x, z)] - 1; if (id < 0) continue; var name = g.Works.Of(id).Name; if (name == Catalog.WarStore) continue; var kind = name == Catalog.Belt ? belt : arm; var live = g.Works.Things[id].Live || IsWreck(k, id); // a blast's wreck pays back as one that stood (BattleSim.War.BreakWorks.cs)
            var paid = !g.Unpaid.Contains(id); TakeUp(g, id); if (kind >= 0 && paid) PayBack(Side.Humans, _d.Buildings[kind].Cost, live ? _d.Builders.TakenDown : 1); // Build 5: a ghost never paid gives nothing back
        }
    }

    /// <summary>Breaks the belts and arms within r of a place (a blast; for BreakWorks, the belt-bugs track): no price back; what rode on them goes back to the ship. How many broke.</summary>
    internal int BreakGridNear(float x, float z, float r)
    {
        if (_w is null) return 0; var k = YardAt(x, z); if (Grid(k) is not { } g) return 0; var (x0, z0) = Corner(k); var n = 0; var c = (int)MathF.Ceiling(r / YardCell);
        int mx = (int)MathF.Floor((x - x0) / YardCell), mz = (int)MathF.Floor((z - z0) / YardCell);
        for (var j = Math.Max(0, mz - c); j <= Math.Min(g.Map.N - 1, mz + c); j++) for (var i = Math.Max(0, mx - c); i <= Math.Min(g.Map.N - 1, mx + c); i++)
        {
            var id = g.Map.Top[g.Map.At(i, j)] - 1; if (id < 0 || g.Works.Of(id).Name == Catalog.WarStore) continue; var p = CellMid(k, i, j); if (Vector2.DistanceSquared(p, new(x, z)) > r * r) continue; TakeUp(g, id); n++;
        }
        return n;
    }

    // ---- Engineers build the ghosts. A squad's Site is a building's number, or for a ghost of a yard -2 - (yard << 20 | thing) (Teams, Builds, Building, Laboured: BattleSim.War.Build.cs).

    private static int GhostCode(int yard, int thing) => -2 - (yard << 20 | thing);
    /// <summary>The yard and thing of a ghost's code, if it still waits to be built.</summary>
    private bool Ghost(int code, out YardGrid g, out int thing)
    {
        g = null!; thing = -1; if (code > -2 || _w is null) return false; var v = -2 - code; var k = v >> 20; thing = v & 0xFFFFF; if (Grid(k) is not { } y || thing >= y.Works.Count) return false; g = y;
        ref var t = ref y.Works.Things[thing]; return !t.Live && !t.Gone;
    }
    /// <summary>Where a ghost is, if it still waits to be built. Any thread (reads only).</summary>
    private bool GhostAt(int code, out float x, out float z)
    {
        x = z = 0; if (!Ghost(code, out var g, out var thing)) return false; var k = (-2 - code) >> 20; ref var t = ref g.Works.Things[thing]; var p = CellMid(k, t.X, t.Z); x = p.X; z = p.Y; return true;
    }
    /// <summary>The price of one belt tile or inserter (its war.json row).</summary>
    private Cost GhostCost(YardGrid g, int thing) { var k = BuildingKind(g.Works.Of(thing).Name == Catalog.Belt ? "belt" : "arm"); return k >= 0 ? _d.Buildings[k].Cost : default; }
    /// <summary>The build seconds of a ghost (its war.json row, as the numbers are now).</summary>
    private float GhostSeconds(YardGrid g, int thing) { var k = BuildingKind(g.Works.Of(thing).Name == Catalog.Belt ? "belt" : "arm"); return k >= 0 ? MathF.Max(0.1f, _d.Buildings[k].Seconds) : 1; }

    /// <summary>The nearest ghost no other team has taken, for a team of Engineers: its code (-1: none) and where it is.</summary>
    private int NearestGhost(Squad q, out Vector2 at, out float dist)
    {
        at = default; dist = float.MaxValue; var best = -1; var y = Y; if (y.World is null) return -1;
        for (var k = 0; k < y.Count; k++)
        {
            if (!y.Yards[k].Used || y.Grids[k] is not { } g) continue;
            foreach (var thing in g.Pending)
            {
                ref var t = ref g.Works.Things[thing]; if (t.Live || t.Gone || g.Doomed.Contains(thing) || g.Unpaid.Contains(thing) && !CanPay(Side.Humans, GhostCost(g, thing))) continue; /* Build 5: not one short of goods, nor one marked to go */ var p = CellMid(k, t.X, t.Z); var d = Vector2.Distance(p, new(q.X, q.Z)); if (d >= dist) continue; var code = GhostCode(k, thing); var taken = false;
                for (var j = 0; j < Infantry && !taken; j++) taken = _squads[j] != q && _squads[j].Site == code && _squads[j].Able > 0; if (taken) continue; dist = d; best = code; at = p;
            }
        }
        return best;
    }

    /// <summary>Team-seconds of Engineers' work on a ghost (Laboured, one thread). When it stands, Engineers' work that was still on its way goes to the next ghost of the same order.</summary>
    private void GhostLabour(int code, float team)
    {
        if (!Ghost(code, out var g, out var thing))
        {
            if (code > -2 || Grid((-2 - code) >> 20) is not { } y) return; var done = (-2 - code) & 0xFFFFF; if (done >= y.Works.Count) return; var group = y.Works.Things[done].Group; thing = -1;
            foreach (var p in y.Pending) { ref var t = ref y.Works.Things[p]; if (t.Group == group && !t.Live && !t.Gone) { thing = p; break; } } if (thing < 0) return; g = y;
        }
        if (g.Unpaid.Contains(thing)) { if (!Pay(Side.Humans, GhostCost(g, thing))) return; g.Unpaid.Remove(thing); } // Build 5 (item 9): paid when Engineers start on it; short: their work counts for nothing
        if (g.Works.Labour(thing, team, GhostSeconds(g, thing))) g.Pending.Remove(thing);
    }

    // ---- What the picture asks (IWar)

    [Save.Made("scratch of the picture's asking")] private BeltStrip[]? _strips; [Save.Made("scratch of the picture's asking")] private Riding[]? _riding;
    [Save.Made("scratch of the picture's asking")] private int[]? _stripFirst, _stripCount; [Save.Made("scratch of the picture's asking")] private int _stripN, _stripYard = -1, _stripTick = -1;

    /// <summary>The strips of a yard and the riders on them, worked out once a tick at most (the picture asks for lanes and riders one after the other).</summary>
    private bool Strips(int yard)
    {
        if (_w is null || Grid(yard) is not { } g) return false; if (_stripYard == yard && _stripTick == _tick) return true;
        _strips ??= new BeltStrip[16384]; _riding ??= new Riding[1 << 17]; _stripFirst ??= new int[16384]; _stripCount ??= new int[16384];
        _stripN = g.Works.Strips(_strips); var r = 0; for (var i = 0; i < _stripN; i++) { _stripFirst[i] = r; var c = g.Works.StripRiders(_strips[i], _riding.AsSpan(r)); _stripCount[i] = c; r += c; }
        _stripYard = yard; _stripTick = _tick; return true;
    }

    /// <summary>How many strips a yard has, without placing its riders (the yard list is asked every frame; only the yard drawn needs its riders walked).</summary>
    private int StripCount(int yard, YardGrid g)
    {
        if (_stripYard == yard && _stripTick == _tick) return _stripN; _strips ??= new BeltStrip[16384]; _stripYard = -1; return g.Works.Strips(_strips);
    }

    public int CopyYards(Span<YardView> into)
    {
        if (_w is null) return 0; var y = Y; var n = 0;
        for (var k = 0; k < y.Count && n < into.Length; k++)
        {
            ref var r = ref y.Yards[k]; if (!r.Used || y.Grids[k] is not { } g) continue; var things = 0; foreach (ref var t in g.Works.Things) if (!t.Gone && g.Works.Cat.Buildings[t.Building].Name != Catalog.WarStore) things++;
            var lanes = StripCount(k, g); into[n++] = new YardView(k, r.X, r.Z, r.Half, things, g.Works.BeltItems, lanes);
        }
        return n;
    }

    public int CopyYardThings(int yard, Span<YardThing> into)
    {
        if (_w is null || Grid(yard) is not { } g) return 0; var belt = BuildingKind("belt"); var arm = BuildingKind("arm"); var w = g.Works; var n = 0; var (x0, z0) = Corner(yard);
        // Build 5 (gaps; item 9, the owner: a flashing icon while goods are short): what our stores hold, once, for the ghosts not yet paid.
        Span<int> stock = stackalloc int[WarState.Goods]; if (g.Unpaid.Count > 0) for (var k = 1; k < WarState.Goods; k++) stock[k] = Stored(Side.Humans, (Good)k);
        for (var id = 0; id < w.Count && n < into.Length; id++)
        {
            ref var t = ref w.Things[id]; if (t.Gone) continue; var name = w.Cat.Buildings[t.Building].Name; if (name == Catalog.WarStore) continue; var isBelt = name == Catalog.Belt;
            float busy = 0, power = 0, built = t.Live ? 1 : MathF.Min(0.99f, t.Work / GhostSeconds(g, id));
            if (t.Live && isBelt) { ref var p = ref _w.Yards.World!.Places.Of(t.Place); busy = p.Busy; var run = w.RunOf(t.Slot); power = run >= 0 ? Math.Clamp(w.RunPower(run) / MathF.Max(0.01f, _d.Works.Belt.Speed), 0, 1) : 0; }
            else if (t.Live) { ref var a = ref w.Arms[t.Slot]; busy = a.Idle ? 0 : 1; power = a.Power; }
            var lacks = Good.None; if (!t.Live && g.Unpaid.Count > 0 && g.Unpaid.Contains(id)) { var price = GhostCost(g, id); for (var k = 1; k < WarState.Goods && lacks == Good.None; k++) if (price[(Good)k] > stock[k]) lacks = (Good)k; }
            into[n++] = new YardThing(yard, isBelt ? belt : arm, t.X, t.Z, (byte)Turned(t.Dir), busy, power, built, x0 + (t.X + 0.5f) * YardCell, z0 + (t.Z + 0.5f) * YardCell, lacks);
        }
        return n;
    }

    public int CopyLanes(int yard, Span<LaneStrip> into)
    {
        if (!Strips(yard)) return 0; var g = Grid(yard)!; var n = Math.Min(_stripN, into.Length); var N = g.Map.N;
        for (var i = 0; i < n; i++) { var s = _strips![i]; into[i] = new LaneStrip(yard, s.FromTile % N, s.FromTile / N, s.ToTile % N, s.ToTile / N, (byte)Turned(s.Dir), g.Works.RunPower(s.Run) * YardCell, _stripFirst![i], _stripCount![i]); }
        return n;
    }

    public int CopyRiders(int yard, Span<Rider> into)
    {
        if (!Strips(yard)) return 0; ref var r = ref Y.Yards[yard]; var n = _stripN > 0 ? Math.Min(_stripFirst![_stripN - 1] + _stripCount![_stripN - 1], into.Length) : 0;
        for (var i = 0; i < n; i++) { var q = _riding![i]; into[i] = new Rider(r.X + q.X, r.Z + q.Z, (Good)q.Item); }
        return n;
    }

    public int CopyRidersIn(int yard, float x0, float z0, float x1, float z1, Span<Rider> into)
    {
        if (_w is null || Grid(yard) is not { } g) return 0; ref var r = ref Y.Yards[yard]; _riding ??= new Riding[1 << 17]; _stripYard = -1; /* the strips' riders share this buffer: worked out again when next asked */ var n = g.Works.Riders(x0 - r.X, z0 - r.Z, x1 - r.X, z1 - r.Z, _riding.AsSpan(0, Math.Min(into.Length, _riding.Length)));
        for (var i = 0; i < n; i++) { var q = _riding[i]; into[i] = new Rider(r.X + q.X, r.Z + q.Z, (Good)q.Item); }
        return n;
    }
}

/// <summary>The yards' shared clock and places, their catalog, the grids, and which war building is which store of which yard (by building place).</summary>
internal sealed partial class YardBook
{
    /// <summary>One clock and one list of places for all yards, and a yard's catalog (items are the war's goods). Made with the first yard.</summary>
    public World? World; public Catalog? Cat;
    public readonly YardGrid?[] Grids = new YardGrid?[Most];
    /// <summary>By building place in the war's list: the building's number when it was taken into a yard, the yard, and its thing there (-1: none).</summary>
    public readonly int[] Number = Minus(WarState.Most + 64), YardOf = Minus(WarState.Most + 64), ThingOf = Minus(WarState.Most + 64);
    /// <summary>Belt tiles and arms in all yards (built and still to build), against works.json limits. Orders: the number of the next order that lays ghosts (a ghost's Group).</summary>
    public int BeltTiles, Arms, Orders;
    private static int[] Minus(int n) { var a = new int[n]; Array.Fill(a, -1); return a; }
}

/// <summary>One yard's grid: its ground (only what stands on each tile; the planet keeps the ore) and its works. Pending: ghosts of belts and arms that Engineers still build.</summary>
internal sealed class YardGrid
{
    public readonly Factory.Map Map; public readonly Works Works; public readonly List<int> Pending = new(256);
    /// <summary>Build 5 (place-rules W3): Unpaid: ghosts placed before they were paid (item 9; paid when Engineers start). Doomed: things marked for Deconstruct (item 11; workers take them up).</summary>
    public readonly List<int> Unpaid = new(256), Doomed = new(256);
    public YardGrid(World world, Catalog cat, int cells) { Map = new Factory.Map(cells, false); Works = new Works(world, cat, Map, true); }
}
