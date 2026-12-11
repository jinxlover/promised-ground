using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.4 (v034-stores; plan E:/Dirtside-data/v034-prep/plan-v034-stores.md section 7): the ship's computer player's stores, one decision a thought at most, through HumanDecide as the rest
// of its economy (BattleSim.War.HumanPlan.cs). Quarries come with its mines (humanAi mines "Stone": MineFor gives the quarry). Here: one Magazine (humanAi magazines) near the works that
// make ammunition and humanAi.magazineFromHomes from every home; a Goods yard over the depot nearest the ship when a bulk good has no room left (humanAi.yardsPerAge for each age past
// the first); Ploughed farms over farms and Deep shafts over mines with ore to spare (humanAi.ploughedMost, shaftsMost), each one outline at a time. It never sends labourers to the ship.
// Economy only: the AI commander (Commander.cs) is not touched. Loops over the buildings; nothing made per tick.
public sealed partial class BattleSim
{
    /// <summary>Seat keys of these decisions (beside HumanMind.cs's).</summary>
    private const int KeyMagazine = 10741, KeyYard = 10742, KeyPloughed = 10743, KeyShaft = 10744;
    /// <summary>A mine with less ore than this left isn't worth a Deep shaft.</summary>
    private const int ShaftLeast = 20000;

    /// <summary>The kinds it builds, found once by name (and again when the numbers change): -1 when the data lacks one or it can't be built.</summary>
    [Save.Made("found again from the numbers after a load, and when they change")] private BattleData? _storesOf;
    [Save.Made("found again from the numbers after a load, and when they change")] private int _quarryKind = -1, _magazineKind = -1, _yardKind = -1, _shaftKind = -1, _ploughedKind = -1;

    private void StoresKinds()
    {
        if (ReferenceEquals(_storesOf, _d)) return; _storesOf = _d;
        int Of(string name) { var k = BuildingKind(name); return k >= 0 && _d.Buildings[k].Whose == Side.Humans && _d.Buildings[k].CanBuild ? k : -1; }
        _quarryKind = -1; for (var k = 0; k < _d.Buildings.Length; k++) { var b = _d.Buildings[k]; if (b.Whose == Side.Humans && b.CanBuild && b.Does == Purpose.Mine && b.Improves is not { Length: > 0 } && Digs(b, Good.Stone)) { _quarryKind = k; break; } }
        _magazineKind = Of("magazine"); _yardKind = Of("goods_yard"); _shaftKind = Of("deep_shaft"); _ploughedKind = Of("ploughed_farm");
    }

    /// <summary>The mine kind it puts on a field of this good: the quarry on stone, else its mine (HumanMines).</summary>
    private int MineFor(HumanNameTable n, Good g) { if (g != Good.Stone) return n.MineKind; StoresKinds(); return _quarryKind; }

    /// <summary>HumanPlan, after the defences.</summary>
    partial void HumanStores(HumanNameTable n)
    {
        if (_w is not { } w || w.Ship.Ruin) return; StoresKinds(); var h = _d.HumanAi;
        if (HumanMagazine(h)) return;
        if (HumanYard(h)) return;
        if (HumanImproveOne(KeyPloughed, _ploughedKind, Math.Max(0, h.PloughedMost), 0)) return;
        HumanImproveOne(KeyShaft, _shaftKind, Math.Max(0, h.ShaftsMost), ShaftLeast);
    }

