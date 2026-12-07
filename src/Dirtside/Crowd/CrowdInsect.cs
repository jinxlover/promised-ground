using System.Numerics;
using Dirtside.Anim;
using Dirtside.Assets;

namespace Dirtside.Crowd;

/// <summary>
/// STAND-IN. An insect made in code for a bug kind whose files are missing or broken (said as BROKEN FILE at load). v0.1.2 bugart: every bug kind in
/// bodies.json has its own files now (the Flame bug too), and BugArtTests fails if one is drawn from here. Kept so a broken file never stops the game. Raw body, five overlapping back plates, four walking legs,
/// two working limbs, low head with six eyes, all joints and parts named as docs/BODIES.md asks, and a gait whose feet stay planted.
/// Vertex colour here: r shell, g pale worn rim, b cavity, a 1 (crowd.frag paints it; there are no textures).
/// </summary>
public static class CrowdInsect
{
    private sealed record Shape(float Front, float Rear, float Wide, float Tall, float Y, float Leg, float Spread, int Arm, int Tubes, float Waist, float Dome);
    private static readonly Shape Slim = new(0.42f, -1.15f, 0.25f, 0.18f, 0.70f, 0.042f, 0.80f, 0, 0, 0.55f, 1.25f);
    private static readonly Shape Broad = new(0.50f, -1.02f, 0.42f, 0.28f, 0.62f, 0.066f, 0.80f, 1, 0, 0.95f, 1.45f);
    private static readonly Shape Giant = new(0.52f, -1.25f, 0.50f, 0.34f, 0.60f, 0.10f, 0.86f, 2, 4, 1.0f, 1.5f);

    public static readonly string[] Joints =
    [
        "body", "abdomen", "head", "feeler_l", "feeler_r", "leg_l1_a", "leg_l1_b", "leg_l1_c", "leg_r1_a", "leg_r1_b", "leg_r1_c", "leg_l2_a", "leg_l2_b", "leg_l2_c",
        "leg_r2_a", "leg_r2_b", "leg_r2_c", "arm_l_a", "arm_l_b", "arm_l_c", "arm_r_a", "arm_r_b", "arm_r_c", "plate_1", "plate_2", "plate_3", "plate_4", "plate_5",
    ];
    private static readonly int[] Parents = [-1, 0, 0, 2, 2, 0, 5, 6, 0, 8, 9, 0, 11, 12, 0, 14, 15, 0, 17, 18, 0, 20, 21, 0, 0, 1, 1, 1];
    private const int Body = 0, Abdomen = 1, Head = 2, Feeler = 3, Leg = 5, Arm = 17, Plate = 23;
    /// <summary>Leg order as in the part list: left front, right front, left back, right back. Left is -Z.</summary>
    private static float Side(int leg) => (leg & 1) == 0 ? -1 : 1;

    private sealed class Plan
    {
        public required Shape S; public required float Scale; public Vector3[] At = new Vector3[Joints.Length];
        public Vector3 Waist => At[Abdomen];
    }

    private static Plan Design(float height, string name)
    {
        var s = name.Contains("bier") || name.Contains("verger") || height > 3.6f ? Giant : name.Contains("shov") || height > 1.7f ? Broad : Slim;
        var p = new Plan { S = s, Scale = height / 1.3f }; var at = p.At; var u = p.Scale;
        at[Body] = new(0, s.Y, 0); at[Abdomen] = new(-0.22f, s.Y + 0.02f, 0); at[Head] = new(s.Front - 0.04f, s.Y - 0.03f, 0);
        at[Feeler] = new(s.Front + 0.2f, s.Y + 0.02f, -0.06f); at[Feeler + 1] = at[Feeler] with { Z = 0.06f };
        for (var l = 0; l < 4; l++)
        {
            var z = Side(l); var front = l < 2; var hip = new Vector3(front ? 0.22f : -0.12f, s.Y - s.Tall * 0.35f, z * s.Wide * 0.72f); var foot = new Vector3(front ? 0.52f : -0.72f, 0.075f, z * s.Spread);
            at[Leg + l * 3] = hip; at[Leg + l * 3 + 1] = Vector3.Lerp(hip, foot, 0.42f) + new Vector3(0, s.Arm == 0 ? 0.50f : 0.36f, z * 0.05f); at[Leg + l * 3 + 2] = foot;
        }
        for (var a = 0; a < 2; a++)
        {
            var z = a == 0 ? -1 : 1; var root = new Vector3(s.Front - 0.10f, s.Y - s.Tall * 0.35f, z * s.Wide * 0.68f); at[Arm + a * 3] = root;
            at[Arm + a * 3 + 1] = root + (s.Arm == 0 ? new Vector3(0.26f, 0.20f, z * 0.20f) : new Vector3(0.20f, 0.05f, z * 0.22f)); at[Arm + a * 3 + 2] = root + (s.Arm == 0 ? new Vector3(0.50f, 0.16f, z * 0.17f) : new Vector3(0.36f, -0.06f, z * 0.20f));
        }
        for (var i = 0; i < 5; i++) at[Plate + i] = new(PlateFront(s, i), s.Y + s.Tall * 0.6f, 0);
        for (var i = 0; i < at.Length; i++) at[i] *= u;
        return p;
    }

