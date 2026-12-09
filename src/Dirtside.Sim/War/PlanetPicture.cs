using System.Numerics;

namespace Dirtside.Sim;

/// <summary>What a planet looks like on a map: colours worked out from its <see cref="Overview"/>, for the preview, the minimap and the tools. Only the land; whoever shows it draws headquarters and ore over it.</summary>
public static class PlanetPicture
{
    // By PlanetLand.Looks. The colour of the open ground; everything else is shaded from it.
    private static readonly Vector3[] Open = [new(176, 160, 104), new(146, 152, 96), new(150, 140, 126), new(112, 138, 120), new(160, 138, 116), new(116, 110, 116), new(204, 180, 128), new(102, 136, 88), new(194, 194, 184), new(132, 98, 86)];
    private static readonly Vector3 Deep = new(40, 74, 96), Shallow = new(206, 190, 140), Rock = new(98, 86, 78), Tree = new(52, 68, 44), Gap = new(226, 196, 120);

    /// <summary>Size x size pixels, four bytes each (red, green, blue, 255), north (low z) first, west (low x) left.</summary>
    /// <param name="ground">v0.1.8 (ui, item 26): the planet's ground colour (0 to 255 each); dry land is turned toward it by <paramref name="share"/>, keeping its light and shade. Water stays blue.</param>
    public static byte[] Draw(Overview o, int size, Vector3 ground = default, float share = 0)
    {
        var rgba = new byte[size * size * 4]; var tall = 1f; foreach (var h in o.Height) tall = MathF.Max(tall, h); float per = o.N / (float)size;
        for (var y = 0; y < size; y++) for (var x = 0; x < size; x++)
        {
            // Each pixel is the mean of the squares under it, so a river is never lost on a small picture.
            int x0 = (int)(x * per), x1 = Math.Max(x0 + 1, (int)((x + 1) * per)), y0 = (int)(y * per), y1 = Math.Max(y0 + 1, (int)((y + 1) * per)); var sum = Vector3.Zero; var n = 0; var wet = 0; var ford = false; for (var j = y0; j < y1; j++) for (var i = x0; i < x1; i++) { var c = j * o.N + i; sum += At(o, i, j, tall, ground, share); n++; if (o.Ground[c] == GroundKind.Water) wet++; ford |= o.Ground[c] == GroundKind.Ford; }
            var v = sum / n; if (wet > 0 && !ford) v = Vector3.Lerp(v, Deep, MathF.Min(1, 0.45f + wet / (float)n)); if (ford) v = Vector3.Lerp(v, Shallow, 0.7f); var p = (y * size + x) * 4; rgba[p] = B(v.X); rgba[p + 1] = B(v.Y); rgba[p + 2] = B(v.Z); rgba[p + 3] = 255;
        }
        return rgba; static byte B(float v) => (byte)Math.Clamp(v + 0.5f, 0, 255);
    }

    private static Vector3 At(Overview o, int i, int j, float tall, Vector3 ground, float share)
    {
        var v = At(o, i, j, tall); var g = o.Ground[j * o.N + i]; if (share <= 0 || g is GroundKind.Water or GroundKind.Ford) return v;
        var light = MathF.Max(1, (ground.X + ground.Y + ground.Z) / 3); return Vector3.Lerp(v, ground * ((v.X + v.Y + v.Z) / 3 / light), Math.Clamp(share, 0, 1));
    }
    private static Vector3 At(Overview o, int i, int j, float tall)
    {
        var c = j * o.N + i; var g = o.Ground[c]; if (g == GroundKind.Water) return Deep; if (g == GroundKind.Ford) return Shallow; // Countries run into one another.
        var v = Vector3.Zero; for (var k = 0; k < 9; k++) { int a = Math.Clamp(i + (k % 3 - 1) * 5, 0, o.N - 1), b = Math.Clamp(j + (k / 3 - 1) * 5, 0, o.N - 1); v += Open[o.Look[b * o.N + a] % Open.Length]; } v = Vector3.Lerp(v / 9, new Vector3(150, 142, 108), 0.35f); v = Vector3.Lerp(v, new Vector3(222, 214, 200), 0.45f * Math.Clamp(o.Height[c] / tall, 0, 1));
        if (g == GroundKind.Wood) v = Vector3.Lerp(v, Tree, 0.62f); else v = Vector3.Lerp(v, Rock, Math.Clamp((o.Slope[c] - 0.16f) * 2.2f, 0, 0.75f)); if (g == GroundKind.Pass) v = Vector3.Lerp(v, Gap, 0.6f);
        float gx = o.Height[j * o.N + Math.Min(i + 1, o.N - 1)] - o.Height[j * o.N + Math.Max(i - 1, 0)], gz = o.Height[Math.Min(j + 1, o.N - 1) * o.N + i] - o.Height[Math.Max(j - 1, 0) * o.N + i]; return v * Math.Clamp(1 + (gx + gz) / Overview.Step * 0.75f, 0.55f, 1.35f);
    }
}
