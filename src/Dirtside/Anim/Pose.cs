using System.Numerics;

namespace Dirtside.Anim;

/// <summary>
/// One sampled pose: the root bone's model-space position and every bone's local rotation (same layout as one
/// frame of an <see cref="AnimClip"/>). Reused between frames; nothing here allocates.
/// </summary>
public sealed class Pose(int boneCount)
{
    public Vector3 Root { get; set; }
    public Quaternion[] Local { get; } = new Quaternion[boneCount];

    /// <summary>
    /// Per-bone local translations replacing the skeleton's rest ones (null: rest, the usual case). Only a ragdoll sets
    /// it, to drop the rifle out of the hand; <see cref="Sample"/> and <see cref="Blend"/> clear it.
    /// </summary>
    public Vector3[]? Translation { get; set; }

    private Vector3[]? _translationBuffer;
    /// <summary>A per-pose array for <see cref="Translation"/>, so setting it never allocates after the first time.</summary>
    internal Vector3[] TranslationBuffer => _translationBuffer ??= new Vector3[Local.Length];

    /// <summary>
    /// Samples <paramref name="clip"/> at <paramref name="seconds"/> into <paramref name="into"/>: linear root,
    /// shortest-arc slerp between neighbouring frames. A looping clip wraps (also for negative time) and its root
    /// keeps moving: each completed pass adds <see cref="AnimClip.CycleOffset"/>. A clip that does not loop holds
    /// its first / last frame outside its length.
    /// </summary>
    public static void Sample(AnimClip clip, float seconds, Pose into)
    {
        var n = clip.Bones.Length;
        if (into.Local.Length != n)
            throw new ArgumentException($"pose has {into.Local.Length} bones, clip {clip.Name} has {n}", nameof(into));
        into.Translation = null;
        var last = clip.FrameCount - 1;
        if (last == 0)
        {
            into.Root = clip.Root[0];
            Array.Copy(clip.Local, into.Local, n);
            return;
        }
        var frame = seconds * clip.Fps;
        var offset = Vector3.Zero;
        if (clip.Loops)
        {
            var cycles = MathF.Floor(frame / last);
            frame -= cycles * last;
            offset = clip.CycleOffset * cycles;
        }
        frame = Math.Clamp(frame, 0f, last);
        var i = Math.Min((int)frame, last - 1);
        var t = frame - i;
        into.Root = Vector3.Lerp(clip.Root[i], clip.Root[i + 1], t) + offset;
        var a = clip.Local.AsSpan(i * n, n);
        var b = clip.Local.AsSpan((i + 1) * n, n);
        for (var k = 0; k < n; k++)
            into.Local[k] = Slerp(a[k], b[k], t);
    }

    /// <summary>Mixes two poses: t = 0 gives <paramref name="a"/>, 1 gives <paramref name="b"/> (shortest arc).</summary>
    public static void Blend(Pose a, Pose b, float t, Pose into)
    {
        if (a.Local.Length != b.Local.Length || a.Local.Length != into.Local.Length)
            throw new ArgumentException($"pose sizes differ ({a.Local.Length}, {b.Local.Length}, {into.Local.Length})");
        into.Root = Vector3.Lerp(a.Root, b.Root, t);
        into.Translation = null;
        for (var k = 0; k < a.Local.Length; k++)
            into.Local[k] = Slerp(a.Local[k], b.Local[k], t);
    }

    /// <summary>Shortest-arc spherical interpolation (flips b when the two are more than 180 degrees apart as stored).</summary>
    public static Quaternion Slerp(Quaternion a, Quaternion b, float t)
    {
        var dot = Quaternion.Dot(a, b);
        if (dot < 0)
        {
            b = Quaternion.Negate(b);
            dot = -dot;
        }
        if (dot > 0.9995f)
            return Quaternion.Normalize(Quaternion.Lerp(a, b, t));
        var theta = MathF.Acos(Math.Min(dot, 1f));
        var sin = MathF.Sin(theta);
        var wa = MathF.Sin((1 - t) * theta) / sin;
        var wb = MathF.Sin(t * theta) / sin;
        return Quaternion.Normalize(new Quaternion(a.X * wa + b.X * wb, a.Y * wa + b.Y * wb, a.Z * wa + b.Z * wb, a.W * wa + b.W * wb));
    }

