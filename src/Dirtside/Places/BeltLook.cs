using System.Numerics;
using System.Runtime.InteropServices;
using Dirtside.Render;
using Dirtside.Sim;

namespace Dirtside.Places;

/// <summary>One plate of belt for the belt shader (shaders/belt_common.glsl): a tile, a tile turning a corner, or far away a whole strip. Picture coordinates.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct BeltTile { public Vector4 At, Y, State, Lane0, Lane1; }

/// <summary>
/// What the yards' belts look like this frame, worked out from the war's yard views with no graphics card (Build 4, item 8; plan Q 3.4 and 3.7). The owner: "handle items on the
/// belts in the same way factorio does ... so we can remain performant". So:
/// near the camera every belt tile is a painted plate whose surface moves at its speed (still when it has no power or is stuck behind a full belt), turning tiles are drawn as bends,
/// and the items riding them are boxes in one list for one instanced draw without shadows, each pulled back along its belt to where it was at the frame's moment (the picture is one
/// tick behind the rules); arms swing while they carry. Far away (a tile there would be smaller than works.farLod metres of view width allows) a straight stretch of belt is one plate,
/// each lane in the colour of what rides it and as strong as it is full, and no items at all. Runs out of view are skipped whole, and only the riders of the stretches drawn near are
/// asked for (<see cref="NearBox"/>), so the cost is by what is on screen, not by all the items of the war.
/// Nothing here is allocated per frame or per tick once the yards are seen: fixed arrays, filled in place. It decides nothing.
/// </summary>
public sealed class BeltLook
{
    public const float Cell = 1.5f, Lift = 0.04f, ItemHalf = 0.175f, ItemHigh = 0.35f;
    public const int MostYards = 16, MostThings = 24576, MostStrips = 16384, MostRiders = 1 << 16, MostArms = 4096;
    private const int PerArm = 4;

    private readonly Func<double, double, float> _ground; private readonly int _beltKind, _armKind; private readonly Vector3[] _goodInk;

    private sealed class Yard { public float X0, Z0; public int N; public required int[] TileAt; public required byte[] Load; }
    private readonly YardView[] _yards = new YardView[MostYards]; private int _yardsN; private readonly Yard?[] _yard = new Yard?[MostYards];

    // Belt tiles (built and ghosts), by the order the war lists them.
    private readonly byte[] _tYard = new byte[MostThings], _tDir = new byte[MostThings], _tShape = new byte[MostThings]; private readonly int[] _tCx = new int[MostThings], _tCz = new int[MostThings], _tStrip = new int[MostThings];
    private readonly float[] _tX = new float[MostThings], _tZ = new float[MostThings], _tPower = new float[MostThings], _tBusy = new float[MostThings], _tBuilt = new float[MostThings], _tPhase = new float[MostThings];
    private readonly Vector4[] _tY = new Vector4[MostThings]; private int _tilesN;
    // Arms.
    private readonly byte[] _aDir = new byte[MostArms]; private readonly float[] _aX = new float[MostArms], _aZ = new float[MostArms], _aY = new float[MostArms], _aBusy = new float[MostArms], _aPower = new float[MostArms], _aBuilt = new float[MostArms], _aPhase = new float[MostArms]; private int _armsN;
    /// <summary>By thing as the war lists it: its tile (k + 1), its arm (-a - 1), or 0.</summary>
    private readonly int[] _thingSlot = new int[MostThings]; private long _shapeHash = -1; private int _thingsN = -1;
    // Straight stretches of belt (the war's lane strips), as plates for far away.
    private readonly byte[] _sDir = new byte[MostStrips]; private readonly int[] _sTiles = new int[MostStrips]; private readonly Vector4[] _sAt = new Vector4[MostStrips], _sY = new Vector4[MostStrips], _sLane0 = new Vector4[MostStrips], _sLane1 = new Vector4[MostStrips];
    private readonly Vector3[] _sMid = new Vector3[MostStrips]; private readonly float[] _sRadius = new float[MostStrips]; private readonly bool[] _sSeen = new bool[MostStrips], _sNear = new bool[MostStrips]; private int _stripsN; private long _stripHash = -1;
    // The riders near the camera, as last asked, and the cells they were counted on.
    private readonly Rider[] _near = new Rider[MostRiders]; private readonly byte[] _nearYard = new byte[MostRiders]; private int _nearN; private readonly int[] _loaded = new int[MostRiders]; private readonly byte[] _loadedYard = new byte[MostRiders]; private int _loadedN;

