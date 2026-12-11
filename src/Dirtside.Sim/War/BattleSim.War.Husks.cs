using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.4 (v034-hive, B15; E:/Dirtside-data/v034-prep/plan-v034-hive.md section 5): ruins that stay, on both sides.
// Ours: a building of ours brought down (not taken down, not a line, pile, crate or mine belt, not the ship or a section) lies as a low block (cover, in the way) with a shadow in the wreck
// list (WreckKind.Ruin, Wreck.Of = its Number + 1) holding ruins.ironBack of its iron price. Labourers clear the shadow as a wreck (Deconstruct; the iron lies as a pile) or Biters strip it
// load by load (BattleSim.War.Strip.cs); the ruin sinks as its iron goes and is gone with its shadow. Never by time.
// Theirs: a bug work that fell unburnt leaves a husk for husk.lasts seconds (a low block too); growing the same kind on it costs husk.share of its price and starts at husk.start grown.
// A burnt one leaves char and fades as before. A Cistern's husk holds cistern.spill of its share of the Hive's store for the baskets to dig again; burnt, that share is lost.
// One thread (the step), except the readers marked "any thread". Nothing is made per tick.
public sealed partial class BattleSim
{
    /// <summary>By building slot: how far our staying ruin has sunk (0.85 x the share of its shadow's iron gone). Set when it falls and when Biters strip it; made again once a second.</summary>
    [Save.Made("made again once a second from the wreck list (v034-hive)")] private float[] _sunk = [];
    /// <summary>By place in the wreck list: the slot of the ruin a shadow belongs to (-1 none). Set when it falls; made again once a second.</summary>
    [Save.Made("made again once a second from the wreck list (v034-hive)")] private int[] _shadowSlot = [];

    /// <summary>The height of a staying ruin's block: ruins.coverShare of its kind's, at least ruins.coverLeast m. Never a door (v0.3.4 review): a fallen gate's rubble is in the way of every
    /// way map too, or bugs and trucks would plan through a gap its block still shuts.</summary>
    private Block RuinBox(BattleData.BuildingData d, Structure s) => Box(d, s.X, s.Z, s.Yaw) with { Height = MathF.Max(MathF.Max(0, _d.Ruins.CoverLeast), d.Height * Math.Clamp(_d.Ruins.CoverShare, 0, 1)), Door = false };

    /// <summary>Wreck's end (through Fell): our ruin stays (a low block and its shadow) or a bug work leaves its husk; a Cistern spills.</summary>
    partial void RuinFell(Structure s, bool stood, bool quiet)
    {
        if (_w is not { } w || s == w.Ship || s == w.Hive) return; var d = KindOf(s);
        if (s.Side == Side.Bugs && d.Does == Purpose.Cistern && stood) Spill(s, quiet); // its share of the store: into its husk, or lost
        if (!stood || quiet) return;
        if (s.Side == Side.Humans)
        {
            if (Fixed(s) || Lined(d) || d.Does is Purpose.Pile or Purpose.Crate or Purpose.Mines || d.Cost.Iron <= 0) return;
            var iron = Math.Max(1, (int)MathF.Round(d.Cost.Iron * Math.Clamp(_d.Ruins.IronBack, 0, 1))); var number = AddWreck(s.X, s.Z, s.Yaw, WreckKind.Ruin, iron); if (number < 0) return;
            var list = w.Wrecks; for (var r = 0; r < list.Length; r++) if (list[r].Used && list[r].Number == number) { list[r].Of = s.Number + 1; list[r].First = iron; SizeShadows(); _shadowSlot[r] = s.Slot; break; }
            LieDown(s, d); _sunk[s.Slot] = 0; return;
        }
        if (s.Side == Side.Bugs && !s.Burnt && Husks(d)) LieDown(s, d); // an unburnt bug work: a husk for husk.lasts
    }

    /// <summary>The bug kinds that leave a husk: every grown work but the Hive, a hole, a burrow (a hole in the ground) and the landing's fallen warrens (already ruins of their own).</summary>
    private static bool Husks(BattleData.BuildingData d) => d.Whose == Side.Bugs && d.Does is not (Purpose.Headquarters or Purpose.BugHole or Purpose.Burrow) && !d.Name.EndsWith("_ruin", StringComparison.Ordinal);

