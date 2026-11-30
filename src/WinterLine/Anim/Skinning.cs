using System.Numerics;
using WinterLine.Assets;

namespace WinterLine.Anim;

/// <summary>
/// CPU reference of the GPU skinning in shaders/skinned_common.glsl (linear blend skinning, row vectors):
/// p = sum over the four joints of weight * (bind * palette[joint]), with palette = <see cref="Pose.SkinMatrices"/>.
/// </summary>
public static class Skinning
{
    public static Vector3 Position(Vector3 bind, in SkinVertex skin, ReadOnlySpan<Matrix4x4> palette) =>
        Vector3.Transform(bind, palette[skin.Joint0]) * skin.Weights.X
        + Vector3.Transform(bind, palette[skin.Joint1]) * skin.Weights.Y
        + Vector3.Transform(bind, palette[skin.Joint2]) * skin.Weights.Z
        + Vector3.Transform(bind, palette[skin.Joint3]) * skin.Weights.W;
}