    /// <summary>One Magazine (humanAi.magazines) beside the works that make ammunition, humanAi.magazineFromHomes from every home of ours. True: decided.</summary>
    private bool HumanMagazine(BattleData.HumanAiData h)
    {
        var k = _magazineKind; if (k < 0 || h.Magazines <= 0) return false; var d = _d.Buildings[k]; if (!Unlocked(d.Needs) || Ours(k, out var pending) >= h.Magazines || pending > 0 || !CanPay(Side.Humans, d.Cost)) return false;
        Structure? works = null; var w = _w!; var ship = new Vector2(w.Ship.X, w.Ship.Z); var bd = float.MaxValue;
        foreach (var s in w.Buildings) { if (s.Side != Side.Humans || !s.Stands || !Maker(s) || !Ammo(MadeBy(s))) continue; var a = Vector2.DistanceSquared(ship, new(s.X, s.Z)); if (a < bd) { bd = a; works = s; } }
        if (works is null) return false; // nothing makes ammunition yet: no need of one
        var whole = MathF.Sqrt(d.HalfWide * d.HalfWide + d.HalfDeep * d.HalfDeep); var c = new Vector2(works.X, works.Z); var step = MathF.Max(d.HalfWide, d.HalfDeep) * 2 + 4; var tries = Math.Max(1, h.Spiral); var turn = k * 1.3f + w.Buildings.Count * 0.37f;
        var r0 = MathF.Max(KindOf(works).HalfWide, KindOf(works).HalfDeep) + whole + 6;
        for (var t = 0; t < tries; t++)
        {
            var a = turn + t * 2.39996f; var p = c + new Vector2(MathF.Sin(a), MathF.Cos(a)) * (r0 + step * MathF.Sqrt(t));
            if (!HumanOnMap(p, whole + 20) || NeedsInfluence(d) && EdgeDepth(p.X, p.Y) < whole || !HumanRoom(d, k, p) || NearHome(p, h.MagazineFromHomes + whole)) continue;
            var f = ship - p; var l = f.Length(); var to = l < 1 ? p + new Vector2(0, 10) : p + f / l * 10; var o = new Told(OrderKind.Build, -1, p.X, p.Y, to.X, to.Y, What: k);
            var g = CanBuild(o); if (!g.Can || !g.CanPay) continue; HumanDecide(KeyMagazine, o); return true;
        }
        return false;
    }

    /// <summary>A home of ours (built or rising) within so far of p.</summary>
    private bool NearHome(Vector2 p, float far)
    {
        foreach (var s in _w!.Buildings) { if (s.Side != Side.Humans || s.Ruin || KindOf(s).Does != Purpose.Home) continue; var r = far + MathF.Max(KindOf(s).HalfWide, KindOf(s).HalfDeep); if (Vector2.DistanceSquared(p, new(s.X, s.Z)) < r * r) return true; }
        return false;
    }

    /// <summary>A Goods yard over the depot nearest the ship while a bulk good has no room left in the network, at most humanAi.yardsPerAge for each age past the first. True: decided.</summary>
    private bool HumanYard(BattleData.HumanAiData h)
    {
        var k = _yardKind; if (k < 0) return false; var d = _d.Buildings[k]; if (!Unlocked(d.Needs) || !CanPay(Side.Humans, d.Cost)) return false;
        if (Ours(k, out var pending) >= Math.Max(0, h.YardsPerAge) * Math.Max(0, AgeOf() - 1) || pending > 0) return false;
        var full = false; for (var g = 1; g < WarState.Goods && !full; g++) if (Bulk((Good)g) && NetCap((Good)g) > 0 && NetStock((Good)g) >= NetCap((Good)g)) full = true; if (!full) return false;
        return HumanImprove(KeyYard, k, 0);
    }

    /// <summary>One more of a better kind over the old one nearest the ship, while fewer than most stand or rise and none is rising. True: decided.</summary>
    private bool HumanImproveOne(int key, int k, int most, int left)
    {
        if (k < 0 || most <= 0) return false; var d = _d.Buildings[k]; if (!Unlocked(d.Needs) || !CanPay(Side.Humans, d.Cost) || Ours(k, out var pending) >= most || pending > 0) return false;
        return HumanImprove(key, k, left);
    }

    /// <summary>Improve: kind k over the standing building it improves nearest the ship (a mine only with more than left ore in its field). True: decided.</summary>
    private bool HumanImprove(int key, int k, int left)
    {
        var w = _w!; var d = _d.Buildings[k]; if (d.Improves is not { Length: > 0 } from) return false; var ship = new Vector2(w.Ship.X, w.Ship.Z); Structure? best = null; var bd = float.MaxValue;
        foreach (var s in w.Buildings)
        {
            if (s.Side != Side.Humans || !s.Stands || s.Doomed || KindOf(s).Name != from) continue;
            if (left > 0 && (s.Patch < 0 || (uint)s.Patch >= (uint)w.Planet.Patches.Length || w.Planet.Patches[s.Patch].Left <= left)) continue;
            var taken = false; foreach (var t in w.Buildings) if (t.Improves == s.Number && !t.Ruin) { taken = true; break; } if (taken) continue;
            var a = Vector2.DistanceSquared(ship, new(s.X, s.Z)); if (a < bd) { bd = a; best = s; }
        }
        if (best is null) return false; var o = new Told(OrderKind.Build, -1, best.X, best.Z, best.X + MathF.Sin(best.Yaw) * 10, best.Z + MathF.Cos(best.Yaw) * 10, What: k, Force: true);
        var g = CanBuild(o); if (!g.Can || !g.CanPay) return false; HumanDecide(key, o); return true;
    }
}