    /// <summary>A ruin lies where it fell: in the way (Lies), its low block standing if its kind was solid.</summary>
    private void LieDown(Structure s, BattleData.BuildingData d)
    {
        s.Lies = true; if (!Solid(d)) return; _g.Stand(RuinBox(d, s), true, s.Slot); _w!.Ways.Changed(s.X, s.Z, d.HalfWide + d.HalfDeep); _w.CoverVersion++;
    }

    /// <summary>A staying ruin or husk is gone: its block down, nothing in it. Its shadow (if any) is the caller's.</summary>
    private void RuinEnds(Structure s)
    {
        if (!s.Lies) return; s.Lies = false; s.RuinAt = LongFaded; Array.Clear(s.Has); s.Version++; var d = KindOf(s);
        if (Solid(d)) { _g.Stand(RuinBox(d, s), false, s.Slot); _w!.Ways.Changed(s.X, s.Z, d.HalfWide + d.HalfDeep); } _w!.CoverVersion++;
    }

    /// <summary>Place, before a ruin's slot is given again: its block and its shadow go first (no pile: the oldest ruin made room).</summary>
    partial void RuinGoes(Structure s)
    {
        if (_w is not { } w || !s.Ruin) return; var shadow = ShadowOf(s); if (shadow >= 0) { w.Wrecks[shadow] = default; w.WreckCount--; } RuinEnds(s);
    }

    /// <summary>A growing goes over this husk (the bug player's or the computer's regrowth): it goes now. The landing's fallen warrens are taken down quietly.</summary>
    private void RuinGoes034(Structure h)
    {
        if (!h.Ruin) { Wreck(h, quiet: true); return; } var w = _w!; // a landing's fallen warren: taken down quietly
        if (IsSpill(h) && !w.Hive.Ruin) for (var g = 1; g < WarState.Goods; g++) { w.Hive.Has[g] += h.Has[g]; w.Out[(int)Side.Bugs, g] -= h.Has[g]; } // a Cistern grown again on its husk keeps what was spilt in it
        RuinGoes(h);
    }

    /// <summary>A wreck left the list (cleared, evicted or stripped bare): a ruin's shadow ends its ruin. One thread.</summary>
    private void ShadowGone(in Wreck was)
    {
        CarcassGone(was); // v0.3.5 (contract; v035-bugs, C15): a big dead bug's shadow: its block goes (BattleSim.V035.cs)
        if (was.Kind != WreckKind.Ruin || was.Of <= 0 || _w is not { } w) return; foreach (var s in w.Buildings) if (s.Number == was.Of - 1) { if (s.Ruin) RuinEnds(s); return; }
    }

    /// <summary>RuinAge: a husk ages over husk.lasts; our staying ruin by its shadow's iron gone (never by time). Any thread: reads only.</summary>
    partial void HuskAge(Structure s, ref float age)
    {
        if (!s.Lies) return; if (s.Side == Side.Bugs) { var lasts = MathF.Max(1, _d.Husk.Lasts); age = Math.Clamp((_tick - s.RuinAt) * Dt / lasts, 0, 1); return; }
        if ((uint)s.Slot < (uint)_sunk.Length && (uint)s.Slot < (uint)_w!.Buildings.Count && _sunk[s.Slot] >= 0) { age = _sunk[s.Slot]; return; }
        var k = ShadowOf(s); age = k < 0 ? 1 : Sunk(_w!.Wrecks[k]);
    }

    private static float Sunk(in Wreck r) => r.First <= 0 ? 0 : 0.85f * Math.Clamp(1 - r.IronBack / (float)r.First, 0, 1);

    /// <summary>The place in the wreck list of this ruin's shadow, or -1. Any thread: reads only.</summary>
    private int ShadowOf(Structure s)
    {
        if (_w is not { } w || s.Side != Side.Humans) return -1; var list = w.Wrecks;
        for (var r = 0; r < list.Length; r++) if (list[r].Used && list[r].Kind == WreckKind.Ruin && list[r].Of == s.Number + 1) return r; return -1;
    }

