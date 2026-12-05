using System.Text.Json;
using System.Text.Json.Nodes;
using Dirtside.Sim.Battle;

/// <summary>Numbers changed while a battle runs, and their descriptions.</summary>
public class ChangeTests
{
    private static BattleSim Make() => new(new BattleSetup(5, 900, 120, BattleField.Barrows(5), 4) { Gathered = true });
    private static readonly BattleNumbers N = BattleNumbers.Own(3000, 300);

    [Fact]
    public void ANumberChangedInTheMiddleActsAndNoChangeChangesNothing()
    {
        using var a = Make(); using var b = Make(); using var c = Make(); for (var i = 0; i < 700; i++) { if (i == 300) { b.Change(N.Make(new Dictionary<string, float>())); c.Change(N.Make(new Dictionary<string, float> { ["weapons.rifle.damage"] = 200, ["weapons.gun.damage"] = 250, ["weapons.rifle.pen"] = 10, ["weapons.gun.pen"] = 10 })); } a.Step(); b.Step(); c.Step(); }
        Assert.Equal(a.Hash(), b.Hash()); Assert.True(c.Tally.ByRounds > a.Tally.ByRounds * 1.5, $"{a.Tally.ByRounds} killed by rounds before, {c.Tally.ByRounds} with rounds many times as strong");
    }

    [Fact]
    public void WhatWasCopiedAtTheStartFollowsThereAndBackAgain()
    {
        using var s = Make(); for (var i = 0; i < 400; i++) s.Step(); var shells = s.Tally.ShellsLeft; var health = s.Bodies.ToArray().Select(b => b.Health).ToArray(); var own = s.Data;
        s.Change(N.Make(new Dictionary<string, float> { ["bodies.kinds.bug_hurrier.health"] = 900, ["bodies.shells.plain.health"] = 2, ["weapons.howitzer.rounds"] = 0, ["weapons.mortar.rounds"] = 100 })); Assert.Equal(health, s.Bodies.ToArray().Select(b => b.Health));
        s.Change(own); var after = s.Hash(); using var t = Make(); for (var i = 0; i < 400; i++) t.Step(); for (var i = 0; i < 20; i++) { s.Step(); t.Step(); } Assert.Equal(t.Tally.ShellsLeft, s.Tally.ShellsLeft); Assert.True(shells > 0); Assert.NotEqual(0ul, after);
    }

    [Fact]
    public void EveryNumberIsDescribedAndEveryDescriptionMeansANumber()
    {
        Assert.Empty(N.Faults); Assert.Equal(N.All.Count, N.All.Select(n => n.Tab + n.Name).Distinct().Count()); foreach (var n in N.All) Assert.Equal(n.Own, n.Round(n.Own));

        // The check itself, with something wrong on purpose.
        var files = new[] { "weapons", "bodies", "tactics" }.ToDictionary(n => n, n => JsonNode.Parse(Embedded(n))!); var settings = JsonNode.Parse(Embedded("settings"))!;
        files["weapons"]["rifle"]!["calibre2"] = 3; files["bodies"]["shells"]![0]!["burst"] = null; files["tactics"]["people"]!.AsObject().Remove("drag"); settings["internal"]!.AsArray().RemoveAt(0);
        var bad = new BattleNumbers(files.ToDictionary(f => f.Key, f => f.Value.Deserialize<JsonElement>()), settings.Deserialize<JsonElement>(), 3000, 300).Faults;
        Assert.Contains(bad, f => f.Contains("calibre2")); Assert.Contains(bad, f => f.Contains("tactics.people.drag")); Assert.Contains(bad, f => f.Contains("weapons.rifle.calibre is in the files"));
    }

    private static string Embedded(string name) { using var s = typeof(BattleSim).Assembly.GetManifestResourceStream($"battle.{name}.json")!; return new StreamReader(s).ReadToEnd(); }
}
