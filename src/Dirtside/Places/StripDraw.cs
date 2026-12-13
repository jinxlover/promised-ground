using System.Numerics;
using System.Text.Json;
using Dirtside.Ground;
using Dirtside.Live;
using Dirtside.Play;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Places;

// v0.3.10 (v0310-picture, issue 89; plan 20, 4 and 8; the models are tools/blender/war/build_strip.py and build_hangar.py, docs/reports/v0310-art-field.md). What the rules say of our airstrips and hangars, drawn:
// - A strip piece by piece (IWar.CopyStrips): ordered, its ghost; levelled earth; stone under the roller; planks going down one by one; laid. It lies on one sloping plane, so each piece is sheared along
//   it (Cut.Z -1, place_common.glsl placeWorld). Bars at both ends, a lane beside it where a hangar stands, links from the lane to the strip.
// - A piece with a hole in it, near the eye, as 30 cells of 6 m (a lane: 10). Which cells are holed is read from the ground itself, so the planks are torn where the crater is. No crater: the bugs have
//   carried planks off. As it is mended the cells are patched one by one, and the patches stay.
// - The crossing boards and their red lamps where an aircraft needs the strip (RedPieces); by night that part's own lamps.
// - A hangar in its two building stages, whole, hurt, or burnt out; its apron, winches, a lamp for each bay, and its trolleys when near.
// What stands on the floors and what may not grow there: Ground/StripGround.cs, made here. Nothing is made per frame; a new StripGround only when a strip or hangar changes.
public sealed partial class PlacesPart
{
    private const int MostStrips = 8, MostHangars = 32, StripSides = StripGround.Sides, StripPieces = StripGround.Pieces; private const float StripCell = 6;

    /// <summary>One piece of a strip or lane as the picture keeps it, a bit for each cell: Holes, those hit since it was last whole; Open, those with a hole in the ground now; Big, those all gone; Patched,
    /// those once mended. Broken, Lifted: as it was when last looked at; Lifted: it was broken without a hole (planks carried off).</summary>
    private struct DeckNow { public uint Holes, Open, Big, Patched; public bool Broken, Lifted; }

    private bool _stripLoaded, _stripSaid; private readonly List<KindDraw> _stripKinds = []; private int _hangarKind = -1; private long _stripTick = long.MinValue, _deckAt = long.MinValue; private ulong _stripMark;
    private readonly KindDraw?[] _sWhole = new KindDraw?[4]; private KindDraw? _sEnd, _sEarth, _sStone, _sLaying, _sBroken, _sLifted, _sMended, _sLamp, _sCrossing, _sLane, _sLink, _sLink2, _sApron, _sApron2;
    private KindDraw? _cWhole, _cHole, _cTorn, _cTornEnd, _cGone, _cMended, _cMended2, _cLifted, _cSide, _cSideHole, _cBars, _cBars2, _cLine, _cLineA, _cLineB, _cLane, _sSill, _sLaneSide; private KindDraw? _hWhole, _hHurt, _hBurnt, _hStage1, _hStage2, _hWinch, _hLamp, _tBombs, _tBig, _tCoal, _tBelts;
    private readonly StripNow[] _strips = new StripNow[MostStrips]; private int _stripN; private readonly int[] _stripSlot = new int[MostStrips];
    private readonly int[] _deckOf = new int[MostStrips]; private readonly Vector2[] _deckHome = new Vector2[MostStrips]; private readonly DeckNow[] _decks = new DeckNow[MostStrips * StripSides * StripPieces]; private readonly float[] _boards = new float[MostStrips * StripPieces];
    private readonly HangarNow[] _hangars = new HangarNow[MostHangars]; private int _hangarN;
    private readonly StripGround.Strip[] _floorStrips = new StripGround.Strip[MostStrips + MostGone]; private readonly StripGround.Lot[] _floorLots = new StripGround.Lot[MostHangars + MostLots]; private readonly uint[] _floorOpen = new uint[(MostStrips + MostGone) * StripSides * StripPieces];
    /// <summary>Ground that was levelled once in this war stays bare, though the strip was taken down or the hangar fell or is gone: no wood springs up from one moment to the next. StripWas: each strip slot as it was at the last tick; Gone:
    /// those that are no more; Lots: every hangar's ground that was ever begun. The picture's own memory: full, the oldest goes; an older save begins anew.</summary>
    private const int MostGone = 32, MostLots = 64; private readonly StripGround.Strip[] _stripWas = new StripGround.Strip[MostStrips], _stripsGone = new StripGround.Strip[MostGone]; private readonly StripGround.Lot[] _lotsEver = new StripGround.Lot[MostLots]; private int _goneN, _lotsN;
    // The sockets, as the art wrote them in the files' heads; these numbers stand when a head has none.
    private readonly Vector3[] _lampsAt = [new(-12.85f, 0.05f, 0), new(12.85f, 0.05f, 0)], _crossingAt = [new(-17.3f, 0, 6), new(17.3f, 0, 6)], _winchAt = [new(-7.3f, 0.12f, -7.6f), new(7.3f, 0.12f, -7.6f)], _bayLampAt = [new(-7.3f, 8.483f, 4.3f), new(7.3f, 8.483f, 4.3f)];

