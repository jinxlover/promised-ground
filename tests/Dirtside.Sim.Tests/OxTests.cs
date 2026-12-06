using System.Numerics;
using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;
using Dirtside.Sim.Save;

namespace Dirtside.Sim.Tests;

/// <summary>Build 4, the battle tank, the Ox (ox track): does-it-crash-or-break checks only. The gun works makes it only once "Research: battle tank" is known; a driven Ox moves and its
/// round bursts (a Blast) where it meets the ground; with no shells it refuses and says so; a war with an Ox saves and loads. Nothing here is about balance.</summary>
public class OxTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static object Field(object o, string name) => o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object[] args) => o.GetType().GetMethod(name, Any)!.Invoke(o, args);
    private static BattleSim War() => BattleSim.NewWar(9, new WarSetup(Half: 800, Apart: 1200, Squads: 3, Bugs: 100), BattleNumbers.Own(0, 0).Make(new Dictionary<string, float> { ["war.start.iron"] = 4000 }), 2);

    /// <summary>A gun works beside the ship, set to make the Ox if the rules let it, and the Ox raised from it when <paramref name="known"/>. The ride's place, or -1.</summary>
    private static (int Ride, object Works) Raise(BattleSim s, bool known)
    {
        for (var t = 0; t < 20; t++) s.Step(); var w = Field(s, "_w"); if (known) ((HashSet<string>)Field(w, "Known")).Add("tanks");
        Assert.True(s.Building(s.War.Ours, out var ship)); var works = Call(s, "Place", s.BuildingKinds.First(k => k.Name == "gun_works").Number, ship.X - 70, ship.Z - 80, 0f, 1f)!;
        var ox = s.Recipes.First(r => r.Shown == "Battle tank (Ox)").Number; s.Give(new Order(OrderKind.Switch, (int)works.GetType().GetField("Number", Any)!.GetValue(works)!, What: ox)); s.Step();
        if (!known) { Assert.NotEqual(ox, (int)works.GetType().GetField("Recipe", Any)!.GetValue(works)!); return (-1, works); } // the works won't take the recipe before the research
        Assert.Equal(ox, (int)works.GetType().GetField("Recipe", Any)!.GetValue(works)!);
        Assert.Equal("", (string)Call(s, "VehicleWhyNot", "ox")!); Call(s, "RaiseVehicle", works); for (var t = 0; t < 30; t++) s.Step();
        var rides = (BattleSim.Ride[])Field(w, "Rides"); return (Array.FindIndex(rides, r => r.BattleTank && r.Lift != BattleSim.Lift.None), works);
    }

    private static int Hull(BattleSim s, int ride) => (int)typeof(BattleSim).GetProperty("FirstTruck", Any)!.GetValue(s)! + ride;

    [Fact]
    public void TheGunWorksMakesTheOxOnlyAfterTheResearch()
    {
        using (var before = War()) Raise(before, false);
        using var s = War(); var (t0, _) = Raise(s, true); Assert.True(t0 >= 0, "no Ox was raised");
        var b = (Body[])Field(s, "_b"); var hull = Hull(s, t0); Assert.Equal("battle_tank", s.Kinds[b[hull].Kind].Name);
        var rides = (BattleSim.Ride[])Field(Field(s, "_w"), "Rides"); Assert.True(rides[t0].Shells > 0);
        Assert.Contains(b, m => m.Riding && m.Carrier == hull && m.Able); // its crew got on
        var g = new GroupInfo[256]; var n = s.CopyGroups(g); Assert.Contains(g[..n], x => x.Number == rides[t0].Squad && x.Kind == GroupKind.Vehicle);
    }

    [Fact]
    public void ADrivenOxMovesItsRoundBurstsAndWithoutShellsItRefuses()
    {
        using var s = War(); var (t0, _) = Raise(s, true); Assert.True(t0 >= 0, "no Ox was raised");
        var b = (Body[])Field(s, "_b"); var rides = (BattleSim.Ride[])Field(Field(s, "_w"), "Rides"); var hull = Hull(s, t0); var id = b[hull].Id; var yaw = b[hull].Yaw;
        Steer Hands(Vector2 move, float pitch, SteerKeys keys) => new(id, move, yaw, pitch, keys, 0, 0, 1);
        float x0 = b[hull].X, z0 = b[hull].Z; for (var t = 0; t < 80; t++) { s.Steer(Hands(new Vector2(0, 1), 0, SteerKeys.None)); s.Step(); }
        Assert.Equal(id, s.Steering().Body); Assert.True(Vector2.Distance(new(x0, z0), new(b[hull].X, b[hull].Z)) > 3, "W didn't move it");
        // Stopped: the gun dips until the round meets the ground some way ahead, then one pull fires one round, heard (Cannon) and bursting (Blast) ahead of it.
        const float Dip = -0.04f; for (var t = 0; t < 120; t++) { s.Steer(Hands(Vector2.Zero, Dip, SteerKeys.None)); s.Step(); }
        var shells = rides[t0].Shells; float hx = b[hull].X, hz = b[hull].Z; var ahead = new Vector2(MathF.Sin(b[hull].AimYaw), MathF.Cos(b[hull].AimYaw)); var cannon = false; var burst = false;
        s.Steer(Hands(Vector2.Zero, Dip, SteerKeys.Fire)); s.Step(); foreach (var h in s.Happenings) cannon |= h.Kind == HappeningKind.Cannon && h.Body == id;
        Assert.True(cannon, $"the pull didn't fire: {s.Steering().Word}"); Assert.Equal(shells - 1, rides[t0].Shells);
        for (var t = 0; t < 40 && !burst; t++) { s.Steer(Hands(Vector2.Zero, Dip, SteerKeys.None)); s.Step(); foreach (var h in s.Happenings) if (h.Kind == HappeningKind.Blast && Vector2.Dot(new Vector2((float)h.X - hx, (float)h.Z - hz), ahead) > 10) burst = true; }
        Assert.True(burst, "its round didn't burst ahead of it");
        // No shells: the pull does nothing, and it says why.
        rides[t0].Shells = 0; for (var t = 0; t < 200; t++) { s.Steer(Hands(Vector2.Zero, Dip, (t & 1) == 0 ? SteerKeys.Fire : SteerKeys.None)); s.Step(); foreach (var h in s.Happenings) Assert.False(h.Kind == HappeningKind.Cannon && h.Body == id, "it fired with no shells"); }
        Assert.Equal("No shells", s.Steering().Word); Assert.Equal(0, rides[t0].Shells);
    }

    [Fact]
    public void AWarWithAnOxSavesAndLoads()
    {
        using var s = War(); var (t0, _) = Raise(s, true); Assert.True(t0 >= 0, "no Ox was raised");
        var rides = (BattleSim.Ride[])Field(Field(s, "_w"), "Rides"); rides[t0].Shells = 17; rides[t0].Target = -1; for (var t = 0; t < 40; t++) s.Step();
        var file = Path.Combine(Path.GetTempPath(), $"dirtside ox {Guid.NewGuid():N}.war"); WarSave.Take(s, new SaveInfo("test", "own", new DateTime(2026, 12, 5), 1, "", "test")).Write(file);
        try
        {
            using var back = WarSave.Load(file, 2); var again = (BattleSim.Ride[])Field(Field(back, "_w"), "Rides");
            Assert.True(again[t0].BattleTank && again[t0].Lift != BattleSim.Lift.None, "the Ox was not loaded"); Assert.Equal(rides[t0].Shells, again[t0].Shells);
            var b = (Body[])Field(back, "_b"); Assert.Equal("battle_tank", back.Kinds[b[Hull(back, t0)].Kind].Name);
            for (var t = 0; t < 100; t++) back.Step(); Assert.Equal(-1, back.Steering().Body);
        }
        finally { File.Delete(file); }
    }
}
