using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.2.1 (playable bugs; track v021-humanai): the ship's computer player's economy, each thought in this order, at most one new decision for each need (00-design.md 2.4 step 5):
// homes, labourers and Engineers, mines (and supply depots towards far ore and beside far mines), works, what the works make, research, people, guns and defences. Every building is
// placed through CanBuild, the spots tried in a spiral (war.humanAi.spiral of them) round where it wants it, as the spectate script nudges a refused spot. It builds only what it can pay
// for now, and one outline of a kind at a time, so its ghosts never stand waiting for goods in front of each other. Mending is already the rules' own (idle Engineers, the repair depot).
// It reads only what HumanMind.cs allows. Nothing made per tick: loops over the buildings and fixed numbers.
public sealed partial class BattleSim
{
    private void HumanPlan(HumanNameTable n)
    {
        var w = _w!; var h = _d.HumanAi; var ship = w.Ship; if (ship.Ruin) return;
        HumanBuilders(n); // v0.3.6 (v036-minds, D03): its own outlines get its own Engineers first (BattleSim.War.HumanBuilders.cs)
        // a. homes, when the room left under the cap is short (and the cap can still grow)
        if (PopUsed() + PopReserved() + h.PopSpare > PopCap() && PopCap() < _d.Population.Most && !PendingOf(Purpose.Home))
            foreach (var k in n.Homes) { if (k < 0 || !Unlocked(_d.Buildings[k].Needs) || !HumanAfford(_d.Buildings[k].Cost)) continue; HumanPlaceNear(KeyHome, k); break; } // v0.3.5 (v035-shipai, C02): HumanAfford in every pay test
        // b. labourers and Engineers; the ship's people line holds at most war.humanAi.makingAtOnce of its makes at once, so research and the rest are never starved behind them
        var people = PeopleWaiting(); var most = h.MakingAtOnce; // v0.3.4 (v034-garrison, review 2): what waits at every line (the ship, the Muster halls, the Quarters)
        if (people < most && IdleWorkers() < h.IdleLabourers && HumanMake(KeyLabour, n.LabourMake)) people++;
        if (people < most && EngineerTeams() < h.Engineers && HumanMake(KeyEngineers, n.EngineerMake)) people++;
        HumanMines(n); // c.
        HumanWorks(n); // d.
        HumanRecipes(n); // e.
        HumanResearch(n); // f.
        // g. rifle squads while food is spare, then each make of its list until so many stand
        if (people < most && n.SquadMake >= 0 && Stored(Side.Humans, Good.Food) > h.FoodKeep + _d.Makes[n.SquadMake].Food && RifleSquads() < h.SquadsMost && HumanMake(KeySquad, n.SquadMake)) people++;
        for (var i = 0; i < n.Makes.Length && people < most; i++) { var m = n.Makes[i]; if (m < 0 || Standing(n, _d.Makes[m].Made) >= n.MakesMany[i]) continue; if (HumanMake(KeyMake + i, m)) people++; }
        HumanWalls(n); // v0.3.6 (v036-minds, D07): its first wall is paid from the landing stone before its bunkers and the Magazine (BattleSim.War.Walls.cs)
        HumanGuns(n); // h.
        HumanDefences(n);
        // v0.3.4 (contract): each track's own thought, in its own file (BattleSim.V034.cs names them); one decision each at most, through HumanDecide like the rest
        HumanStores(n); HumanGarrison(n); HumanRuins(n); HumanPosts(n); HumanSky(n);
        HumanPlates(n); // v0.3.5 (contract; v035-siege, C14): it plates its walls (BattleSim.V035.cs)
        HumanAir(); // v0.3.10 (v0310-minds): its airstrip, hangars and aircraft, last of all (BattleSim.War.HumanAir.cs)
    }

    /// <summary>v0.3.5 (contract; v035-shipai, C02): what the computer player can pay for now: the store less what its own waiting outlines and its building orders still waiting in its
    /// seat are owed (counted once a thought, CountOwed), so it never promises the same stone twice. Every pay test of the computer player asks this.</summary>
    private bool HumanAfford(in Cost c)
    {
        CountOwed(); for (var g = 1; g < WarState.Goods; g++) { var need = c[(Good)g]; if (need > 0 && Stored(Side.Humans, (Good)g) - _humanOwed[g] < need) return false; } return true;
    }

