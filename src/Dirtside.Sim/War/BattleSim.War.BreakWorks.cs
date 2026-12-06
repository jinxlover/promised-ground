using Dirtside.Sim.Factory;

namespace Dirtside.Sim.Battle;

// Build 4 (item 8; Q-factory.md 3.6 and step 8; critic 2.6 item 10). What bugs and blasts do to the factory. DOCTRINE: we burn, they recycle. Built in, not switchable.
// - A blast (ours or theirs) breaks the belts and arms near it: what rode on a belt falls off and lies with the wreck; the tile becomes a ghost again (no new price) that Engineers mend.
//   Poles near it fall too (the power track's CutPolesNear). Mended: what fell is picked up and goes back to the ship.
// - A Porter goes to a loaded belt within reach of its burrow, lifts what rides past into its load and walks home with it: an unguarded belt leaks to the Hive.
// - Bug carriers fetch wrecks home as iron: the wreck's own iron and everything that fell with it. Then there is nothing left to mend; the belt must be laid again.
// Bugs decide once a second on one thread (WorkHive); their steps only walk (Toils, any thread) and ask by deed (FxKind.Toil); the lifting is done when the deed is handled, on one thread.
public sealed partial class BattleSim
{
    private static readonly BattleData.BeltBugsData NoBeltBugs = new();
    private BattleData.BeltBugsData BeltBugs => _d.Works.Bugs ?? NoBeltBugs;
    /// <summary>A bug's Task.Other while it is sent to lift from a belt (where: the task's X, Z). A wreck's job is -2 - the wreck.</summary>
    private const int BeltRaid = -1_000_000;
    private static int WreckJob(int wreck) => -2 - wreck;
    private static bool IsRaid(int other) => other <= -2;
    /// <summary>Most loaded belts the bugs keep in mind at once (a scratch list made again every five seconds).</summary>
    private const int RaidSpots = 64;

    [Save.Made("scratch: loaded belts the bugs know of, made again every five seconds")] private float[]? _raidX, _raidZ;
    [Save.Made("scratch: loaded belts the bugs know of, made again every five seconds")] private int[]? _raidTaken;
    [Save.Made("scratch: loaded belts the bugs know of, made again every five seconds")] private int _raidN;

    // ---- Blasts

    /// <summary>Called by <see cref="Blast"/> in a war, after bodies are thrown and before walls are hit: belts and arms within works.bugs.break of the radius where a blast tears things
    /// apart are broken into wrecks; poles there fall. One thread.</summary>
    private void BreakWorks(float x, float z, float near, float far, float at)
    {
        var r = near * MathF.Max(0, BeltBugs.Break); if (r <= 0.05f) return; CutPolesNear(x, z, r);
        var y = Y; if (y.World is null) return; var group = -1; var broke = 0;
        for (var k = 0; k < y.Count; k++)
        {
            ref var yd = ref y.Yards[k]; if (!yd.Used || y.Grids[k] is not { } g || MathF.Abs(x - yd.X) > yd.Half + r || MathF.Abs(z - yd.Z) > yd.Half + r) continue;
            var (x0, z0) = Corner(k); var c = (int)MathF.Ceiling(r / YardCell); int mx = (int)MathF.Floor((x - x0) / YardCell), mz = (int)MathF.Floor((z - z0) / YardCell);
            for (var j = Math.Max(0, mz - c); j <= Math.Min(g.Map.N - 1, mz + c); j++) for (var i = Math.Max(0, mx - c); i <= Math.Min(g.Map.N - 1, mx + c); i++)
            {
                var id = g.Map.Top[g.Map.At(i, j)] - 1; if (id < 0) continue; ref var t = ref g.Works.Things[id]; if (!t.Live || t.Gone) continue; var name = g.Works.Of(id).Name;
                if (name != Catalog.Belt && name != Catalog.Arm) continue; var p = CellMid(k, i, j); if ((p.X - x) * (p.X - x) + (p.Y - z) * (p.Y - z) > r * r) continue;
                if (group < 0) group = y.Orders++; Wreck(k, g, id, group); broke++;
            }
        }
        if (broke > 0 && _tick - y.BrokeNewsAt > 30 * ISimView.TicksPerSecond) { y.BrokeNewsAt = _tick; Tell(NewsKind.Bad, "A blast broke belts in a yard: Engineers will mend them", x, z); }
    }

