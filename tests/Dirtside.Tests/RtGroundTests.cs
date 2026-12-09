using System.Numerics;
using System.Text.RegularExpressions;
using Dirtside.Assets;
using Dirtside.Gfx;
using Dirtside.Places;
using Dirtside.Render;
using Dirtside.Render.Rt;
using Xunit;

namespace Dirtside.Tests;

/// <summary>Ray tracing showcase, T2 (docs/rt/PLAN.md): the still world as meshes rays can hit. No graphics card: the numbers of the traced ground,
/// the plain shapes, the meshes of models and places, how an instance is put down, and the text of the shaders that trace the sun.</summary>
public class RtGroundTests
{
    /// <summary>What a mesh must be to be built: whole points, whole triangles, every corner a point that is there.</summary>
    private static void Sound(float[] positions, uint[] indices)
    {
        Assert.True(positions.Length >= 9 && positions.Length % 3 == 0); Assert.True(indices.Length >= 3 && indices.Length % 3 == 0);
        Assert.All(indices, i => Assert.True(i < positions.Length / 3)); Assert.All(positions, v => Assert.True(float.IsFinite(v)));
    }

    private static float Hill(double x, double z) => (float)(3 * Math.Sin(x * 0.11) + 2 * Math.Cos(z * 0.07) + 0.01 * x);

    [Fact]
    public void A_square_is_filled_with_the_heights_of_the_map()
    {
        for (var level = 0; level < RtGroundMap.Levels; level++)
        {
            int side = RtGroundMap.Side[level]; float step = RtGroundMap.Step[level], size = RtGroundMap.Size[level]; double cx = -3 * size, cz = 7 * size;
            Assert.Equal(size, (side - 1) * step); // the last point of a square is the first of the next: no gap between neighbours
            var p = new float[side * side * 3]; RtGround.Fill(p, Hill, cx, cz, step, side);
            for (var j = 0; j < side; j++) for (var i = 0; i < side; i++)
            {
                var at = (j * side + i) * 3;
                Assert.Equal(i * step, p[at]); Assert.Equal(j * step, p[at + 2]); Assert.Equal(Hill(cx + i * step, cz + j * step), p[at + 1]);
            }
            // neighbours share their edge exactly
            var next = new float[side * side * 3]; RtGround.Fill(next, Hill, cx + size, cz, step, side);
            for (var j = 0; j < side; j++) Assert.Equal(p[(j * side + side - 1) * 3 + 1], next[j * side * 3 + 1]);

            var indices = RtGround.Indices(side);
            Assert.Equal((side - 1) * (side - 1) * 2, indices.Length / 3);
            Assert.All(indices, i => Assert.InRange(i, 0u, (uint)(side * side - 1)));
            // every triangle faces up and covers half a cell
            for (var t = 0; t < indices.Length; t += 3)
            {
                Vector2 P(uint k) => new(p[k * 3], p[k * 3 + 2]); var (a, b, c) = (P(indices[t]), P(indices[t + 1]), P(indices[t + 2]));
                var twice = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
                Assert.Equal(-step * step, twice, 3);
            }
        }
        Assert.Equal(2048, RtGround.Indices(RtGroundMap.Side[0]).Length / 3);
    }

    /// <summary>Counts how often each 16 m cell of the far ring's area is covered by the squares in the scene.</summary>
    private static int[] Cover(RtGroundMap map, out int placed, out int[] perLevel)
    {
        var seen = new RtGroundMap.Chunk[RtGroundMap.Slots(0) + RtGroundMap.Slots(1) + RtGroundMap.Slots(2)]; placed = map.Visible(seen); perLevel = new int[3];
        int x0 = int.MaxValue, z0 = int.MaxValue;
        for (var s = 0; s < RtGroundMap.Slots(2); s++) if (map.Square(new RtGroundMap.Chunk(2, s), out var x, out var z)) { x0 = Math.Min(x0, x * 8); z0 = Math.Min(z0, z * 8); }
        var n = RtGroundMap.Across[2] * 8; var cover = new int[n * n];
        for (var i = 0; i < placed; i++)
        {
            var c = seen[i]; Assert.True(map.Square(c, out var x, out var z)); var cells = (int)(RtGroundMap.Size[c.Level] / 16); perLevel[c.Level]++;
            for (var b = 0; b < cells; b++) for (var a = 0; a < cells; a++) cover[(z * cells + b - z0) * n + (x * cells + a - x0)]++;
        }
        return cover;
    }

