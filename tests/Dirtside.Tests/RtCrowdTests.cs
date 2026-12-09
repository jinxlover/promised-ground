using System.Numerics;
using Dirtside.Crowd;
using Dirtside.Gfx;
using Dirtside.Gore;
using Dirtside.Render.Rt;
using Dirtside.Scene;
using Dirtside.Sim;
using Xunit;

namespace Dirtside.Tests;

/// <summary>Ray tracing showcase, T3 (docs/rt/PLAN.md): the crowd and the broken-off pieces as meshes rays can hit. No graphics card: which posed mesh
/// stands for a frame, the skinning sum against the crowd's own and against crowd_common.glsl's numbers, who is skinned exactly, who is in reach,
/// who is left out when the scene is full, and how a body and a piece are put down.</summary>
public class RtCrowdTests
{
    private static CrowdKind Bug(string name = "bug_hurrier", float radius = 0.6f, float height = 1.3f) =>
        CrowdKind.Bake(new KindInfo(name, Side.Bugs, false, radius, height, StandIn.Shells, StandIn.BugParts), CrowdInsect.Make(name, height), _ => { });
    private static void Near(Vector3 a, Vector3 b, float by = 1e-4f) => Assert.True(Vector3.Distance(a, b) <= by, $"{a} is not {b}");
    private static string Shader(string file) => File.ReadAllText(Path.Combine(ShaderLoader.Folder, file));

    // ---- which posed mesh ---------------------------------------------------------------------------------------------------

    [Fact]
    public void A_frame_is_stood_for_by_the_nearest_kept_frame_of_its_own_clip()
    {
        CrowdKind.Baked[] clips = [new(0, 31, 30, true), new(31, 7, 30, false), new(38, 1, 30, false), new(39, 120, 30, true), new(159, 2, 30, false)];
        var table = RtCrowd.PoseFrames(clips, 20);
        Assert.True(table.Frames.Length <= 20); Assert.True(table.Every > 1); Assert.Equal(161, table.PoseOf.Length);
        foreach (var c in clips)
        {
            var kept = table.Frames.Where(f => f >= c.First && f < c.First + c.Frames).ToArray();
            Assert.Contains(c.First + c.Frames - 1, kept); Assert.Contains(c.First, kept); // the last frame (what the dead lie in) and the first are exact
            for (var f = c.First; f < c.First + c.Frames; f++)
            {
                var stands = table.Frames[table.PoseOf[f]];
                Assert.Contains(stands, kept); // never a frame of another clip
                Assert.Equal(kept.Min(k => Math.Abs(k - f)), Math.Abs(stands - f)); // and none of its own is nearer
            }
        }
        // room for every frame: every frame is its own
        var all = RtCrowd.PoseFrames(clips, 1000); Assert.Equal(1, all.Every); Assert.Equal(161, all.Frames.Length); for (var f = 0; f < 161; f++) Assert.Equal(f, all.Frames[all.PoseOf[f]]);
        // more clips than room: each clip's last frame alone
        var many = Enumerable.Range(0, 300).Select(i => new CrowdKind.Baked(i * 5, 5, 30, false)).ToArray(); var ends = RtCrowd.PoseFrames(many, 200);
        Assert.Equal(300, ends.Frames.Length); for (var f = 0; f < 1500; f++) Assert.Equal(f / 5 * 5 + 4, ends.Frames[ends.PoseOf[f]]);
    }