    /// <summary>A belt or arm that stood is broken: what rode on it falls and lies with the wreck, and a ghost of it waits where it stood for Engineers to mend (already paid for).</summary>
    private void Wreck(int yard, YardGrid g, int id, int group)
    {
        var y = Y; ref var t = ref g.Works.Things[id]; var belt = g.Works.Of(id).Name == Catalog.Belt; int cx = t.X, cz = t.Z, dir = t.Dir; Span<int> fell = stackalloc int[WarState.Goods];
        if (belt && t.Slot >= 0) g.Works.Spill(t.Slot, fell);
        TakeUp(g, id); // the counts go down; an arm's load goes back to the ship (Works.Remove)
        var b = y.Cat!.Building(belt ? Catalog.Belt : Catalog.Arm); if (!g.Works.Fits(b, cx, cz, dir)) return;
        var ghost = g.Works.Plan(b, cx, cz, dir, 0, group, ""); g.Pending.Add(ghost); if (belt) y.BeltTiles++; else y.Arms++;
        var w = -1; for (var k = 0; k < YardBook.Wrecks; k++) if (!y.WreckUsed[k]) { w = k; break; } if (w < 0) return; // too many wrecks at once: what fell is lost
        var kind = BuildingKind(belt ? "belt" : "arm"); var p = CellMid(yard, cx, cz);
        y.WreckUsed[w] = true; y.WreckYard[w] = yard; y.WreckThing[w] = ghost; y.WreckX[w] = p.X; y.WreckZ[w] = p.Y; y.WreckBy[w] = -1; y.WreckAt[w] = _tick;
        y.WreckIron[w] = Math.Max(1, kind >= 0 ? _d.Buildings[kind].Cost[Good.Iron] : 1); for (var q = 0; q < WarState.Goods; q++) y.WreckFell[w * WarState.Goods + q] = fell[q]; y.WreckCount++;
    }

    /// <summary>The ghost of a belt or arm in a yard waits where a blast broke one (a wreck): taken up, it pays back as one that stood, not the full price of a ghost
    /// (it was never paid for again; otherwise breaking your own belts and taking them up would make iron).</summary>
    private bool IsWreck(int yard, int thing)
    {
        var y = Y; if (y.WreckCount == 0) return false; for (var w = 0; w < YardBook.Wrecks; w++) if (y.WreckUsed[w] && y.WreckYard[w] == yard && y.WreckThing[w] == thing) return true; return false;
    }

    private void ClearBeltWreck(int w) { var y = Y; if (!y.WreckUsed[w]) return; y.WreckUsed[w] = false; y.WreckBy[w] = -1; y.WreckThing[w] = -1; y.WreckCount = Math.Max(0, y.WreckCount - 1); }

    /// <summary>Once a second: wrecks that Engineers mended (or the player took up) are gone, and what fell there is picked up and goes back to the ship; a bug that was sent for a wreck
    /// and does something else now lets it go.</summary>
    private void TendWrecks()
    {
        var y = Y; if (y.WreckCount == 0) return; var ship = _w!.Ship;
        for (var w = 0; w < YardBook.Wrecks; w++)
        {
            if (!y.WreckUsed[w]) continue; var by = y.WreckBy[w]; if (by >= 0 && (!_b[by].Able || _task[by].Duty != Duty.Fetch || _task[by].Other != WreckJob(w))) y.WreckBy[w] = -1;
            var g = Grid(y.WreckYard[w]); var id = y.WreckThing[w]; if (g is null || (uint)id >= (uint)g.Works.Count) { ClearBeltWreck(w); continue; }
            ref var t = ref g.Works.Things[id]; if (!t.Live && !t.Gone) continue;
            for (var q = 1; q < WarState.Goods; q++) ship.Has[q] += y.WreckFell[w * WarState.Goods + q]; ClearBeltWreck(w);
        }
    }

    // ---- Bugs raid the factory

