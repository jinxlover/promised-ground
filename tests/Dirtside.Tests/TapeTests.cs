using Dirtside.Play;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Tests;

/// <summary>A recording played back is the same battle, and one that isn't is noticed.</summary>
public class TapeTests
{
    private static readonly PlaySetup Setup = new(5, 500, 150);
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
