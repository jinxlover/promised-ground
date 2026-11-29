using System.Numerics;
using WinterLine.Assets;
using WinterLine.Render;
using WinterLine.Scene;

namespace WinterLine.Tests;

public class LookTestSceneTests
{
    private static readonly Terrain Terrain = Terrain.Generate(LookTest.Seed);
    private static readonly LookTestScene Scene = LookTestScene.Build(Terrain, LookTest.Seed);

    private static string ModelPath(string name) => Path.Combine(AssetFolder.Find(), "models", name + ".glb");

    [Fact]
    public void Same_seed_gives_the_same_scene()
    {
        var again = LookTestScene.Build(Terrain.Generate(LookTest.Seed), LookTest.Seed);
        Assert.Equal(Scene.Placements.Count, again.Placements.Count);
        for (var i = 0; i < Scene.Placements.Count; i++)
            Assert.Equal(Scene.Placements[i], again.Placements[i]);
    }

    [Fact]
    public void Every_placed_model_exists_and_loads()
    {
        foreach (var name in Scene.ModelNames.Concat(LookTestScene.Revetments).Append("duckboard").Distinct())
        {
            var model = GlbLoader.Load(ModelPath(name));
            Assert.All(model.Lods.SelectMany(l => l.Parts), p => Assert.Contains(MeshPass.LibraryName(model.Materials[p.Material].Name), MeshPass.MaterialLibrary));
        }
    }

    [Fact]
    public void The_scene_has_the_kinds_of_scenery_the_reference_shows()
    {
        var counts = Scene.Placements.GroupBy(p => p.Model).ToDictionary(g => g.Key, g => g.Count());
        Assert.True(LookTestScene.Trees.Sum(t => counts.GetValueOrDefault(t)) >= 40, "a dense tree line");
        Assert.True(LookTestScene.Bushes.Sum(b => counts.GetValueOrDefault(b)) >= 40, "bushes");
        Assert.Equal(3, LookTestScene.Bushes.Length);
        Assert.All(LookTestScene.Bushes, b => Assert.True(counts.GetValueOrDefault(b) >= 8, $"{b}: {counts.GetValueOrDefault(b)}"));
        Assert.True(counts.GetValueOrDefault("tank_trap") >= 8);
        Assert.True(counts.GetValueOrDefault("wire_coil") >= 10);
        Assert.True(counts.GetValueOrDefault("power_pole") >= 3);
        Assert.True(LookTestScene.Sandbags.Sum(s => counts.GetValueOrDefault(s)) >= 40);
        Assert.True(LookTestScene.SnowClumps.Sum(s => counts.GetValueOrDefault(s)) >= 30);
        Assert.True(LookTestScene.Debris.Sum(s => counts.GetValueOrDefault(s)) >= 15);
        Assert.Equal((counts["power_pole"] - 1) * LookTestScene.PowerPoleInsulators.Length, Scene.Wires.Count);
    }

    [Fact]
    public void Trees_stand_mostly_east_of_the_trench_and_never_in_it()
    {
        var trees = Scene.Placements.Where(p => LookTestScene.Trees.Contains(p.Model)).ToList();
        var east = 0;
        foreach (var tree in trees)
        {
            var p = tree.Transform.Translation;
            Assert.True(Terrain.DistanceToTrench(p.X, p.Z) >= 2.9f, $"tree at {p} is too close to the trench");
            var nearest = Terrain.TrenchCentreline.MinBy(c => Vector2.DistanceSquared(c, new Vector2(p.X, p.Z)));
            if (p.X > nearest.X)
                east++;
        }
        Assert.True(east >= trees.Count * 0.9, $"{east} of {trees.Count} trees east of the trench");
    }

    [Fact]
    public void Nothing_but_the_dressing_stands_inside_a_trench()
    {
        foreach (var p in Scene.Placements)
        {
            var t = p.Transform.Translation;
            Assert.True(Terrain.DistanceToTrench(t.X, t.Z) > Terrain.TrenchTopHalfWidth + 0.1f,
                $"{p.Model} at {t} stands in a trench");
        }
    }