    private void LoadStrips(LiveContext c)
    {
        _stripLoaded = true; StripGround.Now = null; for (var i = 0; i < c.Sim.Kinds.Count; i++) if (c.Sim.Kinds[i].IsPlace && c.Sim.Kinds[i].Name == "hangar") _hangarKind = i;
        KindDraw? Get(string n) { var k = Own(n); if (k is not null && !_stripKinds.Contains(k)) _stripKinds.Add(k); return k; }
        for (var i = 0; i < 4; i++) _sWhole[i] = Get("strip_" + (char)('a' + i)); _sEnd = Get("strip_end"); _sEarth = Get("strip_earth"); _sStone = Get("strip_stone"); _sLaying = Get("strip_laying"); _sBroken = Get("strip_broken"); _sLifted = Get("strip_lifted"); _sMended = Get("strip_mended");
        _sLamp = Get("strip_lamp"); _sCrossing = Get("strip_crossing"); _sLane = Get("strip_lane"); _sLink = Get("strip_link"); _sLink2 = Get("strip_link_2"); _sApron = Get("strip_apron"); _sApron2 = Get("strip_apron_2");
        _cWhole = Get("strip_cell"); _cHole = Get("strip_cell_hole"); _cTorn = Get("strip_cell_torn"); _cTornEnd = Get("strip_cell_torn_end"); _cGone = Get("strip_cell_gone"); _cMended = Get("strip_cell_mended"); _cMended2 = Get("strip_cell_mended_2") ?? _cMended; _cLifted = Get("strip_cell_lifted"); _cSide = Get("strip_side"); _cSideHole = Get("strip_side_hole");
        _cBars = Get("strip_cell_bars"); _cBars2 = Get("strip_cell_bars_2"); _cLine = Get("strip_cell_line"); _cLineA = Get("strip_cell_line_a"); _cLineB = Get("strip_cell_line_b"); _sSill = Get("strip_sill"); _cLane = Get("strip_cell_lane"); _sLaneSide = Get("strip_lane_side");
        _hWhole = Get("hangar"); _hHurt = Get("hangar_hurt") ?? _hWhole; _hBurnt = Get("hangar_burnt"); _hStage1 = Get("hangar_stage_1"); _hStage2 = Get("hangar_stage_2"); _hWinch = Get("hangar_winch"); _hLamp = Get("hangar_lamp");
        _tBombs = Get("hangar_trolley_bombs"); _tBig = Get("hangar_trolley_bigbomb"); _tCoal = Get("hangar_trolley_coal"); _tBelts = Get("hangar_trolley_belts"); foreach (var k in (ReadOnlySpan<KindDraw?>)[_tBombs, _tBig, _tCoal, _tBelts]) if (k is not null) Twin(k); // they roll: drawn as moving (HangarWork.cs)
        Sockets("strip_a", ("lampsAt", _lampsAt), ("crossingAt", _crossingAt)); Sockets("hangar", ("winchAt", _winchAt), ("lampAt", _bayLampAt)); HangarSockets();
    }

    /// <summary>Reads a file's sockets into the arrays, in the order they are written. A list of another length than expected is left alone.</summary>
    private static void Sockets(string file, params (string Key, Vector3[] Into)[] wanted)
    {
        if (!PlaceModel.Exists(file)) return;
        try
        {
            using var f = File.OpenRead(PlaceModel.PathOf(file)); var eight = new byte[8]; f.ReadExactly(eight); var n = BitConverter.ToInt32(eight, 4); if (n is <= 0 or > 1 << 20) return; var head = new byte[n]; f.ReadExactly(head); using var j = JsonDocument.Parse(head);
            foreach (var p in j.RootElement.EnumerateObject()) foreach (var (key, into) in wanted)
            {
                if (p.Name != key) continue; var all = new List<float>(); void Walk(JsonElement e) { if (e.ValueKind == JsonValueKind.Array) foreach (var x in e.EnumerateArray()) Walk(x); else all.Add(e.GetSingle()); }
                Walk(p.Value); if (all.Count == into.Length * 3) for (var i = 0; i < into.Length; i++) into[i] = new Vector3(all[i * 3], all[i * 3 + 1], all[i * 3 + 2]);
            }
        }
        catch (Exception e) when (e is IOException or JsonException or InvalidOperationException or FormatException) { } // the numbers above stand
    }

    private static uint StripMix(uint h) { h ^= h >> 16; h *= 0x7feb352d; h ^= h >> 15; h *= 0x846ca68b; return h ^ h >> 16; }
    /// <summary>A number that stays the same for a spot on the map, whatever its piece is called now.</summary>
    private static uint SpotHash(double x, double z) => StripMix((uint)(int)Math.Round(x) * 73856093u ^ (uint)(int)Math.Round(z) * 19349663u);
    private static float StripPlane(in StripNow s, float metre, float length) => s.Height + (s.ToHeight - s.Height) * metre / length;

    // ---- What the rules say, once a tick

