using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.6 (track v036-bughand, D23-D25; plan E:/Dirtside-data/v036-prep/plan-v036-bughand.md): the bug player's hand catches up with ours.
// - D23 HouseIdle: a household the person holds that has nothing left to do (the window's "Idle households" button and the Comma key). Tested on the Hive's own state, never on the
//   Doing word ("Gathering" is what a finished Move says). Swarm households (not held) are never idle: the swarm owns them.
// - D24 the Records' bug counters: households raised (HouseRaised), bugs grown (BugsRaised, at RaiseHouse's end and GrowOne), bugs lost (the tally's, copied in Recorded); the rest are
//   counted where they happen (Strip.cs, Heal.cs, HiveGrow.cs) with one line each.
// - D25 repeats: a Make with Force at the Great Comb or a Burrow turns a raise's repeat on or off (HivePlace.Repeats, a bit per raise). On, one is queued when none of it waits; each time
//   one is raised it is queued again at the end; once a second (RaiseQueued) any repeat with nothing of it waiting is queued again, so a repeat held back by a limit (the Vergers' most, the
//   flights' most, a full queue) comes back by itself. It waits at the head while stores are short, as ours do.
// One thread (orders between steps; RaiseQueued and the counters in the war's step). Nothing here allocates.
public sealed partial class BattleSim
{
    /// <summary>A held household in Plan.Mass counts as arrived within this many metres of its point: the ring the household step calls "ready" (BattleSim.Houses.cs Plan.Mass).</summary>
    private const float IdleNear = 30;

    // ---- D23

    /// <summary>The households' GroupInfo fill, only where told: held by the person, able, no goal left to reach, nothing queued, not under ground, not answering a summons, not
    /// regrouping, not founding, patrolling or boring.</summary>
    partial void HouseIdle(Household h, ref bool idle)
    {
        var m = _hive; var i = h.I;
        if (_w is not { } w || h.Used == 0 || h.Able == 0 || !HeldByPlayer(i) || Wild(h) || (uint)i >= (uint)m.PlaceOf.Length || m.PlaceOf[i] < 0) return;
        if ((uint)i < (uint)m.QueueN.Length && m.QueueN[i] > 0) return; // legs' Shift-queue: more to do
        if (InTunnel(i) > 0 || SummonOf(i) >= 0 || RegroupOf(i) >= 0) return;
        var doing = (uint)i < (uint)m.Doing.Length ? m.Doing[i] : HiveMind.Home;
        if (doing is HiveMind.Founding or HiveMind.Regrouping or HiveMind.Patrolling or HiveMind.Answering or HiveMind.Scouting or HiveMind.Watching or HiveMind.Looking) return;
        ref readonly var bore = ref w.Bores[1]; if (bore.House == i && bore.Stage is 1 or 2 or 5) return; // the Hive's bore crew (boring, cut, going)
        if (h.Plan == Plan.Rest) { idle = true; return; }
        if (h.Plan != Plan.Mass) return; // attacking, falling back, going home: still on its way
        float dx = h.X - h.MassX, dz = h.Z - h.MassZ; idle = dx * dx + dz * dz <= IdleNear * IdleNear;
    }

    // ---- D24

    /// <summary>RaiseHouse, once its slot is taken: a household raised (the war's opening ones, at tick 0, are the landing's, not raised).</summary>
    partial void HouseRaised(int nest) { if (_w is not null && _tick > 0) _rec.HousesRaised++; }
    /// <summary>Bugs grown: a household's bodies (RaiseHouse's end) or one Psybug, Medbug or Lych (GrowOne). Not the landing's.</summary>
    private void BugsRaised(int n) { if (_w is not null && _tick > 0 && n > 0) _rec.BugsGrown += n; }
    /// <summary>Our men the bugs carried home in this war (the Records and the end's Numbers, the Hive's column).</summary>
    public int MenCarriedHome => _w is null ? 0 : _hive.HumansHome;

    // ---- D25

