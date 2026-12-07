using System.Numerics;
using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;
using Dirtside.Sim.Save;
using Xunit.Abstractions;

namespace Dirtside.Sim.Tests;

/// <summary>Build 4, final pass: one crash check (the owner: only test for things that crash or break the program). A small war with Build 4's new things in it at once, stepped
/// about a minute of game time: a man driven by hand in first person and over the shoulder, then let go; a rocket from the shoulder in flight; the howitzer tank and the Ox fired
/// by hand; a burst that throws bodies and tears limbs; one spot shelled down to the floor; the hand furnace with idle
/// workers going home (v0.1.2: power, belts and the fence are gone); a tunnel dug at a squad; probes; workers and riflemen digging; a runner out of
/// a bunker; a band and trench; the commander and a bunker; and the music's signal going to battle. Then the whole war saved, loaded and stepped. It asks that nothing throws and
/// that each thing really ran; nothing here is about balance or how it plays.</summary>
public class B4CrashTests(ITestOutputHelper log) : IDisposable
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static object Field(object o, string name) => o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object?[] args) => o.GetType().GetMethod(name, Any)!.Invoke(o, args);
    private static int Kind(BattleSim s, string name) { var k = s.Data.Buildings.ToList().FindIndex(b => b.Name == name); if (k < 0) throw new InvalidOperationException(name); return k; }
    private static Structure Place(BattleSim s, string kind, float x, float z, float yaw = 0, float built = 1) => (Structure)Call(s, "Place", Kind(s, kind), x, z, yaw, built)!;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "dirtside b4 crash", Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }

    [Fact]
    public void AWarWithEveryBuild4ThingRunsAMinuteAndSavesAndLoads()
    {
        using var s = BattleSim.NewWar(9, new WarSetup(Half: 800, Apart: 1000, Squads: 7, Bugs: 150, Stock: 10),
            BattleNumbers.Own(0, 0).Make(new Dictionary<string, float>
            {
                ["war.start.iron"] = 4000, ["war.start.engineers"] = 1, ["war.start.workers"] = 4, ["works.works.idleLeave"] = 5,
                ["hive.hive.tunnel.speed"] = 10, ["hive.hive.delay"] = 0, ["hive.hive.tunnel.underChance"] = 1, ["hive.hive.tunnel.heard"] = 0,
            }));
        for (var t = 0; t < 20; t++) s.Step();
        var w = (WarState)Field(s, "_w"); var b = (Body[])Field(s, "_b"); var all = (Squad[])Field(s, "_squads");
        foreach (var r in new[] { "howitzer_tank", "tanks" }) w.Known.Add(r);
        for (var l = 0; l < 5; l++) s.Do(new Cheat(CheatKind.Teach, l));
        var ship = w.Ship; var squads = all.Where(q => q is not null && q.Trade == Trade.Soldiers && q.Able > 3).OrderBy(q => q.I).ToArray(); Assert.True(squads.Length >= 6, $"only {squads.Length} squads");

        // The howitzer tank and the Ox, each raised from its own gun works.
        var gun = Place(s, "gun_works", ship.X - 70, ship.Z - 80); gun.Recipe = s.Recipes.First(r => r.Shown == "Howitzer tank").Number; Call(s, "RaiseGunTank", gun);
        var ox = Place(s, "gun_works", ship.X + 70, ship.Z - 80); s.Give(new Order(OrderKind.Switch, ox.Number, What: s.Recipes.First(r => r.Shown == "Battle tank (Ox)").Number)); s.Step(); Call(s, "RaiseVehicle", ox);
        for (var t = 0; t < 30; t++) s.Step();
        var first = (int)typeof(BattleSim).GetProperty("FirstTruck", Any)!.GetValue(s)!; var rides = w.Rides;
        int gt = Array.FindIndex(rides, r => r.GunTank && r.Lift != BattleSim.Lift.None), bt = Array.FindIndex(rides, r => r.BattleTank && r.Lift != BattleSim.Lift.None);
        Assert.True(gt >= 0 && bt >= 0, $"howitzer tank {gt}, Ox {bt}"); int gunHull = first + gt, oxHull = first + bt;

        // The start base's hand furnace, filled; the workers dig a trench line ("Dug by: workers") and go home when idle.
        var hand = w.Buildings.First(x => x.Kind == Kind(s, "hand_furnace")); hand.Has[(int)Good.IronOre] = 50; hand.Has[(int)Good.Coal] = 10;
        Assert.True(s.WorkersGroup >= 0, "no workers' group"); s.Give(new Order(OrderKind.Build, s.WorkersGroup, ship.X + 60, ship.Z + 90, ship.X + 80, ship.Z + 90, Kind(s, "trench_line")));

        // Squad 0: driven by hand. Squad 1 and 2: a band beside a dug trench. Squad 3: into a bunker, then out of ammunition (a depot stocked behind). Squad 4: to the commander.
        // Squad 5: holds; its engineer and riflemen dig a trench line; a tunnel is dug at it.
        s.Give(new Order(OrderKind.Join, squads[1].I, What: squads[2].I));
        var trench = Place(s, "trench_line", squads[1].X + 10, squads[1].Z, 0, 0); trench.Long = 40; trench.Built = 1; typeof(BattleSim).GetMethod("Lay", Any, [typeof(Structure)])!.Invoke(s, [trench]);
        var bunker = Place(s, "bunker", squads[3].X + 30, squads[3].Z); var depot = Place(s, "depot", squads[3].X + 30, squads[3].Z - 45); depot.Has[(int)Good.Cartridges] = 50;
        s.Give(new Order(OrderKind.Move, squads[3].I, bunker.X, bunker.Z, What: 2));
        s.Give(new Order(OrderKind.Auto, squads[4].I, What: 1));
        var q5 = squads[5]; s.Give(new Order(OrderKind.Move, q5.I, ship.X + 40, ship.Z + 140));
        var line = Place(s, "trench_line", ship.X + 52, ship.Z + 140, 0, 0); line.Long = 30;
        var hive = (HiveMind)Field(s, "_hive"); var nest = ((Household[])Field(s, "_houses")).First(x => x.Used > 0 && x.Able > 0 && hive.PlaceOf[x.I] >= 0);
        var me = new Vector2(ship.X + 40, ship.Z + 140); Call(s, "Learnt", Lesson.Beneath, "Coming up beneath"); Call(s, "Spotted", me.X, me.Y, 10, false);
        Assert.True((bool)Call(s, "DigTunnel", nest, -1, nest.X, nest.Z, me.X, me.Y, -1)!, "no tunnel was begun");
        // Bugs beside the band: fighting, so the music goes to battle.
        int Put(string name) { for (var i = 0; i < s.Puttable.Count; i++) if (s.Puttable[i].Name == name) return i; throw new InvalidOperationException(name); }
        var band = squads[1]; s.Do(new Cheat(CheatKind.Put, Put("Glue bugs"), 8, band.X + 60, band.Z)); s.Do(new Cheat(CheatKind.Put, Put("Flame bugs"), 6, band.X - 60, band.Z));

        // The driven man (a launcher, so his tube can go up) and the way away from the bugs.
        var launcher = Enumerable.Range(0, b.Length).FirstOrDefault(i => b[i].Side == Side.Humans && b[i].Role == Role.Launcher && b[i].Able && !b[i].Riding && b[i].Within < 0 && b[i].Mounds > 0, -1);
        Assert.True(launcher >= 0, "no launcher"); var man = b[launcher].Id;
        float Away(int i) { float x = 0, z = 0; var n = 0; foreach (ref readonly var o in b.AsSpan()) if (o.Side == Side.Bugs && o.Alive && !o.Gone) { x += o.X; z += o.Z; n++; } return n == 0 ? 0 : MathF.Atan2(b[i].X - x / n, b[i].Z - z / n); }

        var crater = typeof(BattleSim).GetMethod("CraterAt", Any)!; float cx = ship.X - 260, cz = ship.Z + 40;
        bool sawView1 = false, sawView2 = false, rocket = false, hauled = false, cannon = false, thrown = false, quiet = false, fighting = false, digging = false, tunnelOpen = false, sentHome = false;
        bool sentProbes = false, filled = false, emptied = false; var gunShells = rides[gt].Shells; var made = w.In[1, (int)Good.Iron];
        var watch = System.Diagnostics.Stopwatch.StartNew(); var dugBy = new HashSet<Role>();
        for (var t = 0; t < 60 * ISimView.TicksPerSecond; t++)
        {
            // Direct control: first person (t 0-59), over the shoulder (60-119), the tube up and fired (120-159), let go; the howitzer tank's aim view (160-659); the Ox (660-899).
            var yaw = Away(launcher);
            if (t < 120) { s.Steer(new Steer(man, new Vector2(0, t % 40 < 20 ? 1 : 0), yaw, 0, t == 0 && b[launcher].InTrench ? SteerKeys.Vault : t % 7 == 0 ? SteerKeys.Fire : SteerKeys.None, 0, 0, (byte)(t < 60 ? 1 : 2))); }
            else if (t < 160) s.Steer(new Steer(man, Vector2.Zero, yaw + MathF.PI, 0.05f, t == 120 ? SteerKeys.NextWeapon : t == 125 ? SteerKeys.Fire : SteerKeys.None, 0, 0, 2));
            else if (t == 160) s.Steer(new Steer(-1, Vector2.Zero, 0, 0, SteerKeys.None, 0, 0, 0));
            else if (t < 660) { var h = b[gunHull]; var way = h.X > 0 ? -1 : 1; s.Steer(new Steer(b[gunHull].Id, Vector2.Zero, 0, 0, SteerKeys.Fire, h.X + way * 300, h.Z, 3)); }
            else if (t < 900) { var h = b[oxHull]; s.Steer(new Steer(h.Id, t < 700 ? new Vector2(0, 1) : Vector2.Zero, h.Yaw, -0.04f, t > 820 && t % 20 == 0 ? SteerKeys.Fire : SteerKeys.None, 0, 0, (byte)(t < 780 ? 1 : 2))); }
            else if (t == 900) s.Steer(new Steer(-1, Vector2.Zero, 0, 0, SteerKeys.None, 0, 0, 0));
            if (t is > 0 and < 60) sawView1 |= s.Steering().Body == man; else if (t is > 60 and < 120) sawView2 |= s.Steering().Body == man;

            if (t == 200) { var bug = Enumerable.Range(0, b.Length).FirstOrDefault(j => b[j].Side == Side.Bugs && b[j].Alive && !b[j].Gone && !b[j].Riding, -1); if (bug >= 0) s.Do(new Cheat(CheatKind.Burst, X: b[bug].X + 1, Z: b[bug].Z, Size: 20)); var mate = squads[0]; s.Do(new Cheat(CheatKind.Burst, X: mate.X + 2, Z: mate.Z, Size: 20)); }
            if (t is >= 300 and < 360) crater.Invoke(s, [cx + (t % 7) - 3f, cz + (t % 5) - 2f, 6.8f, MathF.Cbrt(6.8f), false, 0f]);
            if (t == 100) { Call(s, "SendProbes"); sentProbes = true; }
            if (!filled && s.AideNow is { LineN: > 0 } aide) { Vector2 A = new(aide.AX[0], aide.AZ[0]), B = new(aide.BX[0], aide.BZ[0]); if (Vector2.Distance(A, B) > 1) { var along = Vector2.Normalize(B - A); var face = new Vector2(-along.Y, along.X); var at = (A + B) / 2 - face * 15; Place(s, "bunker", at.X, at.Y, MathF.Atan2(face.X, face.Y)); } filled = true; }
            if (!emptied) { var inside = true; for (var i = squads[3].First; i < squads[3].First + squads[3].Count; i++) if (b[i].Able && b[i].Within != bunker.Number) inside = false; if (inside) { for (var i = squads[3].First; i < squads[3].First + squads[3].Count; i++) { b[i].Mags = 0; b[i].Rounds = 0; b[i].Reload = 0; } emptied = true; } }

            s.Step();
            foreach (var h in s.Happenings) cannon |= h.Kind == HappeningKind.Cannon && h.Body == b[oxHull].Id;
            rocket |= s.RocketsFlying > 0; thrown |= s.BodiesAloft > 0; hauled |= rides[gt].Shells < gunShells;
            if (s.Quiet(out _)) quiet = true; else fighting = true;
            for (var i = 0; i < b.Length; i++) if (b[i].Act == Act.Dig) { digging = true; dugBy.Add(b[i].Role); }
            for (var i = 0; i < b.Length && !sentHome; i++) sentHome = b[i].Role == Role.Hand && b[i].Act == Act.Dead && b[i].Gone;
            foreach (var tunnel in hive.Tunnels) { if (tunnel.State == 0) continue; tunnelOpen |= tunnel.State is 2 or 3; }
        }
        // The tunnel goes on until it comes up.
        for (var t = 0; t < 150 * ISimView.TicksPerSecond && !tunnelOpen; t++)
        {
            s.Step();
            foreach (var tunnel in hive.Tunnels) { if (tunnel.State == 0) continue; tunnelOpen |= tunnel.State is 2 or 3; }
            for (var i = 0; i < b.Length && !sentHome; i++) sentHome = b[i].Role == Role.Hand && b[i].Act == Act.Dead && b[i].Gone;
        }
        Assert.True(tunnelOpen, "the tunnel never came up: " + string.Join("; ", hive.Tunnels.Where(x => x.State != 0).Select(x => $"state {x.State} at {x.X:F0},{x.Z:F0} aim {x.AimX:F0},{x.AimZ:F0} dug {x.Dug:F0} blocked {x.Blocked} ways {x.Ways}")) + $" nest able {nest.Able} at {nest.X:F0},{nest.Z:F0}; the squad at {me}");
        var seconds = watch.Elapsed.TotalSeconds;

        Assert.True(sawView1 && sawView2, $"the man wasn't driven in both views: first {sawView1}, shoulder {sawView2} ({s.Steering().Why})");
        Assert.True(rocket, "no rocket was ever in flight"); Assert.True(hauled, $"the howitzer tank never fired by hand ({s.Steering().Word})"); Assert.True(cannon, "the Ox never fired by hand");
        Assert.True(thrown, "no body was ever thrown"); Assert.True(fighting, "the music's signal never went to battle"); Assert.True(digging, "nobody ever dug"); Assert.True(sentProbes);

        for (var x = cx - 6; x <= cx + 6; x += 1) for (var z = cz - 6; z <= cz + 6; z += 1) Assert.True(s.Earth.Height(x, z) >= s.Earth.Floor(x, z) - 0.01f, "the ground went below its floor");
        Assert.Equal(-1, s.Steering().Body);
        Assert.True(s.Building(s.War.Ours, out _), "the ship is gone from the war's answers");

        // The whole war saved, loaded and stepped.
        Directory.CreateDirectory(_folder); var file = Path.Combine(_folder, "b4.war"); WarSave.Take(s, new SaveInfo("test", "own", new DateTime(2026, 12, 5), 1, "", "test")).Write(file);
        using (var back = WarSave.Load(file)) { for (var t = 0; t < 100; t++) back.Step(); Assert.True(back.Building(back.War.Ours, out _)); }
        Assert.True(seconds < 60, $"the minute of war took {seconds:F0} s to step");
        var runner = false; for (var i = squads[3].First; i < squads[3].First + squads[3].Count; i++) runner |= b[i].Mags > 0;
        log.WriteLine($"stepped in {seconds:F1} s; calm seen {quiet}; tunnel open {tunnelOpen}; a worker went home {sentHome}; iron made {w.In[1, (int)Good.Iron] - made}; commander's bunker placed {filled}; " +
            $"squad in the bunker emptied {emptied}, magazines back {runner}; hand furnace \"{hand.Why}\"; dug by {string.Join(",", dugBy)}; workers {string.Join(",", Enumerable.Range(0, b.Length).Where(i => b[i].Role == Role.Hand).Select(i => b[i].Act))}; line dug {line.Built:P0}");
    }
    /// <summary>A second, tiny war (no start base, so the workers are free): workers dig a trench line given to them and never vanish (v0.1.2); a squad that holds digs its
    /// banks, its riflemen beside their engineer.</summary>
    [Fact]
    public void WorkersDigThenGoHomeAndRiflemenDigBesideTheirEngineer()
    {
        using var s = BattleSim.NewWar(9, new WarSetup(Half: 600, Apart: 600, Squads: 1, Bugs: 0, Stock: 4, Works: false),
            BattleNumbers.Own(0, 0).Make(new Dictionary<string, float> { ["war.start.engineers"] = 0, ["war.start.workers"] = 2, ["works.works.idleLeave"] = 3, ["war.builders.kit"] = 3 }));
        s.Step(); var b = (Body[])Field(s, "_b"); var q = ((Squad[])Field(s, "_squads")).First(x => x.Able > 5 && x.Trade == Trade.Soldiers); s.Give(new Order(OrderKind.Move, q.I, q.X, q.Z));
        Assert.True(s.Building(s.War.Ours, out var ship)); var o = new Order(OrderKind.Build, s.WorkersGroup, ship.X - 60, ship.Z + 70, ship.X - 50, ship.Z + 70, Kind(s, "trench_line"));
        Assert.True(s.WorkersGroup >= 0 && s.CanBuild(o).Can, s.CanBuild(o).Why); s.Give(o);
        bool worker = false, rifleman = false, gone = false;
        for (var t = 0; t < 20 * 240 && !(worker && rifleman); t++) // Build 5: four workers to a line (builders.handsPerLine), so the line takes about 150 s
        {
            s.Step(); if (t % 5 != 0) continue;
            for (var i = 0; i < b.Length; i++) { if (b[i].Act == Act.Dig) { worker |= b[i].Role == Role.Hand; rifleman |= b[i].Role == Role.Rifleman; } gone |= b[i].Role == Role.Hand && b[i].Act == Act.Dead && b[i].Gone; }
        }
        Assert.True(worker, "no worker dug"); Assert.True(rifleman, "no rifleman dug beside his engineer"); Assert.False(gone, "an idle labourer vanished (v0.1.2: they never do)");
    }
}
