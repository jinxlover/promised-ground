using System.Numerics;

namespace Dirtside.Sim;

/// <summary>v0.3.4 (contract; v034-walls fills, v034-hand's ghost reads): the wall's pure geometry, the same for the rules and the window (a guest's ghost snaps with it over its own copy of
/// the buildings). Public: the window calls it. Nothing allocated.</summary>
public static class WallMath
{
    /// <summary>The wall line (a BuildingNow with Long &gt; 0, middle X, Z, way Yaw) nearest the point within snap m of its axis: the point on its axis (x, z), the line's Yaw, and how far along
    /// it from its start (m). False: none near. The caller passes our wall lines (ruins left out).</summary>
    public static bool OnLine(ReadOnlySpan<BuildingNow> walls, float px, float pz, float snap, out float x, out float z, out float yaw, out float along)
    {
        x = px; z = pz; yaw = 0; along = 0; var best = snap; var found = false;
        foreach (ref readonly var w in walls)
        {
            if (w.Long <= 0 || w.Ruin) continue; float dx = MathF.Sin(w.Yaw), dz = MathF.Cos(w.Yaw), sx = w.X - dx * w.Long / 2, sz = w.Z - dz * w.Long / 2;
            var t = Math.Clamp((px - sx) * dx + (pz - sz) * dz, 0, w.Long); float ax = sx + dx * t, az = sz + dz * t, d = MathF.Sqrt((ax - px) * (ax - px) + (az - pz) * (az - pz));
            if (d > best) continue; best = d; found = true; x = ax; z = az; yaw = w.Yaw; along = t;
        }
        return found;
    }

    /// <summary>Which side of the line from a to b is inside (+1 or -1 of the line's aside, as LinePoint's: the right of the way from a to b): the side of the nearest building of ours
    /// (none: the ship). On the line itself: +1.</summary>
    public static int Inside(Vector2 a, Vector2 b, Vector2 nearest)
    {
        var d = b - a; var l = d.Length(); if (l < 1e-4f) return 1; d /= l; var aside = new Vector2(d.Y, -d.X); return Vector2.Dot(nearest - (a + b) / 2, aside) >= 0 ? 1 : -1;
    }

    /// <summary>The yaw a gate (or a building across a wall) takes on a wall of that yaw: across it, facing out (out: the wall's Out, +1 or -1 of the aside).</summary>
    public static float AcrossYaw(float wallYaw, int out_) => wallYaw + (out_ >= 0 ? 1 : -1) * MathF.PI / 2;
}
