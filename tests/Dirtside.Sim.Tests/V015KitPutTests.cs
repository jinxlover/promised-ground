using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>v0.1.5 (fp): the kit soldiers (flamer, marksman, short gun) can be put into a war from the developer panel, carry their own weapon, fight and can be driven.</summary>
public class V015KitPutTests
{
    private static readonly WarSetup Small = new(Half: 1500, Apart: 2400, Squads: 3, Bugs: 120, Works: false);
    private static BodyView[] Bodies(BattleSim s) => s.Bodies.ToArray();

    [Theory]
    [InlineData("Flamers", 17, 6)]
    [InlineData("Marksmen", 19, 12)]
    [InlineData("Short guns", 18, 13)]
    public void A_kit_soldier_put_in_is_his_kind_fights_and_can_be_driven(string name, int role, int weapon)
    {
        using var s = BattleSim.NewWar(5, Small); for (var i = 0; i < 40; i++) s.Step();
        var what = s.Puttable.ToList().FindIndex(p => p.Name == name); Assert.True(what >= 0, $"nobody called {name} can be put");
        Assert.StartsWith("4 put here", s.Do(new Cheat(CheatKind.Put, what, 4, 30, 30)));
        s.Do(new Cheat(CheatKind.Put, s.Puttable.ToList().FindIndex(p => p.Name == "Blade bugs"), 20, 90, 30)); s.Step();
        var men = Bodies(s).Where(b => b.Side == Side.Humans && b.Role == role && b.Act != Act.Dead).ToArray(); Assert.Equal(4, men.Length);
        s.Steer(new Steer(men[0].Id, default, 0, 0, SteerKeys.None, (float)men[0].X, (float)men[0].Z, 1)); s.Step(); Assert.Equal(men[0].Id, s.Steering().Body);
        // Only the driven man's own shots count (the other three fight on their own), and each must be his kind's weapon (the Shot's What: BattleSim.WeaponWhat, the flamer's gout 6).
        int his = 0, other = 0;
        for (var i = 0; i < 600; i++)
        {
            s.Steer(new Steer(men[0].Id, default, 0, 0, i % 20 < 10 ? SteerKeys.Fire : SteerKeys.None, (float)men[0].X + 50, (float)men[0].Z, 1)); s.Step();
            foreach (ref readonly var h in s.Happenings) if (h.Kind == HappeningKind.Shot && h.Body == men[0].Id) { if (h.What == weapon) his++; else other++; }
        }
        Assert.True(his > 0, $"the driven {name} never fired his own weapon ({other} shots of another weapon)");
        Assert.Equal(0, other);
    }
}
