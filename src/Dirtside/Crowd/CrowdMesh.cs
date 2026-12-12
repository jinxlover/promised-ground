using System.Numerics;
using System.Runtime.InteropServices;
using Dirtside.Assets;

namespace Dirtside.Crowd;

/// <summary>What every pass reads of a crowd vertex (24 bytes): place, joints and weights, and which breakable part it belongs to.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct CrowdPoint
{
    public Vector3 Position;
    /// <summary>Four joint numbers, one byte each.</summary>
    public uint Joints;
    /// <summary>Four weights as bytes that sum to 255.</summary>
    public uint Weights;
    /// <summary>The part that takes this vertex with it when it is lost (bit of BodyView.PartsLost), 255 none. v0.1.2 (humans W5): 16 + a part's bit for a stump cap (a vertex with u below
    /// -0.5, its part's bit in v: tools/blender/humans/build_gore.py), shown only when that part is lost (crowd_common.glsl crowdLost). v0.3.1 (v031-ragdoll): 32 + a part's bit for the
    /// same cap turned the other way (<see cref="CrowdLod.Pack"/>), shown only on a torn piece of a live ragdoll: it closes the limb's own end where it came off.</summary>
    public uint Part;
}

/// <summary>What only the colour pass reads (24 bytes).</summary>
[StructLayout(LayoutKind.Sequential)]
public struct CrowdSkin
{
    /// <summary>Normal and tangent as signed bytes; the tangent's w is its handedness.</summary>
    public uint Normal, Tangent;
    public Vector2 Uv;
    public uint Colour;
    /// <summary>v0.1.2 bugart: the night glow dots (<see cref="ModelPart.Glow"/>): weight, spacing, share, seed as bytes. 0: none.</summary>
    public uint Glow;
}

/// <summary>One run of indices with one material.</summary>
public sealed record CrowdRun(int Material, int First, int Count);

/// <summary>One level of detail, ready for the graphics card. Runs of double-sided materials come last.</summary>
public sealed record CrowdLod(CrowdPoint[] Points, CrowdSkin[] Skins, uint[] Indices, CrowdRun[] Runs)
{
    public int Triangles => Indices.Length / 3;

