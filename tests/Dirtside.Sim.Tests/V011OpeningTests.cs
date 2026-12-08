using System.Numerics;
using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;
using Dirtside.Sim.Save;

namespace Dirtside.Sim.Tests;

/// <summary>v0.1.1 track opening (A6, item 14): crash and break checks only. The starter kit stands and smelts; colonies stand sized by their field and the same on the same planet;
/// a colony wakes alone; each rule turns the Hive; builders build and nothing grows without them; watchers keep their distance; a Listening Post hears; a war mid-opening saves.</summary>
public class V011OpeningTests
{
    private static readonly WarSetup Ground = new(Half: 1200, Apart: 1600, Squads: 0, Bugs: 300) { Colonies = 2 };
    private static BattleData With(params (string, float)[] changed) => BattleNumbers.Own(0, 0).Make(changed.ToDictionary(c => c.Item1, c => c.Item2));
    private static T F<T>(object o, string name) => (T)o.GetType().GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(o)!;
    private static WarState W(BattleSim s) => F<WarState>(s, "_w");
    private static Household[] Houses(BattleSim s) => F<Household[]>(s, "_houses");
    private static object? Call(BattleSim s, string name, params object[] args) => typeof(BattleSim).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance, args.Select(a => a.GetType()).ToArray())!.Invoke(s, args);
    private static Structure Put(BattleSim s, string kind, float x, float z, float built) => (Structure)Call(s, "Place", s.BuildingKinds.First(b => b.Name == kind).Number, x, z, 0f, built)!;
    private static void Run(BattleSim s, int ticks) { for (var i = 0; i < ticks; i++) s.Step(); }

    [Fact]
    public void ANewWarHasItsStarterKitAndTheFurnaceMakesIron()
    {
        using var s = BattleSim.NewWar(5, Ground with { Colonies = 0 }); var w = W(s); var ship = w.Ship; var mine = s.BuildingKinds.First(b => b.Name == "mine").Number;
        foreach (var name in (string[])["farm", "hand_furnace", "depot", "ammo_works"]) Assert.Contains(w.Buildings, b => s.BuildingKinds[b.Kind].Name == name && b.Built >= 1 && !b.Ruin && Vector2.Distance(new(b.X, b.Z), new(ship.X, ship.Z)) < 260);
        foreach (var good in (Good[])[Good.Coal, Good.Iron]) Assert.Contains(w.Buildings, b => b.Kind == mine && b.Built >= 1 && b.Patch >= 0 && w.Planet.Patches[b.Patch].Good == good);
        var iron = w.In[(int)Side.Humans, (int)Good.Iron]; for (var t = 0; t < 20 * 240 && w.In[(int)Side.Humans, (int)Good.Iron] == iron; t++) s.Step();
        Assert.True(w.In[(int)Side.Humans, (int)Good.Iron] > iron, "no iron came out of the starter kit's furnace in four minutes");
    }

    [Fact]
    public void TheStarterKitStandsOnNobodyAndOnNoGunPit()
    {
        var kit = (string[])["farm", "hand_furnace", "depot", "ammo_works", "mine"];
        for (ulong seed = 1; seed <= 8; seed++)
        {
            using var s = BattleSim.NewWar(seed, Ground with { Squads = 12, Colonies = 0 }); var w = W(s); var bodies = F<Body[]>(s, "_b");
            foreach (var b in w.Buildings.Where(b => kit.Contains(s.BuildingKinds[b.Kind].Name)))
            {
                var d = s.BuildingKinds[b.Kind]; var r = MathF.Max(d.HalfWide, d.HalfDeep);
                Assert.DoesNotContain(bodies, p => !p.Gone && p.Side == Side.Humans && p.Act != Act.Dead && Vector2.Distance(new(p.X, p.Z), new(b.X, b.Z)) < r + 1);
                Assert.DoesNotContain(w.Buildings, g => s.BuildingKinds[g.Kind].Name is "howitzer_pit" or "mortar_pit" && Vector2.Distance(new(g.X, g.Z), new(b.X, b.Z)) < r + MathF.Max(s.BuildingKinds[g.Kind].HalfWide, s.BuildingKinds[g.Kind].HalfDeep));
            }
        }
    }

    [Fact]
    public void ColoniesStandWholeAndTheirSizeFollowsTheirField()
    {
        using var s = BattleSim.NewWar(5, Ground); var m = s.HiveMindNow; var w = W(s); Assert.Equal(3, m.Places.Count); Assert.Equal(2, m.ColoniesLanded);
        int Nests(int ore) => (int)Call(s, "NestsFor", ore)!; Assert.True(Nests(80000) > Nests(25000), "a bigger field gave no more nests");
        for (var k = 1; k < m.Places.Count; k++)
        {
            var p = m.Places[k]; Assert.True(p.Den is { Built: >= 1 } && p.Pit is { Built: >= 1 } && p.Tower is { Built: >= 1 } && p.Garden is { Built: >= 1 } && p.Garden2 is { Built: >= 1 }, $"colony {k} lacks a work");
            Assert.Equal(Nests(w.Planet.Patches[p.Field].Full), Houses(s).Count(h => h.Used > 0 && m.PlaceOf[h.I] == k)); Assert.True(w.Planet.Patches[p.Field].FoundBugs);
        }
        Run(s, 20 * 60); Assert.False(s.War.Awake);
    }

    [Fact]
    public void TheSamePlanetHasTheSameColonies()
    {
        var a = PlanetMap.Make(3, WarSetup.Standard); var b = PlanetMap.Make(3, WarSetup.Standard); Assert.NotEmpty(a.Colonies); Assert.Equal(a.Colonies, b.Colonies);
        var c = new BattleData.ColoniesData(); foreach (var f in a.Colonies) { var o = a.Fields[f]; Assert.False(o.Start); Assert.True(o.Amount >= c.FieldLeast); Assert.True(Vector2.Distance(new(o.X, o.Z), a.Ship) >= c.FromShip); }
    }

    [Fact]
    public void AColonyWakesAlone()
    {
        using var s = BattleSim.NewWar(5, Ground); Run(s, 40); var m = s.HiveMindNow; var p = m.Places[1]; var nest = Houses(s).First(h => h.Used > 0 && m.PlaceOf[h.I] == 1 && m.Doing[h.I] == HiveMind.Home);
        s.Do(new Cheat(CheatKind.Burst, X: nest.X, Z: nest.Z, Size: 5)); Run(s, 20 * 25);
        Assert.True(p.AwakeAt >= 0, "the stung colony slept on"); Assert.Equal(-1, W(s).WokenAt); Assert.False(s.War.Awake); Assert.True(m.Places[2].AwakeAt < 0, "the other colony woke too");
        Assert.All(Houses(s).Where(h => h.Used > 0 && h.Able > 0 && m.PlaceOf[h.I] == 1 && m.Doing[h.I] != HiveMind.Watching), h => Assert.True(h.Awake));
    }

    [Fact]
    public void EachRuleTurnsTheHive()
    {
        using (var s = BattleSim.NewWar(5, Ground)) // we go for the fortress
        { Run(s, 40); var m = s.HiveMindNow; var nest = Houses(s).First(h => h.Used > 0 && m.PlaceOf[h.I] == 0); s.Do(new Cheat(CheatKind.Burst, X: nest.X, Z: nest.Z, Size: 5)); Run(s, 3); Assert.True(W(s).WokenAt >= 0, $"stung {nest.StungAt} awake {nest.Awake} at {nest.X:F0},{nest.Z:F0} doing {m.Doing[nest.I]} able {nest.Able} why {m.Why} tick {s.Tick}"); Assert.Equal(1, m.Why); }
        using (var s = BattleSim.NewWar(5, Ground)) // half its colonies lost
        {
            Run(s, 40); var m = s.HiveMindNow; var p = m.Places[1]; foreach (var h in Houses(s)) if (h.Used > 0 && m.PlaceOf[h.I] == 1) s.Do(new Cheat(CheatKind.Kill, X: h.X, Z: h.Z, Size: 60));
            foreach (var b in (Structure?[])[p.Tower, p.Pit]) Call(s, "Wreck", b!, false); Run(s, 20 * 5); Assert.Equal(HivePlace.Lost, p.State); Assert.Equal(1, m.ColoniesLost);
            // v0.1.2 (bugs W1): the Hive turns only once it has heard (a Psybug brings the word); here every Psybug of the colony died with it, so it is told by hand.
            Assert.Equal(-1, W(s).WokenAt); p.LostHeard = true; m.ColoniesHeardLost++; Run(s, 20 * 2); Assert.True(W(s).WokenAt >= 0); Assert.Equal(2, m.Why);
        }
        using (var s = BattleSim.NewWar(5, Ground, With(("hive.hive.opening.patience", 0.05f)))) // the time (here three seconds, not two hours)
        { Run(s, 20 * 2); Assert.Equal(-1, W(s).WokenAt); Run(s, 20 * 3); Assert.True(W(s).WokenAt >= 0); Assert.Equal(3, s.HiveMindNow.Why); }
    }

    [Fact]
    public void ABugWorkGrowsOnlyWhileBuildersWorkAtIt()
    {
        foreach (var builders in (int[])[0, 2])
        {
            using var s = BattleSim.NewWar(5, Ground with { Colonies = 0 }, With(("hive.hive.masons.perNest", builders))); Run(s, 40); var hive = W(s).Hive;
            var nest = Houses(s).Where(h => h.Used > 0).MinBy(h => Vector2.Distance(new(h.X, h.Z), new(hive.X, hive.Z)))!; var work = Put(s, "psy_tower", nest.X + 30, nest.Z, 0);
            Run(s, 20 * 120); if (builders == 0) Assert.Equal(0, work.Built); else Assert.True(work.Built > 0, "builders came and nothing grew");
        }
    }

    [Fact]
    public void WatchersKeepTheirDistanceAndComeFromAColony()
    {
        // v0.1.2 (bugs W1, no cheating): a colony watches only what it knows; here its own bugs have just seen the ship.
        using var s = BattleSim.NewWar(5, Ground); Run(s, 2); var w0 = W(s); Call(s, "Know", w0.Ship, 1); Call(s, "Spotted", w0.Ship.X, w0.Ship.Z, 5, false, 1); Run(s, 20 * 8 - 2); var m = s.HiveMindNow; var w = W(s); var op = new BattleData.OpeningData();
        var watchers = Houses(s).Where(h => h.Used > 0 && h.Able > 0 && m.Doing[h.I] == HiveMind.Watching).ToList(); Assert.Equal(op.Watchers, watchers.Count);
        var ours = w.Buildings.Where(b => b.Side == Side.Humans && !b.Ruin).Select(b => new Vector2(b.X, b.Z)).Concat(s.Bodies.ToArray().Where(b => b.Side == Side.Humans && b.Act != Act.Dead).Select(b => new Vector2((float)b.X, (float)b.Z))).ToList();
        foreach (var h in watchers) { Assert.True(m.PlaceOf[h.I] >= 1, "a watcher came from the Hive itself"); Assert.True(h.Used <= op.WatchSize + 1); var near = Vector2.Distance(new(w.Ship.X, w.Ship.Z), new(h.GoX, h.GoZ)); Assert.InRange(near, op.WatchAt - 60, op.WatchAt + 60); } // v0.1.2: from what the colony knows (the ship), not from what is truly there
    }

    [Fact]
    public void AListeningPostHearsAColonyWithinReachAndNothingBeyond()
    {
        using var s = BattleSim.NewWar(5, Ground, With(("hive.hive.listen.hear", 700), ("hive.hive.listen.every", 1))); Run(s, 20); var m = s.HiveMindNow; var c = m.Places[1]; var post = Put(s, "listening_post", c.X + 500, c.Z, 1);
        Run(s, 40); var dots = new HeardDot[512]; var n = s.CopyHeard(dots); Assert.Contains(dots[..n], d => d.Kind == 1 && d.X == c.X && d.Z == c.Z);
        Assert.All(dots[..n], d => Assert.True(Vector2.Distance(new(d.X, d.Z), new(post.X, post.Z)) <= 700.5f, "a dot beyond the post's reach")); Assert.Equal(n, s.War.Heard);
    }

    [Fact]
    public void AWarMidOpeningSavesAndLoads()
    {
        using var s = BattleSim.NewWar(5, Ground); Run(s, 40); var m = s.HiveMindNow; var nest = Houses(s).First(h => h.Used > 0 && m.PlaceOf[h.I] == 1 && m.Doing[h.I] == HiveMind.Home); s.Do(new Cheat(CheatKind.Burst, X: nest.X, Z: nest.Z, Size: 5)); Run(s, 20 * 5);
        Assert.True(m.Places[1].AwakeAt >= 0); var file = Path.Combine(Path.GetTempPath(), $"dirtside opening {Environment.ProcessId}.war");
        try { WarSave.Take(s, new SaveInfo("opening", "", default, 0, "", "")).Write(file); using var l = WarSave.Load(file); var lm = l.HiveMindNow; Assert.Equal(3, lm.Places.Count); Assert.True(lm.Places[1].AwakeAt >= 0, "the woken colony slept again after the load"); Assert.Equal(m.ColoniesLanded, lm.ColoniesLanded); Run(l, 200); Assert.False(l.War.Awake); }
        finally { File.Delete(file); }
    }
}