    private void StripsTick(LiveContext c, BattleData d)
    {
        var tick = c.Sim.Tick; if (tick == _stripTick) return; var back = tick < _stripTick; var ticks = back || _stripTick == long.MinValue ? 64 /* the first look (a save or a war already going on): the boards stand as they should at once; the difference would run over a long */ : Math.Min(tick - _stripTick, 64); _stripTick = tick;
        if (back) { Array.Clear(_deckOf); Array.Clear(_decks); Array.Clear(_boards); Array.Clear(_stripWas); _goneN = _lotsN = 0; _deckAt = long.MinValue; } // an older save: start again
        _stripN = _war!.CopyStrips(_strips); _hangarN = _war.CopyHangars(_hangars); WorkTick(c, d, ticks, back); Span<bool> here = stackalloc bool[MostStrips];
        for (var i = 0; i < _stripN; i++)
        {
            ref readonly var s = ref _strips[i]; var k = Array.IndexOf(_deckOf, s.Number); var home = new Vector2(s.X, s.Z);
            if (k < 0) { for (k = 0; k < MostStrips && _deckOf[k] != 0; k++) { } if (k == MostStrips) { _stripSlot[i] = -1; continue; } FreeDeck(k); _deckOf[k] = s.Number; _deckHome[k] = home; }
            else if (_deckHome[k] != home)
            {
                // It was made longer at its home end (or a bug player sees more of it): every piece has a new place in the row.
                var by = (int)MathF.Round(Vector2.Dot(_deckHome[k] - home, new Vector2(MathF.Sin(s.Yaw), MathF.Cos(s.Yaw))) / MathF.Max(1, s.PieceLong)); _deckHome[k] = home; if (by != 0) { for (var l = 0; l < StripSides; l++) Shift(_decks.AsSpan((k * StripSides + l) * StripPieces, StripPieces), by); Shift(_boards.AsSpan(k * StripPieces, StripPieces), by); }
            }
            _stripSlot[i] = k; here[k] = true; var ease = 1 - MathF.Exp(-ticks / (0.25f * ISimView.TicksPerSecond)); for (var p = 0; p < StripPieces; p++) { ref var b = ref _boards[k * StripPieces + p]; b += ((s.RedPieces >> p & 1) - b) * ease; if (b < 0.001f) b = 0; }
        }
        for (var k = 0; k < MostStrips; k++) if (_deckOf[k] != 0 && !here[k]) { if ((_stripWas[k].Levelled | _stripWas[k].Right | _stripWas[k].Left) != 0) Kept(_stripsGone, ref _goneN, _stripWas[k] with { Laid = 0, Stoned = 0, Gone = true }); FreeDeck(k); } // it is gone, or out of a bug player's knowledge
        var look = _deckAt == long.MinValue || tick - _deckAt >= ISimView.TicksPerSecond / 2; if (look) _deckAt = tick;
        for (var i = 0; i < _stripN; i++) if (_stripSlot[i] >= 0) Decks(c, d, _strips[i], _stripSlot[i], look);
        Floors(d, !BugUi.Playing(c.Sim));
    }

    /// <summary>A strip's slot, with all that is kept of its pieces, is free again.</summary>
    private void FreeDeck(int k) { _deckOf[k] = 0; _deckHome[k] = default; _stripWas[k] = default; Array.Clear(_decks, k * StripSides * StripPieces, StripSides * StripPieces); Array.Clear(_boards, k * StripPieces, StripPieces); }
    private static void Shift<T>(Span<T> row, int by)
    {
        if (Math.Abs(by) >= row.Length) { row.Clear(); return; } if (by > 0) { row[..^by].CopyTo(row[by..]); row[..by].Clear(); } else { row[-by..].CopyTo(row); row[(row.Length + by)..].Clear(); }
    }

    /// <summary>The frame of a piece's floor: the strip's own (side 0), or its lane's (1 right, 2 left), whose +Z faces the strip. Middle, yaw, cells across and along.</summary>
    private static (double X, double Z, float Y, float Yaw, int Nx, int Nz) DeckFrame(BattleData d, in StripNow s, int side, int p)
    {
        var (sin, cos) = MathF.SinCos(s.Yaw); var length = StripLong(s); var metre = (p + 0.5f) * s.PieceLong; var aside = side == 0 ? 0 : (d.Airstrip.Level / 2 + d.Hangar.Lane / 2) * (side == 1 ? 1 : -1);
        return (s.X + sin * metre + cos * aside, s.Z + cos * metre - sin * aside, StripPlane(s, metre, length), s.Yaw + (side == 0 ? 0 : side == 1 ? -MathF.PI / 2 : MathF.PI / 2), side == 0 ? 6 : 5, side == 0 ? 5 : 2);
    }
    private static float StripLong(in StripNow s) { float dx = s.ToX - s.X, dz = s.ToZ - s.Z; return MathF.Max(1, MathF.Sqrt(dx * dx + dz * dz)); }
    private static int StripCount(in StripNow s) => Math.Clamp((int)MathF.Round(StripLong(s) / MathF.Max(1, s.PieceLong)), 0, StripPieces);
    private static float StripRise(in StripNow s) => (s.ToHeight - s.Height) / StripLong(s);

