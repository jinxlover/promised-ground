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

    /// <summary>A squad walked back towards the ship in a column, stopping in the open: it digs in.</summary>
    private static (BattleSim S, Squad Q, Vector2 Home) DugIn()
    {
        var s = BattleSim.NewWar(9, Small, With(("war.start.engineers", 0), ("war.start.workers", 0), ("war.builders.kit", 0), ("war.digIn.after", 2), ("war.digIn.deepen", 6), ("war.digIn.joinAfter", 3000)));
        var q = Squads(s).First(x => x.Able > 5 && x.Trade == Trade.Soldiers); var out1 = Open(s, 110); s.Give(new Order(OrderKind.Move, q.I, out1.X, out1.Y));
        for (var i = 0; i < 20 * 90 && !(q.Order.ToString() == "Hold" && Vector2.Distance(new(q.X, q.Z), out1) < 8); i++) s.Step();
        s.Building(s.War.Ours, out var ship); var home = out1 + Vector2.Normalize(new Vector2(ship.X, ship.Z) - out1) * 40; // back towards the ship: they walk facing home
        s.Give(new Order(OrderKind.Move, q.I, home.X, home.Y, Shape: Formation.Column)); for (var i = 0; i < 20 * 60 && q.Order.ToString() != "Hold"; i++) s.Step();
        for (var i = 0; i < 20 * 40; i++) s.Step(); return (s, q, home);
    }

    /// <summary>Item 17: a dug-in squad's pits all touch, end to end, and each pit's long side runs along the row (the row runs across the squad's front).</summary>
    [Fact]
    public void ADugInSquadsPitsTouchAndRunAlongTheLine()
    {
        var (s, q, _) = DugIn(); using var _s = s; var len = s.Data.DigIn.Foxhole;
        var pits = War(s).Buildings.Where(x => x.Fox == q.I && !x.Ruin && MathF.Abs(x.Long - len) < 0.01f).ToArray(); Assert.True(pits.Length >= 4, $"{pits.Length} pits");
        var axis = new Vector2(MathF.Sin(pits[0].Yaw), MathF.Cos(pits[0].Yaw)); var front = new Vector2(MathF.Sin(q.Face), MathF.Cos(q.Face));
        Assert.True(MathF.Abs(Vector2.Dot(axis, front)) < 0.1f, $"the pits run {pits[0].Yaw:0.00}, the squad faces {q.Face:0.00}: not across its front");
        foreach (var p in pits) Assert.True(MathF.Abs(Vector2.Dot(new Vector2(MathF.Sin(p.Yaw), MathF.Cos(p.Yaw)), axis)) > 0.99f, "a pit is turned off the row");
        var c = pits.Select(p => new Vector2(p.X, p.Z)).ToArray(); var along = c.Select(p => Vector2.Dot(p - c[0], axis)).OrderBy(t => t).ToArray();
        for (var k = 1; k < along.Length; k++) Assert.True(MathF.Abs(along[k] - along[k - 1] - len) < 0.05f, $"pits {along[k] - along[k - 1]:0.00} m apart, middle to middle (a pit is {len} m): {string.Join(", ", along.Select(t => t.ToString("0.0")))}");
        foreach (var p in c) Assert.True(MathF.Abs(Vector2.Dot(p - c[0], front)) < 0.05f, "a pit stands out of the row");
    }

    /// <summary>Item 17: walked back home and dug in, every man faces within 45 degrees of the squad's front, and that front is not back towards the ship.</summary>
    [Fact]
    public void ADugInSquadsMenFaceItsFront()
    {
        var (s, q, home) = DugIn(); using var _s = s; s.Building(s.War.Ours, out var ship); var b = Bodies(s); var front = new Vector2(MathF.Sin(q.Face), MathF.Cos(q.Face));
        Assert.True(Vector2.Dot(front, home - new Vector2(ship.X, ship.Z)) > 0, $"the squad faces {q.Face:0.00}, back towards the ship");
        for (var i = 0; i < q.Count; i++)
        {
            ref var m = ref b[q.First + i]; if (!m.Able) continue; var off = MathF.Abs(MathF.IEEERemainder(m.Yaw - q.Face, MathF.Tau));
            Assert.True(off < MathF.PI / 4, $"man {i} looks {m.Yaw:0.00}, {off * 180 / MathF.PI:0} degrees off the squad's front {q.Face:0.00}");
        }
    }

    private static Structure Trench(BattleSim s, float x, float z, float yaw, float metres)
    {
        var t = (Structure)Call(s, "Place", WarTests.Kind(s, "trench_line"), x, z, yaw, 0f)!; t.Long = metres; t.Built = 1; Call(s, "Lay", t); return t;
    }

    /// <summary>Sends a squad of 11 at the near end of a dug trench of that length along +Z (and, when second, a second one joined beyond its far end); a minute on, where each man is:
    /// in a trench (on its floor), on a lip (off the floor, within 3.1 m of a line), or elsewhere.</summary>
    private static (int In, int Lip, string Who) SendToTrench(float metres, bool second)
    {
        using var s = BattleSim.NewWar(9, Small, With(("war.start.engineers", 0), ("war.start.workers", 0), ("war.builders.kit", 0), ("war.digIn.after", 2000)));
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
}
