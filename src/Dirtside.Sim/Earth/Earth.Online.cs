namespace Dirtside.Sim;

// v0.3 contract (online war; E:/Dirtside-data/mp-prep/00-plan.md 2.4, 2.7; docs/ONLINE.md "Pages" and "Ready"): the ground's heights by page, so the guest's ground can be checked
// against the host's and mended. Heights (Shape) only, never Soil: each PC paints its own soil. Pages are the finest level's, 64 x 64 cells, made only where the ground changed.
public sealed partial class Earth
{
    /// <summary>The finest pages there are now (x, z page numbers), as many as fit; returns how many there are in all.</summary>
    public int CopyPageKeys(Span<(int X, int Z)> into)
    {
        var n = 0; foreach (var p in _pages[0].Values) { if (n < into.Length) into[n] = (p.X, p.Z); n++; } return n;
    }

    /// <summary>One page's heights (Shape, <see cref="PageCells"/> squared, rows from the lowest z) into <paramref name="into"/>. False: no such page (the ground there is untouched).</summary>
    public bool CopyHeights(int x, int z, Span<uint> into)
    {
        if (!_pages[0].TryGetValue(Key(x, z), out var p)) return false; p.Shape.AsSpan(0, Math.Min(into.Length, p.Shape.Length)).CopyTo(into); return true;
    }

    /// <summary>A number for one page's heights (0 for a page that isn't there): two PCs with the same heights get the same number.</summary>
    public ulong HeightHash(int x, int z) => _pages[0].TryGetValue(Key(x, z), out var p) ? Hash(p.Shape, x, z) : 0;

    /// <summary>A number for all the heights: the pages' numbers mixed in no particular order (so it doesn't depend on the order pages were made in).</summary>
    public ulong HeightHash() { ulong h = 0; foreach (var p in _pages[0].Values) h += Hash(p.Shape, p.X, p.Z); return h; }

    private static ulong Hash(uint[] shape, int x, int z)
    {
        var h = 14695981039346656037UL ^ (ulong)(uint)x << 32 ^ (uint)z; foreach (var s in shape) { h ^= s; h *= 1099511628211UL; } return h;
    }

    /// <summary>The guest takes one page's heights from the host as they are: the page is made if needed, the coarser levels, the trench flag, the liquid and the change list
    /// (<see cref="Changes"/>) follow, so the picture redraws it. Wave 0 stub: does nothing. mp-sim fills it.</summary>
    public void SetHeights(int x, int z, ReadOnlySpan<uint> heights) { }
}