    [Fact]
    public void A_real_kind_keeps_no_more_posed_meshes_than_allowed()
    {
        var kind = Bug(); var table = RtCrowd.PoseFrames(kind.Clips, RtCrowd.PosesPerKind); var frames = kind.Rows.Length / (kind.Joints * 3);
        Assert.InRange(table.Frames.Length, kind.Clips.Length, RtCrowd.PosesPerKind); Assert.Equal(frames, table.PoseOf.Length);
        Assert.All(table.Frames, f => Assert.InRange(f, 0, frames - 1)); Assert.All(table.PoseOf, p => Assert.True(p < table.Frames.Length));
        var mesh = RtCrowd.PoseMesh(kind, table.Frames[^1]); var lod = kind.Lods[^1]; Assert.Equal(lod.Points.Length * 3, mesh.Length); Assert.All(mesh, v => Assert.True(float.IsFinite(v)));
        var solid = RtCrowd.SolidIndices(lod); Assert.True(solid.Length >= 3 && solid.Length % 3 == 0); Assert.All(solid, i => Assert.True(i < lod.Points.Length));
    }

    // ---- the skinning sum -----------------------------------------------------------------------------------------------------

    [Fact]
    public void SkinPoint_equals_the_crowds_own_Posed()
    {
        var kind = Bug(); var frames = kind.Rows.Length / (kind.Joints * 3); var lod = kind.Lods[^1]; var checkedPoints = 0;
        foreach (var f in new[] { 0, 1, frames / 3, frames - 2 })
            foreach (ref readonly var p in lod.Points.AsSpan())
            {
                var joint = (int)(p.Joints & 255); // wholly on its main joint: what Posed means
                Near(CrowdKind.Posed(kind.Rows, kind.Joints, f, joint, p.Position), RtCrowd.SkinPoint(kind.Rows, kind.Joints, new Vector3(f, 0, 0), false, p.Position, (uint)joint, 255));
                // between two frames: the crowd's own At
                Near(kind.At(f + 0.25f, joint, p.Position), RtCrowd.SkinPoint(kind.Rows, kind.Joints, new Vector3(f + 0.25f, 0, 0), true, p.Position, (uint)joint, 255)); checkedPoints++;
            }
        Assert.True(checkedPoints > 100);
        // the mesh kept for a frame is that sum with the vertex's own four joints
        var mesh = RtCrowd.PoseMesh(kind, 7);
        for (var v = 0; v < lod.Points.Length; v++) { var p = lod.Points[v]; Near(new Vector3(mesh[v * 3], mesh[v * 3 + 1], mesh[v * 3 + 2]), RtCrowd.SkinPoint(kind.Rows, kind.Joints, new Vector3(7, 0, 0), false, p.Position, p.Joints, p.Weights)); }
    }

    [Fact]
    public void A_whole_body_skinned_from_its_joints_once_is_the_same_sum()
    {
        var kind = Bug(); var lod = kind.Lods[0]; var palette = new Vector4[kind.Joints * 3]; var spread = 0;
        foreach (var (pose, between) in new[] { (new Vector3(12.4f, 3, 0), true), (new Vector3(12.4f, 3, 0.35f), true), (new Vector3(12.4f, 3, 0.35f), false), (new Vector3(12.4f, 3, 0.8f), false), (new Vector3(5, 0, 1), true) })
        {
            RtCrowd.Palette(kind.Rows, kind.Joints, pose, between, palette);
            foreach (ref readonly var p in lod.Points.AsSpan())
            {
                Near(RtCrowd.SkinPoint(kind.Rows, kind.Joints, pose, between, p.Position, p.Joints, p.Weights), RtCrowd.SkinWith(palette, p.Position, p.Joints, p.Weights), 2e-4f);
                if ((p.Weights >> 8 & 255) != 0) spread++;
            }
        }
        Assert.True(spread > 0, "no vertex of the test body hangs on two joints: the check proves nothing");
    }

