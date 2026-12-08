using System.Numerics;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>Planets from a number. 200 of each size are looked at by "Dirtside.Tool map --prove 200"; here a few, and what the tool doesn't ask.</summary>
public class PlanetTests
{
    private static readonly BattleData D = BattleData.Load();

    [Fact]
    public void EverySizeIsFairAndTheSameAgain()
    {
        foreach (var half in (float[])[8000, 16000, 24000]) for (var seed = 1UL; seed <= 4; seed++) { var war = new WarSetup(half, 0); var m = PlanetMap.Make(seed, war, D); Assert.Empty(PlanetChecks.Faults(m, war, D)); if (seed == 2) { Assert.Equal(m.Number, PlanetMap.Make(2, war, D).Number); Assert.NotEqual(m.Number, PlanetMap.Make(3, war, D).Number); } }
    }

    /// <summary>Whatever the new war's page can ask for, there is a planet, and soon.</summary>
    [Fact]
    public void TheEndsOfEverySliderHaveAPlanet()
    {
        foreach (var size in D.Planet.Sizes) foreach (var apart in (float[])[size.Near, size.Far]) foreach (var (common, rich, pool) in (ReadOnlySpan<(float, float, float)>)[(0.4f, 0.2f, 0.2f), (0.4f, 5, 5), (2.5f, 0.2f, 5), (2.5f, 5, 0.2f)])
        {
            var w = System.Diagnostics.Stopwatch.StartNew(); var m = PlanetMap.Make(5, new WarSetup(size.Across / 2, apart) { Common = common, Rich = rich, Pool = pool }, D); Assert.InRange(m.Apart, apart * 0.97f, apart * 1.03f); Assert.True(w.Elapsed.TotalSeconds < 10 && m.Tries < 600, $"{size.Name}, {apart} m, {common} {rich} {pool}: {m.Tries} tries, {w.Elapsed.TotalSeconds:F1} s; {string.Join(", ", m.Refused)}");
        }
    }

    /// <summary>v0.1.2 (maps W2, B9 2): a bigger planet is more of Small, not Small blown up: the two sides 2 and 3 times as far apart, the fields as close together, kinds of country from data.</summary>
    [Fact]
    public void BiggerPlanetsAreMoreOfSmall()
    {
        var sizes = D.Planet.Sizes; var small = sizes.First(z => z.Name == "small"); PlanetMap Of(BattleData.PlanetSize z) => PlanetMap.Make(1, new WarSetup(z.Across / 2, 0), D); var s = Of(small); double Density(PlanetMap m) => m.Fields.Count / (4.0 * m.Half * m.Half);
        foreach (var (name, times) in (ReadOnlySpan<(string, float)>)[("standard", 2), ("vast", 3)])
        {
            var z = sizes.First(x => x.Name == name); Assert.Equal(small.Near * times, z.Near, 1); Assert.Equal(small.Far * times, z.Far, 1); var m = Of(z); Assert.InRange(m.Apart, z.Near, z.Far);
            var ratio = Density(m) / Density(s); Assert.True(ratio >= 0.5 && ratio <= 2, $"{name}: {m.Fields.Count} fields, {ratio:F2} times Small's per km2"); Assert.Equal(z.Regions, m.Land.Regions.Length);
            // The kinds of country asked from the grid are the ones asking every region gives.
            var dice = new Dice(9); var r = m.Land.Regions; for (var k = 0; k < 3000; k++) { var p = new Vector2(dice.Range(-m.Half, m.Half), dice.Range(-m.Half, m.Half)); Assert.Equal(Brute(m.Land, p.X, p.Y, r), m.Land.Look(p.X, p.Y)); }
        }
        static int Brute(PlanetLand land, double x, double z, Vector3[] r) { var (wx, wz) = land.Warp(x, z); var best = 0; var bd = double.MaxValue; for (var i = 0; i < r.Length; i++) { var dx = wx - r[i].X; var dz = wz - r[i].Y; var d = dx * dx + dz * dz; if (d < bd) { bd = d; best = i; } } return (int)r[best].Z; }
    }

