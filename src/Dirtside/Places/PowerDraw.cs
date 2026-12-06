using System.Numerics;
using Dirtside.Live;
using Dirtside.Sim;

namespace Dirtside.Places;

/// <summary>
/// Build 4 draw hook (C0 contract), owned by the power track. The power net as plain readable stand-ins (gameplay before looks):
/// poles at three heights (small 6 m, medium 9 m, the big one the bible's 14 m mast; heights from their war.json rows) with a cross arm, wires as thin lines between linked poles,
/// a pole still rising as a pale stub as tall as it is built; pipes as grey runs on low trestles along their line (WarYard leaves line buildings out);
/// on the offshore pump, boiler and steam engine (WarYard draws their boxes) a front arrow and what says which is which: the pump's intake towards its front, the boiler's chimney,
/// the engine's flywheel. The supply squares, the grid tint and "Grid: 640 of 900 kW" are the power view, drawn over the land by the build bar (Play/WarBar.cs).
/// Made by <see cref="WarYard"/> in a war and called once a frame from its <see cref="WarYard.Frame"/>. It decides nothing. Nothing is allocated per frame: arrays and lots are kept.
/// </summary>
public sealed class PowerDraw : IDisposable
{
    private readonly IWar _war; private readonly BoxPass _pass; private readonly List<BoxLot> _spare = []; private int _used; private long _drawnTick = -100; private int _drawnHash = -1;
    private readonly PowerPoleView[] _poles = new PowerPoleView[2000]; private readonly PowerLink[] _links = new PowerLink[8000]; private readonly BuildingNow[] _all = new BuildingNow[1300];
    private readonly int[] _index = new int[2000]; private readonly float[] _height = [6, 9, 14]; private readonly Purpose[] _does; private readonly float[] _kindHeight, _kindDeep, _kindWide;
    private static readonly Vector3 Mast = new(0.20f, 0.18f, 0.16f), Arm = new(0.10f, 0.09f, 0.08f), WireInk = new(0.02f, 0.02f, 0.02f), Rising = new(0.55f, 0.58f, 0.50f),
        Steel = new(0.33f, 0.34f, 0.36f), Bone = new(0.85f, 0.83f, 0.76f), Soot = new(0.06f, 0.055f, 0.05f), Water = new(0.10f, 0.20f, 0.26f);

    public PowerDraw(LiveContext c, IWar war)
    {
        _war = war; var kinds = war.BuildingKinds; _does = new Purpose[kinds.Count]; _kindHeight = new float[kinds.Count]; _kindDeep = new float[kinds.Count]; _kindWide = new float[kinds.Count];
        foreach (var k in kinds)
        {
            if ((uint)k.Number >= (uint)_does.Length) continue; _does[k.Number] = k.Does; _kindHeight[k.Number] = k.Height; _kindDeep[k.Number] = k.HalfDeep; _kindWide[k.Number] = k.HalfWide;
            if (k.Does == Purpose.PowerPole) _height[k.Name switch { "medium_pole" => 1, "big_pole" => 2, _ => 0 }] = MathF.Max(2, k.Height);
        }
        _modelled = new bool[kinds.Count]; foreach (var k in kinds) if ((uint)k.Number < (uint)_modelled.Length) _modelled[k.Number] = WarYard.Modelled(k.Name);
        _pass = new BoxPass(c.Gpu, c.Renderer.Lighting); _pass.SetOrigin(c.OriginX, c.OriginZ); c.Renderer.Opaque.Add(_pass); c.Renderer.Casters.Add(_pass);
    }

    /// <summary>Once a frame. Built again at most every half second of the rules, and only when something changed.</summary>
    public void Frame(LiveContext c)
    {
        _pass.SetOrigin(c.OriginX, c.OriginZ); var tick = c.Sim.Tick; if (tick - _drawnTick < 10 && tick >= _drawnTick) return; _drawnTick = tick;
        var n = _war.CopyPoles(_poles); var m = _war.CopyPowerLinks(_links); var b = _war.CopyBuildings(_all); var hash = n * 7919 + m;
        for (var i = 0; i < n; i++) hash = hash * 31 + _poles[i].Number * 13 + (int)(_poles[i].Built * 16) + (int)_poles[i].X * 3 + (int)_poles[i].Z;
        for (var i = 0; i < m; i++) hash = hash * 31 + _links[i].A * 7 + _links[i].B;
        for (var i = 0; i < b; i++) { ref var x = ref _all[i]; if (!Ours(x)) continue; hash = hash * 31 + x.Number * 17 + (int)(x.Built * 16) + (x.Ruin ? 1 : 0); }
        if (hash == _drawnHash) return; _drawnHash = hash; _used = 0;
        Array.Fill(_index, -1); for (var i = 0; i < n; i++) if ((uint)_poles[i].Number < (uint)_index.Length) _index[_poles[i].Number] = i;
        for (var i = 0; i < n; i++) if (!_poleModel[Math.Min(2, (int)_poles[i].Size)]) Pole(c, _poles[i]); // Build 5 (buildings-wire W4): a pole with a model of its own is PlacesPart's
        for (var i = 0; i < m; i++) Wire(c, _links[i]);
        for (var i = 0; i < b; i++) { ref var x = ref _all[i]; if (!Ours(x) || x.Ruin) continue; if (_does[x.Kind] == Purpose.Pipe) Pipe(c, x); else if (x.Built >= 1) Marks(c, x); }
        _pass.Lots.Clear(); for (var i = 0; i < _used; i++) _pass.Lots.Add(_spare[i]); _pass.Changed();
    }

