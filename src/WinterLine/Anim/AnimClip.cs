using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using WinterLine.Assets;

namespace WinterLine.Anim;

/// <summary>
/// One soldier animation clip (written by tools/blender/export_clips.py).
///
/// Conventions (model space = game axes: metres, +Y up, the soldier faces +X, his right is +Z, origin on the ground):
/// <list type="bullet">
/// <item><see cref="Root"/>[f] is the model-space position of the root bone (Hips, bone 0) at frame f: root motion
///   included (the clip starts with the hips over the origin, facing +X).</item>
/// <item><see cref="Local"/>[f * Bones.Length + b] is bone b's full local rotation relative to its parent's frame
///   (glTF-style: it replaces the joint node's rest rotation; the joint's translation stays the rest one from the
///   skin). For bone 0 it is the model-space rotation.</item>
/// <item>A looping clip's last frame closes the cycle: its rotations equal frame 0's and its root is one cycle
///   (<see cref="CycleOffset"/>) further on. <see cref="Length"/> is (FrameCount - 1) / Fps for every clip.</item>
/// </list>
/// </summary>
public sealed record AnimClip(string Name, float Fps, bool Loops, int FrameCount, string[] Bones, Vector3[] Root, Quaternion[] Local)
{
    public const uint Version = 1;
    public const int MaxBones = 256;
    public const int MaxFrames = 30 * 120;
    const int HeaderBytes = 24;

    /// <summary>Parent index of each bone (-1 for the root, otherwise an earlier bone).</summary>
    public int[] Parents { get; init; } = [];

    /// <summary>Seconds from the first frame to the last.</summary>
    public float Length => (FrameCount - 1) / Fps;

    /// <summary>Horizontal root travel of one pass (last frame minus first, Y dropped); zero for clips that do not loop.</summary>
    public Vector3 CycleOffset => Loops ? Horizontal(Root[^1] - Root[0]) : Vector3.Zero;

    /// <summary>Metres per second over the ground from root motion: horizontal root travel first to last frame over
    /// <see cref="Length"/>. Locomotion moves a soldier at this speed so the planted feet do not slide.</summary>
    public float GroundSpeed => Length > 0 ? Horizontal(Root[^1] - Root[0]).Length() / Length : 0f;

    static Vector3 Horizontal(Vector3 v) => new(v.X, 0, v.Z);

    /// <summary>
    /// Reads a .wlanim (little-endian): "WLAN"; u32 version (1); u32 boneCount; u32 frameCount; f32 fps; u32 flags
    /// (bit 0 = loops); per bone: u8 name length, UTF-8 name, i32 parent; per frame: f32x3 root position, then per
    /// bone f32x4 local rotation (x, y, z, w). The clip's <see cref="Name"/> is the file name without extension.
    /// Anything missing, damaged or out of range throws <see cref="AssetException"/> naming the file.
    /// </summary>
    public static AnimClip Load(string path)
    {
        byte[] bytes;
        try
        {
            // The header is checked against the file length before the file is read, so a damaged header cannot
            // make the loader read (or allocate for) more than a clip of the declared size could hold.
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            var header = new byte[HeaderBytes];
            var got = stream.ReadAtLeast(header, HeaderBytes, throwOnEndOfStream: false);
            if (got == HeaderBytes)
                CheckLength(path, header, stream.Length);
            bytes = new byte[stream.Length];
            stream.Position = 0;
            stream.ReadExactly(bytes);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            throw new AssetException(path, $"cannot read animation clip ({e.Message})", e);
        }
        return Parse(path, bytes);
    }

