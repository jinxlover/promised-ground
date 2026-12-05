using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// Build 4 (C0 contract): the research tree's queue. Owned by the research track (wave 3), which makes it work like Factorio's: cards, prerequisites, a queue.
// Research is still made at the headquarters' queue as in Build 3; the default below only adds to it, so the game plays as before.
public sealed partial class BattleSim
{
    /// <summary><see cref="OrderKind.Research"/>: What = the research's make number. X = 0: add it at the end of the queue; 1: move it to the front; -1: take it out.
    /// Default: X = 0 adds it to the ship's queue as a Make order would; the rest is the research track's.</summary>
    private void ResearchOrder(in Told o)
    {
        var w = _w!; if ((uint)o.What >= (uint)_d.Makes.Length || _d.Makes[o.What].Made != Made.Research || o.X != 0 || w.Ship is not { Ruin: false } ship) return;
        GiveWar(new Told(OrderKind.Make, ship.Number, What: o.What));
    }
}
