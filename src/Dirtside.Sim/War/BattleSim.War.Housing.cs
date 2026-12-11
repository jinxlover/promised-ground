using System.Numerics;

namespace Dirtside.Sim.Battle;

// v0.3.4 (v034-hive; E:/Dirtside-data/v034-prep/plan-v034-hive.md sections 3, 4, 6): the Hive's base building, once a second for both hands (StepHive034, second 13).
// B06 housing: a warren grown as housing (Structure.Housing; by the bug player's Grow or the computer Hive's step here) adds hive.json warrens.low or .tall bugs of room to the nearest
// standing place within bugPlayer.placeReach; the landing's warrens and the growth works' tall ones stay as they were (no room), so v0.3.3's room is unchanged without them.
// B12 (the bugs' half): the Hive's room is real: the Great Comb holds its row's holds of each good, each standing Cistern hive.json cistern.room more; a basket at a full store waits,
// and what the dead give back waits as owed. B14: Masons mend hurt works while it is quiet, paid in sap. B16: Basket bugs empty at the nearer of their burrow and their place's Cistern.
// The computer Hive grows housing warrens, Cisterns and Listening floors here, each a decision through the seat's clocks. One thread, nothing made per tick.
public sealed partial class BattleSim
{
    /// <summary>Standing Cisterns at the last count (once a second, and when one falls).</summary>
    [Save.Made("counted again once a second (v034-hive)")] private int _cisterns;

    partial void StepHive034()
    {
        if (_w is not { } w || _hive.Places.Count == 0) return;
        _cisterns = CisternsStanding(); CountHousing(); PayOwed(); RuinSweep(); StripErrands(); Feel();
        if (PersonBugs || On(CheatKind.CommandBugs) || w.Hive.Ruin) return; // the person grows its own
        HiveHousing(); HiveCistern(); HiveFeeler();
    }

    // ---- B06: housing

    /// <summary>The place a housing warren adds room to: the nearest standing place within bugPlayer.placeReach, or -1.</summary>
    private int HousingPlace(Structure s)
    {
        var m = _hive; var reach = MathF.Max(0, Bp.PlaceReach); var best = -1; var bd = reach * reach;
        for (var k = 0; k < m.Places.Count; k++) { var p = m.Places[k]; if (p.State != HivePlace.Standing) continue; var d = (p.X - s.X) * (p.X - s.X) + (p.Z - s.Z) * (p.Z - s.Z); if (d <= bd) { bd = d; best = k; } }
        return best;
    }

    /// <summary>Housing warrens of place k, standing or growing (the bug player's Grow counts them against warrens.most).</summary>
    private int HousingAt(int k) { var n = 0; foreach (var s in _w!.Buildings) if (s.Housing && !s.Ruin && s.Side == Side.Bugs && HousingPlace(s) == k) n++; return n; }

    /// <summary>The room a standing housing warren adds (warrens.tall for the tall one).</summary>
    private int RoomOf(Structure s) => KindOf(s).Name == "warren_tall" ? Math.Max(0, _d.Warrens.Tall) : Math.Max(0, _d.Warrens.Low);

    /// <summary>Once a second: each place's housing warrens and the room they add; a colony's room is its own and theirs (the Great Comb's is summed in StepGrowths).</summary>
    private void CountHousing()
    {
        var m = _hive; foreach (var p in m.Places) { p.WarrenRoom = 0; p.Warrens = 0; }
        foreach (var s in _w!.Buildings) { if (!s.Housing || !s.Stands || s.Side != Side.Bugs) continue; var k = HousingPlace(s); if (k < 0) continue; var p = m.Places[k]; p.Warrens++; p.WarrenRoom += RoomOf(s); }
        for (var k = 0; k < m.Places.Count; k++) { var p = m.Places[k]; if (p.BaseRoom < 0) p.BaseRoom = p.Room; p.Room = p.BaseRoom + p.WarrenRoom; }
    }

