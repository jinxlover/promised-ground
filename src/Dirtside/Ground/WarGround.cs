using System.Numerics;
using System.Runtime.InteropServices;
using Dirtside.Assets;
using Dirtside.Live;
using Dirtside.Sim;

namespace Dirtside.Ground;

/// <summary>
/// What weeks of war leave on a field, in the picture only: rays of thrown earth round every shell hole, grass worn to mud where many feet go, old paths and churned
/// belts, hedges, stumps, broken wire, planks, sandbags. It paints soil (never height, which the rules stand on) and sets small things on the ground;
/// shells break and bury those. Nothing here for games that don't keep their own ground.
/// </summary>
public sealed class WarGround : ILivePart
{
    private const double Cell = 2; private const int N = 64, MostSquares = 3000;
    /// <summary>How much was walked over each 2 m of a square of 128 m, and how worn it looks. Only where somebody has been: the planet is large.</summary>
    private sealed class Trod { public readonly float[] Much = new float[N * N]; public readonly byte[] Stage = new byte[N * N]; }
    private readonly struct Thing(int model, double x, double z, Matrix4x4 turn, float size) { public readonly int Model = model; public readonly double X = x, Z = z; public readonly Matrix4x4 Turn = turn; public readonly float Size = size; }

    private readonly WreckView[] _wrecks = new WreckView[256]; private int _burntWreck = -1, _lastBurnt = -1;
    private readonly LiveContext _c; private readonly Earth? _earth; private readonly Model[] _models = []; private readonly List<Thing> _things = []; private readonly List<Matrix4x4>[] _at = [];
    private readonly Dictionary<(int, int), Trod> _trod = []; private Trod? _near; private (int, int) _nearAt = (int.MinValue, 0); private readonly Queue<(double X, double Z, float R, float Amount)> _wear = new(); private bool _moved = true; private int _since = 1000, _first = -1; private double _ox, _oz; private Dice _d;
    private static readonly string[] Names = ["dead_tree_a", "dead_tree_b", "dead_tree_d", "dead_tree_c", "debris_log", "debris_planks", "debris_crate", "debris_scrap", "sandbag_a", "sandbag_b", "wire_coil", "tank_trap", "debris_clods", "duckboard"];
    private const int Bush = 0, Stump = 3, Log = 4, Planks = 5, Crate = 6, Scrap = 7, Bag = 8, Wire = 10, Trap = 11, Clods = 12, Board = 13;

    /// <summary>v0.1.2 (lasers W2, B16 3.5): the spent cartridges thrown into the dirt at each reload, never charged again: a fixed ring of look.bolts.empties, each lying
    /// look.bolts.emptiesFade seconds, so they heap up in trenches and firing spots. Picture only. Where a bolt flies on into the ground it leaves a small black scorch
    /// (look.bolts.scorchSize) when it gets there; many near each other turn the living ground to ash (the burnt map that is there).</summary>
    private struct Empty { public double X, Z, At; public float Yaw, Lie, Y; }
    private Empty[] _empties = []; private int _emptyNext, _emptyCount; private Model? _emptyModel; private readonly List<Matrix4x4> _emptyAt = new(2048); private bool _emptiesMoved; private double _emptiesDrawn;
    private readonly (double X, double Z, float R, double Due)[] _scorch = new (double, double, float, double)[1024]; private int _scorchN;
    private const byte RoleLauncher = 5, RoleCrew = 6, RoleHand = 14, RoleDriver = 15, RoleFlamer = 17;

    public string Name => "ground";
    public int Order => 10;
    public string? Summary => _earth is null ? null : $"{_things.Count} things lie about, {_trod.Count} trodden squares";

    public WarGround(LiveContext c)
    {
        _c = c; _d = new Dice(c.Sim.Seed ^ 0x6A0D); _earth = (c.Sim as IEarthed)?.Earth; if (_earth is null || c.Sim is not Sim.Battle.BattleSim) { _earth = null; return; }
        var folder = System.IO.Path.Combine(AssetFolder.Find(), "models"); var spires = GroundDressing.TreeNames(folder) == GroundDressing.Spires; /* Build 5 (item 32): broken spire stumps for the dead trees once the spires are there */
        _models = [.. Names.Select((n, i) => GlbLoader.Load(System.IO.Path.Combine(folder, (spires && i <= Stump ? "spire_stump" : n) + ".glb")))]; _at = [.. Names.Select(_ => new List<Matrix4x4>())];
        _emptyModel = GlbLoader.Load(System.IO.Path.Combine(folder, "spent_cartridge.glb")); _empties = new Empty[Math.Clamp(Sim.Battle.BattleData.GameLook.Bolts?.Empties ?? 512, 0, 8192)]; // v0.1.2 (lasers W2) if (c.Sim is IWar { AtWar: true }) return; Old(); Strew(); // in a war nobody was here before
    }

