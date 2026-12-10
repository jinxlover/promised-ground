using System.Numerics;
using Dirtside.Live;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Places;

/// <summary>
/// Build 4 draw hook (C0 contract), owned by the tunnels track. Bug holes and tremors, as plain stand-ins until there are models:
/// a bug hole is a black mouth in a ring of thrown-up earth lumps, with a ruddy lip on the side the bugs come out (its building, <see cref="Purpose.BugHole"/>; a fallen one is a dark scar);
/// where our side feels a tunnel being dug (<see cref="IWar.CopyTremors"/>) the ground shows short dark cracks round the mark, as wide as the mark is rough.
/// The heave before a hole opens is look only (Build 5): the bulge below over the waiting head, with dust from the effects (Heave happenings).
/// Build 5 (item 36, fog W2): where our side watches a tunnel on the move (<see cref="IWar.CopyHeaves"/>), a travelling bulge of earth lumps rides over it, rising ahead and settling behind,
/// rippling, with short cracks at its front, and a faint line of cracks stays behind where it was seen. Look only, plain earth that never glows; drawn every frame, carried on between the
/// rules' once-a-second places at the speed it was seen to go, so it moves smoothly. Unwatched it is only ever a tremor mark.
/// v0.1.1 (bugwire W5): once the hole has a model (assets/places/bug_hole.place) the place pass draws the hole, its ruin and its kept shape, and no hole boxes are made here;
/// the tremors and the heave stay.
/// Made by <see cref="WarYard"/> in a war and called once a frame from its <see cref="WarYard.Frame"/>. It decides nothing. Nothing is allocated per frame: lots and lists are kept.
/// </summary>
public sealed class HoleDraw : IDisposable
{
    private readonly IWar _war; private readonly BoxPass _pass; private readonly int _holeKind = -1; private readonly bool _modelled; private ISimView? _sim; private readonly Func<double, double, float, BoxLot> _holeLot;
    private readonly List<BoxLot> _spare = []; private int _used; private long _drawnTick = -100; private int _drawnHash = -1;
    private readonly TremorView[] _tremors = new TremorView[64];
    /// <summary>v0.3.3 (v033-pit): the faint rings of cracked earth over settled Lychs our side sees (<see cref="IWar.CopyCracks"/>).</summary>
    private readonly TremorView[] _cracks = new TremorView[64];
    // Build 5 (item 36): the heaves as last told and the ones before, how fast each was seen to go, when they were told; the crack line left behind (a ring), and the pass drawn anew each frame.
    private readonly BoxPass _heavePass; private readonly List<BoxLot> _heaveSpare = []; private int _heaveUsed;
    private readonly HeaveView[] _heaves = new HeaveView[64], _was = new HeaveView[64]; private readonly Vector2[] _goes = new Vector2[64]; private int _heavesN, _wasN; private double _toldAt;
    private const int Trail = 256; private const float TrailLasts = 90; private readonly Vector4[] _trail = new Vector4[Trail]; private readonly double[] _trailAt = new double[Trail]; private int _trailN, _trailNext;
    private static readonly Vector3 Earth = new(0.13f, 0.095f, 0.065f), Dark = new(0.012f, 0.009f, 0.008f), Lip = new(0.34f, 0.12f, 0.06f), Crack = new(0.03f, 0.022f, 0.016f);

    public HoleDraw(LiveContext c, IWar war)
    {
        _war = war; _modelled = Modelled(WarYard.Modelled); _holeLot = (x, z, radius) => Lot(x, z, _sim!.Ground(x, z), radius); for (var k = 0; k < c.Sim.Kinds.Count; k++) if (c.Sim.Kinds[k].IsPlace && c.Sim.Kinds[k].Name == "bug_hole") { _holeKind = k; break; }
        _pass = new BoxPass(c.Gpu, c.Renderer.Lighting); _pass.SetOrigin(c.OriginX, c.OriginZ); c.Renderer.Opaque.Add(_pass); c.Renderer.Casters.Add(_pass);
        _heavePass = new BoxPass(c.Gpu, c.Renderer.Lighting); _heavePass.SetOrigin(c.OriginX, c.OriginZ); c.Renderer.Opaque.Add(_heavePass); // moves every frame: no kept shadows
    }

