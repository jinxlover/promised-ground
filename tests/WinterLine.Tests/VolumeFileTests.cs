using System.Text;
using WinterLine.Assets;

namespace WinterLine.Tests;

public class VolumeFileTests
{
    /// <summary>Writes a .wlvol: WLVL, version, dims, frames, fps, voxel size, scales, then the voxel pairs.</summary>
    static byte[] Build(uint version, uint dx, uint dy, uint dz, uint frames, byte[] data, string magic = "WLVL")
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write(Encoding.ASCII.GetBytes(magic));
        w.Write(version);
        w.Write(dx);
        w.Write(dy);
        w.Write(dz);
        w.Write(frames);
        w.Write(24f);
        w.Write(0.125f);
        w.Write(3.5f);
        w.Write(1500f);
        w.Write(data);
        w.Flush();
        return ms.ToArray();
    }

    static byte[] Voxels(int count)
    {
        var data = new byte[count];
        for (var i = 0; i < count; i++) data[i] = (byte)(i * 7 + 1);
        return data;
    }

    static string Temp(byte[] bytes)
    {
        var path = Path.Combine(Path.GetTempPath(), $"winterline-vol-{Guid.NewGuid():N}.wlvol");
        File.WriteAllBytes(path, bytes);
        return path;
    }

    static void WithFile(byte[] bytes, Action<string> body)
    {
        var path = Temp(bytes);
        try { body(path); }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Two_frame_fixture_round_trips()
    {
        var data = Voxels(2 * 2 * 2 * 2 * 2);
        WithFile(Build(1, 2, 2, 2, 2, data), path =>
        {
            var v = VolumeFile.Load(path);
            Assert.Equal((2, 2, 2, 2), (v.DimX, v.DimY, v.DimZ, v.FrameCount));
            Assert.Equal(24f, v.Fps);
            Assert.Equal(0.125f, v.VoxelMetres);
            Assert.Equal(3.5f, v.DensityMax);
            Assert.Equal(1500f, v.TemperatureMax);
            Assert.Equal(32, v.Data.Length);
            var f1 = v.Frame(1);
            Assert.Equal(16, f1.Length);
            Assert.Equal(data[16], f1[0]);
            Assert.Equal(data[17], f1[1]);
            Assert.Equal(data[0], v.Frame(0)[0]);
        });
    }

    [Fact]
    public void Frame_out_of_range_throws()
    {
        WithFile(Build(1, 2, 2, 2, 2, Voxels(32)), path =>
        {
            var v = VolumeFile.Load(path);
            Assert.Throws<ArgumentOutOfRangeException>(() => v.Frame(2).Length);
            Assert.Throws<ArgumentOutOfRangeException>(() => v.Frame(-1).Length);
        });
    }

    public static TheoryData<string, byte[]> Damaged => new()
    {
        { "wrong magic", Build(1, 2, 2, 2, 2, Voxels(32), "WLVX") },
        { "version 2", Build(2, 2, 2, 2, 2, Voxels(32)) },
        { "truncated data", Build(1, 2, 2, 2, 2, Voxels(31)) },
        { "extra data", Build(1, 2, 2, 2, 2, Voxels(33)) },
        { "zero dimension", Build(1, 2, 0, 2, 2, []) },
        { "zero frames", Build(1, 2, 2, 2, 0, []) },
        { "huge dimensions", Build(1, 4096, 4096, 4096, 1000, Voxels(32)) },
        { "truncated header", Encoding.ASCII.GetBytes("WLVL\u0001\0") },
        { "empty file", [] },
    };

    [Theory]
    [MemberData(nameof(Damaged))]
    public void Damaged_file_throws_asset_exception_naming_the_file(string why, byte[] bytes)
    {
        WithFile(bytes, path =>
        {
            var e = Assert.Throws<AssetException>(() => VolumeFile.Load(path));
            Assert.Contains(path, e.Message);
            Assert.False(string.IsNullOrEmpty(why));
        });
    }

    [Fact]
    public void Huge_dimensions_are_refused_by_the_size_limit()
    {
        WithFile(Build(1, 4096, 4096, 4096, 1000, Voxels(32)), path =>
        {
            var e = Assert.Throws<AssetException>(() => VolumeFile.Load(path));
            Assert.Contains($"larger than {VolumeFile.MaxDim}", e.Message);
        });
    }

    [Fact]
    public void Huge_frame_count_is_refused_by_the_data_limit_without_reading_the_file()
    {
        WithFile(Build(1, 2, 2, 2, uint.MaxValue, Voxels(32)), path =>
        {
            var e = Assert.Throws<AssetException>(() => VolumeFile.Load(path));
            Assert.Contains("byte limit", e.Message);
            Assert.Contains(path, e.Message);
        });
    }

    [Fact]
    public void Missing_file_throws_asset_exception_naming_the_file()
    {
        var path = Path.Combine(Path.GetTempPath(), $"winterline-missing-{Guid.NewGuid():N}.wlvol");
        var e = Assert.Throws<AssetException>(() => VolumeFile.Load(path));
        Assert.Contains(path, e.Message);
    }

    /// <summary>The baked volumes (git-ignored, rebuilt by tools/blender/build_volumes.py) load and no frame is empty.
    /// Checks whatever is built; nothing to check on a fresh clone.</summary>
    [Fact]
    public void Built_volumes_load_and_have_no_empty_frame()
    {
        string? folder = null;
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null && folder is null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "WinterLine.sln")))
                folder = Path.Combine(dir.FullName, "assets", "volumes");
        Assert.NotNull(folder);
        if (!Directory.Exists(folder)) return;
        foreach (var path in Directory.GetFiles(folder, "*.wlvol"))
        {
            var v = VolumeFile.Load(path);
            Assert.InRange(v.VoxelMetres, 0.1f, 0.3f);
            for (var f = 0; f < v.FrameCount; f++)
            {
                var frame = v.Frame(f);
                var any = false;
                for (var i = 0; i < frame.Length && !any; i += 2) any = frame[i] != 0;
                Assert.True(any, $"{Path.GetFileName(path)} frame {f} has no density");
            }
        }
    }

    [Fact]
    public void Nan_scale_throws_asset_exception()
    {
        var bytes = Build(1, 2, 2, 2, 2, Voxels(32));
        BitConverter.GetBytes(float.NaN).CopyTo(bytes, 32); // densityMax (header: magic 0, version 4, dims 8..19, frames 20, fps 24, voxel 28)
        WithFile(bytes, path => Assert.Throws<AssetException>(() => VolumeFile.Load(path)));
    }
}
