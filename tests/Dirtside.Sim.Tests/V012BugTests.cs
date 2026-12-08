using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>v0.1.2, track bugs (wave 1): does-it-crash-or-break checks only; how it plays is the owner's to see. Each was seen failing once (docs/reports/v012-bugs.md).</summary>
public class V012BugTests
{
    private static readonly WarSetup Small = new(Half: 1500, Apart: 1200, Squads: 1, Bugs: 600);
    private static BattleData With(params (string, float)[] changed) => BattleNumbers.Own(0, 0).Make(changed.ToDictionary(c => c.Item1, c => c.Item2));
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static object Field(object o, string name) => o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object?[] args) => o.GetType().GetMethod(name, Any)!.Invoke(o, args);
    private static object Prop(object o, string name) => o.GetType().GetProperty(name, Any)!.GetValue(o)!;
    private static HiveMind Mind(BattleSim s) => (HiveMind)Field(s, "_hive");
    private static Household[] Houses(BattleSim s) => (Household[])Field(s, "_houses");
    private static Body[] Bodies(BattleSim s) => (Body[])Field(s, "_b");
    private static WarState War(BattleSim s) => (WarState)Field(s, "_w");
    private static int Known(BattleSim s) => (int)Call(s, "MindSquares")! + (int)Call(s, "MindBuildings")!;

    /// <summary>A nest of the Hive's own place with a Psybug to spare, standing outside the (shrunk) Hive circle.</summary>
    private static Household Sender(BattleSim s)
    {
        var w = War(s); var link = s.Data.Hive.Link;
        var b = Bodies(s); var info = string.Join("; ", Houses(s).Where(h => h.Used > 0).Select(h => $"n{h.I} able {h.Able} place {Mind(s).PlaceOf[h.I]} beadles {Enumerable.Range(h.First, h.Used).Count(i => b[i].Role == Role.Beadle && b[i].Able)} d {MathF.Sqrt((h.X - w.Hive.X) * (h.X - w.Hive.X) + (h.Z - w.Hive.Z) * (h.Z - w.Hive.Z)):F0}")); return Houses(s).FirstOrDefault(h => h.Used > 0 && h.Able > 0 && Mind(s).PlaceOf[h.I] == 0 && Enumerable.Range(h.First, h.Used).Count(i => b[i].Role == Role.Beadle && b[i].Able) >= 2 && (h.X - w.Hive.X) * (h.X - w.Hive.X) + (h.Z - w.Hive.Z) * (h.Z - w.Hive.Z) > link * link * 4) ?? throw new Exception(info);
    }

    /// <summary>A small war in which the Hive's circle is only 40 m once its nests are its own (every nest stands outside it), and no messenger runs by itself.</summary>
    private static BattleSim Quiet() { var s = BattleSim.NewWar(5, Small, With(("hive.hive.messenger.most", 0), ("hive.hive.delay", 0))); for (var t = 0; t < 40; t++) s.Step(); s.Data.Hive = s.Data.Hive with { Link = 40 }; return s; }

    /// <summary>The owner: no cheating. At the landing the Hive's own copy holds nothing; what a nest out in the field sees stays with it; the copy fills only on the tick its Psybug
    /// arrives. A messenger killed on the way: the copy stays empty.</summary>
    [Fact]
    public void TheHiveKnowsNothingUntilAMessengerArrives()
    {
        foreach (var killed in new[] { false, true })
        {
            using var s = Quiet(); Assert.Equal(0, Known(s)); var m = Mind(s); var w = War(s); var h = Sender(s);
            Call(s, "Spotted", w.Planet.ShipX, w.Planet.ShipZ, 5, false, -2 - h.I); for (var t = 0; t < 40; t++) s.Step(); Assert.Equal(0, Known(s));
            var runner = (int)Call(s, "Runner", h, false)!; Assert.True(runner >= 0, "no Psybug to spare");
            Assert.True((bool)Call(s, "Dispatch", runner, h.I, Messenger.News, -2 - h.I, -1, w.Hive.X, w.Hive.Z, false)!);
            if (killed) { var b = Bodies(s); b[runner].Act = Act.Dead; b[runner].Hp = 0; }
            var arrived = false;
            for (var t = 0; t < 20 * 400 && !arrived; t++)
            {
                var running = m.Messengers.Any(g => g.Kind == Messenger.News); s.Step(); var now = m.Messengers.Any(g => g.Kind == Messenger.News);
                if (Known(s) > 0) { Assert.False(killed, "a killed messenger's news reached the Hive"); Assert.True(running && !now, $"tick {s.Tick}: the Hive learnt something with no messenger arriving"); arrived = true; }
                if (killed && !now && t > 40) break;
            }
            if (killed) { Assert.Equal(0, Known(s)); Assert.All(m.Messengers, g => Assert.Equal(Messenger.None, g.Kind)); }
            else Assert.True(arrived, "the messenger never arrived");
        }
    }

    /// <summary>A messenger whose own nest dies while it runs ends cleanly: it delivers, finds nobody to go home to, and is a body of its own again (no slot left taken, no errand left).</summary>
    [Fact]
    public void AMessengerWhoseNestDiesMidRunEndsCleanly()
    {
        using var s = Quiet(); var m = Mind(s); var w = War(s); var h = Sender(s); var b = Bodies(s);
        var runner = (int)Call(s, "Runner", h, false)!; Assert.True((bool)Call(s, "Dispatch", runner, h.I, Messenger.News, -2 - h.I, -1, w.Hive.X, w.Hive.Z, false)!);
        for (var i = h.First; i < h.First + h.Count; i++) if (i != runner && b[i].Act != Act.Dead) { b[i].Act = Act.Dead; b[i].Hp = 0; b[i].Gone = true; }
        for (var t = 0; t < 20 * 400 && m.Messengers.Any(g => g.Kind != Messenger.None); t++) s.Step();
        Assert.All(m.Messengers, g => Assert.Equal(Messenger.None, g.Kind)); Assert.Equal(0, ((byte[])Field(s, "_errand"))[runner]); Assert.True(b[runner].Able, "the messenger died");
        for (var t = 0; t < 20 * 20; t++) s.Step(); // and the war goes on
    }

    /// <summary>A war with a pair of holes dug by a Tunnel bug from where its nest stands, 400 m out. Returns the nest and the tunnel's slot.</summary>
    private static (BattleSim S, Household H, int K) Pair(bool watch = true)
    {
        var s = BattleSim.NewWar(5, Small, With(("hive.hive.tunnel.speed", 20), ("hive.hive.delay", 0), ("hive.hive.tunnel.warn", 1), ("hive.hive.tunnel.underChance", 0), ("hive.hive.messenger.most", 0))); for (var t = 0; t < 40; t++) s.Step();
        s.ShowAll = true; var m = Mind(s); var b = Bodies(s); var h = Houses(s).First(x => x.Used > 0 && x.Able > 100 && m.PlaceOf[x.I] >= 0 && Enumerable.Range(x.First, x.Used).Any(i => b[i].Role == Role.Bier && b[i].Able));
        var bier = Enumerable.Range(h.First, h.Used).First(i => b[i].Role == Role.Bier && b[i].Able); var edge = War(s).Setup.Half - 200;
        float ax = Math.Clamp(b[bier].X + (b[bier].X < 0 ? 400 : -400), -edge, edge), az = b[bier].Z;
        Assert.True((bool)Call(s, "DigTunnel", bier, b[bier].X, b[bier].Z, ax, az, -1)!, "no tunnel was begun"); var k = Array.FindIndex(m.Tunnels, t => t.State != 0);
        var states = new HashSet<byte>(); var heaves = new HeaveView[32]; var heaveAt = new List<float>(); var into = new HeaveView[32];
        for (var t = 0; t < 20 * 400 && m.Tunnels[k].State != 3; t++)
        {
            s.Step(); states.Add(m.Tunnels[k].State); if (m.Tunnels[k].State == 1) Assert.True(b[bier].Gone, "digging, but the Tunnel bug is not underground");
            if (s.Tick % 20 == 6 && m.Tunnels[k].State == 1) { var n = s.CopyHeaves(into); if (n > 0) heaveAt.Add(MathF.Abs(into[0].X - m.Tunnels[k].StartX)); }
        }
        var tu = m.Tunnels[k]; Assert.True(tu.State == 3, $"no pair stood: states {string.Join(",", states)}"); Assert.Contains((byte)1, states); Assert.Contains((byte)2, states);
        Assert.True(heaveAt.Count >= 3 && heaveAt[^1] > heaveAt[0] + 50, $"the heave didn't travel ({string.Join(", ", heaveAt.Select(x => x.ToString("F0")))})");
        var a = (Structure)Call(s, "HoleAt", tu.SlotA, tu.HoleA)!; var z = (Structure)Call(s, "HoleAt", tu.SlotB, tu.Hole)!; Assert.Equal(z.Number, a.Pair); Assert.Equal(a.Number, z.Pair); Assert.False(b[bier].Gone, "the Tunnel bug never came up");
        s.ShowAll = watch; return (s, h, k);
    }

    /// <summary>Where most of a nest's alive bodies are: nearer the second hole (true) or the first.</summary>
    private static float NearB(BattleSim s, Household h, in Tunnel t)
    {
        var b = Bodies(s); int near = 0, all = 0; for (var i = h.First; i < h.First + h.Count; i++) { if (!b[i].Able) continue; all++; float da = (b[i].X - t.StartX) * (b[i].X - t.StartX) + (b[i].Z - t.StartZ) * (b[i].Z - t.StartZ), db = (b[i].X - t.HoleX) * (b[i].X - t.HoleX) + (b[i].Z - t.HoleZ) * (b[i].Z - t.HoleZ); if (db < da) near++; }
        return all == 0 ? 0 : near / (float)all;
    }

    /// <summary>The owner's Tunnel bug: it burrows, the heave crosses, the far hole opens and the pair stands; a nest ordered past the far hole goes in at the first and comes out of the
    /// far one, and back the other way.</summary>
    [Fact]
    public void ATunnelBugMakesAPairAndANestGoesThroughBothWays()
    {
        var (s, h, k) = Pair(); using var _s = s; var m = Mind(s); var t = m.Tunnels[k]; float dx = t.HoleX - t.StartX, dz = t.HoleZ - t.StartZ, l = MathF.Sqrt(dx * dx + dz * dz); dx /= l; dz /= l;
        Call(s, "GiveNest", h, new Order(OrderKind.Move, 0, t.HoleX + dx * 120, t.HoleZ + dz * 120)); Assert.True(m.RouteN[h.I] > 0, "the nest didn't take the tunnel");
        var inside = false; for (var i = 0; i < 20 * 300 && (m.RouteN[h.I] > 0 || NearB(s, h, t) < 0.8f); i++) { s.Step(); inside |= m.InN[k] > 0; }
        Assert.True(inside, "nobody went inside"); Assert.True(NearB(s, h, t) >= 0.8f, $"only {NearB(s, h, t) * 100:F0}% came out at the far hole");
        Call(s, "GiveNest", h, new Order(OrderKind.Move, 0, t.StartX - dx * 120, t.StartZ - dz * 120)); Assert.True(m.RouteN[h.I] > 0, "the nest didn't take the tunnel back");
        for (var i = 0; i < 20 * 300 && (m.RouteN[h.I] > 0 || NearB(s, h, t) > 0.2f); i++) s.Step();
        Assert.True(NearB(s, h, t) <= 0.2f, $"{NearB(s, h, t) * 100:F0}% are still at the far end"); Assert.Equal(0, m.InN[k]);
    }

    /// <summary>The first hole is filled by Engineers while bodies are inside: every one comes out of the far hole, alive; the far hole stands alone and the slot is freed.</summary>
    [Fact]
    public void FillingAHoleWithBodiesInsideSendsThemOutOfTheOther()
    {
        var (s, h, k) = Pair(false); using var _s = s; var m = Mind(s); var t = m.Tunnels[k]; var b = Bodies(s); float dx = t.HoleX - t.StartX, dz = t.HoleZ - t.StartZ, l = MathF.Sqrt(dx * dx + dz * dz);
        Call(s, "GiveNest", h, new Order(OrderKind.Move, 0, t.HoleX + dx / l * 120, t.HoleZ + dz / l * 120));
        for (var i = 0; i < 20 * 300 && m.InN[k] < 12; i++) s.Step(); Assert.True(m.InN[k] >= 12, $"only {m.InN[k]} went in");
        var inside = Enumerable.Range(0, m.InN[k]).Select(j => m.InBody[k * m.Inside + j]).ToArray(); var a = (Structure)Call(s, "HoleAt", t.SlotA, t.HoleA)!; var z = (Structure)Call(s, "HoleAt", t.SlotB, t.Hole)!;
        Call(s, "ShutHole", a); for (var i = 0; i < 20 * 30 && m.InN[k] > 0; i++) s.Step();
        Assert.True(a.Ruin && a.Shut, "the hole wasn't filled"); Assert.True(m.InN[k] == 0, $"tick {s.Tick} state {m.Tunnels[k].State}: still inside: " + string.Join(", ", Enumerable.Range(0, m.InN[k]).Select(j => $"{m.InBody[k * m.Inside + j]} due {m.InDue[k * m.Inside + j]} out {m.InOut[k * m.Inside + j]}"))); Assert.Equal(-1, z.Pair); Assert.True(z.Stands, "the far hole fell too");
        foreach (var i in inside) { Assert.True(b[i].Act != Act.Dead && !b[i].Gone, $"body {i} died or stayed inside"); var d = MathF.Sqrt((b[i].X - t.HoleX) * (b[i].X - t.HoleX) + (b[i].Z - t.HoleZ) * (b[i].Z - t.HoleZ)); Assert.True(d < 60, $"body {i} came out {d:F0} m from the far hole"); }
        for (var i = 0; i < 40 && m.Tunnels[k].State != 0; i++) s.Step(); Assert.Equal(0, m.Tunnels[k].State); // the slot is free again (once a second)
    }

    /// <summary>The owner: each Listening Post hears 6 km times the number of finished posts, round itself: none 0, one 6 km, three 18 km.</summary>
    [Fact]
    public void ListeningPostsHearSixKilometresForEachPost()
    {
        using var s = BattleSim.NewWar(5, Small, With()); s.Step(); var w = War(s); var kind = (int)Call(s, "BuildingKind", "listening_post")!; var hear = s.Data.Hive.Listen!.Hear;
        Assert.Equal(0f, s.PostHears); for (var n = 1; n <= 3; n++) { Call(s, "Place", kind, w.Planet.ShipX + 60 * n, w.Planet.ShipZ - 80, 0f, 1f); if (n != 2) Assert.Equal(hear * n, s.PostHears, 1); }
        Assert.Equal(18000f, s.PostHears, 1); Call(s, "Place", kind, w.Planet.ShipX - 90, w.Planet.ShipZ - 80, 0f, 0f); Assert.Equal(18000f, s.PostHears, 1); // an outline hears nothing
    }

    /// <summary>B9 critic 4: at hive.json places 128 the raise, mend and found clocks of every place are all different and all inside the seat (three a place).</summary>
    [Fact]
    public void TheHivesClocksNeverMeetAt128Places()
    {
        using var s = BattleSim.NewWar(5, Small, With(("hive.hive.places", 128), ("hive.hive.delay", 1))); s.Step(); var seat = Mind(s).Seat; var places = s.Data.Hive.Places; Assert.Equal(128, places);
        int raise = (int)Prop(s, "RaiseClock"), mend = (int)Prop(s, "MendClock"), found = (int)Prop(s, "FoundClock"); var all = new HashSet<int>();
        for (var k = 0; k < places; k++) foreach (var c in new[] { raise + k, mend + k, found + k }) { Assert.True(c >= 0 && c < seat.Clocks, $"clock {c} is outside the seat's {seat.Clocks}"); Assert.True(all.Add(c), $"clock {c} is used twice"); }
        var last = found + places - 1; seat.Delay = 1; Assert.False(seat.Noticed(last, true, 0), "the last founding clock answered at once: it isn't kept"); Assert.True(seat.Noticed(last, true, 20 * 2), "the last founding clock never noticed");
    }
}
