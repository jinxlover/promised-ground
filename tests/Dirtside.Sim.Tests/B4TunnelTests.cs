using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;
using Dirtside.Sim.Save;

namespace Dirtside.Sim.Tests;

/// <summary>Build 4, item 9: bug tunnels and bug holes (track tunnels; v0.1.2 bugs W1: a Tunnel bug digs them, V012BugTests checks the pairs). Does-it-break checks only; how it plays is the owner's to see. Each was seen failing once (docs/reports/b4-tunnels.md).</summary>
public class B4TunnelTests : IDisposable
{
    private static readonly WarSetup Small = new(Half: 1500, Apart: 1200, Squads: 1, Bugs: 600);
    private static BattleData With(params (string, float)[] changed) => BattleNumbers.Own(0, 0).Make(changed.ToDictionary(c => c.Item1, c => c.Item2));
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static object Field(object o, string name) => o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, object?[] args) => o.GetType().GetMethod(name, Any)!.Invoke(o, args);
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "dirtside tunnel tests", Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }

    /// <summary>A small war, a nest of the Hive, our one squad (seen by the Hive just now), and a tunnel from where the nest stands towards the squad. Fast digging, no seat delay.</summary>
    private static (BattleSim S, Household H, Squad Q) Ready(bool beneath)
    {
        var s = BattleSim.NewWar(5, Small, With(("hive.hive.tunnel.speed", 10), ("hive.hive.delay", 0), ("hive.hive.tunnel.underChance", beneath ? 1 : 0))); s.Step();
        var hive = (HiveMind)Field(s, "_hive"); var h = ((Household[])Field(s, "_houses")).First(x => x.Used > 0 && x.Able > 0 && hive.PlaceOf[x.I] >= 0); var q = ((Squad[])Field(s, "_squads")).First(x => x.Used > 0 && x.Able > 0 && x.Trade == Trade.Soldiers);
        if (beneath) Call(s, "Learnt", [Lesson.Beneath, "Coming up beneath"]); Call(s, "Spotted", [q.X, q.Z, 10, false, 0]);
        Assert.True((bool)Call(s, "TunnelFor", [h.X, h.Z, q.X, q.Z])!, "no tunnel was begun"); return (s, h, q); // v0.1.2 (bugs W1): a Tunnel bug of the Hive digs it
    }

    private static Tunnel First(BattleSim s) => ((HiveMind)Field(s, "_hive")).Tunnels.First(t => t.State != 0);
    private static void StepUntil(BattleSim s, Func<bool> done, int most) { for (var i = 0; i < most && !done(); i++) s.Step(); Assert.True(done(), "it never got there"); }

    /// <summary>Before "beneath" the hole comes up outside the longest small-arms reach (plus tunnel.outside) from our men; after it, right beside one of them.</summary>
    [Fact]
    public void ATunnelComesUpOutsideReachBeforeBeneathAndUnderTroopsAfter()
    {
        {
            var (s, _, q) = Ready(false); using var _s = s; StepUntil(s, () => First(s).State is 2 or 3, 20 * 400); var t = First(s);
            var d = MathF.Sqrt((t.HoleX - q.X) * (t.HoleX - q.X) + (t.HoleZ - q.Z) * (t.HoleZ - q.Z)); var least = s.Data.Marksman.Most + s.Data.Hive.Tunnel!.Outside;
            Assert.True(d >= least - 12, $"came up {d:F0} m from our men; it should keep {least:F0} m off");
        }
        {
            var (s, _, _) = Ready(true); using var _s = s; StepUntil(s, () => First(s).State is 2 or 3, 20 * 400); var t = First(s); Assert.True(t.Under);
            var bodies = (Body[])Field(s, "_b"); var near = float.MaxValue; for (var i = 0; i < bodies.Length; i++) if (bodies[i].Side == Side.Humans && bodies[i].Able) near = MathF.Min(near, MathF.Sqrt((bodies[i].X - t.HoleX) * (bodies[i].X - t.HoleX) + (bodies[i].Z - t.HoleZ) * (bodies[i].Z - t.HoleZ)));
            Assert.True(near <= s.Data.Hive.Tunnel!.OpenWithin + 4, $"came up {near:F0} m from the nearest man");
        }
    }

    /// <summary>Saved while the head digs: loaded, the same tunnel goes on, its nest still held below, and it still opens.</summary>
    [Fact]
    public void ASaveMidTunnelLoadsTheSameTunnel()
    {
        var (s, h, _) = Ready(false); using var _s = s; StepUntil(s, () => First(s).State == 1 && First(s).Dug > 30, 20 * 120); var then = First(s);
        Directory.CreateDirectory(_folder); var file = Path.Combine(_folder, "tunnel.war"); WarSave.Take(s, new SaveInfo("test", "own", new DateTime(2026, 12, 5), 1, "", "test")).Write(file);
        using var l = WarSave.Load(file); Assert.Equal(then, First(l)); var bodies = (Body[])Field(l, "_b"); Assert.True(bodies[then.Bier].Gone && bodies[then.Bier].Under < 0, "the Tunnel bug is not underground"); // v0.1.2: the Tunnel bug digs, its nest stays above
        StepUntil(l, () => First(l).State is 2 or 3, 20 * 400);
    }

    /// <summary>Hits from the guns' crews (shells from kilometres back) don't push the reach it believes we have out; a rifleman's hit from as far does (review, b4-tunnels).</summary>
    [Fact]
    public void ShellsFromTheGunsDoNotPushTheKnownReachOut()
    {
        var s = BattleSim.NewWar(5, Small, With()); using var _s = s; s.Step();
        var hive = (HiveMind)Field(s, "_hive"); var h = ((Household[])Field(s, "_houses")).First(x => x.Used > 0 && x.Able > 0 && hive.PlaceOf[x.I] >= 0);
        var bodies = (Body[])Field(s, "_b"); var by = Array.FindIndex(bodies, b => b.Side == Side.Humans && b.Able); var keep = bodies[by];
        bodies[by].X = h.X + 2500; bodies[by].Z = h.Z; bodies[by].Role = Role.Crew; Call(s, "Stung", [h, by]);
        Assert.True(hive.ReachAt.Length == 0 || hive.ReachAt.Max() == 0, $"a gun crew's hit made the known reach {(hive.ReachAt.Length == 0 ? 0 : hive.ReachAt.Max()):F0} m");
        bodies[by].Role = Role.Rifleman; Call(s, "Stung", [h, by]); Assert.True(hive.ReachAt.Max() > 2000, "a rifleman's hit from 2500 m was not recorded"); bodies[by] = keep;
    }
}