    /// <summary>A live belt tile at a place, if there is one.</summary>
    private bool BeltAt(float x, float z, out YardGrid g, out int slot)
    {
        g = null!; slot = -1; var k = YardAt(x, z); if (Grid(k) is not { } y) return false; var (x0, z0) = Corner(k); int i = (int)MathF.Floor((x - x0) / YardCell), j = (int)MathF.Floor((z - z0) / YardCell);
        if (!y.Map.In(i, j)) return false; var id = y.Map.Top[y.Map.At(i, j)] - 1; if (id < 0) return false; ref var t = ref y.Works.Things[id]; if (!t.Live || t.Gone || y.Works.Of(id).Name != Catalog.Belt) return false;
        g = y; slot = t.Slot; return slot >= 0;
    }
    /// <summary>Something rides the run of the belt at a place.</summary>
    private bool LoadedBeltAt(float x, float z) { if (!BeltAt(x, z, out var g, out var slot)) return false; var r = g.Works.RunOf(slot); return r >= 0 && g.Works.RunItems(r) > 0; }

    /// <summary>Every five seconds: the loaded belts the bugs may go for (one tile in the middle of each loaded run, as many as fit). Nothing in the calm at the start.</summary>
    private void FindLoadedBelts()
    {
        _raidX ??= new float[RaidSpots]; _raidZ ??= new float[RaidSpots]; _raidTaken ??= new int[RaidSpots]; _raidN = 0; var y = Y; if (y.World is null || Calm()) return;
        for (var k = 0; k < y.Count; k++)
        {
            if (!y.Yards[k].Used || y.Grids[k] is not { } g) continue; var w = g.Works; var n = g.Map.N;
            for (var r = 0; r < w.RunSlots; r++)
            {
                if (!w.RunUsed(r) || w.RunItems(r) == 0) continue; var tile = w.RunTile(r, w.RunTiles(r) / 2); var p = CellMid(k, tile % n, tile / n);
                _raidX[_raidN] = p.X; _raidZ[_raidN] = p.Y; if (++_raidN == RaidSpots) return;
            }
        }
    }

    /// <summary>Once a second, before the workers are given jobs: how many Porters each loaded belt has already (works.bugs.porters at most go to one).</summary>
    private void CountRaiders()
    {
        if (_raidN == 0 || _raidTaken is null) return; Array.Clear(_raidTaken, 0, _raidN);
        foreach (var h in _houses)
        {
            if (h.Used == 0 || h.Able == 0) continue;
            for (var i = h.First; i < h.First + h.Used; i++) { if (_task[i].Duty != Duty.Fetch || _task[i].Other != BeltRaid || !_b[i].Able) continue; var s = NearestRaidSpot(_task[i].X, _task[i].Z, 9); if (s >= 0) _raidTaken[s]++; }
        }
    }
    private int NearestRaidSpot(float x, float z, float within)
    {
        var best = -1; var bd = within * within; for (var s = 0; s < _raidN; s++) { var e = (_raidX![s] - x) * (_raidX[s] - x) + (_raidZ![s] - z) * (_raidZ[s] - z); if (e < bd) { bd = e; best = s; } } return best;
    }

    /// <summary>A worker's raid goes on (WorkHive): a Porter while the belt it was sent to still carries something; a carrier while its wreck is still there and still its own.</summary>
    private bool RaidGoesOn(int i, in Task t)
    {
        if (!QuietAt(t.X, t.Z)) return false; // shot at there: it lets go, as it was never sent where something was fired lately
        if (t.Other == BeltRaid) return _b[i].Role == Role.Porter && LoadedBeltAt(t.X, t.Z);
        var w = -2 - t.Other; return (uint)w < YardBook.Wrecks && Y.WreckUsed[w] && Y.WreckBy[w] == i;
    }

