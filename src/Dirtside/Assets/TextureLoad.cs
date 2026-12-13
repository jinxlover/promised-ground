using Brutal;
using Brutal.StbApi;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Brutal.VulkanApi.Vma;
using Dirtside.Gfx;

namespace Dirtside.Assets;

/// <summary>A sampled RGBA8 texture with a full mip chain and its own repeating, anisotropic sampler.</summary>
public sealed class Texture : IDisposable
{
    private readonly GpuContext _gpu;
    private readonly VmaAllocation _allocation;

    public VkImage Image { get; }
    public VkImageView View { get; }
    public VkSampler Sampler { get; }
    public VkFormat Format { get; }
    public int Width { get; }
    public int Height { get; }
    public int MipLevels { get; }

    /// <summary>Layout the image is in once loaded: ready for fragment shaders to sample.</summary>
    public const VkImageLayout Layout = VkImageLayout.ShaderReadOnlyOptimal;

    internal Texture(GpuContext gpu, VkImage image, VmaAllocation allocation, VkImageView view, VkSampler sampler,
        VkFormat format, int width, int height, int mipLevels)
    {
        _gpu = gpu;
        Image = image;
        _allocation = allocation;
        View = view;
        Sampler = sampler;
        Format = format;
        Width = width;
        Height = height;
        MipLevels = mipLevels;
    }

    public void Dispose()
    {
        _gpu.Settle(); // v0.2 (frames): a frame on the card may still use it
        _gpu.Device.DestroySampler(Sampler, null);
        _gpu.Device.DestroyImageView(View, null);
        _gpu.Allocator.DestroyImage(Image, _allocation);
    }
}

/// <summary>Finds the project's <c>assets</c> folder (it is not copied next to the exe).</summary>
public static class AssetFolder
{
    /// <summary>
    /// The nearest folder named <c>assets</c> holding a <c>textures</c> folder, looking in the exe's folder and
    /// then each parent. Throws <see cref="DirectoryNotFoundException"/> when there is none.
    /// </summary>
    public static string Find()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "assets");
            if (Directory.Exists(Path.Combine(candidate, "textures")))
                return candidate;
        }

        throw new DirectoryNotFoundException(
            $"No assets\\textures folder was found in {AppContext.BaseDirectory} or any folder above it.");
    }
}

/// <summary>Decoded pixels: tightly packed RGBA, top row first.</summary>
public sealed record DecodedImage(int Width, int Height, byte[] Rgba);

/// <summary>Loads image files (JPG, PNG, ...) into GPU textures.</summary>
public static unsafe class TextureLoad
{
    public const float MaxAnisotropy = 16f;

    /// <summary>Number of levels in a full mip chain down to 1 x 1.</summary>
    public static int MipLevelCount(int width, int height)
    {
        if (width <= 0 || height <= 0)
            throw new ArgumentOutOfRangeException(nameof(width), "A texture needs a positive size.");
        var levels = 1;
        for (var size = Math.Max(width, height); size > 1; size >>= 1)
            levels++;
        return levels;
    }

    /// <summary>
    /// Decodes an image file to RGBA8. Throws <see cref="FileNotFoundException"/> naming the file when it is
    /// missing, and <see cref="InvalidDataException"/> naming it when it cannot be decoded.
    /// </summary>
    public static DecodedImage Decode(string path)
    {
        var fullPath = Path.GetFullPath(path);
        if (!File.Exists(fullPath))
            throw new FileNotFoundException($"Texture file is missing: {fullPath}", fullPath);

        // Read in .NET and decode from memory, so paths with any characters work.
        var bytes = AssetFiles.Read(fullPath); // v0.3.11 (load)
        if (bytes.Length == 0)
            throw new InvalidDataException($"Texture file is empty: {fullPath}");

        var began = System.Diagnostics.Stopwatch.GetTimestamp();
        var quick = PngFast.Read(bytes); // v0.3.11 (load): the same pixels in half the time; null: not a PNG it knows
        LoadTimes.Unpacked(bytes.Length, System.Diagnostics.Stopwatch.GetTimestamp() - began);
        if (quick is not null)
            return quick;

        using var image = Stb.LoadFromMemory(bytes, 4);
        if (image.Data == null || image.Width <= 0 || image.Height <= 0)
        {
            var reason = Stb.TryGetFailureReason(out var why) ? why : "unknown reason";
            throw new InvalidDataException($"Texture file could not be decoded ({reason}): {fullPath}");
        }

        var rgba = new byte[checked(image.Width * image.Height * 4)];
        new ReadOnlySpan<byte>(image.Data, rgba.Length).CopyTo(rgba);
        return new DecodedImage(image.Width, image.Height, rgba);
    }

