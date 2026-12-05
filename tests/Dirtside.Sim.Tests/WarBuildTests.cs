using System.Numerics;
using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;
using Dirtside.Sim.Save;
using Xunit.Abstractions;

namespace Dirtside.Sim.Tests;

/// <summary>Engineers build everything (and only while they work), defences, the ship's two lines, research, pits that give their gun back, squads' own engineers, filling a squad, walls that fall.</summary>
public class WarBuildTests(ITestOutputHelper said)
{
    private static readonly WarSetup Small = new(Half: 600, Apart: 600, Squads: 2, Bugs: 0, Stock: 4);
    private static BattleData With(params (string, float)[] changed) => BattleNumbers.Own(0, 0).Make(changed.ToDictionary(c => c.Item1, c => c.Item2));
    private static object Field(object o, string name) => o.GetType().GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(o)!;
    private static object? Call(object o, string name, params object[] args) => o.GetType().GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(o, args);
    private static Squad[] Squads(BattleSim s) => (Squad[])Field(s, "_squads");
    private static Body[] Bodies(BattleSim s) => (Body[])Field(s, "_b");
    private static List<GroupInfo> Groups(BattleSim s, GroupKind kind) { var g = new GroupInfo[1024]; var n = s.CopyGroups(g); return g[..n].Where(x => x.Kind == kind && x.Able > 0 && x.Side == Side.Humans).ToList(); }
    private static BuildingNow B(BattleSim s, int number) { s.Building(number, out var b); return b; }
    private static int Has(BattleSim s, int building, Good g) { var into = new StoreNow[16]; var n = s.CopyStore(building, into); for (var k = 0; k < n; k++) if (into[k].Good == g) return into[k].Has; return 0; }
    private static int Stock(BattleSim s, Good g) { var into = new StockNow[16]; var n = s.CopyStocks(Side.Humans, into); for (var k = 0; k < n; k++) if (into[k].Good == g) return into[k].Has; return 0; }
    private static int Newest(BattleSim s, int kind) { var all = new BuildingNow[2048]; var n = s.CopyBuildings(all); return all[..n].Where(b => b.Kind == kind).Max(b => b.Number); }

    /// <summary>Puts a building down by order near a place: the first spot the rules allow, searched outwards. Its number.</summary>
    private static int Order(BattleSim s, string name, Vector2 at, int group = -1, Vector2? to = null)
    {
        var kind = WarTests.Kind(s, name); for (var r = 0f; r < 400; r += 6) for (var a = 0; a < 24; a++)
        {
            var p = at + r * new Vector2(MathF.Cos(a * MathF.Tau / 24), MathF.Sin(a * MathF.Tau / 24)); var e = to is { } t ? p + t : p + new Vector2(0, 10); var o = new Order(OrderKind.Build, group, p.X, p.Y, e.X, e.Y, What: kind);
            var g = s.CanBuild(o); if (!g.Can || !g.CanPay) continue; s.Give(o); s.Step(); return Newest(s, kind);
        }
        throw new Xunit.Sdk.XunitException($"nowhere for a {name} near {at.X:0}, {at.Y:0}");
    }

    private static bool AllUp(BattleSim s, IEnumerable<int> numbers) => numbers.All(n => B(s, n).Built >= 1);

