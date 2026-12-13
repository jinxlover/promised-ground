using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Brutal.VulkanApi.Vma;
using Dirtside.Assets;
using Dirtside.Gfx;
using Dirtside.Places;

namespace Dirtside.Crowd;

/// <summary>What a kind says about its paint (docs/BODIES.md, "paint"): what is under it, and where the number goes
/// (metres on the resting body: towards his own left, up, wide, high; none: zero wide).</summary>
public sealed record CrowdCoat(string Masks, Vector3 Bare, Vector3 Rim, Vector4 Number)
{
    /// <summary>Build 4 (the worker's smock): the colour of the mask's band channel for this kind alone (w 1), instead of the army's band (w 0). body.json "paint" "own".</summary>
    public Vector4 Own { get; init; }
    /// <summary>Build 4 (the Ox): paint zones "machine": the accent is coloured on both sides, not only on a soldier's own left or right (crowd.frag reads it from the bare row's w).</summary>
    public bool Machine { get; init; }
}

/// <summary>The colour schemes of human armies (data/paint/schemes.json), as crowd.frag reads them: eight vec4 each.</summary>
public static class PaintSchemes
{
    /// <summary>Kinds that can wear paint at once (crowd_common.glsl knows this number as CROWD_SCHEMES / 4). Build 5: 32, so the truck, Sower and Plough pieces fit beside the men and tanks.</summary>
    public const int MostKinds = 32;

    /// <summary>Refuses more painted kinds than the table holds, with a clear message (CrowdPass at load).</summary>
    public static void CheckKinds(int painted) { if (painted > MostKinds) throw new InvalidOperationException($"{painted} kinds wear paint, but the paint table holds at most {MostKinds} (PaintSchemes.MostKinds and CROWD_SCHEMES in crowd_common.glsl)"); }

    // Build 5 (C0): which zone of a scheme each vehicle part wears. A paint mask's channels are r coat, g panel, b accent, a band (crowd.frag), so the art tracks paint:
    /// <summary>The truck's tarp: the scheme's coat (mask red).</summary>
    public const int TruckTarp = 0;
    /// <summary>The Sower's band round the rack: the scheme's band (mask alpha).</summary>
    public const int SowerBand = 3;
    /// <summary>The Plough's boom: the scheme's panel (mask green).</summary>
    public const int PloughBoom = 1;
    /// <summary>The Plough's stick and cab roof: the scheme's accent (mask blue; a machine wears it on both sides, body.json paint "machine").</summary>
    public const int PloughStick = 2;
    private static readonly Lazy<(string[] Names, Vector4[] Table, int Usual)> Loaded = new(Load);
    private static int _worn = -1;

    public static IReadOnlyList<string> Names => Loaded.Value.Names;
    public static Vector4[] Table => Loaded.Value.Table;
    /// <summary>The scheme our army wears now; may be changed while a battle runs. DIRTSIDE_PAINT=name chooses it from outside ("all": every soldier another).</summary>
    public static int Worn { get => _worn >= 0 ? _worn : Loaded.Value.Usual; set => _worn = Math.Clamp(value, 0, Names.Count - 1); }
    public static int Of(int body) => EveryOne ? body % Names.Count : Worn;
    private static readonly bool EveryOne = Environment.GetEnvironmentVariable("DIRTSIDE_PAINT") == "all";

    private static (string[], Vector4[], int) Load()
    {
        var path = ""; for (var d = new DirectoryInfo(AssetFolder.Find()); d is not null && !File.Exists(path); d = d.Parent) path = Path.Combine(d.FullName, "data", "paint", "schemes.json");
        if (!File.Exists(path)) throw new AssetException("data/paint/schemes.json", "the file is missing");
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }); var names = new List<string>(); var rows = new List<Vector4>();
            foreach (var s in doc.RootElement.GetProperty("schemes"u8).EnumerateArray())
            {
                Vector4 C(string zone, float w = 0) => new(Linear(s.GetProperty(zone).GetString()!), w);
                names.Add(s.GetProperty("name"u8).GetString()!); rows.AddRange([C("plates", s.GetProperty("worn"u8).GetSingle()), C("coat"), C("panel"), C("accent", s.GetProperty("side"u8).GetString() == "right" ? 1 : 0), C("band"), C("marks"), C("spare"), default]);
            }
            var want = Environment.GetEnvironmentVariable("DIRTSIDE_PAINT") ?? ""; var usual = names.FindIndex(n => n.Equals(want, StringComparison.OrdinalIgnoreCase)); if (usual < 0) usual = names.IndexOf(doc.RootElement.GetProperty("wears"u8).GetString()!);
            return ([.. names], [.. rows], Math.Max(0, usual));
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException) { throw new AssetException(path, e.Message, e); }
    }

    private static Vector3 Linear(string hex)
    {
        var v = int.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture); static float L(int b) { var c = b / 255f; return c <= 0.04045f ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f); } return new Vector3(L(v >> 16 & 255), L(v >> 8 & 255), L(v & 255));
    }
}

/// <summary>The paint masks of every painted kind as one texture array, a layer each (crowd.frag's paintMasks).</summary>
public sealed class PaintMasks : IDisposable
{
    private readonly GpuContext _gpu; private readonly VkImage _image; private readonly VmaAllocation _memory;
    public VkImageView View { get; }
    public VkSampler Sampler { get; }

    public PaintMasks(GpuContext gpu, IReadOnlyList<string> files)
    {
        _gpu = gpu; var size = 4; var layers = new byte[Math.Max(1, files.Count)][]; layers[0] = new byte[64];
        if (files.Count > 0)
        {
            var pictures = TextureLoad.DecodeAll(files); /* v0.3.11 (load): side by side */ var images = files.Select((f, i) => (f, pictures[i])).ToArray(); size = images[0].Item2.Width;
            for (var i = 0; i < images.Length; i++) { var (f, d) = images[i]; if (d.Width != size || d.Height != size) throw new AssetException(f, $"every paint mask must be {size} x {size}"); layers[i] = d.Rgba; }
        }
        (_image, _memory, View) = LayerTextures.Upload(gpu, layers, size, VkFormat.R8G8B8A8UNorm);
        Sampler = gpu.Device.CreateSampler(new VkSamplerCreateInfo { MagFilter = VkFilter.Linear, MinFilter = VkFilter.Linear, MipmapMode = VkSamplerMipmapMode.Linear, AddressModeU = VkSamplerAddressMode.ClampToEdge, AddressModeV = VkSamplerAddressMode.ClampToEdge, AddressModeW = VkSamplerAddressMode.ClampToEdge, MaxLod = 16f }, null);
    }

    public void Dispose() { _gpu.Device.DestroyImageView(View, null); _gpu.Allocator.DestroyImage(_image, _memory); _gpu.Device.DestroySampler(Sampler, null); }
}
