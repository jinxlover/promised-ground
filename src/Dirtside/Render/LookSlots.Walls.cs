using System.Numerics;
using Dirtside.Scene;

namespace Dirtside.Render;

public static partial class LookSlots
{
    /// <summary>v0.3.8 (places track): frame.lookWalls from planet.json look.walls, read by place.frag: x how deep the buildings' relief reads (times as
    /// made), y the full relief below this many m a pixel, z the close-up detail below this many m a pixel, w the turf's velvet sheen. The close-up work
    /// also scales by frame.hero.x (the zoom's share), so it is gone in the wide view and on Low.</summary>
    static partial void Walls(ref FrameConstants c, Dirtside.Sim.Battle.BattleData.PlanetLook look, DayLight? day)
    {
        var w = look.Walls; c.LookWalls = new Vector4(w.PlaceDepth, w.PlaceNear, w.DetailNear, w.TurfFuzz);
    }
}
