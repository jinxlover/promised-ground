namespace Dirtside.Sim;

// v0.3 contract (online war; E:/Dirtside-data/mp-prep/00-plan.md 2.4, 2.5; docs/ONLINE.md). Written by Wave 0 with the right signatures and the simplest behaviour; mp-sim fills them.
// Nothing here is used outside an online war: with BattleSim.Online null (every war today) the rules behave exactly as in v0.2.1.

/// <summary>Who plays one side of a war: the person at this PC, a person at another PC (an online war), or the computer.</summary>
public enum PlayedBy : byte { Computer, Here, Far }

/// <summary>v0.3: the far player's seat at the order door. The host's war holds one (<see cref="Battle.BattleSim.Online"/>); the window's NetHost (mp-netwar) is it.
/// While a war holds one it is an online war: the rules refuse cheats and changed numbers at the door, make the far side's own view inside every step
/// (<see cref="Battle.BattleSim.FarShown"/>), and keep the ground record (<see cref="GroundBook"/>). Null: none of that happens.</summary>
public interface IOnlineSeat
{
    /// <summary>The side the person on the other PC plays (<see cref="WarSetup.Far"/>). Never changes while the war holds the seat.</summary>
    Side Far { get; }
}

/// <summary>v0.3: one side's own view of one tick, made by the rules inside Step (ShowFor) into buffers of its own, so the host's own view (Bodies, Places, Tally, the dead as last
/// seen) is never touched. Read on the stepping thread right after Step, before the next one; nothing here is valid after that. Never resized after it is made.</summary>
public sealed class SideShown
{
    /// <summary>The most happenings one tick's view keeps; more are dropped (and Dropped says how many).</summary>
    public const int MostHappenings = 16384;
    public SideShown(int bodies, int places) { Bodies = new BodyView[bodies]; Places = new PlaceView[places]; Happenings = new Happening[MostHappenings]; }
    /// <summary>Whose eyes: the side it was made for.</summary>
    public Side Side { get; internal set; } = Side.Nobody;
    /// <summary>The tick it shows (<see cref="ISimView.Tick"/> after that Step).</summary>
    public long Tick { get; internal set; }
    public readonly BodyView[] Bodies; public int BodiesN { get; internal set; }
    public readonly PlaceView[] Places; public int PlacesN { get; internal set; }
    /// <summary>This tick's happenings that side may see or hear (IWar.Hides through its eyes is false for each), in order.</summary>
    public readonly Happening[] Happenings; public int HappeningsN { get; internal set; }
    /// <summary>Happenings this tick that did not fit.</summary>
    public int Dropped { get; internal set; }
    public ReadOnlySpan<BodyView> BodiesNow => Bodies.AsSpan(0, BodiesN);
    public ReadOnlySpan<PlaceView> PlacesNow => Places.AsSpan(0, PlacesN);
    public ReadOnlySpan<Happening> HappeningsNow => Happenings.AsSpan(0, HappeningsN);
    /// <summary>Empties it for a new tick (the rules only).</summary>
    internal void Begin(Side side, long tick) { Side = side; Tick = tick; BodiesN = PlacesN = HappeningsN = Dropped = 0; }
}

/// <summary>v0.3: what one change of the ground was, so another PC can make the same change to its own ground. Recorded where the rules change the ground (Footing's Crater,
/// Trench, Scoop, Mound, Spiral, Fill; the burrow heaps; feet; ruts; the settled slumps), never inside Earth (the window paints soil onto the same Earth).
/// mp-sim may add kinds at the end; the guest checks <see cref="GroundOps.Known"/>.
/// v0.3 (mp-sim): Scorch added at the end (soil burnt under a wreck and round a busy store). The arguments of every kind: docs/ONLINE.md section 11.</summary>
public enum GroundOpKind : byte { Crater, Trench, Scoop, Mound, Spiral, Fill, Rut, Trample, Wear, Settle, Scorch, /* v0.3.6 (contract; v036-bore, D13): water poured into a bore's bowl (docs/ONLINE.md section 14) */ Flood }

