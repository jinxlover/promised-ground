using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.5 (v035-siege, C14; E:/Dirtside-data/v035-prep/plan-v035-siege.md 2): the Plated wall. Owned by v035-siege.
// Row plated_wall (does wall, improves wall, needs plating). Drawn new, it is laid as a wall and every crib is plated as it is laid (MakePieces). Improve on a wall of ours (its panel,
// or the row in hand clicked on the wall): a plating outline over the same line (same middle, way and length; Improves = the wall's Number), no pieces of its own, no ditch, no step.
// Engineers, the Plough and labourers work its stretches as any line; as each stretch is laid the wall's cribs there are plated (health raised by walls.plateHp - walls.pieceHp).
// The old cribs stand and fight the whole time. Finished, the wall becomes a Plated wall and the outline goes quietly. It costs the plated row's line less the wall's (PriceOf).
// A plated crib: walls.plateHp of health, walls.plateTeeth of a bite, walls.plateBlast of a blast, the plated row's armour (Walls.cs WallPieceHurt, Wire.cs HurtPiece).
// The ship's computer player plates its longest unplated wall once Plating is known (HumanPlates, at most humanAi.platesMost at once). One thread; nothing made per tick.
public sealed partial class BattleSim
{
    /// <summary>A row that plates a line of the kind it improves (the Plated wall): a wall row that names the row it improves.</summary>
    private static bool PlatingRow(BattleData.BuildingData d) => d.Does == Purpose.Wall && d.Improves is { Length: > 0 };

    /// <summary>The place of the row of that name in the data, -1 none.</summary>
    private int RowNamed(string? name) { if (name is not { Length: > 0 }) return -1; for (var k = 0; k < _d.Buildings.Length; k++) if (_d.Buildings[k].Name == name) return k; return -1; }

    /// <summary>The first plating row that improves the row d (the Plated wall for the wall), -1 none.</summary>
    private int PlatingRowFor(BattleData.BuildingData d) { for (var k = 0; k < _d.Buildings.Length; k++) if (PlatingRow(_d.Buildings[k]) && _d.Buildings[k].Improves == d.Name) return k; return -1; }

    /// <summary>A plated crib's armour: the plating row's (a crib plated on a plain wall while the plating goes on has the plated row's armour already).</summary>
    private float PlatedArmour(BattleData.BuildingData d) { if (PlatingRow(d)) return d.Armour; var k = PlatingRowFor(d); return k >= 0 ? _d.Buildings[k].Armour : d.Armour; }

    /// <summary>What plating a line of that length costs: the plating row's line price less the price of the row it improves (each good no less than none).</summary>
    private Cost PlatePrice(BattleData.BuildingData d, float length)
    {
        var all = LineCost(d, length); var from = RowNamed(d.Improves); if (from < 0) return all; var old = LineCost(_d.Buildings[from], length);
        return new Cost(Math.Max(0, all.Iron - old.Iron), Math.Max(0, all.Copper - old.Copper), Math.Max(0, all.Coal - old.Coal), Math.Max(0, all.Food - old.Food), Steel: Math.Max(0, all.Steel - old.Steel), Stone: Math.Max(0, all.Stone - old.Stone));
    }

    /// <summary>A plating outline of ours (not fallen) on wall s already.</summary>
    private bool PlatingOn(Structure s) { foreach (var t in _w!.Buildings) if (t.Improves == s.Number && !t.Ruin && t.Long > 0) return true; return false; }

    /// <summary>Our standing wall of the kind row d improves whose axis lies within gate.snap of x, z (the nearest), or null.</summary>
    private Structure? PlateHost(BattleData.BuildingData d, float x, float z) => WallUnder(x, z, MathF.Max(0.5f, Gt.Snap), out _, out _) is { Built: >= 1 } h && KindOf(h).Name == d.Improves ? h : null;

