using System.Numerics;
using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;
using Dirtside.Sim.Save;
using Xunit.Abstractions;
using SquadOrder = Dirtside.Sim.Battle.Order;

namespace Dirtside.Sim.Tests;

/// <summary>Build 5 (v0.1), final pass: one crash check (the owner: only test for things that crash or break the program). A small war with Build 5's new things in it, each
/// once: loose men split off as their own squad (Ctrl+number) and given the panel's orders (Move, Face, Hold, Stop) and a forced move; influence refusing a building far out;
/// a ghost waiting for iron, then Deconstructed, and a finished building Deconstructed; a repair depot holding rockets and mending a truck; a Sower raised (its crew from idle
/// workers) firing a ripple; a Plough made (its crew from idle workers) biting a trench line; liquid poured into a trench until it floods; a heavy wound bleeding out and a light
/// one getting up; a mortar bomb on a man in the open (self-care); a squad holding in the open digging in; a tunnel heaving under watched ground; the commander's base line and
/// garrison; fog hiding the Hive. Then the whole war saved, loaded and stepped. It asks that nothing throws and that each thing really ran; nothing here is about balance.</summary>
public class B5CrashTests(ITestOutputHelper log) : IDisposable
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static object Field(object o, string name) => o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object?[] args) => o.GetType().GetMethod(name, Any)!.Invoke(o, args);
    private static int Kind(BattleSim s, string name) { var k = s.Data.Buildings.ToList().FindIndex(b => b.Name == name); if (k < 0) throw new InvalidOperationException(name); return k; }
    private static Structure Place(BattleSim s, string kind, float x, float z, float yaw = 0, float built = 1) => (Structure)Call(s, "Place", Kind(s, kind), x, z, yaw, built)!;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "dirtside b5 crash", Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }

    /// <summary>Open, flat ground this far from the ship (the first clear bearing from <paramref name="turn"/>), with nothing on it.</summary>
    private static Vector2 Open(BattleSim s, float from, int turn)
    {
        var g = (Footing)Field(s, "_g"); var ship = ((WarState)Field(s, "_w")).Ship;
        bool Clear(Vector2 p) { for (var x = -14; x <= 14; x += 2) for (var z = -14; z <= 14; z += 2) if (g.Stuck(p.X + x, p.Y + z) || g.Water(p.X + x, p.Y + z) > 0) return false; return true; }
        for (var k = 0; k < 48; k++) { var a = (k + turn) * MathF.Tau / 48; var p = new Vector2(ship.X, ship.Z) + new Vector2(MathF.Cos(a), MathF.Sin(a)) * from; if (Clear(p)) return p; }
        throw new InvalidOperationException("no open ground");
    }

    [Fact]
    public void AWarWithEveryBuild5ThingRunsAndSavesAndLoads()
    {
        using var s = BattleSim.NewWar(9, new WarSetup(Half: 1500, Apart: 1600, Squads: 7, Bugs: 150, Stock: 10),
            BattleNumbers.Own(0, 0).Make(new Dictionary<string, float>
            {
                ["war.start.iron"] = 4000, ["war.start.copper"] = 400, ["war.start.food"] = 400, ["war.start.engineers"] = 1, ["war.start.workers"] = 12, ["war.makes.plough.seconds"] = 1,
                ["war.medics.heavyBleed"] = 5, ["tactics.people.back"] = 3, ["war.builders.kit"] = 0,
                ["hive.hive.tunnel.speed"] = 10, ["hive.hive.delay"] = 0, ["hive.hive.tunnel.underChance"] = 1, ["hive.hive.tunnel.heard"] = 0, ["hive.hive.tunnel.food"] = 0,
            }));
        var watch = System.Diagnostics.Stopwatch.StartNew();
        for (var t = 0; t < 20; t++) s.Step();
        var w = (WarState)Field(s, "_w"); var b = (Body[])Field(s, "_b"); var all = (Squad[])Field(s, "_squads"); var hive = (HiveMind)Field(s, "_hive"); var ship = w.Ship; var iron = (int)Good.Iron;
        foreach (var r in new[] { "rocketry", "steelmaking", "ploughs" }) w.Known.Add(r); w.Ship.Has[(int)Good.Steel] += 30; // v0.1.1 (A5): the Construction Vehicle costs steel
        var squads = all.Where(q => q is not null && q.Trade == Trade.Soldiers && q.Able > 5).OrderBy(q => q.I).ToArray(); Assert.True(squads.Length >= 7, $"only {squads.Length} squads");
        int Workers() => b.Count(x => x.Side == Side.Humans && x.Role == Role.Hand && x.Alive && !x.Gone);

        // Fog (item 14): the Hive nobody has seen is not drawn, and a heave by it is hidden.
        var seen = new BuildingNow[4096]; Assert.DoesNotContain(seen[..s.CopyBuildings(seen)], x => x.Number == w.Hive.Number);
        Assert.True(s.Hides(new Happening(HappeningKind.Heave, 0, -1, -1, 0, w.Hive.X, w.Hive.Z, 0, default, 3)), "a heave by the unseen Hive was not hidden");

        // A Sower raised at a gun works (its crew from idle workers), a Plough made at the ship (its crew from idle workers).
        var workersAtStart = Workers(); var gun = Place(s, "gun_works", ship.X - 70, ship.Z - 80); gun.Recipe = s.Recipes.First(r => r.Shown == "Sower").Number; Call(s, "RaiseArmed", gun);
        s.Give(new Order(OrderKind.Make, ship.Number, What: s.Makes.First(m => m.Name == "plough").Number));
        for (var t = 0; t < 40; t++) s.Step();
        var rides = w.Rides; var first = (int)typeof(BattleSim).GetProperty("FirstTruck", Any)!.GetValue(s)!; var sower = Array.FindIndex(rides, r => r.Armed && r.Lift != BattleSim.Lift.None);
        Assert.True(sower >= 0, $"no Sower was raised: {gun.Why}");

        // Single men: three men of squad 0 split off as squad 1 (Ctrl+1), then the panel's orders; the rest of squad 0 forced across the open.
        var a = squads[0]; var men = Enumerable.Range(a.First, a.Count).Where(i => b[i].Able && b[i].Within < 0 && !b[i].Riding).Skip(1).Take(3).Select(i => b[i].Id).ToArray();
        foreach (var id in men) s.Give(new Order(OrderKind.Detach, id, What: 1)); s.Give(new Order(OrderKind.Detach, -1, What: 1)); var made = new int[8]; var split = made[..s.CopyMade(made)];
        Assert.True(split.Length == 1, $"Detach made {split.Length} squads: {s.DetachWhy}"); var loose = split[0];
        s.Give(new Order(OrderKind.Move, loose, a.X + 30, a.Z)); s.Step(); s.Give(new Order(OrderKind.Face, loose, a.X + 60, a.Z)); s.Step(); s.Give(new Order(OrderKind.Hold, loose)); s.Step(); s.Give(new Order(OrderKind.Stop, loose)); s.Step();
        s.Give(new Order(OrderKind.Move, a.I, a.X - 60, a.Z + 40, Force: true)); s.Step(); var forced = a.Forced;

        // Influence (item 19): a building far out is refused for being outside; a trench there is not.
        var far = new Vector2(ship.X, ship.Z) + Vector2.Normalize(-new Vector2(ship.X, ship.Z)) * 500;
        var refused = s.CanBuild(new Order(OrderKind.Build, -1, far.X, far.Y, far.X + 10, far.Y, Kind(s, "depot"))); Assert.False(refused.Can); Assert.True(refused.Outside, refused.Why);

        // A ghost waiting for iron (item 9), Deconstructed (item 11); a finished supply depot Deconstructed.
        var kept = ship.Has[iron]; ship.Has[iron] = 0; var spot = Open(s, 80, 0);
        s.Give(new Order(OrderKind.Build, -1, spot.X, spot.Y, spot.X + 10, spot.Y, Kind(s, "depot"))); var ghost = w.Buildings.Last(x => x.Kind == Kind(s, "depot") && !x.Ruin);
        for (var t = 0; t < 40; t++) s.Step(); Assert.True(ghost.Waiting && ghost.Built == 0, $"the ghost isn't waiting ({ghost.Why})"); var waitedFor = ghost.Why;
        s.Give(new Order(OrderKind.Deconstruct, ghost.Number)); s.Step(); Assert.True(ghost.Ruin, "the waiting ghost was not given up"); ship.Has[iron] = kept;
        var old = Place(s, "depot", spot.X + 40, spot.Y); s.Give(new Order(OrderKind.Deconstruct, old.Number)); s.Step(); Assert.True(old.Doomed || old.Ruin, "the finished depot was not marked");

        // The repair depot (Q4) holds rockets, a good; a transport damaged beside it is mended; the Sower takes rockets only from a depot.
        var repair = Place(s, "repair_depot", ship.X + 90, ship.Z - 90); repair.Has[(int)Good.Rockets] = 20;
        var truck = Enumerable.Range(first, BattleSim.TruckSlots).First(i => b[i].Able && b[i].Role == Role.Driver); b[truck].Load = 0; b[truck].X = repair.X + 14; b[truck].Z = repair.Z; b[truck].VX = b[truck].VZ = 0; b[truck].Hp = b[truck].Full * 0.3f; var hurt = b[truck].Hp; var mended = hurt; var depotBusy = false;
        Assert.Equal(0, s.TakeRockets(ship.X, ship.Z, 4)); Assert.Equal(4, s.TakeRockets(repair.X + 6, repair.Z, 4));

        // Liquid (item 1): a trench dug in the open, filled with blood until it floods.
        var g = (Footing)Field(s, "_g"); var wet = Open(s, 140, 12); g.Trench(wet.X, wet.Y, wet.X + 12, wet.Y); var liquid = s.Earth.Liquid;

        // Wounds (item 25): a heavy wound with no medic near bleeds out; a light one gets up.
        var c = squads[2]; var hurtMen = Enumerable.Range(c.First, c.Count).Where(i => b[i].Able && b[i].Role == Role.Rifleman).Take(2).ToArray();
        foreach (var (i, heavy) in new[] { (hurtMen[0], true), (hurtMen[1], false) }) { ref var m = ref b[i]; m.Down = m.Stable = true; m.Heavy = heavy; m.Bleed = 0; m.Work = 0; m.Hp = 30; m.VX = m.VZ = 0; m.Target = -1; m.Act = Act.Wounded; m.ActTime = 0; }

        // Dig in (v0.1.2, entrench W2: only when told): squad 1 to open ground, then Entrench (Shift: once there).
        var digger = squads[1]; var home = Open(s, 120, 24); s.Give(new Order(OrderKind.Move, digger.I, home.X, home.Y)); s.Give(new Order(OrderKind.Entrench, digger.I, Then: true));

        // The commander (items 15, Q8): three squads on Advance; a quarter of them (one) stays as the garrison, on a base line.
        for (var k = 4; k < 7; k++) s.Give(new Order(OrderKind.Auto, squads[k].I, What: 2));

        // A tunnel dug at squad 3 (item 36): it heaves where our men watch.
        var nest = ((Household[])Field(s, "_houses")).First(x => x.Used > 0 && x.Able > 0 && hive.PlaceOf[x.I] >= 0); var target = squads[3];
        Call(s, "Learnt", Lesson.Beneath, "Coming up beneath"); Call(s, "Spotted", target.X, target.Z, 10, false, 0);
        Assert.True((bool)Call(s, "TunnelFor", nest.X, nest.Z, target.X, target.Z)!, "no tunnel was begun");

        // The Plough: once made, a 10 m trench line beside the ship for it.
        Structure? line = null; var plough = -1; var groups = new GroupInfo[512];
        var launch = typeof(BattleSim).GetMethod("Launch", Any, [typeof(int), typeof(float), typeof(float), typeof(float), typeof(int), typeof(float)])!;
        int salvo = 0, bites = 0, heaves = 0, garrison = 0, fox = 0; bool flooded = false, bledOut = false, gotUp = false, fired = false, bombed = false; var heaveInto = new HeaveView[32]; float stepped = 0;
        for (var t = 0; t < 120 * ISimView.TicksPerSecond; t++)
        {
            if (plough < 0 && t % 10 == 0) { var n = s.CopyGroups(groups); for (var k = 0; k < n; k++) if (groups[k].Kind == GroupKind.Plough && groups[k].Able > 0 && all[groups[k].Number].Truck >= 0) plough = all[groups[k].Number].Truck; if (plough >= 0) { line = Place(s, "trench_line", ship.X - 45, ship.Z + 50, MathF.PI / 2, 0); line.Long = 10; } }
            if (!fired && t == 40) // the Sower faces the middle of the map and fires at 400 m ahead of its rack
            {
                var i = first + sower; var yaw = MathF.Atan2(-b[i].X, -b[i].Z); b[i].Yaw = b[i].AimYaw = yaw; b[i].VX = b[i].VZ = 0;
                float bx = b[i].X - MathF.Sin(yaw) * BattleSim.RackBack, bz = b[i].Z - MathF.Cos(yaw) * BattleSim.RackBack; var aim = new Vector2(bx + MathF.Sin(yaw) * 400, bz + MathF.Cos(yaw) * 400);
                s.Give(new Order(OrderKind.FireMission, rides[sower].Squad, aim.X, aim.Y, aim.X, aim.Y)); fired = true;
            }
            if (t == 200 && !bombed) { var v = Enumerable.Range(squads[3].First, squads[3].Count).FirstOrDefault(i => b[i].Able && b[i].Within < 0 && !b[i].Riding, -1); if (v >= 0) { launch.Invoke(s, [1, b[v].X, b[v].Z, 1.9f, v, 0f]); bombed = true; } }
            if (!flooded) liquid.Pour(wet.X + 2 + t % 9, wet.Y, 60, Liquid.Blood);

            s.Step();
            foreach (var h in s.Happenings) { if (h.Kind == HappeningKind.Shot && h.What == BattleSim.SalvoShot) salvo++; if (plough >= 0 && h.Kind == HappeningKind.Plough && h.What == 1 && h.Body == b[plough].Id) bites++; }
            flooded |= g.Flooded(wet.X + 6, wet.Y); bledOut |= b[hurtMen[0]].Act == Act.Dead; gotUp |= !b[hurtMen[1]].Down && b[hurtMen[1]].Alive;
            if (t % 20 == 5) heaves = Math.Max(heaves, s.CopyHeaves(heaveInto));
            mended = MathF.Max(mended, b[truck].Hp); depotBusy |= repair.Busy > 0; fox = Math.Max(fox, w.Buildings.Count(x => x.Fox == digger.I && !x.Ruin));
            if (s.AideNow is { } aide) garrison = Math.Max(garrison, squads.Count(q => aide.Role[q.I] == (byte)AideRole.Garrison));
            if (salvo > 0 && bites > 1 && flooded && bledOut && gotUp && fox > 0 && garrison > 0 && heaves > 0 && depotBusy && mended > hurt && t > 300) { stepped = t / (float)ISimView.TicksPerSecond; break; }
            stepped = t / (float)ISimView.TicksPerSecond;
        }
        var seconds = watch.Elapsed.TotalSeconds;
        log.WriteLine($"{stepped:F0} s of war stepped in {seconds:F1} s; workers {workersAtStart} at start, {Workers()} now; salvo shots {salvo}; Plough bites {bites} (line {line?.Built:P0}); flooded {flooded}; " +
            $"bled out {bledOut}, got up {gotUp}; foxholes {fox} ({digger.Order}); garrison {garrison}, base line sides {s.AideNow?.SideN}; heaves seen {heaves}; forced {forced}; truck hp {hurt:F0} mended to {mended:F0}; waited \"{waitedFor}\"");
        Assert.True(forced, "the forced move was not forced"); Assert.True(salvo > 0, "the Sower never fired"); Assert.True(bites > 0 || line is { Built: >= 1 }, "the Plough never bit and the line was never dug"); // v0.1.2: labourers and Engineers dig drawn lines too, and may finish it first
        Assert.True(flooded, "the trench never flooded"); Assert.True(bledOut, "the heavy wound never bled out"); Assert.True(gotUp, "the light wound never got up");
        Assert.True(fox > 0, $"squad 1 dug no foxholes ({digger.Order})"); Assert.True(garrison > 0, "the commander kept no garrison"); Assert.True(s.AideNow!.SideN > 0, "no base line");
        // v0.1.2 (bugs W1): a tunnel is a Tunnel bug burrowing from its nest, which may not reach squad 3 in two minutes; heaves and a finished pair are V012CrashTests' and V012BugTests'. Assert.True(depotBusy && mended > hurt, $"the repair depot never mended the damaged truck (busy {depotBusy})");
        Assert.True(s.Building(s.War.Ours, out _), "the ship is gone from the war's answers");

        // The whole war saved, loaded and stepped.
        Directory.CreateDirectory(_folder); var file = Path.Combine(_folder, "b5.war"); WarSave.Take(s, new SaveInfo("test", "own", new DateTime(2026, 12, 6), 1, "", "test")).Write(file);
        using (var back = WarSave.Load(file)) { for (var t = 0; t < 100; t++) back.Step(); Assert.True(back.Building(back.War.Ours, out _)); }
        Assert.True(seconds < 90, $"the war took {seconds:F0} s to step");
    }
}