    /// <summary>v0.3.5 (v035-shipai, C02): HumanAfford of what a building order would cost.</summary>
    private bool HumanPays(in Told o) => HumanAfford(OrderPrice(o));

    // v0.3.5 (v035-shipai, C02): what its own outlines and waiting orders are owed, a place for each good. Scratch: counted again at the first ask of each thought.
    [Save.Made("scratch, counted again at the first ask of each thought")] private readonly int[] _humanOwed = new int[WarState.Goods];
    [Save.Made("scratch, counted again at the first ask of each thought")] private int _humanOwedAt = -1;

    /// <summary>Once a thought: the price of every outline of ours still waiting for goods (PayWaiting's ghosts, as PriceOf names them) and of every building order of its own still
    /// waiting in its seat (its delay is longer than a thought, so the last thought's decisions are not outlines yet). Nothing made.</summary>
    private void CountOwed()
    {
        if (_humanOwedAt == _tick || _w is not { } w) return; _humanOwedAt = _tick; Array.Clear(_humanOwed);
        foreach (var s in w.Buildings) if (s.Side == Side.Humans && s.Waiting && !s.Ruin && s.Built < 1) Owe(PriceOf(s), 1);
        var seat = _humans.Seat; for (var k = 0; k < seat.Count; k++) { ref readonly var p = ref seat.Pending[(seat.Head + k) % Seat.Ring]; if (p.Group >= 0 && p.Order.Kind == OrderKind.Build) Owe(OrderPrice(p.Order), 1); }
    }

    /// <summary>v0.3.5 (v035-shipai, C04): a building order of this kind waits in its seat (decided, not an outline yet).</summary>
    private bool SeatBuilds(int kind)
    {
        var seat = _humans.Seat; for (var k = 0; k < seat.Count; k++) { ref readonly var p = ref seat.Pending[(seat.Head + k) % Seat.Ring]; if (p.Group >= 0 && p.Order.Kind == OrderKind.Build && p.Order.What == kind) return true; } return false;
    }

    private void Owe(in Cost c, int sign) { for (var g = 1; g < WarState.Goods; g++) _humanOwed[g] += sign * c[(Good)g]; }

    /// <summary>HumanDecide, before a decision goes into its seat: a building order is owed from now on in this thought's count; one it replaces (the same key) is owed no more.</summary>
    private void HumanOwes(int key, in Told o)
    {
        if (_humanOwedAt != _tick) return; var seat = _humans.Seat; // not counted yet this thought: CountOwed reads the seat itself
        for (var k = 0; k < seat.Count; k++) { ref readonly var p = ref seat.Pending[(seat.Head + k) % Seat.Ring]; if (p.Group == key) { if (p.Order.Kind == OrderKind.Build) Owe(OrderPrice(p.Order), -1); break; } }
        if (o.Kind == OrderKind.Build) Owe(OrderPrice(o), 1);
    }

    /// <summary>What a building order costs when it is placed: a line by its length (a plating line by the wall it faces), an Improve or a building by its row.</summary>
    private Cost OrderPrice(in Told o)
    {
        if ((uint)o.What >= (uint)_d.Buildings.Length) return default; var d = _d.Buildings[o.What]; if (!Lined(d)) return d.Cost;
        if (o.Force) return WallUnder(o.X, o.Z, MathF.Max(0.5f, Gt.Snap), out _, out _) is { } host ? PlatePrice(d, host.Long) : d.Cost; // v035-siege's plating, over the wall under it (v0.3.5 review: siege's own PlatePrice, one price in one place)
        return LineCost(d, LineLength(o));
    }

    // ---- Makes at the ship

    /// <summary>Make one at the ship or another line, if it may be made and paid now and none of it waits at any line already. True: decided.</summary>
    private bool HumanMake(int key, int make)
    {
        var ship = _w!.Ship; if (make < 0 || ship.Ruin || WaitsAnywhere(make) || WhyNot(make) != "" || !HumanAfford(_d.Makes[make].Cost) && !(_d.Makes[make].Made == Made.Engineers && EngineerTeams() == 0) /* v0.3.6 (v036-minds, D05): what its outlines are owed comes first; but with no Engineers left nothing would ever build them, so a team is made from the plain store */ || HumanLine(make) is not { } at) return false; HumanDecide(key, new Told(OrderKind.Make, at.Number, What: make)); return true; // v0.3.4 (v034-garrison, B10): at the ship, a Muster hall or the Quarters, whichever has fewest waiting (BattleSim.War.Muster.cs)
    }

