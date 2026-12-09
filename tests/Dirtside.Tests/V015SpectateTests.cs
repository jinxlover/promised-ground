using System.Reflection;
using Dirtside.Play;
using Dirtside.Sim.Battle;

namespace Dirtside.Tests;

/// <summary>v0.1.5, Spectate battle, the window's side, without a graphics card (crash checks only; the game itself is the owner's to run): a spectate setup makes the staged
/// battle (the rules' own checks are Dirtside.Sim.Tests.V015SpectateTests), and the battle is made with the parts that only show, never one that commands, builds or cheats.</summary>
public class V015SpectateTests
{
    private static readonly PlaySetup Watch = new(0, 0, 0) { Spectate = true };

    [Fact]
    public void ASpectateBattleHasNoPartThatCommands()
    {
        var watched = PlayApp.PartsFor(Watch).ToArray(); var all = PlayApp.PartsFor(new PlaySetup()).ToArray();
        Assert.Equal(PlayApp.Watching.OrderBy(t => t.FullName), watched.OrderBy(t => t.FullName));
        foreach (var t in (Type[])[typeof(Commands), typeof(WarBar), typeof(WarPanels), typeof(DirectPart), typeof(DevPart), typeof(KitPanel), typeof(SettingsPart), typeof(WarMap)]) { Assert.Contains(t, all); Assert.DoesNotContain(t, watched); }
        Assert.True(all.Length > watched.Length);
    }

    [Fact]
    public void ASpectateSetupMakesTheStagedBattle()
    {
        var make = typeof(PlayApp).GetMethod("Make", BindingFlags.NonPublic | BindingFlags.Static)!;
        using var sim = (BattleSim)make.Invoke(null, [Watch, 0, 0, false])!; Assert.True(sim.Spectated); Assert.True(sim.AtWar);
        for (var t = 0; t < 40; t++) sim.Step();
        Assert.True(sim.Watching(out var at, out _, out var width) && width > 0);
        using var again = (BattleSim)make.Invoke(null, [Watch, 0, 0, false])!; Assert.True(again.Watching(out var at2, out _, out _)); Assert.Equal(at, at2); // Restart is Begin(Setup): made again from the same setup, the same battle
    }

    /// <summary>A problem or crash report from a spectate battle plays back as that battle: its recording says so, and while it plays the battle's own script still gives its
    /// orders (none of them is fed from the recording, so none is refused or given twice).</summary>
    [Fact]
    public void ItsRecordingPlaysBackAsTheSameKindOfBattle()
    {
        var make = typeof(PlayApp).GetMethod("Make", BindingFlags.NonPublic | BindingFlags.Static)!;
        using var sim = (BattleSim)make.Invoke(null, [Watch, 0, 0, false])!; var tape = new BattleTape(sim, Watch, 0, 0, SettingsState.Known);
        for (var t = 0; t < 25 * 20 && !(t >= 5 * 20 && tape.Events.Any(e => e.What == "order")); t++) { tape.Feed(); sim.Step(); tape.Stepped(); } // v0.1.5: from 5 s on, stops at the first order (it recorded 25 s)
        var orders = tape.Events.Count(e => e.What == "order"); Assert.True(orders > 0, "the script gave no order in 25 s"); Assert.Contains("\nspectate\n", tape.Text());
        var from = BattleTape.Read(tape.Text(), null); Assert.True(from.Setup.Spectate, "the recording forgot it is a spectate battle");
        using var again = (BattleSim)make.Invoke(null, [from.Setup, 0, 0, false])!; Assert.True(again.Spectated);
        var played = new BattleTape(again, from.Setup, 0, 0, SettingsState.Known, from); while (true) { played.Feed(); if (!played.Playing) break; again.Step(); played.Stepped(); }
        Assert.True(played.Events.Count(e => e.What == "order") > 0, "the script's own orders were turned away while the recording played");
    }
}
