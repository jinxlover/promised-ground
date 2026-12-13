namespace Dirtside.Sim.Battle;

// v0.1.2 (C0 hook, filled by the defences track W3). The fine way maps ask here what crossing an 8 m cell costs beyond its ground: barbed wire (war.json wire.cost) where a standing piece
// lies in it, read from the defences' book (BattleSim.War.Wire.cs WireCost); its cells are made again when wire comes or goes (merged, once a 256 m square a half second). Any thread: reads only.
internal sealed partial class WayMaps
{
    /// <summary>The war whose wire the maps weigh (set when the war begins or loads).</summary>
    [Save.Made("set by the war when it begins or loads")] internal BattleSim? Wire;

    /// <summary>The extra cost of the cell whose middle is x, z (0: none).</summary>
    private byte ExtraCost(float x, float z) => Wire is { } w ? (byte)Math.Min(200, w.WireCost(x, z) + w.StripWayCost(x, z) /* v0310-strip: an airstrip is crossed, never walked down */) : (byte)0;

    /// <summary>v0310-strip: the roads worn within r of x, z end on every square that is airstrip now: a strip laid over a worn way is crossed as any other, and is no road. One thread.</summary>
    internal void Unworn(float x, float z, float r)
    {
        if (Wire is not { } war) return; int x0 = Math.Max(0, (int)((x - r + _half) / Cell)), x1 = (int)((x + r + _half) / Cell), z0 = Math.Max(0, (int)((z - r + _half) / Cell)), z1 = (int)((z + r + _half) / Cell);
        for (var cz = z0; cz <= z1; cz++) for (var cx = x0; cx <= x1; cx++)
        {
            float mx = (cx + 0.5f) * Cell - _half, mz = (cz + 0.5f) * Cell - _half; if (mx >= _half || mz >= _half) continue; var tile = Tiled(mz) * _t + Tiled(mx); if (_road[tile] is not { } road) continue;
            var i = (cz & In - 1) * In + (cx & In - 1); if (road[i] == 0 || !war.OnStrip(mx, mz)) continue; if (road[i] >= 64) { ref var p = ref _paved[BigAt(mx, mz)]; if (p > 0) p--; } road[i] = 0; Worn = Dice.Mix(Worn ^ (ulong)(uint)(tile * 1024 + i));
        }
    }

    /// <summary>v0.3.1 (v031-bugmove, 03 B.2): what a bug map adds to crossing 64 m square c (the Hive's far danger map), and that map's print (bug maps are made again on the next look after it changed).</summary>
    private int DangerStep(int c) => Wire?.FarDangerStep(c) ?? 0;
    private ulong DangerPrint => Wire?.FarDangerPrint ?? 0;
}
