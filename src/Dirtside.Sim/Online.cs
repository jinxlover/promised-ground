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
/// mp-sim may add kinds at the end; the guest checks <see cref="GroundOps.Known"/>.</summary>
public enum GroundOpKind : byte { Crater, Trench, Scoop, Mound, Spiral, Fill, Rut, Trample, Wear, Settle }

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
    private readonly GroundOp[] _held = new GroundOp[MostHeld]; private int _heldN;
    /// <summary>How many changes were ever let out: the number the next one gets.</summary>
    public long Next => _next;
    /// <summary>How many wait, held back.</summary>
    public int Held => _heldN;
    /// <summary>A change the far side may see now (the rules only).</summary>
    internal void Add(in GroundOp op) { _ring[_next & (Kept - 1)] = op; _next++; }
    /// <summary>A change made where the far side doesn't watch (the rules only).</summary>
    internal void Hold(in GroundOp op) { if (_heldN == MostHeld) { Add(_held[0]); Array.Copy(_held, 1, _held, 0, MostHeld - 1); _heldN--; } _held[_heldN++] = op; }
    /// <summary>Lets out every held change the test says is watched now, in the order they were made (the rules only, once a tick at most).</summary>
    internal void Release(Func<float, float, bool> watched) { var k = 0; for (var i = 0; i < _heldN; i++) { if (watched(_held[i].X, _held[i].Z)) Add(_held[i]); else _held[k++] = _held[i]; } _heldN = k; }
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
    public static bool Known(byte kind) => kind <= (byte)GroundOpKind.Settle;
    /// <summary>Makes the same change to this ground as the host's rules made to theirs: heights, liquid and slumps (never soil). Checks every number first; a bad one is dropped.
    /// Wave 0 stub: does nothing. mp-sim fills it.</summary>
    public static void Replay(Earth earth, in GroundOp op) { }
}
