using Dirtside.Sim.Save;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.9 (v039-households, the owner: "some households idling and not rejoining others ... They just idle and sit there"). Who never got another word:
// - A nest no place owns: Spectate's waves and those put down by a cheat. The link, the regroup and the calls home all pass it by.
// - A nest gone wild.
// - A nest of the Hive that answered a sting (Plan.Attack while "at home"): nothing called it back, and while it attacked nothing else took it.
// - One left out of an attack that went on or ended without it.
// Once a second (StepStrays, the Hive's step, second 18; one thread) such a nest joins the nearest one with room for all of it, else goes for the nearest of ours, else home. A nest at its
// place, asleep, at work, on watch, or under a person's order is none of these and is left alone.
public sealed partial class BattleSim
{
    /// <summary>By nest: where its middle was when last seen to move or fight, and when.</summary>
    [Save.Made("counted again from a load")] private float[] _strayX = [], _strayZ = [];
    [Save.Made("counted again from a load")] private int[] _strayAt = [];

    /// <summary>A nest nothing of the Hive speaks to: wild, or no place's own.</summary>
    private bool Astray(Household h) => Wild(h) || (uint)h.I < (uint)_hive.PlaceOf.Length && _hive.PlaceOf[h.I] < 0;

    /// <summary>Living, above ground, with no errand and no keeper's duty, not joining another, not under a person's order.</summary>
    private bool Loose(Household h)
    {
        var i = h.I; return h.Used > 0 && h.Able > 0 && !Keeper(i) && !KeptOut(h) && InTunnel(i) == 0 && ((uint)i >= (uint)_hive.RouteN.Length || _hive.RouteN[i] == 0) && RegroupOf(i) < 0;
    }

    private bool Stray(Household h)
    {
        if (!Loose(h) || SwarmLeaves(h) || h.Forced || SummonOf(h.I) >= 0) return false; var m = _hive; if (Wild(h)) return true; if (h.Plan != Plan.Attack || !h.Awake) return false;
        return m.PlaceOf[h.I] < 0 || m.Doing[h.I] == HiveMind.Home || m.Doing[h.I] == HiveMind.Attacking && !(m.Now?.Nests.Contains(h.I) ?? false);
    }

    private void StepStrays()
    {
        var m = _hive; var n = _houses.Length; if (m.PlaceOf.Length != n || m.RegroupTo.Length != n || _errand.Length != _b.Length || _joinWay.Length != _b.Length || On(CheatKind.CommandBugs)) return;
        if (_strayAt.Length != n) { _strayX = new float[n]; _strayZ = new float[n]; _strayAt = new int[n]; Array.Fill(_strayAt, _tick); }
        var rg = Rgd; var still = rg.Still * rg.Still; var joined = false; var from = (int)(_tick / ISimView.TicksPerSecond % Math.Max(1, n)); // another first each second, as StepRegroup
        for (var j = 0; j < n; j++)
        {
            var h = _houses[(from + j) % n]; var i = h.I; float dx = h.X - _strayX[i], dz = h.Z - _strayZ[i]; var stray = Stray(h); var fights = stray && Fighting(h);
            if (!stray || fights || dx * dx + dz * dz > still) { _strayX[i] = h.X; _strayZ[i] = h.Z; _strayAt[i] = _tick; }
            if (!stray || fights) continue; var wild = Wild(h); var idle = (_tick - _strayAt[i]) * Dt >= MathF.Max(1, rg.Idle); if (!wild && !idle) continue;
            // One of the Hive's own joins another only when weak (its own rule, hive.regroup.at), with or without a Psybug. At most one a second.
            var all = Members(h, out _); if (!joined && (wild || Astray(h) || all <= rg.At * h.Start) && Host(h, all, rg) is var t and >= 0 && Movers(h) is var movers and > 0 && JoinNow(h, t, movers, "A nest left to itself joins the nearest with room")) { joined = true; continue; }
            if (wild || !idle) continue; _strayAt[i] = _tick; // a wild nest's enemy and its way home: WildHive, every five seconds
            var mine = Astray(h); var man = (mine || _tick - h.StungAt < rg.Idle * ISimView.TicksPerSecond) && Biters(h) > 0 ? NearestMan(h, _d.Hive.Eyes) : -1;
            if (man >= 0) { GiveHouse(h, new Told(OrderKind.Attack, 0, _b[man].X, _b[man].Z)); h.Because = Why.Nearest; }
            else if (mine) StrayHome(h);
            else { GoHome(h, true); h.Because = Why.CalmAgain; Think("Nobody to fight any more: a nest goes home", h.X, h.Z); }
        }
    }

