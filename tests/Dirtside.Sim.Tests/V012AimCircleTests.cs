using System.Numerics;
using System.Reflection;
using Dirtside.Sim.Battle;
using Dirtside.Sim.Save;

namespace Dirtside.Sim.Tests;

/// <summary>v0.1.2 track artillery (wave 2; B8 with the owner's q29-q31, B1 2.9, B13 gap 14 / q44): the mark's edge holds every shell, the miss grows with range, guns turn slower short
/// of crew, gun pits pack up, are dragged, towed and set up. Does-it-crash-or-break checks only; how it plays is the owner's. Each was seen failing once on purpose (docs/reports/v012-artillery.md).</summary>
public class V012AimCircleTests : IDisposable
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static T Field<T>(object o, string name) => (T)o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static BattleData With(params (string, float)[] changed) => BattleNumbers.Own(0, 0).Make(changed.ToDictionary(c => c.Item1, c => c.Item2));
    private static WarState War(BattleSim s) => Field<WarState>(s, "_w");
    private static Tube[] Tubes(BattleSim s) => Field<Tube[]>(s, "_tubes");
    private static int Kind(BattleSim s, string name) => s.Data.Buildings.ToList().FindIndex(k => k.Name == name);
    private static Structure Pit(BattleSim s, float x, float z) => (Structure)typeof(BattleSim).GetMethod("Place", Any)!.Invoke(s, [Kind(s, "howitzer_pit"), x, z, 0f, 1f])!;
    private static bool Until(BattleSim s, Func<bool> done, int ticks) { for (var i = 0; i < ticks; i++) { if (done()) return true; s.Step(); } return done(); }
    private static GroupInfo Howitzers(BattleSim s) { var g = new GroupInfo[512]; var n = s.CopyGroups(g); return g[..n].First(v => v.Kind == GroupKind.Howitzers); }
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "dirtside artillery tests", Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }

    /// <summary>A small quiet war with no bugs, no starter kit; the CX-12 lands as always.</summary>
    private static BattleSim Quiet(params (string, float)[] more) { var s = BattleSim.NewWar(5, new WarSetup(Half: 900, Apart: 900, Squads: 0, Bugs: 0, Works: false), With([("war.start.engineers", 0), .. more])); s.Step(); return s; }

    /// <summary>Check 1: Holds, in and out along and across, for every shape. Broken once: Wide and Deep swapped in Holds.</summary>
    [Fact]
    public void Holds_is_right_for_every_shape()
    {
        var mid = new Vector2(100, -40); var along = Vector2.Normalize(new Vector2(1, 1)); var across = new Vector2(-along.Y, along.X);
        var disc = new LandMark(mid, along, 20, 20, 5, MarkShape.Disc); Assert.True(disc.Holds(mid + across * 14.9f)); Assert.False(disc.Holds(mid + along * 15.1f)); Assert.True(disc.Holds(mid + along * 16, 1.5f));
        var block = new LandMark(mid, along, 40, 10, 3, MarkShape.Block); // 40 across, 10 along, grown by 3
        Assert.True(block.Holds(mid + across * 22.9f)); Assert.False(block.Holds(mid + across * 23.1f)); Assert.True(block.Holds(mid + along * 7.9f)); Assert.False(block.Holds(mid + along * 8.1f));
        Assert.False(block.Holds(mid + across * 22.5f + along * 7.5f)); // the corner is round
        var oval = new LandMark(mid, along, 10, 30, 0, MarkShape.Oval); // 10 across, 30 along
        Assert.True(oval.Holds(mid + along * 14.9f)); Assert.False(oval.Holds(mid + along * 15.1f)); Assert.True(oval.Holds(mid + across * 4.9f)); Assert.False(oval.Holds(mid + across * 5.1f));
        var walk = new LandMark(mid, along, 12, 60, 0, MarkShape.Walk); // a strip 12 wide round a line 60 long
        Assert.True(walk.Holds(mid + along * 30)); Assert.True(walk.Holds(mid - along * 35.9f)); Assert.False(walk.Holds(mid + along * 36.1f)); Assert.True(walk.Holds(mid + across * 5.9f)); Assert.False(walk.Holds(mid + across * 6.1f));
    }

    /// <summary>Check 2: Scatter never falls past sure x sigma, and still spreads. Broken once: the old per-axis Bell (a square of 3 sigma).</summary>
    [Fact]
    public void Scatter_never_falls_outside_the_edge()
    {
        var dice = new Dice(77); const float sigma = 9, sure = 2.5f; var far = 0f;
        for (var i = 0; i < 20000; i++) { var v = BattleSim.Scatter(ref dice, sigma, sure * sigma); Assert.True(v.Length() <= sure * sigma + 1e-3f, $"{v.Length()} past {sure * sigma}"); far = MathF.Max(far, v.Length()); }
        Assert.True(far > sigma * 2, $"never further than {far}"); Assert.True(BattleSim.Drift(8, 6, 600) > BattleSim.Drift(8, 6, 200), "the miss doesn't grow with range");
    }

    /// <summary>Check 3: a click fire by two howitzer pits (ArtilleryNow): the mark is a circle, and every shell of six salvos lands inside the mark the player was shown.
    /// Broken once: the mark's grow left without the drift of the range.</summary>
    [Fact]
    public void Every_shell_of_a_click_fire_lands_inside_the_circle()
    {
        using var s = Quiet(); var w = War(s); Pit(s, w.Ship.X - 60, w.Ship.Z - 80); Pit(s, w.Ship.X - 60, w.Ship.Z - 100); foreach (var t in Tubes(s)) if (!t.Missing) t.Rounds = 40; s.Step();
        s.Do(new Cheat(CheatKind.ArtilleryNow, 1)); var guns = Howitzers(s).Number; float x = w.Ship.X - 60, z = w.Ship.Z + 330; var fire = new Order(OrderKind.Fire, guns, x, z, x, z, (int)FireSize.Full);
        var g = s.Guess(fire); Assert.True(g.Can, g.Why); Assert.Equal(MarkShape.Disc, g.Mark.Shape); Assert.True(g.Mark.Grow > 0 && float.IsFinite(g.Mark.Grow + g.Mark.Wide));
        s.Give(fire); Assert.Equal(MarkShape.Disc, s.Firing(guns).Mark.Shape); var shots = 0;
        for (var i = 0; i < 20 * 30; i++) { s.Step(); foreach (ref readonly var h in s.Happenings) if (h.Kind == HappeningKind.Shot) shots++; }
        Assert.True(shots >= 10, $"{shots} shells fired"); Assert.Equal(0, s.MarkMisses);
        var drag = s.Guess(fire with { X = x - 40, ToX = x + 40 }); Assert.Equal(MarkShape.Block, drag.Mark.Shape); // a drawn line keeps its long patch
    }

    /// <summary>Check 4: a gun with 4, 2 and 1 of its 4 crew turns at full, half and the least. Broken once: the share left out.</summary>
    [Fact]
    public void A_gun_short_of_crew_turns_slower()
    {
        using var s = Quiet(); var rate = s.Data.Guns.Turn; var least = s.Data.Guns.TurnLeast;
        Assert.Equal(rate, s.CrewTurn(rate, 4, 4), 4); Assert.Equal(rate / 2, s.CrewTurn(rate, 2, 4), 4); Assert.Equal(rate * least, s.CrewTurn(rate, 1, 4), 4); Assert.Equal(rate * least, s.CrewTurn(rate, 0, 4), 4);
    }

    /// <summary>Check 5: a pit packed up, dragged by its crew, towed by the CX-12, saved and loaded mid-tow, then set up again as a pit with its own crew. Nothing throws.</summary>
    [Fact]
    public void A_gun_packs_up_is_dragged_towed_saved_and_set_up()
    {
        using var s = Quiet(("war.guns.packSeconds", 1), ("war.guns.setSeconds", 1)); var w = War(s); var pit = Pit(s, w.Ship.X - 50, w.Ship.Z - 70); var k = pit.Tube; Assert.True(k >= 0, "the pit has no gun"); s.Step();
        var guns = Howitzers(s).Number; s.Give(new Order(OrderKind.PackUp, guns, What: k + 1)); Assert.True(Until(s, () => s.GunStage(k) == 2, 20 * 10), $"never packed: stage {s.GunStage(k)}"); Assert.True(pit.Ruin, "the pit is still there");
        Assert.Equal(1, Howitzers(s).Packed);
        var from = s.GunAt(k); s.Give(new Order(OrderKind.Move, guns, from.X + 20, from.Y)); Assert.Equal(3, s.GunStage(k)); for (var i = 0; i < 20 * 15; i++) s.Step(); Assert.True(Vector2.Distance(s.GunAt(k), from) > 0.5f, "the crew never dragged it");
        var truck = -1; foreach (ref readonly var b in s.Bodies) if (s.Kinds[b.Kind].Name == "truck" && b.Act != Act.Dead) { truck = b.Id; break; } Assert.True(truck >= 0, "no transport");
        var at = s.GunAt(k); s.Give(new Order(OrderKind.Tow, -1, at.X, at.Y, Man: truck)); Assert.True(Until(s, () => s.GunStage(k) == 4, 20 * 90), $"never hooked on: stage {s.GunStage(k)}");
        at = s.GunAt(k); s.Give(new Order(OrderKind.Move, -1, at.X + 60, at.Y + 30, Man: truck)); for (var i = 0; i < 20 * 5; i++) s.Step(); Assert.Equal(4, s.GunStage(k));
        Directory.CreateDirectory(_folder); var file = Path.Combine(_folder, "tow.war"); WarSave.Take(s, new SaveInfo("test", "own", new DateTime(2026, 12, 7), 1, "", "test")).Write(file);
        using var l = WarSave.Load(file); Assert.Equal(4, l.GunStage(k)); for (var i = 0; i < 20 * 10; i++) l.Step(); Assert.True(Vector2.Distance(l.GunAt(k), at) > 1, "the towed gun stayed behind");
        l.Give(new Order(OrderKind.SetUp, Howitzers(l).Number)); Assert.True(Until(l, () => l.GunStage(k) == 0, 20 * 10), $"never set up: stage {l.GunStage(k)}");
        Assert.Contains(War(l).Buildings, b => !b.Ruin && b.Tube == k); Assert.Equal(0, Howitzers(l).Packed);
    }
}