    /// <summary>Each broken piece's holes, read from the ground: at once when it breaks, then twice a second (look). A crater that is filled leaves Holes as it was, so the picture knows what to patch.</summary>
    private void Decks(LiveContext c, BattleData d, in StripNow s, int slot, bool look)
    {
        var n = StripCount(s);
        for (var side = 0; side < StripSides; side++)
        {
            var there = side switch { 0 => s.Laid, 1 => s.Right, _ => s.Left }; var bad = side switch { 0 => s.Broken, 1 => s.RightHoles, _ => s.LeftHoles };
            for (var p = 0; p < StripPieces; p++)
            {
                ref var k = ref _decks[(slot * StripSides + side) * StripPieces + p]; if (p >= n || (there >> p & 1) == 0) { k = default; continue; }
                var (x, z, y, yaw, nx, nz) = DeckFrame(d, s, side, p);
                if ((bad >> p & 1) == 0) { if (k.Broken) k = new DeckNow { Patched = k.Patched | k.Holes | (k.Lifted ? LiftedCells(x, z, nx, nz) : 0) }; continue; }
                if (k.Broken && !look) continue; k.Broken = true; uint open = 0, big = 0; var (sin, cos) = MathF.SinCos(yaw); var (rx, rz) = Rises(StripRise(s), yaw - s.Yaw);
                for (var i = 0; i < nx * nz; i++)
                {
                    float lx = (i % nx - (nx - 1) / 2f) * StripCell, lz = (i / nx - (nz - 1) / 2f) * StripCell - (side == 0 ? 0 : StripGround.LaneOff); var low = 0;
                    for (var q = 0; q < 5; q++)
                    {
                        float ax = lx + (q is 1 ? 1.8f : q is 2 ? -1.8f : 0), az = lz + (q is 3 ? 1.8f : q is 4 ? -1.8f : 0); if (y + ax * rx + az * rz - c.Sim.Ground(x + ax * cos + az * sin, z - ax * sin + az * cos) > 0.18f) low++;
                    }
                    if (low > 0) open |= 1u << i; if (low >= 4) big |= 1u << i;
                }
                k.Open = open; k.Big = big; k.Holes |= open; k.Patched &= ~open; k.Lifted = k.Holes == 0;
            }
        }
    }

    /// <summary>The cells whose planks the bugs carried off, where there is no hole: three of them, the same ones each time.</summary>
    private static uint LiftedCells(double x, double z, int nx, int nz)
    {
        var h = SpotHash(x, z); var cells = 0u; var edge = nx == 6 ? 1 : 0; for (var i = 0; i < 3; i++) { h = StripMix(h + 77); cells |= 1u << (int)(h >> 8) % nz * nx + edge + (int)(h & 255) % (nx - edge * 2); } return cells;
    }

    /// <summary>Puts one more on a list; on a full one the oldest makes room.</summary>
    private static void Kept<T>(T[] list, ref int n, in T one) { if (n == list.Length) { Array.Copy(list, 1, list, 0, n - 1); n--; } list[n++] = one; }

    /// <summary>The list of hangars' grounds is full: the oldest where none is now makes room (there is always one: more places than hangars).</summary>
    private void ForgetLot()
    {
        for (var o = 0; o < _lotsN; o++)
        {
            var here = false; for (var i = 0; i < _count && !here; i++) here = _view[i].Kind == _hangarKind && _view[i].X == _lotsEver[o].X && _view[i].Z == _lotsEver[o].Z; if (here) continue; Array.Copy(_lotsEver, o + 1, _lotsEver, o, _lotsN - o - 1); _lotsN--; return;
        }
    }

