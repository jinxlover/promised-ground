using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Brutal.VulkanApi.Vma;

namespace Dirtside.Gfx;

/// <summary>
/// v0.2 (frames): a buffer the processor writes while the card may still be drawing the last frame from it. The processor writes
/// <see cref="Data"/>, its own copy in the PC's memory, and says what it changed with <see cref="Flush(long, long)"/>; at the next submit
/// the changed bytes are copied into the slot's upload space and from there into <see cref="Buffer"/>, the card's, ahead of the frame's
/// own work (<see cref="GpuContext.SubmitFrame"/>). So the card never reads bytes the processor is writing, every frame sees exactly what
/// was written for it, and bytes not written keep what they held (as a mapped buffer did).
/// <see cref="Ensure"/> makes it larger; the old card buffer goes once the frames that may read it have finished (GpuContext.Later).
/// Re-pointing a descriptor at the new one waits for the card (DescriptorSets).
/// </summary>
public sealed unsafe class UploadBuffer : IDisposable
{
    private readonly GpuContext _gpu;
    private readonly VkBufferUsageFlags _usage;
    private VmaAllocation _allocation;
    /// <summary>The card's buffer (what descriptors and draws point at).</summary>
    public VkBuffer Buffer;
    /// <summary>The processor's copy: write here, then <see cref="Flush(long, long)"/> what changed.</summary>
    public byte* Data;
    public long Capacity;
    // Byte ranges changed since the last submit ([From, To)), merged where they touch; Pending: on the context's list.
    internal readonly int MostRanges;
    internal readonly long[] From, To;
    internal int Ranges, LastRange;
    internal bool Pending;

    /// <summary>Adds [from, to) to the changed ranges (under the context's lock).</summary>
    internal void Add(long from, long to)
    {
        if (Ranges > 0)
        {
            var l = LastRange; if (from <= To[l] + 256 && to >= From[l] - 256) { From[l] = Math.Min(From[l], from); To[l] = Math.Max(To[l], to); return; }
            if (MostRanges <= 64) for (var i = 0; i < Ranges; i++) if (from <= To[i] + 256 && to >= From[i] - 256) { From[i] = Math.Min(From[i], from); To[i] = Math.Max(To[i], to); LastRange = i; return; }
        }
        if (Ranges < MostRanges) { From[Ranges] = from; To[Ranges] = to; LastRange = Ranges++; return; }
        // Full: into the nearest range (more bytes copied, never fewer).
        var best = 0; var gap = long.MaxValue;
        for (var i = 0; i < Ranges; i++) { var g = Math.Max(From[i] - to, from - To[i]); if (g < gap) { gap = g; best = i; } }
        From[best] = Math.Min(From[best], from); To[best] = Math.Max(To[best], to); LastRange = best;
    }

    /// <param name="mostRanges">How many separate changed ranges are kept before they are merged (more: fewer bytes copied when many small
    /// pieces far apart change, as the liquid's tiles do).</param>
    /// <param name="file">v0.3.7 (pace, F19): filled in by the compiler with the maker's file and member, so the bytes each buffer sends can be told apart (<see cref="Name"/>).</param>
    public UploadBuffer(GpuContext gpu, VkBufferUsageFlags usage, int mostRanges = 32, [CallerFilePath] string file = "", [CallerMemberName] string member = "")
    {
        _gpu = gpu; _usage = usage | VkBufferUsageFlags.TransferDstBit; MostRanges = Math.Max(1, mostRanges); From = new long[MostRanges]; To = new long[MostRanges]; Name = $"{System.IO.Path.GetFileNameWithoutExtension(file)}.{member}";
    }

    /// <summary>A buffer of a fixed size, made now.</summary>
    public UploadBuffer(GpuContext gpu, long bytes, VkBufferUsageFlags usage, int mostRanges = 32, [CallerFilePath] string file = "", [CallerMemberName] string member = "") : this(gpu, usage, mostRanges, file, member) => Make(bytes);

    /// <summary>v0.3.7 (pace, F19): who made it ("CrowdPass..ctor"), for the bytes sent by buffer (measuring only).</summary>
    public string Name { get; }

    /// <summary>At least <paramref name="bytes"/> (rounded up to a power of two, at least 4 KB). True when a new card buffer was made (point
    /// descriptors at it again); its contents are then the processor's copy's only once written and flushed again.</summary>
    public bool Ensure(long bytes)
    {
        if (bytes <= Capacity && Data != null) return false;
        Make(Math.Max(4096L, (long)System.Numerics.BitOperations.RoundUpToPowerOf2((ulong)Math.Max(1, bytes))));
        return true;
    }