    /// <summary>Packs a model level. <paramref name="partOfJoint"/>: breakable part of each joint, 255 none.
    /// Build 5 (the long dark streaks): every triangle belongs wholly to one part. A seam triangle (shoulder, hip, neck) whose corners
    /// hang on a limb and on the body gets copies of its body-side corners that carry the limb's part, so a lost limb takes the whole
    /// triangle with it instead of stretching a sliver from the body to the point the shader throws lost corners to.</summary>
    /// <param name="partOfMaterial">v0.1.8 (fp): the part of every point of a material, when its body.json gives the material to a part (CrowdSource.PartMaterials); 16 + bit: seen only while that part is lost.</param>
    public static CrowdLod Pack(Model model, IReadOnlyList<ModelPart> parts, byte[] partOfJoint, IReadOnlyDictionary<int, uint>? partOfMaterial = null)
    {
        var points = new List<CrowdPoint>(); var skins = new List<CrowdSkin>(); var indices = new List<uint>(); var runs = new List<CrowdRun>();
        foreach (var part in parts.OrderBy(p => model.Materials[p.Material].DoubleSided))
        {
            var start = (uint)points.Count; var run = runs.Count; runs.Add(new CrowdRun(part.Material, indices.Count, part.Indices.Length));
            var local = Reorder(part.Indices, part.Vertices.Length); var partOf = new uint[part.Vertices.Length];
            for (var i = 0; i < part.Vertices.Length; i++)
            {
                ref var v = ref part.Vertices[i]; var s = part.Skin is { } skin ? skin[i] : new SkinVertex { Weights = Vector4.UnitX };
                var (joints, weights) = PackWeights(s); partOf[i] = v.Uv.X < -0.5f ? 16 + (uint)Math.Clamp((int)MathF.Floor(v.Uv.Y), 0, 15) : partOfMaterial is not null && partOfMaterial.TryGetValue(part.Material, out var byMaterial) ? byMaterial : partOfJoint[MainJoint(s)]; points.Add(new CrowdPoint { Position = v.Position, Joints = joints, Weights = weights, Part = partOf[i] });
                skins.Add(new CrowdSkin { Normal = Signed(new Vector4(v.Normal, 0)), Tangent = Signed(v.Tangent), Uv = v.Uv, Colour = Unsigned(v.Color), Glow = part.Glow is { } glow ? glow[i] : 0 });
            }
            var copies = new Dictionary<(uint Vertex, uint Part), uint>();
            for (var t = 0; t + 2 < local.Length; t += 3)
            {
                uint a = partOf[local[t]], b = partOf[local[t + 1]], c = partOf[local[t + 2]];
                if (a == b && b == c) continue;
                var limb = SeamPart(a, b, c);
                for (var k = t; k < t + 3; k++)
                {
                    var vi = local[k]; if (partOf[vi] == limb) continue;
                    if (!copies.TryGetValue((vi, limb), out var copy))
                    {
                        copy = (uint)(points.Count - start); copies[(vi, limb)] = copy;
                        points.Add(points[(int)(start + vi)] with { Part = limb }); skins.Add(skins[(int)(start + vi)]);
                    }
                    local[k] = copy;
                }
            }
            // v0.3.1 (v031-ragdoll): each stump cap again, turned the other way and facing out of the limb, part 32 + its bit: a torn piece (a live ragdoll's flying limb) shows it at
            // its own cut (CrowdPart.WritePiece holds its corners to the piece), so the limb is closed where it came off. Nothing else ever shows it.
            var back = new List<uint>(); var turned = new Dictionary<uint, uint>();
            for (var t = 0; t + 2 < local.Length; t += 3)
            {
                uint a = Of(local[t]), b = Of(local[t + 1]), c = Of(local[t + 2]); if (a is < 16 or >= 32 || a != b || b != c) continue;
                foreach (var k in (ReadOnlySpan<int>)[t, t + 2, t + 1])
                {
                    var vi = local[k]; if (!turned.TryGetValue(vi, out var copy)) { copy = (uint)(points.Count - start); turned[vi] = copy; points.Add(points[(int)(start + vi)] with { Part = a + 16 }); var sk = skins[(int)(start + vi)]; skins.Add(sk with { Normal = Flip(sk.Normal), Tangent = Flip(sk.Tangent) }); }
                    back.Add(copy);
                }
            }
            uint Of(uint vi) => points[(int)(start + vi)].Part;
            indices.AddRange(local.Select(i => i + start)); indices.AddRange(back.Select(i => i + start)); runs[run] = runs[run] with { Count = local.Length + back.Count };
        }
        return new CrowdLod([.. points], [.. skins], [.. indices], [.. runs]);
    }

    /// <summary>The part a seam triangle goes with: a limb before the body (255); between two limbs, the one most of its corners hang
    /// on, the lower bit on a tie.</summary>
    public static uint SeamPart(uint a, uint b, uint c)
    {
        if (a != 255 && (a == b || a == c)) return a;
        if (b != 255 && b == c) return b;
        var best = 255u; foreach (var p in (ReadOnlySpan<uint>)[a, b, c]) if (p != 255 && p < best) best = p;
        return best;
    }

    public static int MainJoint(in SkinVertex s)
    {
        var (best, joint) = (s.Weights.X, s.Joint0);
        if (s.Weights.Y > best) (best, joint) = (s.Weights.Y, s.Joint1);
        if (s.Weights.Z > best) (best, joint) = (s.Weights.Z, s.Joint2);
        return s.Weights.W > best ? s.Joint3 : joint;
    }

