using System.Numerics;
using System.Text.Json;
using Dirtside.Live;
using Dirtside.Sim;

namespace Dirtside.Places;

// v0.3.4 (v034-walls, B01, B02, B07; the models are tools/blender/war/build_walls.py and tools/blender/bugworks/build_works.py). What the rules say of walls, gates and ridges, drawn:
// - A wall, crib by crib (IWar.CopyPieces, kind 4, asked with the wire): each 3 m crib in its state (whole, dented when hurt, breached and spilt into its ditch when cut), its +Z facing out;
//   an iron post at each crib's +X end, and one more where a run of cribs ends (a line's end, a gate's gap, a gap under a tower). A gap is never sent.
// - A gate: the place model as any building (PlacesPart); its two leaves turned on their hinges by PlaceView.Open (0 shut .. 1 open, 100 degrees, swung inward), drawn as moving
//   pieces; below half health the bent leaves hang crooked.
// - A Ridge, piece by piece (kind 5): whole, hurt, charred; a piece gone back to turf is not sent. Each sits on the bank the rules raised (the ground at its middle is its top).
// Nothing is made per frame after the first.
public sealed partial class PlacesPart
{
    private KindDraw? _crib, _cribDented, _cribBreached, _cribPost, _leaf, _leafBent, _ridge, _ridgeHurt, _ridgeCharred; private bool _wallsLoaded;
    /// <summary>A gate's hinges, from gate.place's head (hingeAt: x either side, y, z), and the leaves' swing (degrees).</summary>
    private Vector3 _hingeAt = new(3.95f, 0, 0); private const float LeafSwing = 100;

    private void LoadWalls()
    {
        _wallsLoaded = true; KindDraw? Own(string n) => PlaceModel.Exists(n) ? Load(n) : null; KindDraw? Moving(KindDraw? k) => k is null ? null : Twin(k);
        _crib = Own("wall_crib"); _cribDented = Own("wall_crib_dented") ?? _crib; _cribBreached = Own("wall_crib_breached"); _cribPost = Own("wall_post");
        _leaf = Moving(Own("gate_leaf")); _leafBent = Moving(Own("gate_leaf_bent")) ?? _leaf; // the leaves swing: drawn as moving, so kept shadows stay kept
        _ridge = Own("ridge_piece"); _ridgeHurt = Own("ridge_piece_hurt") ?? _ridge; _ridgeCharred = Own("ridge_charred");
        try // the hinges, as the art wrote them in gate.place's head
        {
            if (!PlaceModel.Exists("gate")) return; using var f = File.OpenRead(PlaceModel.PathOf("gate")); var four = new byte[8]; if (f.Read(four, 0, 8) < 8) return; var n = BitConverter.ToInt32(four, 4); if (n <= 0 || n > 1 << 20) return;
            var head = new byte[n]; if (f.Read(head, 0, n) < n) return; using var j = JsonDocument.Parse(head); var r = j.RootElement;
            if (r.TryGetProperty("hingeAt"u8, out var h) && h.GetArrayLength() >= 3) _hingeAt = new Vector3(h[0].GetSingle(), h[1].GetSingle(), h[2].GetSingle());
        }
        catch (Exception e) when (e is IOException or JsonException or InvalidOperationException) { } // the art's numbers above stand
    }

    /// <summary>The wall and ridge models' kept shadows are made again (the pieces changed).</summary>
    private void WallsChanged() { Changed(_crib); Changed(_cribDented); Changed(_cribBreached); Changed(_cribPost); Changed(_ridge); Changed(_ridgeHurt); Changed(_ridgeCharred); }

    /// <summary>One piece of a wall (kind 4) or a Ridge (kind 5), at its spot on the ground. i: its place in the list (its neighbours are looked at for the run's end).</summary>
    private void WallPiece(LiveContext c, int i, in PieceView p, Vector3 at, float seed)
    {
        if (!_wallsLoaded) LoadWalls();
        if (p.Kind == 5) { var r = p.State switch { 1 => _ridge, 2 => _ridgeHurt, 10 => _ridgeCharred, _ => null }; if (r is not null) Add(r, Piece(at, p.Yaw + (seed - 0.5f) * 0.04f, seed)); return; }
        var k = p.State switch { 1 => _crib, 2 => _cribDented, 3 => _cribBreached, _ => null }; if (k is null) return; Add(k, Piece(at, p.Yaw, seed));
        if (_cribPost is null) return; var (s, co) = MathF.SinCos(p.Yaw); var right = new Vector3(co, 0, -s); // the crib's +X
        Post(c, at + right * 1.5f, p.Yaw, seed);
        var end = at - right * 1.5f; var joined = false; // a crib before or after it in the list whose +X post stands at this crib's -X end: no second post there
        for (var j = Math.Max(0, i - 1); j <= Math.Min(_piecesN - 1, i + 1) && !joined; j++)
        {
            if (j == i) continue; ref readonly var o = ref _piecesNow[j]; if (o.Building != p.Building || o.Kind != 4) continue; var (s2, c2) = MathF.SinCos(o.Yaw);
            float px = (float)(o.X - c.OriginX) + c2 * 1.5f, pz = (float)(o.Z - c.OriginZ) - s2 * 1.5f; joined = (px - end.X) * (px - end.X) + (pz - end.Z) * (pz - end.Z) < 0.25f;
        }
        if (!joined) Post(c, end, p.Yaw, seed);
    }
    private void Post(LiveContext c, Vector3 at, float yaw, float seed) { at.Y = c.Sim.Ground(at.X + c.OriginX, at.Z + c.OriginZ); Add(_cribPost!, Piece(at, yaw, seed)); }

    /// <summary>Each frame: every standing gate's two leaves, turned by how open it is (inward, about its hinges); bent and hanging crooked below half health.</summary>
    private void GateLeaves(LiveContext c)
    {
        if (!_wallsLoaded) LoadWalls(); if (_leaf is null) return;
        for (var i = 0; i < _count; i++)
        {
            ref readonly var v = ref _view[i]; if (v.Kind >= _infoOf.Length || _infoOf[v.Kind] is not { Does: Purpose.Gate } || v.Built < 1 || v.Health <= 0.001f) continue;
            var leaf = v.Health < 0.5f && _leafBent is not null ? _leafBent : _leaf; var crooked = v.Health < 0.5f ? 0.07f : 0f; var swing = Math.Clamp(v.Open, 0, 1) * LeafSwing * MathF.PI / 180;
            var (s, co) = MathF.SinCos(v.Yaw); var right = new Vector2(co, -s); var mid = new Vector2((float)(v.X - c.OriginX), (float)(v.Z - c.OriginZ)); var fwd = new Vector2(s, co);
            for (var side = -1; side <= 1; side += 2)
            {
                var hinge = mid + right * (_hingeAt.X * side) + fwd * _hingeAt.Z; var y = c.Sim.Ground(hinge.X + c.OriginX, hinge.Y + c.OriginZ) + _hingeAt.Y;
                var yaw = side < 0 ? v.Yaw + swing + crooked : v.Yaw + MathF.PI - swing - crooked; // the left leaf runs along +X from its hinge, the right one turned half round; both swing inward (-Z)
                Add(leaf, new PlaceInstance { Place = new Vector4(hinge.X, y, hinge.Y, yaw), State = new Vector4(1, 1, 0, 0), Move = new Vector4(0, 0, (v.Id & 7) / 8f, 0), Tint = Vector4.Zero, Light = new Vector4(0, 0, 1, 0) });
            }
        }
    }
}
