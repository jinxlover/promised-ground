using System.Numerics;
using System.Reflection;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>v0.1.3 track orders: does-it-crash-or-break checks only (the owner's testing rule); how each plays is the owner's (docs/reports/v013-orders.md). Each was seen failing
/// once with its fix broken on purpose (the report says how).</summary>
public class V013OrdersTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static T Field<T>(object o, string name) => (T)o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object?[] args) => o.GetType().GetMethods(Any).Single(m => m.Name == name && m.GetParameters().Length == args.Length
        && m.GetParameters().Zip(args).All(p => p.Second is null || p.First.ParameterType.IsInstanceOfType(p.Second) || p.First.ParameterType.IsByRef && p.First.ParameterType.GetElementType()!.IsInstanceOfType(p.Second))).Invoke(o, args);
    private static Body[] Bodies(BattleSim s) => Field<Body[]>(s, "_b");
    private static Squad[] Squads(BattleSim s) => Field<Squad[]>(s, "_squads");
    private static WarState War(BattleSim s) => Field<WarState>(s, "_w");
    private static Footing Ground(BattleSim s) => Field<Footing>(s, "_g");
    private static void Steps(BattleSim s, int n) { for (var k = 0; k < n; k++) s.Step(); }
    private static int Kind(BattleSim s, string name) => s.Data.Buildings.ToList().FindIndex(k => k.Name == name);
    private static Structure Place(BattleSim s, string kind, float x, float z, float yaw = 0) => (Structure)Call(s, "Place", Kind(s, kind), x, z, yaw, 1f)!;

    private static BattleSim Quiet()
    {
        var d = new Dictionary<string, float> { ["war.start.engineers"] = 0, ["war.start.workers"] = 0, ["war.start.transports"] = 0 };
        var s = BattleSim.NewWar(5, new WarSetup(Half: 800, Apart: 800, Squads: 0, Bugs: 0, Works: false), BattleNumbers.Own(0, 0).Make(d)); s.Step(); return s;
    }

    /// <summary>Open, dry, nearly level ground at least r m round, near the ship.</summary>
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

    private static int Raise(BattleSim s, int men, float x, float z) { var k = (int)Call(s, "RaiseSquad", Trade.Soldiers, men, x, z)!; Assert.True(k >= 0, "no free squad slot"); return k; }
    private static int Men(BattleSim s, int head) { var n = 0; var b = Bodies(s); foreach (var q in Squads(s)) if (q.I == head || q.Band == head && head >= 0) for (var i = q.First; i < q.First + q.Count; i++) if (b[i].Able && !b[i].Gone) n++; return n; }

    /// <summary>#37: six squads, one plain click, each formation: Line is one line across the way (never rows) and no two squads' ways cross; Column is one column along the way,
    /// the squad furthest ahead in front; Ring is one ring for all, laid with no two men on one spot. The orders are given and stepped: nothing goes to NaN.
    /// Broken once: the rows put back (Line) and every squad given the click itself (Ring).</summary>
    [Fact]
    public void Many_squads_form_the_chosen_formation_and_never_cross()
    {
        using var s = Quiet(); var at = Flat(s, 70); var q = new int[6]; for (var k = 0; k < 6; k++) q[k] = Raise(s, 10, at.X - 50 + (k % 2) * 8, at.Y - 50 + k * 20); s.Step();
        var squads = Squads(s); var into = new Order[8]; var to = new Vector2(at.X + 50, at.Y);

        var n = s.LineUp(q, new Order(OrderKind.Move, -1, to.X, to.Y, Shape: Formation.Line), into); Assert.Equal(6, n);
        var mid = new Dictionary<int, Vector2>(); foreach (var o in into.AsSpan(0, n)) { Assert.Equal(1, o.What); mid[o.Group] = new Vector2(o.X + o.ToX, o.Z + o.ToZ) / 2; }
        foreach (var a in q) foreach (var b in q) { if (a == b) continue; Assert.True(MathF.Abs(mid[a].X - mid[b].X) < 1, $"Line: squads {a} and {b} stand in different rows ({mid[a]} {mid[b]})"); if (MathF.Sign(squads[a].Z - squads[b].Z) != MathF.Sign(mid[a].Y - mid[b].Y)) Assert.Fail($"Line: squads {a} and {b} cross on the way"); }

        n = s.LineUp(q, new Order(OrderKind.Move, -1, to.X, to.Y, Shape: Formation.Column), into); Assert.Equal(6, n);
        var heads = into.Take(n).Select(o => new Vector2(o.ToX, o.ToZ)).ToArray(); for (var k = 1; k < n; k++) Assert.True(Vector2.Distance(heads[k], to) > Vector2.Distance(heads[k - 1], to) + 1, $"Column: squad {k} isn't behind squad {k - 1}");
        for (var k = 1; k < n; k++) Assert.True(squads[into[k - 1].Group].X >= squads[into[k].Group].X - 0.01f, "Column: a squad further back was put in front");

        n = s.LineUp(q, new Order(OrderKind.Move, -1, to.X, to.Y, Shape: Formation.Ring), into); Assert.Equal(6, n);
        foreach (var o in into.AsSpan(0, n)) Assert.True(o.What == 1 && o.X == into[0].X && o.Z == into[0].Z && o.ToX == into[0].ToX && o.ToZ == into[0].ToZ, "Ring: the squads aren't given one ring");
        var posts = new PostGuess[128]; var m = s.CopyPosts(into.AsSpan(0, n), posts); Assert.Equal(60, m);
        for (var a = 0; a < m; a++) for (var c = a + 1; c < m; c++) Assert.True(Vector2.Distance(new(posts[a].X, posts[a].Z), new(posts[c].X, posts[c].Z)) > 1.0f, "Ring: two men laid on one spot");
        foreach (var o in into.AsSpan(0, n)) s.Give(o); Steps(s, 40); foreach (var b in Bodies(s)) Assert.True(float.IsFinite(b.X + b.Z), "a place went to NaN");
    }

    /// <summary>#41: ten squads of eleven joined at once: one squad of 60 and one of the other 50, both selected; nobody lost. Broken once: the old refusal put back.</summary>
    [Fact]
    public void Join_past_sixty_makes_full_squads_of_sixty_and_one_with_the_rest()
    {
        using var s = Quiet(); var at = Flat(s, 50); var q = new int[10]; for (var k = 0; k < 10; k++) q[k] = Raise(s, 11, at.X + (k % 5) * 8, at.Y + (k / 5) * 10); s.Step();
        Assert.Null(s.JoinRefused(q)); foreach (var k in q.Skip(1)) s.Give(new Order(OrderKind.Join, q[0], What: k));
        var made = new int[8]; var n = s.CopyJoined(made); Assert.True(n == 2, $"{n} squads made, not 2"); s.Step(); var men = made.Take(n).Select(h => Men(s, h)).OrderByDescending(x => x).ToArray();
        Assert.True(men[0] == 60 && men[1] == 50, $"squads of {string.Join(", ", men)}"); Assert.Equal(110, Bodies(s).Count(x => x.Side == Side.Humans && x.Able && !x.Gone && x.Role != Role.Hand && x.Role != Role.Driver && (uint)x.Group < (uint)Squads(s).Length && Squads(s)[x.Group].Trade == Trade.Soldiers));
        foreach (var b in Bodies(s)) Assert.True(float.IsFinite(b.X + b.Z), "a place went to NaN");
    }

    /// <summary>#15: Get crate on an empty supply depot is refused with "Depot empty" (and on a stocked one goes through). Broken once: the words left out.</summary>
    [Fact]
    public void Get_crate_on_an_empty_depot_says_so()
    {
        using var s = Quiet(); var at = Flat(s, 40); var depot = Place(s, "depot", at.X, at.Y); var q = Raise(s, 10, at.X - 30, at.Y); s.Step();
        s.Give(new Order(OrderKind.Fetch, q, 7, What: depot.Number)); Assert.Equal("Depot empty", s.FetchWhy);
        depot.Has[(int)Good.Cartridges] = 200; s.Give(new Order(OrderKind.Fetch, q, 7, What: depot.Number)); Assert.Equal("", s.FetchWhy); Steps(s, 20);
        s.Give(new Order(OrderKind.Fetch, q, float.NaN, What: depot.Number)); Assert.Equal("Can't fetch", s.FetchWhy); // review: one stopped before FetchOrder never reads as sent
    }

    /// <summary>#14: the ship gives works all the copper it has, 30 under the old hold-back of 100. Broken once: the hold-back put back.</summary>
    [Fact]
    public void The_ship_holds_nothing_back_from_works()
    {
        using var s = Quiet(); var ship = War(s).Buildings.First(b => b.Side == Side.Humans && s.Data.Buildings[b.Kind].Does == Purpose.Headquarters);
        ship.Has[(int)Good.Copper] = 30; ship.Going[(int)Good.Copper] = 0; Assert.Equal(30, (int)Call(s, "Spare", ship, Good.Copper)!);
    }

    /// <summary>#34: a man held up on a trench's rim, his post in the trench, is given the nearest free place on its floor. Broken once: IntoTrench refusing.</summary>
    [Fact]
    public void A_man_held_up_on_the_rim_steps_down_into_the_trench()
    {
        using var s = Quiet(); var at = Flat(s, 40); var t = Place(s, "trench_line", at.X, at.Y); t.Long = 20; Call(s, "Lay", t); var q = Raise(s, 10, at.X - 20, at.Y); s.Step();
        var g = Ground(s); var sq = Squads(s)[q]; var b = Bodies(s); var i = sq.First; Assert.True(g.Dug(at.X, at.Y), "the trench wasn't dug");
        var rim = new Vector2(at.X + 2.2f, at.Y); for (var dx = 2.2f; g.Dug(rim.X, rim.Y) && dx < 6; dx += 0.2f) rim = new Vector2(at.X + dx, at.Y); Assert.False(g.Dug(rim.X, rim.Y));
        b[i].X = rim.X; b[i].Z = rim.Y; b[i].InTrench = false; sq.PostX[0] = at.X; sq.PostZ[0] = at.Y; for (var k = 1; k < sq.Count; k++) { sq.PostX[k] = at.X - 30; sq.PostZ[k] = at.Y + k * 2; }
        Assert.True((bool)Call(s, "IntoTrench", i, b[i], at.X, at.Y)!, "he stays on the rim"); Assert.True(g.Dug(sq.PostX[0], sq.PostZ[0]), "his new place isn't in the trench");
        Assert.True(Vector2.Distance(new(sq.PostX[0], sq.PostZ[0]), rim) < 4, "his new place is far from him"); Steps(s, 40); foreach (var m in b) Assert.True(float.IsFinite(m.X + m.Z), "a place went to NaN");
    }

    /// <summary>#9: an idle rifle squad goes for a bug that struck our people 150 m off (an attack-move short of it), and a player's order ends that; told Hold, it stays. Rounds that
    /// can't get through a Shield bug's front count as no hurt, its back as some. Broken once: DefendTick not called, and Hurts not reading the face.</summary>
    [Fact]
    public void Idle_squads_go_for_bugs_in_the_base_and_pick_what_they_can_hurt()
    {
        using var s = Quiet(); var at = Flat(s, 60); var q = Raise(s, 10, at.X - 75, at.Y); var held = Raise(s, 10, at.X - 75, at.Y + 30); s.Give(new Order(OrderKind.Hold, held)); Steps(s, 30);
        var sq = Squads(s)[q]; Assert.False(sq.Defending); Call(s, "Alarm", at.X + 75, at.Y); Steps(s, 21);
        Assert.True(sq.Defending, "the idle squad didn't go"); Assert.Equal("Counter", sq.Order.ToString()); Assert.False(Squads(s)[held].Defending, "a squad told Hold went");
        s.Give(new Order(OrderKind.Move, q, at.X - 90, at.Y)); Assert.False(sq.Defending, "the player's order didn't end it"); Steps(s, 20);

        s.Do(new Cheat(CheatKind.Put, 1, 1, at.X + 120, at.Y)); s.Step(); var b = Bodies(s); var bug = Enumerable.Range(0, b.Length).First(k => b[k].Side == Side.Bugs && b[k].Able && b[k].Role == Role.Shield); b[bug].Shell = 0; // a plain shell
        var sight = Field<Array>(s, "_s"); var yaw = (float)sight.GetValue(bug)!.GetType().GetField("Yaw", Any)!.GetValue(sight.GetValue(bug))!; var face = new Vector2(MathF.Sin(yaw), MathF.Cos(yaw)) * 30;
        var front = (float)Call(s, "Hurts", s.Data.Rifle, bug, -face.X, -face.Y, 30f)!; var back = (float)Call(s, "Hurts", s.Data.Rifle, bug, face.X, face.Y, 30f)!;
        Assert.True(front <= 0.02f && back > 0.2f, $"a rifle on a Shield bug: front {front:0.00}, back {back:0.00}");
    }
}
