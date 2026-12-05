using Dirtside.Play;
using Dirtside.Sim;
using Dirtside.Sim.Battle;
using Dirtside.Sim.Save;

namespace Dirtside.Tests;

/// <summary>The files of saves. That a war goes on the same is tested with the rules (SaveTests).</summary>
public class SavesTests
{
    [Fact]
    public void TryingNewWarsDoesntCostTheOldOne()
    {
        var home = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "dirtside save tests", Guid.NewGuid().ToString("N"))).FullName; using var s = BattleSim.NewWar(3, new WarSetup(Half: 500, Apart: 400, Squads: 0, Bugs: 0)); var now = new DateTime(2026, 1, 1); string Auto(string war) { now = now.AddMinutes(5); var f = Saves.NextAuto(war, home); WarSave.Take(s, new SaveInfo("", "auto", now, 0, "", "", War: war)).Write(f); return Path.GetFileName(f); }
        string Last(string war) => Directory.GetFiles(home).Select(f => WarSave.Look(f).Info).Where(i => i.War == war).Select(i => i.Date).DefaultIfEmpty().Max().ToString("s"); var first = Enumerable.Range(0, 7).Select(_ => Auto("long")).ToArray(); Assert.Equal(["auto 1.war", "auto 2.war", "auto 3.war", "auto 4.war", "auto 5.war", "auto 1.war", "auto 2.war"], first); var was = Last("long");
        for (var i = 0; i < 12; i++) Auto("new"); Auto("third"); Auto("third"); Auto("fourth"); Assert.Equal(was, Last("long")); Assert.NotEqual("0001-01-01T00:00:00", Last("new")); Assert.Equal(5, Directory.GetFiles(home).Length); Directory.Delete(home, true);
    }

    [Fact]
    public void NamesBecomeFilesThatWindowsTakes()
    {
        string? N(string n) => Path.GetFileName(Saves.FileFor(n)); Assert.Equal("My war.war", N("  My war ")); Assert.Equal("a-b-.war", N("a/b?")); Assert.Null(N(" .. ")); Assert.Equal("quick (mine).war", N("quick")); Assert.Equal("Auto 3 (mine).war", N("Auto 3")); Assert.Equal("nul (mine).war", N("nul"));
    }
}
