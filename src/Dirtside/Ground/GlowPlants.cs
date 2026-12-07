using System.Numerics;
using System.Runtime.InteropServices;
using Brutal.VulkanApi;
using Dirtside.Assets;
using Dirtside.Gfx;

namespace Dirtside.Ground;

/// <summary>
/// v0.1.2 (night W1, B4 3): the planet's glowing plants. Four species of our own (tools/blender/plants/build_glowplants.py): lantern caps, bell clusters, veil fronds and pool
/// rims. They stand only where the land is alive (<see cref="Living.At"/>), thickest on wet ground and banks, and never where the change maps say the ground was burnt, thrown,
/// dug or trodden: shelling, fire, tracks and feet kill them for good, with no list kept. Where they stand comes from the land alone, never from where the bugs are.
/// By day a dull lilac-grey fungus; at night their glow masks light soft blue-lilac (look plantGlow), breathing slowly. They cast no light.
/// Drawn by the graphics card per patch of ground like the stones (shaders/ground_plants.vert). <see cref="Grows"/> is the same rule in plain C#, for the checks.
/// </summary>
public static class GlowPlants
{
    /// <summary>The species, in the order the shader numbers them (i % 4).</summary>
    public static readonly string[] Species = ["lantern", "bells", "fronds", "rims"];
    /// <summary>A soil channel (bare earth, pressed flat, burnt, chalk) above this kills a plant (ground_plants.vert DEAD_SOIL).</summary>
    public const float DeadSoil = 0.06f;
    /// <summary>Levels of detail: near (glowplant_&lt;kind&gt;.glb LOD0), middle (its LOD1), far (glowplant_&lt;kind&gt;_far.glb).</summary>
    public const int Levels = 3;
    /// <summary>The model files the game opens (tools/release_needs.d/night.txt lists them).</summary>
    public static IEnumerable<string> Files() { foreach (var s in Species) { yield return $"glowplant_{s}.glb"; yield return $"glowplant_{s}_far.glb"; } }

    /// <summary>How likely a plant of <paramref name="species"/> stands at a spot, 0..1 (the shader compares it with the plant's own number). The same sum as ground_plants.vert.
    /// alive: <see cref="Living.At"/>; wet and shore: the land's kinds (wet 0..1; shore in metres, below 0 on land); road: 0 on a road; soil: the change maps' bare earth,
    /// pressed flat, burnt and chalk (0..1 each); trench: metres to a trench line; clump: 0..1, the noise that groups them; wetter: look.day.plantWet.</summary>
    public static float Grows(int species, float alive, float wet, float shore, float road, Vector4 soil, float trench, float clump, float wetter)
    {
        if (!(float.IsFinite(alive) && float.IsFinite(wet) && float.IsFinite(shore) && float.IsFinite(road) && float.IsFinite(trench) && float.IsFinite(clump) && float.IsFinite(wetter))) return 0;
        if (!(float.IsFinite(soil.X) && float.IsFinite(soil.Y) && float.IsFinite(soil.Z) && float.IsFinite(soil.W))) return 0;
        if (trench < TrenchTop + 0.4f) return 0; // in or at the lip of a trench: dug
        if (MathF.Max(MathF.Max(soil.X, soil.Y), MathF.Max(soil.Z, soil.W)) > DeadSoil) return 0; // burnt, thrown, dug or trodden: dead for good
        if (shore > -0.3f || road < 1.3f) return 0; // nothing grows in the water or on a road
        var bank = Smooth(-6, -0.5f, shore); var life = Smooth(0.55f, 0.85f, alive); var w = Math.Clamp(wet, 0, 1); wetter = MathF.Max(0, wetter);
        var kind = species switch { 0 => 1 - 0.5f * bank, 3 => MathF.Max(bank, w), _ => 1f };
        return Math.Clamp(life * kind * (0.3f + 0.7f * Math.Clamp(clump, 0, 1)) * (1 + wetter * MathF.Max(w, bank)) / (1 + wetter), 0, 1);
    }
    /// <summary>Earth.TopHalf (ground_common.glsl TRENCH_TOP).</summary>
    public const float TrenchTop = 0.86f;
    private static float Smooth(float a, float b, float v) { var t = Math.Clamp((v - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }

    /// <summary>One vertex of a plant model as the plant pipeline reads it (ground_plants.vert locations 0-2).</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct Vertex { public Vector3 Position; public Vector3 Normal; public Vector4 Colour; }

    /// <summary>Every species at every level of detail in one vertex and one index buffer.</summary>
    public sealed class Meshes : IDisposable
    {
        public GpuBuffer Vertices { get; } = null!; public GpuBuffer Indices { get; } = null!;
        /// <summary>By species * Levels + level: first index, index count and the vertex offset.</summary>
        public (int First, int Count, int VertexOffset)[] Parts { get; } = new (int, int, int)[4 * Levels];

        public Meshes(GpuContext gpu, string folder)
        {
            var vertices = new List<Vertex>(); var indices = new List<uint>();
            for (var s = 0; s < Species.Length; s++)
            {
                var near = GlbLoader.Load(Path.Combine(folder, $"glowplant_{Species[s]}.glb")); var far = GlbLoader.Load(Path.Combine(folder, $"glowplant_{Species[s]}_far.glb"));
                for (var level = 0; level < Levels; level++)
                {
                    var lod = level == 2 ? far.Lods[0] : near.Lods[Math.Min(level, near.Lods.Count - 1)]; int first = indices.Count, offset = vertices.Count;
                    foreach (var part in lod.Parts)
                    {
                        var at = (uint)(vertices.Count - offset); foreach (var v in part.Vertices) vertices.Add(new Vertex { Position = v.Position, Normal = v.Normal, Colour = v.Color });
                        foreach (var i in part.Indices) indices.Add(i + at);
                    }
                    Parts[s * Levels + level] = (first, indices.Count - first, offset);
                }
            }
            try { Vertices = GpuBuffer.CreateStatic<Vertex>(gpu, vertices.ToArray(), VkBufferUsageFlags.VertexBufferBit); Indices = GpuBuffer.CreateStatic<uint>(gpu, indices.ToArray(), VkBufferUsageFlags.IndexBufferBit); }
            catch { Dispose(); throw; }
        }

        public void Dispose() { Vertices?.Dispose(); Indices?.Dispose(); }
    }
}
