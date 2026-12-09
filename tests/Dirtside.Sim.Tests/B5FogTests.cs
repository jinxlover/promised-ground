using System.Numerics;
using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>Build 5, track fog (items 14 and 36): only what our side has seen is drawn, the moving heave, bugs coming up out of a hole. Does-it-break checks only; how it looks is the
/// owner's to see. Each was seen failing once with its part broken on purpose (docs/reports/b5-fog.md).</summary>
public class B5FogTests
{
    private static readonly WarSetup Small = new(Half: 1500, Apart: 1200, Squads: 1, Bugs: 600);
    private static BattleData With(params (string, float)[] changed) => BattleNumbers.Own(0, 0).Make(changed.ToDictionary(c => c.Item1, c => c.Item2));
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static object Field(object o, string name) => o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object?[] args) => o.GetType().GetMethod(name, Any)!.Invoke(o, args);
    private static Sight SightOf(BattleSim s) => ((WarState)Field(s, "_w")).Sight;
    private static Tunnel First(BattleSim s) => ((HiveMind)Field(s, "_hive")).Tunnels.First(t => t.State != 0);

    /// <summary>A small war and a tunnel from a nest of the Hive that comes up beneath our one squad (as B4TunnelTests). Fast digging, no seat delay.</summary>
    private static (BattleSim S, Household H) Tunnel(float speed = 10)
    {
        var s = BattleSim.NewWar(5, Small, With(("hive.hive.tunnel.speed", speed), ("hive.hive.delay", 0), ("hive.hive.tunnel.underChance", 1))); s.Step();
        var hive = (HiveMind)Field(s, "_hive"); var h = ((Household[])Field(s, "_houses")).First(x => x.Used > 0 && x.Able > 0 && hive.PlaceOf[x.I] >= 0); var q = ((Squad[])Field(s, "_squads")).First(x => x.Used > 0 && x.Able > 0 && x.Trade == Trade.Soldiers);
        Call(s, "Learnt", Lesson.Beneath, "Coming up beneath"); Call(s, "Spotted", q.X, q.Z, 10, false, 0);
        Assert.True((bool)Call(s, "TunnelFor", h.X, h.Z, q.X, q.Z)!, "no tunnel was begun"); return (s, h);
    }

    /// <summary>Item 36: every second while the head digs, a heave stands at the head in CopyHeaves where somebody of ours watches the ground, and none where nobody does.</summary>
    [Fact]
    public void ATunnelHeavesAtItsHeadOnlyWhereWatched()
    {
        var (s, _) = Tunnel(); using var _s = s; var sight = SightOf(s); var into = new HeaveView[32]; int watched = 0, unwatched = 0;
        for (var i = 0; i < 20 * 300 && First(s).State is 6 or 1; i++)
        {
            s.Step(); if (s.Tick % 20 != 5 || First(s).State != 1) continue; var t = First(s); var n = s.CopyHeaves(into);
            if (sight.Watched(t.X, t.Z)) { watched++; Assert.True(n > 0 && into[..n].Any(h => MathF.Abs(h.X - t.X) < 0.5f && MathF.Abs(h.Z - t.Z) < 0.5f && h.Size > 0 && float.IsFinite(h.Direction)), $"tick {s.Tick}: no heave at the head ({t.X:F0}, {t.Z:F0}) under watched ground"); }
            else { unwatched++; Assert.True(n == 0, $"tick {s.Tick}: a heave under ground nobody watches"); }
        }
        Assert.True(watched > 0 && unwatched > 0, $"the head was watched {watched} s and unwatched {unwatched} s: both must happen");
    }

    /// <summary>Review (owner: the heave is look only): while the head waits under the hole the ground there never rises; the bulge is in CopyHeaves instead.</summary>
    [Fact]
    public void TheHeaveBeforeAHoleNeverRaisesTheGround()
    {
        var (s, _) = Tunnel(); using var _s = s; s.ShowAll = true; for (var i = 0; i < 20 * 400 && First(s).State != 2; i++) s.Step(); Assert.Equal(2, First(s).State);
        var g = (Footing)Field(s, "_g"); var t = First(s); var was = g.Walk(t.HoleX, t.HoleZ); var into = new HeaveView[32]; var bulged = false;
        for (var i = 0; i < 20 * 30 && First(s).State == 2; i++) { s.Step(); Assert.True(g.Walk(t.HoleX, t.HoleZ) <= was + 0.01f, $"tick {s.Tick}: the ground at the hole rose from {was:F2} to {g.Walk(t.HoleX, t.HoleZ):F2}"); var n = s.CopyHeaves(into); bulged |= into[..n].Any(h => MathF.Abs(h.X - t.HoleX) < 0.5f && MathF.Abs(h.Z - t.HoleZ) < 0.5f); }
        Assert.True(bulged, "no heave was listed over the waiting head");
    }

    /// <summary>Item 36: the bugs of a hole come up one after another, never two the same tick, each rising out of the ground (Lift below it, going up) before it walks out; none in a building.
    /// v0.1.2 (bugs W1): the Tunnel bug's pair stands; the nest is sent past the far hole, goes in at the first and comes up out of the far one.</summary>
    [Fact]
    public void BugsPourOutOfAHoleOneByOneRising()
    {
        var (s, h) = Tunnel(); using var _s = s; s.ShowAll = true; for (var i = 0; i < 20 * 400 && First(s).State != 3; i++) s.Step(); Assert.Equal(3, First(s).State);
        var t = First(s); float dx = t.HoleX - t.StartX, dz = t.HoleZ - t.StartZ, l = MathF.Max(1, MathF.Sqrt(dx * dx + dz * dz)); Call(s, "GiveNest", h, new Order(OrderKind.Move, 0, t.HoleX + dx / l * 150, t.HoleZ + dz / l * 150));
        var bodies = (Body[])Field(s, "_b"); var g = (Footing)Field(s, "_g"); var first = new Dictionary<int, long>(); var lift = new Dictionary<int, float>(); var rose = 0; var gone = new HashSet<int>(); var seen = new HashSet<int>();
        for (var i = 0; i < 20 * 120; i++)
        {
            s.Step(); var outNow = 0; var now = new HashSet<int>();
            foreach (ref readonly var v in s.Bodies)
            {
                if (v.Side != Side.Bugs || !Owned(v.Id, h)) continue; now.Add(v.Id); if (gone.Contains(v.Id) && !first.ContainsKey(v.Id)) { first[v.Id] = s.Tick; outNow++; Assert.True(v.Lift < -0.2f, $"bug {v.Id} came up standing (Lift {v.Lift:F2})"); Assert.False(g.Stuck((float)v.X, (float)v.Z), $"bug {v.Id} came up inside a building"); }
                if (v.Act == Act.Emerge && lift.TryGetValue(v.Id, out var was) && v.Lift < was - 1e-4f) Assert.Fail($"bug {v.Id} sank while coming up ({was:F2} to {v.Lift:F2})");
                if (first.ContainsKey(v.Id) && lift.TryGetValue(v.Id, out var before) && before < -0.05f && v.Lift >= -0.01f) rose++; lift[v.Id] = v.Lift;
            }
            foreach (var id in seen) if (!now.Contains(id) && bodies[id & 0xFFFF].Gone && bodies[id & 0xFFFF].Act != Act.Dead) { gone.Add(id); lift.Remove(id); } seen = now;
            Assert.True(outNow <= 1, $"tick {s.Tick}: {outNow} bugs came up at once");
        }
        Assert.True(first.Count >= 40, $"only {first.Count} bugs came out"); Assert.True(rose >= first.Count / 2, $"only {rose} of {first.Count} were seen to rise to the ground");
        bool Owned(int id, Household nest) { var i = id & 0xFFFF; return i >= nest.First && i < nest.First + nest.Count && bodies[i].Id == id; }
    }

    /// <summary>Item 14: the Hive never seen is not in the view; once seen it stays as seen after sight leaves, even ruined meanwhile. A bug killed where nobody watches is not drawn; once seen
    /// dead and carried off out of sight it stays where it was seen. Happenings of a bug nobody watches are hidden. Bugs walking where nobody watches leave their wear only once we look.</summary>
    [Fact]
    public void OnlyWhatWasSeenIsDrawn()
    {
        using var s = BattleSim.NewWar(5, Small, With()); s.Do(new Cheat(CheatKind.CommandBugs, 1)); s.Step(); var w = (WarState)Field(s, "_w"); var hive = w.Hive; var all = new BuildingNow[2048];
        bool InView(int number) { var n = s.CopyBuildings(all); return all[..n].Any(b => b.Number == number); }
        Assert.False(sight(hive.X, hive.Z), "the Hive is watched at the start"); Assert.False(InView(hive.Number), "the Hive is in the view before anybody saw it"); Assert.DoesNotContain(s.Places.ToArray(), p => p.Id == hive.Number && p.Side == Side.Bugs);

        // A bug killed out of sight.
        var bodies = (Body[])Field(s, "_b"); var k = Array.FindIndex(bodies, b => b.Side == Side.Bugs && b.Able && !sight(b.X, b.Z)); var id = bodies[k].Id; Call(s, "Kill", k, Vector3.Zero, 0f, 0f, (ushort)0); s.Step();
        Assert.DoesNotContain(s.Bodies.ToArray(), v => v.Id == id);
        Assert.True(s.Hides(new Happening(HappeningKind.Hit, 0, id, -1, 255, bodies[k].X, bodies[k].Z, 0, default, 0.5f)), "a hit on a bug nobody watches was not hidden");
        Assert.True(s.Hides(new Happening(HappeningKind.Heave, 0, -1, -1, 0, hive.X, hive.Z, 0, default, 3)), "a heave nobody watches was not hidden");

        // Bugs walking out of sight leave their wear waiting.
        var earth = s.Earth; var walker = Array.FindIndex(bodies, b => b.Side == Side.Bugs && b.Able && !sight(b.X, b.Z)); bodies[walker].VX = 3; var waiting = s.TreadsWaiting; Call(s, "Treads", earth, walker); Assert.Equal(waiting + 1, s.TreadsWaiting);

        // A listening post by the Hive: it is seen, with its dead and the walker's wear.
        bodies[k].X = hive.X + 40; bodies[k].Z = hive.Z + 40; bodies[walker].X = hive.X + 60; bodies[walker].Z = hive.Z; Call(s, "Pend", hive.X + 60, hive.Z, 1f);
        var post = (Structure)Call(s, "Place", WarTests.Kind(s, "listening_post"), hive.X + 120, hive.Z + 120, 0f, 1f)!; for (var i = 0; i < 12; i++) s.Step();
        Assert.True(InView(hive.Number), "the Hive was watched but is not in the view"); Assert.Contains(s.Bodies.ToArray(), v => v.Id == id); Assert.True(s.TreadsWaiting <= waiting, "the wear under a watched place was not laid");
        s.Building(hive.Number, out var seen); Assert.False(seen.LastSeen);

        // Sight leaves; meanwhile the Hive is ruined and the dead carried off.
        post.Ruin = true; post.Built = 0; for (var i = 0; i < 12; i++) s.Step(); Assert.False(sight(hive.X, hive.Z), "the Hive is still watched");
        hive.Ruin = true; hive.Hp = 0; bodies[k].X = hive.X + 900; bodies[k].Z = hive.Z - 900; for (var i = 0; i < 12; i++) s.Step();
        var n = s.CopyBuildings(all); var now = all[..n].First(b => b.Number == hive.Number); Assert.False(now.Ruin, "the Hive was ruined out of sight and the view shows it"); Assert.True(now.LastSeen && now.Built >= 1 && now.Health > 0);
        Assert.Contains(s.Places.ToArray(), p => p.Id == hive.Number && p.Health > 0);
        var dead = s.Bodies.ToArray().First(v => v.Id == id); Assert.True(MathF.Abs((float)dead.X - (hive.X + 40)) < 1 && MathF.Abs((float)dead.Z - (hive.Z + 40)) < 1, $"the dead bug is drawn at ({dead.X:F0}, {dead.Z:F0}), not where it was last seen");
        s.ShowAll = true; s.Step(); Assert.Contains(s.Places.ToArray(), p => p.Id == hive.Number && p.Health == 0);
        bool sight(float x, float z) => SightOf(s).Watched(x, z);
    }
}
