using System.Numerics;

namespace Dirtside.Sim;

/// <summary>v0.3.4 (contract; v034-walls fills, v034-hand's ghost reads): the wall's pure geometry, the same for the rules and the window (a guest's ghost snaps with it over its own copy of
/// the buildings). Made by the contract answering "no wall" and "the left side"; owned by v034-walls from then on. Public: the window calls it.</summary>
public static class WallMath
{
    /// <summary>The wall line (a BuildingNow with Long &gt; 0, middle X, Z, way Yaw) nearest the point within snap m of its axis: the point on its axis (x, z), the line's Yaw, and how far along
    /// it from its start (m). False: none near.</summary>
    public static bool OnLine(ReadOnlySpan<BuildingNow> walls, float px, float pz, float snap, out float x, out float z, out float yaw, out float along) { x = px; z = pz; yaw = 0; along = 0; return false; }
    /// <summary>Which side of the line from a to b is inside (+1 or -1 of the line's aside, as LinePoint's): the side of the nearest building of ours (none: the ship).</summary>
    public static int Inside(Vector2 a, Vector2 b, Vector2 nearest) => 1;
}
