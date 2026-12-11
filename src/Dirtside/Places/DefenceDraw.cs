using System.Numerics;
using System.Text.Json;
using Dirtside.Live;
using Dirtside.Sim;

namespace Dirtside.Places;

// v0.1.2 (defences W3, B10 3-5; the models are warart's, tools/blender/war/build_defences.py). What the rules say of our line defences and spotlights, drawn:
// - Barbed wire, piece by piece (IWar.CopyPieces, asked twice a second): each 3 m piece in its state (whole, sagging when hurt, cut with curled ends, pressed flat), its picket at its
//   start, and an end picket closing each line. Tank traps one by one: standing, or thrown aside.
// - Spotlights (IWar.CopyLights, each frame): the tower is the place model (PlacesPart); its yoke turns to the beam's bearing at the head's yokeAt, the drum lamp sits on it at lampAt (its
//   tilt is a few degrees at these distances and is not drawn), its slatted shutters over the glass while they are shut. A shining one lights its pool with a point light (light.slots of
//   the point lights, nearest the camera) and draws its beam through the night air (Effects/FxBeams.cs). Blinded or by day: dark, no beam.
// Nothing is made per frame after the first; pieces are asked only twice a second. v0.1.3 (perf): the heads are drawn as moving pieces, so turning them redraws no kept shadow.
public sealed partial class PlacesPart
{
    private Effects.FxBeams? _beams; private int _spotSlots; private float _spotInSmoke = 0.15f;
    private KindDraw? _wireWhole, _wireSag, _wireCut, _wireFlat, _wirePicket, _trapUp, _trapDown, _yoke, _lamp, _shutters; private bool _defLoaded;
    private Vector3 _yokeAt = new(0, 6.12f, 0), _lampAt = new(0, 0.86f, 0);
    private PieceView[] _piecesNow = new PieceView[1024]; private int _piecesN, _piecesHash; private long _piecesAt = -100;
    private readonly LightView[] _lightsNow = new LightView[64];
    private static readonly Vector3 SpotColour = new(0.86f, 0.93f, 1f);

    /// <summary>The defence pieces' models, once (each only if its file is there).</summary>
    private void LoadDefences()
    {
        _defLoaded = true; KindDraw? Own(string n) => PlaceModel.Exists(n) ? Load(n) : null;
        _wireWhole = Own("barbed_wire_whole"); _wireSag = Own("barbed_wire_sagging") ?? _wireWhole; _wireCut = Own("barbed_wire_cut"); _wireFlat = Own("barbed_wire_flat") ?? _wireCut; _wirePicket = Own("barbed_wire_picket");
        _trapUp = Own("tank_traps_standing"); _trapDown = Own("tank_traps_thrown") ?? _trapUp; _yoke = Moving(Own("spotlight_yoke")); _lamp = Moving(Own("spotlight_lamp")); _shutters = Moving(Own("spotlight_shutters"));
        KindDraw? Moving(KindDraw? k) => k is null ? null : Twin(k); // v0.1.3 (perf, playtest 13): the heads turn all night: drawn as moving, so the kept shadows stay kept
        try // the head's joints, as the art wrote them in spotlight.place's head (yokeAt; lampAt in the yoke's frame)
        {
            if (!PlaceModel.Exists("spotlight")) return; using var f = File.OpenRead(PlaceModel.PathOf("spotlight")); var four = new byte[8]; if (f.Read(four, 0, 8) < 8) return; var n = BitConverter.ToInt32(four, 4); if (n <= 0 || n > 1 << 20) return;
            var head = new byte[n]; if (f.Read(head, 0, n) < n) return; using var j = JsonDocument.Parse(head); var r = j.RootElement;
            if (r.TryGetProperty("yokeAt"u8, out var y) && y.GetArrayLength() >= 3) _yokeAt = new Vector3(y[0].GetSingle(), y[1].GetSingle(), y[2].GetSingle());
            if (r.TryGetProperty("lampAt"u8, out var l) && l.GetArrayLength() >= 3) _lampAt = new Vector3(l[0].GetSingle(), l[1].GetSingle(), l[2].GetSingle());
        }
        catch (Exception e) when (e is IOException or JsonException or InvalidOperationException) { } // the art's numbers above stand
    }

