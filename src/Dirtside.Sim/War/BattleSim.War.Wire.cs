using System.Numerics;

namespace Dirtside.Sim.Battle;

// v0.1.2 (defences W3; B10 4-6 with the owner's decisions). Barbed wire and tank traps, drawn as lines and built stretch by stretch like trenches (Engineers, the Construction Vehicle,
// and for wire a rifle squad's own engineer). Each line is a run of pieces in the DefenceBook, made when the line is placed and laid as its stretches are built.
// - Wire: a small body (narrower than defences.bigFrom) in the band of a standing piece moves at wire.slow of its pace and, if it is a bug, loses wire.hurt health a second; our men pass at
//   wire.menSlow, unhurt. Big bodies (Shield bugs, Tunnel bugs, our vehicles) walk over it: each crossing does wire.crush to the piece. Biters (and Shield bugs when their Psybug chose to
//   cut) bite it, wire.bite times a bite. A bug that dies in the band presses wire.bodyPress into it, so the dead flatten a gap. Blasts do wire.vsBlast of their damage.
// - Traps: a big body in the band of a standing trap moves at traps.slow (bugs and our vehicles alike). Shield bugs lever traps aside (traps.lever times their strike) when their Psybug
//   chose to clear a lane; the Tunnel bug's crossing rams traps.ram into it. Blasts barely move them (traps.vsBlast).
// - Every defence has health and can be destroyed. A wire or trap line whose pieces are all gone is a ruin. Trenches and banks (q36): a Shield bug of a led nest at our dug line with
//   nobody near fills in that stretch (defences.fill seconds): its done bit clears and Engineers, labourers or the Construction Vehicle dig it again. Builder bugs lay no ramps (q37).
// - The Psybug's choice at the wire (WireChoice): Round (the default; a leaderless or wild nest always), Cut (it has Biters or Shield bugs: they bite a gap, the rest go round to it or wait),
//   Through (the strike, losing more waiting than crossing, or no way round within wire.detourMost and no cutters). Small bugs that go round turn along the wire to the nearer gap or end,
//   and past wire.detourMost they spread along it (the milling) (WireTurn, from the way out). Far off, wire is a cost in the way maps (wire.cost, WayMaps.Extra.cs).
// Bodies move on many threads: they only read the book and write themselves; what they do to a piece is a deed (FxKind.Wall with W = piece + 1), carried out on one thread.
public sealed partial class BattleSim
{
    /// <summary>The deeds on a piece (Fx.V): a bite, a lever, a big body's crossing, a ram, a dead body pressing, and (W at <see cref="FillDeed"/> and above) a Shield bug filling a stretch.</summary>
    private const ushort ByBite = 1, ByLever = 2, ByCrush = 3, ByRam = 4, ByPress = 5, ByBlast = 6, FillDeed = 0x8000;
    /// <summary>v0.3.2 (v032-field, G10): a bug of weight treads on a mine; a Biter sniffs one out; a Biter has dug one loose (BattleSim.War.Mines.cs).</summary>
    private const ushort ByStep = 7, ByFind = 8, ByLift = 9;
    /// <summary>The Psybug's choice at the wire, by nest: Round, Cut, Through.</summary>
    private const byte WireRound = 0, WireCut = 1, WireThrough = 2;

    /// <summary>By body: the wire piece and the trap it stood in at its last step (+1; 0 none), so a crossing is counted once. Written by each body for itself.</summary>
    [Save.Made("where each body stands among the pieces; found again at the next step")] private int[] _onWire = [], _onTrap = [];
    /// <summary>By body: the spotlight (its place + 1) a Blade bug was sent at, or 0.</summary>
    private int[] _rush = [];
    /// <summary>By nest: its Psybug's choice at the wire, when it holds from (tick; the Hive's delay), when it met the wire, and how many it had then.</summary>
    private byte[] _wireChoice = []; private int[] _wireFrom = [], _wireMet = [], _wireAble = [];

    /// <summary>The war's defences, once a tick, before anybody moves (BattleSim.War.cs StepWar): the night now, the spotlights, and twice a second the pieces, the way maps, the stretches,
    /// the Psybugs' choices, spotlight rushers and leftover carriers. One thread.</summary>
    private void StepDefences()
    {
        if (_w is null) return; var bk = Book!; _w.Ways.Wire ??= this; NightNow(); Sized(); MinesStep(bk); bk.PieceHash(_g.Half); // v0.3.2 (v032-field): the mines' reach and arrays (BattleSim.War.Mines.cs)
        if (_tick % 10 == 4) { FormPieces(bk); bk.PieceHash(_g.Half); WayChanges(bk); WireChoices(bk); StepGates(); /* v0.3.4 (v034-walls): what each gate wants (BattleSim.War.Walls.cs) */ }
        SwingGates(); if (_tick % 100 == 61) StepRidges(); // v0.3.4 (v034-walls): the leaves swing each tick; the computer Hive's ridges every five seconds
        if (_tick % 40 == 14) Stretches(bk);
        if (_tick % ISimView.TicksPerSecond == 9) { Rushers(bk); LeftoverCarriers(); }
        if (_tick % ISimView.TicksPerSecond == 16) MineErrands(bk); // v0.3.2 (v032-field, G10): Biters sent for found mines
        StepLights();
    }

    /// <summary>The arrays by body and by nest, sized once (and again after a load if a war grew).</summary>
    private void Sized()
    {
        if (_onWire.Length != _b.Length) { _onWire = new int[_b.Length]; _onTrap = new int[_b.Length]; } if (_rush.Length != _b.Length) _rush = new int[_b.Length];
        if (_wireChoice.Length != _houses.Length) { _wireChoice = new byte[_houses.Length]; _wireFrom = new int[_houses.Length]; _wireMet = new int[_houses.Length]; _wireAble = new int[_houses.Length]; }
    }

    private static bool Lined(Purpose p) => p is Purpose.Wire or Purpose.Traps or Purpose.Mines or Purpose.Wall or Purpose.Ridge; // v0.3.2 (v032-field, G10): land mines are pieces too; v0.3.4 (v034-walls): wall cribs and ridge pieces
    private bool Standing(DefenceBook bk, int p) => bk.State[p] is DefenceBook.Whole or DefenceBook.Hurt && bk.Line[p] >= 0;
    private float PieceHpOf(byte kind) => MathF.Max(1, kind == DefenceBook.Wire ? Wd.PieceHp : kind == DefenceBook.Mine ? Mnd.PieceHp : kind == DefenceBook.WallKind ? Wl.PieceHp : kind == DefenceBook.RidgeKind ? Rd.PieceHp : Trd.PieceHp);
    /// <summary>v0.3.5 (v035-siege, C14): piece p's whole health: a plated crib walls.plateHp, any other its kind's (PieceHpOf).</summary>
    private float PieceFull(DefenceBook bk, int p) => bk.Kind[p] == DefenceBook.WallKind && bk.Plated[p] ? MathF.Max(1, Wl.PlateHp) : PieceHpOf(bk.Kind[p]);
    /// <summary>The piece kind a line of that purpose is made of.</summary>
    private static byte PieceKind(Purpose does) => does switch { Purpose.Wire => DefenceBook.Wire, Purpose.Mines => DefenceBook.Mine, Purpose.Wall => DefenceBook.WallKind, Purpose.Ridge => DefenceBook.RidgeKind, _ => DefenceBook.Trap };
    /// <summary>v0.3.4 (v034-walls): metres between the pieces of a one-row line (wire, a wall's cribs, a Ridge).</summary>
    private float OneRowEvery(Purpose does) => MathF.Max(0.5f, does switch { Purpose.Wall => MathF.Max(Wl.Every, _d.Builders.Longest / 127f), Purpose.Ridge => Rd.Every, _ => Wd.Every }); // v0.3.4 (v034-walls): never more than 127 cribs a wall (each crib's Footing key, Walls.cs StandCrib)