    /// <summary>Once a frame. Built again at most every half second of the rules, and only when something changed.</summary>
    public void Frame(LiveContext c)
    {
        Heaves(c); _pass.SetOrigin(c.OriginX, c.OriginZ); var tick = c.Sim.Tick; if (tick - _drawnTick < 10 && tick >= _drawnTick) return; _drawnTick = tick;
        var n = _war.CopyTremors(_tremors); var hash = n; for (var i = 0; i < n; i++) hash = hash * 31 + (int)_tremors[i].X * 7 + (int)_tremors[i].Z;
        var cracks = _war.CopyCracks(_cracks); hash = hash * 31 + cracks; for (var i = 0; i < cracks; i++) hash = hash * 31 + (int)(_cracks[i].X * 4) * 11 + (int)(_cracks[i].Z * 4); // v0.3.3 (v033-pit)
        if (!_modelled) foreach (ref readonly var p in c.Sim.Places) if (p.Kind == _holeKind) hash = hash * 31 + p.Id * 13 + (p.Health > 0.001f ? 1 : 0);
        if (hash == _drawnHash) return; _drawnHash = hash; _used = 0;
        if (!_modelled && _holeKind >= 0) { var r = c.Sim is IChanging { Data.Hive.Tunnel: { } td } ? MathF.Max(0.5f, td.Hole) : MathF.Max(1.5f, c.Sim.Kinds[_holeKind].Radius); _sim = c.Sim; Holes(c.Sim.Places, _holeKind, r, false, _holeLot); }
        for (var i = 0; i < n; i++) Tremor(c, _tremors[i]);
        for (var i = 0; i < cracks; i++) Cracked(c, _cracks[i]); // v0.3.3 (v033-pit)
        _pass.Lots.Clear(); for (var i = 0; i < _used; i++) _pass.Lots.Add(_spare[i]); _pass.Changed();
    }

    private BoxLot Lot(double x, double z, float y, float radius)
    {
        if (_used == _spare.Count) _spare.Add(new BoxLot()); var l = _spare[_used++]; l.Boxes.Clear(); l.X = x; l.Z = z; l.Y = y; l.Radius = radius; l.Height = 2; l.Big = 0; return l;
    }

    /// <summary>One box: its foot's middle at (x, y, z) from the lot, half width, height, half depth, turned so far.</summary>
    private static void Put(BoxLot l, float x, float y, float z, float hx, float h, float hz, Vector3 colour, float turn = 0) { l.Boxes.Add(new Box { At = new Vector4(x, y, z, turn), Half = new Vector4(hx, h, hz, 0), Colour = new Vector4(colour, 1) }); l.Big = l.Boxes.Count; }

    /// <summary>v0.1.1 (bugwire W5): whether the bug hole has a model of its own (then the place pass draws it and no hole boxes are made). exists: does assets/places/&lt;name&gt;.place exist.</summary>
    public static bool Modelled(Func<string, bool> exists) => exists("bug_hole");

    /// <summary>The boxes of every bug hole among the places, into lots <paramref name="lot"/> gives (x, z, radius), none when the hole has a model. The checks call it with no graphics card.</summary>
    public static int Holes(ReadOnlySpan<PlaceView> places, int holeKind, float r, bool modelled, Func<double, double, float, BoxLot> lot)
    {
        var boxes = 0; if (modelled) return 0;
        foreach (ref readonly var p in places) if (p.Kind == holeKind) { var l = lot(p.X, p.Z, r * 2.2f); Shape(l, p, r); boxes += l.Boxes.Count; }
        return boxes;
    }

