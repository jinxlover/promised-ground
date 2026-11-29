using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;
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

    /// <summary>Rewrites a fixture's JSON chunk (binary chunk unchanged) and expects an AssetException naming the file.</summary>
    private static AssetException LoadMutated(string fixture, Action<JsonNode> mutate)
    {
        var bytes = File.ReadAllBytes(Fixture(fixture));
        var jsonLength = BitConverter.ToInt32(bytes, 12);
        var json = JsonNode.Parse(Encoding.UTF8.GetString(bytes, 20, jsonLength))!;
        var bin = bytes[(20 + jsonLength)..];
        mutate(json);
        var newJson = Encoding.UTF8.GetBytes(json.ToJsonString());
        var padded = new byte[(newJson.Length + 3) / 4 * 4];
        Array.Fill(padded, (byte)' ');
        newJson.CopyTo(padded, 0);
        using var stream = new MemoryStream();
        using (var w = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
        {
            w.Write(0x46546C67u);
            w.Write(2u);
            w.Write((uint)(12 + 8 + padded.Length + bin.Length));
            w.Write((uint)padded.Length);
            w.Write(0x4E4F534Au);
            w.Write(padded);
            w.Write(bin);
        }
        var path = Path.Combine(Path.GetTempPath(), $"winterline-mutated-{Guid.NewGuid():N}.glb");
        File.WriteAllBytes(path, stream.ToArray());
        try
        {
            var e = Assert.Throws<AssetException>(() => GlbLoader.Load(path));
            Assert.Contains(path, e.Message);
            return e;
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static JsonNode PositionAccessor(JsonNode json) =>
        json["accessors"]![(int)json["meshes"]![0]!["primitives"]![0]!["attributes"]!["POSITION"]!]!;

    // (The glTF reader already refuses count 0; either way it must be an AssetException naming the file.)
    [Fact]
    public void A_primitive_with_no_vertices_is_rejected() =>
        LoadMutated("triangle.glb", j =>
        {
            foreach (var a in j["accessors"]!.AsArray())
                a!["count"] = 0;
        });

    [Fact]
    public void A_primitive_with_no_triangles_is_rejected() =>
        LoadMutated("triangle.glb", j =>
        {
            var indices = (int)j["meshes"]![0]!["primitives"]![0]!["indices"]!;
            j["accessors"]![indices]!["count"] = 0;
        });

    [Fact]
    public void A_mesh_without_primitives_is_rejected() =>
        LoadMutated("triangle.glb", j => j["meshes"]![0]!["primitives"] = new JsonArray());

    [Fact]
    public void A_model_made_in_code_drops_empty_parts()
    {
        var material = new ModelMaterial("metal", Vector4.One, 1f, 0f, false, 0.5f, false);
        var full = new ModelPart(0, [new MeshVertex(), new MeshVertex(), new MeshVertex()], [0u, 1u, 2u]);
        var model = Model.FromParts("probe", [material],
            [new ModelPart(0, [], []), full, new ModelPart(0, [new MeshVertex()], [])]);
        Assert.Equal(full, Assert.Single(model.Lods[0].Parts));
        Assert.Empty(Model.FromParts("empty", [material], [new ModelPart(0, [], [])]).Lods[0].Parts);
    }

    [Theory]
    [InlineData(1_000_000_000)]
    [InlineData(-5)]
    public void An_accessor_count_the_file_cannot_hold_is_rejected_before_allocating(int count) =>
        LoadMutated("triangle.glb", j => PositionAccessor(j)["count"] = count);

    [Fact]
    public void An_accessor_reading_past_its_buffer_view_is_rejected() =>
        LoadMutated("triangle.glb", j => PositionAccessor(j)["byteOffset"] = 4000);

    [Fact]
    public void A_negative_offset_or_a_zero_stride_is_rejected()
    {
        LoadMutated("triangle.glb", j => PositionAccessor(j)["byteOffset"] = -12);
        LoadMutated("triangle.glb", j => j["bufferViews"]![(int)PositionAccessor(j)["bufferView"]!]!["byteStride"] = 0);
    }

    [Fact]
    public void An_index_past_the_vertices_is_rejected()
    {
        // Point the index accessor at the position data: its floats read as huge indices.
        var e = LoadMutated("triangle.glb", j =>
        {
            var prim = j["meshes"]![0]!["primitives"]![0]!;
            var indices = j["accessors"]![(int)prim["indices"]!]!;
            indices["bufferView"] = (int)PositionAccessor(j)["bufferView"]!;
            indices["componentType"] = 5125;
        });
        Assert.True(e.Reason.Contains("indices"), e.Reason);
    }

    [Fact]
    public void Two_nodes_with_the_same_level_name_are_rejected() =>
        LoadMutated("lods.glb", j =>
        {
            j["nodes"]![1]!["name"] = "LOD0";
        });

    [Fact]
    public void A_node_loop_is_rejected() =>
        LoadMutated("lods.glb", j => j["nodes"]![0]!["children"] = new JsonArray(0));
}
