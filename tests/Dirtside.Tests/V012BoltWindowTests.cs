using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Dirtside.Effects;
using Dirtside.Gfx;
using Dirtside.Render;
using Dirtside.Sim.Battle;

namespace Dirtside.Tests;

/// <summary>v0.1.2 (lasers W2): crash and break checks for the bolts' picture only. The shaders the bolts touch compile (or the game stops at its first frame); the C# light
/// numbers and the bolt light structs match their GLSL twins (a mismatch moves every field after them); look.bolts loads with a colour for every weapon; the laser weapon models
/// and the spent cartridge load and carry their points. No graphics card needed.</summary>
public class V012BoltWindowTests
{
    private static string Repo() { var d = new DirectoryInfo(AppContext.BaseDirectory); while (d is not null && !File.Exists(Path.Combine(d.FullName, "Dirtside.sln"))) d = d.Parent; return d!.FullName; }
    private static string Glsl(string name) => File.ReadAllText(Path.Combine(Repo(), "src", "Dirtside", "shaders", name));

    [Theory]
    [InlineData("bolts.comp")] [InlineData("crowd.vert")] [InlineData("crowd.frag")] [InlineData("fx.comp")] [InlineData("volume.comp")] [InlineData("ground.frag")] [InlineData("place.frag")]
    [InlineData("taa.comp")] [InlineData("particle.comp")] [InlineData("fx.vert")] [InlineData("mesh.frag")]
    public void TheShadersTheBoltsTouchCompile(string name)
    {
        var spirv = typeof(ShaderLoader).GetMethod("Spirv", BindingFlags.NonPublic | BindingFlags.Static)!; object?[] args = [name, null];
        Assert.True(((byte[])spirv.Invoke(null, args)!).Length > 500);
    }

    [Fact]
    public void TheLightNumbersAndStructsMatchTheirGlslTwins()
    {
        var glsl = Glsl("lighting.glsl");
        Assert.Equal(FrameLighting.MaxPointLights, int.Parse(Regex.Match(glsl, @"#define MAX_POINT_LIGHTS (\d+)").Groups[1].Value));
        Assert.Equal(BoltLights.Cells, int.Parse(Regex.Match(glsl, @"#define BOLT_CELLS (\d+)").Groups[1].Value));
        // The light: three vec4s in this order, 48 bytes (std430).
        var light = Regex.Match(glsl, @"struct BoltLight \{([^}]*)\}").Groups[1].Value; Assert.Equal(["from", "to", "colour"], Regex.Matches(light, @"vec4 (\w+);").Select(m => m.Groups[1].Value));
        Assert.Equal(["From", "To", "Colour"], typeof(BoltLight).GetFields().Select(f => f.Name)); Assert.Equal(48, Marshal.SizeOf<BoltLight>());
        // The head: vec4, uvec4, vec4, vec4[5] = 128 bytes before the lights, field by field as the C# head lays them.
        var head = Regex.Match(glsl, @"buffer BoltLightBuffer\s*\{(.*?)BoltLight boltLights\[\];", RegexOptions.Singleline).Groups[1].Value;
        var glslBytes = Regex.Matches(head, @"^\s*(vec4|uvec4) \w+(\[(\d+)\])?;", RegexOptions.Multiline).Sum(m => 16 * (m.Groups[3].Success ? int.Parse(m.Groups[3].Value) : 1));
        Assert.Equal(Marshal.SizeOf<BoltLightHead>(), glslBytes); Assert.Equal(128, glslBytes);
        Assert.Equal(16 * 3 + 16 * FxBolts.Weapons, Marshal.SizeOf<BoltLightHead>());
        // The bolt record the draw reads: four vec4s, as FxBolts writes them.
        var bolt = Regex.Match(Glsl("bolts.comp"), @"struct Bolt \{([^}]*)\}").Groups[1].Value; Assert.Equal(4, Regex.Matches(bolt, @"vec4 \w+;").Count);
        Assert.Equal(64, Marshal.SizeOf(typeof(FxBolts).GetNestedType("Gpu", BindingFlags.NonPublic)!));
    }

    [Fact]
    public void LookBoltsLoadsWithAColourForEveryWeapon()
    {
        var look = BattleData.Load().Look.Bolts; Assert.NotNull(look); var by = look!.ByWeapon; Assert.NotNull(by);
        foreach (var c in (float[]?[])[by!.Rifle, by.Pistol, by.Gun, by.Marksman, by.Shortgun]) { Assert.NotNull(c); Assert.Equal(3, c!.Length); Assert.True(c.Max() > 0.2f); }
        for (var w = 0; w < FxBolts.Weapons; w++) Assert.True(FxBolts.ReachOf(w, look) > 0);
        Assert.Equal(FxBolts.Gun, FxBolts.WeaponOf(1)); Assert.Equal(FxBolts.Pistol, FxBolts.WeaponOf(14)); Assert.Equal(FxBolts.Shortgun, FxBolts.WeaponOf(13 | BattleSim.BoltLanded));
    }

    /// <summary>The five laser weapons and the first-person rifle load, carry today's points within 2 cm (the clips were made for them) and their muzzle socket; the spent
    /// cartridge the ground throws down loads with library materials only (the mesh pass would refuse it otherwise). Break: move a muzzle in build_lasers.py's MUZZLE.</summary>
    [Fact]
    public void TheLaserModelsLoadWithTheirPoints()
    {
        var models = Path.Combine(Repo(), "assets", "models");
        foreach (var (name, muzzle) in (ReadOnlySpan<(string, float)>)[("rifle", 0.66f), ("gun", 0.81f), ("marksman", 0.66f), ("shortgun", 0.66f), ("pistol", 0.41f), ("rifle_fp", 0.66f)])
        {
            var spec = Dirtside.Scene.WeaponSpec.Load(Path.Combine(models, $"weapon_laser_{name}.weapon.json")); var model = Dirtside.Assets.GlbLoader.Load(Path.Combine(models, spec.Model));
            Assert.True(model.Lods[0].Parts.Sum(p => p.Indices.Length) > 300, name); Assert.Equal(new System.Numerics.Vector3(0, muzzle, 0.018f), spec.Muzzle); Assert.InRange(model.BoundsMax.Y, muzzle - 0.02f, muzzle + 0.02f);
            Assert.True(System.Numerics.Vector3.Distance(spec.Points["grip_right"], new(0, 0, -0.05f)) <= 0.02f, name);
            Assert.True(System.Numerics.Vector3.Distance(spec.Points["grip_left"], new(0, 0.22f, -0.012f)) <= 0.021f, name);
            Assert.True(System.Numerics.Vector3.Distance(spec.Points["stock_end"], name == "pistol" ? new(0, -0.30f, 0) : new(0, -0.37f, 0.02f)) <= 0.02f, name);
        }
        var empty = Dirtside.Assets.GlbLoader.Load(Path.Combine(models, "spent_cartridge.glb"));
        Assert.All(empty.Materials, m => Assert.Contains(Dirtside.Render.MeshPass.LibraryName(m.Name), Dirtside.Render.MeshPass.MaterialLibrary));
    }
}
