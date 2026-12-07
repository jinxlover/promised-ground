using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Dirtside.Assets;

namespace Dirtside.Places;

/// <summary>One vertex as tools/blender/humans/kit.py writes it (32 bytes).</summary>
[StructLayout(LayoutKind.Sequential)]
public struct PlaceVertex
{
    public Vector3 Position;
    public Half U, V;
    public sbyte Nx, Ny, Nz, Nw, Tx, Ty, Tz, Hand;
    /// <summary>The place's own light received, soot, openness, 1 - edge wear.</summary>
    public byte Light, Soot, Open, Whole;
    public byte Layer, Part, Step, Spare;
}

/// <summary>How a part moves with the place's Busy and Full (kit.py keeps the same numbers).</summary>
public enum PartMotion { Still, Spin, Swing, Slide, Scroll, Heap, Stack, Ride, Open }

public readonly record struct PlacePart(PartMotion Type, Vector3 Pivot, Vector3 Axis, float Rate, float Amp);
public readonly record struct PlaceSmoke(Vector3 At, float Radius, float Strength);
/// <param name="Always">Share of its light it gives when the place stands idle.</param>
public readonly record struct PlaceLight(Vector3 At, float Strength, float Radius, float Always);
public sealed record PlaceLevel(PlaceVertex[] Vertices, uint[] Indices, int StillIndices);

/// <summary>A building, machine or pile: assets/places/&lt;kind&gt;.place.</summary>
public sealed record PlaceModel(string Name, Vector3 Min, Vector3 Max, IReadOnlyList<PlaceLevel> Levels, IReadOnlyList<PlacePart> Parts, IReadOnlyList<PlaceSmoke> Smokes, IReadOnlyList<PlaceLight> Lights)
{
    /// <summary>v0.1.1 (bugwire W1, W2): a grown bug work (the head's "grown": true). Each vertex's Spare byte is its code, growth &lt;&lt; 3 | optional
    /// (tools/blender/bugworks/grown.py): it rises by growth order, hurt takes growth away in reverse, the seed leaves out some optional groups.</summary>
    public bool Grown { get; init; }
    /// <summary>v0.1.1 (bugwire W4): how fast it works standing idle, 0..1 (the head's "idle"; 0 when it says none). Its parts turn and its stacks smoke at least this much.</summary>
    public float Idle { get; init; }

    public static string PathOf(string kind) => Path.Combine(AssetFolder.Find(), "places", kind + ".place");
    public static bool Exists(string kind) => File.Exists(PathOf(kind));

    /// <param name="tiles">Metres each material layer covers: texture coordinates are made ready for the shader here.</param>
    public static PlaceModel Load(string path, ReadOnlySpan<float> tiles)
    {
        byte[] file;
        try { file = File.ReadAllBytes(path); } catch (IOException e) { throw new AssetException(path, "the file could not be read", e); }
        if (file.Length < 8 || !file.AsSpan(0, 4).SequenceEqual("DPL1"u8)) throw new AssetException(path, "it is not a place file");
        try
        {
            var length = BitConverter.ToInt32(file, 4); using var json = JsonDocument.Parse(file.AsMemory(8, length)); var r = json.RootElement; var at = 8 + length; var levels = new List<PlaceLevel>();
            foreach (var l in r.GetProperty("levels").EnumerateArray())
            {
                int nv = l.GetProperty("vertices").GetInt32(), ni = l.GetProperty("indices").GetInt32();
                var v = MemoryMarshal.Cast<byte, PlaceVertex>(file.AsSpan(at, nv * 32)).ToArray(); at += nv * 32; var i = MemoryMarshal.Cast<byte, uint>(file.AsSpan(at, ni * 4)).ToArray(); at += ni * 4;
                foreach (ref var x in v.AsSpan())
                {
                    if (x.Layer >= tiles.Length) throw new AssetException(path, $"material layer {x.Layer} does not exist");
                    x.U = (Half)((float)x.U / tiles[x.Layer]); x.V = (Half)((float)x.V / tiles[x.Layer]);
                }
                if (i.Any(k => k >= nv)) throw new AssetException(path, "an index points outside the vertices");
                levels.Add(new PlaceLevel(v, i, l.GetProperty("still").GetInt32()));
            }
            return new PlaceModel(r.GetProperty("name").GetString()!, Three(r.GetProperty("min")), Three(r.GetProperty("max")), levels,
                r.GetProperty("parts").EnumerateArray().Select(p => new PlacePart((PartMotion)p.GetProperty("type").GetInt32(), Three(p.GetProperty("pivot")), Three(p.GetProperty("axis")), p.GetProperty("rate").GetSingle(), p.GetProperty("amp").GetSingle())).ToArray(),
                r.GetProperty("smokes").EnumerateArray().Select(s => new PlaceSmoke(Three(s), s[3].GetSingle(), s[4].GetSingle())).ToArray(),
                r.GetProperty("lights"u8).EnumerateArray().Select(s => new PlaceLight(Three(s), s[3].GetSingle(), s[4].GetSingle(), s[5].GetSingle())).ToArray())
            { Grown = r.TryGetProperty("grown"u8, out var g) && g.ValueKind == JsonValueKind.True, Idle = r.TryGetProperty("idle"u8, out var idle) && idle.ValueKind == JsonValueKind.Number ? Math.Clamp(idle.GetSingle(), 0, 1) : 0 };
        }
        catch (Exception e) when (e is not AssetException) { throw new AssetException(path, $"the file is damaged ({e.Message})", e); }
        static Vector3 Three(JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle());
    }
}
