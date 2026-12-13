using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Brutal.VulkanApi.Vma;
using Dirtside.Assets;
using Dirtside.Gfx;
using Dirtside.Scene;

namespace Dirtside.Render;

[InlineArray(FrameLighting.MaxVolumes)]
public struct VolumeGpuArray { private VolumePass.VolumeGpu _e; }

/// <summary>
/// Explosions and smoke: <see cref="Instances"/> of resident <see cref="VolumeAsset"/>s, ray-marched each frame.
/// Per frame: <see cref="Prepare"/> picks frames (VolumeInstance.TryFrame), fills the volume table, the frame's
/// volume matrices and the blast point lights; <see cref="RecordLighting"/> builds each active volume's light grid
/// (volume_light.comp); <see cref="RecordComposite"/> marches (volume.comp) and composites over the HDR scene
/// (volume_composite.comp), before particles and TAA.
/// </summary>
public sealed unsafe class VolumePass : IVolumeEffect, IDisposable
{
    public const int MaxAssets = 16;

    /// <summary>Descriptor binding of asset slot <paramref name="slot"/> (1..4, then 12..23 after the pass's other bindings).</summary>
    public static int BindingOf(int slot) => slot < 4 ? 1 + slot : 8 + slot;

    [StructLayout(LayoutKind.Sequential)]
    public struct VolumeGpu
    {
        public Matrix4x4 WorldToUnit;
        public Vector4 Frames;
        public Vector4 Asset;
        public Vector4 Params;
        public Vector4 Box;
        public Vector4 Look;
        public Vector4 Tint; // rgb albedo multiplier, w glow multiplier
        public Vector4 BoundsMin; // xyz unit-box corner round all there is in the two frames, w seconds the detail noise has moved
        public Vector4 BoundsMax; // xyz the other corner, w step multiplier (old thin smoke needs fewer)
    }

    /// <summary>Volumes that come and go at any moment (the live battle), instead of <see cref="Instances"/>. Each keeps its slot for as
    /// long as it lives, so its light grid can be refreshed less often than every frame.</summary>
    public interface IFeed
    {
        /// <summary>Fills the slots in use (one bit each in <paramref name="inUse"/>); <paramref name="relight"/>: the slots whose light
        /// grid must be made this frame. Adds its own point lights to <paramref name="constants"/>.</summary>
        void Fill(in FrameInfo frame, VolumePass pass, Span<VolumeGpu> table, Span<Matrix4x4> toUnit, out uint inUse, out uint relight, ref FrameConstants constants);
    }
    public IFeed? Feed { get; set; }

    /// <summary>v0.3.8 (air, G14): the most cells one light grid uses (48 x 64 x 48, as many as every grid had before, so a full grid costs what it did).
    /// They are spread near-cubic over its box within its room (FrameLighting.LightX/Y/Z, 64 a side), so a flat cloud gets finer cells across and a
    /// tall one finer cells up; before, every box had 48 x 64 x 48 however it was shaped, and a flat cloud's cells were twice as wide as tall.</summary>
    public const int GridCells = 48 * 64 * 48;

    /// <summary>Cells each slot's light grid was last made with (x, y, z), kept until it is made again.</summary>
    private readonly Vector3[] _cells = new Vector3[FrameLighting.MaxVolumes];

    /// <summary>v0.3.8 (air, G14/G07): the cells of a light grid over a box <paramref name="size"/> metres: near-cubic, at most <see cref="GridCells"/>
    /// (an eighth of them at <paramref name="half"/> detail), no side past its room; a side that would be is held at it and the rest share what is left.
    /// Allocates nothing.</summary>
    public static Vector3 GridFor(Vector3 size, bool half)
    {
        Span<float> box = [MathF.Max(size.X, 0.01f), MathF.Max(size.Y, 0.01f), MathF.Max(size.Z, 0.01f)];
        Span<float> room = [FrameLighting.LightX, FrameLighting.LightY, FrameLighting.LightZ];
        Span<float> n = [0f, 0f, 0f]; // 0: not settled yet
        float budget = half ? GridCells / 8f : GridCells;
        for (var round = 0; round < 3; round++)
        {
            float volume = 1f, left = budget; var free = 0;
            for (var a = 0; a < 3; a++)
                if (n[a] == 0f) { volume *= box[a]; free++; }
                else left /= n[a];
            if (free == 0) break;
            var cell = MathF.Pow(volume / MathF.Max(left, 1f), 1f / free);
            var held = false;
            for (var a = 0; a < 3; a++)
                if (n[a] == 0f && box[a] / cell > room[a]) { n[a] = room[a]; held = true; }
            if (held) continue;
            for (var a = 0; a < 3; a++)
                if (n[a] == 0f) n[a] = box[a] / cell;
            break;
        }
        for (var a = 0; a < 3; a++)
            n[a] = Math.Clamp(MathF.Round(n[a]), 4f, room[a]);
        return new Vector3(n[0], n[1], n[2]);
    }