    private float Bell() => _d.Unit() + _d.Unit() + _d.Unit() - 1.5f;

    private bool Free(double x, double z, double room)
    {
        if (_earth!.Look(x, z, out _, out var trench) && trench < 2.2 + room) return false; foreach (ref readonly var p in _c.Sim.Places) { var r = _c.Sim.Kinds[p.Kind].Radius + room + 0.5; double dx = p.X - x, dz = p.Z - z; if (dx * dx + dz * dz < r * r) return false; }
        return true;
    }

    /// <summary>The front as it was found:  belts of churned ground before the trench, footpaths, dragged and driven ways.</summary>
    private void Old()
    {
        var e = _earth!;
        // Belts: shelled and walked over again and again; blotches that join, thick near the trench, thin further out.
        for (var i = 0; i < 46; i++)
        {
            double z = _d.Range(-190, 190), x = -10 - 125 * Math.Pow(_d.Unit(), 1.5); var big = _d.Range(5, 12);
            for (var k = 0; k < 7; k++) e.Wear(x + _d.Range(-1.6f, 1.6f) * big, z + _d.Range(-2.4f, 2.4f) * big, big * _d.Range(0.35f, 0.9f), _d.Range(0.45f, 0.9f));
        }
        // Paths out to listening posts and back, and along behind the line.
        for (var i = 0; i < 16; i++) Path(new Vector2(-2, _d.Range(-150, 150)), MathF.PI + _d.Range(-0.8f, 0.8f), _d.Range(30, 110), _d.Range(0.35f, 0.65f), 0.75f);
        for (var i = 0; i < 4; i++) Path(new Vector2(_d.Range(9, 50), -140), MathF.PI / 2 + _d.Range(-0.1f, 0.1f), 260, 0.6f, 0.8f);
        // Two old cart ways right across no man's land, broken where the shells fell.
        for (var i = 0; i < 2; i++) { var z = _d.Range(-120, 120); var way = MathF.PI + _d.Range(-0.5f, 0.5f); Path(new Vector2(-6, z), way, 150, 0.45f, 0.95f); Path(new Vector2(-6, z + 1.7f), way, 150, 0.45f, 0.95f); }
        // Dust-bathing hollows and burnt spots.
        for (var i = 0; i < 40; i++) e.Scorch(_d.Range(-150, 40), _d.Range(-180, 180), _d.Range(0.8f, 3.2f));
    }

    private void Path(Vector2 p, float way, float length, float half, float amount)
    {
        var e = _earth!; var seed = _d.Range(0, 100);
        for (var gone = 0f; gone < length; gone += half * 1.1f)
        {
            var turn = MathF.Sin(seed + gone * 0.06f) * 0.35f + MathF.Sin(seed * 3 + gone * 0.17f) * 0.2f; p += new Vector2(MathF.Cos(way + turn), MathF.Sin(way + turn)) * half * 1.1f;
            var here = amount * (0.55f + 0.45f * MathF.Sin(seed * 2 + gone * 0.11f)); if (here < 0.25f) continue; // gaps, and wide and narrow places
            e.Wear(p.X + _d.Range(-0.2f, 0.2f) * half, p.Y + _d.Range(-0.2f, 0.2f) * half, half * _d.Range(0.8f, 1.5f), here);
        }
    }

    private void Put(int model, double x, double z, float room, float size, float lie = 0)
    {
        if (!Free(x, z, room)) return; var turn = Matrix4x4.CreateScale(size * _d.Range(0.92f, 1.08f)) * Matrix4x4.CreateRotationX(lie * _d.Range(-1, 1)) * Matrix4x4.CreateRotationZ(lie * _d.Range(-1, 1)) * Matrix4x4.CreateRotationY(_d.Range(0, MathF.Tau)); _things.Add(new Thing(model, x, z, turn, room));
    }

