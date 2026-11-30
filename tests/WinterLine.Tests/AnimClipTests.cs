using System.Numerics;
using System.Text;
using WinterLine.Anim;
using WinterLine.Assets;

namespace WinterLine.Tests;

/// <summary>Writes small .wlanim files in the layout documented on <see cref="AnimClip.Load"/>.</summary>
static class WlanimFixture
{
    public static byte[] Build(string[] bones, int[] parents, Vector3[] root, Quaternion[] local, bool loops,
        float fps = 30f, uint version = 1, string magic = "WLAN", uint? boneCountOverride = null)
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write(Encoding.ASCII.GetBytes(magic));
        w.Write(version);
        w.Write(boneCountOverride ?? (uint)bones.Length);
        w.Write((uint)root.Length);
        w.Write(fps);
        w.Write(loops ? 1u : 0u);
        for (var i = 0; i < bones.Length; i++)
        {
            var name = Encoding.UTF8.GetBytes(bones[i]);
            w.Write((byte)name.Length);
            w.Write(name);
            w.Write(parents[i]);
        }
        for (var f = 0; f < root.Length; f++)
        {
            w.Write(root[f].X); w.Write(root[f].Y); w.Write(root[f].Z);
            for (var b = 0; b < bones.Length; b++)
            {
                var q = local[f * bones.Length + b];
                w.Write(q.X); w.Write(q.Y); w.Write(q.Z); w.Write(q.W);
            }
        }
        w.Flush();
        return ms.ToArray();
    }

    public static string Temp(byte[] bytes, string name = "clip")
    {
        var dir = Path.Combine(Path.GetTempPath(), $"winterline-anim-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, name + ".wlanim");
        File.WriteAllBytes(path, bytes);
        return path;
    }

    public static readonly string[] TwoBones = ["Hips", "Spine"];
    public static readonly int[] TwoParents = [-1, 0];

    /// <summary>Two bones, two frames: Hips turns 0 -> 90 degrees about Y, Spine 0 -> 60 degrees about X; the root moves 1 m along +X.</summary>
    public static (Vector3[] Root, Quaternion[] Local) TwoFrames() =>
        ([new Vector3(0, 1, 0), new Vector3(1, 1, 0)],
         [Quaternion.Identity, Quaternion.Identity,
          Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2), Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI / 3)]);
}

public class AnimClipTests
{
    static float Angle(Quaternion a, Quaternion b) =>
        2f * MathF.Acos(Math.Clamp(MathF.Abs(Quaternion.Dot(Quaternion.Normalize(a), Quaternion.Normalize(b))), 0f, 1f));

    [Fact]
    public void Two_bone_two_frame_clip_round_trips()
    {
        var (root, local) = WlanimFixture.TwoFrames();
        var path = WlanimFixture.Temp(WlanimFixture.Build(WlanimFixture.TwoBones, WlanimFixture.TwoParents, root, local, loops: false, fps: 24f), "kneel_fire");
        var clip = AnimClip.Load(path);
        Assert.Equal("kneel_fire", clip.Name);
        Assert.Equal(24f, clip.Fps);
        Assert.False(clip.Loops);
        Assert.Equal(2, clip.FrameCount);
        Assert.Equal(WlanimFixture.TwoBones, clip.Bones);
        Assert.Equal(WlanimFixture.TwoParents, clip.Parents);
        Assert.Equal(root, clip.Root);
        Assert.Equal(local.Length, clip.Local.Length);
        for (var i = 0; i < local.Length; i++)
            Assert.True(Angle(local[i], clip.Local[i]) < 1e-5f, $"rotation {i}");
        Assert.Equal(1f / 24f, clip.Length, 6);
    }