    // ---- The book

    /// <summary>How many pieces a wire or trap line of that length has.</summary>
    private int PieceCount(Purpose does, float length)
    {
        if (does is Purpose.Wire or Purpose.Wall or Purpose.Ridge) return Math.Max(1, (int)MathF.Ceiling(length / OneRowEvery(does) - 0.01f)); var mines = does == Purpose.Mines; // v0.3.2 (v032-field): mines in staggered rows as traps
        var n = Math.Max(1, (int)MathF.Ceiling(length / MathF.Max(0.5f, mines ? Mnd.Every : Trd.Every) - 0.01f)); var rows = Math.Clamp(mines ? Mnd.Rows : Trd.Rows, 1, 6); var c = 0; for (var r = 0; r < rows; r++) c += r % 2 == 1 && n > 1 ? n - 1 : n; return c;
    }

    /// <summary>Pieces the book still has room for (counting the gaps a compaction would close). For the build bar's "Too much wire".</summary>
    private int PiecesFree() { if (_def is not { } bk) return DefenceBook.MostPieces; var used = 0; for (var l = 0; l < DefenceBook.Places; l++) if (bk.Owner[l] != 0) used += bk.Count[l]; return DefenceBook.MostPieces - used; }

    /// <summary>Twice a second: every wire or trap line of ours has its pieces (made once when first seen), laid as its stretches are built; lines gone let theirs go.</summary>
    private void FormPieces(DefenceBook bk)
    {
        var all = _w!.Buildings;
        for (var k = 0; k < DefenceBook.Places; k++)
        {
            if (bk.Owner[k] == 0) continue; if (k >= all.Count || all[k].Number != bk.Owner[k] || RuinGone(all[k])) bk.Free(k); // its place was given to another, or its ruin has faded
        }
        for (var k = 0; k < all.Count && k < DefenceBook.Places; k++)
        {
            var s = all[k]; var d = KindOf(s); if (!Lined(d.Does) || s.Long <= 0 || s.Side != Side.Humans && d.Does != Purpose.Ridge) continue; // v0.3.4 (v034-walls): the bugs' Ridge too
            if (s.Improves >= 0) { PlatingCheck(s); continue; } // v0.3.5 (v035-siege, C14): a plating outline has no pieces of its own: it plates its wall's (BattleSim.War.Plating.cs)
            if (bk.Owner[k] != s.Number) { if (s.Ruin || !MakePieces(bk, s, d.Does)) continue; }
            if (s.Ruin) continue;
            for (var p = bk.First[k]; p < bk.First[k] + bk.Count[k]; p++) if (bk.State[p] == DefenceBook.Unlaid && (s.Built >= 1 || LaidAt(s, bk.At[p]))) { if (bk.Kind[p] >= DefenceBook.WallKind && !LayWallPiece(bk, p, s)) continue; /* v0.3.4 (v034-walls): a crib stands as a block (or waits, or is a gap); a Ridge piece raises its bank */ bk.State[p] = DefenceBook.Whole; bk.Hp[p] = PieceFull(bk, p); /* v0.3.5 (v035-siege, C14): a plated crib its plated health */ bk.Found[p] = false; bk.Claim[p] = 0; if (bk.Kind[p] == DefenceBook.Wire) WayChanged(bk, bk.X[p], bk.Z[p]); }
        }
    }

    /// <summary>A line's pieces, at the end of the book: wire one every wire.every metres; traps one every traps.every metres in traps.rows rows, the odd rows half a step on.</summary>
    private bool MakePieces(DefenceBook bk, Structure s, Purpose does)
    {
        var many = PieceCount(does, s.Long); if (!bk.Room(many, l => l < _w!.Buildings.Count && _w.Buildings[l].Number == bk.Owner[l] && !RuinGone(_w.Buildings[l]))) return false;
        var k = s.Slot; var dir = Along(s); var right = new Vector2(dir.Y, -dir.X); var first = bk.N; var kind = PieceKind(does); var mines = does == Purpose.Mines; // v0.3.2 (v032-field): mines.every along, mines.rows rows mines.across apart
        var oneRow = does is Purpose.Wire or Purpose.Wall or Purpose.Ridge; /* v0.3.4 (v034-walls): cribs and ridge pieces in one row */ var every = oneRow ? OneRowEvery(does) : MathF.Max(0.5f, mines ? Mnd.Every : Trd.Every); var n = Math.Max(1, (int)MathF.Ceiling(s.Long / every - 0.01f)); var step = s.Long / n; var rows = oneRow ? 1 : Math.Clamp(mines ? Mnd.Rows : Trd.Rows, 1, 6);
        var gap = rows > 1 ? mines ? MathF.Max(0.3f, Mnd.Across) : MathF.Max(0.5f, Trd.Half) * 1.2f / (rows - 1) : 0;
        for (var r = 0; r < rows; r++)
            for (var i = 0; i < n; i++)
            {
                var odd = r % 2 == 1; if (odd && n > 1 && i == n - 1) continue; var t = (i + 0.5f + (odd && n > 1 ? 0.5f : 0)) * step; var p = bk.N++; var mid = LinePoint(s, t, 0); var off = right * ((r - (rows - 1) / 2f) * gap);
                bk.Line[p] = k; bk.Kind[p] = kind; bk.State[p] = DefenceBook.Unlaid; bk.Row[p] = (byte)r; bk.X[p] = mid.X; bk.Z[p] = mid.Y; bk.DX[p] = dir.X; bk.DZ[p] = dir.Y; bk.Len[p] = step; bk.At[p] = t; bk.OffX[p] = off.X; bk.OffZ[p] = off.Y; bk.Hp[p] = 0; bk.Found[p] = false; bk.Claim[p] = 0; bk.Plated[p] = kind == DefenceBook.WallKind && PlatingRow(KindOf(s)); /* v0.3.5 (v035-siege, C14): a plated wall drawn new is plated as it is laid */
            }
        bk.First[k] = first; bk.Count[k] = bk.N - first; bk.Owner[k] = s.Number; bk.Version++; return true;
    }

