using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v034-thatch (E:/Dirtside-data/v034-prep/plan-v034-thatch.md "Computer players"): the ship's computer player against what flies (a war played as the bugs; HumanMind.cs reads only what our
// side sees). Nothing is spent on the sky while it is empty: from the first thought a Mourner of the bugs is seen aloft, or a stone falls near ours (StoneLands), it researches "guns
// against the sky" first (HumanSkyResearch), builds humanAi.skyGuns Sky guns one at a time, humanAi.skyGunGap apart (HumanSky: by the ship, beside the gun pits, by the last stone or
// else the ship's far side), and lets its gun works make Thatches (RecipeHeld until then; humanAi.recipes "thatch" keeps so many). Its Thatches are never handed to the AI commander
// (Fights leaves Trade.Thatch out): while it attacks, the first follows the commander's squad nearest the attack (an Ox first); every other one, and all while it defends, waits at the
// last stone's spot, else beside the gun pits, else by the ship (HumanThatches). Ordered again only when the spot moved humanAi.thatchMoved. One thread; nothing made per tick.
public sealed partial class BattleSim
{
    /// <summary>Its decision keys for Sky guns (one at a time). Orders to a Thatch are keyed by its squad's number, as every order about a squad.</summary>
    private const int KeySkyGun = 13400;
    [Save.Made("looked up from the data when first asked")] private int _skyGunKind = -2, _skyGunsMake = -2;

    /// <summary>The Sky gun row and the "sky guns" research, looked up once (no lambdas per thought).</summary>
    private void SkyNames()
    {
        if (_skyGunKind != -2) return; _skyGunKind = -1; _skyGunsMake = -1;
        for (var k = 0; k < _d.Buildings.Length; k++) if (_d.Buildings[k].Side == "humans" && _d.Buildings[k].Does == Purpose.SkyGun) { _skyGunKind = k; break; }
        for (var k = 0; k < _d.Makes.Length; k++) if (_d.Makes[k].Name == "sky_guns" && _d.Makes[k].Made == Made.Research) { _skyGunsMake = k; break; }
    }

    /// <summary>A Mourner of the bugs aloft that our side sees now (the mind thinks through our eyes).</summary>
    private bool FlyerSeen()
    {
        if (MournerKind < 0) return false;
        foreach (var h in _houses)
        {
            if (h.Used == 0 || !FlightHouse(h)) continue;
            for (var i = h.First; i < h.First + h.Used; i++) { ref readonly var b = ref _b[i]; if (b.Able && b.Air > _d.HumanAi.SkyAloft && Watched(b.X, b.Z)) return true; }
        }
        return false;
    }

    /// <summary>HumanPlan's end: notices the first flyer, then its Sky guns, one outline at a time.</summary>
    partial void HumanSky(HumanNameTable n)
    {
        var m = _humans; if (m.FlyerAt < 0) { if (!FlyerSeen()) return; m.FlyerAt = Math.Max(0, (int)_tick); }
        SkyNames(); var k = _skyGunKind; if (k < 0) return; var d = _d.Buildings[k]; var h = _d.HumanAi;
        var have = Ours(k, out var pending); if (have >= h.SkyGuns || pending > 0 || !Unlocked(d.Needs) || !HumanAfford(d.Cost)) return; // v0.3.5 (v035-shipai, C02): HumanAfford in every pay test
        var w = _w!; var ship = new Vector2(w.Ship.X, w.Ship.Z); Vector2 at;
        switch (have % 3)
        {
            case 0: at = ship; break;
            case 1: at = GunPitsMiddle(out var pits) ? pits : ship - HumanThreatDir() * h.SkyGunOut; break;
            default: at = StoneSpot(out var stone) ? stone : ship - HumanThreatDir() * h.SkyGunOut; break;
        }
        HumanPlaceSky(KeySkyGun, k, at, MathF.Max(d.HalfWide, d.HalfDeep) * 2 + 4, ship);
    }