    /// <summary>How many of what a make gives stand now: officers with their squads, Clearing squads, transports, Ploughs, rifle squads, Engineers teams, labourers.</summary>
    private int Standing(HumanNameTable n, Made made)
    {
        var w = _w!; var c = 0;
        switch (made)
        {
            case Made.Officer: for (var k = 0; k < Infantry; k++) { var q = _squads[k]; if (q.Used > 0 && q.Able > 0 && q.Trade == Trade.Soldiers && HasOfficer(q)) c++; } return c;
            case Made.ClearingSquad: for (var k = 0; k < Infantry; k++) if (Clearing(n, _squads[k])) c++; return c;
            case Made.Transport: for (var t = 0; t < TruckSlots; t++) { ref readonly var b = ref _b[FirstTruck + t]; if (b.Able && b.Side == Side.Humans && Hauler(b)) c++; } return c;
            case Made.Plough: for (var t = 0; t < TruckSlots; t++) if (w.Rides[t] is { Lift: not Lift.None, Plough: true } && _b[FirstTruck + t].Able) c++; return c;
            case Made.Squad: return RifleSquads();
            case Made.Engineers: return EngineerTeams();
            case Made.Labourers: return HandsAlive();
            default: return int.MaxValue; // nothing it knows how to count: never made from the list
        }
    }

    /// <summary>A Clearing squad: soldiers with at least as many short guns as the Clearing squad's makeup gives (war.json makes "clearing").</summary>
    private bool Clearing(HumanNameTable n, Squad q)
    {
        if (n.ClearingShort <= 0 || q.Used == 0 || q.Able == 0 || q.Trade != Trade.Soldiers) return false; var s = 0;
        for (var i = q.First; i < q.First + q.Count; i++) if (_b[i].Act != Act.Dead && _b[i].Role == Role.Shortgun) s++; return s >= n.ClearingShort;
    }

    /// <summary>Our soldier squads with somebody able.</summary>
    private int RifleSquads() { var c = 0; for (var k = 0; k < Infantry; k++) { var q = _squads[k]; if (q.Used > 0 && q.Able > 0 && q.Trade == Trade.Soldiers) c++; } return c; }
    /// <summary>Our Engineers teams with somebody able.</summary>
    private int EngineerTeams() { var c = 0; for (var k = 0; k < Infantry; k++) { var q = _squads[k]; if (q.Used > 0 && q.Able > 0 && q.Trade == Trade.Engineers) c++; } return c; }

    // ---- Research

    private void HumanResearch(HumanNameTable n)
    {
        var w = _w!; var ship = w.Ship; if (Head(ship, true) >= 0) return;
        { var asked = false; HumanSkyResearch(ref asked); if (asked) return; } // v0.3.4 (contract; v034-thatch): sky guns first once a flyer was seen
        foreach (var r in n.Research) { if (r < 0 || w.Known.Contains(_d.Makes[r].Name)) continue; if (!HumanAfford(_d.Makes[FirstPaid(r)].Cost)) return; /* v0.3.6 (v036-minds, D05): it waits (its list is an order) until what is paid first is free of what its outlines are owed */ HumanDecide(KeyResearch, new Told(OrderKind.Research, -1, What: r)); return; } // ResearchOrder queues what it needs first
    }

    /// <summary>v0.3.6 (v036-minds, D05): the research the ship's line pays first when r is asked for: its first unknown need, in the order ResearchOrder queues them (Chain), else r.
    /// Once a thought at most; the chain on the stack.</summary>
    private int FirstPaid(int r)
    {
        if ((uint)r >= (uint)_d.Makes.Length) return r; Span<int> chain = stackalloc int[_d.Makes.Length]; Span<bool> seen = stackalloc bool[_d.Makes.Length]; var c = 0; Chain(r, chain, seen, ref c, 0); return c > 0 ? chain[0] : r;
    }

    // ---- What the works make

