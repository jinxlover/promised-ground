using Dirtside.Scene;

namespace Dirtside.Render;

public static partial class LookSlots
{
    /// <summary>v0.3.8 (G23): look.soil.nearDepth of the last frame: the land within so many metres of the eye is drawn with the near-ground pipeline, which has the
    /// relief (Ground/GroundPass.cs). Set with the frame's look slots, before the land is drawn.</summary>
    public static float SoilNearDepth { get; private set; }

    /// <summary>v0.3.8: the ground track's slots (LookSoil), from look.soil: x relief depth (times as made), y soaked ground's gloss (roughness of its thin water),
    /// z how much darker soaked ground gets, w how much of the living/dead gap goes from far off. The relief's reach goes to the land's own push constants
    /// (GroundPass, pc.misc.w), because the near pipeline alone needs it.</summary>
    static partial void Soil(ref FrameConstants c, Dirtside.Sim.Battle.BattleData.PlanetLook look, DayLight? day)
    {
        var soil = look.Soil;
        c.LookSoil = new System.Numerics.Vector4(soil.Parallax, soil.WetGloss, soil.WetDark, soil.FarCalm);
        SoilNearDepth = soil.NearDepth;
    }
}
