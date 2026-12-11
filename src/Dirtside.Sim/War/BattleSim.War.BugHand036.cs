namespace Dirtside.Sim.Battle;

// v0.3.6 (track v036-bughand, D23 and D24; plan E:/Dirtside-data/v036-prep/plan-v036-bughand.md). Fixes only (the owner, 11 December 2026): the bug player's existing idle button
// and key count and take households, and the existing Records button shows the bugs' own numbers.
// - D23 HouseIdle: a household the person holds that has nothing left to do. Tested on the Hive's own state, never on the Doing word ("Gathering" is what a finished Move says).
//   Swarm households (not held) are never idle: the swarm owns them.
// - D24 the Records' bug counters: households raised and bugs grown (RaiseHouse's end and GrowOne), bugs lost (the tally's, copied in Recorded); the rest are counted where they
//   happen (Strip.cs, Heal.cs, HiveGrow.cs) with one line each.
// One thread (the counters in the war's step; HouseIdle in the households' GroupInfo fill). Nothing here allocates.
public sealed partial class BattleSim
{
    /// <summary>A held household in Plan.Mass counts as arrived within this many metres of its point: the ring the household step calls "ready" (BattleSim.Houses.cs Plan.Mass).</summary>
    private const float IdleNear = 30;

    // ---- D23

    /// <summary>The households' GroupInfo fill, only where told: held by the person, able, no goal left to reach, not under ground, not answering a summons, not regrouping, not
    /// founding, patrolling or scouting.</summary>
    partial void HouseIdle(Household h, ref bool idle)
    {
        var m = _hive; var i = h.I;
        if (_w is null || h.Used == 0 || h.Able == 0 || !HeldByPlayer(i) || Wild(h) || (uint)i >= (uint)m.PlaceOf.Length || m.PlaceOf[i] < 0) return;
        if (InTunnel(i) > 0 || SummonOf(i) >= 0 || RegroupOf(i) >= 0) return;
        var doing = (uint)i < (uint)m.Doing.Length ? m.Doing[i] : HiveMind.Home;
        if (doing is HiveMind.Founding or HiveMind.Regrouping or HiveMind.Patrolling or HiveMind.Answering or HiveMind.Scouting or HiveMind.Watching or HiveMind.Looking) return;
        if (h.Plan == Plan.Rest) { idle = true; return; }
        if (h.Plan != Plan.Mass) return; // attacking, falling back, going home: still on its way
        float dx = h.X - h.MassX, dz = h.Z - h.MassZ; idle = dx * dx + dz * dz <= IdleNear * IdleNear;
    }

    // ---- D24

    /// <summary>RaiseHouse's end: a household raised and its bodies grown (the war's opening ones, at tick 0, are the landing's, not raised).</summary>
    private void HouseRaisedCount(int size) { if (_w is null || _tick <= 0) return; _rec.HousesRaised++; BugsRaised(size); }
    /// <summary>Bugs grown: a household's bodies (RaiseHouse's end) or one Psybug, Medbug or Lych (GrowOne). Not the landing's.</summary>
    private void BugsRaised(int n) { if (_w is not null && _tick > 0 && n > 0) _rec.BugsGrown += n; }
}