    [Fact]
    public void SkinPoint_gives_crowdPoses_numbers_for_a_hand_made_two_joint_body()
    {
        // Joint j at frame f only moves a point: by (10 f + j, f, -j). Three frames, two joints.
        var rows = new Vector4[3 * 2 * 3];
        for (var f = 0; f < 3; f++) for (var j = 0; j < 2; j++) { var o = (f * 2 + j) * 3; rows[o] = new(1, 0, 0, 10 * f + j); rows[o + 1] = new(0, 1, 0, f); rows[o + 2] = new(0, 0, 1, -j); }
        var p = new Vector3(1, 2, 3); const uint joints = 0 | 1 << 8, weights = 191 | 64 << 8; const float second = 64 / 255f;
        // crowdPose, between frames: frame 0 weighs (1 - 0.25) * (1 - 0.4), frame 1 0.25 * 0.6, and the clip being left (frame int(2.0 + 0.5) = 2) 0.4.
        Near(new Vector3(1 + 0.15f * 10 + 0.4f * 20 + second, 2 + 0.15f + 0.4f * 2, 3 - second), RtCrowd.SkinPoint(rows, 2, new Vector3(0.25f, 2, 0.4f), true, p, joints, weights), 1e-5f);
        // the far level: the nearest frame of the clip it is in, or of the one it is leaving while more than half of that is left
        Near(new Vector3(1 + second, 2, 3 - second), RtCrowd.SkinPoint(rows, 2, new Vector3(0.25f, 2, 0.4f), false, p, joints, weights), 1e-5f);
        Near(new Vector3(1 + 10 + second, 2 + 1, 3 - second), RtCrowd.SkinPoint(rows, 2, new Vector3(0.75f, 2, 0.4f), false, p, joints, weights), 1e-5f);
        Near(new Vector3(1 + 20 + second, 2 + 2, 3 - second), RtCrowd.SkinPoint(rows, 2, new Vector3(0.25f, 2, 0.6f), false, p, joints, weights), 1e-5f);
        // a weight of nothing ends the list (weights are sorted): the second joint is not read
        Near(new Vector3(1, 2, 3), RtCrowd.SkinPoint(rows, 2, new Vector3(0, 0, 0), false, p, joints, 255), 1e-5f);
        // the shader this mirrors still says so
        var glsl = Shader("crowd_common.glsl");
        Assert.Contains("crowdAdd(m, int((pose.z > 0.5 ? pose.y : pose.x) + 0.5), 1.0);", glsl); Assert.Contains("crowdAdd(m, f, (1.0 - t) * now);", glsl);
        Assert.Contains("crowdAdd(m, f + 1, t * now);", glsl); Assert.Contains("crowdAdd(m, int(pose.y + 0.5), pose.z);", glsl); Assert.Contains("int base = pc.kind.x + frame * pc.kind.y * 3;", glsl);
    }

    // ---- how a body is put down ---------------------------------------------------------------------------------------------

    private static CrowdPass.Body Body(Vector3 at, float size, float sunk = 0, float low = 0) => new()
    {
        Place = new Vector4(at, size), Turn = Quaternion.Normalize(Quaternion.CreateFromYawPitchRoll(0.9f, 0.2f, -0.1f)),
        Glow = 17u | (uint)MathF.Round(sunk * 255) << 8 | (uint)MathF.Round((low + 1) * 1000) << 16,
    };