    /// <summary>The ruin a shadow (its place in the wreck list) belongs to, or null. Any thread: reads only.</summary>
    private Structure? RuinOfShadow(int r)
    {
        if (_w is not { } w || (uint)r >= (uint)w.Wrecks.Length || !w.Wrecks[r].Used || w.Wrecks[r].Kind != WreckKind.Ruin || w.Wrecks[r].Of <= 0) return null; var number = w.Wrecks[r].Of - 1;
        if ((uint)r < (uint)_shadowSlot.Length && _shadowSlot[r] is var slot && (uint)slot < (uint)w.Buildings.Count && w.Buildings[slot].Number == number) return w.Buildings[slot];
        foreach (var s in w.Buildings) if (s.Number == number) return s; return null;
    }

    private void SizeShadows()
    {
        var w = _w!; if (_shadowSlot.Length != w.Wrecks.Length) { _shadowSlot = new int[w.Wrecks.Length]; Array.Fill(_shadowSlot, -1); } if (_sunk.Length != WarState.Most) { _sunk = new float[WarState.Most]; Array.Fill(_sunk, -1f); }
    }

    /// <summary>Once a second: the caches made again from the wreck list, and every staying ruin whose time is up or whose shadow is gone ends (a husk faded, its spill with it).</summary>
    private void RuinSweep()
    {
        var w = _w!; SizeShadows(); Array.Fill(_sunk, -1f); var list = w.Wrecks;
        for (var r = 0; r < list.Length; r++)
        {
            if (!list[r].Used || list[r].Kind != WreckKind.Ruin || list[r].Of <= 0) { _shadowSlot[r] = -1; continue; } var s = RuinOfShadow(r); // the cached slot first, checked by its number
            if (s is null || !s.Ruin) { list[r] = default; w.WreckCount--; _shadowSlot[r] = -1; continue; } _shadowSlot[r] = s.Slot; _sunk[s.Slot] = Sunk(list[r]);
        }
        foreach (var s in w.Buildings) { if (!s.Ruin || !s.Lies) continue; if (s.Side == Side.Humans ? _sunk[s.Slot] < 0 : RuinAge(s) >= 1) RuinEnds(s); }
    }

    // ---- Our ruins on the Deconstruct drag

    /// <summary>The shadow (its place in the wreck list) of our staying ruin under x, z, or -1. Any thread: reads only.</summary>
    private int RuinShadowAt(float x, float z)
    {
        if (_w is not { } w) return -1; var list = w.Wrecks;
        for (var r = 0; r < list.Length; r++) { if (!list[r].Used || list[r].Kind != WreckKind.Ruin) continue; if (RuinOfShadow(r) is { Ruin: true } s && Over(s, x, z)) return r; } return -1;
    }

    /// <summary>A shadow whose ruin lies in the box, or under where the drag started.</summary>
    private bool ShadowIn(int r, float lx, float hx, float lz, float hz, float x, float z)
    {
        if (RuinOfShadow(r) is not { Ruin: true } s) return false; var d = KindOf(s); var e = MathF.Max(d.HalfWide, d.HalfDeep);
        return s.X + e >= lx && s.X - e <= hx && s.Z + e >= lz && s.Z - e <= hz && (s.X >= lx && s.X <= hx && s.Z >= lz && s.Z <= hz || Over(s, x, z));
    }

    /// <summary>How far from a wreck's middle its clearing gang stands: 3 m, or just outside a ruin's block (its place in the wreck list), or a big dead bug's (v0.3.5, v035-bugs C15).</summary>
    private float WreckEdge(int r) => RuinOfShadow(r) is { } s ? MathF.Max(KindOf(s).HalfWide, KindOf(s).HalfDeep) + 1.5f : CarcassEdge(r) is var c and > 0 ? c : 3;