    private void Strew()
    {
        // What is left of hedges round the old fields: broken rows of bare bushes with stumps in them.
        for (var i = 0; i < 9; i++)
        {
            double x = _d.Range(-150, -18), z = _d.Range(-170, 170); var way = (i & 1) == 0 ? _d.Range(1.2f, 1.9f) : _d.Range(-0.3f, 0.3f); var long_ = _d.Range(22, 60);
            for (var s = 0f; s < long_; s += _d.Range(1.2f, 3.2f)) { if (_d.Chance(0.3f)) { s += _d.Range(3, 9); continue; } double px = x + Math.Cos(way) * s + _d.Range(-0.6f, 0.6f), pz = z + Math.Sin(way) * s + _d.Range(-0.6f, 0.6f); if (_d.Chance(0.16f)) Put(Stump, px, pz, 0.5f, _d.Range(0.45f, 1.0f), 0.12f); else Put(Bush + _d.Below(3), px, pz, 0.6f, _d.Range(0.14f, 0.34f), 0.1f); /* bare shrubs */ _earth!.Wear(px, pz, 1.4f, 0.5f); }
        }
        // A shot-up copse, stumps and fallen trunks.
        for (var i = 0; i < 5; i++) { double x = _d.Range(-130, -20), z = _d.Range(-160, 160); for (var k = 0; k < 12; k++) { double px = x + Bell() * 9, pz = z + Bell() * 9; Put(_d.Chance(0.55f) ? Stump : Log, px, pz, 0.7f, _d.Range(0.35f, 1.0f), 0.2f); } }
        // Wire, in broken runs some way before the trench, and the litter of the line.
        for (var row = 0; row < 2; row++) for (var z = -150f; z < 150; z += 2.9f) if (MathF.Sin(z * 0.09f + row * 2) + MathF.Sin(z * 0.23f) > -0.2f) Put(Wire, -17 - 9 * row + 2.2 * Math.Sin(z * 0.13 + row) + _d.Range(-0.5f, 0.5f), z, 0.4f, _d.Range(0.75f, 1.05f), 0.10f);
        for (var i = 0; i < 12; i++) { double x = _d.Range(-60, -14), z = _d.Range(-140, 140); for (var k = 0; k < 4; k++) Put(Trap, x + Bell() * 4, z + Bell() * 4, 0.8f, _d.Range(0.7f, 0.95f), 0.3f); }
        for (var i = 0; i < 26; i++)
        {
            // An abandoned post: a few bags still in a ring, the rest burst; boards, a box, rust.
            double x = -6 - 60 * _d.Unit() * _d.Unit(), z = _d.Range(-150, 150); var from = _d.Range(0, 6); for (var k = 0; k < 9; k++) { var a = from + k * 0.42; Put(Bag + (k & 1), x + Math.Cos(a) * 1.5 + Bell() * 0.25, z + Math.Sin(a) * 1.5 + Bell() * 0.25, 0.1f, 1.05f, 0.2f); }
            Put(Planks, x + Bell() * 2, z + Bell() * 2, 0.2f, _d.Range(0.9f, 1.4f), 0.15f); if (_d.Chance(0.6f)) Put(Crate, x + Bell() * 2, z + Bell() * 2, 0.2f, 1, 0.2f); Put(Scrap, x + Bell() * 3, z + Bell() * 3, 0.1f, _d.Range(0.8f, 1.5f), 0.2f); _earth!.Wear(x, z, 3.4f, 0.8f);
        }
        for (var i = 0; i < 170; i++) { double x = 45 - 190 * Math.Pow(_d.Unit(), 0.8), z = _d.Range(-170, 170); Put(_d.Chance(0.4f) ? Planks : _d.Chance(0.4f) ? Scrap : Clods, x, z, 0.3f, _d.Range(0.7f, 1.5f), 0.12f); }
    }

