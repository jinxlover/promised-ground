using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.6 (v036-minds, D03): the ship's computer sends its own Engineers to its own outlines. In v0.3.5 it placed outlines with no team in hand (group -1), and a free team took the
// nearest outline in reach whoever laid it (Choose, Build.cs), so its three teams spent the war on the AI commander's trench ring while its homes, mines and depots stood "Waiting for
// Engineers" and owed their iron for ever (research 10, cause A, and its Checked part: the beds lock). Each thought, at most one decision: its oldest outline nobody has as Site
// (a home first while beds are short) gets the nearest team that is idle, on a line it did not lay, or stuck on an outline of its own that can't be paid (goods or beds), through the
// player's own hammer (a Mend order, MendOrder). It never pulls a team off an outline of its own that can be paid, never one the AI commander holds. The commander's trenches are
// still dug once its own outlines stand. It reads only what HumanMind.cs allows (our own squads and buildings). Nothing made per tick.
public sealed partial class BattleSim
{
    // The outline it last looked at and when it first saw it waiting (it waits its seat's delay first, so the rules' own Choose and SendFar have their turn); scratch after a load.
    [Save.Made("scratch: after a load the outline waits one seat's delay again")] private int _buildersLook = -1, _buildersLookAt;
    // The outline it last said it sent a team to (one war-log line each), and the words for each kind, made at their first use.
    [Save.Made("only spaces the war-log line; after a load it may be said once more")] private int _buildersSaid = -1;
    [Save.Made("the same words in every war, made from the rows at their first use")] private string[]? _buildersWords;
    /// <summary>Its seat key for these Mend decisions. Not the contract's KeyBuilders (11010): KeySwitch + a works' slot (11000 to 13368) reaches it, and the seat's Decide replaces a
    /// waiting order of the same key, so a Mend and a works' Switch would overwrite each other (v036-minds review). 10995 lies free between KeyPlateWall (10990) and KeySwitch.</summary>
    private const int KeyMend = 10995;

    /// <summary>v0.3.6 (v036-minds, D03): its own outlines get its own Engineers. HumanPlan's first line, once a thought; at most one Mend decision, under KeyMend.</summary>
    private void HumanBuilders(HumanNameTable n)
    {
        var w = _w!; var h = _d.HumanAi;
        { var seat = _humans.Seat; for (var k = 0; k < seat.Count; k++) { ref readonly var p = ref seat.Pending[(seat.Head + k) % Seat.Ring]; if (p.Group == KeyMend && p.Order.Kind == OrderKind.Mend) return; } } // one sent at a time: the last has not landed yet
        // a. which outline: a home first while beds are short (the homes rule's own test, HumanPlan a.), else its oldest (the lowest number)
        var bedsShort = PopUsed() + PopReserved() + h.PopSpare > PopCap();
        Structure? pick = null; var pickHome = false;
        for (var bi = 0; bi < w.Buildings.Count; bi++)
        {
            var s = w.Buildings[bi]; if (!BuildersWant(s)) continue; var home = bedsShort && KindOf(s).Does == Purpose.Home;
            if (pick is null || home && !pickHome || home == pickHome && s.Number < pick.Number) { pick = s; pickHome = home; }
        }
        if (pick is null) { _buildersLook = -1; return; }
        if (_buildersLook != pick.Number) { _buildersLook = pick.Number; _buildersLookAt = _tick; return; } // first seen now: the rules have a seat's delay to send a team themselves
        if ((_tick - _buildersLookAt) * Dt < h.Delay) return;
        // b. which team: the nearest that is idle, on a line it did not lay (the commander's), or stuck on an outline of its own that can't be paid
        var at = new Vector2(pick.X, pick.Z); Squad? team = null; var bd = float.MaxValue;
        for (var k = 0; k < Infantry; k++)
        {
            var q = _squads[k]; if (q.Used == 0 || q.Able == 0 || q.Trade != Trade.Engineers || q.Aide != 0 || q.Band >= 0 || q.Hand == 2 || q.QueueN != 0 || !BuildersFree(q)) continue;
            var d = Vector2.DistanceSquared(at, new Vector2(q.X, q.Z)); if (d < bd) { bd = d; team = q; }
        }
        if (team is null) return;
        HumanDecide(KeyMend, new Told(OrderKind.Mend, team.I, pick.X, pick.Z, What: pick.Number)); _buildersLook = -1;
        if (_buildersSaid != pick.Number) { _buildersSaid = pick.Number; Think(BuildersWords(pick.Kind), pick.X, pick.Z); }
    }

    /// <summary>An outline of its own that wants a team now: ours, laid by it (Asked), still to build, not marked for Deconstruct, not short of goods (an outline already paid and never
    /// started counts too), not waiting for beds (D04: no team stays on one), no Construction Vehicle coming, and no Engineers team has it as its Site (a team still walking there counts).</summary>
    private bool BuildersWant(Structure s)
    {
        if (s.Side != Side.Humans || s.Ruin || !s.Asked || s.Doomed || s.Built >= 1 || s.Fox >= 0 || s.Waiting && (s.Short != Good.None || NoBeds(s)) || PloughComing(s)) return false;
        for (var k = 0; k < Infantry; k++) { var q = _squads[k]; if (q.Used > 0 && q.Able > 0 && q.Trade == Trade.Engineers && q.Site == s.Number) return false; }
        return true;
    }

    /// <summary>A team it may send: idle (no site, nothing queued), on an outline it did not lay (the commander's trench ring is not Asked), or on an outline of its own that can't be paid
    /// now (short of goods, or waiting for beds), or on its airstrip beside another team of its own (HumanStripSpares). Never one on an outline of its own that can be paid, nor one mending, nor one righting or mending a vehicle.</summary>
    private bool BuildersFree(Squad q)
    {
        if (q.Site < 0) return true; if (Site(q) is not { } s) return false; // a vehicle it rights or mends (RepairBase): left to finish
        if (s.Built >= 1) return false; // mending: left to finish
        if (!s.Asked) return true; // the commander's line
        return s.Waiting && (s.Short != Good.None || NoBeds(s)) || HumanStripSpares(q, s); // v0.3.10 (v0310-minds)
    }

    /// <summary>The war-log line for a kind, made once.</summary>
    private string BuildersWords(int kind)
    {
        _buildersWords ??= new string[_d.Buildings.Length]; if ((uint)kind >= (uint)_buildersWords.Length) return "The ship's computer: Engineers to its own outline";
        return _buildersWords[kind] ??= "The ship's computer: Engineers to its own " + _d.Buildings[kind].Shown.ToLowerInvariant();
    }

    /// <summary>v0.3.6 (contract hook; v036-minds, D03): its gate lets a Mend through for one of our Engineers teams the commander does not hold, on one of our own buildings, one at a
    /// time (never the Mend box).</summary>
    partial void HumanMayMend(in Told o, ref bool may)
    {
        may = o.Dir == 0 && o.What >= 0 && OurSquad(o.Group) && _squads[o.Group] is { Trade: Trade.Engineers, Aide: 0 } && Find(o.What) is { Side: Side.Humans, Ruin: false };
    }
}
