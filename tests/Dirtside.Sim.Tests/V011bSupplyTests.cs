using System.Reflection;
using Dirtside.Sim.Battle;
using Xunit.Abstractions;

namespace Dirtside.Sim.Tests;

/// <summary>v0.1.1b, track supply (tutorial-run notes 21, 27, 29, 34): does-it-break checks only, nothing about balance. Each was seen failing once (docs/reports/v011b-supply.md).</summary>
public class V011bSupplyTests(ITestOutputHelper log)
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static T Field<T>(object o, string name) => (T)o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static readonly Good[] Bulk = [Good.Iron, Good.Copper, Good.Coal, Good.Food, Good.IronOre, Good.Steel];

    private void Show(BattleSim s, WarState w, int second)
    {
        var kinds = s.BuildingKinds; var ls = new LineNow[64]; var n = s.CopyLines(ls); string N(int k) { var b = w.Buildings.FirstOrDefault(x => x.Number == k); return b is null ? "?" : kinds[b.Kind].Name; }
        log.WriteLine($"-- {second} s: " + string.Join("; ", w.Buildings.Where(b => b.Side == Side.Humans && b.Stands && kinds[b.Kind].Name != "trench_line").Select(b => $"{kinds[b.Kind].Name}[{string.Join(",", Enumerable.Range(1, WarState.Goods - 1).Where(g => b.Has[g] > 0).Select(g => $"{(Good)g}={b.Has[g]}"))}] '{b.Why}'")));
        for (var k = 0; k < n; k++) log.WriteLine($"   {N(ls[k].From)} -> {N(ls[k].To)}: {ls[k].State} {ls[k].Trucks} '{ls[k].Why}'{(ls[k].Men ? " on foot" : "")}");
        var haul = Field<object>(s, "_haul"); var hands = (Array)haul.GetType().GetField("Hands")!.GetValue(haul)!; var b = Field<Body[]>(s, "_b"); var first = (int)typeof(BattleSim).GetProperty("FirstWorker", Any)!.GetValue(s)!; var task = (Array)typeof(BattleSim).GetField("_task", Any)!.GetValue(s)!;
        for (var u = 0; u < hands.Length; u++) { var c = hands.GetValue(u)!; var st = (byte)c.GetType().GetField("Stage")!.GetValue(c)!; if (st == 0) continue; var x = b[first + u]; var tk = task.GetValue(first + u)!; log.WriteLine($"   hand {u}: stage {st} at {x.X:0},{x.Z:0} act {x.Act} load {x.Load} duty {tk.GetType().GetField("Duty")!.GetValue(tk)} to {tk.GetType().GetField("X")!.GetValue(tk):0},{tk.GetType().GetField("Z")!.GetValue(tk):0} way {tk.GetType().GetField("Way")!.GetValue(tk)}"); }
    }

    /// <summary>The starter kit on its own makes ammunition and it reaches the supply depot within the first game minutes; trucks never carry coal, ore or food into the supply depot
    /// (the tutorial run: two of three trucks hauled coal into it until it was full, and the furnace's iron never reached the ammunition works).
    /// Then, with the kit landing empty, the hand furnace's iron reaches the ammunition works by truck. Broken once: the old hauling rules (iron went to the ship, coal to the depot).</summary>
    [Fact]
    public void TheStarterKitFillsItsSupplyDepotWithAmmunition()
    {
        using (var s = BattleSim.NewWar(5, WarSetup.Standard with { Squads = 0, Bugs = 0 }, BattleNumbers.Own(0, 0).Make(new Dictionary<string, float>())))
        {
            var w = Field<WarState>(s, "_w"); var kinds = s.BuildingKinds; var depot = w.Buildings.First(b => kinds[b.Kind].Name == "depot" && b.Side == Side.Humans); var works = w.Buildings.First(b => kinds[b.Kind].Name == "ammo_works" && b.Side == Side.Humans);
            var ammoAt = -1; var oreSeen = 0;
            for (var t = 0; t < 20 * 60 * 3 && ammoAt < 0; t++)
            {
                s.Step(); if (t % 20 != 0) continue; foreach (var g in Bulk) oreSeen = Math.Max(oreSeen, depot.Has[(int)g] + depot.Coming[(int)g]);
                if (depot.Has[(int)Good.Rounds] + depot.Has[(int)Good.Shells] > 0) ammoAt = t / 20; if (t % (20 * 60) == 0) Show(s, w, t / 20);
            }
            log.WriteLine($"ammunition reached the supply depot at {ammoAt} s; the works: '{works.Why}'");
            Assert.True(ammoAt >= 0, $"no ammunition reached the supply depot in 3 minutes; the works says '{works.Why}', iron {works.Has[(int)Good.Iron]}, coal {works.Has[(int)Good.Coal]}");
            Assert.True(oreSeen == 0, $"trucks carried ore or goods into the supply depot: {oreSeen}");
        }
        using (var s = BattleSim.NewWar(5, WarSetup.Standard with { Squads = 0, Bugs = 0 }, BattleNumbers.Own(0, 0).Make(new Dictionary<string, float> { ["war.starterKit.worksIron"] = 0, ["war.starterKit.worksCoal"] = 0, ["war.starterKit.furnaceCoal"] = 0 })))
        {
            var w = Field<WarState>(s, "_w"); var kinds = s.BuildingKinds; var depot = w.Buildings.First(b => kinds[b.Kind].Name == "depot" && b.Side == Side.Humans); var works = w.Buildings.First(b => kinds[b.Kind].Name == "ammo_works" && b.Side == Side.Humans);
            Assert.Equal(0, works.Has[(int)Good.Iron]); var fed = -1; var oreSeen = 0;
            for (var t = 0; t < 20 * 60 * 12 && fed < 0; t++)
            {
                s.Step(); if (t % 20 != 0) continue; foreach (var g in Bulk) oreSeen = Math.Max(oreSeen, depot.Has[(int)g] + depot.Coming[(int)g]);
                if (works.Has[(int)Good.Iron] + works.Coming[(int)Good.Iron] > 0) fed = t / 20; if (t % (20 * 120) == 0) Show(s, w, t / 20);
            }
            log.WriteLine($"iron set off for the ammunition works at {fed} s");
            Assert.True(fed >= 0, $"no iron set off for the ammunition works in 12 minutes; it says '{works.Why}'"); Assert.True(oreSeen == 0, $"trucks carried ore or goods into the supply depot: {oreSeen}");
        }
    }
    private static object? Call(object o, string name, params object?[] args) => o.GetType().GetMethod(name, Any)!.Invoke(o, args);
    private static Structure Place(BattleSim s, string kind, float x, float z) { var k = s.Data.Buildings.ToList().FindIndex(b => b.Name == kind); return (Structure)Call(s, "Place", k, x, z, 0f, 1f)!; }

    /// <summary>The tutorial run's base, laid out by hand: a coal mine with a load ready, a supply depot between it and the ship, a hand furnace with iron made and an ammunition
    /// works beside it. The furnace's iron goes to the works (not home to the ship), and no coal goes into the supply depot. Broken once: the old hauling rules.</summary>
    [Fact]
    public void FurnaceIronGoesToTheWorksAndCoalNeverIntoTheSupplyDepot()
    {
        using var s = BattleSim.NewWar(5, new WarSetup(Half: 800, Apart: 800, Squads: 0, Bugs: 0, Works: false), BattleNumbers.Own(0, 0).Make(new Dictionary<string, float>()));
        var w = Field<WarState>(s, "_w"); var ship = w.Ship; for (var t = 0; t < 20; t++) s.Step();
        var mine = Place(s, "mine", ship.X + 300, ship.Z); mine.Has[(int)Good.Coal] = 150; var depot = Place(s, "depot", ship.X + 150, ship.Z);
        var furnace = Place(s, "hand_furnace", ship.X - 100, ship.Z + 80); furnace.Has[(int)Good.Iron] = 60; furnace.Has[(int)Good.Coal] = 50; var works = Place(s, "ammo_works", ship.X - 100, ship.Z + 110); works.Has[(int)Good.Coal] = 100; // coal enough: the mine's load goes home
        var oreSeen = 0; var fed = -1; var homeward = 0;
        for (var t = 0; t < 20 * 120; t++)
        {
            s.Step(); if (t % 20 != 0) continue; foreach (var g in Bulk) oreSeen = Math.Max(oreSeen, depot.Has[(int)g] + depot.Coming[(int)g]);
            if (fed < 0 && works.Has[(int)Good.Iron] + works.Coming[(int)Good.Iron] > 0) fed = t / 20; if (fed < 0) homeward = Math.Max(homeward, ship.Coming[(int)Good.Iron]); if (t % (20 * 30) == 0) Show(s, w, t / 20);
        }
        log.WriteLine($"iron set off for the works at {fed} s; the ship has {ship.Has[(int)Good.Iron]} iron");
        Assert.True(oreSeen == 0, $"trucks carried coal into the supply depot: {oreSeen}"); Assert.True(fed >= 0, $"the furnace's iron never set off for the ammunition works; it says '{works.Why}'");
        Assert.True(homeward == 0, $"the furnace's iron went home to the ship ({homeward}) while the ammunition works waited for iron");
    }
}