    /// <summary>The floors for what stands on them, and the bare ground for the trees: made again only when something of it changed.</summary>
    private void Floors(BattleData d, bool links)
    {
        ulong mark = 17, trees = 17; int strips = 0, lots = 0; void Mark(ulong v) => mark = Dice.Mix(mark ^ v); static ulong At(double x, double z) => BitConverter.SingleToUInt32Bits((float)x) | (ulong)BitConverter.SingleToUInt32Bits((float)z) << 32;
        // The trees' mark is a sum, each strip and lot for itself: one that is gone but still bare changes nothing.
        static ulong Bared(in StripGround.Strip s) => Dice.Mix(At(s.X, s.Z) ^ Dice.Mix(At(s.DX, s.DZ) ^ Dice.Mix(s.Levelled ^ Dice.Mix(s.Right | (ulong)s.Left << 32))));
        for (var i = 0; i < _stripN; i++)
        {
            if (_stripSlot[i] < 0) continue; ref readonly var s = ref _strips[i]; var now = new StripGround.Strip { X = s.X, Z = s.Z, DX = MathF.Sin(s.Yaw), DZ = MathF.Cos(s.Yaw), Long = StripLong(s), Piece = MathF.Max(1, s.PieceLong), Level = d.Airstrip.Level, Lane = d.Hangar.Lane, Levelled = s.Levelled, Stoned = s.Stoned, Laid = s.Laid, Right = s.Right, Left = s.Left, Links = links };
            _floorStrips[strips] = _stripWas[_stripSlot[i]] = now; trees += Bared(now); Mark(At(s.ToX, s.ToZ)); Mark(s.Stoned | (ulong)s.Laid << 32);
            for (var p = 0; p < StripSides * StripPieces; p++) { var open = _decks[_stripSlot[i] * StripSides * StripPieces + p].Open; _floorOpen[strips * StripSides * StripPieces + p] = open; if (open != 0) Mark(open | (ulong)p << 32); }
            strips++;
        }
        for (var i = 0; i < _goneN; i++) { _floorStrips[strips] = _stripsGone[i]; trees += Bared(_stripsGone[i]); Array.Clear(_floorOpen, strips * StripSides * StripPieces, StripSides * StripPieces); strips++; }
        if (_hangarKind >= 0) for (var i = 0; i < _count && lots < MostHangars; i++)
        {
            ref readonly var v = ref _view[i]; if (v.Kind != _hangarKind || v.Built <= 0) continue; var floor = v.Built >= 0.5f && !(v.Health <= 0.001f && v.Built >= 1); /* one that fell is a ruin on bare ground */
            var lot = new StripGround.Lot { X = v.X, Z = v.Z, S = MathF.Sin(v.Yaw), C = MathF.Cos(v.Yaw), Deep = d.Hangar.Deep, Apron = d.Hangar.Apron }; var known = false; for (var o = 0; o < _lotsN && !known; o++) known = _lotsEver[o].X == lot.X && _lotsEver[o].Z == lot.Z && _lotsEver[o].S == lot.S; if (!known) { if (_lotsN == MostLots) ForgetLot(); Kept(_lotsEver, ref _lotsN, lot); }
            if (floor) { _floorLots[lots++] = lot with { Floor = true }; Mark((ulong)v.Id); }
        }
        for (var i = 0; i < _lotsN; i++) { _floorLots[lots++] = _lotsEver[i]; trees += Dice.Mix(At(_lotsEver[i].X, _lotsEver[i].Z) ^ 77); }
        Mark(trees); if (mark == _stripMark) return; _stripMark = mark; StripGround.Now = strips + lots == 0 ? null : new StripGround(_floorStrips.AsSpan(0, strips), _floorLots.AsSpan(0, lots), _floorOpen.AsSpan(0, strips * StripSides * StripPieces), trees);
    }

    // ---- The picture, each frame

    private static (float X, float Z) Rises(float rise, float turned) { var (s, c) = MathF.SinCos(turned); return (-rise * s, rise * c); }

    /// <summary>Adds one model of a strip or hangar, and notes it in its own kind's shape: when that differs from the last frame's, the kept shadows are drawn again (StripsSettle).
    /// rises: how far up it stands, in the rules' twentieths (a building of any kind redraws its shadow at those: OnTick); lamps, phases and what lies on moving parts have no kept shadow.</summary>
    private static void Put(LiveContext c, KindDraw? k, in PlaceInstance item, int rises = 20)
    {
        if (k?.Model is null) return; Add(k, item); var h = k.Shape;
        h = Dice.Mix(h ^ (uint)(int)Math.Round((item.Place.X + c.OriginX) * 8) ^ (ulong)(uint)(int)Math.Round((item.Place.Z + c.OriginZ) * 8) << 32); k.Shape = Dice.Mix(h ^ (uint)(int)MathF.Round(item.Place.Y * 32) ^ (ulong)(uint)((int)MathF.Round(item.Place.W * 64) * 32 + rises) << 32);
    }

    /// <summary>A model on a strip's plane. turned: its yaw from the strip's. lamp: how bright its lamps are; red: they burn red.</summary>
    private static PlaceInstance OnPlane(Vector3 at, float yaw, float turned, float rise, uint hash, float lamp = 0, float busy = 0, float full = 0, bool red = false)
    {
        var (rx, rz) = Rises(rise, turned); return new PlaceInstance { Place = new Vector4(at, yaw), State = new Vector4(1, 1, busy, full), Move = new Vector4(0, 0, (hash >> 8) / 16777216f, 0), Tint = Vector4.Zero, Light = new Vector4(lamp, 0, 1, 0), Cut = new Vector4(rx, rz, red ? -2 : -1, 0) };
    }

    private static Vector3 Local(Vector3 at, float yaw, float rx, float rz, Vector3 p) { var (s, c) = MathF.SinCos(yaw); return at + new Vector3(p.X * c + p.Z * s, p.Y + p.X * rx + p.Z * rz, -p.X * s + p.Z * c); }

