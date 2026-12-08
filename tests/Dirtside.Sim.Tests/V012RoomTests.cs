using System.Numerics;
using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;
using Dirtside.Sim.Save;

namespace Dirtside.Sim.Tests;

/// <summary>v0.1.2 rooms W4 (B17 7.3, trimmed by the brief): does-it-crash-or-break checks only, each seconds long. Every rooms file makes a plan whose next hop agrees with a search;
/// the landing places Warrens under the cap, apart, with residents asleep inside and no colony shut in; a squad clears a middle Warren of sleeping Blade bugs (never two in one slot),
/// saves and loads mid-clear the same, takes other orders while clearing and is put out by a fall; a small bug climbs to a held window and comes in; a breach opens a room; the heart's
/// death ends the war; stepping men in rooms allocates nothing. Nothing here is about balance. Each was seen failing once on purpose.</summary>
public class V012RoomTests : IDisposable
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static BattleData With(params (string, float)[] changed) => BattleNumbers.Own(0, 0).Make(changed.ToDictionary(c => c.Item1, c => c.Item2));
    private static object Field(object o, string name) => o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object?[] args) => o.GetType().GetMethod(name, Any)!.Invoke(o, args);
    private static Body[] Bodies(BattleSim s) => (Body[])Field(s, "_b");
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "dirtside room tests", Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }

    /// <summary>A quiet war with one squad, and a building of that kind finished 40 m in front of it.</summary>
    private static (BattleSim S, Squad Q, Structure B) War(string kind, int threads = 0, params (string, float)[] more)
    {
        var s = BattleSim.NewWar(5, new WarSetup(Half: 900, Apart: 900, Squads: 1, Bugs: 0, Works: false), With([("war.start.engineers", 0), .. more]), threads); for (var t = 0; t < 30; t++) s.Step();
        var q = ((Squad[])Field(s, "_squads")).First(x => x.Able > 3 && x.Trade == Trade.Soldiers); var k = Enumerable.Range(0, s.BuildingKinds.Count).First(i => s.BuildingKinds[i].Name == kind);
        var b = (Structure)Call(s, "Place", k, q.X + 40, q.Z, 0.3f, 1f)!; s.Step(); return (s, q, b);
    }

    private static RoomsNow Rooms(BattleSim s, Structure b) => (RoomsNow)Call(s, "RoomsOf", b)!;

    /// <summary>Sleeping Blade bugs put into the building's rest rooms (residents, not stirred).</summary>
    private static int[] Sleepers(BattleSim s, Structure w, int n)
    {
        var kind = Enumerable.Range(0, s.Puttable.Count).First(k => s.Puttable[k].Side == Side.Bugs && s.Puttable[k].Kind == "bug_hurrier"); var before = Bodies(s).Select(x => x.Alive && !x.Gone).ToArray();
        s.Do(new Cheat(CheatKind.Put, kind, n, w.X + 60, w.Z + 60)); s.Step(); var b = Bodies(s); var rn = Rooms(s, w); var p = rn.Plan ?? RoomPlan.Of(rn.File)!;
        var got = new List<int>(); for (var i = 0; i < b.Length && got.Count < n; i++) { if (b[i].Side != Side.Bugs || !b[i].Alive || b[i].Gone || i < before.Length && before[i]) continue; var g = Enumerable.Range(0, p.Slots).First(x => rn.Occ[x] < 0 && p.SpotKind[x] != RoomPlan.Egg && p.FloorOf[p.SpotRoom[x]] == 0); Assert.True((bool)Call(s, "PutInRoom", i, w, rn, g)!); got.Add(i); }
        return [.. got];
    }

    /// <summary>Never two bodies in one slot, every body inside is in the list and in its own slot, nobody inside a building that fell.</summary>
    private static void Whole(BattleSim s, Structure w, RoomsNow rn)
    {
        var b = Bodies(s); var seen = new HashSet<int>();
        for (var g = 0; g < rn.Occ.Length; g++) { var i = rn.Occ[g]; if (i < 0) continue; Assert.True(seen.Add(i), $"body {i} holds two slots"); Assert.Equal(g, b[i].Port); }
        for (var i = 0; i < b.Length; i++) { if (b[i].Where != WhereIs.Room || b[i].Within != w.Number || !b[i].Alive || b[i].Gone) continue; Assert.False(w.Ruin, $"body {i} is inside a ruin"); Assert.True(b[i].Port >= 0 && b[i].Port < rn.Occ.Length && rn.Occ[b[i].Port] == i, $"body {i} is inside without its slot"); }
    }

    /// <summary>Check 1: every rooms file makes a plan; slots in every room; the next hop always brings a room one link nearer, as a plain search counts them. Break: a door taken out.</summary>
    [Fact]
    public void Every_rooms_file_makes_a_plan_whose_next_hop_agrees_with_a_search()
    {
        Assert.NotEmpty(RoomFile.Names); var bad = new List<string>();
        foreach (var name in RoomFile.Names)
        {
            var p = RoomPlan.Of(name); if (p is null) { bad.Add($"{name}: no plan"); continue; } var n = p.N; var far = new int[n, n];
            for (var a = 0; a < n; a++) { for (var c = 0; c < n; c++) far[a, c] = -1; far[a, a] = 0; var q = new Queue<int>(); q.Enqueue(a); while (q.Count > 0) { var r = q.Dequeue(); for (var c = 0; c < n; c++) if (far[a, c] < 0 && p.Link[r * 32 + c] >= 0) { far[a, c] = far[a, r] + 1; q.Enqueue(c); } } }
            for (var a = 0; a < n; a++) { if (p.First[a + 1] <= p.First[a]) bad.Add($"{name}: room {a} has no slot"); for (var c = 0; c < n; c++) { if (a == c) continue; var h = p.Next[a * 32 + c]; if (far[a, c] < 0 ? h != 255 : h == 255 || far[h, c] != far[a, c] - 1) bad.Add($"{name}: {a} to {c} by {h}"); } }
            foreach (var w in p.WinSlot) if (w < 0 || w >= p.Slots) bad.Add($"{name}: a window with no slot");
            if (p.Outer.Length == 0) bad.Add($"{name}: no way in");
        }
        Assert.True(bad.Count == 0, string.Join("\n", bad.Take(20)));
    }

    /// <summary>Check 2: the landing places Warrens (living and fallen) under stacks.most, stacks.apart from each other, fallen ones standing (not Ruin), residents asleep inside, and every
    /// colony's burrow can still walk 300 m out past them. Break: apart 0 and a tiny ring (a wall of Warrens round the burrow).</summary>
    [Fact]
    public void The_landing_places_warrens_under_the_cap_and_shuts_no_colony_in()
    {
        using var s = BattleSim.NewWar(9, new WarSetup(Half: 1500, Apart: 1200, Squads: 1, Bugs: 600) { Colonies = 3 }, With(("stacks.stacks.fromShip", 300), ("stacks.stacks.most", 40)));
        var w = Field(s, "_w"); var all = (List<Structure>)Field(w, "Buildings"); var d = (BattleData)Field(s, "_d"); var warrens = all.Where(x => d.Buildings[x.Kind].Name.StartsWith("warren_")).ToList();
        Assert.NotEmpty(warrens); Assert.True(warrens.Count <= 40, $"{warrens.Count} Warrens, most 40"); Assert.All(warrens, x => Assert.False(x.Ruin));
        for (var a = 0; a < warrens.Count; a++) for (var c = a + 1; c < warrens.Count; c++) Assert.True(Vector2.Distance(new(warrens[a].X, warrens[a].Z), new(warrens[c].X, warrens[c].Z)) >= d.Stacks.Apart - 0.01f, "two Warrens too close");
        var b = Bodies(s); var numbers = warrens.Select(x => x.Number).ToHashSet(); var inside = Enumerable.Range(0, b.Length).Count(i => b[i].Side == Side.Bugs && b[i].Where == WhereIs.Room && b[i].Alive && numbers.Contains(b[i].Within)); Assert.True(inside > 0, "nobody lives in the Warrens");
        var g = Field(s, "_g"); var owner = g.GetType().GetMethod("OwnerAt")!; var burrows = (Burrow[])Field(s, "_burrows");
        foreach (var bu in burrows.Skip(Math.Max(0, burrows.Length - 3)))
        {
            // a walk on a 2 m grid from the mouth, blocked only by Warrens, gets 300 m out
            const int R = 150; var seen = new bool[2 * R + 1, 2 * R + 1]; var q = new Queue<(int, int)>(); q.Enqueue((R, R)); seen[R, R] = true; var out_ = false;
            while (q.Count > 0 && !out_)
            {
                var (x, z) = q.Dequeue(); foreach (var (dx, dz) in ((int, int)[])[(1, 0), (-1, 0), (0, 1), (0, -1)])
                {
                    int nx = x + dx, nz = z + dz; if (nx is < 0 or > 2 * R || nz is < 0 or > 2 * R || seen[nx, nz]) continue; if ((nx - R) * (nx - R) + (nz - R) * (nz - R) >= (R - 1) * (R - 1)) { out_ = true; break; }
                    float wx = bu.MouthX + (nx - R) * 2, wz = bu.MouthZ + (nz - R) * 2; var o = (int)owner.Invoke(g, [wx, wz])!; if (o > 0 && o <= all.Count && d.Buildings[all[o - 1].Kind].Name.StartsWith("warren_")) continue; seen[nx, nz] = true; q.Enqueue((nx, nz));
                }
            }
            Assert.True(out_, $"the burrow at {bu.MouthX:0}, {bu.MouthZ:0} is shut in by Warrens");
        }
    }

    /// <summary>Check 3: a squad told into a middle Warren with two sleeping Blade bugs goes in and clears rooms (never two in one slot, nobody in a wall's slot twice), and a war saved mid-clear
    /// loads with the same rooms cleared and the same men in the same rooms. Break: two men given one slot.</summary>
    [Fact]
    public void A_squad_clears_a_warren_and_a_save_mid_clear_loads_the_same()
    {
        var (s, q, w) = War("warren_mid"); using var _ = s; var rn = Rooms(s, w); Sleepers(s, w, 2); var b = Bodies(s);
        s.Give(new Order(OrderKind.Move, q.I, w.X, w.Z, What: 2)); var went = false; var saved = false;
        for (var t = 0; t < 20 * 150; t++)
        {
            s.Step(); Whole(s, w, rn); went |= Enumerable.Range(q.First, q.Count).Any(i => b[i].Where == WhereIs.Room);
            if (!saved && BitOps(rn.Cleared) >= 1 && rn.Ours > 0)
            {
                saved = true; Directory.CreateDirectory(_folder); var file = Path.Combine(_folder, "clear.war"); WarSave.Take(s, new SaveInfo("test", "own", new DateTime(2026, 12, 7), 1, "", "test")).Write(file);
                using var l = WarSave.Load(file, 2); var lw = ((List<Structure>)Field(Field(l, "_w"), "Buildings"))[w.Slot]; var lr = (RoomsNow)((RoomsNow?[])Field(l, "_rooms"))[w.Slot]!; var lb = Bodies(l);
                Assert.Equal(rn.Cleared, lr.Cleared); Assert.Equal(rn.InN, lr.InN); for (var i = q.First; i < q.First + q.Count; i++) { Assert.Equal(b[i].Where, lb[i].Where); Assert.Equal(b[i].Room, lb[i].Room); Assert.Equal(b[i].Port, lb[i].Port); }
                for (var u = 0; u < 40; u++) { l.Step(); Whole(l, lw, lr); }
            }
            if (w.SecuredBy >= 0) break;
        }
        Assert.True(went, "nobody went in"); Assert.True(BitOps(rn.Cleared) >= 1, "no room was cleared"); Assert.True(saved, "never saved mid-clear");
    }

    private static int BitOps(uint x) => System.Numerics.BitOperations.PopCount(x);

    /// <summary>Check 4: while clearing, a split and direct control are refused without a crash; Move takes them all out; told in again, the building's fall puts everyone (men and bugs)
    /// out and nobody is left inside a ruin. Break: the fall leaves bodies inside.</summary>
    [Fact]
    public void Orders_while_clearing_and_a_fall_leave_nobody_inside()
    {
        var (s, q, w) = War("warren_low"); using var _ = s; var rn = Rooms(s, w); var bugs = Sleepers(s, w, 3); var b = Bodies(s);
        s.Give(new Order(OrderKind.Move, q.I, w.X, w.Z, What: 2)); var man = -1; for (var t = 0; t < 20 * 60 && man < 0; t++) { s.Step(); man = Enumerable.Range(q.First, q.Count).FirstOrDefault(i => b[i].Where == WhereIs.Room, -1); }
        Assert.True(man >= 0, "nobody went in"); Assert.NotNull(Call(s, "CantDetach", man)); s.Steer(new Steer(b[man].Id, Vector2.Zero, 0, 0, default, 0, 0, 0)); s.Step(); s.Steer(new Steer(-1, Vector2.Zero, 0, 0, default, 0, 0, 0));
        s.Give(new Order(OrderKind.Move, q.I, q.X - 80, q.Z)); for (var t = 0; t < 20 * 20 && Enumerable.Range(q.First, q.Count).Any(i => b[i].Where == WhereIs.Room); t++) { s.Step(); Whole(s, w, rn); }
        Assert.DoesNotContain(Enumerable.Range(q.First, q.Count), i => b[i].Where == WhereIs.Room && b[i].Alive); Assert.Equal(-1, q.Enter);
        s.Give(new Order(OrderKind.Move, q.I, w.X, w.Z, What: 2)); for (var t = 0; t < 20 * 60 && !Enumerable.Range(q.First, q.Count).Any(i => b[i].Where == WhereIs.Room); t++) s.Step();
        Call(s, "Wreck", w, false); s.Step(); s.Step();
        for (var i = 0; i < b.Length; i++) Assert.False(b[i].Where == WhereIs.Room && b[i].Within == w.Number, $"body {i} left inside the fallen Warren"); Assert.Equal(-1, q.Enter); foreach (var i in bugs) Assert.True(b[i].Where != WhereIs.Room);
    }

    /// <summary>Check 5: one of our Blocks held at its windows; a small woken bug beside it climbs (Act.Climb, the higher the longer) and comes in at a window, and the room is no longer
    /// cleared; an explosive blow at a Warren's wall breaches a ground-floor room. Break: the climber never let in.</summary>
    [Fact]
    public void A_small_bug_climbs_into_a_held_window_and_a_breach_opens_a_room()
    {
        var (s, q, w) = War("block"); using var _ = s; var rn = Rooms(s, w); var b = Bodies(s);
        s.Give(new Order(OrderKind.Move, q.I, w.X, w.Z, What: 2)); for (var t = 0; t < 20 * 60 && rn.Ours < 3; t++) s.Step(); Assert.True(rn.Ours >= 3, "they didn't go in");
        var kind = Enumerable.Range(0, s.Puttable.Count).First(k => s.Puttable[k].Side == Side.Bugs && s.Puttable[k].Kind == "bug_hurrier"); s.Do(new Cheat(CheatKind.Put, kind, 1, w.X + 12, w.Z + 12)); s.Step();
        var bug = Enumerable.Range(0, b.Length).First(i => b[i].Side == Side.Bugs && b[i].Alive && !b[i].Gone && b[i].Where == 0); var houses = (Household[])Field(s, "_houses"); houses[b[bug].Group].Awake = true; b[bug].Hp = b[bug].Full = 1e9f;
        q.HoldFire = true; var climbed = false; var came = false;
        for (var t = 0; t < 20 * 40 && !came; t++) { s.Step(); Whole(s, w, rn); climbed |= b[bug].Act == Act.Climb; came = b[bug].Where == WhereIs.Room && b[bug].Within == w.Number; }
        Assert.True(climbed, "it never climbed"); Assert.True(came, "it never came in"); s.Step(); Assert.True(rn.BugsIn != 0 || b[bug].Act == Act.Dead, "the room it came into still counts as clear");
        // a breach in a Warren
        var k2 = Enumerable.Range(0, s.BuildingKinds.Count).First(i => s.BuildingKinds[i].Name == "warren_mid"); var wr = (Structure)Call(s, "Place", k2, q.X - 60, q.Z + 60, 0f, 1f)!; var r2 = Rooms(s, wr);
        var d = (BattleData)Field(s, "_d"); var me = Enumerable.Range(q.First, q.Count).First(i => b[i].Alive); Call(s, "HurtWall", wr.Slot, d.Stacks.BreachHit * 2, wr.X + 9.5f, wr.Z, 9f, me, 0f);
        Assert.NotEqual(0u, r2.Breach); Whole(s, wr, r2);
    }

    /// <summary>Check 6: the Hive's heart: hurt by charges to nought, the Hive falls and the war is won. Break: the heart's death not ending it.</summary>
    [Fact]
    public void The_hearts_death_ends_the_war()
    {
        using var s = BattleSim.NewWar(5, new WarSetup(Half: 900, Apart: 900, Squads: 1, Bugs: 0, Works: false), With(("war.start.engineers", 0))); s.Step();
        var w = Field(s, "_w"); var hive = (Structure)Field(w, "Hive"); var rn = Rooms(s, hive); Assert.True(rn.Heart > 0, "the Hive has no heart"); var d = (BattleData)Field(s, "_d");
        var guards = Bodies(s).Count(x => x.Where == WhereIs.Room && x.Within == hive.Number && x.Side == Side.Bugs && x.Alive); Assert.True(guards > 0, "no guards inside the Hive");
        for (var n = 0; n < 100 && rn.Heart > 0; n++) Call(s, "HeartHurt", hive, rn, d.Stacks.HeartCharge);
        s.Step(); Assert.True(hive.Ruin, "the Hive stands"); Assert.Equal(BattleEnd.Won, s.End);
    }

    /// <summary>Check 7: men clearing a Warren with bugs in it, on one thread: 200 ticks allocate nothing. Break: an allocation in RoomMan.</summary>
    [Fact]
    public void Stepping_men_in_rooms_allocates_nothing()
    {
        var (s, q, w) = War("warren_low", 1); using var _ = s; var rn = Rooms(s, w); Sleepers(s, w, 3); var b = Bodies(s);
        s.Give(new Order(OrderKind.Move, q.I, w.X, w.Z, What: 2)); for (var t = 0; t < 20 * 60 && rn.Ours < 2; t++) s.Step(); Assert.True(rn.Ours >= 1, "nobody went in");
        for (var t = 0; t < 40; t++) s.Step(); var before = GC.GetAllocatedBytesForCurrentThread(); for (var t = 0; t < 200; t++) s.Step(); var used = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(used < 4096, $"{used} bytes in 200 ticks");
    }

    /// <summary>Check 9 (review): fire asked on a room of ours (a Flame bug's) burns the men in it; a Flame bug put in a room beside them fights there for a while without breaking the
    /// rooms. Break: RoomBurn hurting nobody.</summary>
    [Fact]
    public void Fire_in_a_room_burns_the_men_in_it()
    {
        var (s, q, w) = War("block"); using var _ = s; var rn = Rooms(s, w); var b = Bodies(s);
        s.Give(new Order(OrderKind.Move, q.I, w.X, w.Z, What: 2)); for (var t = 0; t < 20 * 60 && rn.Ours < 3; t++) s.Step(); Assert.True(rn.Ours >= 3, "they didn't go in");
        var man = Enumerable.Range(q.First, q.Count).First(i => b[i].Where == WhereIs.Room && b[i].Alive); var hp = b[man].Hp; rn.FlameAsk = 1 << (b[man].Room - 1); s.Step();
        Assert.True(b[man].Hp < hp || !b[man].Alive, "the fire hurt nobody"); Assert.Equal(0, rn.FlameAsk);
        var p = rn.Plan ?? RoomPlan.Of(rn.File)!; var kind = Enumerable.Range(0, s.Puttable.Count).First(k => s.Puttable[k].Side == Side.Bugs && s.Puttable[k].Kind == "bug_taper");
        s.Do(new Cheat(CheatKind.Put, kind, 1, w.X + 60, w.Z + 60)); s.Step(); var bug = Enumerable.Range(0, b.Length).Last(i => b[i].Side == Side.Bugs && b[i].Alive && !b[i].Gone && b[i].Where == 0);
        var room = b[man].Room - 1; var g = Enumerable.Range(0, p.Slots).FirstOrDefault(x => rn.Occ[x] < 0 && p.SpotRoom[x] != room && (p.Sees[room] & 1u << p.SpotRoom[x]) != 0 && p.SpotKind[x] != RoomPlan.Egg, -1); if (g < 0) return;
        Assert.True((bool)Call(s, "PutInRoom", bug, w, rn, g)!); rn.Stirred = true; for (var t = 0; t < 200; t++) { s.Step(); Whole(s, w, rn); }
    }

    /// <summary>Check 8: every bug small enough to climb (stacks.climbRadius, not the Psybug) has its Climb act and a climb clip that opens. Break: one clip file missing.</summary>
    [Fact]
    public void Every_climber_has_its_climb_clip()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory); while (root is not null && !Directory.Exists(Path.Combine(root.FullName, "assets", "anim"))) root = root.Parent; Assert.NotNull(root);
        var d = BattleData.Load(); var bad = new List<string>();
        foreach (var k in d.Kinds.Where(k => k.Side == "bugs" && k.Radius <= d.Stacks.ClimbRadius && k.Name != "bug_beadle"))
        {
            var body = Path.Combine(root!.FullName, "assets", "models", k.Name + ".body.json"); if (!File.Exists(body)) { bad.Add($"{k.Name}: no body file"); continue; }
            using var j = System.Text.Json.JsonDocument.Parse(File.ReadAllText(body)); if (!j.RootElement.GetProperty("acts").TryGetProperty("Climb", out var act)) { bad.Add($"{k.Name}: no Climb act"); continue; }
            var clip = Path.Combine(root.FullName, "assets", "anim", $"{k.Name}_{act.GetProperty("clip").GetString()}.wlanim"); if (!File.Exists(clip)) { bad.Add($"{k.Name}: no {Path.GetFileName(clip)}"); continue; }
            var head = File.ReadAllBytes(clip); if (head.Length < 24 || head[0] != 'W' || head[1] != 'L' || BitConverter.ToUInt32(head, 12) < 2) bad.Add($"{k.Name}: {Path.GetFileName(clip)} doesn't open");
        }
        Assert.True(bad.Count == 0, string.Join("; ", bad));
    }
}
