using System.Reflection;
using Dirtside.Sim.Battle;
using Dirtside.Sim.Save;

namespace Dirtside.Sim.Tests;

/// <summary>v0.1.2 track crates (wave 2): ammo crates fetched by a team of four from a supply depot, carried, set down with Unload or when a carrier falls; a switch per kind.
/// Does-it-crash-or-break checks only; how it plays is the owner's. Each was seen failing once on purpose (docs/reports/v012-crates.md).</summary>
public class V012CrateTests : IDisposable
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static T Field<T>(object o, string name) => (T)o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object?[] args) => o.GetType().GetMethod(name, Any, args.Select(a => a!.GetType()).ToArray())!.Invoke(o, args);
    private static BattleData With(params (string, float)[] changed) => BattleNumbers.Own(0, 0).Make(changed.ToDictionary(c => c.Item1, c => c.Item2));
    private static WarState War(BattleSim s) => Field<WarState>(s, "_w");
    private static Body[] Bodies(BattleSim s) => Field<Body[]>(s, "_b");
    private static Squad[] Squads(BattleSim s) => Field<Squad[]>(s, "_squads");
    private static CrateLift[] Lifts(BattleSim s) => Field<CrateLift[]>(s, "_lifts");
    private static int Kind(BattleSim s, string name) => s.Data.Buildings.ToList().FindIndex(k => k.Name == name);
    private static Structure Place(BattleSim s, string kind, float x, float z, float built = 1) => (Structure)Call(s, "Place", Kind(s, kind), x, z, 0f, built)!;
    private static bool Until(BattleSim s, Func<bool> done, int ticks) { for (var i = 0; i < ticks; i++) { if (done()) return true; s.Step(); } return done(); }
    private static int Slot(BattleSim s, int id) => (int)Call(s, "SlotOf", id)!;
    private static int[] Men(in CrateLift l) => [l.Man0, l.Man1, l.Man2, l.Man3];
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "dirtside crate tests", Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }

    /// <summary>A quiet war, no bugs, no starter squads; one rifle squad of ten raised 30 m from a supply depot full of ammunition (and more squads if asked).</summary>
    private static (BattleSim S, Structure Depot, int Squad) Ready(int squads = 1, params (string, float)[] more)
    {
        var s = BattleSim.NewWar(5, new WarSetup(Half: 600, Apart: 600, Squads: 0, Bugs: 0, Works: false), With([("war.start.engineers", 0), ("war.start.workers", 0), .. more])); s.Step(); var w = War(s);
        var depot = Place(s, "depot", w.Ship.X - 60, w.Ship.Z + 70); depot.Has[(int)Good.Cartridges] = 200; depot.Has[(int)Good.Shells] = 200; var first = -1;
        for (var k = 0; k < squads; k++) { var q = (int)Call(s, "RaiseSquad", Trade.Soldiers, 10, depot.X - 30f + k % 6 * 9, depot.Z - 30f - k / 6 * 9)!; if (first < 0) first = q; }
        s.Step(); return (s, depot, first);
    }
    private static int LiftOf(BattleSim s, int squad) => Array.FindIndex(Lifts(s), l => l.Stage != 0 && l.Squad == squad);
    private static Structure? Crate(BattleSim s, int number) => War(s).Buildings.FirstOrDefault(x => x.Number == number);
    private static int Footed(BattleSim s, Structure c) { var g = Field<Footing>(s, "_g"); return Field<List<(int Number, Block Block)>>(g, "_standing").Count(x => x.Number == c.Slot); }
    private static bool Carrying(BattleSim s, int squad) => LiftOf(s, squad) is >= 0 and var k && Lifts(s)[k].Stage == BattleSim.LiftCarrying;

    /// <summary>Check 1: Get crate at a supply depot, carried, Unload at a spot: a crate stands there with what was taken, in the way of men; the four carriers are back in their squad
    /// and the depot owes nothing. Unload to a squad carrying nothing is refused. Broken once: Settle without standing the crate (Foot).</summary>
    [Fact]
    public void Fetch_carry_unload_and_back_in_the_squad()
    {
        var (s, depot, q) = Ready(); using var _ = s; s.Give(new Order(OrderKind.Unload, q, depot.X - 40, depot.Z)); Assert.Equal(-1, LiftOf(s, q));
        s.Give(new Order(OrderKind.Fetch, q, 7, What: depot.Number)); var k = LiftOf(s, q); Assert.True(k >= 0, "Get crate was refused");
        Assert.True(Until(s, () => Carrying(s, q), 20 * 90), $"never lifted (stage {Lifts(s)[k].Stage})"); var l = Lifts(s)[k]; var men = Men(l); var crate = Crate(s, l.Crate)!;
        Assert.True(crate.Has[(int)Good.Cartridges] > 0 && crate.Has[(int)Good.Shells] > 0, "the crate came out empty"); Assert.Equal(0, depot.Going[(int)Good.Cartridges] + depot.Going[(int)Good.Shells]); Assert.Equal(0, Footed(s, crate));
        float tx = depot.X - 50, tz = depot.Z - 45; s.Give(new Order(OrderKind.Unload, q, tx, tz));
        Assert.True(Until(s, () => LiftOf(s, q) < 0, 20 * 120), $"never set down (stage {Lifts(s)[k].Stage}, at {Lifts(s)[k].X:0},{Lifts(s)[k].Z:0})");
        Assert.True(crate.Stands && MathF.Sqrt((crate.X - tx) * (crate.X - tx) + (crate.Z - tz) * (crate.Z - tz)) <= s.Data.Supply.CrateSetFrom + 1.5f, $"the crate is at {crate.X:0},{crate.Z:0}, not by {tx:0},{tz:0}");
        Assert.Equal(1, Footed(s, crate)); var b = Bodies(s); foreach (var id in men) { var i = Slot(s, id); Assert.True(i >= 0 && b[i].Group == q && b[i].Job is not (BodyJob.CarryingCrate or BodyJob.FetchingCrate), "a carrier is not back in his squad"); }
        for (var t = 0; t < 20 * 5; t++) s.Step();
    }

    /// <summary>Check 2: a carrier killed mid-carry: the crate is set down there with all it held. Then a second team fetches that crate and the whole squad is killed while it
    /// carries: no crash, nothing promised is left behind. Broken once: the team kept carrying with three.</summary>
    [Fact]
    public void A_carrier_killed_sets_it_down_and_a_squad_killed_frees_everything()
    {
        var (s, depot, q) = Ready(2); using var _ = s; var other = Enumerable.Range(0, Squads(s).Length).First(x => x != q && Squads(s)[x].Trade == Trade.Soldiers && Squads(s)[x].Able > 0);
        s.Give(new Order(OrderKind.Fetch, q, 7, What: depot.Number)); var k = LiftOf(s, q);
        Assert.True(Until(s, () => Carrying(s, q), 20 * 90), "never lifted"); for (var t = 0; t < 20 * 3; t++) s.Step(); var l = Lifts(s)[k]; var crate = Crate(s, l.Crate)!; var held = crate.Has[(int)Good.Cartridges] + crate.Has[(int)Good.Shells];
        var b = Bodies(s); ref var dead = ref b[Slot(s, l.Man1)]; dead.Act = Act.Dead; dead.Hp = 0; s.Step();
        Assert.Equal(-1, LiftOf(s, q)); Assert.True(crate.Stands, "the crate was lost"); Assert.Equal(held, crate.Has[(int)Good.Cartridges] + crate.Has[(int)Good.Shells]); Assert.Equal(1, Footed(s, crate));
        s.Give(new Order(OrderKind.Fetch, q, 7, What: crate.Number)); k = LiftOf(s, q); Assert.True(k >= 0, "the crate on the ground can't be fetched");
        s.Give(new Order(OrderKind.Fetch, other, 7, What: crate.Number)); Assert.Equal(1, Lifts(s).Count(x => x.Stage != 0)); // two squads sent for one crate: one team
        Assert.True(Until(s, () => Carrying(s, q), 20 * 90), "the crate on the ground was never lifted");
        var sq = Squads(s)[q]; for (var i = sq.First; i < sq.First + sq.Count; i++) { b[i].Act = Act.Dead; b[i].Hp = 0; }
        for (var t = 0; t < 20 * 3; t++) s.Step(); Assert.Equal(-1, LiftOf(s, q)); Assert.True(crate.Stands, "the crate was lost when its team was killed");
        foreach (var x in War(s).Buildings) for (var g = 1; g < WarState.Goods; g++) Assert.True(x.Going[g] == 0 && x.Coming[g] == 0, $"{s.Data.Buildings[x.Kind].Name} still promised {(Good)g}");
    }

    /// <summary>Check 3: 500 pick-ups and set-downs of one crate (straight through the rules' own lift and set-down): no ruin left, no building place used, the crate's footing block
    /// there once each time. Broken once: a set-down that left the old crate as a ruin and placed a new one.</summary>
    [Fact]
    public void Five_hundred_pick_ups_and_set_downs_leave_no_ruin_and_use_no_places()
    {
        var (s, depot, q) = Ready(); using var _ = s; var w = War(s); var crate = Place(s, "crate", depot.X - 25, depot.Z - 10); crate.Has[(int)Good.Cartridges] = 100; var count = w.Buildings.Count; var ruins = w.Buildings.Count(x => x.Ruin);
        for (var n = 0; n < 500; n++)
        {
            s.Give(new Order(OrderKind.Fetch, q, 7, What: crate.Number)); var k = LiftOf(s, q); Assert.True(k >= 0, $"fetch {n} refused"); Assert.True((bool)Call(s, "LiftUp", k)!, $"lift {n} failed");
            Assert.Equal(0, Footed(s, crate)); Call(s, "Settle", k, crate.X + (n % 2 == 0 ? 3f : -3f), crate.Z, true); Assert.Equal(-1, LiftOf(s, q)); Assert.True(crate.Stands, $"set-down {n} lost the crate"); Assert.Equal(1, Footed(s, crate));
        }
        Assert.Equal(count, w.Buildings.Count); Assert.Equal(ruins, w.Buildings.Count(x => x.Ruin)); Assert.Equal(100, crate.Has[(int)Good.Cartridges]);
    }

    /// <summary>Check 4: a kind switched off is never put in: not by Get crate, not by a runner (who fills only the kinds switched on, below half). Broken once: MostOf ignoring
    /// the switches.</summary>
    [Fact]
    public void A_switched_off_kind_is_never_refilled()
    {
        var (s, depot, q) = Ready(); using var _ = s; s.Give(new Order(OrderKind.Fetch, q, 1, What: depot.Number)); var k = LiftOf(s, q); Assert.True(Until(s, () => Carrying(s, q), 20 * 90), "never lifted");
        var crate = Crate(s, Lifts(s)[k].Crate)!; Assert.Equal(0, crate.Has[(int)Good.Shells]); Assert.Equal(1, crate.Takes); var b = Squads(s)[q];
        s.Give(new Order(OrderKind.Unload, q, b.X + 6, b.Z + 6)); Assert.True(Until(s, () => LiftOf(s, q) < 0, 20 * 90), "never set down");
        crate.Has[(int)Good.Cartridges] = 2; s.Give(new Order(OrderKind.Takes, crate.Number, What: 1));
        Assert.True(Until(s, () => crate.Has[(int)Good.Cartridges] > 2, 20 * 120), "no runner topped up the cartridges"); for (var t = 0; t < 20 * 30; t++) { s.Step(); Assert.Equal(0, crate.Has[(int)Good.Shells] + crate.Coming[(int)Good.Shells]); }
    }

    /// <summary>Check 5: Unload where a crate can't stand (inside another building) puts it on the nearest allowed spot, never inside; with no allowed spot within reach
    /// (supply.crateSetFrom 0) what it held goes into piles there, nothing lost. Unload's aim (CrateStands) is red inside the home, not on a supply depot. Broken once: the contents
    /// dropped instead of piled; review: CrateStands answering true always.</summary>
    [Fact]
    public void A_set_down_where_it_cannot_stand_goes_beside_or_into_piles()
    {
        foreach (var from in new[] { 8f, 0f })
        {
            var (s, depot, q) = Ready(1, ("war.supply.crateSetFrom", from)); using var _ = s; var w = War(s); var home = Place(s, "home", depot.X - 55, depot.Z - 25);
            s.Give(new Order(OrderKind.Fetch, q, 7, What: depot.Number)); var k = LiftOf(s, q); Assert.True(Until(s, () => Carrying(s, q), 20 * 90), "never lifted"); var crate = Crate(s, Lifts(s)[k].Crate)!;
            Assert.False(s.CrateStands(q, home.X, home.Z), "Unload's aim isn't red inside the home"); Assert.True(s.CrateStands(q, depot.X, depot.Z), "Unload's aim is red on a supply depot"); // review: the aim's question
            var held = crate.Has[(int)Good.Cartridges]; s.Give(new Order(OrderKind.Unload, q, home.X, home.Z)); Assert.True(Until(s, () => LiftOf(s, q) < 0, 20 * 120), $"never set down (from {from}: stage {Lifts(s)[k].Stage} at {Lifts(s)[k].X:0.0},{Lifts(s)[k].Z:0.0} to {Lifts(s)[k].ToX:0.0},{Lifts(s)[k].ToZ:0.0}, still {Lifts(s)[k].Still:0.0}; home {home.X:0.0},{home.Z:0.0})");
            if (from > 0) { Assert.True(crate.Stands, "the crate was lost"); var hk = s.Data.Buildings[home.Kind]; var far = MathF.Sqrt((crate.X - home.X) * (crate.X - home.X) + (crate.Z - home.Z) * (crate.Z - home.Z)); Assert.True(far > MathF.Max(hk.HalfWide, hk.HalfDeep), $"the crate stands inside the home ({far:0.0} m from its middle)"); }
            else { Assert.False(crate.Stands && Math.Abs(crate.X - home.X) < 1 && Math.Abs(crate.Z - home.Z) < 1, "the crate stands inside the home"); var piled = w.Buildings.Where(x => !x.Ruin && s.Data.Buildings[x.Kind].Does == Purpose.Pile).Sum(x => x.Has[(int)Good.Cartridges]); Assert.Equal(held, piled + (crate.Stands ? crate.Has[(int)Good.Cartridges] : 0)); }
        }
    }

    /// <summary>Check 6: a war saved and loaded while a team carries a crate goes on: the carry is there after the load, and an Unload then sets it down. Broken once: the lifts not saved.</summary>
    [Fact]
    public void Save_and_load_mid_carry()
    {
        var (s, depot, q) = Ready(); using var _ = s; s.Give(new Order(OrderKind.Fetch, q, 7, What: depot.Number)); Assert.True(Until(s, () => Carrying(s, q), 20 * 90), "never lifted");
        Directory.CreateDirectory(_folder); var file = Path.Combine(_folder, "crate.war"); WarSave.Take(s, new SaveInfo("test", "own", new DateTime(2026, 12, 7), 1, "", "test")).Write(file);
        using var l = WarSave.Load(file); Assert.True(LiftOf(l, q) >= 0, "the carry was lost in the save"); for (var t = 0; t < 20 * 5; t++) l.Step(); Assert.True(LiftOf(l, q) >= 0, "the carry stopped after the load");
        var sq = Squads(l)[q]; l.Give(new Order(OrderKind.Unload, q, sq.X + 8, sq.Z + 8)); Assert.True(Until(l, () => LiftOf(l, q) < 0, 20 * 90), "never set down after the load");
    }

    /// <summary>Check 7: thirty squads' teams carrying their crates for 1,000 ticks: the crates' own step allocates nothing (the way maps they ask are left out). Broken once: a list
    /// made in StepLift.</summary>
    [Fact]
    public void Thirty_squads_carrying_allocate_nothing()
    {
        var (s, depot, q) = Ready(30); using var _ = s; depot.Has[(int)Good.Cartridges] = 6000; var w = War(s); var depot2 = Place(s, "depot", depot.X + 40, depot.Z); depot2.Has[(int)Good.Cartridges] = 6000;
        var squads = Enumerable.Range(0, Squads(s).Length).Where(k => Squads(s)[k].Trade == Trade.Soldiers && Squads(s)[k].Able > 0).Take(30).ToArray(); Assert.Equal(30, squads.Length);
        foreach (var k in squads) s.Give(new Order(OrderKind.Fetch, k, 1, What: k % 2 == 0 ? depot.Number : depot2.Number));
        Assert.True(Until(s, () => squads.Count(k => Carrying(s, k)) >= 25 && Lifts(s).All(l => l.Stage is 0 or BattleSim.LiftCarrying), 20 * 120), $"only {squads.Count(k => Carrying(s, k))} carrying"); // every crate is made before the measuring
        var before = Field<long>(s, "_crateBytes"); for (var t = 0; t < 1000; t++) s.Step(); var used = Field<long>(s, "_crateBytes") - before;
        Assert.True(squads.Count(k => LiftOf(s, k) >= 0) >= 25, "the carrying stopped"); Assert.True(used == 0, $"{used} bytes allocated in 1,000 ticks");
    }
}
