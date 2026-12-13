namespace Dirtside.Sim.Battle;

// v0.1.2 (C0 hook, filled by the defences track W3). The fine way maps ask here what crossing an 8 m cell costs beyond its ground: barbed wire (war.json wire.cost) where a standing piece
// lies in it, read from the defences' book (BattleSim.War.Wire.cs WireCost); its cells are made again when wire comes or goes (merged, once a 256 m square a half second). Any thread: reads only.
internal sealed partial class WayMaps
{
    /// <summary>The war whose wire the maps weigh (set when the war begins or loads).</summary>
    [Save.Made("set by the war when it begins or loads")] internal BattleSim? Wire;

    /// <summary>The extra cost of the cell whose middle is x, z (0: none).</summary>
    private byte ExtraCost(float x, float z) => Wire is { } w ? (byte)Math.Min(200, w.WireCost(x, z) + w.StripWayCost(x, z) /* v0310-strip: an airstrip is crossed, never walked down */) : (byte)0;

    /// <summary>v0.3.1 (v031-bugmove, 03 B.2): what a bug map adds to crossing 64 m square c (the Hive's far danger map), and that map's print (bug maps are made again on the next look after it changed).</summary>
    private int DangerStep(int c) => Wire?.FarDangerStep(c) ?? 0;
    private ulong DangerPrint => Wire?.FarDangerPrint ?? 0;
}
