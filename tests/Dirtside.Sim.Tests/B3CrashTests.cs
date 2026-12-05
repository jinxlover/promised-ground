using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>Build 3, integration: one crash check (the owner: "only test for things that will crash the program"). A small war with every Build 3 thing in it at once,
/// stepped three minutes of game time. It asks only that nothing throws and the war still answers; nothing here is about balance or how it plays.</summary>
public class B3CrashTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static object Field(object o, string name) => o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object[] args) => o.GetType().GetMethod(name, Any)!.Invoke(o, args);

    [Fact]
    public void AWarWithEveryNewThingRunsThreeMinutes()
    {
        using var s = BattleSim.NewWar(9, new WarSetup(Half: 1500, Apart: 2400, Squads: 8, Bugs: 200, Stock: 20),
            BattleNumbers.Own(0, 0).Make(new Dictionary<string, float> { ["war.start.engineers"] = 2, ["war.medics.calm"] = 2, ["hive.hive.fireNests"] = 1 }));
        for (var t = 0; t < 20; t++) s.Step();

        // The Hive knows every lesson (smoke, soak, flame, gas, HE); the player knows every research.
        for (var l = 0; l < 5; l++) s.Do(new Cheat(CheatKind.Teach, l));
        var known = (HashSet<string>)Field(Field(s, "_w"), "Known"); foreach (var m in s.Makes) if (m.Made == Made.Research) known.Add(m.Name);

        // One of every building the player can build, finished, and one more as an outline for the Engineers; in a ring round the ship.
        Assert.True(s.Building(s.War.Ours, out var ship)); var kinds = s.BuildingKinds; var a = 0f; int bunker = -1; float bx = 0, bz = 0;
        foreach (var k in kinds)
        {
            if (!k.CanBuild || k.Side != Side.Humans) continue;
            for (var built = 0; built < 2; built++)
            {
                a += 0.37f; float x = ship.X + MathF.Cos(a) * (70 + 9 * a), z = ship.Z + MathF.Sin(a) * (70 + 9 * a);
                if (Call(s, "Place", k.Number, x, z, a, built == 0 ? 1f : 0f) is { } placed && k.Name == "bunker" && built == 0) { bunker = (int)Field(placed, "Number"); bx = x; bz = z; }
            }
        }
        Assert.True(bunker >= 0, "no bunker could be placed");

        // Every make at the ship (research, people, trucks, the Plough, kits); the ship's meeting point on the bunker.
        foreach (var m in s.Makes) if (m.Side == Side.Humans) s.Give(new Order(OrderKind.Make, ship.Number, What: m.Number, X: 0));
        s.Give(new Order(OrderKind.Rally, ship.Number, bx, bz, What: bunker + 1));

        // Squads: two join into a band, one goes into the bunker, one boards a truck, two go to the commander (Advance).
        var g = new GroupInfo[512]; var n = s.CopyGroups(g); var squads = g[..n].Where(x => x.Side == Side.Humans && x.Kind == GroupKind.Squad && x.Able > 0).ToArray();
        Assert.True(squads.Length >= 6, $"only {squads.Length} squads");
        s.Give(new Order(OrderKind.Join, squads[0].Number, What: squads[1].Number));
        s.Give(new Order(OrderKind.Move, squads[2].Number, bx, bz, What: 2));
        var b = (Body[])Field(s, "_b"); var truck = -1; for (var i = 0; i < b.Length && truck < 0; i++) if (b[i].Side == Side.Humans && b[i].Role == Role.Driver && b[i].Act != Act.Dead) truck = i;
        if (truck >= 0) s.Give(new Order(OrderKind.Move, squads[3].Number, b[truck].X, b[truck].Z, What: 2));
        s.Give(new Order(OrderKind.Auto, squads[4].Number, What: 2)); s.Give(new Order(OrderKind.Auto, squads[5].Number, What: 2));

        // Bugs at the front: Glue bugs (gas and HE now known) and Flame bugs, near the band.
        int Put(string name) { for (var i = 0; i < s.Puttable.Count; i++) if (s.Puttable[i].Name == name) return i; throw new InvalidOperationException(name); }
        var q = squads[0]; var glue = s.Do(new Cheat(CheatKind.Put, Put("Glue bugs"), 8, q.X + 45, q.Z)); var flame = s.Do(new Cheat(CheatKind.Put, Put("Flame bugs"), 6, q.X - 45, q.Z));
        Assert.True(char.IsDigit(glue[0]) && char.IsDigit(flame[0]), $"bugs not put: {glue}; {flame}");
        // Their households are sent at the band (for the first 30 s the bugs take our orders), so the Flame bugs and Glue bugs really fight.
        s.Do(new Cheat(CheatKind.CommandBugs, 1)); n = s.CopyGroups(g); var sent = 0;
        foreach (var h in g[..n]) if (h.Side == Side.Bugs && h.Kind == GroupKind.Household && MathF.Abs(h.Z - q.Z) < 40 && MathF.Abs(MathF.Abs(h.X - q.X) - 45) < 40) { s.Give(new Order(OrderKind.Attack, h.Number, q.X, q.Z)); sent++; }
        Assert.True(sent > 0, "no household of the bugs put there");

        for (var t = 0; t < 3 * 60 * ISimView.TicksPerSecond; t++)
        {
            s.Step();
            if (t == 600) { s.Do(new Cheat(CheatKind.CommandBugs, 0)); n = s.CopyGroups(g); var band = g[..n].FirstOrDefault(x => x.Number == squads[0].Number); if (band.Able > 0) s.Give(new Order(OrderKind.Part, band.Number)); }
        }
        var tapers = 0; foreach (ref readonly var x in b.AsSpan()) if (x.Role == Role.Taper && x.Side == Side.Bugs) tapers++; Assert.True(tapers > 0, "no Flame bug was ever in the war");
        Assert.True(s.Building(s.War.Ours, out _), "the ship is gone from the war's answers");
        Assert.True(s.CopyGroups(g) > 0);
    }
}
