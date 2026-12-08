using System.Numerics;
using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;
using Dirtside.Sim.Save;
using Xunit.Abstractions;

namespace Dirtside.Sim.Tests;

/// <summary>v0.1.2 (lasers W2): crash and break checks for laser bolts only (the owner: test for things that crash or break the program). A bolt's hit lands when it gets there; a
/// body gone first is passed over; pierce stops at its count and at the Shield bug's iron and never goes on into a man of ours; a man with a mate on his line holds his fire;
/// the list of bolts in flight never fills silently and allocates nothing; bolts in flight are saved and land after loading. Nothing here is about balance.</summary>
public class V012BoltTests(ITestOutputHelper log)
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static T F<T>(object o, string name) => (T)o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object?[] args) => o.GetType().GetMethods(Any).Single(m => m.Name == name && m.GetParameters().Length == args.Length && m.GetParameters().Zip(args).All(p => p.Second is null || p.First.ParameterType.IsInstanceOfType(p.Second))).Invoke(o, args);

    private static BattleSim Frozen()
    {
        var s = new BattleSim(new BattleSetup(5, 60, 60, BattleField.Barrows(5), 1) { Gathered = true }); s.Step(); s.Do(new Cheat(CheatKind.FreezeBugs, 1)); s.Do(new Cheat(CheatKind.FreezeOurs, 1)); s.Step(); return s;
    }

    /// <summary>The table everybody is met in, made again from where they stand now (as each tick begins).</summary>
    private static void Table(BattleSim s) { var b = F<Body[]>(s, "_b"); for (var p = 0; p * 1024 < b.Length; p++) Call(s, "SnapBodies", p, 0); Call(s, "BuildTable"); }

    private static int Man(Body[] b, int not = -1) { for (var i = 0; i < b.Length; i++) if (i != not && b[i].Side == Side.Humans && b[i].Act != Act.Dead && !b[i].Gone && !b[i].Down && !b[i].Riding && b[i].Within < 0) return i; throw new InvalidOperationException("no man"); }
    private static int Bug(Body[] b, Func<int, bool> fits) { for (var i = 0; i < b.Length; i++) if (b[i].Side == Side.Bugs && b[i].Act != Act.Dead && !b[i].Gone && fits(b[i].Kind)) return i; throw new InvalidOperationException("no bug"); }

    private static void Put(Body[] b, int i, float x, float z) { b[i].X = x; b[i].Z = z; b[i].VX = b[i].VZ = 0; b[i].InTrench = false; b[i].Node = -1; b[i].Climb = 0; }

    /// <summary>A bolt of the rifle from body a at x, z (1.2 m up) straight along +Z, meant for body t at <paramref name="metres"/>.</summary>
    private static FxList OneBolt(int a, int t, float x, float z, float metres, ushort speed)
    {
        var fx = new FxList(); ref var f = ref fx.Add(FxKind.Bolt, a, t); f.X = x; f.Z = z; f.Y = 1.2f; f.DZ = 1; f.P = metres; f.Q = 150; f.W = 0; f.V = speed;
        ref var r = ref fx.Add(FxKind.Round, a, t); r.X = x; r.Z = z + metres; r.Y = 0.6f; r.DZ = 1; r.P = 3.3f; r.Q = 27; r.V = 0x100; return fx;
    }

    [Fact]
    public void ABoltsHitLandsWhenItGetsThereAndPassesOverABodyGoneFirst()
    {
        using var s = Frozen(); var b = F<Body[]>(s, "_b"); var a = Man(b); var t = Bug(b, k => k == 0); Put(b, t, b[a].X, b[a].Z + 60);
        Call(s, "Carry", OneBolt(a, t, b[a].X, b[a].Z, 60, 220));
        Assert.Contains(s.Happenings.ToArray(), h => h.Kind == HappeningKind.Bolt && h.Body == b[a].Id && h.Other == b[t].Id && (h.What & BattleSim.BoltLanded) == 0);
        Assert.DoesNotContain(s.Happenings.ToArray(), h => h.Kind == HappeningKind.Hit && h.Body == b[t].Id); Assert.Equal(1, s.BoltsInFlight);
        var ticks = 0; var landed = false; while (!landed && ticks < 40) { s.Step(); ticks++; landed = s.Happenings.ToArray().Any(h => h.Kind == HappeningKind.Hit && h.Body == b[t].Id); }
        log.WriteLine($"60 m at 220 m/s landed after {ticks} ticks"); Assert.True(landed); Assert.InRange(ticks, 4, 6); Assert.Equal(0, s.BoltsInFlight); // 60 / 220 = 0.27 s
        Assert.Contains(s.Happenings.ToArray(), h => h.Kind == HappeningKind.Bolt && h.Body == b[t].Id && (h.What & BattleSim.BoltLanded) != 0);

        // The body it was fired at is gone before it gets there: nothing struck, no second death, the bolt flies on to the ground.
        var u = Bug(b, k => k == 0 && true); Put(b, u, b[a].X + 3, b[a].Z + 60); Call(s, "Carry", OneBolt(a, u, b[a].X + 3, b[a].Z, 60, 220)); Call(s, "Kill", u, Vector3.Zero, 0f, 0f, (ushort)0);
        var hits = 0; var deaths = 0; var onward = false;
        for (var k = 0; k < 10; k++) { s.Step(); foreach (var h in s.Happenings.ToArray()) { if (h.Body == b[u].Id && h.Kind == HappeningKind.Hit) hits++; if (h.Body == b[u].Id && h.Kind == HappeningKind.Death) deaths++; if (h.Kind == HappeningKind.Bolt && h.Body == b[a].Id && h.Other == -1 && h.Size > 1) onward = true; } }
        Assert.Equal(0, hits); Assert.Equal(0, deaths); Assert.True(onward, "the bolt didn't fly on"); Assert.Equal(0, s.BoltsInFlight);
    }

    /// <summary>A line of bugs straight ahead of a man (x along +Z, at the given metres), on a stretch of ground level enough that one flat line meets them all.</summary>
    private static (float X, float Z, float Y) Line(BattleSim s, Body[] b, int a, int[] who, float[] at)
    {
        for (var tryX = 0; tryX < 200; tryX += 3)
        {
            float x = b[a].X + tryX, z = b[a].Z; var g = s.Ground(x, z); var level = true; foreach (var m in at) level &= MathF.Abs(s.Ground(x, z + m) - g) < 0.12f; if (!level) continue;
            Put(b, a, x, z - 0.0f); for (var k = 0; k < who.Length; k++) Put(b, who[k], x, z + at[k]); Table(s); var sn = F<Snap[]>(s, "_s");
            var y = (sn[who[0]].Foot + sn[who[0]].Head) * 0.5f; var ok = true; foreach (var w in who) ok &= y > sn[w].Foot + 0.05f && y < sn[w].Head - 0.05f; if (ok) return (x, z, y);
        }
        throw new InvalidOperationException("no level ground");
    }

    private static int[] Rounds(BattleSim s, int a, BattleData.Weapon w, float x, float z, float y, int first, float far)
    {
        var fx = new FxList(); Call(s, "Bolt", a, w, 0f, fx, x, z, y, Vector3.UnitZ, 150f, far, first, false, x, z, 1.2f, (ushort)0, 1, w.Bolt!.Speed);
        return fx.A.Take(fx.N).Where(f => f.Kind == FxKind.Round).Select(f => f.B).ToArray();
    }

    [Fact]
    public void PierceStopsAtItsCountAtIronAndNeverGoesIntoOurMen()
    {
        using var s = Frozen(); var b = F<Body[]>(s, "_b"); var d = s.Data; var a = Man(b); var mate = Man(b, a);
        var soft = Enumerable.Range(0, b.Length).Where(i => b[i].Side == Side.Bugs && b[i].Kind == 0 && b[i].Act != Act.Dead && !b[i].Gone).Take(4).ToArray(); Assert.Equal(4, soft.Length);
        float[] at = [20, 21, 22, 23];
        var (x, z, y) = Line(s, b, a, soft, at);
        var rifle = Rounds(s, a, d.Rifle, x, z, y, soft[0], 19.6f); Assert.Equal(new[] { soft[0], soft[1] }, rifle); // pierce 1: two bodies
        var marks = Rounds(s, a, d.Marksman, x, z, y, soft[0], 19.6f); Assert.True(marks.Length <= 1 + d.Marksman.Bolt!.Pierce && marks.Length >= 2, $"{marks.Length}");

        // A man of ours behind the first bug: the bolt stops in the bug.
        Put(b, soft[1], x + 40, z); Put(b, mate, x, z + 21); Table(s); Assert.Equal(new[] { soft[0] }, Rounds(s, a, d.Rifle, x, z, y, soft[0], 19.6f));

        // The Shield bug's iron in front: nothing goes through.
        var shield = Bug(b, k => k == 1); Put(b, mate, x + 40, z + 5); Put(b, soft[1], x, z + 21); Put(b, shield, x, z + 20); Put(b, soft[0], x + 50, z); Table(s);
        var sn = F<Snap[]>(s, "_s"); if (y > sn[shield].Foot && y < sn[shield].Head) Assert.Equal(new[] { shield }, Rounds(s, a, d.Rifle, x, z, y, shield, 18f));
    }

    [Fact]
    public void AManWithAMateAnywhereOnHisLineHoldsFire()
    {
        using var s = Frozen(); var b = F<Body[]>(s, "_b"); var a = Man(b); var mate = Man(b, a); var bug = Bug(b, k => k == 0); var target = Bug(b, k => k == 0 && true); target = Enumerable.Range(0, b.Length).First(i => i != bug && b[i].Side == Side.Bugs && b[i].Kind == 0 && b[i].Act != Act.Dead);
        var (x, z, y) = Line(s, b, a, [bug, mate, target], [20, 40, 60]);
        bool OnLine() => (bool)Call(s, "FriendOnLine", a, x, y, z, Vector3.UnitZ, 60f)!;
        Assert.True(OnLine(), "a mate behind the first bug (not the first body) must stop him");
        Put(b, mate, x + 30, z + 40); Table(s); Assert.False(OnLine(), "nobody of ours on the line");
        Put(b, mate, x + 0.3f, z + 0.5f); Table(s); Assert.False(OnLine(), "a mate shoulder to shoulder is beside him, not in front");
        Put(b, mate, x, z + 70); Table(s); Assert.False(OnLine(), "beyond the target is not on his line");
    }

    [Fact]
    public void TheListOfBoltsNeverFillsSilentlyAndAllocatesNothing()
    {
        using var s = Frozen(); var b = F<Body[]>(s, "_b"); var a = Man(b); var t = Bug(b, k => k == 0); Put(b, t, b[a].X, b[a].Z + 60); var most = s.Data.BoltsMost;
        var lists = Enumerable.Range(0, (most + 400) / 300 + 1).Select(_ => new FxList()).ToArray(); var fired = 0;
        foreach (var l in lists) for (var k = 0; k < 300; k++) { ref var f = ref l.Add(FxKind.Bolt, a, t); f.X = b[a].X; f.Z = b[a].Z; f.Y = 1.2f; f.DZ = 1; f.P = 60; f.Q = 150; f.V = 2; ref var r = ref l.Add(FxKind.Round, a, t); r.X = b[a].X; r.Z = b[a].Z + 60; r.Y = 0.6f; r.DZ = 1; r.P = 3.3f; r.Q = 1; r.V = 0x100; fired++; }
        foreach (var l in lists) Call(s, "Carry", l);
        Assert.Equal(most, s.BoltsInFlight); Assert.Equal(fired - most, s.BoltsEarly); // the full list lands its soonest at once, and says so
        var carry = typeof(BattleSim).GetMethod("Carry", Any, [typeof(FxList)])!.CreateDelegate<Action<FxList>>(s); carry(lists[0]); // warm
        var h = F<List<Happening>>(s, "_h"); h.Clear(); // the happenings of a tick are cleared each tick: here by hand, so only the bolts are measured
        var before = GC.GetAllocatedBytesForCurrentThread(); for (var r = 0; r < 4; r++) foreach (var l in lists) { h.Clear(); carry(l); } var used = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0, used);
    }

    /// <summary>Review: the list made shorter in F1 while bolts fly (it once cut them off and read past its end): the ones beyond land at once, counted, no crash.</summary>
    [Fact]
    public void AShorterListWhileBoltsFlyLandsTheRestEarly()
    {
        using var s = Frozen(); var b = F<Body[]>(s, "_b"); var a = Man(b); var t = Bug(b, k => k == 0); Put(b, t, b[a].X, b[a].Z + 60); var was = s.Data.BoltsMost;
        try
        {
            for (var k = 0; k < 100; k++) Call(s, "Carry", OneBolt(a, t, b[a].X, b[a].Z, 60, 2)); Assert.Equal(100, s.BoltsInFlight);
            s.Data.BoltsMost = 20; Call(s, "Carry", OneBolt(a, t, b[a].X, b[a].Z, 60, 2));
            Assert.Equal(20, s.BoltsInFlight); Assert.Equal(81, s.BoltsEarly);
        }
        finally { s.Data.BoltsMost = was; }
    }

    [Fact]
    public void FourHundredShootersForTwoThousandTicks()
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        using var s = new BattleSim(new BattleSetup(7, 900, 400, BattleField.Barrows(7), 4) { Gathered = true }); var most = 0;
        for (var i = 0; i < 2000; i++) { s.Step(); most = Math.Max(most, s.BoltsInFlight); Assert.True(s.BoltsInFlight <= s.Data.BoltsMost); }
        log.WriteLine($"{s.Tally.Shots} shots, {most} bolts in flight at most, {s.BoltsEarly} landed early, {watch.Elapsed.TotalSeconds:F1} s"); Assert.True(s.Tally.Shots > 100); Assert.True(most > 0);
    }

    [Fact]
    public void BoltsInFlightAreSavedAndLandAfterLoading()
    {
        var folder = Path.Combine(Path.GetTempPath(), "dirtside-bolts-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(folder); var file = Path.Combine(folder, "a.war");
        try
        {
            using var s = BattleSim.NewWar(3, new WarSetup(Half: 500, Apart: 400, Squads: 1, Bugs: 100)); for (var i = 0; i < 5; i++) s.Step();
            var b = F<Body[]>(s, "_b"); var a = Man(b); var t = Enumerable.Range(0, b.Length).First(i => b[i].Side == Side.Bugs && b[i].Act != Act.Dead && !b[i].Gone);
            Call(s, "Carry", OneBolt(a, t, b[a].X, b[a].Z, 60, 4)); Call(s, "Carry", OneBolt(a, t, b[a].X, b[a].Z, 30, 3)); Assert.Equal(2, s.BoltsInFlight);
            WarSave.Take(s, new SaveInfo("bolts", "own", new DateTime(2026, 12, 7), 1, "", "test")).Write(file);
            using var l = WarSave.Load(file, 1); Assert.Equal(2, l.BoltsInFlight); Assert.Empty(l.DiffersFrom(s));
            for (var i = 0; i < 400 && l.BoltsInFlight > 0; i++) l.Step(); Assert.Equal(0, l.BoltsInFlight);
        }
        finally { Directory.Delete(folder, true); }
    }
}