    /// <summary>The way maps hear of wire that came or went: once a 256 m square a half second (B10 critic: merged).</summary>
    private static void WayChanged(DefenceBook bk, float x, float z)
    {
        var sq = (int)MathF.Floor(x / 256) * 4099 + (int)MathF.Floor(z / 256); for (var c = 0; c < bk.ChangedN; c++) if (bk.ChangedSquare[c] == sq) return; if (bk.ChangedN < DefenceBook.MostChanged) bk.ChangedSquare[bk.ChangedN++] = sq;
    }
    private void WayChanges(DefenceBook bk)
    {
        for (var c = 0; c < bk.ChangedN; c++) { var sq = bk.ChangedSquare[c]; var i = (int)MathF.Floor(sq / 4099f + 0.5f); var j = sq - i * 4099; if (j > 2049) { i++; j -= 4099; } else if (j < -2049) { i--; j += 4099; } _w!.Ways.Changed((i + 0.5f) * 256, (j + 0.5f) * 256, 182); }
        bk.ChangedN = 0;
    }

    /// <summary>What a fine way-map cell whose middle is x, z costs beyond its ground: wire.cost where a standing piece of wire lies in it (WayMaps.Extra.cs; any thread: reads only).</summary>
    internal byte WireCost(float x, float z)
    {
        if (_def is not { Ready: true } bk) return 0; Span<short> found = stackalloc short[32]; var n = bk.PiecesAt(bk.Key(x, z), found);
        for (var j = 0; j < n; j++) { var p = found[j]; if (bk.Kind[p] == DefenceBook.Wire && Standing(bk, p) && MathF.Abs(bk.X[p] - x) <= 4 + bk.Len[p] * 0.5f && MathF.Abs(bk.Z[p] - z) <= 4 + bk.Len[p] * 0.5f) return (byte)Math.Clamp(Wd.Cost, 0, 200); } return 0;
    }

    // ---- Where a body stands among the pieces (any thread: reads only)

    /// <summary>The standing piece of that kind whose band holds x, z (wire: wire.half either side; a trap: traps.half), or -1.</summary>
    private int PieceAt(DefenceBook bk, float x, float z, byte kind)
    {
        Span<short> found = stackalloc short[32]; var n = bk.PiecesAt(bk.Key(x, z), found); var half = MathF.Max(0.1f, kind switch { DefenceBook.Wire => Wd.Half, DefenceBook.WallKind => Wl.Half, DefenceBook.RidgeKind => Rd.Half, _ => Trd.Half }); // v0.3.4 (v034-walls): a crib's and a Ridge's band
        for (var j = 0; j < n; j++)
        {
            var p = found[j]; if (bk.Kind[p] != kind || !Standing(bk, p)) continue; float rx = x - bk.X[p], rz = z - bk.Z[p]; var along = rx * bk.DX[p] + rz * bk.DZ[p]; var across = rx * bk.DZ[p] - rz * bk.DX[p];
            if (MathF.Abs(along) <= bk.Len[p] * 0.5f + 0.05f && MathF.Abs(across) <= half) return p;
        }
        return -1;
    }

    /// <summary>The share of his pace a moving body keeps on the ground he stands on (C0's hook in Move.cs, BattleSim.Hooks.Defences.cs). On many threads: reads the book, writes only himself and his
    /// deeds (his piece of the bodies' deeds).</summary>
    private float DefenceSlow(int i)
    {
        if (Flies(i)) return 1; /* v0.3.3 (v033-bomber): a flyer never touches wire or traps */ if (_def is not { Ready: true, N: > 0 } bk || _w is null || (uint)i >= (uint)_onWire.Length) return 1; ref var b = ref _b[i]; if (b.InTrench || b.Riding || b.Gone || b.Act == Act.Dead) return 1;
        var big = Big(b); var slow = 1f; var wire = PieceAt(bk, b.X, b.Z, DefenceBook.Wire); var trap = big ? PieceAt(bk, b.X, b.Z, DefenceBook.Trap) : -1; var fx = _bodyFx[i / Piece];
        if (wire >= 0)
        {
            if (big) { if (_onWire[i] != wire + 1) { ref var f = ref fx.Add(FxKind.Wall, i); f.W = (ushort)(wire + 1); f.V = ByCrush; f.Q = Wd.Crush * (b.Role == Role.Verger ? MathF.Max(1, Vg.Crush) : 1); /* v0.3.3 (v033-hill): a Hill bug presses it flat */ f.X = b.X; f.Z = b.Z; f.At = 0.5f; } } // walks over it, flattening it
            else if (b.Side == Side.Humans) slow = Math.Clamp(Wd.MenSlow, 0, 1); // shin plates and wire cutters: slowed, unhurt
            else { slow = Math.Clamp(Wd.Slow, 0, 1); b.Hp -= MathF.Max(0, Wd.Hurt) * Dt; b.Hurt = MathF.Max(b.Hurt, 0.2f); if (b.Hp <= 0) fx.Add(FxKind.Die, i).At = 0.5f; } // caught, crawling and bleeding
        }
        if (trap >= 0)
        {
            var verger = b.Role == Role.Verger; if (!verger) slow = MathF.Min(slow, Math.Clamp(Trd.Slow, 0, 1)); /* v0.3.3 (v033-hill): a Hill bug isn't held by a trap */ if ((b.Kind == BierKind || verger) && _onTrap[i] != trap + 1) { ref var f = ref fx.Add(FxKind.Wall, i); f.W = (ushort)(trap + 1); f.V = ByRam; f.Q = Trd.Ram * (verger ? MathF.Max(1, Vg.Ram) : 1); f.X = b.X; f.Z = b.Z; f.At = 0.5f; } // the Tunnel bug rams it (and the Hill bug, harder)
        }
        if (b.Side == Side.Humans && !big && PieceAt(bk, b.X, b.Z, DefenceBook.RidgeKind) >= 0) slow = MathF.Min(slow, Math.Clamp(Rd.MenSlow, 0.05f, 1)); // v0.3.4 (v034-walls): our men climb the bugs' Ridge slowly (bugs climb their own at pace)
        if (b.Side == Side.Bugs && (uint)i < (uint)_onMine.Length) { if (b.Role == Role.Verger) VergerTreads(i, ref b, bk, fx); else MineUnderfoot(i, ref b, bk, fx); } // v0.3.2 (v032-field, G10): a mine trodden on or sniffed out (BattleSim.War.Mines.cs); v0.3.3 (v033-hill): a Hill bug's four feet (BattleSim.War.Verger.cs)
        _onWire[i] = wire + 1; _onTrap[i] = trap + 1; return slow;
    }

    // ---- What is done to a piece (one thread)

    /// <summary>A deed on a piece (FxKind.Wall with W = piece + 1), or a Shield bug's work filling a stretch (W from <see cref="FillDeed"/>). From WallStruck (BattleSim.War.BugRules.cs).</summary>
    private void PieceStruck(in Fx f)
    {
        if (_def is not { } bk) return; if (f.W >= FillDeed) { FillWork((int)f.P, f.W - FillDeed, f.Q, f.A); return; }
        var p = f.W - 1; if ((uint)p >= (uint)bk.N || !Standing(bk, p)) return;
        if (f.V is ByStep or ByFind or ByLift) { MineDeed(bk, p, f); return; } // v0.3.2 (v032-field, G10): BattleSim.War.Mines.cs
        if (f.V == ByBite || f.V == ByLever) { var armour = KindOf(_w!.Buildings[bk.Line[p]]).Armour; HurtPiece(bk, p, f.Q * Math.Clamp(0.55f + (f.Y - armour) * 0.25f, 0.02f, 1), f.V, f.A); return; } // teeth against its armour
        HurtPiece(bk, p, f.Q, f.V, f.A);
    }

