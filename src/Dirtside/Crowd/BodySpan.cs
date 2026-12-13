using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Dirtside.Crowd;

/// <summary>
/// v0.3.11 (load): how far a body reaches at a baked frame. <see cref="CrowdKind.Posed"/> for every point of a level, one at a time, through some 6,000 frames took 2 to 3 s for each of the eight
/// first-person bodies (their simplest level has 46,000 points) and was half of the whole start. Here each place counts once for a joint (corners split for the texture lie on each other) and
/// many are worked out at once, with the very same sums in the same order: the numbers come out the same to the last bit.
/// </summary>
internal sealed class BodySpan
{
    private readonly (int Joint, int First, int Count)[] _joints; private readonly float[] _x, _y, _z;

    public BodySpan(CrowdPoint[] points)
    {
        var seen = new HashSet<(uint, Vector3)>(points.Length); var by = new SortedDictionary<int, List<Vector3>>();
        foreach (ref readonly var p in points.AsSpan()) { var joint = p.Joints & 255; if (!seen.Add((joint, p.Position))) continue; if (!by.TryGetValue((int)joint, out var l)) by[(int)joint] = l = []; l.Add(p.Position); }
        // Each joint's places fill whole vectors: the last one stands in for what is missing.
        var wide = Vector<float>.Count; foreach (var l in by.Values) while (l.Count % wide != 0) l.Add(l[^1]);
        var all = by.Values.Sum(l => l.Count); _x = new float[all]; _y = new float[all]; _z = new float[all]; _joints = new (int, int, int)[by.Count]; int at = 0, j = 0;
        foreach (var (joint, l) in by) { _joints[j++] = (joint, at, l.Count); foreach (var p in l) { _x[at] = p.X; _y[at] = p.Y; _z[at++] = p.Z; } }
    }

    /// <summary>Widens a box to everything the body covers at this frame.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public void Grow(Vector4[] rows, int joints, int frame, ref Vector3 lo, ref Vector3 hi)
    {
        var wide = Vector<float>.Count; Vector<float> lx = new(lo.X), ly = new(lo.Y), lz = new(lo.Z), hx = new(hi.X), hy = new(hi.Y), hz = new(hi.Z);
        ref var xs = ref MemoryMarshal.GetArrayDataReference(_x); ref var ys = ref MemoryMarshal.GetArrayDataReference(_y); ref var zs = ref MemoryMarshal.GetArrayDataReference(_z);
        foreach (var (joint, first, count) in _joints)
        {
            var o = (frame * joints + joint) * 3; Vector4 a = rows[o], b = rows[o + 1], c = rows[o + 2];
            Vector<float> ax = new(a.X), ay = new(a.Y), az = new(a.Z), aw = new(a.W), bx = new(b.X), by = new(b.Y), bz = new(b.Z), bw = new(b.W), cx = new(c.X), cy = new(c.Y), cz = new(c.Z), cw = new(c.W);
            for (var i = first; i < first + count; i += wide)
            {
                var x = Vector.LoadUnsafe(ref xs, (nuint)i); var y = Vector.LoadUnsafe(ref ys, (nuint)i); var z = Vector.LoadUnsafe(ref zs, (nuint)i);
                var px = (x * ax + y * ay) + (z * az + aw); var py = (x * bx + y * by) + (z * bz + bw); var pz = (x * cx + y * cy) + (z * cz + cw); // the order of Vector4.Dot
                lx = Vector.Min(lx, px); ly = Vector.Min(ly, py); lz = Vector.Min(lz, pz); hx = Vector.Max(hx, px); hy = Vector.Max(hy, py); hz = Vector.Max(hz, pz);
            }
        }
        for (var i = 0; i < wide; i++) { lo = Vector3.Min(lo, new Vector3(lx[i], ly[i], lz[i])); hi = Vector3.Max(hi, new Vector3(hx[i], hy[i], hz[i])); }
    }
}