    /// <summary>The panel's Deconstruct on our ruin: its shadow is marked to be cleared (or the mark taken off).</summary>
    private void DoomRuin(Structure s, bool doom)
    {
        var k = ShadowOf(s); if (k < 0) return; ref var r = ref _w!.Wrecks[k]; if (doom) r.Doomed = true; else { r.Doomed = false; r.Work = 0; }
    }

    // ---- The ship's computer player (a war played as the bugs) clears our ruins inside its influence

    /// <summary>Its seat key for clearing a ruin (BattleSim.War.HumanMind.cs keys).</summary>
    private const int KeyRuins = 10980;

    /// <summary>HumanPlan: with more free labourers than humanAi.idleLabourers and fewer than humanAi.ruinsAtOnce of our ruins marked, it marks the ruin nearest the ship inside its
    /// influence (a Deconstruct click on it: labourers clear it as a wreck, the iron a pile). One decision a thought.</summary>
    partial void HumanRuins(HumanNameTable n)
    {
        var w = _w!; var h = _d.HumanAi; if (IdleWorkers() <= h.IdleLabourers) return; var list = w.Wrecks; var marked = 0; var best = -1; var bd = float.MaxValue;
        for (var r = 0; r < list.Length; r++)
        {
            if (!list[r].Used || list[r].Kind is not (WreckKind.Ruin or WreckKind.Carcass) /* v0.3.5 (v035-bugs, C15): and a big dead bug lying in its ground */) continue; if (list[r].Doomed) { marked++; continue; } if (!InInfluence(list[r].X, list[r].Z)) continue;
            var d = (list[r].X - w.Ship.X) * (list[r].X - w.Ship.X) + (list[r].Z - w.Ship.Z) * (list[r].Z - w.Ship.Z); if (d < bd) { bd = d; best = r; }
        }
        if (best < 0 || marked >= h.RuinsAtOnce) return; float x = list[best].X, z = list[best].Z; HumanDecide(KeyRuins, new Told(OrderKind.Deconstruct, -1, x, z, x, z));
    }

    // ---- Husks grown again

    /// <summary>The husk a bug growing of this kind at o goes onto: an unburnt one of the same kind within husk.snap (a landing's fallen warren counts for the warrens), the nearest. Null: none.</summary>
    private Structure? HuskFor(in Told o) => (uint)o.What < (uint)_d.Buildings.Length ? HuskOfKind(o.What, o.X, o.Z, MathF.Max(0, _d.Husk.Snap)) : null;

    private Structure? HuskOfKind(int kind, float x, float z, float far)
    {
        if (_w is not { } w || far <= 0) return null; var name = _d.Buildings[kind].Name; Structure? best = null; var bd = far * far;
        foreach (var s in w.Buildings)
        {
            if (s.Side != Side.Bugs) continue; var husk = s.Ruin ? s.Lies && s.Kind == kind : s.Stands && FallenOf(KindOf(s).Name) == name; if (!husk) continue;
            var d2 = (s.X - x) * (s.X - x) + (s.Z - z) * (s.Z - z); if (d2 < bd) { bd = d2; best = s; }
        }
        return best;
    }

    /// <summary>The kind a landing's fallen warren is the husk of: the low one of warren_low, the middle and tall ones of warren_tall; "" none.</summary>
    private static string FallenOf(string name) => name switch { "warren_low_ruin" => "warren_low", "warren_mid_ruin" or "warren_tall_ruin" => "warren_tall", _ => "" };

    /// <summary>A share of a price, each good rounded up.</summary>
    private static Cost Part(in Cost c, float share) => share >= 1 ? c : new Cost((int)MathF.Ceiling(c.Iron * share), (int)MathF.Ceiling(c.Copper * share), (int)MathF.Ceiling(c.Coal * share), (int)MathF.Ceiling(c.Food * share),
        Steel: (int)MathF.Ceiling(c.Steel * share), Stone: (int)MathF.Ceiling(c.Stone * share));

    /// <summary>The computer Hive grows a fallen work again on its husk (husk.share of its price, husk.start grown), where it stood. Null: no husk of it, or nothing to pay with.</summary>
    private Structure? RaiseOn(Structure? fallen)
    {
        if (fallen is not { Ruin: true, Lies: true, Side: Side.Bugs } h) return null; return RaiseOnHusk(h, h.Kind);
    }