    [Fact]
    public void The_rings_cover_the_ground_once_with_no_gap()
    {
        var work = new RtGroundMap.Chunk[2000];
        foreach (var (fx, fz) in new[] { (0.0, 0.0), (-0.01, 31.99), (1234.5, -987.6), (-5000.3, 4000.9), (127.9, 128.0) })
        {
            var map = new RtGroundMap(); Assert.True(map.Move(fx, fz)); Assert.False(map.Move(fx, fz));
            // nothing measured: nothing in the scene
            Assert.All(Cover(map, out var none, out _), c => Assert.Equal(0, c)); Assert.Equal(0, none);
            Assert.Equal(196 + 784 + 625, map.Work(work, 0, all: true)); Assert.Equal(0, map.Work(work, 1 << 30, all: true));
            var cover = Cover(map, out var placed, out var per);
            Assert.All(cover, c => Assert.Equal(1, c));
            Assert.Equal(196, per[0]); Assert.Equal(784 - 49, per[1]); Assert.Equal(625 - 49, per[2]); Assert.Equal(196 + 735 + 576, placed);
            // the reaches the shaders count on (rt.glsl rtGroundBias): the fine ring holds everything within 96 m of the point looked at, the middle one within 384 m
            foreach (var (level, reach) in new[] { (0, RtGroundMap.FineReach), (1, RtGroundMap.MiddleReach), (2, 1500f) })
            {
                double size = RtGroundMap.Size[level]; var first = RtGroundMap.First(level, fx); var last = first + RtGroundMap.Across[level];
                Assert.True(first * size <= fx - reach && last * size >= fx + reach, $"level {level} at {fx}: {first * size} to {last * size}");
            }
        }
    }

    [Fact]
    public void A_square_not_measured_yet_is_stood_in_for_by_the_coarser_one()
    {
        var map = new RtGroundMap(); map.Move(40, 40); var work = new RtGroundMap.Chunk[2000];
        // A frame's worth at a time: far ring first, so the ground is never open once it is in; never doubled on the way.
        var rounds = 0; var whole = false;
        for (; rounds < 1000; rounds++)
        {
            var n = map.Work(work, 6600, all: false); if (n == 0) break;
            var points = 0; for (var i = 0; i < n; i++) points += RtGroundMap.Points(work[i].Level); Assert.True(points <= 6600 || n == 1, $"{points} points in a frame");
            var cover = Cover(map, out _, out var per);
            Assert.All(cover, c => Assert.InRange(c, 0, 1));
            if (cover.All(c => c == 1)) whole = true; else Assert.False(whole, "the ground opened again");
            if (!whole) Assert.Equal(0, per[0] + per[1]);
        }
        Assert.True(whole); Assert.InRange(rounds, 50, 200); // (625 + 784) * 289 + 196 * 1089 points at 6,600 a frame
        Assert.All(Cover(map, out _, out var end), c => Assert.Equal(1, c)); Assert.Equal(196, end[0]);

        // The camera moves on by one 32 m square: two rows of fine squares are new, and the middle ring fills in for them until they are measured.
        Assert.True(map.Move(40 + 32, 40));
        var moved = Cover(map, out _, out var after); Assert.All(moved, c => Assert.Equal(1, c));
        Assert.Equal(196 - 28, after[0]); Assert.Equal(735 + 7, after[1]); // the 28 new ones wait: seven 32 m squares stand in for them
        Assert.Equal(28, map.Work(work, 0, all: true)); Assert.All(work[..28].ToArray(), c => Assert.Equal(0, c.Level));
        Assert.All(Cover(map, out _, out var settled), c => Assert.Equal(1, c)); Assert.Equal(196, settled[0]);
    }

