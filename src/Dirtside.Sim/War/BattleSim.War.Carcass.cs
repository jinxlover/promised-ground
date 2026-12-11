namespace Dirtside.Sim.Battle;

// v0.3.5 (v035-bugs, C15; E:/Dirtside-data/v035-prep/plan-v035-bugs.md section 3): the big dead lie as walls. DOCTRINE.md: "A dead Bier is a wall, then iron."
// A dead bug at least carcass.leastMass heavy (the Bier, the Hill bug) that has come to rest on open ground (not carried, not in a room, not aloft) stands as a low Footing block where it lies:
// carcass.wide of its radius each way from its middle, carcass.high of its height tall, turned as it lies. Cover for men of both sides, in the way of feet and wheels (way maps told).
// It has a shadow in the wreck list (WreckKind.Carcass, Wreck.Of = the body's first Id + 1, which a corpse keeps when it moves to another place in the list) holding carcass.ironPerMass
// iron for each unit of its weight. Biters strip it home load by load (BattleSim.War.Strip.cs: every wreck with iron), our labourers may clear it as any wreck (the iron lies as a pile);
// its block lowers as its iron goes, and with its last iron the body is gone and its block with it (CarcassGone). It never rots while it lies as a carcass (IsCarcass, Rot).
// The block stands only once nobody living is inside where it would stand (tried again each second), so nobody is ever shut in. The picture: the dead body as it is (no new model).
// Block keys: WarState.Most * 130 + its place in the wreck list (above every building's place 0..Most and every wall crib's key Most + place x 128 + piece < Most * 129); owner -1 (nobody's:
// bites, rounds and charges at it never land on a building). v0.3.5 review: it lies at most carcass.lies s (then rots, so its nest's places come free); none in a trench; one never
// pushes another wreck or ruin out of a full list, and a full list gives up its oldest carcass first (AddWreck). One thread (the war's step), except the readers marked "any thread". Nothing is made per tick.
public sealed partial class BattleSim
{
    /// <summary>The first Footing key of a carcass's block (its place in the wreck list is added).</summary>
    private const int CarcassKeys = WarState.Most * 130;

    /// <summary>By place in the wreck list, for a Carcass shadow: its block's half size (m), its full height (m), the height it stands at now (0: no block), its wreck's number, and its
    /// body's place in the list + 1 as last found (0 none; checked by its mark before use).</summary>
    private readonly float[] _carcassHalf = new float[WarState.MostWrecks], _carcassFull = new float[WarState.MostWrecks], _carcassHigh = new float[WarState.MostWrecks];
    private readonly int[] _carcassNumber = new int[WarState.MostWrecks], _carcassBody = new int[WarState.MostWrecks];
    /// <summary>By place in the wreck list: its body was found this second.</summary>
    [Save.Made("marked again once a second")] private readonly bool[] _carcassSeen = new bool[WarState.MostWrecks];

    /// <summary>A dead bug's mark in its shadow (Wreck.Of): its first Id + 1, kept when the corpse moves to another place in the list (Regroup's SwapCorpse keeps Born).</summary>
    private static int CarcassMark(in Body b) => (b.Born != 0 ? b.Born : b.Id) + 1;

    /// <summary>A bug of this kind lies as a carcass when dead (carcass.leastMass). Any thread: reads only.</summary>
    private bool BigDead(int kind) => (uint)kind < (uint)_d.Kinds.Length && _d.Kinds[kind].Mass >= MathF.Max(1, _d.Carcass.LeastMass);

    /// <summary>A big dead bug lying where a carcass may stand: dead, still there, not carried, not in a room or a building, not in a trench (v0.3.5 review: it would block our trench).
    /// Any thread: reads only.</summary>
    private bool LiesBig(in Body b) => b.Side == Side.Bugs && b.Act == Act.Dead && !b.Gone && b.Carrier < 0 && !b.InTrench && !InRoom(b) && b.Room == 0 && BigDead(b.Kind);

