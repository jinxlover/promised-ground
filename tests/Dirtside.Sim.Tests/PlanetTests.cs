using System.Numerics;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>Planets from a number. 200 of each size are looked at by "Dirtside.Tool planet --prove 200"; here a few, and what the tool doesn't ask.</summary>
public class PlanetTests
{
    private static readonly BattleData D = BattleData.Load();

    [Fact]
    public void EverySizeIsFairAndTheSameAgain()
    {
        foreach (var half in (float[])[8000, 16000, 24000]) for (var seed = 1UL; seed <= 4; seed++) { var war = new WarSetup(half, 0); var m = PlanetMap.Make(seed, war, D); Assert.Empty(PlanetChecks.Faults(m, war, D)); if (seed == 2) { Assert.Equal(m.Number, PlanetMap.Make(2, war, D).Number); Assert.NotEqual(m.Number, PlanetMap.Make(3, war, D).Number); } }
    }

    [Fact]
    public void TheCheckSeesAnUnfairPlanet()
    {
        // The generator told to allow anything: the check must find what it let through.
        var loose = BattleNumbers.Own(0, 0).Make(new Dictionary<string, float> { ["planet.planet.fair.least"] = 0, ["planet.planet.ores.ore_iron.within"] = 40000, ["planet.planet.ores.ore_iron.chance"] = 0.04f }); var war = new WarSetup(16000, 0); var found = 0; for (var seed = 1UL; seed <= 6; seed++) found += PlanetChecks.Faults(PlanetMap.Make(seed, war, loose), war, D).Count(f => f.Contains("more ore_iron")); Assert.True(found > 0);
    }

    [Fact]
    public void AdvancedOresJoinWithoutAnotherFormatAndLieFarOut()
    {
        var p = D.Planet; var war = new WarSetup(16000, 0); var ores = p.Ores.Select(o => o with { Used = true }).ToArray(); var d = BattleData.Load(); d.Planet = p with { Ores = ores }; for (var seed = 1UL; seed <= 4; seed++) { var m = PlanetMap.Make(seed, war, d); Assert.Empty(PlanetChecks.Faults(m, war, d)); var heavy = Array.FindIndex(ores, o => o.Name == "ore_heavy"); Assert.InRange(m.Nearest(m.Ship, heavy), 14000, 21000 * 1.5f); Assert.DoesNotContain(m.Fields, f => f.Ore == heavy && Vector2.Distance(new(f.X, f.Z), m.Ship) < 14000); }
    }

    [Fact]
    public void RiversStopWalkersExceptAtFordsAndPassesAreOpen()
    {
        for (var seed = 1UL; seed <= 5; seed++)
        {
            var m = PlanetMap.Make(seed, new WarSetup(16000, 0), D); var land = m.Land; Assert.True(land.Fords.Count > 10 && land.Passes.Count > 8); var dice = new Dice(seed); bool Water(Vector2 p) { land.Sample(p.X, p.Y, out var k); return k.Water > 0.5f; }
            // Straight over a ford, metre by metre, nobody gets wet feet.
            foreach (var f in land.Fords) { var (ux, uz, _, _) = land.Rivers; var across = new Vector2((float)ux, (float)uz); for (var s = -90; s <= 90; s++) if (Water(f + across * s * 0.3f)) Assert.Fail($"planet {seed}: water on the ford at {f}"); }
            // Any other line from one bank to another meets water, however it runs.
            var crossed = 0; for (var t = 0; t < 400; t++)
            {
                var a = new Vector2(dice.Range(-15000, 15000), dice.Range(-15000, 15000)); var way = dice.Unit() * MathF.Tau; var b = a + 600 * new Vector2(MathF.Cos(way), MathF.Sin(way)); if (land.BankOf(a.X, a.Y) == land.BankOf(b.X, b.Y)) continue; var ford = false; var wet = false; for (var s = 0; s <= 600; s++) { var p = Vector2.Lerp(a, b, s / 600f); wet |= Water(p); foreach (var f in land.Fords) ford |= Vector2.Distance(f, p) < 70; } if (ford) continue; crossed++; Assert.True(wet, $"planet {seed}: dry from {a} to {b}");
            }
            Assert.True(crossed > 5); var shut = land.Passes.Count(p => land.Lie(p.X, p.Y, out _) == GroundKind.Steep); Assert.True(shut == 0, $"planet {seed}: {shut} of {land.Passes.Count} passes are steep");
            // Both starts are level and dry.
            foreach (var home in (Vector2[])[m.Ship, m.Hive]) for (var k = 0; k < 60; k++) { var p = home + dice.Range(0, 200) * new Vector2(MathF.Cos(k), MathF.Sin(k)); Assert.Equal(GroundKind.Open, land.Lie(p.X, p.Y, out _)); }
        }
    }

    [Fact]
    public void TheWarGetsThePlanetWithOnlyOurOwnFieldsKnown()
    {
        var m = PlanetMap.Make(3, WarSetup.Standard, D); var f = Battle.Planet.Field(m); Assert.Equal(16000, f.HalfSize); Assert.Same(m, f.Planet!.Map); Assert.Equal(m.Ship.X, f.Planet.ShipX); Assert.Equal(m.Fields.Count, f.Planet.Patches.Length); Assert.Equal(3, f.Planet.Patches.Count(p => p.Found)); Assert.All(f.Planet.Patches.Where(p => p.Found), p => Assert.InRange(Vector2.Distance(new(p.X, p.Z), m.Ship), 0, 800)); Assert.True(MathF.Abs(f.Surface(m.Ship.X, m.Ship.Y) - m.Land.Height(m.Ship.X, m.Ship.Y)) < 0.1f);
    }
}
