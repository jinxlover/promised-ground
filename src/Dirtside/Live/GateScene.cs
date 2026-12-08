using System.Numerics;
using System.Runtime.InteropServices;
using Dirtside.Sim;

namespace Dirtside.Live;

/// <summary>
/// The scene of the graphics gate (docs/PLAN.md section 4), the same every time: <c>--live gate --focus -62,0,150,0,42</c> sees at least 3,000 moving bugs and 200
/// soldiers firing; fifty bugs die a second, and ten big shells burst within half a second, again every eight. Not a battle: nobody decides anything.
/// </summary>
public sealed class GateScene : ISim
{
    private const int Deaths = 50; private const float Dt = 1f / ISimView.TicksPerSecond, Cell = 3f; private const int Grid = 64;
    private readonly BodyView[] _b; private readonly float[] _speed, _wait; private readonly int _bugs, _men, _dead; private readonly List<Happening> _h = new(1024); private readonly int[] _cell = new int[Grid * Grid], _next; private readonly Func<double, double, float> _ground; private readonly StandIn _kinds; private int _id, _count, _grave; private Dice _d; private float _owed;

    public GateScene(ulong seed, int bugs, int men, Func<double, double, float> ground)
    {
        _d = new Dice(seed + 900); Seed = seed; _ground = ground; _bugs = Math.Max(bugs, 10); _men = men; _dead = 2000; _kinds = new StandIn(1, 1, 1, ground); _b = new BodyView[_bugs + men + _dead]; _speed = new float[_bugs]; _wait = new float[men]; _next = new int[_bugs];
        for (var i = 0; i < _bugs; i++) Come(i, -_d.Range(6, 122));
        for (var m = 0; m < men; m++) { var z = (m + 0.5f) * 104f / men - 52; _b[_bugs + m] = new BodyView { Id = _id++, Kind = (ushort)(m % 8 == 0 ? StandIn.Gunner : StandIn.Rifleman), Side = Side.Humans, Act = Act.Aim, X = 1.5 + (m & 1) * 1.1, Z = z, Yaw = -MathF.PI / 2, AimYaw = -MathF.PI / 2, Health = 1, Carrier = -1 }; _wait[m] = _d.Range(0, 1.2f); }
        _count = _bugs + men;
    }

    public long Tick { get; private set; } public ulong Seed { get; } public double HalfSize => 300; public IReadOnlyList<string> Items => _kinds.Items; public IReadOnlyList<KindInfo> Kinds => _kinds.Kinds;
    public ReadOnlySpan<BodyView> Bodies => _b.AsSpan(0, _count); public ReadOnlySpan<PlaceView> Places => []; public ReadOnlySpan<Happening> Happenings => CollectionsMarshal.AsSpan(_h); public float Ground(double x, double z) => _ground(x, z);

    private void Come(int i, double x)
    {
        var r = _d.Unit(); var kind = r < 0.93f ? StandIn.Hurrier : r < 0.994f ? StandIn.Shoveller : StandIn.Bier; _speed[i] = kind == StandIn.Hurrier ? _d.Range(1.6f, 2.8f) : 1.5f;
        _b[i] = new BodyView { Id = _id++, Kind = (ushort)kind, Side = Side.Bugs, Act = Act.Walk, X = x, Z = _d.Range(-51, 51), Yaw = MathF.PI / 2, AimYaw = MathF.PI / 2, Health = 1, Look = (byte)_d.Below(5), Carrier = -1 };
    }
    private static int Of(double x, double z) => Math.Clamp((int)((z + 60) / Cell), 0, Grid - 1) * Grid + Math.Clamp((int)((x + 135) / Cell), 0, Grid - 1);

    private void Kill(int i, Vector3 push, float torn)
    {
        ref var b = ref _b[i]; if (torn < 0.5f) { var part = _d.Below(StandIn.BugParts.Length); b.PartsLost |= (ushort)(1 << part); _h.Add(new Happening(HappeningKind.PartOff, _d.Unit(), b.Id, -1, (ushort)part, b.X, b.Z, Kinds[b.Kind].Height * 0.5f, push, 1)); }
        b.Act = Act.Dead; b.ActTime = 0; b.Health = 0; b.Velocity = default; _h.Add(new Happening(HappeningKind.Death, _d.Unit(), b.Id, -1, 0, b.X, b.Z, 0, push, torn));
        _b[_bugs + _men + _grave] = b; _grave = (_grave + 1) % _dead; _count = Math.Min(_b.Length, _count + 1); Come(i, -_d.Range(112, 122));
    }

