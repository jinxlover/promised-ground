using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v034-hand (B22): the bug player's meeting point. A right click with the Great Comb or a Burrow in hand gives OrderKind.Rally (the same order as ours): it sets where that place's new
// households go (Structure.RallyX, RallyZ, already saved; RallyOn stays -1: the bugs never meet at a building). A household raised there afterwards walks to it and rests, held, until the
// person orders it (the swarm leaves a held household be). The computer Hive never sets one, so nothing changes for it. One thread (orders between steps; RaiseQueued in the war's step).
public sealed partial class BattleSim
{
    /// <summary>BugGive, OrderKind.Rally: o.Group is the building (the Great Comb, or a place's Burrow), standing and ours; X, Z the spot. Anything else is refused with "place".</summary>
    partial void BugRally(in Told o)
    {
        if (_w is null || Find(o.Group) is not { } s || s.Side != Side.Bugs || s.Ruin || PlaceOfNests(s) < 0) { _bugWhy = "place"; return; }
        var legged = false; RallyLeg(s, o, ref legged); if (legged) return; // v0.3.6 (contract; v036-legs, D22): Shift adds a leg (BattleSim.V036.cs)
        s.RallyOn = -1; s.RallyX = o.X; s.RallyZ = o.Z;
    }

    /// <summary>RaiseQueued: household <paramref name="house"/> was raised at place k. When the place's building has a meeting point beyond its own footprint, the household is taken (held, as
    /// any person's order holds it) and walks there.</summary>
    partial void NestRaisedAt(int k, int house)
    {
        if (_w is not { } w || (uint)k >= (uint)_hive.Places.Count || (uint)house >= (uint)_houses.Length) return;
        var s = k == 0 ? w.Hive : _hive.Places[k].Den; if (s is null || s.Ruin || float.IsNaN(s.RallyX) || float.IsNaN(s.RallyZ)) return;
        var d = KindOf(s); var own = MathF.Max(d.HalfWide, d.HalfDeep); float dx = s.RallyX - s.X, dz = s.RallyZ - s.Z; if (dx * dx + dz * dz <= own * own) return; // the spot it was grown on: no meeting point set
        var h = _houses[house]; if (h.Used == 0) return; Take(h); GiveNest(h, new Told(OrderKind.Move, 0, s.RallyX, s.RallyZ));
    }
}
