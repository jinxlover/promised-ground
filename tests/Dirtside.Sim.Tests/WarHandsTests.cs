using System.Numerics;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>Track hands: who opens fire when (Steady.cs), officers, and where broken men run. The armed truck's crew is a squad and follows the same rules.</summary>
public class WarHandsTests
{
    private static BattleData With(params (string, float)[] changed) => BattleNumbers.Own(0, 0).Make(changed.ToDictionary(c => c.Item1, c => c.Item2));
    private static readonly WarSetup Lone = new(Half: 1500, Apart: 2400, Squads: 1, Bugs: 120);
    private static Squad[] Squads(BattleSim s) => (Squad[])typeof(BattleSim).GetField("_squads", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(s)!;
    private static Body[] Bodies(BattleSim s) => (Body[])typeof(BattleSim).GetField("_b", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(s)!;

    private static GroupInfo Ours(BattleSim s) { var g = new GroupInfo[512]; var n = s.CopyGroups(g); return g[..n].First(v => v.Kind == GroupKind.Squad && v.Player && v.Able > 0); }

    /// <summary>One squad alone; a dozen bugs are put 260 m off and walk at it, from the side where this squad on this planet sees furthest (148 m; the other three: 69 m and less, hidden by the ground). Metres between the first of ours to fire and his target.</summary>
    private static float FirstShot(bool veterans, int officers, out GroupInfo told)
    {
        using var s = BattleSim.NewWar(7, Lone, With(("war.steady.landed", officers), ("war.start.engineers", 0), ("war.start.mortars", 0), ("war.start.howitzers", 0)));
        for (var i = 0; i < 20; i++) s.Step(); var g = Ours(s); if (veterans) { var q = Squads(s)[g.Number]; var men = Bodies(s); for (var i = q.First; i < q.First + q.Count; i++) men[i].Xp = 1000; } /* veterancy is each man's, earned in battle (kit-vet): given here by hand */ for (var i = 0; i < 10; i++) s.Step(); told = Ours(s);
        var kind = Enumerable.Range(0, s.Puttable.Count).First(k => s.Puttable[k].Side == Side.Bugs); var at = new Vector2(g.X, g.Z + 260); s.Do(new Cheat(CheatKind.Put, kind, 12, at.X, at.Y)); s.Do(new Cheat(CheatKind.CommandBugs, 1)); s.Step();
        var all = new GroupInfo[512]; var n = s.CopyGroups(all); var house = all[..n].Where(v => v.Kind == GroupKind.Household && v.Able > 0).OrderBy(v => Vector2.Distance(new(v.X, v.Z), at)).First(); Assert.True(Vector2.Distance(new(house.X, house.Z), at) < 40, "the bugs weren't put there");
        s.Give(new Order(OrderKind.Move, house.Number, g.X, g.Z));
        for (var t = 0; t < 4000; t++)
        {
            s.Step(); foreach (ref readonly var h in s.Happenings)
            {
                if (h.Kind != HappeningKind.Shot) continue; BodyView? by = null, to = null; foreach (ref readonly var b in s.Bodies) { if (b.Id == h.Body) by = b; if (b.Id == h.Other) to = b; }
                if (by is { Side: Side.Humans } a && to is { } v) return Vector2.Distance(new((float)a.X, (float)a.Z), new((float)v.X, (float)v.Z));
            }
        }
        Assert.Fail("nobody fired"); return 0;
    }

    /// <summary>Green soldiers open fire far off; veterans, and green ones with an officer, wait until the bugs are closer. The label is told both.</summary>
    [Fact]
    public void GreenOpenFireFarVeteransAndOfficersWait()
    {
        var green = FirstShot(false, 0, out var g); var old = FirstShot(true, 0, out var v); var led = FirstShot(false, 1, out var o);
        Assert.True(g.Skill == 0 && !g.Officer, $"green: skill {g.Skill}, officer {g.Officer}"); Assert.True(v.Skill > 0.99f && !v.Officer, $"veterans: skill {v.Skill}"); Assert.True(o.Officer && o.Skill > 0.3f, $"officer: skill {o.Skill}, officer {o.Officer}");
        Assert.True(g.Opens > v.Opens && g.Opens > o.Opens, $"opens from: green {g.Opens}, veterans {v.Opens}, officer {o.Opens}");
        Assert.True(green > old + 15, $"first shot at: green {green:0} m, veterans {old:0} m"); Assert.True(green > led + 8, $"first shot at: green {green:0} m, with an officer {led:0} m");
        Console.WriteLine($"First shot: green {green:0} m, veterans {old:0} m, green with an officer {led:0} m. Opens from {g.Opens:0}, {v.Opens:0}, {o.Opens:0}");
    }

    /// <summary>Broken men run away from the bugs they know of, a short way, not home to the ship. In the old battle, to the squad's rear as before.</summary>
    [Fact]
    public void BrokenMenRunAwayFromTheBugsNotToTheShip()
    {
        using var s = BattleSim.NewWar(7, Lone, With(("war.start.engineers", 0), ("war.start.mortars", 0), ("war.start.howitzers", 0), ("war.steady.landed", 0)));
        for (var i = 0; i < 20; i++) s.Step(); var g = Ours(s); s.Building(s.War.Ours, out var ship);
        // Far out on the planet first, bugs to the south of them, where they see them: the ship lies east, so running home would be sideways at best.
        var here = new Vector2(ship.X - 900, ship.Z); s.Do(new Cheat(CheatKind.Bring, g.Number, 0, here.X, here.Y)); for (var i = 0; i < 40; i++) s.Step(); g = Ours(s); var at = new Vector2(g.X, g.Z);
        var kind = Enumerable.Range(0, s.Puttable.Count).First(k => s.Puttable[k].Side == Side.Bugs); var bugs = new Vector2(at.X, at.Y + 70); s.Do(new Cheat(CheatKind.Put, kind, 12, bugs.X, bugs.Y)); s.Do(new Cheat(CheatKind.FreezeBugs, 1));
        for (var i = 0; i < 40; i++) s.Step(); var q = Squads(s)[g.Number]; var b = Bodies(s); // Kept afraid for 20 s (left alone they mend within seconds when no bug is close).
        for (var t = 0; t < 400; t++) { for (var i = q.First; i < q.First + q.Count; i++) b[i].Nerve = -100; s.Step(); }
        var flee = new Vector2(q.FleeX, q.FleeZ); var shipAt = new Vector2(ship.X, ship.Z); var ran = 0; var mean = Vector2.Zero;
        for (var i = q.First; i < q.First + q.Count; i++) { if (!b[i].Able) continue; ran++; mean += new Vector2(b[i].X, b[i].Z); } mean /= Math.Max(1, ran);
        Console.WriteLine($"Squad at {at}, bugs at {bugs}, ship at {shipAt}. Runs to {flee}, men now at {mean}");
        Assert.True(ran > 0, "nobody lives"); Assert.True(Vector2.Distance(flee, shipAt) > 600, $"they run to the ship: {flee}");
        Assert.True(Vector2.Distance(flee, bugs) > Vector2.Distance(at, bugs) + 100, $"they don't run away from the bugs: {flee}");
        Assert.True(Vector2.Distance(mean, bugs) > Vector2.Distance(at, bugs) + 40, $"the men stay near the bugs: {mean}");
        Assert.True(Vector2.Distance(mean, shipAt) > Vector2.Distance(at, shipAt) - 150, $"the men go home to the ship: {mean}");
    }
}
