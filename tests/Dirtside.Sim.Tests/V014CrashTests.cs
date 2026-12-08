using System.Numerics;
using System.Reflection;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>v0.1.4, final pass: one crash check of the rules (the owner: only test for things that crash or break the program). Each changed behaviour once, stepped between each;
/// nothing may throw or go to NaN. A war with the starter kit (note 5: whole inside the influence, a copper mine) run a few seconds with the shared stock working. Then a quiet war:
/// an Engineers team re-centring (note 10); one stock (note 9): goods dropped at the nearest linked store, a works drawing from the stock, a depot destroyed and the rooms dropping,
/// a depot that isn't linked; a stuck carrier giving up (note 4); nine squads clicked into a bent trench (note 11); a line dragged over rolling ground (note 1); the trench as deep
/// as the data says (note 8). Nothing here is about balance. The window side (Alt bars, the trench's picture) is Dirtside.Tests.V014CrashTests.</summary>
public class V014CrashTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static T F<T>(object o, string name) => (T)o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object?[] args) => o.GetType().GetMethods(Any).Single(m => m.Name == name && m.GetParameters().Length == args.Length
        && m.GetParameters().Zip(args).All(p => p.Second is null || p.First.ParameterType.IsInstanceOfType(p.Second))).Invoke(o, args);
    private static int Kind(BattleSim s, string name) { var k = s.Data.Buildings.ToList().FindIndex(b => b.Name == name); if (k < 0) throw new InvalidOperationException(name); return k; }
    private static Structure Place(BattleSim s, string kind, float x, float z, float yaw = 0) => (Structure)Call(s, "Place", Kind(s, kind), x, z, yaw, 1f)!;
    private static int Raise(BattleSim s, int men, float x, float z) { var k = (int)Call(s, "RaiseSquad", Trade.Soldiers, men, x, z)!; Assert.True(k >= 0, "no free squad slot"); return k; }
    private static int Stored(BattleSim s, Good g) => (int)Call(s, "Stored", Side.Humans, g)!;
    private static int Cap(BattleSim s, Good g) => (int)Call(s, "NetCap", g)!;
    private static bool Until(BattleSim s, Func<bool> done, int ticks) { for (var i = 0; i < ticks; i++) { if (done()) return true; s.Step(); } return done(); }

    private static void Steps(BattleSim s, int n, string after)
    {
        for (var t = 0; t < n; t++) s.Step();
        foreach (var b in F<Body[]>(s, "_b")) if (!b.Gone) Assert.True(float.IsFinite(b.X + b.Z + b.Air), $"a body went to NaN after {after}");
    }

    /// <summary>A point d metres from the ship, towards the middle of the map, turned by a (radians), so it stays on it.</summary>
    private static Vector2 Off(WarState w, float d, float a = 0)
    {
        var l = MathF.Max(1, MathF.Sqrt(w.Ship.X * w.Ship.X + w.Ship.Z * w.Ship.Z)); var dir = new Vector2(-w.Ship.X / l, -w.Ship.Z / l);
        dir = new Vector2(dir.X * MathF.Cos(a) - dir.Y * MathF.Sin(a), dir.X * MathF.Sin(a) + dir.Y * MathF.Cos(a)); return new Vector2(w.Ship.X, w.Ship.Z) + dir * d;
    }

    private static Structure Line(BattleSim s, Vector2 from, float yaw, float metres)
    {
        var dir = new Vector2(MathF.Sin(yaw), MathF.Cos(yaw)); var mid = from + dir * metres / 2; var t = Place(s, "trench_line", mid.X, mid.Y, yaw); t.Long = metres; Call(s, "Lay", t); return t;
    }

    [Fact]
    public void The_starter_kit_stands_inside_the_influence_and_its_stock_runs()
    {
        using var s = BattleSim.NewWar(11, new WarSetup(Half: 1200, Apart: 1600, Squads: 2, Bugs: 0) { Colonies = 0 }); s.Step();
        Assert.Null(V014KitTests.Wrong(s, "the crash war")); Steps(s, 20 * 20, "the kit's first twenty seconds");
        foreach (var g in (Good[])[Good.Iron, Good.Copper, Good.Coal, Good.Food]) Assert.True(Stored(s, g) >= 0 && Cap(s, g) > 0, $"{g}: stock {Stored(s, g)}, room {Cap(s, g)}");
    }

    [Fact]
    public void A_war_with_every_v014_change_runs()
    {
        var d = new Dictionary<string, float> { ["war.start.engineers"] = 1, ["war.start.workers"] = 5, ["war.start.transports"] = 0, ["war.carry.stuckAfter"] = 3 };
        using var s = BattleSim.NewWar(5, new WarSetup(Half: 800, Apart: 800, Squads: 0, Bugs: 0, Works: false), BattleNumbers.Own(0, 0).Make(d)); Steps(s, 40, "the landing");
        var w = F<WarState>(s, "_w"); var h = F<Haulage>(s, "_haul"); var b = F<Body[]>(s, "_b");

        // Note 10: the Engineers' team, idle with its centre far behind, finds a job 120 m out and its centre comes to where it stands.
        var team = F<Squad[]>(s, "_squads").First(q => q.Trade == Trade.Engineers && q.Able > 0); var here = new Vector2(team.X, team.Z);
        var away = Vector2.Normalize(here - new Vector2(w.Ship.X, w.Ship.Z) + new Vector2(1e-3f, 0)); var job = Place(s, "depot", here.X + away.X * 120, here.Y + away.Y * 120);
        job.Hp = s.Data.Buildings[job.Kind].Health * 0.5f; team.AnchorX = here.X - away.X * 150; team.AnchorZ = here.Y - away.Y * 150; Steps(s, 25, "the Engineers re-centring");
        Assert.True(Vector2.Distance(new(team.AnchorX, team.AnchorZ), here) < 20, "the team's centre stayed behind");
        Call(s, "Wreck", job, false); Steps(s, 5, "the Engineers' job taken away");

        // Note 9: a linked depot shares one stock with the ship; food set down beside it goes to it, the nearest linked store.
        var nd = Off(w, 120, 0.5f); var depot = Place(s, "depot", nd.X, nd.Y); Steps(s, 2, "a depot linked");
        w.Ship.Has[(int)Good.Iron] = 100; depot.Has[(int)Good.Iron] = 50; Assert.Equal(Stored(s, Good.Iron), w.Ship.Has[(int)Good.Iron] + depot.Has[(int)Good.Iron]);
        var cap = Cap(s, Good.Iron); Assert.Equal(s.Data.Storage.Ship!.Iron + s.Data.Storage.Depot!.Iron, cap);
        Call(s, "SetDown", nd.X + 14, nd.Y, Good.Food, 40); var to = -1;
        Assert.True(Until(s, () => { foreach (var c in h.Hands) if (c.Stage != 0 && c.Good == Good.Food) { to = c.To; return true; } return false; }, 20 * 20), "nobody went for the food");
        Assert.Equal(depot.Number, to); Steps(s, 20 * 4, "the food carried");

        // A works linked to the network makes from the stock, nothing carried to it.
        var fw = Off(w, 70, -0.6f); var furnace = Place(s, "hand_furnace", fw.X, fw.Y); w.Ship.Has[(int)Good.IronOre] = 100; w.Ship.Has[(int)Good.Coal] = 100; var iron = Stored(s, Good.Iron);
        Assert.True(Until(s, () => Stored(s, Good.Iron) > iron, 20 * 120), $"the linked furnace made no iron (\"{furnace.Why}\")"); Steps(s, 20, "the furnace");

        // A depot far off is not linked and keeps its own; the linked one destroyed loses nothing and the room drops.
        var fd = Off(w, 520); var far = Place(s, "depot", fd.X, fd.Y); far.Has[(int)Good.Iron] = 30; Assert.True(Until(s, () => far.Why == BattleSim.NotConnected, 40), $"a depot far off says \"{far.Why}\"");
        var before = Stored(s, Good.Iron); Call(s, "Wreck", depot, false); Steps(s, 2, "the linked depot destroyed");
        Assert.Equal(before, Stored(s, Good.Iron)); Assert.Equal(s.Data.Storage.Ship!.Iron, Cap(s, Good.Iron)); Steps(s, 20 * 3, "the rooms dropped");

        // Note 4: a carrier held where he stands gives the job up and is a free hand.
        var pile = Off(w, 90, 1.2f); Call(s, "SetDown", pile.X, pile.Y, Good.Coal, 200); var first = (int)typeof(BattleSim).GetProperty("FirstWorker", Any)!.GetValue(s)!; var u = -1;
        Assert.True(Until(s, () => { for (var k = 0; k < h.Hands.Length; k++) if (h.Hands[k].Stage == 1 && h.Hands[k].Good == Good.Coal) { u = k; return true; } return false; }, 20 * 20), "nobody set off for the coal");
        float hx = b[first + u].X, hz = b[first + u].Z; for (var t = 0; t < 20 * 6 && h.Hands[u].Stage != 0; t++) { s.Step(); b[first + u].X = hx; b[first + u].Z = hz; }
        Assert.Equal(0, h.Hands[u].Stage); Assert.True((bool)Call(s, "FreeHand", u)!, "the stuck carrier isn't free"); Steps(s, 20 * 2, "the carrier who gave up");

        // Note 11 and 8: nine squads clicked onto a bent trench, as deep as the data; the ghosts given as posts and walked.
        var start = new Vector2(w.Ship.X + 200, w.Ship.Z - 150); var one = Line(s, start, 0, 150); Line(s, start + new Vector2(0, 150), 1.0472f, 150);
        Assert.Equal(s.Data.DigIn.Depth, s.Earth.TrenchDepth); var mid = start + new Vector2(0, 75); Assert.Equal(s.Earth.Base(mid.X, mid.Y) - s.Data.DigIn.Depth, s.Earth.Height(mid.X, mid.Y), 0.05f);
        var q = new int[9]; for (var k = 0; k < 9; k++) q[k] = Raise(s, 20, start.X - 40, start.Y - 30 + k * 12); s.Step();
        var into = new Order[10]; var click = start + new Vector2(2, 100); var n = s.LineUp(q, new Order(OrderKind.Move, -1, click.X, click.Y), into); Assert.Equal(9, n);
        var posts = new PostGuess[512]; var m = s.CopyPosts(into.AsSpan(0, n), posts); Assert.True(m >= 9 * 5, $"only {m} ghosts");
        var at = 0; foreach (var o in into.AsSpan(0, n)) { var men = 0; while (at < m && s.GroupOf(posts[at].Body) == o.Group) { var p = posts[at++]; Assert.True(float.IsFinite(p.X + p.Z + p.Yaw), "a ghost at NaN"); s.Give(new Order(OrderKind.Post, o.Group, p.X, p.Z, p.X + MathF.Sin(p.Yaw) * 10, p.Z + MathF.Cos(p.Yaw) * 10, What: men++)); } s.Give(o); }
        Steps(s, 20 * 5, "nine squads sent into the bent trench");

        // Note 1: a line dragged over rolling ground, given and walked.
        var a1 = new Vector2(w.Ship.X - 220, w.Ship.Z - 150); var b1 = a1 + new Vector2(25, 50); var lone = Raise(s, 30, a1.X, a1.Y - 30); s.Step();
        var drag = new Order(OrderKind.Move, lone, a1.X, a1.Y, b1.X, b1.Y, What: 1); var dm = s.CopyPosts(new[] { drag }, posts); Assert.True(dm > 0, "no ghosts for the drag");
        for (var k = 0; k < dm; k++) Assert.True(float.IsFinite(posts[k].X + posts[k].Z), "a dragged ghost at NaN"); s.Give(drag); Steps(s, 20 * 5, "the dragged line");
    }
}