    [Fact]
    public void A_placed_mesh_stands_where_the_body_is_drawn()
    {
        var p = new Vector3(0.3f, 1.1f, -0.4f); var standing = Body(new Vector3(120, 14, -60), 1.3f);
        Near(RtCrowd.World(standing, p), RtInstance.Make(1, RtCrowd.BodyMatrix(standing), RayScene.Proxy, 5).Place(p), 2e-4f);
        Near(new Vector3(120, 14, -60) + Vector3.Transform(p * 1.3f, standing.Turn), RtCrowd.World(standing, p), 1e-4f);
        // the dead sink together: what stands above the ground under them comes down towards it
        var dead = Body(new Vector3(120, 14, -60), 1.3f, sunk: 0.6f, low: 0.25f); RtCrowd.Sink(dead.Glow, out var k, out var low); Assert.Equal(153 / 255f, k); Assert.Equal(0.25f, low, 3);
        var up = Vector3.Transform(p * 1.3f, dead.Turn); Assert.True(up.Y > low);
        Near(new Vector3(120 + up.X, 14 + low + (up.Y - low) * (1 - k), -60 + up.Z), RtCrowd.World(dead, p), 1e-4f);
        Near(RtCrowd.World(dead, p), RtInstance.Make(1, RtCrowd.BodyMatrix(dead), RayScene.Proxy, 5).Place(p), 2e-4f);
        var glsl = Shader("crowd_common.glsl"); Assert.Contains("q.y = low + (q.y - low) * (1.0 - k);", glsl); Assert.Contains("float k = float(z >> 8 & 255u) / 255.0, low = float(z >> 16) * 0.001 - 1.0;", glsl);
        Assert.Contains("crowdSunk(b, crowdTurn(b.turn, (vec4(inPosition, 1.0) * m) * b.place.w)) + b.place.xyz", glsl);
    }

    [Fact]
    public void A_rigid_kind_is_one_mesh_moved_by_its_one_joint()
    {
        var kind = CrowdKind.Bake(new KindInfo("crate", Side.Humans, false, 0.5f, 0.6f, [], []), CrowdKind.Prop("crate", new Vector3(0.5f, 0.3f, 0.4f), new CrowdLook(new Vector3(0.3f), 0.8f, 0, new Vector3(0.4f))), _ => { });
        Assert.Equal(1, kind.Joints); var mesh = RtCrowd.RigidMesh(kind); Assert.NotNull(mesh); var (positions, indices) = mesh.Value;
        Assert.True(indices.Length >= 36 && indices.Length % 3 == 0); Assert.All(indices, i => Assert.True(i < positions.Length / 3));
        // a one-joint body's pose is one matrix: the same sum as the skin's
        var rows = new Vector4[2 * 3]; rows[0] = new(1, 0, 0, 0); rows[1] = new(0, 1, 0, 0); rows[2] = new(0, 0, 1, 0); rows[3] = new(0, 0, 1, 2); rows[4] = new(0, 1, 0, 0.5f); rows[5] = new(-1, 0, 0, -3);
        var p = new Vector3(0.2f, 0.7f, -1.1f);
        foreach (var (pose, between) in new[] { (new Vector3(0.3f, 0, 0), true), (new Vector3(1, 0, 0), false), (new Vector3(0.3f, 1, 0.5f), true) })
            Near(RtCrowd.SkinPoint(rows, 1, pose, between, p, 0, 255), Vector3.Transform(p, RtCrowd.RigidPose(rows, pose, between)), 1e-5f);
        // stump caps (parts 16 and up) show only on a body that lost the limb: never in a mesh that is always there
        var lod = new CrowdLod([new() { Part = 255 }, new() { Part = 255 }, new() { Part = 2 }, new() { Part = 18 }, new() { Part = 18 }, new() { Part = 18 }], new CrowdSkin[6], [0, 1, 2, 3, 4, 5, 2, 1, 0], []);
        Assert.Equal([0u, 1u, 2u, 2u, 1u, 0u], RtCrowd.SolidIndices(lod));
    }

    // ---- who is skinned exactly ---------------------------------------------------------------------------------------------

    private static int[] Pick(float[] distance, int[] triangles, bool[] was, int budget, int pointRoom = int.MaxValue)
    {
        var picked = new int[RtCrowd.MaxHeroes]; var points = triangles.Select(t => t / 2).ToArray();
        var n = RtCrowd.PickHeroes(distance, triangles, points, was, budget, pointRoom, RtCrowd.HeroRange, new float[distance.Length], new int[distance.Length], picked);
        return picked[..n];
    }

