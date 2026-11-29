using System.Globalization;
using System.Text.RegularExpressions;
using WinterLine.Assets;
using WinterLine.Render;

namespace WinterLine.Tests;

public class GroundMaterialTests
{
    private static string ProjectFile(params string[] parts)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine([dir.FullName, .. parts]);
            if (File.Exists(candidate) || Directory.Exists(candidate))
                return candidate;
        }

        throw new FileNotFoundException(string.Join('/', parts));
    }

    [Fact]
    public void Every_ground_texture_exists_and_is_at_least_2048_px()
    {
        var folder = Path.Combine(ProjectFile("assets", "textures"));
        foreach (var set in TerrainPass.MaterialSets)
        foreach (var (file, _) in TerrainPass.MapsPerSet)
        {
            var image = TextureLoad.Decode(Path.Combine(folder, set, file));
            Assert.True(image.Width >= 2048 && image.Height >= 2048, $"{set}/{file} is {image.Width}x{image.Height}");
            Assert.Equal(image.Width * image.Height * 4, image.Rgba.Length);
        }

        Assert.Equal(15, TerrainPass.TextureCount);
    }

    [Fact]
    public void Shader_tile_sizes_give_at_least_256_texels_per_metre()
    {
        // The extreme view needs at least 256 texels per metre (task 3 brief); textures are 2048 px.
        var shader = File.ReadAllText(ProjectFile("src", "WinterLine", "shaders", "terrain.frag"));
        var tiles = Regex.Matches(shader, @"#define (TILE_\w+) ([0-9.]+)")
            .ToDictionary(m => m.Groups[1].Value, m => float.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture));

        Assert.True(tiles.Count >= 6, $"found only {tiles.Count} tile sizes");
        foreach (var (name, metres) in tiles)
            Assert.True(2048f / metres >= 256f, $"{name} = {metres} m gives {2048f / metres} texels per metre");

        // Every TILE_ constant is used, and the texture count in the shader matches the pass.
        foreach (var name in tiles.Keys)
            Assert.True(Regex.Matches(shader, $@"\b{name}\b").Count >= 2, $"{name} is never used");
        Assert.Contains($"sampler2D textures[{TerrainPass.TextureCount}]", shader);
    }

    [Theory]
    [InlineData("terrain.frag")]
    [InlineData("shadow.frag")] // shadows and the depth prepass must cut away exactly what the colour pass cuts away
    public void Shader_hides_trench_surfaces_with_the_same_margin_as_the_mesh_code(string file)
    {
        var shader = File.ReadAllText(ProjectFile("src", "WinterLine", "shaders", file));
        Assert.Contains($"? {Scene.TrenchMesh.HideMargin.ToString(CultureInfo.InvariantCulture)} : {Scene.TrenchMesh.WallHideMargin.ToString(CultureInfo.InvariantCulture)};", shader);
        Assert.Contains($"topHalf + {Scene.TrenchMesh.LipSlack.ToString(CultureInfo.InvariantCulture)})", shader);
    }

    [Fact]
    public void Shader_furrow_spacing_matches_the_terrain()
    {
        var shader = File.ReadAllText(ProjectFile("src", "WinterLine", "shaders", "terrain.frag"));
        var spacing = Regex.Match(shader, @"#define FURROW_SPACING ([0-9.]+)").Groups[1].Value;
        Assert.Equal(Scene.Terrain.FurrowSpacing, float.Parse(spacing, CultureInfo.InvariantCulture));
    }
}