    /// <summary>HumanResearch's top: once a flyer was seen, "guns against the sky" before anything else on its list (ResearchOrder queues the age it needs first).</summary>
    partial void HumanSkyResearch(ref bool asked)
    {
        if (_humans.FlyerAt < 0) return; SkyNames(); var r = _skyGunsMake; if (r < 0 || _w!.Known.Contains(_d.Makes[r].Name)) return;
        if (!HumanAfford(_d.Makes[FirstPaid(r)].Cost)) { asked = true; return; } // v0.3.6 (v036-minds, D05): it waits for what its outlines are owed; nothing else is researched first
        HumanDecide(KeyResearch, new Told(OrderKind.Research, -1, What: r)); asked = true;
    }

    /// <summary>HumanRecipes: the Thatch is not made before a flyer was seen.</summary>
    partial void RecipeHeld(int recipe, ref bool held) { if ((uint)recipe < (uint)_d.Recipes.Length && _d.Recipes[recipe].Raises == "thatch" && _humans.FlyerAt < 0) held = true; }

    /// <summary>HumanArmy: each Thatch of ours, never the commander's: the first with the attack (Follow), the rest by the stones, the guns or the ship (Move).</summary>
    partial void HumanThatches()
    {
        var m = _humans; var h = _d.HumanAi; var w = _w!; var nth = 0; var moved = MathF.Max(5, h.ThatchMoved);
        for (var k = 0; k < Infantry; k++)
        {
            var q = _squads[k]; if (q.Used == 0 || q.Trade != Trade.Thatch || (uint)(q.Truck - FirstTruck) >= (uint)TruckSlots || Standing(q) == 0 || q.Aide != 0 || !w.Rides[q.Truck - FirstTruck].Thatch) continue; var me = nth++;
            if (me == 0 && m.Attacking && AttackEscort(m.AttackX, m.AttackZ) is var lead && lead >= 0)
            {
                if (q.Follows != lead) HumanDecide(k, new Told(OrderKind.Follow, k, What: lead)); continue;
            }
            Vector2 spot; var ship = new Vector2(w.Ship.X, w.Ship.Z);
            if (StoneSpot(out var stone)) spot = stone; else if (GunPitsMiddle(out var pits)) spot = pits; else spot = ship - HumanThreatDir() * h.ThatchOut;
            var side = new Vector2(-HumanThreatDir().Y, HumanThreatDir().X) * ((me + 1) / 2 * h.ThatchApart * (me % 2 == 0 ? 1 : -1)); spot += side;
            var goal = new Vector2(q.GoX, q.GoZ); if (q.Follows < 0 && Vector2.DistanceSquared(goal, spot) <= moved * moved) continue;
            if (!HumanOnMap(spot, 30)) continue; HumanDecide(k, new Told(OrderKind.Move, k, spot.X, spot.Y));
        }
    }

    /// <summary>The squad a Thatch follows on an attack: the commander's Ox nearest the attack's point, else its squad nearest it. -1: none.</summary>
    private int AttackEscort(float x, float z)
    {
        int best = -1, ox = -1; float bd = float.MaxValue, od = float.MaxValue;
        for (var k = 0; k < Infantry; k++)
        {
            var q = _squads[k]; if (q.Used == 0 || q.Aide == 0 || !Fights(q) || Standing(q) == 0 || q.Trade == Trade.Thatch) continue; var d = (q.X - x) * (q.X - x) + (q.Z - z) * (q.Z - z);
            if (q.Trade == Trade.Tank) { if (d < od) { od = d; ox = k; } } else if (d < bd) { bd = d; best = k; }
        }
        return ox >= 0 ? ox : best;
    }

