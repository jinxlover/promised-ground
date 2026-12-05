using Dirtside.Play;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Tests;

/// <summary>A recording played back is the same battle, and one that isn't is noticed.</summary>
public class TapeTests
{
    private static readonly PlaySetup Setup = new(5, 500, 150);
    [Fact]
    public void A_war_played_back_is_the_same_war()
    {
        var setup = new PlaySetup(9) { War = new WarSetup(600, 600, 4, 300) { Common = 1.5f, Rich = 0.8f, Pool = 2 } }; BattleSim New() => BattleSim.NewWar(9, setup.War!); using var s = New(); var tape = new BattleTape(s, setup, 0, 0, SettingsState.Known); for (var i = 0; i < 420; i++)
        {
            if (i == 10) { s.Building(s.War.Ours, out var ship); s.Give(new Order(OrderKind.Build, -1, ship.X - 70, ship.Z + 90, What: s.BuildingKinds.First(b => b.Name == "depot").Number)); s.Give(new Order(OrderKind.Make, s.War.Ours, What: 0)); s.Give(new Order(OrderKind.Move, 1, ship.X - 200, ship.Z, ship.X - 200, ship.Z + 30, 1, Formation.Wedge, true)); } s.Step(); tape.Stepped();
        }
        var end = tape.Check(); var from = BattleTape.Read(tape.Text(), null); Assert.Equal(setup.War, from.Setup.War); Assert.Contains("Wedge 1", tape.Text()); using var again = BattleSim.NewWar(from.Setup.Seed, from.Setup.War!); var t = new BattleTape(again, setup, 0, 0, SettingsState.Known, from); while (true) { t.Feed(); if (!t.Playing) break; again.Step(); t.Stepped(); }
        Assert.Equal(-1, t.FirstWrong); Assert.Equal((420L, end), t.LastCheck);
    }

    private static BattleSim Make() => new(new BattleSetup(Setup.Seed, Setup.Bugs, Setup.Men, BattleField.Barrows(5), 6) { Gathered = true, SpareMen = 44, SpareBugs = 250 });
    private static BattleTape Play(BattleSim s, string text) { var t = new BattleTape(s, Setup, 44, 250, SettingsState.Known, BattleTape.Read(text, null)); while (true) { t.Feed(); if (!t.Playing) return t; s.Step(); t.Stepped(); } }

    [Fact]
    public void Played_back_it_is_the_same_battle_and_a_changed_recording_is_not()
    {
        using var s = Make(); var tape = new BattleTape(s, Setup, 44, 250, SettingsState.Known); var g = new GroupInfo[200]; for (var i = 0; i < 620; i++)
        {
            switch (i)
            {
                case 20: s.Give(new Order(OrderKind.Attack, 1, -33.333f, 1 / 7f)); break; case 55: s.Do(new Cheat(CheatKind.Put, 6, 100, -44.4f, 3.3f)); s.Do(new Cheat(CheatKind.NoReload, 1)); break; case 120: s.Change(SettingsState.Known.Make(new Dictionary<string, float> { ["weapons.rifle.damage"] = 41.3f })); break;
                case 200: s.Give(new Order(OrderKind.Fire, s.Squads, -70, -10, -70, 10, 1)); s.Do(new Cheat(CheatKind.Burst, X: -30, Z: 0, Size: 50)); break; case 400: s.Do(new Cheat(CheatKind.AllOff)); s.Change(SettingsState.Known.Make(new Dictionary<string, float>())); break;
            }
            s.Step(); tape.Stepped();
        }
        var end = tape.Check(); var text = tape.Text(); Assert.Contains("order Attack 1 -33.333", text);
        using var again = Make(); var same = Play(again, text); Assert.Equal(-1, same.FirstWrong); Assert.Equal(7, same.Agreed); Assert.Equal((620L, end), same.LastCheck); same.Check(); Assert.Equal(text[text.IndexOf("---")..], same.Text()[same.Text().IndexOf("---")..]);
        using var other = Make(); var wrong = Play(other, text.Replace("weapons.rifle.damage=41.3", "weapons.rifle.damage=41.4")); Assert.True(wrong.FirstWrong >= 200, $"{wrong.FirstWrong}");
        // While a recording plays, nothing else gets in.
        using var shut = Make(); var t = new BattleTape(shut, Setup, 44, 250, SettingsState.Known, BattleTape.Read(text, null)); shut.Give(new Order(OrderKind.Hold, 1)); Assert.StartsWith("Not now", shut.Do(new Cheat(CheatKind.OneHit, 1))); Assert.Empty(t.Events); Assert.False(shut.On(CheatKind.OneHit));
    }
}
