using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;
using Dirtside.Sim.Save;

namespace Dirtside.Sim.Tests;

/// <summary>v0.1.1 track supply (A2 with the owner's answers): ammunition on foot. Does-it-crash-or-break checks only; how it plays is the owner's.
/// Each was seen failing once on purpose (docs/reports/v011-supply.md).</summary>
public class V011CrateTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static object Field(object o, string name) => o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object?[] args) => o.GetType().GetMethod(name, Any, args.Select(a => a!.GetType()).ToArray())!.Invoke(o, args);
    private static int Kind(BattleSim s, string name) => s.Data.Buildings.ToList().FindIndex(k => k.Name == name);
    private static WarState War(BattleSim s) => (WarState)Field(s, "_w");
    private static Structure Place(BattleSim s, string kind, float x, float z) => (Structure)Call(s, "Place", Kind(s, kind), x, z, 0f, 1f)!;
    private static Body[] Bodies(BattleSim s) => (Body[])Field(s, "_b");
    private static Squad[] Squads(BattleSim s) => (Squad[])Field(s, "_squads");
    private static Haulage Haul(BattleSim s) => (Haulage)Field(s, "_haul");
    private static bool Ammo(Good g) => g is Good.Cartridges or Good.Shells or Good.Rockets;

    /// <summary>A small quiet war: no bugs, no start works.</summary>
    private static BattleSim NewWar(int squads = 1, int threads = 0) { var s = BattleSim.NewWar(5, new WarSetup(Half: 600, Apart: 600, Squads: squads, Bugs: 0, Works: false), null, threads); s.Step(); return s; }

    /// <summary>The first rifle squad.</summary>
    private static Squad Rifles(BattleSim s) => Squads(s).First(q => q.Trade == Trade.Soldiers && q.Able > 2);

    /// <summary>Steps until it holds, or the ticks run out.</summary>
    private static bool Until(BattleSim s, Func<bool> done, int ticks) { for (var i = 0; i < ticks; i++) { if (done()) return true; s.Step(); } return done(); }

    /// <summary>A runner's trip of the squad: ammo crate near it (empty), a supply depot full of ammunition a little way off.</summary>
    private static (Squad Q, Structure Crate, Structure Depot) RunnerSetup(BattleSim s)
    {
        var q = Rifles(s); for (var i = 0; i < 10; i++) s.Step(); var crate = Place(s, "crate", q.X + 8, q.Z + 6); var depot = Place(s, "depot", q.X + 70, q.Z - 50);
        foreach (var g in new[] { Good.Cartridges, Good.Shells }) depot.Has[(int)g] = (int)Call(s, "MostOf", depot, g)!; War(s).Ship.Has[(int)Good.Cartridges] = 0; War(s).Ship.Has[(int)Good.Shells] = 0; return (q, crate, depot);
    }

    [Fact]
    public void Works_to_a_supply_depot_by_workers_never_by_truck()
    {
        using var s = NewWar(); var w = War(s); var h = Haul(s); var recipe = Array.FindIndex(s.Data.Recipes, r => r.Makes == Good.Cartridges && r.Raises is null);
        var works = Place(s, "ammo_works", w.Ship.X - 60, w.Ship.Z + 40); works.Recipe = recipe; works.Has[(int)Good.Cartridges] = 30; var depot = Place(s, "depot", w.Ship.X + 50, w.Ship.Z + 70);
        var carried = Until(s, () =>
        {
            for (var t = 0; t < h.Trucks.Length; t++) Assert.False(h.Trucks[t].Stage != 0 && Ammo(h.Trucks[t].Good), "a truck carries ammunition");
            return depot.Has[(int)Good.Cartridges] + w.Ship.Has[(int)Good.Cartridges] > 150 || depot.Has[(int)Good.Cartridges] > 0;
        }, 20 * 120);
        Assert.True(carried, $"no rounds reached a supply depot ({works.Has[(int)Good.Cartridges]} left at the works, {depot.Coming[(int)Good.Cartridges]} coming, '{works.Why}')");
        Assert.True(depot.Has[(int)Good.Cartridges] > 0, "the emptiest supply depot was not chosen over the ship");
    }

    [Fact]
    public void A_runner_fills_a_crate_from_a_supply_depot_and_the_squad_draws_from_it()
    {
        using var s = NewWar(); var (q, crate, depot) = RunnerSetup(s);
        Assert.True(Until(s, () => crate.Has[(int)Good.Cartridges] > 0, 20 * 120), $"the crate never got rounds (runner {q.Fetcher}, run stage {Haul(s).Runs[q.I].Stage})");
        Assert.True(crate.Has[(int)Good.Shells] > 0, "the runner carried no shells: a crate holds every kind");
        var b = Bodies(s); for (var i = q.First; i < q.First + q.Count; i++) { b[i].Mags = 0; b[i].Rounds = 0; } var was = crate.Has[(int)Good.Cartridges];
        Assert.True(Until(s, () => crate.Has[(int)Good.Cartridges] < was, 20 * 60), "the squad short of rounds never drew from its crate");
    }

    [Fact]
    public void A_runner_killed_and_his_squad_killed_frees_every_promise()
    {
        using var s = NewWar(); var (q, crate, depot) = RunnerSetup(s); var h = Haul(s); var b = Bodies(s); var w = War(s);
        Assert.True(Until(s, () => h.Runs[q.I].Stage == 2, 20 * 120), "the runner never picked up his load"); var man = h.Runs[q.I].Man; var spent = w.Out[1, (int)Good.Cartridges];
        b[man].Act = Act.Dead; b[man].Hp = 0; for (var i = 0; i < 5; i++) s.Step();
        Assert.False(h.Runs[q.I].Stage != 0 && h.Runs[q.I].Man == man, "the dead runner's trip goes on"); Assert.True(w.Out[1, (int)Good.Cartridges] > spent, "a dead runner's load was not counted spent");
        Assert.False(b[man].Load != 0, "the dead runner still holds his load");
        for (var i = q.First; i < q.First + q.Count; i++) { b[i].Act = Act.Dead; b[i].Hp = 0; } for (var i = 0; i < 100; i++) s.Step();
        foreach (var g in new[] { Good.Cartridges, Good.Shells, Good.Rockets }) { Assert.Equal(0, crate.Coming[(int)g]); Assert.Equal(0, depot.Going[(int)g]); }
        Assert.Equal(0, h.Runs[q.I].Stage);
    }

    [Fact]
    public void A_crate_marked_or_destroyed_while_a_runner_walks_gets_nothing_more()
    {
        using var s = NewWar(); var (q, crate, depot) = RunnerSetup(s); var h = Haul(s);
        Assert.True(Until(s, () => h.Runs[q.I].Stage != 0, 20 * 30), "no runner went"); crate.Doomed = true; for (var i = 0; i < 5; i++) s.Step();
        Assert.Equal(0, h.Runs[q.I].Stage); Assert.Equal(0, depot.Going[(int)Good.Cartridges]); Assert.Equal(0, crate.Coming[(int)Good.Cartridges]);
        for (var i = 0; i < 60; i++) { s.Step(); Assert.True(h.Runs[q.I].Stage == 0 || h.Runs[q.I].To != crate.Number, "a runner went to a crate marked for Deconstruct"); }
        var other = Place(s, "crate", q.X - 8, q.Z - 6); crate.Doomed = false; Call(s, "Wreck", crate, false);
        Assert.True(Until(s, () => h.Runs[q.I].Stage != 0, 20 * 30), "no runner went to the second crate"); Call(s, "Wreck", other, false); for (var i = 0; i < 200; i++) s.Step();
        Assert.Equal(0, h.Runs[q.I].Stage); Assert.Equal(0, depot.Going[(int)Good.Cartridges]);
    }

    [Fact]
    public void No_runner_goes_while_his_squad_is_in_melee()
    {
        using var s = NewWar(); var (q, crate, _) = RunnerSetup(s); var h = Haul(s);
        q.Inside = 3; Call(s, "PlanRuns"); Assert.Equal(0, h.Runs[q.I].Stage);
        q.Inside = 0; Call(s, "PlanRuns"); Assert.Equal(1, h.Runs[q.I].Stage); Assert.Equal(crate.Number, h.Runs[q.I].To);
    }

    [Fact]
    public void A_gun_crew_stacks_shells_up_to_the_cap_and_the_gun_fires_from_the_stack()
    {
        using var s = BattleSim.NewWar(13, new WarSetup(Half: 600, Apart: 600, Squads: 1, Bugs: 0, Works: false), BattleNumbers.Own(0, 0).Make(new Dictionary<string, float> { ["war.start.howitzers"] = 1, ["war.start.mortars"] = 0 }));
        s.Step(); var w = War(s); var pit = Place(s, "howitzer_pit", w.Ship.X + 120, w.Ship.Z - 120); var depot = Place(s, "depot", pit.X + 30, pit.Z + 10); depot.Has[(int)Good.Shells] = 60; w.Ship.Has[(int)Good.Shells] = 0;
        Assert.True(pit.Tube >= 0, "the pit got no gun"); var cap = s.Data.Supply.GunStack; var most = 0; var loaded = false; var tube = ((Array)Field(s, "_tubes")).GetValue(pit.Tube)!;
        var after = -1; // once full, a minute more: no trip goes over the cap
        for (var i = 0; i < 20 * 400 && (after < 0 || i < after); i++) { s.Step(); most = Math.Max(most, pit.Has[(int)Good.Shells]); Assert.True(pit.Has[(int)Good.Shells] <= cap, $"{pit.Has[(int)Good.Shells]} shells stacked by one gun"); loaded |= (int)Field(tube, "Rounds") > 0; if (after < 0 && most >= cap && loaded) after = i + 20 * 60; }
        Assert.True(loaded, "the gun took no shell from its stack"); Assert.Equal(cap, most);
    }

    [Fact]
    public void Saved_and_loaded_mid_carry()
    {
        using var s = NewWar(); var (q, _, _) = RunnerSetup(s); var h = Haul(s); var w = War(s); var recipe = Array.FindIndex(s.Data.Recipes, r => r.Makes == Good.Cartridges && r.Raises is null);
        var works = Place(s, "ammo_works", w.Ship.X - 60, w.Ship.Z + 40); works.Recipe = recipe; works.Has[(int)Good.Cartridges] = 4;
        Assert.True(Until(s, () => h.Runs[q.I].Stage == 2 && h.Hands.Any(c => c.Stage != 0), 20 * 120), "nothing was being carried");
        var folder = Path.Combine(Path.GetTempPath(), "dirtside-v011-crate-" + Environment.ProcessId); Directory.CreateDirectory(folder); var file = Path.Combine(folder, "carry.war");
        try
        {
            WarSave.Take(s, new SaveInfo("test", "own", new DateTime(2026, 12, 6), 1, "", "test")).Write(file); using var l = WarSave.Load(file); var lh = Haul(l);
            Assert.Equal(2, lh.Runs[q.I].Stage); Assert.Contains(lh.Hands, c => c.Stage != 0); for (var i = 0; i < 400; i++) l.Step();
        }
        finally { Directory.Delete(folder, true); }
    }

    /// <summary>30 squads drawing from their crates, runners filling them from supply depots beside them: the carrying's own work each tick (StepCarries, the planning
    /// once a second, Draw and the squads' words) allocates nothing. Only that is measured: stepping the rest of the war asks way maps, which is not this track's.</summary>
    [Fact]
    public void Thirty_squads_drawing_allocate_nothing()
    {
        using var s = NewWar(30, threads: 1); var b = Bodies(s); var squads = Squads(s).Where(q => q.Trade == Trade.Soldiers && q.Able > 2).ToArray(); Assert.True(squads.Length >= 30, $"{squads.Length} squads");
        for (var i = 0; i < 10; i++) s.Step();
        foreach (var q in squads)
        {
            var c = Place(s, "crate", q.X + 6, q.Z + 6); c.Has[(int)Good.Cartridges] = 2; var d = Place(s, "depot", q.X - 30, q.Z + 20); d.Has[(int)Good.Cartridges] = 50; d.Has[(int)Good.Shells] = 50;
            for (var i = q.First; i < q.First + q.Count; i++) { b[i].Mags = 0; b[i].Rounds = 3; }
        }
        for (var i = 0; i < 400; i++) s.Step(); // the first plannings: the runners' records are sized
        Action Of(string name) => s.GetType().GetMethod(name, Any, Type.EmptyTypes)!.CreateDelegate<Action>(s);
        var step = Of("StepCarries"); var plan = Of("PlanCarries"); var draw = s.GetType().GetMethod("Draw", Any)!.CreateDelegate<Func<float, float, float, Good, Structure?>>(s);
        long made = 0; var runs = 0;
        for (var t = 0; t < 2000; t++)
        {
            s.Step(); if (t % 200 == 0) foreach (var q in squads) for (var i = q.First; i < q.First + q.Count; i++) b[i].Mags = 0; // they keep drawing
            var before = GC.GetAllocatedBytesForCurrentThread(); step(); if (t % 20 == 7) plan(); foreach (var q in squads) { draw(q.X, q.Z, 250, Good.Cartridges); s.WhyShort(q.I, out _); s.RoundsNear(q.X, q.Z, 60); } made += GC.GetAllocatedBytesForCurrentThread() - before;
            foreach (var r in Haul(s).Runs) if (r.Stage != 0) runs++;
        }
        Assert.True(runs > 0, "no runner filled a crate"); Assert.True(made == 0, $"2,000 ticks of 30 squads drawing allocated {made} bytes in the carrying's own work");
    }
}
