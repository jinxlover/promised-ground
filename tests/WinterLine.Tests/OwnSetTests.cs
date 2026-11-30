using System.Numerics;
using WinterLine.Assets;
using WinterLine.Render;
using WinterLine.Scene;

namespace WinterLine.Tests;

/// <summary>Own texture sets (own.&lt;set&gt;) and the --inspect tool's pure parts (1944 task 1b). GPU results are
/// checked by the inspect captures in the task report.</summary>
public class OwnSetTests
{
    private static string Own(string name) => Path.Combine(AppContext.BaseDirectory, "fixtures", "own", "models", name + ".glb");

    [Fact]
    public void Own_material_takes_its_maps_as_they_are_with_the_snow_layer()
    {
        var model = GlbLoader.Load(Own("own_checker"));
        var material = Assert.Single(model.Materials);
        Assert.Equal("own.checker", material.Name);
        // Blender writes no factors for own materials, so the loader's defaults apply; the game must not use them.
        var (library, push, doubleSided) = MeshPass.MaterialFor(model, 0);
        Assert.Equal(-1, library);
        Assert.False(doubleSided);
        Assert.Equal(new Vector4(1f, 1f, 1f, 1f), push.Tint);
        Assert.Equal(0f, push.Material.X);         // not alpha tested
        Assert.Equal(1f, push.Material.Y);         // snow layer only
        Assert.Equal(1f, push.Material.Z);         // roughness from arm.g as is
        Assert.Equal(1f, push.Material.W);         // metal from arm.b as is (the loader reads metallic 0 without a factor)
    }

    [Fact]
    public void Own_set_folder_is_next_to_the_models_folder_or_in_the_game_assets()
    {
        var model = GlbLoader.Load(Own("own_checker"));
        var folder = MeshPass.OwnSetFolder(model, "checker");
        Assert.Equal(Path.Combine(AppContext.BaseDirectory, "fixtures", "own", "textures", "models", "own_checker", "checker"), folder);
        Assert.True(File.Exists(Path.Combine(folder, "Diffuse.png")));
        // A shipped model's set lives in assets/textures/models/<model>/<set>.
        var shipped = Inspect.WithPath(model, Path.Combine(AssetFolder.Find(), "models", "truck.glb"));
        Assert.Equal(Path.Combine(AssetFolder.Find(), "textures", "models", "truck", "body"), MeshPass.OwnSetFolder(shipped, "body"));
    }

    [Fact]
    public void A_missing_own_map_or_bad_set_name_is_an_asset_error_naming_it()
    {
        var model = GlbLoader.Load(Own("own_checker"));
        var elsewhere = Inspect.WithPath(model, Path.Combine(Path.GetTempPath(), $"wl-{Guid.NewGuid():N}", "models", "nobody.glb"));
        var e = Assert.Throws<AssetException>(() => MeshPass.MaterialFor(elsewhere, 0));
        Assert.Contains(Path.Combine("nobody", "checker", "Diffuse.png"), e.Message);

        foreach (var bad in new[] { "own.", "own.Body", "own.a-b" })
        {
            var renamed = new Model { Path = model.Path, Materials = [model.Materials[0] with { Name = bad }], Lods = model.Lods };
            Assert.Null(MeshPass.OwnSetName(bad));
            Assert.Throws<AssetException>(() => MeshPass.MaterialFor(renamed, 0));
        }
        Assert.Equal("burnt_body2", MeshPass.OwnSetName("own.burnt_body2"));
    }

    [Fact]
    public void Library_materials_are_unchanged()
    {
        var model = GlbLoader.Load(Path.Combine(AppContext.BaseDirectory, "fixtures", "lods.glb"));
        for (var i = 0; i < model.Materials.Count; i++)
        {
            var m = model.Materials[i];
            if (MeshPass.IsOwn(m.Name) || !MeshPass.MaterialLibrary.Contains(MeshPass.LibraryName(m.Name)))
                continue;
            var (library, push, _) = MeshPass.MaterialFor(model, i);
            Assert.Equal(Array.IndexOf(MeshPass.MaterialLibrary, MeshPass.LibraryName(m.Name)), library);
            Assert.Equal(m.BaseColor, push.Tint);
            Assert.Equal(m.Roughness, push.Material.Z);
            Assert.Equal(m.Metallic, push.Material.W);
        }
    }

