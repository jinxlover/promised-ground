using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;
using Dirtside.Anim;
using Dirtside.Assets;

namespace Dirtside.Tests;

/// <summary>GlbLoader's skin reading (JOINTS_0, WEIGHTS_0, skins) and the CPU reference of the GPU skinning.</summary>
public class SkinnedLoadTests
{
    static string Soldier(string file = "soldier_skinned.glb") => Path.Combine(AssetFolder.Find(), "models", file);

    /// <summary>
    /// A one-triangle skinned .glb: joints Hips (root, at the origin) and Spine (child, 1 m up), vertex joints as
    /// unsigned bytes and weights as floats, both given per vertex.
    /// </summary>
    internal static byte[] TinySkinnedGlb(byte[][] joints, float[][] weights, int jointCount = 2)
    {
        var bin = new List<byte>();
        var views = new JsonArray();
        var accessors = new JsonArray();
        int Add(byte[] data, int componentType, string type, int count, JsonObject? extra = null)
        {
            while (bin.Count % 4 != 0)
                bin.Add(0);
            views.Add(new JsonObject { ["buffer"] = 0, ["byteOffset"] = bin.Count, ["byteLength"] = data.Length });
            bin.AddRange(data);
            var a = new JsonObject { ["bufferView"] = views.Count - 1, ["componentType"] = componentType, ["count"] = count, ["type"] = type };
            if (extra is not null)
                foreach (var (k, v) in extra)
                    a[k] = v?.DeepClone();
            accessors.Add(a);
            return accessors.Count - 1;
        }
        static byte[] Floats(params float[] f) => f.SelectMany(BitConverter.GetBytes).ToArray();

        var positions = Add(Floats(0, 0, 0, 1, 0, 0, 0, 2, 0), 5126, "VEC3", 3,
            new JsonObject { ["min"] = new JsonArray(0, 0, 0), ["max"] = new JsonArray(1, 2, 0) });
        var normals = Add(Floats(0, 0, 1, 0, 0, 1, 0, 0, 1), 5126, "VEC3", 3);
        var j = Add(joints.SelectMany(x => x).ToArray(), 5121, "VEC4", 3);
        var w = Add(Floats(weights.SelectMany(x => x).ToArray()), 5126, "VEC4", 3);
        var indices = Add([0, 0, 1, 0, 2, 0, 0, 0], 5123, "SCALAR", 3);
        var ibm = new List<float>();
        for (var k = 0; k < jointCount; k++)
            ibm.AddRange([1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, -k, 0, 1]); // joint k sits k metres up
        var inverseBind = Add(Floats(ibm.ToArray()), 5126, "MAT4", jointCount);

        var nodes = new JsonArray
        {
            new JsonObject { ["name"] = "LOD0", ["mesh"] = 0, ["skin"] = 0 },
        };
        var jointNodes = new JsonArray();
        for (var k = 0; k < jointCount; k++)
        {
            var node = new JsonObject { ["name"] = k == 0 ? "Hips" : $"Joint{k}" };
            if (k > 0)
                node["translation"] = new JsonArray(0, 1, 0);
            if (k + 1 < jointCount)
                node["children"] = new JsonArray(k + 2);
            nodes.Add(node);
            jointNodes.Add(k + 1);
        }
        var json = new JsonObject
        {
            ["asset"] = new JsonObject { ["version"] = "2.0" },
            ["scene"] = 0,
            ["scenes"] = new JsonArray(new JsonObject { ["nodes"] = new JsonArray(0, 1) }),
            ["nodes"] = nodes,
            ["skins"] = new JsonArray(new JsonObject { ["joints"] = jointNodes, ["inverseBindMatrices"] = inverseBind }),
            ["materials"] = new JsonArray(new JsonObject { ["name"] = "cloth" }),
            ["meshes"] = new JsonArray(new JsonObject
            {
                ["primitives"] = new JsonArray(new JsonObject
                {
                    ["attributes"] = new JsonObject { ["POSITION"] = positions, ["NORMAL"] = normals, ["JOINTS_0"] = j, ["WEIGHTS_0"] = w },
                    ["indices"] = indices,
                    ["material"] = 0,
                }),
            }),
            ["accessors"] = accessors,
            ["bufferViews"] = views,
            ["buffers"] = new JsonArray(new JsonObject { ["byteLength"] = bin.Count }),
        };
        while (bin.Count % 4 != 0)
            bin.Add(0);
        var jsonBytes = Encoding.UTF8.GetBytes(json.ToJsonString());
        var padded = new byte[(jsonBytes.Length + 3) / 4 * 4];
        Array.Fill(padded, (byte)' ');
        jsonBytes.CopyTo(padded, 0);
        using var stream = new MemoryStream();
        using (var bw = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
        {
            bw.Write(0x46546C67u);
            bw.Write(2u);
            bw.Write((uint)(12 + 8 + padded.Length + 8 + bin.Count));
            bw.Write((uint)padded.Length);
            bw.Write(0x4E4F534Au);
            bw.Write(padded);
            bw.Write((uint)bin.Count);
            bw.Write(0x004E4942u);
            bw.Write(bin.ToArray());
        }
        return stream.ToArray();
    }

    static Model LoadBytes(byte[] bytes, out string path)
    {
        path = Path.Combine(Path.GetTempPath(), $"winterline-skin-{Guid.NewGuid():N}.glb");
        File.WriteAllBytes(path, bytes);
        try
        {
            return GlbLoader.Load(path);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void A_tiny_skinned_model_loads_its_skeleton_and_normalises_the_weights()
    {
        var model = LoadBytes(TinySkinnedGlb(
            [[0, 1, 0, 0], [0, 0, 0, 0], [1, 0, 0, 0]],
            [[0.5f, 0.5f, 0.5f, 0f], [2f, 0f, 0f, 0f], [0.25f, 0.25f, 0f, 0f]]), out _);
        var skeleton = model.Skeleton!;
        Assert.Equal(["Hips", "Joint1"], skeleton.Names);
        Assert.Equal([-1, 0], skeleton.Parents);
        Assert.Equal(-1f, skeleton.InverseBind[1].M42, 5);
        var part = Assert.Single(model.Lods[0].Parts);
        var skin = part.Skin!;
        Assert.Equal(3, skin.Length);
        foreach (var s in skin)
            Assert.Equal(1f, s.Weights.X + s.Weights.Y + s.Weights.Z + s.Weights.W, 5);
        Assert.Equal(1f / 3f, skin[0].Weights.X, 5);
        Assert.Equal(1f, skin[1].Weights.X, 5);
        Assert.Equal(0.5f, skin[2].Weights.Y, 5);
        Assert.Equal(1, skin[2].Joint0);
    }

    [Fact]
    public void A_joint_index_out_of_range_throws_an_asset_exception_naming_the_file()
    {
        var bytes = TinySkinnedGlb([[0, 0, 0, 0], [5, 0, 0, 0], [0, 0, 0, 0]], [[1, 0, 0, 0], [1, 0, 0, 0], [1, 0, 0, 0]]);
        string? path = null;
        var e = Assert.Throws<AssetException>(() => LoadBytes(bytes, out path));
        Assert.Contains(path!, e.Message);
        Assert.Contains("joint", e.Reason);
    }

    [Fact]
    public void A_joint_index_with_zero_weight_may_be_anything_in_range_but_not_out_of_range()
    {
        // glTF allows unused slots to name joint 0; an out-of-range index is damage even with weight 0.
        var bytes = TinySkinnedGlb([[0, 9, 0, 0], [0, 0, 0, 0], [0, 0, 0, 0]], [[1, 0, 0, 0], [1, 0, 0, 0], [1, 0, 0, 0]]);
        Assert.Throws<AssetException>(() => LoadBytes(bytes, out _));
    }

    [Theory]
    [InlineData(0f, 0f)]       // no weight at all
    [InlineData(-0.5f, 1.5f)]  // a negative weight
    [InlineData(float.NaN, 1f)]
    public void Weights_that_cannot_be_normalised_throw_an_asset_exception(float a, float b)
    {
        var bytes = TinySkinnedGlb([[0, 1, 0, 0], [0, 0, 0, 0], [0, 0, 0, 0]], [[a, b, 0, 0], [1, 0, 0, 0], [1, 0, 0, 0]]);
        var e = Assert.Throws<AssetException>(() => LoadBytes(bytes, out _));
        Assert.Contains("weight", e.Reason);
    }

    [Fact]
    public void A_model_without_a_skin_has_no_skeleton_and_no_skin_data()
    {
        var model = GlbLoader.Load(Path.Combine(AppContext.BaseDirectory, "fixtures", "triangle.glb"));
        Assert.Null(model.Skeleton);
        Assert.Null(model.Lods[0].Parts[0].Skin);
    }

    [Fact]
    public void The_shipped_soldier_loads_with_the_skeleton_the_clips_were_made_for()
    {
        foreach (var file in new[] { "soldier_skinned.glb", "soldier_skinned_b.glb" })
        {
            var model = GlbLoader.Load(Soldier(file));
            var skeleton = model.Skeleton!;
            Assert.Equal(39, skeleton.Names.Length);   // B11: Mixamo's layout (tools/mixamo/skeleton.json)
            Assert.Equal("Hips", skeleton.Names[0]);
            Assert.Equal("LeftHand", skeleton.Names[skeleton.Parents[Array.IndexOf(skeleton.Names, "Rifle")]]);
            for (var i = 0; i < skeleton.Names.Length; i++)
                Assert.True(skeleton.Parents[i] < i, $"{skeleton.Names[i]}: parent {skeleton.Parents[i]} comes after it");
            var clip = AnimClip.Load(Path.Combine(AssetFolder.Find(), "anim", "run.wlanim"));
            skeleton.Require(clip, "run.wlanim");
            foreach (var part in model.Lods[0].Parts)
            {
                Assert.NotNull(part.Skin);
                Assert.Equal(part.Vertices.Length, part.Skin!.Length);
                foreach (var s in part.Skin)
                {
                    Assert.InRange(s.Weights.X + s.Weights.Y + s.Weights.Z + s.Weights.W, 0.99999f, 1.00001f);
                    Assert.True(Math.Max(Math.Max(s.Joint0, s.Joint1), Math.Max(s.Joint2, s.Joint3)) < skeleton.Names.Length);
                }
            }
        }
    }

    [Fact]
    public void The_rest_pose_leaves_every_bind_pose_vertex_where_it_is_within_a_millimetre()
    {
        var model = GlbLoader.Load(Soldier());
        var skeleton = model.Skeleton!;
        var palette = new Matrix4x4[skeleton.Names.Length];
        Pose.SkinMatrices(skeleton, skeleton.RestPose(), palette);
        var worst = 0f;
        foreach (var part in model.Lods[0].Parts)
            for (var i = 0; i < part.Vertices.Length; i++)
            {
                var p = Skinning.Position(part.Vertices[i].Position, part.Skin![i], palette);
                worst = MathF.Max(worst, Vector3.Distance(p, part.Vertices[i].Position));
            }
        Assert.True(worst < 0.001f, $"a vertex moved {worst * 1000f:F3} mm in the rest pose");
    }

    [Fact]
    public void A_sampled_clip_pose_moves_the_skinned_vertices_with_their_joints()
    {
        // Sanity check of the CPU reference: in a run pose the rifle's vertices follow the Rifle joint rigidly.
        var model = GlbLoader.Load(Soldier());
        var skeleton = model.Skeleton!;
        var clip = AnimClip.Load(Path.Combine(AssetFolder.Find(), "anim", "run.wlanim"));
        var pose = new Pose(skeleton.Names.Length);
        Pose.Sample(clip, 0.3f, pose);
        var palette = new Matrix4x4[skeleton.Names.Length];
        Pose.SkinMatrices(skeleton, pose, palette);
        var rifle = Array.IndexOf(skeleton.Names, "Rifle");
        var checkedCount = 0;
        foreach (var part in model.Lods[0].Parts)
            for (var i = 0; i < part.Vertices.Length; i++)
            {
                var s = part.Skin![i];
                if (s.Joint0 != rifle || s.Weights.X < 0.9999f)
                    continue;
                var expected = Vector3.Transform(part.Vertices[i].Position, palette[rifle]);
                Assert.True(Vector3.Distance(expected, Skinning.Position(part.Vertices[i].Position, s, palette)) < 1e-4f);
                checkedCount++;
            }
        Assert.True(checkedCount > 50, $"only {checkedCount} rifle vertices");
    }
}
