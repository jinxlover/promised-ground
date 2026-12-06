using System.Numerics;
using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>Build 5, item 7 and critic C11 (the vehicles-wire track): does-it-crash-or-break checks for the rules' side of the truck model. A destroyed truck, Sower or Plough becomes a
/// wreck object that frees its truck place at once, and 80 deaths in a row never run out of places; 11 men told onto a truck climb in over the tailgate and get 11 different bench seats.
/// The picture's side (the sidecar's variants, the fall-back to boxes) is in Dirtside.Tests/TruckModelTests.cs. Nothing here is about balance.</summary>
public class TruckModelTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static object Field(object o, string name) => o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object[] args) => o.GetType().GetMethod(name, Any)!.Invoke(o, args);
    private static Body[] Bodies(BattleSim s) => (Body[])Field(s, "_b");
    private static BattleSim War() => BattleSim.NewWar(5, new WarSetup(Half: 600, Apart: 600, Squads: 1, Bugs: 0, Stock: 4), BattleNumbers.Own(0, 0).Make(new Dictionary<string, float> { ["war.start.engineers"] = 0 }));

    [Fact]
    public void A_dead_truck_becomes_a_wreck_frees_its_place_and_80_deaths_never_run_out_of_places()
    {
        using var s = War(); for (var t = 0; t < 20; t++) s.Step(); var b = Bodies(s); var first = (int)Call(s, "get_FirstTruck")!; var w = Field(s, "_w"); var wrecks = (Wreck[])Field(w, "Wrecks");
        Assert.True(s.Building(s.War.Ours, out var ship)); float x = ship.X - 60, z = ship.Z - 60; var made = new[] { "truck", "plough", "truck" }; var seen = new HashSet<WreckKind>();
        for (var n = 0; n < 80; n++)
        {
            Assert.True((bool)Call(s, "RaiseHand", Trade.Trucks, x + n % 8 * 9, z + n / 8 * 9, made[n % 3])!, $"death {n}: no truck place was free ({(int)Field(w, "WreckCount")} wrecks)");
            var i = Enumerable.Range(first, BattleSim.TruckSlots).Last(k => b[k].Act != Act.Dead && b[k].Role == Role.Driver && MathF.Abs(b[k].X - (x + n % 8 * 9)) < 0.5f && MathF.Abs(b[k].Z - (z + n / 8 * 9)) < 0.5f);
            if (n % 3 == 2) b[i].Shell = BattleSim.SowerShell; // a Sower's hull
            var before = (int)Field(w, "WreckCount"); Call(s, "Kill", i, Vector3.Zero, 0f, 0f); s.Step();
            Assert.True(b[i].Gone, $"death {n}: the dead truck still holds its place"); Assert.Equal(Math.Min(before + 1, WarState.MostWrecks), (int)Field(w, "WreckCount"));
            Assert.True((int)Call(s, "NextTruck")! >= 0 && (int)Call(s, "FreeTruck")! >= 0, $"death {n}: no place for the next truck");
        }
        var views = new WreckView[WarState.MostWrecks]; var shown = s.CopyWrecks(views); Assert.Equal(80, shown);
        foreach (var v in views.AsSpan(0, shown)) { seen.Add(v.Kind); Assert.True(float.IsFinite(v.X + v.Z + v.Yaw) && v.IronBack >= 0); }
        Assert.Contains(WreckKind.Truck, seen); Assert.Contains(WreckKind.Plough, seen); Assert.Contains(WreckKind.Sower, seen);
        Assert.Equal(80, wrecks.Count(r => r.Used)); for (var t = 0; t < 400; t++) s.Step(); Assert.Equal(80, (int)Field(w, "WreckCount")); // wrecks stay until cleared: they never rot
        Assert.True((int)Call(s, "ClearWreck", views[0].Number)! >= 0); Assert.Equal(79, (int)Field(w, "WreckCount")); Assert.Equal(-1, (int)Call(s, "ClearWreck", views[0].Number)!);
    }

    /// <summary>C4: a Plough taken with T drives on its tracks with its arm stowed and digs nothing, even standing on a line to dig.</summary>
    [Fact]
    public void A_driven_Plough_moves_and_digs_nothing()
    {
        using var s = War(); for (var t = 0; t < 20; t++) s.Step(); var w = Field(s, "_w"); var b = Bodies(s); var first = (int)Call(s, "get_FirstTruck")!;
        Call(s, "RaisePlough", (Structure)w.GetType().GetField("Ship")!.GetValue(w)!); for (var t = 0; t < 30; t++) s.Step();
        var rides = (BattleSim.Ride[])Field(w, "Rides"); var t0 = Array.FindIndex(rides, r => r.Plough && r.Lift != BattleSim.Lift.None); Assert.True(t0 >= 0, "no Plough was raised");
        var hull = first + t0; var id = b[hull].Id; var yaw = b[hull].Yaw;
        var place = typeof(BattleSim).GetMethod("Place", Any, [typeof(int), typeof(float), typeof(float), typeof(float), typeof(float)])!;
        var line = (Structure)place.Invoke(s, [s.Data.Buildings.ToList().FindIndex(k => k.Name == "trench_line"), b[hull].X, b[hull].Z, yaw, 0f])!; line.Long = 40;
        for (var t = 0; t < 20 * 20; t++) { s.Steer(new Steer(id, Vector2.Zero, yaw, 0, SteerKeys.None, 0, 0, 1)); s.Step(); }
        Assert.Equal(id, s.Steering().Body);
        Assert.True(line.Built <= 0 && line.Machine <= 0 && (line.Mach is null || line.Mach.All(m => m <= 0)), $"it dug while driven: {line.Built:P0}, machine {line.Machine}");
        float x0 = b[hull].X, z0 = b[hull].Z; for (var t = 0; t < 80; t++) { s.Steer(new Steer(id, new Vector2(0, 1), yaw, 0, SteerKeys.None, 0, 0, 1)); s.Step(); }
        Assert.True(Vector2.Distance(new(x0, z0), new(b[hull].X, b[hull].Z)) > 3, "W didn't move it");
    }

    [Fact]
    public void Eleven_men_board_over_the_tailgate_and_get_eleven_bench_seats()
    {
        using var s = War(); for (var t = 0; t < 40; t++) s.Step(); var b = Bodies(s); var first = (int)Call(s, "get_FirstTruck")!;
        var q = ((Squad[])Field(s, "_squads")).First(x => x.Able > 3 && x.Trade == Trade.Soldiers); var truck = Enumerable.Range(first, BattleSim.TruckSlots).First(i => b[i].Able && b[i].Role == Role.Driver);
        for (var i = q.First; i < q.First + q.Count; i++) { b[i].Hp = b[i].Full; } Assert.Equal(11, q.Count);
        s.Give(new Order(OrderKind.Move, q.I, b[truck].X, b[truck].Z, What: 2)); var men = Enumerable.Range(q.First, q.Count).Where(i => b[i].Able).ToArray(); Assert.Equal(11, men.Length);
        for (var t = 0; t < 20 * 120 && !men.All(i => b[i].Riding); t++) s.Step(); Assert.True(men.All(i => b[i].Riding && b[i].Carrier == truck), $"{men.Count(i => b[i].Riding)} of 11 climbed in");
        s.Step(); var yaw = b[truck].Yaw; var seats = new HashSet<(int, int)>();
        foreach (var i in men)
        {
            float dx = b[i].X - b[truck].X, dz = b[i].Z - b[truck].Z, ahead = dx * MathF.Sin(yaw) + dz * MathF.Cos(yaw), right = -dx * MathF.Cos(yaw) + dz * MathF.Sin(yaw);
            Assert.True(ahead is > -3.4f and < 0.4f && MathF.Abs(right) is > 0.5f and < 1.2f, $"man {i} (place {b[i].Slot}) sits {ahead:F2} m ahead and {right:F2} m right of the middle: not on a bench");
            Assert.Equal(Act.Ride, b[i].Act); seats.Add(((int)MathF.Round(ahead * 10), (int)MathF.Round(right * 10)));
        }
        Assert.Equal(11, seats.Count);
        var sim = s; Assert.All(Enumerable.Range(0, 11), k => Assert.True(((Vector2)Call(sim, "Bench", k)!).Y != 0)); // the 11 seats are on the benches; a twelfth stands between them
        Assert.Equal(0, ((Vector2)Call(sim, "Bench", 11)!).Y);
    }
}