    [Fact]
    public void TwoTeamsBuildNearAndSixKilometresOutAndNothingRisesWithNobodyThere()
    {
        using var s = BattleSim.NewWar(3, WarSetup.Standard with { Squads = 0, Bugs = 600, Stock = 4 }, null, 4); var n = s.War; var ship = B(s, n.Ours); var hive = B(s, n.Theirs); var home = new Vector2(ship.X, ship.Z);
        Assert.Equal(2, Groups(s, GroupKind.Engineers).Count); var p = new PatchNow[512]; var pn = s.CopyPatches(p); var patches = p[..pn].Where(x => x.Left > 0 && x.Good is Good.Iron or Good.Coal or Good.Copper).ToList();
        var near = patches.MinBy(x => Vector2.Distance(new(x.X, x.Z), home)); var side = Vector2.Normalize(new Vector2(hive.X, hive.Z) - home);

        int[] Base(Vector2 field, Vector2 at)
        {
            var mine = Order(s, "mine", field); var works = Order(s, "ammo_works", at + side * 40); var depot = Order(s, "depot", at + side * 70); var trench = Order(s, "trench_line", at + side * 100, -1, new Vector2(-side.Y, side.X) * 30);
            return [mine, works, depot, trench];
        }
        var first = Base(new(near.X, near.Z), home); var t0 = s.Tick; for (var i = 0; i < 20 * 60 * 20 && !AllUp(s, first); i++) s.Step();
        Assert.True(AllUp(s, first), "near: " + string.Join("; ", first.Select(x => $"{B(s, x).Built:P0} {B(s, x).Why}")));
        said.WriteLine($"near the ship: mine, works, depot and a 30 m trench line stand after {(s.Tick - t0) / 20f / 60:0.0} game minutes, two teams");

        var far = patches.Where(x => Vector2.Distance(new(x.X, x.Z), home) is > 4500 and < 8000).MinBy(x => MathF.Abs(Vector2.Distance(new(x.X, x.Z), home) - 6000)); var at = new Vector2(far.X, far.Z);
        var second = Base(at, at + new Vector2(side.Y, -side.X) * 60); var t1 = s.Tick; for (var i = 0; i < 20 * 20; i++) s.Step();
        Assert.All(second, x => Assert.Equal(0, B(s, x).Built)); // 20 s later, 6 km away: nobody there yet, nothing has risen
        Assert.Equal("Waiting for Engineers", B(s, second[0]).Why);
        for (var i = 0; i < 90 * 60 * 20 && !AllUp(s, second); i++) s.Step();
        Assert.True(AllUp(s, second), "far: " + string.Join("; ", second.Select(x => $"{B(s, x).Built:P0} {B(s, x).Why}")) + "; teams at " + string.Join(", ", Groups(s, GroupKind.Engineers).Select(g => $"{g.X:0},{g.Z:0} {g.Doing}")));
        said.WriteLine($"{Vector2.Distance(at, home) / 1000:0.0} km out: the same stand after {(s.Tick - t1) / 20f / 60:0.0} game minutes more");
    }

    [Fact]
    public void WithNoEngineersNothingRises()
    {
        using var s = BattleSim.NewWar(5, Small, With(("war.start.engineers", 0))); var ship = B(s, s.War.Ours); var depot = Order(s, "depot", new(ship.X - 60, ship.Z + 80));
        for (var i = 0; i < 2400; i++) s.Step(); Assert.Equal(0, B(s, depot).Built); Assert.Equal("No Engineers left: the ship makes more", B(s, depot).Why);
        s.Give(new Order(OrderKind.Make, s.War.Ours, What: WarTests.Make(s, "engineers"))); for (var i = 0; i < 6000 && B(s, depot).Built < 1; i++) s.Step(); Assert.True(B(s, depot).Built >= 1, "a new team built nothing: " + B(s, depot).Why);
    }

    [Fact]
    public void ResearchGoesOnWhileSquadsAreMadeAndOpensThings()
    {
        using var s = BattleSim.NewWar(5, Small, With(("war.makes.bigger_trucks.seconds", 20), ("war.makes.officers.seconds", 10), ("war.makes.squad.seconds", 15))); var ship = s.War.Ours;
        Assert.Equal(5, s.Makes.Count(m => m.Made == Made.Research && m.Side == Side.Humans)); Assert.StartsWith("First: ", s.Makes.First(m => m.Name == "officer").Why);
        s.Give(new Order(OrderKind.Make, ship, What: WarTests.Make(s, "squad"))); s.Give(new Order(OrderKind.Make, ship, What: WarTests.Make(s, "squad"))); s.Give(new Order(OrderKind.Make, ship, What: WarTests.Make(s, "bigger_trucks")));
        for (var i = 0; i < 100; i++) s.Step(); var q = new QueueNow[8]; var k = s.CopyQueue(ship, q); Assert.Equal(3, k); Assert.True(q[0].Part > 0 && q[2].Part > 0 && q[1].Part == 0, $"both lines at once: {q[0].Part:0.00} {q[1].Part:0.00} {q[2].Part:0.00}");
        var before = Squads(s).Count(x => x.Able > 0 && x.Trade == Trade.Soldiers); for (var i = 0; i < 700; i++) s.Step();
        Assert.True(s.Makes.First(m => m.Name == "bigger_trucks").Done); Assert.Equal(before + 2, Squads(s).Count(x => x.Able > 0 && x.Trade == Trade.Soldiers)); Assert.Equal(1.5f, (float)Call(s, "Raised", "supply.truckCarries")!, 3);
        s.Give(new Order(OrderKind.Make, ship, What: WarTests.Make(s, "officers"))); for (var i = 0; i < 400; i++) s.Step(); Assert.DoesNotContain("First", s.Makes.First(m => m.Name == "officer").Why);
    }

