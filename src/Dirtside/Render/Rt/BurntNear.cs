using System.Numerics;
using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Dirtside.Gfx;
using Dirtside.Gore;
using Dirtside.Sim;

namespace Dirtside.Render.Rt;

/// <summary>
/// v0.3.8 (light, G15): how burnt the ground is round where the camera looks, for the bounce rays (rt_ambient.comp ambGround): burnt ground throws almost no light
/// back. A small picture (<see cref="Side"/> squared, one byte a square of <see cref="Metres"/>), read from the war's own record of the soil (<see cref="Earth.Soil"/>, its
/// burnt share). It is refilled a few rows a frame (<see cref="RowsAFrame"/>) round the focus, snapped to <see cref="Snap"/> m, and sent whole to the card when a fill is
/// done, so the card never sees half of a fill. A new fill starts only when the snapped focus moved or the earth changed (its change count, as GroundTiles reads it),
/// and otherwise once every <see cref="Refresh"/> frames in case. 16 KB on the card. Allocates nothing after it is made.
/// </summary>
public sealed unsafe class BurntNear : IDisposable
{
    public const int Side = 128, RowsAFrame = 16, Refresh = 240;
    public const float Metres = 2f, Snap = 32f;

    private readonly GpuContext _gpu;
    private readonly byte[] _filling = new byte[Side * Side];
    private readonly LiveBuffer<byte> _send;
    private readonly VkBufferImageCopy[] _copy = new VkBufferImageCopy[1];
    private double _fillX, _fillZ; // the corner of the fill under way (map metres)
    private double _heldX = double.NaN, _heldZ = double.NaN; // the corner of the last fill finished
    private int _row = -1, _seen = -1, _idle;
    private bool _due;

    /// <summary>The picture (R8, ShaderReadOnlyOptimal outside <see cref="Record"/>).</summary>
    public GpuImage Image { get; }
    /// <summary>The corner of what the card holds, on the map (m); <see cref="Holds"/> false until the first fill is sent.</summary>
    public Vector2 Corner { get; private set; }
    public bool Holds { get; private set; }

    public BurntNear(GpuContext gpu)
    {
        _gpu = gpu;
        Image = new GpuImage(gpu, Side, Side, VkFormat.R8UNorm, VkImageUsageFlags.SampledBit | VkImageUsageFlags.TransferDstBit);
        _send = new LiveBuffer<byte>(gpu, Side * Side, VkBufferUsageFlags.TransferSrcBit);
        gpu.SubmitAndWait(c =>
        {
            Image.Transition(c, VkImageLayout.TransferDstOptimal, VkPipelineStageFlags.TopOfPipeBit, VkPipelineStageFlags.TransferBit, VkAccessFlags.None, VkAccessFlags.TransferWriteBit, discard: true);
            var clear = new VkClearColorValue { Float32 = new Brutal.Numerics.float4(0f, 0f, 0f, 0f) };
            c.ClearColorImage(Image.Image, VkImageLayout.TransferDstOptimal, &clear, [Image.FullRange]);
            Image.Transition(c, VkImageLayout.ShaderReadOnlyOptimal, VkPipelineStageFlags.TransferBit, VkPipelineStageFlags.ComputeShaderBit, VkAccessFlags.TransferWriteBit, VkAccessFlags.ShaderReadBit);
        });
        _copy[0] = new VkBufferImageCopy
        {
            ImageSubresource = new VkImageSubresourceLayers { AspectMask = VkImageAspectFlags.ColorBit, MipLevel = 0, BaseArrayLayer = 0, LayerCount = 1 },
            ImageExtent = new VkExtent3D { Width = Side, Height = Side, Depth = 1 },
        };
    }

    /// <summary>Each frame, before it is recorded (the rules stand still): a few more rows of the fill round <paramref name="focusX"/>, <paramref name="focusZ"/> (map m).</summary>
    public void Step(Earth earth, double focusX, double focusZ)
    {
        if (_row < 0)
        {
            // A new fill, centred on the focus snapped to Snap metres, so a camera that drifts doesn't start one every frame; none while the patch and the earth
            // stand as they were (the count is taken as the fill starts, so a change during it brings another).
            var fx = Math.Round(focusX / Snap) * Snap - Side * Metres * 0.5;
            var fz = Math.Round(focusZ / Snap) * Snap - Side * Metres * 0.5;
            var changes = earth.Changes.Count;
            if (fx == _heldX && fz == _heldZ && changes == _seen && ++_idle < Refresh) return;
            _idle = 0;
            _seen = changes;
            _fillX = fx;
            _fillZ = fz;
            _row = 0;
        }
        var end = Math.Min(_row + RowsAFrame, Side);
        for (var y = _row; y < end; y++)
        {
            var z = _fillZ + (y + 0.5) * Metres;
            for (var x = 0; x < Side; x++)
                _filling[y * Side + x] = (byte)Math.Clamp(earth.Soil(_fillX + (x + 0.5) * Metres, z).Z * 255f + 0.5f, 0f, 255f);
        }
        _row = end;
        if (_row < Side) return;
        _filling.CopyTo(_send.Span);
        _send.Flush();
        Corner = new Vector2((float)_fillX, (float)_fillZ);
        _heldX = _fillX;
        _heldZ = _fillZ;
        _due = true;
        _row = -1;
    }

    /// <summary>Recorded before the pass that reads it: sends a finished fill.</summary>
    public void Record(CommandBuffer commands)
    {
        if (!_due) return;
        _due = false;
        Image.Transition(commands, VkImageLayout.TransferDstOptimal, VkPipelineStageFlags.ComputeShaderBit, VkPipelineStageFlags.TransferBit, VkAccessFlags.ShaderReadBit, VkAccessFlags.TransferWriteBit);
        commands.CopyBufferToImage(_send.Buffer, Image.Image, VkImageLayout.TransferDstOptimal, _copy);
        Image.Transition(commands, VkImageLayout.ShaderReadOnlyOptimal, VkPipelineStageFlags.TransferBit, VkPipelineStageFlags.ComputeShaderBit, VkAccessFlags.TransferWriteBit, VkAccessFlags.ShaderReadBit);
        Holds = true;
    }

    public void Dispose()
    {
        _send?.Dispose();
        Image?.Dispose();
    }
}
