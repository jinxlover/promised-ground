using System.Numerics;
using Dirtside.Assets;
using Dirtside.Render;

namespace Dirtside.Gore;

/// <summary>Triangles of one level of a piece; <see cref="Set"/>: its texture set, -1 coloured by code.</summary>
public readonly record struct PieceMesh(int FirstIndex, int IndexCount, int VertexOffset, int Set);

/// <summary>One kind of piece: its levels, the points it lands on, and how it behaves.</summary>
public sealed class PieceShape
{
    public required string Name;
    public PieceMesh[] Levels = [];
    /// <summary>Furthest points out, for touching the ground (metres at size 1, from the middle of mass).</summary>
    public Vector3[] Feet = [];
    public Vector3 Half; public float Radius;
    /// <summary>Wet and heavy: lands dead and leaves more behind.</summary>
    public bool Meat;
    /// <summary>In the body it came from, the joint's place from the middle of mass (real files only).</summary>
    public Vector3 Middle;
    /// <summary>Where its middle sits in the whole body, which faces +X (real files that keep the place in their nodes).</summary>
    public Vector3? Home;
    public int Triangles;
}

/// <summary>
/// The pieces bodies come apart into. From <c>&lt;kind&gt;.gore.glb</c> when it exists (docs/BODIES.md), else made here: curved shell plates
/// with pale worn rims, jointed legs, scythes, a wedge head, meat, guts, and half a carcass. Stand-ins are metres for a 1.3 m high bug; a man's ("man_...") for a man.
/// Vertex colour of stand-ins: r shell, g rim, b hollow, a raw flesh.
/// </summary>
public sealed class PieceShapes
{
    public readonly List<PieceShape> All = []; public readonly List<MeshVertex> Vertices = []; public readonly List<uint> Indices = [];
    private readonly Dictionary<string, (int[] Parts, int[] Chunks)?> _kinds = [];
    private static readonly string[] Plates = ["plate_0", "plate_1", "plate_2"];
    public bool Real { get; private set; }

    public PieceShapes()
    {
        foreach (var (name, make, meat) in new (string, Action<Builder, int>, bool)[]
        {
            ("plate_0", (b, d) => b.Plate(d, 0.62f, 0.46f, 0.30f, 1), false), ("plate_1", (b, d) => b.Plate(d, 0.44f, 0.42f, 0.20f, 2), false), ("plate_2", (b, d) => b.Plate(d, 0.34f, 0.29f, 0.22f, 3), false),
            ("leg_a", (b, d) => b.Leg(d, 1f, 4), false), ("leg_b", (b, d) => b.Leg(d, 0.8f, 5), false), ("arm", (b, d) => b.Scythe(d, 6), false), ("head", (b, d) => b.Head(d, 7), false),
            ("meat_0", (b, d) => b.Lump(d, new Vector3(0.15f, 0.10f, 0.11f), 8, 0.9f), true), ("meat_1", (b, d) => b.Lump(d, new Vector3(0.10f, 0.075f, 0.085f), 9, 1f), true), ("gut", (b, d) => b.Gut(d, 10), true),
            ("carcass", (b, d) => b.Carcass(d, 11), true), ("shard_0", (b, d) => b.Shard(d, 0.21f, 12), false), ("shard_1", (b, d) => b.Shard(d, 0.14f, 13), false),
            // Build 4 (item 6): a man's limbs, STAND-INS in metres for a 1.85 m man: sleeve and glove, trouser and boot, helmeted head. Coloured by his coat.
            ("man_arm", (b, d) => b.ManArm(d, 14), false), ("man_leg", (b, d) => b.ManLeg(d, 15), false), ("man_head", (b, d) => b.ManHead(d, 16), false),
            // v0.1.2 (kills W3): a man torn in two at the waist by a Tunnel bug: his lower half, in the same make as the limbs above until the humans track's gore models replace them all.
            ("man_lower", (b, d) => b.ManLower(d, 17), false),
        })
        {
            var shape = new PieceShape { Name = name, Meat = meat }; var levels = new List<PieceMesh>();
            for (var d = 0; d < 3; d++) { var b = new Builder(); make(b, d); if (d == 0) b.Middle(out shape.Middle); levels.Add(Keep(b.V.ToArray(), b.I.ToArray(), -1, shape.Middle)); if (d == 0) { Measure(shape, b.V, shape.Middle); shape.Triangles = b.I.Count / 3; } }
            shape.Levels = levels.ToArray(); All.Add(shape);
        }
    }

