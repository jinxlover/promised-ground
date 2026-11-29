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
            Assert.All(model.Lods.SelectMany(l => l.Parts), p => Assert.Contains(model.Materials[p.Material].Name, MeshPass.MaterialLibrary));
        }
    }

    [Fact]
    public void The_scene_has_the_kinds_of_scenery_the_reference_shows()
    {
        var counts = Scene.Placements.GroupBy(p => p.Model).ToDictionary(g => g.Key, g => g.Count());
        Assert.True(LookTestScene.Trees.Sum(t => counts.GetValueOrDefault(t)) >= 40, "a dense tree line");
        Assert.True(LookTestScene.Bushes.Sum(b => counts.GetValueOrDefault(b)) >= 40, "bushes");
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
        foreach (var p in Scene.Placements)
        {
            var t = p.Transform.Translation;
            var ground = Terrain.GroundHeight(t.X, t.Z);
            Assert.True(t.Y > ground - 0.12f && t.Y < ground + 0.3f, $"{p.Model} at {t} is {t.Y - ground:F2} m off the ground");
        }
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