    [Fact]
    public void GunWorksHowitzerPitAndThePitGivesItsGunBack()
    {
        using var s = BattleSim.NewWar(7, Small with { Stock = 8 }, With(("war.makes.artillery.seconds", 5), ("war.buildings.gun_works.seconds", 20), ("war.recipes.howitzer.seconds", 10), ("war.start.workers", 12), ("war.start.mortars", 0), ("war.start.trucks", 8)));
        var ship = B(s, s.War.Ours); s.Give(new Order(OrderKind.Make, ship.Number, What: WarTests.Make(s, "artillery"))); for (var i = 0; i < 200; i++) s.Step();
        var works = Order(s, "gun_works", new(ship.X - 40, ship.Z - 90)); for (var i = 0; i < 6000 && B(s, works).Built < 1; i++) s.Step(); Assert.True(B(s, works).Built >= 1, "the gun works wasn't built: " + B(s, works).Why);
        s.Give(new Order(OrderKind.Switch, works, What: s.Recipes.First(r => r.Shown == "Howitzer").Number)); var guns = 0; for (var i = 0; i < 30000 && guns == 0; i++) { s.Step(); if (i % 100 == 0) guns = Stock(s, Good.Howitzer); } s.Give(new Order(OrderKind.Switch, works, What: -1)); for (var i = 0; i < 400; i++) s.Step(); guns = Stock(s, Good.Howitzer); // no more, so the count stands still
        var ln = new LineNow[64]; var lc = s.CopyLines(ln); Assert.True(guns > 0, $"no howitzer came to the ship: {B(s, works).Why}; ship iron {Has(s, ship.Number, Good.Iron)} copper {Has(s, ship.Number, Good.Copper)}, works iron {Has(s, works, Good.Iron)} copper {Has(s, works, Good.Copper)} howitzers {Has(s, works, Good.Howitzer)}; trucks {s.War.Trucks} idle {s.War.TrucksIdle}, workers {s.War.Workers}; lines: {string.Join("; ", ln[..lc].Select(l => $"{l.From}>{l.To} {l.State} {l.Why}"))}"); var pit = Order(s, "howitzer_pit", new(ship.X - 80, ship.Z + 60)); Assert.Equal(guns - 1, Stock(s, Good.Howitzer));
        for (var i = 0; i < 4000 && B(s, pit).Built < 1; i++) s.Step(); Assert.True(B(s, pit).Built >= 1, "the pit wasn't built: " + B(s, pit).Why); Assert.Single(Groups(s, GroupKind.Howitzers));
        s.Give(new Order(OrderKind.Remove, pit)); s.Step(); Assert.Equal(guns, Stock(s, Good.Howitzer)); // whole, in the nearest store Assert.Empty(Groups(s, GroupKind.Howitzers));
        var again = Order(s, "howitzer_pit", new(ship.X + 70, ship.Z + 60)); for (var i = 0; i < 4000 && B(s, again).Built < 1; i++) s.Step(); Assert.Single(Groups(s, GroupKind.Howitzers)); // the gun moved
    }

    [Fact]
    public void ASquadsEngineerStaysOnHisPlaceUnlessALineIsDrawn()
    {
        // The owner's ghosts must stay true (sceptic, 5 December 2026): with the standard kit of 0 he heaps nothing by himself.
        using var s = BattleSim.NewWar(9, Small with { Squads = 1 }, With(("war.start.engineers", 0))); var q = Squads(s).First(x => x.Able > 0 && x.Trade == Trade.Soldiers);
        for (var i = 0; i < 20 * 90; i++) s.Step(); Assert.Equal(0, q.Heaped);
    }