    /// <summary>Screen tiles (pixels a side) that list which volumes they can see.</summary>
    private const int Tile = 16;
    private readonly int _tilesX, _tilesY;
    private readonly uint[] _tiles = [];
    private readonly UploadBuffer _tileUp = null!; // v0.2 (frames): copied to the card at the submit
    private VkBuffer _tileBuffer => _tileUp.Buffer;
    private nint _tileMapped => (nint)_tileUp.Data;
    private VolumeGpuArray _staging;
    private uint _inUse, _relight;

    [StructLayout(LayoutKind.Sequential)]
    private struct Push { public Vector4 Params; /* v0.3.8 (speed back, air G): volume_light.comp only, the unit-box corners round all the density of the slot's two frames (VolumeAsset.Occupied) */ public Vector4 Lo, Hi; }

    private readonly GpuContext _gpu;
    private readonly FrameLighting _frame;
    private readonly SceneTargets _scene;
    private readonly List<VolumeAsset> _assets = [];
    private readonly Dictionary<string, int> _assetSlots = [];
    private readonly GpuVolume _noise = null!;
    /// <summary>v0.3.11 (card): where every asset's frames hold nothing (<see cref="VolumeBlocks"/>), for the march: one buffer, about 1/32 of the voxels' bytes.</summary>
    private readonly GpuBuffer _blocks = null!;
    private readonly GpuImage _marchColour = null!, _marchDepth = null!;
    /// <summary>The smoke as it was put over the picture last frame (rgb light, a what shows through) and the scene depth under it, full size, two used in
    /// turn: the march fills a quarter of the pixels a frame (Divisor 2) and the rest come from here, followed to where they are now.</summary>
    private readonly GpuImage[] _history = new GpuImage[2], _historyDepth = new GpuImage[2];
    private int _turn, _lastComposite = int.MinValue;
    private readonly VkSampler _assetSampler, _noiseSampler, _depthSampler, _historySampler;
    private readonly UploadBuffer _tableUp = null!; // v0.2 (frames): copied to the card at the submit
    private VkBuffer _table => _tableUp.Buffer;
    private nint _tableMapped => (nint)_tableUp.Data;
    private readonly DescriptorSets _sets = null!;
    private readonly VkPipelineLayout _layout;
    private readonly VkPipeline _light, _march, _composite;
    private int _active;

    /// <summary>March resolution divisor: 1 = every pixel, 2 = a quarter of the pixels, upsampled by depth. May rise between frames, not
    /// fall below what the pass was made with.</summary>
    public int Divisor { get => _divisor; set => _divisor = Math.Clamp(value, _leastDivisor, 4); }
    private int _divisor;
    private readonly int _leastDivisor;
    /// <summary>Ray step multiplier (1 = 11 cm near the camera).</summary>
    public float StepScale { get; set; } = 1f;
    public List<VolumeInstance> Instances { get; } = [];
    public IReadOnlyList<VolumeAsset> Assets => _assets;
    /// <summary>Volumes drawn in the last prepared frame.</summary>
    public int ActiveCount => BitOperations.PopCount(_inUse);
    /// <summary>The tiling detail noise (4 billow channels), for other effects' shaders.</summary>
    public GpuVolume Noise => _noise;
    public VkSampler NoiseSampler => _noiseSampler;
    public int SlotOf(string asset) => _assetSlots[asset];
    /// <summary>GPU memory held by the volume pass (assets, noise, march images, table), in bytes.</summary>
    public long Bytes { get; }