    public int Find(string name) { for (var i = 0; i < All.Count; i++) if (All[i].Name == name) return i; return -1; }

    /// <summary>The pieces of a kind: index by breakable part, and loose lumps. Null: no file, use stand-ins.</summary>
    public (int[] Parts, int[] Chunks)? For(string kind, IReadOnlyList<string> parts, MeshPass meshes, out bool changed)
    {
        changed = false; if (_kinds.TryGetValue(kind, out var had)) return had;
        var path = Path.Combine(AssetFolder.Find(), "models", kind + ".gore.glb"); if (!File.Exists(path)) return _kinds[kind] = null;
        var model = GlbLoader.Load(path); // Pieces wear the textures of the whole animal: own.body is textures/models/<kind>/body.
        var skin = new Model { Path = Path.Combine(Path.GetDirectoryName(path)!, kind + ".glb"), Materials = model.Materials, Lods = model.Lods }; var found = new Dictionary<string, int>(); var chunks = new List<int>();
        foreach (var node in model.Nodes)
        {
            if (node.Parts.Count == 0) continue;
            var biggest = node.Parts.OrderByDescending(p => p.Indices.Length).First(); var shape = new PieceShape { Name = $"{kind}/{node.Name}", Meat = node.Name.StartsWith("chunk", StringComparison.Ordinal) };
            var v = node.Parts.SelectMany(p => p.Vertices).ToArray(); var ix = new List<uint>(); var from = 0u; foreach (var p in node.Parts) { foreach (var i in p.Indices) ix.Add(i + from); from += (uint)p.Vertices.Length; }
            var scale = Vector3.One; var local = node.Local; for (var up = node.Parent; up >= 0; up = model.Nodes[up].Parent) local *= model.Nodes[up].Local;
            if (Matrix4x4.Decompose(local, out scale, out var turn, out var place)) for (var i = 0; i < v.Length; i++) { v[i].Position = Vector3.Transform(v[i].Position * scale, turn); v[i].Normal = Vector3.Normalize(Vector3.Transform(v[i].Normal / scale, turn)); var t = Vector3.Transform(new Vector3(v[i].Tangent.X, v[i].Tangent.Y, v[i].Tangent.Z), turn); v[i].Tangent = new Vector4(t, v[i].Tangent.W); }
            var b = new Builder(); b.V.AddRange(v); b.I.AddRange(ix); b.Middle(out shape.Middle); Measure(shape, b.V, shape.Middle); shape.Triangles = ix.Count / 3;
            if (place.LengthSquared() > 1e-6f) shape.Home = place + shape.Middle;
            var set = meshes.Resolve(skin, biggest.Material).Set; var all = ix.ToArray();
            shape.Levels = [Keep(v, all, set, shape.Middle), Keep2(v, all, set, shape, 5f), Keep2(v, all, set, shape, 3f, false)];
            found[node.Name] = All.Count; if (shape.Meat) chunks.Add(All.Count); All.Add(shape);
        }
        changed = Real = true; return _kinds[kind] = (parts.Select(p => found.GetValueOrDefault(p, -1)).ToArray(), chunks.ToArray());
    }

    private PieceMesh Keep(MeshVertex[] v, uint[] i, int set, Vector3 middle)
    {
        var m = new PieceMesh(Indices.Count, i.Length, Vertices.Count, set); foreach (var x in v) Vertices.Add(x with { Position = x.Position - middle }); Indices.AddRange(i); return m;
    }