    /// <summary>A raise's repeat bit: its kind (0 mixed, 1 fire, 2 Verger, 3 flight) times 16 plus its shell entry (0 mixed, else the shell's number + 1). -1: it has none (a shell past 15).</summary>
    private static int RepeatBit(int entry) { if (entry < 0) return -1; var kind = entry / 1000; var shell = entry % 1000; return kind is >= 0 and <= 3 && shell < 16 ? kind * 16 + shell : -1; }
    /// <summary>Whether this raise repeats at that place.</summary>
    private static bool RaiseRepeats(HivePlace p, int entry) => RepeatBit(entry) is >= 0 and var bit && (p.Repeats & 1UL << bit) != 0;
    /// <summary>How many of this raise wait at the place.</summary>
    private static int RaiseWaiting(HivePlace p, int entry) { var n = 0; for (var j = 0; j < p.QueueN && j < p.Queue.Length; j++) if (p.Queue[j] == entry) n++; return n; }

    /// <summary>BugGive, Make with Force: repeating, it stops (what waits stays, as ours); not, a raise's own checks, then it repeats and one is queued when none of it waits.</summary>
    partial void BugRepeat(in Told o)
    {
        var m = _hive; if (Find(o.Group) is not { } s || s.Side != Side.Bugs || s.Ruin) { _bugWhy = "place"; return; } var k = PlaceOfNests(s); if (k < 0 || m.Places[k].State != HivePlace.Standing) { _bugWhy = "place"; return; }
        var p = m.Places[k]; var shell = (int)MathF.Round(o.X); var kind = Math.Clamp((int)MathF.Round(o.ToX), NestMixed, NestFlight); var entry = shell + 1000 * kind; var bit = RepeatBit(entry);
        if (shell < 0 || bit < 0) { _bugWhy = "kind"; return; } var mask = 1UL << bit;
        if ((p.Repeats & mask) != 0) { p.Repeats &= ~mask; return; }
        var why = MakeWhy(o, out _, out _); if (why.Length > 0 && why != "full") { _bugWhy = why; return; }
        p.Repeats |= mask; if (RaiseWaiting(p, entry) == 0 && p.QueueN < Math.Clamp(Bp.QueueMost, 1, p.Queue.Length)) p.Queue[p.QueueN++] = entry;
    }

    /// <summary>RaiseQueued: a raise of this place's queue was made: repeating, it goes to the end of the queue again (when it may still be asked for).</summary>
    private void Repeated(int k, HivePlace p, int entry) { if (RaiseRepeats(p, entry) && MayRepeat(k, p, entry)) p.Queue[p.QueueN++] = entry; }

    /// <summary>Once a second, before a raise: each repeat with nothing of it waiting is queued again (a limit that held it back has gone). A place that is lost forgets its repeats.</summary>
    private void RepeatTopUp()
    {
        var m = _hive;
        for (var k = 0; k < m.Places.Count; k++)
        {
            var p = m.Places[k]; if (p.Repeats == 0) continue; if (p.State == HivePlace.Lost) { p.Repeats = 0; continue; }
            for (var bit = 0; bit < 64; bit++) { if ((p.Repeats & 1UL << bit) == 0) continue; var entry = bit % 16 + 1000 * (bit / 16); if (RaiseWaiting(p, entry) == 0 && MayRepeat(k, p, entry)) p.Queue[p.QueueN++] = entry; }
        }
    }

    /// <summary>A repeat may be queued again: the place stands, its queue has room, the shell may be asked for, and the kind's lesson and most allow it (as BugMake's checks).</summary>
    private bool MayRepeat(int k, HivePlace p, int entry)
    {
        if (p.State != HivePlace.Standing || p.QueueN >= Math.Clamp(Bp.QueueMost, 1, p.Queue.Length)) return false;
        var shell = entry % 1000; var kind = entry / 1000; if (shell > 0 && !ShellAsked(shell - 1)) return false;
        if (kind == NestFire && !Knows(Lesson.Flame)) return false;
        var why = ""; if (kind == NestHill) { if (!Knows(Lesson.Hill)) return false; HillMakeWhy(k, ref why); } else if (kind == NestFlight) { if (!Knows(Lesson.Sky)) return false; FlightMakeWhy(k, ref why); }
        return why.Length == 0;
    }
}