    [Fact]
    public void Ground_speed_is_horizontal_root_travel_over_the_clip_length()
    {
        // 31 frames at 30 fps = 1 s; the root goes 1.8 m along +X and 0.4 m along +Z while bobbing up and down.
        var n = 31;
        var root = new Vector3[n];
        var local = new Quaternion[n * 2];
        for (var f = 0; f < n; f++)
        {
            var t = f / (float)(n - 1);
            root[f] = new Vector3(1.8f * t, 0.95f + 0.05f * MathF.Sin(t * 20f), 0.4f * t);
            local[f * 2] = local[f * 2 + 1] = Quaternion.Identity;
        }
        var clip = AnimClip.Load(WlanimFixture.Temp(WlanimFixture.Build(WlanimFixture.TwoBones, WlanimFixture.TwoParents, root, local, loops: true)));
        Assert.Equal(1f, clip.Length, 5);
        Assert.Equal(MathF.Sqrt(1.8f * 1.8f + 0.4f * 0.4f), clip.GroundSpeed, 4);
    }

    static string Fixture(Func<byte[], byte[]>? mutate = null, string magic = "WLAN", uint version = 1, int[]? parents = null, uint? boneCount = null)
    {
        var (root, local) = WlanimFixture.TwoFrames();
        var bytes = WlanimFixture.Build(WlanimFixture.TwoBones, parents ?? WlanimFixture.TwoParents, root, local, false,
            version: version, magic: magic, boneCountOverride: boneCount);
        return WlanimFixture.Temp(mutate is null ? bytes : mutate(bytes));
    }

    static void AssertNamedFailure(string path, string expect)
    {
        var e = Assert.Throws<AssetException>(() => AnimClip.Load(path));
        Assert.Equal(path, e.Path);
        Assert.Contains(path, e.Message);
        Assert.Contains(expect, e.Reason);
    }

    [Fact]
    public void Wrong_magic_throws_naming_the_path() => AssertNamedFailure(Fixture(magic: "WLVL"), "magic");

    [Fact]
    public void Version_2_throws_naming_the_path() => AssertNamedFailure(Fixture(version: 2), "version 2");

    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    [InlineData(30)]
    [InlineData(-1)]
    [InlineData(-17)]
    public void Truncated_file_throws_naming_the_path(int keep) =>
        AssertNamedFailure(Fixture(b => b[..(keep >= 0 ? keep : b.Length + keep)]), "truncated");

    [Fact]
    public void Extra_bytes_throw_naming_the_path() => AssertNamedFailure(Fixture(b => [.. b, 0, 0, 0, 0]), "extra");

    [Theory]
    [InlineData(2)]
    [InlineData(1)]
    [InlineData(-2)]
    public void Parent_index_out_of_range_throws_naming_the_path(int parent) =>
        AssertNamedFailure(Fixture(parents: [-1, parent]), "parent");

    [Fact]
    public void A_root_that_is_not_the_first_bone_throws() => AssertNamedFailure(Fixture(parents: [0, -1]), "parent");

    [Fact]
    public void An_absurd_bone_count_throws_before_reading_data() => AssertNamedFailure(Fixture(boneCount: 100000), "bone count");

    [Fact]
    public void A_header_asking_for_more_data_than_the_file_holds_is_refused_from_the_length()
    {
        // 256 bones x 3600 frames would be about 59 MB; the file is a few hundred bytes.
        var bytes = File.ReadAllBytes(Fixture());
        BitConverter.GetBytes(256u).CopyTo(bytes, 8);
        BitConverter.GetBytes(3600u).CopyTo(bytes, 12);
        AssertNamedFailure(WlanimFixture.Temp(bytes), "truncated");
    }

    [Fact]
    public void Missing_file_throws_naming_the_path()
    {
        var path = Path.Combine(Path.GetTempPath(), $"winterline-missing-{Guid.NewGuid():N}.wlanim");
        var e = Assert.Throws<AssetException>(() => AnimClip.Load(path));
        Assert.Equal(path, e.Path);
    }

    [Fact]
    public void A_rotation_that_is_not_unit_length_throws()
    {
        var (root, local) = WlanimFixture.TwoFrames();
        local[3] = new Quaternion(0, 0, 0, 0);
        var path = WlanimFixture.Temp(WlanimFixture.Build(WlanimFixture.TwoBones, WlanimFixture.TwoParents, root, local, false));
        AssertNamedFailure(path, "rotation");
    }
}