    [Fact]
    public void Inspect_command_line()
    {
        var o = Inspect.Parse(["--inspect", "a.glb"]);
        Assert.Equal(("a.glb", "intact", "close", 1920, 1080), (o.ModelPath, o.State, o.View, o.Width, o.Height));
        Assert.False(string.IsNullOrEmpty(o.OutDir));
        o = Inspect.Parse(["--inspect", "t.glb", "--state", "burnt", "--view", "game", "--out", "x", "--width", "3840", "--height", "2160"]);
        Assert.Equal(("burnt", "game", "x", 3840, 2160), (o.State, o.View, o.OutDir, o.Width, o.Height));
        Assert.Throws<ArgumentException>(() => Inspect.Parse(["--inspect"]));
        Assert.Throws<ArgumentException>(() => Inspect.Parse(["--inspect", "a.glb", "--state", "broken"]));
        Assert.Throws<ArgumentException>(() => Inspect.Parse(["--inspect", "a.glb", "--view", "wide"]));
        Assert.Throws<ArgumentException>(() => Inspect.Parse(["--inspect", "a.glb", "--time", "3"]));
        Assert.Throws<ArgumentException>(() => Inspect.Parse(["--state", "burnt"]));
    }

    private static ModelPart Square(float x) => new(0,
        [
            new MeshVertex { Position = new(x, 0, 0), Normal = Vector3.UnitY, Tangent = new(1, 0, 0, 1) },
            new MeshVertex { Position = new(x + 1, 0, 0), Normal = Vector3.UnitY, Tangent = new(1, 0, 0, 1) },
            new MeshVertex { Position = new(x, 0, 1), Normal = Vector3.UnitY, Tangent = new(1, 0, 0, 1) },
        ], [0, 1, 2]);

    private static Model Truck()
    {
        var hood = Matrix4x4.CreateTranslation(10f, 0f, 0f);
        return new Model
        {
            Path = "truck.glb", Materials = [new ModelMaterial("paint", Vector4.One, 1f, 0f, false, 0.5f, false)],
            Lods = [new ModelLod("LOD0", [Square(0)])],
            Nodes =
            [
                new ModelNode("Cab", -1, Matrix4x4.Identity, [Square(0)]),
                new ModelNode("Hood", -1, hood, [Square(1)]),
                new ModelNode("Hood_Damaged", -1, hood, [Square(2)]),
                new ModelNode("Hood_Burnt", -1, hood, [Square(3)]),
                new ModelNode("Cab_Burnt", -1, Matrix4x4.Identity, [Square(4)]),
                new ModelNode("LOD1", -1, Matrix4x4.Identity, []),
                new ModelNode("Far", 5, Matrix4x4.Identity, [Square(5)]),
            ],
        };
    }

    private static float[] Xs(Model m) => m.Lods[0].Parts.Select(p => p.Vertices[0].Position.X).Order().ToArray();

    [Fact]
    public void States_swap_parts_for_their_damaged_or_burnt_copies()
    {
        var truck = Truck();
        Assert.Equal([0f, 11f], Xs(Inspect.ForState(truck, "intact")));      // Cab, Hood (moved by its node); no LOD1
        Assert.Equal([0f, 12f], Xs(Inspect.ForState(truck, "damaged")));     // Cab kept (no damaged copy), Hood_Damaged
        Assert.Equal([4f, 13f], Xs(Inspect.ForState(truck, "burnt")));       // Cab_Burnt, Hood_Burnt
        Assert.Equal("truck.glb", Inspect.ForState(truck, "burnt").Path);  // own sets are found by the file name
        var plain = GlbLoader.Load(Own("own_checker"));
        Assert.Same(plain, Inspect.ForState(plain, "intact"));
        Assert.Throws<ArgumentException>(() => Inspect.ForState(plain, "burnt"));
    }

    [Fact]
    public void Weapon_inspection_leaves_the_merged_rifle_out_of_the_soldier()
    {
        var soldier = GlbLoader.Load(Path.Combine(AssetFolder.Find(), "models", "soldier_skinned.glb"));
        var rifle = Array.IndexOf(soldier.Skeleton!.Names, "Rifle");
        var without = Inspect.WithoutJoint(soldier, rifle);
        var before = soldier.Lods[0].TriangleCount;
        var after = without.Lods[0].TriangleCount;
        Assert.InRange(before - after, 100, before / 3); // the rifle went, the body stayed
        foreach (var p in without.Lods[0].Parts)
            for (var t = 0; t < p.Indices.Length; t += 3)
                Assert.False(Enumerable.Range(0, 3).All(k => p.Skin![p.Indices[t + k]].Joint0 == rifle && p.Skin[p.Indices[t + k]].Weights.X > 0.999f));
    }

    [Fact]
    public void Inspect_spot_is_open_flat_snow()
    {
        var terrain = Terrain.Generate(LookTest.Seed);
        var spot = Inspect.Spot(terrain);
        Assert.True(terrain.DistanceToTrench(spot.X, spot.Y) >= 8f); // the cap: out of reach of every cut
        Assert.True(Vector2.Distance(spot, terrain.PitCentre) >= 12f);
        Assert.All(terrain.Craters, c => Assert.True(Vector2.Distance(spot, c.Centre) >= c.Radius + 8f));
        var h = terrain.Height(spot.X, spot.Y);
        Assert.InRange(MathF.Abs(terrain.Height(spot.X + 3f, spot.Y) - h), 0f, 0.3f);
    }
}