    /// <summary>The computer Hive (every warrens.every s at most): a standing place warrens.full of its room full, under warrens.most, with food over growths.reserve, grows a housing
    /// warren in its ring (a tall one once its growth allows and it can pay), on a husk of that kind first. A decision through the seat (HousingClock).</summary>
    private void HiveHousing()
    {
        var w = _w!; var m = _hive; var wd = _d.Warrens; if ((_tick - m.HousingAt) * Dt < MathF.Max(1, wd.Every)) return;
        int low = BuildingKind("warren_low"), tall = BuildingKind("warren_tall"); if (low < 0 || tall < 0) return; var reserve = (int)MathF.Ceiling(MathF.Max(0, Gw.Reserve));
        var at = -1; var kind = -1;
        for (var k = 0; k < m.Places.Count && at < 0; k++)
        {
            var p = m.Places[k]; if (p.State != HivePlace.Standing || k > 0 && p.Den is not { Stands: true } || p.Room <= 0 || p.Bugs < p.Room * wd.Full || p.Warrens + Growing(k) >= wd.Most) continue;
            if (GrowthNow >= wd.TallGrowth && Affords(tall)) { at = k; kind = tall; } else if (Affords(low)) { at = k; kind = low; }
        }
        if (!Noticed(HousingClock, at >= 0) || at < 0) return; var pl = m.Places[at]; m.HousingAt = _tick;
        var s = HuskOfKind(kind, pl.X, pl.Z, MathF.Max(0, Bp.PlaceReach) * 0.5f) is { } husk ? RaiseOnHusk(husk, kind) : null; s ??= RaiseHousing(pl, at, kind);
        if (s is null) return; s.Housing = true; Think($"Full: grows a {_d.Buildings[kind].Shown.ToLowerInvariant()} to live in", s.X, s.Z);
        bool Affords(int kk) { var c = _d.Buildings[kk].Cost; return CanPay(Side.Bugs, c with { Food = c.Food + reserve }); }
        int Growing(int k) { var n = 0; foreach (var b in w.Buildings) if (b.Housing && !b.Ruin && b.Built < 1 && b.Side == Side.Bugs && HousingPlace(b) == k) n++; return n; }
    }

    [Save.Made("scratch of one housing look (v034-hive)")] private readonly List<Vector2> _warrenSpots = new(64);

    /// <summary>A housing warren as an outline in its place's ring (stacks.ring; the Great Comb's stacks.hiveRing), paid; Masons grow it. Null: no spot or nothing to pay with.</summary>
    private Structure? RaiseHousing(HivePlace p, int k, int kind)
    {
        var cost = _d.Buildings[kind].Cost; if (!CanPay(Side.Bugs, cost)) return null; var ring = (k == 0 ? St.HiveRing : St.Ring) is { Length: 2 } r ? r : [40f, 140f];
        var placed = _warrenSpots; placed.Clear(); foreach (var s in _w!.Buildings) if (!s.Ruin && KindOf(s).Name.StartsWith("warren_", StringComparison.Ordinal)) placed.Add(new(s.X, s.Z));
        for (var n = 0; n < 36; n++)
        {
            var a = (_tick * 0.37f + n * 2.39996f) % MathF.Tau; var rr = ring[0] + (ring[1] - ring[0]) * (n % 6) / 5f; float x = p.X + MathF.Sin(a) * rr, z = p.Z + MathF.Cos(a) * rr; if (!WarrenFits(kind, x, z, a, placed)) continue;
            Pay(Side.Bugs, cost); var s = Place(kind, x, z, a, 0); if (s is null) { PayBack(Side.Bugs, cost); return null; } _hive.PaidPlaces++; return s;
        }
        return null;
    }

    // ---- B12 and B16: the store's room, the Cisterns

    private int CisternsStanding() { var n = 0; foreach (var s in _w!.Buildings) if (s.Side == Side.Bugs && s.Stands && KindOf(s).Does == Purpose.Cistern) n++; return n; }

    /// <summary>What the Hive's one store holds of a good at most: the Great Comb's row, and cistern.room for each standing Cistern.</summary>
    private int BugRoom(Good g) { var w = _w!; return (w.Hive.Ruin ? 0 : MostOf(w.Hive, g)) + _cisterns * Math.Max(0, _d.Cistern.Room); }