    /// <summary>Each frame, before the places: every strip.</summary>
    private void Strips(LiveContext c, Vector3 eye, float dark)
    {
        foreach (var k in _stripKinds) k.Shape = 17; if (_war is null || (c.Sim as IChanging)?.Data is not { } d) return; CraftCrates(c); CraftLamp(c, dark); /* CraftHold.cs */ if (!_stripLoaded) LoadStrips(c); StripsTick(c, d); var look = d.Look.Strip; var bugs = BugUi.Playing(c.Sim);
        if (_stripN > 0 && _sWhole[0] is null && !_stripSaid) { _stripSaid = true; GameLog.Say(Area.Graphics, "The airstrip's models are missing: no strip is drawn"); }
        for (var i = 0; i < _stripN; i++)
        {
            if (_stripSlot[i] < 0) continue; ref readonly var s = ref _strips[i]; var n = StripCount(s); var rise = StripRise(s); var slot = _stripSlot[i];
            for (var p = 0; p < n; p++)
            {
                if ((s.Levelled >> p & 1) != 0) Piece(c, d, s, slot, p, n, rise, eye, look, dark, bugs);
                for (var side = 1; side < StripSides; side++)
                {
                    if (((side == 1 ? s.Right : s.Left) >> p & 1) == 0) continue; var (x, z, y, yaw, nx, nz) = DeckFrame(d, s, side, p); var at = new Vector3((float)(x - c.OriginX), y, (float)(z - c.OriginZ)); ref readonly var k = ref _decks[(slot * StripSides + side) * StripPieces + p];
                    if ((k.Broken || k.Patched != 0) && Vector3.Distance(eye, at) < look.Near && _cWhole is not null) Cells(c, at, yaw, yaw - s.Yaw, rise, nx, nz, k, s.Piece(p).Done, SpotHash(x, z), 0);
                    else Put(c, _sLane, OnPlane(at, yaw, yaw - s.Yaw, rise, SpotHash(x, z)));
                }
            }
        }
    }

    /// <summary>One levelled piece, at whatever stage it is.</summary>
    private void Piece(LiveContext c, BattleData d, in StripNow s, int slot, int p, int n, float rise, Vector3 eye, BattleData.StripLook look, float dark, bool bugs)
    {
        var (x, z, y, yaw, nx, nz) = DeckFrame(d, s, 0, p); var at = new Vector3((float)(x - c.OriginX), y, (float)(z - c.OriginZ)); var hash = SpotHash(x, z); var (stage, done) = s.Piece(p);
        if ((s.Laid >> p & 1) == 0)
        {
            if ((s.Stoned >> p & 1) != 0) Put(c, _sLaying, OnPlane(at, yaw, 0, rise, hash, full: stage == 2 ? done : 0)); else Put(c, stage == 1 && done > 0 ? _sStone : _sEarth, OnPlane(at, yaw, 0, rise, hash)); return;
        }
        ref readonly var k = ref _decks[slot * StripSides * StripPieces + p]; var red = (s.RedPieces >> p & 1) != 0; var lamp = Math.Clamp(dark * 3, 0, 1) * (red ? 1 : k.Broken ? 0 : look.LampLow); var lights = lamp > 0 ? look.LampLight : 0; // plan 20: by night the part an aircraft needs is lit; v0.3.11 (issue 143): the rest burns low, so the strip is found in the dark. lights: on the planks (place.frag)
        var end = bugs ? 0 : p == 0 ? 1 : p == n - 1 ? 2 : 0; // a bug player doesn't know where it ends
        if (k.Broken || k.Patched != 0)
        {
            // An end is drawn in cells from any distance: the far models have no bars, and there are two ends at most.
            if ((end != 0 || Vector3.Distance(eye, at) < look.Near) && _cWhole is not null)
            {
                Cells(c, at, yaw, 0, rise, nx, nz, k, done, hash, end, lamp, lights); if (end != 0) Put(c, _sSill, end == 1 ? OnPlane(at, yaw, 0, rise, hash, lamp) : OnPlane(at, yaw + MathF.PI, MathF.PI, rise, hash, lamp)); var (rx, rz) = Rises(rise, 0); foreach (var l in _lampsAt) Put(c, _sLamp, OnPlane(Local(at, yaw, rx, rz, l), yaw, 0, rise, hash, lamp));
            }
            else Put(c, !k.Broken ? _sMended : k.Holes != 0 ? _sBroken : _sLifted, OnPlane(at, yaw, 0, rise, hash, lamp) with { Tint = new Vector4(lights, 0, 0, 0) });
        }
        else if (end != 0) Put(c, _sEnd, (end == 1 ? OnPlane(at, yaw, 0, rise, hash, lamp) : OnPlane(at, yaw + MathF.PI, MathF.PI, rise, hash, lamp)) with { Tint = new Vector4(lights, 0, 0, 0) });
        else Put(c, _sWhole[hash & 3], OnPlane(at, yaw, 0, rise, hash, lamp) with { Tint = new Vector4(lights, 0, 0, 0) });
        if (p == 0 && !bugs) { if ((s.Right & 1) != 0) Put(c, _sLink, OnPlane(at, yaw, 0, rise, hash)); if ((s.Left & 1) != 0) Put(c, _sLink2, OnPlane(at, yaw, 0, rise, hash)); }
        var board = _boards[slot * StripPieces + p]; var (cx, cz) = Rises(rise, 0); foreach (var q in _crossingAt) Put(c, _sCrossing, OnPlane(Local(at, yaw, cx, cz, q), yaw, 0, rise, hash, red ? 1 : 0, board, red: true));
    }

