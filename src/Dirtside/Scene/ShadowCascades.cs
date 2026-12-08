using System.Numerics;

namespace Dirtside.Scene;

/// <summary>One fitted set of sun shadow cascades.</summary>
/// <param name="ViewProj">World to cascade clip space per cascade (row vectors, upload as-is). x and y map to
/// [-1, 1] across the map, z is reversed: 1 toward the sun, 0 far side.</param>
/// <param name="Radius">Half the width of each cascade's square in metres.</param>
/// <param name="DepthRange">Metres covered by each cascade's z from 1 to 0.</param>
/// <param name="Resolution">Shadow map texels across one cascade.</param>
public sealed record CascadeSet(Matrix4x4[] ViewProj, float[] Radius, float[] DepthRange, int Resolution)
{
    /// <summary>Size of one shadow texel in metres for cascade i.</summary>
    public float TexelSize(int i) => 2f * Radius[i] / Resolution;
}

/// <summary>
/// Fits orthographic sun shadow cascades around what the orbit camera sees. Each cascade bounds a slice of the
/// view frustum with a sphere (its size depends only on the lens and zoom, not on where the camera is), and its
/// centre is snapped to whole shadow texels in the sun's frame, so panning moves the map by whole texels and
/// shadow edges do not swim.
/// </summary>
public static class ShadowCascades
{
    /// <summary>Default texels across one cascade (normal quality).</summary>
    public const int Resolution = 2048;
    /// <summary>Receivers are anything from this far below the focus height (trench floors, crater bowls)...</summary>
    public const float ReceiverBelow = 4f;
    /// <summary>...to this far above it (sandbags, a tank, low branches).</summary>
    public const float ReceiverAbove = 6f;
    /// <summary>Metres toward the sun beyond each cascade that casters are still drawn from (trees, smoke columns).</summary>
    public const float CasterReach = 120f;
    /// <summary>Blend between log and even split spacing.</summary>
    public const float SplitLambda = 0.6f;
    /// <summary>Radii are rounded up to this step so float noise in the camera never changes the texel size.</summary>
    public const float RadiusStep = 0.125f;
    /// <summary>Share of its radius a cascade may lag behind the camera on the open planet.</summary>
    public const float Margin = 0.09f;
    /// <summary>lighting.glsl uses a cascade only where max(|x|, |y|) is below this (CASCADE_USABLE_EDGE).</summary>
    public const float UsableEdge = 0.96f;

    public static Matrix4x4[] Fit(OrbitCamera cam, float aspect, SunLight sun, int count) =>
        FitDetailed(cam, aspect, sun, count, Resolution).ViewProj;