    public void Step()
    {
        Tick++; _h.Clear(); Array.Fill(_cell, -1); for (var i = 0; i < _bugs; i++) { var c = Of(_b[i].X, _b[i].Z); _next[i] = _cell[c]; _cell[c] = i; }
        for (var i = 0; i < _bugs; i++)
        {
            ref var b = ref _b[i]; var r = Kinds[b.Kind].Radius; float px = 0, pz = 0; var c = Of(b.X, b.Z);
            for (var o = 0; o < 9; o++) { var n = c + (o / 3 - 1) * Grid + o % 3 - 1; if ((uint)n >= _cell.Length) continue; for (int j = _cell[n], g = 0; j >= 0 && g < 12; j = _next[j], g++) { if (j == i) continue; float dx = (float)(b.X - _b[j].X), dz = (float)(b.Z - _b[j].Z), reach = r + Kinds[_b[j].Kind].Radius, d2 = dx * dx + dz * dz; if (d2 < reach * reach && d2 > 1e-5f) { var d = MathF.Sqrt(d2); px += dx * (reach - d) / d * 3; pz += dz * (reach - d) / d * 3; } } }
            var want = new Vector2((b.X > -5 ? 0 : _speed[i]) + px, MathF.Sin((float)b.X * 0.07f + b.Id) * 0.5f + pz); var most = _speed[i] * 1.3f; if (want.Length() > most) want *= most / want.Length();
            b.Velocity += (want - b.Velocity) * 0.2f; b.X += b.Velocity.X * Dt; b.Z = Math.Clamp(b.Z + b.Velocity.Y * Dt, -52, 52); b.ActTime += Dt; b.Act = b.X > -5 ? Act.Strike : Act.Walk; if (b.Act == Act.Strike && b.ActTime > 1.2f) b.ActTime = 0;
            if (b.Velocity.LengthSquared() > 0.1f) b.Yaw += Math.Clamp(MathF.IEEERemainder(MathF.Atan2(b.Velocity.X, b.Velocity.Y) - b.Yaw, MathF.Tau), -3 * Dt, 3 * Dt);
        }
        for (var m = 0; m < _men; m++)
        {
            ref var b = ref _b[_bugs + m]; b.ActTime += Dt; if ((_wait[m] -= Dt) > 0) { if (b.Act == Act.Fire && b.ActTime > 0.3f) { b.Act = Act.Aim; b.ActTime = 0; } continue; }
            _wait[m] = b.Kind == StandIn.Gunner ? 0.1f : _d.Range(0.7f, 1.3f); var t = _d.Below(_bugs); for (var k = 0; k < 5; k++) { var u = _d.Below(_bugs); if (Math.Abs(_b[u].Z - b.Z) - _b[u].X < Math.Abs(_b[t].Z - b.Z) - _b[t].X) t = u; }
            ref var v = ref _b[t]; b.Yaw = b.AimYaw = MathF.Atan2((float)(v.X - b.X), (float)(v.Z - b.Z)); b.Act = Act.Fire; b.ActTime = 0; var dir = Vector3.Normalize(new Vector3((float)(v.X - b.X), -0.6f, (float)(v.Z - b.Z)));
            var what = (ushort)(b.Kind == StandIn.Gunner ? 1 : 0); var at = _d.Unit(); var far = MathF.Sqrt((float)((v.X - b.X) * (v.X - b.X) + (v.Z - b.Z) * (v.Z - b.Z))) / MathF.Max(0.1f, MathF.Sqrt(dir.X * dir.X + dir.Z * dir.Z));
            _h.Add(new Happening(HappeningKind.Shot, at, b.Id, v.Id, what, b.X, b.Z, 1.5f, dir, b.Kind == StandIn.Gunner ? 12.7f : 7.6f)); _h.Add(new Happening(HappeningKind.Hit, _d.Unit(), v.Id, -1, 255, v.X, v.Z, Kinds[v.Kind].Height * 0.5f, dir * 8, 0.2f));
            _h.Add(new Happening(HappeningKind.Bolt, at, b.Id, v.Id, what, b.X, b.Z, 1.5f, dir * (far + 1.5f), far)); _h.Add(new Happening(HappeningKind.Bolt, at, v.Id, b.Id, (ushort)(what | Sim.Battle.BattleSim.BoltLanded), v.X, v.Z, Kinds[v.Kind].Height * 0.5f, dir, 7)); // v0.1.2 (lasers W2): the bolt, and its burn
        }
        for (_owed += Deaths * Dt; _owed >= 1; _owed--) { var t = _d.Below(_bugs); for (var k = 0; k < 3; k++) { var u = _d.Below(_bugs); if (_b[u].X > _b[t].X) t = u; } Kill(t, new Vector3(-_d.Range(4, 10), 2, _d.Range(-3, 3)), _d.Chance(0.35f) ? 1 : 0.3f); }
        var s = Tick % 160 - 20; if (s is < 0 or >= 10) return;
        double x = -14 - (s % 5) * 21 - _d.Range(0, 8), z = (s / 5 - 0.5) * 48 + _d.Range(-12, 12); var kg = s % 3 == 0 ? 20f : 8f; _h.Add(new Happening(HappeningKind.Blast, 0, -1, -1, 0, x, z, 0, new Vector3(0.3f, -0.9f, 0.1f), kg)); _h.Add(new Happening(HappeningKind.Ground, 0, -1, -1, (ushort)GroundShape.Crater, x, z, 0, default, MathF.Cbrt(kg) * 0.9f));
        var reach2 = MathF.Cbrt(kg) * 1.6f; for (int i = 0, left = 7; i < _bugs && left > 0; i++) { float dx = (float)(_b[i].X - x), dz = (float)(_b[i].Z - z), d = MathF.Sqrt(dx * dx + dz * dz); if (d < reach2 && Kinds[_b[i].Kind].Radius < 2) { left--; Kill(i, new Vector3(dx, 5, dz) * (6f / (d + 1)), 1); } }
    }
}