    /// <param name="assets">Up to <see cref="MaxAssets"/> sequences. Each is read when it is its turn (the next one or two while this one goes to the card), so they are never all in memory.</param>
    public VolumePass(GpuContext gpu, FrameLighting frame, SceneTargets scene,
        IReadOnlyList<(string Name, string Path, Func<VolumeSequence> Read)> assets, int divisor = 1, Action? after = null)
    {
        if (assets.Count is < 1 or > MaxAssets)
            throw new ArgumentException($"The volume pass takes 1 to {MaxAssets} assets, not {assets.Count}.", nameof(assets));
        _gpu = gpu;
        _frame = frame;
        _scene = scene;
        _leastDivisor = Math.Clamp(divisor, 1, 4);
        Divisor = _leastDivisor;
        _tilesX = (scene.Width + Tile - 1) / Tile;
        _tilesY = (scene.Height + Tile - 1) / Tile;
        _tiles = new uint[_tilesX * _tilesY];
        var device = gpu.Device;
        try
        {
            const int Ahead = 3;
            var reading = new Queue<Task<VolumeSequence>>();
            var begun = 0;
            foreach (var (name, path, _) in assets)
            {
                for (; begun < assets.Count && reading.Count < Ahead; begun++)
                    reading.Enqueue(Task.Run(assets[begun].Read));
                _assetSlots[name] = _assets.Count;
                _assets.Add(new VolumeAsset(gpu, name, path, reading.Dequeue().GetAwaiter().GetResult()));
                after?.Invoke();
            }

            _noise = new GpuVolume(gpu, VolumeNoise.Size, VolumeNoise.Size, VolumeNoise.Size, VkFormat.R8G8B8A8UNorm,
                VkImageUsageFlags.SampledBit | VkImageUsageFlags.TransferDstBit);
            var noise = VolumeNoise.Generate();
            UploadNoise(noise);
            _blocks = UploadBlocks(noise);

            int mw = (scene.Width + Divisor - 1) / Divisor, mh = (scene.Height + Divisor - 1) / Divisor;
            var usage = VkImageUsageFlags.StorageBit | VkImageUsageFlags.SampledBit;
            _marchColour = new GpuImage(gpu, mw, mh, VkFormat.R16G16B16A16SFloat, usage);
            _marchDepth = new GpuImage(gpu, mw, mh, VkFormat.R32G32B32A32SFloat, usage);
            for (var i = 0; i < 2; i++)
            {
                _history[i] = new GpuImage(gpu, scene.Width, scene.Height, VkFormat.R16G16B16A16SFloat, usage);
                _historyDepth[i] = new GpuImage(gpu, scene.Width, scene.Height, VkFormat.R32SFloat, usage);
            }
            gpu.SubmitAndWait(c =>
            {
                foreach (var image in new[] { _marchColour, _marchDepth, _history[0], _history[1], _historyDepth[0], _historyDepth[1] })
                    image.Transition(c, VkImageLayout.General, VkPipelineStageFlags.TopOfPipeBit,
                        VkPipelineStageFlags.ComputeShaderBit, VkAccessFlags.None, VkAccessFlags.ShaderWriteBit);
            });

            _assetSampler = device.CreateSampler(new VkSamplerCreateInfo
            {
                MagFilter = VkFilter.Linear, MinFilter = VkFilter.Linear, MipmapMode = VkSamplerMipmapMode.Linear,
                AddressModeU = VkSamplerAddressMode.ClampToEdge, AddressModeV = VkSamplerAddressMode.ClampToEdge,
                AddressModeW = VkSamplerAddressMode.ClampToEdge, MaxLod = VolumeAsset.MipCount - 1,
            }, null);
            _noiseSampler = device.CreateSampler(new VkSamplerCreateInfo
            {
                MagFilter = VkFilter.Linear, MinFilter = VkFilter.Linear, MipmapMode = VkSamplerMipmapMode.Nearest,
                AddressModeU = VkSamplerAddressMode.Repeat, AddressModeV = VkSamplerAddressMode.Repeat,
                AddressModeW = VkSamplerAddressMode.Repeat, MaxLod = 0f,
            }, null);
            _depthSampler = Sync.CreateSampler(gpu, VkFilter.Nearest);
            _historySampler = Sync.CreateSampler(gpu, VkFilter.Linear);

            var tableSize = ByteSize.Of<VolumeGpuArray>();
            _tableUp = new UploadBuffer(gpu, (long)tableSize, VkBufferUsageFlags.UniformBufferBit);

            _sets = new DescriptorSets(gpu,
            [
                new Binding(VkDescriptorType.UniformBuffer),
                new Binding(VkDescriptorType.CombinedImageSampler), new Binding(VkDescriptorType.CombinedImageSampler),
                new Binding(VkDescriptorType.CombinedImageSampler), new Binding(VkDescriptorType.CombinedImageSampler),
                new Binding(VkDescriptorType.CombinedImageSampler),
                new Binding(VkDescriptorType.StorageImage),
                new Binding(VkDescriptorType.CombinedImageSampler),
                new Binding(VkDescriptorType.StorageImage), new Binding(VkDescriptorType.StorageImage),
                new Binding(VkDescriptorType.StorageImage), new Binding(VkDescriptorType.StorageImage),
                .. Enumerable.Range(0, MaxAssets - 4).Select(_ => new Binding(VkDescriptorType.CombinedImageSampler)),
                new Binding(VkDescriptorType.StorageBuffer),
                // 25 last frame's smoke (sampled), 26 this frame's (written), 27 last frame's depth under it, 28 this frame's.
                new Binding(VkDescriptorType.CombinedImageSampler), new Binding(VkDescriptorType.StorageImage),
                new Binding(VkDescriptorType.StorageImage), new Binding(VkDescriptorType.StorageImage),
                new Binding(VkDescriptorType.StorageBuffer), // 29 v0.3.11 (card): where the assets hold nothing
            ], 2);
            var tileBytes = (ByteSize)(_tiles.Length * 4);
            _tileUp = new UploadBuffer(gpu, (long)tileBytes, VkBufferUsageFlags.StorageBufferBit);
            // Set t writes history t and reads history 1 - t; everything else is the same in both.
            for (var t = 0; t < 2; t++)
            {
                _sets.WriteBuffer(t, 12 + MaxAssets - 4, VkDescriptorType.StorageBuffer, _tileBuffer, new ByteSize64((ulong)(_tiles.Length * 4)));
                _sets.WriteUniform(t, 0, _table, new ByteSize64((ulong)(long)tableSize));
                for (var s = 0; s < MaxAssets; s++)
                    _sets.WriteSampled(t, BindingOf(s), _assets[Math.Min(s, _assets.Count - 1)].Volume.View, _assetSampler,
                        VkImageLayout.ShaderReadOnlyOptimal);
                _sets.WriteSampled(t, 5, _noise.View, _noiseSampler, VkImageLayout.ShaderReadOnlyOptimal);
                _sets.WriteStorage(t, 6, frame.VolumeLight.View);
                _sets.WriteSampled(t, 7, scene.DepthView, _depthSampler, SceneTargets.DepthReadLayout);
                _sets.WriteStorage(t, 8, _marchColour.View);
                _sets.WriteStorage(t, 9, _marchDepth.View);
                _sets.WriteStorage(t, 10, scene.ColorView);
                _sets.WriteStorage(t, 11, scene.VolumeDepth.View);
                _sets.WriteSampled(t, 25, _history[1 - t].View, _historySampler, VkImageLayout.General);
                _sets.WriteStorage(t, 26, _history[t].View);
                _sets.WriteStorage(t, 27, _historyDepth[1 - t].View);
                _sets.WriteStorage(t, 28, _historyDepth[t].View);
                _sets.WriteBuffer(t, 29, VkDescriptorType.StorageBuffer, _blocks.Buffer, new ByteSize64((ulong)_blocks.Size.Value));
            }

            var push = new VkPushConstantRange { StageFlags = VkShaderStageFlags.ComputeBit, Offset = (ByteSize)0, Size = ByteSize.Of<Push>() };
            _layout = device.CreatePipelineLayout([frame.Layout, _sets.Layout], [push], null);
            _light = Pipelines.CreateCompute(gpu, _layout, "volume_light.comp");
            _march = Pipelines.CreateCompute(gpu, _layout, "volume.comp");
            _composite = Pipelines.CreateCompute(gpu, _layout, "volume_composite.comp");

            Bytes = _assets.Sum(a => a.Bytes) + _noise.Bytes + (long)_blocks.Size.Value + (long)mw * mh * (8 + 16) + 2L * scene.Width * scene.Height * (8 + 4) + (long)tableSize.Value;
        }
        catch
        {
            Dispose(); // a missing shader or a bad asset: free what was made
            throw;
        }
    }