    /// <summary>Whether the plating row What can plate our wall at X, Z (CanImprove's line branch; any thread: reads only).</summary>
    private BuildGuess CanPlate(in Told o)
    {
        var d = _d.Buildings[o.What]; if (!PlatingRow(d)) return new BuildGuess(false, "That can't be built over another", -1, 0, false); if (!d.CanBuild) return new BuildGuess(false, "That can't be built", -1, d.Seconds, false); if (!Unlocked(d.Needs)) return new BuildGuess(false, NeedsResearch, -1, d.Seconds, false);
        if (PlateHost(d, o.X, o.Z) is not { } host) return new BuildGuess(false, "Nothing here to improve", -1, d.Seconds, CanPay(Side.Humans, LineCost(d, 1)));
        var pay = CanPay(Side.Humans, PlatePrice(d, host.Long)); if (PlatingOn(host)) return new BuildGuess(false, "Being plated", -1, d.Seconds, pay); if (!Room()) return new BuildGuess(false, "No more buildings fit", -1, d.Seconds, pay);
        return new BuildGuess(true, "", -1, d.Seconds * host.Long, pay);
    }

    /// <summary>ImproveOrder's line branch: the plating outline over our wall at X, Z. It waits for goods and builders as any order; the chosen Engineers' (or the Plough's) if in hand,
    /// the labourers' if given to them, else whoever is free (a far one sent for, as any placed by the player).</summary>
    private void PlateOrder(in Told o)
    {
        if (!CanPlate(o).Can) return; var d = _d.Buildings[o.What]; if (PlateHost(d, o.X, o.Z) is not { } host) return;
        var s = Place(o.What, host.X, host.Z, host.Yaw, 0); if (s is null) return; if (!_aideGives) _lastPlaced = s.Number;
        s.Long = host.Long; s.Out = host.Out; s.Improves = host.Number; Pieces(s); s.Laid = 0; s.Waiting = !Free(PriceOf(s)); s.Short = Good.None; s.Why = "Waiting for Engineers"; s.Asked = !_aideGives;
        if (TeamOf(o.Group) is { } q) { if (q.Trade == Trade.Plough) s.Why = WaitingForPlough; if (!(o.Then && QueueSite(q, s))) { if (!o.Then) q.QueueN = 0; q.Site = s.Number; q.SiteAt = s.Slot; q.Hand = 0; SetAnchor(q, s.X, s.Z); JobTaken(q); } }
        else if (IsHands(o.Group) && _handLines.Count < WarState.Most) { _handLines.Add(s.Number); s.Why = WaitingDiggers; }
        else if (s.Asked) SendFar(s);
    }

    /// <summary>LayWall's first line for a plating outline: metres t0 to t1 of it are laid, so the wall's cribs whose middles lie there are plated.</summary>
    private void PlateStretch(Structure s, float t0, float t1)
    {
        if (_def is not { } bk || Find(s.Improves) is not { Ruin: false } host || bk.Owner[host.Slot] != host.Number) return; float lo = MathF.Min(t0, t1), hi = MathF.Max(t0, t1); var any = false;
        for (var p = bk.First[host.Slot]; p < bk.First[host.Slot] + bk.Count[host.Slot]; p++) { if (bk.Kind[p] != DefenceBook.WallKind || bk.Plated[p] || bk.At[p] < lo || bk.At[p] >= hi) continue; PlateCrib(bk, p); any = true; }
        if (any) { LineHealth(bk, host); host.Version++; }
    }

    /// <summary>One crib is plated: standing, its health rises by the difference of the two whole healths; breached (or a gap), it stands again plated when mended.</summary>
    private void PlateCrib(DefenceBook bk, int p)
    {
        bk.Plated[p] = true; if (!Standing(bk, p)) return; var full = PieceFull(bk, p);
        bk.Hp[p] = MathF.Min(full, bk.Hp[p] + MathF.Max(0, Wl.PlateHp - Wl.PieceHp)); bk.State[p] = bk.Hp[p] < full * 0.5f ? DefenceBook.Hurt : DefenceBook.Whole;
    }