    /// <summary>The plates to draw this frame: <see cref="TilesCount"/> of them.</summary>
    public BeltTile[] Tiles { get; } = new BeltTile[MostThings + MostStrips];
    public int TilesCount { get; private set; }
    /// <summary>The items riding near belts and the arms' moving parts this frame, as boxes in picture coordinates: <see cref="ItemsCount"/> of them. No shadows.</summary>
    public Box[] Items { get; } = new Box[MostRiders + MostArms * PerArm];
    public int ItemsCount { get; private set; }
    /// <summary>This frame: tiles drawn one by one (near), far strips drawn as one plate each, riders drawn.</summary>
    public int NearTiles { get; private set; }
    public int FarStrips { get; private set; }
    public int RidersDrawn { get; private set; }
    /// <summary>The square of the ground (metres) whose riders the next frames need: the stretches drawn near. Empty (X0 > X1) when none is.</summary>
    public (float X0, float Z0, float X1, float Z1) NearBox { get; private set; } = (1, 1, 0, 0);
    /// <summary>Riders a lane holds on one tile (works.json belt.perLane), for how full a far strip looks.</summary>
    public int PerLane { get; set; } = 4;

    /// <param name="ground">The ground's height at a place (metres).</param>
    /// <param name="beltKind">The building kind number of belts in <see cref="YardThing.Kind"/>; <paramref name="armKind"/> that of arms.</param>
    public BeltLook(Func<double, double, float> ground, int beltKind, int armKind)
    {
        _ground = ground; _beltKind = beltKind; _armKind = armKind; var goods = Enum.GetValues<Good>(); _goodInk = new Vector3[goods.Max(g => (int)g) + 1]; foreach (var g in goods) _goodInk[(int)g] = WarLook.Of(g);
    }

    // ---- What the war says (each tick or so)

    /// <summary>Asks the war for its yards and what stands in them, the stretches of belt (when <paramref name="lanes"/>), and the riders near the camera. Into fixed arrays.</summary>
    public void Refresh(IWar war, bool lanes, Span<YardThing> things, Span<LaneStrip> strips, Span<Rider> riders)
    {
        var yards = _yards.AsSpan(); var n = war.CopyYards(yards); var total = 0; Span<int> from = stackalloc int[MostYards + 1];
        for (var i = 0; i < n; i++) { from[i] = total; total += war.CopyYardThings(yards[i].Number, things[total..]); } from[n] = total;
        TakeThings(yards[..n], things[..total], from);
        if (lanes || ShapeChanged)
        {
            BeginStrips(); for (var i = 0; i < n; i++) { var s = war.CopyLanes(yards[i].Number, strips); var r = s > 0 ? war.CopyRiders(yards[i].Number, riders) : 0; TakeStrips(yards[i].Number, strips[..s], riders[..r]); } EndStrips();
        }
        BeginNear(); var box = NearBox; if (box.X0 <= box.X1) for (var i = 0; i < n; i++) { var r = war.CopyRidersIn(yards[i].Number, box.X0, box.Z0, box.X1, box.Z1, riders); TakeNear(yards[i].Number, riders[..r]); }
    }

    /// <summary>The yards and their things (belts and arms; <paramref name="from"/>[i] is where yard i's begin). The tiles' shapes and ground are worked out again only when what stands changed.</summary>
    public void TakeThings(ReadOnlySpan<YardView> yards, ReadOnlySpan<YardThing> things, ReadOnlySpan<int> from)
    {
        _yardsN = Math.Min(yards.Length, MostYards); for (var i = 0; i < _yardsN; i++) { _yards[i] = yards[i]; YardOf(yards[i]); }
        long hash = things.Length; for (var i = 0; i < things.Length; i++) { ref readonly var t = ref things[i]; hash = hash * 1_000_003 + ((long)t.Yard << 40 ^ (long)t.Kind << 32 ^ (long)t.CellX << 18 ^ (long)t.CellZ << 4 ^ (long)t.Dir << 1 ^ (t.Built >= 1 ? 1 : 0)); }
        var n = Math.Min(things.Length, MostThings);
        if (hash != _shapeHash || n != _thingsN) { _shapeHash = hash; _thingsN = n; Shape(things[..n]); _stripHash = -1; }
        for (var i = 0; i < n; i++)
        {
            ref readonly var t = ref things[i]; var slot = _thingSlot[i];
            if (slot > 0) { var b = slot - 1; _tPower[b] = t.Power; _tBusy[b] = t.Busy; _tBuilt[b] = t.Built; }
            else if (slot < 0) { var a = -slot - 1; _aPower[a] = t.Power; _aBusy[a] = t.Busy; _aBuilt[a] = t.Built; }
        }
    }

