using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>Build 3, integration: one crash check (the owner: "only test for things that will crash the program"). A small war with every Build 3 thing in it at once,
/// stepped three minutes of game time. It asks only that nothing throws and the war still answers; nothing here is about balance or how it plays.
/// Final pass: the joined work too (a trench, a bunker and a truck, a meeting point on the bunker, four Engineer squads on one site, a Plough made and digging,
/// a kit fitted at the fitting hall, experience in contact, three squads joined the way J joins them).</summary>
public class B3CrashTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static object Field(object o, string name) => o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object[] args) => o.GetType().GetMethod(name, Any)!.Invoke(o, args);

    [Fact]
    public void AWarWithEveryNewThingRunsThreeMinutes()
    {
        using var s = BattleSim.NewWar(9, new WarSetup(Half: 1500, Apart: 2400, Squads: 10, Bugs: 200, Stock: 20),
            BattleNumbers.Own(0, 0).Make(new Dictionary<string, float> { ["war.start.engineers"] = 4, ["war.start.workers"] = 12, ["war.start.iron"] = 3000, ["war.makes.plough.seconds"] = 1, ["war.makes.squad.seconds"] = 5, ["war.medics.calm"] = 2, ["hive.hive.fireNests"] = 1 }));
        for (var t = 0; t < 20; t++) s.Step();

        // The Hive knows every lesson (smoke, soak, flame, gas, HE); the player knows every research.
        for (var l = 0; l < 5; l++) s.Do(new Cheat(CheatKind.Teach, l));
        var known = (HashSet<string>)Field(Field(s, "_w"), "Known"); foreach (var m in s.Makes) if (m.Made == Made.Research) known.Add(m.Name);
        ((Structure)Field(Field(s, "_w"), "Ship")).Has[(int)Good.Steel] += 200; // v0.1.1 (A5): the Construction Vehicle and the tanks cost steel

        // One of every building the player can build, finished, and one more as an outline for the Engineers; in a ring round the ship.
        Assert.True(s.Building(s.War.Ours, out var ship)); var kinds = s.BuildingKinds; var a = 0f; int bunker = -1, hall = -1; object? hallAt = null; float bx = 0, bz = 0, hx = 0, hz = 0;
        foreach (var k in kinds)
        {
            if (!k.CanBuild || k.Side != Side.Humans) continue;
            for (var built = 0; built < 2; built++)
            {
                a += 0.37f; float x = ship.X + MathF.Cos(a) * (70 + 9 * a), z = ship.Z + MathF.Sin(a) * (70 + 9 * a);
                var placed = Call(s, "Place", k.Number, x, z, a, built == 0 ? 1f : 0f);
                if (placed is not null && k.Name == "bunker" && built == 0) { bunker = (int)Field(placed, "Number"); bx = x; bz = z; }
                else if (placed is not null && k.Name == "fitting_hall" && built == 0) { hall = (int)Field(placed, "Number"); hallAt = placed; hx = x; hz = z; }
            }
        }
        Assert.True(bunker >= 0 && hall >= 0, "no bunker or fitting hall could be placed");
        int Kind(string name) { for (var k = 0; k < kinds.Count; k++) if (kinds[k].Name == name) return k; throw new InvalidOperationException(name); }
        // A dug trench 40 m long for a squad to go into; an outline of a trench line for the Plough; an outline of a depot for four Engineer squads at once.
        var trench = Call(s, "Place", Kind("trench_line"), ship.X - 150, ship.Z - 150, 0f, 0f)!; trench.GetType().GetField("Long", Any)!.SetValue(trench, 40f); trench.GetType().GetField("Built", Any)!.SetValue(trench, 1f); typeof(BattleSim).GetMethod("Lay", Any, [trench.GetType()])!.Invoke(s, [trench]);
        float tx = (float)Field(trench, "X"), tz = (float)Field(trench, "Z");
        var line = Call(s, "Place", Kind("trench_line"), ship.X - 160, ship.Z + 200, MathF.PI / 2, 0f)!; line.GetType().GetField("Long", Any)!.SetValue(line, 60f); var lineNumber = (int)Field(line, "Number");
        var site = Call(s, "Place", Kind("depot"), ship.X + 120, ship.Z - 140, 0f, 0f)!; var siteNumber = (int)Field(site, "Number");

        // Every make at the ship (research, people, trucks, the Plough first, kits); the ship's meeting point on the bunker.
        s.Give(new Order(OrderKind.Make, ship.Number, What: s.Makes.First(m => m.Name == "plough").Number));
        foreach (var m in s.Makes) if (m.Side == Side.Humans) s.Give(new Order(OrderKind.Make, ship.Number, What: m.Number, X: 0));
        s.Give(new Order(OrderKind.Rally, ship.Number, bx, bz, What: bunker + 1));

        // Squads: three join into a band (as J does: the lowest number is the head, each other is told to join it), one goes into the bunker, one boards a truck,
        // two go to the commander (Advance), one into the trench, one to the fitting hall for a kit.
        var g = new GroupInfo[512]; var n = s.CopyGroups(g); var squads = g[..n].Where(x => x.Side == Side.Humans && x.Kind == GroupKind.Squad && x.Able > 0).OrderBy(x => x.Number).ToArray();
        Assert.True(squads.Length >= 9, $"only {squads.Length} squads");
        for (var j = 1; j < 3; j++) s.Give(new Order(OrderKind.Join, squads[0].Number, What: squads[j].Number));
        Assert.Equal(3, g[..s.CopyGroups(g)].First(x => x.Number == squads[0].Number).Squads);
        s.Give(new Order(OrderKind.Move, squads[2].Number, bx, bz, What: 2));
        var b = (Body[])Field(s, "_b"); var truck = -1; for (var i = 0; i < b.Length && truck < 0; i++) if (b[i].Side == Side.Humans && b[i].Role == Role.Driver && b[i].Act != Act.Dead) truck = i;
        if (truck >= 0) s.Give(new Order(OrderKind.Move, squads[3].Number, b[truck].X, b[truck].Z, What: 2));
        s.Give(new Order(OrderKind.Auto, squads[4].Number, What: 2)); s.Give(new Order(OrderKind.Auto, squads[5].Number, What: 2));
        s.Give(new Order(OrderKind.Move, squads[6].Number, tx, tz));
        var kits = new KitInfo[32]; var kn = s.CopyKits(kits);
        s.Give(new Order(OrderKind.Make, hall, squads[7].Number + 1, What: kits[..kn].First(x => x.Name == "kit_gun").Number)); s.Do(new Cheat(CheatKind.Bring, squads[7].Number, 0, hx, hz + 20));
        var engineers = g[..s.CopyGroups(g)].Where(x => x.Side == Side.Humans && x.Kind == GroupKind.Engineers && x.Able > 0).ToArray(); Assert.True(engineers.Length >= 4, $"only {engineers.Length} Engineer squads");
        foreach (var e in engineers) s.Give(new Order(OrderKind.Mend, e.Number, What: siteNumber));

        // Bugs at the front: Glue bugs (gas and HE now known) and Flame bugs, near the band.
        int Put(string name) { for (var i = 0; i < s.Puttable.Count; i++) if (s.Puttable[i].Name == name) return i; throw new InvalidOperationException(name); }
        var q = squads[0]; var glue = s.Do(new Cheat(CheatKind.Put, Put("Glue bugs"), 8, q.X + 45, q.Z)); var flame = s.Do(new Cheat(CheatKind.Put, Put("Flame bugs"), 6, q.X - 45, q.Z));
        Assert.True(char.IsDigit(glue[0]) && char.IsDigit(flame[0]), $"bugs not put: {glue}; {flame}");
        // Their households are sent at the band (for the first 30 s the bugs take our orders), so the Flame bugs and Glue bugs really fight.
        s.Do(new Cheat(CheatKind.CommandBugs, 1)); n = s.CopyGroups(g); var sent = 0;
        foreach (var h in g[..n]) if (h.Side == Side.Bugs && h.Kind == GroupKind.Household && MathF.Abs(h.Z - q.Z) < 40 && MathF.Abs(MathF.Abs(h.X - q.X) - 45) < 40) { s.Give(new Order(OrderKind.Attack, h.Number, q.X, q.Z)); sent++; }
        Assert.True(sent > 0, "no household of the bugs put there");

        var b2 = (Squad[])Field(s, "_squads"); var queue = (List<int>)Field(hallAt!, "Queue"); Assert.Single(queue);
        int mostOnSite = 0, inTrench = 0, inBunker = 0, riding = 0, plough = -1; var digging = false; var kitDone = false;
        for (var t = 0; t < 3 * 60 * ISimView.TicksPerSecond; t++)
        {
            s.Step();
            if (t == 600) { s.Do(new Cheat(CheatKind.CommandBugs, 0)); n = s.CopyGroups(g); var band = g[..n].FirstOrDefault(x => x.Number == squads[0].Number); if (band.Able > 0) s.Give(new Order(OrderKind.Part, band.Number)); }
            if (t % 20 != 0) continue;
            var on = 0; foreach (var q2 in b2) if (q2 is not null && q2.Trade == Trade.Engineers && q2.Able > 0 && q2.Site == siteNumber) on++; mostOnSite = Math.Max(mostOnSite, on);
            for (var i = 0; i < b.Length; i++) if (b[i].Side == Side.Humans && b[i].Able) { if (b[i].Where == 1) inTrench++; else if (b[i].Where == 3) inBunker++; else if (b[i].Where == 4) riding++; }
            kitDone |= queue.Count == 0;
            n = s.CopyGroups(g); for (var k = 0; k < n; k++) if (g[k].Kind == GroupKind.Plough && g[k].Able > 0)
            {
                if (plough < 0) { plough = g[k].Number; s.Give(new Order(OrderKind.Mend, plough, What: lineNumber)); }
                digging |= g[k].Doing.StartsWith("Digging");
            }
            // v0.1.5: stop as soon as everything below has been seen (it ran the whole three minutes).
            if (t > 600 && mostOnSite >= 2 && inTrench > 0 && inBunker > 0 && riding > 0 && plough >= 0 && digging && kitDone) { var seen = false; foreach (ref readonly var x in b.AsSpan()) seen |= x.Side == Side.Humans && x.Xp > 0; if (seen) break; }
        }
        Assert.True(mostOnSite >= 2, $"at most {mostOnSite} Engineer squads were on one site");
        Assert.True(inTrench > 0 && inBunker > 0 && riding > 0, $"in a trench {inTrench}, in the bunker {inBunker}, riding {riding} (man-samples)");
        Assert.True(plough >= 0 && digging, $"Plough {plough}, ever digging {digging}, the line {(float)Field(line, "Built"):P0} dug");
        Assert.True(kitDone, $"the kit never fitted: {Field(hallAt!, "Why")}");
        var xp = 0f; foreach (ref readonly var x in b.AsSpan()) if (x.Side == Side.Humans) xp = MathF.Max(xp, x.Xp); Assert.True(xp > 0, "no man gained experience in contact");
        var tapers = 0; foreach (ref readonly var x in b.AsSpan()) if (x.Role == Role.Taper && x.Side == Side.Bugs) tapers++; Assert.True(tapers > 0, "no Flame bug was ever in the war");
        Assert.True(s.Building(s.War.Ours, out _), "the ship is gone from the war's answers");
        Assert.True(s.CopyGroups(g) > 0);
    }
}