    public void OnTick(LiveContext c)
    {
        if (_earth is null) return; if (_first < 0) _first = (int)c.Sim.Tick; _since++;
        foreach (ref readonly var h in c.Sim.Happenings)
        {
            if (h.Kind == HappeningKind.Ground && (GroundShape)h.What == GroundShape.Crater) Fan(h.X, h.Z, h.Size, c.Sim.Tick <= 1);
            else if (h.Kind == HappeningKind.Death) Tread(h.X, h.Z, 1.5f);
            // Build 5 (item 32): char stays under a lasting fire, and under what fell (a building's ruin fades, a wreck is cleared, the burnt ground stays). Nothing grows back.
            else if (h.Kind == HappeningKind.Fire) _earth.Scorch(h.X, h.Z, (h.Size > 0 ? h.Size : 2.6f) * 0.6f);
            else if (h.Kind == HappeningKind.Wrecked && !BugWork(c, h.What)) _earth.Scorch(h.X, h.Z, MathF.Max(1.5f, h.Size) * 0.8f); // v0.1.1 (A1 W7, track bugrules): a fallen bug work is charred by the rules only when flame killed it
            else if (h.Kind == HappeningKind.Bolt && h.Other < 0 && (h.What & Sim.Battle.BattleSim.BoltLanded) == 0) Scorches(c, h); // v0.1.2 (lasers W2): a bolt into the ground
        }
        Empties(c); // v0.1.2 (lasers W2)
        for (var i = 0; i < _scorchN;) { if (_scorch[i].Due > c.TickTime) { i++; continue; } _earth.Scorch(_scorch[i].X, _scorch[i].Z, _scorch[i].R); _scorch[i] = _scorch[--_scorchN]; }
        // Feet: every body leaves a little wherever it goes; where many go the grass gives way in stages.
        var b = c.Sim.Bodies;
        for (var i = (int)(c.Sim.Tick % 12); i < b.Length; i += 12)
        {
            if (b[i].Lift > 0.2f || b[i].Carrier >= 0 || b[i].Act == Act.Dead || b[i].Velocity.LengthSquared() < 0.2f) continue; var r = c.Sim.Kinds[b[i].Kind].Radius; Tread(b[i].X, b[i].Z, 0.30f * (0.4f + r * r * 1.3f));
        }
        for (var n = 0; n < 10 && _wear.TryDequeue(out var w); n++) _earth.Wear(w.X, w.Z, w.R, w.Amount);
        // Build 5 (item 32): a vehicle's wreck burns the ground under it once; clearing it later leaves the char.
        if (c.Sim.Tick % 20 == 0 && c.Sim is IWar { AtWar: true } war) { var n = war.CopyWrecks(_wrecks); for (var i = 0; i < n; i++) if (_wrecks[i].Number > _burntWreck) { _earth.Scorch(_wrecks[i].X, _wrecks[i].Z, 3.2f); _lastBurnt = Math.Max(_lastBurnt, _wrecks[i].Number); } _burntWreck = _lastBurnt; }
    }

    /// <summary>v0.1.2 (lasers W2): a bolt that flies on to the ground (not into a wall: its end is near the ground there) scorches it when it gets there.</summary>
    private void Scorches(LiveContext c, in Happening h)
    {
        if (_scorchN >= _scorch.Length || h.From.LengthSquared() < 1e-4f) return; var look = Sim.Battle.BattleData.GameLook.Bolts; var r = look?.ScorchSize ?? 0.25f; if (r <= 0) return;
        var way = Vector3.Normalize(h.From); var end = MathF.Max(0.5f, h.Size); if (end < h.From.Length() - 0.75f) return; double x = h.X + way.X * end, z = h.Z + way.Z * end;
        var speed = c.Sim is Sim.Battle.IChanging { Data: var d } ? (Effects.FxBolts.WeaponOf(h.What) switch { Effects.FxBolts.Gun => d.Gun.Bolt, Effects.FxBolts.Marksman => d.Marksman.Bolt, Effects.FxBolts.Shortgun => d.Shortgun.Bolt, _ => d.Rifle.Bolt })?.Speed ?? 220 : 220;
        _scorch[_scorchN++] = (x, z, r, c.TickTime + h.At / ISimView.TicksPerSecond + end / MathF.Max(1, speed));
    }

    /// <summary>v0.1.2 (lasers W2): each laser man who starts to reload throws his spent cartridge down beside him; the old ones go after look.bolts.emptiesFade seconds.</summary>
    private void Empties(LiveContext c)
    {
        if (_empties.Length == 0 || _emptyModel is null) return; var now = c.TickTime;
        foreach (ref readonly var b in c.Sim.Bodies)
        {
            if (b.Side != Side.Humans || b.Act != Act.Reload || b.ActTime > 1f / ISimView.TicksPerSecond || b.Within >= 0 || b.Carrier >= 0 || b.Role is RoleLauncher or RoleCrew or RoleHand or RoleDriver or RoleFlamer) continue;
            float s = MathF.Sin(b.Yaw), co = MathF.Cos(b.Yaw); var side = 0.35f + 0.3f * _d.Unit(); var ahead = _d.Range(-0.2f, 0.4f);
            _empties[_emptyNext] = new Empty { X = b.X + co * side + s * ahead, Z = b.Z - s * side + co * ahead, At = now, Yaw = _d.Range(0, MathF.Tau), Lie = _d.Range(-0.4f, 0.4f), Y = b.Lift };
            _emptyNext = (_emptyNext + 1) % _empties.Length; _emptyCount = Math.Min(_empties.Length, _emptyCount + 1); _emptiesMoved = true;
        }
        if (_emptyCount > 0 && now - _emptiesDrawn > 5) _emptiesMoved = true; // the old ones go
    }