    public VolumeAsset AssetFor(VolumeInstance instance) =>
        _assetSlots.TryGetValue(instance.Asset, out var slot)
            ? _assets[slot]
            : throw new ArgumentException($"No volume asset named '{instance.Asset}' is loaded.", nameof(instance));

    /// <summary>v0.3.11 (card): the buffer the march skips clear air by: what the detail noise reaches (no read of it is above its largest texel), where each slot's blocks start
    /// and how many along each side, then every asset's blocks.</summary>
    private GpuBuffer UploadBlocks(byte[] noise)
    {
        byte g = 0, b = 0;
        for (var i = 0; i < noise.Length; i += 4) { g = Math.Max(g, noise[i + 1]); b = Math.Max(b, noise[i + 2]); }
        var parts = _assets.Select(a => a.TakeBlocks()).ToArray();
        var all = new uint[VolumeBlocks.Head + parts.Sum(p => p.Length)];
        all[0] = BitConverter.SingleToUInt32Bits(g / 255f); all[1] = BitConverter.SingleToUInt32Bits(Math.Max(g, b) / 255f);
        var at = 0;
        for (var s = 0; s < parts.Length; s++)
        {
            var a = _assets[s]; var head = 4 + s * 4;
            (all[head], all[head + 1], all[head + 2], all[head + 3]) = ((uint)at, (uint)(a.DimX / VolumeBlocks.Side), (uint)(a.DimY / VolumeBlocks.Side), (uint)(a.DimZ / VolumeBlocks.Side));
            parts[s].CopyTo(all, VolumeBlocks.Head + at); at += parts[s].Length;
        }
        var buffer = GpuBuffer.CreateStatic<uint>(_gpu, all, VkBufferUsageFlags.StorageBufferBit);
        _gpu.SubmitAndWait(c => Sync.Memory(c, VkPipelineStageFlags.TransferBit, VkPipelineStageFlags.ComputeShaderBit, VkAccessFlags.TransferWriteBit, VkAccessFlags.ShaderReadBit));
        return buffer;
    }