    /// <summary>v0.1.2 (maps W2, B3 4): the Bug colonies slider. 0 is none; untouched is the planet's own count; asking for the most gives what fits (on poorer fields down to the floor, closer
    /// down to apartLeast) and never more. The planet itself stays the same: the seed makes the map.</summary>
    [Fact]
    public void TheColonySliderTakesWhatFits()
    {
        var c = D.Hive.Colonies!; PlanetMap Small(int colonies) => PlanetMap.Make(1, new WarSetup(8000, 0) { Colonies = colonies }, D); var own = Small(-1); var none = Small(0); var all = Small(c.Most); var one = Small(1);
        Assert.Equal(own.OwnColonies, own.Colonies.Count); Assert.True(own.OwnColonies > 0); Assert.Empty(none.Colonies); Assert.Equal(own.Colonies[0], Assert.Single(one.Colonies)); Assert.Equal(c.Most, all.Asked);
        Assert.True(all.Colonies.Count > own.Colonies.Count && all.Colonies.Count < c.Most, $"{all.Colonies.Count} of {c.Most} fit, {own.Colonies.Count} by the rules"); Assert.Equal(own.Fields, all.Fields);
        foreach (var f in all.Colonies) { var o = all.Fields[f]; var at = new Vector2(o.X, o.Z); Assert.False(o.Start); Assert.True(o.Amount >= c.FieldLeastFloor); Assert.True(Vector2.Distance(at, all.Ship) >= c.FromShip && Vector2.Distance(at, all.Hive) >= c.FromHive); foreach (var g in all.Colonies) if (g != f) Assert.True(Vector2.Distance(at, new(all.Fields[g].X, all.Fields[g].Z)) >= c.ApartLeast - 0.01f); }
    }

    /// <summary>v0.1.2 (maps W2): however many fields the sliders and F1 ask for, a planet has no more than every view can hold.</summary>
    [Fact]
    public void FieldsNeverPassTheMost()
    {
        var many = BattleNumbers.Own(0, 0).Make(new Dictionary<string, float> { ["planet.planet.ores.ore_iron.chance"] = 1.5f, ["planet.planet.ores.ore_coal.chance"] = 1.5f, ["planet.planet.ores.ore_copper.chance"] = 1.5f });
        many.Planet = many.Planet with { Sizes = [.. many.Planet.Sizes.Select(z => z with { District = z.District / 2 })] }; // more than the sliders reach, so the most is met
        var m = PlanetMap.Make(2, new WarSetup(24000, 0) { Common = 2.5f }, many); Assert.InRange(m.Fields.Count, PlanetMap.MostFields / 2, PlanetMap.MostFields);
    }

    /// <summary>v0.1.2 (maps W2, B9 crash checks): a war on Vast with the most colonies the slider gives starts and runs without a crash, and leaves room for our buildings.</summary>
    [Fact]
    public void AVastWarWithTheMostColoniesRuns()
    {
        var c = D.Hive.Colonies!; using var s = BattleSim.NewWar(1, new WarSetup(24000, 0) { Colonies = c.Most }, D); for (var i = 0; i < 100; i++) s.Step();
        var h = s.Hive(); Assert.InRange(h.Landed, 1, c.Most); var b = new BuildingNow[IWar.MostBuildings]; var n = s.CopyBuildings(b); Assert.True(IWar.MostBuildings - n >= 1000, $"{n} building places taken at the landing");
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
        var p = D.Planet; var war = new WarSetup(16000, 0); var ores = p.Ores.Select(o => o with { Used = true }).ToArray(); var d = BattleData.Load(); d.Planet = p with { Ores = ores }; for (var seed = 1UL; seed <= 4; seed++) { var m = PlanetMap.Make(seed, war, d); Assert.Empty(PlanetChecks.Faults(m, war, d)); var heavy = Array.FindIndex(ores, o => o.Name == "ore_heavy"); var s = PlanetMap.SizeFor(p, 16000).Scale; /* v0.1.2 (maps W2): the home ground is Small's on every size */ Assert.InRange(m.Nearest(m.Ship, heavy), ores[heavy].Clear * s, ores[heavy].Within * s * 1.5f); Assert.DoesNotContain(m.Fields, f => f.Ore == heavy && Vector2.Distance(new(f.X, f.Z), m.Ship) < ores[heavy].Clear * s); }
    }

