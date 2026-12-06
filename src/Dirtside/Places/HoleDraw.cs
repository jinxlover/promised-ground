using System.Numerics;
using Dirtside.Live;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Places;

/// <summary>
/// Build 4 draw hook (C0 contract), owned by the tunnels track. Bug holes and tremors, as plain stand-ins until there are models:
/// a bug hole is a black mouth in a ring of thrown-up earth lumps, with a ruddy lip on the side the bugs come out (its building, <see cref="Purpose.BugHole"/>; a fallen one is a dark scar);
/// where our side feels a tunnel being dug (<see cref="IWar.CopyTremors"/>) the ground shows short dark cracks round the mark, as wide as the mark is rough.
/// The heave before a hole opens is the ground itself rising (the rules raise it), with dust from the effects (Heave happenings).
/// Made by <see cref="WarYard"/> in a war and called once a frame from its <see cref="WarYard.Frame"/>. It decides nothing. Nothing is allocated per frame: lots and lists are kept.
/// </summary>
public sealed class HoleDraw : IDisposable
{
    private readonly IWar _war; private readonly BoxPass _pass; private readonly int _holeKind = -1;
    private readonly List<BoxLot> _spare = []; private int _used; private long _drawnTick = -100; private int _drawnHash = -1;
    private readonly TremorView[] _tremors = new TremorView[64];
    private static readonly Vector3 Earth = new(0.13f, 0.095f, 0.065f), Dark = new(0.012f, 0.009f, 0.008f), Lip = new(0.34f, 0.12f, 0.06f), Crack = new(0.03f, 0.022f, 0.016f);

    public HoleDraw(LiveContext c, IWar war)
    {
        _war = war; for (var k = 0; k < c.Sim.Kinds.Count; k++) if (c.Sim.Kinds[k].IsPlace && c.Sim.Kinds[k].Name == "bug_hole") { _holeKind = k; break; }
        _pass = new BoxPass(c.Gpu, c.Renderer.Lighting); _pass.SetOrigin(c.OriginX, c.OriginZ); c.Renderer.Opaque.Add(_pass); c.Renderer.Casters.Add(_pass);
    }

    /// <summary>Once a frame. Built again at most every half second of the rules, and only when something changed.</summary>
    public void Frame(LiveContext c)
    {
        _pass.SetOrigin(c.OriginX, c.OriginZ); var tick = c.Sim.Tick; if (tick - _drawnTick < 10 && tick >= _drawnTick) return; _drawnTick = tick;
        var n = _war.CopyTremors(_tremors); var hash = n; for (var i = 0; i < n; i++) hash = hash * 31 + (int)_tremors[i].X * 7 + (int)_tremors[i].Z;
        foreach (ref readonly var p in c.Sim.Places) if (p.Kind == _holeKind) hash = hash * 31 + p.Id * 13 + (p.Health > 0.001f ? 1 : 0);
        if (hash == _drawnHash) return; _drawnHash = hash; _used = 0;
        foreach (ref readonly var p in c.Sim.Places) if (p.Kind == _holeKind) Hole(c, p);
        for (var i = 0; i < n; i++) Tremor(c, _tremors[i]);
        _pass.Lots.Clear(); for (var i = 0; i < _used; i++) _pass.Lots.Add(_spare[i]); _pass.Changed();
    }

    private BoxLot Lot(double x, double z, float y, float radius)
    {
        if (_used == _spare.Count) _spare.Add(new BoxLot()); var l = _spare[_used++]; l.Boxes.Clear(); l.X = x; l.Z = z; l.Y = y; l.Radius = radius; l.Height = 2; l.Big = 0; return l;
    }

    /// <summary>One box: its foot's middle at (x, y, z) from the lot, half width, height, half depth, turned so far.</summary>
    private static void Put(BoxLot l, float x, float y, float z, float hx, float h, float hz, Vector3 colour, float turn = 0) { l.Boxes.Add(new Box { At = new Vector4(x, y, z, turn), Half = new Vector4(hx, h, hz, 0), Colour = new Vector4(colour, 1) }); l.Big = l.Boxes.Count; }

    /// <summary>A bug hole: as wide as hive.json tunnel.hole, dark in the middle, earth heaped round, a ruddy lip towards where they go. Fallen: a low dark scar.</summary>
    private void Hole(LiveContext c, in PlaceView p)
    {
        var r = c.Sim is IChanging { Data.Hive.Tunnel: { } td } ? MathF.Max(0.5f, td.Hole) : MathF.Max(1.5f, c.Sim.Kinds[p.Kind].Radius); var y = c.Sim.Ground(p.X, p.Z); var l = Lot(p.X, p.Z, y, r * 2.2f); var d = new Dice((ulong)(uint)p.Id * 7919);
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

    public void Dispose() => _pass.Dispose();
}
