using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.3 (v033-ages, H02): the Hive's mirror of the ages. It does not research: it grows three works in the open beside the Great Comb (hive.json growths: the Turning place, the
// Hearth, the Moulting hall; war.json buildings of Purpose.Growth). Each needs a count of the dead carried home (either side, HiveMind.BodiesHome, counted in BroughtHome) and its price in
// matter; it is put down as an outline and Masons raise it like every bug work, so it can be shelled while it grows. A growth counts when the work stands (HiveMind.WorksGrown; its growth is
// 1 + WorksGrown, and lessons with a higher hive.json "growth" wait: the gate is in HiveLearn and LessonWhy). While a work stands the Great Comb's place holds growths.rows[k].room more bugs;
// when it first stands, tall warrens are put down in the Comb's ring. A work brought down while growing gives nothing back, and the computer Hive waits growths.again before it tries again.
// The computer Hive grows by itself between its attacks, keeping growths.reserve food back; the bug player grows with OrderKind.Grow from the Grow bar. One thread. Nothing allocated per tick.
public sealed partial class BattleSim
{
    /// <summary>Where a work is put, metres from the Great Comb (least, most): its row's "at", else growths "at"; null: neither (it can't be put down).</summary>
    private float[]? GrowRing(BattleData.GrowthRow row) => row.At is { Length: >= 2 } a ? a : Gw.At is { Length: >= 2 } g ? g : null;

    /// <summary>A bug building kind of the Hive's grown works (Purpose.Growth).</summary>
    private bool GrowthKind(int kind) => (uint)kind < (uint)_d.Buildings.Length && _d.Buildings[kind].Whose == Side.Bugs && _d.Buildings[kind].Does == Purpose.Growth;

    /// <summary>The next growth row (hive.json growths.rows, by WorksGrown), or null when all have stood.</summary>
    private BattleData.GrowthRow? NextGrowth() { var rows = Gw.Rows; var k = _hive.WorksGrown; return rows is not null && k >= 0 && k < rows.Length ? rows[k] : null; }

    partial void StepGrowths()
    {
        var w = _w!; var m = _hive; var rows = Gw.Rows; if (rows is null || rows.Length == 0 || m.Places.Count == 0) return;
        if (m.GrowthWork.Length < rows.Length) { var old = m.GrowthWork.Length; Array.Resize(ref m.GrowthWork, rows.Length); for (var k = old; k < rows.Length; k++) m.GrowthWork[k] = -1; } // an old save's
        // 1. The outline growing now: brought down (nothing comes back), or standing (the growth counts).
        if (m.Growing >= 0)
        {
            var s = Find(m.Growing); if (s is null || s.Ruin) { m.Growing = -1; m.GrowLostAt = _tick; if (s is not null) Think($"Lost the {_d.Buildings[s.Kind].Shown.ToLowerInvariant()} while it grew", s.X, s.Z); }
            else if (s.Built >= 1) WorkStood(s);
        }
        // 2. The Great Comb's room: its own, and each work's while it stands.
        { var room = _d.Hive.Home; for (var k = 0; k < Math.Min(m.WorksGrown, rows.Length); k++) if (m.GrowthWork[k] >= 0 && Find(m.GrowthWork[k]) is { Ruin: false }) room += Math.Max(0, rows[k].Room); m.Places[0].BaseRoom = room; m.Places[0].Room = room + m.Places[0].WarrenRoom; } // v0.3.4 (v034-hive, B06): and its housing warrens' room
        // 3. The computer Hive puts its next work down: between its attacks, with the dead home and the price paid, keeping its food reserve. A decision as any other (the Seat's wait).
        if (PersonBugs || On(CheatKind.CommandBugs) || w.Hive.Ruin) return;
        if (NextGrowth() is not { } row) return; var kind = BuildingKind(row.Building); if (kind < 0) return; var c = _d.Buildings[kind].Cost; var reserve = (int)MathF.Ceiling(MathF.Max(0, Gw.Reserve));
        var can = m.Growing < 0 && m.BodiesHome >= row.Dead && (_tick - m.GrowLostAt) * Dt >= Gw.Again && (m.Now is null || m.Now.Phase == HiveAttack.Ended) && CanPay(Side.Bugs, c with { Food = c.Food + reserve });
        if (!Noticed(GrowClock, can) || GrowRing(row) is not { } at) return;
        var put = Raise(row.Building, w.Hive.X, w.Hive.Z, a0(at), MathF.Max(a0(at), at[1])); if (put is null) return; m.Growing = put.Number; Think($"Grows a {_d.Buildings[put.Kind].Shown.ToLowerInvariant()}", put.X, put.Z);
        static float a0(float[] at) => MathF.Max(0, at[0]);
    }

    /// <summary>A work of the Hive has stood: the growth counts (once), its tall warrens are put down in the Comb's ring as outlines the Masons raise.</summary>
    private void WorkStood(Structure s)
    {
        var m = _hive; var rows = Gw.Rows; m.Growing = -1; if (rows is null || m.WorksGrown >= rows.Length) return; var k = m.WorksGrown;
        if (k < m.GrowthWork.Length) m.GrowthWork[k] = s.Number; m.WorksGrown++; var many = PutWarrens(Math.Max(0, rows[k].Warrens));
        Think($"Has grown the {_d.Buildings[s.Kind].Shown.ToLowerInvariant()}: growth {GrowthNow}, {many} warrens put down", s.X, s.Z);
    }

