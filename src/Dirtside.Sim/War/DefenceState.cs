namespace Dirtside.Sim.Battle;

/// <summary>
/// v0.1.2 (defences W3, B10 3-6): what the war keeps of its line defences and spotlights, in fixed arrays sized once (nothing is made while the war runs). Saved with the war.
/// <para>Pieces: every length of barbed wire (a picket and its coils, wire.every metres) and every tank trap (traps.every metres along, traps.rows staggered rows) of every wire or trap
/// line, each with its own health and state. A line holds a run of them (<see cref="First"/>, <see cref="Count"/>, by the building's place; <see cref="Owner"/> its Number). The
/// pieces are found by place through a fixed hash of 8 m squares (<see cref="PieceHash"/>), made again only when lines come or go, so a body never loops the book.</para>
/// <para>Lights: by the building's place, a spotlight's beam (bearing, how far out, what it holds), its shutters and the resin on its glass.</para>
/// </summary>
internal sealed class DefenceBook
{
    public const int MostPieces = 16384, Places = WarState.Most;
    /// <summary>Piece kinds.</summary>
    public const byte Wire = 1, Trap = 2, Mine = 3; // v0.3.2 (v032-field, G10): a land mine
    /// <summary>Piece states. Laid 0: not built yet. Whole and Hurt stand (they slow and hurt). Cut (wire cut by teeth or blown), Flat (wire pressed down by weight or bodies) and
    /// Thrown (a trap levered or rammed aside) are gaps. 255: the line is gone.</summary>
    public const byte Unlaid = 0, Whole = 1, Hurt = 2, Cut = 3, Flat = 4, Thrown = 5;
    /// <summary>v0.3.2 (v032-field, G10): a mine gone off or broken by a blast (Blown), or dug out by a Biter and carried off (Lifted): an empty hole until Engineers mend the belt.
    /// Found (the view's state 8) is not a state: it is <see cref="Found"/> on a Whole or Hurt mine.</summary>
    public const byte Blown = 6, Lifted = 7, FoundView = 8;
    /// <summary>v0.3.4 (v034-walls, B01, B07): piece kinds Wall (a 3 m iron crib of a wall, a Footing block while it stands) and Ridge (3 m of the bugs' grown bank, raised earth). States: Gap,
    /// a crib never laid because a building of ours (a gate, a tower) stands across it (never sent to the picture); Charred, a Ridge piece that fell to flame (a low burnt hump, no gap in
    /// the ground). Cut is a breached crib and an unburnt Ridge piece gone back to turf.</summary>
    public const byte WallKind = 4, RidgeKind = 5, Gap = 9, Charred = 10;

    // ---- Pieces
    /// <summary>The building's place in WarState.Buildings each piece belongs to (-1: free).</summary>
    public readonly int[] Line = Filled(MostPieces, -1);
    public readonly byte[] Kind = new byte[MostPieces], State = new byte[MostPieces], Row = new byte[MostPieces];
    /// <summary>Its middle on the line's axis (X, Z), the line's way (DX, DZ, a unit), its length along the line, how far along the line its middle is (At, metres from the start),
    /// and where it is drawn (a trap's row stands off the axis by OffX, OffZ).</summary>
    public readonly float[] X = new float[MostPieces], Z = new float[MostPieces], DX = new float[MostPieces], DZ = new float[MostPieces], Len = new float[MostPieces], At = new float[MostPieces],
        OffX = new float[MostPieces], OffZ = new float[MostPieces], Hp = new float[MostPieces];
    /// <summary>v0.3.2 (v032-field, G10), mines only: Found, the bugs know where it lies (a Biter sniffed it, or one of its belt went off near it); Claim, the Biter sent to dig it out
    /// (its body Id + 1; 0 none). Arrays may be missing in an older save: <see cref="MinesReady"/>.</summary>
    public bool[] Found = new bool[MostPieces]; public int[] Claim = new int[MostPieces];
    /// <summary>v0.3.5 (contract; v035-siege, C14): a wall's crib is plated (steel faced; walls.plateHp). Cleared where a line's pieces are freed (v035-siege).</summary>
    public readonly bool[] Plated = new bool[MostPieces];
    /// <summary>v0.3.2 (v032-field): a mine is hashed this far round (a Biter sniffs it from there; mines.sniff), set by the war before hashing.</summary>
    [Save.Made("set from the numbers each step")] public float MineReach = 2.5f;
    /// <summary>The mine arrays are there (an older save made without them gets them now). One thread.</summary>
    public void MinesReady() { if (Found is null || Found.Length != MostPieces) Found = new bool[MostPieces]; if (Claim is null || Claim.Length != MostPieces) Claim = new int[MostPieces]; }
    /// <summary>The pieces in use run from 0 to N (gaps where a line was taken away); Version changes when lines come or go (the hash is made again).</summary>
    public int N, Version;