    private void UploadNoise(byte[] data)
    {
        var size = (ByteSize)data.Length;
        var result = _gpu.Allocator.CreateBuffer(
            new VkBufferCreateInfo { Size = size, Usage = VkBufferUsageFlags.TransferSrcBit },
            new VmaAllocationCreateInfo
            {
                Usage = VmaMemoryUsage.Auto,
                Flags = VmaAllocationCreateFlags.HostAccessSequentialWriteBit | VmaAllocationCreateFlags.MappedBit,
            },
            out var staging, out var stagingAllocation, out var info);
        if (result != VkResult.Success)
            throw new InvalidOperationException($"Could not create the noise staging buffer: {result}");
        try
        {
            data.CopyTo(new Span<byte>((void*)info.PMappedData, data.Length));
            _gpu.Allocator.FlushAllocation(stagingAllocation, ByteSize.Zero, size);
            _gpu.SubmitAndWait(c =>
            {
                _noise.Transition(c, VkImageLayout.TransferDstOptimal, VkPipelineStageFlags.TopOfPipeBit,
                    VkPipelineStageFlags.TransferBit, VkAccessFlags.None, VkAccessFlags.TransferWriteBit);
                c.CopyBufferToImage(staging, _noise.Image, VkImageLayout.TransferDstOptimal,
                [
                    new VkBufferImageCopy
                    {
                        ImageSubresource = GpuVolume.Range(0, 1).ToLayers(),
                        ImageExtent = new VkExtent3D { Width = _noise.Width, Height = _noise.Height, Depth = _noise.Depth },
                    },
                ]);
                _noise.Transition(c, VkImageLayout.ShaderReadOnlyOptimal, VkPipelineStageFlags.TransferBit,
                    VkPipelineStageFlags.ComputeShaderBit, VkAccessFlags.TransferWriteBit, VkAccessFlags.ShaderReadBit);
            });
        }
        finally
        {
            _gpu.Allocator.DestroyBuffer(staging, stagingAllocation);
        }
    }

    /// <summary>Brightness of a blast's fire light over its life, 0..1 of the asset's brightest frame, with flicker.</summary>
    public static float Flicker(float time, int seed)
    {
        var s = seed * 1.618f;
        var f = 0.55f * MathF.Sin(time * 23.0f + s) + 0.3f * MathF.Sin(time * 41.7f + 2.1f * s) + 0.15f * MathF.Sin(time * 67.3f + 0.7f * s);
        return 0.86f + 0.14f * f;
    }

