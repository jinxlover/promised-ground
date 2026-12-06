using System.Reflection;
using Dirtside.Sim.Battle;
using Dirtside.Sim.Save;

namespace Dirtside.Sim.Tests;

/// <summary>Build 5, item 1 (liquid-sim): blood and bug juice in the rules. Crash and break checks only, seconds each; no balance.</summary>
public class B5LiquidTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "dirtside liquid tests", Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }

    /// <summary>A plain at 0, no water.</summary>
    private sealed class Flat : ILand
    {
        public ulong Seed => 1; public double HalfSize => 4000;
        public float Height(double x, double z) => 0;
        public float Sample(double x, double z, out LandKind kind) { kind = default; return 0; }
        public void Trees(int cellX, int cellZ, List<LandTree> into) { }
    }

    private static double Balance(Liquid l) => l.Poured - l.Lying() - l.Soaked - l.Dried - l.ToRiver - l.Taken;
    private static float Lowest(Liquid l) { var m = float.MaxValue; foreach (var t in l.Wet) foreach (var v in t.Volume) m = MathF.Min(m, v); return m; }

    [Fact]
    public void ACraterFillsFromThirtyDeadAndNeverGoesNegative()
    {
        var e = new Earth(new Flat()); var l = e.Liquid; for (var k = 0; k < 6; k++) e.Crater(100 + k * 0.3, 100, 2.6f);
        var floor = e.Height(100.7, 100); Assert.True(floor < -0.5f, $"the crater is only {floor:F2} m deep");
        var d = new Dice(5); for (var k = 0; k < 30; k++) { var a = d.Range(0, MathF.Tau); var r = d.Range(3, 6); l.Bleed(k, k, 100.7f + MathF.Cos(a) * r, 100 + MathF.Sin(a) * r, 36, 40, (byte)(k % 2)); }
        var least = float.MaxValue; for (var s = 0; s < 600; s++) { l.Step(0.2f, null); least = MathF.Min(least, Lowest(l)); }
        Assert.True(least >= 0, $"a cell went to {least}"); Assert.True(l.Depth(100.7f, 100) > 0.02f, $"the crater's bottom holds {l.Depth(100.7f, 100):F3} m");
        Assert.True(Math.Abs(Balance(l)) < 1e-3 * l.Poured + 1e-6, $"{Balance(l):F6} m3 went missing of {l.Poured:F3}");
    }

    [Fact]
    public void ATrenchFloodsOnlyWithEnoughVolume()
    {
        var e = new Earth(new Flat()); var l = e.Liquid; e.Dig(200, 300, 220, 300); var r = l.Rules; var held = 20 * 2 * Earth.FloorHalf * r.Flooded; // the floor of 20 m of trench, to 0.5 m
        var at = -1.0; for (var s = 0; s < 4000 && at < 0; s++) { l.Pour(200.5f, 300, 25, Liquid.Juice); l.Step(0.2f, null); if (l.Flooded(219.4f, 300)) at = l.Poured; }
        Assert.True(at > 0, "the trench never flooded"); Assert.True(at >= held * 0.8, $"flooded at {at:F2} m3 poured, the floor holds {held:F2} m3 to {r.Flooded} m");
        Assert.False(l.Flooded(210, 303), "beside the trench is not flooded"); Assert.Equal(Liquid.Juice, l.KindAt(219.4f, 300));
    }

    [Fact]
    public void FootingAgreesWithTheLiquid()
    {
        using var s = BattleSim.NewWar(3, new WarSetup(8000, 0, Squads: 0, Bugs: 0)); s.Step(); var g = (Footing)typeof(BattleSim).GetField("_g", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(s)!;
        s.Building(s.War.Ours, out var ship); float x0 = ship.X - 260, z0 = ship.Z + 40; g.Trench(x0, z0, x0 + 12, z0); g.Trench(x0, z0 + 30, x0 + 12, z0 + 30); var l = s.Earth.Liquid; l.Rules = new BattleData.LiquidData();
        Assert.True(g.DugIn(x0 + 6, z0) && !g.Flooded(x0 + 6, z0), "a dry trench is cover");
        for (var k = 0; k < 400 && !g.Flooded(x0 + 6, z0); k++) { l.Pour(x0 + 2 + k % 9, z0, 60, Liquid.Blood); l.Step(0.2f, null); }
        Assert.True(g.Flooded(x0 + 6, z0), "the trench never flooded"); Assert.False(g.DugIn(x0 + 6, z0), "a flooded trench is still cover"); Assert.True(g.Dug(x0 + 6, z0));
        Assert.True(g.DugIn(x0 + 6, z0 + 30) && !g.Flooded(x0 + 6, z0 + 30), "the dry trench beside it flooded too");
        for (var k = 0; k < 40; k++) Assert.Equal(l.Flooded(x0 + k * 0.3f, z0 + 0.2f), g.Flooded(x0 + k * 0.3f, z0 + 0.2f));
        for (var k = 0; k < 40; k++) s.Step(); // the war steps it too, with fires and bodies
    }

    [Fact]
    public void ItDriesToNothing()
    {
        var e = new Earth(new Flat()); var l = e.Liquid; for (var k = 0; k < 40; k++) l.Pour(500 + k * 0.7f, 500, 25, (byte)(k & 1)); l.Step(0.2f, null); Assert.True(l.Lying() > 0.5);
        for (var s = 0; s < 2000 && l.Wet.Count > 0; s++) l.Step(30, null);
        Assert.Equal(0, l.Lying()); Assert.Empty(l.Wet); Assert.True(l.Dried > 0 && l.Soaked > 0); Assert.True(Math.Abs(Balance(l)) < 1e-6 + 1e-4 * l.Poured, $"{Balance(l):F6} m3 went missing");
        for (var s = 0; s < 4000 && l.Soils.Count > 0; s++) l.Step(600, null); Assert.Empty(l.Soils); // soaked soil dries, stains fade, and the soil is let go
    }

    [Fact]
    public void SavedAndLoadedItKeepsVolumesAndKinds()
    {
        using var s = BattleSim.NewWar(3, new WarSetup(8000, 0, Squads: 0, Bugs: 0)); s.Step(); s.Building(s.War.Ours, out var ship); float x0 = ship.X - 200, z0 = ship.Z + 60; var l = s.Earth.Liquid;
        for (var k = 0; k < 20; k++) { l.Pour(x0 + k, z0, 400, Liquid.Blood); l.Pour(x0 + k, z0 + 40, 400, Liquid.Juice); } l.Bleed(0, -77, x0, z0 + 80, 500, 1000, Liquid.Juice); for (var k = 0; k < 40; k++) s.Step();
        var points = Enumerable.Range(0, 60).Select(k => (X: x0 - 5 + k * 0.5f, Z: z0 + k % 3 * 40)).ToArray(); var was = points.Select(p => (l.Volume(p.X, p.Z), l.KindAt(p.X, p.Z), l.JuiceShare(p.X, p.Z))).ToArray();
        Assert.Contains(was, w => w.Item2 == Liquid.Blood); Assert.Contains(was, w => w.Item2 == Liquid.Juice); Assert.Equal(1, l.PouringNow);
        Directory.CreateDirectory(_folder); var file = Path.Combine(_folder, "wet.war"); WarSave.Take(s, new SaveInfo("test", "own", new DateTime(2026, 12, 6), 1, "", "test")).Write(file);
        using var b = WarSave.Load(file); var m = b.Earth.Liquid; Assert.Equal(l.Wet.Count, m.Wet.Count); Assert.Equal(1, m.PouringNow); Assert.Equal(l.Poured, m.Poured, 9);
        for (var k = 0; k < points.Length; k++) { var p = points[k]; Assert.Equal(was[k].Item1, m.Volume(p.X, p.Z)); Assert.Equal(was[k].Item2, m.KindAt(p.X, p.Z)); Assert.Equal(was[k].Item3, m.JuiceShare(p.X, p.Z)); }
        for (var k = 0; k < 40; k++) b.Step(); Assert.True(m.Lying() > 0);
    }

    /// <summary>A plain with a road along z = 0 (the land says so) for the roads check.</summary>
    private sealed class Roaded : ILand
    {
        public ulong Seed => 1; public double HalfSize => 4000;
        public float Height(double x, double z) => 0;
        public float Sample(double x, double z, out LandKind kind) { kind = new LandKind(Math.Abs(z) < 3 ? 1 : 0, 0, 0, 0); return 0; }
        public void Trees(int cellX, int cellZ, List<LandTree> into) { }
    }

    [Fact]
    public void RoadsAndBuildingsSoakNothing()
    {
        var e = new Earth(new Roaded()); var l = e.Liquid; l.Built = (x, z) => x > 100 && x < 110 && z > 50 && z < 60;
        l.Pour(20.5f, 0.5f, 20, Liquid.Blood); l.Pour(105.5f, 55.5f, 20, Liquid.Blood); l.Pour(20.5f, 40.5f, 20, Liquid.Blood); for (var k = 0; k < 50; k++) l.Step(0.2f, null);
        Assert.Equal(0, l.SoilAt(20.5f, 0.5f).Soaked); Assert.Equal(0, l.SoilAt(105.5f, 55.5f).Soaked); Assert.True(l.SoilAt(20.5f, 40.5f).Soaked > 0, "open ground soaked nothing");
    }

    [Fact]
    public void SteppingAThousandTilesAllocatesNothing()
    {
        var e = new Earth(new Flat()); var l = e.Liquid; l.Rules = new BattleData.LiquidData(MostTiles: 1024);
        void Pours() { for (var tz = 0; tz < 32; tz++) for (var tx = 0; tx < 32; tx++) l.Pour(tx * 32 + 16, tz * 32 + 16, 3, (byte)(tx & 1)); }
        Pours(); l.Step(0.2f, null); Assert.Equal(1024, l.Wet.Count); l.Heat(16, 16, 5); for (var k = 0; k < 4; k++) { Pours(); l.Step(0.2f, null); }
        var before = GC.GetAllocatedBytesForCurrentThread(); for (var k = 0; k < 30; k++) { Pours(); l.Step(0.2f, null); } var made = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(made == 0, $"30 steps of 1024 tiles allocated {made} bytes"); Assert.Equal(1024, l.Wet.Count);
        using var crew = new Crew(4); for (var k = 0; k < 10; k++) { Pours(); l.Step(0.2f, crew); } Assert.Equal(1024, l.Wet.Count); // on the battle's threads too
        l.Pour(5000, 5000, 3, Liquid.Blood); l.Step(0.2f, null); Assert.Equal(1024, l.Wet.Count); Assert.True(l.Lost > 0, "a tile past liquid.mostTiles was made");
    }
}
