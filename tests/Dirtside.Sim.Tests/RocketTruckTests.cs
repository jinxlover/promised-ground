using System.Numerics;
using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>Build 5, item 20 (the sower track): does-it-crash-or-break checks for the Sower, the unguided rocket truck. A full ripple fires 16 rockets a quarter second apart and they burst
/// inside the oval; it refuses unsettled, moving, too near and too far; it reloads only from a stocked supply or repair depot; Hold stops its scoot; six Sowers rippling together never
/// overflow the rocket or fire lists. Nothing here is about balance.</summary>
public class RocketTruckTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static object Field(object o, string name) => o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object[] args) => o.GetType().GetMethod(name, Any)!.Invoke(o, args);
    private static BattleSim War(params (string, float)[] changed) => BattleSim.NewWar(9, new WarSetup(Half: 800, Apart: 1200, Squads: 1, Bugs: 60),
        BattleNumbers.Own(0, 0).Make(changed.Append(("war.start.workers", 40)).Append(("war.population.shipBeds", 400)) /* v0.1.5: beds for six Sowers' crews (the population cap, v0.1.2) */.DistinctBy(c => c.Item1).ToDictionary(c => c.Item1, c => c.Item2)), 2);
    private static string Doing(BattleSim s, int group) { var g = new GroupInfo[512]; var n = s.CopyGroups(g); for (var k = 0; k < n; k++) if (g[k].Number == group) return g[k].Doing; return "?"; }
    private static int FirstTruck(BattleSim s) => (int)typeof(BattleSim).GetProperty("FirstTruck", Any)!.GetValue(s)!;

    /// <summary>Raises <paramref name="many"/> Sowers at a gun works beside the ship (their crews from idle workers) and lets them get aboard; their truck places.</summary>
    private static List<int> Raise(BattleSim s, int many)
    {
        for (var t = 0; t < 20; t++) s.Step(); Assert.True(s.Building(s.War.Ours, out var ship)); var works = (Structure)Call(s, "Place", WarTests.Kind(s, "gun_works"), ship.X - 70, ship.Z - 80, 0f, 1f)!;
        works.Recipe = s.Recipes.First(r => r.Shown == "Sower").Number; var w = Field(s, "_w"); var rides = (BattleSim.Ride[])Field(w, "Rides"); var got = new List<int>();
        for (var k = 0; k < many; k++) { Call(s, "RaiseArmed", works); for (var t = 0; t < 4; t++) s.Step(); }
        for (var t = 0; t < 40; t++) s.Step();
        for (var t = 0; t < rides.Length; t++) if (rides[t].Armed && rides[t].Lift != BattleSim.Lift.None) got.Add(t);
        Assert.True(got.Count == many, $"{got.Count} of {many} Sowers were raised: {works.Why}"); return got;
    }

    /// <summary>Turns the truck at place t to face the middle of the map and returns a spot <paramref name="metres"/> ahead of its rack.</summary>
    private static Vector2 Ahead(BattleSim s, int t, float metres)
    {
        var b = (Body[])Field(s, "_b"); var i = FirstTruck(s) + t; var yaw = MathF.Atan2(-b[i].X, -b[i].Z); b[i].Yaw = b[i].AimYaw = yaw; b[i].VX = b[i].VZ = 0;
        float bx = b[i].X - MathF.Sin(yaw) * BattleSim.RackBack, bz = b[i].Z - MathF.Cos(yaw) * BattleSim.RackBack; return new Vector2(bx + MathF.Sin(yaw) * metres, bz + MathF.Cos(yaw) * metres);
    }

    [Fact]
    public void AFullRippleFires16AQuarterSecondApartAndLandsInsideTheOval()
    {
        using var s = War(("war.start.iron", 4000)); var t0 = Raise(s, 1)[0]; var w = Field(s, "_w"); var rides = (BattleSim.Ride[])Field(w, "Rides"); var d = s.Data.RocketTruck;
        Assert.Equal(d.Rockets, rides[t0].RocketsLeft); var aim = Ahead(s, t0, 500); s.Give(new Order(OrderKind.FireMission, rides[t0].Squad, aim.X, aim.Y, aim.X, aim.Y)); var tb = (Body[])Field(s, "_b"); var ti = FirstTruck(s) + t0;
        var from = new Vector2(tb[ti].X - MathF.Sin(tb[ti].Yaw) * BattleSim.RackBack, tb[ti].Z - MathF.Cos(tb[ti].Yaw) * BattleSim.RackBack);
        var shots = new List<long>(); var bursts = new List<Vector2>();
        for (var t = 0; t < 1400 && (shots.Count < 16 || bursts.Count < 16); t++)
        {
            s.Step(); foreach (var h in s.Happenings) { if (h.Kind == HappeningKind.Shot && h.What == BattleSim.SalvoShot) shots.Add(s.Tick); else if (h.Kind == HappeningKind.Blast && h.What == BattleSim.SalvoRocket) bursts.Add(new Vector2((float)h.X, (float)h.Z)); }
        }
        Assert.True(shots.Count == 16, $"{shots.Count} rockets left the rack, not 16 (it says: {Doing(s, rides[t0].Squad)})");
        for (var k = 1; k < shots.Count; k++) Assert.True(shots[k] - shots[k - 1] == (int)MathF.Round(d.Ripple * ISimView.TicksPerSecond), $"rockets {k} and {k + 1} left {shots[k] - shots[k - 1]} ticks apart");
        Assert.Equal(16, bursts.Count); var way = Vector2.Normalize(aim - from); var side = new Vector2(way.Y, -way.X); // as it stood when it fired (it drives off afterwards)
        foreach (var p in bursts)
        {
            var off = p - aim; float along = Vector2.Dot(off, way) / (d.SpreadLong * 500 * 1.1f + 3), across = Vector2.Dot(off, side) / (d.SpreadWide * 500 * 1.1f + 3);
            Assert.True(along * along + across * across <= 1, $"a rocket burst at {p} ({Vector2.Dot(off, way):0} m along, {Vector2.Dot(off, side):0} m across), outside the oval round {aim}");
        }
        Assert.Equal(0, rides[t0].RocketsLeft); Assert.True(s.FiresBurning > 0, "its bursts left no fire");
    }

    [Fact]
    public void ItWontFireUnsettledMovingTooNearOrTooFar()
    {
        using var s = War(("war.start.iron", 4000)); var t0 = Raise(s, 1)[0]; var w = Field(s, "_w"); var rides = (BattleSim.Ride[])Field(w, "Rides"); var i = FirstTruck(s) + t0;
        string Why(Vector2 p) => (string)Call(s, "SowerWhy", i, p.X, p.Y)!;
        rides[t0].Legs = 0; Assert.Equal("Settling", Why(Ahead(s, t0, 500))); // legs up: it settles first
        rides[t0].Legs = 2; Assert.StartsWith("Too near", Why(Ahead(s, t0, 100))); Assert.StartsWith("Too far", Why(Ahead(s, t0, 960)));
        var b = (Body[])Field(s, "_b"); var ahead = Ahead(s, t0, 500); b[i].VX = 3; Assert.StartsWith("Stop to fire", Why(ahead)); /* v0.1.5: the words since v0.1.4 */ b[i].VX = 0;
        // Ordered to fire too far, too near: nothing leaves the rack and the order ends.
        foreach (var metres in (float[])[80, 1200])
        {
            var p = Ahead(s, t0, metres); s.Give(new Order(OrderKind.FireMission, rides[t0].Squad, p.X, p.Y, p.X, p.Y)); var left = rides[t0].RocketsLeft;
            for (var t = 0; t < 200; t++) { s.Step(); foreach (var h in s.Happenings) Assert.False(h.Kind == HappeningKind.Shot && h.What == BattleSim.SalvoShot, $"it fired at {metres} m"); }
            Assert.Equal(left, rides[t0].RocketsLeft); Assert.False(rides[t0].Mission, $"the order to fire at {metres} m never ended");
        }
    }

    [Fact]
    public void ItReloadsOnlyFromAStockedSupplyOrRepairDepot()
    {
        using var s = War(("war.start.iron", 4000)); var t0 = Raise(s, 1)[0]; var w = Field(s, "_w"); var rides = (BattleSim.Ride[])Field(w, "Rides"); var i = FirstTruck(s) + t0; var b = (Body[])Field(s, "_b");
        s.Give(new Order(OrderKind.Hold, rides[t0].Squad, b[i].X, b[i].Z)); rides[t0].RocketsLeft = 0; var ship = (Structure)Field(w, "Ship"); ship.Has[(int)Good.Rockets] = 200; // the ship never gives it rockets
        for (var t = 0; t < 400; t++) s.Step(); Assert.Equal(0, rides[t0].RocketsLeft);
        var depot = (Structure)Call(s, "Place", WarTests.Kind(s, "depot"), b[i].X + 14, b[i].Z, 0f, 1f)!; for (var t = 0; t < 200; t++) s.Step(); Assert.Equal(0, rides[t0].RocketsLeft); // an empty supply depot gives nothing
        depot.Has[(int)Good.Rockets] = 40; var reload = s.Data.RocketTruck.Reload; for (var t = 0; t < (reload + 4) * ISimView.TicksPerSecond && rides[t0].RocketsLeft < 16; t++) s.Step();
        Assert.Equal(16, rides[t0].RocketsLeft); Assert.Equal(24, depot.Has[(int)Good.Rockets]);
    }

    [Fact]
    public void HoldStopsItsScoot()
    {
        using var s = War(("war.start.iron", 4000)); var t0 = Raise(s, 1)[0]; var w = Field(s, "_w"); var rides = (BattleSim.Ride[])Field(w, "Rides"); var i = FirstTruck(s) + t0; var b = (Body[])Field(s, "_b");
        void Salvo() { var aim = Ahead(s, t0, 400); s.Give(new Order(OrderKind.FireMission, rides[t0].Squad, aim.X, aim.Y, aim.X, aim.Y)); for (var t = 0; t < 900 && (rides[t0].Mission || rides[t0].Left > 0); t++) s.Step(); Assert.False(rides[t0].Mission, "the salvo never ended"); }
        s.Give(new Order(OrderKind.Hold, rides[t0].Squad, b[i].X, b[i].Z)); for (var t = 0; t < 20; t++) s.Step(); rides[t0].RocketsLeft = 8; Salvo(); var at = new Vector2(b[i].X, b[i].Z);
        for (var t = 0; t < 300; t++) s.Step(); Assert.Equal(0, rides[t0].Shells); Assert.True(rides[t0].Legs == 2, $"under Hold its legs came up ({rides[t0].Legs})"); Assert.True(Vector2.Distance(at, new Vector2(b[i].X, b[i].Z)) < 1, "under Hold it drove off after firing");
        s.Give(new Order(OrderKind.Stop, rides[t0].Squad)); for (var t = 0; t < 20; t++) s.Step(); rides[t0].RocketsLeft = 16; rides[t0].Legs = 2; Salvo(); // not held: it scoots
        Assert.Equal(1, rides[t0].Shells); at = new Vector2(b[i].X, b[i].Z); for (var t = 0; t < 600; t++) s.Step(); var off = Vector2.Distance(at, new Vector2(b[i].X, b[i].Z));
        // v0.1.5: beside the ship it waits for the men in its way (drive: it never runs our men down) and turns before it goes, so in 30 s it may not be 20 m off yet; still moving off counts.
        Assert.True(off > 20 || rides[t0].Shells == 1, $"left alone it neither moved off after firing nor is still trying to ({off:0.0} m, \"{Doing(s, rides[t0].Squad)}\")");
    }

    [Fact]
    public void SixSowersRipplingNeverOverflowTheRocketOrFireLists()
    {
        using var s = War(("war.start.iron", 4000)); var got = Raise(s, 6); var w = Field(s, "_w"); var rides = (BattleSim.Ride[])Field(w, "Rides"); var most = 0; var fires = 0;
        var b = (Body[])Field(s, "_b"); var q = (Squad[])Field(s, "_squads"); var first = FirstTruck(s); var n = 0; // six in a row, 20 m apart, so they don't shove each other round
        foreach (var t in got) { var i = first + t; float x = b[first + got[0]].X + 20 * n++, z = b[first + got[0]].Z; b[i].X = x; b[i].Z = z; b[i].VX = b[i].VZ = 0; s.Give(new Order(OrderKind.Hold, rides[t].Squad, x, z)); }
        for (var t = 0; t < 40; t++) s.Step();
        foreach (var t in got) { var aim = Ahead(s, t, 450); s.Give(new Order(OrderKind.FireMission, rides[t].Squad, aim.X, aim.Y, aim.X, aim.Y)); }
        for (var t = 0; t < 1600 && (got.Any(k => rides[k].RocketsLeft > 0 || rides[k].Mission) || s.RocketsFlying > 0); t++) { s.Step(); most = Math.Max(most, s.RocketsFlying); fires = Math.Max(fires, s.FiresBurning); }
        Assert.All(got, k => Assert.True(rides[k].RocketsLeft == 0, $"Sower {k} kept {rides[k].RocketsLeft} rockets: {Doing(s, rides[k].Squad)}, legs {rides[k].Legs}")); Assert.Equal(0, s.RocketsLost); Assert.Equal(0, s.FiresLost); Assert.True(most >= 48, $"at most {most} rockets were up at once"); Assert.True(fires >= 48, $"at most {fires} fires burnt at once"); Assert.True(fires <= 256);
    }
}
