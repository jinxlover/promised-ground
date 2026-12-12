using Dirtside.Scene;

namespace Dirtside.Render;

/// <summary>
/// v0.3.8 (contract): the looks-and-speed tracks' own frame slots (FrameConstants.LookLight .. LookShore2, lighting.glsl lookLight .. lookShore2), each filled by its
/// track in its own file (LookSlots.Light.cs, .Air.cs, .Soil.cs, .Walls.cs, .Shore.cs), so no two tracks edit the same lines. Called once a frame from FrameRenderer's
/// look constants, last, so a track may read the rest of the look, the night and frame.hero (HeroShare runs before). Slots nobody fills stay 0. Allocate nothing.
/// </summary>
public static partial class LookSlots
{
    /// <summary>Every track's slots for this frame, from planet.json "look" (<paramref name="look"/>) and the hour (<paramref name="day"/>, null without a day).</summary>
    public static void Fill(ref FrameConstants c, Dirtside.Sim.Battle.BattleData.PlanetLook look, DayLight? day)
    {
        Light(ref c, look, day);
        Air(ref c, look, day);
        Soil(ref c, look, day);
        Walls(ref c, look, day);
        Shore(ref c, look, day);
    }

    /// <summary>Light track: LookLight, LookLight2 (look.light).</summary>
    static partial void Light(ref FrameConstants c, Dirtside.Sim.Battle.BattleData.PlanetLook look, DayLight? day);
    /// <summary>Air track: LookAir (look.air).</summary>
    static partial void Air(ref FrameConstants c, Dirtside.Sim.Battle.BattleData.PlanetLook look, DayLight? day);
    /// <summary>Ground track: LookSoil (look.soil).</summary>
    static partial void Soil(ref FrameConstants c, Dirtside.Sim.Battle.BattleData.PlanetLook look, DayLight? day);
    /// <summary>Places track: LookWalls (look.walls).</summary>
    static partial void Walls(ref FrameConstants c, Dirtside.Sim.Battle.BattleData.PlanetLook look, DayLight? day);
    /// <summary>Shore track: LookShore, LookShore2 (look.shore).</summary>
    static partial void Shore(ref FrameConstants c, Dirtside.Sim.Battle.BattleData.PlanetLook look, DayLight? day);
}