    /// <summary>The place in the wreck list of the Carcass shadow with this mark, or -1. Any thread: reads only.</summary>
    private int CarcassShadow(int mark)
    {
        if (_w is not { } w) return -1; var list = w.Wrecks; for (var r = 0; r < list.Length; r++) if (list[r].Used && list[r].Kind == WreckKind.Carcass && list[r].Of == mark) return r; return -1;
    }

    /// <summary>Rot: this body is a big dead bug lying as cover (it doesn't rot while it holds iron, up to carcass.lies s: then it rots with what is left, so it never holds its nest's
    /// places for good). Rot asks only for bodies past builders.deadLie, so the search is rare. Any thread: reads only.</summary>
    private bool IsCarcass(int i) => (uint)i < (uint)_b.Length && LiesBig(_b[i]) && _b[i].ActTime <= MathF.Max(1, _d.Carcass.Lies) && CarcassShadow(CarcassMark(_b[i])) >= 0;

    /// <summary>The block's half size (m) of the wreck at place r if it is a Carcass shadow, else 0: how far from its middle a click finds it. Any thread: reads only.</summary>
    private float CarcassHalf(int r) => _w is { } w && (uint)r < (uint)w.Wrecks.Length && w.Wrecks[r] is { Used: true, Kind: WreckKind.Carcass } ? _carcassHalf[r] : 0;

    /// <summary>How far from a Carcass shadow's middle a Biter or a labourer stands to work it: its block's half size and a step (outside the block's corners), or -1 if r is not one.
    /// Any thread: reads only.</summary>
    private float CarcassEdge(int r) => _w is { } w && (uint)r < (uint)w.Wrecks.Length && w.Wrecks[r] is { Used: true, Kind: WreckKind.Carcass } ? _carcassHalf[r] + 1.5f : -1;

    /// <summary>Once a second (Step035, unless the bugs are frozen): every big dead bug lying on the ground has its carcass (made when it has come to rest and nobody is where its block
    /// would stand); a carcass follows its body if it was thrown and lowers as its iron goes; a carcass whose body is no longer there (carried off, gone) is taken away.</summary>
    partial void StepCarcass()
    {
        if (_w is not { } w) return; var list = w.Wrecks; Array.Clear(_carcassSeen);
        for (var i = FirstBug; i < _b.Length; i++)
        {
            ref var b = ref _b[i]; if (b.Act != Act.Dead || b.Gone || !LiesBig(b)) continue; var mark = CarcassMark(b); var r = CarcassShadow(mark);
            if (r >= 0) { _carcassSeen[r] = true; _carcassBody[r] = i + 1; if (b.Air <= 0 && b.VY == 0) RestandCarcass(r, b); continue; }
            if (b.Air > 0 || b.VY != 0 || b.ActTime < 1 || b.ActTime > MathF.Max(1, _d.Carcass.Lies) || !float.IsFinite(b.X + b.Z + b.Yaw)) continue; // still falling, thrown or just fallen: next second (past carcass.lies: it rots)
            LayCarcass(i, b, mark);
        }
        for (var r = 0; r < list.Length; r++) if (list[r].Used && list[r].Kind == WreckKind.Carcass && !_carcassSeen[r]) { var was = list[r]; list[r] = default; w.WreckCount--; UnstandCarcass(r, was); _carcassNumber[r] = 0; }
    }

    /// <summary>A big dead bug becomes a carcass: its shadow in the wreck list (its iron) and its block, if nobody living stands where the block would be.</summary>
    private void LayCarcass(int i, in Body b, int mark)
    {
        var w = _w!; var k = _d.Kinds[b.Kind]; var cd = _d.Carcass; var half = MathF.Max(0.5f, k.Radius * Math.Clamp(cd.Wide, 0, 4)); var high = MathF.Max(0.3f, k.Height * Math.Clamp(cd.High, 0, 1));
        var clear = half * 1.42f + 0.6f; if (CountNear(b.X, b.Z, clear, Side.Humans) > 0 || CountNear(b.X, b.Z, clear, Side.Bugs) > 0) return; // someone is where it would stand: next second
        var iron = Math.Max(1, (int)MathF.Round(k.Mass * MathF.Max(0, cd.IronPerMass))); var number = AddWreck(b.X, b.Z, b.Yaw, WreckKind.Carcass, iron); if (number < 0) return; var list = w.Wrecks;
        for (var r = 0; r < list.Length; r++)
        {
            if (!list[r].Used || list[r].Number != number) continue; list[r].Of = mark; list[r].First = iron;
            _carcassHalf[r] = half; _carcassFull[r] = high; _carcassHigh[r] = 0; _carcassNumber[r] = number; _carcassBody[r] = i + 1; _carcassSeen[r] = true; StandCarcass(r, high); return;
        }
    }

