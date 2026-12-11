using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.2 (v032-field, G15; plan-v032-field.md 2). "Fall back here": one flag for our side, on a finished trench line, bunker or supply depot of ours (its panel's button, OrderKind.FallFlag).
// Where a squad falls back to (BackTo: O, a squad's own fall back, broken men's rally, a gun crew's rally) is the flag first, while it is safe: the flagged building stands, lies within
// selfCare.flagReach m and the squad is further than selfCare.flagThere m from it, it is in no gas or danger, the straight way passes no bug the squad sees, and no bug the squad sees is within
// selfCare.flagSafe m of it. Otherwise the old rule. O again while already falling back to it: one further, by the old rule. A bunker with room takes them in, a trench line takes them
// into the line, a depot close behind its wall (as BackTo). The flag falls with its building. Only our side sees it.
public sealed partial class BattleSim
{
    private const int KeyFallFlag = 10950; // the computer player's seat key for its flag (BattleSim.War.HumanMind.cs keys)
    /// <summary>When the ship's computer player last looked at its flag (tick).</summary>
    private int _humanFlagAt = -100000;

    /// <summary>The kinds the flag may stand on.</summary>
    private static bool Flaggable(BattleData.BuildingData d) => d.Does is Purpose.Trench or Purpose.Bunker or Purpose.Depot or Purpose.Wall; // v0.3.4 (v034-walls): a wall, its fire step

    /// <summary>GiveWar: our flag set on (What 1) or taken off (What 0) one of our finished trench lines, bunkers or supply depots. Setting it moves it there. One thread.</summary>
    partial void FallFlagOrder(Structure ours, in Told o)
    {
        var w = _w!; if (ours.Side != Side.Humans) return;
        if (o.What == 0) { if (w.FallFlag == ours.Number) w.FallFlag = -1; return; }
        if (!ours.Stands || !Flaggable(KindOf(ours))) return; w.FallFlag = ours.Number;
    }

    /// <summary>The flagged building, standing and ours, or null (a fallen one takes the flag down).</summary>
    private Structure? FlagBuilding()
    {
        var w = _w!; if (w.FallFlag < 0) return null; var s = Find(w.FallFlag); if (s is { Side: Side.Humans } && s.Stands && Flaggable(KindOf(s))) return s; w.FallFlag = -1; return null;
    }

    /// <summary>The top of BackTo: the flag, when it is safe for this squad (see the file's head), and where at it they go. told: an order to fall back (O, its own), not broken men's or a
    /// gun crew's rally: only an order given again while already falling back to the flag goes one further. False: the old rule.</summary>
    private bool FlagSpot(Squad q, Vector2 here, Vector2 u, bool told, out Vector2 at)
    {
        at = default; var w = _w!; if (w.FallFlag < 0) return false; var s = Find(w.FallFlag); if (s is null || s.Side != Side.Humans || !s.Stands) return false; var d = KindOf(s); if (!Flaggable(d)) return false;
        var c = _d.SelfCare; var spot = FallAt(s); /* v0.3.4 (v034-walls): a wall's fire step */ var far = Vector2.Distance(spot, here); if (far > MathF.Max(0, c.FlagReach) || far <= MathF.Max(0, c.FlagThere)) return false;
        if (told && q.Order == Order.FallBack && Vector2.Distance(new Vector2(q.GoX, q.GoZ), spot) < MathF.Max(c.FlagThere, MathF.Max(d.HalfWide, d.HalfDeep) + 12)) return false; // told again: one further
        var bunker = d.Does == Purpose.Bunker; if (bunker && PortsGassed(s) || InGas(spot.X, spot.Y) || InDanger(spot.X, spot.Y) || !WayClear(q, here, spot)) return false;
        var safe = MathF.Max(0, c.FlagSafe) * MathF.Max(0, c.FlagSafe); for (var n = 0; n < q.SeenN; n++) { ref var b = ref _s[q.Seen[n]]; if (b.Alive && (b.X - spot.X) * (b.X - spot.X) + (b.Z - spot.Y) * (b.Z - spot.Y) < safe) return false; }
        var behind = d.Does switch { Purpose.Trench or Purpose.Wall => 0, Purpose.Bunker => RoomFor(q, s) ? 0 : d.HalfDeep + 2, _ => MathF.Max(d.HalfDeep, 4) + 6 }; // as BackTo: into the line, into a bunker with room, close behind a wall
        at = spot + u * behind; return true;
    }

    /// <summary>The ship's computer player (in a bug war), every humanAi.flagEvery s at its think: its flag on the standing bunker of ours nearest the middle of its rifle squads that lies on the ship's side of
    /// them; with none, no flag.</summary>
    partial void HumanFlag()
    {
        if (_tick - _humanFlagAt < MathF.Max(1, _d.HumanAi.FlagEvery) * ISimView.TicksPerSecond) return; _humanFlagAt = (int)_tick; var w = _w!; float mx = 0, mz = 0; var n = 0;
        for (var k = 0; k < Infantry; k++) { var q = _squads[k]; if (q.Used == 0 || q.Able == 0 || q.Trade != Trade.Soldiers) continue; mx += q.X; mz += q.Z; n++; }
        if (n == 0) return; var mid = new Vector2(mx / n, mz / n); var home = new Vector2(w.Ship.X, w.Ship.Z) - mid; Structure? best = null; var bd = float.MaxValue;
        foreach (var s in w.Buildings)
        {
            if (s.Side != Side.Humans || !s.Stands || KindOf(s).Does != Purpose.Bunker) continue; var to = new Vector2(s.X, s.Z) - mid; if (Vector2.Dot(to, home) <= 0) continue;
            var dd = to.LengthSquared(); if (dd < bd) { bd = dd; best = s; }
        }
        var now = FlagBuilding(); if (best is null) { if (now is not null) HumanDecide(KeyFallFlag, new Told(OrderKind.FallFlag, now.Number, What: 0)); return; }
        if (now != best) HumanDecide(KeyFallFlag, new Told(OrderKind.FallFlag, best.Number, What: 1));
    }
}