    /// <summary>Bone and frame counts in range, and a file length a clip of that size could have (names 1..255 bytes).</summary>
    static void CheckLength(string path, byte[] header, long length)
    {
        if (Encoding.ASCII.GetString(header, 0, 4) != "WLAN")
            return;   // Parse reports the bad magic
        var bones = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(8));
        var frames = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(12));
        if (bones is 0 or > MaxBones)
            throw new AssetException(path, $"bone count {bones} out of range (1..{MaxBones})");
        if (frames is 0 or > MaxFrames)
            throw new AssetException(path, $"frame count {frames} out of range (1..{MaxFrames})");
        var data = (long)frames * (12 + 16 * bones);
        long min = HeaderBytes + bones * 6L + data, max = HeaderBytes + bones * 260L + data;
        if (length < min)
            throw new AssetException(path, $"truncated: {length} bytes, at least {min} needed for {frames} frames of {bones} bones");
        if (length > max)
            throw new AssetException(path, $"extra bytes: {length} bytes, at most {max} for {frames} frames of {bones} bones");
    }

    static AnimClip Parse(string path, byte[] bytes)
    {
        var s = bytes.AsSpan();
        if (s.Length < HeaderBytes)
            throw new AssetException(path, $"truncated: {s.Length} bytes is too short for a .wlanim header");
        if (Encoding.ASCII.GetString(bytes, 0, 4) != "WLAN")
            throw new AssetException(path, "not a .wlanim file (magic is not WLAN)");
        var version = BinaryPrimitives.ReadUInt32LittleEndian(s[4..]);
        if (version != Version)
            throw new AssetException(path, $"unsupported .wlanim version {version} (expected {Version})");
        var boneCount = BinaryPrimitives.ReadUInt32LittleEndian(s[8..]);
        var frameCount = BinaryPrimitives.ReadUInt32LittleEndian(s[12..]);
        var fps = BinaryPrimitives.ReadSingleLittleEndian(s[16..]);
        var flags = BinaryPrimitives.ReadUInt32LittleEndian(s[20..]);
        if (boneCount is 0 or > MaxBones)
            throw new AssetException(path, $"bone count {boneCount} out of range (1..{MaxBones})");
        if (frameCount is 0 or > MaxFrames)
            throw new AssetException(path, $"frame count {frameCount} out of range (1..{MaxFrames})");
        if (!float.IsFinite(fps) || fps <= 0 || fps > 1000)
            throw new AssetException(path, $"fps {fps} out of range");
        if ((flags & ~1u) != 0)
            throw new AssetException(path, $"unknown flags 0x{flags:X}");
        var loops = (flags & 1) != 0;
        if (loops && frameCount < 2)
            throw new AssetException(path, "a looping clip needs at least two frames (the last closes the cycle)");

        var bones = new string[boneCount];
        var parents = new int[boneCount];
        var at = HeaderBytes;
        for (var b = 0; b < boneCount; b++)
        {
            if (at + 1 > s.Length)
                throw new AssetException(path, $"truncated in the bone table (bone {b})");
            int len = s[at++];
            if (len == 0)
                throw new AssetException(path, $"bone {b} has an empty name");
            if (at + len + 4 > s.Length)
                throw new AssetException(path, $"truncated in the bone table (bone {b})");
            try
            {
                bones[b] = new UTF8Encoding(false, true).GetString(s.Slice(at, len));
            }
            catch (DecoderFallbackException e)
            {
                throw new AssetException(path, $"bone {b} name is not valid UTF-8", e);
            }
            at += len;
            parents[b] = BinaryPrimitives.ReadInt32LittleEndian(s[at..]);
            at += 4;
            var p = parents[b];
            if (b == 0 ? p != -1 : p < 0 || p >= b)
                throw new AssetException(path,
                    $"bone {b} ({bones[b]}) has parent index {p} out of range ({(b == 0 ? "the first bone must be the root, -1" : $"0..{b - 1}")})");
        }
        if (bones.Distinct().Count() != bones.Length)
            throw new AssetException(path, "duplicate bone names");

        var frameBytes = 12L + 16L * boneCount;
        var expected = at + frameBytes * frameCount;
        if (s.Length != expected)
            throw new AssetException(path, s.Length < expected
                ? $"truncated: {s.Length} bytes, expected {expected} for {frameCount} frames of {boneCount} bones"
                : $"extra bytes: {s.Length} bytes, expected {expected}");

        var root = new Vector3[frameCount];
        var local = new Quaternion[frameCount * boneCount];
        for (var f = 0; f < frameCount; f++)
        {
            root[f] = new Vector3(F(s, ref at), F(s, ref at), F(s, ref at));
            if (!float.IsFinite(root[f].X) || !float.IsFinite(root[f].Y) || !float.IsFinite(root[f].Z))
                throw new AssetException(path, $"frame {f}: root position is not finite");
            for (var b = 0; b < boneCount; b++)
            {
                var q = new Quaternion(F(s, ref at), F(s, ref at), F(s, ref at), F(s, ref at));
                var n = q.Length();
                if (!float.IsFinite(n) || MathF.Abs(n - 1f) > 1e-3f)
                    throw new AssetException(path, $"frame {f}, bone {bones[b]}: rotation is not a unit quaternion (length {n})");
                local[f * boneCount + b] = Quaternion.Normalize(q);
            }
        }
        return new AnimClip(System.IO.Path.GetFileNameWithoutExtension(path), fps, loops, (int)frameCount, bones, root, local)
        {
            Parents = parents,
        };
    }

    static float F(ReadOnlySpan<byte> s, ref int at)
    {
        var v = BinaryPrimitives.ReadSingleLittleEndian(s[at..]);
        at += 4;
        return v;
    }
}
