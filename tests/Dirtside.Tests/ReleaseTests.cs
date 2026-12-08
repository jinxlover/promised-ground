using Dirtside.Assets;
using Dirtside.Play;

namespace Dirtside.Tests;

/// <summary>What the public download adds: the name's folders, nobody's name in a log, packed volumes, graphics by the card.</summary>
public sealed class ReleaseTests : IDisposable
{
    private readonly string _at = Directory.CreateTempSubdirectory("release-").FullName;
    public void Dispose() => Directory.Delete(_at, true);
    private string Put(string name, string text) { var p = Path.Combine(_at, name); Directory.CreateDirectory(Path.GetDirectoryName(p)!); File.WriteAllText(p, text); return p; }

    [Fact]
    public void An_older_build_s_settings_come_over_once_and_stay_where_they_were()
    {
        Put("old/r/last.json", "mine"); Put("old/r/presets/hard.json", "p"); Put("old/r/logs/a.txt", "x"); Put("old/r/reports/a.zip", "x"); Put("old/l/play.json", "g"); Put("old/l/shaders/a.spv", "x"); Put("new/r/presets/keep.json", "k");
        int Bring() => Homes.BringOver(Path.Combine(_at, "old/r"), Path.Combine(_at, "old/l"), Path.Combine(_at, "new/r"), Path.Combine(_at, "new/l"));
        Assert.Equal(3, Bring()); Assert.Equal("mine", File.ReadAllText(Path.Combine(_at, "new/r/last.json"))); Assert.True(File.Exists(Path.Combine(_at, "new/r/presets/hard.json"))); Assert.True(File.Exists(Path.Combine(_at, "new/l/play.json"))); Assert.True(File.Exists(Path.Combine(_at, "old/r/last.json")));
        Assert.False(Directory.Exists(Path.Combine(_at, "new/r/logs"))); Assert.False(Directory.Exists(Path.Combine(_at, "new/r/reports"))); Assert.False(Directory.Exists(Path.Combine(_at, "new/l/shaders")));
        File.Delete(Path.Combine(_at, "new/r/last.json")); Assert.Equal(0, Bring()); Assert.False(File.Exists(Path.Combine(_at, "new/r/last.json"))); // thrown away by the player: it stays away
    }

    [Fact]
    public void Nobody_s_first_start_leaves_nothing_behind() { Assert.Equal(0, Homes.BringOver(Path.Combine(_at, "a"), Path.Combine(_at, "b"), Path.Combine(_at, "c"), Path.Combine(_at, "d"))); Assert.Empty(Directory.GetFileSystemEntries(_at)); }

    [Theory]
    [InlineData(@"could not find C:\Users\Some One\Desktop\my games\assets\x.png now", "Some One", @"x.png now")]
    [InlineData(@"   at A.B.C(Int32 n) in D:\code\Jane\game\Play.cs:line 7", "Jane", "Play.cs:line 7")]
    [InlineData(@"\\OFFICE-PC\jane\x.zip", "OFFICE", "x.zip")]
    public void A_log_line_keeps_the_last_name_of_a_path_and_no_more(string line, string hidden, string kept) { var s = Homes.Hide(line); Assert.DoesNotContain(hidden, s); Assert.EndsWith(kept, s); }

    [Theory]
    [InlineData("12 of 30 bugs/min, 3/4 done")]
    [InlineData("GPU: Some Card, Vulkan 1.3.0")]
    public void Other_lines_stay_as_they_are(string line) => Assert.Equal(line, Homes.Hide(line));

    private string Volume(int side, int frames)
    {
        var p = Path.Combine(_at, "v.wlvol"); using var w = new BinaryWriter(File.Create(p)); w.Write("WLVL"u8); w.Write(1u); for (var i = 0; i < 3; i++) w.Write((uint)side); w.Write((uint)frames); w.Write(24f); w.Write(0.125f); w.Write(3.5f); w.Write(1500f);
        for (var i = 0; i < side * side * side * frames * 2; i++) w.Write((byte)(i * 7 / 5)); return p;
    }