    [Fact]
    public void A_change_marks_exactly_the_squares_it_touches()
    {
        var work = new RtGroundMap.Chunk[2000];
        (int Level, int X, int Z)[] Marked(double x0, double z0, double x1, double z1, out int count)
        {
            var map = new RtGroundMap(); map.Move(0, 0); map.Work(work, 0, all: true);
            count = map.Mark(x0, z0, x1, z1); var n = map.Work(work, 0, all: true); Assert.Equal(count, n);
            return work[..n].ToArray().Select(c => { map.Square(c, out var x, out var z); return (c.Level, x, z); }).OrderBy(c => c).ToArray();
        }
        // A shell hole in the middle of a fine square: that square and the 32 m square over it.
        Assert.Equal([(0, 0, 0), (1, 0, 0)], Marked(6, 6, 9, 9, out _));
        // One that reaches a square's edge: the neighbour has those points too.
        Assert.Equal([(0, 0, 0), (0, 1, 0), (1, 0, 0)], Marked(12, 6, 15.8, 9, out _));
        // On the corner of four fine squares and four middle ones.
        Assert.Equal([(0, -1, -1), (0, -1, 0), (0, 0, -1), (0, 0, 0), (1, -1, -1), (1, -1, 0), (1, 0, -1), (1, 0, 0)], Marked(-1, -1, 1, 1, out _));
        // Beyond the fine ring (it ends at 128 m here): only the middle ring's square.
        Assert.Equal([(1, 6, 6)], Marked(200, 200, 203, 203, out _));
        // Beyond the middle ring: nothing (the far ring is the untouched land).
        Assert.Empty(Marked(900, 900, 910, 910, out var none)); Assert.Equal(0, none);
        // A huge change costs no more than the rings hold.
        Assert.Equal(196 + 784, Marked(-1e7, -1e7, 1e7, 1e7, out _).Length);
        // A square marked twice is measured once; one that waits to be measured is not counted as changed.
        var again = new RtGroundMap(); again.Move(0, 0); Assert.Equal(0, again.Mark(6, 6, 9, 9)); again.Work(work, 0, all: true);
        Assert.Equal(2, again.Mark(6, 6, 9, 9)); Assert.Equal(0, again.Mark(6, 6, 9, 9)); Assert.Equal(2, again.Work(work, 0, all: true));
    }

    [Fact]
    public void Changed_ground_close_by_is_measured_before_new_squares_and_far_changes()
    {
        var map = new RtGroundMap(); var work = new RtGroundMap.Chunk[2000]; map.Move(0, 0); map.Work(work, 0, all: true);
        map.Mark(6, 6, 9, 9); map.Mark(200, 200, 203, 203); map.Move(32, 0);
        var n = map.Work(work, 0, all: true); Assert.Equal(1 + 28 + 2, n);
        Assert.Equal(new RtGroundMap.Chunk(0, 0).Level, work[0].Level); map.Square(work[0], out var x, out var z); Assert.Equal((0, 0), (x, z)); // the shell hole near by
        Assert.All(work[1..29].ToArray(), c => Assert.Equal(0, c.Level)); Assert.All(work[29..31].ToArray(), c => Assert.Equal(1, c.Level));
    }

