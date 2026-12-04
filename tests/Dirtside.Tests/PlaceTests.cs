using Dirtside.Assets;
using Dirtside.Places;
using Xunit;

namespace Dirtside.Tests;

/// <summary>The places' files and the test bastion (no graphics card).</summary>
public class PlaceTests
{
    private static readonly float[] Tiles = Enumerable.Repeat(1f, 18).ToArray();
    private static string Folder => Path.Combine(AssetFolder.Find(), "places");

    [Fact]
    public void EveryPlaceLoadsWithThreeShrinkingLevels()
    {
        var files = Directory.GetFiles(Folder, "*.place"); Assert.True(files.Length >= 30);
        foreach (var f in files)
        {
            var m = PlaceModel.Load(f, Tiles); Assert.Equal(3, m.Levels.Count); Assert.Equal(Path.GetFileNameWithoutExtension(f), m.Name);
            for (var i = 0; i < 3; i++)
            {
                var l = m.Levels[i]; Assert.True(l.Indices.Length >= 6, f); Assert.True(i == 0 || l.Indices.Length <= m.Levels[i - 1].Indices.Length, f); Assert.InRange(l.StillIndices, 0, l.Indices.Length);
                Assert.All(l.Vertices, v => Assert.InRange(v.Part, 0, m.Parts.Count));
            }
            Assert.True(m.Levels[0].Indices.Length / 3 < 25000, f);
        }
    }

    [Fact]
    public void ABrokenFileSaysWhichOne()
    {
        var good = File.ReadAllBytes(Path.Combine(Folder, "machine_belt.place")); var p = Path.Combine(Path.GetTempPath(), $"broken_{Guid.NewGuid():N}.place");
        try { File.WriteAllBytes(p, good[..(good.Length / 2)]); Assert.Contains("broken_", Assert.Throws<AssetException>(() => PlaceModel.Load(p, Tiles)).Message); } finally { File.Delete(p); }
    }

    [Fact]
    public void TheTestBastionAndEveryStandInHaveModels()
    {
        Assert.All(TestBastion.Build().Kinds, k => Assert.True(PlaceModel.Exists(k), k));
        using var names = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(Folder, "names.json")));
        Assert.All(names.RootElement.GetProperty("stands").EnumerateObject(), n => Assert.True(PlaceModel.Exists(n.Value[0].GetString()!), n.Name));
    }
}