    [Fact]
    public void Heroes_are_the_nearest_under_the_triangle_budget()
    {
        float[] distance = [9, 3, 30, 1, 44.9f, 45.1f, 5, 200, 7, 2]; var triangles = Enumerable.Repeat(5000, 10).ToArray(); var none = new bool[10];
        Assert.Equal([3, 9, 1, 6], Pick(distance, triangles, none, 22_000)); // four of 5,000 fit in 22,000, nearest first
        Assert.Equal([3, 9, 1, 6, 8, 0, 2, 4], Pick(distance, triangles, none, 1_000_000)); // the ones past the range never, whatever the budget
        Assert.Empty(Pick(distance, triangles, none, 4_999)); Assert.Empty(Pick(distance, triangles, none, 0));
        Assert.Equal([3, 9], Pick(distance, triangles, none, 1_000_000, pointRoom: 5_000)); // nor past the room for points
        // a big body that does not fit ends the list: a farther small one does not jump in front of it (it would flicker as the big one comes and goes)
        Assert.Equal([0], Pick([1, 2, 3], [10_000, 55_000, 2_000], new bool[3], 60_000));
        foreach (var budget in new[] { 7_000, 30_000, 60_000 }) Assert.True(Pick(distance, triangles, none, budget).Sum(i => triangles[i]) <= budget);
    }

    [Fact]
    public void The_choice_of_heroes_holds_still_at_the_edge()
    {
        // Two bodies about as far away, room for one. Their distances waver by a few percent every frame: the hero must not swap.
        int[] triangles = [40_000, 40_000]; var was = new bool[2]; var roll = new Random(5); var changes = 0; var hero = -1; var plain = 0; var plainWas = -1;
        for (var frame = 0; frame < 200; frame++)
        {
            float[] distance = [10f * (1 + 0.04f * (roll.NextSingle() - 0.5f)), 10.1f * (1 + 0.04f * (roll.NextSingle() - 0.5f))];
            var now = Pick(distance, triangles, was, 60_000); Assert.Single(now);
            if (hero >= 0 && now[0] != hero) changes++; hero = now[0]; was[0] = hero == 0; was[1] = hero == 1;
            var without = Pick(distance, triangles, new bool[2], 60_000)[0]; if (plainWas >= 0 && without != plainWas) plain++; plainWas = without;
        }
        Assert.Equal(0, changes); Assert.True(plain > 10, "without the hold the choice would not have wavered: the check proves nothing");
        // it does change hands when the other is clearly nearer
        Assert.Equal([1], Pick([10, 7.5f], triangles, [true, false], 60_000));
        // and a hero is let go a little past the range, not at it
        Assert.Equal([0], Pick([RtCrowd.HeroRange * 1.1f], [1000], [true], 60_000)); Assert.Empty(Pick([RtCrowd.HeroRange * 1.1f], [1000], [false], 60_000));
    }

    [Fact]
    public void A_burnt_body_may_still_be_skinned_exactly_and_one_long_dead_may_not()
    {
        // Body.Age: the low eight bits are the eighths of a second dead; above them the burns (weapon 8-10, cooling 11-16, charred 17) and the tracks' run (18 up).
        const uint burnt = 3u << 8 | 20u << 11, charred = 1u << 17, tracks = 0x2A5u << 18;
        Assert.True(RtCrowd.MayBeHero(0, 5, false));
        Assert.True(RtCrowd.MayBeHero(0 | burnt, 5, false)); // alive, hit by a laser: the nearest bodies of a laser battle
        Assert.True(RtCrowd.MayBeHero(8 | burnt | charred | tracks, 5, false)); // killed by a bolt a second ago
        Assert.True(RtCrowd.MayBeHero(RtCrowd.HeroDeadEighths - 1, 5, false));
        Assert.False(RtCrowd.MayBeHero(RtCrowd.HeroDeadEighths, 5, false)); // dead five seconds: it lies in its clip's last frame, which is kept exactly
        Assert.False(RtCrowd.MayBeHero(255 | burnt, 5, false));
        // and the range, with the hold for one that was a hero last frame
        Assert.True(RtCrowd.MayBeHero(burnt, RtCrowd.HeroRange - 0.1f, false)); Assert.False(RtCrowd.MayBeHero(burnt, RtCrowd.HeroRange + 0.1f, false));
        Assert.True(RtCrowd.MayBeHero(burnt, RtCrowd.HeroRange * 1.1f, true)); Assert.False(RtCrowd.MayBeHero(burnt, RtCrowd.HeroRange * 1.3f, true));
    }