    /// <param name="seen">Nearest and farthest distance at which the camera sees ground, when the land itself was asked
    /// (<see cref="Dirtside.Ground.GroundPass.Seen"/>); without it the ground is taken as flat at the focus.</param>
    public static CascadeSet FitDetailed(OrbitCamera cam, float aspect, SunLight sun, int count, int resolution, (float Near, float Far)? seen = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(resolution, 16);

        var eye = cam.Position(aspect);
        var forward = -cam.Backward;
        var right = cam.Right;
        var up = Vector3.Cross(right, forward);
        var tanH = MathF.Tan(cam.FovDeg * MathF.PI / 360f);
        var tanW = tanH * aspect;
        var k = tanW * tanW + tanH * tanH;

        // View depth range in which the frustum meets the receiver slab (heights relative to the focus, so a
        // sideways move of the camera changes nothing here).
        // A driven eye stands on the ground under it, not over the orbit's focus. Cascades never start nearer than the commander's
        // near plane (a 0.08 m lens would spend a whole cascade on the first metre) and never reach past the lens's far limit.
        var eyeHeight = eye.Y - (cam.HasEye && cam.Ground is { } under ? under(eye.X, eye.Z) : cam.Focus.Y);
        var lensNear = MathF.Max(cam.Near, OrbitCamera.NearPlane);
        float dNear = float.MaxValue, dFar = lensNear;
        foreach (var sx in new[] { -1f, 1f })
        foreach (var sy in new[] { -1f, 1f })
        {
            var dy = (forward + right * (sx * tanW) + up * (sy * tanH)).Y; // height change per metre of depth
            if (dy >= -1e-4f)
            {
                // A corner ray at or above the horizon never reaches the ground: cover a long way out.
                dNear = MathF.Min(dNear, lensNear);
                dFar = MathF.Max(dFar, 2000f);
                continue;
            }
            dNear = MathF.Min(dNear, (ReceiverAbove - eyeHeight) / dy);
            dFar = MathF.Max(dFar, (-ReceiverBelow - eyeHeight) / dy);
        }
        if (seen is { } s)
            (dNear, dFar) = s;
        dNear = MathF.Max(dNear, lensNear);
        var reach = MathF.Min(cam.Far, cam.ShadowFar); if (float.IsFinite(reach)) { dFar = MathF.Min(dFar, reach); dNear = MathF.Min(dNear, reach * 0.5f); }
        dFar = MathF.Max(dFar, dNear + 1f);

        var lightView = LightRotation(sun.Direction);
        var matrices = new Matrix4x4[count];
        var radii = new float[count];
        var ranges = new float[count];
        for (var i = 0; i < count; i++)
        {
            var a = Split(dNear, dFar, i, count);
            var b = Split(dNear, dFar, i + 1, count);

            // Smallest sphere round the slice: its centre is on the view axis.
            var z = MathF.Min((a + b) * (1f + k) / 2f, b);
            var radius = MathF.Sqrt(MathF.Max((z - a) * (z - a) + k * a * a, (b - z) * (b - z) + k * b * b));
            // Grow so the slice sits inside the part the shader uses (UsableEdge), with room for its normal offset.
            radius /= UsableEdge - 4f * 2f / resolution;
            radius = MathF.Ceiling(radius / RadiusStep) * RadiusStep;
            // On the open planet a cascade is a little larger than it must be and moves in strides: while the camera drifts inside that margin,
            // its map of everything still is kept (ShadowPass), which is most of what shadows cost.
            var stride = seen is null ? 1 : Math.Max(1, (int)(Margin * resolution)); if (seen is not null) radius = MathF.Pow(1.07f, MathF.Ceiling(MathF.Log(radius * (1 + Margin) + 1.5f) / MathF.Log(1.07f)));

            var centre = Vector3.Transform(eye + forward * z, lightView);
            var texel = 2f * radius / resolution;
            // Whole texels in the sun's frame: moving the camera shifts the map by whole texels only.
            var cx = MathF.Round(centre.X / (texel * stride)) * (texel * stride);
            var cy = MathF.Round(centre.Y / (texel * stride)) * (texel * stride);
            if (stride > 1) centre.Z = MathF.Round(centre.Z / (radius * 0.2f)) * (radius * 0.2f);

            var zFar = centre.Z - radius * (stride > 1 ? 1.1f : 1f);
            // Hills throw longer shadows than trees.
            var zNear = centre.Z + radius * (stride > 1 ? 1.1f : 1f) + (seen is null ? CasterReach : radius > 100f ? 700f : 300f);
            var range = zNear - zFar;
            var ortho = new Matrix4x4(
                1f / radius, 0f, 0f, 0f,
                0f, 1f / radius, 0f, 0f,
                0f, 0f, 1f / range, 0f,
                -cx / radius, -cy / radius, -zFar / range, 1f);

            matrices[i] = lightView * ortho;
            radii[i] = radius;
            ranges[i] = range;
        }

        return new CascadeSet(matrices, radii, ranges, resolution);
    }

    /// <summary>Rotation into the sun's frame (looking along -Direction); no translation, so it never changes.</summary>
    public static Matrix4x4 LightRotation(Vector3 towardSun)
    {
        var dir = Vector3.Normalize(towardSun);
        var upRef = MathF.Abs(dir.Y) > 0.99f ? Vector3.UnitZ : Vector3.UnitY;
        return Matrix4x4.CreateLookAt(Vector3.Zero, -dir, upRef);
    }

    private static float Split(float near, float far, int i, int count)
    {
        var t = i / (float)count;
        var log = near * MathF.Pow(far / near, t);
        var even = near + (far - near) * t;
        var lambda = far / near > 5f ? 0.92f : SplitLambda; // a view to the horizon: equal sharpness at every distance
        return lambda * log + (1f - lambda) * even;
    }
}