    /// <summary>Each works of ours that takes recipes makes the first entry of the list made there that is unlocked and short of its many (goods in store, or vehicles standing),
    /// preferring one no other works makes already; none short: it stops (Switch -1). One switch a thought.</summary>
    private void HumanRecipes(HumanNameTable n)
    {
        var w = _w!;
        foreach (var s in w.Buildings)
        {
            if (s.Side != Side.Humans || !s.Stands || KindOf(s).Does != Purpose.Works) continue; var at = KindOf(s).Name; int pick = -1, first = -1;
            for (var i = 0; i < n.Recipes.Length; i++)
            {
                var r = n.Recipes[i]; if (r < 0) continue; var rd = _d.Recipes[r]; if (rd.At != at || !Unlocked(rd.Needs) || Have(rd) >= n.RecipesMany[i]) continue; { var held = false; RecipeHeld(r, ref held); if (held) continue; } /* v0.3.4 (contract; v034-thatch) */
                if (first < 0) first = r; if (!OtherMakes(s, r)) { pick = r; break; }
            }
            if (pick < 0) pick = first; if (s.Recipe == pick) continue;
            HumanDecide(KeySwitch + s.Slot, new Told(OrderKind.Switch, s.Number, What: pick)); return;
        }
    }

    /// <summary>Another works of ours makes this recipe now.</summary>
    private bool OtherMakes(Structure s, int recipe) { foreach (var o in _w!.Buildings) if (o != s && o.Side == Side.Humans && o.Stands && o.Recipe == recipe) return true; return false; }

    /// <summary>What we have of a recipe's thing: its vehicles standing (as RaiseVehicle names them), or its good in our stores.</summary>
    private int Have(BattleData.RecipeData r)
    {
        if (r.Raises is not { } raise) return Stored(Side.Humans, r.Makes); var w = _w!; var c = 0;
        for (var t = 0; t < TruckSlots; t++) { ref readonly var ride = ref w.Rides[t]; if (ride.Lift == Lift.None || !_b[FirstTruck + t].Able) continue; if (raise switch { "howitzer_tank" => ride.GunTank, "ox" => ride.BattleTank, "thatch" => ride.Thatch /* v0.3.4 (v034-thatch) */, _ => ride.Armed }) c++; }
        return c;
    }

    // ---- Works

    /// <summary>The first works of the list that is unlocked, has its inputs coming in, and stands fewer than its many, near the ship; one outline of a kind at a time. Short of goods for
    /// it: nothing later in the list is built first (the goods are kept for it).</summary>
    private void HumanWorks(HumanNameTable n)
    {
        for (var i = 0; i < n.Works.Length; i++)
        {
            var k = n.Works[i]; if (k < 0) continue; var d = _d.Buildings[k]; if (!Unlocked(d.Needs) || !InputsDug(d.Does) || Ours(k, out var pending) >= n.WorksMany[i] || pending > 0) continue;
            if (IsHangar(d)) continue; /* v0310-minds: HumanAir's, after all that keeps it alive (BattleSim.War.HumanAir.cs) */ if (!HumanAfford(d.Cost)) return; HumanPlaceNear(KeyWorks, k); return;
        }
    }

    /// <summary>A furnace once iron ore comes in; an advanced furnace once iron and coal do. The rest need nothing dug first.</summary>
    private bool InputsDug(Purpose does)
    {
        var w = _w!; const int us = (int)Side.Humans;
        return does switch { Purpose.HandFurnace => w.In[us, (int)Good.IronOre] > 0, Purpose.AdvancedFurnace => w.In[us, (int)Good.Iron] > 0 && w.In[us, (int)Good.Coal] > 0, _ => true };
    }

    // ---- Mines and supply depots

