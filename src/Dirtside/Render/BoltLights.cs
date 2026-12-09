using System.Numerics;
using System.Runtime.InteropServices;
using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Vma;
using Dirtside.Gfx;

namespace Dirtside.Render;

/// <summary>v0.1.2 (lasers W2, B16 3.2): one bolt light: a line light from <see cref="From"/> to <see cref="To"/> (xyz, picture place) that lights within <c>From.W</c> metres, colour
/// times brightness in <see cref="Colour"/>. std430; its GLSL twin is <c>struct BoltLight</c> in shaders/lighting.glsl (a test holds them together).</summary>
[StructLayout(LayoutKind.Sequential)]
public struct BoltLight { public Vector4 From, To, Colour; }

/// <summary>The head of the bolt light buffer (std430, binding 5 of set 0, before the lights): <see cref="Grid"/> xy the picture place of the grid's corner cell, z metres a cell,
/// w cells a side; Count, PerCell, InAir, InVolume: lights, most a cell, lights that glow in clear air, lights a volume step takes; <see cref="Air"/> x glow in the air now (day to night),
/// y how dark a burn on a body chars it (look.bolts.scorch), z the share of their light on surfaces (look.bolts.onSurfaces), w metres within which it grows no stronger (look.bolts.soft); <see cref="Rifle"/> to <see cref="Pistol"/>: each weapon's bolt colour (look.bolts.byWeapon; the burns glow in it);
/// v0.1.7: <see cref="More"/> x the share of their light that falls on smoke, dust and gas (look.bolts.inSmoke); y (v0.1.7 fixes) how wide their glow in the air spreads now, in reaches
/// (look.bolts.airWidth by day, nightAirWidth at night); v0.1.8 (night): z the most their glow in the air adds to a pixel and w the most their light gives smoke, dust and gas,
/// as shares of the picture's white (look.bolts.airMost, smokeMost; the shaders divide by the exposure).</summary>
[StructLayout(LayoutKind.Sequential)]
public struct BoltLightHead { public Vector4 Grid; public uint Count, PerCell, InAir, InVolume; public Vector4 Air; public Vector4 Rifle, Gun, Marksman, Shortgun, Pistol; public Vector4 More; }

/// <summary>
/// v0.1.2 (lasers W2, B16 3.2): the bolts' own light list, beside the frame's few point lights (which stay for lamps, fires and blasts). Each frame the effects give it up to
/// <see cref="MaxLights"/> line lights, nearest the camera first; it bins them into a grid of <see cref="Cells"/> x <see cref="Cells"/> squares of the ground round the camera
/// (a light goes into every square its reach touches, at most <c>perCell</c> a square, nearest first), and every lit pass (lighting.glsl), the volumes' march (volume.comp)
/// and the air's glow (hazed) read the square they are in. A grid on the ground rather than on the screen, so the volumes, compute passes and every render scale read the same.
/// Nothing allocated a frame. Set 0 bindings 5 (head and lights) and 6 (cells, then the lights of each cell).
/// </summary>
public sealed unsafe class BoltLights : IDisposable
{
    /// <summary>Squares a side of the grid; BOLT_CELLS in shaders/lighting.glsl must match (tested).</summary>
    public const int Cells = 128;
    /// <summary>Lights a frame at most; bolt lights beyond it are left out (the far ones).</summary>
    public const int MaxLights = 2048;
    /// <summary>Entries of the cells' light lists at most.</summary>
    public const int MaxIndices = 65536;

    private readonly GpuContext _gpu;
    private readonly VkBuffer _lights, _cells;
    private readonly VmaAllocation _lightsMemory, _cellsMemory;
    private readonly nint _lightsMapped, _cellsMapped;
    private readonly BoltLight[] _list = new BoltLight[MaxLights];
    private readonly uint[] _count = new uint[Cells * Cells], _start = new uint[Cells * Cells], _index = new uint[MaxIndices];
    private int _n; private Vector4 _rifle, _gun, _marksman, _shortgun, _pistol; private float _scorch = 0.6f, _surfaces = 0.4f, _soft = 1.5f, _inSmoke = 1, _airWidth = 1.5f, _airMost = 0.25f, _smokeMost = 2;

