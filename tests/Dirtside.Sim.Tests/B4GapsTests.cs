using System.Numerics;
using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>Build 4, item 13 (track gaps): four Build 3 gaps. Quick "does it work and not break" checks only; how it plays is the owner's to judge in the game.</summary>
public class B4GapsTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static BattleData With(params (string, float)[] changed) => BattleNumbers.Own(0, 0).Make(changed.ToDictionary(c => c.Item1, c => c.Item2));
    private static object Field(object o, string name) => o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static void SetField(object o, string name, object v) => o.GetType().GetField(name, Any)!.SetValue(o, v);
    private static object? Call(object o, string name, params object[] args) => o.GetType().GetMethod(name, Any, args.Select(a => a.GetType()).ToArray())!.Invoke(o, args);
    private static Body[] Bodies(BattleSim s) => (Body[])Field(s, "_b");
    private static int Kind(BattleSim s, string name) { var kinds = s.BuildingKinds; return Enumerable.Range(0, kinds.Count).First(k => kinds[k].Name == name); }
    private static WarSetup Small => new(Half: 600, Apart: 600, Squads: 1, Bugs: 0, Stock: 4);

    /// <summary>A war with one squad inside a finished bunker 30 m from where it stood, a stocked depot 40 m behind the bunker, every man's magazines empty.</summary>
    private static (BattleSim S, Squad Q, object Bunker, int Number) EmptyInside() { var (s, q, bunker, number, _) = EmptyInsideWithStore(); return (s, q, bunker, number); }

    private static (BattleSim S, Squad Q, object Bunker, int Number, object Depot) EmptyInsideWithStore()
    {
        var s = BattleSim.NewWar(5, Small, With(("war.start.engineers", 0))); for (var t = 0; t < 40; t++) s.Step();
        var q = ((Squad[])Field(s, "_squads")).First(x => x.Able > 3 && x.Trade == Trade.Soldiers); var bunker = Call(s, "Place", Kind(s, "bunker"), q.X + 30, q.Z, 0f, 1f)!; var number = (int)Field(bunker, "Number");
        var depot = Call(s, "Place", Kind(s, "depot"), q.X + 30, q.Z - 45, 0f, 1f)!; ((int[])Field(depot, "Has"))[(int)Good.Cartridges] = 50;
        var b = Bodies(s); s.Give(new Order(OrderKind.Move, q.I, (float)Field(bunker, "X"), (float)Field(bunker, "Z"), What: 2));
        bool All() { for (var i = q.First; i < q.First + q.Count; i++) if (b[i].Able && b[i].Within != number) return false; return true; }
        for (var t = 0; t < 20 * 90 && !All(); t++) s.Step(); Assert.True(All(), "not all went in");
        for (var i = q.First; i < q.First + q.Count; i++) { b[i].Mags = 0; b[i].Rounds = 0; b[i].Reload = 0; }
        return (s, q, bunker, number, depot);
    }

    /// <summary>Gap 1: a squad inside runs short; one man (never the gunner or the sergeant) goes out by the door, comes back in with a crate, and the magazines go round. Nobody else leaves.</summary>
    [Fact]
    public void ARunnerLeavesTheBunkerAndComesBackWithACrate()
    {
        var (s, q, _, number) = EmptyInside(); using var _s = s; var b = Bodies(s); var runner = -1; var others = false;
        for (var t = 0; t < 20 * 120 && !(runner >= 0 && b[runner].Within == number && Enumerable.Range(q.First, q.Count).Sum(i => b[i].Mags) > 0); t++)
        {
            s.Step();
            for (var i = q.First; i < q.First + q.Count; i++)
            {
                if (!b[i].Able || b[i].Within == number) continue; if (runner < 0 && b[i].Port >= 0) runner = i; else if (i != runner) others = true;
            }
        }
        Assert.True(runner >= 0, "nobody went out for ammunition"); Assert.False(others, "more than the runner left the bunker");
        Assert.True(b[runner].Role is not (Role.Gunner or Role.Leader), "the gunner or the sergeant ran");
        Assert.Equal(number, b[runner].Within); Assert.True(Enumerable.Range(q.First, q.Count).Sum(i => b[i].Mags) > 0, "the crate never went round");
    }

    /// <summary>Gap 1 (review): the store runs dry while the runner is out. He comes back in empty-handed, stops being the runner, and nobody goes in and out for ever.</summary>
    [Fact]
    public void ARunnerBackEmptyStaysIn()
    {
        var (s, q, _, number, _) = EmptyInsideWithStore(); using var _s = s; var b = Bodies(s); var runner = -1;
        for (var t = 0; t < 20 * 60 && runner < 0; t++) { s.Step(); for (var i = q.First; i < q.First + q.Count; i++) if (b[i].Able && b[i].Within != number) runner = i; }
        Assert.True(runner >= 0, "nobody went out"); Assert.Equal(0, (int)b[runner].Load);
        void Dry() { foreach (var st in (System.Collections.IEnumerable)Field(Field(s, "_w"), "Buildings")) ((int[])Field(st, "Has"))[(int)Good.Cartridges] = 0; } // every store kept dry, the ship too (deliveries would fill them again)
        Dry(); for (var t = 0; t < 20 * 90 && b[runner].Within != number; t++) { s.Step(); Dry(); } Assert.Equal(number, b[runner].Within);
        for (var t = 0; t < 20 * 15; t++) { s.Step(); Dry(); Assert.True(!b[runner].Able || b[runner].Within == number, $"the runner went out again with nothing to fetch (after {t} ticks)"); }
        Assert.Equal(-1, q.Fetcher);
    }

    /// <summary>Gap 1, the owner's rule: while the bunker itself is being struck (within bunker.runnerWait), its runner waits inside.</summary>
    [Fact]
    public void NoRunnerWhileTheBunkerIsStruck()
    {
        var (s, q, bunker, number) = EmptyInside(); using var _s = s; var b = Bodies(s);
        for (var t = 0; t < 20 * 30; t++)
        {
            SetField(bunker, "HurtAt", (int)Field(s, "_tick")); s.Step();
            for (var i = q.First; i < q.First + q.Count; i++) Assert.True(!b[i].Able || b[i].Within == number, $"man {i} went out while the bunker was struck");
        }
    }

    /// <summary>Gap 2: two squads joined, standing idle; a trench is dug 10 m off, along their row. The whole band moves into it together: both members move, it is still one band of two,
    /// and the members keep their places in its shape (the gap between their middles changes by under 3 m).</summary>
    [Fact]
    public void AnIdleBandShiftsIntoATrenchAsOne()
    {
        using var s = BattleSim.NewWar(9, Small with { Squads = 2 }, With(("war.start.engineers", 0))); var b = Bodies(s); var g = (Footing)Field(s, "_g"); s.Building(s.War.Ours, out var ship);
        var two = ((Squad[])Field(s, "_squads")).Where(x => x.Able > 3 && x.Trade == Trade.Soldiers).Take(2).ToArray(); Assert.Equal(2, two.Length); var (h, o) = (two[0], two[1]);
        bool Clear(Vector2 p) { for (var x = -45; x <= 45; x += 3) for (var z = -45; z <= 45; z += 3) if (g.Stuck(p.X + x, p.Y + z) || g.Water(p.X + x, p.Y + z) > 0) return false; return true; }
        var home = Enumerable.Range(0, 600).Select(k => new Vector2(ship.X, ship.Z) + (80 + k / 24 * 12) * new Vector2(MathF.Cos(k * MathF.Tau / 24), MathF.Sin(k * MathF.Tau / 24))).First(Clear);
        s.Give(new Order(OrderKind.Join, h.I, What: o.I)); s.Give(new Order(OrderKind.Move, h.I, home.X, home.Y));
        for (var t = 0; t < 20 * 120 && !(h.Order.ToString() == "Hold" && o.Order.ToString() == "Hold"); t++) s.Step(); Assert.Equal("Hold", h.Order.ToString()); Assert.Equal("Hold", o.Order.ToString());
        var men = Enumerable.Range(h.First, h.Count).Concat(Enumerable.Range(o.First, o.Count)).Where(i => b[i].Able).ToArray(); var mid = new Vector2(men.Average(i => b[i].X), men.Average(i => b[i].Z));
        var (fa, fb) = (from x in men from y in men orderby (b[x].X - b[y].X) * (b[x].X - b[y].X) + (b[x].Z - b[y].Z) * (b[x].Z - b[y].Z) descending select (x, y)).First();
        var dir = Vector2.Normalize(new Vector2(b[fb].X - b[fa].X, b[fb].Z - b[fa].Z)); var side = new Vector2(-dir.Y, dir.X); var at = mid + side * 10;
        var line = (Structure)Call(s, "Place", Kind(s, "trench_line"), at.X, at.Y, MathF.Atan2(dir.X, dir.Y), 0f)!; line.Long = Vector2.Distance(new(b[fa].X, b[fa].Z), new(b[fb].X, b[fb].Z)) + 20; line.Built = 1; Call(s, "Lay", line);
        Vector2 Mid(Squad q) => new(q.X, q.Z); var (h0, o0) = (Mid(h), Mid(o)); var apart = Vector2.Distance(h0, o0);
        for (var t = 0; t < 20 * 45; t++) s.Step();
        Assert.True(Vector2.Distance(Mid(h), h0) > 4 && Vector2.Distance(Mid(o), o0) > 4, $"the band didn't move: {Vector2.Distance(Mid(h), h0):0.0} m and {Vector2.Distance(Mid(o), o0):0.0} m");
        Assert.Equal(2, s.CopyBand(h.I, new int[8])); Assert.True(MathF.Abs(Vector2.Distance(Mid(h), Mid(o)) - apart) < 3, $"the shape tore: {apart:0.0} m apart before, {Vector2.Distance(Mid(h), Mid(o)):0.0} m after");
        var inTrench = men.Count(i => b[i].Able && g.DugIn(b[i].X, b[i].Z)); Assert.True(inTrench * 2 >= men.Length, $"only {inTrench} of {men.Length} men in the trench");
    }

    /// <summary>Gap 3: two squads handed to Defend; a finished bunker 15 m behind the middle of its line. One squad goes in, the other stays out; nothing is spent.
    /// Its gate lets a lone squad into our bunker, never into a truck.</summary>
    [Fact]
    public void DefendFillsABunkerOnItsLine()
    {
        using var s = BattleSim.NewWar(11, new WarSetup(Half: 1500, Apart: 2400, Squads: 2, Bugs: 120, Works: false),
            BattleNumbers.Own(0, 0).Make(new Dictionary<string, float> { ["war.start.engineers"] = 0, ["war.start.mortars"] = 0, ["war.start.howitzers"] = 0, ["war.steady.landed"] = 0, ["war.builders.kit"] = 0 }));
        for (var t = 0; t < 20; t++) s.Step(); var squads = ((Squad[])Field(s, "_squads")).Where(x => x.Able > 3 && x.Trade == Trade.Soldiers).Take(2).ToArray(); Assert.Equal(2, squads.Length);
        foreach (var q in squads) s.Give(new Order(OrderKind.Auto, q.I, What: 1)); var a = s.AideNow!;
        for (var t = 0; t < 20 * 30 && a.LineN == 0; t++) s.Step(); Assert.True(a.LineN > 0, "no line planned");
        var A = new Vector2(a.AX[0], a.AZ[0]); var B = new Vector2(a.BX[0], a.BZ[0]); var along = Vector2.Normalize(B - A); var face = new Vector2(-along.Y, along.X); var at = (A + B) / 2 - face * 15;
        var bunker = Call(s, "Place", Kind(s, "bunker"), at.X, at.Y, MathF.Atan2(face.X, face.Y), 1f)!; var number = (int)Field(bunker, "Number"); var iron = Iron(s);
        var first = (int)Call(s, "get_FirstTruck")!; var b = Bodies(s); var truck = Enumerable.Range(first, 80).First(i => b[i].Able && b[i].Role == Role.Driver);
        Assert.False(s.AideMay(new Order(OrderKind.Move, squads[0].I, b[truck].X, b[truck].Z, What: 2)), "the gate let it into a truck");
        Assert.True(s.AideMay(new Order(OrderKind.Move, squads[0].I, at.X, at.Y, What: 2)), "the gate refused our bunker");
        for (var t = 0; t < 20 * 90 && squads.Count(q => q.Enter == number) == 0; t++) s.Step();
        Assert.Equal(1, squads.Count(q => q.Enter == number)); for (var t = 0; t < 20 * 10; t++) s.Step(); Assert.Equal(1, squads.Count(q => q.Enter == number)); Assert.Equal(iron, Iron(s));
    }

    private static int Iron(BattleSim s) { var into = new StockNow[16]; var n = s.CopyStocks(Side.Humans, into); return into[..n].Where(k => k.Good == Good.Iron).Sum(k => k.Has); }
}