    /// <summary>The plating outline is laid to its end (Lay): every crib of its wall is plated, the wall becomes the plating row (its name, card and panel), and the outline goes quietly
    /// (no ruin, nothing paid back).</summary>
    private void PlatingDone(Structure s)
    {
        if (s.Ruin) return; var row = KindOf(s);
        if (Find(s.Improves) is { Ruin: false, Side: Side.Humans } host && IsWallLine(host) && KindOf(host).Name == row.Improves)
        {
            if (_def is { } bk && bk.Owner[host.Slot] == host.Number) for (var p = bk.First[host.Slot]; p < bk.First[host.Slot] + bk.Count[host.Slot]; p++) if (bk.Kind[p] == DefenceBook.WallKind && !bk.Plated[p]) PlateCrib(bk, p);
            var was = KindOf(host).Health; host.Kind = s.Kind; host.Version++; if (_def is { } bk2 && bk2.Owner[host.Slot] == host.Number) LineHealth(bk2, host); else host.Hp = host.Hp * MathF.Max(1, row.Health) / MathF.Max(1, was);
            _h.Add(new Happening(HappeningKind.Built, 0, host.Number, -1, (ushort)host.Kind, host.X, host.Z, 0, default, MathF.Max(row.HalfWide, row.HalfDeep)));
        }
        PlatingGone(s);
    }

    /// <summary>A plating outline goes without a trace: a ruin of nothing (Built 0, gone at once, its place free for the next building). Teams and labourers on it let go by themselves.</summary>
    private void PlatingGone(Structure s)
    {
        s.Ruin = true; s.Built = 0; s.RuinAt = LongFaded; s.Hp = 0; s.Busy = 0; s.Teams = 0; s.GainNow = 0; s.Waiting = false; s.Doomed = false; s.Why = ""; s.Version++;
    }

    /// <summary>Twice a second (FormPieces): a plating outline whose wall is gone, fell, is marked to come down or is no longer of the kind it plates is given up (what was paid comes
    /// back as piles, as any outline cancelled); one that somehow stands is finished here.</summary>
    private void PlatingCheck(Structure s)
    {
        if (s.Ruin || s.Side != Side.Humans) return; if (s.Built >= 1) { PlatingDone(s); return; }
        if (Find(s.Improves) is { Ruin: false, Side: Side.Humans, Doomed: false } host && IsWallLine(host) && KindOf(host).Name == KindOf(s).Improves) return;
        TakeDown(s, 1);
    }

    /// <summary>The ship's computer player (HumanPlan, after HumanSky): once Plating is known and it can afford it, its longest unplated wall is plated, at most humanAi.platesMost at once.
    /// It never draws a plated wall new.</summary>
    partial void HumanPlates(HumanNameTable n)
    {
        if (_w is not { } w) return; var most = _d.HumanAi.PlatesMost; if (most <= 0) return; var k = -1;
        for (var r = 0; r < _d.Buildings.Length; r++) if (PlatingRow(_d.Buildings[r]) && _d.Buildings[r].Whose == Side.Humans && _d.Buildings[r].CanBuild) { k = r; break; }
        if (k < 0) return; var d = _d.Buildings[k]; if (!Unlocked(d.Needs)) return;
        var rising = 0; foreach (var s in w.Buildings) if (!s.Ruin && s.Side == Side.Humans && s.Improves >= 0 && s.Long > 0 && s.Built < 1 && PlatingRow(KindOf(s))) rising++; if (rising >= most) return;
        Structure? best = null; foreach (var s in w.Buildings) { if (s.Side != Side.Humans || s.Ruin || s.Doomed || s.Built < 1 || !IsWallLine(s) || KindOf(s).Name != d.Improves || best is not null && s.Long <= best.Long || PlatingOn(s)) continue; best = s; }
        if (best is null || !HumanAfford(PlatePrice(d, best.Long))) return;
        var o = new Told(OrderKind.Build, -1, best.X, best.Z, best.X, best.Z, What: k, Force: true); if (!CanPlate(o).Can) return; HumanDecide(KeyPlateWall, o);
    }
}