    // ---- By building place
    /// <summary>A line's first piece and how many; Owner: the building's Number they were made for (0: none), so a place given to another building is never read as this one.</summary>
    public readonly int[] First = new int[Places], Count = new int[Places], Owner = new int[Places];

    // ---- Spotlights, by building place
    /// <summary>LightOwner: the spotlight's Number (0: none). Bearing: where the beam points now (radians, as Yaw); Out: how far out its pool is (m). Mode: 0 sweeping, 1 pointed, 2 holding on bugs.
    /// Way: +1 or -1, the way the sweep goes. AimBearing, AimOut: where it was pointed. HoldUntil: holding on bugs until (tick). ShutUntil: the shutters are shut until (tick).
    /// Blinded: resin on the glass; Clean: team-seconds of wiping done. PoolX, PoolZ: where the pool falls now; Shines: it shines now.</summary>
    public readonly int[] LightOwner = new int[Places], HoldUntil = new int[Places], ShutUntil = new int[Places];
    public readonly float[] Bearing = new float[Places], Out = new float[Places], AimBearing = new float[Places], AimOut = new float[Places], Clean = new float[Places], PoolX = new float[Places], PoolZ = new float[Places];
    public readonly byte[] Mode = new byte[Places]; public readonly sbyte[] Way = new sbyte[Places]; public readonly bool[] Blinded = new bool[Places], Shines = new bool[Places];

    // ---- Shield bugs filling our trench and bank stretches: (building place, stretch, seconds of work), a small table.
    public const int MostFills = 256;
    public readonly int[] FillPlace = Filled(MostFills, -1), FillOwner = new int[MostFills]; public readonly byte[] FillStretch = new byte[MostFills]; public readonly float[] FillWork = new float[MostFills];

    // ---- Flashes: blasts light the night for night.flash seconds (x, z, until tick, radius).
    public const int MostFlashes = 128;
    public readonly float[] FlashX = new float[MostFlashes], FlashZ = new float[MostFlashes], FlashR = new float[MostFlashes]; public readonly int[] FlashUntil = new int[MostFlashes]; public int FlashNext;

    // ---- The way maps: 256 m squares whose wire changed since the last half second (merged: one WayMaps.Changed a square).
    public const int MostChanged = 128;
    public readonly int[] ChangedSquare = new int[MostChanged]; public int ChangedN;

    // ---- The hash of pieces by 8 m square (made again from the book; not saved).
    public const float Cell = 8; private const int HashSize = 1 << 17;
    [Save.Made("made again from the pieces when lines come or go (Version)")] private int[]? _keys; [Save.Made("made again with the keys")] private short[]? _vals; [Save.Made("the hash's version; a load makes it again")] private int _hashFor = -1;
    [Save.Made("the planet's half size, set when the hash is made")] private float _half; [Save.Made("set with the half size")] private int _side;

    private static int[] Filled(int n, int v) { var a = new int[n]; Array.Fill(a, v); return a; }

    /// <summary>The square a point lies in, as a key (-1 off the planet).</summary>
    public int Key(float x, float z) { var i = (int)MathF.Floor((x + _half) / Cell); var j = (int)MathF.Floor((z + _half) / Cell); return (uint)i < (uint)_side && (uint)j < (uint)_side ? j * _side + i : -1; }
    private static int Slot(int key) => (int)((uint)key * 2654435761u >> 15) & HashSize - 1;

    /// <summary>The hash is made again when lines came or went since. One thread (the war's step); bodies only read it.</summary>
    public void PieceHash(float half)
    {
        if (_hashFor == Version && _keys is not null && _half == half) return; _half = half; _side = (int)MathF.Ceiling(2 * half / Cell); _keys ??= new int[HashSize]; _vals ??= new short[HashSize]; Array.Fill(_keys, -1); _hashFor = Version;
        var used = 0; for (var p = 0; p < N; p++)
        {
            if (Line[p] < 0) continue; var reach = Kind[p] == Trap ? 3.5f : Kind[p] == Mine ? MathF.Max(1, MineReach) : Kind[p] == RidgeKind ? 3f : 2f; /* v0.3.4 (v034-walls): a Ridge's band is wider */ /* v0.3.2 (v032-field): a mine as far as a Biter sniffs */ float hx = MathF.Abs(DX[p]) * Len[p] * 0.5f + reach + MathF.Abs(OffX[p]), hz = MathF.Abs(DZ[p]) * Len[p] * 0.5f + reach + MathF.Abs(OffZ[p]);
            int i0 = (int)MathF.Floor((X[p] - hx + half) / Cell), i1 = (int)MathF.Floor((X[p] + hx + half) / Cell), j0 = (int)MathF.Floor((Z[p] - hz + half) / Cell), j1 = (int)MathF.Floor((Z[p] + hz + half) / Cell);
            for (var j = Math.Max(0, j0); j <= Math.Min(_side - 1, j1); j++) for (var i = Math.Max(0, i0); i <= Math.Min(_side - 1, i1); i++)
            {
                if (used >= HashSize * 3 / 4) return; var key = j * _side + i; var s = Slot(key); while (_keys[s] != -1) s = (s + 1) & HashSize - 1; _keys[s] = key; _vals[s] = (short)p; used++;
            }
        }
    }