    [Fact]
    public void Placements_sit_on_the_ground()
    {
        // The tank and the soldiers rest on their contact points instead (UnitsTests checks them more strictly).
        foreach (var p in Scene.Placements.Where(p => p.Model != "tank" && !p.Model.StartsWith("soldier_", StringComparison.Ordinal)))
        {
            var t = p.Transform.Translation;
            var ground = Terrain.GroundHeight(t.X, t.Z);
            Assert.True(t.Y > ground - 0.12f && t.Y < ground + 0.3f, $"{p.Model} at {t} is {t.Y - ground:F2} m off the ground");
        }
    }

    [Fact]
    public void Wire_coils_keep_unit_scale_and_meet_end_to_end()
    {
        var coils = Scene.Placements.Where(p => p.Model == "wire_coil").Select(p => p.Transform).ToList();
        Assert.True(coils.Count >= 12, $"{coils.Count} coils");
        foreach (var m in coils)
        {
            Assert.InRange(new Vector3(m.M11, m.M12, m.M13).Length(), 0.999f, 1.001f);
            Assert.InRange(new Vector3(m.M21, m.M22, m.M23).Length(), 0.999f, 1.001f);
            Assert.InRange(new Vector3(m.M31, m.M32, m.M33).Length(), 0.999f, 1.001f);
        }
        // Each coil's far end (model x = 3 m) is close to some other coil's start, except at gaps and the ends.
        var starts = coils.Select(m => new Vector2(m.M41, m.M43)).ToList();
        var joined = coils.Count(m =>
        {
            var end = Vector3.Transform(new Vector3(LookTestScene.WireCoilLength, 0f, 0f), m);
            return starts.Any(s => Vector2.Distance(s, new Vector2(end.X, end.Z)) < 0.05f);
        });
        Assert.True(joined >= coils.Count * 0.7, $"{joined} of {coils.Count} coils meet the next one");
    }

    [Fact]
    public void Chords_are_exactly_the_asked_length()
    {
        var line = Enumerable.Range(0, 200).Select(i => new Vector2(MathF.Sin(i * 0.05f) * 6f, i * 0.25f)).ToList();
        var chords = LookTestScene.Chords(line, 3f).ToList();
        Assert.True(chords.Count > 10);
        Assert.All(chords, c => Assert.InRange(Vector2.Distance(c.A, c.B), 2.999f, 3.001f));
        for (var i = 1; i < chords.Count; i++)
            Assert.Equal(chords[i - 1].B, chords[i].A);
    }

    [Fact]
    public void Wires_hang_from_the_pole_insulators_about_seven_and_a_half_metres_up()
    {
        foreach (var (a, b) in Scene.Wires)
        {
            Assert.InRange(a.Y - Terrain.Height(a.X, a.Z), 7.3f, 7.9f);
            Assert.InRange(Vector3.Distance(a, b), 20f, 35f);
        }
        var wires = LookTestScene.WireModel(Scene.Wires);
        Assert.Equal("metal", wires.Materials[0].Name);
        Assert.True(wires.Lods[0].TriangleCount > 0);
    }
}

public class TrenchDressingTests
{
    private static readonly Terrain Terrain = Terrain.Generate(LookTest.Seed);
    private static readonly Model Dressing = TrenchDressing.Build(Terrain,
        LookTestScene.Revetments.Select(n => GlbLoader.Load(Path.Combine(AssetFolder.Find(), "models", n + ".glb"))).ToList(),
        GlbLoader.Load(Path.Combine(AssetFolder.Find(), "models", "duckboard.glb")), LookTest.Seed);

