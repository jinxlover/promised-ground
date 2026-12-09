using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>v0.1.5 (fp): the kit soldiers (flamer, marksman, short gun) can be put into a war from the developer panel, carry their own weapon, fight and can be driven.</summary>
public class V015KitPutTests
{
    private static readonly WarSetup Small = new(Half: 1500, Apart: 2400, Squads: 3, Bugs: 120, Works: false);
    private static BodyView[] Bodies(BattleSim s) => s.Bodies.ToArray();

    [Theory]
    [InlineData("Flamers", 17)]
    [InlineData("Marksmen", 19)]
    [InlineData("Short guns", 18)]
    public void A_kit_soldier_put_in_is_his_kind_fights_and_can_be_driven(string name, int role)
    {
        using var s = BattleSim.NewWar(5, Small); for (var i = 0; i < 40; i++) s.Step();
        var what = s.Puttable.ToList().FindIndex(p => p.Name == name); Assert.True(what >= 0, $"nobody called {name} can be put");
        Assert.StartsWith("4 put here", s.Do(new Cheat(CheatKind.Put, what, 4, 30, 30)));
        s.Do(new Cheat(CheatKind.Put, s.Puttable.ToList().FindIndex(p => p.Name == "Blade bugs"), 20, 90, 30)); s.Step();
        var men = Bodies(s).Where(b => b.Side == Side.Humans && b.Role == role && b.Act != Act.Dead).ToArray(); Assert.Equal(4, men.Length);
        s.Steer(new Steer(men[0].Id, default, 0, 0, SteerKeys.None, (float)men[0].X, (float)men[0].Z, 1)); s.Step(); Assert.Equal(men[0].Id, s.Steering().Body);
        for (var i = 0; i < 600; i++) { s.Steer(new Steer(men[0].Id, default, 0, 0, i % 20 < 10 ? SteerKeys.Fire : SteerKeys.None, (float)men[0].X + 50, (float)men[0].Z, 1)); s.Step(); }
        Assert.True(s.Tally.Shots > 0, "nobody fired");
    }
}