    /// <summary>The weapons' colours (rifle, gun, marksman's, short gun, pistol) and how dark a burn chars a body, for the burns on bodies (crowd.frag).
    /// v0.1.3 (look, #25/#27): <paramref name="surfaces"/>, the share of a bolt's light on surfaces, and <paramref name="soft"/>, metres within which it grows no stronger (lighting.glsl).</summary>
    public void Look(ReadOnlySpan<Vector3> colours, float scorch, float surfaces = 0.4f, float soft = 1.5f, float inSmoke = 1, float airWidth = 1.5f, float airMost = 0.25f, float smokeMost = 2)
    {
        _airMost = float.IsFinite(airMost) ? Math.Clamp(airMost, 0.001f, 100) : 0.25f; _smokeMost = float.IsFinite(smokeMost) ? Math.Clamp(smokeMost, 0.001f, 1000) : 2; // v0.1.8 (night): the caps
        _airWidth = float.IsFinite(airWidth) ? Math.Clamp(airWidth, 0.1f, 20) : 1.5f; // v0.1.7 fixes: how wide the glow in the air spreads, in reaches (day to night)
        _inSmoke = float.IsFinite(inSmoke) ? Math.Clamp(inSmoke, 0, 4) : 1; // v0.1.7: the share of their light on smoke, dust and gas
        if (colours.Length >= 5) (_rifle, _gun, _marksman, _shortgun, _pistol) = (new(colours[0], 0), new(colours[1], 0), new(colours[2], 0), new(colours[3], 0), new(colours[4], 0)); _scorch = scorch;
        _surfaces = float.IsFinite(surfaces) ? Math.Clamp(surfaces, 0, 4) : 0.4f; _soft = float.IsFinite(soft) ? Math.Clamp(soft, 0.1f, 10) : 1.5f;
    }

    public static long LightsBytes => sizeof(BoltLightHead) + (long)MaxLights * sizeof(BoltLight);
    public static long CellsBytes => (Cells * Cells + MaxIndices) * 4L;
    public VkBuffer LightsBuffer => _lights;
    public VkBuffer CellsBuffer => _cells;
    /// <summary>Lights given this frame (after <see cref="Begin"/>).</summary>
    public int Count => _n;
    /// <summary>Entries left out last frame because a square or the lists were full.</summary>
    public int LeftOut { get; private set; }

    public BoltLights(GpuContext gpu)
    {
        _gpu = gpu;
        (_lights, _lightsMemory, _lightsMapped) = Make(LightsBytes, "bolt lights");
        try { (_cells, _cellsMemory, _cellsMapped) = Make(CellsBytes, "bolt light cells"); } catch { _gpu.Allocator.DestroyBuffer(_lights, _lightsMemory); throw; }
        new Span<byte>((void*)_lightsMapped, (int)LightsBytes).Clear(); new Span<byte>((void*)_cellsMapped, (int)CellsBytes).Clear(); Flush();
    }

    private (VkBuffer, VmaAllocation, nint) Make(long bytes, string what)
    {
        if (_gpu.Allocator.CreateBuffer(new VkBufferCreateInfo { Size = (ByteSize)bytes, Usage = VkBufferUsageFlags.StorageBufferBit },
                new VmaAllocationCreateInfo { Usage = VmaMemoryUsage.Auto, Flags = VmaAllocationCreateFlags.HostAccessSequentialWriteBit | VmaAllocationCreateFlags.MappedBit },
                out var buffer, out var memory, out VmaAllocationInfo info) != VkResult.Success) throw new InvalidOperationException($"Could not create the {what} buffer.");
        return (buffer, memory, (nint)info.PMappedData);
    }

    /// <summary>A new frame: no lights yet.</summary>
    public void Begin() => _n = 0;

    /// <summary>A line light from a to b (picture place), lighting within <paramref name="reach"/> metres, <paramref name="colour"/> times brightness. Give the nearest first. False: full.
    /// <paramref name="ground"/> (v0.1.8 round 2): how far it lights surfaces (0: its whole reach).</summary>
    public bool Add(Vector3 a, Vector3 b, float reach, Vector3 colour, float ground = 0)
    {
        if (_n >= MaxLights || reach <= 0) return false; _list[_n++] = new BoltLight { From = new Vector4(a, reach), To = new Vector4(b, ground > 0 ? MathF.Min(ground, reach) : reach), Colour = new Vector4(colour, 0) }; return true; // v0.1.8 (round 2, item 8): To.W, its reach on surfaces
    }

