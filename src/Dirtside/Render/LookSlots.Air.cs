using System.Numerics;
using Dirtside.Scene;

namespace Dirtside.Render;

public static partial class LookSlots
{
    /// <summary>v0.3.8 (air): the look.air the last frame was made with, for the passes that need more of it than the frame slot holds
    /// (VolumePass: which clouds are lit at half detail). Null before the first frame.</summary>
    public static Dirtside.Sim.Battle.BattleData.AirLook? AirNow { get; private set; }

    /// <summary>v0.3.8 (air, G24): frame.lookAir, the dust in the air near the focus (shaders/fog_inject.comp).
    /// x its thickness a metre, times the close-up share (0: no dust this frame, and the fog grid may stay off); y metres over which it thins out upward;
    /// z, w the distances from the camera (m) between which it lies (look.air.dustNear and dustFar times the camera-to-focus distance, frame.hero.z).
    /// None at a body's eye (HeroShare.Held): the focus there is the ground under the body, so the band would hug the eye, where the dust can't be seen,
    /// and the shader's ground level (where the middle of the view meets the focus distance) would follow where the eye looks.</summary>
    static partial void Air(ref FrameConstants c, Dirtside.Sim.Battle.BattleData.PlanetLook look, DayLight? day)
    {
        var air = look.Air;
        AirNow = air;
        var dust = air.Dust * c.Hero.X;
        var focus = c.Hero.Z;
        c.LookAir = dust > 0f && focus > 0f && !HeroShare.Held
            ? new Vector4(dust, air.DustHeight, air.DustNear * focus, air.DustFar * focus)
            : Vector4.Zero;
    }
}