    /// <summary>The paint on a whole cell of the strip's own floor: the end's band and bars, the middle line. New planks have none. half: the model is turned half round.</summary>
    private KindDraw? Painted(int ix, int iz, int nz, int end, ref bool half)
    {
        var far = end == 2; if (end != 0) { var row = far ? nz - 1 - iz : iz; if (row < 2) { half = far; return row == 0 ? _cBars : _cBars2; } } if (ix is not (2 or 3)) return _cWhole;
        // The line lies on the joint between columns 2 and 3: on an ordinary piece over the middle three rows, on an end over the two that are farthest from its bars.
        var right = ix == 3; half = right; if (end == 0 ? iz == nz / 2 : iz == (far ? 0 : nz - 1)) return _cLine; var at = end == 0 ? iz - nz / 2 : far ? 1 : -1; // +1: it comes in from this cell's -Z side, -1: from its +Z side
        if (end == 0 && at is not (1 or -1) || end != 0 && iz != (far ? 1 : nz - 2)) { half = false; return _cWhole; } return at < 0 != right ? _cLineA : _cLineB;
    }

    /// <summary>A hurt or patched floor, cell by cell. A lane's planks lie across it, so there every cell is a quarter turn round, and the edge toward the strip is drawn with it. done: how far its mending is. end: 1 the strip's home end, 2 its far end. lamp, lights: how bright the piece's edge lamps burn and how strongly they light it (place.frag, tint: below 0 the cell is turned half round; then where the cell stands on its piece).</summary>
    private void Cells(LiveContext c, Vector3 at, float yaw, float turned, float rise, int nx, int nz, in DeckNow k, float done, uint hash, int end, float lamp = 0, float lights = 0)
    {
        var edged = nx == 6; var (rx, rz) = Rises(rise, turned); var lifted = k.Broken && k.Lifted ? LiftedCells(at.X + c.OriginX, at.Z + c.OriginZ, nx, nz) : 0; var work = k.Broken ? k.Lifted ? lifted : k.Holes & ~k.Open : 0; var most = BitOperations.PopCount(work); var patched = 0; var gone = k.Open & k.Big;
        for (var i = 0; i < nx * nz; i++)
        {
            int ix = i % nx, iz = i / nx; var bit = 1u << i; var cell = StripMix(hash + (uint)i * 131); var half = false; KindDraw? m; var x = (ix - (nx - 1) / 2f) * StripCell; var by = 0f;
            if (!edged && iz == nz - 1 && (k.Open & bit) == 0) Put(c, _sLaneSide, OnPlane(Local(at, yaw, rx, rz, new Vector3(x, 0, 0)), yaw, turned, rise, cell));
            if (edged && (ix == 0 || ix == nx - 1)) { m = (k.Open & bit) != 0 ? _cSideHole : _cSide; half = ix == 0; }
            else if ((k.Open & bit) != 0) { if ((gone & bit) != 0) continue; /* the crater itself shows */ m = _cHole; }
            else if ((work & bit) != 0) m = patched++ < (int)(done * most) ? (cell & 1) == 0 ? _cMended : _cMended2 : k.Lifted ? _cLifted : _cGone;
            else if (iz + 1 < nz && (gone >> (i + nx) & 1) != 0) { m = edged ? _cTorn : _cTornEnd; half = !edged; }
            else if (iz > 0 && (gone >> (i - nx) & 1) != 0) { m = edged ? _cTorn : _cTornEnd; half = edged; }
            else if (ix + 1 < nx && (gone >> (i + 1) & 1) != 0) m = edged ? _cTornEnd : _cTorn;
            else if (ix > 0 && (gone >> (i - 1) & 1) != 0) { m = edged ? _cTornEnd : _cTorn; half = true; }
            else m = (k.Patched & bit) != 0 ? (cell & 1) == 0 ? _cMended : _cMended2 : (edged ? Painted(ix, iz, nz, end, ref half) : iz == nz - 1 ? _cLane : null) ?? _cWhole;
            var z = (iz - (nz - 1) / 2f) * StripCell - (edged ? 0 : StripGround.LaneOff); var spot = Local(at, yaw, rx, rz, new Vector3(x, 0, z)); by = (half ? MathF.PI : 0) + (edged ? 0 : MathF.PI / 2); Put(c, m, OnPlane(spot, yaw + by, turned + by, rise, cell, lamp) with { Tint = new Vector4(half ? -lights : lights, x, z, 0) });
        }
    }