    [Fact]
    public void Kinds_share_posed_meshes_only_when_their_clips_lie_the_same()
    {
        CrowdKind.Baked[] a = [new(0, 31, 30, true), new(31, 9, 30, false)], same = [new(0, 31, 24, false), new(31, 9, 30, false)], other = [new(0, 9, 30, true), new(9, 31, 30, false)];
        Assert.Equal(RtCrowd.ClipsKey(a), RtCrowd.ClipsKey(same)); // speed and looping do not change which frame is which
        Assert.NotEqual(RtCrowd.ClipsKey(a), RtCrowd.ClipsKey(other)); // as many frames, cut elsewhere: the frame-to-mesh table would be wrong for one
        Assert.NotEqual(RtCrowd.ClipsKey([new(0, 12, 30, true), new(12, 3, 30, true)]), RtCrowd.ClipsKey([new(0, 1, 30, true), new(1, 23, 30, true)])); // "0:12,12:3," is not "0:1,1:23,"
        Assert.NotEqual(RtCrowd.PoseFrames(a, 10).PoseOf, RtCrowd.PoseFrames(other, 10).PoseOf); // and it really is
    }

    [Fact]
    public void The_heroes_one_colour_is_their_kinds_mixed_by_triangles()
    {
        Vector4 man = new(0.2f, 0.4f, 0.1f, 0), bug = new(0.8f, 0.1f, 0.3f, 0);
        Near3(RtCrowd.MixTone(man * 3000 + bug * 1000, 4000, man), new Vector4(0.35f, 0.325f, 0.15f, 0));
        Near3(RtCrowd.MixTone(man * 3000, 3000, bug), man);
        Assert.Equal(bug, RtCrowd.MixTone(default, 0, bug)); // nothing to mix
        static void Near3(Vector4 x, Vector4 y) => Assert.True(Vector4.Distance(x, y) < 1e-5f, $"{x} is not {y}");
    }

    // ---- who is in the scene --------------------------------------------------------------------------------------------------

    [Fact]
    public void A_body_behind_the_camera_still_casts_and_a_far_one_does_not()
    {
        var eye = new Vector3(10, 30, 10); var budget = new RayBudget(); var forward = Vector3.UnitX;
        Assert.True(RtCrowd.InReach(eye - forward * 20, 0.8f, eye, seen: false, budget.CrowdRange, budget.SunStillBeyond)); // 20 m behind, off screen
        Assert.True(RtCrowd.InReach(eye + forward * (budget.CrowdRange + 0.5f), 0.8f, eye, false, budget.CrowdRange, budget.SunStillBeyond)); // its own size counts
        Assert.False(RtCrowd.InReach(eye - forward * (budget.CrowdRange + 1), 0.8f, eye, false, budget.CrowdRange, budget.SunStillBeyond));
        // seen: as far as the sun's rays still ask for moving things
        Assert.True(budget.SunStillBeyond > budget.CrowdRange);
        Assert.True(RtCrowd.InReach(eye + forward * (budget.SunStillBeyond - 1), 0.8f, eye, true, budget.CrowdRange, budget.SunStillBeyond));
        Assert.False(RtCrowd.InReach(eye + forward * (budget.SunStillBeyond + 1), 0.8f, eye, true, budget.CrowdRange, budget.SunStillBeyond));
        Assert.Contains("uint mask = rtNearFocus(p) ? (RT_ALL | RT_CUTAWAY) : (RT_STATIC | RT_CUTAWAY);", Shader("rt.glsl"));
    }