    /// <summary>A bug hole as boxes, until it has a model: as wide as hive.json tunnel.hole, dark in the middle, earth heaped round, a ruddy lip towards where they go. Fallen: a low dark scar.</summary>
    private static void Shape(BoxLot l, in PlaceView p, float r)
    {
        var d = new Dice((ulong)(uint)p.Id * 7919);
        if (p.Health <= 0.001f) { Put(l, 0, -0.3f, 0, r * 1.1f, 0.34f, r * 1.1f, Earth * 0.55f, 0.4f); for (var i = 0; i < 6; i++) { var a = i * MathF.Tau / 6; Put(l, MathF.Sin(a) * r * 1.2f, -0.1f, MathF.Cos(a) * r * 1.2f, 0.5f, 0.2f, 0.4f, Earth * 0.7f, a); } return; }
        Put(l, 0, -0.5f, 0, r * 0.62f, 0.55f, r * 0.62f, Dark, 0.4f); Put(l, 0, -0.5f, 0, r * 0.62f, 0.55f, r * 0.62f, Dark, 1.185f); // the mouth: two turned squares make a rough round
        for (var i = 0; i < 10; i++) { var a = i * MathF.Tau / 10 + d.Range(-0.15f, 0.15f); var s = d.Range(0.45f, 0.8f); Put(l, MathF.Sin(a) * r * 0.95f, -0.15f, MathF.Cos(a) * r * 0.95f, r * 0.26f * s, d.Range(0.35f, 0.7f), r * 0.18f, Earth * d.Range(0.8f, 1.15f), a); }
        var (sy, cy) = MathF.SinCos(p.Yaw); Put(l, sy * r * 0.75f, 0.05f, cy * r * 0.75f, r * 0.42f, 0.12f, r * 0.16f, Lip, p.Yaw + MathF.PI / 2); // the side they come out of
    }

    /// <summary>Where our side feels a tunnel: short dark cracks scattered within the mark's radius (a listening post hears it sharper: fewer cracks, a smaller mark).</summary>
    private void Tremor(LiveContext c, in TremorView t)
    {
        var y = c.Sim.Ground(t.X, t.Z); var l = Lot(t.X, t.Z, y, t.Radius + 3); var d = new Dice((ulong)(uint)((int)t.X * 73856093 ^ (int)t.Z * 19349663)); var many = t.Strength >= 1 ? 5 : 9;
        for (var i = 0; i < many; i++) { var a = d.Range(0, MathF.Tau); var r = t.Radius * MathF.Sqrt(d.Unit()); Put(l, MathF.Sin(a) * r, -0.04f, MathF.Cos(a) * r, d.Range(0.6f, 1.6f), 0.08f, 0.07f, Crack, d.Range(0, MathF.PI)); }
    }

    /// <summary>v0.3.3 (v033-pit): earth cracked over a Lych's lid: ten short cracks running out from a ring of the lid's size and three broken arcs along it, flat on the ground. Faint
    /// (lych.crackFaint): the cracks are only a little darker than the earth, and thin; something a watchful eye finds, never a marker. No glow, no word.</summary>
    private void Cracked(LiveContext c, in TremorView t)
    {
        var y = c.Sim.Ground(t.X, t.Z); var r = MathF.Max(0.3f, t.Radius); var l = Lot(t.X, t.Z, y, r + 1.5f); var d = new Dice((ulong)(uint)((int)(t.X * 8) * 73856093 ^ (int)(t.Z * 8) * 19349663));
        var faint = Math.Clamp(t.Strength, 0, 1); var colour = Vector3.Lerp(Earth * 1.15f, Crack, faint); var wide = 0.025f + 0.03f * faint;
        for (var i = 0; i < 10; i++) { var a = i * MathF.Tau / 10 + d.Range(-0.2f, 0.2f); var long_ = d.Range(0.18f, 0.42f) * r; var at = r * d.Range(0.9f, 1.1f) + long_ * 0.5f; float px = MathF.Sin(a) * at, pz = MathF.Cos(a) * at; Put(l, px, c.Sim.Ground(t.X + px, t.Z + pz) - y - 0.03f, pz, wide, 0.05f, long_ * 0.5f, colour, a); }
        for (var arc = 0; arc < 3; arc++)
        {
            var from = arc * MathF.Tau / 3 + d.Range(0, 1.2f); var pieces = 2 + d.Below(3);
            for (var k = 0; k < pieces; k++) { var a = from + k * 0.32f; var rr = r * d.Range(0.94f, 1.04f); var seg = r * 0.17f; float px = MathF.Sin(a) * rr, pz = MathF.Cos(a) * rr; Put(l, px, c.Sim.Ground(t.X + px, t.Z + pz) - y - 0.03f, pz, seg, 0.05f, wide, colour, a); }
        }
    }

