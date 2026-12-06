using System.Numerics;
using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>Build 5, track select (item 24): loose men split off as a new squad (Detach). Crash and break checks only; how it plays is the owner's to judge in the game.
/// Each was seen failing once with its part broken on purpose (docs/reports/b5-select.md).</summary>
public class B5DetachTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static object Field(object o, string name) => o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static Body[] Bodies(BattleSim s) => (Body[])Field(s, "_b");

    private static BattleSim War(int squads, int engineers = 0) => BattleSim.NewWar(7, new WarSetup(Half: 1500, Apart: 2400, Squads: squads, Bugs: 0),
        BattleNumbers.Own(0, 0).Make(new Dictionary<string, float> { ["war.start.engineers"] = engineers, ["war.start.mortars"] = 0, ["war.start.howitzers"] = 0, ["war.steady.landed"] = 0, ["war.builders.kit"] = 0 }));
    private static GroupInfo[] Groups(BattleSim s, GroupKind kind) { var g = new GroupInfo[512]; var n = s.CopyGroups(g); return g[..n].Where(v => v.Kind == kind && v.Side == Side.Humans && v.Able > 0).ToArray(); }
    private static int[] MenOf(BattleSim s, int group) { var men = new List<int>(); foreach (ref readonly var b in s.Bodies) if (b.Side == Side.Humans && b.Act != Act.Dead && s.GroupOf(b.Id) == group) men.Add(b.Id); return [.. men]; }
    private static void Steps(BattleSim s, int n) { for (var i = 0; i < n; i++) s.Step(); }
    private static int[] Detach(BattleSim s, IEnumerable<int> men, int number) { foreach (var id in men) s.Give(new Order(OrderKind.Detach, id, What: number)); s.Give(new Order(OrderKind.Detach, -1, What: number)); var made = new int[8]; return made[..s.CopyMade(made)]; }

    /// <summary>Three men of a squad split off: a new squad of three with their jobs, rank and health; the old squad keeps the rest; no man stands in two places; the new Ids answer GroupOf.</summary>
    [Fact]
    public void Three_men_split_off_with_their_jobs_and_the_old_squad_keeps_the_rest()
    {
        using var s = War(2); Steps(s, 20); var a = Groups(s, GroupKind.Squad)[0]; var men = MenOf(s, a.Number); Assert.True(men.Length >= 6, $"squad {a.Number} has {men.Length} men");
        var take = men.Skip(1).Take(3).ToArray(); var was = take.Select(id => { Assert.True(s.CopyMan(id, out var m)); return m; }).ToArray(); var all = s.Bodies.ToArray().Count(b => b.Side == Side.Humans && b.Act != Act.Dead);
        var made = Detach(s, take, 1); Assert.Equal("", s.DetachWhy); var n = Assert.Single(made); Assert.NotEqual(a.Number, n); s.Step(); // the bodies as the picture sees them are written by the step
        var mine = MenOf(s, n); Assert.Equal(3, mine.Length); Assert.Equal(men.Length - 3, MenOf(s, a.Number).Length); Assert.Equal(all, s.Bodies.ToArray().Count(b => b.Side == Side.Humans && b.Act != Act.Dead));
        var now = mine.Select(id => { Assert.True(s.CopyMan(id, out var m)); Assert.Equal(n, m.Group); return m; }).ToArray();
        Assert.Equal(was.Select(m => (m.Role, m.Level, m.Rounds, m.Mags)).OrderBy(x => x.Role), now.Select(m => (m.Role, m.Level, m.Rounds, m.Mags)).OrderBy(x => x.Role));
        var ids = s.Bodies.ToArray().Where(b => b.Act != Act.Dead).Select(b => b.Id).ToArray(); Assert.Equal(ids.Length, ids.Distinct().Count());
        foreach (var id in take) Assert.False(s.CopyMan(id, out _), $"the old Id {id} still answers as a man"); // his old place is nobody now
        var g = Groups(s, GroupKind.Squad).Single(x => x.Number == n); Assert.True(g.Player); Assert.Equal(0, g.Aide); Assert.Equal(1, g.Squads);
        Steps(s, 60); Assert.Equal(3, MenOf(s, n).Length); Assert.Equal(men.Length - 3, MenOf(s, a.Number).Length);
        s.Give(new Order(OrderKind.Move, n, g.X + 20, g.Z)); Steps(s, 40); Assert.StartsWith("Moving", Groups(s, GroupKind.Squad).Single(x => x.Number == n).Doing);
    }

    /// <summary>Fourteen riflemen and two Engineers: the riflemen are two squads joined as one band, the Engineers a squad of their own that is not joined to them.</summary>
    [Fact]
    public void More_than_a_squad_is_a_band_and_riflemen_and_Engineers_are_apart()
    {
        using var s = War(2, engineers: 1); Steps(s, 20); var two = Groups(s, GroupKind.Squad); var eng = Groups(s, GroupKind.Engineers)[0];
        var rifles = MenOf(s, two[0].Number).Concat(MenOf(s, two[1].Number).Take(3)).ToArray(); var builders = MenOf(s, eng.Number).Take(2).ToArray(); Assert.Equal(two[0].Able + 3, rifles.Length);
        var made = Detach(s, rifles.Concat(builders), 2); Assert.Equal("", s.DetachWhy); Assert.Equal(2, made.Length); s.Step();
        var g = new GroupInfo[512]; var n = s.CopyGroups(g); var band = g[..n].Single(x => x.Number == made[0]); var team = g[..n].Single(x => x.Number == made[1]);
        Assert.Equal(GroupKind.Squad, band.Kind); Assert.Equal(2, band.Squads); Assert.Equal(rifles.Length, band.Able); Assert.Equal(GroupKind.Engineers, team.Kind); Assert.Equal(2, team.Able);
        var joined = new int[8]; Assert.Equal(0, s.CopyBand(made[1], joined)); Assert.Equal(2, s.CopyBand(made[0], joined));
        Steps(s, 40); Assert.Equal(rifles.Length, MenOf(s, made[0]).Length);
    }

    /// <summary>Men in a bunker, running in panic or driven by hand are refused with the reason, and nobody moves.</summary>
    [Fact]
    public void Bunkered_broken_and_driven_men_are_refused()
    {
        using var s = War(1); Steps(s, 20); var a = Groups(s, GroupKind.Squad)[0]; var men = MenOf(s, a.Number); var b = Bodies(s);
        int Slot(int id) => id & 0xFFFF;
        b[Slot(men[1])].Broken = true; Assert.Empty(Detach(s, [men[1]], 3)); Assert.Equal("He is running: wait until he steadies", s.DetachWhy); b[Slot(men[1])].Broken = false;
        b[Slot(men[2])].Within = 7; b[Slot(men[2])].Where = 3; Assert.Empty(Detach(s, [men[2]], 3)); Assert.Equal("Get them out first", s.DetachWhy); b[Slot(men[2])].Within = -1; b[Slot(men[2])].Where = 0;
        s.Steer(new Steer(men[3], Vector2.Zero, 0, 0, SteerKeys.None, 0, 0, 1)); Assert.Empty(Detach(s, [men[3]], 3)); Assert.Equal("The man you drive stays with his squad", s.DetachWhy); s.Steer(new Steer(-1, Vector2.Zero, 0, 0, SteerKeys.None, 0, 0, 0)); Steps(s, 2);
        Assert.Empty(Detach(s, [], 3)); Assert.Equal(men.Length, MenOf(s, a.Number).Length);
        var whole = Detach(s, men, 4); Assert.Equal([a.Number], whole); Assert.Equal(men.Length, MenOf(s, a.Number).Length); // every man of a squad: the squad itself, nobody copied
    }
}
