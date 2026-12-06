using System.Numerics;
using Dirtside.Live;
using Dirtside.Sim;

namespace Dirtside.Places;

/// <summary>
/// Build 4 draw hook (C0 contract), owned by the fence track. The sonic fence as plain readable stand-ins (gameplay before looks): each thump post a 6 m grey post (its war.json height)
/// on a dark foot plate, with an orange cap that is bright while it thumps and dull while it has no power; a broken post a stump with its top lying beside it; a post still to be
/// built a pale stub as far as the line is built. Between posts a thin line on the ground: rust-orange where the band holds (no tunnel gets under), grey where it is open (a gap).
/// The thump's ring and dust are the effects' (EffectsPart, Thump happenings). IWar.CopyFence and CopyBuildings (how far each fence is built).
/// Made by <see cref="WarYard"/> in a war and called once a frame from its <see cref="WarYard.Frame"/>. It decides nothing. Nothing is allocated per frame: arrays and lots are kept.
/// </summary>
public sealed class FenceDraw : IDisposable
{
    private readonly IWar _war; private readonly BoxPass _pass; private readonly List<BoxLot> _spare = []; private int _used; private long _drawnTick = -100; private int _drawnHash = -1;
    private readonly FenceView[] _posts = new FenceView[2048]; private readonly BuildingNow[] _all = new BuildingNow[1300]; private readonly float _height = 6;
    private readonly Dictionary<int, int> _built = new(64); // Build 5: an unfinished fence's place in _all, by its Number
    private static readonly Vector3 Post = new(0.36f, 0.37f, 0.38f), Plate = new(0.05f, 0.05f, 0.055f), Cap = new(1.0f, 0.42f, 0.05f), Dull = new(0.22f, 0.12f, 0.06f),
        Rising = new(0.55f, 0.58f, 0.50f), Holds = new(0.55f, 0.24f, 0.05f), Open = new(0.16f, 0.16f, 0.16f);

    public FenceDraw(LiveContext c, IWar war)
    {
        _war = war; foreach (var k in war.BuildingKinds) if (k.Does == Purpose.Fence) _height = MathF.Max(1, k.Height);
        _pass = new BoxPass(c.Gpu, c.Renderer.Lighting); _pass.SetOrigin(c.OriginX, c.OriginZ); c.Renderer.Opaque.Add(_pass); c.Renderer.Casters.Add(_pass);
    }

    /// <summary>Once a frame. Built again at most every half second of the rules, and only when something changed.</summary>
    public void Frame(LiveContext c)
    {
        _pass.SetOrigin(c.OriginX, c.OriginZ); var tick = c.Sim.Tick; if (tick - _drawnTick < 10 && tick >= _drawnTick) return; _drawnTick = tick;
        var n = _war.CopyFence(_posts); var hash = n;
        for (var i = 0; i < n; i++) { ref var p = ref _posts[i]; hash = hash * 31 + p.Building * 13 + (int)p.X * 7 + (int)p.Z + (p.Working ? 1 : 0) + (p.Broken ? 2 : 0) + (p.BandHalf > 0 ? 4 : 0); }
        _built.Clear(); if (n > 0) { var b = _war.CopyBuildings(_all); for (var i = 0; i < b; i++) if (_all[i].Long > 0 && _all[i].Built < 1 && !_all[i].Ruin) { _built[_all[i].Number] = i; hash = hash * 31 + (int)(_all[i].Built * 32) + (int)(_all[i].Dug % 1000003); } }
        if (c.Sim is Dirtside.Sim.Battle.IChanging { Data: { } data }) { _step = data.Builders.LineStep; _least = data.Builders.StretchLeast; }
        if (hash == _drawnHash) return; _drawnHash = hash; _used = 0;
        for (var i = 0; i < n;)
        {
            var end = i; var rising = _built.TryGetValue(_posts[i].Building, out var at); while (end < n && _posts[end].Building == _posts[i].Building) end++; var built = rising ? _all[at].Built : 1;
            for (var k = i; k < end; k++) { var up = !rising || Dug(_all[at], _posts[k].X, _posts[k].Z); PostAt(c, _posts[k], built >= 1, up); if (k + 1 < end) Line(c, _posts[k], built >= 1); } // Build 5: a post stands when its stretch is done (stretches go in any order)
            i = end;
        }
        _pass.Lots.Clear(); for (var i = 0; i < _used; i++) _pass.Lots.Add(_spare[i]); _pass.Changed();
    }

    private float _step = 10, _least = 6;
    /// <summary>Build 5 (buildings-wire W4, item 8): the post has a model of its own (sonic_fence.place), drawn by PlacesPart once the fence stands; the cap sits on its top.</summary>
    private readonly bool _postModel = WarYard.Modelled("sonic_fence"); private float _postTop => PlacesPart.Current?.TopOf("sonic_fence") ?? _height; // war.json builders.lineStep and stretchLeast: how a line is cut into stretches

