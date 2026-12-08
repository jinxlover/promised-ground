using System.Numerics;
using System.Reflection;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>v0.1.3, final pass: one crash check of the rules (the owner: only test for things that crash or break the program). One quiet war with v0.1.3's changed orders in it,
/// each once: many squads moved by each formation (#37), a Join past 60 (#41), Get crate on an empty depot (#15), the works taking the ship's last copper (#14), squads going for
/// bugs in the base (#9), a known Warren with floors (#7). Stepped between each; nothing may throw or go to NaN. Nothing here is about balance. The window side (Home with the
/// build list open, a transport's sign clicked, a Warren chosen and its floors stepped, the mixer under load) is Dirtside.Tests.V013CrashTests.</summary>
public class V013CrashTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static T F<T>(object o, string name) => (T)o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object?[] args) => o.GetType().GetMethods(Any).Single(m => m.Name == name && m.GetParameters().Length == args.Length
        && m.GetParameters().Zip(args).All(p => p.Second is null || p.First.ParameterType.IsInstanceOfType(p.Second) || p.First.ParameterType.IsByRef && p.First.ParameterType.GetElementType()!.IsInstanceOfType(p.Second))).Invoke(o, args);
    private static int Kind(BattleSim s, string name) { var k = s.Data.Buildings.ToList().FindIndex(b => b.Name == name); if (k < 0) throw new InvalidOperationException(name); return k; }
    private static Structure Place(BattleSim s, string kind, float x, float z, float yaw = 0) => (Structure)Call(s, "Place", Kind(s, kind), x, z, yaw, 1f)!;
    private static int Raise(BattleSim s, int men, float x, float z) { var k = (int)Call(s, "RaiseSquad", Trade.Soldiers, men, x, z)!; Assert.True(k >= 0, "no free squad slot"); return k; }

    private static void Steps(BattleSim s, int n, string after)
    {
        for (var t = 0; t < n; t++) s.Step();
        foreach (var b in F<Body[]>(s, "_b")) if (!b.Gone) Assert.True(float.IsFinite(b.X + b.Z), $"a body went to NaN after {after}");
    }

    /// <summary>Open, dry, nearly level ground at least r m round, near the ship, away from the spots already used.</summary>
    private static Vector2 Flat(BattleSim s, float r, List<Vector2> used)
    {
        var g = F<Footing>(s, "_g"); var w = F<WarState>(s, "_w"); var best = new Vector2(w.Ship.X + 150, w.Ship.Z); var bs = float.MaxValue;
        for (var a = 0; a < 24; a++) for (var d = 140f; d < 520; d += 40)
        {
            float cx = w.Ship.X + MathF.Cos(a * 0.2618f) * d, cz = w.Ship.Z + MathF.Sin(a * 0.2618f) * d; if (MathF.Max(MathF.Abs(cx), MathF.Abs(cz)) > g.Half - r - 60) continue;
            if (used.Any(u => Vector2.Distance(u, new(cx, cz)) < r * 2 + 30)) continue; float lo = 1e9f, hi = -1e9f; var bad = false;
            for (var x = -r; x <= r && !bad; x += 4) for (var z = -r; z <= r && !bad; z += 4) { if (g.Stuck(cx + x, cz + z) || g.Water(cx + x, cz + z) > 0 || g.Dug(cx + x, cz + z)) bad = true; var h = g.Walk(cx + x, cz + z); lo = MathF.Min(lo, h); hi = MathF.Max(hi, h); }
            if (!bad && hi - lo < bs) { bs = hi - lo; best = new Vector2(cx, cz); }
        }
        used.Add(best); return best;
    }

    [Fact]
    public void A_war_with_every_v013_order_runs()
    {
        var d = new Dictionary<string, float> { ["war.start.engineers"] = 0, ["war.start.workers"] = 4, ["war.start.transports"] = 0 };
        using var s = BattleSim.NewWar(5, new WarSetup(Half: 800, Apart: 800, Squads: 0, Bugs: 0, Works: false), BattleNumbers.Own(0, 0).Make(d)); s.Step();
        var used = new List<Vector2>(); var w = F<WarState>(s, "_w"); var squads = F<Squad[]>(s, "_squads");

        // #37: six squads, each formation, given and stepped.
        var at = Flat(s, 70, used); var six = new int[6]; for (var k = 0; k < 6; k++) six[k] = Raise(s, 10, at.X - 50 + (k % 2) * 8, at.Y - 50 + k * 20); s.Step();
        var into = new Order[8];
        foreach (var shape in Enum.GetValues<Formation>())
        {
            var n = s.LineUp(six, new Order(OrderKind.Move, -1, at.X + 50, at.Y, Shape: shape), into); Assert.True(n > 0, $"{shape}: no orders");
            foreach (var o in into.AsSpan(0, n)) { Assert.True(float.IsFinite(o.X + o.Z + o.ToX + o.ToZ), $"{shape}: an order to NaN"); s.Give(o); } Steps(s, 20, $"the {shape} move");
        }

        // #41: seven squads of eleven joined: 60 and 17.
        var j = Flat(s, 40, used); var seven = new int[7]; for (var k = 0; k < 7; k++) seven[k] = Raise(s, 11, j.X + (k % 4) * 8, j.Y + (k / 4) * 10); s.Step();
        Assert.Null(s.JoinRefused(seven)); foreach (var k in seven.Skip(1)) s.Give(new Order(OrderKind.Join, seven[0], What: k)); var made = new int[8]; Assert.Equal(2, s.CopyJoined(made)); Steps(s, 20, "the join");

        // #15: Get crate on an empty depot.
        var dp = Flat(s, 30, used); var depot = Place(s, "depot", dp.X, dp.Y); var fetcher = Raise(s, 10, dp.X - 25, dp.Y); s.Step();
        s.Give(new Order(OrderKind.Fetch, fetcher, 7, What: depot.Number)); Assert.Equal("Depot empty", s.FetchWhy); Steps(s, 20, "the refused fetch");

        // #14: the ammunition works beside the ship, the ship with 30 copper: all of it may go.
        var ship = w.Buildings.First(b => b.Side == Side.Humans && s.Data.Buildings[b.Kind].Does == Purpose.Headquarters); var wk = Flat(s, 30, used); Place(s, "ammo_works", wk.X, wk.Y);
        ship.Has[(int)Good.Copper] = 30; ship.Going[(int)Good.Copper] = 0; Assert.Equal(30, (int)Call(s, "Spare", ship, Good.Copper)!); Steps(s, 100, "the works fed");

        // #9: Blade bugs put down 150 m from a squad standing idle in the base, striking our people there (the alarm they raise); the squad goes for them.
        var bs = Flat(s, 40, used); Raise(s, 12, bs.X - 75, bs.Y); Steps(s, 30, "the guard's arrival"); s.Do(new Cheat(CheatKind.Put, 0, 4, bs.X + 75, bs.Y)); Call(s, "Alarm", bs.X + 75, bs.Y);
        var went = false; for (var t = 0; t < 20 * 8 && !went; t++) { s.Step(); went = squads.Any(q => q is not null && q.Defending); }
        Assert.True(went, "no squad went for the bugs in the base"); Steps(s, 60, "the defence");

        // #7: a Warren we know of tells its floors.
        var wa = Flat(s, 30, used); var warren = Place(s, "warren_mid", wa.X, wa.Y, 0.3f); warren.Known = true; s.Step();
        Assert.True(s.Building(warren.Number, out var now) && now.Floors > 0 && now.Known, "the Warren isn't known with floors"); Steps(s, 20, "the Warren");
    }
}
