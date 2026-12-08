using System.Numerics;
using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>v0.1.1 trenches (items 17, 18): squads' own foxholes face the front, are turned along the line and join; every man sent to a trench ends in cover. Does it work and not break.</summary>
public class V011TrenchTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static readonly WarSetup Small = new(Half: 600, Apart: 600, Squads: 1, Bugs: 0, Stock: 4, Works: false);
    private static BattleData With(params (string, float)[] changed) => BattleNumbers.Own(0, 0).Make(changed.ToDictionary(c => c.Item1, c => c.Item2));
    private static T Field<T>(object o, string name) => (T)o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object[] args) => o.GetType().GetMethod(name, Any, args.Select(a => a.GetType()).ToArray())!.Invoke(o, args);
    private static Squad[] Squads(BattleSim s) => Field<Squad[]>(s, "_squads");
    private static Body[] Bodies(BattleSim s) => Field<Body[]>(s, "_b");
    private static WarState War(BattleSim s) => Field<WarState>(s, "_w");

    private static Vector2 Open(BattleSim s, float from)
    {
        var g = Field<Footing>(s, "_g"); s.Building(s.War.Ours, out var ship);
        bool Clear(Vector2 p) { for (var x = -30; x <= 30; x += 3) for (var z = -30; z <= 30; z += 3) if (g.Stuck(p.X + x, p.Y + z) || g.Water(p.X + x, p.Y + z) > 0) return false; return true; }
        return Enumerable.Range(0, 400).Select(k => new Vector2(ship.X, ship.Z) + (from + k / 24 * 12) * new Vector2(MathF.Cos(k * MathF.Tau / 24), MathF.Sin(k * MathF.Tau / 24))).First(Clear);
    }

    // v0.1.2 (entrench W2): the checks of a squad digging foxholes by itself where it stopped are gone with digging by itself (the owner: troops never dig unless told);
    // Entrench is checked in V012TrenchTests.

    private static Structure Trench(BattleSim s, float x, float z, float yaw, float metres)
    {
        var t = (Structure)Call(s, "Place", WarTests.Kind(s, "trench_line"), x, z, yaw, 0f)!; t.Long = metres; t.Built = 1; Call(s, "Lay", t); return t;
    }

    /// <summary>Sends a squad of 11 at the near end of a dug trench of that length along +Z (and, when second, a second one joined beyond its far end); a minute on, where each man is:
    /// in a trench (on its floor), on a lip (off the floor, within 3.1 m of a line), or elsewhere.</summary>
    private static (int In, int Lip, string Who) SendToTrench(float metres, bool second)
    {
        using var s = BattleSim.NewWar(9, Small, With(("war.start.engineers", 0), ("war.start.workers", 0), ("war.builders.kit", 0)));
        var q = Squads(s).First(x => x.Able > 5 && x.Trade == Trade.Soldiers); Assert.Equal(11, q.Able); var at = Open(s, 70);
        var lines = new List<Structure> { Trench(s, at.X, at.Y, 0, metres) }; if (second) lines.Add(Trench(s, at.X, at.Y + metres / 2 + 1 + 4, 0, 8));
        for (var i = 0; i < 40; i++) s.Step();
        s.Give(new Order(OrderKind.Move, q.I, at.X, at.Y - metres / 2 - 1.5f)); var b = Bodies(s); var g = Field<Footing>(s, "_g");
        for (var i = 0; i < 20 * 60; i++) s.Step();
        int inn = 0, lip = 0; var who = new System.Text.StringBuilder();
        for (var i = 0; i < q.Count; i++)
        {
            ref var m = ref b[q.First + i]; if (!m.Able) continue; var p = new Vector2(m.X, m.Z); var d = lines.Min(l => Off(l, p)); var dug = g.Dug(m.X, m.Z);
            if (dug) inn++; else if (d < 3.1f) lip++; who.Append($" {i}:({m.X - at.X:0.0},{m.Z - at.Y:0.0}){(dug ? "in" : d < 3.1f ? "LIP" : "out")}");
        }
        return (inn, lip, who.ToString());
        static float Off(Structure l, Vector2 p) { var dir = new Vector2(MathF.Sin(l.Yaw), MathF.Cos(l.Yaw)); var a = new Vector2(l.X, l.Z) - dir * l.Long / 2; var t = Math.Clamp(Vector2.Dot(p - a, dir), 0, l.Long); return Vector2.Distance(a + dir * t, p); }
    }

    /// <summary>Item 18: a squad of 11 sent to a trench with room for 11 ends with all 11 in it.</summary>
    [Fact]
    public void ElevenSentToATrenchForElevenAreAllInIt()
    {
        var (inn, lip, who) = SendToTrench(17, false); Assert.True(inn == 11 && lip == 0, $"{inn} in the trench, {lip} on its lip:{who}");
    }

    /// <summary>Item 18: with room for 8 (12.5 m, a man every 1.6 m from the near end), the other 3 go on along the trench joined to it, none on a lip.</summary>
    [Fact]
    public void ElevenSentToATrenchForEightEndInCoverNotOnTheLip()
    {
        var (inn, lip, who) = SendToTrench(12.5f, true); Assert.True(inn == 11 && lip == 0, $"{inn} in a trench, {lip} on a lip:{who}");
    }

    // ---- v0.1.4 track orders: does-it-crash-or-break checks only (the owner's testing rule); how it plays is the owner's (docs/reports/v014-orders.md). Each was seen failing once
    // with its fix broken on purpose (the report says how).

    private static object? CallAny(object o, string name, params object?[] args) => o.GetType().GetMethods(Any).Single(m => m.Name == name && m.GetParameters().Length == args.Length
        && m.GetParameters().Zip(args).All(p => p.Second is null || p.First.ParameterType.IsInstanceOfType(p.Second))).Invoke(o, args);
    private static BattleSim Quiet(int engineers = 0)
    {
        var d = new Dictionary<string, float> { ["war.start.engineers"] = engineers, ["war.start.workers"] = 0, ["war.start.transports"] = 0 };
        var s = BattleSim.NewWar(5, new WarSetup(Half: 800, Apart: 800, Squads: 0, Bugs: 0, Works: false), BattleNumbers.Own(0, 0).Make(d)); s.Step(); return s;
    }
    private static int Raise(BattleSim s, int men, float x, float z) { var k = (int)CallAny(s, "RaiseSquad", Trade.Soldiers, men, x, z)!; Assert.True(k >= 0, "no free squad slot"); return k; }
    private static Structure Line(BattleSim s, Vector2 from, float yaw, float metres)
    {
        var dir = new Vector2(MathF.Sin(yaw), MathF.Cos(yaw)); var mid = from + dir * metres / 2; var t = (Structure)CallAny(s, "Place", WarTests.Kind(s, "trench_line"), mid.X, mid.Y, yaw, 1f)!; t.Long = metres; CallAny(s, "Lay", t); return t;
    }
    private static float Off(Structure l, Vector2 p, out float t) { var dir = new Vector2(MathF.Sin(l.Yaw), MathF.Cos(l.Yaw)); var a = new Vector2(l.X, l.Z) - dir * l.Long / 2; t = Math.Clamp(Vector2.Dot(p - a, dir), 0, l.Long); return Vector2.Distance(a + dir * t, p); }

    /// <summary>Note 11: nine squads standing toward one end of a 300 m trench with a bend, one plain click on it: LineUp keeps the click, and the ghosts put every man in the trench,
    /// about 1.6 m apart, on both sides of the click, each squad its own run in the order they stand (no ways crossing); sent through the real order path (each ghost a Post), the posts
    /// are the ghosts. A trench too short for two squads: those who don't fit stand behind it, none on its lip. Broken once: LineUp's trench check off (they line up across it).</summary>
    [Fact]
    public void Squads_clicked_onto_a_bent_trench_fill_its_whole_length()
    {
        using var s = Quiet(); var g = Field<Footing>(s, "_g"); s.Building(s.War.Ours, out var ship); var start = new Vector2(ship.X + 200, ship.Z - 150);
        var one = Line(s, start, 0, 150); var bend = 1.0472f; var two = Line(s, start + new Vector2(0, 150), bend, 150);
        var q = new int[9]; for (var k = 0; k < 9; k++) q[k] = Raise(s, 60, start.X - 40, start.Y - 30 + k * 12); s.Step(); var sq = Squads(s); var all = q.Sum(k => sq[k].Able); Assert.True(all > 60, $"only {all} men");
        var click = start + new Vector2(2, 100); var into = new Order[10]; var n = s.LineUp(q, new Order(OrderKind.Move, -1, click.X, click.Y), into); Assert.Equal(9, n);
        foreach (var o in into.AsSpan(0, n)) Assert.True(o.What == 0 && o.X == click.X && o.Z == click.Y, "LineUp didn't keep the click on the trench");
        var posts = new PostGuess[512]; var m = s.CopyPosts(into.AsSpan(0, n), posts); Assert.Equal(all, m);
        float Along(Vector2 p) { var d1 = Off(one, p, out var t1); var d2 = Off(two, p, out var t2); return d1 <= d2 ? t1 : 150 + t2; }
        var runs = new Dictionary<int, (float Lo, float Hi)>(); var before = 0; var beyond = 0; var clickAt = Along(click);
        for (var a = 0; a < m; a++)
        {
            var p = new Vector2(posts[a].X, posts[a].Z); Assert.True(float.IsFinite(p.X + p.Y), "a ghost at NaN"); Assert.True(MathF.Min(Off(one, p, out _), Off(two, p, out _)) < 1, $"ghost {a} isn't on the trench");
            Assert.True(g.Dug(p.X, p.Y), $"ghost {a} isn't in the trench"); var near = float.MaxValue; for (var c = 0; c < m; c++) if (c != a) near = MathF.Min(near, Vector2.Distance(p, new(posts[c].X, posts[c].Z)));
            Assert.True(near > 1.1f && near < 2.2f, $"ghost {a}: its nearest neighbour is {near:0.00} m off"); var at = Along(p); if (at < clickAt) before++; else beyond++;
            var who = s.GroupOf(posts[a].Body); runs[who] = runs.TryGetValue(who, out var r) ? (MathF.Min(r.Lo, at), MathF.Max(r.Hi, at)) : (at, at);
        }
        Assert.True(before > 10 && beyond > 10, $"not out both ways from the click: {before} before it, {beyond} beyond");
        var byStand = q.OrderBy(k => sq[k].Z).ToArray(); for (var k = 1; k < 9; k++) Assert.True(runs[byStand[k]].Lo > runs[byStand[k - 1]].Hi, $"squads {byStand[k - 1]} and {byStand[k]} cross: {runs[byStand[k - 1]]} {runs[byStand[k]]}");
        var at0 = 0; foreach (var o in into.AsSpan(0, n)) { var men = 0; while (at0 < m && s.GroupOf(posts[at0].Body) == o.Group) { var p = posts[at0++]; s.Give(new Order(OrderKind.Post, o.Group, p.X, p.Z, p.X + MathF.Sin(p.Yaw) * 10, p.Z + MathF.Cos(p.Yaw) * 10, What: men++)); } s.Give(o); }
        var b = Bodies(s); for (var a = 0; a < m; a++) { var k = s.GroupOf(posts[a].Body); var i = Array.FindIndex(b, x => x.Id == posts[a].Body) - sq[k].First; Assert.True(Vector2.Distance(new(sq[k].PostX[i], sq[k].PostZ[i]), new(posts[a].X, posts[a].Z)) < 0.01f, "a post isn't its ghost"); }
        var bendDir = new Vector2(MathF.Sin(bend), MathF.Cos(bend)); var da = start + new Vector2(0.5f, 120); var db = start + new Vector2(0, 150) + bendDir * 30 + new Vector2(0.4f, -0.2f); // a drag along it, round the bend
        var dragged = new[] { new Order(OrderKind.Move, q[0], da.X, da.Y, db.X, db.Y, What: 1), new Order(OrderKind.Move, q[1], da.X, da.Y, db.X, db.Y, What: 1) }; var dm = s.CopyPosts(dragged, posts); Assert.Equal(sq[q[0]].Able + sq[q[1]].Able, dm);
        for (var a = 0; a < dm; a++) Assert.True(g.Dug(posts[a].X, posts[a].Z), $"dragged round the bend: ghost {a} isn't in the trench");
        for (var k = 0; k < 40; k++) s.Step(); foreach (var x in Bodies(s)) Assert.True(float.IsFinite(x.X + x.Z), "a place went to NaN");

        var short0 = start + new Vector2(-120, 0); var little = Line(s, short0, 0, 20); var r2 = new[] { Raise(s, 60, short0.X - 30, short0.Y), Raise(s, 60, short0.X - 30, short0.Y + 20) }; s.Step(); var both = sq[r2[0]].Able + sq[r2[1]].Able; Assert.True(both > 12, "too few to overfill");
        n = s.LineUp(r2, new Order(OrderKind.Move, -1, short0.X, short0.Y + 10), into); m = s.CopyPosts(into.AsSpan(0, n), posts); Assert.Equal(both, m); var inn = 0;
        for (var a = 0; a < m; a++)
        {
            var p = new Vector2(posts[a].X, posts[a].Z); Assert.True(float.IsFinite(p.X + p.Y), "a ghost at NaN"); if (g.Dug(p.X, p.Y)) inn++; else Assert.False(g.Lip(p.X, p.Y), $"ghost {a} on the trench's lip");
            for (var c = a + 1; c < m; c++) Assert.True(Vector2.Distance(p, new(posts[c].X, posts[c].Z)) > 0.7f, "two men on one spot");
        }
        Assert.Equal(12, inn);
        // Review: the trench now full (those two sent), two more squads clicked on it stand behind it, not on top of the men in it. Broken once: a full trench sending them to the click.
        var held = new List<Vector2>(); var at1 = 0; foreach (var o in into.AsSpan(0, n)) { var men = 0; while (at1 < m && s.GroupOf(posts[at1].Body) == o.Group) { var p = posts[at1++]; held.Add(new(p.X, p.Z)); s.Give(new Order(OrderKind.Post, o.Group, p.X, p.Z, p.X + MathF.Sin(p.Yaw) * 10, p.Z + MathF.Cos(p.Yaw) * 10, What: men++)); } s.Give(o); }
        var r3 = new[] { Raise(s, 60, short0.X - 40, short0.Y), Raise(s, 60, short0.X - 40, short0.Y + 20) }; s.Step(); n = s.LineUp(r3, new Order(OrderKind.Move, -1, short0.X, short0.Y + 10), into); m = s.CopyPosts(into.AsSpan(0, n), posts);
        Assert.Equal(sq[r3[0]].Able + sq[r3[1]].Able, m);
        for (var a = 0; a < m; a++) { var p = new Vector2(posts[a].X, posts[a].Z); Assert.False(g.Dug(p.X, p.Y) || g.Lip(p.X, p.Y), $"full trench: ghost {a} in it or on its lip"); foreach (var h in held) Assert.True(Vector2.Distance(p, h) > 1, "full trench: a man sent onto one already in it"); }
    }

    /// <summary>Note 1: a dragged line of two squads over ground with shell holes, and one squad on rolling ground with none: every man's place is within commands.formLeash of the gap
    /// from his own spot on the line. Broken once: formLeash ignored (they clump on the holes).</summary>
    [Fact]
    public void A_dragged_line_keeps_each_man_near_his_own_spot()
    {
        using var s = Quiet(); var g = Field<Footing>(s, "_g"); s.Building(s.War.Ours, out var ship); var into = new PostGuess[128]; var c = s.Data.Commands;
        void Check(Vector2 a, Vector2 b, int[] groups, int men, string where)
        {
            var orders = groups.Select(k => new Order(OrderKind.Move, k, a.X, a.Y, b.X, b.Y, What: 1)).ToArray(); var m = s.CopyPosts(orders, into); Assert.Equal(men, m);
            var gap = Vector2.Distance(a, b) / (men - 1); var leash = MathF.Min(gap * c.FormLeash, c.FormSnap);
            for (var j = 0; j < m; j++) { var slot = Vector2.Lerp(a, b, j / (men - 1f)); var d = Vector2.Distance(slot, new(into[j].X, into[j].Z)); Assert.True(d <= leash + 0.05f, $"{where}: man {j} is {d:0.00} m from his spot (leash {leash:0.00})"); }
        }
        var a0 = new Vector2(ship.X + 120, ship.Z + 200); var b0 = a0 + new Vector2(70, 0); var two = new[] { Raise(s, 60, a0.X + 10, a0.Y - 40), Raise(s, 60, a0.X + 50, a0.Y - 40) }; var sq = Squads(s);
        for (var x = 2f; x < 70; x += 4.5f) g.Crater(a0.X + x, a0.Y + 2.2f, 1.4f); s.Step(); Check(a0, b0, two, sq[two[0]].Able + sq[two[1]].Able, "shell holes");
        var a1 = new Vector2(ship.X - 220, ship.Z - 150); var b1 = a1 + new Vector2(25, 50); var lone = new[] { Raise(s, 60, a1.X, a1.Y - 30) }; s.Step(); Check(a1, b1, lone, sq[lone[0]].Able, "rolling ground");
    }

    /// <summary>Note 10: an Engineers team on its own whose centre is far behind it, with nothing in reach there, takes the hurt building within builders.reach of where it stands, and
    /// its centre moves to where it stands (inside our influence). Broken once: Recentre never moving the centre.</summary>
    [Fact]
    public void Engineers_with_nothing_in_reach_look_again_from_where_they_stand()
    {
        using var s = Quiet(engineers: 1); for (var k = 0; k < 40; k++) s.Step(); var team = Squads(s).First(q => q.Trade == Trade.Engineers && q.Able > 0); Assert.Equal(0, team.Hand);
        var here = new Vector2(team.X, team.Z); Assert.True(s.InInfluence(here.X, here.Y), "the team stands outside our influence"); Assert.Equal(180, s.Data.Builders.Reach);
        var away = Vector2.Normalize(here - new Vector2(War(s).Ship.X, War(s).Ship.Z) + new Vector2(1e-3f, 0)); var job = (Structure)CallAny(s, "Place", WarTests.Kind(s, "depot"), here.X + away.X * 120, here.Y + away.Y * 120, 0f, 1f)!;
        job.Hp = s.Data.Buildings[job.Kind].Health * 0.5f; team.AnchorX = here.X - away.X * 150; team.AnchorZ = here.Y - away.Y * 150;
        for (var k = 0; k < 25; k++) s.Step();
        Assert.Equal(job.Number, team.Site); Assert.True(Vector2.Distance(new(team.AnchorX, team.AnchorZ), here) < 20, "the team's centre stayed behind");
    }
}