    [Fact]
    public void ASquadsEngineerHeapsBanksWhereItStandsAndNothingElse()
    {
        using var s = BattleSim.NewWar(9, Small with { Squads = 1 }, With(("war.start.engineers", 0), ("war.builders.kit", 8))); var q = Squads(s).First(x => x.Able > 0 && x.Trade == Trade.Soldiers); var ship = B(s, s.War.Ours); var depot = Order(s, "depot", new(q.X + 15, q.Z));
        for (var i = 0; i < 20 * 90; i++) s.Step(); Assert.Equal(8, q.Heaped); Assert.Equal(0, B(s, depot).Built); // his kit: eight banks; a depot is not his to build
        var g = (Footing)Field(s, "_g"); var at = (Vector2)Call(s, "HeapSpot", q, 3)!; Assert.True(g.Drawn(at.X, at.Y) - g.Drawn(at.X + 30, at.Y + 30) > -5, "sanity");
        var line = Order(s, "bank", new(q.X + 10, q.Z - 12), -1, new Vector2(0, 24)); for (var i = 0; i < 20 * 600 && B(s, line).Built < 1; i++) s.Step(); Assert.True(B(s, line).Built >= 1, $"the bank line beside the squad: {B(s, line).Built:P0}, {B(s, line).Why}");
        said.WriteLine($"bank line of 24 m heaped by the squad's engineer alone in {s.Tick / 20f:0} s of war");
    }

    /// <summary>The sceptic, 5 December 2026: "Fill a squad" said nobody was short while the dead still lay on the field, and always filled the thinnest. Now the new man takes a dead man's place at once, in the squad chosen.</summary>
    [Fact]
    public void FillingTakesTheDeadMansPlaceAtOnceInTheChosenSquad()
    {
        using var s = BattleSim.NewWar(11, Small with { Squads = 3 }); var b = Bodies(s); var soldiers = Squads(s).Where(x => x.Able > 0 && x.Trade == Trade.Soldiers).ToArray(); var thin = soldiers[0]; var chosen = soldiers[1];
        for (var m = 6; m < 10; m++) { b[thin.First + m].Act = Act.Dead; b[thin.First + m].Gone = false; } b[chosen.First + 9].Act = Act.Dead; b[chosen.First + 9].Gone = false; // all still lying on the field
        for (var i = 0; i < 10; i++) s.Step(); var refill = WarTests.Make(s, "refill"); Assert.Equal("", s.Makes[refill].Why); var able = chosen.Able; var thinAble = thin.Able;
        s.Give(new Order(OrderKind.Make, s.War.Ours, chosen.I + 1, What: refill)); for (var i = 0; i < 200; i++) s.Step(); Assert.Equal(able + 1, chosen.Able); Assert.Equal(thinAble, thin.Able);
        s.Give(new Order(OrderKind.Make, s.War.Ours, What: refill)); for (var i = 0; i < 200; i++) s.Step(); Assert.Equal(thinAble + 1, thin.Able); // none chosen: the thinnest
    }

    /// <summary>The sceptic: a war's trench line was only lowered ground. Now its floor protects (DugIn), and orders put men on it. The owner, Build 3 (item 16): squads stood in lines beside
    /// trenches. A right-click on or near one (5 m aside), one with the trench along the way they march, and a line dragged along one each put nearly the whole squad IN it.</summary>
    [Fact]
    public void ATrenchLineIsStoodInAndProtects() => TrenchLines(null);