    private Yard? YardOf(in YardView v)
    {
        if ((uint)v.Number >= MostYards) return null; var cells = Math.Max(1, (int)MathF.Round(2 * v.Half / Cell)); var y = _yard[v.Number];
        if (y is null || y.N != cells) _yard[v.Number] = y = new Yard { N = cells, TileAt = new int[cells * cells], Load = new byte[cells * cells] }; // once a yard (and again only if its size changes)
        y.X0 = v.X - v.Half; y.Z0 = v.Z - v.Half; return y;
    }

    /// <summary>Where every tile and arm is, the ground under it, and which tiles turn a corner (Factorio's rule: nothing feeds it from behind and exactly one side does).</summary>
    private void Shape(ReadOnlySpan<YardThing> things)
    {
        // What stood before: a tile still on its cell running the same way keeps its ground and how far its surface had moved (no new ground asked, no jump).
        var was = _tilesN; Array.Copy(_tY, _pY, was); Array.Copy(_tDir, _pDir, was); Array.Copy(_tPhase, _pPhase, was); Array.Copy(_tYard, _pYard, was); Array.Copy(_tCx, _pCx, was); Array.Copy(_tCz, _pCz, was);
        _tilesN = 0; _armsN = 0;
        for (var i = 0; i < things.Length; i++)
        {
            ref readonly var t = ref things[i]; _thingSlot[i] = 0; if ((uint)t.Yard >= MostYards || _yard[t.Yard] is not { } y) continue;
            if (t.Kind == _armKind) { if (_armsN == MostArms) continue; var a = _armsN++; _thingSlot[i] = -a - 1; _aX[a] = t.X; _aZ[a] = t.Z; _aY[a] = _ground(t.X, t.Z); _aDir[a] = (byte)(t.Dir & 3); _aPhase[a] = 0; continue; }
            if (t.Kind != _beltKind || _tilesN == MostThings || (uint)t.CellX >= (uint)y.N || (uint)t.CellZ >= (uint)y.N) continue;
            var k = _tilesN++; _thingSlot[i] = k + 1; _tYard[k] = (byte)t.Yard; _tCx[k] = t.CellX; _tCz[k] = t.CellZ; _tDir[k] = (byte)(t.Dir & 3); _tX[k] = y.X0 + (t.CellX + 0.5f) * Cell; _tZ[k] = y.Z0 + (t.CellZ + 0.5f) * Cell; _tStrip[k] = -1;
            var old = y.TileAt[t.CellZ * y.N + t.CellX] - 1; _reuse[k] = old >= 0 && old < was && _pYard[old] == t.Yard && _pDir[old] == _tDir[k] ? old : -1; _tPhase[k] = _reuse[k] >= 0 ? _pPhase[old] : _clock;
        }
        for (var k = 0; k < was; k++) if (_yard[_pYard[k]] is { } y && (uint)(_pCz[k] * y.N + _pCx[k]) < (uint)y.TileAt.Length) y.TileAt[_pCz[k] * y.N + _pCx[k]] = 0;
        for (var k = 0; k < _tilesN; k++) _yard[_tYard[k]]!.TileAt[_tCz[k] * _yard[_tYard[k]]!.N + _tCx[k]] = k + 1;
        for (var k = 0; k < _tilesN; k++)
        {
            var y = _yard[_tYard[k]]!; _tShape[k] = Bend(y, _tCx[k], _tCz[k], _tDir[k]); if (_reuse[k] >= 0) { _tY[k] = _pY[_reuse[k]]; continue; } var (ax, az) = Ahead(_tDir[k]); var (rx, rz) = Right(_tDir[k]);
            float bx = _tX[k] - ax * Cell / 2, bz = _tZ[k] - az * Cell / 2; _tY[k] = Corners(bx, bz, ax, az, rx, rz, Cell);
        }
        ShapeChanged = true;
    }
    private readonly Vector4[] _pY = new Vector4[MostThings]; private readonly byte[] _pDir = new byte[MostThings], _pYard = new byte[MostThings]; private readonly float[] _pPhase = new float[MostThings]; private readonly int[] _pCx = new int[MostThings], _pCz = new int[MostThings], _reuse = new int[MostThings];
    /// <summary>What stands in the yards changed since the stretches were last given: they are wanted again now.</summary>
    public bool ShapeChanged { get; private set; }