    [Fact]
    public void Boards_line_the_trench_walls_between_floor_and_lip()
    {
        var vertices = Dressing.Lods[0].Parts.SelectMany(p => p.Vertices).ToList();
        Assert.True(vertices.Count > 10000, $"{vertices.Count} vertices");
        var outside = 0;
        foreach (var v in vertices)
        {
            var d = Terrain.DistanceToTrench(v.Position.X, v.Position.Z);
            var ground = Terrain.GroundHeight(v.Position.X, v.Position.Z);
            // Every vertex is inside a trench (walls, stakes, duckboards) and no higher than a stake above the lip.
            if (d > Terrain.TrenchTopHalfWidth + 0.02f || v.Position.Y > ground + 0.4f || v.Position.Y < ground - Terrain.TrenchDepth - 0.1f)
                outside++;
        }
        Assert.True(outside < vertices.Count / 500, $"{outside} of {vertices.Count} dressing vertices outside the trench");
    }

    [Fact]
    public void Boards_sit_just_in_front_of_the_wall_and_face_into_the_trench()
    {
        // Sample wall-board vertices (not floor duckboards): their distance from the trench centre must be inside
        // the wall plane at their height, within the boards' thickness plus the gap.
        var checkedCount = 0;
        foreach (var v in Dressing.Lods[0].Parts.SelectMany(p => p.Vertices).Where((_, i) => i % 37 == 0))
        {
            var d = Terrain.DistanceToTrench(v.Position.X, v.Position.Z);
            var floor = Terrain.GroundHeight(v.Position.X, v.Position.Z) - Terrain.TrenchDepth;
            var f = (v.Position.Y - floor) / Terrain.TrenchDepth;
            if (d < Terrain.TrenchFloorHalfWidth - 0.15f || f < 0.15f || f > 0.95f)
                continue; // floor boards, stakes' feet, the lip
            var wall = Terrain.TrenchFloorHalfWidth + (Terrain.TrenchTopHalfWidth - Terrain.TrenchFloorHalfWidth) * f;
            Assert.True(d <= wall + 0.02f, $"vertex at {v.Position} is {d - wall:F3} m behind the wall");
            checkedCount++;
        }
        Assert.True(checkedCount > 500);
    }
}

public class CameraFadeTests
{
    private static readonly Vector3 Min = new(-4f, -0.3f, -4f), Max = new(4f, 14f, 4f);

    [Fact]
    public void Inside_or_next_to_the_box_is_gone_and_far_away_is_solid()
    {
        var at = Matrix4x4.CreateTranslation(10f, 0f, 5f);
        Assert.Equal(0f, MeshPass.CameraFade(new Vector3(10f, 9f, 5f), at, Min, Max));
        Assert.Equal(0f, MeshPass.CameraFade(new Vector3(14.5f, 9f, 5f), at, Min, Max));
        Assert.Equal(1f, MeshPass.CameraFade(new Vector3(20f, 9f, 5f), at, Min, Max));
        var half = MeshPass.CameraFade(new Vector3(14f + (MeshPass.FadeNear + MeshPass.FadeFar) / 2f, 9f, 5f), at, Min, Max);
        Assert.InRange(half, 0.3f, 0.7f);
        // Scale and rotation are honoured: a tree scaled 1.15 reaches 1.15 times as far.
        var big = Matrix4x4.CreateScale(1.15f) * Matrix4x4.CreateRotationY(0.7f) * at;
        Assert.Equal(0f, MeshPass.CameraFade(new Vector3(10f, 15.5f, 5f), big, Min, Max));
    }