    /// <summary>A standing or rising hangar, with what belongs to it. False: this place isn't one, or its model is missing.</summary>
    private bool Hangar(LiveContext c, in Held h, in PlaceView v, Vector3 eye, float dark, float lampsLit)
    {
        if (v.Kind != _hangarKind || _hWhole?.Model is not { } whole || (c.Sim as IChanging)?.Data is not { } d) return false; if (v.Built <= 0) return true; // only ordered: its ghost
        var look = d.Look.Strip; var at = new Vector3((float)(v.X - c.OriginX), h.Y, (float)(v.Z - c.OriginZ)); var built = v.Built >= 1; var hurt = built && v.Health < look.Hurt; var theirs = v.Side == Side.Humans ? 0 : 1;
        // Stage one rises over the first half of the work. Stage two holds all of stage one, so it starts at stage one's height.
        var (model, rises) = built ? (hurt ? _hHurt : _hWhole, 1f) : v.Built < 0.5f ? (_hStage1, v.Built * 2) : (_hStage2, 0.4f + 0.6f * (v.Built * 2 - 1)); var busy = float.Lerp(h.OldBusy, h.Busy, c.Between); var works = built && v.Health > 0.25f ? 1f : 0f;
        Put(c, model ?? _hWhole, new PlaceInstance { Place = new Vector4(at, v.Yaw), State = new Vector4(rises, MathF.Max(v.Health, 0.5f) /* the hurt model is the damage: not broken up by the shader too */, busy, float.Lerp(h.OldFull, h.Full, c.Between)), Move = new Vector4(0, 0, h.Seed, 0), Tint = Vector4.Zero, Light = new Vector4((0.5f + 0.5f * busy) * works, 0, 1, 0), Cut = new Vector4(0, 0, 0, theirs) }, (int)(Math.Clamp(v.Built, 0, 1) * 20));
        var (yaw, seed) = (v.Yaw, h.Seed); PlaceInstance Thing(Vector3 p, float light = 0, float full = 1) => new() { Place = new Vector4(Local(at, yaw, 0, 0, p), yaw), State = new Vector4(1, 1, 0, full), Move = new Vector4(0, 0, seed, 0), Tint = Vector4.Zero, Light = new Vector4(light, 0, 1, 0), Cut = new Vector4(0, 0, 0, theirs) };
        if (v.Built >= 0.5f) Put(c, OnRight(v) ? _sApron2 : _sApron, Thing(new Vector3(0, 0, (d.Hangar.Deep + d.Hangar.Apron) / 2))); if (!built) return true;
        if (v.Health is > 0.02f and < 0.5f) Ask(Local(at, v.Yaw, 0, 0, (whole.Min + whole.Max) * 0.5f), 0.9f, 0.9f - v.Health, h.Seed + 0.77f, 1f, v.Id);
        if (works > 0 && lampsLit > 0.01f && v.Side != Side.Bugs) foreach (var q in whole.Lights) if (q.Always >= 0.05f) _lights.Add((Local(at, v.Yaw, 0, 0, q.At), q.Strength * MathF.Max(q.Always, busy) * lampsLit, q.Radius, LightLamp));
        var now = default(HangarNow); for (var i = 0; i < _hangarN; i++) if (_hangars[i].Number == v.Id) now = _hangars[i]; var near = Vector3.Distance(eye, at) < look.Trolleys; var blink = MathF.Sin((float)(c.Sim.Tick + c.Between) / ISimView.TicksPerSecond * MathF.Tau * 0.75f) > 0;
        for (var b = 0; b < 2; b++)
        {
            var bay = b == 0 ? now.Left : now.Right; Put(c, _hLamp, Thing(_bayLampAt[b], now.Number == 0 ? 0 : bay.State switch { BayState.Ready => 1, BayState.Loading => blink ? 1 : 0, _ => 0 }));
        }
        Works(c, v, at, seed, theirs, now, near); return true; // its winches, trolleys and what is in hand (HangarWork.cs)
    }

    /// <summary>Whether a hangar stands on the right of its strip (looking from the home end): its apron's lines curve toward home.</summary>
    private bool OnRight(in PlaceView v)
    {
        var best = float.MaxValue; var right = true; for (var i = 0; i < _stripN; i++)
        {
            ref readonly var s = ref _strips[i]; var (sin, cos) = MathF.SinCos(s.Yaw); float dx = (float)(v.X - s.X), dz = (float)(v.Z - s.Z), along = dx * sin + dz * cos, aside = dx * cos - dz * sin; var off = MathF.Abs(aside) + MathF.Max(0, -along) + MathF.Max(0, along - StripLong(s)); if (off < best) { best = off; right = aside > 0; }
        }
        return right;
    }

    /// <summary>After the places: each kind of which something else is drawn than in the last frame. Its kept shadow is wrong.</summary>
    private void StripsSettle() { foreach (var k in _stripKinds) if (k.Shape != k.ShapeWas) { k.ShapeWas = k.Shape; k.StillChanged = true; } }

    /// <summary>The pieces ordered and not yet levelled, as ghosts of the finished strip (the person who plays the humans only).</summary>
    private void StripGhosts(LiveContext c, GhostBatch batch, Vector4 tint)
    {
        if (_stripN == 0 || _sWhole[0] is not { Model: { } m } k || BugUi.Playing(c.Sim) || (c.Sim as IChanging)?.Data is not { } d) return; if (k.Ghost < 0) k.Ghost = _ghosts!.Add(m);
        for (var i = 0; i < _stripN; i++)
        {
            ref readonly var s = ref _strips[i]; var n = StripCount(s); for (var p = 0; p < n; p++)
            {
                if ((s.Levelled >> p & 1) != 0) continue; var (x, z, y, yaw, _, _) = DeckFrame(d, s, 0, p); batch.Add(k.Ghost, new GhostModelItem { Place = new Vector4((float)(x - c.OriginX), MathF.Max(y, c.Sim.Ground(x, z)), (float)(z - c.OriginZ), yaw), Tint = tint, Info = new Vector4(0, m.Max.Y, (SpotHash(x, z) >> 8) / 16777216f, 1) });
            }
        }
    }
}