    [Fact]
    public void A_packed_volume_comes_back_the_same_and_a_damaged_one_is_noticed()
    {
        var from = Volume(16, 2); var to = Path.Combine(_at, "p.wlvol"); VolumeFile.Pack(from, to); var (a, b) = (VolumeFile.Load(from), VolumeFile.Load(to)); Assert.True(a.Data.Span.SequenceEqual(b.Data.Span)); Assert.Equal(a with { Data = default }, b with { Data = default }); Assert.True(new FileInfo(to).Length < new FileInfo(from).Length);
        var bytes = File.ReadAllBytes(to); File.WriteAllBytes(to, bytes[..^20]); Assert.Throws<AssetException>(() => VolumeFile.Load(to));
    }

    [Fact]
    public void A_halved_volume_is_an_eighth_and_as_large_in_the_world()
    {
        var v = VolumeFile.Load(Volume(16, 2)); var h = v.Halved(); Assert.Equal((8, 8, 8, 2), (h.DimX, h.DimY, h.DimZ, h.FrameCount)); Assert.Equal(v.Data.Length / 8, h.Data.Length); Assert.Equal(v.DimX * v.VoxelMetres, h.DimX * h.VoxelMetres); Assert.Same(h, h.Halved());
        var sum = 0; foreach (var (x, y, z) in from x in (int[])[2, 3] from y in (int[])[4, 5] from z in (int[])[6, 7] select (x, y, z)) sum += v.Frame(1)[(z * 256 + y * 16 + x) * 2]; Assert.Equal((sum + 4) / 8, h.Frame(1)[(3 * 64 + 2 * 8 + 1) * 2]);
    }

    [Fact]
    public void Every_file_the_download_must_have_is_in_the_project()
    {
        var root = Path.GetDirectoryName(AssetFolder.Find())!; var gone = new List<string>(); var n = 0;
        var lists = new List<string> { Path.Combine(root, "tools", "release_needs.txt") }; var more = Path.Combine(root, "tools", "release_needs.d"); if (Directory.Exists(more)) lists.AddRange(Directory.GetFiles(more, "*.txt").Order()); // v0.1.2 (C0): a file a track too
        foreach (var raw in lists.SelectMany(File.ReadLines))
        {
            var l = raw.Trim(); if (l == "" || l.StartsWith('#') || l.StartsWith("shaders/") || l.StartsWith("assets/volumes/")) continue; n++; // made by the packing
            var dir = Path.Combine(root, Path.GetDirectoryName(l)!); var name = Path.GetFileName(l);
            if (!Directory.Exists(dir) || Directory.GetFiles(dir, name).Length == 0) gone.Add(l);
        }
        Assert.True(n > 400, $"only {n} lines"); Assert.Empty(gone);
    }

    [Fact]
    public void A_recording_of_a_war_is_read_back_by_either_first_line()
    {
        foreach (var first in (string[])["Battle recording 1", "Dirtside recording 1"])
        {
            var r = BattleTape.Read($"{first}\nversion x\nseed 9\nbugs 1500\nmen 200\nwar 9000 18000 6 2000 1 1 1 1 1\nspare 220 3000\nnumbers own\n---\n5 pause\n", null);
            Assert.Equal((9ul, 1500, 200), (r.Setup.Seed, r.Setup.Bugs, r.Setup.Men)); Assert.Equal(9000f, r.Setup.War!.Half); Assert.Single(r.Events);
        }
        Assert.Throws<InvalidDataException>(() => BattleTape.Read("Some other file\n---\n", null));
    }

    [Fact]
    public void The_first_start_fits_the_card()
    {
        Assert.Equal("normal", Fit.Choose(11000, false, 1080).Quality); Assert.Equal(0.77f, Fit.Choose(11000, false, 1080).Scale); Assert.Equal("low", Fit.Choose(3500, false, 1080).Quality); Assert.Equal("low", Fit.Choose(15000, true, 1080).Quality);
        Assert.Null(Fit.TooLittle("A card", 8192, 7000, false, 16000)); Assert.Contains("A card", Fit.TooLittle("A card", 1024, 900, false, 16000)); Assert.NotNull(Fit.TooLittle("A card", 8192, 500, false, 16000)); Assert.Contains("8 GB", Fit.TooLittle("A card", 8192, 7000, false, 3900));
    }
}