    public void Prepare(in FrameInfo frame, ref FrameConstants constants)
    {
        ref var table = ref _staging;
        if (Feed is { } feed)
        {
            feed.Fill(frame, this, table, constants.VolumeToUnit, out _inUse, out _relight, ref constants);
            _active = 32 - BitOperations.LeadingZeroCount(_inUse);
            FinishPrepare(frame, ref constants);
            return;
        }
        var lights = new List<(float Power, Vector3 Position, float Radius, Vector3 Colour)>();
        _active = 0;
        foreach (var instance in Instances)
        {
            if (_active >= FrameLighting.MaxVolumes)
                break;
            var asset = AssetFor(instance);
            if (!instance.TryFrame(frame.Time, asset.FrameCount, asset.Fps, out var a, out var b, out var blend, out var fade))
                continue;
            var toUnit = instance.WorldToUnit(asset.BoxMetres);
            var age = instance.Age(frame.Time, asset.Life);
            var lookAge = instance.LookAge ?? age;
            var flicker = Flicker(frame.Time, instance.Seed);
            var kind = instance.Kind ?? (asset.Burns ? 0f : 1f);
            table[_active] = new VolumeGpu
            {
                WorldToUnit = toUnit,
                Frames = new Vector4(a, b, blend, fade),
                Asset = new Vector4(asset.Packed(_assetSlots[instance.Asset]), asset.Stacked, asset.DimZ, asset.DensityMax),
                Params = new Vector4(asset.TemperatureMax, lookAge, instance.Seed, instance.Scale),
                Box = new Vector4(asset.BoxMetres * instance.Scale, asset.VoxelMetres * instance.Scale),
                Look = new Vector4(kind, age / asset.Life, flicker, 1f / instance.Scale),
                Tint = new Vector4(instance.Tint, instance.Glow),
                BoundsMin = new Vector4(Vector3.Min(asset.Bounds[a].Min, asset.Bounds[b].Min), lookAge),
                BoundsMax = new Vector4(Vector3.Max(asset.Bounds[a].Max, asset.Bounds[b].Max), 1f),
            };
            constants.VolumeToUnit[_active] = toUnit;
            _active++;

            if (asset.Burns)
            {
                var peak = asset.Emission.Max();
                var e = (asset.Emission[a] * (1f - blend) + asset.Emission[b] * blend) / MathF.Max(peak, 1e-6f);
                if (e > 0.003f && instance.Glow > 0f && instance.LightGain > 0f)
                {
                    Matrix4x4.Invert(toUnit, out var toWorld);
                    var centre = Vector3.Lerp(asset.HotCentre[a], asset.HotCentre[b], blend);
                    var position = Vector3.Transform(centre, toWorld) + new Vector3(0f, 0.5f * instance.Scale, 0f);
                    var power = MathF.Pow(e, 0.6f) * fade * flicker * MathF.Min(instance.Glow, 1.5f);
                    var colour = Vector3.Lerp(new Vector3(1f, 0.42f, 0.13f), new Vector3(1f, 0.72f, 0.42f), MathF.Min(e * 1.3f, 1f));
                    var s2 = instance.Scale * instance.Scale;
                    var radius = instance.LightRadius > 0f ? instance.LightRadius : 34f * instance.Scale;
                    lights.Add((power * instance.LightGain * s2, position, radius, colour * (340f * s2 * power * instance.LightGain)));
                }
            }
        }
        _inUse = _relight = _active >= 32 ? uint.MaxValue : (1u << _active) - 1u;

        // The brightest blasts get the point lights the frame has room for (shade() sums them).
        var existing = (int)constants.Jitter.W;
        var slot = existing;
        foreach (var light in lights.OrderByDescending(l => l.Power))
        {
            if (slot >= FrameLighting.MaxPointLights)
                break;
            constants.PointLights[slot * 2] = new Vector4(light.Position, light.Radius);
            constants.PointLights[slot * 2 + 1] = new Vector4(light.Colour, 0f);
            slot++;
        }
        constants.Jitter.W = slot;
        LastLights = slot - existing;

        FinishPrepare(frame, ref constants);
    }