    /// <summary>Heaviest first (the shader stops at the first empty one), as bytes that sum to 255.</summary>
    private static (uint Joints, uint Weights) PackWeights(in SkinVertex s)
    {
        Span<(int W, int J)> b = [((int)MathF.Round(s.Weights.X * 255), s.Joint0), ((int)MathF.Round(s.Weights.Y * 255), s.Joint1), ((int)MathF.Round(s.Weights.Z * 255), s.Joint2), ((int)MathF.Round(s.Weights.W * 255), s.Joint3)];
        b.Sort((x, y) => y.W.CompareTo(x.W)); b[0].W += 255 - b[0].W - b[1].W - b[2].W - b[3].W; uint joints = 0, weights = 0;
        for (var i = 0; i < 4; i++) { joints |= (uint)b[i].J << i * 8; weights |= (uint)b[i].W << i * 8; }
        return (joints, weights);
    }

    /// <summary>A packed signed direction turned round (x, y, z; w kept).</summary>
    private static uint Flip(uint packed)
    {
        var r = packed & 0xFF000000u; for (var i = 0; i < 3; i++) r |= (uint)(byte)(sbyte)Math.Clamp(-(sbyte)(byte)(packed >> i * 8), -127, 127) << i * 8; return r;
    }

    private static uint Signed(Vector4 v) => (uint)((byte)(sbyte)MathF.Round(Math.Clamp(v.X, -1, 1) * 127) | (byte)(sbyte)MathF.Round(Math.Clamp(v.Y, -1, 1) * 127) << 8
        | (byte)(sbyte)MathF.Round(Math.Clamp(v.Z, -1, 1) * 127) << 16 | (byte)(sbyte)MathF.Round(Math.Clamp(v.W, -1, 1) * 127) << 24);
    private static uint Unsigned(Vector4 v) => (uint)((byte)MathF.Round(Math.Clamp(v.X, 0, 1) * 255) | (byte)MathF.Round(Math.Clamp(v.Y, 0, 1) * 255) << 8
        | (byte)MathF.Round(Math.Clamp(v.Z, 0, 1) * 255) << 16 | (byte)MathF.Round(Math.Clamp(v.W, 0, 1) * 255) << 24);

    /// <summary>Triangles in an order that reuses vertices the card has just worked out (Sander's "tipsify"), so each vertex is skinned about once.</summary>
    public static uint[] Reorder(uint[] indices, int vertices, int cache = 24)
    {
        var live = new int[vertices]; foreach (var i in indices) live[i]++;
        var first = new int[vertices + 1]; for (var v = 0; v < vertices; v++) first[v + 1] = first[v] + live[v];
        var fill = (int[])first.Clone(); var around = new int[indices.Length];
        for (var i = 0; i < indices.Length; i++) around[fill[indices[i]]++] = i / 3;
        var stamp = new int[vertices]; var done = new bool[indices.Length / 3]; var result = new uint[indices.Length]; var at = 0; var time = cache + 1; var next = 0;
        var dead = new Stack<int>(); var near = new List<int>(); var fan = 0;
        while (fan >= 0 && fan < vertices)
        {
            near.Clear();
            for (var k = first[fan]; k < first[fan + 1]; k++)
            {
                var t = around[k]; if (done[t]) continue;
                done[t] = true;
                for (var c = 0; c < 3; c++)
                {
                    var v = (int)indices[t * 3 + c]; result[at++] = (uint)v; dead.Push(v); near.Add(v); live[v]--;
                    if (time - stamp[v] > cache) stamp[v] = time++;
                }
            }
            var best = -1; var score = -1;
            foreach (var v in near)
            {
                if (live[v] <= 0) continue;
                var p = time - stamp[v] + 2 * live[v] <= cache ? time - stamp[v] : 0;
                if (p > score) { score = p; best = v; }
            }
            while (best < 0 && dead.Count > 0) { var v = dead.Pop(); if (live[v] > 0) best = v; }
            while (best < 0 && next < vertices) { if (live[next] > 0) best = next; next++; }
            fan = best;
        }
        return result;
    }

