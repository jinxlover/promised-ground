using System.Numerics;
using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;
using Dirtside.Sim.Save;

namespace Dirtside.Sim.Tests;

/// <summary>v0.1.2 entrench track (plan B6/B6b, board q22/q23/q38/q39): nobody digs unasked; Entrench digs one continuous trench in the formation's shape and links to a trench near;
/// no engineer, no trench; a lone man's foxhole; Shift+E waits its turn; stances; Hold fire through a move; Shift-queued Engineer jobs first to last. Does it work and not break.</summary>
public class V012TrenchTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static readonly WarSetup Small = new(Half: 600, Apart: 600, Squads: 1, Bugs: 0, Stock: 4, Works: false);
    private static BattleData With(params (string, float)[] changed) => BattleNumbers.Own(0, 0).Make(changed.ToDictionary(c => c.Item1, c => c.Item2));
    private static T Field<T>(object o, string name) => (T)o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object[] args) => o.GetType().GetMethod(name, Any, args.Select(a => a.GetType()).ToArray())!.Invoke(o, args);
    private static Squad[] Squads(BattleSim s) => Field<Squad[]>(s, "_squads");
    private static Body[] Bodies(BattleSim s) => Field<Body[]>(s, "_b");
    private static WarState War(BattleSim s) => Field<WarState>(s, "_w");
    private static BattleSim NewWar(int engineers = 0) => BattleSim.NewWar(9, Small, With(("war.start.engineers", engineers), ("war.start.workers", 0), ("war.builders.kit", 0)));
    private static Squad Rifles(BattleSim s) => Squads(s).First(x => x.Able > 5 && x.Trade == Trade.Soldiers);
    private static void Play(BattleSim s, float seconds) { for (var i = 0; i < seconds * 20; i++) s.Step(); }
    private static Structure[] Dug(BattleSim s, Squad q) => War(s).Buildings.Where(x => x.Fox == q.I && x.FoxMan < 0 && !x.Ruin).ToArray();
    private static (Vector2 A, Vector2 B) Ends(Structure p) { var d = new Vector2(MathF.Sin(p.Yaw), MathF.Cos(p.Yaw)); var c = new Vector2(p.X, p.Z); return (c - d * p.Long / 2, c + d * p.Long / 2); }
    private static float Off(Vector2 p, (Vector2 A, Vector2 B) l) { var ab = l.B - l.A; var t = Math.Clamp(Vector2.Dot(p - l.A, ab) / MathF.Max(1e-4f, ab.LengthSquared()), 0, 1); return Vector2.Distance(l.A + ab * t, p); }
    private static Vector2 Middle(BattleSim s, Squad q) { var b = Bodies(s); var p = Vector2.Zero; var n = 0; for (var i = 0; i < q.Count; i++) if (b[q.First + i].Able) { p += new Vector2(b[q.First + i].X, b[q.First + i].Z); n++; } return p / n; }

    /// <summary>The pieces make one trench: every piece meets another (one piece alone is one trench). Closed: no free end anywhere (a ring).</summary>
    private static void OneTrench(Structure[] p, bool closed, string what)
    {
        Assert.True(p.Length > 0, $"{what}: nothing laid"); var ends = p.Select(Ends).ToArray(); var seen = new bool[p.Length]; var todo = new Stack<int>(); todo.Push(0); seen[0] = true;
        while (todo.Count > 0) { var k = todo.Pop(); for (var j = 0; j < p.Length; j++) if (!seen[j] && (Off(ends[k].A, ends[j]) < 1 || Off(ends[k].B, ends[j]) < 1 || Off(ends[j].A, ends[k]) < 1 || Off(ends[j].B, ends[k]) < 1)) { seen[j] = true; todo.Push(j); } }
        Assert.True(seen.All(x => x), $"{what}: {p.Length} pieces, not one trench");
        if (closed) for (var k = 0; k < p.Length; k++) foreach (var e in new[] { ends[k].A, ends[k].B }) Assert.True(Enumerable.Range(0, p.Length).Any(j => j != k && Off(e, ends[j]) < 1), $"{what}: a free end, the ring isn't closed");
    }

    /// <summary>The owner: troops never dig unless told. A rifle squad and an Engineer team stand in the open a minute: nothing is dug in. Then each shape told Entrench makes one
    /// trench with every man's post on it: Line (the click's row), Loose, Column, a Ring closed. An Engineer team's trench is sized for its 4 men. The war saves and loads.</summary>
    [Fact]
    public void NobodyDigsUnaskedAndEachShapeIsOneTrench()
    {
        using var s = NewWar(1); var q = Rifles(s); var e = Squads(s).First(x => x.Able > 0 && x.Trade == Trade.Engineers); var b = Bodies(s);
        s.Give(new Order(OrderKind.Hold, q.I)); s.Give(new Order(OrderKind.Hold, e.I)); Play(s, 45);
        Assert.DoesNotContain(War(s).Buildings, x => x.Fox >= 0 && !x.Ruin);
        foreach (var shape in new[] { Formation.Line, Formation.Loose, Formation.Column, Formation.Ring })
        {
            var at = Middle(s, q); s.Give(new Order(OrderKind.Move, q.I, at.X, at.Y, Shape: shape)); s.Step(); s.Give(new Order(OrderKind.Entrench, q.I)); s.Step();
            var p = Dug(s, q); OneTrench(p, shape == Formation.Ring, shape.ToString()); var ends = p.Select(Ends).ToArray();
            for (var i = 0; i < q.Count; i++) if (b[q.First + i].Able) Assert.True(ends.Min(l => Off(new Vector2(q.PostX[i], q.PostZ[i]), l)) < 0.5f, $"{shape}: man {i}'s post is off the trench");
            var len = p.Sum(x => x.Long); Assert.True(len >= (q.Able - 1) * s.Data.Commands.TrenchSpace, $"{shape}: {len:0.0} m for {q.Able} men");
            s.Give(new Order(OrderKind.Stop, q.I)); s.Step(); Assert.Empty(Dug(s, q)); // told something else: they leave it
        }
        var em = Middle(s, e); s.Give(new Order(OrderKind.Move, e.I, em.X, em.Y)); s.Step(); s.Give(new Order(OrderKind.Entrench, e.I)); s.Step();
        var ep = Dug(s, e); OneTrench(ep, false, "Engineers"); Assert.True(ep.Sum(x => x.Long) < 15, $"an Engineer team of {e.Able} got {ep.Sum(x => x.Long):0.0} m"); Assert.Equal(2, e.Hand);
        Play(s, 5); var folder = Path.Combine(Path.GetTempPath(), "dirtside-v012-entrench"); Directory.CreateDirectory(folder); var file = Path.Combine(folder, "e.war");
        WarSave.Take(s, new SaveInfo("test", "own", new DateTime(2026, 12, 7), 1, "", "test")).Write(file); using (var back = WarSave.Load(file)) { for (var t = 0; t < 60; t++) back.Step(); }
    }

    /// <summary>B6 4: a squad's line whose end comes 4 m short of a dug trench running on the same way reaches it (its end bent onto it, or a joining piece). A squad whose engineer
    /// is dead is refused (the panel's words) and lays nothing; a man picked alone digs his own foxhole and his mates nothing.</summary>
    [Fact]
    public void ATrenchLinksAndNoEngineerNoTrenchAndALoneMansFoxhole()
    {
        using var s = NewWar(); var q = Rifles(s); var b = Bodies(s); var at = Middle(s, q);
        s.Give(new Order(OrderKind.Move, q.I, at.X, at.Y)); s.Step(); var along = Vector2.Normalize(new Vector2(q.AlongX, q.AlongZ)); var half = MathF.Max(q.FrameLong, (q.Able - 1) * s.Data.Commands.TrenchSpace) / 2 + 0.8f;
        var near = new Vector2(q.FrameX, q.FrameZ) + along * (half + 4); var far = near + along * 10; var c = (near + far) / 2;
        var t = (Structure)Call(s, "Place", WarTests.Kind(s, "trench_line"), c.X, c.Y, MathF.Atan2(along.X, along.Y), 0f)!; t.Long = 10; t.Built = 1; Call(s, "Lay", t);
        s.Give(new Order(OrderKind.Entrench, q.I)); s.Step(); var p = Dug(s, q); OneTrench(p, false, "linked line");
        Assert.True(p.Any(x => { var (a, z) = Ends(x); return Off(a, Ends(t)) < 0.6f || Off(z, Ends(t)) < 0.6f; }), "the new trench doesn't reach the one 4 m off its end");
        s.Give(new Order(OrderKind.Stop, q.I)); s.Step();
        // A man picked alone: a foxhole, and nothing for his mates.
        var man = Enumerable.Range(q.First, q.Count).First(i => b[i].Able && b[i].Role == Role.Rifleman); var id = b[man].Id;
        s.Give(new Order(OrderKind.Entrench, q.I, Man: id)); Play(s, 3);
        var fox = War(s).Buildings.Where(x => x.FoxMan == id && !x.Ruin).ToArray(); Assert.Single(fox); Assert.True(MathF.Abs(s.Data.DigIn.Foxhole - fox[0].Long) < 0.01f, $"foxhole {fox[0].Long} m"); Assert.Empty(Dug(s, q));
        // No engineer: refused, nothing laid.
        var eng = Enumerable.Range(q.First, q.Count).First(i => b[i].Able && b[i].Role == Role.Engineer); Call(s, "Kill", eng, Vector3.UnitY, 0f, 0f, (ushort)0); s.Step();
        var (can, why) = s.CanEntrench(new Order(OrderKind.Entrench, q.I)); Assert.False(can); Assert.Equal("Needs the squad's engineer", why);
        s.Give(new Order(OrderKind.Entrench, q.I)); s.Step(); Assert.Empty(Dug(s, q));
    }

    /// <summary>Shift+E after a move waits in the queue and digs once there. A squad set crouched and given a one-click move walks crouched; left standing it runs upright; a forced
    /// move runs upright. Hold fire stays on through a move and an attack-move.</summary>
    [Fact]
    public void ShiftEWaitsStancesWalkAndHoldFireLasts()
    {
        using var s = NewWar(); var q = Rifles(s); var b = Bodies(s); var at = Middle(s, q); var away = at + new Vector2(25, 0);
        s.Give(new Order(OrderKind.Move, q.I, away.X, away.Y)); s.Give(new Order(OrderKind.Entrench, q.I, Then: true)); s.Step();
        Assert.Equal(1, q.QueueN); Assert.Empty(Dug(s, q)); for (var i = 0; i < 20 * 60 && Dug(s, q).Length == 0; i++) s.Step(); Assert.NotEmpty(Dug(s, q));
        (int Crouched, int Running) Walking() { int c = 0, r = 0; for (var i = 0; i < q.Count; i++) { ref var m = ref b[q.First + i]; if (!m.Able) continue; if (m.Act == Act.Walk && m.Pose == BodyPose.Crouch) c++; if (m.Act == Act.Run && m.Pose == BodyPose.Stand) r++; } return (c, r); }
        s.Give(new Order(OrderKind.Stance, q.I, What: 1)); s.Give(new Order(OrderKind.Move, q.I, at.X, at.Y)); Play(s, 1.5f); var (c1, r1) = Walking(); Assert.True(c1 > q.Able / 2 && r1 == 0, $"set crouched: {c1} crouch-walk, {r1} run");
        s.Give(new Order(OrderKind.Move, q.I, away.X, away.Y, Force: true)); Play(s, 1.5f); var (c2, r2) = Walking(); Assert.True(c2 == 0 && r2 > q.Able / 2, $"forced: {c2} crouch-walk, {r2} run");
        s.Give(new Order(OrderKind.Stance, q.I, What: 0)); s.Give(new Order(OrderKind.Move, q.I, at.X, at.Y)); Play(s, 1.5f); var (c3, r3) = Walking(); Assert.True(c3 == 0 && r3 > q.Able / 2, $"standing: {c3} crouch-walk, {r3} run");
        s.Give(new Order(OrderKind.HoldFire, q.I, What: 1)); s.Give(new Order(OrderKind.Move, q.I, away.X, away.Y)); Play(s, 2); s.Give(new Order(OrderKind.Attack, q.I, at.X, at.Y)); Play(s, 2);
        Assert.True(s.ManHoldsFire(b[Enumerable.Range(q.First, q.Count).First(i => b[i].Able)].Id), "Hold fire was dropped by a move"); var g = new GroupInfo[64]; var n = s.CopyGroups(g); Assert.True(g.Take(n).First(x => x.Number == q.I).HoldFire);
    }

    /// <summary>The owner's bug: three Shift-queued build orders for an Engineer team ran to the last. Now the first is taken now and the others in turn, first to last.</summary>
    [Fact]
    public void ThreeShiftQueuedEngineerJobsRunFirstToLast()
    {
        using var s = NewWar(1); var e = Squads(s).First(x => x.Able > 0 && x.Trade == Trade.Engineers); var at = Middle(s, e); var kind = WarTests.Kind(s, "trench_line"); var w = War(s);
        int Line(float dx, bool then) { var n = w.NextNumber; s.Give(new Order(OrderKind.Build, e.I, at.X + dx, at.Y + 6, at.X + dx, at.Y + 14, kind, Then: then)); return n; }
        var a = Line(-8, false); var b2 = Line(0, true); var c = Line(8, true); s.Step();
        Assert.Equal(a, e.Site); Assert.Equal(2, e.QueueN); Assert.Equal(b2, e.Queue[0].What); Assert.Equal(c, e.Queue[1].What);
        Structure Of(int n) => w.Buildings.First(x => x.Number == n);
        Of(a).Built = 1; for (var i = 0; i < 40 && e.Site != b2; i++) s.Step(); Assert.Equal(b2, e.Site);
        Of(b2).Built = 1; for (var i = 0; i < 40 && e.Site != c; i++) s.Step(); Assert.Equal(c, e.Site); Assert.Equal(0, e.QueueN);
        Line(-16, true); Line(-24, true); s.Step(); Assert.Equal(2, e.QueueN); var g = Line(-32, false); s.Step(); Assert.Equal(g, e.Site); Assert.Equal(0, e.QueueN); // review: a plain order replaces what waited
    }

    /// <summary>The data: war.json digIn and tactics.json poses.pace load, and each number has its settings line (no fault names them); the old automatic keys are gone.</summary>
    [Fact]
    public void TheDataAndItsSettingsLines()
    {
        var d = BattleData.Load(); Assert.Equal(38, d.DigIn.ManMetre); Assert.Equal(2, d.DigIn.Foxhole); Assert.NotNull(d.Poses.Pace); Assert.True(d.Poses.Pace!.Crouch is > 0 and < 1 && d.Poses.Pace.Prone is > 0 and < 1);
        var n = BattleNumbers.Own(3000, 300); var mine = n.Faults.Where(f => f.Contains("digIn") || f.Contains("poses")).ToList(); Assert.True(mine.Count == 0, string.Join("; ", mine));
        foreach (var key in new[] { "war.digIn.manMetre", "war.digIn.ringSide", "war.digIn.joinTurn", "war.digIn.joinNear", "war.digIn.most", "war.digIn.foxhole", "tactics.poses.pace.crouch", "tactics.poses.pace.prone" })
            Assert.True(n.All.Any(x => x.Key == key), $"no settings line for {key}");
        Assert.DoesNotContain(n.All, x => x.Key is "war.digIn.perFoxhole" or "war.digIn.joinAfter" or "war.digIn.after" or "war.digIn.deepen");
    }
}
