using System.Numerics;
using System.Runtime.InteropServices;
using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Dirtside.Assets;
using Dirtside.Gfx;
using Dirtside.Gore;

namespace Dirtside.Play;

/// <summary>One box, letter or thick line, a piece of the land's map, or the picture, in window pixels (shaders/ui.vert). Kind: x 0 box, 1 letter, 2 line, 3 map (Uv: which part of it, 0..1; y how dark the unseen is), 4 the picture (the logo), 5 an icon or card picture (Uv: its place in the icon sheet; y how grey); y corner radius or half width.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct UiPiece { public Vector4 At, Uv, Colour, Clip, Kind; }

/// <summary>Draws the interface straight into the window's image, at the window's own pixels, over the finished picture. Keeps one sheet of letters, made as they are needed.</summary>
public sealed unsafe class UiPass : IDisposable
{
    private const int Sheet = 2048, Most = 60000; private readonly GpuContext _gpu; private readonly DescriptorSets _sets; private readonly VkPipelineLayout _layout; private readonly VkPipeline _pipeline; private readonly VkSampler _sampler;
    private readonly LiveBuffer<UiPiece> _pieces; private readonly LiveBuffer<byte> _staging; private readonly GpuImage _sheet; private readonly byte[] _letters = new byte[Sheet * Sheet]; private readonly Dictionary<(int, int), Letter> _made = []; private int _x = 1, _y = 1, _row, _dirtyFrom = int.MaxValue, _dirtyTo; private bool _full; private int _count;
    public Font Font { get; }
    /// <summary>The friendly letters (the Keys page's first question; the tutorial's before it was removed in v0.1.2): Comic Sans from Windows, or the next friendliest this PC has. Null: none, the ordinary ones are used.</summary>
    public Font? Friendly { get; }
    /// <summary>The land as the minimap shows it.</summary>
    public Ground.LandMapGpu Map { get; } private readonly VkSampler _smooth;
    /// <summary>The logo of what the game is built with (BRUTAL's licence, 2.2: shown before anything can be played, unaltered but for its size). Null: the file isn't there, and nothing is drawn instead.</summary>
    public Texture? Logo { get; }
    /// <summary>The logo's own colours are dark: it wants a light ground.</summary>
    public bool DarkLogo { get; }
    /// <summary>v0.1.1 (A4): every icon and card picture in one sheet (assets/ui/icons/atlas.png, made by tools/icons/make_icons.py), and where each lies in it. Null: not there; words are shown instead.
    /// Its own sampler clamps to the edge and it has at most <see cref="IconLevels"/> mip levels, so the gaps between places hold at every size it is drawn.</summary>
    public Texture? Icons { get; }
    public IReadOnlyDictionary<string, Vector4> IconPlaces { get; } = new Dictionary<string, Vector4>();
    /// <summary>The sheet's gap between places (pixels at full size) and the most mip levels it may have, from atlas.json.</summary>
    public int IconGap { get; } public int IconLevels { get; } = 1;

    public readonly record struct Letter(int U, int V, int W, int H, int X, int Y, float Wide);

