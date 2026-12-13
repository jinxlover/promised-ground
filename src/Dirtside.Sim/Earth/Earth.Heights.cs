namespace Dirtside.Sim;

// v0.3.11 (liquid): a page's heights all at once, for the picture's liquid, which takes the ground of a block of 16 m whenever one comes into view or a shell changes it.
public sealed partial class Earth
{
    /// <summary>The heights (<see cref="Height"/>) at the middles of a page's 64 x 64 cells, rows from the lowest z, <paramref name="row"/> numbers from one row to the next.
    /// The same numbers as asking for each, for about a thirtieth of the time: the page is looked up once, and between cell middles there is nothing to mix.</summary>
    public void PageHeights(int px, int pz, Span<float> into, int row)
    {
        double x0 = px * PageMetres, z0 = pz * PageMetres; _ = Base(x0 + 0.125, z0 + 0.125); // makes the page of untouched land
        var page = PageAt(0, px, pz); int ox = px + _blocks * 32, oz = pz + _blocks * 32; var land = (uint)ox < (uint)(_blocks * 64) && (uint)oz < (uint)(_blocks * 64) ? _base[(oz >> 6) * _blocks + (ox >> 6)]?[(oz & 63) * 64 + (ox & 63)] : null;
        for (var j = 0; j < PageCells; j++)
        {
            var line = into.Slice(j * row, PageCells); var z = z0 + (j + 0.5) * Cell; var iz = j >> 2; var fz = ((j & 3) + 0.5f) * Cell;
            if (land is null) for (var i = 0; i < PageCells; i++) line[i] = Base(x0 + (i + 0.5) * Cell, z); // beyond the kept land
            else for (var ix = 0; ix < 16; ix++)
            {
                var at = iz * 17 + ix; float p = land[at], pq = land[at + 1] - p, q = land[at + 17], qq = land[at + 18] - q;
                for (var k = 0; k < 4; k++) { var fx = (k + 0.5f) * Cell; float a = p + pq * fx, b = q + qq * fx; line[ix * 4 + k] = a + (b - a) * fz; }
            }
            if (page is null) continue; var shape = page.Shape.AsSpan(j * PageCells, PageCells);
            for (var i = 0; i < PageCells; i++)
            {
                var s = shape[i]; if (s == Untouched) continue; var h = line[i]; var top = h + Rise(s); var trench = Trench(s); line[i] = trench >= TopHalf ? top : TrenchHeight(h + Lowered(x0 + (i + 0.5) * Cell, z), top, trench);
            }
        }
    }
}