    /// <summary>For each ore of the list with fewer mines than its many: a mine on the nearest found field of it with ore left, inside our influence. A field outside it: a supply depot at
    /// the influence edge towards it. And a depot beside any mine farther than depotFrom from every store of ours. One mine and one depot outline at a time.
    /// v0.3.5 (v035-shipai, C01): a field its mine fits nowhere on, only just inside the edge, counts as outside; a depot that can't be placed doesn't end the look: the next ore is tried
    /// (one war-log line when it can't, while the field is the same).</summary>
    private void HumanMines(HumanNameTable n)
    {
        var w = _w!; var h = _d.HumanAi; var patches = w.Planet.Patches; var depotPending = n.DepotKind < 0 || Rising(n.DepotKind);
        // a far mine gets a depot beside it
        if (!depotPending) foreach (var s in w.Buildings)
        {
            if (s.Side != Side.Humans || s.Ruin || KindOf(s).Does != Purpose.Mine || StoreWithin(s.X, s.Z, h.DepotFrom)) continue;
            var r = MathF.Max(KindOf(s).HalfWide, KindOf(s).HalfDeep) + MathF.Max(_d.Buildings[n.DepotKind].HalfWide, _d.Buildings[n.DepotKind].HalfDeep) + 4;
            if (HumanAfford(_d.Buildings[n.DepotKind].Cost) && HumanPlace(KeyDepot, n.DepotKind, new Vector2(s.X, s.Z), r, 6, new Vector2(w.Ship.X, w.Ship.Z))) { depotPending = true; break; }
        }
        if (n.MineKind < 0) return; // v0.3.4 (v034-stores): each good's own mine kind below (MineFor: a quarry on stone)
        var ship = new Vector2(w.Ship.X, w.Ship.Z); Span<bool> tried = patches.Length <= 1024 ? stackalloc bool[patches.Length] : new bool[patches.Length];
        for (var i = 0; i < n.MineGood.Length; i++)
        {
            var g = n.MineGood[i]; if (g == Good.None || MinesOn(g) >= n.MinesMany[i]) continue; var mk = MineFor(n, g); if (mk < 0 || Rising(mk)) continue; var far = -1; tried.Clear(); /* v0.3.6 (v036-minds, D06): its price is asked where it is placed (HumanPlace), so a far field still gets its depot */ // v0.3.4 (v034-stores)
            var md = _d.Buildings[mk]; var mineWhole = MathF.Sqrt(md.HalfWide * md.HalfWide + md.HalfDeep * md.HalfDeep); var pays = HumanAfford(md.Cost); /* v0.3.6 (v036-minds, D06) */ // v0.3.5 (v035-shipai, C01): the depth of influence its mine needs (HumanPlace)
            for (var pass = 0; pass < patches.Length; pass++)
            {
                var best = -1; var bd = float.MaxValue;
                for (var p = 0; p < patches.Length; p++) { var f = patches[p]; if (tried[p] || !f.Found || f.Good != g || f.Left <= 0) continue; var d = Vector2.DistanceSquared(ship, new(f.X, f.Z)); if (d < bd) { bd = d; best = p; } }
                if (best < 0) break; tried[best] = true; var field = patches[best];
                if (EdgeDepth(field.X, field.Z) < -field.Radius) { if (far < 0) far = best; continue; } // outside our influence: a depot towards it, if nothing nearer will do
                if (!pays) { far = -1; break; } // v0.3.6 (v036-minds, D06): a field inside the edge waits for the mine's price; no depot toward a farther one meanwhile
                if (HumanPlace(KeyMine + i, mk, new Vector2(field.X, field.Z), 0, MathF.Max(2, field.Radius / 3), ship)) return;
                if (far < 0 && EdgeDepth(field.X, field.Z) < mineWhole) far = best; // v0.3.5 (v035-shipai, C01): only just inside the edge and its mine fits nowhere: a depot towards it widens it
            }
            if (far < 0 || depotPending || !HumanAfford(_d.Buildings[n.DepotKind].Cost)) continue;
            var gi = (int)g; if ((uint)gi >= (uint)_noDepotField.Length) continue;
            if (HumanDepotToward(n.DepotKind, patches[far])) { _noDepotField[gi] = 0; return; } // v0.3.5 (v035-shipai, C01): placed; else the next ore of the list is tried
            if (_noDepotField[gi] != far + 1 && gi < NoDepotWords.Length) { _noDepotField[gi] = far + 1; Think(NoDepotWords[gi], patches[far].X, patches[far].Z); } // review 3: once per field for each good
        }
    }

    /// <summary>v0.3.5 (v035-shipai, C01): the war-log line when no supply depot fits on the way to a field of a good (made once, as EnoughWords); the field it was said for last.</summary>
    private static string[] NoDepotWords => _noDepotWords ??= [.. GoodWords.Select(w => w == "" ? "" : "The ship's computer: no room for a supply depot toward the " + w)]; // made at its first use: GoodWords is in another file (Supply.cs), whose fields may start later
    [Save.Made("the same words in every war, made from GoodWords at the first use")] private static string[]? _noDepotWords; // v0.3.5 review: a static cache the save's strays test would name
    [Save.Made("only spaces the war-log line; after a load it may be said once more")] private readonly int[] _noDepotField = new int[WarState.Goods]; // review 3: for each good, the field it was said for last, plus one (0: none)

