using System.Reflection;
using System.Text.Json;
using Dirtside.Gfx;
using Dirtside.Play;

namespace Dirtside.Tests;

/// <summary>Build 4, the research track: the tree's cards never overlap, every research row has its icon in the sheet, and the interface shader (with the icons) still compiles.
/// Does-it-break checks only; no graphics card needed.</summary>
public class B4ResearchTreeTests
{
    private static string Root() { var d = new DirectoryInfo(AppContext.BaseDirectory); while (d is not null && !File.Exists(Path.Combine(d.FullName, "Dirtside.sln"))) d = d.Parent; return d!.FullName; }
    private static JsonElement[] Research() => [.. JsonDocument.Parse(File.ReadAllText(Path.Combine(Root(), "data", "battle", "war.json"))).RootElement.GetProperty("makes"u8).EnumerateArray().Where(m => m.GetProperty("made"u8).GetString() == "research")];

    private static void NoOverlap(IReadOnlyList<int[]> needs)
    {
        var at = ResearchLayout.Lay(needs); Assert.Equal(needs.Count, at.Length);
        for (var i = 0; i < at.Length; i++)
        {
            var a = ResearchLayout.Place(at[i]); Assert.True(a.X >= 0 && a.Y >= 0);
            foreach (var p in needs[i]) if (p >= 0 && p < at.Length && p != i) Assert.True(at[p].Col < at[i].Col || needs[p].Contains(i), $"card {i} is not right of what it needs ({p})");
            for (var j = i + 1; j < at.Length; j++)
            {
                var b = ResearchLayout.Place(at[j]); var apart = MathF.Abs(a.X - b.X) >= ResearchLayout.CardW || MathF.Abs(a.Y - b.Y) >= ResearchLayout.CardH; Assert.True(apart, $"cards {i} and {j} overlap");
            }
        }
    }

    /// <summary>The game's own tree, and a crowded made-up one with several prerequisites, a loop and a wrong number: no two cards overlap, and each lies right of what it needs.</summary>
    [Fact]
    public void TheLayoutNeverOverlapsCards()
    {
        var rows = Research(); var names = rows.Select(r => r.GetProperty("name"u8).GetString()!).ToList();
        NoOverlap([.. rows.Select(r => r.GetProperty("needs"u8).EnumerateArray().Select(n => names.IndexOf(n.GetString()!)).Where(k => k >= 0).ToArray())]);
        var crowd = new List<int[]>(); for (var i = 0; i < 60; i++) crowd.Add(i < 6 ? [] : [i % 6, (i * 7) % i, i / 3]); crowd.Add([61]); crowd.Add([60]); crowd.Add([99, -4]);
        NoOverlap(crowd);
    }

    /// <summary>Every research row in war.json names an icon, its needs are a list of research that exists, and the icon is in the sheet the game reads.</summary>
    [Fact]
    public void EveryResearchHasItsIconAndRealNeeds()
    {
        var rows = Research(); var names = rows.Select(r => r.GetProperty("name"u8).GetString()).ToHashSet(); Assert.NotEmpty(rows);
        var folder = Path.Combine(Root(), "assets", "ui", "icons"); Assert.True(File.Exists(Path.Combine(folder, "atlas.png")));
        var places = UiPass.ReadIconPlaces(File.ReadAllText(Path.Combine(folder, "atlas.json")));
        foreach (var r in rows)
        {
            var icon = r.GetProperty("icon"u8).GetString(); Assert.False(string.IsNullOrEmpty(icon)); Assert.True(places.ContainsKey(icon!), $"no icon {icon} in atlas.json");
            var uv = places[icon!]; Assert.True(uv.X >= 0 && uv.Y >= 0 && uv.Z <= 1 && uv.W <= 1 && uv.Z > uv.X && uv.W > uv.Y);
            Assert.Equal(JsonValueKind.Array, r.GetProperty("needs"u8).ValueKind); foreach (var n in r.GetProperty("needs"u8).EnumerateArray()) Assert.Contains(n.GetString(), names);
        }
    }

    [Fact]
    public void TheInterfaceShaderCompiles()
    {
        var spirv = typeof(ShaderLoader).GetMethod("Spirv", BindingFlags.NonPublic | BindingFlags.Static)!; object?[] args = ["ui.frag", null];
        var bytes = (byte[])spirv.Invoke(null, args)!; Assert.True(bytes.Length > 1000);
    }
}
