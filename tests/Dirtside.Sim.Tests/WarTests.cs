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
}