    /// <summary>The pieces registered in the square of x, z (each once), into <paramref name="into"/>; how many. Any thread: reads only.</summary>
    public int PiecesAt(int key, Span<short> into)
    {
        if (_keys is null || key < 0) return 0; var n = 0; var s = Slot(key); while (_keys[s] != -1) { if (_keys[s] == key && n < into.Length) into[n++] = _vals![s]; s = (s + 1) & HashSize - 1; } return n;
    }

    /// <summary>Whether the hash is current (bodies read pieces only then).</summary>
    public bool Ready => _keys is not null && _hashFor == Version;

    /// <summary>Room for so many more pieces at the end (after taking the gaps out if need be). One thread.</summary>
    public bool Room(int many, Func<int, bool> standing)
    {
        if (N + many <= MostPieces) return true; Compact(standing); return N + many <= MostPieces;
    }

    /// <summary>The pieces of lines still wanted are moved down over the gaps; each line's First follows. One thread, nothing made.</summary>
    public void Compact(Func<int, bool> standing)
    {
        var to = 0; for (var p = 0; p < N; p++)
        {
            var l = Line[p]; if (l < 0 || !standing(l)) { continue; }
            if (to != p) { Line[to] = l; Kind[to] = Kind[p]; State[to] = State[p]; Row[to] = Row[p]; X[to] = X[p]; Z[to] = Z[p]; DX[to] = DX[p]; DZ[to] = DZ[p]; Len[to] = Len[p]; At[to] = At[p]; OffX[to] = OffX[p]; OffZ[to] = OffZ[p]; Hp[to] = Hp[p]; Found[to] = Found[p]; Claim[to] = Claim[p]; Plated[to] = Plated[p]; /* v0.3.5 (v035-siege, C14) */ }
            if (p == First[l]) First[l] = to; to++;
        }
        for (var p = to; p < N; p++) { Line[p] = -1; Plated[p] = false; /* v0.3.5 (v035-siege, C14) */ } for (var l = 0; l < Places; l++) if (Owner[l] != 0 && !standing(l)) { Owner[l] = 0; Count[l] = 0; } N = to; Version++;
    }

    // ---- Our trench and bank lines by 8 m square: points every 3 m of their dug stretches (building place x 64 + stretch), made again every two seconds, so a Shield bug finds the stretch
    // it stands at without looping the buildings. Not saved.
    private const int StretchSize = 1 << 15;
    [Save.Made("made again every two seconds from the lines")] private int[]? _sKeys, _sVals; [Save.Made("counted while made")] private int _sUsed;
    public void BeginStretches() { _sKeys ??= new int[StretchSize]; _sVals ??= new int[StretchSize]; Array.Fill(_sKeys, -1); _sUsed = 0; }
    public void AddStretch(float x, float z, int place, int stretch)
    {
        var key = Key(x, z); if (key < 0 || _sKeys is null || _sUsed >= StretchSize * 3 / 4) return; var s = Slot(key) & StretchSize - 1; var v = place * 64 + stretch;
        for (var t = s; _sKeys[t] != -1; t = (t + 1) & StretchSize - 1) if (_sKeys[t] == key && _sVals![t] == v) return; // once a square
        while (_sKeys[s] != -1) s = (s + 1) & StretchSize - 1; _sKeys[s] = key; _sVals![s] = v; _sUsed++;
    }
    /// <summary>The stretches in the square of x, z (place x 64 + stretch); how many. Any thread: reads only.</summary>
    public int StretchesAt(float x, float z, Span<int> into)
    {
        var key = Key(x, z); if (key < 0 || _sKeys is null) return 0; var n = 0; var s = Slot(key) & StretchSize - 1; while (_sKeys[s] != -1) { if (_sKeys[s] == key && n < into.Length) into[n++] = _sVals![s]; s = (s + 1) & StretchSize - 1; } return n;
    }

    /// <summary>A line's pieces are let go (the line is gone or its place is someone else's now). One thread.</summary>
    public void Free(int place) { if (Owner[place] == 0) return; for (var p = First[place]; p < First[place] + Count[place] && p < N; p++) { Line[p] = -1; Found[p] = false; Claim[p] = 0; Plated[p] = false; /* v0.3.5 (v035-siege, C14) */ } Owner[place] = 0; Count[place] = 0; Version++; }
}