    private void FinishPrepare(in FrameInfo frame, ref FrameConstants constants)
    {
        constants.VolumeInfo = new Vector4(_active, BitConverter.UInt32BitsToSingle(_inUse), 0f, 0f);
        if (_active == 0)
            return;
        Array.Clear(_tiles);
        var air = LookSlots.AirNow ?? Sim.Battle.BattleData.GameLook.Air;
        var focus = frame.CameraPosition + (frame.Forward == Vector3.Zero ? Vector3.Zero : Vector3.Normalize(frame.Forward) * constants.Hero.Z);
        var sun = new Vector3(constants.SunDirection.X, constants.SunDirection.Y, constants.SunDirection.Z);
        var sunA = Vector3.Normalize(new Vector3(-sun.Z, 0f, sun.X) + new Vector3(1e-5f, 0f, 0f));
        var sunB = Vector3.Cross(sun, sunA);
        for (var bits = _inUse; bits != 0; bits &= bits - 1)
        {
            var i = BitOperations.TrailingZeroCount(bits);
            ref var v = ref _staging[i];
            var inverted = Matrix4x4.Invert(v.WorldToUnit, out var toWorld);
            // v0.3.8 (air, G14/G07): a grid made this frame gets its cells from its box (near-cubic), an eighth as many for a cloud narrower than
            // look.air.smallVolume or farther than look.air.farVolume from where the camera looks; a grid kept from an earlier frame keeps the cells it was
            // made with. The shaders read them from the spare row of frame.volumeToUnit (volumeGridCells in lighting.glsl).
            var box = new Vector3(v.Box.X, v.Box.Y, v.Box.Z);
            if ((_relight & 1u << i) != 0 || _cells[i].X < 1f)
            {
                var half = MathF.Max(box.X, box.Z) < air.SmallVolume
                    || inverted && Vector3.Distance(Vector3.Transform(new Vector3(0.5f), toWorld), focus) > air.FarVolume;
                _cells[i] = GridFor(box, half);
            }
            ref var unit = ref constants.VolumeToUnit[i];
            unit.M14 = _cells[i].X; unit.M24 = _cells[i].Y; unit.M34 = _cells[i].Z;
            if (!inverted)
                continue;
            // Which squares of the sun's grid it shades (2 m of margin: the shadow's edge is shifted about by noise).
            Vector2 from = new(1e9f), to = new(-1e9f);
            for (var c = 0; c < 8; c++)
            {
                var w = Vector3.Transform(new Vector3((c & 1) != 0 ? v.BoundsMax.X : v.BoundsMin.X, (c & 2) != 0 ? v.BoundsMax.Y : v.BoundsMin.Y,
                    (c & 4) != 0 ? v.BoundsMax.Z : v.BoundsMin.Z), toWorld);
                var s = new Vector2(Vector3.Dot(w, sunA), Vector3.Dot(w, sunB));
                from = Vector2.Min(from, s);
                to = Vector2.Max(to, s);
            }
            const int n = FrameLighting.SunTiles;
            int a0 = (int)MathF.Floor((from.X - 2f) / FrameLighting.SunTileMetres), a1 = (int)MathF.Floor((to.X + 2f) / FrameLighting.SunTileMetres);
            int b0 = (int)MathF.Floor((from.Y - 2f) / FrameLighting.SunTileMetres), b1 = (int)MathF.Floor((to.Y + 2f) / FrameLighting.SunTileMetres);
            for (var y = b0; y <= Math.Min(b1, b0 + n - 1); y++)
            for (var x = a0; x <= Math.Min(a1, a0 + n - 1); x++)
                constants.SunTiles[(y & n - 1) * n + (x & n - 1)] |= 1u << i;
            var toClip = toWorld * frame.ViewProj;
            Vector2 lo = new(1e9f), hi = new(-1e9f);
            for (var c = 0; c < 8; c++)
            {
                var p = Vector4.Transform(new Vector4((c & 1) != 0 ? v.BoundsMax.X : v.BoundsMin.X, (c & 2) != 0 ? v.BoundsMax.Y : v.BoundsMin.Y,
                    (c & 4) != 0 ? v.BoundsMax.Z : v.BoundsMin.Z, 1f), toClip);
                if (p.W < 0.1f) { lo = new Vector2(-1f); hi = new Vector2(1f); break; } // round the camera: the whole screen
                var q = new Vector2(p.X, p.Y) / p.W;
                lo = Vector2.Min(lo, q);
                hi = Vector2.Max(hi, q);
            }
            int x0 = Math.Max(0, (int)MathF.Floor(((lo.X * 0.5f + 0.5f) * _scene.Width - 4f) / Tile)), x1 = Math.Min(_tilesX - 1, (int)(((hi.X * 0.5f + 0.5f) * _scene.Width + 4f) / Tile));
            int y0 = Math.Max(0, (int)MathF.Floor(((lo.Y * 0.5f + 0.5f) * _scene.Height - 4f) / Tile)), y1 = Math.Min(_tilesY - 1, (int)(((hi.Y * 0.5f + 0.5f) * _scene.Height + 4f) / Tile));
            for (var y = y0; y <= y1; y++)
            for (var x = x0; x <= x1; x++)
                _tiles[y * _tilesX + x] |= 1u << i;
        }
        _tiles.CopyTo(new Span<uint>((void*)_tileMapped, _tiles.Length));
        _tileUp.Flush(_tiles.Length * 4L);
        Unsafe.Write((void*)_tableMapped, _staging);
        _tableUp.Flush(sizeof(VolumeGpuArray));
    }

    /// <summary>Point lights the last <see cref="Prepare"/> added.</summary>
    public int LastLights { get; private set; }

