using System.Numerics;
using Dirtside.Live;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Crowd;

/// <summary>
/// v0.1.2 bugart: how the bugs' night glow dots show this frame (crowd.frag bugDots). The colour is planet.json look "bugGlow", its strength
/// look.day "bugGlow", times how dark it is now (<see cref="IWar.Night"/>); w is look.day "bugFade", the seconds a dead bug's dots take to go out.
/// Outside a war, or with no night, it is zero and nothing glows. Where on each bug the dots sit is in its body file (paint.py glow). Allocates nothing.
/// </summary>
public static class BugGlow
{
    /// <summary>The frame's value from a look and how dark it is (0 day .. 1 full night).</summary>
    public static Vector4 Of(BattleData.PlanetLook look, float night)
    {
        var day = look.Day; var colour = look.BugGlow;
        if (day is null || colour is not { Length: 3 } || !(night > 0)) return new Vector4(0, 0, 0, day?.BugFade ?? 6);
        var k = Math.Clamp(night, 0, 1) * Math.Max(day.BugGlow, 0);
        return new Vector4(colour[0] * k, colour[1] * k, colour[2] * k, Math.Max(day.BugFade, 0));
    }

    /// <summary>This frame's value in a live picture: the war's night, or none.</summary>
    public static Vector4 Of(LiveContext c) => Of(c.Renderer.Look, c.Sim is IWar w ? w.Night : 0);
}