    internal void TrenchLines(BattleData? data)
    {
        using var s = BattleSim.NewWar(9, Small with { Squads = 1 }, data); var ship = B(s, s.War.Ours); var q = Groups(s, GroupKind.Squad)[0]; var from = new Vector2(q.X, q.Z);
        var line = Order(s, "trench_line", new(ship.X + 40, ship.Z - 50), -1, new Vector2(0, 30)); var way = Vector2.Normalize(new Vector2(ship.X - 60, ship.Z + 40) - from); var march = Order(s, "trench_line", from + way * 45, -1, way * 30);
        for (var i = 0; i < 20 * 1800 && !AllUp(s, [line, march]); i++) s.Step(); var t = B(s, line); var m = B(s, march); Assert.True(t.Built >= 1 && m.Built >= 1, $"the trench lines weren't dug: {t.Why} {m.Why}");
        var g = (Footing)Field(s, "_g"); Assert.True(g.DugIn(t.X, t.Z), "its middle isn't dug in"); Assert.False(g.DugIn(t.X + 6, t.Z), "6 m beside it counts as in it");
        q = Groups(s, GroupKind.Squad)[0]; var posts = new PostGuess[32];
        void In(Order o, string what) { var n = s.CopyPosts(o, posts); Assert.True(n >= 9, $"{what}: only {n} men"); var inside = posts[..n].Count(p => p.Trench); said.WriteLine($"{what}: {inside} of {n} ghosts in the trench"); Assert.True(inside >= n - 2, $"{what}: only {inside} of {n} would stand in the trench"); }
        In(new Order(OrderKind.Move, q.Number, t.X + 5, t.Z), "a click 5 m beside it");
        In(new Order(OrderKind.Move, q.Number, m.X, m.Z), "a click on one running along the march");
        In(new Order(OrderKind.Move, q.Number, t.X + 0.6f, t.Z - 9, t.X + 0.6f, t.Z + 9, What: 1), "a line dragged along it");
    }

    /// <summary>The sceptic: the goal couldn't be found. Orbit saw the Hive: a circle that holds it, until it is found.</summary>
    [Fact]
    public void TheHiveIsInsideTheCircleOrbitSaw()
    {
        using var s = BattleSim.NewWar(5, new WarSetup(Half: 4000, Apart: 6000, Squads: 1, Bugs: 200)); var w = s.War; s.Building(w.Theirs, out var hive);
        Assert.True(w.GuessR > 0 && !w.HiveFound); Assert.True(Vector2.Distance(new(w.GuessX, w.GuessZ), new(hive.X, hive.Z)) < w.GuessR, "the Hive is outside the circle"); Assert.True(Vector2.Distance(new(w.GuessX, w.GuessZ), new(hive.X, hive.Z)) > 1, "the circle sits on the Hive itself");
    }

    [Fact]
    public void AThinSquadIsFilledAndTheNewManWalksToIt()
    {
        using var s = BattleSim.NewWar(11, Small with { Squads = 2 }); var b = Bodies(s); var q = Squads(s).Where(x => x.Able > 0 && x.Trade == Trade.Soldiers).Last(); for (var m = 7; m < 10; m++) { b[q.First + m].Act = Act.Dead; b[q.First + m].Gone = true; }
        for (var i = 0; i < 10; i++) s.Step(); var able = q.Able; var refill = WarTests.Make(s, "refill"); Assert.Equal("", s.Makes[refill].Why); s.Give(new Order(OrderKind.Make, s.War.Ours, What: refill)); for (var i = 0; i < 200; i++) s.Step(); Assert.Equal(able + 1, q.Able);
        var man = Enumerable.Range(q.First, q.Count).First(i => b[i].Able && b[i].Slot == 7); for (var i = 0; i < 2400; i++) s.Step(); Assert.True(Vector2.Distance(new(b[man].X, b[man].Z), new(q.PostX[7], q.PostZ[7])) < 12, $"he stands {Vector2.Distance(new(b[man].X, b[man].Z), new(q.PostX[7], q.PostZ[7])):0} m from his place");
    }