    /// <summary>A rough lower level of detail for a model that came with one level only: vertices in the same small box and
    /// on the same joint become one. Good enough below about 60 pixels; real models bring their own levels.</summary>
    /// <param name="seams">v0.3.8 (speed back, P4): for a level that can be seen larger than that. The same boxes, the same corners and the same triangles,
    /// but a box's corners split again where the model's own were split: along a texture seam or a hard edge (corners no edge of the model joins inside
    /// the box), and between a stump cap and the body. Each side keeps its own texture place, normal and tangent (the mean of its own corners), so seams
    /// and hard edges are kept; all of them share the box's place and weights, so nothing opens up when the body moves. The boxes may then grow to the model's
    /// own size (a Hill bug's middle level needs boxes over 0.6 m).</param>
    public static List<ModelPart> Coarser(IReadOnlyList<ModelPart> parts, int triangles, bool seams = false)
    {
        List<ModelPart>? best = null; float small = 0.002f, large = seams ? MathF.Max(0.6f, Extent(parts)) : 0.6f, chosen = 0;
        for (var step = 0; step < 14; step++)
        {
            var cell = MathF.Sqrt(small * large); var tried = parts.Select(p => Cluster(p, cell)).Where(p => p.Indices.Length > 0).ToList(); var count = tried.Sum(p => p.Indices.Length / 3);
            if (count > triangles) small = cell; else { large = cell; best = tried; chosen = cell; }
        }
        if (best is not { Count: > 0 }) return [.. parts];
        return seams ? [.. parts.Select(p => Cluster(p, chosen, true)).Where(p => p.Indices.Length > 0)] : best;
    }

    private static float Extent(IReadOnlyList<ModelPart> parts)
    {
        var lo = new Vector3(float.MaxValue); var hi = new Vector3(float.MinValue); foreach (var p in parts) foreach (var v in p.Vertices) { lo = Vector3.Min(lo, v.Position); hi = Vector3.Max(hi, v.Position); }
        return hi.X >= lo.X ? Vector3.Distance(lo, hi) : 0;
    }

    private static ModelPart Cluster(ModelPart part, float cell, bool seams = false)
    {
        var map = new Dictionary<(int, int, int, int), int>(); var to = new int[part.Vertices.Length]; var sum = new List<(Vector3 P, Vector3 N, int Count, int Kept)>();
        for (var i = 0; i < part.Vertices.Length; i++)
        {
            ref var v = ref part.Vertices[i]; var p = v.Position / cell; var key = ((int)MathF.Floor(p.X), (int)MathF.Floor(p.Y), (int)MathF.Floor(p.Z), part.Skin is { } s ? MainJoint(s[i]) : 0);
            if (!map.TryGetValue(key, out var k)) { map[key] = k = sum.Count; sum.Add((default, default, 0, i)); }
            var a = sum[k]; sum[k] = (a.P + v.Position, a.N + v.Normal, a.Count + 1, a.Kept); to[i] = k;
        }
        if (seams) return ClusterSeams(part, to, sum);
        var vertices = new MeshVertex[sum.Count]; var skin = part.Skin is null ? null : new SkinVertex[sum.Count]; var glow = part.Glow is null ? null : new uint[sum.Count];
        for (var k = 0; k < sum.Count; k++)
        {
            var (p, n, count, kept) = sum[k]; vertices[k] = part.Vertices[kept]; vertices[k].Position = p / count;
            if (n.LengthSquared() > 1e-6f) vertices[k].Normal = Vector3.Normalize(n);
            if (skin is not null) skin[k] = part.Skin![kept];
            if (glow is not null) glow[k] = part.Glow![kept];
        }
        var indices = new List<uint>(); var seen = new HashSet<(int, int, int)>();
        for (var t = 0; t < part.Indices.Length; t += 3)
        {
            int a = to[part.Indices[t]], b = to[part.Indices[t + 1]], c = to[part.Indices[t + 2]];
            if (a == b || b == c || a == c) continue;
            var turned = a < b && a < c ? (a, b, c) : b < c ? (b, c, a) : (c, a, b);
            if (seen.Add(turned)) { indices.Add((uint)a); indices.Add((uint)b); indices.Add((uint)c); }
        }
        return new ModelPart(part.Material, vertices, [.. indices], skin, glow);
    }