    /// <summary>A piece loses health: bites count wire.bite (wire) or traps.lever (traps) times, blasts wire.vsBlast or traps.vsBlast. At none, wire is cut (or pressed flat by weight)
    /// and a trap thrown aside; the line's health follows its pieces, and a line with no piece left standing is a ruin. One thread.</summary>
    private void HurtPiece(DefenceBook bk, int p, float damage, ushort by, int from)
    {
        if (!Standing(bk, p) || damage <= 0) return; var wire = bk.Kind[p] == DefenceBook.Wire; var mine = bk.Kind[p] == DefenceBook.Mine; if (mine && _mineBurst) return; // v0.3.2 (v032-field): a mine's own burst never sets off or breaks the next (the belt is staggered for it)
        var kind = bk.Kind[p]; var lineKind = kind >= DefenceBook.WallKind; // v0.3.4 (v034-walls): cribs and ridge pieces
        var times = lineKind ? by == ByBlast ? kind == DefenceBook.WallKind ? bk.Plated[p] ? Wl.PlateBlast /* v0.3.5 (v035-siege, C14) */ : Wl.VsBlast : Rd.VsBlast : 1 : by switch { ByBite => wire ? Wd.Bite : 1, ByLever => wire ? 1 : Trd.Lever, ByBlast => wire ? Wd.VsBlast : mine ? Mnd.VsBlast : Trd.VsBlast, _ => 1 };
        bk.Hp[p] -= damage * MathF.Max(0, times); var full = PieceFull(bk, p); /* v0.3.5 (v035-siege, C14) */ var s = _w!.Buildings[bk.Line[p]];
        if (bk.Hp[p] <= 0 && lineKind) { bk.Hp[p] = 0; bk.State[p] = kind == DefenceBook.RidgeKind && _flaming ? DefenceBook.Charred : DefenceBook.Cut; WallPieceDown(bk, p, s); } // a crib breached, a Ridge piece gone back to turf (or charred)
        else if (bk.Hp[p] <= 0) { bk.Hp[p] = 0; bk.State[p] = mine ? DefenceBook.Blown : wire ? by is ByCrush or ByPress ? DefenceBook.Flat : DefenceBook.Cut : DefenceBook.Thrown; if (mine) { bk.Found[p] = false; bk.Claim[p] = 0; } if (wire) WayChanged(bk, bk.X[p], bk.Z[p]); } // a shelled mine breaks quietly: no blast inside a blast
        else if (bk.Hp[p] < full * 0.5f) bk.State[p] = DefenceBook.Hurt;
        if ((uint)from < (uint)_b.Length && _b[from].Side != s.Side && _b[from].Side != Side.Nobody) { if (_tick - s.HurtAt > 600) { if (s.Side == Side.Humans) Lost(); else BugsLost(); } s.HurtAt = _tick; Fought(bk.X[p], bk.Z[p]); if (s.Side == Side.Bugs) WorkHurt(s); } // v0.3.4 (v034-walls): a Ridge hurt by us wakes its place, as any bug work
        LineHealth(bk, s);
    }

    /// <summary>A wire or trap line's health is its pieces' (in the building's own health). None standing of those laid: it is a ruin.</summary>
    private void LineHealth(DefenceBook bk, Structure s)
    {
        var k = s.Slot; if (bk.Owner[k] != s.Number || bk.Count[k] == 0) return; float sum = 0, most = 0; var laid = 0; var up = 0; // v0.3.5 (v035-siege, C14): each piece against its own whole health (a plated crib's is more)
        for (var p = bk.First[k]; p < bk.First[k] + bk.Count[k]; p++) { if (bk.State[p] is DefenceBook.Unlaid or DefenceBook.Gap) continue; laid++; var up1 = Standing(bk, p); sum += up1 || bk.Kind[p] < DefenceBook.WallKind ? bk.Hp[p] : 0; most += PieceFull(bk, p); if (up1) up++; } // v0.3.4 (v034-walls): a crib under a gate or tower is no part of the wall's health; a breached crib or a fallen Ridge piece counts nothing until it stands again (mended while a body holds its box, it waits at full)
        s.Hp = KindOf(s).Health * (laid == 0 || most <= 0 ? 1 : sum / most); s.Version++; if (laid > 0 && up == 0 && s.Built >= 1) Wreck(s);
    }

    /// <summary>Engineers mend a wire or trap line (team-seconds, as any building): the most hurt pieces first; a cut piece is whole again once it has half its health. True: it was such a line.</summary>
    private bool MendPieces(Structure s, float team)
    {
        if (_def is not { } bk || !Lined(KindOf(s).Does) || bk.Owner[s.Slot] != s.Number) return false; var k = s.Slot; if (bk.Count[k] == 0) return true; var full = bk.Kind[bk.First[k]] == DefenceBook.WallKind && PlatingRow(KindOf(s)) ? MathF.Max(1, Wl.PlateHp) : PieceHpOf(bk.Kind[bk.First[k]]); // v0.3.5 (v035-siege, C14): a plated wall's cribs are mended in its own crib's health
        var give = _d.Builders.Mend * team / MathF.Max(1, KindOf(s).Health) * full * bk.Count[k]; // the building's mending, in pieces' health
        for (var pass = 0; pass < 2 && give > 0; pass++)
            for (var p = bk.First[k]; p < bk.First[k] + bk.Count[k] && give > 0; p++)
            {
                full = PieceFull(bk, p); /* v0.3.5 (v035-siege, C14): each piece to its own whole health */ if (bk.State[p] is DefenceBook.Unlaid or DefenceBook.Gap || bk.Hp[p] >= full && (Standing(bk, p) || bk.Kind[p] < DefenceBook.WallKind) || pass == 0 && Standing(bk, p)) continue; /* v0.3.4 (v034-walls): a mended crib still waiting for its box to empty is tried again */ var add = MathF.Min(give, full - bk.Hp[p]); bk.Hp[p] += add; give -= add;
                if (!Standing(bk, p) && bk.Hp[p] >= full * 0.5f && bk.Kind[p] >= DefenceBook.WallKind && !LayWallPiece(bk, p, s)) continue; // v0.3.4 (v034-walls): a breached crib stands again only with its gap empty; a Ridge piece's bank rises again
                if (!Standing(bk, p) && bk.Hp[p] >= full * 0.5f) { bk.State[p] = DefenceBook.Whole; bk.Found[p] = false; bk.Claim[p] = 0; /* v0.3.2 (v032-field): a mine laid again is hidden again */ if (bk.Kind[p] == DefenceBook.Wire) WayChanged(bk, bk.X[p], bk.Z[p]); } else if (Standing(bk, p)) bk.State[p] = bk.Hp[p] < full * 0.5f ? DefenceBook.Hurt : DefenceBook.Whole;
            }
        LineHealth(bk, s); return true;
    }

