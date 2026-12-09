using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;

namespace Dirtside.Gfx;

/// <summary>
/// GPU timestamps around the passes of one frame: <see cref="Begin"/>, then <see cref="Mark"/> after each pass.
/// After the frame's submit has finished, <see cref="Read"/> gives milliseconds per pass, measured on the GPU.
/// v0.2 (frames): one set of queries per frame slot (GpuContext.FramesInFlight); a slot is read when it comes round again, so the
/// times shown are two frames old.
/// </summary>
public sealed unsafe class GpuTimer : IDisposable
{
    private const int MaxMarks = 32;
    private readonly GpuContext _gpu;
    private readonly VkQueryPool[] _pools = new VkQueryPool[GpuContext.FramesInFlight];
    private readonly double _nanosecondsPerTick;
    private readonly List<string>[] _namesOf = [.. Enumerable.Range(0, GpuContext.FramesInFlight).Select(_ => new List<string>())];
    private List<string> _names; private VkQueryPool _pool;
    private long _last;
    /// <summary>Milliseconds the processor has spent writing each pass's commands, since the start.</summary>
    public Dictionary<string, double> Writing { get; } = [];

    public GpuTimer(GpuContext gpu)
    {
        _gpu = gpu;
        for (var i = 0; i < _pools.Length; i++)
            _pools[i] = gpu.Device.CreateQueryPool(
                new VkQueryPoolCreateInfo { QueryType = VkQueryType.Timestamp, QueryCount = MaxMarks + 1 }, null);
        (_names, _pool) = (_namesOf[0], _pools[0]);
        _nanosecondsPerTick = gpu.PhysicalDevice.GetProperties().Limits.TimestampPeriod;
    }

    /// <summary>Starts the queries of frame slot <paramref name="slot"/> (GpuContext.Slot).</summary>
    public void Begin(CommandBuffer commands, int slot)
    {
        (_names, _pool) = (_namesOf[slot], _pools[slot]);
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

    /// <summary>Per pass (name, ms) in recorded order, of the last frame recorded in <paramref name="slot"/>, which must have finished on the card;
    /// the frame total is the sum. Empty if the slot holds none.</summary>
    public (string Name, double Ms)[] Read(int slot)
    {
        var names = _namesOf[slot]; var pool = _pools[slot];
        if (names.Count == 0) return [];
        var count = names.Count + 1;
        var ticks = new ulong[count];
        fixed (ulong* p = ticks)
        {
            var result = _gpu.Device.GetQueryPoolResults(pool, 0, count,
                new ReadOnlySpan<byte>(p, count * sizeof(ulong)), new ByteSize64(sizeof(ulong)),
                VkQueryResultFlags._64Bit | VkQueryResultFlags.WaitBit);
            if (result != VkResult.Success)
                throw new InvalidOperationException($"Could not read GPU timestamps: {result}");
        }
        var passes = new (string, double)[names.Count];
        for (var i = 0; i < names.Count; i++)
            passes[i] = (names[i], (ticks[i + 1] - ticks[i]) * _nanosecondsPerTick / 1e6);
        return passes;
    }

    public void Dispose() { foreach (var p in _pools) if (!p.IsNull()) _gpu.Device.DestroyQueryPool(p, null); }
}