    /// <summary>The nearest nest within hive.regroup.reach that can take all need of h, or -1. A nest of the Hive's own joins only those it might by its own rule (MayRegroup).</summary>
    private int Host(Household h, int need, BattleData.RegroupData rg)
    {
        var reach = MathF.Max(0, rg.Reach); var bd = reach * reach; var best = -1; if (need == 0) return -1;
        foreach (var t in _houses)
        {
            if (t == h || Wild(t) && !Wild(h)) continue; /* only a wild nest joins a wild one */ var d = (t.X - h.X) * (t.X - h.X) + (t.Z - h.Z) * (t.Z - h.Z); if (d >= bd || !Takes(t, need, h)) continue;
            if (_hive.Doing[t.I] is HiveMind.Watching or HiveMind.Looking or HiveMind.Patrolling or HiveMind.Answering or HiveMind.Robbing) continue; bd = d; best = t.I;
        }
        return best;
    }

    /// <summary>A nest one left to itself may join: any living one of theirs that isn't away or on its way into another. Not one a cheat put down that still sleeps there.</summary>
    private bool Hosts(Household t) => Loose(t) && (t.Awake || _hive.PlaceOf[t.I] >= 0);

    /// <summary>Some of it are at somebody, at a wall or wire, or inside a building.</summary>
    private bool Fighting(Household h)
    {
        for (var i = h.First; i < h.First + h.Used; i++) { ref readonly var b = ref _b[i]; if (b.Able && (b.Threat >= 0 || b.Move != 0 || b.Where == WhereIs.Room || b.Act is Act.Strike or Act.Fire or Act.Work)) return true; } return false;
    }

    /// <summary>Those that can fight at all: not Psybugs, Basket bugs, Builders or Medbugs.</summary>
    private int Biters(Household h) { var n = 0; for (var i = h.First; i < h.First + h.Used; i++) if (_b[i].Able && _b[i].Role is not (Role.Beadle or Role.Porter or Role.Mason or Role.Chrism)) n++; return n; }

    /// <summary>The nearest of ours within reach of its middle, or -1.</summary>
    private int NearestMan(Household h, float reach)
    {
        var best = -1; var bd = reach * reach; for (var i = 0; i < FirstBug; i++) { ref readonly var b = ref _b[i]; if (b.Side != Side.Humans || !b.Able || b.Gone) continue; var d = (b.X - h.X) * (b.X - h.X) + (b.Z - h.Z) * (b.Z - h.Z); if (d < bd) { bd = d; best = i; } } return best;
    }

    /// <summary>Home to the nearest place still standing, whose own it is from now on. False: there is none.</summary>
    private bool StrayHome(Household h)
    {
        var k = NearestPlace(h.X, h.Z, _w!.Hive.Ruin); if (k < 0) return false; var m = _hive; if (m.PlaceOf[h.I] != k) { m.PlaceOf[h.I] = k; Think("A nest left to itself makes for the nearest place of theirs", h.X, h.Z); }
        var (x, z) = HomeSpot(h); if (h.Plan == Plan.Mass && (h.GoX - x) * (h.GoX - x) + (h.GoZ - z) * (h.GoZ - z) < 1) return true; // on its way, or there
        if (m.Doing[h.I] != HiveMind.Home) SetDoing(h.I, HiveMind.Home); GiveHouse(h, new Told(OrderKind.Move, 0, x, z)); h.Because = Wild(h) ? Why.GoneWild : Why.LinkCut; return true;
    }

    /// <summary>Whether a Medbug of its household is at this bug or coming to it. Any thread: reads only.</summary>
    private bool Nursed(int i, Household h)
    {
        for (var m = h.First; m < h.First + h.Used && m < _tends.Length; m++) if (_tends[m] == i && _s[m].Alive) return true; return false;
    }
}