    // ---- Build 5 (item 36): the moving heave.

    /// <summary>Where a heave told at (x, z), going (vx, vz) m/s, is drawn after so many seconds: carried on at most 1.2 s, so a stopped tunnel is never drawn far past its head.</summary>
    public static Vector2 Carried(float x, float z, Vector2 goes, double since) => new Vector2(x, z) + goes * (float)Math.Clamp(since, 0, 1.2);

    /// <summary>Every frame: take the rules' heaves when they change (about once a second), carry each on at the speed it went, and build its boxes.</summary>
    private void Heaves(LiveContext c)
    {
        _heavePass.SetOrigin(c.OriginX, c.OriginZ); var now = c.TickTime + c.Blend / ISimView.TicksPerSecond; Span<HeaveView> fresh = stackalloc HeaveView[_heaves.Length]; var n = _war.CopyHeaves(fresh); var changed = n != _heavesN;
        for (var i = 0; i < n && !changed; i++) changed = fresh[i] != _heaves[i];
        if (changed)
        {
            // Each new heave is matched with the nearest old one within 40 m: their distance over the time between is how fast it goes.
            Array.Copy(_heaves, _was, _heavesN); _wasN = _heavesN; var dt = Math.Clamp(now - _toldAt, 0.3, 3); _toldAt = now; _heavesN = n;
            for (var i = 0; i < n; i++)
            {
                _heaves[i] = fresh[i]; _goes[i] = default; var best = 40f * 40; for (var k = 0; k < _wasN; k++) { var d = Vector2.DistanceSquared(new(_was[k].X, _was[k].Z), new(fresh[i].X, fresh[i].Z)); if (d < best) { best = d; _goes[i] = new Vector2(fresh[i].X - _was[k].X, fresh[i].Z - _was[k].Z) / (float)dt; } }
            }
        }
        _heaveUsed = 0; var since = now - _toldAt;
        for (var i = 0; i < _heavesN; i++) { ref readonly var h = ref _heaves[i]; var at = Carried(h.X, h.Z, _goes[i], since); Bulge(c, i, at, h, now); Leave(at, h, now); }
        CracksLeft(c, now); _heavePass.Lots.Clear(); for (var i = 0; i < _heaveUsed; i++) _heavePass.Lots.Add(_heaveSpare[i]);
    }

    private BoxLot HeaveLot(double x, double z, float y, float radius)
    {
        if (_heaveUsed == _heaveSpare.Count) _heaveSpare.Add(new BoxLot()); var l = _heaveSpare[_heaveUsed++]; l.Boxes.Clear(); l.X = x; l.Z = z; l.Y = y; l.Radius = radius; l.Height = 2; l.Big = 0; return l;
    }