    private static float PlateFront(Shape s, int i) { ReadOnlySpan<float> f = [0f, 0.27f, 0.45f, 0.62f, 0.78f]; return s.Front + 0.03f + (s.Rear - s.Front) * f[i]; }
    private static float PlateRear(Shape s, int i) { ReadOnlySpan<float> f = [0.36f, 0.53f, 0.69f, 0.85f, 1.04f]; return s.Front + 0.03f + (s.Rear - s.Front) * f[i]; }

    /// <summary>Half width and half height of the raw body at x.</summary>
    private static Vector2 Girth(Shape s, float x)
    {
        var t = Math.Clamp((x - s.Rear) / (s.Front - s.Rear), 0, 1); var r = MathF.Sqrt(Math.Max(0, 1 - MathF.Pow(Math.Abs(t * 2 - 1.08f), 2.6f)));
        r *= 0.55f + 0.45f * MathF.Pow(t, 0.6f); var w = (x + 0.2f) / 0.12f; r *= 1 - (1 - s.Waist) * MathF.Exp(-w * w);
        return new Vector2(s.Wide, s.Tall) * Math.Max(r, 0.05f);
    }

    // ---- The mesh ---------------------------------------------------------------------------------------------------------

    private sealed class Sculpt
    {
        public List<MeshVertex> V = []; public List<SkinVertex> S = []; public List<uint> I = [];
        public int Add(Vector3 p, Vector4 colour, int joint, int second = 0, float w = 0)
        {
            V.Add(new MeshVertex { Position = p, Color = colour, Uv = new(p.X, p.Z), Tangent = new(1, 0, 0, 1) }); S.Add(new SkinVertex { Joint0 = (ushort)joint, Joint1 = (ushort)second, Weights = new(1 - w, w, 0, 0) }); return V.Count - 1;
        }
        public void Quad(int a, int b, int c, int d) { Tri(a, b, c); Tri(a, c, d); }
        public void Tri(int a, int b, int c) { if (a == b || b == c || a == c) return; I.Add((uint)a); I.Add((uint)b); I.Add((uint)c); }
        /// <summary>Smooth normals for everything added since the marks, turned to face away from <paramref name="inside"/>.</summary>
        public void Finish(int v0, int i0, Func<Vector3, Vector3> inside)
        {
            var n = new Vector3[V.Count - v0]; var facing = 0f;
            for (var i = i0; i < I.Count; i += 3)
            {
                var (a, b, c) = (V[(int)I[i]].Position, V[(int)I[i + 1]].Position, V[(int)I[i + 2]].Position); var x = Vector3.Cross(b - a, c - a); var m = (a + b + c) / 3; facing += Vector3.Dot(x, m - inside(m));
                for (var k = 0; k < 3; k++) n[I[i + k] - v0] += x;
            }
            if (facing < 0) for (var i = i0; i < I.Count; i += 3) (I[i + 1], I[i + 2]) = (I[i + 2], I[i + 1]);
            for (var i = v0; i < V.Count; i++)
            {
                var v = V[i]; var d = n[i - v0] * (facing < 0 ? -1 : 1); v.Normal = d.LengthSquared() > 1e-14f ? Vector3.Normalize(d) : Vector3.UnitY;
                var t = Math.Abs(v.Normal.X) < 0.9f ? Vector3.UnitX : Vector3.UnitZ; v.Tangent = new Vector4(Vector3.Normalize(t - v.Normal * Vector3.Dot(t, v.Normal)), 1); V[i] = v;
            }
        }
        /// <summary>A closed tube through rings; radii x across (<paramref name="across"/>), y the other way.</summary>
        public void Tube(ReadOnlySpan<Vector3> c, ReadOnlySpan<Vector2> r, Vector3 across, int sides, Func<int, float, Vector4> colour, Func<int, (int, int, float)> joint)
        {
            int v0 = V.Count, i0 = I.Count; var centres = c.ToArray();
            for (var k = 0; k < c.Length; k++)
            {
                var dir = Vector3.Normalize(c[Math.Min(k + 1, c.Length - 1)] - c[Math.Max(k - 1, 0)]); var x = Vector3.Normalize(across - dir * Vector3.Dot(across, dir)); var y = Vector3.Cross(x, dir); var (j0, j1, w) = joint(k);
                for (var s = 0; s < sides; s++) { var a = s * MathF.Tau / sides + (sides < 5 ? 0.5f : 0); Add(c[k] + x * (MathF.Cos(a) * r[k].X) + y * (MathF.Sin(a) * r[k].Y), colour(k, a), j0, j1, w); }
            }
            for (var k = 0; k + 1 < c.Length; k++) for (var s = 0; s < sides; s++) { int a = v0 + k * sides + s, b = v0 + k * sides + (s + 1) % sides; Quad(a, b, b + sides, a + sides); }
            for (var s = 1; s + 1 < sides; s++) { Tri(v0, v0 + s + 1, v0 + s); var e = v0 + (c.Length - 1) * sides; Tri(e, e + s, e + s + 1); }
            Finish(v0, i0, p => { var best = centres[0]; foreach (var q in centres) if (Vector3.DistanceSquared(p, q) < Vector3.DistanceSquared(p, best)) best = q; return best; });
        }
    }

