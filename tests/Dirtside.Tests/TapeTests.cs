using Dirtside.Play;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Tests;

/// <summary>A recording (problem and crash reports play back through it) is written, read back and played to its end without breaking: orders with their formation, cheats,
/// changed numbers, Build and Make. v0.1.5: no longer checks that the played war comes out the same (the war need not come out the same twice), so a few seconds of war are enough.</summary>
public class TapeTests
{
    private static readonly PlaySetup Setup = new(5, 500, 150);
    [Fact]
    public void A_war_is_recorded_read_back_and_played_to_its_end()
    {
        var setup = new PlaySetup(9) { War = new WarSetup(600, 600, 4, 300) { Common = 1.5f, Rich = 0.8f, Pool = 2 } }; BattleSim New() => BattleSim.NewWar(9, setup.War!); using var s = New(); var tape = new BattleTape(s, setup, 0, 0, SettingsState.Known); for (var i = 0; i < 60; i++)
        {
            if (i == 10) { s.Building(s.War.Ours, out var ship); s.Give(new Order(OrderKind.Build, -1, ship.X - 70, ship.Z + 90, What: s.BuildingKinds.First(b => b.Name == "depot").Number)); s.Give(new Order(OrderKind.Make, s.War.Ours, What: 0)); s.Give(new Order(OrderKind.Move, 1, ship.X - 200, ship.Z, ship.X - 200, ship.Z + 30, 1, Formation.Wedge, true)); } s.Step(); tape.Stepped();
        }
        tape.Check(); var from = BattleTape.Read(tape.Text(), null); Assert.Equal(setup.War, from.Setup.War); Assert.Contains("Wedge 1", tape.Text()); using var again = BattleSim.NewWar(from.Setup.Seed, from.Setup.War!); var t = new BattleTape(again, setup, 0, 0, SettingsState.Known, from); while (true) { t.Feed(); if (!t.Playing) break; again.Step(); t.Stepped(); }
        Assert.Equal(s.Tick, again.Tick); Assert.Contains(t.Events, e => e.What == "order");
    }

    private static BattleSim Make() => new(new BattleSetup(Setup.Seed, Setup.Bugs, Setup.Men, BattleField.Barrows(5), 6) { Gathered = true, SpareMen = 44, SpareBugs = 250 });
    private static BattleTape Play(BattleSim s, string text) { var t = new BattleTape(s, Setup, 44, 250, SettingsState.Known, BattleTape.Read(text, null)); while (true) { t.Feed(); if (!t.Playing) return t; s.Step(); t.Stepped(); } }

    [Fact]
    public void Cheats_and_changed_numbers_play_back_and_nothing_else_gets_in()
    {
        using var s = Make(); var tape = new BattleTape(s, Setup, 44, 250, SettingsState.Known); var g = new GroupInfo[200]; for (var i = 0; i < 90; i++)
        {
            switch (i)
            {
                case 20: s.Give(new Order(OrderKind.Attack, 1, -33.333f, 1 / 7f)); break; case 55: s.Do(new Cheat(CheatKind.Put, 6, 100, -44.4f, 3.3f)); s.Do(new Cheat(CheatKind.NoReload, 1)); break; case 40: s.Change(SettingsState.Known.Make(new Dictionary<string, float> { ["weapons.rifle.damage"] = 41.3f })); break;
                case 60: s.Give(new Order(OrderKind.Fire, s.Squads, -70, -10, -70, 10, 1)); s.Do(new Cheat(CheatKind.Burst, X: -30, Z: 0, Size: 50)); break; case 80: s.Do(new Cheat(CheatKind.AllOff)); s.Change(SettingsState.Known.Make(new Dictionary<string, float>())); break;
            }
            s.Step(); tape.Stepped();
        }
        tape.Check(); var text = tape.Text(); Assert.Contains("order Attack 1 -33.333", text); Assert.Contains("weapons.rifle.damage=41.3", text);
        using var again = Make(); var same = Play(again, text); Assert.Equal(s.Tick, again.Tick); Assert.NotEmpty(same.Events);
        // While a recording plays, nothing else gets in.
        using var shut = Make(); var t = new BattleTape(shut, Setup, 44, 250, SettingsState.Known, BattleTape.Read(text, null)); shut.Give(new Order(OrderKind.Hold, 1)); Assert.StartsWith("Not now", shut.Do(new Cheat(CheatKind.OneHit, 1))); Assert.Empty(t.Events); Assert.False(shut.On(CheatKind.OneHit));
    }
}
