using System.Numerics;
using WinterLine.Assets;

namespace WinterLine.Tests;

public class GlbLoaderTests
{
    private static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "fixtures", name);

    [Fact]
    public void Missing_file_throws_an_asset_exception_naming_the_path()
    {
        var path = Path.Combine(Path.GetTempPath(), $"winterline-missing-{Guid.NewGuid():N}.glb");
        var e = Assert.Throws<AssetException>(() => GlbLoader.Load(path));
        Assert.Contains(path, e.Message);
        Assert.Equal(path, e.Path);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    [InlineData(400)]
    [InlineData(-8)]
    public void Truncated_file_throws_an_asset_exception_naming_the_path(int keep)
    {
        var bytes = File.ReadAllBytes(Fixture("lods.glb"));
        var path = Path.Combine(Path.GetTempPath(), $"winterline-truncated-{Guid.NewGuid():N}.glb");
        File.WriteAllBytes(path, bytes[..(keep >= 0 ? keep : bytes.Length + keep)]);
        try
        {
            var e = Assert.Throws<AssetException>(() => GlbLoader.Load(path));
            Assert.Contains(path, e.Message);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void A_text_file_is_not_a_glb()
    {
        var path = Path.Combine(Path.GetTempPath(), $"winterline-text-{Guid.NewGuid():N}.glb");
        File.WriteAllText(path, "this is not a model at all");
        try
        {
            var e = Assert.Throws<AssetException>(() => GlbLoader.Load(path));
            Assert.Contains(path, e.Message);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void One_triangle_fixture_loads_with_three_vertices()
    {
        var model = GlbLoader.Load(Fixture("triangle.glb"));

        var lod = Assert.Single(model.Lods);
        var part = Assert.Single(lod.Parts);
        Assert.Equal(3, part.Vertices.Length);
        Assert.Equal(3, part.Indices.Length);
        Assert.Equal(1, lod.TriangleCount);
        Assert.Equal("earth", model.Materials[part.Material].Name);

        foreach (var v in part.Vertices)
        {
            // Blender's +Z normal is the game's +Y (Y up).
            Assert.True(Vector3.Distance(v.Normal, Vector3.UnitY) < 1e-4f, $"normal {v.Normal}");
            Assert.True(Math.Abs(v.Color.X - 0.25f) < 0.01f && Math.Abs(v.Color.Y - 0.5f) < 0.01f, $"colour {v.Color}");
            Assert.True(Math.Abs(v.Tangent.W) > 0.99f, $"tangent {v.Tangent}");
        }
        // Blender (0, 1, 0) is glTF (0, 0, -1).
        Assert.Contains(part.Vertices, v => Vector3.Distance(v.Position, new Vector3(0f, 0f, -1f)) < 1e-5f);
        Assert.Equal(new Vector3(0f, 0f, -1f), model.BoundsMin);
        Assert.Equal(new Vector3(1f, 0f, 0f), model.BoundsMax);
    }

    [Fact]
    public void Levels_of_detail_come_from_the_node_names()
    {
        var model = GlbLoader.Load(Fixture("lods.glb"));

        Assert.Equal(2, model.Lods.Count);
        Assert.Equal("LOD0", model.Lods[0].Name);
        Assert.Equal("LOD1", model.Lods[1].Name);
        Assert.Equal(2, model.Lods[0].TriangleCount);
        Assert.Equal(2, model.Lods[0].Parts.Count);
        Assert.Equal(1, model.Lods[1].TriangleCount);

        var card = model.Materials.Single(m => m.Name == "twig_card");
        Assert.True(card.AlphaTested);
        Assert.True(card.DoubleSided);
        Assert.False(model.Materials.Single(m => m.Name == "earth").AlphaTested);
        // Bounds cover every level (LOD1 reaches 3 m up).
        Assert.Equal(3f, model.BoundsMax.Y, 4);
        Assert.True(model.Radius >= new Vector3(2f, 3f, 1f).Length() / 2f);
    }
}