    /// <summary>
    /// Model-space joint matrices (row-vector convention): joint = R(local) * T(rest translation) * parent; the root
    /// uses R(local) * T(<see cref="Root"/>).
    /// </summary>
    public static void ModelMatrices(Skeleton skeleton, Pose pose, Span<Matrix4x4> into)
    {
        var n = skeleton.Names.Length;
        if (pose.Local.Length != n || into.Length < n)
            throw new ArgumentException($"pose has {pose.Local.Length} bones, skeleton {n}, output {into.Length}");
        var rest = skeleton.RestLocalTranslation;
        for (var i = 0; i < n; i++)
        {
            var p = skeleton.Parents[i];
            var m = Matrix4x4.CreateFromQuaternion(pose.Local[i]);
            m.Translation = p < 0 ? pose.Root : pose.Translation?[i] ?? rest[i];
            into[i] = p < 0 ? m : m * into[p];
        }
    }

    /// <summary>
    /// v0.3.2 (v032-ragdoll): the pose a live frame's rows hold (<see cref="LiveRows"/>: skin matrices, three rows a joint), back as local turns and the root's place: joint = Bind *
    /// skin, local = joint * inverse(parent's joint). Translations stay the rest ones (a live pose never stretches a bone). A body thrown again from where it lay starts from this, so
    /// it never snaps back to its death clip first. False (the pose untouched) when the frame is missing or a row is not a turn.
    /// </summary>
    public static bool FromSkin(Skeleton skeleton, int frame, Pose into)
    {
        var n = skeleton.Names.Length; var data = LiveRows.Data; var o = frame * LiveRows.Stride; if (frame < 0 || n > LiveRows.Joints || into.Local.Length != n || o + n * 3 > data.Length) return false;
        Span<Matrix4x4> joint = stackalloc Matrix4x4[n]; var inverseBind = skeleton.InverseBind;
        for (var j = 0; j < n; j++)
        {
            var (a, b, c) = (data[o + j * 3], data[o + j * 3 + 1], data[o + j * 3 + 2]); var skin = new Matrix4x4(a.X, b.X, c.X, 0, a.Y, b.Y, c.Y, 0, a.Z, b.Z, c.Z, 0, a.W, b.W, c.W, 1);
            if (!Matrix4x4.Invert(inverseBind[j], out var bind)) return false; joint[j] = bind * skin;
        }
        for (var j = 0; j < n; j++)
        {
            var p = skeleton.Parents[j]; var local = joint[j]; if (p >= 0) { if (!Matrix4x4.Invert(joint[p], out var up)) return false; local = joint[j] * up; }
            var q = Quaternion.CreateFromRotationMatrix(local); if (!float.IsFinite(q.X + q.Y + q.Z + q.W) || q.LengthSquared() < 1e-6f) return false;
            into.Local[j] = Quaternion.Normalize(q); if (p < 0) into.Root = local.Translation;
        }
        into.Translation = null; return float.IsFinite(into.Root.X + into.Root.Y + into.Root.Z);
    }

    /// <summary>Skinning matrices: InverseBind * joint (v_posed = v_bind * skin, blended by the vertex weights).</summary>
    public static void SkinMatrices(Skeleton skeleton, Pose pose, Span<Matrix4x4> into)
    {
        ModelMatrices(skeleton, pose, into);
        for (var i = 0; i < skeleton.Names.Length; i++)
            into[i] = skeleton.InverseBind[i] * into[i];
    }
}