    /// <summary>A bug died: in the band of standing wire, its body presses wire.bodyPress into the piece (the dead make a bridge). From Kill (BattleSim.Fight.cs). One thread.</summary>
    private void DiedOnWire(int i)
    {
        if (_def is not { Ready: true } bk) return; ref var b = ref _b[i]; if (b.Side != Side.Bugs || b.InTrench) return; var p = PieceAt(bk, b.X, b.Z, DefenceBook.Wire); if (p >= 0) HurtPiece(bk, p, MathF.Max(0, Wd.BodyPress), ByPress, -1);
    }

    /// <summary>A burst near pieces: each within its near reach takes the blast, less at the edge, times wire.vsBlast or traps.vsBlast (a shell shakes wire loose and hardly moves a trap).</summary>
    private void BlastPieces(float x, float z, float damage, float near)
    {
        if (_def is not { Ready: true, N: > 0 } bk || damage <= 0) return; Span<short> found = stackalloc short[32]; Span<int> keys = stackalloc int[16]; Span<short> done = stackalloc short[64]; int nk = 0, nd = 0; var c = DefenceBook.Cell;
        for (var gz = z - near; gz <= z + near + c; gz += c) for (var gx = x - near; gx <= x + near + c; gx += c) { var key = bk.Key(MathF.Min(gx, x + near), MathF.Min(gz, z + near)); if (key < 0 || nk == keys.Length || keys[..nk].Contains(key)) continue; keys[nk++] = key; } // each square once
        for (var q = 0; q < nk; q++)
        {
            var n = bk.PiecesAt(keys[q], found);
            for (var j = 0; j < n; j++) { var p = found[j]; if (!Standing(bk, p) || done[..nd].Contains(p)) continue; if (nd < done.Length) done[nd++] = p; float px = bk.X[p] + bk.OffX[p], pz = bk.Z[p] + bk.OffZ[p], e = MathF.Sqrt((px - x) * (px - x) + (pz - z) * (pz - z)); if (e < near) HurtPiece(bk, p, damage * (1 - 0.65f * e / near), ByBlast, -1); } // each piece once
        }
    }

    // ---- Shield bugs fill our trenches and flatten our banks (q36)

    /// <summary>Every two seconds: where our trench and bank lines are dug, stretch by stretch, for the Shield bugs to find.</summary>
    private void Stretches(DefenceBook bk)
    {
        bk.BeginStretches(); var all = _w!.Buildings;
        for (var k = 0; k < all.Count && k < DefenceBook.Places; k++)
        {
            var s = all[k]; var wall = IsWallLine(s); /* v0.3.5 (v035-siege, C14): never a plating outline */ if (s.Ruin || s.Side != Side.Humans || s.Long <= 0 || !Dug(KindOf(s)) && !wall) continue; var n = StretchCount(s); // v0.3.4 (v034-walls): a wall's open ditch stretches too (Shield bugs fill them, Hill bugs find the wall)
            for (var j = 0; j < n && j < 64; j++) { if (!LaidSpan(s, j, out var lo, out var hi) || wall && (s.Ditch >> j & 1) != 0) continue; for (var t = lo; t <= hi + 0.01f; t += 3) { var at = LinePoint(s, MathF.Min(t, hi), 0); bk.AddStretch(at.X, at.Y, k, j); } }
        }
    }

    /// <summary>The dug stretch of our trench or bank a body at x, z stands at (within 3.5 m), as place x 64 + stretch, or -1. Any thread: reads only.</summary>
    private int StretchNear(DefenceBook bk, float x, float z)
    {
        Span<int> found = stackalloc int[16]; var n = bk.StretchesAt(x, z, found); var all = _w!.Buildings; var best = -1; var bd = 3.5f * 3.5f;
        for (var j = 0; j < n; j++)
        {
            var v = found[j]; var k = v / 64; var st = v % 64; if ((uint)k >= (uint)all.Count) continue; var s = all[k]; if (s.Ruin || s.Long <= 0 || !LaidSpan(s, st, out var lo, out var hi)) continue;
            var wall = KindOf(s).Does == Purpose.Wall; if (wall && (s.Ditch >> st & 1) != 0) continue; var t = Math.Clamp(Metre(s, x, z), lo, hi); var at = wall ? WallDitch(s, t) : LinePoint(s, t, 0); var d = (at.X - x) * (at.X - x) + (at.Y - z) * (at.Y - z); if (d < bd) { bd = d; best = v; } // v0.3.4 (v034-walls): a wall's stretch is its ditch
        }
        return best;
    }

    /// <summary>Seconds of a Shield bug's work on stretch st of the line at place k; at defences.fill it is filled in (trench) or flattened (bank). One thread.</summary>
    private void FillWork(int k, int st, float seconds, int by)
    {
        var bk = _def!; var all = _w!.Buildings; if ((uint)k >= (uint)all.Count || st >= 64) return; var s = all[k]; if (s.Ruin || s.Long <= 0 || !LaidSpan(s, st, out _, out _)) return;
        var at = -1; var free = -1; for (var c = 0; c < DefenceBook.MostFills; c++) { if (bk.FillPlace[c] == k && bk.FillOwner[c] == s.Number && bk.FillStretch[c] == st) { at = c; break; } if (free < 0 && (bk.FillPlace[c] < 0 || bk.FillOwner[c] != all[Math.Min(bk.FillPlace[c], all.Count - 1)].Number)) free = c; }
        if (at < 0) { if (free < 0) return; at = free; bk.FillPlace[at] = k; bk.FillOwner[at] = s.Number; bk.FillStretch[at] = (byte)st; bk.FillWork[at] = 0; }
        bk.FillWork[at] += seconds; if ((uint)by < (uint)_b.Length) { if (_tick - s.HurtAt > 600) Lost(); s.HurtAt = _tick; Fought(s.X, s.Z); }
        if (bk.FillWork[at] < MathF.Max(0.1f, Dd.Fill)) return; bk.FillPlace[at] = -1; FillStretch(s, st);
    }

    /// <summary>Stretch st of a trench or bank line is filled in or flattened: the earth put back along it, its dug metres and its done bit cleared, so it is an outline to dig again.
    /// v0.3.3 (v033-hill): turf: laid back as untouched ground (a Hill bug's blade; the Shield bug's fill stays bare, pressed earth).</summary>
    private void FillStretch(Structure s, int st, bool turf = false)
    {
        if (KindOf(s).Does == Purpose.Wall) { FillDitch(s, st, turf); return; } // v0.3.4 (v034-walls): a wall's ditch is filled, its cribs stand (BattleSim.War.Walls.cs)
        Pieces(s); if (!LaidSpan(s, st, out var lo, out var hi)) return; var trench = KindOf(s).Does == Purpose.Trench; var r = trench ? 1.8f : MathF.Max(1.5f, _d.Builders.BankRadius);
        for (var t = lo; t <= hi + 0.01f; t += 2) { var p = LinePoint(s, MathF.Min(t, hi), 0); GroundFill(p.X, p.Y, r, s.Side, turf); _h.Add(new Happening(HappeningKind.Ground, 0, -1, -1, (ushort)GroundShape.Fill, p.X, p.Y, 0, turf ? new Vector3(0, 1, 0) : default, r)); }
        UndoStretch(s, st, lo, hi);
    }

