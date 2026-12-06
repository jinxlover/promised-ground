using System.Reflection;
using Dirtside.Sim.Battle;
using Dirtside.Sim.Save;

namespace Dirtside.Sim.Tests;

/// <summary>Build 4, the ground under shelling (item 7, P-terrain.md): holes stop at the floor, hills keep wearing down, and the floor is the same after loading. Crash checks only.</summary>
public class B4GroundTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "dirtside ground tests", Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }

    /// <summary>A cone of a hill, 10 m high and 60 m round, on a plain at 0.</summary>
    private sealed class Hill : ILand
    {
        public ulong Seed => 1; public double HalfSize => 2000;
        public float Height(double x, double z) => (float)Math.Max(0, 10 * (1 - Math.Sqrt(x * x + z * z) / 60));
        public float Sample(double x, double z, out LandKind kind) { kind = default; return Height(x, z); }
        public void Trees(int cellX, int cellZ, List<LandTree> into) { }
    }

    /// <summary>Shells as a war fires them: a tick every few, the waiting slumps done each tick.</summary>
    private static void Shell(Earth e, int many, double x, double z, double spread, float radius, int seed)
    {
        var d = new Dice((ulong)seed); for (var i = 0; i < many; i++) { if (i % 8 == 0) { e.Now++; e.Settle(); } e.Crater(x + d.Range(-1, 1) * spread, z + d.Range(-1, 1) * spread, radius); }
        for (var t = 0; t < 100 && e.SlumpsWaiting > 0; t++) { e.Now++; e.Settle(); }
    }

    private static (float Lowest, float Below) Under(Earth e, double x, double z, double half)
    {
        float lowest = 1e9f, below = 1e9f; for (var pz = z - half; pz <= z + half; pz += 0.5) for (var px = x - half; px <= x + half; px += 0.5) { var h = e.Height(px, pz); lowest = MathF.Min(lowest, h); below = MathF.Min(below, h - e.Floor(px, pz)); }
        return (lowest, below);
    }

    [Fact]
    public void HolesStopAtTheFloor()
    {
        var e = new Earth(new Hill()); Assert.Equal(-2.5f, e.Floor(500, 0), 2); Shell(e, 500, 500, 0, 2, 2.62f, 3);
        var (lowest, below) = Under(e, 500, 0, 14); Assert.True(below > -0.01f, $"{-below:F3} m below the floor"); Assert.True(lowest < -1.5f, $"the shelling hardly dug: lowest {lowest:F2}"); Assert.Equal(0, e.SlumpsWaiting);
    }

    [Fact]
    public void AHillKeepsWearingDown()
    {
        var e = new Earth(new Hill()); float Top() { var sum = 0f; var n = 0; for (var z = -4.0; z <= 4; z += 1) for (var x = -4.0; x <= 4; x += 1) { sum += e.Height(x, z); n++; } return sum / n; }
        var before = Top(); Shell(e, 2500, 0, 0, 7, 2.62f, 5); var after = Top(); var (_, below) = Under(e, 0, 0, 20);
        Assert.True(before - after > 3.5f, $"the top came down only {before - after:F2} m"); Assert.True(below > -0.01f, $"{-below:F3} m below the floor");
    }

    [Fact]
    public void TheFloorFollowsTheWarsReach()
    {
        // A crater dug before the war's numbers were handed over makes the floor map with the files' first numbers; it is made again once they are known.
        var e = new Earth(new Hill()); Assert.Equal(-2.5f, e.Floor(0, 0), 1); e.Rules = new BattleData.GroundData(LowReach: 0); Assert.True(e.Floor(0, 0) > 0, $"the floor stayed at {e.Floor(0, 0):F2}");
    }

    [Fact]
    public void TheFloorIsTheSameAfterLoading()
    {
        using var s = BattleSim.NewWar(3, new WarSetup(8000, 0, Squads: 0, Bugs: 0)); s.Step(); var crater = typeof(BattleSim).GetMethod("CraterAt", BindingFlags.NonPublic | BindingFlags.Instance)!;
        s.Building(s.War.Ours, out var ship); float x0 = ship.X - 260, z0 = ship.Z + 40; var d = new Dice(9); void Shell() => crater.Invoke(s, [x0 + d.Range(-6, 6), z0 + d.Range(-6, 6), 6.8f, MathF.Cbrt(6.8f), false, 0f]);
        for (var i = 0; i < 60; i++) { Shell(); if (i % 10 == 9) s.Step(); } for (var i = 0; i < 40; i++) s.Step();
        for (var i = 0; i < 40; i++) Shell(); Assert.True(s.Earth.SlumpsWaiting > 0, "a barrage in one tick leaves slumps waiting"); Assert.True(s.Earth.HasLow);
        var places = new List<(double X, double Z)>(); for (var i = 0; i < 40; i++) places.Add((d.Range(-7000, 7000), d.Range(-7000, 7000))); for (var i = 0; i < 30; i++) places.Add((x0 + d.Range(-9, 9), z0 + d.Range(-9, 9)));
        var floors = places.Select(p => s.Earth.Floor(p.X, p.Z)).ToArray();
        Directory.CreateDirectory(_folder); var file = Path.Combine(_folder, "ground.war"); WarSave.Take(s, new SaveInfo("test", "own", new DateTime(2026, 12, 5), 1, "", "test")).Write(file);
        using var l = WarSave.Load(file); for (var i = 0; i < 40; i++) { s.Step(); l.Step(); } Assert.Equal(0, s.Earth.SlumpsWaiting); Assert.True(l.Earth.HasLow);
        for (var i = 0; i < places.Count; i++) { Assert.Equal(floors[i], l.Earth.Floor(places[i].X, places[i].Z), 3); if (i >= 40) Assert.Equal(s.Earth.Height(places[i].X, places[i].Z), l.Earth.Height(places[i].X, places[i].Z), 3); }
        Assert.Contains(places[40..], p => l.Earth.Height(p.X, p.Z) < l.Earth.Base(p.X, p.Z) - 0.5f);
    }
}
