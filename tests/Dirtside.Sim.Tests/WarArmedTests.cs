using Dirtside.Sim;
using Dirtside.Sim.Battle;
using Dirtside.Sim.Save;

namespace Dirtside.Sim.Tests;

/// <summary>The gun truck: made at the gun works, its crew aboard, it takes ammunition, drives where it is told, fights, says when no more fit, and is the same war on any number of threads.</summary>
public class WarArmedTests
{
    private static readonly WarSetup Small = new(Half: 600, Apart: 600, Squads: 0, Bugs: 600);
    private static BattleData With(params (string, float)[] changed) => BattleNumbers.Own(0, 0).Make(changed.ToDictionary(c => c.Item1, c => c.Item2));
    private static object Field(object o, string name) => o.GetType().GetField(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(o)!;
    private static object? Call(object o, string name, params object[] args) => o.GetType().GetMethod(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(o, args);

    private static GroupInfo? Vehicle(BattleSim s) { var g = new GroupInfo[512]; var n = s.CopyGroups(g); for (var k = 0; k < n; k++) if (g[k].Kind == GroupKind.Vehicle && g[k].Able > 0) return g[k]; return null; }

    [Fact]
    public void AGunTruckIsMadeArmedFedDrivenAndFights()
    {
        ulong Play(int threads)
        {
            using var s = BattleSim.NewWar(7, Small, With(("war.start.iron", 400), ("war.start.copper", 200), ("war.recipes.gun_truck.seconds", 5), ("war.armed.most", 1), ("war.start.mortars", 0), ("war.start.workers", 30)), threads);
            s.Building(s.War.Ours, out var ship); s.Building(s.War.Theirs, out var hive); var works = (Structure)Call(s, "Place", WarTests.Kind(s, "gun_works"), ship.X - 60, ship.Z - 85, 0f, 1f)!;
            var recipe = s.Recipes.First(r => r.Shown == "Gun truck").Number; s.Give(new Order(OrderKind.Switch, works.Number, What: recipe));
            GroupInfo? v = null; for (var i = 0; i < 12000 && v is null; i++) // workers walk there and trucks bring it iron and copper first (works)
            { s.Step(); v = Vehicle(s); } s.Building(works.Number, out var made); Assert.True(v is not null, $"the gun works made no gun truck: {made.Why} works at {made.X:0},{made.Z:0}; hands: {string.Join("; ", ((Body[])Field(s, "_b")).Where(x => x.Role == Role.Hand && !x.Gone).Select(x => $"{x.X:0},{x.Z:0} {x.Act} able {x.Able}"))}");
            for (var i = 0; i < 12; i++) s.Step(); var b = (Body[])Field(s, "_b"); var q = ((Squad[])Field(s, "_squads"))[v.Value.Number]; Assert.True(q.Truck >= 0, "it has no truck");
            for (var i = q.First; i < q.First + q.Count; i++) if (b[i].Act != Act.Dead) Assert.True(b[i].Riding && b[i].Carrier == q.Truck, $"{b[i].Role} isn't aboard: riding {b[i].Riding}, on {b[i].Carrier} not {q.Truck}, {b[i].Act}, gone {b[i].Gone}, at {b[i].X:0},{b[i].Z:0}, truck at {b[q.Truck].X:0},{b[q.Truck].Z:0} {b[q.Truck].Act}");
            for (var i = 0; i < 30; i++) s.Step(); s.Building(works.Number, out var w); Assert.Equal("Most gun trucks: 1 of 1", w.Why);

            // Its gunner runs dry: it takes a crate from the ship, which is in reach.
            var gunner = Enumerable.Range(q.First, q.Count).First(i => b[i].Role == Role.Gunner); b[gunner].Mags = 0; b[gunner].Rounds = 0; var before = Has(s, ship.Number, Good.Rounds);
            for (var i = 0; i < 1600 && b[gunner].Mags == 0; i++) s.Step(); Assert.True(b[gunner].Mags > 0, "no crate came"); // it drives to the ship first (works: Rearms) Assert.True(Has(s, ship.Number, Good.Rounds) < before, "the crate came from nowhere");

            // Told to move, the truck drives with everybody aboard.
            float dx = hive.X - ship.X, dz = hive.Z - ship.Z, l = MathF.Sqrt(dx * dx + dz * dz); float gx = ship.X + dx / l * 220, gz = ship.Z + dz / l * 220; var from = Vehicle(s)!.Value;
            s.Give(new Order(OrderKind.Move, v.Value.Number, gx, gz)); for (var i = 0; i < 200; i++) s.Step();
            // Saved on the way, it loads as the same war and goes on the same.
            var file = Path.Combine(Path.GetTempPath(), $"dirtside gun truck {Guid.NewGuid():N}.war"); WarSave.Take(s, new SaveInfo("test", "own", new DateTime(2026, 12, 4), 1, "", "test")).Write(file);
            using (var back = WarSave.Load(file, threads)) { Assert.Equal(s.Hash(), back.Hash()); for (var i = 0; i < 200; i++) { back.Step(); s.Step(); } Assert.Empty(back.DiffersFrom(s)); Assert.Equal(s.Hash(), back.Hash()); } File.Delete(file);
            for (var i = 0; i < 500; i++) s.Step(); var at = Vehicle(s)!.Value;
            Assert.True(MathF.Sqrt((at.X - gx) * (at.X - gx) + (at.Z - gz) * (at.Z - gz)) < 30, $"it stopped at {at.X:0}, {at.Z:0}, {MathF.Sqrt((at.X - from.X) * (at.X - from.X) + (at.Z - from.Z) * (at.Z - from.Z)):0} m from where it began, to go to {gx:0}, {gz:0}");
            for (var i = q.First; i < q.First + q.Count; i++) if (b[i].Act != Act.Dead) Assert.True(b[i].Riding, "somebody got off on the way");

            // Told to attack the Hive, it fights what it meets. Nobody else of ours has a gun here: no squads, no mortars.
            s.Give(new Order(OrderKind.Attack, v.Value.Number, hive.X, hive.Z)); for (var i = 0; i < 4000 && s.Tally.ByRounds < 5; i++) s.Step(); Assert.True(s.Tally.ByRounds >= 5, $"the gun truck brought down {s.Tally.ByRounds} bugs with {s.Tally.Shots} rounds");
            return s.Hash();
        }
        Assert.Equal(Play(1), Play(4));
    }

    private static int Has(BattleSim s, int building, Good g) { var into = new StoreNow[16]; var n = s.CopyStore(building, into); for (var k = 0; k < n; k++) if (into[k].Good == g) return into[k].Has; return 0; }
}
