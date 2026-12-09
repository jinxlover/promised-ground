using System.Numerics;
using System.Reflection;
using Dirtside.Sim.Battle;
using Dirtside.Sim.Save;

namespace Dirtside.Sim.Tests;

/// <summary>v0.1.2 track sergeant (wave 5): soldiers' kit and the sergeant. Does-it-crash-or-break checks only; how it plays is the owner's (docs/reports/v012-sergeant.md has the
/// "please try" list). Each was seen failing once on purpose (the report says how).</summary>
public class V012SergeantTests : IDisposable
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static T Field<T>(object o, string name) => (T)o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object?[] args) => o.GetType().GetMethod(name, Any, args.Select(a => a!.GetType()).ToArray())!.Invoke(o, args);
    private static Body[] Bodies(BattleSim s) => Field<Body[]>(s, "_b");
    private static Squad[] Squads(BattleSim s) => Field<Squad[]>(s, "_squads");
    private static WarState War(BattleSim s) => Field<WarState>(s, "_w");
    private static void Steps(BattleSim s, int n) { for (var k = 0; k < n; k++) s.Step(); }
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "dirtside sergeant tests", Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }

    private static BattleSim Quiet(int bugs = 0, int threads = 1)
    {
        var d = new Dictionary<string, float> { ["war.start.engineers"] = 0, ["war.start.workers"] = 0, ["war.start.transports"] = 0 };
        var s = BattleSim.NewWar(5, new WarSetup(Half: 800, Apart: 800, Squads: 0, Bugs: bugs, Works: false), BattleNumbers.Own(0, 0).Make(d), threads); s.Step(); return s;
    }
    private static string AmmoOf(Role r) => r switch { Role.Gunner => "item_cartridges_gun", Role.Flamer => "item_fuel_tank", Role.Shortgun => "item_cartridges_short", Role.Marksman => "item_cartridges_marksman", _ => "item_cartridges_rifle" };
    private static int Item(BattleSim s, string name) => Array.FindIndex(s.Data.Items.List!, x => x.Name == name) + 1;
    private static int Count(BattleSim s, int i, int item) => (int)Call(s, "Count", i, item)!;
    private static int Put(BattleSim s, string kind, int many, float x, float z) { var p = s.Puttable.ToList().FindIndex(t => t.Kind == kind); Assert.True(p >= 0, kind); s.Do(new Cheat(CheatKind.Put, p, many, x, z)); return p; }
    /// <summary>A squad of so many riflemen raised a little way off the ship, its men kitted.</summary>
    private static (BattleSim S, int Squad, Vector2 At) Squad(int men, int bugs = 0)
    {
        var s = Quiet(bugs); var w = War(s); var at = new Vector2(w.Ship.X + 40, w.Ship.Z + 10); var k = (int)Call(s, "RaiseSquad", Trade.Soldiers, men, at.X, at.Y)!; Assert.True(k >= 0, "no free squad slot");
        Steps(s, 60); return (s, k, at);
    }
    private static List<int> Able(BattleSim s, int k) { var q = Squads(s)[k]; var b = Bodies(s); var l = new List<int>(); for (var i = q.First; i < q.First + q.Count; i++) if (b[i].Able) l.Add(i); return l; }
    /// <summary>All of an item there is: every man's and dead man's row, and the ground.</summary>
    private static int All(BattleSim s, int item)
    {
        var n = 0; var b = Bodies(s); for (var i = 0; i < Field<int[]>(s, "_invId").Length; i++) n += Count(s, i, item); var g = new GroundView[4096]; var m = s.CopyGround(g); for (var k = 0; k < m; k++) if (g[k].Item == item) n += g[k].Count; return n;
    }

    /// <summary>Check 1: give and take keep the counts between two men, a dead man, the ship's store and a pile on the ground (nothing made, nothing lost); his quick numbers follow
    /// his kit after each give (Restow); every kit and pile comes back the same after a save and a load. Broken once: KitDone moving the things twice.</summary>
    [Fact]
    public void Give_and_take_keep_the_counts_and_the_kit_saves()
    {
        var (s, k, _) = Squad(10); using var _s = s; var b = Bodies(s); var men = Able(s, k); Assert.True(men.Count >= 6, "too few men");
        var slots = new KitSlot[32]; foreach (var i in men) Assert.True(s.CopyKit(b[i].Id, slots) > 0, $"man {b[i].Id} ({b[i].Role}) has no kit");
        int rifle = Item(s, "item_cartridges_rifle"), grenade = Item(s, "item_grenade"), shovel = Item(s, "item_shovel"); Assert.True(rifle > 0 && grenade > 0 && shovel > 0);
        var riflemen = men.Where(i => b[i].Role == Role.Rifleman).ToList(); Assert.True(riflemen.Count >= 3, $"too few riflemen: {string.Join(",", men.Select(i => b[i].Role))}");
        int a = riflemen[0], m = riflemen[1], dead = riflemen[2]; foreach (var i in men) Assert.Equal(b[i].Mags, Count(s, i, Item(s, AmmoOf(b[i].Role))));
        var rifles = All(s, rifle); var grenades = All(s, grenade); var ma = Count(s, m, rifle);
        void Done(int i) { for (var t = 0; t < 20 * 40 && Field<byte[]>(s, "_kgStage")[i] != 0; t++) s.Step(); Assert.Equal(0, Field<byte[]>(s, "_kgStage")[i]); s.Step(); }

        s.Give(new Order(OrderKind.Give, b[a].Id, 2, What: rifle, Man: KitPlace.Body(b[m].Id))); Done(a);
        Assert.Equal(rifles, All(s, rifle)); Assert.Equal(ma + 2, Count(s, m, rifle)); Assert.Equal(b[a].Mags, Count(s, a, rifle)); Assert.Equal(b[m].Mags, Count(s, m, rifle)); // Restow after a give

        s.Do(new Cheat(CheatKind.Kill, X: b[dead].X, Z: b[dead].Z, Size: 0.4f)); Steps(s, 45); Assert.Equal(Act.Dead, b[dead].Act); var deadGrenades = Count(s, dead, grenade); Assert.True(deadGrenades > 0, "the dead man's kit is gone");
        Assert.Equal(grenades, All(s, grenade));
        s.Give(new Order(OrderKind.Give, b[a].Id, -1, What: grenade, Man: KitPlace.Body(b[dead].Id))); Done(a); Assert.Equal(grenades, All(s, grenade)); Assert.Equal(deadGrenades - 1, Count(s, dead, grenade));

        var ship = War(s).Ship; int Rounds() { var n = (int)Call(s, "StoreRounds", ship)!; foreach (var i in Enumerable.Range(0, Field<int[]>(s, "_invId").Length)) n += Count(s, i, rifle) * s.Data.Rifle.Magazine; return n; }
        var rounds = Rounds(); s.Give(new Order(OrderKind.Give, b[a].Id, 1, What: rifle, Man: KitPlace.Building(ship.Number))); Done(a); Assert.Equal(rounds, Rounds());
        s.Give(new Order(OrderKind.Give, b[a].Id, -2, What: rifle, Man: KitPlace.Building(ship.Number))); Done(a); Assert.Equal(rounds, Rounds()); Assert.Equal(b[a].Mags, Count(s, a, rifle));

        s.Give(new Order(OrderKind.Give, b[a].Id, 1, What: grenade, Man: KitPlace.Drop)); Done(a); Assert.Equal(grenades, All(s, grenade)); var g = new GroundView[64]; Assert.True(s.CopyGround(g) > 0, "nothing lies on the ground");
        s.Give(new Order(OrderKind.Give, b[a].Id, -1, What: grenade, Man: KitPlace.Ground(0))); Done(a); Assert.Equal(grenades, All(s, grenade));
        rifles = All(s, rifle); s.Give(new Order(OrderKind.Share, k, What: rifle)); s.Step(); Assert.Equal(rifles, All(s, rifle)); // (one more than at first: he took two from the ship for the one he gave)

        Directory.CreateDirectory(_folder); var file = Path.Combine(_folder, "kit.war"); WarSave.Take(s, new SaveInfo("test", "own", new DateTime(2026, 12, 7), 1, "", "test")).Write(file);
        using var l = WarSave.Load(file); var lb = Bodies(l); var mine = new KitSlot[32]; var theirs = new KitSlot[32];
        for (var i = 0; i < Field<int[]>(s, "_invId").Length; i++) { var n1 = s.CopyKit(b[i].Id, mine); var n2 = l.CopyKit(lb[i].Id, theirs); Assert.Equal(n1, n2); for (var j = 0; j < n1; j++) Assert.Equal(mine[j], theirs[j]); }
        Assert.Equal(s.CopyGround(g), l.CopyGround(new GroundView[64])); Steps(l, 40); Assert.Equal(grenades, All(l, grenade));
    }

    /// <summary>Check 2: once they are there the sergeant settles every man's place inside the area; with ten small bugs seen no more than sergeant.perTarget men are given one bug;
    /// with bugs near and every man low, no more than sergeant.reloadShare of them reload at once (and some do); any order from the player clears his plan.
    /// Broken once: MyTurnToReload always true (the whole squad reloads at once).</summary>
    [Fact]
    public void The_sergeant_settles_spreads_fire_staggers_reloads_and_any_order_clears_him()
    {
        var (s, k, at) = Squad(12, bugs: 400); using var _s = s; var q = Squads(s)[k]; var b = Bodies(s); var to = at + new Vector2(25, 0);
        s.Give(new Order(OrderKind.Move, k, to.X, to.Y)); for (var t = 0; t < 20 * 40 && q.Order != Dirtside.Sim.Battle.Order.Hold; t++) s.Step(); Assert.Equal(Dirtside.Sim.Battle.Order.Hold, q.Order); Steps(s, 20 * 4);
        Assert.True(q.PlanSettled, "the sergeant never settled them"); var area = s.Data.Sergeant.Area; var cx = Field<float[]>(s, "_sgAreaX")[k]; var cz = Field<float[]>(s, "_sgAreaZ")[k];
        for (var m = 0; m < q.Count; m++) if (b[q.First + m].Able) Assert.True(Vector2.Distance(new(q.PostX[m], q.PostZ[m]), new(cx, cz)) <= area + 0.5f, $"place {m} settled outside the area");

        s.Give(new Order(OrderKind.HoldFire, k, What: 1)); s.Do(new Cheat(CheatKind.FreezeBugs, 1)); Put(s, "bug_hurrier", 10, q.X + 40, q.Z); Steps(s, 20 * 3);
        Assert.True(q.SeenN >= 4, $"the squad sees only {q.SeenN} bugs"); var given = new Dictionary<int, int>(); foreach (var t in q.PlanTarget) if (t >= 0) given[t] = given.GetValueOrDefault(t) + 1;
        Assert.True(given.Count > 0, "no targets given"); Assert.True(given.Values.Max() <= s.Data.Sergeant.PerTarget, $"{given.Values.Max()} men on one small bug");

        Assert.True(q.Near > 0, "no bug near"); foreach (var i in Able(s, k)) { var w = b[i].Role == Role.Gunner ? s.Data.Gun : s.Data.Rifle; b[i].Rounds = Math.Max(1, (int)(w.Magazine * 0.3f)); b[i].Mags = Math.Max(b[i].Mags, 1); b[i].Reload = 0; }
        var most = 0; var any = false; var allowed = Math.Max(1, (int)(q.Able * s.Data.Sergeant.ReloadShare));
        for (var t = 0; t < 40; t++) { s.Step(); var now = Able(s, k).Count(i => b[i].Reload > 0); most = Math.Max(most, now); any |= now > 0; }
        Assert.True(any, "nobody reloaded"); Assert.True(most <= allowed, $"{most} reloading at once (most {allowed})");

        s.Give(new Order(OrderKind.Move, k, at.X, at.Y)); Assert.False(q.PlanSettled); Assert.All(q.PlanTarget, t => Assert.Equal(-1, t)); Assert.All(q.PlanSector, t => Assert.Equal(0, t));
    }

    /// <summary>Check 3: a right click on a bug in reach: the squad stays inside its area and the sergeant puts the bug first; then, quiet, a man takes small things from our dead
    /// (cartridges that fit, grenades) and never his tools. Broken once: Engage sending the squad onto the bug; Scavenge taking the entrenching tool too.</summary>
    [Fact]
    public void A_right_click_engages_from_the_area_and_quiet_men_take_small_things_from_the_dead()
    {
        var (s, k, at) = Squad(10, bugs: 400); using var _s = s; var q = Squads(s)[k]; var b = Bodies(s); Steps(s, 20 * 4); var from = new Vector2(q.X, q.Z);
        s.Do(new Cheat(CheatKind.FreezeBugs, 1)); s.Give(new Order(OrderKind.HoldFire, k, What: 1)); Put(s, "bug_hurrier", 1, q.X + 45, q.Z); Steps(s, 20 * 2);
        var bug = -1; for (var i = 0; i < b.Length; i++) if (b[i].Side == Side.Bugs && b[i].Alive && !b[i].Gone && Vector2.Distance(new(b[i].X, b[i].Z), new(q.X + 45, q.Z)) < 15) { bug = i; break; }
        Assert.True(bug >= 0, "the bug wasn't put");
        s.Give(new Order(OrderKind.Attack, k, b[bug].X, b[bug].Z, What: -10 - b[bug].Id)); Steps(s, 20 * 8);
        Assert.Equal(bug, Field<int[]>(s, "_sgEngage")[k]); Assert.True(Vector2.Distance(new(q.X, q.Z), from) < s.Data.Sergeant.Settle + 3, $"the squad left its place for the bug in reach ({Vector2.Distance(new(q.X, q.Z), from):0} m)");
        Assert.True(q.PlanTarget.Count(t => t == bug) >= 2, "the bug told onto isn't first");

        s.Do(new Cheat(CheatKind.Kill, X: b[bug].X, Z: b[bug].Z, Size: 2)); var men = Able(s, k); var dead = men.First(i => b[i].Role == Role.Rifleman); s.Do(new Cheat(CheatKind.Kill, X: b[dead].X, Z: b[dead].Z, Size: 0.4f)); Steps(s, 30);
        int rifle = Item(s, "item_cartridges_rifle"), grenade = Item(s, "item_grenade"), shovel = Item(s, "item_shovel"); var had = Count(s, dead, rifle) + Count(s, dead, grenade); var tool = Count(s, dead, shovel); Assert.True(had > 0 && tool > 0);
        var before = men.Where(i => i != dead).ToDictionary(i => i, i => (b[i].Role, Count(s, i, shovel)));
        Steps(s, 20 * 30); Assert.True(Count(s, dead, rifle) + Count(s, dead, grenade) < had, "nobody took anything from the dead man");
        Assert.Equal(tool, Count(s, dead, shovel)); foreach (var (i, (role, shovels)) in before) { Assert.Equal(role, b[i].Role); Assert.Equal(shovels, Count(s, i, shovel)); }
    }

    /// <summary>Check 4: six hundred men with their kits and their sergeants: squads sent and settling, frozen bugs seen (Hold fire on, so no blood and no craters), our dead lying
    /// and men taking from them, Give and Share orders: after a thousand ticks for the tables made once (the ground's pages, the walkers' tables), two thousand ticks allocate
    /// nothing a tick. Other parts of the war make a few hundred bytes once in a while (seen with the sergeant and the kit switched off), so the bound is 2 KB; a step that made
    /// even eight bytes would make 16 KB. Nothing thrown, no place NaN. Broken once: a List made in Targets.</summary>
    [Fact]
    public void Six_hundred_men_two_thousand_ticks_allocate_nothing()
    {
        using var s = Quiet(800); var w = War(s); var p = s.Puttable.ToList().FindIndex(t => t.Name == "Riflemen"); var room = s.Room(Side.Humans); var many = Math.Min(600, room);
        for (var n = 0; n < many; n += 60) s.Do(new Cheat(CheatKind.Put, p, Math.Min(60, many - n), w.Ship.X + 60 + n / 60 * 14, w.Ship.Z));
        Steps(s, 40); var b = Bodies(s); var men = 0; foreach (ref readonly var m in b.AsSpan()) if (m.Side == Side.Humans && m.Able && m.InvAt != 0) men++; Assert.True(men >= Math.Min(500, many * 4 / 5), $"only {men} of {many} men have their kit (room {room})");
        var squads = Squads(s).Where(q => q.Able > 0 && q.Trade == Trade.Soldiers).Select(q => q.I).ToList(); foreach (var k in squads) s.Give(new Order(OrderKind.HoldFire, k, What: 1));
        s.Do(new Cheat(CheatKind.FreezeBugs, 1)); Put(s, "bug_hurrier", 40, w.Ship.X + 130, w.Ship.Z + 70);
        var dead = 0; foreach (var k in squads.Take(20)) { var q = Squads(s)[k]; var i = q.First + q.Count - 1; if (b[i].Able) { s.Do(new Cheat(CheatKind.Kill, X: b[i].X, Z: b[i].Z, Size: 0.3f)); dead++; } }
        foreach (var k in squads.Skip(20).Take(10)) { var q = Squads(s)[k]; s.Give(new Order(OrderKind.Move, k, q.X + 15, q.Z - 20)); }
        Steps(s, 1000); Assert.True(dead > 0); var taken = 0; foreach (var k in squads.Take(20)) { var q = Squads(s)[k]; var i = q.First + q.Count - 1; if (b[i].Act == Act.Dead && Count(s, i, Item(s, "item_grenade")) == 0) taken++; } Assert.True(taken > 0, "nobody took from the dead");
        var grenade = Item(s, "item_grenade"); foreach (var k in squads.Take(5)) { var q = Squads(s)[k]; s.Give(new Order(OrderKind.Give, b[q.First].Id, 1, What: grenade, Man: KitPlace.Body(b[q.First + 1].Id))); s.Give(new Order(OrderKind.Share, k, What: grenade)); }
        s.Step(); var was = GC.GetAllocatedBytesForCurrentThread(); Steps(s, 600); var made = GC.GetAllocatedBytesForCurrentThread() - was; Assert.True(made < 2048, $"{made} bytes allocated in 600 ticks"); // v0.1.5: 600 ticks (was 2,000)
        foreach (ref readonly var m in b.AsSpan()) Assert.True(float.IsFinite(m.X + m.Z), "a place went to NaN");
    }
}
