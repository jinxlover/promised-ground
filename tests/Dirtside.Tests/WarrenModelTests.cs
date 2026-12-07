using Dirtside.Assets;
using Dirtside.Places;
using Dirtside.Sim.Battle;
using Xunit;

namespace Dirtside.Tests;

/// <summary>v0.1.2 (warrenart): the Warrens are drawn with their own models, both of each size and their ruins, as the rules choose their rooms (RoomFile.FileOf), and the
/// pieces drawn in and on them load (eggs and young whole and broken, our flag, the Hive's heart in its four states), each within the place budgets: three shrinking levels,
/// the near one under 25000 triangles. No graphics card, no game. Seen failing once (docs/reports/v012-warrenart.md).</summary>
public class WarrenModelTests
{
    private static readonly float[] Tiles = Enumerable.Repeat(1f, LayerCount()).ToArray();
    private static int LayerCount()
    {
        using var j = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetFolder.Find(), "textures", "places", "layers.json"))); return j.RootElement.GetProperty("layers"u8).GetArrayLength();
    }

    public static readonly string[] Pieces = ["warren_eggs", "warren_eggs_broken", "warren_young", "warren_young_broken", "our_flag", "hive_heart", "hive_heart_hurt", "hive_heart_torn", "hive_heart_dead"];

    /// <summary>What is missing or broken in dir: every Warren kind's two models and their ruins, the files its rooms name, and the pieces.</summary>
    public static List<string> Problems(string dir)
    {
        var bad = new List<string>(); bool Exists(string n) => File.Exists(Path.Combine(dir, n + ".place"));
        void Check(string n)
        {
            if (!Exists(n)) { bad.Add($"{n}: missing"); return; }
            try
            {
                var m = PlaceModel.Load(Path.Combine(dir, n + ".place"), Tiles);
                if (m.Levels.Count != 3 || m.Levels[0].Indices.Length / 3 >= 25000 || m.Levels[1].Indices.Length > m.Levels[0].Indices.Length || m.Levels[2].Indices.Length > m.Levels[1].Indices.Length) bad.Add($"{n}: its levels break the budget");
            }
            catch (AssetException) { bad.Add($"{n}: broken"); }
        }
        foreach (var kind in Dirtside.Sim.Battle.BattleData.Load().Buildings.Where(b => b.Does == Dirtside.Sim.Purpose.Warren).Select(b => b.Name))
            foreach (var number in (int[])[0, 1])
            {
                var file = RoomFile.FileOf(kind, number); Check(file);
                if (!kind.EndsWith("_ruin", StringComparison.Ordinal)) Check(file + "_ruin");
                if (number == 1 && !kind.EndsWith("_ruin", StringComparison.Ordinal) && PlaceFiles.SecondOf(kind, kind, Exists) != file) bad.Add($"{kind}: its second model is not drawn");
                foreach (var e in RoomFile.Of(file)?.Eggs ?? []) { Check(e.Piece); Check(e.Piece + "_broken"); }
            }
        foreach (var p in Pieces.Concat(RoomFile.Of("hive")?.Heart?.Pieces ?? [])) Check(p);
        return bad.Distinct().ToList();
    }

    [Fact]
    public void Every_warren_its_second_its_ruins_and_the_pieces_load_within_budget()
    {
        Assert.Equal([], Problems(Path.Combine(AssetFolder.Find(), "places")));
        var dir = Path.Combine(Path.GetTempPath(), $"warrens_{Guid.NewGuid():N}"); Directory.CreateDirectory(dir);
        try   // the check itself: the same files with one second model gone
        {
            foreach (var f in Directory.GetFiles(Path.Combine(AssetFolder.Find(), "places"), "*.place")) if (Path.GetFileName(f).StartsWith("warren_") || Path.GetFileName(f).StartsWith("hive_heart") || Path.GetFileName(f) == "our_flag.place") File.Copy(f, Path.Combine(dir, Path.GetFileName(f)));
            Assert.Equal([], Problems(dir)); File.Delete(Path.Combine(dir, "warren_mid_2.place")); Assert.Contains("warren_mid_2: missing", Problems(dir));
        }
        finally { Directory.Delete(dir, true); }
    }
}
