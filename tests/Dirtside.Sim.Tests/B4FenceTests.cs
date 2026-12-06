using System.Numerics;
using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>Build 4, item 9's counter (track fence): the sonic fence on power. Does-it-break checks only; how it plays is the owner's to see. Each was seen failing once (docs/reports/b4-fence.md).</summary>
public class B4FenceTests
{
    private static readonly WarSetup Small = new(Half: 1500, Apart: 1200, Squads: 1, Bugs: 600);
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static object Field(object o, string name) => o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object?[] args) => o.GetType().GetMethod(name, Any)!.Invoke(o, args);
    private static BattleData With(params (string, float)[] changed) => BattleNumbers.Own(0, 0).Make(changed.ToDictionary(c => c.Item1, c => c.Item2));
    private static int Kind(BattleSim s, string name) => s.Data.Buildings.ToList().FindIndex(k => k.Name == name);
    private static WarState War(BattleSim s) => (WarState)Field(s, "_w");
    private static Structure Place(BattleSim s, string kind, float x, float z, float yaw = 0) => (Structure)Call(s, "Place", Kind(s, kind), x, z, yaw, 1f)!;

    /// <summary>A pump, a boiler with coal and a steam engine at (x, z), and a small pole beside the engine: the start of a grid.</summary>
    private static Vector2 Plant(BattleSim s, float x, float z)
    {
        Place(s, "offshore_pump", x, z); var boiler = Place(s, "boiler", x + 3, z); boiler.Has[(int)Good.Coal] = 400; Place(s, "steam_engine", x + 7.25f, z); var at = new Vector2(x + 7.25f, z + 5); Pole(s, at); return at;
    }
    private static void Pole(BattleSim s, Vector2 at) => Call(s, "AddPole", Kind(s, "small_pole"), at.X, at.Y, 1f);
    /// <summary>Small poles every 10 m from a to b (both ends): one grid, a supply square round each.</summary>
    private static void Poles(BattleSim s, Vector2 a, Vector2 b) { var n = Math.Max(1, (int)MathF.Ceiling(Vector2.Distance(a, b) / 10)); for (var k = 0; k <= n; k++) Pole(s, Vector2.Lerp(a, b, (float)k / n)); }
    /// <summary>A standing fence from a to b.</summary>
    private static Structure Fence(BattleSim s, Vector2 a, Vector2 b) { var d = b - a; var f = Place(s, "sonic_fence", (a.X + b.X) / 2, (a.Y + b.Y) / 2, MathF.Atan2(d.X, d.Y)); f.Long = d.Length(); return f; }

    /// <summary>A small war; the Hive's nest and our squad; "beneath" learnt, so its tunnel heads for the squad. Fast digging, no seat delay. It doesn't hear the posts from afar
    /// (tunnel.heard 0), so its head runs into the fence unknowing and must feel its way round (BandBlocks).</summary>
    private static (BattleSim S, Household H, Squad Q) Ready()
    {
        var s = BattleSim.NewWar(5, Small, With(("hive.hive.tunnel.speed", 10), ("hive.hive.delay", 0), ("hive.hive.tunnel.underChance", 1), ("hive.hive.tunnel.heard", 0), ("war.fence.kw", 10))); s.Step();
        var hive = (HiveMind)Field(s, "_hive"); var h = ((Household[])Field(s, "_houses")).First(x => x.Used > 0 && x.Able > 0 && hive.PlaceOf[x.I] >= 0); var q = ((Squad[])Field(s, "_squads")).First(x => x.Used > 0 && x.Able > 0 && x.Trade == Trade.Soldiers);
        Call(s, "Learnt", Lesson.Beneath, "Coming up beneath"); return (s, h, q);
    }
    private static void Dig(BattleSim s, Household h, Squad q) { Call(s, "Spotted", q.X, q.Z, 10, false); Assert.True((bool)Call(s, "DigTunnel", h, -1, h.X, h.Z, q.X, q.Z, -1)!, "no tunnel was begun"); }
    private static Tunnel First(BattleSim s) => ((HiveMind)Field(s, "_hive")).Tunnels.First(t => t.State != 0);
    /// <summary>Steps until the tunnel opens; the least distance its head (while digging) came to any working band.</summary>
    private static float DigThrough(BattleSim s)
    {
        var f = War(s).Fence; var least = float.MaxValue;
        for (var i = 0; i < 20 * 400 && First(s).State is not (2 or 3); i++)
        {
            s.Step(); var t = First(s); if (t.State != 1) continue;
            for (var k = 0; k < f.Count; k++) if (f.Bands[k].Working) least = MathF.Min(least, BattleSim.SegmentGap(t.X, t.Z, t.X, t.Z, f.Bands[k].AX, f.Bands[k].AZ, f.Bands[k].BX, f.Bands[k].BZ));
        }
        Assert.True(First(s).State is 2 or 3, "the tunnel never came up"); return least;
    }

    /// <summary>A working fence lies across the straight way from the nest to our squad: the tunnel never goes under its band, it goes round, and still comes up by the squad.</summary>
    [Fact]
    public void ATunnelsWayAcrossAWorkingBandIsBentRoundIt()
    {
        var (s, h, q) = Ready(); using var _s = s; var me = new Vector2(q.X, q.Z); var u = Vector2.Normalize(new Vector2(h.X, h.Z) - me); var across = new Vector2(-u.Y, u.X);
        var mid = me + u * 90; Vector2 a = mid - across * 100, b = mid + across * 100; var plant = Plant(s, a.X - across.X * 20 + u.X * 10, a.Y - across.Y * 20 + u.Y * 10); Poles(s, plant, a); Poles(s, a, b); Fence(s, a, b);
        for (var i = 0; i < 40; i++) s.Step(); var f = War(s).Fence; Assert.Equal(5, f.Count); for (var k = 0; k < f.Count; k++) Assert.True(f.Bands[k].Working, $"band {k} doesn't work");
        Dig(s, h, q); var least = DigThrough(s); var half = s.Data.Fence.BandHalf; Assert.True(least >= half - 0.6f, $"the head came {least:F1} m from the fence, inside its {half} m band");
        var t = First(s); Assert.True(Vector2.Distance(new(t.HoleX, t.HoleZ), me) < 60, $"it came up {Vector2.Distance(new(t.HoleX, t.HoleZ), me):F0} m from the squad: it didn't go round");
    }

    /// <summary>A closed ring of fence round our squad: the tunnel never gets in, and it comes up outside the ring's band.</summary>
    [Fact]
    public void AClosedRingMakesItComeUpOutside()
    {
        var (s, h, q) = Ready(); using var _s = s; var me = new Vector2(q.X, q.Z); const float r = 80; Vector2[] c = [me + new Vector2(-r, -r), me + new Vector2(r, -r), me + new Vector2(r, r), me + new Vector2(-r, r)];
        var plant = Plant(s, me.X - r - 40, me.Y - r - 10); Poles(s, plant, c[0]); for (var k = 0; k < 4; k++) { Poles(s, c[k], c[(k + 1) % 4]); Fence(s, c[k], c[(k + 1) % 4]); }
        for (var i = 0; i < 40; i++) s.Step(); var f = War(s).Fence; Assert.Equal(16, f.Count); for (var k = 0; k < f.Count; k++) Assert.True(f.Bands[k].Working, $"band {k} doesn't work");
        Dig(s, h, q); var least = DigThrough(s); var half = s.Data.Fence.BandHalf; Assert.True(least >= half - 0.6f, $"the head came {least:F1} m from the ring, inside its {half} m band");
        var t = First(s); var off = MathF.Max(MathF.Abs(t.HoleX - me.X), MathF.Abs(t.HoleZ - me.Y)); var gap = float.MaxValue; for (var k = 0; k < 4; k++) gap = MathF.Min(gap, BattleSim.SegmentGap(t.HoleX, t.HoleZ, t.HoleX, t.HoleZ, c[k].X, c[k].Y, c[(k + 1) % 4].X, c[(k + 1) % 4].Y));
        Assert.True(off > r && gap >= half - 1, $"it came up {off:F0} m out from the squad and {gap:F0} m from the ring ({r} m out, band {half} m)");
    }

    /// <summary>A post without power doesn't thump and opens its two stretches: no band there, nothing blocked; a pole beside it closes the gap. The fence's steps allocate nothing.</summary>
    [Fact]
    public void AnUnpoweredPostOpensAGap()
    {
        using var s = BattleSim.NewWar(5, new WarSetup(Half: 600, Apart: 600, Squads: 1, Bugs: 200), With(("war.fence.kw", 10))); var w = War(s); float x = w.Ship.X - 150, z = w.Ship.Z + 150;
        Vector2 a = new(x, z), b = new(x + 80, z), off = new(0, 10); var plant = Plant(s, x - 30, z + 10); Poles(s, plant, a + off); Poles(s, a + off, b + off); Pole(s, a); Pole(s, b); // poles beside the ends only
        Fence(s, a, b); for (var i = 0; i < 40; i++) s.Step(); var f = w.Fence;
        Assert.Equal(3, f.PostN); Assert.True(f.Posts[0].Works && f.Posts[2].Works, "the end posts have no power"); Assert.False(f.Posts[1].Works, "the middle post works without a pole");
        Assert.True(f.Count == 2 && !f.Bands[0].Working && !f.Bands[1].Working, "a stretch beside the unpowered post still holds");
        Assert.False((bool)Call(s, "BandBlocks", x + 20, z - 60, x + 20, z + 60)!, "the gap blocks a tunnel");
        var thumps = new int[3]; for (var i = 0; i < 100; i++) { s.Step(); foreach (var e in s.Happenings) if (e.Kind == HappeningKind.Thump) thumps[e.What]++; }
        Assert.True(thumps[0] > 0 && thumps[2] > 0 && thumps[1] == 0, $"thumps by post: {thumps[0]}, {thumps[1]}, {thumps[2]}");
        Pole(s, new Vector2(x + 40, z + 3)); for (var i = 0; i < 40; i++) s.Step();
        Assert.True(f.Posts[1].Works && f.Bands[0].Working && f.Bands[1].Working, "a pole beside the middle post didn't close the gap"); Assert.True((bool)Call(s, "BandBlocks", x + 20, z - 60, x + 20, z + 60)!, "a working band doesn't block");
        var form = s.GetType().GetMethod("FormFence", Any)!.CreateDelegate<Action>(s); var beat = s.GetType().GetMethod("Thumps", Any)!.CreateDelegate<Action>(s); form(); beat();
        var before = GC.GetAllocatedBytesForCurrentThread(); for (var i = 0; i < 50; i++) { form(); beat(); } var made = GC.GetAllocatedBytesForCurrentThread() - before; Assert.True(made == 0, $"50 fence steps allocated {made} bytes");
    }
    /// <summary>Review: a fence that bends (an L) across the way, the head just outside its band (as after it felt the thumping). The Hive knows it; the way it plans follows it
    /// on the head's side round the bend and round the end, no leg through a band. Seen failing without the turning point at the bend (a leg cut the band at the corner).</summary>
    [Fact]
    public void AWayRoundABentFenceKeepsOutOfItsBands()
    {
        var (s, _, q) = Ready(); using var _s = s; var me = new Vector2(q.X, q.Z); var u = new Vector2(1, 0); var across = new Vector2(0, 1);
        var mid = me + u * 90; Vector2 a = mid - across * 100, b = mid + across * 60, c = b - u * 60; var plant = Plant(s, a.X + 10, a.Y - 20);
        Poles(s, plant, a); Poles(s, a, b); Poles(s, b, c); var f1 = Fence(s, a, b); var f2 = Fence(s, b, c);
        for (var i = 0; i < 40; i++) s.Step(); var f = War(s).Fence; Assert.Equal(6, f.Count); for (var k = 0; k < f.Count; k++) Assert.True(f.Bands[k].Working, $"band {k} doesn't work");
        Call(s, "Know", f1); Call(s, "Know", f2); var hive = (HiveMind)Field(s, "_hive"); var start = me + u * 120;
        object?[] args = [new Tunnel { Under = true }, 0, start.X, start.Y, me.X, me.Y]; s.GetType().GetMethod("PlanTunnel", Any)!.Invoke(s, args); var t = (Tunnel)args[0]!;
        float px = start.X, pz = start.Y, half = s.Data.Fence.BandHalf; Assert.True(t.Ways >= 3, $"only {t.Ways} turning points: it didn't go round");
        for (var w = 0; w < t.Ways; w++)
        {
            float wx = hive.TunnelWayX[w], wz = hive.TunnelWayZ[w];
            for (var k = 0; k < f.Count; k++) { var gap = BattleSim.SegmentGap(px, pz, wx, wz, f.Bands[k].AX, f.Bands[k].AZ, f.Bands[k].BX, f.Bands[k].BZ); Assert.True(gap >= half - 0.5f, $"leg {w} of {t.Ways} comes {gap:F1} m from band {k}"); }
            px = wx; pz = wz;
        }
    }
}