    /// <summary>Build 5 (buildings-wire W4, item 8): which of these have models of their own (PlacesPart draws them): the poles by size, the pipe's length, and by kind the pump, boiler and engine.</summary>
    private readonly bool[] _poleModel = [WarYard.Modelled("small_pole"), WarYard.Modelled("medium_pole"), WarYard.Modelled("big_pole")]; private readonly bool _pipeModel = WarYard.Modelled("pipe"); private bool[] _modelled = [];

    private bool Ours(in BuildingNow x) => x.Side == Side.Humans && (uint)x.Kind < (uint)_does.Length && _does[x.Kind] is Purpose.Pipe or Purpose.Pump or Purpose.Boiler or Purpose.SteamEngine;

    private BoxLot Lot(double x, double z, float y, float radius, float height)
    {
        if (_used == _spare.Count) _spare.Add(new BoxLot()); var l = _spare[_used++]; l.Boxes.Clear(); l.X = x; l.Z = z; l.Y = y; l.Radius = radius; l.Height = height; l.Big = 0; return l;
    }
    /// <summary>One box: its foot's middle at (x, y, z) from the lot, half width, height, half depth, turned so far (0: its depth along +Z).</summary>
    private static void Put(BoxLot l, float x, float y, float z, float hx, float h, float hz, Vector3 colour, float turn = 0) { l.Boxes.Add(new Box { At = new Vector4(x, y, z, turn), Half = new Vector4(hx, h, hz, 0), Colour = new Vector4(colour, 1) }); l.Big = l.Boxes.Count; }
    /// <summary>A place on a building, from its own across (x) and ahead (z), turned as it stands (as the box shader turns).</summary>
    private static Vector2 Turn(float x, float z, float yaw) { var (s, c) = MathF.SinCos(yaw); return new(x * c + z * s, -x * s + z * c); }

    private float HeightOf(in PowerPoleView p) => _height[Math.Min(2, (int)p.Size)];

    /// <summary>A pole: a mast and a cross arm at its top; the big one thicker, with a second arm. Rising: a pale stub as tall as it is built.</summary>
    private void Pole(LiveContext c, in PowerPoleView p)
    {
        var h = HeightOf(p); var y = c.Sim.Ground(p.X, p.Z); var big = p.Size == 2; var w = big ? 0.32f : p.Size == 1 ? 0.18f : 0.13f; var l = Lot(p.X, p.Z, y, h * 0.6f + 1, h);
        if (p.Built < 1) { Put(l, 0, 0, 0, w, MathF.Max(0.3f, h * p.Built), w, Rising); Put(l, 0, 0, 0, w * 3, 0.15f, w * 3, Rising); return; }
        Put(l, 0, 0, 0, w, h, w, Mast); var arm = big ? 2.4f : p.Size == 1 ? 1.5f : 1.0f; Put(l, 0, h - 0.5f, 0, arm, 0.16f, w * 0.8f, Arm); if (big) Put(l, 0, h - 1.6f, 0, arm * 0.8f, 0.14f, w * 0.8f, Arm);
        for (var k = -1; k <= 1; k += 2) Put(l, k * arm * 0.85f, h - 0.34f, 0, 0.07f, 0.22f, 0.07f, Bone); // insulators where the wires hang
    }

