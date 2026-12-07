namespace Dirtside.Sim.Battle;

// v0.1.2 (C0 hook). OWNER: the defences track (W3). The fine way maps ask here what crossing an 8 m cell costs beyond its ground (barbed wire: war.json wire.cost), from a byte
// grid the defences track keeps (and it makes the cells under new wire again). Today nought everywhere: nothing changes. Any thread (reads only).
internal sealed partial class WayMaps
{
    /// <summary>The extra cost of the cell whose middle is x, z (0: none).</summary>
    private byte ExtraCost(float x, float z) => 0;
}
