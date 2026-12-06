using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>The joint between battle and war. Each track adds a file of its own (WarSupplyTests, WarBuildTests, WarHiveTests, WarHandsTests); this one stays small.</summary>
public class WarTests
{
    private static readonly WarSetup Small = new(Half: 600, Apart: 600, Squads: 5, Bugs: 600);
    internal static int Kind(BattleSim s, string name) => s.BuildingKinds.First(b => b.Name == name).Number;
    internal static int Make(BattleSim s, string name) => s.Makes.First(m => m.Name == name).Number;
    private static BattleData With(params (string, float)[] changed) => BattleNumbers.Own(0, 0).Make(changed.ToDictionary(c => c.Item1, c => c.Item2));

    [Fact]
    public void SameNumberAndOrdersSameWar()
    {
        ulong Play(int threads)
        {
            using var s = BattleSim.NewWar(11, Small, null, threads); var ids = new HashSet<int>(); var kinds = new Dictionary<int, ushort>(); for (var i = 0; i < 1500; i++)
            {
                var n = s.War; s.Building(n.Ours, out var ship); s.Building(n.Theirs, out var hive); if (i == 20) { s.Give(new Order(OrderKind.Make, n.Ours, What: Make(s, "squad"))); s.Give(new Order(OrderKind.Build, -1, ship.X - 70, ship.Z + 90, What: Kind(s, "depot"))); } if (i == 60) for (var k = 0; k < 5; k++) s.Give(new Order(OrderKind.Attack, k, hive.X, hive.Z));
                s.Step(); if (i % 100 == 0) foreach (ref readonly var b in s.Bodies) { if (kinds.TryGetValue(b.Id, out var was)) Assert.Equal(was, b.Kind); else kinds[b.Id] = b.Kind; }
            }
            Assert.True(s.Tally.BugsLost > 0, "nobody fought"); return s.Hash();
        }
        Assert.Equal(Play(1), Play(3));
    }

    [Fact]
    public void TheHiveSleepsUntilItIsHurt()
    {
        using var s = BattleSim.NewWar(5, Small); for (var i = 0; i < 1200; i++) s.Step(); Assert.False(s.War.Awake); Assert.Equal(0, s.Tally.MenLost); Assert.Equal(BattleEnd.None, s.End); s.Building(s.War.Theirs, out var h); s.Do(new Cheat(CheatKind.Burst, X: h.X, Z: h.Z + 22, Size: 5)); s.Step(); s.Step(); s.Step(); Assert.True(s.War.Awake);
    }

    [Fact]
    public void AWarIsWonAndLostByTheHeadquarters()
    {
        using (var s = BattleSim.NewWar(5, Small, With(("war.buildings.hive.health", 8000)))) { s.Building(s.War.Theirs, out var h); for (var i = 0; i < 600 && s.End == BattleEnd.None; i++) { if (i % 10 == 0) s.Do(new Cheat(CheatKind.Burst, X: h.X + i % 30, Z: h.Z + 21, Size: 50)); s.Step(); } Assert.Equal(BattleEnd.Won, s.End); }
        using (var s = BattleSim.NewWar(5, Small with { Squads = 0 }, With(("war.buildings.ship.health", 8000), ("war.start.mortars", 0), ("war.start.engineers", 0))))
        {
            s.Do(new Cheat(CheatKind.CommandBugs, 1)); s.Building(s.War.Ours, out var ship); for (var k = 0; k < 4; k++) s.Give(new Order(OrderKind.Attack, s.FirstHousehold + k, ship.X, ship.Z)); for (var i = 0; i < 6000 && s.End == BattleEnd.None; i++) s.Step(); Assert.Equal(BattleEnd.Lost, s.End);
        }
    }

    [Fact]
    public void NoRiverCrossesTheMap()
    {
        for (var seed = 1UL; seed <= 12; seed++) { var land = new Land(seed, riverAt: Land.RiverEvery / 2, roads: false); for (var z = -1200; z <= 1200; z += 24) for (var x = -1200; x <= 1200; x += 24) { land.Sample(x, z, out var k); Assert.True(k.Water < 0.45f && k.Road <= 0, $"water or a road at {x}, {z} of {seed}"); } }
    }
    private static object Field(object o, string name) => o.GetType().GetField(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(o)!;
    private static object? Call(object o, string name, params object[] args) => o.GetType().GetMethod(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(o, args);

    /// <summary>The war holds 1,200 buildings. Outlines given up and ruins give their places back when it is full, and nothing is paid for that isn't placed.</summary>
    [Fact]
    public void BuildingPlacesAreGivenBack()
    {
        using var s = BattleSim.NewWar(5, Small); s.Building(s.War.Ours, out var ship); var depot = Kind(s, "depot"); var into = new BuildingNow[2048]; var last = 0;
        for (var round = 0; round < 1300; round++)
        {
            var o = new Order(OrderKind.Build, -1, ship.X - 70, ship.Z + 90, What: depot); Assert.True(s.CanBuild(o).Can, $"round {round}: {s.CanBuild(o).Why}"); s.Give(o); s.Step();
            var n = s.CopyBuildings(into); var made = -1; for (var k = 0; k < n; k++) if (into[k].Kind == depot && !into[k].Ruin && into[k].Number > last) made = into[k].Number; Assert.True(made > last, $"round {round}: paid, but no outline"); last = made;
            s.Give(new Order(OrderKind.Remove, made)); s.Step();
        }
        Assert.True(s.CopyBuildings(into) <= 1200);
    }

    /// <summary>A place the Hive raises far away has a burrow of its own, and its nests come up and go home there.</summary>
    [Fact]
    public void ANewPlaceHasItsOwnBurrow()
    {
        using var s = BattleSim.NewWar(5, Small); s.Building(s.War.Theirs, out var hive); float x = hive.X + 300, z = hive.Z - 200; var burrow = (int)Call(s, "DigBurrow", x, z, 0f)!; Assert.True(burrow > 0);
        var at = (int)Call(s, "RaiseHouse", 60, 0, x + 30, z, burrow, false)!; /* the fire nest flag (Build 3) */ Assert.True(at >= 0); var h = ((Household[])Field(s, "_houses"))[at]; Assert.Equal(burrow, h.Burrow); Assert.True(MathF.Abs(h.HomeX - x) < 10 && MathF.Abs(h.HomeZ - z) < 10, $"home at {h.HomeX}, {h.HomeZ}");
    }

    /// <summary>When a map of the way is given to another place, whoever still holds its old number is told no, and isn't sent to somebody else's goal.</summary>
    [Fact]
    public void AWayGivenAwayIsRefused()
    {
        using var s = BattleSim.NewWar(5, Small); var ways = (WayMaps)Field(Field(s, "_w"), "Ways"); var first = ways.Ask(-500, -500, 0, 400, 400); Assert.True(ways.Holds(first));
        var tick = 1; for (var cz = 0; cz < 18; cz++) for (var cx = 0; cx < 18; cx++) ways.Ask(-568 + cx * 64f, -568 + cz * 64f, tick++, 0, 0);
        Assert.False(ways.Holds(first)); Assert.False(ways.Next(first, 400, 400, out _, out _)); var again = ways.Ask(-500, -500, 1000, 400, 400); Assert.True(ways.Holds(again));
    }
}