    /// <summary>Bins this frame's lights round <paramref name="centre"/> (the camera) and writes them for the card. perCell: most lights a square; inAir, inVolume: lights the air's
    /// glow and a volume step take; air: the glow in clear air now.</summary>
    public void End(Vector3 centre, float cellMetres, int perCell, int inAir, int inVolume, float air)
    {
        cellMetres = MathF.Max(1, cellMetres); perCell = Math.Clamp(perCell, 1, 255); var half = Cells * cellMetres * 0.5f;
        float ox = MathF.Floor((centre.X - half) / cellMetres) * cellMetres, oz = MathF.Floor((centre.Z - half) / cellMetres) * cellMetres; LeftOut = 0;
        var head = new BoltLightHead { Grid = new Vector4(ox, oz, cellMetres, Cells), Count = (uint)_n, PerCell = (uint)perCell, InAir = (uint)Math.Min(inAir, _n), InVolume = (uint)inVolume, Air = new Vector4(air, _scorch, _surfaces, _soft),
            Rifle = _rifle, Gun = _gun, Marksman = _marksman, Shortgun = _shortgun, Pistol = _pistol, More = new Vector4(_inSmoke, _airWidth, _airMost, _smokeMost) };
        *(BoltLightHead*)_lightsMapped = head;
        if (_n == 0) { Flush(); return; } // the shaders read nothing past the count (the head still carries the colours the burns use)
        new Span<BoltLight>(_list, 0, _n).CopyTo(new Span<BoltLight>((byte*)_lightsMapped + sizeof(BoltLightHead), MaxLights));
        Array.Clear(_count);
        // Twice over the lights: first how many each square takes, then where its list starts, then the lists (nearest first, as given).
        for (var pass = 0; pass < 2; pass++)
        {
            if (pass == 1)
            {
                uint sum = 0; for (var c = 0; c < _count.Length; c++) { var n = Math.Min(_count[c], (uint)perCell); if (sum + n > MaxIndices) n = sum >= MaxIndices ? 0 : MaxIndices - sum; _start[c] = sum; sum += n; _count[c] = 0; }
            }
            for (var i = 0; i < _n; i++)
            {
                ref var l = ref _list[i]; var r = l.From.W; int x0 = Cell(MathF.Min(l.From.X, l.To.X) - r, ox), x1 = Cell(MathF.Max(l.From.X, l.To.X) + r, ox), z0 = Cell(MathF.Min(l.From.Z, l.To.Z) - r, oz), z1 = Cell(MathF.Max(l.From.Z, l.To.Z) + r, oz);
                if (x1 < 0 || z1 < 0 || x0 >= Cells || z0 >= Cells) continue; x0 = Math.Max(0, x0); z0 = Math.Max(0, z0); x1 = Math.Min(Cells - 1, x1); z1 = Math.Min(Cells - 1, z1);
                for (var z = z0; z <= z1; z++) for (var x = x0; x <= x1; x++)
                {
                    var c = z * Cells + x;
                    if (pass == 0) { _count[c]++; continue; }
                    var room = (c + 1 < _start.Length ? _start[c + 1] : (uint)MaxIndices) - _start[c]; if (_count[c] >= room || _count[c] >= perCell) { LeftOut++; continue; }
                    _index[_start[c] + _count[c]++] = (uint)i;
                }
            }
        }
        var cells = new Span<uint>((void*)_cellsMapped, Cells * Cells + MaxIndices); uint used = 0;
        for (var c = 0; c < Cells * Cells; c++) { cells[c] = _start[c] | Math.Min(_count[c], 255u) << 24; used = Math.Max(used, _start[c] + _count[c]); }
        _index.AsSpan(0, (int)used).CopyTo(cells[(Cells * Cells)..]);
        Flush();
        int Cell(float v, float o) => (int)MathF.Floor((v - o) / cellMetres);
    }

    private static readonly ByteSize VkWhole = new(unchecked((nuint)ulong.MaxValue));
    private void Flush() { _gpu.Allocator.FlushAllocation(_lightsMemory, ByteSize.Zero, VkWhole); _gpu.Allocator.FlushAllocation(_cellsMemory, ByteSize.Zero, VkWhole); }

    public void Dispose()
    {
        if (!_lights.IsNull()) _gpu.Allocator.DestroyBuffer(_lights, _lightsMemory);
        if (!_cells.IsNull()) _gpu.Allocator.DestroyBuffer(_cells, _cellsMemory);
    }
}