    [Fact]
    public void RiversStopWalkersExceptAtFordsAndPassesAreOpen()
    {
        for (var seed = 1UL; seed <= 5; seed++)
        {
            var m = PlanetMap.Make(seed, new WarSetup(16000, 0), D); var land = m.Land; Assert.True(land.Fords.Count > 10 && land.Passes.Count > 8); var dice = new Dice(seed); bool Water(Vector2 p) { land.Sample(p.X, p.Y, out var k); return k.Water > 0.5f; }
            // Straight over a ford, metre by metre, nobody gets wet feet.
            foreach (var f in land.Fords) { var (ux, uz, _, _) = land.Rivers; var across = new Vector2((float)ux, (float)uz); for (var s = -90; s <= 90; s++) if (Water(f + across * s * 0.3f)) Assert.Fail($"planet {seed}: water on the ford at {f}"); for (var s = -80; s <= 80; s += 4) { var p = f + across * s; var q = p + across * 4; Assert.True(MathF.Abs(land.Height(p.X, p.Y) - land.Height(q.X, q.Y)) < 4 * 0.45f, $"planet {seed}: a steep bank at the ford {f}"); } }
            // Any other line from one bank to another meets water, however it runs.
            var crossed = 0; for (var t = 0; t < 400; t++)
            {
                var a = new Vector2(dice.Range(-15000, 15000), dice.Range(-15000, 15000)); var way = dice.Unit() * MathF.Tau; var b = a + 600 * new Vector2(MathF.Cos(way), MathF.Sin(way)); if (land.BankOf(a.X, a.Y) == land.BankOf(b.X, b.Y)) continue; var ford = false; var wet = false; for (var s = 0; s <= 600; s += 4) { var p = Vector2.Lerp(a, b, s / 600f); land.Sample(p.X, p.Y, out var k); wet |= k.Water >= 0.97f; foreach (var f in land.Fords) ford |= Vector2.Distance(f, p) < 70; } if (ford) continue; crossed++; Assert.True(wet, $"planet {seed}: dry from {a} to {b}");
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

    /// <summary>On a proving ground that is told it belongs to a planet: ore is on no map until somebody of ours comes near, then it is, and he says so.</summary>
    [Fact]
    public void OreIsFoundByGoingThere()
    {
        var war = new WarSetup(1500, 1400, 4, 200); var field = Battle.Planet.Field(4, war, D); field.Planet!.Map = PlanetMap.Make(4, WarSetup.Standard, D); foreach (var p in field.Planet.Patches) p.Found = false; using var s = new BattleSim(new BattleSetup(4, 200, 0, field, 4) { Data = D, War = war }); var now = new PatchNow[64]; for (var i = 0; i < 45; i++) s.Step(); var n = s.CopyPatches(now); s.Building(s.War.Ours, out var ship); float Far(PatchNow p, float x, float z) => Vector2.Distance(new(p.X, p.Z), new(x, z)); Assert.Contains(now[..n], p => p.Found); var hidden = now[..n].Where(p => !p.Found).ToArray(); Assert.True(hidden.Length > 3); Assert.All(hidden, p => Assert.True(Far(p, ship.X, ship.Z) > 400));
        var goal = hidden.Where(p => p.X > 0).DefaultIfEmpty(hidden[0]).MinBy(p => Far(p, ship.X, ship.Z)); s.Give(new Order(OrderKind.Move, 0, goal.X, goal.Z)); for (var i = 0; i < 6000 && !now[goal.Number].Found; i++) { s.Step(); s.CopyPatches(now); } Assert.True(now[goal.Number].Found, "they went there and saw nothing");
    }
}