    /// <summary>Tall warrens as outlines in the Great Comb's ring (stacks.hiveRing), where they fit. How many were put down.</summary>
    private int PutWarrens(int many)
    {
        var w = _w!; var kind = BuildingKind("warren_tall"); if (kind < 0 || many <= 0) return 0; if (St.HiveRing is not { Length: 2 } ring) return 0; var placed = new List<Vector2>();
        foreach (var s in w.Buildings) if (!s.Ruin && KindOf(s).Name.StartsWith("warren_", StringComparison.Ordinal)) placed.Add(new(s.X, s.Z)); var put = 0;
        for (var n = 0; n < 48 && put < many; n++)
        {
            var a = (_tick * 0.37f + n * 2.39996f) % MathF.Tau; var rr = ring[0] + (ring[1] - ring[0]) * (n % 6) / 5f; float x = w.Hive.X + MathF.Sin(a) * rr, z = w.Hive.Z + MathF.Cos(a) * rr;
            if (!WarrenFits(kind, x, z, a, placed)) continue; if (Place(kind, x, z, a, 0) is null) break; placed.Add(new(x, z)); put++;
        }
        return put;
    }

    // ---- The bug player's Grow

    /// <summary>Why the bug player may not put this work down here ("" it may): kind, growing, growth, dead, ring, place, pay (WhyWords words them; the window from bug_names.json).</summary>
    private string GrowWorkWhy(in Told o, bool place = true)
    {
        var w = _w; if (w is null || !GrowthKind(o.What)) return "kind"; var m = _hive;
        if (m.Growing >= 0 && Find(m.Growing) is { Ruin: false, Built: < 1 }) return "growing";
        if (NextGrowth() is not { } row || BuildingKind(row.Building) != o.What) return "growth";
        if (m.BodiesHome < row.Dead) return "dead";
        if (GrowRing(row) is not { } at) return "ring"; float dx = o.X - w.Hive.X, dz = o.Z - w.Hive.Z; var d2 = dx * dx + dz * dz; if (d2 < at[0] * at[0] || d2 > at[1] * at[1]) return "ring";
        if (place && !CanBuild(o, -1).Can) return "place";
        if (!CanPay(Side.Bugs, _d.Buildings[o.What].Cost)) return "pay";
        return "";
    }

    /// <summary>IWar.CanBuild for a growth work in a war played as the bugs: the ordinary checks, then the growth's own (so the ghost says why).</summary>
    private BuildGuess CanGrowWork(in Told o) { var g = CanBuild(o, -1); if (!g.Can) return g; var why = GrowWorkWhy(o, place: false); return why.Length == 0 ? g : g with { Can = false, Why = WhyWords(why) }; }

    partial void GrowOrder(in Told o)
    {
        var why = GrowWorkWhy(o); if (why.Length > 0) { _bugWhy = why; return; } var d = _d.Buildings[o.What]; var m = _hive;
        Pay(Side.Bugs, d.Cost); var s = Place(o.What, o.X, o.Z, Faces(o), 0); if (s is null) { PayBack(Side.Bugs, d.Cost); _bugWhy = "place"; return; }
        m.Growing = s.Number; m.PaidPlaces++; Think($"The person grows a {d.Shown.ToLowerInvariant()}", o.X, o.Z);
    }

    partial void GrowthSummary(ref BugNow v)
    {
        var row = NextGrowth(); var next = row is null ? -1 : BuildingKind(row.Building); var part = _hive.Growing >= 0 && Find(_hive.Growing) is { } s ? Math.Clamp(s.Built, 0, 1) : 0;
        v = v with { GrowNext = next, DeadNeed = row?.Dead ?? 0, GrowPart = part };
    }

    // ---- The cheat (F12): the next work stands now, finished, unpaid, counted at once

    private string HiveGrowsCheat()
    {
        var w = _w; if (w is null) return "Only in a war"; if (w.Hive.Ruin) return "The Hive is down"; if (_hive.Places.Count == 0) return "The Hive has not landed yet";
        if (NextGrowth() is not { } row) return "The Hive has grown all it can"; var kind = BuildingKind(row.Building); if (kind < 0) return "Nothing like that";
        Structure? s = null; if (_hive.Growing >= 0 && Find(_hive.Growing) is { Ruin: false } g && g.Kind == kind) { s = g; if (s.Built < 1) { s.Busy = 0; s.Hands = 0; s.GainNow = 0; Finish(s); } }
        if (s is null)
        {
            if (GrowRing(row) is not { } at) return "No room for it"; if (!Spot(kind, w.Hive.X, w.Hive.Z, (_tick % 628) / 100f, MathF.Max(0, at[0]), MathF.Max(at[0], at[1]), out var px, out var pz)) return "No room for it";
            s = Place(kind, px, pz, MathF.Atan2(px - w.Hive.X, pz - w.Hive.Z), 1); if (s is null) return "No more buildings fit";
        }
        StepGrowthsSoon(); WorkStood(s); return $"The Hive has grown the {_d.Buildings[kind].Shown}";
    }

    /// <summary>The growing outline (if any) is not this one's: let StepGrowths find it again.</summary>
    private void StepGrowthsSoon() { var rows = Gw.Rows; var m = _hive; if (rows is not null && m.GrowthWork.Length < rows.Length) { var old = m.GrowthWork.Length; Array.Resize(ref m.GrowthWork, rows.Length); for (var k = old; k < rows.Length; k++) m.GrowthWork[k] = -1; } }
}