    /// <summary>v0.3.8 (speed back, P4): <see cref="Cluster"/>'s boxes (<paramref name="to"/>, <paramref name="sum"/>), each split into the groups of its corners that
    /// edges of the model join inside it (a stump cap's corners never with the body's). Triangles are the same as Cluster's: one for each different
    /// three boxes, the first met; its corners are then the groups its own corners fell in. Groups no triangle uses are left out.</summary>
    private static ModelPart ClusterSeams(ModelPart part, int[] to, List<(Vector3 P, Vector3 N, int Count, int Kept)> sum)
    {
        var n = part.Vertices.Length; var root = new int[n]; for (var i = 0; i < n; i++) root[i] = i;
        int Find(int x) { while (root[x] != x) { root[x] = root[root[x]]; x = root[x]; } return x; }
        int Cap(int i) => part.Vertices[i].Uv.X < -0.5f ? (int)MathF.Floor(part.Vertices[i].Uv.Y) : -1; // a stump cap's corner (CrowdLod.Pack): its part in v
        for (var t = 0; t + 2 < part.Indices.Length; t += 3)
            for (var e = 0; e < 3; e++)
            {
                int a = (int)part.Indices[t + e], b = (int)part.Indices[t + (e + 1) % 3];
                if (to[a] == to[b] && Cap(a) == Cap(b)) { a = Find(a); b = Find(b); if (a != b) root[Math.Max(a, b)] = Math.Min(a, b); }
            }
        var group = new int[n]; var first = new Dictionary<int, int>(); var members = new List<(Vector3 N, Vector4 T, Vector2 Uv, Vector4 Colour, int Count, int Kept, int Box)>();
        for (var i = 0; i < n; i++)
        {
            var r = Find(i); ref var v = ref part.Vertices[i];
            if (!first.TryGetValue(r, out var g)) { first[r] = g = members.Count; members.Add((default, default, default, default, 0, i, to[i])); }
            var m = members[g]; members[g] = (m.N + v.Normal, m.T + v.Tangent, m.Uv + v.Uv, m.Colour + v.Color, m.Count + 1, m.Kept, m.Box); group[i] = g;
        }
        var indices = new List<uint>(); var seen = new HashSet<(int, int, int)>(); var at = new int[members.Count]; Array.Fill(at, -1); var used = 0;
        for (var t = 0; t < part.Indices.Length; t += 3)
        {
            int ia = (int)part.Indices[t], ib = (int)part.Indices[t + 1], ic = (int)part.Indices[t + 2]; int a = to[ia], b = to[ib], c = to[ic];
            if (a == b || b == c || a == c) continue;
            var turned = a < b && a < c ? (a, b, c) : b < c ? (b, c, a) : (c, a, b);
            if (!seen.Add(turned)) continue;
            foreach (var corner in (ReadOnlySpan<int>)[ia, ib, ic]) { ref var o = ref at[group[corner]]; if (o < 0) o = used++; indices.Add((uint)o); }
        }
        var vertices = new MeshVertex[used]; var skin = part.Skin is null ? null : new SkinVertex[used]; var glow = part.Glow is null ? null : new uint[used];
        for (var g = 0; g < members.Count; g++)
        {
            if (at[g] < 0) continue;
            var (nsum, tsum, uv, colour, count, kept, box) = members[g]; var shared = sum[box]; ref var w = ref vertices[at[g]]; w = part.Vertices[kept];
            w.Position = shared.P / shared.Count; w.Uv = uv / count; w.Color = colour / count;
            if (nsum.LengthSquared() > 1e-6f) w.Normal = Vector3.Normalize(nsum);
            var t = new Vector3(tsum.X, tsum.Y, tsum.Z); t -= w.Normal * Vector3.Dot(w.Normal, t);
            if (t.LengthSquared() > 1e-8f) w.Tangent = new Vector4(Vector3.Normalize(t), part.Vertices[kept].Tangent.W);
            if (skin is not null) skin[at[g]] = part.Skin![shared.Kept]; // the box's weights for every group in it: the split corners move together
            if (glow is not null) glow[at[g]] = part.Glow![kept];
        }
        return new ModelPart(part.Material, vertices, [.. indices], skin, glow);
    }
}
