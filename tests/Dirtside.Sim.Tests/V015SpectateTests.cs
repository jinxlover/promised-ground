using System.Numerics;
using System.Reflection;
using Dirtside.Sim.Battle;
using Xunit.Abstractions;

namespace Dirtside.Sim.Tests;

/// <summary>v0.1.5, Spectate battle: crash and does-it-work checks of the rules only (the owner: only test for things that crash or break the program; the game itself is the owner's
/// to run). data/spectate.json loads and every number it changes is one the game knows; the battle builds with everything it should have and steps a minute and a half of battle
/// without throwing or going to NaN (waves come, shells burst, it gets dark); made again it is the same battle; and nothing from outside (an order, a cheat, changed numbers, another
/// door) reaches it. Nothing here is about balance.</summary>
public class V015SpectateTests(ITestOutputHelper said)
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static T F<T>(object o, string name) => (T)o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static Body[] Bodies(BattleSim s) => F<Body[]>(s, "_b");
    private static int Count(BattleSim s, Func<Body, bool> which) => Bodies(s).Count(b => !b.Gone && b.Act != Act.Dead && which(b));
    private static int OfKind(BattleSim s, string kind) => Count(s, b => s.Kinds[b.Kind].Name == kind);

    [Fact]
    public void TheDataFileLoadsAndEveryNumberItChangesIsKnown()
    {
        var p = SpectatePlan.Load(); Assert.NotEmpty(p.Trenches); Assert.NotEmpty(p.Waves); Assert.True(p.Guns.Howitzers > 0 && p.Guns.Mortars > 0 && p.Tanks.Ox > 0 && p.Tanks.HowitzerTanks > 0, "it must show guns and both tanks");
        var d = p.Data(); foreach (var (key, v) in p.Numbers) Assert.Equal(v, d.Changed![key]);
        Assert.True(DayTime.Night(0, d.Look.Day!) < 0.2f, "it should begin before night"); Assert.True(DayTime.Night(150 * ISimView.TicksPerSecond, d.Look.Day!) > 0.6f, "it should be night within the first minutes");
        Assert.Throws<InvalidDataException>(() => SpectatePlan.Read(new MemoryStream("{\"seed\": 1, \"trenches\": [{\"long\": 100}], \"nonsense\": 3}"u8.ToArray())));
    }

    [Fact]
    public void TheBattleBuildsAndStepsWithoutThrowing()
    {
        var p = SpectatePlan.Load(); using var s = p.Make(4); var w = F<object>(s, "_w");
        Assert.True(s.Spectated); Assert.True(s.ShowAll, "a watcher must see every bug, at night too"); Assert.True(s.Watching(out var at, out var ahead, out var width) && width > 0 && MathF.Abs(ahead.Length() - 1) < 1e-3f);
        var men = p.Trenches.Sum(t => t.Squads) * s.Data.Squads.Size; var ours = Count(s, b => b.Side == Side.Humans); said.WriteLine($"line at {at}, {ours} of ours");
        Assert.True(ours >= men, $"{ours} of ours, {men} asked for in the trenches"); Assert.Equal(p.Tanks.Ox, OfKind(s, "battle_tank")); Assert.Equal(p.Tanks.HowitzerTanks, OfKind(s, "howitzer_tank"));
        var tubes = F<Array>(s, "_tubes").Cast<object>().Count(t => !F<bool>(t, "Missing")); Assert.Equal(p.Guns.Howitzers + p.Guns.Mortars, tubes);
        var g = F<Footing>(s, "_g"); var mid = at + ahead * p.Look.Back; Assert.True(g.DugIn(mid.X, mid.Y), "no trench at the middle of the front line");
        int blasts = 0, firstBugs = 0, dark = 0; var dug = 0;
        for (var t = 1; t <= 90 * ISimView.TicksPerSecond; t++)
        {
            s.Step(); foreach (var h in s.Happenings) if (h.Kind == HappeningKind.Blast) blasts++;
            if (t == 3 * ISimView.TicksPerSecond) firstBugs = Count(s, b => b.Side == Side.Bugs && Vector2.Dot(new Vector2(b.X, b.Z) - mid, ahead) is > 100 and var d && d < p.Waves[0].Out + 60); // the first wave, not the Hive's own
            if (t == 30 * ISimView.TicksPerSecond) dug = Bodies(s).Count(b => b.Side == Side.Humans && b.Able && !b.Riding && g.DugIn(b.X, b.Z));
            if (t % (10 * ISimView.TicksPerSecond) == 0)
            {
                foreach (var b in Bodies(s)) if (!b.Gone) Assert.True(float.IsFinite(b.X + b.Z + b.Air), $"a body went to NaN at {t / 20} s");
                var near = Bodies(s).Where(b => b.Side == Side.Bugs && b.Able).Select(b => Vector2.Dot(new Vector2(b.X, b.Z) - mid, ahead)).DefaultIfEmpty(-1).Min();
                said.WriteLine($"{t / 20,3} s: ours {Count(s, b => b.Side == Side.Humans)}, bugs {Count(s, b => b.Side == Side.Bugs)}, nearest bug {near:0} m out, blasts {blasts}, night {s.Night:0.00}");
            }
            if (s.Night > 0.5f) dark++;
            if (t >= 30 * ISimView.TicksPerSecond && blasts > 20 && dark > 0) break; // v0.1.5: stops once all is seen (it ran 90 s)
        }
        said.WriteLine($"in a trench at 30 s: {dug}; bugs out front at 3 s: {firstBugs}");
        Assert.True(firstBugs >= p.Waves[0].Nests * p.Waves[0].Size / 2, "the first wave didn't come"); Assert.True(blasts > 20, $"only {blasts} blasts in 90 s"); Assert.True(dark > 0, "it never got dark");
        Assert.True(dug >= men * 0.6f, $"only {dug} of {men} men in the trenches after 30 s");
    }

    /// <summary>The owner asked for a trench line defence: within the first minutes the bugs get to the front trench and fight in it, men of ours fall, the Ox tanks and the
    /// howitzer tanks fire, and most barrage shells land among bugs. It is a staged show, so this checks the show happens, not who should win. The barrage is only the pits' and the
    /// howitzer tanks' shells (Blast what 0 and 1, not fired by an Ox): tank shots, rockets and bugs bursting as they die land among bugs anyway and would hide a barrage that misses.</summary>
    [Fact]
    public void TheBugsReachTheTrenchAndTheLineFightsForIt()
    {
        var p = SpectatePlan.Load(); using var s = p.Make(4); s.Watching(out var at, out var ahead, out _); var mid = at + ahead * p.Look.Back; var across = new Vector2(-ahead.Y, ahead.X);
        var half = p.Trenches[0].Long / 2; var ours = Count(s, b => b.Side == Side.Humans); var w = F<object>(s, "_w"); var rides = w.GetType().GetField("Rides", Any)!;
        var before = new Dictionary<int, int>(); int ox = 0, guns = 0, blasts = 0, among = 0, mortars = 0, mortarsAmong = 0, atTrench = 0, firstAt = -1, fightAt = -1;
        var oxIds = Bodies(s).Where(b => !b.Gone && s.Kinds[b.Kind].Name == "battle_tank").Select(b => b.Id).ToHashSet(); Assert.Equal(p.Tanks.Ox, oxIds.Count);
        for (var t = 1; t <= 150 * ISimView.TicksPerSecond; t++)
        {
            s.Step(); var bodies = Bodies(s);
            foreach (var h in s.Happenings)
            {
                if (h.Kind != HappeningKind.Blast || h.What > 1 || oxIds.Contains(h.Body)) continue; var to = new Vector2((float)h.X, (float)h.Z); if (Vector2.Dot(to - mid, ahead) < 40) continue; // out in front: the barrage only
                blasts++; if (h.What == 1) mortars++; var hit = false;
                foreach (ref readonly var v in bodies.AsSpan()) if (v.Side == Side.Bugs && v.Able && Vector2.DistanceSquared(new(v.X, v.Z), to) < 15 * 15) { hit = true; break; }
                if (hit) { among++; if (h.What == 1) mortarsAmong++; }
            }
            var all = (Array)rides.GetValue(w)!; // shells used: what a tank had after the last step less what it has now (the script fills them up now and then)
            for (var i = 0; i < all.Length; i++) { var r = all.GetValue(i)!; bool gun = F<bool>(r, "GunTank"), oxen = F<bool>(r, "BattleTank"); if (!gun && !oxen) continue; var n = F<int>(r, "Shells"); if (before.TryGetValue(i, out var was) && n < was) { if (gun) guns += was - n; else ox += was - n; } before[i] = n; }
            if (t % ISimView.TicksPerSecond != 0) continue; var here = 0;
            foreach (ref readonly var v in bodies.AsSpan()) { if (v.Side != Side.Bugs || !v.Able) continue; var d = new Vector2(v.X, v.Z) - mid; var fwd = Vector2.Dot(d, ahead); if (fwd is > -8 and < 4 && MathF.Abs(Vector2.Dot(d, across)) < half + 5) here++; }
            atTrench = Math.Max(atTrench, here); if (here > 0 && firstAt < 0) firstAt = t / ISimView.TicksPerSecond; if (here >= 20 && fightAt < 0) fightAt = t / ISimView.TicksPerSecond;
            // v0.1.5: stops once everything below has been seen (it ran the whole 150 s).
            if (atTrench >= 20 && ox > 0 && guns > 0 && blasts > 100 && among >= blasts / 2 && mortars > 30 && mortarsAmong >= mortars / 2 && s.Night > 0.5f && ours - Count(s, b => b.Side == Side.Humans && b.Able) >= 60) break;
        }
        var lost = ours - Count(s, b => b.Side == Side.Humans && b.Able);
        said.WriteLine($"bugs in the front trench: first at {firstAt} s, 20 or more from {fightAt} s, most at once {atTrench}; ours lost or down {lost} of {ours}; Ox shells {ox}, howitzer tank shells {guns}; " +
            $"barrage shells out front {blasts}, {among} among bugs (mortar {mortarsAmong} of {mortars}); night {s.Night:0.00}");
        Assert.True(atTrench >= 20, $"no real fight in the front trench in 150 s (most bugs in it at once: {atTrench})");
        Assert.True(lost >= 60, $"only {lost} of ours fell or went down in 150 s");
        Assert.True(ox > 0, "the Ox tanks never fired"); Assert.True(guns > 0, "the howitzer tanks never fired");
        Assert.True(blasts > 100 && among >= blasts / 2, $"{among} of {blasts} barrage shells out front fell among bugs");
        Assert.True(mortars > 30 && mortarsAmong >= mortars / 2, $"{mortarsAmong} of {mortars} mortar shells out front fell among bugs");
        Assert.True(s.Night > 0.5f, "it isn't night yet");
    }

    [Fact]
    public void MadeAgainItIsTheSameBattle()
    {
        var p = SpectatePlan.Load(); using var a = p.Make(2); using var b = p.Make(2);
        a.Watching(out var at1, out _, out _); b.Watching(out var at2, out _, out _); Assert.Equal(at1, at2); var (x, y) = (Bodies(a), Bodies(b)); Assert.Equal(x.Length, y.Length);
        var placed = 0; for (var i = 0; i < x.Length; i++) { Assert.Equal(x[i].Gone, y[i].Gone); Assert.Equal(x[i].Side, y[i].Side); if (x[i].Gone) continue; placed++; Assert.Equal(x[i].X, y[i].X, 0.01f); Assert.Equal(x[i].Z, y[i].Z, 0.01f); }
        Assert.True(placed > 600, $"only {placed} bodies to compare");
    }

    private sealed class Open : IDoor { public bool Pass(long tick, in Order order) => true; public bool Pass(long tick, in Cheat cheat) => true; public bool Pass(long tick, BattleData numbers) => true; }

    [Fact]
    public void NoOrderCheatOrNumberFromOutsideReachesIt()
    {
        var p = SpectatePlan.Load(); using var s = p.Make(2); s.Door = new Open(); // a door the window sets (the recording) stands behind the script's
        for (var t = 0; t < 40; t++) s.Step();
        var groups = new GroupInfo[512]; var n = s.CopyGroups(groups); var squad = groups[..n].First(x => x.Side == Side.Humans && x.Kind == GroupKind.Squad); s.Watching(out var at, out var ahead, out _);
        var away = at - ahead * 400; s.Give(new Order(OrderKind.Move, squad.Number, away.X, away.Y)); var gun = groups[..n].First(x => x.Kind == GroupKind.Howitzers); s.Give(new Order(OrderKind.Fire, gun.Number, at.X, at.Y, at.X + 20, at.Y));
        Assert.Equal("Not now: a recording is playing", s.Do(new Cheat(CheatKind.Burst, X: at.X, Z: at.Y, Size: 10))); Assert.False(s.On(CheatKind.OneHit) || s.Do(new Cheat(CheatKind.OneHit, 1)) == "On");
        var before = s.Data; s.Change(BattleNumbers.Own(0, 0).Make(new Dictionary<string, float> { ["war.battleTank.most"] = 1 })); Assert.Same(before, s.Data);
        for (var t = 0; t < 10 * ISimView.TicksPerSecond; t++) { s.Step(); foreach (var h in s.Happenings) Assert.False(h.Kind == HappeningKind.Blast && Vector2.Distance(new((float)h.X, (float)h.Z), at) < 40, "a shell from outside fell on the line"); }
        n = s.CopyGroups(groups); var now = groups[..n].First(x => x.Number == squad.Number); Assert.True(Vector2.Distance(new(now.X, now.Z), new(squad.X, squad.Z)) < 15, "the squad went where it was told from outside");
    }
}