    public void RecordLighting(CommandBuffer commands, in FrameInfo frame)
    {
        if (_active == 0 || _relight == 0)
            return;
        // Last frame's reads of the light grid (shading, march) finish before it is rewritten.
        Sync.Memory(commands, VkPipelineStageFlags.FragmentShaderBit | VkPipelineStageFlags.ComputeShaderBit,
            VkPipelineStageFlags.ComputeShaderBit, VkAccessFlags.ShaderReadBit, VkAccessFlags.ShaderWriteBit);
        commands.BindPipeline(VkPipelineBindPoint.Compute, _light);
        commands.BindDescriptorSets(VkPipelineBindPoint.Compute, _layout, 0, [_frame.Set, _sets[0]], []);
        for (var bits = _relight; bits != 0; bits &= bits - 1)
        {
            // v0.3.8 (air, G14/G07): only the cells this grid uses (FinishPrepare); the shader skips the few past them in the last groups.
            var slot = BitOperations.TrailingZeroCount(bits);
            var cells = _cells[slot];
            // v0.3.8 (speed back, air G): where the slot's two frames hold any density at all (both read as the table says now); none known: the whole box.
            ref readonly var v = ref _staging[slot]; var asset = (int)v.Asset.X & 15; int a = (int)v.Frames.X, b = (int)v.Frames.Y;
            Vector3 lo = Vector3.Zero, hi = Vector3.One;
            if (asset < _assets.Count && (uint)a < (uint)_assets[asset].Occupied.Length && (uint)b < (uint)_assets[asset].Occupied.Length)
            {
                var occupied = _assets[asset].Occupied; lo = Vector3.Min(occupied[a].Min, occupied[b].Min); hi = Vector3.Max(occupied[a].Max, occupied[b].Max);
            }
            commands.PushConstants(_layout, VkShaderStageFlags.ComputeBit, ByteSize.Zero,
                new Push { Params = new Vector4(slot, cells.X, cells.Y, cells.Z), Lo = new Vector4(lo, 0f), Hi = new Vector4(hi, 0f) });
            commands.Dispatch(((int)cells.X + 3) / 4, ((int)cells.Y + 3) / 4, ((int)cells.Z + 3) / 4);
        }
        Sync.Memory(commands, VkPipelineStageFlags.ComputeShaderBit,
            VkPipelineStageFlags.FragmentShaderBit | VkPipelineStageFlags.ComputeShaderBit | VkPipelineStageFlags.VertexShaderBit,
            VkAccessFlags.ShaderWriteBit, VkAccessFlags.ShaderReadBit);
    }

    public void RecordComposite(CommandBuffer commands, in FrameInfo frame)
    {
        if (_active == 0)
            return;
        // Last frame's composite read of the march images finishes before this frame's march writes them; last frame's history writes are
        // seen by this frame's reads.
        Sync.Memory(commands, VkPipelineStageFlags.ComputeShaderBit, VkPipelineStageFlags.ComputeShaderBit,
            VkAccessFlags.ShaderReadBit | VkAccessFlags.ShaderWriteBit, VkAccessFlags.ShaderReadBit | VkAccessFlags.ShaderWriteBit);
        // The smoke's own history: none to build on after a cut, or when no smoke was drawn last frame.
        var fresh = frame.Cut || frame.FrameIndex != _lastComposite + 1;
        _lastComposite = frame.FrameIndex;
        _turn ^= 1;
        commands.BindDescriptorSets(VkPipelineBindPoint.Compute, _layout, 0, [_frame.Set, _sets[_turn]], []);
        commands.BindPipeline(VkPipelineBindPoint.Compute, _march);
        commands.PushConstants(_layout, VkShaderStageFlags.ComputeBit, ByteSize.Zero,
            new Push { Params = new Vector4(Divisor, _active, StepScale, _tilesX) });
        commands.Dispatch(((_scene.Width + Divisor - 1) / Divisor + 7) / 8, ((_scene.Height + Divisor - 1) / Divisor + 7) / 8, 1);
        Sync.ComputeToRead(commands);

        _scene.ColorToGeneral(commands);
        commands.BindPipeline(VkPipelineBindPoint.Compute, _composite);
        commands.PushConstants(_layout, VkShaderStageFlags.ComputeBit, ByteSize.Zero,
            new Push { Params = new Vector4(Divisor, fresh ? 1f : 0f, StepScale, _tilesX) });
        commands.Dispatch((_scene.Width + 7) / 8, (_scene.Height + 7) / 8, 1);
        // The composite also wrote SceneTargets.VolumeDepth (a storage image in General): make those writes visible
        // to TAA, depth of field and particles, which sample it next. The colour barrier below covers colour only.
        Sync.ComputeToRead(commands);
        _scene.ColorFromGeneral(commands);
    }

    public void Dispose()
    {
        // Safe after a failed constructor: only what exists is destroyed.
        var device = _gpu.Device;
        foreach (var p in new[] { _light, _march, _composite })
            if (!p.IsNull()) device.DestroyPipeline(p, null);
        if (!_layout.IsNull()) device.DestroyPipelineLayout(_layout, null);
        _sets?.Dispose();
        _tileUp?.Dispose();
        _tableUp?.Dispose();
        foreach (var s in new[] { _assetSampler, _noiseSampler, _depthSampler, _historySampler })
            if (!s.IsNull()) device.DestroySampler(s, null);
        _marchColour?.Dispose();
        _marchDepth?.Dispose();
        foreach (var h in _history.Concat(_historyDepth))
            h?.Dispose();
        _noise?.Dispose();
        _blocks?.Dispose();
        foreach (var a in _assets)
            a.Dispose();
        _assets.Clear();
    }
}