    public UiPass(GpuContext gpu, VkFormat window)
    {
        _gpu = gpu; Font = Font.Find(); Friendly = Font.FindFriendly(); _pieces = new LiveBuffer<UiPiece>(gpu, Most); _staging = new LiveBuffer<byte>(gpu, Sheet * Sheet, VkBufferUsageFlags.TransferSrcBit);
        _sheet = new GpuImage(gpu, Sheet, Sheet, VkFormat.R8UNorm, VkImageUsageFlags.SampledBit | VkImageUsageFlags.TransferDstBit); _sampler = Sync.CreateSampler(gpu, VkFilter.Nearest); Map = new Ground.LandMapGpu(gpu); _smooth = Sync.CreateSampler(gpu, VkFilter.Linear);
        const VkShaderStageFlags stages = VkShaderStageFlags.VertexBit | VkShaderStageFlags.FragmentBit; _sets = new DescriptorSets(gpu, [new Binding(VkDescriptorType.StorageBuffer, 1, stages), new Binding(VkDescriptorType.CombinedImageSampler, 1, stages), new Binding(VkDescriptorType.CombinedImageSampler, 1, stages), new Binding(VkDescriptorType.CombinedImageSampler, 1, stages), new Binding(VkDescriptorType.CombinedImageSampler, 1, stages), new Binding(VkDescriptorType.CombinedImageSampler, 1, stages)]);
        _sets.WriteBuffer(0, 0, VkDescriptorType.StorageBuffer, _pieces.Buffer, _pieces.Bytes); _sets.WriteSampled(0, 1, _sheet.View, _sampler, VkImageLayout.ShaderReadOnlyOptimal);
        _sets.WriteSampled(0, 2, Map.Land.View, _smooth, VkImageLayout.ShaderReadOnlyOptimal); _sets.WriteSampled(0, 3, Map.Seen.View, _smooth, VkImageLayout.ShaderReadOnlyOptimal);
        try
        {
            var file = Path.Combine(AssetFolder.Find(), "brand", "brutal_logo.png"); if (File.Exists(file))
            {
                var p = TextureLoad.Decode(file); double light = 0, seen = 0; for (var i = 0; i < p.Rgba.Length; i += 4) { var a = p.Rgba[i + 3] / 255.0; seen += a; light += a * (0.21 * p.Rgba[i] + 0.72 * p.Rgba[i + 1] + 0.07 * p.Rgba[i + 2]) / 255; }
                DarkLogo = seen > 0 && light / seen < 0.35 && seen < p.Width * (double)p.Height * 0.98; Logo = TextureLoad.Upload(gpu, p, srgb: false);
            }
            else Console.WriteLine("No logo: assets/brand/brutal_logo.png is missing. A build without it may not be given to anybody (BRUTAL License 2.2).");
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException) { Console.Error.WriteLine($"The logo could not be read: {e.Message}"); }
        if (Logo is { } l) _sets.WriteSampled(0, 4, l.View, l.Sampler, VkImageLayout.ShaderReadOnlyOptimal); else _sets.WriteSampled(0, 4, _sheet.View, _sampler, VkImageLayout.ShaderReadOnlyOptimal);
        try { var s = LoadIcons(gpu); (Icons, IconPlaces, IconGap, IconLevels) = (s.Sheet, s.Places, s.Gap, s.Levels); } catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidOperationException or FormatException) { Console.Error.WriteLine($"The icons could not be read: {e.Message}"); }
        if (Icons is { } ic) _sets.WriteSampled(0, 5, ic.View, ic.Sampler, VkImageLayout.ShaderReadOnlyOptimal); else _sets.WriteSampled(0, 5, _sheet.View, _sampler, VkImageLayout.ShaderReadOnlyOptimal);
        _layout = gpu.Device.CreatePipelineLayout([_sets.Layout], [new VkPushConstantRange { StageFlags = stages, Offset = ByteSize.Zero, Size = ByteSize.Of<Vector4>() }], null);
        _pipeline = Pipelines.CreateGraphics(gpu, _layout, "ui.vert", "ui.frag", null, window, VkFormat.Undefined, VkCullModeFlags.None, GraphicsOptions.Particles);
        gpu.SubmitAndWait(c => _sheet.Transition(c, VkImageLayout.ShaderReadOnlyOptimal, VkPipelineStageFlags.TopOfPipeBit, VkPipelineStageFlags.FragmentShaderBit, VkAccessFlags.None, VkAccessFlags.ShaderReadBit));
    }

    /// <summary>What atlas.json says: the places (u0, v0, u1, v1 by name), the gap between them in pixels and the most mip levels.</summary>
    public readonly record struct IconSheet(Texture? Sheet, IReadOnlyDictionary<string, Vector4> Places, int Gap, int Levels);

    /// <summary>The icon sheet and its places, or nothing when the files aren't there (then words are shown).</summary>
    private static IconSheet LoadIcons(GpuContext gpu)
    {
        var folder = IconFolder(); if (ReadIconFiles(folder) is not { } read) return new IconSheet(null, new Dictionary<string, Vector4>(), 0, 1);
        return new IconSheet(TextureLoad.Upload(gpu, TextureLoad.Decode(Path.Combine(folder, "atlas.png")), srgb: false, clamp: true, mostLevels: read.Levels), read.Places, read.Gap, read.Levels);
    }

    /// <summary>The sheet's json in a folder, or null when atlas.png or atlas.json is missing or the json can't be read (then words are shown; it says why once).</summary>
    public static (Dictionary<string, Vector4> Places, int Gap, int Levels)? ReadIconFiles(string folder)
    {
        string png = Path.Combine(folder, "atlas.png"), json = Path.Combine(folder, "atlas.json"); if (!File.Exists(png) || !File.Exists(json)) { Console.Error.WriteLine($"No icon sheet in {folder}: words are shown instead."); return null; }
        try { return ReadIconSheet(File.ReadAllText(json)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidOperationException or FormatException) { Console.Error.WriteLine($"The icon sheet's {json} could not be read ({e.Message}): words are shown instead."); return null; }
    }

    /// <summary>assets/ui/icons: the sheet and its json.</summary>
    public static string IconFolder() => Path.Combine(AssetFolder.Find(), "ui", "icons");

    /// <summary>atlas.json whole: its places, "gap" (pixels, 0 if not said) and "levels" (the most mip levels, 1 if not said; never above 16).</summary>
    public static (Dictionary<string, Vector4> Places, int Gap, int Levels) ReadIconSheet(string json)
    {
        var places = ReadIconPlaces(json); using var doc = System.Text.Json.JsonDocument.Parse(json); var root = doc.RootElement;
        var gap = root.TryGetProperty("gap"u8, out var g) && g.ValueKind == System.Text.Json.JsonValueKind.Number ? g.GetInt32() : 0;
        var levels = root.TryGetProperty("levels"u8, out var l) && l.ValueKind == System.Text.Json.JsonValueKind.Number ? Math.Clamp(l.GetInt32(), 1, 16) : 1; return (places, gap, levels);
    }

    /// <summary>atlas.json's "icons": name to [u0, v0, u1, v1]. Anything else in it is skipped.</summary>
    public static Dictionary<string, Vector4> ReadIconPlaces(string json)
    {
        var places = new Dictionary<string, Vector4>(); using var doc = System.Text.Json.JsonDocument.Parse(json); if (!doc.RootElement.TryGetProperty("icons"u8, out var icons)) return places;
        foreach (var p in icons.EnumerateObject()) if (p.Value.ValueKind == System.Text.Json.JsonValueKind.Array && p.Value.GetArrayLength() == 4) { var v = p.Value; places[p.Name] = new Vector4(v[0].GetSingle(), v[1].GetSingle(), v[2].GetSingle(), v[3].GetSingle()); }
        return places;
    }

    /// <summary>A letter at this many pixels, from the sheet or made now.</summary>
    public Letter Get(int character, int pixels, bool friendly = false)
    {
        var font = friendly && Friendly is { } fr ? fr : Font; if (font != Font) character |= 1 << 24; // the tutorial's letters are kept apart from the ordinary ones
        if (_made.TryGetValue((character, pixels), out var l)) return l; var g = font.Glyph(character & 0xFFFFFF); var wide = font.Width(g) * pixels / (float)font.Em; var p = font.Draw(g, pixels);
        if (p is null || p.W > Sheet / 2) return _made[(character, pixels)] = new Letter(0, 0, 0, 0, 0, 0, wide);
        if (_x + p.W + 1 > Sheet) { _x = 1; _y += _row + 1; _row = 0; } if (_y + p.H + 1 > Sheet) { _full = true; return new Letter(0, 0, 0, 0, 0, 0, wide); }
        for (var y = 0; y < p.H; y++) p.Cover.AsSpan(y * p.W, p.W).CopyTo(_letters.AsSpan((_y + y) * Sheet + _x)); _dirtyFrom = Math.Min(_dirtyFrom, _y); _dirtyTo = Math.Max(_dirtyTo, _y + p.H);
        l = new Letter(_x, _y, p.W, p.H, p.X, p.Y, wide); _x += p.W + 1; _row = Math.Max(_row, p.H); return _made[(character, pixels)] = l;
    }

    /// <summary>Between frames: a sheet that is full is begun again.</summary>
    public void Begin() { _count = 0; if (!_full) return; _full = false; _made.Clear(); Array.Clear(_letters); _x = _y = 1; _row = 0; _dirtyFrom = 0; _dirtyTo = Sheet; }

    public void Add(ReadOnlySpan<UiPiece> pieces) { var n = Math.Min(pieces.Length, Most - _count); pieces[..n].CopyTo(_pieces.Span[_count..]); _count += n; }

    /// <summary>Into the window's image, which is a colour attachment now, over what is there.</summary>
    public void Record(CommandBuffer c, VkImageView window, int width, int height)
    {
        Map.Record(c); if (_dirtyTo > _dirtyFrom)
        {
            _letters.AsSpan(_dirtyFrom * Sheet, (_dirtyTo - _dirtyFrom) * Sheet).CopyTo(_staging.Span[(_dirtyFrom * Sheet)..]); _staging.Flush(_dirtyFrom * Sheet, (_dirtyTo - _dirtyFrom) * Sheet);
            _sheet.Transition(c, VkImageLayout.TransferDstOptimal, VkPipelineStageFlags.FragmentShaderBit, VkPipelineStageFlags.TransferBit, VkAccessFlags.None, VkAccessFlags.TransferWriteBit);
            c.CopyBufferToImage(_staging.Buffer, _sheet.Image, VkImageLayout.TransferDstOptimal, [new VkBufferImageCopy { BufferOffset = new ByteSize64((ulong)(_dirtyFrom * Sheet)), ImageSubresource = _sheet.FullRange.ToLayers(), ImageOffset = new VkOffset3D { Y = _dirtyFrom }, ImageExtent = new VkExtent3D { Width = Sheet, Height = _dirtyTo - _dirtyFrom, Depth = 1 } }]);
            _sheet.Transition(c, VkImageLayout.ShaderReadOnlyOptimal, VkPipelineStageFlags.TransferBit, VkPipelineStageFlags.FragmentShaderBit, VkAccessFlags.TransferWriteBit, VkAccessFlags.ShaderReadBit); _dirtyFrom = int.MaxValue; _dirtyTo = 0;
        }
        if (_count == 0) return; _pieces.Flush(0, _count); var extent = new VkExtent2D(width, height);
        var attachment = new VkRenderingAttachmentInfo { ImageView = window, ImageLayout = VkImageLayout.ColorAttachmentOptimal, LoadOp = VkAttachmentLoadOp.Load, StoreOp = VkAttachmentStoreOp.Store };
        c.BeginRendering(new VkRenderingInfo { RenderArea = new VkRect2D(extent), LayerCount = 1, ColorAttachmentCount = 1, ColorAttachments = &attachment });
        c.BindPipeline(VkPipelineBindPoint.Graphics, _pipeline); c.SetViewport(0, [new VkViewport { Width = width, Height = height, MaxDepth = 1 }]); c.SetScissor(0, [new VkRect2D(extent)]);
        c.BindDescriptorSets(VkPipelineBindPoint.Graphics, _layout, 0, [_sets[0]], []); c.PushConstants(_layout, VkShaderStageFlags.VertexBit | VkShaderStageFlags.FragmentBit, ByteSize.Zero, new Vector4(width, height, 1f / width, 1f / height)); c.Draw(6 * _count, 1, 0, 0); c.EndRendering();
    }

    public void Dispose()
    {
        var d = _gpu.Device; d.DestroyPipeline(_pipeline, null); d.DestroyPipelineLayout(_layout, null); _sets.Dispose(); Logo?.Dispose(); Icons?.Dispose(); d.DestroySampler(_sampler, null); d.DestroySampler(_smooth, null); Map.Dispose(); _sheet.Dispose(); _staging.Dispose(); _pieces.Dispose();
    }
}
