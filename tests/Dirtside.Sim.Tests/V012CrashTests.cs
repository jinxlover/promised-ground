using System.Numerics;
using System.Reflection;
using Dirtside.Sim.Battle;
using Dirtside.Sim.Save;
using Xunit.Abstractions;

namespace Dirtside.Sim.Tests;

/// <summary>v0.1.2, final pass: one crash check (the owner: only test for things that crash or break the program). One small night war with v0.1.2's new things in it, each once:
/// homes raising the population cap; labourers carrying ore to a depot; a CX-12 boarded by a band too big for it (a full squad split off), driven, reversed and unloaded; a crate
/// fetched and set down; lasers fired at bugs; Entrench; a Warren cleared; one of our buildings climbed by small bugs; a Tunnel bug's pair of holes; a Psybug sent with news;
/// a spotlight lit at night; wire and traps; a vehicle's parts hit; a kill move; the 60-man cap. Then saved, loaded, stepped, and the Hive's heart killed. And every map size made.
/// Nothing here is about balance. The menu (no battle modes) is Dirtside.Tests.V012CrashTests.</summary>
public class V012CrashTests(ITestOutputHelper log)
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private delegate void StruckFn(in Fx f);
    private static T F<T>(object o, string name) => (T)o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static T P<T>(object o, string name) => (T)o.GetType().GetProperty(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object?[] args) => o.GetType().GetMethods(Any | BindingFlags.Static).Single(m => m.Name == name && m.GetParameters().Length == args.Length
        && m.GetParameters().Zip(args).All(p => p.Second is null || p.First.ParameterType.IsInstanceOfType(p.Second) || p.First.ParameterType.IsByRef && p.First.ParameterType.GetElementType()!.IsInstanceOfType(p.Second))).Invoke(o, args);
    private static int Kind(BattleSim s, string name) { var k = s.Data.Buildings.ToList().FindIndex(b => b.Name == name); if (k < 0) throw new InvalidOperationException(name); return k; }
    private static Structure Place(BattleSim s, string kind, float x, float z, float yaw = 0, float built = 1) => (Structure)Call(s, "Place", Kind(s, kind), x, z, yaw, built)!;
    private static bool Until(BattleSim s, Func<bool> done, int ticks) { for (var i = 0; i < ticks; i++) { if (done()) return true; s.Step(); } return done(); }
    private static void Steps(BattleSim s, int n) { for (var t = 0; t < n; t++) s.Step(); }

    /// <summary>Open, dry, level ground near the ship, at least r m round, away from <paramref name="not"/>.</summary>
    private static Vector2 Flat(BattleSim s, float r, params Vector2[] not)
    {
        var g = F<Footing>(s, "_g"); var w = F<WarState>(s, "_w"); var best = new Vector2(w.Ship.X + 150, w.Ship.Z); var bs = float.MaxValue;
        for (var a = 0; a < 24; a++) for (var d = 160f; d < 520; d += 40)
        {
            float cx = w.Ship.X + MathF.Cos(a * 0.2618f) * d, cz = w.Ship.Z + MathF.Sin(a * 0.2618f) * d; if (MathF.Max(MathF.Abs(cx), MathF.Abs(cz)) > g.Half - r - 60) continue;
            if (not.Any(n => Vector2.Distance(n, new(cx, cz)) < r * 2 + 40) || w.Buildings.Any(b => !b.Ruin && Vector2.Distance(new(b.X, b.Z), new(cx, cz)) < r + 30)) continue;
            float lo = 1e9f, hi = -1e9f; var bad = false;
            for (var x = -r; x <= r && !bad; x += 4) for (var z = -r; z <= r && !bad; z += 4) { if (g.Stuck(cx + x, cz + z) || g.Water(cx + x, cz + z) > 0 || g.Dug(cx + x, cz + z)) bad = true; var h = g.Walk(cx + x, cz + z); lo = MathF.Min(lo, h); hi = MathF.Max(hi, h); }
            if (!bad && hi - lo < bs) { bs = hi - lo; best = new Vector2(cx, cz); }
        }
        return best;
    }

    /// <summary>A bug put down by the cheat (0 Blade, 1 Shield), its body's place.</summary>
    private static int Put(BattleSim s, int what, float x, float z, int many = 1)
    {
        var b = F<Body[]>(s, "_b"); var before = Enumerable.Range(0, b.Length).Where(i => b[i].Side == Side.Bugs && b[i].Able).ToHashSet(); s.Do(new Cheat(CheatKind.Put, what, many, x, z));
        return Enumerable.Range(0, b.Length).First(i => b[i].Side == Side.Bugs && b[i].Able && !before.Contains(i));
    }

    private static int Vehicle(BattleSim s, float x, float z, string kind)
    {
        var t = (int)Call(s, "NextTruck")!; Assert.True(t >= 0, "no vehicle place"); Assert.True((bool)Call(s, "RaiseHand", Trade.Trucks, x, z, kind)!, $"no {kind} was raised");
        var i = P<int>(s, "FirstTruck") + t; ref var b = ref F<Body[]>(s, "_b")[i]; b.Yaw = b.AimYaw = 0; b.X = x; b.Z = z; return i;
    }

    [Fact]
    public void AWarWithEveryV012ThingRunsAndSavesAndLoads()
    {
        var watch = System.Diagnostics.Stopwatch.StartNew(); var lap = 0.0; void Lap(string what) { log.WriteLine($"{what}: {watch.Elapsed.TotalSeconds - lap:F1} s"); lap = watch.Elapsed.TotalSeconds; }
        using var s = BattleSim.NewWar(5, new WarSetup(Half: 1500, Apart: 1200, Squads: 2, Bugs: 600), BattleNumbers.Own(0, 0).Make(new Dictionary<string, float>
        {
            ["planet.look.day.start"] = 0, ["war.start.engineers"] = 1, ["war.start.workers"] = 16, /* v0.1.3 final: 16, not 6 (#14: works now take the ship's goods, so the first labourers feed them before any carry the mine's ore) */ ["war.population.shipBeds"] = 400, ["war.steady.landed"] = 0,
            ["hive.hive.tunnel.speed"] = 20, ["hive.hive.delay"] = 0, ["hive.hive.tunnel.warn"] = 1, ["hive.hive.tunnel.underChance"] = 0, ["hive.hive.messenger.most"] = 0,
        }));
        Steps(s, 40); var w = F<WarState>(s, "_w"); var b = F<Body[]>(s, "_b"); var squads = F<Squad[]>(s, "_squads"); var ship = w.Ship; Lap("landing");

        // Homes and the population cap: a home raises it.
        var cap = s.War.PopulationCap; Assert.True(cap > 0 && s.War.Population <= cap, $"population {s.War.Population} of {cap}");
        Place(s, "home", ship.X - 110, ship.Z - 110); Steps(s, 2); Assert.True(s.War.PopulationCap > cap, "a home didn't raise the cap");

        // Labourers: ore from a mine to a supply depot on foot.
        var field = w.Planet.Patches.Where(p => p.Left > 0).OrderBy(p => (p.X - ship.X) * (p.X - ship.X) + (p.Z - ship.Z) * (p.Z - ship.Z)).First();
        var mine = Place(s, "mine", field.X, field.Z); var dug = (Good)Call(s, "DugAt", mine)!; mine.Has[(int)dug] = 60; var oreDepot = Place(s, "depot", field.X + 70, field.Z + 10);

        // Night: a spotlight pointed at open ground shines.
        Assert.True(F<float>(s, "_dark") > 0.9f, "the war didn't start at night"); var lit = Flat(s, 20); var light = Place(s, "spotlight", lit.X - 120, lit.Y, MathF.PI / 2); Steps(s, 2);
        s.Give(new Order(OrderKind.Point, light.Number, lit.X, lit.Y));

        // Wire and traps: lines laid; a small bug on the wire is slowed.
        var line = Flat(s, 40, lit); Structure Line(string kind, float x, float z) { var p = Place(s, kind, x, z, 0, 0); p.Long = 60; Call(s, "Pieces", p); p.Built = 1; Call(s, "Lay", p); return p; }
        Line("barbed_wire", line.X, line.Y); Line("tank_traps", line.X + 30, line.Y); Steps(s, 12); var blade = Put(s, 0, line.X - 20, line.Y); b[blade].X = line.X; b[blade].Z = line.Y;
        Assert.True((float)Call(s, "DefenceSlow", blade)! < 1, "the wire doesn't slow a small bug");

        // A crate fetched from a supply depot and set down.
        var crates = Flat(s, 30, lit, line); var depot = Place(s, "depot", crates.X, crates.Y); depot.Has[(int)Good.Cartridges] = 200; depot.Has[(int)Good.Shells] = 200;
        var carriers = (int)Call(s, "RaiseSquad", Trade.Soldiers, 10, crates.X - 30f, crates.Y - 30f)!; Steps(s, 2); s.Give(new Order(OrderKind.Fetch, carriers, 7, What: depot.Number));
        int LiftOf() => Array.FindIndex(F<CrateLift[]>(s, "_lifts"), l => l.Stage != 0 && l.Squad == carriers);
        Assert.True(LiftOf() >= 0, "Get crate was refused");

        // The CX-12: three squads of eleven joined into one band, sent in; one full squad splits off and boards.
        var yard = Flat(s, 50, lit, line, crates); var cx = Vehicle(s, yard.X, yard.Y, "truck"); var seats = s.Data.Transport.Seats;
        var band = Enumerable.Range(0, 3).Select(n => (int)Call(s, "RaiseSquad", Trade.Soldiers, 11, yard.X - 25 + n * 6, yard.Y - 25 - n * 6)!).ToArray(); Steps(s, 2);
        foreach (var k in band.Skip(1)) s.Give(new Order(OrderKind.Join, band[0], What: k)); Steps(s, 2); s.Give(new Order(OrderKind.Move, band[2], b[cx].X, b[cx].Z, What: 2)); s.Step();
        Assert.Single(band, k => squads[k].Truck == cx);

        // Entrench: a rifle squad digs in where it stands.
        var diggers = squads.First(q => q is not null && q.Trade == Trade.Soldiers && q.Able > 5 && !band.Contains(q.I) && q.I != carriers); s.Give(new Order(OrderKind.Entrench, diggers.I)); s.Step(); var dugIn = w.Buildings.Any(x => x.Fox == diggers.I && !x.Ruin); var entrenchWhy = s.CanEntrench(new Order(OrderKind.Entrench, diggers.I)).Item2;

        // The 60-man cap: six squads of ten joined; a seventh stays out of the full band.
        var cap60 = Flat(s, 40, lit, line, crates, yard); Assert.Equal(60, s.MostInSquad); var sixty = Enumerable.Range(0, 6).Select(k => (int)Call(s, "RaiseSquad", Trade.Soldiers, 10, cap60.X, cap60.Y - 15 + k * 6)!).ToArray();
        var extra = (int)Call(s, "RaiseSquad", Trade.Soldiers, 5, cap60.X + 20, cap60.Y)!; Steps(s, 2); foreach (var k in sixty.Skip(1)) s.Give(new Order(OrderKind.Join, sixty[0], What: k)); s.Step();
        Assert.Null(s.JoinRefused([sixty[0], extra])); /* v0.1.3 (orders, #41): never refused; the full band takes nobody more */ s.Give(new Order(OrderKind.Join, sixty[0], What: extra)); s.Step(); Assert.Equal(-1, squads[extra].Band);

        // A tank's parts: a blow from behind reaches the engine.
        var tankAt = Flat(s, 30, lit, line, crates, yard, cap60); var tank = Vehicle(s, tankAt.X, tankAt.Y, "battle_tank"); b[tank].Hp = b[tank].Full = 4000; s.Step();
        var ground = F<Footing>(s, "_g").Walk(b[tank].X, b[tank].Z); var ahead = new Vector3(MathF.Sin(b[tank].Yaw), 0, MathF.Cos(b[tank].Yaw)); var parts = F<float[]>(s, "_parts"); var whole = parts.Sum();
        Call(s, "ArmourHit", tank, new Vector3(b[tank].X, ground + 1.1f, b[tank].Z) - ahead * 8, ahead, 400f, 20f, 4f, (byte)0, 0f, -1); Assert.True(parts.Sum() < whole, "the blow hurt no part");

        // A kill move: a Blade bug's blow on a man a metre in front of it.
        var men = squads[diggers.I]; var victim = Enumerable.Range(men.First, men.Count).First(i => b[i].Able && b[i].Role == Role.Rifleman); var killer = Put(s, 0, b[victim].X + 30, b[victim].Z);
        b[killer].X = b[victim].X; b[killer].Z = b[victim].Z - 1; b[killer].Yaw = b[killer].AimYaw = 0; b[victim].Hp = 1; b[victim].Downs = 2; b[victim].Yaw = MathF.PI;
        s.GetType().GetMethod("Struck", Any)!.CreateDelegate<StruckFn>(s)(new Fx { Kind = FxKind.Strike, A = killer, B = victim, P = 1000, Q = 3, At = 0.4f });
        var killMove = b[victim].Killer == killer + 1 || b[victim].Act == Act.Dead;

        // A Tunnel bug digs its pair of holes.
        var m = s.HiveMindNow; var houses = F<Household[]>(s, "_houses"); var mind = F<HiveMind>(s, "_hive");
        var nest = houses.First(x => x.Used > 0 && x.Able > 50 && mind.PlaceOf[x.I] >= 0 && Enumerable.Range(x.First, x.Used).Any(i => b[i].Role == Role.Bier && b[i].Able));
        var bier = Enumerable.Range(nest.First, nest.Used).First(i => b[i].Role == Role.Bier && b[i].Able); var edge = w.Setup.Half - 200;
        Assert.True((bool)Call(s, "DigTunnel", bier, b[bier].X, b[bier].Z, Math.Clamp(b[bier].X + (b[bier].X < 0 ? 400 : -400), -edge, edge), b[bier].Z, -1)!, "no tunnel was begun");
        var tunnel = Array.FindIndex(mind.Tunnels, t => t.State != 0);

        // A Psybug sent to the Hive with news.
        var sender = houses.FirstOrDefault(h => h.Used > 0 && h.Able > 0 && h.I != nest.I && Enumerable.Range(h.First, h.Used).Count(i => b[i].Role == Role.Beadle && b[i].Able) >= 2);
        var sent = false; if (sender is not null) { var runner = (int)Call(s, "Runner", sender, false)!; if (runner >= 0) sent = (bool)Call(s, "Dispatch", runner, sender.I, Messenger.News, -2 - sender.I, -1, w.Hive.X, w.Hive.Z, false)!; }
        Assert.True(sent, "no Psybug was sent");

        // A Warren for the cap squad's band to clear, and one of our buildings with rooms with woken small bugs at its walls.
        var wa = Flat(s, 40, lit, line, crates, yard, cap60, tankAt); var warren = Place(s, "warren_mid", wa.X, wa.Y, 0.3f); s.Give(new Order(OrderKind.Move, sixty[0], warren.X, warren.Z, What: 2));
        var hb = Flat(s, 30, lit, line, crates, yard, cap60, tankAt, wa); var block = Place(s, "gun_works", hb.X, hb.Y); var climbers = Put(s, 0, hb.X + 25, hb.Y, 6); var climbNest = houses[b[climbers].Group];
        Lap("set up");

        // Lasers: bugs put down by the diggers.
        var shots = s.Tally.Shots; Put(s, 0, men.X + 60, men.Z, 4);

        var minV = 0f; var boarded = false; var unloaded = false; var reversed = false; var crateDown = false; var fetched = false; var climbed = false; var bolts = 0; var unloadAsked = false; var revAsked = false; var setDownAsked = false;
        for (var t = 0; t < 20 * 150; t++)
        {
            s.Step(); climbNest.Awake = true; bolts = Math.Max(bolts, s.BoltsInFlight); climbed |= Enumerable.Range(climbNest.First, climbNest.Used).Any(i => b[i].Act == Act.Climb || b[i].Where == WhereIs.Room);
            var aboard = (int)Call(s, "Aboard", cx)!; boarded |= aboard >= Math.Min(seats, 11); // Reverse is told while the last men still climb in: it waits for them, then backs
            if (aboard > 0 && !revAsked) { revAsked = true; s.Give(new Order(OrderKind.Reverse, -1, b[cx].X, b[cx].Z - 30, Man: b[cx].Id)); }
            if (revAsked && !unloadAsked) { var d = F<BattleSim.DriveState[]>(s, "_drive")[cx - P<int>(s, "FirstTruck")]; reversed |= d.V < -0.3f; minV = MathF.Min(minV, d.V); if (reversed || t > 20 * 100) { unloadAsked = true; s.Give(new Order(OrderKind.Unload, -1, b[cx].X, b[cx].Z, Man: b[cx].Id)); } }
            if (unloadAsked && aboard == 0) unloaded = true;
            var lift = LiftOf(); if (lift >= 0 && F<CrateLift[]>(s, "_lifts")[lift].Stage == BattleSim.LiftCarrying) fetched = true;
            if (fetched && !setDownAsked) { setDownAsked = true; s.Give(new Order(OrderKind.Unload, carriers, crates.X - 50, crates.Y - 45)); }
            if (setDownAsked && LiftOf() < 0) crateDown = true;
            if (unloaded && crateDown && climbed && mind.Tunnels[tunnel].State == 3 && depotHasOre() && (warren.SecuredBy >= 0 || warren.Ruin) && s.Tally.Shots > shots) break;
        }
        bool depotHasOre() => oreDepot.Has[(int)dug] > 0;
        Lap($"war to tick {s.Tick}");
        var bk = F<object>(s, "_def"); var shines = F<bool[]>(bk, "Shines")[light.Slot];
        var rn = (RoomsNow)Call(s, "RoomsOf", warren)!;
        log.WriteLine($"boarded {boarded} reversed {reversed} (least speed {minV:F2}) unloaded {unloaded} fetched {fetched} crate down {crateDown} climbed {climbed} tunnel {mind.Tunnels[tunnel].State} ore {oreDepot.Has[(int)dug]} shots {s.Tally.Shots - shots} bolts {bolts} kill move {killMove} dug in {dugIn} shines {shines} rooms cleared {System.Numerics.BitOperations.PopCount(rn.Cleared)} secured {warren.SecuredBy}");
        Assert.True(boarded, "nobody boarded the CX-12"); Assert.True(reversed, "the CX-12 never backed"); Assert.True(unloaded, "the CX-12 never unloaded"); Assert.True(fetched && crateDown, "the crate was never carried and set down");
        Assert.True(climbed, "no small bug climbed our building"); Assert.Equal(3, mind.Tunnels[tunnel].State); Assert.True(depotHasOre(), "no labourer carried ore to the depot");
        Assert.True(s.Tally.Shots > shots, "no laser was fired"); Assert.True(killMove, "the blow started no kill move"); Assert.True(dugIn, $"Entrench dug nothing ({entrenchWhy})"); Assert.True(shines, "the spotlight doesn't shine at night");
        Assert.True(System.Numerics.BitOperations.PopCount(rn.Cleared) >= 1 || warren.SecuredBy >= 0 || warren.Ruin, "no room of the Warren was cleared");

        // Saved, loaded, stepped; then the Hive's heart killed ends the war.
        var folder = Path.Combine(Path.GetTempPath(), "dirtside-v012-crash-" + Environment.ProcessId); Directory.CreateDirectory(folder); var file = Path.Combine(folder, "v012.war");
        try
        {
            WarSave.Take(s, new SaveInfo("test", "own", new DateTime(2026, 12, 8), 1, "", "test")).Write(file); using var l = WarSave.Load(file); Steps(l, 200);
            var hive = F<Structure>(F<WarState>(l, "_w"), "Hive"); var hr = (RoomsNow)Call(l, "RoomsOf", hive)!; Assert.True(hr.Heart > 0, "the Hive has no heart");
            for (var n = 0; n < 200 && hr.Heart > 0; n++) Call(l, "HeartHurt", hive, hr, l.Data.Stacks.HeartCharge); Steps(l, 2); Assert.Equal(BattleEnd.Won, l.End);
        }
        finally { Directory.Delete(folder, true); }
        Lap("saved, loaded, heart");
    }

    /// <summary>Every map size is made, the Hive further off on bigger ones (Small's feel the yardstick).</summary>
    [Fact]
    public void EveryMapSizeIsMadeAndTheHiveIsFurtherOnBiggerOnes()
    {
        var d = BattleNumbers.Own(0, 0).Make(new Dictionary<string, float>()); var last = 0f;
        foreach (var z in d.Planet.Sizes) { var m = PlanetMap.Make(1, new WarSetup(z.Across / 2, 0), d); Assert.True(m.Apart > last, $"{z.Name}: the Hive {m.Apart:F0} m off, no further than the size before"); last = m.Apart; }
    }
}