    // rt-prove (first card run, 8 December 2026): the reach was measured from the eye, and the orbit camera stands far back, so the live
    // battle's 150 m view put none of its 4,316 seen bodies into the scene. It is measured across the ground from where the camera looks.
    [Fact]
    public void A_wide_view_still_puts_the_crowd_in_the_scene()
    {
        var budget = new RayBudget(); var camera = new OrbitCamera { ViewWidthMetres = 150f, PitchDeg = 42f };
        var eyeFar = camera.Distance(16f / 9f); Assert.True(eyeFar > budget.SunStillBeyond + 50f, $"eye {eyeFar} m back"); // why the eye was the wrong place to measure from
        var focus = new Vector2(30f, -20f); var body = new Vector3(focus.X + 60f, 4f, focus.Y - 40f); // 72 m from the focus, seen
        Assert.True(RtCrowd.InReach(body, 0.8f, new Vector3(focus.X, body.Y, focus.Y), true, budget.CrowdRange, budget.SunStillBeyond)); // as CrowdPass asks
        Assert.False(RtCrowd.InReach(body, 0.8f, new Vector3(focus.X, 4f + eyeFar * 0.67f, focus.Y + eyeFar * 0.74f), true, budget.CrowdRange, budget.SunStillBeyond)); // from the eye: out
        var rt = Shader("rt.glsl");
        Assert.Contains("bool rtNearFocus(vec3 p) { return length(p.xz - rt.frame.zw) < rt.distances.w; }", rt);
        Assert.DoesNotContain("far < rt.distances.w", rt);
        Assert.Contains("uint mask = rtNearFocus(hit) ?", Shader("rt_ambient.comp"));
    }

    [Fact]
    public void A_full_scene_drops_the_farthest_bodies_and_never_overflows()
    {
        var roll = new Random(11); var n = 5000; var list = Enumerable.Range(100, n).ToArray(); var d2 = list.Select(_ => roll.NextSingle() * 1e4f).ToArray(); var all = d2.ToArray();
        var kept = RtCrowd.DropFarthest(list, d2, new float[n], 1800); Assert.Equal(1800, kept);
        var keptBodies = list[..kept]; var farthestKept = keptBodies.Max(b => all[b - 100]); var dropped = Enumerable.Range(100, n).Except(keptBodies).ToArray(); Assert.Equal(n - 1800, dropped.Length);
        Assert.True(dropped.Min(b => all[b - 100]) >= farthestKept); // every body left out is farther than every body kept
        Assert.Equal(keptBodies.OrderBy(b => b), keptBodies); for (var j = 0; j < kept; j++) Assert.Equal(all[keptBodies[j] - 100], d2[j]); // in their order, distances with them
        // all the same distance: exactly as many as fit
        var same = Enumerable.Range(0, 50).ToArray(); Assert.Equal(10, RtCrowd.DropFarthest(same, Enumerable.Repeat(4f, 50).ToArray(), new float[50], 10));
        Assert.Equal(50, RtCrowd.DropFarthest(same, new float[50], new float[50], 80)); Assert.Equal(0, RtCrowd.DropFarthest(same, new float[50], new float[50], 0));
        // the room left: never past the scene's capacity, whatever is in it already, and a place is kept for the heroes' mesh
        foreach (var inScene in new[] { 0, 1507, 9000, RayScene.Capacity - 1, RayScene.Capacity, RayScene.Capacity + 50 })
            foreach (var heroes in new[] { false, true })
            {
                var room = RtCrowd.RoomFor(inScene, heroes); Assert.InRange(room, 0, RtCrowd.MaxBodies);
                if (inScene <= RayScene.Capacity - (heroes ? 1 : 0)) Assert.True(inScene + room + (heroes ? 1 : 0) <= RayScene.Capacity); else Assert.Equal(0, room);
            }
        Assert.Equal(RtCrowd.MaxBodies, RtCrowd.RoomFor(1507, true)); Assert.Equal(99, RtCrowd.RoomFor(RayScene.Capacity - 100, true));
        Assert.True(RtCrowd.MaxBodies + RtGore.Most + 1507 < RayScene.Capacity); // the land's squares and the pieces still fit beside a full crowd
    }

