using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;

namespace Dirtside.Gfx;

/// <summary>
/// GPU timestamps around the passes of one frame: <see cref="Begin"/>, then <see cref="Mark"/> after each pass.
/// After the frame's submit has finished, <see cref="Read"/> gives milliseconds per pass, measured on the GPU.
/// </summary>
public sealed unsafe class GpuTimer : IDisposable
{
    private const int MaxMarks = 32;
    private readonly GpuContext _gpu;
    private readonly VkQueryPool _pool;
    private readonly double _nanosecondsPerTick;
    private readonly List<string> _names = [];
    private long _last;
    /// <summary>Milliseconds the processor has spent writing each pass's commands, since the start.</summary>
    public Dictionary<string, double> Writing { get; } = [];

    public GpuTimer(GpuContext gpu)
    {
        _gpu = gpu;
        _pool = gpu.Device.CreateQueryPool(
            new VkQueryPoolCreateInfo { QueryType = VkQueryType.Timestamp, QueryCount = MaxMarks + 1 }, null);
        _nanosecondsPerTick = gpu.PhysicalDevice.GetProperties().Limits.TimestampPeriod;
    }

    public void Begin(CommandBuffer commands)
    {
        _names.Clear(); _last = System.Diagnostics.Stopwatch.GetTimestamp();
        commands.ResetQueryPool(_pool, 0, MaxMarks + 1);
        commands.WriteTimestamp(VkPipelineStageFlags.TopOfPipeBit, _pool, 0);
    }

    public void Mark(CommandBuffer commands, string name)
    {
        if (_names.Count >= MaxMarks)
            return;
        _names.Add(name); Writing[name] = Writing.GetValueOrDefault(name) + System.Diagnostics.Stopwatch.GetElapsedTime(_last).TotalMilliseconds; _last = System.Diagnostics.Stopwatch.GetTimestamp();
        commands.WriteTimestamp(VkPipelineStageFlags.BottomOfPipeBit, _pool, _names.Count);
    }

    /// <summary>Per pass (name, ms) in recorded order; the frame total is the sum.</summary>
    public (string Name, double Ms)[] Read()
    {
        var count = _names.Count + 1;
        var ticks = new ulong[count];
        fixed (ulong* p = ticks)
        {
            var result = _gpu.Device.GetQueryPoolResults(_pool, 0, count,
                new ReadOnlySpan<byte>(p, count * sizeof(ulong)), new ByteSize64(sizeof(ulong)),
                VkQueryResultFlags._64Bit | VkQueryResultFlags.WaitBit);
            if (result != VkResult.Success)
                throw new InvalidOperationException($"Could not read GPU timestamps: {result}");
        }
        var passes = new (string, double)[_names.Count];
        for (var i = 0; i < _names.Count; i++)
            passes[i] = (_names[i], (ticks[i + 1] - ticks[i]) * _nanosecondsPerTick / 1e6);
        return passes;
    }

    public void Dispose() => _gpu.Device.DestroyQueryPool(_pool, null);
}
