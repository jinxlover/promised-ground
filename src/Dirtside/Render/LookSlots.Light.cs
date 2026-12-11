using System.Numerics;
using Dirtside.Scene;

namespace Dirtside.Render;

public static partial class LookSlots
{
    /// <summary>v0.3.8 (light track): the shading numbers of look.light that lighting.glsl and crowd.frag read. lookLight: x sheenFrom, y sheenTo, z skySide, w nightFar;
    /// lookLight2: x through, y throughPower, z coat, w throughDepth. The rest of look.light goes to its own pass (ContactShadowPass, PostPass, FrameRenderer, Play/Picture).</summary>
    static partial void Light(ref FrameConstants c, Dirtside.Sim.Battle.BattleData.PlanetLook look, DayLight? day)
    {
        var l = look.Light;
        c.LookLight = new Vector4(l.SheenFrom, l.SheenTo, l.SkySide, l.NightFar);
        c.LookLight2 = new Vector4(l.Through, l.ThroughPower, l.Coat, l.ThroughDepth);
    }
}