    /// <summary>Where the last stone fell near ours, while it is younger than humanAi.stoneWithin seconds.</summary>
    private bool StoneSpot(out Vector2 at)
    {
        var m = _humans; at = new Vector2(m.StoneX, m.StoneZ); return m.StoneAt > 0 && (_tick - m.StoneAt) * Dt <= _d.HumanAi.StoneWithin && float.IsFinite(m.StoneX + m.StoneZ);
    }

    /// <summary>The middle of our standing gun pits. False: none.</summary>
    private bool GunPitsMiddle(out Vector2 at)
    {
        at = default; var n = 0; foreach (var s in _w!.Buildings) { if (s.Side != Side.Humans || s.Ruin || !s.Stands || KindOf(s).Does != Purpose.Gun) continue; at += new Vector2(s.X, s.Z); n++; }
        if (n == 0) return false; at /= n; return true;
    }

    /// <summary>HumanPlace for a Sky gun: the first spot of a spiral round c, humanAi.skyGunGap from every Sky gun of ours, where the rules would build it now. True: decided.</summary>
    private bool HumanPlaceSky(int key, int kind, Vector2 c, float step, Vector2 face)
    {
        var d = _d.Buildings[kind]; var tries = Math.Max(1, _d.HumanAi.Spiral); var whole = MathF.Sqrt(d.HalfWide * d.HalfWide + d.HalfDeep * d.HalfDeep); var gap = MathF.Max(0, _d.HumanAi.SkyGunGap); var turn = _w!.Buildings.Count * 0.61f;
        for (var t = 0; t < tries; t++)
        {
            var r = step * (1 + MathF.Sqrt(t)); var a = turn + t * 2.39996f; var p = c + new Vector2(MathF.Sin(a), MathF.Cos(a)) * r;
            if (!HumanOnMap(p, whole + 20) || NeedsInfluence(d) && EdgeDepth(p.X, p.Y) < whole || !HumanRoom(d, kind, p)) continue;
            var near = false; foreach (var s in _w.Buildings) if (!s.Ruin && s.Kind == kind && (s.X - p.X) * (s.X - p.X) + (s.Z - p.Y) * (s.Z - p.Y) < gap * gap) { near = true; break; } if (near) continue;
            var f = face - p; var l = f.Length(); var to = l < 1 ? p + new Vector2(0, 10) : p + f / l * 10; var o = new Told(OrderKind.Build, -1, p.X, p.Y, to.X, to.Y, What: kind);
            var g = CanBuild(o); if (!g.Can || !HumanPays(o)) continue; HumanDecide(key, o); return true;
        }
        return false;
    }

    /// <summary>StoneLands (one thread): a stone fell within humanAi.stoneNear m of one of ours: the computer player's mind remembers where and when (and that something flies).</summary>
    private void StoneNear(float x, float z)
    {
        if (_w is null || Closest(x, z, MathF.Max(0, _d.HumanAi.StoneNear), Side.Humans, false) < 0) return; var m = _humans; m.StoneX = x; m.StoneZ = z; m.StoneAt = Math.Max(1, (int)_tick); if (m.FlyerAt < 0) m.FlyerAt = m.StoneAt;
    }
}

public sealed partial class BattleData
{
    /// <summary>v034-thatch (review): the computer player's sky numbers that are not in the contract's list (war.json humanAi, beside its call numbers). SkyAloft: m above the ground a bug
    /// must fly before it counts as a flyer seen; SkyGunOut: m behind the ship, away from the bugs, its second and third Sky guns go with no gun pits or stone to stand by; ThatchOut: m
    /// behind the ship its Thatches wait with nothing else to stand by; ThatchApart: m between Thatches waiting side by side; StoneNear: m from one of ours within which a stone counts.</summary>
    public sealed partial record HumanAiData
    {
        public float SkyAloft { get; init; } = 2;
        public float SkyGunOut { get; init; } = 40;
        public float ThatchOut { get; init; } = 30;
        public float ThatchApart { get; init; } = 25;
        public float StoneNear { get; init; } = 30;
    }
}
