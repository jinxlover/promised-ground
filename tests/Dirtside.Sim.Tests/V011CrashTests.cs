using System.Numerics;
using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;
using Dirtside.Sim.Save;
using Xunit.Abstractions;

namespace Dirtside.Sim.Tests;

/// <summary>v0.1.1, final pass: one crash check (the owner: only test for things that crash or break the program). A small war with v0.1.1's new rules in it, each once:
/// the starter kit standing and smelting; minor colonies standing and a Listening Post hearing one; Builder bugs in the nests; a runner filling an ammo crate; a gun crew
/// stacking shells by its gun; steel made at a coal-fired advanced furnace; a Construction Vehicle paid in steel and building a hospital; one man ordered alone; a Sower
/// whose crew all die becoming a wreck; the 2-hour attack timer, forced early, turning the Hive. Then the war saved, loaded and stepped. Nothing here is about balance.
/// The window side (selection clicks, Home, T, no rows of copies) is Dirtside.Tests.V011CrashTests.</summary>
public class V011CrashTests(ITestOutputHelper log)
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static T F<T>(object o, string name) => (T)o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object?[] args) => o.GetType().GetMethod(name, Any)!.Invoke(o, args);
    private static int Kind(BattleSim s, string name) { var k = s.Data.Buildings.ToList().FindIndex(b => b.Name == name); if (k < 0) throw new InvalidOperationException(name); return k; }
    private static Structure Place(BattleSim s, string kind, float x, float z, float built = 1) => (Structure)Call(s, "Place", Kind(s, kind), x, z, 0f, built)!;

    private static bool Alone(BattleSim s, int body)
    {
        var a = (Array)typeof(BattleSim).GetField("_alone", Any)!.GetValue(s)!; var slot = body & 0xFFFF; if (slot >= a.Length) return false; var one = a.GetValue(slot)!;
        return (byte)one.GetType().GetField("Go")!.GetValue(one)! != 0 && (int)one.GetType().GetField("Id")!.GetValue(one)! == body;
    }

    [Fact]
    public void AWarWithEveryV011ThingRunsAndSavesAndLoads()
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        using var s = BattleSim.NewWar(5, new WarSetup(Half: 1200, Apart: 1600, Squads: 2, Bugs: 300) { Colonies = 2 }, BattleNumbers.Own(0, 0).Make(new Dictionary<string, float>
        {
            ["hive.hive.opening.patience"] = 1.5f, // the 2-hour attack timer, forced to a minute and a half
            ["war.start.howitzers"] = 1, ["war.start.mortars"] = 0, ["war.start.engineers"] = 0, ["war.start.workers"] = 12, ["war.makes.plough.seconds"] = 1, ["war.steady.landed"] = 0,
            ["war.start.iron"] = 4000, ["works.works.enough.iron"] = 100000, ["works.works.enough.steel"] = 100000, ["war.start.copper"] = 400, ["war.start.food"] = 400, ["war.start.coal"] = 400, ["works.power.smallPole.supply"] = 400,
            ["hive.hive.listen.hear"] = 700, ["hive.hive.listen.every"] = 1,
        }));
        for (var t = 0; t < 40; t++) s.Step();
        var w = F<WarState>(s, "_w"); var b = F<Body[]>(s, "_b"); var ship = w.Ship; var m = s.HiveMindNow; var squads = F<Squad[]>(s, "_squads");

        // The starter kit (item 14): a farm, a hand furnace, a supply depot, an ammunition works, and mines on coal and on iron, all finished near the ship.
        foreach (var name in (string[])["farm", "hand_furnace", "depot", "ammo_works"]) Assert.Contains(w.Buildings, x => s.BuildingKinds[x.Kind].Name == name && x.Built >= 1 && !x.Ruin && Vector2.Distance(new(x.X, x.Z), new(ship.X, ship.Z)) < 260);
        foreach (var good in (Good[])[Good.Coal, Good.Iron]) Assert.Contains(w.Buildings, x => s.BuildingKinds[x.Kind].Name == "mine" && x.Built >= 1 && x.Patch >= 0 && w.Planet.Patches[x.Patch].Good == good);
        var ironAtStart = w.In[(int)Side.Humans, (int)Good.Iron];

        // Minor colonies (A6.2) and Builder bugs (A6.7).
        Assert.True(m.ColoniesLanded >= 1 && m.Places.Count >= 2, $"{m.ColoniesLanded} colonies landed"); Assert.Contains(b, x => x.Side == Side.Bugs && x.Role == Role.Mason && x.Alive);
        var colony = m.Places[1]; var post = Place(s, "listening_post", colony.X + 500, colony.Z);

        // Supply (A2): an empty ammo crate beside a rifle squad, a supply depot full of ammunition a little way off; a howitzer pit with a supply depot beside it.
        var q = squads.First(x => x is not null && x.Trade == Trade.Soldiers && x.Able > 2); var crate = Place(s, "crate", q.X + 8, q.Z + 6); var depot = Place(s, "depot", q.X + 70, q.Z - 50);
        depot.Has[(int)Good.Cartridges] = 200; depot.Has[(int)Good.Shells] = 60;
        var pit = Place(s, "howitzer_pit", ship.X + 120, ship.Z - 120); var shells = Place(s, "depot", pit.X + 30, pit.Z + 10); shells.Has[(int)Good.Shells] = 60;

        // Steel (A5.1; v0.1.2 coal-fired, crewed by labourers): an advanced furnace with iron and coal.
        var furnace = Place(s, "advanced_furnace", ship.X - 170, ship.Z + 170); furnace.Has[(int)Good.Iron] = 60; furnace.Has[(int)Good.Coal] = 12;

        // The Construction Vehicle (A5.2, A5.3): researched, paid in steel, made at the ship.
        foreach (var r in (string[])["steelmaking", "ploughs"]) w.Known.Add(r); ship.Has[(int)Good.Steel] = 30;
        s.Give(new Order(OrderKind.Make, ship.Number, What: s.Makes.First(x => x.Name == "plough").Number));

        // A Sower raised at a gun works (item 3 needs one to lose its crew).
        var gun = Place(s, "gun_works", ship.X - 70, ship.Z - 80); gun.Recipe = s.Recipes.First(r => r.Shown == "Sower").Number; Call(s, "RaiseArmed", gun);

        // One man of a rifle squad ordered alone (A3.1): he takes it, his squad doesn't, he stays in his squad.
        var man = s.Bodies.ToArray().First(x => x.Act != Act.Dead && s.GroupOf(x.Id) == q.I && x.Side == Side.Humans).Id; s.Give(new Order(OrderKind.Move, q.I, q.X - 25, q.Z + 10, Man: man));
        for (var t = 0; t < 40; t++) s.Step(); Assert.True(Alone(s, man), "the man was not ordered alone"); Assert.Equal(q.I, s.GroupOf(man));

        var first = (int)typeof(BattleSim).GetProperty("FirstTruck", Any)!.GetValue(s)!; var sower = Array.FindIndex(w.Rides, r => r.Armed && r.Lift != BattleSim.Lift.None);
        Assert.True(sower >= 0, $"no Sower was raised: {gun.Why}"); var crew = squads[w.Rides[sower].Squad]; var sowerBody = first + sower; var sowerId = b[sowerBody].Id;
        for (var i = crew.First; i < crew.First + crew.Count; i++) { b[i].Act = Act.Dead; b[i].Hp = 0; }

        Structure? site = null; bool heard = false, cvMade = false, steel = false, stacked = false; var groups = new GroupInfo[512]; var dots = new HeardDot[512];
        for (var t = 0; t < 20 * 150; t++)
        {
            s.Step();
            if (!cvMade) { var n = s.CopyGroups(groups); for (var k = 0; k < n; k++) cvMade |= groups[k].Kind == GroupKind.Plough && groups[k].Side == Side.Humans && groups[k].Able > 0; if (cvMade) site = Place(s, "hospital", ship.X - 60, ship.Z + 60, 0); }
            if (!heard && t % 20 == 0) { var n = s.CopyHeard(dots); for (var k = 0; k < n; k++) heard |= dots[k].Kind == 1; }
            steel |= w.In[(int)Side.Humans, (int)Good.Steel] > 0; stacked |= pit.Has[(int)Good.Shells] > 0; // v0.1.5: the gun fires its stack away, so "ever stacked"
            if (heard && steel && site is { Built: > 0 } && crate.Has[(int)Good.Cartridges] > 0 && stacked && w.WokenAt >= 0 && !(b[sowerBody].Id == sowerId && b[sowerBody].Alive) && !(w.Rides[sower].Armed && w.Rides[sower].Lift != BattleSim.Lift.None)) break;
        }
        log.WriteLine($"stepped to tick {s.Tick} in {watch.Elapsed.TotalSeconds:F1} s");
        // v0.1.5: the starter furnace's iron is no longer asked for here: since v0.1.4 it waits for a supply depot this war never builds (iron from the furnace: V011bSupplyTests).
        Assert.True(heard, "the Listening Post heard no colony"); Assert.True(steel, $"no steel was made: \"{furnace.Why}\"");
        Assert.True(cvMade, "no Construction Vehicle was made"); Assert.True(site is { Built: > 0 }, $"the Construction Vehicle built nothing: \"{site?.Why}\"");
        Assert.True(crate.Has[(int)Good.Cartridges] > 0, "no runner filled the ammo crate"); Assert.True(pit.Tube >= 0 && stacked, $"no shells were stacked by the gun (tube {pit.Tube}, \"{pit.Why}\", the depot beside it {shells.Has[(int)Good.Shells]}, tick {s.Tick})");
        Assert.True(pit.Has[(int)Good.Shells] <= s.Data.Supply.GunStack, $"{pit.Has[(int)Good.Shells]} shells by one gun");
        Assert.True(w.WokenAt >= 0 && m.Why == 3, $"the timer didn't turn the Hive (woken at {w.WokenAt}, why {m.Why})");
        Assert.False(b[sowerBody].Id == sowerId && b[sowerBody].Alive, "the Sower outlived its crew"); Assert.False(w.Rides[sower].Armed && w.Rides[sower].Lift != BattleSim.Lift.None, "the Sower still rides as one");

        // Saved, loaded and stepped.
        var folder = Path.Combine(Path.GetTempPath(), "dirtside-v011-crash-" + Environment.ProcessId); Directory.CreateDirectory(folder); var file = Path.Combine(folder, "v011.war");
        try { WarSave.Take(s, new SaveInfo("test", "own", new DateTime(2026, 12, 6), 1, "", "test")).Write(file); using var l = WarSave.Load(file); Assert.True(l.HiveMindNow.Places.Count >= 2); for (var t = 0; t < 200; t++) l.Step(); }
        finally { Directory.Delete(folder, true); }
        log.WriteLine($"done in {watch.Elapsed.TotalSeconds:F1} s");
    }
}