    /// <summary>Our mines (standing or rising) on fields of this ore.</summary>
    private int MinesOn(Good g)
    {
        var w = _w!; var c = 0; foreach (var s in w.Buildings) if (s.Side == Side.Humans && !s.Ruin && KindOf(s).Does == Purpose.Mine && (uint)s.Patch < (uint)w.Planet.Patches.Length && w.Planet.Patches[s.Patch].Good == g) c++; return c;
    }

    /// <summary>A store of ours (the ship or a supply depot, built or rising) within so far of x, z.</summary>
    private bool StoreWithin(float x, float z, float far)
    {
        foreach (var s in _w!.Buildings) { if (s.Side != Side.Humans || s.Ruin || KindOf(s).Does is not (Purpose.Headquarters or Purpose.Depot)) continue; if ((s.X - x) * (s.X - x) + (s.Z - z) * (s.Z - z) <= far * far) return true; } return false;
    }

    /// <summary>A supply depot just inside the influence edge on the way from the ship to a field outside it: it widens the influence towards the field. v0.3.5 (v035-shipai, C01):
    /// where it won't fit, the spot steps back toward the ship humanAi.depotBack m, up to humanAi.depotTries times. True: decided.</summary>
    private bool HumanDepotToward(int depot, Patch field)
    {
        var w = _w!; var from = new Vector2(w.Ship.X, w.Ship.Z); var to = new Vector2(field.X, field.Z); var l = Vector2.Distance(from, to); if (l < 1) return false; var dir = (to - from) / l;
        var d = _d.Buildings[depot]; var whole = MathF.Sqrt(d.HalfWide * d.HalfWide + d.HalfDeep * d.HalfDeep) + 2; var at = from;
        for (var r = 0f; r < l; r += 10) { var p = from + dir * r; if (EdgeDepth(p.X, p.Y) < whole) break; at = p; }
        var h = _d.HumanAi; var back = MathF.Max(1, h.DepotBack); var tries = Math.Max(0, h.DepotTries);
        for (var k = 0; k <= tries; k++) { var p = at - dir * (back * k); if (k > 0 && Vector2.Dot(p - from, dir) <= 0) break; if (HumanPlace(KeyDepot, depot, p, 0, 6, from)) return true; } // never back past the ship
        return false;
    }

    // ---- Guns and defences, on the side the bugs come from

    /// <summary>Gun pits of the list, once their gun is in store (CanPay takes in its howitzer or mortar price), war.humanAi.gunsOut of the way out to the influence edge on the bugs' side.</summary>
    private void HumanGuns(HumanNameTable n)
    {
        for (var i = 0; i < n.Guns.Length; i++)
        {
            var k = n.Guns[i]; if (k < 0) continue; var d = _d.Buildings[k]; var have = Ours(k, out var pending); if (!Unlocked(d.Needs) || have >= n.GunsMany[i] || pending > 0 || !HumanAfford(d.Cost)) continue;
            if (d.Does == Purpose.Gun && GunsUsed(d.Mortar > 0) >= _tubes.Length / 2) continue; // all of that kind's gun places are taken (CanBuild's "Most howitzers")
            HumanPlaceOut(KeyGun + i, k, have, _d.HumanAi.GunsOut, 0); return;
        }
    }

    private int GunsUsed(bool mortar) { var used = 0; foreach (var t in _tubes) if (t.Mortar == mortar && !(t.Missing && Empty(t.First, t.Count))) used++; return used; }