    /// <summary>A worker with empty claws is sent against our factory (WorkHive, one thread): any worker to the nearest wreck nobody fetches, a Porter to the nearest loaded belt that
    /// has fewer than works.bugs.porters Porters, both within works.bugs.reach of its burrow and where nothing has been fired lately. True: it was sent.</summary>
    private bool Raids(Household h, int i, ref Body b, ref Task t)
    {
        var y = Y; var reach = BeltBugs.Reach; if (y.World is null || reach <= 0 || Calm()) return false; var r2 = reach * reach; var best = -1; var bd = r2;
        if (y.WreckCount > 0)
        {
            for (var w = 0; w < YardBook.Wrecks; w++)
            {
                if (!y.WreckUsed[w] || y.WreckBy[w] >= 0) continue; float dx = y.WreckX[w] - h.HomeX, dz = y.WreckZ[w] - h.HomeZ, e = dx * dx + dz * dz; if (e >= bd || !QuietAt(y.WreckX[w], y.WreckZ[w])) continue; bd = e; best = w;
            }
            if (best >= 0) { t = new Task { Duty = Duty.Fetch, Other = WreckJob(best), X = y.WreckX[best], Z = y.WreckZ[best], Node = -1 }; y.WreckBy[best] = i; b.Wait = 0; return true; }
        }
        if (b.Role != Role.Porter || _raidN == 0) return false; var most = Math.Max(1, BeltBugs.Porters); bd = r2;
        for (var s = 0; s < _raidN; s++)
        {
            if (_raidTaken![s] >= most) continue; float dx = _raidX![s] - h.HomeX, dz = _raidZ![s] - h.HomeZ, e = dx * dx + dz * dz; if (e >= bd || !QuietAt(_raidX[s], _raidZ![s])) continue; bd = e; best = s;
        }
        if (best < 0) return false; _raidTaken![best]++; t = new Task { Duty = Duty.Fetch, Other = BeltRaid, X = _raidX![best], Z = _raidZ![best], Node = -1 }; b.Wait = 0; return true;
    }

    /// <summary>How long a raiding bug works at its belt or wreck before its deed (Toils).</summary>
    private float RaidWait(int other) => other == BeltRaid ? BeltBugs.Lift : BeltBugs.Pull;

    /// <summary>A raiding bug's <see cref="FxKind.Toil"/> is carried out (one thread): a Porter at a belt lifts what rides on that tile into its load (up to hive.basket of one kind;
    /// nothing there: it waits for what rides past); a carrier at a wreck takes it, and all that fell there, as iron. Then they walk home (Toils).</summary>
    private void Raided(int i, ref Body b, int job)
    {
        if (b.Load != 0) return; var y = Y; ref var t = ref _task[i];
        if (job == BeltRaid)
        {
            if (!BeltAt(t.X, t.Z, out var g, out var slot)) { b.Wait = 3; return; }
            var (item, n) = g.Works.LiftFrom(slot, Math.Max(1, _d.Hive.Basket)); if (item == 0) { b.Wait = MathF.Max(0.05f, BeltBugs.Lift); return; }
            b.Load = (byte)item; b.Many = (ushort)n; b.Wait = 0; Do(ref b, Act.Carry);
            if (_tick - y.RaidNewsAt > 60 * ISimView.TicksPerSecond) { y.RaidNewsAt = _tick; Tell(NewsKind.Bad, "Bugs are carrying goods off our belts", t.X, t.Z); }
            return;
        }
        var w = -2 - job; if ((uint)w >= YardBook.Wrecks || !y.WreckUsed[w] || y.WreckBy[w] != i) { b.Wait = 3; return; }
        if (Grid(y.WreckYard[w]) is { } wg && (uint)y.WreckThing[w] < (uint)wg.Works.Count)
        {
            ref var th = ref wg.Works.Things[y.WreckThing[w]]; if (th.Live) { b.Wait = 3; return; } // mended first: TendWrecks clears it
            if (!th.Gone) TakeUp(wg, y.WreckThing[w]); // nothing left to mend
        }
        var all = y.WreckIron[w]; for (var q = 1; q < WarState.Goods; q++) all += y.WreckFell[w * WarState.Goods + q];
        b.Load = (byte)Good.Iron; b.Many = (ushort)Math.Clamp(all, 1, ushort.MaxValue); b.Wait = 0; Do(ref b, Act.Carry); ClearBeltWreck(w);
    }
}

/// <summary>Wrecks of belts and arms (the belt-bugs track): where, which ghost waits there to be mended, its iron, what fell with it (by goods), the bug sent for it.</summary>
internal sealed partial class YardBook
{
    public const int Wrecks = 512;
    public readonly bool[] WreckUsed = new bool[Wrecks];
    public readonly int[] WreckYard = new int[Wrecks], WreckThing = new int[Wrecks], WreckIron = new int[Wrecks], WreckBy = new int[Wrecks], WreckAt = new int[Wrecks];
    public readonly float[] WreckX = new float[Wrecks], WreckZ = new float[Wrecks];
    public readonly int[] WreckFell = new int[Wrecks * WarState.Goods];
    /// <summary>Wrecks there are now; when the news last told of bugs at our belts, and of belts broken.</summary>
    public int WreckCount, RaidNewsAt = -100000, BrokeNewsAt = -100000;
}