    /// <summary>A coarser level: vertices in the same small box become one.</summary>
    private PieceMesh Keep2(MeshVertex[] v, uint[] i, int set, PieceShape shape, float cells, bool sides = true)
    {
        var size = MathF.Max(shape.Half.X, MathF.Max(shape.Half.Y, shape.Half.Z)) * 2f / cells; var map = new Dictionary<(int, int, int, int), uint>(); var to = new uint[v.Length]; var outV = new List<MeshVertex>();
        for (var k = 0; k < v.Length; k++)
        {
            var p = v[k].Position / size; var n = v[k].Normal; var side = MathF.Abs(n.X) > MathF.Abs(n.Y) && MathF.Abs(n.X) > MathF.Abs(n.Z) ? n.X > 0 ? 0 : 1 : MathF.Abs(n.Y) > MathF.Abs(n.Z) ? n.Y > 0 ? 2 : 3 : n.Z > 0 ? 4 : 5; if (!sides) side = 0;
            var key = ((int)MathF.Floor(p.X), (int)MathF.Floor(p.Y), (int)MathF.Floor(p.Z), side); if (!map.TryGetValue(key, out var at)) { map[key] = at = (uint)outV.Count; outV.Add(v[k]); } else if (!sides) outV[(int)at] = outV[(int)at] with { Normal = outV[(int)at].Normal + n }; to[k] = at;
        }
        if (!sides) for (var k = 0; k < outV.Count; k++) outV[k] = outV[k] with { Normal = outV[k].Normal.LengthSquared() > 1e-6f ? Vector3.Normalize(outV[k].Normal) : Vector3.UnitY };
        var outI = new List<uint>(); for (var k = 0; k + 2 < i.Length; k += 3) { uint a = to[i[k]], b = to[i[k + 1]], c = to[i[k + 2]]; if ((outV[(int)a].Position - outV[(int)b].Position).LengthSquared() > 1e-10f && (outV[(int)b].Position - outV[(int)c].Position).LengthSquared() > 1e-10f && (outV[(int)c].Position - outV[(int)a].Position).LengthSquared() > 1e-10f) { outI.Add(a); outI.Add(b); outI.Add(c); } }
        return outI.Count < 6 ? Keep(v, i, set, shape.Middle) : Keep(outV.ToArray(), outI.ToArray(), set, shape.Middle);
    }