    /// <summary>
    /// Loads an image file into a mipmapped texture with a repeating, trilinear, 16x anisotropic sampler.
    /// <paramref name="srgb"/> is for colour maps; data maps (normals, roughness) use false.
    /// The texture is ready to sample when this returns.
    /// </summary>
    public static Texture FromFile(GpuContext gpu, string path, bool srgb)
    {
        var decoded = Decode(path);
        try
        {
            return Upload(gpu, decoded, srgb);
        }
        catch (Exception e) when (e is not InvalidDataException)
        {
            throw new InvalidOperationException($"Could not upload the texture {Path.GetFullPath(path)}: {e.Message}", e);
        }
    }

    /// <summary>v0.3.8 (speed, G02): <see cref="Decode"/> for several files at once, on the processor's threads. A missing or broken file throws as Decode does
    /// (the first one found, not wrapped).</summary>
    public static DecodedImage[] DecodeAll(IReadOnlyList<string> paths)
    {
        var decoded = new DecodedImage[paths.Count];
        try
        {
            Parallel.For(0, paths.Count, i => decoded[i] = Decode(paths[i]));
        }
        catch (AggregateException e) when (e.InnerExceptions.Count > 0)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerExceptions[0]).Throw();
        }
        return decoded;
    }

    /// <summary>v0.3.10: the image half as wide and half as high: each pixel the mean of four, colour in linear light, as the card makes the smaller levels.</summary>
    internal static DecodedImage Halved(DecodedImage d, bool srgb)
    {
        var (w, h, row, from) = (d.Width / 2, d.Height / 2, d.Width * 4, d.Rgba);
        var to = new byte[w * h * 4];
        var linear = new float[256];
        for (var i = 0; i < linear.Length; i++)
            linear[i] = i <= 10 ? i / 255f / 12.92f : MathF.Pow((i / 255f + 0.055f) / 1.055f, 2.4f);
        Parallel.For(0, h, y =>
        {
            for (var x = 0; x < w; x++)
                for (var c = 0; c < 4; c++)
                {
                    var a = 2 * y * row + 8 * x + c;
                    if (srgb && c < 3)
                    {
                        var l = (linear[from[a]] + linear[from[a + 4]] + linear[from[a + row]] + linear[from[a + row + 4]]) / 4;
                        to[(y * w + x) * 4 + c] = (byte)(255 * (l <= 0.0031308f ? l * 12.92f : 1.055f * MathF.Pow(l, 1 / 2.4f) - 0.055f) + 0.5f);
                    }
                    else
                        to[(y * w + x) * 4 + c] = (byte)((from[a] + from[a + 4] + from[a + row] + from[a + row + 4] + 2) / 4);
                }
        });
        return new DecodedImage(w, h, to);
    }

    /// <summary>Mean linear brightness of the shell in a texture (alpha above half), so a look's colour comes out as it was given (CrowdPass).
    /// v0.3.11 (load): worked out where the picture is unpacked for the card and remembered by its file; each was unpacked a second time for it, one after another.</summary>
    public static float Tone(string path) => Tones.TryGetValue(Path.GetFullPath(path), out var known) ? known : Toned(path, Decode(path));

    /// <summary>Remembers the tone of a picture that is unpacked anyway.</summary>
    internal static float Toned(string path, DecodedImage image)
    {
        double sum = 0; long n = 0; static double Linear(byte b) => Math.Pow(b / 255.0, 2.2);
        for (var y = 0; y < image.Height; y += 8) for (var x = 0; x < image.Width; x += 8) { var o = (y * image.Width + x) * 4; if (image.Rgba[o + 3] < 128) continue; sum += 0.2126 * Linear(image.Rgba[o]) + 0.7152 * Linear(image.Rgba[o + 1]) + 0.0722 * Linear(image.Rgba[o + 2]); n++; }
        return Tones[Path.GetFullPath(path)] = n == 0 ? 0.2f : Math.Clamp((float)(sum / n), 0.01f, 1);
    }
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, float> Tones = new(StringComparer.OrdinalIgnoreCase);

    /// <param name="clamp">v0.1.1 (the icon sheet): the sampler clamps to the edge instead of repeating, so pictures on a sheet's edge don't wrap to the far side.</param>
    /// <param name="mostLevels">v0.1.1: at most this many mip levels (the icon sheet: 4, so its 16 px gaps are still 2 px at the smallest); 0 or less: the full chain.</param>
    public static Texture Upload(GpuContext gpu, DecodedImage decoded, bool srgb, bool clamp = false, int mostLevels = 0) => UploadMany(gpu, [decoded], [srgb], clamp, mostLevels)[0];

    /// <summary>v0.3.8 (speed, G02): several images, each made as <see cref="Upload"/> makes one, copied and mipmapped in one submit (one wait for the card).</summary>
    public static Texture[] UploadMany(GpuContext gpu, IReadOnlyList<DecodedImage> images, IReadOnlyList<bool> srgb, bool clamp = false, int mostLevels = 0)
    {
        using var room = new Dirtside.Places.MappedBuffer(gpu, VkBufferUsageFlags.TransferSrcBit);
        return UploadMany(gpu, images, srgb, room, clamp, mostLevels);
    }

    /// <summary>v0.3.11 (load): through a buffer of the caller's, which many lots of pictures use one after another, each picture written into it on a thread of its own. (Each had a buffer made
    /// and thrown away for it, 16 MB of new memory a time, and they were written one by one.)</summary>
    internal static Texture[] UploadMany(GpuContext gpu, IReadOnlyList<DecodedImage> images, IReadOnlyList<bool> srgb, Dirtside.Places.MappedBuffer room, bool clamp = false, int mostLevels = 0)
    {
        var made = new List<(VkImage Image, VmaAllocation Allocation, VkFormat Format, int Width, int Height, int Levels)>(images.Count);
        var from = new long[images.Count + 1]; for (var i = 0; i < images.Count; i++) from[i + 1] = from[i] + images[i].Rgba.Length; // RGBA: always a whole number of pixels
        var done = new List<Texture>(images.Count);
        try
        {
            for (var i = 0; i < images.Count; i++)
            {
                var (image, allocation, format, levels) = CreateImage(gpu, images[i], srgb[i], mostLevels);
                made.Add((image, allocation, format, images[i].Width, images[i].Height, levels));
            }
            room.Ensure(from[^1]); Write(room, images, from); room.Flush(from[^1]);
            gpu.SubmitAndWait(commands =>
            {
                for (var i = 0; i < made.Count; i++) RecordUploadAndMips(commands, room.Buffer, from[i], made[i].Image, made[i].Width, made[i].Height, made[i].Levels);
            });
            for (var i = 0; i < made.Count; i++) { var m = made[i]; done.Add(Finish(gpu, m.Image, m.Allocation, m.Format, m.Width, m.Height, m.Levels, clamp)); }
            return [.. done];
        }
        catch
        {
            foreach (var t in done) t.Dispose();
            for (var i = done.Count; i < made.Count; i++) gpu.Allocator.DestroyImage(made[i].Image, made[i].Allocation);
            throw;
        }
    }

    private static void Write(Dirtside.Places.MappedBuffer room, IReadOnlyList<DecodedImage> images, long[] from)
    {
        void One(int i) => images[i].Rgba.CopyTo(new Span<byte>(room.Data + from[i], images[i].Rgba.Length));
        if (images.Count == 1) One(0); else Parallel.For(0, images.Count, One);
    }

    private static (VkImage Image, VmaAllocation Allocation, VkFormat Format, int Levels) CreateImage(GpuContext gpu, DecodedImage decoded, bool srgb, int mostLevels)
    {
        var format = srgb ? VkFormat.R8G8B8A8SRGB : VkFormat.R8G8B8A8UNorm;
        const VkFormatFeatureFlags needed = VkFormatFeatureFlags.BlitSrcBit | VkFormatFeatureFlags.BlitDstBit
            | VkFormatFeatureFlags.SampledImageFilterLinearBit | VkFormatFeatureFlags.SampledImageBit;
        var features = gpu.PhysicalDevice.GetFormatProperties(format).OptimalTilingFeatures;
        if ((features & needed) != needed)
            throw new NotSupportedException($"This GPU cannot filter and blit {format} images, which mipmapping needs.");

        var width = decoded.Width;
        var height = decoded.Height;
        var levels = MipLevelCount(width, height); if (mostLevels > 0) levels = Math.Min(levels, mostLevels);

        Check(gpu.Allocator.CreateImage(
            new VkImageCreateInfo
            {
                ImageType = VkImageType._2D,
                Format = format,
                Extent = new VkExtent3D { Width = width, Height = height, Depth = 1 },
                MipLevels = levels,
                ArrayLayers = 1,
                Samples = VkSampleCountFlags._1Bit,
                Tiling = VkImageTiling.Optimal,
                Usage = VkImageUsageFlags.TransferSrcBit | VkImageUsageFlags.TransferDstBit | VkImageUsageFlags.SampledBit,
                SharingMode = VkSharingMode.Exclusive,
                InitialLayout = VkImageLayout.Undefined,
            },
            new VmaAllocationCreateInfo { Usage = VmaMemoryUsage.AutoPreferDevice },
            out VkImage image, out VmaAllocation allocation, out VmaAllocationInfo _), "texture image");
        return (image, allocation, format, levels);
    }

    /// <summary>The view and sampler of an image whose levels are filled (the caller frees the image if this fails).</summary>
    private static Texture Finish(GpuContext gpu, VkImage image, VmaAllocation allocation, VkFormat format, int width, int height, int levels, bool clamp)
    {
        var view = gpu.Device.CreateImageView(
            new VkImageViewCreateInfo
            {
                Image = image,
                ViewType = VkImageViewType._2D,
                Format = format,
                SubresourceRange = Range(0, levels),
            },
            null);

        var limit = gpu.PhysicalDevice.GetProperties().Limits.MaxSamplerAnisotropy;
        var sampler = gpu.Device.CreateSampler(
            new VkSamplerCreateInfo
            {
                MagFilter = VkFilter.Linear,
                MinFilter = VkFilter.Linear,
                MipmapMode = VkSamplerMipmapMode.Linear,
                AddressModeU = clamp ? VkSamplerAddressMode.ClampToEdge : VkSamplerAddressMode.Repeat,
                AddressModeV = clamp ? VkSamplerAddressMode.ClampToEdge : VkSamplerAddressMode.Repeat,
                AddressModeW = clamp ? VkSamplerAddressMode.ClampToEdge : VkSamplerAddressMode.Repeat,
                AnisotropyEnable = true,
                MaxAnisotropy = MathF.Min(MaxAnisotropy, limit),
                MinLod = 0f,
                MaxLod = levels,
            },
            null);

        return new Texture(gpu, image, allocation, view, sampler, format, width, height, levels);
    }

    private static void RecordUploadAndMips(CommandBuffer commands, VkBuffer staging, long from, VkImage image, int width, int height, int levels)
    {
        Barrier(commands, image, Range(0, levels), VkImageLayout.Undefined, VkImageLayout.TransferDstOptimal,
            VkPipelineStageFlags.TopOfPipeBit, VkPipelineStageFlags.TransferBit, VkAccessFlags.None, VkAccessFlags.TransferWriteBit);

        commands.CopyBufferToImage(staging, image, VkImageLayout.TransferDstOptimal,
        [
            new VkBufferImageCopy
            {
                BufferOffset = new ByteSize64((ulong)from),
                ImageSubresource = Range(0, 1).ToLayers(),
                ImageExtent = new VkExtent3D { Width = width, Height = height, Depth = 1 },
            },
        ]);

        // Each level is a linear-filtered half-size copy of the one above (sRGB images are filtered in linear light).
        int w = width, h = height;
        for (var level = 1; level < levels; level++)
        {
            Barrier(commands, image, Range(level - 1, 1), VkImageLayout.TransferDstOptimal, VkImageLayout.TransferSrcOptimal,
                VkPipelineStageFlags.TransferBit, VkPipelineStageFlags.TransferBit, VkAccessFlags.TransferWriteBit, VkAccessFlags.TransferReadBit);

            var nw = Math.Max(1, w / 2);
            var nh = Math.Max(1, h / 2);
            var blit = new VkImageBlit
            {
                SrcSubresource = Range(level - 1, 1).ToLayers(),
                DstSubresource = Range(level, 1).ToLayers(),
            };
            blit.SrcOffsets[0] = new VkOffset3D { X = 0, Y = 0, Z = 0 };
            blit.SrcOffsets[1] = new VkOffset3D { X = w, Y = h, Z = 1 };
            blit.DstOffsets[0] = new VkOffset3D { X = 0, Y = 0, Z = 0 };
            blit.DstOffsets[1] = new VkOffset3D { X = nw, Y = nh, Z = 1 };
            commands.BlitImage(image, VkImageLayout.TransferSrcOptimal, image, VkImageLayout.TransferDstOptimal, [blit], VkFilter.Linear);
            w = nw;
            h = nh;
        }

        // Every level but the last was a blit source; the last is still a transfer destination.
        if (levels > 1)
            Barrier(commands, image, Range(0, levels - 1), VkImageLayout.TransferSrcOptimal, Texture.Layout,
                VkPipelineStageFlags.TransferBit, VkPipelineStageFlags.FragmentShaderBit, VkAccessFlags.TransferReadBit, VkAccessFlags.ShaderReadBit);
        Barrier(commands, image, Range(levels - 1, 1), VkImageLayout.TransferDstOptimal, Texture.Layout,
            VkPipelineStageFlags.TransferBit, VkPipelineStageFlags.FragmentShaderBit, VkAccessFlags.TransferWriteBit, VkAccessFlags.ShaderReadBit);
    }

    private static VkImageSubresourceRange Range(int baseLevel, int count) => new()
    {
        AspectMask = VkImageAspectFlags.ColorBit,
        BaseMipLevel = baseLevel,
        LevelCount = count,
        BaseArrayLayer = 0,
        LayerCount = 1,
    };

    private static void Barrier(CommandBuffer commands, VkImage image, VkImageSubresourceRange range,
        VkImageLayout from, VkImageLayout to, VkPipelineStageFlags srcStage, VkPipelineStageFlags dstStage,
        VkAccessFlags srcAccess, VkAccessFlags dstAccess) =>
        commands.PipelineBarrier(srcStage, dstStage, VkDependencyFlags.None, [], [],
        [
            new VkImageMemoryBarrier
            {
                SrcAccessMask = srcAccess,
                DstAccessMask = dstAccess,
                OldLayout = from,
                NewLayout = to,
                SrcQueueFamilyIndex = VK.QUEUE_FAMILY_IGNORED,
                DstQueueFamilyIndex = VK.QUEUE_FAMILY_IGNORED,
                Image = image,
                SubresourceRange = range,
            },
        ]);

    private static void Check(VkResult result, string what)
    {
        if (result != VkResult.Success)
            throw new InvalidOperationException($"Could not create the {what}: {result}");
    }
}