    /// <summary>Each frame, after the places: the pieces (asked twice a second), the spotlights' heads, pools and beams.</summary>
    private void Defences(LiveContext c, float dark)
    {
        _beams?.Clear(); if (_war is null) return; if (!_defLoaded) LoadDefences();
        var light = (c.Sim as Dirtside.Sim.Battle.IChanging)?.Data.Light; _spotSlots = Math.Clamp(light?.Slots ?? 6, 0, Render.FrameLighting.MaxPointLights);
        _spotInSmoke = light?.InSmoke is { } inSmoke && float.IsFinite(inSmoke) ? Math.Clamp(inSmoke, 0f, 1f) : 0.15f; // v0.1.7 fixes: the share of a pool's light that falls on the smoke round it
        if (c.Sim.Tick - _piecesAt >= 10 || c.Sim.Tick < _piecesAt)
        {
            _piecesAt = c.Sim.Tick; _piecesN = _war.CopyPieces(_piecesNow); if (_piecesN == _piecesNow.Length && _piecesNow.Length < 1 << 15) { Array.Resize(ref _piecesNow, _piecesNow.Length * 2); _piecesN = _war.CopyPieces(_piecesNow); }
            var hash = _piecesN; for (var i = 0; i < _piecesN; i++) hash = hash * 31 + _piecesNow[i].State * 7 + (_piecesNow[i].Plated ? 13 : 0) /* v0.3.5 (v035-siege, C14): a crib plated is drawn anew */ + (int)(_piecesNow[i].X * 4) + (int)(_piecesNow[i].Z * 4) * 3;
            if (hash != _piecesHash) { _piecesHash = hash; Changed(_wireWhole); Changed(_wireSag); Changed(_wireCut); Changed(_wireFlat); Changed(_wirePicket); Changed(_trapUp); Changed(_trapDown); MinesChanged(); /* v0.3.2 (v032-field) */ WallsChanged(); /* v0.3.4 (v034-walls) */ }
        }
        for (var i = 0; i < _piecesN; i++)
        {
            ref readonly var p = ref _piecesNow[i]; var at = new Vector3((float)(p.X - c.OriginX), c.Sim.Ground(p.X, p.Z), (float)(p.Z - c.OriginZ)); var seed = ((uint)i * 2654435761u >> 8) / 16777216f;
            if (p.Kind == 1)
            {
                var k = p.State switch { 1 => _wireWhole, 2 => _wireSag, 3 => _wireCut, 4 => _wireFlat, _ => null }; if (k is null) continue; var yaw = p.Yaw - MathF.PI / 2; // the piece runs along its own X, picket at its start
                Add(k, Piece(at, yaw, seed));
                var last = i + 1 >= _piecesN || _piecesNow[i + 1].Building != p.Building || _piecesNow[i + 1].Kind != 1; if (last && _wirePicket is not null) { var (s, co) = MathF.SinCos(p.Yaw); var end = at + new Vector3(s, 0, co) * 1.5f; end.Y = c.Sim.Ground(end.X + c.OriginX, end.Z + c.OriginZ); Add(_wirePicket, Piece(end, yaw, seed)); }
            }
            else if (p.Kind == 2) { var k = p.State == 5 ? _trapDown : _trapUp; if (k is not null) Add(k, Piece(at, p.Yaw + seed * 0.8f - 0.4f, seed)); }
            else if (p.Kind == 3) MinePiece(p, at, seed); // v0.3.2 (v032-field, G10): land mines (FieldDraw.cs)
            else if (p.Kind is 4 or 5) WallPiece(c, i, p, at, seed); // v0.3.4 (v034-walls): a wall's cribs and posts, a Ridge's pieces (WallDraw.cs)
        }
        GateLeaves(c); // v0.3.4 (v034-walls): the gates' leaves, by how open they are (WallDraw.cs)
        // Spotlights: the head on each standing tower; a shining one's pool and beam.
        var n = _war.CopyLights(_lightsNow); var beam = light?.Beam ?? 1;
        for (var i = 0; i < n; i++)
        {
            ref readonly var l = ref _lightsNow[i]; var foot = new Vector3((float)(l.X - c.OriginX), c.Sim.Ground(l.X, l.Z), (float)(l.Z - c.OriginZ)); var bearing = MathF.Atan2(l.PoolX - l.X, l.PoolZ - l.Z); var yoke = foot + _yokeAt; var lamp = yoke + _lampAt;
            var glow = l.On ? 1f : 0f; var item = new PlaceInstance { Place = new Vector4(yoke, bearing), State = new Vector4(1, 1, 0, 0), Move = new Vector4(0, 0, 0.5f, 0), Tint = Vector4.Zero, Light = new Vector4(glow, glow, 1, 0) };
            if (_yoke is not null) Add(_yoke, item); if (_lamp is not null) Add(_lamp, item with { Place = new Vector4(lamp, bearing) }); if (_shutters is not null && l.Shutters > 0.5f) Add(_shutters, item with { Place = new Vector4(lamp, bearing) });
            if (!l.On) continue; var pool = new Vector3((float)(l.PoolX - c.OriginX), c.Sim.Ground(l.PoolX, l.PoolZ), (float)(l.PoolZ - c.OriginZ));
            _lights.Add((pool + Vector3.UnitY * MathF.Max(4, l.Radius * 0.7f), dark, l.Radius, LightSpot)); _beams?.Set(lamp, 0.7f, pool, l.Radius, SpotColour, beam, 0.35f, dark);
        }
        FieldAfter(c, dark); // v0.3.2 (v032-field): our fall-back flag, flares and their light (FieldDraw.cs)
    }

    /// <summary>v0.3.2 (v032-field): the flag and the flares, after the spotlights (FieldDraw.cs).</summary>
    private void FieldAfter(LiveContext c, float dark) => Field(c, dark);
    private static void Changed(KindDraw? k) { if (k is not null) k.StillChanged = true; }
    private static PlaceInstance Piece(Vector3 at, float yaw, float seed) => new() { Place = new Vector4(at, yaw), State = new Vector4(1, 1, 0, 0), Move = new Vector4(0, 0, seed, 0), Tint = Vector4.Zero, Light = new Vector4(0, 0, 1, 0) };
}
