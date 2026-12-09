using System.Numerics;
using Dirtside.Assets;
using Dirtside.Render;
using Dirtside.Scene;

namespace Dirtside.Tests;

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
        var terrain = LookTest.CreateTerrain();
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
        var terrain = LookTest.CreateTerrain();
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