    // ---- broken-off pieces ----------------------------------------------------------------------------------------------------

    [Fact]
    public void Every_piece_shape_has_a_sound_ray_mesh_and_lies_where_it_is_drawn()
    {
        var shapes = new PieceShapes(); Assert.True(shapes.All.Count >= 13);
        for (var s = 0; s < shapes.All.Count; s++)
        {
            var mesh = RtGore.Mesh(shapes, s); Assert.NotNull(mesh); var (positions, indices) = mesh.Value; var level = shapes.All[s].Levels[1];
            Assert.Equal(level.IndexCount, indices.Length); Assert.True(positions.Length >= 9 && positions.Length % 3 == 0); Assert.All(indices, i => Assert.True(i < positions.Length / 3));
            Assert.Equal(shapes.Vertices[level.VertexOffset + (int)indices[0]].Position, new Vector3(positions[indices[0] * 3], positions[indices[0] * 3 + 1], positions[indices[0] * 3 + 2]));
        }
        // gore_piece.vert: world = place + turn(point * size); then what lies there sinks towards the ground under it
        var turn = Quaternion.Normalize(new Quaternion(0.3f, -0.5f, 0.1f, 0.8f)); var at = new Vector3(40, 12.2f, -8); var p = new Vector3(0.2f, 0.35f, -0.1f); const float size = 1.4f, ground = 12f;
        var flying = at + Vector3.Transform(p * size, turn);
        Near(flying, RtInstance.Make(1, RtGore.PieceMatrix(at, turn, size, 0, ground), RayScene.Rigid, 0).Place(p), 1e-4f);
        var sunk = RtGore.Sunk(30, 0.5f); Assert.Equal(0.42f + 0.15f, sunk, 5); Assert.Equal(0, RtGore.Sunk(2.5f, 1)); Assert.Equal(0.5f * 0.72f, RtGore.Sunk((2.5f + 11) / 2, 1), 5);
        Assert.True(flying.Y > ground);
        Near(flying with { Y = ground + (flying.Y - ground) * (1 - sunk) - 0.015f * sunk }, RtInstance.Make(1, RtGore.PieceMatrix(at, turn, size, sunk, ground), RayScene.Rigid, 0).Place(p), 1e-4f);
        var glsl = Shader("gore_piece.vert");
        Assert.Contains("world = toWorld(p.posScale.xyz) + turn(p.quat, inPosition * p.posScale.w);", glsl); Assert.Contains("float sunk = smoothstep(2.5, 11.0, GORE_TIME - p.birth) * (0.42 + 0.30 * p.chance);", glsl);
        Assert.Contains("world.y = g + (world.y - g) * (1.0 - sunk) - 0.015 * sunk;", glsl);
    }

    // ---- the shaders ----------------------------------------------------------------------------------------------------------

    [Fact]
    public void The_shaders_start_their_rays_clear_of_the_ray_meshes()
    {
        Assert.Contains("if (pc.kind.y > 1) rtBias = 0.07;", Shader("crowd.frag")); // skinned bodies: a nearby pose at the far level
        Assert.Contains("rtBias = 0.04;", Shader("gore_piece_body.glsl"));
        Assert.Contains("sunShadow(p, vec3(0, 1, 0), 0.5)", Shader("gore_mist.vert")); // one ray a puff, as before
        // left out on purpose: none of these adds itself to the scene
        Assert.True(new RayBudget().HeroTriangles <= RtCrowd.MaxHeroTriangles);
    }
}