    /// <summary>Defences of the list, one a thought, on the bugs' side: listening posts and spotlights just inside the influence edge, bunkers and wire just outside it.</summary>
    private void HumanDefences(HumanNameTable n)
    {
        for (var i = 0; i < n.Defences.Length; i++)
        {
            var k = n.Defences[i]; if (k < 0) continue; var d = _d.Buildings[k]; if (d.Does is Purpose.Wall or Purpose.Gate) continue; /* v0.3.4 (v034-walls): walls and their gate are HumanWalls' (BattleSim.War.Walls.cs) */ var have = Ours(k, out var pending); if (!Unlocked(d.Needs) || have >= n.DefencesMany[i] || pending > 0) continue;
            if (d.OnWall == 1 && HumanTowerEnd(k, out _, out _)) continue; // v0.3.5 (v035-shipai, C04): a tower goes on a free end of its half-laid wall (HumanWalls); none free: out in front, as before
            var outside = !NeedsInfluence(d) || Lined(d) /* v0.3.2 (v032-field, review): lines skip influence in CanBuild, so wire and mine belts go out in front (wireOut, minesOut) */; var h = _d.HumanAi; if (HumanPlaceOut(KeyDefence + i, k, have, 1, outside ? Lined(d) ? d.Does == Purpose.Mines ? h.MinesOut : h.WireOut : h.DefenceOut : -h.DefenceIn) /* v0.3.2 (v032-field): mine belts in front of the wire (humanAi.minesOut) */) return; // v0.3.1 (plan 05 M-o, Q12): wire well out in front (humanAi.wireOut), out of the bugs' throw from the trench
        }
    }

    /// <summary>Places a building of ours out towards the bugs: at share of the way from the ship to the influence edge, plus beyond metres, set aside from the ones before it
    /// (the n-th one alternates sides). A line (wire) is laid across the way. True: decided.</summary>
    private bool HumanPlaceOut(int key, int kind, int nth, float share, float beyond)
    {
        var w = _w!; var h = _d.HumanAi; var ship = new Vector2(w.Ship.X, w.Ship.Z); var dir = HumanThreatDir(); var edge = InfluenceEdge(MathF.Atan2(dir.X, dir.Y)); if (edge <= 0) edge = 100;
        var across = new Vector2(-dir.Y, dir.X); var side = (nth + 1) / 2 * h.Spacing * (nth % 2 == 0 ? 1 : -1); var c = ship + dir * (edge * share + beyond) + across * side; var d = _d.Buildings[kind];
        if (!Lined(d)) return HumanPlace(key, kind, c, 0, MathF.Max(d.HalfWide, d.HalfDeep) * 2 + 4, c + dir * 20);
        var half = across * MathF.Min(MathF.Max(2, h.WireHalf), MathF.Max(2, _d.Builders.Longest / 2)); var tries = Math.Max(1, h.Spiral);
        for (var t = 0; t < tries; t++)
        {
            var at = c + dir * ((t + 1) / 2 * h.WireStep * (t % 2 == 0 ? -1 : 1)); var o = new Told(OrderKind.Build, -1, at.X - half.X, at.Y - half.Y, at.X + half.X, at.Y + half.Y, What: kind);
            if (!HumanOnMap(at, 30)) continue; var g = CanBuild(o); if (!g.Can || !HumanPays(o)) continue; HumanDecide(key, o); return true;
        }
        return false;
    }

    // ---- Placing

    /// <summary>Our buildings of a kind that are not ruins; pending: how many of them are outlines still rising.</summary>
    private int Ours(int kind, out int pending)
    {
        var c = 0; pending = 0; foreach (var s in _w!.Buildings) { if (s.Side != Side.Humans || s.Ruin || s.Kind != kind) continue; c++; if (s.Built < 1) pending++; } return c;
    }

    /// <summary>An outline of ours of this kind is still rising.</summary>
    private bool Rising(int kind) { Ours(kind, out var pending); return pending > 0; }

    /// <summary>An outline of ours of this purpose is still rising.</summary>
    private bool PendingOf(Purpose does) { foreach (var s in _w!.Buildings) if (s.Side == Side.Humans && !s.Ruin && s.Built < 1 && KindOf(s).Does == does) return true; return false; }

    /// <summary>A building near the ship: the spiral starts farther out the more we have built, its front towards the ship.</summary>
    private void HumanPlaceNear(int key, int kind)
    {
        var w = _w!; var h = _d.HumanAi; var many = 0; foreach (var s in w.Buildings) if (s.Side == Side.Humans && !s.Ruin && !Lined(KindOf(s))) many++; var d = _d.Buildings[kind]; var ship = new Vector2(w.Ship.X, w.Ship.Z);
        HumanPlace(key, kind, ship, h.HomeFrom + h.HomePer * many, MathF.Max(d.HalfWide, d.HalfDeep) * 2 + h.HomeStep, ship);
    }