    /// <summary>A wire from the top of one pole to the top of the other: thin straight steps with a little hang in the middle (a stand-in).</summary>
    private void Wire(LiveContext c, in PowerLink k)
    {
        if ((uint)k.A >= (uint)_index.Length || (uint)k.B >= (uint)_index.Length || _index[k.A] < 0 || _index[k.B] < 0) return; ref var a = ref _poles[_index[k.A]]; ref var b = ref _poles[_index[k.B]];
        if (a.Built < 1 || b.Built < 1) return; float ya = c.Sim.Ground(a.X, a.Z) + HeightOf(a) - 0.35f, yb = c.Sim.Ground(b.X, b.Z) + HeightOf(b) - 0.35f; float dx = b.X - a.X, dz = b.Z - a.Z, len = MathF.Sqrt(dx * dx + dz * dz); if (len < 0.1f) return;
        var y = (ya + yb) / 2; var l = Lot((a.X + b.X) / 2, (a.Z + b.Z) / 2, y, len / 2 + 1, 0.1f); var turn = MathF.Atan2(dx, dz); var steps = Math.Clamp((int)(len / 8) + 1, 1, 6);
        for (var s = 0; s < steps; s++)
        {
            var tm = (s + 0.5f) / steps; var yy = ya + (yb - ya) * tm - y - 0.4f * MathF.Sin(MathF.PI * tm) * MathF.Min(1, len / 20);
            Put(l, dx * (tm - 0.5f), yy, dz * (tm - 0.5f), 0.03f, 0.05f, len / steps / 2 + 0.02f, WireInk, turn);
        }
    }

    /// <summary>A pipe on low trestles along its line, in pieces that follow the ground; the part still to be laid faint and thin.</summary>
    private void Pipe(LiveContext c, in BuildingNow p)
    {
        if (p.Long <= 0) return; var dir = new Vector2(MathF.Sin(p.Yaw), MathF.Cos(p.Yaw)); var a = new Vector2(p.X, p.Z) - dir * (p.Long / 2); var pieces = Math.Clamp((int)MathF.Ceiling(p.Long / 4), 1, 64); var step = p.Long / pieces;
        for (var k = 0; k < pieces; k++)
        {
            var mid = a + dir * (step * (k + 0.5f)); var y = c.Sim.Ground(mid.X, mid.Y); var l = Lot(mid.X, mid.Y, y, step / 2 + 1, 1); var laid = (k + 0.5f) / pieces <= p.Built;
            if (!laid) { Put(l, 0, 0.05f, 0, 0.08f, 0.08f, step / 2, Rising, p.Yaw); continue; } if (_pipeModel) continue; // Build 5: laid lengths are the pipe model's (PlacesPart)
            Put(l, 0, 0.45f, 0, 0.22f, 0.44f, step / 2 + 0.05f, Steel, p.Yaw); Put(l, 0, 0, 0, 0.1f, 0.45f, 0.1f, Soot, p.Yaw); // the pipe and a trestle under it
        }
    }

    /// <summary>On the pump, boiler and engine: an arrow on the roof towards the front, and what tells them apart.</summary>
    private void Marks(LiveContext c, in BuildingNow b)
    {
        float h = _kindHeight[b.Kind], d = _kindDeep[b.Kind], w = _kindWide[b.Kind], yaw = b.Yaw; var l = Lot(b.X, b.Z, c.Sim.Ground(b.X, b.Z), MathF.Max(w, d) + 3, h + 3);
        void At(float x, float y, float z, float hx, float hh, float hz, Vector3 ink, float turn = 0) { var o = Turn(x, z, yaw); Put(l, o.X, y, o.Y, hx, hh, hz, ink, yaw + turn); }
        if (_modelled[b.Kind]) { for (var k = -1; k <= 1; k += 2) At(k * 0.32f, 0.02f, d + 1.45f, 0.1f, 0.06f, 0.5f, Bone, -k * MathF.PI / 4); At(0, 0.02f, d + 0.8f, 0.09f, 0.06f, 0.6f, Bone); return; } // Build 5 (buildings-wire W4): its own model shows what it is; the front arrow stays, on the ground before its front
        for (var k = -1; k <= 1; k += 2) At(k * 0.32f, h + 0.02f, d * 0.45f, 0.1f, 0.06f, 0.5f, Bone, -k * MathF.PI / 4); At(0, h + 0.02f, d * 0.05f, 0.09f, 0.06f, d * 0.4f, Bone); // the front arrow
        switch (_does[b.Kind])
        {
            case Purpose.Pump: At(0, 0.2f, d + 0.9f, 0.35f, 0.35f, 1.0f, Water); At(0, 0, d + 1.7f, 0.5f, 1.2f, 0.25f, Steel); break; // the intake reaching out to the water ahead
            case Purpose.Boiler: At(0, 0, -d * 0.55f, 0.35f, h + 2.6f, 0.35f, Soot); break; // the chimney at the back
            case Purpose.SteamEngine: At(w + 0.25f, 0.2f, -d * 0.3f, 0.2f, h * 0.9f, h * 0.45f, Steel); At(w + 0.45f, h * 0.4f, -d * 0.3f, 0.12f, 0.25f, 0.25f, Soot); break; // the flywheel on its side
        }
    }

    public void Dispose() => _pass.Dispose();
}
