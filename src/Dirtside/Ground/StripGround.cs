namespace Dirtside.Ground;

/// <summary>
/// v0.3.10 (v0310-picture, issue 89): where the airstrips' and hangars' floors lie, for what stands on them and what may not grow there. The rules' ground is the levelled earth; the planks lie 12 cm above it, so
/// men, vehicles and aircraft are drawn that much higher (<see cref="Lift"/>) and no tree stands there (<see cref="Bare"/>). PlacesPart (StripDraw.cs) makes a new one when a strip or hangar changes and puts it in
/// <see cref="Now"/>; one is never changed, so any thread may read it.
/// </summary>
public sealed class StripGround
{
    /// <summary>One strip, from its home end along DX, DZ. The bits are StripNow's. Links: planks lead from its lanes onto its first piece (a bug player isn't shown where a strip ends, so to him there are none). Gone: it was
    /// taken down, and only its bare ground is left.</summary>
    public struct Strip { public double X, Z; public float DX, DZ, Long, Piece, Level, Lane; public uint Levelled, Stoned, Laid, Right, Left; public bool Links, Gone; }
    /// <summary>A hangar's ground: its middle, facing S, C (the sine and cosine of its yaw); its apron lies before it. Floor: it is built so far that there is one, and it stands.</summary>
    public struct Lot { public double X, Z; public float S, C, Deep, Apron; public bool Floor; }

    /// <summary>The floors as they are now, or null: no strip and no hangar.</summary>
    public static StripGround? Now { get => Volatile.Read(ref _now); set => Volatile.Write(ref _now, value); }
    private static StripGround? _now;
    /// <summary>How far over the rules' ground the floors lie at x, z now. Any thread.</summary>
    public static float Over(double x, double z) => Now?.Lift(x, z) ?? 0;

    public const int Pieces = 32, Sides = 3;
    /// <summary>Every floor's height over the levelled plane (the models' deckY), and the rolled stone's before the planks lie on it.</summary>
    public const float Deck = 0.12f, Stone = 0.07f;
    /// <summary>The planks from a lane over the shoulder onto the strip (strip_link): how high, and from where to where along and beside the strip (m). And how much farther from the strip than its lane's middle a lane's planks
    /// have theirs (strip_lane: z -7 to 5).</summary>
    private const float Link = 0.165f, LinkFrom = 0.9f, LinkTo = 14.1f, LinkWide = 20.3f; public const float LaneOff = 1;
    /// <summary>The planks' half width on the strip and on a lane; one cell of either; how far from a levelled piece the trees are gone.</summary>
    private const float Half = 12, LaneHalf = 6, Cell = 6, Clear = 12, Beside = 2, LotHalf = 15;

    private readonly Strip[] _strips; private readonly Lot[] _lots; private readonly uint[] _open;
    /// <summary>The same for two of these with the same trees gone: a new hole in the planks plants no wood anew.</summary>
    public ulong Trees { get; }

    /// <param name="open">A bit for each cell with a hole down to the ground: strip * 96 + side (0 the strip, 1 its right lane, 2 its left) * 32 + piece.</param>
    public StripGround(ReadOnlySpan<Strip> strips, ReadOnlySpan<Lot> lots, ReadOnlySpan<uint> open, ulong trees) { Trees = trees; _strips = strips.ToArray(); _lots = lots.ToArray(); _open = open.ToArray(); }

    /// <summary>The cell of a floor nx by nz cells at lx, lz from its middle (its own axes).</summary>
    private static int CellAt(float lx, float lz, int nx, int nz) => Math.Clamp((int)MathF.Floor(lz / Cell + nz / 2f), 0, nz - 1) * nx + Math.Clamp((int)MathF.Floor(lx / Cell + nx / 2f), 0, nx - 1);

    /// <summary>How far over the rules' ground the floor lies at x, z: 0 beside it and in its holes. Any thread.</summary>
    public float Lift(double x, double z)
    {
        for (var k = 0; k < _strips.Length; k++)
        {
            ref readonly var s = ref _strips[k]; if (s.Gone) continue; float dx = (float)(x - s.X), dz = (float)(z - s.Z), along = dx * s.DX + dz * s.DZ; if (along < 0 || along >= s.Long) continue; var aside = dx * s.DZ - dz * s.DX; var off = MathF.Abs(aside);
            var mid = s.Level / 2 + s.Lane / 2 + LaneOff; if (off > mid + LaneHalf) continue; var p = Math.Min((int)(along / s.Piece), Pieces - 1); var lz = along - (p + 0.5f) * s.Piece;
            if (off < Half)
            {
                if ((s.Laid >> p & 1) != 0) return (_open[(k * Sides) * Pieces + p] >> CellAt(aside, lz, 6, 5) & 1) != 0 ? 0 : Deck;
                return (s.Stoned >> p & 1) != 0 ? Stone : 0;
            }
            var right = aside > 0; if (s.Links && along is > LinkFrom and < LinkTo && off < LinkWide && (s.Laid & 1 & (right ? s.Right : s.Left)) != 0) return Link;
            if (MathF.Abs(off - mid) >= LaneHalf || ((right ? s.Right : s.Left) >> p & 1) == 0) return 0;
            // A lane's own frame (StripDraw.cs): +Z toward the strip, so +X runs away from home on the right and toward it on the left; its planks' own middle is LaneOff farther out.
            return (_open[(k * Sides + (right ? 1 : 2)) * Pieces + p] >> CellAt(right ? lz : -lz, mid - off, 5, 2) & 1) != 0 ? 0 : Deck;
        }
        foreach (ref readonly var l in _lots.AsSpan())
        {
            if (!l.Floor) continue; float dx = (float)(x - l.X), dz = (float)(z - l.Z), lz = dx * l.S + dz * l.C; if (lz < -l.Deep / 2 || lz > l.Deep / 2 + l.Apron) continue;
            if (MathF.Abs(dx * l.C - dz * l.S) < LotHalf) return Deck;
        }
        return 0;
    }

    /// <summary>Whether no tree stands at x, z: on a levelled piece and 12 m round it, on a lane, on a hangar's ground, also when these are gone. Any thread.</summary>
    public bool Bare(double x, double z)
    {
        foreach (ref readonly var s in _strips.AsSpan())
        {
            float dx = (float)(x - s.X), dz = (float)(z - s.Z), along = dx * s.DX + dz * s.DZ; if (along < -Clear || along > s.Long + Clear) continue; var aside = dx * s.DZ - dz * s.DX; var off = MathF.Abs(aside);
            if (off < s.Level / 2 + Clear && Any(s, s.Levelled, along, Clear)) return true;
            if (off < s.Level / 2 + s.Lane + Beside && Any(s, aside > 0 ? s.Right : s.Left, along, Beside)) return true;
        }
        foreach (ref readonly var l in _lots.AsSpan())
        {
            float dx = (float)(x - l.X), dz = (float)(z - l.Z), lz = dx * l.S + dz * l.C; if (lz > -l.Deep / 2 - Beside && lz < l.Deep / 2 + l.Apron + Beside && MathF.Abs(dx * l.C - dz * l.S) < LotHalf + Beside) return true;
        }
        return false;
    }

    /// <summary>Whether one of the pieces in bits lies within reach m of along (a reach is shorter than a piece).</summary>
    private static bool Any(in Strip s, uint bits, float along, float reach)
    {
        int a = (int)MathF.Floor((along - reach) / s.Piece), b = (int)MathF.Floor((along + reach) / s.Piece); for (var p = Math.Max(a, 0); p <= b && p < Pieces; p++) if ((bits >> p & 1) != 0) return true; return false;
    }
}