    /// <summary>The first spot of a spiral round c (from r0 out, step apart, war.humanAi.spiral spots) where the rules would build it now and it can be paid; its front towards face.
    /// Spots the rules would refuse for want of room or influence are passed over before CanBuild is asked (its refusals make words). True: decided.</summary>
    private bool HumanPlace(int key, int kind, Vector2 c, float r0, float step, Vector2 face)
    {
        var d = _d.Buildings[kind]; var tries = Math.Max(1, _d.HumanAi.Spiral); var whole = MathF.Sqrt(d.HalfWide * d.HalfWide + d.HalfDeep * d.HalfDeep); var turn = kind * 1.7f + _w!.Buildings.Count * 0.61f;
        for (var t = 0; t < tries; t++)
        {
            var r = r0 + step * MathF.Sqrt(t); var a = turn + t * 2.39996f; var p = c + new Vector2(MathF.Sin(a), MathF.Cos(a)) * r;
            if (!HumanOnMap(p, whole + 20) || NeedsInfluence(d) && EdgeDepth(p.X, p.Y) < whole || !HumanRoom(d, kind, p)) continue;
            var f = face - p; var l = f.Length(); var to = l < 1 ? p + new Vector2(0, 10) : p + f / l * 10; var o = new Told(OrderKind.Build, -1, p.X, p.Y, to.X, to.Y, What: kind);
            var g = CanBuild(o); if (!g.Can || !HumanPays(o)) continue; HumanDecide(key, o); return true;
        }
        return false;
    }

    private bool HumanOnMap(Vector2 p, float margin) => MathF.Abs(p.X) < _g.Half - margin && MathF.Abs(p.Y) < _g.Half - margin;

    /// <summary>CanBuild's own room test (another building too near, the kind's own gap), asked first without words. v0.3.5 (v035-shipai, C03): and never on its own wall lines: a
    /// building that does not stand on walls keeps its box, grown by the wall's joint clearance, ditch and step, off the axis of every wall of ours (a building there makes a hole).</summary>
    private bool HumanRoom(BattleData.BuildingData d, int kind, Vector2 p)
    {
        var onWalls = d.OnWall == 0 && d.Whose == Side.Humans; var keep = MathF.Sqrt(d.HalfWide * d.HalfWide + d.HalfDeep * d.HalfDeep) + MathF.Max(0, Wl.JointClear) + MathF.Max(0, Wl.DitchAt) + MathF.Max(0, Wl.StepAt);
        foreach (var s in _w!.Buildings)
        {
            if (s.Ruin) continue; var k = KindOf(s);
            if (onWalls && s.Side == Side.Humans && IsWallLine(s) && Vector2.DistanceSquared(new Vector2(s.X, s.Z), p) < (s.Long / 2 + keep) * (s.Long / 2 + keep)) { var a = LineStart(s); var dir = Along(s); var m = Math.Clamp(Vector2.Dot(p - a, dir), 0, s.Long); if (Vector2.Distance(a + dir * m, p) < keep) return false; }
            if (Lined(k) || k.Does == Purpose.Pile) continue; var r = MathF.Max(k.HalfWide, k.HalfDeep) + MathF.Max(d.HalfWide, d.HalfDeep) + 1.5f; var d2 = (s.X - p.X) * (s.X - p.X) + (s.Z - p.Y) * (s.Z - p.Y);
            if (d2 < r * r || d.Gap > 0 && s.Kind == kind && d2 < d.Gap * d.Gap) return false;
        }
        if (!onWalls) return true; // review 1: and off the wall lines still waiting in its seat (decided, not outlines yet: its delay is longer than a thought)
        var seat = _humans.Seat;
        for (var q = 0; q < seat.Count; q++)
        {
            ref readonly var pe = ref seat.Pending[(seat.Head + q) % Seat.Ring]; var o = pe.Order; if (pe.Group < 0 || o.Kind != OrderKind.Build || o.Force || (uint)o.What >= (uint)_d.Buildings.Length) continue; // Force: a plating line over a wall, no wall of its own
            var k = _d.Buildings[o.What]; if (!Lined(k) || k.Does != Purpose.Wall) continue; var a = new Vector2(o.X, o.Z); var v = new Vector2(o.ToX, o.ToZ) - a; var l = v.Length(); if (l < 0.01f) continue;
            var dir = v / l; var len = LineLength(o); var m = Math.Clamp(Vector2.Dot(p - a, dir), 0, len); if (Vector2.Distance(a + dir * m, p) < keep) return false;
        }
        return true;
    }
}