    private Structure? RaiseOnHusk(Structure h, int kind)
    {
        var d = _d.Buildings[kind]; var cost = Part(d.Cost, Math.Clamp(_d.Husk.Share, 0, 1)); if (!CanPay(Side.Bugs, cost)) return null;
        var o = new Told(OrderKind.Build, -1, h.X, h.Z, h.X + MathF.Sin(h.Yaw), h.Z + MathF.Cos(h.Yaw), What: kind); if (!CanBuild(o, h.Number, over: true).Can) return null;
        Pay(Side.Bugs, cost); RuinGoes034(h); var s = Place(kind, h.X, h.Z, h.Yaw, Math.Clamp(_d.Husk.Start, 0, 0.99f)); if (s is null) { PayBack(Side.Bugs, cost); return null; }
        s.Price = Math.Clamp(_d.Husk.Share, 0, 1); _hive.PaidPlaces++; Think($"Grows the {d.Shown.ToLowerInvariant()} again on its husk", s.X, s.Z); return s;
    }

    /// <summary>CanGrow: refused because a husk of another kind lies there: say so (the bug player can only grow its own kind on it, or wait for it to go).</summary>
    private BuildGuess HuskInWay(BuildGuess g) => g.Blocker >= 0 && Find(g.Blocker) is { Ruin: true, Lies: true, Side: Side.Bugs } ? g with { Why = WhyWords("husk"), Key = "husk" } : g;

    /// <summary>The building of place k (the Hive, or its colony's burrow), -1 none.</summary>
    private int PlaceBuilding(int k) => k == 0 ? _w!.Hive.Number : _hive.Places[k].Den?.Number ?? -1;

    // ---- The Cistern's spill (B16)

    /// <summary>A Cistern falls: cistern.spill of its share of the store (its room over the whole) leaves the Hive. Unburnt, it lies in its husk; burnt or taken back, it is lost (burnt) or kept (taken back).</summary>
    private void Spill(Structure s, bool quiet)
    {
        var w = _w!; _cisterns = CisternsStanding(); if (quiet || w.Hive.Ruin) return; var room = Math.Max(0, _d.Cistern.Room); if (room <= 0) return; var keep = !s.Burnt;
        for (var g = 1; g < WarState.Goods; g++)
        {
            var whole = BugRoom((Good)g) + room; if (whole <= 0) continue; /* the store's room as it was, this Cistern's with it */ var n = (int)(w.Hive.Has[g] * (room / (float)whole) * Math.Clamp(_d.Cistern.Spill, 0, 1)); n = Math.Clamp(n, 0, w.Hive.Has[g]); if (n <= 0) continue;
            w.Hive.Has[g] -= n; w.Out[(int)Side.Bugs, g] += n; if (keep) s.Has[g] += n;
        }
    }

    /// <summary>A fallen Cistern's husk with goods in it, for the baskets to dig again (any thread: reads only).</summary>
    private bool IsSpill(Structure s) => s.Ruin && s.Lies && s.Side == Side.Bugs && KindOf(s).Does == Purpose.Cistern && HasGoods(s);

    /// <summary>The place's fallen Cistern if its husk still holds goods.</summary>
    private Structure? SpillOf(HivePlace p) => p.Cistern is { } c && IsSpill(c) ? c : null;

    /// <summary>A basket filled from a Cistern's husk: the good it holds most of (Toiled, one thread).</summary>
    private void SpillTaken(int i, ref Body b, Structure s)
    {
        if (!IsSpill(s)) { b.Wait = 3; return; } var g = 1; for (var k = 2; k < WarState.Goods; k++) if (s.Has[k] > s.Has[g]) g = k; var n = Math.Min(Basket(), s.Has[g]); if (n <= 0) { b.Wait = 5; Do(ref b, Act.Idle); return; }
        s.Has[g] -= n; b.Load = (byte)g; b.Many = (ushort)n; b.Wait = 0; Do(ref b, Act.Carry);
    }
}