    /// <summary>v0.3.3 (v033-hill): the bookkeeping half of <see cref="FillStretch"/>: stretch st (laid from lo to hi metres) is an outline again (its dug metres and done bit cleared,
    /// the line's Laid and Built counted again, "Waiting for Engineers"), cover and the ways told. The ground is the caller's. One thread.</summary>
    private void UndoStretch(Structure s, int st, float lo, float hi)
    {
        Pieces(s); s.Got![st] = 0; s.Put![st] = 0; s.Dug &= ~(1UL << st); s.FromEnd &= ~(1UL << st); var got = 0f; var n = StretchCount(s); var laid = 0f; for (var j = 0; j < n; j++) { got += s.Got[j]; laid += s.Put[j]; } s.Laid = laid;
        s.Built = s.Long <= 0 ? 0 : MathF.Min(0.9999f, got / s.Long); s.Why = "Waiting for Engineers"; s.Version++; var w = _w!; w.CoverVersion++; var mid = LinePoint(s, (lo + hi) / 2, 0); w.Ways.Changed(mid.X, mid.Y, (hi - lo) / 2 + 4);
    }

    // ---- Bugs at our defences (their own thinking, many threads: themselves and deeds only)

    /// <summary>Before a bug of an awake nest gnaws at a building: a Blade bug sent at a spotlight goes for it; a Glue bug at night throws resin at a shining spotlight in reach; a Biter (or a
    /// Shield bug whose Psybug chose to cut) bites the wire it stands at; a Shield bug whose Psybug clears a lane levers the trap; a Shield bug of a led nest at our dug line, with nobody near,
    /// fills it in. True: that was its tick. Builder bugs lay no ramps (q37).</summary>
    private bool GnawsLine(int i, ref Body b, Household h, ref Task t, BattleData.KindData k, FxList fx)
    {
        if (_def is not { } bk || !h.Awake) return false;
        if ((uint)i < (uint)_rush.Length && _rush[i] > 0 && RushesLight(i, ref b, k, fx)) return true;
        if (b.Role == Role.Censer && _dark > 0.001f && b.Cool <= 0 && t.Duty == Duty.Attack && ResinAtLight(i, ref b, fx)) return true;
        if (b.Role == Role.Censer && b.Cool <= 0 && t.Duty == Duty.Attack && _gateN > 0 && ResinAtGate(i, ref b, fx)) return true; // v0.3.4 (v034-walls): a Glue bug seals a gate of ours, day or night
        if (!bk.Ready || b.Role is not (Role.Biter or Role.Shield)) return false; var choice = (uint)h.I < (uint)_wireChoice.Length && _tick >= _wireFrom[h.I] ? _wireChoice[h.I] : WireRound;
        float s = MathF.Sin(b.Yaw), c = MathF.Cos(b.Yaw), r = k.Radius + k.Reach + 0.5f; float ax = b.X + s * r, az = b.Z + c * r;
        if (b.Role == Role.Biter || choice == WireCut)
        {
            var p = PieceAt(bk, b.X, b.Z, DefenceBook.Wire); if (p < 0) p = PieceAt(bk, ax, az, DefenceBook.Wire);
            if (p >= 0) { Bite(i, ref b, k, p, b.Role == Role.Biter ? Act.Work : Act.Strike, ByBite, fx); return true; }
        }
        if (b.Role != Role.Shield) return false;
        if (Led(h) && !Striking(h))
        {
            var p = PieceAt(bk, b.X, b.Z, DefenceBook.Trap); if (p < 0) p = PieceAt(bk, ax, az, DefenceBook.Trap);
            if (p >= 0) { Bite(i, ref b, k, p, Act.Strike, ByLever, fx); return true; }
        }
        if (t.Duty == Duty.Attack && b.Threat < 0 && Led(h))
        {
            var v = StretchNear(bk, ax, az); if (v < 0 || Closest(b.X, b.Z, 7, Side.Humans, true) >= 0) return false;
            Move(i, ref b, 0, 0, false); if (b.Cool > 0) { if (b.Act != Act.Work) Do(ref b, Act.Work); b.Work = 0; return true; }
            b.Cool = 1; b.Work = 0; Do(ref b, Act.Work); ref var f = ref fx.Add(FxKind.Wall, i); f.P = v / 64; f.W = (ushort)(FillDeed + v % 64); f.Q = 1; f.X = ax; f.Z = az; f.At = 0.5f; return true;
        }
        return false;
    }

    /// <summary>A bite at a piece: it stands, faces it, and strikes when its pause has passed (a Biter's Work act plays its cut).</summary>
    private void Bite(int i, ref Body b, BattleData.KindData k, int p, Act act, ushort by, FxList fx)
    {
        var bk = _def!; Move(i, ref b, 0, 0, false); float px = bk.X[p] + bk.OffX[p], pz = bk.Z[p] + bk.OffZ[p]; var to = MathF.Atan2(px - b.X, pz - b.Z); if ((px - b.X) * (px - b.X) + (pz - b.Z) * (pz - b.Z) > 0.04f) b.Yaw = b.AimYaw = Turn(b.Yaw, to, k.Turn * Dt);
        if (b.Cool > 0) { if (b.Act != act || b.ActTime > 1.2f) Do(ref b, act); b.Work = 0; return; }
        b.Cool = k.Pause * b.Dice.Range(0.8f, 1.3f); b.Act = act; b.ActTime = 0; b.Work = 0; ref var f = ref fx.Add(FxKind.Wall, i); f.W = (ushort)(p + 1); f.V = by; f.Q = k.Strike; f.Y = k.Front + 4; f.X = px; f.Z = pz; f.At = 0.4f;
    }

    /// <summary>A nest led by a Psybug: one lives with it, or it stands in a circle (the Hive's or a colony's), where it is heard without one.</summary>
    private bool Led(Household h) => !(_hive.Wild.Length > h.I && _hive.Wild[h.I]) && (h.Beadles > 0 || CircleAt(h.X, h.Z) >= 0);
    /// <summary>The nest is in an attack that strikes now.</summary>
    private bool Striking(Household h) => _hive.Now is { Phase: HiveAttack.Striking } a && a.Nests.Contains(h.I);