    /// <summary>v0.1.1 (track bugrules): the side of each building kind, read once.</summary>
    private Side[]? _kindSide;
    private bool BugWork(LiveContext c, int kind)
    {
        if (c.Sim is not IWar { AtWar: true } war) return false; if (_kindSide is null) { var k = war.BuildingKinds; _kindSide = new Side[k.Count]; for (var i = 0; i < k.Count; i++) _kindSide[i] = k[i].Side; }
        return (uint)kind < (uint)_kindSide.Length && _kindSide[kind] == Side.Bugs;
    }

    private void Tread(double x, double z, float much)
    {
        int i = (int)Math.Floor(x / Cell), j = (int)Math.Floor(z / Cell); var at = (i >> 6, j >> 6); if (at != _nearAt) { if (!_trod.TryGetValue(at, out var q)) { if (_trod.Count >= MostSquares) return; _trod[at] = q = new Trod(); } _near = q; _nearAt = at; } var k = (j & 63) * N + (i & 63); var t = _near!.Much[k] += much; var stage = _near.Stage[k]; if (stage >= 4 || t < (stage switch { 0 => 1.1f, 1 => 3f, 2 => 7f, _ => 15f })) return;
        _near.Stage[k] = (byte)(stage + 1); if (_wear.Count < 4000) _wear.Enqueue(((i + 0.5) * Cell + _d.Range(-0.8f, 0.8f), (j + 0.5) * Cell + _d.Range(-0.8f, 0.8f), _d.Range(1.3f, 2.5f), 0.34f + 0.19f * stage));
    }

    /// <summary>Earth thrown out in rays of unequal length, further to one side, and what lay there broken or buried.</summary>
    private void Fan(double x, double z, float r, bool old)
    {
        var e = _earth!; var lean = _d.Range(0, MathF.Tau); var rays = old ? 5 + _d.Below(4) : 8 + _d.Below(6);
        for (var i = 0; i < rays; i++)
        {
            var a = lean + (i + _d.Range(-0.35f, 0.35f)) * MathF.Tau / rays; var side = 0.5f + 0.5f * MathF.Cos(a - lean); var far = r * _d.Range(1.9f, 2.6f + 2.0f * side); var wide = r * _d.Range(0.14f, 0.30f);
            for (var s = r * 1.15f; s < far; s += wide * 1.5f) { var q = (s - r) / (far - r + 0.01f); if (_d.Chance(0.15f + 0.3f * q)) continue; e.Wear(x + Math.Cos(a) * s + Bell() * wide * 0.5, z + Math.Sin(a) * s + Bell() * wide * 0.5, MathF.Max(0.28f, wide * (1.25f - 0.6f * q)), (old ? 0.6f : 0.95f) * (1 - 0.35f * q)); }
        }
        if (!old) e.Scorch(x + Math.Cos(lean) * r * 0.5, z + Math.Sin(lean) * r * 0.5, r * _d.Range(0.9f, 1.5f));
        var reach = r * 1.25f; for (var i = _things.Count - 1; i >= 0; i--) { var t = _things[i]; double dx = t.X - x, dz = t.Z - z; if (dx * dx + dz * dz < (reach + t.Size) * (reach + t.Size)) { _things[i] = _things[^1]; _things.RemoveAt(_things.Count - 1); _moved = true; } }
    }

