using System.Numerics;
using System.Reflection;
using Dirtside.Sim.Battle;
using Dirtside.Sim.Save;

namespace Dirtside.Sim.Tests;

/// <summary>v0.1.2 track squads (wave 4): the squad cap, men who never loop, many squads from one click. Does-it-crash-or-break checks only; how it plays is the owner's
/// (docs/reports/v012-squads.md has the "please try" list). Each was seen failing once on purpose (the report says how).</summary>
public class V012SquadTests : IDisposable
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static T Field<T>(object o, string name) => (T)o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object?[] args) => o.GetType().GetMethod(name, Any, args.Select(a => a!.GetType()).ToArray())!.Invoke(o, args);
    private static Body[] Bodies(BattleSim s) => Field<Body[]>(s, "_b");
    private static Squad[] Squads(BattleSim s) => Field<Squad[]>(s, "_squads");
    private static WarState War(BattleSim s) => Field<WarState>(s, "_w");
    private static Footing Ground(BattleSim s) => Field<Footing>(s, "_g");
    private static void Steps(BattleSim s, int n) { for (var k = 0; k < n; k++) s.Step(); }
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "dirtside squad tests", Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }

    private static BattleSim Quiet(int threads = 0)
    {
        var d = new Dictionary<string, float> { ["war.start.engineers"] = 0, ["war.start.workers"] = 0, ["war.start.transports"] = 0 };
        var s = BattleSim.NewWar(5, new WarSetup(Half: 800, Apart: 800, Squads: 0, Bugs: 0, Works: false), BattleNumbers.Own(0, 0).Make(d), threads); s.Step(); return s;
    }

    /// <summary>A middle of open, dry, nearly level ground at least r m round, near the ship.</summary>
    private static Vector2 Flat(BattleSim s, float r)
    {
        var g = Ground(s); var w = War(s); var best = new Vector2(w.Ship.X + 150, w.Ship.Z); var bs = float.MaxValue;
        for (var a = 0; a < 24; a++) for (var d = 140f; d < 460; d += 40)
        {
            float cx = w.Ship.X + MathF.Cos(a * 0.2618f) * d, cz = w.Ship.Z + MathF.Sin(a * 0.2618f) * d; float lo = 1e9f, hi = -1e9f; var bad = MathF.Max(MathF.Abs(cx), MathF.Abs(cz)) > g.Half - r - 60;
            for (var x = -r; x <= r && !bad; x += 4) for (var z = -r; z <= r && !bad; z += 4) { if (g.Stuck(cx + x, cz + z) || g.Water(cx + x, cz + z) > 0 || g.Dug(cx + x, cz + z)) bad = true; var h = g.Walk(cx + x, cz + z); lo = MathF.Min(lo, h); hi = MathF.Max(hi, h); }
            if (!bad && hi - lo < bs) { bs = hi - lo; best = new Vector2(cx, cz); }
        }
        return best;
    }

    /// <summary>Squads of so many riflemen each, in a row along z at x; the first is the head.</summary>
    private static int[] Raise(BattleSim s, int squads, int men, float x, float z)
    {
        var made = new int[squads]; for (var k = 0; k < squads; k++) { made[k] = (int)Call(s, "RaiseSquad", Trade.Soldiers, men, x, z - (squads - 1) * 3f + k * 6f)!; Assert.True(made[k] >= 0, "no free squad slot"); } return made;
    }
    private static void Join(BattleSim s, int[] q) { for (var k = 1; k < q.Length; k++) s.Give(new Order(OrderKind.Join, q[0], What: q[k])); s.Step(); }
    private static int Men(BattleSim s, int head) { var n = 0; foreach (var q in Squads(s)) if (q.I == head || q.Band == head && head >= 0) n += q.Able; return n; }

    /// <summary>Check 1: sixty men (six squads joined) sent through a 4 m gap between two blocks: after ninety seconds every man is at his place, close enough to it, or holds where he
    /// is as Stuck; nobody is still walking to and fro; stalls were counted. The walk allocates nothing, and how often each man has tried survives a save.
    /// Broken once: Headway never holding a man (the old coin sidestep only).</summary>
    [Fact]
    public void Sixty_men_through_a_gap_arrive_or_hold_and_none_loops()
    {
        using var s = Quiet(1); var at = Flat(s, 50); var g = Ground(s); const float h = 15;
        g.Stand(new Block("test", at.X, at.Y - (2 + h), 0, h, h, 4), true, 990001); g.Stand(new Block("test", at.X, at.Y + 2 + h, 0, h, h, 4), true, 990002);
        Assert.True(g.Stuck(at.X, at.Y - 10) && g.Stuck(at.X, at.Y + 10) && !g.Stuck(at.X, at.Y), $"the wall with its gap wasn't made: {g.Stuck(at.X, at.Y - 10)} {g.Stuck(at.X, at.Y + 10)} {g.Stuck(at.X, at.Y)} at {at}");
        var q = Raise(s, 6, 10, at.X - 32, at.Y); Join(s, q); Assert.Equal(60, Men(s, q[0]));
        s.Give(new Order(OrderKind.Move, q[0], at.X + 28, at.Y - 15, at.X + 28, at.Y + 15, What: 1)); Steps(s, 20 * 20);
        var before = GC.GetAllocatedBytesForCurrentThread(); Steps(s, 20 * 2); var made = GC.GetAllocatedBytesForCurrentThread() - before; Assert.True(made == 0, $"{made} bytes allocated in two seconds of sixty men walking");
        Steps(s, 20 * 63); var b = Bodies(s); var squads = Squads(s); var was = new Vector2[60]; var n = 0;
        foreach (var k in q) for (var m = 0; m < squads[k].Count; m++) { var i = squads[k].First + m; if (b[i].Able) was[n++] = new Vector2(b[i].X, b[i].Z); }
        Steps(s, 20 * 5); n = 0; var through = 0; var stuck = 0; var walking = new List<string>();
        foreach (var k in q) for (var m = 0; m < squads[k].Count; m++)
        {
            var i = squads[k].First + m; ref var man = ref b[i]; if (!man.Able) continue; var p = new Vector2(man.X, man.Z); Assert.True(float.IsFinite(p.X + p.Y), "a man's place went to NaN");
            if (p.X > at.X + h) through++; if (man.Job == BodyJob.Stuck) stuck++; var moved = Vector2.Distance(p, was[n++]); var post = Vector2.Distance(p, new Vector2(squads[k].PostX[m], squads[k].PostZ[m]));
            if (moved > 3 && post > 8) walking.Add($"man {man.Id}: moved {moved:0.0} m in 5 s, {post:0.0} m from his place");
        }
        Assert.True(walking.Count == 0, $"still walking to and fro after 90 s: {string.Join("; ", walking.Take(6))}");
        Assert.True(through >= 40, $"only {through} of 60 got through the gap ({stuck} hold as Stuck)");
        Assert.True(s.StallsMen > 0, "a crowd through a 4 m gap and no stall counted");
        Assert.True(s.Tally.StuckMen == s.StallsMen, "the war's tally doesn't count the stalls");
        Directory.CreateDirectory(_folder); var file = Path.Combine(_folder, "squads.war"); WarSave.Take(s, new SaveInfo("test", "own", new DateTime(2026, 12, 7), 1, "", "test")).Write(file);
        using var l = WarSave.Load(file); Assert.Equal(Field<Array>(s, "_walk").Length, Field<Array>(l, "_walk").Length); Steps(l, 20 * 2); foreach (var m in Bodies(l)) Assert.True(float.IsFinite(m.X + m.Z), "a place went to NaN after loading");
    }

    /// <summary>Check 2: a join past squads.most is refused (the rules keep the bands apart and say why; J's question says the same), one up to it goes through, and men split off
    /// with Ctrl+number never make a band past it. Broken once: the cap check left out of GiveBand.</summary>
    [Fact]
    public void A_join_past_sixty_is_refused()
    {
        using var s = Quiet(); var at = Flat(s, 40); var most = s.MostInSquad; Assert.Equal(60, most);
        var q = Raise(s, 6, 10, at.X - 20, at.Y); Join(s, q); Assert.Equal(60, Men(s, q[0])); Assert.Equal("", s.BandWhy);
        var extra = Raise(s, 1, 5, at.X + 20, at.Y); Assert.NotNull(s.JoinRefused(new[] { q[0], extra[0] }));
        s.Give(new Order(OrderKind.Join, q[0], What: extra[0])); s.Step(); Assert.Equal(60, Men(s, q[0])); Assert.Equal(-1, Squads(s)[extra[0]].Band); Assert.Contains("60", s.BandWhy);
        Assert.NotNull(s.JoinRefused(new[] { q[1], extra[0] })); // a member counts its whole band
        // Ctrl+number on 64 men: never one band past the cap.
        var all = Raise(s, 7, 10, at.X, at.Y + 40); s.Step(); var b = Bodies(s); var ids = new List<int>(); foreach (var k in all) for (var m = 0; m < 10 && ids.Count < 64; m++) ids.Add(b[Squads(s)[k].First + m].Id);
        var why = s.Detach(ids.ToArray(), 0); Assert.True(why == "", $"the split was refused: {why}"); var made = new int[32]; var heads = s.CopyMade(made); Assert.True(heads >= 2, "64 men split off as one squad");
        var total = 0; for (var k = 0; k < heads; k++) { var men = Men(s, Squads(s)[made[k]].Band >= 0 ? Squads(s)[made[k]].Band : made[k]); if (Squads(s)[made[k]].Band < 0) men = Squads(s)[made[k]].Able; Assert.True(men <= most, $"a split made a squad of {men}"); total += men; }
        Assert.Equal(64, total);
    }

    /// <summary>Check 3: three squads given one plain click take three places side by side across the way they go, each a line as wide as its men facing the way they move, and the
    /// posts the rules lay from those orders never put two men of different squads on one spot. Broken once: LineUp handing every squad the click itself.</summary>
    [Fact]
    public void Three_squads_one_click_take_three_side_by_side_places()
    {
        using var s = Quiet(); var at = Flat(s, 60); var q = new[] { (int)Call(s, "RaiseSquad", Trade.Soldiers, 10, at.X - 40, at.Y - 12)!, (int)Call(s, "RaiseSquad", Trade.Soldiers, 10, at.X - 40, at.Y)!, (int)Call(s, "RaiseSquad", Trade.Soldiers, 10, at.X - 40, at.Y + 12)! }; s.Step();
        var into = new Order[8]; var n = s.LineUp(q, new Order(OrderKind.Move, -1, at.X + 40, at.Y), into); Assert.Equal(3, n);
        var mids = new Vector2[3]; for (var k = 0; k < 3; k++)
        {
            var o = into[k]; Assert.Equal(1, o.What); Assert.Equal(OrderKind.Move, o.Kind); mids[k] = new Vector2(o.X + o.ToX, o.Z + o.ToZ) / 2; var along = Vector2.Normalize(new Vector2(o.ToX - o.X, o.ToZ - o.Z)); var face = new Vector2(-along.Y, along.X);
            Assert.True(face.X > 0.95f, $"squad {o.Group} faces {face}, not the way they go (+x)");
        }
        Assert.Equal(3, into.Take(3).Select(o => o.Group).Distinct().Count());
        for (var a = 0; a < 3; a++) for (var c = a + 1; c < 3; c++) { Assert.True(MathF.Abs(mids[a].X - mids[c].X) < 1, "not side by side"); Assert.True(MathF.Abs(mids[a].Y - mids[c].Y) > 20, $"squads {a} and {c} bunched: {mids[a]} {mids[c]}"); }
        var posts = new PostGuess[64]; var m = s.CopyPosts(into.AsSpan(0, 3), posts); Assert.Equal(30, m);
        for (var a = 0; a < m; a++) for (var c = a + 1; c < m; c++) Assert.True(Vector2.Distance(new(posts[a].X, posts[a].Z), new(posts[c].X, posts[c].Z)) > 1.0f, "two men laid on one spot");
        foreach (var o in into.AsSpan(0, 3)) s.Give(o); Steps(s, 20 * 3); foreach (var b in Bodies(s)) Assert.True(float.IsFinite(b.X + b.Z), "a place went to NaN");
    }
}
