using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>Build 4, the research track: the research queue (OrderKind.Research) keeps the right head, and a research whose prerequisites aren't known never starts. Does-it-break checks only.</summary>
public class B4ResearchTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static BattleData With(params (string, float)[] changed) => BattleNumbers.Own(0, 0).Make(changed.ToDictionary(c => c.Item1, c => c.Item2));
    private static object Field(object o, string name) => (o.GetType().GetField(name, Any)?.GetValue(o) ?? o.GetType().GetProperty(name, Any)!.GetValue(o))!;
    private static object? Call(object o, string name, params object[] args) => o.GetType().GetMethod(name, Any)!.Invoke(o, args);
    private static BattleSim War() { var s = BattleSim.NewWar(5, new WarSetup(Half: 600, Apart: 600, Squads: 1, Bugs: 0, Stock: 4), With(("war.start.engineers", 0), ("war.steady.landed", 0))); for (var t = 0; t < 40; t++) s.Step(); return s; }
    private static object Ship(BattleSim s) => Field(Field(s, "_w"), "Ship");
    private static int Make(BattleSim s, string name) => s.Makes.First(m => m.Name == name).Number;
    private static string[] Queue(BattleSim s) { var into = new int[64]; var n = s.CopyResearch(into); return into[..n].Select(m => s.Makes[m].Name).ToArray(); }
    private static void Research(BattleSim s, string name, float x) => s.Give(new Order(OrderKind.Research, -1, x, What: Make(s, name)));
    private static int Iron(BattleSim s) => (int)Call(s, "Stored", Side.Humans, Good.Iron)!;

    /// <summary>Add brings the missing prerequisites in front; front moves a research (with its prerequisites) to the head; remove takes out what waits on it too.
    /// The research going on when the head changes is paid back.</summary>
    [Fact]
    public void TheQueueKeepsTheRightHead()
    {
        using var s = War();
        // v0.1.1 (owed-rules): the tank researches need Steel (the owner's A5: steel on heavy vehicles, tanks and howitzer tanks), so tanks brings the whole steel line in front of it
        Research(s, "tanks", 0); Assert.Equal(["artillery", "steam_power", "electric_mining", "power_lines", "electric_smelting", "steelmaking", "howitzer_tank", "tanks"], Queue(s));
        Research(s, "artillery", -1); Assert.Equal(["steam_power", "electric_mining", "power_lines", "electric_smelting", "steelmaking"], Queue(s)); // the tanks waited on it
        Research(s, "steam_power", -1); Assert.Empty(Queue(s));
        // the queue's moves, on a short line (rocketry waits on artillery)
        Research(s, "rocketry", 0); Assert.Equal(["artillery", "rocketry"], Queue(s));
        Research(s, "steam_power", 0); Assert.Equal(["artillery", "rocketry", "steam_power"], Queue(s));
        Research(s, "rocketry", 0); Assert.Equal(3, Queue(s).Length); // never twice
        var before = Iron(s); for (var t = 0; t < 40 && !(bool)Field(Ship(s), "RPaid"); t++) s.Step(); Assert.True((bool)Field(Ship(s), "RPaid")); Assert.True(Iron(s) < before);
        Research(s, "steam_power", 1); Assert.Equal(["steam_power", "artillery", "rocketry"], Queue(s)); Assert.Equal(before, Iron(s)); Assert.False((bool)Field(Ship(s), "RPaid"));
        Research(s, "rocketry", 1); Assert.Equal(["artillery", "rocketry", "steam_power"], Queue(s));
        Research(s, "artillery", -1); Assert.Equal(["steam_power"], Queue(s)); // rocketry waited on it
        for (var t = 0; t < 20 * 200 && Queue(s).Length > 0; t++) s.Step(); Assert.Empty(Queue(s)); Assert.Contains("steam_power", (HashSet<string>)Field(Field(s, "_w"), "Known"));
    }

    /// <summary>A research whose prerequisite isn't known can't be ordered on its own, and even put at the head of the queue by force it never starts.</summary>
    [Fact]
    public void AResearchWithAnUnmetPrerequisiteCannotStart()
    {
        using var s = War(); var ship = Ship(s); var queue = (List<int>)Field(ship, "Queue"); var number = (int)Field(ship, "Number"); var howitzer = Make(s, "howitzer_tank");
        s.Give(new Order(OrderKind.Make, number, What: howitzer)); Assert.Empty(Queue(s)); // the old way in is refused
        Research(s, "howitzer_tank", 0); Assert.Equal("artillery", Queue(s)[0]); // the new way puts its prerequisite first
        Research(s, "artillery", -1); Research(s, "steam_power", -1); Assert.Empty(Queue(s)); // v0.1.1 (owed-rules): it brought the steel line too
        queue.Add(howitzer); ((List<int>)Field(ship, "For")).Add(-1); for (var t = 0; t < 20 * 30; t++) s.Step();
        Assert.Equal(0f, (float)Field(ship, "RPart")); Assert.False((bool)Field(ship, "RPaid")); Assert.DoesNotContain("howitzer_tank", (HashSet<string>)Field(Field(s, "_w"), "Known"));
    }
}