    private static Vector4 Flesh(float cavity) => new(0, 0, cavity, 1);
    private static Vector4 Shell(float shell, float rim, float cavity) => new(shell, rim, cavity, 1);

    private static ModelPart Build(Plan p, int lod)
    {
        var m = new Sculpt(); var s = p.S; var u = p.Scale; int bodySides = lod == 0 ? 18 : lod == 1 ? 8 : 5, rings = lod == 0 ? 26 : lod == 1 ? 9 : 5, limb = lod == 0 ? 9 : lod == 1 ? 5 : 3;
        // The raw body, always there under the plates.
        var c = new Vector3[rings]; var r = new Vector2[rings];
        for (var k = 0; k < rings; k++)
        {
            var x = s.Front + (s.Rear - s.Front) * k / (rings - 1); var fold = lod == 0 ? 1 + 0.05f * MathF.Sin(k * 2.6f) : 1; c[k] = new Vector3(x, s.Y - 0.02f + 0.04f * MathF.Sin(x * 3), 0) * u; r[k] = Girth(s, x) * fold * u;
        }
        m.Tube(c, r, Vector3.UnitZ, bodySides, (k, a) => Flesh(0.45f + 0.4f * (lod == 0 ? 0.5f + 0.5f * MathF.Sin(k * 2.6f) : 0.6f)), k => { var w = Math.Clamp((p.Waist.X - c[k].X) / (0.12f * u) + 0.5f, 0, 1); return (Body, Abdomen, w); });
        // Back plates, front to rear, each lapping over the next; the rear edge stands off, is pointed in the middle and worn pale.
        for (var i = 0; i < 5; i++)
        {
            int nu = lod == 0 ? 22 : lod == 1 ? 8 : 4, nv = lod == 0 ? 8 : lod == 1 ? 3 : 1, v0 = m.V.Count, i0 = m.I.Count; float xf = PlateFront(s, i), xr = PlateRear(s, i), arc = i == 0 ? 1.62f : 1.48f;
            var rows = lod == 2 ? nv + 1 : nv + 3;
            for (var row = 0; row < rows; row++)
            {
                var v = row <= nv ? row / (float)nv : row == nv + 1 ? 0.985f : 0.55f; var inner = row > nv ? 0.035f : 0f; var x = xf + (xr - xf) * v; var g = Girth(s, Math.Clamp(x, s.Rear + 0.1f, s.Front - 0.12f));
                var lift = (0.018f + 0.115f * v * v * v + (i == 0 ? 0.04f * MathF.Sin(v * 3) : 0)) * (s.Arm == 0 ? 1 : 1.25f);
                for (var k = 0; k <= nu; k++)
                {
                    var t = k / (float)nu * 2 - 1; var a = t * arc; var mid = 1 - Math.Abs(t); var back = v * v * (0.17f * MathF.Pow(mid, 1.6f) + 0.15f * MathF.Pow(Math.Abs(t), 7) - 0.03f) * (i == 4 ? 1.5f : 1);
                    var keel = 0.045f * MathF.Pow(mid, 6) + (lod < 2 ? 0.014f * MathF.Cos(t * 9.4f) * mid * v : 0); float ry = g.Y * s.Dome + lift + keel - inner, rz = g.X * 1.1f + lift - inner;
                    var q = new Vector3(x - back, s.Y + 0.02f + ry * MathF.Cos(a) - (Math.Abs(a) > 1.57f ? 0.02f : 0), rz * MathF.Sin(a));
                    var rim = Math.Max(Smooth(0.66f, 1, v), 0.7f * Smooth(0.86f, 1, Math.Abs(t))); m.Add(q * u, Shell(row > nv + 1 ? 0.6f : 1, row > nv + 1 ? 0 : rim, row > nv ? 0.35f : i == 0 ? 1 : 0.25f + 0.75f * Smooth(0.05f, 0.6f, v)), Plate + i);
                }
            }
            for (var row = 0; row + 1 < rows; row++) for (var k = 0; k < nu; k++) { var a = v0 + row * (nu + 1) + k; m.Quad(a, a + 1, a + nu + 2, a + nu + 1); }
            var axis = new Vector3(0, s.Y * u, 0); m.Finish(v0, i0, q => new Vector3(q.X + 0.05f * u, axis.Y, 0));
        }
        // Chimneys of the giants.
        for (var i = 0; i < s.Tubes; i++)
        {
            float z = (i & 1) == 0 ? -1 : 1, x = i < 2 ? 0.02f : -0.5f; var foot = new Vector3(x, s.Y + s.Tall * 1.1f, z * 0.22f) * u; var up = new Vector3(-0.07f, 0.34f, z * 0.07f) * u;
            m.Tube([foot, foot + up * 0.5f, foot + up, foot + up * 0.97f, foot + up * 0.5f], [new(0.085f * u), new(0.07f * u), new(0.085f * u), new(0.06f * u), new(0.05f * u)], Vector3.UnitX, lod == 0 ? 12 : lod == 1 ? 7 : 4,
                (k, _) => k < 3 ? Shell(0.5f, k == 2 ? 1 : 0.1f, 1) : Flesh(0.15f), _ => (Plate + (i < 2 ? 0 : 2), 0, 0));
        }
        // Legs: thick thigh rising to the knee, thin shank, hooked foot.
        for (var l = 0; l < 4; l++)
        {
            Vector3 hip = p.At[Leg + l * 3], knee = p.At[Leg + l * 3 + 1], ankle = p.At[Leg + l * 3 + 2]; var z = Side(l); var w = s.Leg * u; int a = Leg + l * 3, b = a + 1, f = a + 2; var across = Vector3.Normalize(Vector3.Cross(knee - hip, ankle - hip));
            if (lod == 2)
            {
                m.Tube([hip, knee], [new(w * 1.5f), new(w * 1.1f)], across, limb, (k, _) => Shell(0.7f, 0.2f * k, 0.8f), _ => (a, 0, 0)); m.Tube([knee, ankle + new Vector3(0, -0.07f * u, 0)], [new(w * 1.15f), new(w * 0.35f)], across, limb, (k, _) => Shell(0.7f, 0.3f, 1), _ => (b, 0, 0)); continue;
            }
            m.Tube([Vector3.Lerp(hip, knee, -0.12f), Vector3.Lerp(hip, knee, 0.12f), Vector3.Lerp(hip, knee, 0.4f), Vector3.Lerp(hip, knee, 0.85f), knee + (knee - hip) * 0.05f], [new(w * 1.5f), new(w * 1.35f), new(w * 1.8f, w * 1.5f), new(w * 0.95f), new(w * 1.1f)], across, limb,
                (k, _) => k < 2 ? Flesh(0.8f) : Shell(0.75f, k == 4 ? 0.35f : 0.05f, 1), _ => (a, 0, 0));
            m.Tube([knee, Vector3.Lerp(knee, ankle, 0.1f), Vector3.Lerp(knee, ankle, 0.35f), Vector3.Lerp(knee, ankle, 0.9f), ankle], [new(w * 0.75f), new(w * 1.0f), new(w * 1.3f, w * 1.0f), new(w * 0.65f), new(w * 0.7f)], across, limb, (k, _) => k == 0 ? Flesh(0.7f) : Shell(0.75f, k > 2 ? 0.25f : 0.05f, 1), _ => (b, 0, 0));
            var toe = new Vector3(Math.Sign(ankle.X) * 0.05f, -0.07f, z * 0.07f) * u; m.Tube([ankle, ankle + toe * 0.6f + new Vector3(0, 0.015f, 0) * u, ankle + toe], [new(w * 0.7f), new(w * 0.65f), new(w * 0.12f)], Vector3.UnitX, limb, (k, _) => Shell(0.7f, 0.5f, 1), _ => (f, 0, 0));
        }
        // Working limbs: scythe, shovel or hook.
        for (var i = 0; i < 2; i++)
        {
            Vector3 root = p.At[Arm + i * 3], elbow = p.At[Arm + i * 3 + 1], wrist = p.At[Arm + i * 3 + 2]; var z = i == 0 ? -1f : 1f; var w = s.Leg * u * 1.25f; int a = Arm + i * 3, b = a + 1, f = a + 2; var mid = lod == 2 ? 1 : 2;
            m.Tube([root, elbow], [new(w * 1.4f), new(w * 1.1f)], Vector3.UnitZ, limb, (k, _) => k == 0 ? Flesh(0.7f) : Shell(0.7f, 0.3f, 1), _ => (a, 0, 0)); m.Tube([elbow, wrist], [new(w * 1.2f), new(w * 1.05f)], Vector3.UnitZ, limb, (k, _) => Shell(0.75f, 0.2f, 1), _ => (b, 0, 0));
            if (s.Arm == 1) // a shovel: a broad curved plate
            {
                int nu = lod == 0 ? 8 : lod == 1 ? 4 : 2, nv = lod == 0 ? 8 : lod == 1 ? 4 : 2, v0 = m.V.Count, i0 = m.I.Count;
                for (var side = 0; side < 2; side++) for (var y = 0; y <= nv; y++) for (var x = 0; x <= nu; x++)
                {
                    float fy = y / (float)nv, fx = x / (float)nu * 2 - 1, half = 0.21f * (0.75f + 0.5f * MathF.Sin(fy * 2.6f)) * (fy > 0.95f ? 0.75f : 1); var q = wrist / u + new Vector3(0.02f + 0.30f * fy + fx * half * 0.5f, 0.20f - 0.62f * fy + fx * half * 0.55f, z * (0.05f + 0.10f * (1 - fx * fx) - 0.10f * fy + (side == 0 ? 0.015f : -0.015f)));
                    m.Add(q * u, Shell(1, Math.Max(Smooth(0.8f, 1, fy), Smooth(0.75f, 1, Math.Abs(fx))), 1), f);
                }
                var one = (nu + 1) * (nv + 1);
                for (var y = 0; y < nv; y++) for (var x = 0; x < nu; x++) { var q = v0 + y * (nu + 1) + x; m.Quad(q, q + 1, q + nu + 2, q + nu + 1); q += one; m.Quad(q, q + nu + 1, q + nu + 2, q + 1); }
                var plane = wrist + new Vector3(0.1f, 0, 0); m.Finish(v0, i0, q => new Vector3(q.X, q.Y, plane.Z + z * 0.04f * u));
                continue;
            }
            var n = lod == 0 ? 11 : lod == 1 ? 5 : 3; var bc = new Vector3[n]; var br = new Vector2[n]; var reach = s.Arm == 0 ? 1f : 0.7f;
            for (var k = 0; k < n; k++)
            {
                var t = k / (float)(n - 1); var saw = lod == 0 && k is > 1 and < 9 && (k & 1) == 0 ? 1.25f : 1; bc[k] = wrist + new Vector3(0.36f * MathF.Sin(t * 1.5f), 0.10f * MathF.Sin(t * 3.1f) - 0.62f * t * t, -z * 0.10f * t) * u * reach; br[k] = new Vector2(0.28f, saw) * (w * (1.5f - 1.4f * t) + 0.004f * u);
            }
            m.Tube(bc, br, Vector3.UnitZ, lod == 2 ? 3 : 4, (k, _) => Shell(0.85f, 0.25f + 0.75f * k / n, 1), _ => (f, 0, 0));
        }
        // Head: a low wedge, hooked jaws, six small dark eyes.
        var h = p.At[Head]; var big = (0.6f + s.Wide) * u; int hs = lod == 0 ? 12 : lod == 1 ? 7 : 4;
        Vector3 H(float x, float y, float z) => h + new Vector3(x, y, z) * big;
        m.Tube([H(-0.10f, 0, 0), H(0.04f, 0.05f, 0), H(0.20f, 0.03f, 0), H(0.36f, -0.07f, 0), H(0.44f, -0.15f, 0)], [new(0.14f * big, 0.12f * big), new(0.185f * big, 0.15f * big), new(0.165f * big, 0.12f * big), new(0.10f * big, 0.07f * big), new(0.04f * big, 0.03f * big)], Vector3.UnitZ, hs,
            (k, a) => k == 0 ? Flesh(0.6f) : Shell(0.9f, k == 4 ? 0.5f : 0.06f, 1), _ => (Head, 0, 0));
        if (lod < 2)
        {
            for (var i = 0; i < 2; i++)
            {
                var z = i == 0 ? -1f : 1f; m.Tube([H(0.33f, -0.12f, z * 0.07f), H(0.46f, -0.18f, z * 0.13f), H(0.55f, -0.27f, z * 0.07f), H(0.56f, -0.34f, z * 0.01f)], [new(0.035f * big), new(0.034f * big), new(0.024f * big), new(0.004f * big)], Vector3.UnitY, lod == 0 ? 6 : 4, (k, _) => Shell(0.8f, 0.2f + k * 0.25f, 1), _ => (Head, 0, 0));
                for (var e = 0; e < 3; e++) { var q = H(0.14f + e * 0.085f, 0.105f - e * 0.045f, z * (0.145f - e * 0.022f)); var t = 0.026f * big; m.Tube([q - new Vector3(t, 0, 0), q, q + new Vector3(t, 0, 0)], [new(t * 0.4f), new(t), new(t * 0.4f)], Vector3.UnitZ, lod == 0 ? 6 : 4, (_, _) => Shell(1, 0, 0.02f), _ => (Head, 0, 0)); }
                var at = p.At[Feeler + i]; m.Tube([at, at + new Vector3(0.22f, 0.17f, z * 0.10f) * u, at + new Vector3(0.50f, 0.14f, z * 0.26f) * u], [new(0.013f * u), new(0.010f * u), new(0.004f * u)], Vector3.UnitY, 3, (_, _) => Shell(0.7f, 0.1f, 1), _ => (Feeler + i, 0, 0));
            }
        }
        return new ModelPart(0, [.. m.V], [.. m.I], [.. m.S]);
    }

