namespace Dirtside.Sim;

// v0.3 (online war; E:/Dirtside-data/mp-prep/00-plan.md 2.4, 2.7; docs/ONLINE.md "Pages", "Ready" and section 11): the ground's heights by page, so the guest's ground can be checked
// against the host's and mended, and the host's ground changes replayed on the guest's ground. Heights (Shape) only are checked, never Soil: each PC paints its own soil.
// Pages are the finest level's, 64 x 64 cells, made only where the ground changed. A page whose heights are all untouched counts as no page (feet make pages that change no height).
public sealed partial class Earth
{
    /// <summary>The finest pages there are now (x, z page numbers), as many as fit; returns how many there are in all.</summary>
    public int CopyPageKeys(Span<(int X, int Z)> into)
    {
        var n = 0; foreach (var p in _pages[0].Values) { if (n < into.Length) into[n] = (p.X, p.Z); n++; } return n;
    }

    /// <summary>One page's heights (Shape, <see cref="PageCells"/> squared, rows from the lowest z) into <paramref name="into"/>. False: no such page (the ground there is untouched;
    /// a guest that has a page there is sent <see cref="Untouched"/> for every cell).</summary>
    public bool CopyHeights(int x, int z, Span<uint> into)
    {
        if (!_pages[0].TryGetValue(Key(x, z), out var p)) return false; p.Shape.AsSpan(0, Math.Min(into.Length, p.Shape.Length)).CopyTo(into); return true;
    }

    /// <summary>A number for one page's heights (0 for a page that isn't there, or whose heights are all untouched): two PCs with the same heights get the same number.</summary>
    public ulong HeightHash(int x, int z) => _pages[0].TryGetValue(Key(x, z), out var p) ? Hash(p.Shape, x, z) : 0;

    /// <summary>A number for all the heights: the pages' numbers mixed in no particular order (so it doesn't depend on the order pages were made in). Pages of feet alone add nothing.</summary>
    public ulong HeightHash() { ulong h = 0; foreach (var p in _pages[0].Values) h += Hash(p.Shape, p.X, p.Z); return h; }

    private static ulong Hash(uint[] shape, int x, int z)
    {
        var h = 14695981039346656037UL ^ (ulong)(uint)x << 32 ^ (uint)z; var any = false; foreach (var s in shape) { any |= s != Untouched; h ^= s; h *= 1099511628211UL; } return any ? h : 0;
    }

    /// <summary>The guest takes one page's heights from the host as they are: the page is made if needed, the coarser levels, the trench flag, the liquid and the change list
    /// (<see cref="Changes"/>) follow, so the picture redraws it. A bad page is dropped (see <see cref="TrySetHeights"/>).</summary>
    public void SetHeights(int x, int z, ReadOnlySpan<uint> heights) => TrySetHeights(x, z, heights);

    /// <summary>As <see cref="SetHeights"/>; false: refused and nothing changed (not <see cref="PageCells"/> squared heights, a page off the map, or a height that is no sane number).</summary>
    public bool TrySetHeights(int x, int z, ReadOnlySpan<uint> heights)
    {
        const int cells = PageCells * PageCells; if (heights.Length != cells) return false;
        var edge = Land.HalfSize + PageMetres * 2; if (x * PageMetres < -edge || (x + 1) * PageMetres > edge || z * PageMetres < -edge || (z + 1) * PageMetres > edge) return false;
        var trench = false; foreach (var s in heights) { float r = Rise(s), t = Trench(s); if (!float.IsFinite(r) || !float.IsFinite(t) || MathF.Abs(r) > 500 || t < 0 || t > NoTrench + 0.01f) return false; trench |= t < NoTrench; }
        var page = Make(0, x, z); heights.CopyTo(page.Shape); page.Trench |= trench; page.Feet = false;
        int x0 = x * PageCells, z0 = z * PageCells; Coarser(x0, z0, x0 + PageCells - 1, z0 + PageCells - 1, trench);
        _changes.Add(new EarthChange(x * PageMetres, z * PageMetres, (x + 1) * PageMetres, (z + 1) * PageMetres, true, trench));
        _liquid.Reground((float)((x + 0.5) * PageMetres), (float)((z + 0.5) * PageMetres), (float)PageMetres * 0.75f + 0.5f); return true;
    }

    // ---- The guest's replay of the host's ground changes (GroundOps.Replay): the same Earth calls the host's Footing made, and the same liquid calls after them.

    /// <summary>A crater as the host's was: its slump done now (the host's was), or left for the Settle op that follows (the host's waited).</summary>
    internal void CraterAgain(float x, float z, float r, float age, bool slumpWaited)
    {
        Crater(x, z, r, age, slumpWaited ? 2 : 1); _liquid.Crater(x, z, r, r * 3.2f + SlumpMargin + 0.5f);
    }

    /// <summary>A slump that waited on the host, done here when the host did it (Footing.Settle).</summary>
    internal void SettleAgain(float x, float z, float reach)
    {
        if (_rules.SlumpRounds > 0) SlumpNow(x, z, reach, true); _liquid.Reground(x, z, reach + 0.5f);
    }
}
