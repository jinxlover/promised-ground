using System.Numerics;
using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;
using Dirtside.Sim.Save;

namespace Dirtside.Sim.Tests;

/// <summary>Build 4, direct control and the howitzer tank (steer-rules track): does-it-crash-or-break checks only (L-direct-control.md section 5, items 1-4, and no allocation).
/// A man walks where the hands push him; he fires where they aim and reloads; when he falls the hand moves on, then ends; a load starts with nobody driven; the howitzer tank refuses
/// too near, too far and moving, fires once stopped, and takes shells back at a store. Nothing here is about balance.</summary>
public class SteerTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static object Field(object o, string name) => o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object[] args) => o.GetType().GetMethod(name, Any)!.Invoke(o, args);
    private static BattleSim Battle() => new(new BattleSetup(3, 120, 40, BattleField.Barrows(3), 2) { Gathered = true });
    private static BattleSim War(params (string, float)[] changed) => BattleSim.NewWar(9, new WarSetup(Half: 800, Apart: 1200, Squads: 3, Bugs: 100),
        BattleNumbers.Own(0, 0).Make(changed.ToDictionary(c => c.Item1, c => c.Item2)), 2);

    /// <summary>A rifleman of ours, able, on foot.</summary>
    private static int Rifleman(BattleSim s) { var b = (Body[])Field(s, "_b"); for (var i = 0; i < b.Length; i++) if (b[i].Side == Side.Humans && b[i].Role == Role.Rifleman && b[i].Able && !b[i].Riding && b[i].Within < 0 && !b[i].Gone) return i; throw new InvalidOperationException("no rifleman"); }

    /// <summary>The man out of the trench (Vault), then away from the bugs.</summary>
    private static float OutAndAway(BattleSim s, int i)
    {
        var b = (Body[])Field(s, "_b"); var id = b[i].Id; float bx = 0, bz = 0; var n = 0; foreach (var x in b) if (x.Side == Side.Bugs && !x.Gone && x.Alive) { bx += x.X; bz += x.Z; n++; }
        var yaw = n == 0 ? 0 : MathF.Atan2(b[i].X - bx / n, b[i].Z - bz / n);
        if (b[i].InTrench) { s.Steer(new Steer(id, Vector2.Zero, yaw, 0, SteerKeys.Vault, 0, 0, 1)); s.Step(); for (var t = 0; t < 60; t++) { s.Steer(new Steer(id, Vector2.Zero, yaw, 0, SteerKeys.None, 0, 0, 1)); s.Step(); } }
        Assert.False(b[i].InTrench, "Vault didn't take him out of the trench");
        return yaw;
    }

    [Fact]
    public void ADrivenManWalksWhereTheHandsPushAndAnUnknownBodyIsRefused()
    {
        using var s = Battle(); for (var t = 0; t < 20; t++) s.Step(); var b = (Body[])Field(s, "_b"); var i = Rifleman(s); var id = b[i].Id;
        s.Steer(new Steer(987654, Vector2.Zero, 0, 0, SteerKeys.None, 0, 0, 1)); Assert.Equal(-1, s.Steering().Body); Assert.False(string.IsNullOrEmpty(s.Steering().Why)); s.Step();
        var bug = Array.FindIndex(b, x => x.Side == Side.Bugs); s.Steer(new Steer(b[bug].Id, Vector2.Zero, 0, 0, SteerKeys.None, 0, 0, 1)); Assert.Equal(-1, s.Steering().Body); s.Step();
        var yaw = OutAndAway(s, i); Assert.Equal(id, s.Steering().Body);
        float x0 = b[i].X, z0 = b[i].Z; for (var t = 0; t < 40; t++) { s.Steer(new Steer(id, new Vector2(0, 1), yaw, 0, SteerKeys.None, 0, 0, 1)); s.Step(); }
        float dx = b[i].X - x0, dz = b[i].Z - z0; var along = dx * MathF.Sin(yaw) + dz * MathF.Cos(yaw); var walk = s.Kinds[b[i].Kind].Name == "soldier_rifle" ? 1.7f : 1.6f;
        Assert.True(along > walk * 2 * 0.4f && along < walk * 2 * 2, $"two seconds of walking forward took him {along:0.00} m along the way he faces (walk {walk} m/s)");
        s.Steer(new Steer(-1, Vector2.Zero, 0, 0, SteerKeys.None, 0, 0, 0)); Assert.Equal(-1, s.Steering().Body); for (var t = 0; t < 10; t++) s.Step(); // let go: nothing throws
    }

    [Fact]
    public void ADrivenManFiresWhereHeAimsAndReloads()
    {
        using var s = Battle(); for (var t = 0; t < 20; t++) s.Step(); s.Do(new Cheat(CheatKind.FreezeBugs, 1)); s.Do(new Cheat(CheatKind.TheirsLive, 1));
        var b = (Body[])Field(s, "_b"); var i = Rifleman(s); var id = b[i].Id; var yaw = OutAndAway(s, i);
        var bug = Array.FindIndex(b, x => x.Side == Side.Bugs && x.Alive && !x.Gone && x.Kind == BattleSim.Hurrier); Assert.True(bug >= 0, "no Blade bug");
        b[bug].X = b[i].X + MathF.Sin(yaw) * 30; b[bug].Z = b[i].Z + MathF.Cos(yaw) * 30; b[bug].VX = b[bug].VZ = 0; b[bug].InTrench = false; b[bug].Node = -1; var bugId = b[bug].Id;
        var feet = (Footing)Field(s, "_g"); var pitch = MathF.Atan2(feet.Walk(b[bug].X, b[bug].Z) + 0.6f - (feet.Walk(b[i].X, b[i].Z) + 1.35f), 30); // as the rules stand them
        int Hits(float aim) { var hits = 0; for (var t = 0; t < 80; t++) { s.Steer(new Steer(id, Vector2.Zero, aim, pitch, t % 2 == 0 ? SteerKeys.Fire : SteerKeys.None, 0, 0, 1)); s.Step(); foreach (var h in s.Happenings) if (h.Kind == HappeningKind.Hit && h.Body == bugId && h.Other == id) hits++; } return hits; }
        var before = b[i].Rounds + b[i].Mags * 30; var on = Hits(yaw); var snap = (Snap[])Field(s, "_s"); Assert.True(on > 0, $"80 ticks of pulling the trigger at a bug 30 m ahead: {on} hits, rounds {b[i].Rounds}; bug {s.Describe(bugId)} foot {snap[bug].Foot:0.00} head {snap[bug].Head:0.00} gone {snap[bug].Gone}; man {s.Describe(id)} ground {s.Ground(b[i].X, b[i].Z):0.00} pitch {pitch:0.000} press {b[i].Press:0.00} nerve {b[i].Nerve:0}; shots {s.Tally.Shots}");
        Assert.True(b[i].Rounds + b[i].Mags * 30 < before, "no round left the rifle");
        var off = Hits(yaw + MathF.PI / 2); Assert.Equal(0, off);
        b[i].Rounds = 0; var mags = b[i].Mags; Assert.True(mags > 0); s.Steer(new Steer(id, Vector2.Zero, yaw, pitch, SteerKeys.Fire, 0, 0, 1)); s.Step();
        Assert.True(b[i].Reload > 0, "an empty rifle with the trigger held doesn't reload");
        for (var t = 0; t < 200 && b[i].Rounds == 0; t++) { s.Steer(new Steer(id, Vector2.Zero, yaw, pitch, SteerKeys.None, 0, 0, 1)); s.Step(); }
        Assert.Equal(30, b[i].Rounds); Assert.Equal(mags - 1, b[i].Mags);
    }

    [Fact]
    public void WhenTheDrivenManFallsTheHandMovesOnThenEndsAndALoadStartsWithNobody()
    {
        using var s = War(); for (var t = 0; t < 20; t++) s.Step(); var b = (Body[])Field(s, "_b"); var squads = (Squad[])Field(s, "_squads");
        var q = squads.First(x => x.Trade == Trade.Soldiers && x.Able > 0 && Enumerable.Range(x.First, x.Count).Count(m => b[m].Able) >= 3);
        // The commander has it; the hands take it back, and the commander can't have it while it is driven.
        s.Give(new Order(OrderKind.Auto, q.I, What: 1)); Assert.True(q.Aide > 0, "the commander didn't take the squad");
        var first = Enumerable.Range(q.First, q.Count).First(m => b[m].Able && !b[m].Riding && b[m].Within < 0); s.Steer(new Steer(b[first].Id, Vector2.Zero, 0, 0, SteerKeys.None, 0, 0, 1));
        Assert.Equal(b[first].Id, s.Steering().Body); Assert.Equal(0, q.Aide); s.Give(new Order(OrderKind.Auto, q.I, What: 1)); Assert.Equal(0, q.Aide);
        s.Step(); Call(s, "Kill", first, Vector3.Zero, 0f, 0f, (ushort)0); s.Steer(new Steer(b[first].Id, Vector2.Zero, 0, 0, SteerKeys.None, 0, 0, 1)); s.Step(); s.Step();
        var now = s.Steering(); Assert.True(now.Body >= 0 && now.Body != b[first].Id && now.Able, $"the hand didn't move on: {now}");
        Assert.Contains(now.Body, Enumerable.Range(q.First, q.Count).Select(m => b[m].Id));
        for (var m = q.First; m < q.First + q.Count; m++) if (b[m].Able) Call(s, "Kill", m, Vector3.Zero, 0f, 0f, (ushort)0);
        for (var t = 0; t < 3; t++) { s.Steer(new Steer(b[first].Id, Vector2.Zero, 0, 0, SteerKeys.Fire, 0, 0, 1)); s.Step(); }
        Assert.Equal(-1, s.Steering().Body); Assert.Equal("Nobody left to drive", s.Steering().Why);

        // Saved while a man of another squad is driven: the loaded war has nobody driven.
        var other = squads.First(x => x.Trade == Trade.Soldiers && x.Able > 0 && x.I != q.I); var man = Enumerable.Range(other.First, other.Count).First(m => b[m].Able && !b[m].Riding && b[m].Within < 0);
        s.Steer(new Steer(b[man].Id, new Vector2(0, 1), 0, 0, SteerKeys.Sprint, 0, 0, 1)); s.Step(); Assert.Equal(b[man].Id, s.Steering().Body);
        var file = Path.Combine(Path.GetTempPath(), $"dirtside steer {Guid.NewGuid():N}.war"); WarSave.Take(s, new SaveInfo("test", "own", new DateTime(2026, 12, 5), 1, "", "test")).Write(file);
        using (var back = WarSave.Load(file, 2)) { Assert.Equal(SteerNow.Nobody, back.Steering()); for (var t = 0; t < 20; t++) back.Step(); Assert.Equal(-1, back.Steering().Body); }
        File.Delete(file);
    }

    [Fact]
    public void TheHowitzerTankRefusesWithAReasonFiresStoppedAndTakesShellsBack()
    {
        using var s = War(("war.start.iron", 4000)); for (var t = 0; t < 20; t++) s.Step(); var w = Field(s, "_w"); ((HashSet<string>)Field(w, "Known")).Add("howitzer_tank");
        Assert.True(s.Building(s.War.Ours, out var ship)); var kinds = s.BuildingKinds; var works = Call(s, "Place", kinds.First(k => k.Name == "gun_works").Number, ship.X - 70, ship.Z - 80, 0f, 1f)!;
        works.GetType().GetField("Recipe", Any)!.SetValue(works, s.Recipes.First(r => r.Shown == "Howitzer tank").Number);
        Assert.Equal("", (string)Call(s, "VehicleWhyNot", "howitzer_tank")!); Call(s, "RaiseGunTank", works); for (var t = 0; t < 30; t++) s.Step();
        var b = (Body[])Field(s, "_b"); var rides = (BattleSim.Ride[])Field(w, "Rides"); var t0 = Array.FindIndex(rides, r => r.GunTank && r.Lift != BattleSim.Lift.None); Assert.True(t0 >= 0, "no howitzer tank was raised");
        var hull = (int)typeof(BattleSim).GetProperty("FirstTruck", Any)!.GetValue(s)! + t0; var id = b[hull].Id; var g = new GroupInfo[256]; var n = s.CopyGroups(g);
        Assert.Contains(g[..n], x => x.Number == rides[t0].Squad && x.Kind == GroupKind.Vehicle);
        float hx = b[hull].X, hz = b[hull].Z, way = hx > 0 ? -1 : 1; Steer Aim(float d, Vector2 move, SteerKeys keys) => new(id, move, 0, 0, keys, hx + way * d, hz, 3);
        s.Steer(Aim(50, Vector2.Zero, SteerKeys.Fire)); s.Step(); Assert.StartsWith("Too near", s.Steering().Word);
        s.Steer(Aim(900, Vector2.Zero, SteerKeys.Fire)); s.Step(); Assert.StartsWith("Too far", s.Steering().Word);
        var shells = rides[t0].Shells; Assert.True(shells > 0);
        for (var t = 0; t < 30; t++) { s.Steer(Aim(300, new Vector2(0, 1), SteerKeys.Fire)); s.Step(); } Assert.StartsWith("Stop to fire", s.Steering().Word); /* v0.1.5: the words since v0.1.4 */ Assert.Equal(shells, rides[t0].Shells);
        hx = b[hull].X; hz = b[hull].Z; var fired = -1; var words = new HashSet<string>();
        for (var t = 0; t < 600 && fired < 0; t++) { s.Steer(Aim(300, Vector2.Zero, SteerKeys.Fire)); s.Step(); words.Add(s.Steering().Word); if (rides[t0].Shells < shells) fired = t; }
        Assert.True(fired >= 0, $"stopped, aimed 300 m away, it never fired: {string.Join(", ", words)}"); Assert.Contains("Settling", words);
        var flight = 0.48f * MathF.Sqrt(300); var landed = false; for (var t = 0; t < (flight + 2) * 20 && !landed; t++) { s.Steer(Aim(300, Vector2.Zero, SteerKeys.None)); s.Step(); foreach (var h in s.Happenings) if (h.Kind == HappeningKind.Blast && Vector2.Distance(new((float)h.X, (float)h.Z), new(hx + way * 300, hz)) < 100) landed = true; }
        Assert.True(landed, "its shell didn't burst near where it aimed");

        // Let go, out of shells, near a store with shells: it fetches them.
        s.Steer(new Steer(-1, Vector2.Zero, 0, 0, SteerKeys.None, 0, 0, 0)); rides[t0].Shells = 0; var home = Field(w, "Ship"); ((int[])Field(home, "Has"))[(int)Good.Shells] = 40;
        for (var t = 0; t < 4000 && rides[t0].Shells == 0; t++) s.Step(); Assert.True(rides[t0].Shells > 0, "no shells came back");
    }

    [Fact]
    public void DrivingByHandAllocatesNothingEachTick()
    {
        using var s = Battle(); for (var t = 0; t < 20; t++) s.Step(); var b = (Body[])Field(s, "_b"); var i = Rifleman(s); var id = b[i].Id; var yaw = OutAndAway(s, i);
        var keys = new[] { SteerKeys.Fire, SteerKeys.None, SteerKeys.Sprint, SteerKeys.Crouch | SteerKeys.Fire, SteerKeys.Scope, SteerKeys.Reload };
        for (var t = 0; t < 60; t++) { s.Steer(new Steer(id, new Vector2(0.3f, 1), yaw + t * 0.01f, 0, keys[t % keys.Length], 0, 0, 1)); s.Step(); _ = s.Steering(); }
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var t = 0; t < 60; t++) { s.Steer(new Steer(id, new Vector2(-0.3f, 1), yaw - t * 0.01f, 0, keys[t % keys.Length], 0, 0, 1)); s.Step(); _ = s.Steering(); }
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Fact]
    public void TheDrivenBodyNeverCoasts()
    {
        // Far from the bugs a calm walker coasts 3 ticks in 4 (BattleSim.War.Quiet.cs) and would not answer the keys; the driven body must never coast.
        using var s = War(); for (var t = 0; t < 20; t++) s.Step(); var b = (Body[])Field(s, "_b"); var i = Rifleman(s); var id = b[i].Id;
        var coasts = typeof(BattleSim).GetMethod("Coasts", Any)!;
        bool Coasts() { b[i].InTrench = false; b[i].Threat = -1; b[i].Hurt = 0; b[i].Climb = 0; b[i].Stuck = 0; b[i].Broken = false; b[i].Act = Act.Walk; b[i].VX = 2; b[i].VZ = 0; return (bool)coasts.Invoke(s, [i, b[i]])!; }
        var free = false; for (var t = 0; t < 8 && !free; t++) { free = Coasts(); s.Step(); } Assert.True(free, "the calm walker never coasted: this check proves nothing here");
        s.Steer(new Steer(id, new Vector2(0, 1), 0, 0, SteerKeys.None, 0, 0, 1)); Assert.Equal(id, s.Steering().Body);
        for (var t = 0; t < 8; t++) { Assert.False(Coasts(), "the driven man coasted"); s.Steer(new Steer(id, new Vector2(0, 1), 0, 0, SteerKeys.None, 0, 0, 1)); s.Step(); }
    }
}