    private void Make(long size)
    {
        Dispose();
        var result = _gpu.Allocator.CreateBuffer(new VkBufferCreateInfo { Size = (ByteSize)size, Usage = _usage },
            new VmaAllocationCreateInfo { Usage = VmaMemoryUsage.AutoPreferDevice }, out Buffer, out _allocation, out VmaAllocationInfo _);
        if (result != VkResult.Success) throw new InvalidOperationException($"Could not create a buffer of {size} bytes: {result}");
        Data = (byte*)NativeMemory.AlignedAlloc((nuint)size, 64); new Span<byte>(Data, (int)Math.Min(size, int.MaxValue)).Clear(); Capacity = size;
    }

    /// <summary>Sorts the changed ranges and joins those that overlap or touch (a copy's regions must not overlap).</summary>
    internal void Tidy()
    {
        if (Ranges < 2) return;
        Array.Sort(From, To, 0, Ranges); var n = 0;
        for (var i = 1; i < Ranges; i++)
            if (From[i] <= To[n]) To[n] = Math.Max(To[n], To[i]);
            else { n++; From[n] = From[i]; To[n] = To[i]; }
        Ranges = n + 1;
    }

    /// <summary>The first <paramref name="bytes"/> changed.</summary>
    public void Flush(long bytes) => Flush(0, bytes);

    /// <summary><paramref name="bytes"/> from <paramref name="offset"/> changed: they go to the card at the next submit.</summary>
    public void Flush(long offset, long bytes)
    {
        if (Data == null) return;
        var end = Math.Min(Capacity, offset + bytes); offset = Math.Max(0, offset);
        if (end <= offset) return;
        _gpu.Pending.Mark(this, offset, end);
    }

    /// <summary>All of it changed.</summary>
    public void FlushAll() => Flush(0, Capacity);

    public void Dispose()
    {
        if (Data == null) return;
        _gpu.Pending.Forget(this); NativeMemory.AlignedFree(Data);
        var (gpu, buffer, allocation) = (_gpu, Buffer, _allocation); _gpu.Later(() => gpu.Allocator.DestroyBuffer(buffer, allocation)); // the card may still read it
        Data = null; Capacity = 0; Buffer = default;
    }
}

/// <summary>v0.2 (frames): the buffers changed since the last submit, and each slot's upload space (in the PC's memory, read by the card's
/// copy). Recorded by <see cref="GpuContext"/> into each submit's first command buffer.</summary>
internal sealed unsafe class Uploads : IDisposable
{
    private readonly GpuContext _gpu;
    private readonly object _lock = new();
    private readonly List<UploadBuffer> _changed = new(256);
    private readonly VkBuffer[] _space = new VkBuffer[GpuContext.FramesInFlight];
    private readonly VmaAllocation[] _spaceMemory = new VmaAllocation[GpuContext.FramesInFlight];
    private readonly byte*[] _spaceData = new byte*[GpuContext.FramesInFlight];
    private readonly long[] _spaceBytes = new long[GpuContext.FramesInFlight];
    private VkBufferCopy[] _copies = new VkBufferCopy[64];
    /// <summary>Bytes copied at the last submit (for the log).</summary>
    public long LastBytes { get; private set; }
    /// <summary>v0.3.7 (pace, F19): bytes sent by each maker of buffers (<see cref="UploadBuffer.Name"/>) since the start, and when <see cref="Top"/> was last asked. Measuring only;
    /// a name is added once, the first time its buffer sends.</summary>
    private readonly Dictionary<string, long> _sent = []; private readonly Dictionary<string, long> _sentWas = []; private long _framesWas;

    public Uploads(GpuContext gpu) => _gpu = gpu;

    public void Mark(UploadBuffer b, long from, long to)
    {
        lock (_lock)
        {
            if (!b.Pending) { b.Pending = true; b.Ranges = 0; _changed.Add(b); }
            b.Add(from, to);
        }
    }

    public void Forget(UploadBuffer b)
    {
        lock (_lock) { if (b.Pending) { b.Pending = false; _changed.Remove(b); } }
    }

