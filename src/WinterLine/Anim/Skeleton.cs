using System.Numerics;
using WinterLine.Assets;

namespace WinterLine.Anim;

/// <summary>
/// A skin's joints in skin order: names, parent index (-1 for the root, otherwise an earlier joint) and the
/// inverse bind matrices from the skinned .glb (model space, System.Numerics row-vector convention:
/// v_bone = v_model * InverseBind). Rest local transforms are derived from the bind matrices, so a skeleton needs
/// nothing else: rest local = Bind[i] * InverseBind[parent].
/// </summary>
public sealed record Skeleton(string[] Names, int[] Parents, Matrix4x4[] InverseBind)
{
    Vector3[]? _restTranslation;
    Quaternion[]? _restRotation;

    /// <summary>Each joint's rest translation in its parent's frame (model space for the root).</summary>
    public Vector3[] RestLocalTranslation { get { Derive(); return _restTranslation!; } }

    /// <summary>Each joint's rest rotation relative to its parent (model space for the root).</summary>
    public Quaternion[] RestLocalRotation { get { Derive(); return _restRotation!; } }

    void Derive()
    {
        if (_restTranslation is not null)
            return;
        var n = Names.Length;
        var t = new Vector3[n];
        var r = new Quaternion[n];
        for (var i = 0; i < n; i++)
        {
            if (!Matrix4x4.Invert(InverseBind[i], out var bind))
                throw new InvalidOperationException($"joint {Names[i]}: inverse bind matrix cannot be inverted");
            var local = Parents[i] < 0 ? bind : bind * InverseBind[Parents[i]];
            if (!Matrix4x4.Decompose(local, out _, out var rot, out var tr))
                throw new InvalidOperationException($"joint {Names[i]}: rest transform is not a rotation and translation");
            t[i] = tr;
            r[i] = Quaternion.Normalize(rot);
        }
        _restRotation = r;
        _restTranslation = t;
    }

    /// <summary>The bind pose as a <see cref="Pose"/>: rest local rotations, root at its rest position.</summary>
    public Pose RestPose()
    {
        var pose = new Pose(Names.Length) { Root = RestLocalTranslation[0] };
        RestLocalRotation.CopyTo(pose.Local, 0);
        return pose;
    }

    /// <summary>Throws <see cref="AssetException"/> naming the clip file unless the clip's bones are this skeleton's
    /// joints in the same order with the same parents.</summary>
    public void Require(AnimClip clip, string clipPath)
    {
        if (clip.Bones.Length != Names.Length)
            throw new AssetException(clipPath, $"clip has {clip.Bones.Length} bones, the skeleton has {Names.Length}");
        for (var i = 0; i < Names.Length; i++)
        {
            if (clip.Bones[i] != Names[i])
                throw new AssetException(clipPath, $"bone {i} is {clip.Bones[i]}, the skeleton has {Names[i]}");
            if (clip.Parents.Length == Names.Length && clip.Parents[i] != Parents[i])
                throw new AssetException(clipPath, $"bone {clip.Bones[i]} has parent {clip.Parents[i]}, the skeleton has {Parents[i]}");
        }
    }
}