    [Fact]
    public void The_finest_ground_is_where_the_camera_looks_but_stays_with_a_man_on_foot()
    {
        static float Flat(double x, double z) => 10;
        // A high camera looking down at 45 degrees from 200 m up: where its middle ray lands (to the marching step).
        var (x, z) = RtGround.Focus(new Vector3(0, 210, 0), Vector3.Normalize(new Vector3(1, -1, 0)), 1000, -500, Flat);
        Assert.InRange(x, 1000 + 195, 1000 + 235); Assert.Equal(-500, z, 3);
        // A man on foot looking at the horizon: 70 m ahead, not at a far hill.
        (x, z) = RtGround.Focus(new Vector3(5, 11.7f, 5), new Vector3(0, 0, 1), 0, 0, Flat);
        Assert.Equal(5, x, 3); Assert.Equal(75, z, 3);
        // A high camera looking at the sky: no further than three times its height.
        (x, z) = RtGround.Focus(new Vector3(0, 110, 0), new Vector3(1, 0, 0), 0, 0, Flat);
        Assert.Equal(300, x, 3);
    }

    [Fact]
    public void The_box_and_the_lump_are_the_shaders_own()
    {
        var (bp, bi) = RtShapes.BoxMesh(); Assert.Equal(RtShapes.BoxTriangles, bi.Length / 3); Assert.Equal(12, bi.Length / 3); Assert.Equal(8, bp.Length / 3);
        var (lp, li) = RtShapes.LumpMesh(); Assert.Equal(RtShapes.LumpTriangles, li.Length / 3); Assert.Equal(80, li.Length / 3); Assert.Equal(42, lp.Length / 3);
        Sound(bp, bi); Sound(lp, li);
        static float[] Numbers(string text) => Regex.Matches(text, @"-?\d+(\.\d+)?").Select(m => float.Parse(m.Value, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        static string Block(string glsl, string name) => Regex.Match(glsl, name + @"\[\d+\]\s*=\s*\w+\[\d*\]\((.*?)\);", RegexOptions.Singleline).Groups[1].Value;
        var box = File.ReadAllText(Path.Combine(ShaderLoader.Folder, "box_common.glsl")); var lump = File.ReadAllText(Path.Combine(ShaderLoader.Folder, "ore_lump_common.glsl"));
        Assert.Equal(Numbers(Block(box, "CORNERS").Replace("vec3", "")), bp);
        Assert.Equal(Numbers(Block(box, "FACES")), bi.Select(i => (float)i));
        Assert.Equal(Numbers(Block(lump, "LUMP_FACES")), li.Select(i => (float)i));
        // the box: x and z from -1 to 1, y from 0 to 1, as a Box's Half sizes it
        for (var a = 0; a < 3; a++) { var along = Enumerable.Range(0, 8).Select(k => bp[k * 3 + a]).ToArray(); Assert.Equal(a == 1 ? 0 : -1, along.Min()); Assert.Equal(1, along.Max()); }
        // the lump: its edges' middles lie between their corners as the shader's do, and it stands as high as the drawn one (y * 0.62 + 0.42 of the box's height)
        var edges = Regex.Matches(Block(lump, "LUMP_EDGE"), @"ivec2\((\d+), (\d+)\)").Select(m => (A: int.Parse(m.Groups[1].Value), B: int.Parse(m.Groups[2].Value))).ToArray();
        Assert.Equal(30, edges.Length);
        Vector3 Unit(int k) => new(lp[k * 3], (lp[k * 3 + 1] - 0.42f) / 0.62f, lp[k * 3 + 2]);
        for (var k = 0; k < 12; k++) Assert.Equal(0.92f, Unit(k).Length(), 3); // the middle of 0.62 .. 1.22
        for (var e = 0; e < 30; e++) Assert.True(Vector3.Distance(Unit(12 + e), (Unit(edges[e].A) + Unit(edges[e].B)) * 0.6f) < 1e-4f, $"edge {e}");
        var ys = Enumerable.Range(0, 42).Select(k => lp[k * 3 + 1]).ToArray(); Assert.InRange(ys.Min(), -0.2f, 0); Assert.InRange(ys.Max(), 0.9f, 1.05f); // the foot a little in the ground, the top at the box's height
        // every edge of the lump is shared by two faces: it is closed
        var sides = new Dictionary<(uint, uint), int>();
        for (var t = 0; t < li.Length; t += 3) for (var s = 0; s < 3; s++) { var (a, b) = (li[t + s], li[t + (s + 1) % 3]); var key = a < b ? (a, b) : (b, a); sides[key] = sides.GetValueOrDefault(key) + 1; }
        Assert.All(sides.Values, v => Assert.Equal(2, v));
    }

    [Fact]
    public void A_turned_instance_stands_where_the_shaders_draw_it()
    {
        // place_common.glsl: iPlace.xyz + yawMatrix(iPlace.w) * (local * iLight.z); box_common.glsl: iAt.xyz + turned(corner * iHalf)
        static Vector3 Turned(Vector3 v, float yaw) { var (s, c) = MathF.SinCos(yaw); return new Vector3(v.X * c + v.Z * s, v.Y, -v.X * s + v.Z * c); }
        foreach (var yaw in new[] { 0f, 0.6f, -2.2f, MathF.PI / 2 })
        {
            Vector3 at = new(31, 4, -17), size = new(2.5f, 6, 0.75f);
            var i = RtInstance.MakeYaw(0xABCDEF, at, yaw, size, RayScene.Static, 9);
            var same = RtInstance.Make(0xABCDEF, Matrix4x4.CreateScale(size) * Matrix4x4.CreateRotationY(yaw) * Matrix4x4.CreateTranslation(at), RayScene.Static, 9);
            foreach (var p in new[] { Vector3.Zero, Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, new Vector3(-1, 1, 1), new Vector3(0.3f, 0.5f, -0.9f) })
            {
                var want = at + Turned(p * size, yaw);
                Assert.True(Vector3.Distance(want, i.Place(p)) < 1e-4f, $"yaw {yaw}, {p}: {i.Place(p)}, not {want}");
                Assert.True(Vector3.Distance(want, same.Place(p)) < 1e-4f);
            }
            Assert.Equal(9, i.Custom); Assert.Equal(RayScene.Static, i.Mask); Assert.Equal(0xABCDEFul, i.Blas); Assert.Equal(1u << 24, i.OffsetAndFlags);
        }
    }

    [Fact]
    public void A_models_ray_mesh_is_its_far_level_without_the_twig_cards()
    {
        static MeshVertex V(float x, float y, float z) => new() { Position = new Vector3(x, y, z) };
        ModelPart Tri(int material, float y) => new(material, [V(0, y, 0), V(1, y, 0), V(0, y, 1)], [0, 1, 2]);
        var materials = new[] { new ModelMaterial("bark", new Vector4(0.4f, 0.2f, 0.1f, 1), 1, 0, false, 0.5f, false), new ModelMaterial("twig_card", Vector4.One, 1, 0, true, 0.5f, true) };
        var model = new Model { Path = "generated:tree", Materials = materials, Lods = [new ModelLod("LOD0", [Tri(0, 0), Tri(0, 1), Tri(1, 2)]), new ModelLod("LOD1", [Tri(1, 5), Tri(0, 7), Tri(0, 8)])] };
        var mesh = MeshPass.RayMesh(model); Assert.NotNull(mesh);
        Assert.Equal(2, mesh.Value.Indices.Length / 3); Assert.Equal(6, mesh.Value.Positions.Length / 3);
        Assert.Equal([0u, 1u, 2u, 3u, 4u, 5u], mesh.Value.Indices);
        Assert.Equal([7f, 7f, 7f, 8f, 8f, 8f], Enumerable.Range(0, 6).Select(k => mesh.Value.Positions[k * 3 + 1]));
        Assert.True(Vector3.Distance(new Vector3(0.2f, 0.1f, 0.05f), mesh.Value.Colour) < 1e-5f);
        Sound(mesh.Value.Positions, mesh.Value.Indices);
        // nothing but twig cards: nothing to hit
        Assert.Null(MeshPass.RayMesh(new Model { Path = "generated:bush", Materials = materials, Lods = [new ModelLod("LOD0", [Tri(1, 0)])] }));
    }

    [Fact]
    public void A_places_ray_mesh_is_its_still_part_on_its_foundations()
    {
        static PlaceVertex V(float y, byte part) => new() { Position = new Vector3(1, y, 2), Part = part };
        var level = new PlaceLevel([V(0, 0), V(3, 0), V(0.003f, 0), V(0, 1), V(0.5f, 0), V(2, 1)], [0, 1, 2, 2, 1, 4, 3, 5, 4], StillIndices: 6);
        var mesh = PlacePass.RayMesh(level, level.StillIndices, grown: false); Assert.NotNull(mesh);
        Assert.Equal([0u, 1u, 2u, 2u, 1u, 4u], mesh.Value.Indices);
        // what stands on the ground reaches 1.2 m into it (place_common.glsl founded); a moving part's points and what is above the ground stay
        Assert.Equal([-1.2f, 3f, 0.003f - 1.2f, 0f, 0.5f, 2f], Enumerable.Range(0, 6).Select(k => mesh.Value.Positions[k * 3 + 1]));
        Assert.All(Enumerable.Range(0, 6), k => { Assert.Equal(1, mesh.Value.Positions[k * 3]); Assert.Equal(2, mesh.Value.Positions[k * 3 + 2]); });
        // a grown bug work sits in the land as made
        Assert.Equal(0f, PlacePass.RayMesh(level, 6, grown: true)!.Value.Positions[1]);
        // a moving twin takes every triangle; a kind that is all moving parts has no still mesh
        Assert.Equal(9, PlacePass.RayMesh(level, level.Indices.Length, grown: false)!.Value.Indices.Length);
        Assert.Null(PlacePass.RayMesh(level, 0, grown: false));
        Assert.Contains("p.y < 0.004 && inWhat.y == 0u && iLight.w < 0.5) p.y -= 1.2", File.ReadAllText(Path.Combine(ShaderLoader.Folder, "place_common.glsl")));
    }

    [Fact]
    public void The_sun_is_traced_and_no_shader_reads_the_cascades_for_it()
    {
        string Read(string file) => V015RtTests.Variant(File.ReadAllText(Path.Combine(ShaderLoader.Folder, file)), rays: true); // v0.1.5: the ray-traced lines (a card without rays has v0.1.4's)
        string Code(string file) => string.Join('\n', Read(file).Split('\n').Select(l => l.Contains("//") ? l[..l.IndexOf("//", StringComparison.Ordinal)] : l));
        var lighting = Code("lighting.glsl");
        // the one way to the sun's shadow goes through the ray; the old cascade look-up is still there (other files set its numbers), but nothing calls it
        Assert.Matches(@"float sunShadow\(vec3 p, vec3 geometricNormal, float noise\)\s*\{\s*return rtSunShadow\(p, geometricNormal, [^;]*\) \* volumeSunTransmittance\(p\) \* cloudShade\(p\);", lighting);
        Assert.Contains("float cascadeShadow(int c, vec3 p, float noise)", lighting); Assert.Contains("float cascadeSunShadow(vec3 p, vec3 geometricNormal, float noise)", lighting);
        Assert.Contains("int shadowBlockers = 8, shadowTaps = 12;", lighting);
        foreach (var file in Directory.GetFiles(ShaderLoader.Folder).Select(Path.GetFileName))
        {
            var code = Code(file!);
            if (file != "lighting.glsl") { Assert.DoesNotContain("shadowMapCompare", code); Assert.DoesNotContain("shadowMapRaw", code); Assert.DoesNotContain("cascadeSunShadow(", code); Assert.DoesNotContain("cascadeShadow(", code); }
        }
        Assert.Single(Regex.Matches(lighting, @"cascadeSunShadow\("));                     // its own definition
        Assert.Equal(3, Regex.Matches(lighting, @"cascadeShadow\(").Count);                        // its definition and the two calls inside cascadeSunShadow
        Assert.Equal(2, Regex.Matches(lighting, @"shadowMapCompare").Count);                       // the binding and the one sample inside cascadeShadow

        var rt = Read("rt.glsl");
        Assert.Contains("float rtBias = 0.03;", rt); Assert.Contains("bool rtSkip = false;", rt);
        Assert.Matches(@"float rtSunShadow\(vec3 p, vec3 n, vec2 noise\)\s*\{\s*if \(rtSkip\) return 1\.0;", rt);
        Assert.Contains("frame.sunDirection.w", rt); Assert.Contains("rt.distances.x", rt); Assert.Contains("RT_STATIC | RT_CUTAWAY", rt);
        // the ground's stand-off is the map's reaches
        Assert.Contains(FormattableString.Invariant($"m < {RtGroundMap.FineReach:F1} ? 0.05 : m < {RtGroundMap.MiddleReach:F1} ? 0.3 : 1.2"), rt);

        Assert.Contains("rtSunPlain(p, RT_STATIC | RT_RIGID)", Code("fx.comp")); Assert.Contains("rtSunPlain(p, RT_STATIC | RT_RIGID)", Code("particle.comp"));
        Assert.Contains("rtSunPlain(p, RT_STATIC) * volumeSunTransmittance(p) * cloudShade(p)", Code("fog_inject.comp"));
        Assert.Contains("rtSkip = (flags & 32) != 0;", Code("crowd.frag"));
        Assert.Contains("rtSunPlain(p, RT_STATIC)", Code("place_smoke.vert")); Assert.Contains("float shadow = axisR.w;", Code("place_smoke.frag")); Assert.DoesNotContain("rtSun", Code("place_smoke.frag"));
        foreach (var file in new[] { "ground.frag", "ground_trench.frag", "ground_grass.frag", "ground_stones.frag", "ground_plants.frag" }) Assert.Contains("rtBias = rtGroundBias(worldPosition);", Code(file));
        Assert.Contains("rtBias = 0.1;", Code("terrain.frag"));
        // grass: never a ray at a blade's corner; one at the pixel, on the sun's share only
        Assert.DoesNotContain("rtSunShadow", Code("ground_grass.vert")); Assert.DoesNotContain("sunShadow(", Code("ground_grass.vert")); Assert.DoesNotContain("rtHit", Code("ground_grass.vert"));
        Assert.Contains("layout(location = 4) out vec3 sunOnly;", Code("ground_grass.vert")); Assert.Contains("layout(location = 4) in vec3 sunOnly;", Code("ground_grass.frag"));
        Assert.Contains("(sunOnly * sun + sunlit + skylit.rgb * ao) * skylit.w + air", Code("ground_grass.frag"));
        // the smoke shaders the build guards are as they were
        Assert.DoesNotContain("rtHit", Code("volume_light.comp")); Assert.DoesNotContain("rtSun", Code("volume.comp"));
    }

    [Fact]
    public void The_budget_reaches_the_shaders_with_the_point_looked_at()
    {
        var u = RtUniforms.From(new RayBudget(), 3, 77, new Vector2(12.5f, -40));
        Assert.Equal(new Vector4(3, 77, 12.5f, -40), u.Frame);
        Assert.Equal(0.03f, u.Biases.X); Assert.Equal(0.0015f, u.Biases.Y); Assert.Equal(600f, u.Distances.X); Assert.Equal(150f, u.Distances.W);
        Assert.Equal(1500f, new RayBudget().StillRange);
        Assert.True(new RayBudget().GroundPoints >= RtGroundMap.Points(0)); // a frame can always measure one of the finest squares whole
        Assert.True(RayScene.Capacity > 196 + 735 + 576 + 12000); // the ground and a full crowd fit the scene
    }
}
