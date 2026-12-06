using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Dirtside.Gfx;
using Dirtside.Liquid;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Tests;

/// <summary>Build 5, liquid-look W3: blood and bug juice in the picture. Crash and break checks only: the colours come from planet.json and a missing key stops loudly; the
/// liquid's shaders compile; the card's liquid pass builds its pipelines and records its flow with no tiles and with 1,024 tiles without allocating per frame.</summary>
public class B5LiquidLookTests
{
    [Fact]
    public void Colours_load_from_data_and_a_missing_key_fails_loudly()
    {
        var look = BattleData.Load().Look; Assert.NotNull(look.Liquid);
        var c = LiquidColours.From(look);
        Assert.True(c.Blood.X > 4 * c.Blood.Z && c.Blood.X > 4 * c.Blood.Y, "human blood is red");
        Assert.True(c.Juice.Z > c.Juice.Y * 2 && c.Juice.X > c.Juice.Y * 2 && c.Juice.W > 0.5f, "bug juice is purple and metallic");
        Assert.True(c.Film.X > 0, "bug juice shimmers");
        // A key left out of the file: the game stops and names it.
        var json = JsonNode.Parse(JsonSerializer.Serialize(look.Liquid, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }))!.AsObject(); json.Remove("juiceDeep");
        var cut = JsonSerializer.Deserialize<BattleData.LiquidLook>(json.ToJsonString(), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        var e = Assert.Throws<InvalidDataException>(() => LiquidColours.From(look with { Liquid = cut })); Assert.Contains("juiceDeep", e.Message);
        e = Assert.Throws<InvalidDataException>(() => LiquidColours.From(look with { Liquid = look.Liquid! with { Shimmer = null } })); Assert.Contains("shimmer", e.Message);
    }

    [Fact]
    public void The_liquid_shaders_compile()
    {
        var spirv = typeof(ShaderLoader).GetMethod("Spirv", BindingFlags.NonPublic | BindingFlags.Static)!;
        foreach (var name in new[] { "liquid_flow.comp", "liquid_surface.vert", "liquid_surface.frag", "ground.frag", "gore_stain.frag", "gore_drop.frag", "gore_web.frag", "gore_mist.frag", "gore_piece.frag", "gore_piece_own.frag", "crowd.frag" })
        {
            object?[] args = [name, null]; var bytes = (byte[])spirv.Invoke(null, args)!; Assert.True(bytes.Length > 500, name);
        }
    }

    /// <summary>Needs a graphics card (headless, nothing shown): run with tools/run.py --gpu.</summary>
    [Fact]
    public void The_liquid_pass_records_with_no_tiles_and_with_1024_without_allocating()
    {
        using var gpu = GpuContext.CreateHeadless(); using var frame = new Render.FrameLighting(gpu);
        var earth = new Earth(new Land(7)); using var liquid = new LiquidGpu(gpu, frame, earth);
        foreach (var tiles in new[] { 0, 1024 })
        {
            var rules = new Sim.Liquid(earth); rules.Rules = new BattleData.LiquidData();
            for (var t = 0; t < tiles; t++) for (var q = 0; q < 4; q++) rules.Pour((t % 32 - 16) * 32 + 8.5f + (q & 1) * 16, (t / 32 - 16) * 32 + 8.5f + (q >> 1) * 16, 100, (byte)(t + q & 1)); // every block of every tile
            typeof(Sim.Liquid).GetMethod("Step", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(rules, [0.2f, null]);
            Assert.True(tiles == 0 ? rules.Wet.Count == 0 : rules.Wet.Count >= 1000, $"{rules.Wet.Count} wet tiles");
            var seen = new LiquidSeen(); seen.Update(rules, null, 30); liquid.PlaceCoarse(-512, -512); seen.Write(liquid, true);
            Func<int, int, bool> wet = seen.Wet, watched = (_, _) => true; long allocated = 0;
            for (var f = 0; f < 40; f++)
            {
                var before = GC.GetAllocatedBytesForCurrentThread();
                liquid.Rules(rules.Rules, true, rules.Seconds, 0); seen.Write(liquid, false); liquid.Frame(new System.Numerics.Vector2(0, 0), new System.Numerics.Vector3(0, 40, -30), 1 / 60f, 0, 0, f / 60f, wet, watched);
                var mid = GC.GetAllocatedBytesForCurrentThread(); if (f >= 36) allocated += mid - before;
                gpu.SubmitAndWait(commands => { var a = GC.GetAllocatedBytesForCurrentThread(); liquid.RecordFlow(commands, default); if (f >= 36) allocated += GC.GetAllocatedBytesForCurrentThread() - a; });
            }
            Assert.Equal(0, allocated);
            if (tiles > 0) { Assert.True(liquid.Running == LiquidGpu.Slots, $"{liquid.Running} blocks flowing"); Assert.True(liquid.Drawn > 200, $"{liquid.Drawn} blocks drawn"); }
            else Assert.Equal(0, liquid.Drawn);
        }
    }
}