/// <summary>v0.3: one recorded change of the ground. X, Z: where (also what the held-back list watches). A..F and Flags: the kind's own arguments, in the order of the
/// Earth or Footing call it replays (mp-sim writes the table into docs/ONLINE.md). Every number is checked finite and inside the map before it is replayed.</summary>
public readonly record struct GroundOp(GroundOpKind Kind, float X, float Z, float A = 0, float B = 0, float C = 0, float D = 0, float E = 0, float F = 0, byte Flags = 0);

/// <summary>v0.3: the record of ground changes for the far side (plan 2.4). A fixed ring read by number, and a fixed list of changes held back because they were made where the far
/// side doesn't watch; each is let out once that side watches the place (as Pend does for the bugs' footsteps). Made once when the war becomes online; never grows.</summary>
public sealed class GroundBook
{
    /// <summary>Changes kept in the ring; a reader that falls further behind gets the changed pages again instead (GroundStream).</summary>
    public const int Kept = 65536;
    /// <summary>Changes held back at most; when full, the oldest held one is let out (a small leak is better than a ground that never matches).</summary>
    public const int MostHeld = 32768;
    private readonly GroundOp[] _ring = new GroundOp[Kept]; private long _next;
    /// <summary>The held changes: a ring too, oldest at _heldAt (v0.3 mp-sim: letting the oldest out costs nothing).</summary>
    private readonly GroundOp[] _held = new GroundOp[MostHeld]; private int _heldAt, _heldN;
    /// <summary>How many changes were ever let out: the number the next one gets.</summary>
    public long Next => _next;
    /// <summary>How many wait, held back.</summary>
    public int Held => _heldN;
    /// <summary>Whether a change changes only the soil (feet, wear, scorch): never checked between the PCs, so one may be merged with a like one or dropped.</summary>
    public static bool SoilOnly(GroundOpKind kind) => kind is GroundOpKind.Trample or GroundOpKind.Wear or GroundOpKind.Scorch;
    /// <summary>A change the far side may see now (the rules only). Feet on the very ground feet just pressed (one of the last 8, within its radius) are merged: a column treads one path.</summary>
    internal void Add(in GroundOp op)
    {
        if (op.Kind == GroundOpKind.Trample) for (var k = Math.Max(0, _next - 8); k < _next; k++) if (Like(_ring[k & (Kept - 1)], op)) return;
        _ring[_next & (Kept - 1)] = op; _next++;
    }
    /// <summary>A change made where the far side doesn't watch (the rules only). Soil alone: merged like feet, and dropped when the list is full; anything else lets the oldest out then.</summary>
    internal void Hold(in GroundOp op)
    {
        if (SoilOnly(op.Kind)) { for (var k = Math.Max(0, _heldN - 8); k < _heldN; k++) if (Like(_held[(_heldAt + k) & (MostHeld - 1)], op)) return; if (_heldN == MostHeld) return; }
        if (_heldN == MostHeld) { Add(_held[_heldAt]); _heldAt = (_heldAt + 1) & (MostHeld - 1); _heldN--; }
        _held[(_heldAt + _heldN) & (MostHeld - 1)] = op; _heldN++;
    }
    private static bool Like(in GroundOp a, in GroundOp b) => a.Kind == b.Kind && (a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z) < b.A * b.A;
    /// <summary>Lets out every held change the test says is watched now, in the order they were made (the rules only, once a tick at most).</summary>
    internal void Release(Func<float, float, bool> watched)
    {
        var k = 0; for (var i = 0; i < _heldN; i++) { var op = _held[(_heldAt + i) & (MostHeld - 1)]; if (watched(op.X, op.Z) && !(op.Kind == GroundOpKind.Settle && WaitsOn(op, k))) Add(op); else _held[(_heldAt + k++) & (MostHeld - 1)] = op; } _heldN = k;
    }
    /// <summary>v0.3 (mp-sim): a slump that waited (Settle) must go out after the crater whose slump it is (a Crater with Flags 1): while such a crater is held within reach, so is the
    /// slump, or the guest would slump first and the crater after it would slump nothing.</summary>
    internal bool WaitsForCrater(in GroundOp settle) => WaitsOn(settle, _heldN);
    /// <summary>Whether one of the first n held changes is a crater whose slump waited, within reach of this Settle.</summary>
    private bool WaitsOn(in GroundOp settle, int n)
    {
        for (var i = 0; i < n; i++)
        {
            ref readonly var c = ref _held[(_heldAt + i) & (MostHeld - 1)]; if (c.Kind != GroundOpKind.Crater || (c.Flags & 1) == 0) continue;
            float dx = c.X - settle.X, dz = c.Z - settle.Z, r = c.A + settle.A + 1; if (dx * dx + dz * dz < r * r) return true;
        }
        return false;
    }
    /// <summary>v0.3 (mp-sim): whether a held change of the heights lies within reach of this box (metres): the far side's ground there differs from the host's on purpose until it is let
    /// out, so a page whose height number differs there must not be sent (it would show what the fog hides). Reach: how far one change can reach from its X, Z.</summary>
    public bool HoldsIn(double x0, double z0, double x1, double z1, float reach = 48)
    {
        for (var i = 0; i < _heldN; i++) { ref readonly var op = ref _held[(_heldAt + i) & (MostHeld - 1)]; if (SoilOnly(op.Kind)) continue; if (op.X >= x0 - reach && op.X <= x1 + reach && op.Z >= z0 - reach && op.Z <= z1 + reach) return true; }
        return false;
    }
    /// <summary>The changes from number <paramref name="from"/> on, as many as fit; from moves past them. False: the reader fell more than <see cref="Kept"/> behind and missed some
    /// (it should send the changed pages instead; from is moved to the oldest kept).</summary>
    public bool Copy(ref long from, Span<GroundOp> into, out int n)
    {
        n = 0; var missed = from < _next - Kept; if (missed) from = _next - Kept; if (from < 0) from = 0;
        while (from < _next && n < into.Length) into[n++] = _ring[from++ & (Kept - 1)];
        return !missed;
    }
}