    [Fact]
    public void No_tree_or_bush_the_camera_is_in_or_whose_box_the_near_plane_touches_stays_solid()
    {
        var terrain = Terrain.Generate(LookTest.Seed);
        var scene = LookTestScene.Build(terrain, LookTest.Seed);
        var folder = Path.Combine(AssetFolder.Find(), "models");
        var bounds = LookTestScene.Trees.Concat(LookTestScene.Bushes).ToDictionary(n => n,
            n => { var m = GlbLoader.Load(Path.Combine(folder, n + ".glb")); return (m.BoundsMin, m.BoundsMax); });
        var plants = scene.Placements.Where(p => bounds.ContainsKey(p.Model)).ToList();
        var touched = 0;
        foreach (var focus in plants.Where((_, i) => i % 3 == 0).Select(p => p.Transform.Translation))
        foreach (var width in new[] { OrbitCamera.MinViewWidth, 20f })
        foreach (var pitch in new[] { OrbitCamera.MinPitch, 32f, 40f })
        foreach (var yaw in new[] { 0f, 90f, 200f })
        {
            var camera = new OrbitCamera { Focus = focus with { Y = terrain.Height(focus.X, focus.Z) }, YawDeg = yaw, PitchDeg = pitch, ViewWidthMetres = width, Ground = terrain.Height };
            var eye = camera.Position(16f / 9f);
            var corners = camera.NearPlaneCorners(16f / 9f);
            foreach (var p in plants)
            {
                var (min, max) = bounds[p.Model];
                Matrix4x4.Invert(p.Transform, out var inverse);
                var scale = new Vector3(p.Transform.M11, p.Transform.M12, p.Transform.M13).Length();
                float Distance(Vector3 q)
                {
                    var l = Vector3.Transform(q, inverse);
                    return Vector3.Max(Vector3.Max(min - l, l - max), Vector3.Zero).Length() * scale;
                }
                if (corners.Append(eye).Any(q => Distance(q) < 0.05f))
                {
                    touched++;
                    Assert.Equal(0f, MeshPass.CameraFade(eye, p.Transform, min, max));
                }
            }
        }
        // The case is real: at the closest zoom and lowest pitch the camera does end up inside crowns.
        Assert.True(touched > 0, "no view put the camera inside a plant's box");
    }
}

public class CameraFadePolicyTests
{
    [Fact]
    public void Map_wide_and_code_made_models_never_fade()
    {
        var terrain = Terrain.Generate(LookTest.Seed);
        var scene = LookTestScene.Build(terrain, LookTest.Seed);
        var wires = LookTestScene.WireModel(scene.Wires);
        // The reviewer's view: closest zoom, lowest pitch, just over the power line.
        var camera = new OrbitCamera { Focus = new Vector3(31f, terrain.Height(31f, 10f), 10f), PitchDeg = OrbitCamera.MinPitch, ViewWidthMetres = OrbitCamera.MinViewWidth, Ground = terrain.Height };
        var eye = camera.Position(16f / 9f);
        Assert.False(LookTestScene.FadesNearCamera("power_wires"));
        Assert.False(LookTestScene.FadesNearCamera("trench_dressing"));
        Assert.Equal(1f, MeshPass.InstanceFade(LookTestScene.FadesNearCamera("power_wires"), eye, Matrix4x4.Identity, wires.BoundsMin, wires.BoundsMax));
        // Even with the eye inside the box, a model that does not fade stays solid.
        var inside = (wires.BoundsMin + wires.BoundsMax) / 2f;
        Assert.Equal(1f, MeshPass.InstanceFade(false, inside, Matrix4x4.Identity, wires.BoundsMin, wires.BoundsMax));
        foreach (var name in new[] { "tank_trap", "wire_coil", "power_pole", "sandbag_a", "debris_crate", "snow_clump_a" })
            Assert.False(LookTestScene.FadesNearCamera(name), name);
    }

    [Fact]
    public void Trees_and_bushes_fade()
    {
        Assert.All(LookTestScene.Trees.Concat(LookTestScene.Bushes), n => Assert.True(LookTestScene.FadesNearCamera(n), n));
        Assert.Equal(0f, MeshPass.InstanceFade(true, new Vector3(0f, 5f, 0f), Matrix4x4.Identity, new Vector3(-3f, 0f, -3f), new Vector3(3f, 12f, 3f)));
    }
}