    public void Frame(LiveContext c)
    {
        DrawEmpties(c);
        if (_earth is null || !_moved && _ox == c.OriginX && _oz == c.OriginZ || _since < 30 && _ox == c.OriginX && _oz == c.OriginZ) return; _moved = false; _since = 0; (_ox, _oz) = (c.OriginX, c.OriginZ); foreach (var l in _at) l.Clear();
        foreach (var t in _things)
        {
            float y = _earth.Roofed(t.X, t.Z), ex = _earth.Roofed(t.X + 0.6, t.Z) - y, ez = _earth.Roofed(t.X, t.Z + 0.6) - y; var up = Vector3.Normalize(new Vector3(-ex, 0.6f, -ez)); var right = Vector3.Normalize(Vector3.Cross(up, Vector3.UnitZ)); var ahead = Vector3.Cross(right, up);
            var lie = t.Model is Stump or < Stump ? Matrix4x4.Identity : new Matrix4x4(right.X, right.Y, right.Z, 0, up.X, up.Y, up.Z, 0, ahead.X, ahead.Y, ahead.Z, 0, 0, 0, 0, 1);
            _at[t.Model].Add(t.Turn * lie * Matrix4x4.CreateTranslation((float)(t.X - c.OriginX), y - 0.03f, (float)(t.Z - c.OriginZ)));
        }
        // The fire step: boards along the enemy's side of the front trench, a man's hip above its floor, with their front boarded up.
        foreach (var p in _earth.Trenches)
        {
            if (Math.Abs(p.X0) > 7 || Math.Abs(p.X1) > 7) continue; double dx = p.X1 - p.X0, dz = p.Z1 - p.Z0, l = Math.Sqrt(dx * dx + dz * dz); if (l < 0.5) continue; dx /= l; dz /= l; double ox = dz, oz = -dx; if (ox > 0) { ox = -ox; oz = -oz; } var yaw = (float)Math.Atan2(-dz, dx);
            for (var s = 0.45; s < l; s += 0.96)
            {
                double x = p.X0 + dx * s + ox * 0.40, z = p.Z0 + dz * s + oz * 0.40; _earth.Look(x, z, out var rise, out _); if (rise < -0.4f) continue; var y = _earth.Base(x, z) - _earth.TrenchDepth + 0.74f; float px = (float)(x - c.OriginX), pz = (float)(z - c.OriginZ);
                _at[Board].Add(Matrix4x4.CreateScale(0.98f, 1.3f, 0.70f) * Matrix4x4.CreateRotationY(yaw) * Matrix4x4.CreateTranslation(px, y, pz));
                _at[Board].Add(Matrix4x4.CreateScale(0.98f, 1f, 1.22f) * Matrix4x4.CreateRotationX(MathF.PI / 2) * Matrix4x4.CreateRotationY(yaw) * Matrix4x4.CreateTranslation(px - (float)ox * 0.20f, y - 0.36f, pz - (float)oz * 0.20f));
            }
        }
        for (var i = 0; i < _models.Length; i++) c.Meshes.Draw(_models[i], CollectionsMarshal.AsSpan(_at[i]), fadeNearCamera: i < Stump);
    }

    /// <summary>v0.1.2 (lasers W2): the spent cartridges as they lie (at most twice a second, when one was thrown, the old ones went or the picture moved).</summary>
    private void DrawEmpties(LiveContext c)
    {
        if (_emptyModel is null || !_emptiesMoved && _ox == c.OriginX && _oz == c.OriginZ || c.TickTime - _emptiesDrawn < 0.5 && _ox == c.OriginX && _oz == c.OriginZ) return;
        _emptiesMoved = false; _emptiesDrawn = c.TickTime; _emptyAt.Clear(); var fade = Sim.Battle.BattleData.GameLook.Bolts?.EmptiesFade ?? 60;
        for (var i = 0; i < _emptyCount; i++)
        {
            ref var e = ref _empties[i]; if (c.TickTime - e.At > fade) continue; var y = c.Sim.Ground(e.X, e.Z) + MathF.Max(0, e.Y) + 0.018f; // the cartridge lies on its broad side (spent_cartridge.glb stands upright)
            _emptyAt.Add(Matrix4x4.CreateRotationX(MathF.PI / 2 + e.Lie * 0.15f) * Matrix4x4.CreateRotationY(e.Yaw) * Matrix4x4.CreateTranslation((float)(e.X - c.OriginX), y, (float)(e.Z - c.OriginZ)));
        }
        c.Meshes.Draw(_emptyModel, CollectionsMarshal.AsSpan(_emptyAt), castsShadow: false); // v0.1.3 (perf, playtest 12): a cartridge is smaller than a shadow texel; its list changing twice a second in a fight no longer redraws every kept shadow
    }

    public void Dispose() { }
}
