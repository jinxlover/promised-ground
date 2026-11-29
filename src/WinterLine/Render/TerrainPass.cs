using System.Numerics;
using System.Runtime.InteropServices;
using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using WinterLine.Gfx;
using WinterLine.Scene;

namespace WinterLine.Render;

/// <summary>Draws the terrain mesh into <see cref="SceneTargets"/> (call between Begin and End).</summary>
public sealed class TerrainPass : IDisposable
{
    /// <summary>Push constants shared with shaders/terrain.vert and terrain.frag.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct Push
    {
        public Matrix4x4 ViewProj;
        public Vector4 SunDirection;
        public Vector4 SunColour;
        public Vector4 SkyColour;
    }

    private readonly GpuContext _gpu;
    private readonly VkPipelineLayout _layout;
    private readonly VkPipeline _pipeline;
    private GpuBuffer _vertices;
    private GpuBuffer _indices;
    private int _indexCount;

    /// <summary>Toward the sun: low (18 degrees) from the upper left of the default view, so shadows fall to the lower right.</summary>
    public Vector3 SunDirection { get; set; } = Vector3.Normalize(new Vector3(-0.55f, 0.36f, -0.83f));
    public Vector3 SunColour { get; set; } = new(2.9f, 2.75f, 2.5f);
    public Vector3 SkyColour { get; set; } = new(0.42f, 0.48f, 0.6f);

    public int TriangleCount => _indexCount / 3;

    public TerrainPass(GpuContext gpu, Terrain terrain)
    {
        _gpu = gpu;
        _layout = gpu.Device.CreatePipelineLayout(
            [],
            [
                new VkPushConstantRange
                {
                    StageFlags = VkShaderStageFlags.VertexBit | VkShaderStageFlags.FragmentBit,
                    Offset = (ByteSize)0,
                    Size = ByteSize.Of<Push>(),
                },
            ],
            null);

        var stride = ByteSize.Of<TerrainVertex>();
        var vertexInput = new VertexInput(1, 3)
            .AddBinding(0, stride, VkVertexInputRate.Vertex)
            .AddAttribute(0, 0, VkFormat.R32G32B32SFloat, ByteSize.OffsetOf<TerrainVertex>(nameof(TerrainVertex.Position)))
            .AddAttribute(1, 0, VkFormat.R32G32B32SFloat, ByteSize.OffsetOf<TerrainVertex>(nameof(TerrainVertex.Normal)))
            .AddAttribute(2, 0, VkFormat.R32G32B32A32SFloat, ByteSize.OffsetOf<TerrainVertex>(nameof(TerrainVertex.Masks)));

        _pipeline = Pipelines.CreateGraphics(gpu, _layout, "terrain.vert", "terrain.frag", vertexInput,
            SceneTargets.ColorFormat, SceneTargets.DepthFormat, VkCullModeFlags.BackBit);

        (_vertices, _indices, _indexCount) = Upload(gpu, terrain);
    }

    /// <summary>Rebuilds the mesh after the terrain changed (for example after <see cref="Terrain.AddCrater"/>).</summary>
    public void Rebuild(Terrain terrain)
    {
        _gpu.Device.WaitIdle();
        _vertices.Dispose();
        _indices.Dispose();
        (_vertices, _indices, _indexCount) = Upload(_gpu, terrain);
    }

    public void Draw(CommandBuffer commands, Matrix4x4 viewProj)
    {
        commands.BindPipeline(VkPipelineBindPoint.Graphics, _pipeline);
        commands.PushConstants(_layout, VkShaderStageFlags.VertexBit | VkShaderStageFlags.FragmentBit, ByteSize.Zero,
            new Push
            {
                ViewProj = viewProj,
                SunDirection = new Vector4(Vector3.Normalize(SunDirection), 0f),
                SunColour = new Vector4(SunColour, 0f),
                SkyColour = new Vector4(SkyColour, 0f),
            });
        commands.BindVertexBuffers(0, [_vertices.Buffer], [new ByteSize64(0)]);
        commands.BindIndexBuffer(_indices.Buffer, new ByteSize64(0), VkIndexType.UInt32);
        commands.DrawIndexed(_indexCount, 1, 0, 0, 0);
    }

    private static (GpuBuffer, GpuBuffer, int) Upload(GpuContext gpu, Terrain terrain)
    {
        var mesh = TerrainMesh.Build(terrain);
        var vertices = GpuBuffer.CreateStatic<TerrainVertex>(gpu, mesh.Vertices, VkBufferUsageFlags.VertexBufferBit);
        try
        {
            var indices = GpuBuffer.CreateStatic<uint>(gpu, mesh.Indices, VkBufferUsageFlags.IndexBufferBit);
            return (vertices, indices, mesh.Indices.Length);
        }
        catch
        {
            vertices.Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        _vertices.Dispose();
        _indices.Dispose();
        _gpu.Device.DestroyPipeline(_pipeline, null);
        _gpu.Device.DestroyPipelineLayout(_layout, null);
    }
}