    /// <summary>Records the copies for everything changed into <paramref name="commands"/> (begun and ended here), using
    /// <paramref name="slot"/>'s upload space, which the caller has made sure the card no longer reads. Always records the barrier that
    /// orders this submit's work after everything submitted before it.</summary>
    public void Record(CommandBuffer commands, int slot)
    {
        commands.Reset();
        commands.Begin(VkCommandBufferUsageFlags.OneTimeSubmitBit);
        // Whatever earlier submits did (the last frame still drawing, its reads of these buffers, its writes to images and the ray scene)
        // finishes before this submit starts: frames take turns on the card as before; only the processor runs ahead.
        Sync.Memory(commands, VkPipelineStageFlags.AllCommandsBit, VkPipelineStageFlags.AllCommandsBit,
            VkAccessFlags.MemoryWriteBit, VkAccessFlags.MemoryReadBit | VkAccessFlags.MemoryWriteBit);
        lock (_lock)
        {
            long total = 0;
            foreach (var b in _changed) b.Tidy();
            foreach (var b in _changed) for (var r = 0; r < b.Ranges; r++) total += (b.To[r] - b.From[r] + 15) & ~15L;
            LastBytes = total;
            if (total > 0)
            {
                Room(slot, total);
                long at = 0; var space = _spaceData[slot];
                foreach (var b in _changed)
                {
                    if (b.Ranges > _copies.Length) Array.Resize(ref _copies, Math.Max(b.Ranges, _copies.Length * 2));
                    for (var r = 0; r < b.Ranges; r++)
                    {
                        var n = b.To[r] - b.From[r];
                        Buffer.MemoryCopy(b.Data + b.From[r], space + at, n, n);
                        _copies[r] = new VkBufferCopy { SrcOffset = new ByteSize64((ulong)at), DstOffset = new ByteSize64((ulong)b.From[r]), Size = new ByteSize64((ulong)n) };
                        at += (n + 15) & ~15L;
                    }
                    if (b.Ranges > 0) commands.CopyBuffer(_space[slot], b.Buffer, new ReadOnlySpan<VkBufferCopy>(_copies, 0, b.Ranges));
                    long mine = 0; for (var r = 0; r < b.Ranges; r++) mine += b.To[r] - b.From[r]; if (mine > 0) CollectionsMarshal.GetValueRefOrAddDefault(_sent, b.Name, out _) += mine; // v0.3.7 (pace, F19)
                }
                var flushed = _gpu.Allocator.FlushAllocation(_spaceMemory[slot], ByteSize.Zero, (ByteSize)total);
                if (flushed != VkResult.Success) throw new InvalidOperationException($"Could not flush the upload space: {flushed}");
                Sync.Memory(commands, VkPipelineStageFlags.TransferBit, VkPipelineStageFlags.AllCommandsBit,
                    VkAccessFlags.TransferWriteBit, VkAccessFlags.MemoryReadBit | VkAccessFlags.MemoryWriteBit);
            }
            foreach (var b in _changed) { b.Pending = false; b.Ranges = 0; }
            _changed.Clear();
        }
        _gpu.RecordSoon(commands); // v0.3.11 (card): new models' buffers and ray meshes, after the copies they may read
        commands.End();
    }

    /// <summary>v0.3.7 (pace, F19): the <paramref name="most"/> makers of buffers that sent the most bytes since the last time this was asked, in MB a frame (frames: the card's count now).
    /// Made only when asked (the smoke script's state line).</summary>
    public string Top(int most, long frames)
    {
        lock (_lock)
        {
            var n = Math.Max(1, frames - _framesWas); _framesWas = frames; var list = new List<(string Name, long Bytes)>(_sent.Count);
            foreach (var (name, bytes) in _sent) { var d = bytes - _sentWas.GetValueOrDefault(name); if (d > 0) list.Add((name, d)); _sentWas[name] = bytes; }
            list.Sort((a, b) => b.Bytes.CompareTo(a.Bytes)); var all = 0L; foreach (var x in list) all += x.Bytes;
            return FormattableString.Invariant($"{all / (double)n / 1048576:F2} MB a frame over {n} frames: ") + string.Join(", ", list.Take(most).Select(x => FormattableString.Invariant($"{x.Name} {x.Bytes / (double)n / 1048576:F3}")));
        }
    }

    /// <summary>The slot's upload space holds at least <paramref name="bytes"/> (the card no longer reads it).</summary>
    private void Room(int slot, long bytes)
    {
        if (bytes <= _spaceBytes[slot]) return;
        Free(slot);
        var size = Math.Max(4L << 20, (long)System.Numerics.BitOperations.RoundUpToPowerOf2((ulong)bytes));
        var result = _gpu.Allocator.CreateBuffer(new VkBufferCreateInfo { Size = (ByteSize)size, Usage = VkBufferUsageFlags.TransferSrcBit },
            new VmaAllocationCreateInfo { Usage = VmaMemoryUsage.Auto, Flags = VmaAllocationCreateFlags.HostAccessSequentialWriteBit | VmaAllocationCreateFlags.MappedBit },
            out _space[slot], out _spaceMemory[slot], out var info);
        if (result != VkResult.Success) throw new InvalidOperationException($"Could not create the upload space of {size} bytes: {result}");
        _spaceData[slot] = (byte*)info.PMappedData; _spaceBytes[slot] = size;
    }

    /// <summary>After one-off work (loading): a slot's upload space grown past 16 MB goes back (the card no longer reads it).</summary>
    public void Trim(int slot) { if (_spaceBytes[slot] > 16L << 20) Free(slot); }

    private void Free(int slot)
    {
        if (_spaceBytes[slot] == 0) return;
        _gpu.Allocator.DestroyBuffer(_space[slot], _spaceMemory[slot]); _spaceBytes[slot] = 0; _spaceData[slot] = null;
    }

    public void Dispose() { for (var i = 0; i < GpuContext.FramesInFlight; i++) Free(i); }
}