    /// <summary>Build 5 (item 6): the stretch of fence line f that x, z lies on is done (its bit in BuildingNow.Dug).</summary>
    private bool Dug(in BuildingNow f, float x, float z)
    {
        var dir = new Vector2(MathF.Sin(f.Yaw), MathF.Cos(f.Yaw)); var t = Math.Clamp(Vector2.Dot(new Vector2(x - f.X, z - f.Z), dir) + f.Long / 2, 0, f.Long); var n = Dirtside.Sim.Battle.LineStretches.Count(f.Long, _step, _least);
        var k = Math.Clamp((int)(t / Dirtside.Sim.Battle.LineStretches.Step(f.Long, _step)), 0, Math.Max(0, n - 1)); return (f.Dug >> k & 1) != 0;
    }

    private BoxLot Lot(double x, double z, float y, float radius, float height)
    {
        if (_used == _spare.Count) _spare.Add(new BoxLot()); var l = _spare[_used++]; l.Boxes.Clear(); l.X = x; l.Z = z; l.Y = y; l.Radius = radius; l.Height = height; l.Big = 0; return l;
    }
    /// <summary>One box: its foot's middle at (x, y, z) from the lot, half width, height, half depth, turned so far (0: its depth along +Z).</summary>
    private static void Put(BoxLot l, float x, float y, float z, float hx, float h, float hz, Vector3 colour, float turn = 0) { l.Boxes.Add(new Box { At = new Vector4(x, y, z, turn), Half = new Vector4(hx, h, hz, 0), Colour = new Vector4(colour, 1) }); l.Big = l.Boxes.Count; }

    /// <summary>A post: a dark foot plate, the grey post, the cap on top (bright while it thumps). Broken: a stump and its top lying on the ground. Not built yet: a pale stub or nothing.</summary>
    private void PostAt(LiveContext c, in FenceView p, bool standing, bool up)
    {
        var y = c.Sim.Ground(p.X, p.Z); var h = _height; var l = Lot(p.X, p.Z, y, h * 0.6f + 1, h); var turn = MathF.Atan2(p.ToX - p.FromX, p.ToZ - p.FromZ);
        if (!_postModel || !standing) Put(l, 0, -0.05f, 0, 0.7f, 0.15f, 0.7f, Plate, turn); // Build 5: the model has its own foot
        if (!standing) { if (up) Put(l, 0, 0, 0, 0.14f, MathF.Max(0.4f, h * 0.35f), 0.14f, Rising, turn); return; }
        if (_postModel) { if (!p.Broken) Put(l, 0, _postTop, 0, 0.26f, 0.35f, 0.26f, p.Working ? Cap : Dull, turn); return; } // Build 5 (buildings-wire W4): the post is its model (PlacesPart); the cap still says whether it thumps
        if (p.Broken) { Put(l, 0, 0, 0, 0.16f, h * 0.3f, 0.16f, Post, turn); Put(l, 1.2f, 0.05f, h * 0.3f, 0.16f, 0.32f, h * 0.32f, Post, turn + 0.6f); return; } // the top lies beside the stump
        Put(l, 0, 0, 0, 0.16f, h, 0.16f, Post, turn); Put(l, 0, h, 0, 0.26f, 0.35f, 0.26f, p.Working ? Cap : Dull, turn); Put(l, 0, 0.1f, 0, 0.3f, 0.5f, 0.3f, Post * 0.7f, turn); // a heavier foot where it strikes
    }

    /// <summary>The thin line on the ground from this post to the next, in pieces that follow the ground: rust-orange where the band holds, grey where it is open.</summary>
    private void Line(LiveContext c, in FenceView p, bool standing)
    {
        float dx = p.ToX - p.FromX, dz = p.ToZ - p.FromZ, len = MathF.Sqrt(dx * dx + dz * dz); if (len < 0.5f) return; var turn = MathF.Atan2(dx, dz); var pieces = Math.Clamp((int)MathF.Ceiling(len / 6), 1, 32); var step = len / pieces;
        var ink = !standing ? Rising : p.BandHalf > 0 ? Holds : Open;
        for (var k = 0; k < pieces; k++)
        {
            var t = (k + 0.5f) / pieces; float x = p.FromX + dx * t, z = p.FromZ + dz * t; var l = Lot(x, z, c.Sim.Ground(x, z), step / 2 + 1, 0.3f);
            Put(l, 0, 0.02f, 0, 0.09f, 0.06f, step / 2 + 0.05f, ink, turn);
        }
    }

    public void Dispose() => _pass.Dispose();
}