    [Fact]
    public void ShellsAndRiflesBringDownBuildingsAndAPitWithoutADepotSaysSo()
    {
        using (var s = BattleSim.NewWar(13, Small with { Squads = 0 }, With(("war.start.howitzers", 2), ("war.start.mortars", 0), ("war.buildings.hive.health", 4000))))
        {
            var hive = B(s, s.War.Theirs); var guns = Groups(s, GroupKind.Howitzers); Assert.NotEmpty(guns); foreach (var g in guns) s.Give(new Order(OrderKind.Fire, g.Number, hive.X, hive.Z, hive.X, hive.Z, What: (int)FireSize.UntilTold));
            for (var i = 0; i < 20 * 600 && s.End == BattleEnd.None; i++) s.Step(); Assert.True(B(s, hive.Number).Ruin, $"the Hive stands at {B(s, hive.Number).Health:0}"); said.WriteLine($"two howitzers brought down a Hive of 4,000 in {s.Tick / 20f:0} s");
        }
        using (var s = BattleSim.NewWar(13, Small with { Squads = 3 }, With(("war.buildings.hive.health", 1500), ("war.buildings.hive.armour", 2), ("war.start.mortars", 0))))
        {
            var hive = B(s, s.War.Theirs); foreach (var g in Groups(s, GroupKind.Squad)) s.Give(new Order(OrderKind.Attack, g.Number, hive.X, hive.Z));
            for (var i = 0; i < 20 * 900 && s.End == BattleEnd.None; i++) s.Step(); Assert.True(B(s, hive.Number).Ruin, $"rifles left the Hive at {B(s, hive.Number).Health:0}"); said.WriteLine($"three squads' rifles brought down a Hive of 1,500 with armour 2 in {s.Tick / 20f:0} s");
        }
        using (var s = BattleSim.NewWar(13, Small, With(("war.start.howitzers", 1), ("war.start.mortars", 0))))
        {
            var ship = B(s, s.War.Ours); var pit = (Structure)Call(s, "Place", WarTests.Kind(s, "howitzer_pit"), ship.X + 300, ship.Z - 300, 0f, 1f)!; for (var i = 0; i < 40; i++) s.Step();
            Assert.Equal("No shells: no depot within 250 m", B(s, pit.Number).Why); Assert.Equal("Too near another mine: 25 m between them", MineBeside(s));
        }
    }

    private static string MineBeside(BattleSim s)
    {
        var p = new PatchNow[64]; var n = s.CopyPatches(p); var f = p[..n].First(x => x.Left > 0); var mine = Order(s, "mine", new(f.X, f.Z)); var m = B(s, mine);
        return s.CanBuild(new Order(OrderKind.Build, -1, m.X + 16, m.Z, m.X + 16, m.Z + 10, What: WarTests.Kind(s, "mine"))).Why;
    }

    [Fact]
    public void BuildingIsTheSameWarOnOneAndFourThreadsAndASaveInTheMiddleLoadsTheSame()
    {
        ulong Play(int threads)
        {
            using var s = BattleSim.NewWar(17, Small, null, threads); var ship = B(s, s.War.Ours); var a = Order(s, "depot", new(ship.X - 70, ship.Z + 90)); var t = Order(s, "trench_line", new(ship.X - 40, ship.Z - 80), -1, new Vector2(40, 0)); Order(s, "bunker", new(ship.X + 60, ship.Z + 80));
            s.Give(new Order(OrderKind.Make, ship.Number, What: WarTests.Make(s, "artillery"))); s.Give(new Order(OrderKind.Make, ship.Number, What: WarTests.Make(s, "squad")));
            for (var i = 0; i < 600 || B(s, t).Built is <= 0 or >= 1; i++) { s.Step(); if (i > 20000) break; } Assert.InRange(B(s, t).Built, 0.01f, 0.99f); // in the middle of digging
            var file = Path.Combine(Path.GetTempPath(), $"dirtside building {Guid.NewGuid():N}.war"); WarSave.Take(s, new SaveInfo("test", "own", new DateTime(2026, 12, 5), 1, "", "test")).Write(file);
            using (var back = WarSave.Load(file, threads)) { Assert.Equal(s.Hash(), back.Hash()); for (var i = 0; i < 600; i++) { back.Step(); s.Step(); } Assert.Empty(back.DiffersFrom(s)); Assert.Equal(s.Hash(), back.Hash()); } File.Delete(file);
            for (var i = 0; i < 6000; i++) s.Step(); Assert.True(B(s, a).Built >= 1 && B(s, t).Built >= 1, $"not all built: depot {B(s, a).Built:P0} {B(s, a).Why}, trench {B(s, t).Built:P0} {B(s, t).Why}"); return s.Hash();
        }
        Assert.Equal(Play(1), Play(4));
    }
}
