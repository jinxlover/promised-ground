using System.Reflection;
using Dirtside.Sim.Battle;
using Xunit.Abstractions;

namespace Dirtside.Sim.Tests;

/// <summary>v0.1.1b, track supply (tutorial-run notes 21, 27, 29, 34): does-it-break checks only, nothing about balance. Each was seen failing once (docs/reports/v011b-supply.md).</summary>
public class V011bSupplyTests(ITestOutputHelper log)
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static T Field<T>(object o, string name) => (T)o.GetType().GetField(name, Any)!.GetValue(o)!;

    private void Show(BattleSim s, WarState w, int second)
    {
        var kinds = s.BuildingKinds; var ls = new LineNow[64]; var n = s.CopyLines(ls); string N(int k) { var b = w.Buildings.FirstOrDefault(x => x.Number == k); return b is null ? "?" : kinds[b.Kind].Name; }
        log.WriteLine($"-- {second} s: " + string.Join("; ", w.Buildings.Where(b => b.Side == Side.Humans && b.Stands && kinds[b.Kind].Name != "trench_line").Select(b => $"{kinds[b.Kind].Name}[{string.Join(",", Enumerable.Range(1, WarState.Goods - 1).Where(g => b.Has[g] > 0).Select(g => $"{(Good)g}={b.Has[g]}"))}] '{b.Why}'")));
        for (var k = 0; k < n; k++) log.WriteLine($"   {N(ls[k].From)} -> {N(ls[k].To)}: {ls[k].State} {ls[k].Trucks} '{ls[k].Why}'{(ls[k].Men ? " on foot" : "")}");
    }

    /// <summary>The starter kit on its own makes ammunition and it reaches the supply depot within the first game minutes. Then, with the kit landing empty, the ammunition works
    /// makes from the shared stock (v0.1.4, note 9: nothing is carried to it; bulk goods may lie in a supply depot now). Broken once: the old hauling rules.</summary>
    [Fact]
    public void TheStarterKitFillsItsSupplyDepotWithAmmunition()
    {
        using (var s = BattleSim.NewWar(5, WarSetup.Standard with { Squads = 0, Bugs = 0 }, BattleNumbers.Own(0, 0).Make(new Dictionary<string, float>())))
        {
            var w = Field<WarState>(s, "_w"); var kinds = s.BuildingKinds; var depot = w.Buildings.First(b => kinds[b.Kind].Name == "depot" && b.Side == Side.Humans); var works = w.Buildings.First(b => kinds[b.Kind].Name == "ammo_works" && b.Side == Side.Humans);
            var ammoAt = -1;
            for (var t = 0; t < 20 * 60 * 3 && ammoAt < 0; t++)
            {
                s.Step(); if (t % 20 != 0) continue;
                if (depot.Has[(int)Good.Cartridges] + depot.Has[(int)Good.Shells] > 0) ammoAt = t / 20; if (t % (20 * 60) == 0) Show(s, w, t / 20);
            }
            log.WriteLine($"ammunition reached the supply depot at {ammoAt} s; the works: '{works.Why}'");
            Assert.True(ammoAt >= 0, $"no ammunition reached the supply depot in 3 minutes; the works says '{works.Why}', iron {works.Has[(int)Good.Iron]}, coal {works.Has[(int)Good.Coal]}");
        }
        using (var s = BattleSim.NewWar(5, WarSetup.Standard with { Squads = 0, Bugs = 0 }, BattleNumbers.Own(0, 0).Make(new Dictionary<string, float> { ["war.starterKit.worksIron"] = 0, ["war.starterKit.worksCoal"] = 0, ["war.starterKit.furnaceCoal"] = 0 })))
        {
            var w = Field<WarState>(s, "_w"); var kinds = s.BuildingKinds; var depot = w.Buildings.First(b => kinds[b.Kind].Name == "depot" && b.Side == Side.Humans); var works = w.Buildings.First(b => kinds[b.Kind].Name == "ammo_works" && b.Side == Side.Humans);
            Assert.Equal(0, works.Has[(int)Good.Iron]); var fed = -1; var used = w.Out[1, (int)Good.Iron];
            for (var t = 0; t < 20 * 60 * 3 && fed < 0; t++)
            {
                s.Step(); if (t % 20 != 0) continue;
                if (w.Out[1, (int)Good.Iron] > used && works.Work > 0) fed = t / 20; if (t % (20 * 60) == 0) Show(s, w, t / 20);
            }
            log.WriteLine($"the ammunition works set to work from the stock at {fed} s");
            Assert.True(fed >= 0, $"the ammunition works never made from the shared stock in 3 minutes; it says '{works.Why}'"); Assert.DoesNotContain(Field<Haulage>(s, "_haul").Hands, c => c.Stage != 0 && c.To == works.Number);
        }
    }
    private static object? Call(object o, string name, params object?[] args) => o.GetType().GetMethod(name, Any)!.Invoke(o, args);
    private static Structure Place(BattleSim s, string kind, float x, float z) { var k = s.Data.Buildings.ToList().FindIndex(b => b.Name == kind); return (Structure)Call(s, "Place", k, x, z, 0f, 1f)!; }

    /// <summary>The tutorial run's base, laid out by hand: coal set down far out, a supply depot between it and the ship, a hand furnace with iron made. v0.1.4 (note 9):
    /// the furnace's iron goes into the shared stock at once, and the coal is carried on foot to the nearest store (the depot). Broken once: the old hauling rules.</summary>
    [Fact]
    public void FurnaceIronJoinsTheStockAndCoalGoesToTheNearestStore()
    {
        using var s = BattleSim.NewWar(5, new WarSetup(Half: 800, Apart: 800, Squads: 0, Bugs: 0, Works: false), BattleNumbers.Own(0, 0).Make(new Dictionary<string, float>()));
        var w = Field<WarState>(s, "_w"); var ship = w.Ship; for (var t = 0; t < 20; t++) s.Step();
        var o = ship.X > 0 ? -1 : 1; Call(s, "SetDown", ship.X + o * 260, ship.Z, Good.Coal, 150); var depot = Place(s, "depot", ship.X + o * 150, ship.Z); // towards the middle of the map
        var furnace = Place(s, "hand_furnace", ship.X - 100, ship.Z + 80); furnace.Has[(int)Good.Iron] = 60; var iron = (int)Call(s, "Stored", Side.Humans, Good.Iron)!; var coal = 0;
        for (var t = 0; t < 20 * 300 && coal == 0; t++) { s.Step(); coal = depot.Has[(int)Good.Coal]; if (t % (20 * 30) == 0) Show(s, w, t / 20); }
        Assert.Equal(0, furnace.Has[(int)Good.Iron]); Assert.True((int)Call(s, "Stored", Side.Humans, Good.Iron)! >= iron + 60, "the furnace's iron never joined the stock");
        Assert.True(coal > 0, "no coal reached the supply depot");
    }
}