    /// <summary>0 straight; 1 a corner fed from the -u side; 2 from the +u side.</summary>
    private byte Bend(Yard y, int cx, int cz, int dir)
    {
        var (ax, az) = Ahead(dir); var (rx, rz) = Right(dir); int ix = (int)ax, iz = (int)az, jx = (int)rx, jz = (int)rz;
        if (Feeds(y, cx - ix, cz - iz, cx, cz)) return 0; bool minus = Feeds(y, cx - jx, cz - jz, cx, cz), plus = Feeds(y, cx + jx, cz + jz, cx, cz);
        return minus == plus ? (byte)0 : minus ? (byte)1 : (byte)2;
    }
    /// <summary>A belt stands at (x, z) and runs into (tx, tz).</summary>
    private bool Feeds(Yard y, int x, int z, int tx, int tz)
    {
        if ((uint)x >= (uint)y.N || (uint)z >= (uint)y.N) return false; var t = y.TileAt[z * y.N + x] - 1; if (t < 0) return false; var (ax, az) = Ahead(_tDir[t]); return x + (int)ax == tx && z + (int)az == tz;
    }

    /// <summary>The ground under four corners of a plate from (bx, bz), the middle of its back edge, so long ahead: back-left, back-right, front-right, front-left; lifted.</summary>
    private Vector4 Corners(float bx, float bz, float ax, float az, float rx, float rz, float length)
    {
        float H(float u, float v) => _ground(bx + rx * u + ax * v, bz + rz * u + az * v) + Lift;
        return new Vector4(H(-Cell / 2, 0), H(Cell / 2, 0), H(Cell / 2, length), H(-Cell / 2, length));
    }

    /// <summary>Which way a direction 0..3 runs on the ground (0 +Z, 1 +X, 2 -Z, 3 -X), and the plate's +u side (the belt shader's).</summary>
    public static (float X, float Z) Ahead(int dir) => (dir & 3) switch { 0 => (0, 1), 1 => (1, 0), 2 => (0, -1), _ => (-1, 0) };
    public static (float X, float Z) Right(int dir) => (dir & 3) switch { 0 => (1, 0), 1 => (0, -1), 2 => (-1, 0), _ => (0, 1) };

    // ---- Stretches of belt (every half second or so)

    private long _stripRun;
    /// <summary>Before the yards' strips are given anew.</summary>
    public void BeginStrips() { ShapeChanged = false; _stripsN = 0; _stripRun = 0; for (var k = 0; k < _tilesN; k++) _tStrip[k] = -1; }

