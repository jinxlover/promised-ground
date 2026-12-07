using System.Numerics;
using System.Reflection;
using Dirtside.Sim.Battle;
using Dirtside.Sim.Save;

namespace Dirtside.Sim.Tests;

/// <summary>v0.1.2 track drive (wave 3): vehicles drive for real in the rules. Does-it-crash-or-break checks only; how it feels and plays is the owner's (docs/reports/v012-drive.md
/// has the "please try" list). Each was seen failing once on purpose (the report says how).</summary>
public class V012DriveTests : IDisposable
{
    private const float Dt = 0.05f;
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static T Field<T>(object o, string name) => (T)o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object?[] args) => o.GetType().GetMethod(name, Any, args.Select(a => a!.GetType()).ToArray())!.Invoke(o, args);
    private static T Prop<T>(object o, string name) => (T)o.GetType().GetProperty(name, Any)!.GetValue(o)!;
    private static Body[] Bodies(BattleSim s) => Field<Body[]>(s, "_b");
    private static Squad[] Squads(BattleSim s) => Field<Squad[]>(s, "_squads");
    private static WarState War(BattleSim s) => Field<WarState>(s, "_w");
    private static Footing Ground(BattleSim s) => Field<Footing>(s, "_g");
    private static BattleSim.DriveState Drive(BattleSim s, int i) => Field<BattleSim.DriveState[]>(s, "_drive")[i - Prop<int>(s, "FirstTruck")];
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "dirtside drive tests", Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }

    /// <summary>A quiet war: no bugs, no starter squads.</summary>
    private static BattleSim Quiet(int threads = 0, params (string, float)[] more)
    {
        var d = new Dictionary<string, float> { ["war.start.engineers"] = 0, ["war.start.workers"] = 0 }; foreach (var (k, v) in more) d[k] = v;
        var s = BattleSim.NewWar(5, new WarSetup(Half: 800, Apart: 800, Squads: 0, Bugs: 0, Works: false), BattleNumbers.Own(0, 0).Make(d), threads); s.Step(); return s;
    }

    /// <summary>A place near the ship 20 m below a slope rising at least <paramref name="grade"/> a metre for 30 m, and the bearing up it (x, z, yaw).</summary>
    private static Vector3 Slope(BattleSim s, float grade)
    {
        var g = Ground(s); var w = War(s); var best = Vector3.Zero; var bs = 0f;
        for (var a = 0; a < 36; a++) for (var d = 100f; d < 600; d += 25) for (var y = 0; y < 8; y++)
        {
            float x = w.Ship.X + MathF.Cos(a * 0.1745f) * d, z = w.Ship.Z + MathF.Sin(a * 0.1745f) * d, yaw = y * MathF.PI / 4, hx = MathF.Sin(yaw), hz = MathF.Cos(yaw); var least = float.MaxValue; var ok = true;
            for (var m = 0; m < 50 && ok; m += 5) { if (g.Stuck(x + hx * m, z + hz * m) || g.Water(x + hx * m, z + hz * m) > 0) ok = false; if (m >= 20) least = MathF.Min(least, (g.Walk(x + hx * (m + 5), z + hz * (m + 5)) - g.Walk(x + hx * m, z + hz * m)) / 5); }
            if (ok && least > bs) { bs = least; best = new Vector3(x, z, yaw); }
        }
        Assert.True(bs >= grade, $"no slope of {grade} found near the ship (steepest {bs:0.000})"); return best;
    }

    /// <summary>A middle of open, dry, nearly level ground at least <paramref name="r"/> m round, near the ship.</summary>
    private static Vector2 Flat(BattleSim s, float r)
    {
        var g = Ground(s); var w = War(s); var best = new Vector2(w.Ship.X + 150, w.Ship.Z); var bs = float.MaxValue;
        for (var a = 0; a < 24; a++) for (var d = 120f; d < 420; d += 40)
        {
            float cx = w.Ship.X + MathF.Cos(a * 0.2618f) * d, cz = w.Ship.Z + MathF.Sin(a * 0.2618f) * d; float lo = 1e9f, hi = -1e9f; var bad = false;
            for (var x = -r; x <= r && !bad; x += 4) for (var z = -r; z <= r && !bad; z += 4) { if (g.Stuck(cx + x, cz + z) || g.Water(cx + x, cz + z) > 0 || g.Dug(cx + x, cz + z)) bad = true; var h = g.Walk(cx + x, cz + z); lo = MathF.Min(lo, h); hi = MathF.Max(hi, h); }
            if (!bad && hi - lo < bs) { bs = hi - lo; best = new Vector2(cx, cz); }
        }
        return best;
    }

    /// <summary>A vehicle of this body kind at x, z facing yaw (its body place).</summary>
    private static int Vehicle(BattleSim s, float x, float z, float yaw, string kind = "truck")
    {
        var t = (int)Call(s, "NextTruck")!; Assert.True(t >= 0, "no vehicle place"); Assert.True((bool)Call(s, "RaiseHand", Trade.Trucks, x, z, kind)!, "the vehicle wasn't raised");
        var i = Prop<int>(s, "FirstTruck") + t; ref var b = ref Bodies(s)[i]; b.Yaw = b.AimYaw = yaw; b.X = x; b.Z = z; b.Hp = b.Full = 2000; return i;
    }
    /// <summary>Sends vehicle i to x, z as its squad's rules would (a tank or Construction Vehicle has no order of its own without a squad; a transport takes the player's).</summary>
    private static void Go(BattleSim s, int i, float x, float z) { var tasks = Field<Dirtside.Sim.Battle.Task[]>(s, "_task"); tasks[i] = new Dirtside.Sim.Battle.Task { Duty = Duty.Go, X = x, Z = z, Node = -1, Other = -1 }; }
    private static void Steps(BattleSim s, int n) { for (var k = 0; k < n; k++) s.Step(); }
    private static float Dist(in Body b, float x, float z) => MathF.Sqrt((b.X - x) * (b.X - x) + (b.Z - z) * (b.Z - z));
    private static void Finite(in Body b) => Assert.True(float.IsFinite(b.X + b.Z + b.Yaw + b.VX + b.VZ), "a vehicle's place went to NaN");

    /// <summary>Check 1: a transport driven by hand at full lock draws a circle of wheelbase / tan(steerMost) (within 5 %), standing still it never turns, and a tracked vehicle told
    /// to face behind it pivots where it stands. Broken once: the yaw rate made from the steer alone (turning on the spot).</summary>
    [Fact]
    public void Wheels_turn_through_their_circle_and_tracks_pivot()
    {
        using var s = Quiet(); var at = Flat(s, 40); var i = Vehicle(s, at.X - 10, at.Y, 0); var b = Bodies(s); var id = b[i].Id; var k = s.Data.Drive.Truck!;
        for (var t = 0; t < 30; t++) { s.Steer(new Steer(id, new Vector2(-1, 0), 0, 0, SteerKeys.None, 0, 0, 2)); s.Step(); } // standing, full lock: no turn
        Assert.InRange(MathF.Abs(MathF.IEEERemainder(b[i].Yaw, MathF.Tau)), 0, 0.01f);
        for (var t = 0; t < 20 * 6; t++) { s.Steer(new Steer(id, new Vector2(-1, 0.3f), 0, 0, SteerKeys.None, 0, 0, 2)); s.Step(); Finite(b[i]); } // on the circle
        var xs = new List<Vector2>(); for (var t = 0; t < 20 * 20; t++) { s.Steer(new Steer(id, new Vector2(-1, 0.3f), 0, 0, SteerKeys.None, 0, 0, 2)); s.Step(); xs.Add(new Vector2(b[i].X, b[i].Z)); }
        s.Steer(new Steer(-1, Vector2.Zero, 0, 0, SteerKeys.None, 0, 0, 0));
        var mid = new Vector2(xs.Average(p => p.X), xs.Average(p => p.Y)); var r = xs.Average(p => Vector2.Distance(p, mid)); var want = k.Wheelbase / MathF.Tan(k.SteerMost);
        Assert.InRange(r, want * 0.95f, want * 1.05f);
        var j = Vehicle(s, at.X + 15, at.Y + 20, 0, "battle_tank"); Steps(s, 2); var x0 = b[j].X; var z0 = b[j].Z;
        s.Give(new Order(OrderKind.Face, -1, b[j].X, b[j].Z - 30, Man: b[j].Id)); Steps(s, 20 * 15);
        Assert.InRange(MathF.Abs(MathF.IEEERemainder(b[j].Yaw - MathF.PI, MathF.Tau)), 0, 0.2f); Assert.True(Dist(b[j], x0, z0) < 1.5f, $"the tank moved {Dist(b[j], x0, z0):0.0} m to turn");
    }

    /// <summary>Check 2: a goal straight behind a transport, further than it backs up by itself: reached by a three-point turn, never by turning on the spot (its yaw never changes while
    /// it stands, and never faster than its circle allows). A goal 25 m behind: it backs there, nose kept. Broken once: three-point turns that never ended.</summary>
    [Fact]
    public void A_goal_behind_is_reached_by_a_three_point_turn_and_a_short_one_backs()
    {
        using var s = Quiet(); var at = Flat(s, 45); var i = Vehicle(s, at.X, at.Y + 20, 0); var b = Bodies(s); var k = s.Data.Drive.Truck!; Steps(s, 2);
        float gx = b[i].X, gz = b[i].Z - 60; s.Give(new Order(OrderKind.Move, -1, gx, gz, Man: b[i].Id)); var most = MathF.Tan(k.SteerMost) / k.Wheelbase * 1.05f + 0.02f; var turns = 0; var lastYaw = b[i].Yaw;
        for (var t = 0; t < 20 * 90 && Dist(b[i], gx, gz) > 4; t++)
        {
            s.Step(); Finite(b[i]); var d = Drive(s, i); if (t % 20 == 0) Trace.Add($"t{t / 20} at {b[i].X - gx:0.0},{b[i].Z - gz:0.0} yaw {b[i].Yaw:0.00} v {d.V:0.0} st {d.Steer:0.00} turn {d.Turn}/{d.Turns} left {d.TurnLeft:0.0} plan {d.Plan} way {d.WayAt}/{d.WayN} gear {d.Gear} tries {d.Tries} held {b[i].Held:0.0}"); var turned = MathF.Abs(MathF.IEEERemainder(b[i].Yaw - lastYaw, MathF.Tau)) / Dt; lastYaw = b[i].Yaw; if (d.Turn != 0) turns = Math.Max(turns, d.Turns);
            Assert.True(turned <= MathF.Abs(d.V) * most + 1e-3f, $"it turned {turned:0.00} rad/s at {d.V:0.00} m/s: on the spot");
        }
        Assert.True(Dist(b[i], gx, gz) <= 4, $"never got there: {Dist(b[i], gx, gz):0} m left ({BattleSimSays(s, i)}) " + string.Join(" | ", Trace)); Assert.True(turns >= 1, "it got behind itself without a three-point turn");
        Steps(s, 40); var yaw = b[i].Yaw; float hx = MathF.Sin(yaw), hz = MathF.Cos(yaw); float bx = b[i].X - hx * 25, bz = b[i].Z - hz * 25; s.Give(new Order(OrderKind.Move, -1, bx, bz, Man: b[i].Id));
        var backed = false; for (var t = 0; t < 20 * 40 && Dist(b[i], bx, bz) > 4; t++) { s.Step(); if (Drive(s, i).V < -0.5f) backed = true; }
        Assert.True(backed && Dist(b[i], bx, bz) <= 4, "a short move behind didn't back there"); Assert.InRange(MathF.Abs(MathF.IEEERemainder(b[i].Yaw - yaw, MathF.Tau)), 0, 0.5f);
    }
    private readonly List<string> Trace = [];
    private static string BattleSimSays(BattleSim s, int i) => (string?)Call(s, "DriveSays", i) ?? "";

    /// <summary>Check 3: the ground. A slope too steep is refused (it stops below the top; no NaN); in bug juice deep enough to bog it crawls with its wheels spinning and gets out;
    /// a transport crawls across a narrow trench and is refused a wide one (it gives up: "Can't get there", after its tries, never looping); a tank crosses the wide one and the man in
    /// it is unhurt, the trench as it was. Broken once: trenches never measured (TooWide always false).</summary>
    [Fact]
    public void Slopes_bog_and_trenches()
    {
        // A slope steeper than it climbs (the slope it may climb made small for the check, the land's own slope found near the ship): it stops at its foot.
        using (var steep = Quiet(0, ("drive.drive.truck.climbMost", 0.03f)))
        {
            var sg = Ground(steep); var sb = Bodies(steep); var hill = Slope(steep, 0.06f); var v = Vehicle(steep, hill.X, hill.Y, hill.Z); Steps(steep, 2); var vid = sb[v].Id; var h0 = sg.Walk(sb[v].X, sb[v].Z);
            for (var t = 0; t < 20 * 15; t++) { steep.Steer(new Steer(vid, new Vector2(0, 1), 0, 0, SteerKeys.None, 0, 0, 2)); steep.Step(); Finite(sb[v]); }
            Assert.True(sg.Walk(sb[v].X, sb[v].Z) - h0 < 1.5f, $"it climbed {sg.Walk(sb[v].X, sb[v].Z) - h0:0.0} m up a slope steeper than it climbs");
        }
        using var s = Quiet(); var g = Ground(s); var b = Bodies(s);
        // Bog: bug juice poured on its way.
        var at2 = Flat(s, 50); var j = Vehicle(s, at2.X, at2.Y - 40, 0); var land = s.Earth; for (var n = 0; n < 40; n++) land.Liquid.Pour(at2.X + (n % 5 - 2) * 2.5f, at2.Y + (n / 5 - 4) * 2.5f, 6000, 1);
        Steps(s, 20 * 3); var jid = b[j].Id; var slow = float.MaxValue; var slip = 0f;
        for (var t = 0; t < 20 * 60 && b[j].Z < at2.Y + 35; t++) { s.Steer(new Steer(jid, new Vector2(0, 1), 0, 0, SteerKeys.None, 0, 0, 2)); s.Step(); Finite(b[j]); var d = Drive(s, j); if (MathF.Abs(b[j].Z - at2.Y) < 6) { slow = MathF.Min(slow, MathF.Abs(d.V)); slip = MathF.Max(slip, d.Slip); } }
        s.Steer(new Steer(-1, Vector2.Zero, 0, 0, SteerKeys.None, 0, 0, 0)); Assert.True(b[j].Z >= at2.Y + 35, "it never got out of the bog"); Assert.True(slow < 3 && slip > 0, $"the bog didn't slow it (least {slow:0.0} m/s, slip {slip:0.00})");
        // Trenches: a narrow one, then a wide one (two lines side by side), both long.
        var at3 = Flat(s, 60); g.Trench(at3.X - 150, at3.Y, at3.X + 150, at3.Y); g.Trench(at3.X - 150, at3.Y + 30, at3.X + 150, at3.Y + 30); g.Trench(at3.X - 150, at3.Y + 31, at3.X + 150, at3.Y + 31);
        var m = Vehicle(s, at3.X, at3.Y - 20, 0); Steps(s, 2); s.Give(new Order(OrderKind.Move, -1, at3.X, at3.Y + 15, Man: b[m].Id));
        for (var t = 0; t < 20 * 60 && Dist(b[m], at3.X, at3.Y + 15) > 4; t++) { s.Step(); Finite(b[m]); var d = Drive(s, m); if (t % 20 == 0) Trace.Add($"t{t / 20} {b[m].X - at3.X:0.0},{b[m].Z - at3.Y:0.0} yaw {b[m].Yaw:0.00} v {d.V:0.0} turn {d.Turn}/{d.Turns} plan {d.Plan} way {d.WayAt}/{d.WayN} tries {d.Tries} says {d.Says} held {b[m].Held:0.0} dug {g.Dug(b[m].X, b[m].Z + 3.6f)}"); }
        Assert.True(Dist(b[m], at3.X, at3.Y + 15) <= 4, "the transport didn't crawl across the narrow trench " + string.Join(" | ", Trace));
        s.Give(new Order(OrderKind.Move, -1, at3.X, at3.Y + 50, Man: b[m].Id)); var gave = false;
        Trace.Clear(); for (var t = 0; t < 20 * 150 && !gave; t++) { s.Step(); Finite(b[m]); gave = Drive(s, m).Says == 3; var d = Drive(s, m); if (t % 40 == 0) Trace.Add($"t{t / 20} {b[m].X - at3.X:0.0},{b[m].Z - at3.Y:0.0} yaw {b[m].Yaw:0.00} v {d.V:0.0} turn {d.Turn}/{d.Turns} plan {d.Plan} way {d.WayAt}/{d.WayN} part {d.Partial} tries {d.Tries} says {d.Says} nohead {d.NoHead:0.0}"); Assert.True(b[m].Z < at3.Y + 31.5f, "the transport crossed a trench wider than it crosses"); }
        Assert.True(gave, "it never gave up on the wide trench " + string.Join(" | ", Trace));
        // The tank dips through the wide one; a man standing in it is unhurt.
        var tank = Vehicle(s, at3.X + 40, at3.Y + 18, 0, "battle_tank"); var man = Array.FindIndex(b, x => x.Side == Side.Humans && x.Role == Role.Rifleman && x.Able);
        if (man < 0) { var q = (int)Call(s, "RaiseSquad", Trade.Soldiers, 4, at3.X + 40, at3.Y + 30.5f)!; man = Squads(s)[q].First + 1; }
        b[man].X = at3.X + 40; b[man].Z = at3.Y + 30.5f; var hp = b[man].Hp; s.Give(new Order(OrderKind.Hold, b[man].Group, Man: b[man].Id)); Steps(s, 2);
        Go(s, tank, at3.X + 40, at3.Y + 45);
        Trace.Clear(); for (var t = 0; t < 20 * 90 && Dist(b[tank], at3.X + 40, at3.Y + 45) > 4; t++) { s.Step(); Finite(b[tank]); var d = Drive(s, tank); if (t % 20 == 0) Trace.Add($"t{t / 20} {b[tank].X - at3.X:0.0},{b[tank].Z - at3.Y:0.0} yaw {b[tank].Yaw:0.00} v {d.V:0.0} turn {d.Turn}/{d.Turns} plan {d.Plan} way {d.WayAt}/{d.WayN} part {d.Partial} tries {d.Tries} says {d.Says} held {b[tank].Held:0.0}"); }
        Assert.True(Dist(b[tank], at3.X + 40, at3.Y + 45) <= 4, $"the tank didn't cross the wide trench ({BattleSimSays(s, tank)}; the transport at {b[m].X - at3.X:0.0},{b[m].Z - at3.Y:0.0} yaw {b[m].Yaw:0.00}; the man at {b[man].X - at3.X:0.0},{b[man].Z - at3.Y:0.0} in trench {b[man].InTrench}) " + string.Join(" | ", Trace)); Assert.True(b[man].Hp >= hp, "the man in the trench was hurt");
        Assert.True(g.Dug(at3.X + 40, at3.Y + 30.5f), "the trench was filled");
    }

    /// <summary>Check 7 (review): downhill it runs a little over its top speed, never more than downMost over it, no NaN. Broken once: the downhill pull left out (it never passed its top).</summary>
    [Fact]
    public void Downhill_runs_a_little_faster_braked_at_downMost()
    {
        var (held, free) = (DownhillTop(0), DownhillTop(0.5f));
        Assert.True(free > held * 1.02f, $"downhill it never ran faster than it is let ({free:0.00} against {held:0.00} m/s)"); Assert.True(free <= held * 1.5f + 0.3f, $"downhill it ran away ({free:0.00} m/s)");
    }
    /// <summary>The fastest a transport goes down a slope by hand in three seconds from its top speed, with downMost as given (rough, soft and bog left out).</summary>
    private static float DownhillTop(float downMost)
    {
        using var s = Quiet(0, ("drive.drive.truck.downMost", downMost), ("drive.drive.truck.roughSlow", 0), ("drive.drive.truck.softSlow", 0), ("drive.drive.truck.bogAt", 2)); var b = Bodies(s); var hill = Slope(s, 0.06f);
        float hx = MathF.Sin(hill.Z), hz = MathF.Cos(hill.Z); var i = Vehicle(s, hill.X + hx * 48, hill.Y + hz * 48, hill.Z + MathF.PI); Steps(s, 2); var id = b[i].Id;
        Field<BattleSim.DriveState[]>(s, "_drive")[i - Prop<int>(s, "FirstTruck")].V = s.Data.Kinds[b[i].Kind].Run; var top = 0f;
        for (var t = 0; t < 20 * 3; t++) { s.Steer(new Steer(id, new Vector2(0, 1), 0, 0, SteerKeys.None, 0, 0, 2)); s.Step(); Finite(b[i]); top = MathF.Max(top, Drive(s, i).V); }
        s.Steer(new Steer(-1, Vector2.Zero, 0, 0, SteerKeys.None, 0, 0, 0)); return top;
    }

    /// <summary>Check 4: our men are run down only by a vehicle driven by hand faster than a walk; a computer driver stops for a man lying in its way, waits, then creeps on without
    /// harm. Broken once: computer drivers running men down as the hand does.</summary>
    [Fact]
    public void Men_are_run_down_only_by_hand_and_computer_drivers_wait_then_creep()
    {
        using var s = Quiet(); var b = Bodies(s); var at = Flat(s, 50); var q = (int)Call(s, "RaiseSquad", Trade.Soldiers, 4, at.X, at.Y)!; var sq = Squads(s)[q]; Steps(s, 2);
        var lying = sq.First + 1; ref var m = ref b[lying]; m.X = at.X; m.Z = at.Y; m.Down = true; m.Hp = 50; Do(ref m); var hp = m.Hp;
        var i = Vehicle(s, at.X, at.Y - 30, 0); Steps(s, 2); s.Give(new Order(OrderKind.Move, -1, at.X, at.Y + 30, Man: b[i].Id)); var waited = false;
        for (var t = 0; t < 20 * 60 && Dist(b[i], at.X, at.Y + 30) > 4; t++) { s.Step(); Finite(b[i]); if (Drive(s, i).Says == 2) waited = true; b[lying].Hp = MathF.Min(b[lying].Hp, 50); }
        Assert.True(waited, "the computer driver never stopped for the man"); Assert.True(b[lying].Hp >= hp - 0.01f && b[lying].Act != Act.Dead, "the computer driver hurt our man");
        // By hand, fast, into a man lying in the way: he is hurt.
        var other = sq.First + 2; ref var o = ref b[other]; var at2 = Flat(s, 50); o.X = at2.X; o.Z = at2.Y; o.Down = true; o.Hp = 50; Do(ref o);
        var j = Vehicle(s, at2.X, at2.Y - 45, 0); Steps(s, 2); var id = b[j].Id; var was = b[other].Hp;
        for (var t = 0; t < 20 * 10 && b[j].Z < at2.Y + 10; t++) { s.Steer(new Steer(id, new Vector2(0, 1), 0, 0, SteerKeys.None, 0, 0, 2)); s.Step(); }
        s.Steer(new Steer(-1, Vector2.Zero, 0, 0, SteerKeys.None, 0, 0, 0)); Steps(s, 2);
        Assert.True(b[other].Hp < was || b[other].Act == Act.Dead, "driven by hand fast into a man, it didn't hurt him");
    }
    private static void Do(ref Body b) { b.Act = Act.Wounded; b.ActTime = 0; b.VX = b.VZ = 0; b.Bleed = 0; b.Stable = true; }

    /// <summary>Check 5: boarding. Three squads of eleven joined as one band, told into an eleven-seat transport: one whole squad with its sergeant leaves the band and gets in (all
    /// eleven, queued and climbing); the other two stay a band outside. A band with no sergeant left: the men nearest the transport split off and get in. Broken once: the whole band
    /// sent to the tailgate.</summary>
    [Fact]
    public void A_band_too_big_splits_off_a_full_squad_that_fits()
    {
        using var s = Quiet(); var b = Bodies(s); var at = Flat(s, 50); var i = Vehicle(s, at.X, at.Y, 0); var sq = Squads(s); var seats = s.Data.Transport.Seats;
        var ks = Enumerable.Range(0, 3).Select(n => (int)Call(s, "RaiseSquad", Trade.Soldiers, 11, at.X - 25 + n * 6, at.Y - 25 - n * 6)!).ToArray(); Steps(s, 2);
        foreach (var k in ks.Skip(1)) s.Give(new Order(OrderKind.Join, ks[0], What: k)); Steps(s, 2); Assert.True(ks.All(k => sq[k].Band >= 0), "the band wasn't made");
        s.Give(new Order(OrderKind.Move, ks[2], b[i].X, b[i].Z, What: 2)); s.Step();
        var on = ks.Where(k => sq[k].Truck == i).ToArray(); Assert.True(on.Length == 1, $"{on.Length} squads were sent to the transport"); var boarded = sq[on[0]];
        Assert.Equal(-1, boarded.Band); Assert.True(b[boarded.Leader].Role == Role.Leader && b[boarded.Leader].Able, "the squad that boards has no sergeant");
        var rest = ks.Where(k => k != on[0]).ToArray(); Assert.True(rest.All(k => sq[k].Band >= 0 && sq[k].Band == sq[rest[0]].Band && sq[k].Truck < 0), "the rest aren't one band outside");
        var climbed = false; for (var t = 0; t < 20 * 60 && (int)Call(s, "Aboard", i)! < Math.Min(seats, 11); t++) { s.Step(); for (var n = boarded.First; n < boarded.First + boarded.Count; n++) climbed |= b[n].Act == Act.Board; }
        Assert.Equal(Math.Min(seats, 11), (int)Call(s, "Aboard", i)!); Assert.True(climbed, "nobody climbed in");
        // The rest have no sergeant: the nearest men split off and get in a second transport.
        foreach (var k in rest) { ref var l = ref b[sq[k].Leader]; l.Act = Act.Dead; l.Hp = 0; } Steps(s, 4);
        var j = Vehicle(s, at.X + 20, at.Y - 40, 0); Steps(s, 2); s.Give(new Order(OrderKind.Move, rest[0], b[j].X, b[j].Z, What: 2)); s.Step();
        var riders = Enumerable.Range(0, Prop<int>(s, "Infantry")).Where(k => sq[k].Truck == j).ToArray(); Assert.True(riders.Length >= 1, "no squad was split off for the second transport");
        Assert.True(riders.Sum(k => Enumerable.Range(sq[k].First, sq[k].Count).Count(n => b[n].Able)) <= seats, "more men split off than it seats");
        for (var t = 0; t < 20 * 60 && (int)Call(s, "Aboard", j)! == 0; t++) s.Step(); Assert.True((int)Call(s, "Aboard", j)! > 0, "nobody got in");
    }

    /// <summary>Check 6: eighty vehicles of every kind driving to and fro among each other and a few hundred men: no exception, no NaN, nothing allocated once going (one thread, the
    /// whole war step); then a save and load mid-turn and on again. Broken once: a way buffer made per plan.</summary>
    [Fact]
    public void Eighty_vehicles_drive_without_allocating_and_save_and_load_mid_turn()
    {
        using var s = Quiet(1, ("war.start.transports", 0)); var b = Bodies(s); var at = Flat(s, 60); var kinds = new[] { "truck", "plough", "howitzer_tank", "battle_tank" }; var dice = new Random(3); var ids = new List<int>();
        for (var n = 0; n < 80; n++) { var i = Vehicle(s, at.X - 120 + n % 10 * 24, at.Y - 120 + n / 10 * 28, n * 0.7f, kinds[n % 4]); ids.Add(b[i].Id); }
        for (var n = 0; n < 12; n++) Call(s, "RaiseSquad", Trade.Soldiers, 11, at.X - 100 + n * 15, at.Y + 140);
        Steps(s, 2); void Send() { foreach (var id in ids) s.Give(new Order(dice.Next(5) == 0 ? OrderKind.Reverse : OrderKind.Move, -1, at.X + dice.Next(-200, 200), at.Y + dice.Next(-200, 200), Man: id)); }
        Send(); Steps(s, 20 * 8); Send(); Steps(s, 20 * 3); foreach (var i in Enumerable.Range(Prop<int>(s, "FirstTruck"), 80)) if (b[i].Kind != b[Prop<int>(s, "FirstTruck")].Kind) Go(s, i, at.X + dice.Next(-200, 200), at.Y + dice.Next(-200, 200)); Steps(s, 20 * 3);
        var before = GC.GetAllocatedBytesForCurrentThread(); Steps(s, 20 * 2); var made = GC.GetAllocatedBytesForCurrentThread() - before;
        foreach (var i in Enumerable.Range(Prop<int>(s, "FirstTruck"), 80)) Finite(b[i]); Assert.True(made == 0, $"{made} bytes allocated in two seconds of driving");
        Directory.CreateDirectory(_folder); var file = Path.Combine(_folder, "drive.war"); WarSave.Take(s, new SaveInfo("test", "own", new DateTime(2026, 12, 7), 1, "", "test")).Write(file);
        using var l = WarSave.Load(file); var lb = Bodies(l); var first = Prop<int>(l, "FirstTruck"); var turning = Enumerable.Range(first, 80).Count(i => Drive(l, i).HasGoal);
        Assert.True(turning > 0, "the vehicles' driving was lost in the save"); Steps(l, 20 * 3); foreach (var i in Enumerable.Range(first, 80)) Finite(lb[i]);
    }
}