    /// <summary>A carcass's block: where its body lies now (a blast may have moved it) and as high as its iron left (it sinks as Biters strip it, as our ruins do). Stood again only when
    /// it moved a metre or its height changed by 0.3 m, so the way maps are not told every second.</summary>
    private void RestandCarcass(int r, in Body b)
    {
        ref var wr = ref _w!.Wrecks[r]; var want = MathF.Max(0.3f, _carcassFull[r] * (1 - Sunk(wr))); var moved = (b.X - wr.X) * (b.X - wr.X) + (b.Z - wr.Z) * (b.Z - wr.Z) > 1;
        if (!moved && MathF.Abs(want - _carcassHigh[r]) <= 0.3f) return; if (moved) { UnstandCarcass(r, wr); wr.X = b.X; wr.Z = b.Z; wr.Yaw = b.Yaw; } StandCarcass(r, want);
    }

    /// <summary>The block of the Carcass shadow at place r stands (again) at its shadow's spot, high m tall.</summary>
    private void StandCarcass(int r, float high)
    {
        var w = _w!; ref readonly var wr = ref w.Wrecks[r]; var half = _carcassHalf[r];
        _g.Stand(new Block("carcass", wr.X, wr.Z, wr.Yaw, half, half, high), true, CarcassKeys + r, -1); _carcassHigh[r] = high; w.Ways.Changed(wr.X, wr.Z, half * 1.42f + 1); w.CoverVersion++;
    }

    /// <summary>The block of the carcass at place r (its shadow as it was) is taken down, if it stands.</summary>
    private void UnstandCarcass(int r, in Wreck was)
    {
        var w = _w!; if (_carcassHigh[r] <= 0) return; var half = _carcassHalf[r];
        _g.Stand(new Block("carcass", was.X, was.Z, was.Yaw, half, half, _carcassHigh[r]), false, CarcassKeys + r, -1); _carcassHigh[r] = 0; w.Ways.Changed(was.X, was.Z, half * 1.42f + 1); w.CoverVersion++;
    }

    /// <summary>ShadowGone's first line: a Carcass shadow left the list (stripped bare by Biters, cleared by our labourers, or the oldest wreck making room): its block goes, and its body
    /// with it. One thread.</summary>
    partial void CarcassGone(in Wreck was)
    {
        if (was.Kind != WreckKind.Carcass || _w is not { } w) return; var list = w.Wrecks; var at = -1;
        for (var r = 0; r < list.Length && at < 0; r++) if (_carcassNumber[r] == was.Number && (!list[r].Used || list[r].Number == was.Number)) at = r;
        if (at >= 0) { var slot = _carcassBody[at] - 1; UnstandCarcass(at, was); _carcassBody[at] = 0; _carcassNumber[at] = 0; if ((uint)slot < (uint)_b.Length && EndsCarcass(ref _b[slot], was.Of)) return; }
        for (var i = FirstBug; i < _b.Length; i++) if (EndsCarcass(ref _b[i], was.Of)) return; // it moved since it was last found
    }

    /// <summary>The dead body with this mark is gone (its carcass stripped or cleared). False: not this one.</summary>
    private static bool EndsCarcass(ref Body b, int mark) { if (b.Act != Act.Dead || b.Gone || CarcassMark(b) != mark) return false; b.Gone = true; return true; }
}