    /// <summary>A yard's stretches of belt and every rider of them (as <see cref="LaneStrip.First"/> and Count index them): each lane's colour and how full it is; which tiles belong to it.</summary>
    public void TakeStrips(int yard, ReadOnlySpan<LaneStrip> strips, ReadOnlySpan<Rider> riders)
    {
        if ((uint)yard >= MostYards || _yard[yard] is not { } y) return;
        foreach (ref readonly var s in strips)
        {
            if (_stripsN == MostStrips) return; var k = _stripsN; var dir = s.Dir & 3; var (ax, az) = Ahead(dir); var (rx, rz) = Right(dir);
            var tiles = Math.Abs(s.ToX - s.FromX) + Math.Abs(s.ToZ - s.FromZ) + 1; float fx = y.X0 + (s.FromX + 0.5f) * Cell - ax * Cell / 2, fz = y.Z0 + (s.FromZ + 0.5f) * Cell - az * Cell / 2; var len = tiles * Cell;
            _stripRun = _stripRun * 1_000_003 + ((long)yard << 48 ^ (long)s.FromX << 34 ^ (long)s.FromZ << 20 ^ (long)s.ToX << 8 ^ s.ToZ * 4 + dir);
            _sDir[k] = (byte)dir; _sTiles[k] = tiles; _sAt[k] = new Vector4(fx, fz, len, dir); _sMid[k] = new Vector3(fx + ax * len / 2, 0, fz + az * len / 2); _sRadius[k] = len / 2 + Cell;
            // Each lane: what rides it first, and how full it is.
            int n0 = 0, n1 = 0; Good g0 = Good.None, g1 = Good.None; var last = Math.Min(riders.Length, s.First + s.Count);
            for (var i = Math.Max(0, s.First); i < last; i++) { ref readonly var r = ref riders[i]; var u = (r.X - fx) * rx + (r.Z - fz) * rz; if (u < 0) { n0++; if (g0 == Good.None) g0 = r.Good; } else { n1++; if (g1 == Good.None) g1 = r.Good; } }
            var most = MathF.Max(1, tiles * PerLane); _sLane0[k] = new Vector4(Ink(g0), Math.Min(1, n0 / most)); _sLane1[k] = new Vector4(Ink(g1), Math.Min(1, n1 / most));
            for (var t = 0; t < tiles; t++) { int cx = s.FromX + (int)MathF.Round(ax) * t, cz = s.FromZ + (int)MathF.Round(az) * t; if ((uint)cx < (uint)y.N && (uint)cz < (uint)y.N && y.TileAt[cz * y.N + cx] is var at && at > 0) _tStrip[at - 1] = k; }
            _stripsN++;
        }
    }

    /// <summary>After the strips: their ground, worked out again only when the stretches themselves changed.</summary>
    public void EndStrips()
    {
        var hash = _stripRun ^ _stripsN; if (hash == _stripHash) return; _stripHash = hash;
        for (var k = 0; k < _stripsN; k++) { var (ax, az) = Ahead(_sDir[k]); var (rx, rz) = Right(_sDir[k]); var at = _sAt[k]; _sY[k] = Corners(at.X, at.Y, ax, az, rx, rz, at.Z); _sMid[k].Y = (_sY[k].X + _sY[k].Z) / 2; }
    }

    private Vector3 Ink(Good g) => (uint)g < (uint)_goodInk.Length && g != Good.None ? _goodInk[(int)g] : Vector3.Zero;

    // ---- Riders near the camera (each tick)

    /// <summary>Before the riders near the camera are given anew: the cells they were counted on are cleared.</summary>
    public void BeginNear()
    {
        for (var i = 0; i < _loadedN; i++) if (_yard[_loadedYard[i]] is { } y && (uint)_loaded[i] < (uint)y.Load.Length) y.Load[_loaded[i]] = 0; _loadedN = 0; _nearN = 0;
    }

    /// <summary>Riders of a yard near the camera (any order), counted on their cells (a tile with riders that don't move is stuck).</summary>
    public void TakeNear(int yard, ReadOnlySpan<Rider> riders)
    {
        if ((uint)yard >= MostYards || _yard[yard] is not { } y) return;
        foreach (ref readonly var r in riders)
        {
            if (_nearN == MostRiders) return; _near[_nearN] = r; _nearYard[_nearN++] = (byte)yard; int cx = (int)MathF.Floor((r.X - y.X0) / Cell), cz = (int)MathF.Floor((r.Z - y.Z0) / Cell);
            if ((uint)cx >= (uint)y.N || (uint)cz >= (uint)y.N) continue; var c = cz * y.N + cx; if (y.Load[c] == 0 && _loadedN < _loaded.Length) { _loaded[_loadedN] = c; _loadedYard[_loadedN++] = (byte)yard; } if (y.Load[c] < 255) y.Load[c]++;
        }
    }

    // ---- The frame