    /// <summary>What the dead gave back goes into the store while there is room; the rest stays owed (once a second, and as a body comes home).</summary>
    private void PayOwed()
    {
        var w = _w!; var m = _hive;
        for (var g = 1; g < WarState.Goods; g++)
        {
            var whole = (int)m.Owed[g]; if (whole <= 0) continue; if (w.Hive.Ruin) { m.Owed[g] -= whole; continue; }
            var n = Math.Min(whole, Math.Max(0, BugRoom((Good)g) - w.Hive.Has[g])); if (n <= 0) continue; m.Owed[g] -= n; w.Hive.Has[g] += n; w.In[(int)Side.Bugs, g] += n; m.Returned += n;
        }
    }

    /// <summary>Where a carrier of this household empties: its burrow's mouth, or its place's standing Cistern when that is nearer to x, z (a spot at its rim). Any thread: reads only.</summary>
    private (float X, float Z) DropAt(Household h, float x, float z)
    {
        if (HomePlace(h) is not { Cistern: { Stands: true } c } || c.Side != Side.Bugs) return (h.HomeX, h.HomeZ);
        var d = KindOf(c); float dx = x - c.X, dz = z - c.Z, l = MathF.Max(0.01f, MathF.Sqrt(dx * dx + dz * dz)), e = MathF.Max(d.HalfWide, d.HalfDeep) + 1.5f; float cx = c.X + dx / l * e, cz = c.Z + dz / l * e;
        return (cx - x) * (cx - x) + (cz - z) * (cz - z) < (h.HomeX - x) * (h.HomeX - x) + (h.HomeZ - z) * (h.HomeZ - z) ? (cx, cz) : (h.HomeX, h.HomeZ);
    }

    /// <summary>The computer Hive: a place whose dig lies farther than cistern.far from its home, with no Cistern, grows one between them, 30 to 60 m from the dig, inside a link circle
    /// (on its husk first). A decision through the seat (CisternClock).</summary>
    private void HiveCistern()
    {
        var w = _w!; var m = _hive; var kind = BuildingKind("cistern"); if (kind < 0 || (_tick - m.CisternAt) * Dt < 60) return; var cost = _d.Buildings[kind].Cost; var far = MathF.Max(0, _d.Cistern.Far);
        var at = -1; for (var k = 0; k < m.Places.Count && at < 0; k++)
        {
            var p = m.Places[k]; if (p.State != HivePlace.Standing || p.Pit is not { Stands: true } pit || p.Cistern is { Ruin: false }) continue; var (hx, hz) = k == 0 ? (w.Hive.X, w.Hive.Z) : p.Den is { } den ? (den.X, den.Z) : (p.X, p.Z);
            if ((pit.X - hx) * (pit.X - hx) + (pit.Z - hz) * (pit.Z - hz) > far * far && CanPay(Side.Bugs, cost)) at = k;
        }
        if (!Noticed(CisternClock, at >= 0) || at < 0) return; var pl = m.Places[at]; m.CisternAt = _tick;
        Structure? s = pl.Cistern is { Ruin: true, Lies: true } old ? RaiseOn(old) : null;
        if (s is null)
        {
            var pit = pl.Pit!; var (hx, hz) = at == 0 ? (w.Hive.X, w.Hive.Z) : pl.Den is { } den ? (den.X, den.Z) : (pl.X, pl.Z); var a = MathF.Atan2(hx - pit.X, hz - pit.Z);
            if (Spot(kind, pit.X, pit.Z, a, 30, 60, out var px, out var pz) && CircleAt(px, pz) >= 0) { Pay(Side.Bugs, cost); s = Place(kind, px, pz, a, 0); if (s is null) PayBack(Side.Bugs, cost); else m.PaidPlaces++; }
        }
        if (s is null) return; pl.Cistern = s; Think("Its dig is far from home: grows a store beside it", s.X, s.Z);
    }