    private static float Smooth(float a, float b, float x) { var t = Math.Clamp((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }

    // ---- The movement -----------------------------------------------------------------------------------------------------

    private sealed class Stance
    {
        public Vector3 Shift; public Quaternion Turn = Quaternion.Identity, Belly = Quaternion.Identity, Head = Quaternion.Identity; public Quaternion[] Feelers = [Quaternion.Identity, Quaternion.Identity];
        /// <summary>Where each ankle is, in model space.</summary>
        public Vector3[] Feet = new Vector3[4]; public Quaternion[] Arms = [.. Enumerable.Repeat(Quaternion.Identity, 6)]; public float Plates; public bool FeetFollow;
    }

    private static Quaternion Pitch(float up) => Quaternion.CreateFromAxisAngle(Vector3.UnitZ, up);
    private static Quaternion Swing(float left) => Quaternion.CreateFromAxisAngle(Vector3.UnitY, left);
    private static Quaternion Roll(float a) => Quaternion.CreateFromAxisAngle(Vector3.UnitX, a);

    private static AnimClip Clip(Plan p, string name, float seconds, bool loops, float fps, Action<float, Stance> pose)
    {
        var frames = Math.Max(2, (int)MathF.Round(seconds * fps) + 1); var n = Joints.Length; var root = new Vector3[frames]; var local = new Quaternion[frames * n];
        for (var f = 0; f < frames; f++)
        {
            var s = new Stance(); for (var l = 0; l < 4; l++) s.Feet[l] = p.At[Leg + l * 3 + 2];
            pose(f / (float)(frames - 1), s); var q = local.AsSpan(f * n, n); q.Fill(Quaternion.Identity); var bodyAt = p.At[Body] + s.Shift; root[f] = bodyAt;
            q[Body] = s.Turn; q[Abdomen] = s.Belly; q[Head] = s.Head; q[Feeler] = s.Feelers[0]; q[Feeler + 1] = s.Feelers[1]; s.Arms.CopyTo(q[Arm..]);
            for (var i = 0; i < 5; i++) q[Plate + i] = Pitch(-s.Plates * (0.5f + 0.2f * i));
            for (var l = 0; l < 4; l++)
            {
                Vector3 h0 = p.At[Leg + l * 3], k0 = p.At[Leg + l * 3 + 1], a0 = p.At[Leg + l * 3 + 2]; var hip = bodyAt + Vector3.Transform(h0 - p.At[Body], s.Turn); var ankle = s.FeetFollow ? bodyAt + Vector3.Transform(s.Feet[l] - p.At[Body], s.Turn) : s.Feet[l];
                float up = Vector3.Distance(h0, k0), low = Vector3.Distance(k0, a0); var d = ankle - hip; var len = Math.Clamp(d.Length(), Math.Abs(up - low) * 1.02f, (up + low) * 0.995f); var dir = Vector3.Normalize(d);
                var pole = Vector3.Transform(Pole(h0, k0, a0), s.Turn); pole = Vector3.Normalize(pole - dir * Vector3.Dot(pole, dir)); var along = (up * up - low * low + len * len) / (2 * len); var off = MathF.Sqrt(Math.Max(0, up * up - along * along));
                var knee = hip + dir * along + pole * off; var foot = hip + dir * len; var thigh = Between(k0 - h0, Pole(h0, k0, a0), knee - hip, pole); var shank = Between(a0 - k0, Pole(h0, k0, a0), foot - knee, pole);
                q[Leg + l * 3] = Quaternion.Normalize(Quaternion.Conjugate(s.Turn) * thigh); q[Leg + l * 3 + 1] = Quaternion.Normalize(Quaternion.Conjugate(thigh) * shank); q[Leg + l * 3 + 2] = s.FeetFollow ? Quaternion.Identity : Quaternion.Normalize(Quaternion.Conjugate(shank));
            }
        }
        return new AnimClip(name, fps, loops, frames, Joints, root, local) { Parents = Parents };
    }

    private static Vector3 Pole(Vector3 hip, Vector3 knee, Vector3 ankle) { var d = Vector3.Normalize(ankle - hip); var k = knee - hip; return Vector3.Normalize(k - d * Vector3.Dot(k, d)); }
    private static Quaternion Between(Vector3 a, Vector3 aUp, Vector3 b, Vector3 bUp) => Quaternion.Normalize(Frame(b, bUp) * Quaternion.Conjugate(Frame(a, aUp)));
    private static Quaternion Frame(Vector3 d, Vector3 up)
    {
        var x = Vector3.Normalize(d); var z = Vector3.Normalize(Vector3.Cross(x, up)); var y = Vector3.Cross(z, x);
        return Quaternion.CreateFromRotationMatrix(new Matrix4x4(x.X, x.Y, x.Z, 0, y.X, y.Y, y.Z, 0, z.X, z.Y, z.Z, 0, 0, 0, 0, 1));
    }

    /// <summary>A walk in place at <paramref name="speed"/>: diagonal legs together, feet fixed to the passing ground while they carry.</summary>
    private static (AnimClip, float) Gait(Plan p, string name, float speed, float carry, float lift)
    {
        var u = p.Scale; var travel = 0.62f * u; var seconds = MathF.Max(0.2f, MathF.Round(travel / (speed * carry) * 60) / 60); speed = travel / (seconds * carry);
        return (Clip(p, name, seconds, true, 60, (t, s) =>
        {
            for (var l = 0; l < 4; l++)
            {
                var phase = t + (l is 0 or 3 ? 0 : 0.5f) + (l > 1 ? 0.06f : 0); phase -= MathF.Floor(phase); float x, y = 0;
                if (phase < carry) x = 0.5f - phase / carry; else { var w = (phase - carry) / (1 - carry); x = -0.5f + Smooth(0, 1, w); y = MathF.Sin(w * MathF.PI) * lift; }
                s.Feet[l] += new Vector3(x * travel, y * u, 0);
            }
            var a = t * MathF.Tau; s.Shift = new Vector3(0, (-0.02f + 0.022f * MathF.Cos(a * 2)) * u, 0.012f * MathF.Sin(a) * u); s.Turn = Roll(0.05f * MathF.Sin(a)) * Pitch(0.03f * MathF.Sin(a * 2)); s.Belly = Swing(0.08f * MathF.Sin(a + 0.6f)) * Pitch(0.05f * MathF.Sin(a * 2 + 1));
            s.Head = Swing(-0.05f * MathF.Sin(a)) * Pitch(0.06f * MathF.Sin(a * 2 + 2)); s.Plates = 0.02f * (1 + MathF.Sin(a * 2));
            for (var i = 0; i < 2; i++) { var b = a + i * MathF.PI; s.Feelers[i] = Pitch(0.25f * MathF.Sin(b * 2)) * Swing(0.2f * MathF.Sin(b)); s.Arms[i * 3] = Pitch(0.12f + 0.18f * MathF.Sin(b)); s.Arms[i * 3 + 1] = Pitch(0.12f * MathF.Sin(b + 0.8f)); s.Arms[i * 3 + 2] = Pitch(0.2f + 0.12f * MathF.Sin(b + 1.6f)); }
        }), speed);
    }

    /// <summary>The whole kind: three levels of detail, skeleton, clips and which clip each act uses.</summary>
    public static CrowdSource Make(string name, float height)
    {
        var p = Design(height, name); var u = p.Scale;
        var lods = new[] { 0, 1, 2 }.Select(l => new ModelLod($"LOD{l}", [Build(p, l)])).ToArray();
        var bind = p.At.Select(a => Matrix4x4.CreateTranslation(-a)).ToArray(); var all = lods[0].Parts[0].Vertices; var min = all.Aggregate(new Vector3(9e9f), (a, v) => Vector3.Min(a, v.Position)); var max = all.Aggregate(new Vector3(-9e9f), (a, v) => Vector3.Max(a, v.Position));
        var model = new Model
        {
            Path = $"generated:{name}", Materials = [new ModelMaterial("leather", Vector4.One, 1, 0, false, 0.5f, false)], Lods = lods, Skeleton = new Skeleton(Joints, Parents, bind), BoundsMin = min, BoundsMax = max, Radius = Math.Max(min.Length(), max.Length()),
        };
        var fast = 5f * MathF.Pow(u, -0.6f); var (run, runSpeed) = Gait(p, "run", fast, 0.5f, 0.16f); var (walk, walkSpeed) = Gait(p, "walk", u > 3 ? 1.4f : fast * 0.45f, 0.64f, 0.12f); var heavy = MathF.Sqrt(u);
        var idle = Clip(p, "idle", 2.4f * heavy, true, 30, (t, s) =>
        {
            var a = t * MathF.Tau; s.Shift = new Vector3(0, 0.012f * MathF.Sin(a) * u, 0); s.Plates = 0.025f * (1 + MathF.Sin(a)); s.Belly = Pitch(0.03f * MathF.Sin(a * 2)); s.Head = Swing(0.12f * MathF.Sin(a)) * Pitch(0.05f * MathF.Sin(a * 3));
            for (var i = 0; i < 2; i++) { s.Feelers[i] = Pitch(0.3f * MathF.Sin(a * (3 + i))) * Swing(0.3f * MathF.Sin(a * (2 + i))); s.Arms[i * 3] = Pitch(0.06f * MathF.Sin(a + i)); s.Arms[i * 3 + 2] = Pitch(0.1f * MathF.Sin(a * 2 + i)); }
        });
        var strike = Clip(p, "strike", 0.8f * heavy, true, 30, (t, s) =>
        {
            var raise = Smooth(0, 0.4f, t) * (1 - Smooth(0.45f, 0.58f, t)); var slam = Smooth(0.45f, 0.58f, t) * (1 - Smooth(0.7f, 1, t)); s.Shift = new Vector3(-0.12f * raise + 0.2f * slam, 0.06f * raise - 0.05f * slam, 0) * u; s.Turn = Pitch(0.28f * raise - 0.14f * slam); s.Head = Pitch(0.2f * raise - 0.3f * slam); s.Plates = 0.08f * raise;
            for (var i = 0; i < 2; i++) { var k = 1 - 0.25f * i; s.Arms[i * 3] = Pitch((0.9f * raise - 0.45f * slam) * k); s.Arms[i * 3 + 1] = Pitch((0.5f * raise - 0.2f * slam) * k); s.Arms[i * 3 + 2] = Pitch((0.7f * raise - 0.5f * slam) * k); s.Feelers[i] = Pitch(0.5f * raise); }
        });
        AnimClip Die(string called, float side, float roll) => Clip(p, called, 0.9f * heavy, false, 30, (t, s) =>
        {
            var fall = t * t * (1 + 0.3f * MathF.Sin(t * MathF.PI)); var turn = Smooth(0.15f, 0.85f, t); var curl = Smooth(0.2f, 1, t); s.FeetFollow = true; var rest = roll > 2 ? p.S.Tall * p.S.Dome + 0.02f : p.S.Wide * 0.95f + 0.03f;
            s.Shift = new Vector3(0, (rest * u - p.At[Body].Y) * Math.Min(1, fall) + 0.12f * u * MathF.Sin(turn * MathF.PI), side * 0.25f * u * turn); s.Turn = Roll(side * roll * turn) * Swing(side * 0.3f * turn); s.Belly = Pitch(-0.5f * curl); s.Head = Pitch(0.35f * curl) * Swing(side * 0.4f * curl); s.Plates = 0.12f * curl;
            for (var l = 0; l < 4; l++)
            {
                var z = Side(l); var hip = p.At[Leg + l * 3]; var curled = new Vector3(hip.X * 0.7f + (l < 2 ? 0.16f : -0.10f) * u, hip.Y - (0.40f + 0.05f * l) * u, z * (0.06f + 0.05f * (l % 3)) * u); s.Feet[l] = Vector3.Lerp(s.Feet[l], curled, curl * (l == 1 ? 0.8f : 1));
            }
            for (var i = 0; i < 2; i++) { s.Arms[i * 3] = Pitch(-0.5f * curl) * Swing((i == 0 ? -1 : 1) * -0.3f * curl); s.Arms[i * 3 + 1] = Pitch(-0.5f * curl); s.Arms[i * 3 + 2] = Pitch(-0.9f * curl); s.Feelers[i] = Pitch(-0.8f * curl); }
        });
        var clips = new[] { idle, walk, run, strike, Die("die", 1, 2.75f), Die("die_side", -1, 1.75f), Die("die_back", -1, 3.05f) };
        var acts = new Dictionary<string, CrowdAct>(StringComparer.OrdinalIgnoreCase) { ["Idle"] = new(0), ["Walk"] = new(1, walkSpeed), ["Run"] = new(2, runSpeed), ["Strike"] = new(3), ["Work"] = new(3), ["Dead"] = new(4, 0, true), ["Dead2"] = new(5, 0, true), ["Dead3"] = new(6, 0, true) };
        var parts = new List<(string, string[])> { ("leg_l1", Three("leg_l1")), ("leg_r1", Three("leg_r1")), ("leg_l2", Three("leg_l2")), ("leg_r2", Three("leg_r2")), ("arm_l", Three("arm_l")), ("arm_r", Three("arm_r")) };
        for (var i = 1; i < 6; i++) parts.Add(($"plate_{i}", [$"plate_{i}"]));
        parts.Add(("head", ["head", "feeler_l", "feeler_r"]));
        return new CrowdSource(model, clips, acts, parts, new() { ["load"] = "plate_2", ["mouth"] = "head" }, Looks, Vector3.Zero, true);
        static string[] Three(string n) => [n + "_a", n + "_b", n + "_c"];
    }

    /// <summary>Shell colours by what the bug is made of (BUG_INDUSTRY.md, "Bodies are made of things").</summary>
    public static readonly Dictionary<string, CrowdLook> Looks = new()
    {
        ["plain"] = new(new(0.150f, 0.098f, 0.058f), 0.62f, 0, new(0.50f, 0.42f, 0.30f)), ["iron"] = new(new(0.060f, 0.040f, 0.036f), 0.42f, 0.55f, new(0.46f, 0.42f, 0.38f)), ["copper"] = new(new(0.075f, 0.120f, 0.085f), 0.48f, 0.35f, new(0.58f, 0.36f, 0.20f)),
        ["coal"] = new(new(0.020f, 0.019f, 0.020f), 0.80f, 0, new(0.14f, 0.12f, 0.11f)), ["stone"] = new(new(0.220f, 0.205f, 0.175f), 0.90f, 0, new(0.55f, 0.52f, 0.45f)), ["crude"] = new(new(0.030f, 0.022f, 0.030f), 0.16f, 0, new(0.24f, 0.17f, 0.20f)), ["heavy"] = new(new(0.065f, 0.072f, 0.085f), 0.34f, 0.8f, new(0.55f, 0.57f, 0.60f)),
    };
}
