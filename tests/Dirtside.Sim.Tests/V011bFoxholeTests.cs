using System.Numerics;
using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>v0.1.1b foxholes (tutorial note 33, the owner's item 18 seen again): men beside a full foxhole or trench take a place in it, or dig it longer; none stands round its rim.
/// Does it work and not break.</summary>
public class V011bFoxholeTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static BattleData With(params (string, float)[] changed) => BattleNumbers.Own(0, 0).Make(changed.ToDictionary(c => c.Item1, c => c.Item2));
    private static T Field<T>(object o, string name) => (T)o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object[] args) => o.GetType().GetMethod(name, Any, args.Select(a => a.GetType()).ToArray())!.Invoke(o, args);
    private static Squad[] Squads(BattleSim s) => Field<Squad[]>(s, "_squads");
    private static Body[] Bodies(BattleSim s) => Field<Body[]>(s, "_b");
    private static WarState War(BattleSim s) => Field<WarState>(s, "_w");
    private static int Kind(BattleSim s, string name) => s.Data.Buildings.ToList().FindIndex(k => k.Name == name);

    private static Vector2 Open(BattleSim s, float from)
    {
        var g = Field<Footing>(s, "_g"); s.Building(s.War.Ours, out var ship);
        bool Clear(Vector2 p) { for (var x = -40; x <= 40; x += 3) for (var z = -40; z <= 40; z += 3) if (g.Stuck(p.X + x, p.Y + z) || g.Water(p.X + x, p.Y + z) > 0) return false; return true; }
        return Enumerable.Range(0, 400).Select(k => new Vector2(ship.X, ship.Z) + (from + k / 24 * 12) * new Vector2(MathF.Cos(k * MathF.Tau / 24), MathF.Sin(k * MathF.Tau / 24))).First(Clear);
    }

    private static BattleSim War2(int squads) => BattleSim.NewWar(9, new WarSetup(Half: 600, Apart: 600, Squads: squads, Bugs: 0, Stock: 4, Works: false),
        With(("war.start.engineers", 0), ("war.start.workers", 0), ("war.builders.kit", 0), ("war.digIn.after", 2), ("war.digIn.deepen", 6), ("war.digIn.joinAfter", 3000)));

    /// <summary>Squad q's men: how many stand on a dug floor, how many beside one (off it, within 3.1 m of a dug place: its rim), and where each is.</summary>
    private static (int In, int Rim, string Who) Count(BattleSim s, Squad q, Vector2 at)
    {
        var b = Bodies(s); var g = Field<Footing>(s, "_g"); int inn = 0, rim = 0; var who = new System.Text.StringBuilder();
        for (var i = 0; i < q.Count; i++)
        {
            ref var m = ref b[q.First + i]; if (!m.Able) continue; var dug = g.Dug(m.X, m.Z); var lip = !dug && g.Lip(m.X, m.Z);
            if (dug) inn++; else if (lip) rim++; who.Append($" {i}:({m.X - at.X:0.0},{m.Z - at.Y:0.0}){(dug ? "in" : lip ? "RIM" : "out")}");
        }
        return (inn, rim, who.ToString());
    }

    /// <summary>A line's own places: a 3 m foxhole holds two men (it gave one when counted out from the middle), 17 m holds 11, 12.5 m holds 8.</summary>
    [Fact]
    public void AFoxholeHasTwoPlaces()
    {
        var m = typeof(BattleSim).GetMethod("TrenchPlaces", BindingFlags.NonPublic | BindingFlags.Static)!;
        int Places(float len) { var a = new object[] { len, 1.6f, 0f }; return (int)m.Invoke(null, a)!; }
        Assert.Equal(2, Places(3)); Assert.Equal(11, Places(17)); Assert.Equal(8, Places(12.5f)); Assert.Equal(1, Places(0.8f));
    }

    /// <summary>Note 9: the step men in a trench are drawn on comes from war.json digIn.step and the settings page can change it.</summary>
    [Fact]
    public void TheTrenchStepIsInTheData()
    {
        Assert.Equal(1.25f, BattleData.Load().DigIn.Step); Assert.Equal(0.5f, With(("war.digIn.step", 0.5f)).DigIn.Step);
    }

    /// <summary>Note 33: eleven sent beside a dug 3 m foxhole (room for two) all end on a dug floor: the rest dig it longer. Before, a trench within selfCare.reach stopped all digging
    /// and nine stood round the rim for good.</summary>
    [Fact]
    public void ElevenBesideAFullFoxholeAllEndInIt()
    {
        using var s = War2(1); var q = Squads(s).First(x => x.Able > 5 && x.Trade == Trade.Soldiers); Assert.Equal(11, q.Able); var at = Open(s, 80);
        var t = (Structure)Call(s, "Place", Kind(s, "trench_line"), at.X, at.Y, 0f, 0f)!; t.Long = 3; t.Built = 1; Call(s, "Lay", t);
        for (var i = 0; i < 40; i++) s.Step();
        s.Give(new Order(OrderKind.Move, q.I, at.X + 2, at.Y - 3)); for (var i = 0; i < 20 * 150; i++) s.Step();
        var (inn, rim, who) = Count(s, q, at); Assert.True(inn == 11 && rim == 0, $"{inn} in, {rim} round the rim:{who}");
    }

    /// <summary>Note 33 as seen: a second squad sent beside the first one's dug-in foxholes (full with its own men) ends with every man in a dug place, none round the rim.</summary>
    [Fact]
    public void ASquadBesideAnotherSquadsFoxholesDigsIn()
    {
        using var s = War2(2); var qs = Squads(s).Where(x => x.Able > 5 && x.Trade == Trade.Soldiers).Take(2).ToArray(); Assert.Equal(2, qs.Length); var at = Open(s, 90);
        s.Give(new Order(OrderKind.Move, qs[0].I, at.X, at.Y)); for (var i = 0; i < 20 * 120; i++) s.Step(); // there, dug in
        Assert.True(War(s).Buildings.Count(x => x.Fox == qs[0].I && !x.Ruin) > 0, "the first squad dug no foxholes");
        s.Give(new Order(OrderKind.Move, qs[1].I, at.X + 3, at.Y - 5)); for (var i = 0; i < 20 * 150; i++) s.Step();
        var (inn, rim, who) = Count(s, qs[1], at); Assert.True(inn == qs[1].Able && rim == 0, $"second squad: {inn} of {qs[1].Able} in, {rim} round the rim:{who}");
    }
}
