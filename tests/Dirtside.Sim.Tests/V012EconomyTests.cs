using System.Reflection;
using Dirtside.Sim.Battle;
using Dirtside.Sim.Save;

namespace Dirtside.Sim.Tests;

/// <summary>v0.1.2 track economy (wave 1): population is a cap, labourers carry on foot, piles, works stand down at enough (v0.1.4: the ship takes drops, the stock is shared).
/// Does-it-crash-or-break checks only; how it plays is the owner's. Each was seen failing once on purpose (docs/reports/v012-economy.md).</summary>
public class V012EconomyTests : IDisposable
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static T Field<T>(object o, string name) => (T)o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object?[] args) => o.GetType().GetMethod(name, Any, args.Select(a => a!.GetType()).ToArray())!.Invoke(o, args);
    private static BattleData With(params (string, float)[] changed) => BattleNumbers.Own(0, 0).Make(changed.ToDictionary(c => c.Item1, c => c.Item2));
    private static WarState War(BattleSim s) => Field<WarState>(s, "_w");
    private static Body[] Bodies(BattleSim s) => Field<Body[]>(s, "_b");
    private static Haulage Haul(BattleSim s) => Field<Haulage>(s, "_haul");
    private static int Kind(BattleSim s, string name) => s.Data.Buildings.ToList().FindIndex(k => k.Name == name);
    private static Structure Place(BattleSim s, string kind, float x, float z, float built = 1) => (Structure)Call(s, "Place", Kind(s, kind), x, z, 0f, built)!;
    private static bool Until(BattleSim s, Func<bool> done, int ticks) { for (var i = 0; i < ticks; i++) { if (done()) return true; s.Step(); } return done(); }
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "dirtside economy tests", Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }

    /// <summary>A small quiet war with no starter kit: labourers, no squads, no Engineers.</summary>
    private static BattleSim Quiet(int fours = 5, params (string, float)[] more) { var s = BattleSim.NewWar(5, new WarSetup(Half: 600, Apart: 600, Squads: 0, Bugs: 0, Works: false), With([("war.start.engineers", 0), ("war.start.workers", fours), .. more])); s.Step(); return s; }


    /// <summary>A mine on the nearest field of a good with ore dug, a supply depot 70 m off, labourers free to carry.</summary>
    private static (Structure Mine, Structure Depot, Good Dug) MineAndDepot(BattleSim s)
    {
        var w = War(s); var field = w.Planet.Patches.Where(p => p.Left > 0).OrderBy(p => (p.X - w.Ship.X) * (p.X - w.Ship.X) + (p.Z - w.Ship.Z) * (p.Z - w.Ship.Z)).First();
        var mine = Place(s, "mine", field.X, field.Z); var dug = (Good)Call(s, "DugAt", mine)!; mine.Has[(int)dug] = 60; var depot = Place(s, "depot", field.X + 70, field.Z + 10); return (mine, depot, dug);
    }

    /// <summary>Check 1: a make past the population cap is refused ("Needs homes"); when men of ours die the room is there again. Broken once: WhyNot without the cap.</summary>
    [Fact]
    public void The_cap_refuses_a_make_and_frees_room_when_men_die()
    {
        using var s = Quiet(2, ("war.population.shipBeds", 14)); var squad = WarTests.Make(s, "squad");
        Assert.Equal(14, s.War.PopulationCap); Assert.True(s.War.Population >= 8, $"population {s.War.Population}");
        Assert.Equal(BattleSim.NeedsHomes, (string)Call(s, "WhyNot", squad)!);
        var b = Bodies(s); var died = 0; for (var i = 0; i < b.Length && s.War.Population + 11 > 14; i++) if (b[i].Side == Side.Humans && b[i].Role == Role.Hand && b[i].Act != Act.Dead) { b[i].Act = Act.Dead; b[i].Hp = 0; died++; }
        Assert.True(died > 0); Assert.Equal("", (string)Call(s, "WhyNot", squad)!);
    }

    /// <summary>Check 2: a war with the usual ten rifle squads starts under its cap: the starter kit lands with homes enough. Broken once: no extra homes (starterKit.room -1000).</summary>
    [Fact]
    public void A_war_starts_under_its_cap()
    {
        using var s = BattleSim.NewWar(5, new WarSetup(Half: 600, Apart: 600, Squads: 10, Bugs: 0), With()); s.Step();
        var w = s.War; Assert.True(w.PopulationCap > 30, $"no homes: cap {w.PopulationCap}"); Assert.True(w.Population <= w.PopulationCap, $"population {w.Population} over its cap {w.PopulationCap}");
        Assert.Contains(War(s).Buildings, x => x.Stands && s.Data.Buildings[x.Kind].Does == Purpose.Home);
        Assert.True(War(s).Buildings.Count(x => x.Stands && x.Side == Side.Humans && s.Data.Buildings[x.Kind].Does == Purpose.Depot) >= 2, "the starter kit has two supply depots");
    }

    /// <summary>Check 3 (v0.1.4, note 9: the ship takes drops now): ore goes from a mine to the nearest store on foot; a make taken back, a building taken down, a wreck cleared
    /// and a gun pit taken down give back into the shared stock, the rest as piles labourers bring in; nothing of the stock is lost on the way. Broken once: PayBack losing what found no room.</summary>
    [Fact]
    public void Ore_goes_to_the_nearest_store_on_foot_and_give_backs_reach_the_stock()
    {
        using var s = Quiet(5, ("war.makes.squad.seconds", 600), ("war.population.shipBeds", 80)); var w = War(s); var (mine, depot, dug) = MineAndDepot(s);
        Assert.True(Until(s, () => depot.Has[(int)dug] + w.Ship.Has[(int)dug] > 0, 20 * 120), $"no {dug} reached a store ({mine.Has[(int)dug]} at the mine, {depot.Coming[(int)dug]} coming)");
        var squad = WarTests.Make(s, "squad"); s.Give(new Order(OrderKind.Make, s.War.Ours, What: squad)); Until(s, () => w.Ship.Paid, 40); Assert.True(w.Ship.Paid, "the squad was never paid");
        var food = (int)Call(s, "Stored", Side.Humans, Good.Food)!; s.Give(new Order(OrderKind.Unmake, s.War.Ours, What: 0)); s.Step(); Assert.True((int)Call(s, "Stored", Side.Humans, Good.Food)! > food, "a make taken back gave nothing back");
        var hut = Place(s, "depot", w.Ship.X - 90, w.Ship.Z + 90); Call(s, "TakeDown", hut, 1f); s.Step();
        Assert.Contains(w.Buildings, x => !x.Ruin && s.Data.Buildings[x.Kind].Does == Purpose.Pile);
        var wreck = (int)Call(s, "AddWreck", w.Ship.X - 120f, w.Ship.Z - 40f, 0f, WreckKind.Truck, 12)!; Call(s, "ClearWreck", wreck); s.Step();
        var pit = Place(s, "howitzer_pit", w.Ship.X - 60, w.Ship.Z - 90); Call(s, "TakeDown", pit, 1f); s.Step();
        for (var t = 0; t < 20 * 20; t++) s.Step();
    }

    /// <summary>Check 4 (B1 2.5): a carrier killed with his load leaves a pile where he fell, and another labourer picks it up. Broken once: DropCarry losing the load.</summary>
    [Fact]
    public void A_carrier_killed_leaves_a_pile_another_picks_up()
    {
        using var s = Quiet(5); var w = War(s); var h = Haul(s); var b = Bodies(s); var (_, _, dug) = MineAndDepot(s); var first = (int)typeof(BattleSim).GetProperty("FirstWorker", Any)!.GetValue(s)!;
        var man = -1; Assert.True(Until(s, () => { for (var u = 0; u < h.Hands.Length; u++) if (h.Hands[u].Stage == 3 && h.Hands[u].Many > 0) { man = u; return true; } return false; }, 20 * 90), "nobody was carrying");
        ref var dead = ref b[first + man]; dead.Act = Act.Dead; dead.Hp = 0; s.Step();
        var pile = w.Buildings.FirstOrDefault(x => !x.Ruin && s.Data.Buildings[x.Kind].Does == Purpose.Pile && x.Has[(int)dug] > 0); Assert.NotNull(pile);
        Assert.True(Until(s, () => pile.Going[(int)dug] > 0 || pile.Ruin, 20 * 30), "nobody came for the pile");
    }

    /// <summary>Check 5 (3-hour run issue 6): a works whose good our side holds enough of stands down with "Enough ..." and lets its crew go. Broken once: Enough always false.</summary>
    [Fact]
    public void A_works_stands_down_at_enough_and_frees_its_crew()
    {
        using var s = Quiet(5, ("war.crews.freeAfter", 3)); var w = War(s); var works = Place(s, "ammo_works", w.Ship.X - 70, w.Ship.Z + 60); works.Recipe = Array.FindIndex(s.Data.Recipes, r => r.Makes == Good.Cartridges && r.Raises is null);
        works.Has[(int)Good.Iron] = 40; works.Has[(int)Good.Copper] = 40; Assert.True(Until(s, () => works.Crew > 0, 20 * 60), $"the works never got a crew ({works.Why})");
        w.Ship.Has[(int)Good.Cartridges] = s.Data.Works.Enough!.Cartridges + 50;
        Assert.True(Until(s, () => works.Enough && works.Crew == 0, 20 * 20), $"it never stood down and freed its crew (enough {works.Enough}, crew {works.Crew}, \"{works.Why}\")");
        Assert.StartsWith("Enough laser cartridges", works.Why);
    }

    /// <summary>Check 6: two hundred labourers carrying for 2,000 ticks: the economy's step and deeds allocate nothing (the ground they tread on is the land's, not measured here).
    /// Broken once: a new list in PlanCarries.</summary>
    [Fact]
    public void Two_hundred_labourers_carrying_allocate_nothing()
    {
        using var s = Quiet(50); var w = War(s);
        for (var k = 0; k < 12; k++) { var a = k * MathF.Tau / 12; var x = w.Ship.X - 26 + 50 * MathF.Cos(a); var z = w.Ship.Z - 34 + 50 * MathF.Sin(a); Place(s, "depot", x, z); var p = Place(s, "pile_iron", x + 14 * MathF.Cos(a), z + 14 * MathF.Sin(a)); p.Side = Side.Nobody; p.Has[(int)Good.Iron] = 400; } // short walks: the way maps (the land's, warmed as they are first asked) stay out of it
        for (var t = 0; t < 200; t++) s.Step(); var carrying = Haul(s).Hands.Count(c => c.Stage != 0); Assert.True(carrying >= 100, $"only {carrying} carrying");
        var before = Field<long>(s, "_economyBytes"); for (var t = 0; t < 2000; t++) s.Step(); var used = Field<long>(s, "_economyBytes") - before; Assert.True(Haul(s).Hands.Count(c => c.Stage != 0) > 0 || War(s).Buildings.Any(x => x.Stands && s.Data.Buildings[x.Kind].Does == Purpose.Depot && x.Has[(int)Good.Iron] > 0), "nothing was carried");
        Assert.True(used == 0, $"{used} bytes allocated in 2,000 ticks");
    }

    /// <summary>Check 7: a war saved and loaded with men in the middle of carrying (and a pile on the ground) goes on. Broken once: Hands not saved (Made).</summary>
    [Fact]
    public void Save_and_load_mid_carry()
    {
        using var s = Quiet(5); var h = Haul(s); var (_, _, dug) = MineAndDepot(s); SetDownPile(s, Good.Food);
        Assert.True(Until(s, () => h.Hands.Any(c => c.Stage == 3), 20 * 90), "nobody was carrying"); var carrying = h.Hands.Count(c => c.Stage != 0);
        Directory.CreateDirectory(_folder); var file = Path.Combine(_folder, "carry.war"); WarSave.Take(s, new SaveInfo("test", "own", new DateTime(2026, 12, 7), 1, "", "test")).Write(file);
        using var l = WarSave.Load(file); Assert.Equal(carrying, Haul(l).Hands.Count(c => c.Stage != 0)); Assert.Contains(War(l).Buildings, x => !x.Ruin && l.Data.Buildings[x.Kind].Does == Purpose.Pile);
        for (var t = 0; t < 20 * 10; t++) l.Step();
    }
    private static void SetDownPile(BattleSim s, Good g) { var w = War(s); Call(s, "SetDown", w.Ship.X - 40f, w.Ship.Z + 50f, g, 2000); }
}
