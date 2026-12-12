using System.Numerics;
using Dirtside.Scene;

namespace Dirtside.Render;

public static partial class LookSlots
{
    /// <summary>v0.3.8: the shore track's slots, from look.shore (shaders: sky_seen.glsl, mirror.glsl, ground.frag's water, ground_grass.vert, ground_plants.vert).
    /// lookShore: x the sun disc's brightness (sunDiscGlow), y how far water mirrors the world (mirrorReach, m), z light through grass blades (grassThrough),
    /// w the scum at the water's edge (scum). lookShore2: x 1 when last frame's picture and depth are bound for this frame (ShoreMirror.Ready), y how far plants and
    /// grass sway (plantSway), z how far from the eye the ground is drawn with the mirror (ShoreMirror.NearReach, m): out to twice the mirror's reach, only while the
    /// hero share is above 0 (zoomed in; never on the Low quality). GroundPass splits the land at no less than this (the larger of it and look.soil.nearDepth) and the shaders fade the traced mirror
    /// out before it, so a near band of any reach ends with no seam on the water.</summary>
    static partial void Shore(ref FrameConstants c, Dirtside.Sim.Battle.BattleData.PlanetLook look, DayLight? day)
    {
        var shore = look.Shore;
        c.LookShore = new Vector4(shore.SunDiscGlow, shore.MirrorReach, shore.GrassThrough, shore.Scum);
        ShoreMirror.NearReach = c.Hero.X > 0f && shore.MirrorReach > 0f ? shore.MirrorReach * 2f : 0f;
        c.LookShore2 = new Vector4(ShoreMirror.Ready, shore.PlantSway, ShoreMirror.NearReach, 0f);
    }
}