    /// <summary>A Blade bug sent at a spotlight: to it, and bites it (any bug at it bites). False: the light is gone or the night over (it goes back to its nest's order).</summary>
    private bool RushesLight(int i, ref Body b, BattleData.KindData k, FxList fx)
    {
        var slot = _rush[i] - 1; var all = _w!.Buildings; if ((uint)slot >= (uint)all.Count || _def!.LightOwner[slot] == 0 || !all[slot].Stands || _dark < Ld.On * 0.5f) { _rush[i] = 0; return false; }
        if (b.Threat >= 0) return false; var s = all[slot]; var e = Edge(s, b.X, b.Z, out var at); var arm = k.Radius + k.Reach + 0.5f;
        if (e > arm) { float dx = at.X - b.X, dz = at.Y - b.Z, d = MathF.Max(0.1f, MathF.Sqrt(dx * dx + dz * dz)); float ux = dx / d, uz = dz / d; Round2(ref b, ref ux, ref uz); Move(i, ref b, ux * k.Run * b.Pace, uz * k.Run * b.Pace, true); Do(ref b, Act.Run); return true; }
        Move(i, ref b, 0, 0, false); b.Yaw = b.AimYaw = Turn(b.Yaw, MathF.Atan2(at.X - b.X, at.Y - b.Z), k.Turn * Dt); if (b.Cool > 0) { if (b.Act != Act.Strike || b.ActTime > 0.8f) Do(ref b, Act.Idle); return true; }
        b.Cool = k.Pause * b.Dice.Range(0.8f, 1.3f); b.Act = Act.Strike; b.ActTime = 0; ref var f = ref fx.Add(FxKind.Wall, i); f.P = slot; f.Q = k.Strike; f.Y = k.Front + 4; f.X = at.X; f.Z = at.Y; f.At = 0.4f; return true;
    }

    /// <summary>A Glue bug at night: a shining spotlight of ours within its throw (and its night sight) gets its resin, which blinds the glass. True: thrown.</summary>
    private bool ResinAtLight(int i, ref Body b, FxList fx)
    {
        var bk = _def!; var all = _w!.Buildings; var sp = _d.Spray; var sees = MathF.Min(BugSight(b), sp.Reach); var best = -1; var bd = sees * sees;
        for (var k = 0; k < all.Count && k < DefenceBook.Places; k++) { if (bk.LightOwner[k] == 0 || !bk.Shines[k]) continue; var s = all[k]; float dx = s.X - b.X, dz = s.Z - b.Z, d = dx * dx + dz * dz; if (d < bd && d > sp.Least * sp.Least) { bd = d; best = k; } }
        if (best < 0) return false; var l = all[best]; b.Cool = sp.Pause * b.Dice.Range(0.8f, 1.4f); b.Yaw = b.AimYaw = MathF.Atan2(l.X - b.X, l.Z - b.Z); b.Act = Act.Fire; b.ActTime = 0; Move(i, ref b, 0, 0, false);
        ref var f = ref fx.Add(FxKind.Throw, i); f.W = Resin; f.X = l.X + Bell(ref b.Dice) * 1.2f; f.Z = l.Z + Bell(ref b.Dice) * 1.2f; f.P = MathF.Max(0.2f, sp.Fly); f.Q = 0; f.At = 0.3f; return true;
    }

    // ---- The Psybug's choices (one thread, twice a second)

    /// <summary>Each nest that walks on with wire ahead (within wire.look of it, on its way to where it goes) has its Psybug choose: round, cut or through. The choice holds after the Hive's
    /// delay (hive.delay: the Psybug decides with the nest, no messenger). A nest with no Psybug (and outside every circle), or wild, only goes round, and mills at the wire.</summary>
    private void WireChoices(DefenceBook bk)
    {
        if (!bk.Ready || bk.N == 0) return; var look = MathF.Max(0, Wd.Look);
        foreach (var h in _houses)
        {
            var n = h.I; if (h.Used == 0 || h.Able == 0 || !h.Awake) { _wireMet[n] = 0; _wireChoice[n] = WireRound; continue; }
            float dx = h.GoX - h.X, dz = h.GoZ - h.Z, d = MathF.Sqrt(dx * dx + dz * dz); var ahead = false;
            if (d > 2) for (var t = 0f; t <= MathF.Min(look, d) && !ahead; t += 4) ahead = PieceAt(bk, h.X + dx / d * t, h.Z + dz / d * t, DefenceBook.Wire) >= 0;
            if (!ahead) { if (_wireMet[n] != 0 && _tick - _wireMet[n] > 10 * ISimView.TicksPerSecond) { _wireMet[n] = 0; _wireChoice[n] = WireRound; } continue; }
            if (_wireMet[n] == 0) { _wireMet[n] = _tick; _wireAble[n] = h.Able; }
            byte choice; if (!Led(h)) choice = WireRound;
            else
            {
                var cutters = false; for (var i = h.First; i < h.First + h.Used && !cutters; i++) cutters = _b[i].Able && _b[i].Role is Role.Biter or Role.Shield;
                var lost = _wireAble[n] - h.Able; var waiting = (_tick - _wireMet[n]) * Dt; var round = RoundWay(bk, h, dx / MathF.Max(0.1f, d), dz / MathF.Max(0.1f, d));
                if (Striking(h) || waiting > 10 && lost >= MathF.Max(0, Wd.Press) * MathF.Max(3, h.Able * 0.05f) || round > Wd.DetourMost && !cutters) choice = WireThrough;
                else choice = cutters ? WireCut : WireRound;
            }
            if (choice != _wireChoice[n]) { _wireChoice[n] = choice; _wireFrom[n] = _tick + (int)(MathF.Max(0, _d.Hive.Delay) * ISimView.TicksPerSecond); }
        }
    }

    /// <summary>The nest's Psybug's choice at the wire now (round until a choice holds).</summary>
    private byte WireChoiceOf(Household h) => (uint)h.I < (uint)_wireChoice.Length && _tick >= _wireFrom[h.I] ? _wireChoice[h.I] : WireRound;

    /// <summary>How far round the wire a nest must go: along the line of the first standing piece on its way, to the nearer gap or end (metres). 0: no wire on its way.</summary>
    private float RoundWay(DefenceBook bk, Household h, float ux, float uz)
    {
        for (var t = 0f; t <= MathF.Max(0, Wd.Look); t += 4) { var p = PieceAt(bk, h.X + ux * t, h.Z + uz * t, DefenceBook.Wire); if (p >= 0) return GapFrom(bk, p, out _); } return 0;
    }

    /// <summary>From piece p along its line: metres to the nearer gap (a piece not standing) or end, and which way (+1 along the line, -1 back).</summary>
    private float GapFrom(DefenceBook bk, int p, out int way)
    {
        var k = bk.Line[p]; int first = bk.First[k], last = first + bk.Count[k] - 1; var len = MathF.Max(0.5f, bk.Len[p]); float up = -1, down = -1;
        for (var q = p + 1; q <= last && bk.Row[q] == bk.Row[p]; q++) if (!Standing(bk, q)) { up = (q - p) * len; break; } if (up < 0) { var end = p; while (end + 1 <= last && bk.Row[end + 1] == bk.Row[p]) end++; up = (end - p + 1) * len; }
        for (var q = p - 1; q >= first && bk.Row[q] == bk.Row[p]; q--) if (!Standing(bk, q)) { down = (p - q) * len; break; } if (down < 0) { var start = p; while (start - 1 >= first && bk.Row[start - 1] == bk.Row[p]) start--; down = (p - start + 1) * len; }
        way = up <= down ? 1 : -1; return MathF.Min(up, down);
    }