    /// <summary>The computer Hive: a woken place with no Listening floor grows one near its middle (on its husk first). A decision through the seat (FeelerClock).</summary>
    private void HiveFeeler()
    {
        var w = _w!; var m = _hive; var kind = BuildingKind("listening_floor"); if (kind < 0 || (_tick - m.FeelerAt) * Dt < 60) return; var cost = _d.Buildings[kind].Cost;
        var at = -1; for (var k = 0; k < m.Places.Count && at < 0; k++) { var p = m.Places[k]; if (p.State != HivePlace.Standing || p.Feeler is { Ruin: false } || w.WokenAt < 0 && (k == 0 || p.AwakeAt < 0) /* v0.3.5 (v035-bugs, C08): once the Hive turned to war every colony may grow its floor, not only one woken by itself */ || k > 0 && p.Den is not { Stands: true }) continue; if (CanPay(Side.Bugs, cost)) at = k; }
        if (!Noticed(FeelerClock, at >= 0) || at < 0) return; var pl = m.Places[at]; m.FeelerAt = _tick;
        var s = (pl.Feeler is { Ruin: true, Lies: true } old ? RaiseOn(old) : null) ?? Raise("listening_floor", pl.X, pl.Z, 30, 90); if (s is null) return; pl.Feeler = s; Think("Woken: grows a floor to feel them coming", s.X, s.Z);
    }

    // ---- B14: Masons mend

    /// <summary>A bug work Masons may mend now: finished, standing, not the Hive or a hole, health under its whole, and quiet round it (no shots there lately).</summary>
    private bool BugMending(Structure s) => s.Side == Side.Bugs && s.Built >= 1 && !s.Ruin && s != _w!.Hive && KindOf(s).Does is not (Purpose.BugHole or Purpose.Headquarters) && Md.Mend > 0 && s.Hp < FullHp(s) && QuietAt(s.X, s.Z);
    /// <summary>A work hurt enough to send Masons to it (under masons.mendBelow of its health).</summary>
    private bool Hurt034(Structure s) => BugMending(s) && s.Hp < FullHp(s) * Math.Clamp(Md.MendBelow, 0, 1);
    /// <summary>The store can pay what mending s owes, and some sap more: otherwise its Masons go home (outlines already paid for get the hands).</summary>
    private bool MendPaid(Structure s) => CanPay(Side.Bugs, new Cost(0, 0, 0, Math.Max(1, (int)MathF.Ceiling(s.Mended))));

    /// <summary>Every tick, a finished work with Masons at it: masons.mend health a second each (at most masons.mendMost), masons.mendSap sap for each 100 health, paid as it comes whole.
    /// No sap: it waits. A fight near ends it (MasonsHive sends them home within the second).</summary>
    private void MendBugWork(Structure s, BattleData.MasonsData md)
    {
        if (!BugMending(s)) { s.Hands = 0; if (s.Why is "Mending" or "Waiting for sap") s.Why = ""; return; } var full = FullHp(s);
        var owed = (int)s.Mended; if (owed >= 1) { var c = new Cost(0, 0, 0, owed); if (!CanPay(Side.Bugs, c)) { s.Why = "Waiting for sap"; return; } Pay(Side.Bugs, c); s.Mended -= owed; }
        var hp = MathF.Min(full - s.Hp, MathF.Max(0, md.Mend) * MathF.Min(s.Hands, MathF.Max(0, md.MendMost)) * Dt); if (hp <= 0) return;
        if (Lined(KindOf(s).Does)) { var was = s.Hp; MendPieces(s, hp / MathF.Max(0.01f, _d.Builders.Mend)); hp = MathF.Max(0, s.Hp - was); } else s.Hp += hp; // v0.3.4 join: a Ridge is mended piece by piece (walls' MendPieces; its health is its pieces')
        s.Mended += hp / 100 * MathF.Max(0, md.MendSap); s.Why = "Mending";
        if (s.Hp >= full) { s.Hp = full; s.Hands = 0; s.Why = ""; } s.Version++;
    }
}