/// <summary>v0.3: the guest's side of the ground record.</summary>
public static class GroundOps
{
    /// <summary>Whether a kind byte from the wire is one this build knows.</summary>
    public static bool Known(byte kind) => kind <= (byte)GroundOpKind.Flood; // v0.3.6 (contract): Flood

    // The most a sane change reaches, so a crafted one can't make the guest work for minutes (the rules' own are far below these).
    private const float MostRadius = 64, MostPiece = 256, MostReach = 160, MostDepth = 30, MostTurns = 32;
    /// <summary>v0.3.6 (contract): the most water one Flood op may pour (litres; the top of war.json bore.flood's range) and over how long (s; bore.floodSeconds' top).</summary>
    private const float MostFlood = 20000000, MostFloodSeconds = 600;

    /// <summary>Makes the same change to this ground as the host's rules made to theirs: heights, liquid and slumps, and the soil of feet, wear and scorch (which no check compares).
    /// Checks every number first; a bad one is dropped.</summary>
    public static void Replay(Earth earth, in GroundOp op) => TryReplay(earth, op);

    /// <summary>As <see cref="Replay"/>; false: dropped (an unknown kind, a number that isn't finite, a place off the map, a size past what the rules ever make).</summary>
    public static bool TryReplay(Earth earth, in GroundOp op)
    {
        var half = (float)earth.Land.HalfSize + 64; if (!Known((byte)op.Kind) || !In(op.X, half) || !In(op.Z, half) || !float.IsFinite(op.A + op.B + op.C + op.D + op.E + op.F)) return false;
        float x = op.X, z = op.Z; var flag = (op.Flags & 1) != 0;
        switch (op.Kind)
        {
            case GroundOpKind.Crater:
                if (!Size(op.A) || op.B < 0 || op.B > 1) return false;
                if ((op.Flags & 2) != 0) { if (op.C <= 0 || op.C > MostDepth) return false; earth.CraterAgain(x, z, op.A, op.B, flag, op.C); return true; } // v0.3.6 (contract; v036-bore): bit 1 deep, C its floor (m)
                earth.CraterAgain(x, z, op.A, op.B, flag); return true;
            case GroundOpKind.Trench: if (!Piece(x, z, op.A, op.B, half)) return false; earth.Dig(x, z, op.A, op.B, (op.Flags & 1) != 0); /* v0.3.4 (v034-walls): bit 0 bare */ Reground(earth, x, z, op.A, op.B, 4); return true;
            case GroundOpKind.Scoop: if (!Piece(x, z, op.A, op.B, half) || MathF.Abs(op.C) > 2) return false; if (op.C == 0) return true; earth.Scoop(x, z, op.A, op.B, op.C); Reground(earth, x, z, op.A, op.B, 4); return true;
            case GroundOpKind.Mound: if (!Size(op.A) || MathF.Abs(op.B) > MostDepth) return false; earth.Mound(x, z, op.A, op.B); earth.Liquid.Reground(x, z, op.A * 1.5f + 0.5f); return true;
            case GroundOpKind.Spiral:
                if (!Size(op.B) || op.C < 0 || op.C > MostDepth || op.D < 0 || op.D > MostTurns || op.E < 1 || op.E > 256 || op.F < 0 || op.F > MostDepth) return false;
                earth.Spiral(x, z, op.A, op.B, op.C, op.D, (int)op.E, op.F); earth.Liquid.Reground(x, z, op.B + 1); return true;
            case GroundOpKind.Fill: if (!Size(op.A)) return false; earth.Fill(x, z, op.A, flag); earth.Liquid.Reground(x, z, op.A + 2.5f); return true; // v0.3.3 (v033-hill): flag: turf
            case GroundOpKind.Rut: if (!Piece(x, z, op.A, op.B, half) || op.C < 0 || op.C > 8) return false; earth.Rut(x, z, op.A, op.B, op.C, flag); return true;
            case GroundOpKind.Trample: if (!Size(op.A) || op.B < 0 || op.B > 4) return false; earth.Trample(x, z, op.A, op.B); return true;
            case GroundOpKind.Wear: if (!Size(op.A) || op.B < 0 || op.B > 4) return false; earth.Wear(x, z, op.A, op.B, flag); return true;
            case GroundOpKind.Settle: if (op.A <= 0 || op.A > MostReach) return false; earth.SettleAgain(x, z, op.A); return true;
            case GroundOpKind.Scorch: if (!Size(op.A)) return false; earth.Scorch(x, z, op.A); return true;
            case GroundOpKind.Flood: if (!Size(op.C) || op.B <= 0 || op.B > MostFloodSeconds || op.A <= 0 || op.A > MostFlood) return false; earth.FloodAgain(x, z, op.A, op.B, op.C); return true; // v0.3.6 (contract; v036-bore): A litres, B seconds, C radius
        }
        return false;
    }
    private static bool In(float v, float half) => float.IsFinite(v) && v >= -half && v <= half;
    private static bool Size(float r) => r > 0 && r <= MostRadius;
    private static bool Piece(float x0, float z0, float x1, float z1, float half) => In(x1, half) && In(z1, half) && (x1 - x0) * (x1 - x0) + (z1 - z0) * (z1 - z0) <= MostPiece * MostPiece;
    private static void Reground(Earth earth, float x0, float z0, float x1, float z1, float more) { var reach = MathF.Sqrt((x1 - x0) * (x1 - x0) + (z1 - z0) * (z1 - z0)) / 2 + more; earth.Liquid.Reground((x0 + x1) / 2, (z0 + z1) / 2, reach); }
}