    /// <param name="viewProj">The camera, in picture coordinates (the map less <paramref name="ox"/>, <paramref name="oz"/>).</param>
    /// <param name="eye">The camera's place, in picture coordinates.</param>
    /// <param name="widthPerMetre">How many metres of view width one metre of distance from the eye spans (2 tan(half the field of view), across).</param>
    /// <param name="farLod">works.json farLod: further than this width of view, a stretch is one plate and its items are left out.</param>
    /// <param name="swingSeconds">Seconds an arm takes out and back.</param>
    /// <param name="behind">Seconds the frame lies behind the rules' last tick (the picture is drawn one tick late): riders are pulled back along their belt by so much.</param>
    /// <param name="dt">Seconds since the last frame: the surfaces and arms move on by so much.</param>
    public void Frame(in Matrix4x4 viewProj, Vector3 eye, double ox, double oz, float widthPerMetre, float farLod, float swingSeconds, float behind, float dt)
    {
        Span<Vector4> planes = stackalloc Vector4[6]; MeshPass.FrustumPlanes(viewProj, planes); var reach = farLod / MathF.Max(1e-4f, widthPerMetre); var reach2 = reach * reach; dt = Math.Clamp(dt, 0, 0.25f); _clock = (_clock + _beltSpeed * dt) % (Cell * 4);
        float bx0 = float.MaxValue, bz0 = float.MaxValue, bx1 = float.MinValue, bz1 = float.MinValue; var tiles = Tiles; var n = 0; int near = 0, far = 0;
        for (var k = 0; k < _stripsN; k++)
        {
            var m = _sMid[k]; var mid = new Vector3((float)(m.X - ox), m.Y, (float)(m.Z - oz)); _sSeen[k] = MeshPass.SphereVisible(planes, mid, _sRadius[k]); if (!_sSeen[k]) { _sNear[k] = false; continue; }
            var at = _sAt[k]; var (ax, az) = Ahead(_sDir[k]); var back = new Vector3((float)(at.X - ox), mid.Y, (float)(at.Y - oz)); var along = new Vector3(ax, 0, az);
            var t = Math.Clamp(Vector3.Dot(eye - back, along), 0, at.Z); _sNear[k] = Vector3.DistanceSquared(eye, back + along * t) < reach2;
            if (_sNear[k]) { float x0 = MathF.Min(at.X, at.X + ax * at.Z), x1 = MathF.Max(at.X, at.X + ax * at.Z), z0 = MathF.Min(at.Y, at.Y + az * at.Z), z1 = MathF.Max(at.Y, at.Y + az * at.Z); bx0 = MathF.Min(bx0, x0); bz0 = MathF.Min(bz0, z0); bx1 = MathF.Max(bx1, x1); bz1 = MathF.Max(bz1, z1); continue; }
            if (n == tiles.Length) continue; far++;
            tiles[n++] = new BeltTile { At = new Vector4(back.X, back.Z, at.Z, _sDir[k]), Y = _sY[k] + new Vector4(0.05f), State = new Vector4(0, 3, 0, 1), Lane0 = _sLane0[k], Lane1 = _sLane1[k] };
        }
        NearBox = bx0 <= bx1 ? (bx0 - 2, bz0 - 2, bx1 + 2, bz1 + 2) : (1, 1, 0, 0);

        for (var k = 0; k < _tilesN && n < tiles.Length; k++)
        {
            var s = _tStrip[k]; var mid = new Vector3((float)(_tX[k] - ox), (_tY[k].X + _tY[k].Z) / 2, (float)(_tZ[k] - oz));
            if (s >= 0) { if (!_sSeen[s] || !_sNear[s]) continue; }
            else if (!MeshPass.SphereVisible(planes, mid, Cell)) continue; // a ghost, or a tile not yet in a run: on its own
            var state = State(k, out var speed); _tPhase[k] = (_tPhase[k] + speed * dt) % (Cell * 4); var (ax, az) = Ahead(_tDir[k]);
            tiles[n++] = new BeltTile { At = new Vector4(mid.X - ax * Cell / 2, mid.Z - az * Cell / 2, Cell, _tDir[k]), Y = _tY[k], State = new Vector4(_tPhase[k], _tShape[k], state, _tBuilt[k]) }; near++;
        }
        TilesCount = n; NearTiles = near; FarStrips = far;

        // The riders near: one box each, pulled back to the frame's moment along the belt under it.
        var items = Items; var c = 0; var drawn = 0;
        for (var i = 0; i < _nearN && c < MostRiders; i++)
        {
            ref readonly var r = ref _near[i]; var y = _yard[_nearYard[i]]; if (y is null) continue; int cx = (int)MathF.Floor((r.X - y.X0) / Cell), cz = (int)MathF.Floor((r.Z - y.Z0) / Cell);
            if ((uint)cx >= (uint)y.N || (uint)cz >= (uint)y.N) continue; var k = y.TileAt[cz * y.N + cx] - 1; if (k < 0) continue; var s = _tStrip[k]; if (s < 0 || !_sSeen[s] || !_sNear[s]) continue;
            State(k, out var speed); var (ax, az) = Ahead(_tDir[k]); var back = speed * behind; var foot = (_tY[k].X + _tY[k].Y + _tY[k].Z + _tY[k].W) / 4;
            items[c++] = new Box { At = new Vector4((float)(r.X - ax * back - ox), foot, (float)(r.Z - az * back - oz), _tDir[k] * MathF.PI / 2), Half = new Vector4(ItemHalf, ItemHigh, ItemHalf, 0), Colour = new Vector4(Ink(r.Good), 0.35f) }; drawn++;
        }
        RidersDrawn = drawn;

        // Arms near: a dark foot and post, and an orange bar that swings from the tile behind to the tile ahead and back while it carries, at its power's pace.
        for (var a = 0; a < _armsN && c + PerArm <= items.Length; a++)
        {
            var at = new Vector3((float)(_aX[a] - ox), _aY[a], (float)(_aZ[a] - oz)); if (!MeshPass.SphereVisible(planes, at + new Vector3(0, 0.6f, 0), 1.2f) || Vector3.DistanceSquared(eye, at) > reach2) continue;
            var yaw = _aDir[a] * MathF.PI / 2; var ghost = _aBuilt[a] < 1; var go = !ghost && _aBusy[a] > 0 && _aPower[a] > 0.01f;
            if (go) _aPhase[a] = (_aPhase[a] + dt / MathF.Max(0.05f, swingSeconds) * Math.Min(1, _aPower[a])) % 1f;
            var swing = 0.5f - 0.5f * MathF.Cos(_aPhase[a] * MathF.Tau); var turn = yaw + MathF.PI * (1 - swing); var (sn, cs) = MathF.SinCos(turn);
            var steel = ghost ? new Vector3(0.10f, 0.45f, 0.10f) : new Vector3(0.10f, 0.105f, 0.11f); var bar = ghost ? steel : _aPower[a] > 0.01f ? WarLook.Ours : new Vector3(0.25f, 0.24f, 0.22f);
            items[c++] = new Box { At = new Vector4(at, yaw), Half = new Vector4(0.5f, 0.15f, 0.5f, 0), Colour = new Vector4(steel * 0.6f, 0.5f) };
            items[c++] = new Box { At = new Vector4(at + new Vector3(0, 0.15f, 0), yaw), Half = new Vector4(0.1f, ghost ? 0.3f + 0.6f * _aBuilt[a] : 0.75f, 0.1f, 0), Colour = new Vector4(steel, 0.3f) };
            if (ghost) continue;
            items[c++] = new Box { At = new Vector4(at + new Vector3(sn * 0.5f, 0.85f, cs * 0.5f), turn), Half = new Vector4(0.06f, 0.1f, 0.55f, 0), Colour = new Vector4(bar, 0.2f) };
            items[c++] = new Box { At = new Vector4(at + new Vector3(sn * 1.0f, 0.55f, cs * 1.0f), turn), Half = new Vector4(0.1f, 0.4f, 0.1f, go ? 0.02f : 0), Colour = new Vector4(bar * 0.8f, 0.2f) };
        }
        ItemsCount = c;
    }

    /// <summary>A tile's state for the shader (0 dark, 1 moving, 2 stuck) and how fast its surface moves (m/s, at belt speed 1).</summary>
    private float State(int k, out float speed)
    {
        speed = 0; if (_tBuilt[k] < 1 || _tPower[k] <= 0.01f) return 0; var y = _yard[_tYard[k]]; var loaded = y is not null && y.Load[_tCz[k] * y.N + _tCx[k]] > 0;
        if (loaded && _tBusy[k] <= 0) return 2; speed = _tPower[k] * _beltSpeed; return 1;
    }
    private float _beltSpeed = Cell;
    /// <summary>Where a belt at full power has moved to: new tiles start from it, so belts laid later move in step with the rest.</summary>
    private float _clock;
    /// <summary>Metres a second belts run at full power (works.json belt.speed tiles a second).</summary>
    public float BeltSpeed { get => _beltSpeed; set => _beltSpeed = MathF.Max(0, value); }
}