    /// <summary>The way out for a small bug about to walk into standing wire whose Psybug didn't choose to go through (B10 critic 3: near the goal bodies walk straight, so the way maps alone
    /// never turn them): along the wire to the nearer gap or end, on the outside edge of the band; past wire.detourMost it spreads along the wire instead (the milling).
    /// A Biter walks in (it cuts); big bodies walk over. Any thread: reads only. True: (ox, oz) is its way now.</summary>
    private bool WireTurn(ref Body b, Household h, float wx, float wz, out float ox, out float oz)
    {
        ox = oz = 0; if (_def is not { Ready: true, N: > 0 } bk || Big(b) || b.Role == Role.Biter || b.Side != Side.Bugs) return false; var choice = WireChoiceOf(h); if (choice == WireThrough) return false;
        var l = MathF.Sqrt(wx * wx + wz * wz); if (l < 0.01f) return false; float ux = wx / l, uz = wz / l; var p = PieceAt(bk, b.X, b.Z, DefenceBook.Wire);
        if (p < 0) for (var t = 2f; t <= 6 && p < 0; t += 2) p = PieceAt(bk, b.X + ux * t, b.Z + uz * t, DefenceBook.Wire); if (p < 0) return false;
        var gap = GapFrom(bk, p, out var way); float ax = bk.DX[p], az = bk.DZ[p]; var across = (b.X - bk.X[p]) * az - (b.Z - bk.Z[p]) * ax; var side = across >= 0 ? 1 : -1; // its own side of the wire
        if (gap > Wd.DetourMost || choice == WireCut && b.Role != Role.Shield) { way = ((b.Id + (int)(_tick / (12 * ISimView.TicksPerSecond))) & 1) == 0 ? 1 : -1; if (gap > Wd.DetourMost || (b.Id & 3) != 0) { ox = ax * way * 4 + az * side * 1.2f; oz = az * way * 4 - ax * side * 1.2f; return true; } } // mills along it (and, waiting for the cutters, most wait at the wire)
        var out_ = MathF.Max(0, MathF.Max(0.1f, Wd.Half) + 0.6f - MathF.Abs(across)); ox = ax * way * 4 + az * side * (0.6f + out_); oz = az * way * 4 - ax * side * (0.6f + out_); return true;
    }

    // ---- The Hive's side

    /// <summary>Once a second at night: a party that strikes with a Psybug among it sends its light.rushers nearest Blade bugs at a shining spotlight it knows within light.reach of its aim.</summary>
    private void Rushers(DefenceBook bk)
    {
        if (_dark < Ld.On || _hive.Now is not { Phase: HiveAttack.Striking } a || PartyBeadles(a) == 0 || Ld.Rushers <= 0) return; var reach = MathF.Max(1, Ld.Reach);
        foreach (var known in _hive.Mind.Buildings)
        {
            if (known.Gone || _d.Buildings[known.Kind].Does != Purpose.Light || (known.X - a.X) * (known.X - a.X) + (known.Z - a.Z) * (known.Z - a.Z) > reach * reach || !LightShines(known.Number, out var light) || light is null) continue;
            var sent = 0; for (var i = 0; i < _rush.Length; i++) if (_rush[i] == light.Slot + 1 && _b[i].Able) sent++; if (sent >= Ld.Rushers) continue;
            for (var want = Ld.Rushers - sent; want > 0; want--)
            {
                var best = -1; var bd = float.MaxValue; foreach (var n in a.Nests) { var h = _houses[n]; for (var i = h.First; i < h.First + h.Used; i++) { ref var b = ref _b[i]; if (!b.Able || b.Role != Role.Swarm || _rush[i] != 0) continue; var d = (b.X - light.X) * (b.X - light.X) + (b.Z - light.Z) * (b.Z - light.Z); if (d < bd) { bd = d; best = i; } } }
                if (best < 0) break; _rush[best] = light.Slot + 1;
            }
            Think("Blade bugs sent at a spotlight", light.X, light.Z); return; // one light at a time
        }
    }

    /// <summary>(3-hour run, issue 3, reading) Once a second: a nest whose fighters are all dead, with only its carriers left out in the field, walks home to its colony (no frozen nest).</summary>
    private void LeftoverCarriers()
    {
        var m = _hive; foreach (var h in _houses)
        {
            if (h.Used == 0 || h.Able == 0 || h.Fighters > 0 || (uint)h.I >= (uint)m.PlaceOf.Length || m.PlaceOf[h.I] < 0 || m.Wild[h.I] || m.Doing[h.I] == HiveMind.Home || Held(h.I)) continue;
            LeaveAttack(h.I); GoHome(h, true);
        }
    }

    // ---- What the picture sees

    /// <summary>Every piece of our wire and traps that is laid: its line's Number, its kind (1 wire, 2 trap), where it is drawn, its line's yaw, its state (1 whole, 2 hurt, 3 cut, 4 flat,
    /// 5 thrown). Nothing allocated.</summary>
    public int CopyPieces(Span<PieceView> into)
    {
        if (_w is null || _def is not { } bk) return 0; var n = 0; var all = _w.Buildings;
        for (var p = 0; p < bk.N && n < into.Length; p++)
        {
            var k = bk.Line[p]; if (k < 0 || bk.State[p] is DefenceBook.Unlaid or DefenceBook.Gap || (uint)k >= (uint)all.Count || all[k].Number != bk.Owner[k]) continue; var s = all[k]; // v0.3.4 (v034-walls): a gap is never sent
            var state = s.Ruin && Standing(bk, p) ? bk.Kind[p] == DefenceBook.Mine ? DefenceBook.Blown : DefenceBook.Cut : bk.State[p];
            if (bk.Kind[p] == DefenceBook.Mine) // v0.3.2 (v032-field, G10): the bugs' eyes see only the mines they found (live); ours see every one and its state
            {
                var found = Standing(bk, p) && !s.Ruin && bk.Found[p]; if (found) state = DefenceBook.FoundView;
                if (Viewer != s.Side && !ShowAllNow) { if (!found) continue; }
            }
            else if (!KnownToViewer(s) && !ShowAllNow) continue; /* v0.2.1: what the viewer's side has seen */
            var yaw = MathF.Atan2(bk.DX[p], bk.DZ[p]); if (bk.Kind[p] == DefenceBook.WallKind) yaw += s.Out * MathF.PI / 2; else if (bk.Kind[p] == DefenceBook.RidgeKind) { yaw += MathF.PI / 2; if (state == DefenceBook.Cut) continue; } // v0.3.4 (v034-walls): a crib's +Z faces out; a Ridge piece runs along its X, and one gone back to turf is not drawn
            into[n++] = new PieceView(s.Number, bk.Kind[p], bk.X[p] + bk.OffX[p], bk.Z[p] + bk.OffZ[p], yaw, state, bk.Kind[p] == DefenceBook.WallKind && bk.Plated[p]); // v0.3.5 (v035-siege, C14): a plated crib
        }
        return n;
    }
}
