using System.Numerics;
using System.Reflection;
using Dirtside.Sim.Battle;
using Dirtside.Sim.Save;

namespace Dirtside.Sim.Tests;

/// <summary>v0.1.2 track armour (wave 4): vehicles' parts, plates, crews, bench shooting. Does-it-crash-or-break checks only; how it feels and plays is the owner's
/// (docs/reports/v012-armour.md has the "please try" list). Each was seen failing once on purpose (the report says how).</summary>
public class V012ArmourTests : IDisposable
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static T Field<T>(object o, string name) => (T)o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object?[] args) => o.GetType().GetMethods(Any).Single(m => m.Name == name && m.GetParameters().Length == args.Length && m.GetParameters().Zip(args).All(p => p.Second is null || p.First.ParameterType.IsInstanceOfType(p.Second) || p.First.ParameterType.IsByRef)).Invoke(o, args);
    private static T Prop<T>(object o, string name) => (T)o.GetType().GetProperty(name, Any)!.GetValue(o)!;
    private static Body[] Bodies(BattleSim s) => Field<Body[]>(s, "_b");
    private static Squad[] Squads(BattleSim s) => Field<Squad[]>(s, "_squads");
    private static WarState War(BattleSim s) => Field<WarState>(s, "_w");
    private static int First(BattleSim s) => Prop<int>(s, "FirstTruck");
    private static float[] Parts(BattleSim s) => Field<float[]>(s, "_parts");
    private const int PartsMost = BattleSim.PartsMost;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "dirtside armour tests", Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }

    /// <summary>A quiet war: no bugs, no starter squads, no transports.</summary>
    private static BattleSim Quiet(params (string, float)[] more) => Quiet(0, more);
    private static BattleSim Quiet(int threads, params (string, float)[] more)
    {
        var d = new Dictionary<string, float> { ["war.start.engineers"] = 0, ["war.start.workers"] = 0, ["war.start.transports"] = 0 }; foreach (var (k, v) in more) d[k] = v;
        var s = BattleSim.NewWar(5, new WarSetup(Half: 800, Apart: 800, Squads: 0, Bugs: 0, Works: false), BattleNumbers.Own(0, 0).Make(d), threads); s.Step(); return s;
    }

    /// <summary>Open, dry, level ground near the ship.</summary>
    private static Vector2 Flat(BattleSim s, float r)
    {
        var g = Field<Footing>(s, "_g"); var w = War(s); var best = new Vector2(w.Ship.X + 150, w.Ship.Z); var bs = float.MaxValue;
        for (var a = 0; a < 24; a++) for (var d = 120f; d < 420; d += 40)
        {
            float cx = w.Ship.X + MathF.Cos(a * 0.2618f) * d, cz = w.Ship.Z + MathF.Sin(a * 0.2618f) * d; float lo = 1e9f, hi = -1e9f; var bad = false;
            for (var x = -r; x <= r && !bad; x += 4) for (var z = -r; z <= r && !bad; z += 4) { if (g.Stuck(cx + x, cz + z) || g.Water(cx + x, cz + z) > 0 || g.Dug(cx + x, cz + z)) bad = true; var h = g.Walk(cx + x, cz + z); lo = MathF.Min(lo, h); hi = MathF.Max(hi, h); }
            if (!bad && hi - lo < bs) { bs = hi - lo; best = new Vector2(cx, cz); }
        }
        return best;
    }

    /// <summary>A vehicle body of this kind at x, z facing yaw (no crew), its parts made.</summary>
    private static int Vehicle(BattleSim s, float x, float z, float yaw, string kind)
    {
        var t = (int)Call(s, "NextTruck")!; Assert.True(t >= 0, "no vehicle place"); Assert.True((bool)Call(s, "RaiseHand", Trade.Trucks, x, z, kind)!, "the vehicle wasn't raised");
        var i = First(s) + t; ref var b = ref Bodies(s)[i]; b.Yaw = b.AimYaw = yaw; b.X = x; b.Z = z; b.Hp = b.Full = 4000; s.Step(); return i;
    }

    /// <summary>The part of vehicle i called <paramref name="name"/> (armour.json), its place in the slot's parts.</summary>
    private static int Part(BattleSim s, int i, string name)
    {
        var st = Field<BattleSim.ArmourState[]>(s, "_armour")[i - First(s)]; var into = new ModuleInfo[PartsMost]; var n = s.CopyModules(st.Layout, into);
        for (var p = 0; p < n; p++) if (into[p].Name == name) return (i - First(s)) * PartsMost + p; throw new InvalidOperationException($"no part {name}");
    }

    /// <summary>A hit on vehicle i from a point along dir (ArmourHit), strong enough to go through.</summary>
    private static void Hit(BattleSim s, int i, Vector3 from, Vector3 dir, float damage, float pen = 20, float depth = 4) => Call(s, "ArmourHit", i, from, dir, damage, pen, depth, (byte)0, 0f, -1);

    /// <summary>Check 1: a blow from behind meets the rear plate (from the front the front, from above the top) and goes on into the parts at the back (the Ox's engine), not the barrel
    /// at the front. Broken once: the face read from the vehicle's own heading instead of the blow's.</summary>
    [Fact]
    public void A_blow_from_behind_meets_the_rear_plate_and_the_parts_behind()
    {
        using var s = Quiet(); var at = Flat(s, 30); var i = Vehicle(s, at.X, at.Y, 0.4f, "battle_tank"); var b = Bodies(s); var k = s.Data.Kinds[b[i].Kind];
        var ahead = new Vector3(MathF.Sin(b[i].Yaw), 0, MathF.Cos(b[i].Yaw)); float plate = 0; var args = new object?[] { i, -ahead, plate };
        Assert.Equal(0, (int)typeof(BattleSim).GetMethod("ArmourFace", Any)!.Invoke(s, args)!); Assert.Equal(k.Front, (float)args[2]!, 2); // coming at its nose
        args = [i, ahead, 0f]; Assert.Equal(2, (int)typeof(BattleSim).GetMethod("ArmourFace", Any)!.Invoke(s, args)!); Assert.Equal(k.Rear, (float)args[2]!, 2); // from behind
        args = [i, new Vector3(0.1f, -1, 0), 0f]; Assert.Equal(3, (int)typeof(BattleSim).GetMethod("ArmourFace", Any)!.Invoke(s, args)!);
        var ground = Field<Footing>(s, "_g").Walk(b[i].X, b[i].Z); var engine = Part(s, i, "engine"); var barrel = Part(s, i, "barrel"); var parts = Parts(s); var e0 = parts[engine]; var b0 = parts[barrel];
        Hit(s, i, new Vector3(b[i].X, ground + 1.1f, b[i].Z) - ahead * 8, ahead, 400);
        Assert.True(parts[engine] < e0, "a blow from behind didn't reach the engine at the back"); Assert.Equal(b0, parts[barrel]); Assert.True(b[i].Hp < b[i].Full, "the hull took nothing");
        Assert.True(Field<BattleSim.ArmourState[]>(s, "_armour")[i - First(s)].HitAt > 0, "the hit wasn't remembered: its crew would never smoke when backing off"); // review: HitAt was once lost in a comment
    }

    /// <summary>Check 2: a transport sent off drives; with its rear wheels destroyed it stays where it is (immobile), and its label says so. Broken once: ArmourPace not read by the drive.</summary>
    [Fact]
    public void A_destroyed_track_or_wheel_set_immobilises()
    {
        using var s = Quiet(); var at = Flat(s, 60); var b = Bodies(s); var i = Vehicle(s, at.X - 30, at.Y, MathF.PI / 2, "truck"); var id = b[i].Id;
        s.Give(new Order(OrderKind.Move, -1, at.X + 30, at.Y, Man: id)); for (var t = 0; t < 20 * 4; t++) s.Step(); Assert.True(MathF.Abs(b[i].X - (at.X - 30)) > 3, "a whole transport didn't move");
        var j = Vehicle(s, at.X - 30, at.Y + 20, MathF.PI / 2, "truck"); Parts(s)[Part(s, j, "rear wheels")] = 0; var x0 = b[j].X; var z0 = b[j].Z;
        s.Give(new Order(OrderKind.Move, -1, at.X + 30, at.Y + 20, Man: b[j].Id)); for (var t = 0; t < 20 * 6; t++) s.Step();
        Assert.True(MathF.Abs(b[j].X - x0) < 0.3f && MathF.Abs(b[j].Z - z0) < 0.3f, "a transport with its wheels destroyed still drove");
        var cars = new VehicleNow[100]; var n = s.CopyVehicles(cars); var me = cars[..n].Single(v => v.Body == b[j].Id); Assert.Equal("Wheels broken", me.Word);
    }

    /// <summary>Check 3: a hit on the Ox's shell rack with the cook-off sure: it blows a moment later, the Ox is a wreck (an Ox wreck), and nothing breaks. Broken once: a
    /// CookOff that never killed the hull.</summary>
    [Fact]
    public void An_ammo_rack_cooks_off_without_a_crash()
    {
        using var s = Quiet(("armour.armour.cookOff", 1)); var at = Flat(s, 30); var b = Bodies(s); var i = Vehicle(s, at.X, at.Y, 0, "battle_tank"); var wrecks = War(s).WreckCount;
        var rack = Part(s, i, "shell rack"); var ground = Field<Footing>(s, "_g").Walk(b[i].X, b[i].Z); var back = new Vector3(MathF.Sin(b[i].Yaw), 0, MathF.Cos(b[i].Yaw)) * -1.2f;
        Hit(s, i, new Vector3(b[i].X + back.X, ground + 6, b[i].Z + back.Z), new Vector3(0, -1, 0), 900);
        Assert.True(Parts(s)[rack] <= 0, "the rack wasn't destroyed"); for (var t = 0; t < 20 * 2; t++) s.Step();
        Assert.Equal(Act.Dead, b[i].Act); Assert.Equal(wrecks + 1, War(s).WreckCount); var list = new WreckView[64]; var n = s.CopyWrecks(list); Assert.Contains(list[..n], w => w.Kind == WreckKind.Ox);
    }

    /// <summary>Check 4: an Ox made at the gun works with its crew, who take their seats; when all its crew are dead it is a wreck (v0.1.1 item 3; B13 gap 12: the Ox leaves one).
    /// Broken once: the Ox left out of WreckOf (it lay as the dead do, no wreck).</summary>
    [Fact]
    public void All_crew_dead_makes_a_wreck()
    {
        using var s = Quiet(("war.start.iron", 4000)); for (var t = 0; t < 20; t++) s.Step(); ((HashSet<string>)Field<object>(War(s), "Known")).Add("tanks");
        Assert.True(s.Building(s.War.Ours, out var ship)); var works = Call(s, "Place", s.BuildingKinds.First(k => k.Name == "gun_works").Number, ship.X - 70, ship.Z - 80, 0f, 1f)!;
        var ox = s.Recipes.First(r => r.Shown == "Battle tank (Ox)").Number; s.Give(new Order(OrderKind.Switch, (int)works.GetType().GetField("Number", Any)!.GetValue(works)!, What: ox)); s.Step();
        Call(s, "RaiseVehicle", works); for (var t = 0; t < 30; t++) s.Step();
        var rides = War(s).Rides; var t0 = Array.FindIndex(rides, r => r.BattleTank && r.Lift != BattleSim.Lift.None); Assert.True(t0 >= 0, "no Ox was raised"); var hull = First(s) + t0; var b = Bodies(s);
        var crew = Enumerable.Range(0, b.Length).Where(m => b[m].Riding && b[m].Carrier == hull && b[m].Able).ToArray(); Assert.NotEmpty(crew);
        var cars = new VehicleNow[100]; var n = s.CopyVehicles(cars); Assert.Contains(cars[..n], v => v.Body == b[hull].Id && v.CrewAble > 0);
        var wrecks = War(s).WreckCount; foreach (var m in crew) Call(s, "Kill", m, Vector3.Zero, 0f, 0f, (ushort)0); for (var t = 0; t < 20 * 2; t++) s.Step();
        Assert.Equal(Act.Dead, b[hull].Act); Assert.Equal(wrecks + 1, War(s).WreckCount);
    }

    /// <summary>Check 5: of a full squad on the transport's benches, only those in the transport.flapShooters seats nearest the flap shoot. Broken once: every rider counted as a
    /// shooter.</summary>
    [Fact]
    public void Only_the_flap_seats_fire()
    {
        using var s = Quiet(); var at = Flat(s, 40); var b = Bodies(s); var i = Vehicle(s, at.X, at.Y, 0, "truck"); var k = (int)Call(s, "RaiseSquad", Trade.Soldiers, 11, at.X + 5, at.Y)!; var q = Squads(s)[k];
        for (var m = q.First; m < q.First + q.Count; m++) { b[m].Riding = true; b[m].Carrier = i; b[m].Act = Act.Ride; b[m].Where = 4; b[m].Within = i; }
        s.Step(); var flap = s.Data.Transport.FlapShooters; var seats = Field<bool[]>(s, "_flapSeat"); Assert.Equal(flap, seats.Count(x => x));
        var shooters = Enumerable.Range(q.First, q.Count).Where(m => (bool)Call(s, "BenchShooter", m, b[m], q)!).ToArray(); Assert.Equal(Math.Min(flap, q.Count), shooters.Length);
        float Back(int m) => ((Vector2)Call(s, "Bench", b[m].Slot)!).X;
        var nearest = Enumerable.Range(q.First, q.Count).OrderBy(Back).Take(flap).ToHashSet(); Assert.True(nearest.SetEquals(shooters), "the shooters aren't those nearest the flap");
        foreach (var m in Enumerable.Range(q.First, q.Count).Except(shooters)) Assert.False((bool)Call(s, "BenchShooter", m, b[m], q)!);
    }

    /// <summary>Check 6: a transport and an Ox with damaged and destroyed parts, a fire burning and smoke used, saved and loaded: the parts, the fire and the seats come back, and the
    /// war goes on without allocating in the armour step. Broken once: the parts' health marked Made (not saved).</summary>
    [Fact]
    public void Damaged_parts_save_and_load()
    {
        using var s = Quiet(1); var at = Flat(s, 40); var b = Bodies(s); var i = Vehicle(s, at.X, at.Y, 0, "truck"); var j = Vehicle(s, at.X + 20, at.Y, 1, "battle_tank");
        var parts = Parts(s); parts[Part(s, i, "engine")] = 10; parts[Part(s, j, "left track")] = 0; parts[Part(s, j, "sight")] = 30;
        var st = Field<BattleSim.ArmourState[]>(s, "_armour"); st[j - First(s)].Burn = 5; st[j - First(s)].BurnAt = 0; for (var t = 0; t < 30; t++) s.Step();
        var before = GC.GetAllocatedBytesForCurrentThread(); for (var t = 0; t < 40; t++) s.Step(); Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Directory.CreateDirectory(_folder); var file = Path.Combine(_folder, "armour.war"); WarSave.Take(s, new SaveInfo("test", "own", new DateTime(2026, 12, 7), 1, "", "test")).Write(file);
        using var l = WarSave.Load(file); var lp = Parts(l); Assert.Equal(parts, lp); Assert.Equal(Field<int[]>(s, "_seats"), Field<int[]>(l, "_seats"));
        Assert.Equal(st[j - First(s)].Burn, Field<BattleSim.ArmourState[]>(l, "_armour")[j - First(l)].Burn);
        var cars = new VehicleNow[100]; var n = l.CopyVehicles(cars); var oxNow = cars[..n].Single(v => v.Body == b[j].Id); Assert.Equal(0u, oxNow.Modules & 1u << 2); Assert.Equal("On fire", oxNow.Word); // its left track destroyed, burning
        for (var t = 0; t < 20 * 3; t++) l.Step(); // and the loaded war goes on
    }
}
