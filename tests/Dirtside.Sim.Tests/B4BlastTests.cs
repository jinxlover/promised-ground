using System.Numerics;
using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;
using Dirtside.Sim.Save;

namespace Dirtside.Sim.Tests;

/// <summary>Build 4, rockets and thrown bodies (blast-rules track): does-it-crash-or-break checks only. A rocket flies and bursts on the bug it was fired at; the back-blast hurts a
/// man behind the tube and not one beside it; a body in mid-air is saved and loaded and then lands; corpses thrown by a burst come down on the ground, not in a wall and not far
/// off. Nothing here is about balance.</summary>
public class B4BlastTests : IDisposable
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static object Field(object o, string name) => o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static BattleSim Battle() => new(new BattleSetup(3, 120, 40, BattleField.Barrows(3), 2) { Gathered = true });
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "dirtside blast tests", Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }

    /// <summary>The launcher of a squad, able, on foot, out of the trench and facing away from the bugs; and that way.</summary>
    private static (int I, float Yaw) Launcher(BattleSim s)
    {
        var b = (Body[])Field(s, "_b"); var i = Array.FindIndex(b, x => x.Side == Side.Humans && x.Role == Role.Launcher && x.Able && !x.Riding && x.Within < 0 && !x.Gone && x.Mounds > 0); Assert.True(i >= 0, "no launcher");
        float bx = 0, bz = 0; var n = 0; foreach (var x in b) if (x.Side == Side.Bugs && !x.Gone && x.Alive) { bx += x.X; bz += x.Z; n++; }
        var yaw = n == 0 ? 0 : MathF.Atan2(b[i].X - bx / n, b[i].Z - bz / n); var id = b[i].Id;
        s.Steer(new Steer(id, Vector2.Zero, yaw, 0, b[i].InTrench ? SteerKeys.Vault : SteerKeys.None, 0, 0, 1)); s.Step();
        for (var t = 0; t < 60; t++) { s.Steer(new Steer(id, Vector2.Zero, yaw, 0, SteerKeys.None, 0, 0, 1)); s.Step(); }
        Assert.False(b[i].InTrench, "Vault didn't take him out of the trench"); Assert.Equal(id, s.Steering().Body);
        s.Steer(new Steer(id, Vector2.Zero, yaw, 0, SteerKeys.NextWeapon, 0, 0, 1)); s.Step(); // the tube up
        return (i, yaw);
    }

    /// <summary>Puts body j at X, Z in the open, still.</summary>
    private static void Put(Body[] b, int j, float x, float z) { b[j].X = x; b[j].Z = z; b[j].VX = b[j].VZ = 0; b[j].InTrench = false; b[j].Node = -1; b[j].Within = -1; b[j].Where = 0; }

    [Fact]
    public void ARocketFliesAndBurstsOnTheBugItWasFiredAt()
    {
        using var s = Battle(); for (var t = 0; t < 20; t++) s.Step(); s.Do(new Cheat(CheatKind.FreezeBugs, 1));
        var b = (Body[])Field(s, "_b"); var feet = (Footing)Field(s, "_g"); var (i, yaw) = Launcher(s); var id = b[i].Id;
        var bug = Array.FindIndex(b, x => x.Side == Side.Bugs && x.Alive && !x.Gone && x.Kind == BattleSim.Shoveller); Assert.True(bug >= 0, "no Shield bug");
        Put(b, bug, b[i].X + MathF.Sin(yaw) * 50, b[i].Z + MathF.Cos(yaw) * 50); var bugId = b[bug].Id; s.Steer(new Steer(id, Vector2.Zero, yaw, 0, SteerKeys.None, 0, 0, 1)); s.Step();
        var pitch = MathF.Atan2(feet.Walk(b[bug].X, b[bug].Z) + 0.8f - (feet.Walk(b[i].X, b[i].Z) + 1.35f), 50);
        s.Steer(new Steer(id, Vector2.Zero, yaw, pitch, SteerKeys.Fire, 0, 0, 1)); s.Step();
        Assert.Contains(s.Happenings.ToArray(), h => h.Kind == HappeningKind.Shot && h.Body == id && h.What == 2); Assert.Equal(1, s.RocketsFlying); // it flies: no burst in the tick it left
        Happening? burst = null; for (var t = 0; t < 40 && burst is null; t++) { s.Steer(new Steer(id, Vector2.Zero, yaw, pitch, SteerKeys.None, 0, 0, 1)); s.Step(); foreach (var h in s.Happenings) if (h.Kind == HappeningKind.Blast && h.What == 3 && h.Body == id) burst = h; }
        Assert.True(burst is not null, "the rocket never burst");
        Assert.True(burst!.Value.Other == bugId, $"the rocket burst at {burst.Value.X:0.0}, {burst.Value.Z:0.0} on {burst.Value.Other}, not on the bug {bugId} at {b[bug].X:0.0}, {b[bug].Z:0.0}");
        Assert.Equal(0, s.RocketsFlying); Assert.Equal(0, s.RocketsLost);
    }

    [Fact]
    public void TheBackBlastHurtsAManBehindTheTubeAndNotOneBesideIt()
    {
        using var s = Battle(); for (var t = 0; t < 20; t++) s.Step(); s.Do(new Cheat(CheatKind.FreezeBugs, 1));
        var b = (Body[])Field(s, "_b"); var (i, yaw) = Launcher(s); var id = b[i].Id; float sx = MathF.Sin(yaw), cz = MathF.Cos(yaw);
        var mates = Enumerable.Range(0, b.Length).Where(j => j != i && b[j].Side == Side.Humans && b[j].Able && !b[j].Riding && b[j].Role is Role.Rifleman or Role.Engineer).Take(2).ToArray(); Assert.Equal(2, mates.Length);
        int behind = mates[0], beside = mates[1]; Put(b, behind, b[i].X - sx * 2, b[i].Z - cz * 2); Put(b, beside, b[i].X + cz * 2.2f, b[i].Z - sx * 2.2f);
        s.Steer(new Steer(id, Vector2.Zero, yaw, 0.05f, SteerKeys.Fire, 0, 0, 1)); s.Step();
        var hits = s.Happenings.ToArray().Where(h => h.Kind == HappeningKind.Hit && h.Other == id).Select(h => h.Body).ToArray();
        Assert.True(s.Happenings.ToArray().Any(h => h.Kind == HappeningKind.Shot && h.Body == id && h.What == 2), "no rocket left the tube");
        Assert.Contains(b[behind].Id, hits); Assert.DoesNotContain(b[beside].Id, hits);
    }

    [Fact]
    public void ABodyInMidAirIsSavedAndLoadedAndThenLands()
    {
        using var s = BattleSim.NewWar(9, new WarSetup(Half: 800, Apart: 1200, Squads: 3, Bugs: 100), BattleNumbers.Own(0, 0).Make(new Dictionary<string, float>()), 2); for (var t = 0; t < 5; t++) s.Step();
        var b = (Body[])Field(s, "_b"); var hashCell = (int[])Field(s, "_hashCell");
        var bug = Enumerable.Range(0, b.Length).First(j => b[j].Side == Side.Bugs && b[j].Alive && !b[j].Gone && !b[j].Riding && b[j].Within < 0 && hashCell[j] >= 0 && s.Kinds[b[j].Kind].Radius < 1.5f);
        s.Do(new Cheat(CheatKind.Burst, X: b[bug].X + 1, Z: b[bug].Z, Size: 20)); s.Step();
        var up = Enumerable.Range(0, b.Length).Where(j => b[j].Act == Act.Dead && b[j].Air > 0.3f).ToArray(); Assert.True(up.Length > 0, $"nobody flew: bug {s.Describe(b[bug].Id)}"); var j0 = up[0];
        Directory.CreateDirectory(_folder); var file = Path.Combine(_folder, "air.war"); WarSave.Take(s, new SaveInfo("test", "own", new DateTime(2026, 12, 5), 1, "", "test")).Write(file);
        using var l = WarSave.Load(file, 2); var lb = (Body[])Field(l, "_b");
        Assert.Equal(s.BodiesAloft, l.BodiesAloft); Assert.Equal((b[j0].X, b[j0].Z, b[j0].Air, b[j0].VY), (lb[j0].X, lb[j0].Z, lb[j0].Air, lb[j0].VY));
        for (var t = 0; t < 300 && l.BodiesAloft > 0; t++) l.Step();
        Assert.Equal(0, l.BodiesAloft); Assert.Equal(0f, lb[j0].Air); Assert.Equal((0f, 0f, 0f), (lb[j0].VX, lb[j0].VY, lb[j0].VZ));
        // Review: a thrown bug that has landed is back on the Hive's list of the dead, so its carriers can still take it home.
        var dead = (List<int>)Field(Field(l, "_hive"), "Dead"); var bugs = up.Where(j => lb[j].Side == Side.Bugs && !lb[j].Gone && lb[j].Carrier < 0 && lb[j].Kind != BattleSim.BierKind).ToArray();
        Assert.True(bugs.Length > 0, "no thrown bug to look at"); foreach (var j in bugs) Assert.Contains(j, dead);
    }

    [Fact]
    public void CorpsesThrownByABurstComeDownOnTheGround()
    {
        using var s = Battle(); for (var t = 0; t < 20; t++) s.Step(); s.Do(new Cheat(CheatKind.FreezeBugs, 1));
        var b = (Body[])Field(s, "_b"); var feet = (Footing)Field(s, "_g"); var th = ((BattleData)Field(s, "_d")).Thrown;
        var bugs = Enumerable.Range(0, b.Length).Where(j => b[j].Side == Side.Bugs && b[j].Alive && !b[j].Gone && b[j].Kind == BattleSim.Hurrier).Take(12).ToArray(); Assert.True(bugs.Length >= 6);
        float cx = b[bugs[0]].X, cz = b[bugs[0]].Z; for (var k = 1; k < bugs.Length; k++) { var a = k * 0.7f; float x = cx + MathF.Sin(a) * (1 + k * 0.4f), z = cz + MathF.Cos(a) * (1 + k * 0.4f); if (feet.Top(x, z) <= feet.Walk(x, z) + 0.3f) Put(b, bugs[k], x, z); }
        s.Step(); var from = bugs.Select(j => (b[j].X, b[j].Z)).ToArray();
        s.Do(new Cheat(CheatKind.Burst, X: cx, Z: cz, Size: 20)); s.Step(); var flew = bugs.Where(j => b[j].Act == Act.Dead && b[j].Air > 0).ToArray(); Assert.True(flew.Length > 0, "the burst threw nobody");
        for (var t = 0; t < 300 && s.BodiesAloft > 0; t++) s.Step(); Assert.Equal(0, s.BodiesAloft);
        var most = MathF.Max(th.MostBug, th.MostMan); var reach = most * most / 8.83f + most * most / (2 * 8.83f * MathF.Max(0.05f, th.Slide)) + 3;
        foreach (var j in flew)
        {
            var k = Array.IndexOf(bugs, j); var moved = MathF.Sqrt((b[j].X - from[k].X) * (b[j].X - from[k].X) + (b[j].Z - from[k].Z) * (b[j].Z - from[k].Z));
            Assert.True(moved > 0.2f && moved < reach, $"a thrown corpse moved {moved:0.0} m (at most {reach:0.0})"); Assert.Equal(0f, b[j].Air); Assert.Equal((0f, 0f, 0f), (b[j].VX, b[j].VY, b[j].VZ));
            Assert.True(feet.Top(b[j].X, b[j].Z) <= feet.Walk(b[j].X, b[j].Z) + 0.31f, "a corpse came down inside a wall"); Assert.True(MathF.Abs(b[j].X) < feet.Half && MathF.Abs(b[j].Z) < feet.Half);
        }
    }

    /// <summary>A launcher inside a bunker never fires his tube (Garrisoned has no rocket: critic 2.3, a check and no new rule), with Shield bugs in plain sight before it.</summary>
    [Fact]
    public void ALauncherInABunkerNeverFires()
    {
        var s = BattleSim.NewWar(5, new WarSetup(Half: 600, Apart: 600, Squads: 1, Bugs: 0, Stock: 4), BattleNumbers.Own(0, 0).Make(new Dictionary<string, float> { ["war.start.engineers"] = 0 })); using var _s = s; for (var t = 0; t < 40; t++) s.Step();
        var b = (Body[])Field(s, "_b"); var q = ((Squad[])Field(s, "_squads")).First(x => x.Able > 3 && x.Trade == Trade.Soldiers); var kinds = s.BuildingKinds; var kind = Enumerable.Range(0, kinds.Count).First(k => kinds[k].Name == "bunker");
        var bunker = typeof(BattleSim).GetMethod("Place", Any)!.Invoke(s, [kind, q.X + 30, q.Z, 0f, 1f])!; var number = (int)Field(bunker, "Number"); float x = (float)Field(bunker, "X"), z = (float)Field(bunker, "Z");
        s.Give(new Order(OrderKind.Move, q.I, x, z, What: 2)); var man = Enumerable.Range(q.First, q.Count).First(i => b[i].Role == Role.Launcher && b[i].Able);
        for (var t = 0; t < 20 * 90 && b[man].Within != number; t++) s.Step(); Assert.Equal(number, b[man].Within); Assert.Equal(3, b[man].Where);
        var shield = Enumerable.Range(0, s.Puttable.Count).First(k => s.Puttable[k].Side == Side.Bugs && s.Puttable[k].Kind == "bug_shoveller"); s.Do(new Cheat(CheatKind.Put, shield, 4, x + 45, z)); s.Do(new Cheat(CheatKind.FreezeBugs, 1)); s.Step();
        for (var i = 0; i < b.Length; i++) if (b[i].Side == Side.Bugs && b[i].Alive && !b[i].Gone) { b[i].Hp = 1e9f; b[i].Full = 1e9f; }
        var rockets = b[man].Mounds; var shots = 0; var seen = 0;
        for (var t = 0; t < 20 * 20; t++) { s.Step(); if (q.SeenN > 0) seen++; foreach (var h in s.Happenings) if (h.Kind == HappeningKind.Shot && h.Body == b[man].Id && h.What == 2) shots++; }
        Assert.True(seen > 0, "the squad inside never saw the bugs: this proves nothing"); Assert.Equal(0, shots); Assert.Equal(rockets, b[man].Mounds); Assert.Equal(number, b[man].Within);
    }
}