    /// <summary>The bulge: earth lumps in an oval as long as the heave's size along its way, highest a little ahead of the middle and settling behind, each rising and falling as a ripple runs
    /// back along it; short dark cracks open at its front. Plain earth colours only.</summary>
    private void Bulge(LiveContext c, int i, Vector2 at, in HeaveView h, double now)
    {
        var size = MathF.Max(1, h.Size); var y = c.Sim.Ground(at.X, at.Y); var l = HeaveLot(at.X, at.Y, y, size * 1.4f); var d = new Dice(0xBEAFUL + (ulong)i * 7919); var (sy, cy) = MathF.SinCos(h.Direction); var t = (float)(now % 1000);
        for (var k = 0; k < 22; k++)
        {
            float u = d.Range(-1, 1), v = d.Range(-1, 1) * MathF.Sqrt(MathF.Max(0, 1 - u * u)); var along = u * size * 0.55f; var aside = v * size * 0.3f; // u: -1 behind .. 1 ahead
            var shape = MathF.Max(0, u < 0.3f ? 1 - (0.3f - u) / 1.3f * 0.9f : 1 - (u - 0.3f) / 0.7f); var ripple = 0.7f + 0.3f * MathF.Sin(t * 5 - u * 4 + k); var high = size * 0.07f * h.Strength * shape * ripple;
            if (high < 0.03f) continue; float x = sy * along + cy * aside, z = cy * along - sy * aside; var lump = size * d.Range(0.07f, 0.12f);
            Put(l, x, c.Sim.Ground(at.X + x, at.Y + z) - y - lump * 0.3f, z, lump, high, lump * 0.8f, Earth * d.Range(0.85f, 1.2f), h.Direction + d.Range(-0.6f, 0.6f));
        }
        for (var k = 0; k < 5; k++) { float u = 0.55f + d.Range(0, 0.4f), v = d.Range(-0.7f, 0.7f); float x = sy * u * size * 0.55f + cy * v * size * 0.3f, z = cy * u * size * 0.55f - sy * v * size * 0.3f; Put(l, x, c.Sim.Ground(at.X + x, at.Y + z) - y - 0.03f, z, size * d.Range(0.08f, 0.16f), 0.07f, 0.06f, Crack, h.Direction + d.Range(-1, 1)); }
    }

    /// <summary>Behind a heave our side watched, a crack line stays on the ground: a point every 2.5 m it went, kept so long (the oldest give way).</summary>
    private void Leave(Vector2 at, in HeaveView h, double now)
    {
        for (var k = 0; k < _trailN; k++) { var j = (_trailNext - 1 - k + Trail * 2) % Trail; if (now - _trailAt[j] > 3) break; if (Vector2.DistanceSquared(new(_trail[j].X, _trail[j].Y), at) < 2.5f * 2.5f) return; } // near one laid lately: not again
        _trail[_trailNext] = new Vector4(at.X, at.Y, h.Direction, MathF.Max(1, h.Size)); _trailAt[_trailNext] = now; _trailNext = (_trailNext + 1) % Trail; _trailN = Math.Min(Trail, _trailN + 1);
    }

    /// <summary>The crack line left behind: thin dark cracks along the way it went, thinning out as they age.</summary>
    private void CracksLeft(LiveContext c, double now)
    {
        for (var k = 0; k < _trailN; k++)
        {
            var age = (float)(now - _trailAt[k]); if (age > TrailLasts || age < 0) continue; var p = _trail[k]; var y = c.Sim.Ground(p.X, p.Y); var l = HeaveLot(p.X, p.Y, y, p.W); var left = 1 - age / TrailLasts; var d = new Dice((ulong)k * 104729 + 17);
            for (var j = 0; j < 3; j++) Put(l, d.Range(-0.3f, 0.3f) * p.W, -0.03f, d.Range(-0.3f, 0.3f) * p.W, p.W * d.Range(0.1f, 0.2f) * (0.4f + 0.6f * left), 0.06f, 0.05f, Crack, p.Z + d.Range(-0.5f, 0.5f));
        }
    }

    public void Dispose() { _pass.Dispose(); _heavePass.Dispose(); }
}