    private static void Measure(PieceShape shape, List<MeshVertex> v, Vector3 middle)
    {
        var lo = new Vector3(float.MaxValue); var hi = -lo; foreach (var x in v) { var p = x.Position - middle; lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p); shape.Radius = MathF.Max(shape.Radius, p.Length()); }
        shape.Half = Vector3.Max((hi - lo) / 2, new Vector3(0.02f)); var feet = new List<Vector3>();
        for (var y = -1; y <= 1; y++) for (var z = -1; z <= 1; z++) for (var x = -1; x <= 1; x++)
        {
            if (Math.Abs(x) + Math.Abs(y) + Math.Abs(z) is 0 or 2) continue;
            var best = v.MaxBy(q => Vector3.Dot(q.Position - middle, new Vector3(x / shape.Half.X, y / shape.Half.Y, z / shape.Half.Z) * shape.Radius)).Position - middle;
            if (!feet.Any(f => Vector3.Distance(f, best) < 0.12f * shape.Radius)) feet.Add(best);
        }
        shape.Feet = feet.ToArray();
    }

    // ------------------------------------------------------------------ making the stand-ins

    private sealed class Builder
    {
        public readonly List<MeshVertex> V = []; public readonly List<uint> I = [];
        public void Middle(out Vector3 m) { m = default; var total = 0f; for (var i = 0; i + 2 < I.Count; i += 3) { Vector3 a = V[(int)I[i]].Position, b = V[(int)I[i + 1]].Position, c = V[(int)I[i + 2]].Position; var w = Vector3.Cross(b - a, c - a).Length(); total += w; m += (a + b + c) / 3 * w; } m /= MathF.Max(total, 1e-9f); }
        private static float Hash(int a, int b, int s) { var h = (uint)(a * 1597334677) ^ (uint)(b * 3812015801L) ^ (uint)(s * 2798796415L); h ^= h >> 15; h *= 0x7feb352d; h ^= h >> 14; return (h >> 8) / 16777216f; }
        private static float Noise(float x, float y, int s) { int i = (int)MathF.Floor(x), j = (int)MathF.Floor(y); float f = x - i, g = y - j; f = f * f * (3 - 2 * f); g = g * g * (3 - 2 * g); return float.Lerp(float.Lerp(Hash(i, j, s), Hash(i + 1, j, s), f), float.Lerp(Hash(i, j + 1, s), Hash(i + 1, j + 1, s), f), g) * 2 - 1; }

        private uint Add(Vector3 p, Vector4 c, Vector2 uv) { V.Add(new MeshVertex { Position = p, Color = c, Uv = uv, Tangent = new Vector4(1, 0, 0, 1) }); return (uint)V.Count - 1; }

        /// <summary>A patch of nu x nv cells from a function; smooth normals; <paramref name="flip"/> turns it inside out.</summary>
        private void Grid(int nu, int nv, Func<float, float, (Vector3 P, Vector4 C)> f, bool flip = false, bool round = false)
        {
            var start = (uint)V.Count; for (var j = 0; j <= nv; j++) for (var i = 0; i <= nu; i++) { var (p, c) = f(i / (float)nu, j / (float)nv); Add(p, c, new Vector2(i / (float)nu, j / (float)nv)); }
            var i0 = I.Count;
            for (var j = 0; j < nv; j++) for (var i = 0; i < nu; i++)
            {
                uint a = start + (uint)(j * (nu + 1) + i), b = a + 1, c = a + (uint)nu + 1, d = c + 1;
                void Tri(uint x, uint y, uint z) { if (Vector3.Cross(V[(int)y].Position - V[(int)x].Position, V[(int)z].Position - V[(int)x].Position).LengthSquared() < 1e-14f) return; I.Add(x); if (flip) { I.Add(z); I.Add(y); } else { I.Add(y); I.Add(z); } }
                Tri(a, b, d); Tri(a, d, c);
            }
            var n = new Vector3[V.Count - start]; for (var t = i0; t < I.Count; t += 3) { int x = (int)I[t], y = (int)I[t + 1], z = (int)I[t + 2]; var q = Vector3.Cross(V[y].Position - V[x].Position, V[z].Position - V[x].Position); n[x - start] += q; n[y - start] += q; n[z - start] += q; }
            if (round) for (var j = 0; j <= nv; j++) { var s = n[j * (nu + 1)] + n[j * (nu + 1) + nu]; n[j * (nu + 1)] = n[j * (nu + 1) + nu] = s; }
            for (var k = 0; k < n.Length; k++) { var v = V[(int)start + k]; v.Normal = n[k].LengthSquared() > 1e-16f ? Vector3.Normalize(n[k]) : Vector3.UnitY; V[(int)start + k] = v; }
        }

        /// <summary>A tube along a line with a width at each step, closed at both ends. Colours by place along it.</summary>
        private void Tube(Vector3[] line, float[] wide, float[] high, Vector4[] colour, int sides, float lump = 0, int seed = 0)
        {
            var n = line.Length; var up = new Vector3[n]; var across = new Vector3[n]; var last = Vector3.UnitY;
            for (var k = 0; k < n; k++) { var d = Vector3.Normalize(line[Math.Min(k + 1, n - 1)] - line[Math.Max(k - 1, 0)]); if (MathF.Abs(Vector3.Dot(d, last)) > 0.95f) last = Vector3.UnitX; var s = Vector3.Normalize(Vector3.Cross(d, last)); last = Vector3.Cross(s, d); up[k] = last; across[k] = s; }
            Grid(sides, n + 1, (u, v) =>
            {
                var k = (int)MathF.Round(v * (n + 1)) - 1; var end = k < 0 || k >= n; k = Math.Clamp(k, 0, n - 1); var a = u * MathF.Tau; var r = end ? 0f : 1f + lump * Noise(u * 5 % 5, k * 1.7f, seed) * (u is 0 or 1 ? 0 : 1);
                return (line[k] + (across[k] * MathF.Cos(a) * wide[k] + up[k] * MathF.Sin(a) * high[k]) * r, colour[k]);
            }, flip: true, round: true);
        }

        private static readonly Vector4 Shell = new(1, 0, 0, 0), Rim = new(1, 1, 0, 0), Raw = new(0, 0, 0, 1), Skin = new(0.35f, 0, 0.5f, 0.4f);

        /// <summary>A back plate: a piece of barrel with a peaked, worn rear rim, raw meat and membrane under it.</summary>
        public void Plate(int d, float wide, float reach, float bend, int seed)
        {
            int nu = new[] { 14, 8, 4 }[d], nv = new[] { 7, 3, 2 }[d]; var arc = 1.28f;
            (Vector3, Vector4) At(float u, float v, float inset)
            {
                var a = (u * 2 - 1) * arc; var side = MathF.Abs(u * 2 - 1); var peak = MathF.Pow(1 - side, 1.6f) * 0.42f + MathF.Pow(side, 5) * 0.36f + 0.06f * Noise(u * 9, 1, seed); var x = (v - 0.5f) * reach + peak * reach * v * v - 0.16f * reach * side * side * (1 - v);
                var flare = 0.74f + 0.26f * MathF.Sin(MathF.Min(1, v * 1.15f) * MathF.PI / 2) + 0.08f * v * v * v; var r = wide * 0.5f * flare - inset; var ridge = 0.035f * wide * MathF.Exp(-side * side * 30f); var lift = v > 0.85f ? 0.012f : 0f;
                var worn = v > 0.97f || side > 0.96f ? 1f : v > 0.83f ? 0.62f : v > 0.7f ? 0.1f : 0f; var dent = 0.012f * Noise(u * 4 + 3, v * 3 + 5, seed + 1) * wide / 0.6f;
                return (new Vector3(x, MathF.Cos(a) * (r + ridge + lift + dent) * (0.55f + bend), MathF.Sin(a) * (r + dent)), new Vector4(1, worn, 0.15f * (1 - v), 0));
            }
            Grid(nu, nv, (u, v) => At(u, v, 0));
            Grid(nu, d == 0 ? 5 : nv, (u, v) => { var (p, c) = At(u, v, 0.022f + 0.012f * (Noise(u * 7, v * 6, seed + 2) + 1) * (1 - v)); return (p, v > 0.93f ? Rim with { Z = 0.3f } : new Vector4(0.25f * v, 0, 0.4f, 1f - 0.55f * v)); }, flip: true);
            Grid(nu, 1, (u, v) => { var (p, _) = At(u, 1, v * 0.022f); return (p, Rim); }, flip: true);
            Grid(nu, 1, (u, v) => { var (p, _) = At(u, 0, v * 0.034f); return (p, Raw); });
            foreach (var s in new[] { 0f, 1f }) Grid(nv, 1, (u, v) => { var (p, _) = At(s, u, v * 0.022f); return (p, Rim); }, flip: s == 0);
        }

        public void Leg(int d, float size, int seed)
        {
            var sides = new[] { 8, 5, 3 }[d]; Vector3 hip = new(0, 0, 0), knee = new Vector3(0.36f, 0.20f, 0.05f) * size, shin = new Vector3(0.74f, -0.16f, 0.02f) * size, toe = new Vector3(0.93f, -0.30f, 0.04f) * size;
            // Raw end, thigh, knee, shin, foot.
            Tube([hip - new Vector3(0.05f, 0.03f, 0) * size, hip, Vector3.Lerp(hip, knee, 0.25f), Vector3.Lerp(hip, knee, 0.85f), knee], [0.030f * size, 0.046f * size, 0.050f * size, 0.033f * size, 0.028f * size], [0.034f * size, 0.050f * size, 0.058f * size, 0.040f * size, 0.030f * size], [Raw, Raw, Shell with { W = 0.2f }, Shell, Skin], sides, 0.10f, seed);
            Tube([knee - new Vector3(0.01f, -0.02f, 0) * size, Vector3.Lerp(knee, shin, 0.10f), Vector3.Lerp(knee, shin, 0.5f), shin], [0.026f * size, 0.036f * size, 0.024f * size, 0.015f * size], [0.030f * size, 0.043f * size, 0.027f * size, 0.016f * size], [Skin, Rim with { Y = 0.5f }, Shell, Shell with { Y = 0.3f }], sides, 0.05f, seed + 1);
            if (d < 2) Tube([shin, Vector3.Lerp(shin, toe, 0.5f) + new Vector3(0, 0.015f, 0) * size, toe], [0.016f * size, 0.013f * size, 0.004f * size], [0.016f * size, 0.013f * size, 0.004f * size], [Skin, Shell, Rim], sides, 0, seed);
            if (d == 0) for (var k = 0; k < 4; k++) { var p = Vector3.Lerp(knee, shin, 0.3f + 0.17f * k); Tube([p, p + new Vector3(0.035f, -0.045f, 0) * size], [0.009f * size, 0.001f], [0.009f * size, 0.001f], [Shell, Rim], 3); }
        }

        /// <summary>A working arm: upper part, then a long saw-edged blade curving down.</summary>
        public void Scythe(int d, int seed)
        {
            var sides = new[] { 8, 5, 3 }[d]; Vector3 elbow = new(0.30f, 0.16f, 0);
            Tube([new(-0.05f, -0.02f, 0), new(0.02f, 0.01f, 0), new(0.16f, 0.10f, 0), elbow], [0.034f, 0.055f, 0.048f, 0.034f], [0.036f, 0.062f, 0.055f, 0.036f], [Raw, Raw, Shell, Skin], sides, 0.1f, seed);
            var n = new[] { 9, 5, 3 }[d]; var line = new Vector3[n]; var w = new float[n]; var h = new float[n]; var c = new Vector4[n];
            for (var k = 0; k < n; k++) { var t = k / (n - 1f); var a = 0.55f - 2.0f * t; line[k] = elbow + new Vector3(0.46f * t + 0.10f * MathF.Sin(t * 3.1f), 0.06f * MathF.Sin(t * 3.1f) - 0.46f * t * t, 0.02f * a); w[k] = MathF.Max(0.003f, 0.026f * (1 - 0.85f * t)); h[k] = MathF.Max(0.004f, 0.062f * MathF.Pow(MathF.Max(1 - t, 0), 0.55f) * (0.7f + 0.5f * MathF.Sin(t * 2.6f + 0.4f))); c[k] = new Vector4(1, t > 0.55f ? 0.9f : 0.25f, 0, 0); }
            Tube(line, w, h, c, sides, 0.04f, seed + 1);
            if (d == 0) for (var k = 2; k < n - 1; k++) { var p = line[k] - new Vector3(0.01f, h[k] * 0.8f, 0); Tube([p, p + new Vector3(-0.030f, -0.035f, 0)], [0.011f, 0.001f], [0.012f, 0.001f], [Rim with { Y = 0.5f }, Rim], 3); }
        }

        private void Blob(int nu, int nv, Vector3 middle, Vector3 size, Func<Vector3, float> lump, Func<Vector3, Vector4> colour) => Grid(nu, nv, (u, v) =>
        {
            float a = u * MathF.Tau, b = (v - 0.5f) * MathF.PI; var n = new Vector3(MathF.Cos(a) * MathF.Cos(b), MathF.Sin(b), MathF.Sin(a) * MathF.Cos(b)); if (u == 1) n = new Vector3(MathF.Cos(b), MathF.Sin(b), 0); return (middle + n * size * (1 + lump(n)), colour(n));
        }, flip: true, round: true);

        private static float Lumps(Vector3 n, float f, int s) => 0.6f * Noise(n.X * f + n.Z * 0.7f * f + 9, n.Y * f + n.Z * f * 0.7f + 4, s) + 0.4f * Noise(n.Z * f * 2 + 3, (n.Y - n.X) * f * 1.7f + 8, s + 1);

        public void Lump(int d, Vector3 size, int seed, float raw) => Blob(new[] { 16, 9, 5 }[d], new[] { 11, 6, 4 }[d], default, size, n => 0.42f * Lumps(n, 1.9f, seed) + 0.10f * Lumps(n, 5f, seed + 4), n => new Vector4(0, 0, 0.5f * Math.Clamp(0.4f - Lumps(n, 1.9f, seed), 0, 1), raw));

        public void Gut(int d, int seed)
        {
            var n = new[] { 18, 9, 5 }[d]; var line = new Vector3[n]; var w = new float[n]; var c = new Vector4[n];
            for (var k = 0; k < n; k++) { var t = k / (n - 1f); line[k] = new Vector3((t - 0.5f) * 0.62f, 0.05f * MathF.Sin(t * 13), 0.11f * MathF.Sin(t * 9 + 1) * (1 - 0.4f * t)); w[k] = (0.026f + 0.013f * MathF.Sin(t * 31)) * (1 - 0.5f * t); c[k] = new Vector4(0, 0, 0.2f + 0.2f * MathF.Sin(t * 31 + 2), 0.8f); }
            Tube(line, w, w, c, new[] { 8, 5, 3 }[d], 0.12f, seed);
        }

        public void Head(int d, int seed)
        {
            // A low wedge, six small dark eyes, two mandibles and the torn neck.
            Blob(new[] { 18, 10, 6 }[d], new[] { 12, 6, 4 }[d], default, new Vector3(0.22f, 0.105f, 0.145f), n => -0.42f * MathF.Max(n.X, 0) * MathF.Abs(n.Z) + 0.10f * MathF.Max(n.Y, 0) * MathF.Max(0, 1 - MathF.Abs(n.Z) * 4) + 0.05f * Lumps(n, 3, seed), n => n.X < -0.72f ? Raw : new Vector4(1, n.X > 0.55f && n.Y < 0.2f ? 0.5f : 0.1f, 0.2f * MathF.Max(-n.Y, 0), n.X < -0.5f ? 0.5f : 0));
            if (d == 0) for (var k = 0; k < 6; k++) { var s = k % 2 * 2 - 1; var row = k / 2; Blob(6, 4, new Vector3(0.155f - 0.045f * row, 0.052f + 0.012f * row, s * (0.052f + 0.022f * row)), new Vector3(0.016f - 0.002f * row), _ => 0, _ => new Vector4(0, 0, 1, 0)); }
            if (d < 2) foreach (var s in new[] { -1f, 1f }) Tube([new(0.15f, -0.05f, 0.06f * s), new(0.24f, -0.075f, 0.085f * s), new(0.31f, -0.08f, 0.055f * s), new(0.335f, -0.085f, 0.015f * s)], [0.026f, 0.024f, 0.016f, 0.003f], [0.026f, 0.022f, 0.014f, 0.003f], [Skin, Shell, Rim, Rim], d == 0 ? 6 : 4);
        }

        /// <summary>Half a trunk: two plates still on, the belly open, broken edges and meat hanging out.</summary>
        public void Carcass(int d, int seed)
        {
            int nu = new[] { 22, 12, 7 }[d], nv = new[] { 12, 6, 4 }[d];
            Blob(nu, nv, new(0, -0.02f, 0), new Vector3(0.40f, 0.17f, 0.23f), n => 0.16f * Lumps(n, 2.4f, seed) - 0.22f * MathF.Max(0, n.X - 0.5f) + 0.07f * MathF.Sin(n.X * 17) * MathF.Max(0, 0.6f - n.Y), n => n.X > 0.62f ? Raw : new Vector4(0.15f, 0, 0.3f + 0.3f * MathF.Max(0, MathF.Sin(n.X * 17)), 0.75f));
            for (var k = 0; k < 2; k++)
            {
                var b = new Builder(); b.Plate(d, 0.52f - 0.05f * k, 0.36f, 0.22f, seed + 5 + k); var start = (uint)V.Count; var m = Matrix4x4.CreateRotationZ(0.10f + 0.16f * k) * Matrix4x4.CreateTranslation(-0.22f + 0.27f * k, -0.035f + 0.012f * k, 0);
                foreach (var v in b.V) V.Add(v with { Position = Vector3.Transform(v.Position, m), Normal = Vector3.TransformNormal(v.Normal, m) }); foreach (var i in b.I) I.Add(i + start);
            }
            if (d < 2) for (var k = 0; k < 3; k++) { var z = (k - 1) * 0.07f; Tube([new(0.26f, -0.04f, z), new(0.40f, -0.06f - 0.02f * k, z * 1.6f), new(0.52f, -0.12f, z * 1.2f + 0.05f)], [0.045f, 0.03f, 0.012f], [0.045f, 0.028f, 0.012f], [Raw, Raw, Raw], d == 0 ? 7 : 4, 0.2f, seed + k); }
        }

        // A man's limbs (Build 4, item 6). Colour r: his cloth (the piece's look is his coat); b darkens it (gloves, boots); a raw where it came off. Out along +X.
        private static readonly Vector4 Cloth = new(1, 0, 0, 0), Dark = new(1, 0.1f, 0.85f, 0), Face = new(0, 0, 0.25f, 0.35f);

        /// <summary>An arm torn off at the shoulder: upper sleeve, elbow, forearm, a gloved hand.</summary>
        public void ManArm(int d, int seed)
        {
            var sides = new[] { 8, 5, 3 }[d];
            Tube([new(-0.03f, 0, 0), new(0, 0, 0), new(0.14f, -0.005f, 0), new(0.28f, -0.01f, 0), new(0.30f, -0.012f, 0.005f), new(0.44f, -0.03f, 0.015f), new(0.54f, -0.04f, 0.02f)],
                [0.040f, 0.052f, 0.054f, 0.047f, 0.046f, 0.041f, 0.034f], [0.044f, 0.056f, 0.056f, 0.048f, 0.047f, 0.040f, 0.033f], [Raw, Raw, Cloth, Cloth, Cloth, Cloth, Cloth], sides, 0.06f, seed);
            Tube([new(0.53f, -0.04f, 0.02f), new(0.58f, -0.045f, 0.022f), new(0.64f, -0.05f, 0.025f)], [0.028f, 0.034f, 0.018f], [0.020f, 0.024f, 0.012f], [Dark, Dark, Dark], sides, 0.04f, seed + 1);
        }

        /// <summary>A leg torn off at the hip: thigh, knee, shin, and a boot turned forward.</summary>
        public void ManLeg(int d, int seed)
        {
            var sides = new[] { 8, 5, 3 }[d];
            Tube([new(-0.03f, 0, 0), new(0, 0, 0), new(0.20f, 0, 0), new(0.42f, -0.01f, 0), new(0.45f, -0.01f, 0), new(0.66f, -0.02f, 0), new(0.80f, -0.025f, 0)],
                [0.065f, 0.078f, 0.074f, 0.060f, 0.058f, 0.050f, 0.046f], [0.068f, 0.080f, 0.076f, 0.062f, 0.060f, 0.052f, 0.048f], [Raw, Raw, Cloth, Cloth, Cloth, Cloth, Dark], sides, 0.05f, seed);
            Tube([new(0.78f, -0.025f, -0.02f), new(0.86f, -0.03f, 0.03f), new(0.89f, -0.035f, 0.12f), new(0.90f, -0.035f, 0.17f)], [0.050f, 0.055f, 0.048f, 0.030f], [0.050f, 0.050f, 0.040f, 0.025f], [Dark, Dark, Dark, Dark], sides, 0.03f, seed + 1);
        }

        /// <summary>v0.1.2 (kills W3): the lower half of a man torn in two: the hips (the torn waist raw on top, the belt below it) and both legs, a little apart, boots forward.</summary>
        public void ManLower(int d, int seed)
        {
            var sides = new[] { 8, 5, 3 }[d];
            Blob(new[] { 12, 8, 5 }[d], new[] { 8, 5, 3 }[d], new Vector3(0, 0, 0), new Vector3(0.12f, 0.17f, 0.11f), n => 0.02f * Lumps(n, 3, seed), n => n.X < -0.4f ? Raw : n.X < -0.1f ? Dark : Cloth);
            foreach (var y in (ReadOnlySpan<float>)[-0.09f, 0.09f])
            {
                Tube([new(0.05f, y, 0), new(0.25f, y * 1.1f, 0), new(0.47f, y * 1.2f, 0), new(0.50f, y * 1.2f, 0), new(0.71f, y * 1.25f, 0), new(0.85f, y * 1.3f, 0)],
                    [0.075f, 0.072f, 0.060f, 0.058f, 0.050f, 0.046f], [0.078f, 0.074f, 0.062f, 0.060f, 0.052f, 0.048f], [Cloth, Cloth, Cloth, Cloth, Cloth, Dark], sides, 0.05f, seed);
                Tube([new(0.83f, y * 1.3f, -0.02f), new(0.91f, y * 1.3f, 0.03f), new(0.94f, y * 1.3f, 0.12f), new(0.95f, y * 1.3f, 0.17f)], [0.050f, 0.055f, 0.048f, 0.030f], [0.050f, 0.050f, 0.040f, 0.025f], [Dark, Dark, Dark, Dark], sides, 0.03f, seed + 1);
            }
        }

        /// <summary>A head torn off at the neck, under its helmet.</summary>
        public void ManHead(int d, int seed)
        {
            Blob(new[] { 14, 8, 5 }[d], new[] { 10, 6, 4 }[d], new Vector3(0, -0.01f, 0), new Vector3(0.085f, 0.11f, 0.08f), n => 0.03f * Lumps(n, 3, seed), _ => Face);
            Blob(new[] { 16, 9, 5 }[d], new[] { 8, 5, 3 }[d], new Vector3(-0.01f, 0.07f, 0), new Vector3(0.135f, 0.085f, 0.13f), n => -0.6f * MathF.Max(0, -n.Y - 0.1f), n => n.Y < 0.05f ? Cloth with { Y = 0.5f } : Cloth);
            if (d < 2) Tube([new(0, -0.08f, 0), new(0, -0.13f, 0), new(0, -0.17f, 0)], [0.045f, 0.050f, 0.040f], [0.045f, 0.050f, 0.040f], [Raw, Raw, Raw], d == 0 ? 7 : 4, 0.15f, seed);
        }

        /// <summary>A broken-off bit of shell.</summary>
        public void Shard(int d, float size, int seed)
        {
            var nu = new[] { 5, 3, 2 }[d]; float Edge(float a) => 0.7f + 0.45f * Hash((int)(a * 7), 3, seed);
            (Vector3, Vector4) At(float u, float v, float under) { var a = u * MathF.Tau; var r = v * size * Edge(u % 1f); var x = MathF.Cos(a) * r * 1.3f; var z = MathF.Sin(a) * r; return (new Vector3(x, -(x * x * 0.6f + z * z * 1.6f) / size * 0.5f - under, z), under > 0 ? new Vector4(0.2f, 0, 0.3f, 0.8f) : new Vector4(1, v > 0.8f ? 0.8f : 0, 0, 0)); }
            var n = nu * 2 + 2; Grid(n, 2, (u, v) => At(u, v, 0), flip: true); Grid(n, 1, (u, v) => At(u, v, 0.018f)); Grid(n, 1, (u, v) => { var (p, _) = At(u, 1, v * 0.018f); return (p, Rim); }, flip: true);
        }
    }
}
