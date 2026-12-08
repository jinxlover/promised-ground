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
        Assert.True(sim.Watching(out _, out _, out var width) && width > 0);
        Assert.Equal(Watch, Watch with { }); Assert.NotEqual(Watch, Watch with { Spectate = false }); // Restart is Begin(Setup): the same setup, so the same battle again
    }
}
