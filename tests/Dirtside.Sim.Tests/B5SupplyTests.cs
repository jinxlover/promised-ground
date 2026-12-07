using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>Build 5, track supply (wave 2): rockets are their own good behind Rocketry, the Sower takes them only from a supply depot, repair depot or (v0.1.1) ammo crate, and the repair depot mends
/// parked vehicles (two at once, for iron) and calls damaged idle trucks to it. Does-it-break checks only; how it plays is the owner's. Each was seen failing once (docs/reports/b5-supply.md).</summary>
public class B5SupplyTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static object Field(object o, string name) => o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object?[] args) => o.GetType().GetMethod(name, Any)!.Invoke(o, args);
    private static int Kind(BattleSim s, string name) => s.Data.Buildings.ToList().FindIndex(k => k.Name == name);
    private static WarState War(BattleSim s) => (WarState)Field(s, "_w");
    private static Structure Place(BattleSim s, string kind, float x, float z) => (Structure)Call(s, "Place", Kind(s, kind), x, z, 0f, 1f)!;
    private static Body[] Bodies(BattleSim s) => (Body[])Field(s, "_b");
    private static int FirstTruck(BattleSim s) => (int)s.GetType().GetProperty("FirstTruck", Any)!.GetValue(s)!;
    private static Haulage Haul(BattleSim s) => (Haulage)Field(s, "_haul");

    /// <summary>A small quiet war: no bugs, no start works.</summary>
    private static BattleSim NewWar() { var s = BattleSim.NewWar(5, new WarSetup(Half: 600, Apart: 600, Squads: 1, Bugs: 0, Works: false)); s.Step(); return s; }

    /// <summary>The cargo trucks' body numbers (the start base's), alive.</summary>
    private static int[] Trucks(BattleSim s) { var b = Bodies(s); var first = FirstTruck(s); return [.. Enumerable.Range(first, BattleSim.TruckSlots).Where(i => b[i].Able && b[i].Role == Role.Driver)]; }

    [Fact]
    public void Rockets_are_made_only_after_Rocketry()
    {
        using var s = NewWar(); var w = War(s); var recipe = Array.FindIndex(s.Data.Recipes, r => r.Makes == Good.Rockets); Assert.True(recipe >= 0, "a recipe makes rockets");
        var works = Place(s, "ammo_works", w.Ship.X - 50, w.Ship.Z + 50); works.Has[(int)Good.Iron] = 40; works.Has[(int)Good.Coal] = 40;
        s.Give(new Order(OrderKind.Switch, works.Number, What: recipe)); var was = works.Recipe; s.Step(); Assert.NotEqual(recipe, works.Recipe); Assert.Equal(was, works.Recipe); // locked: not chosen
        var depot = Place(s, "depot", w.Ship.X - 60, w.Ship.Z - 60); Assert.Equal(0, (int)Call(s, "MostOf", depot, Good.Rockets)!); // and nobody keeps rockets yet
        w.Known.Add(s.Data.Recipes[recipe].Needs!); s.Give(new Order(OrderKind.Switch, works.Number, What: recipe)); s.Step(); Assert.Equal(recipe, works.Recipe);
        works.Crew = s.Data.Buildings[Kind(s, "ammo_works")].Crew; // the test doesn't wait for workers to walk there
        var made = false; for (var i = 0; i < 20 * 150 && !made; i++) { s.Step(); made = works.Has[(int)Good.Rockets] > 0 || w.In[1, (int)Good.Rockets] > 0; }
        Assert.True(made, "no rockets were made after Rocketry");
        Assert.True((int)Call(s, "MostOf", depot, Good.Rockets)! > 0, "a supply depot keeps rockets after Rocketry");
    }

    [Fact]
    public void The_Sower_takes_rockets_only_from_a_supply_or_repair_depot()
    {
        using var s = NewWar(); var w = War(s); w.Known.Add("rocketry"); w.Ship.Has[(int)Good.Rockets] = 50;
        Assert.Equal(0, s.TakeRockets(w.Ship.X, w.Ship.Z, 16)); // the ship never gives the Sower rockets
        var depot = Place(s, "depot", w.Ship.X - 200, w.Ship.Z); depot.Has[(int)Good.Rockets] = 20;
        Assert.Equal(0, s.TakeRockets(depot.X + 200, depot.Z, 16)); // too far
        Assert.Equal(16, s.TakeRockets(depot.X + 8, depot.Z, 16)); Assert.Equal(4, depot.Has[(int)Good.Rockets]);
        var repair = Place(s, "repair_depot", w.Ship.X + 200, w.Ship.Z); repair.Has[(int)Good.Rockets] = 5; Assert.Equal(5, s.TakeRockets(repair.X, repair.Z + 12, 16));
        var crate = Place(s, "crate", w.Ship.X, w.Ship.Z + 300); crate.Has[(int)Good.Rockets] = 6; Assert.Equal(6, s.TakeRockets(crate.X + 5, crate.Z, 16)); // v0.1.1 (A2, EXEC011 q14): an ammo crate holds rockets too
    }

    [Fact]
    public void A_parked_damaged_vehicle_mends_at_the_repair_depot_for_iron_two_at_a_time()
    {
        using var s = NewWar(); var w = War(s); var b = Bodies(s); var trucks = Trucks(s); Assert.True(trucks.Length >= 3, $"three trucks to mend ({trucks.Length})");
        var repair = Place(s, "repair_depot", w.Ship.X - 150, w.Ship.Z - 150); var iron = w.Ship.Has[(int)Good.Iron];
        for (var k = 0; k < 3; k++) { ref var t = ref b[trucks[k]]; t.X = repair.X + 12 + k * 6; t.Z = repair.Z; t.VX = t.VZ = 0; t.Hp = t.Full * 0.6f; } // above driveBelow: parked here, not sent
        s.StepRepairDepots(); var mended = trucks.Take(3).Count(i => b[i].Hp > b[i].Full * 0.6f + 1);
        Assert.Equal(2, mended); Assert.True(repair.Busy > 0.99f);
        for (var n = 0; n < 200; n++) s.StepRepairDepots(); Assert.All(trucks.Take(3), i => Assert.Equal(b[i].Full, b[i].Hp));
        Assert.True(w.Ship.Has[(int)Good.Iron] < iron, "mending paid no iron");
        // no iron anywhere: it waits, says so, and mends nothing
        ref var u = ref b[trucks[0]]; u.Hp = u.Full * 0.6f; foreach (var st in w.Buildings) st.Has[(int)Good.Iron] = 0; repair.Work = 0.99f;
        s.StepRepairDepots(); Assert.Equal(u.Full * 0.6f, u.Hp, 1); Assert.Equal("Waiting for iron", repair.Why);
    }

    [Fact]
    public void A_damaged_idle_truck_drives_to_the_repair_depot_by_itself()
    {
        using var s = NewWar(); var w = War(s); var b = Bodies(s); var h = Haul(s); var trucks = Trucks(s); Assert.NotEmpty(trucks);
        var repair = Place(s, "repair_depot", w.Ship.X - 160, w.Ship.Z + 120); var i = trucks[0]; var t = i - FirstTruck(s);
        h.Trucks[t] = default; b[i].Load = 0; b[i].Hp = b[i].Full * 0.3f; var far = Dist(b[i], repair);
        s.StepRepairDepots(); Assert.Equal(repair.Number, h.MendAt[t]);
        for (var k = 0; k < 20 * 60 && b[i].Hp < b[i].Full; k++) s.Step();
        Assert.True(Dist(b[i], repair) < far - 20 || b[i].Hp >= b[i].Full, $"the truck didn't go ({far:0} m then, {Dist(b[i], repair):0} m now)");
        Assert.Equal(b[i].Full, b[i].Hp); for (var k = 0; k < 40; k++) s.Step(); Assert.Equal(-1, h.MendAt[t]); // mended: free for hauling again
    }

    /// <summary>Review: with no iron anywhere a damaged idle truck is not kept waiting at the repair depot (it would never haul the iron that pays for it), and is sent once iron is back.</summary>
    [Fact]
    public void A_damaged_truck_is_not_kept_waiting_when_there_is_no_iron()
    {
        using var s = NewWar(); var w = War(s); var b = Bodies(s); var h = Haul(s); var trucks = Trucks(s); Assert.NotEmpty(trucks);
        var repair = Place(s, "repair_depot", w.Ship.X - 160, w.Ship.Z + 120); var i = trucks[0]; var t = i - FirstTruck(s);
        h.Trucks[t] = default; b[i].Load = 0; b[i].Hp = b[i].Full * 0.3f; var kept = new int[w.Buildings.Count];
        for (var k = 0; k < kept.Length; k++) { kept[k] = w.Buildings[k].Has[(int)Good.Iron]; w.Buildings[k].Has[(int)Good.Iron] = 0; }
        s.StepRepairDepots(); Assert.Equal(-1, h.MendAt[t]);
        for (var k = 0; k < kept.Length; k++) w.Buildings[k].Has[(int)Good.Iron] = kept[k]; w.Ship.Has[(int)Good.Iron] += 50;
        s.StepRepairDepots(); Assert.Equal(repair.Number, h.MendAt[t]);
        foreach (var st in w.Buildings) st.Has[(int)Good.Iron] = 0; s.StepRepairDepots(); Assert.Equal(-1, h.MendAt[t]); // iron ran out while it waited: let go
    }

    /// <summary>Item 23: a supply depot kept full of ammunition (with rockets) still has its own room for factory goods, so a belt of iron into it doesn't stop.</summary>
    [Fact]
    public void A_supply_depot_full_of_ammunition_still_takes_factory_goods()
    {
        using var s = NewWar(); var w = War(s); w.Known.Add("rocketry"); var depot = Place(s, "depot", w.Ship.X - 80, w.Ship.Z - 80);
        foreach (var g in new[] { Good.Cartridges, Good.Shells, Good.Rockets }) depot.Has[(int)g] = (int)Call(s, "MostOf", depot, g)!;
        Assert.True(depot.Has[(int)Good.Rockets] > 0, "a third of the supply depot is for rockets after Rocketry");
        Assert.Equal(s.Data.Buildings[Kind(s, "depot")].GoodsRoom, (int)Call(s, "MostOf", depot, Good.Iron)!);
    }

    private static float Dist(in Body b, Structure s) => MathF.Sqrt((b.X - s.X) * (b.X - s.X) + (b.Z - s.Z) * (b.Z - s.Z));
}
