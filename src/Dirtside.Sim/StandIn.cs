using System.Numerics;

namespace Dirtside.Sim;

/// <summary>
/// Not the game: a cheap endless assault that gives the picture something to draw before the real battle exists.
/// Bugs pour from the west (-X) at a line of soldiers along X = 0, are shot, blown up, lose parts and die; new ones keep coming,
/// so the load stays level. Dead bodies stay, up to a limit, oldest removed. Same seed and numbers, same battle.
/// </summary>
public sealed class StandIn : ISim
{
    public const int Hurrier = 0, Shoveller = 1, Bier = 2, Rifleman = 3, Gunner = 4;
    /// <summary>Breakable parts of every stand-in bug, as the models name them: four legs, two working limbs, five back plates, head.</summary>
    public static readonly string[] BugParts = ["leg_l1", "leg_r1", "leg_l2", "leg_r2", "arm_l", "arm_r", "plate_1", "plate_2", "plate_3", "plate_4", "plate_5", "head"];
    public static readonly string[] Shells = ["plain", "iron", "copper", "coal", "stone", "crude", "heavy"];

    private readonly BodyView[] _b; private readonly float[] _hp, _speed, _reload; private readonly List<Happening> _h = new(1024);
    private readonly Func<double, double, float> _ground; private readonly int _bugs, _men, _dead; private int _deadNext, _id; private Dice _d; private int _count;
    private readonly (double X, double Z)[] _post;
    private readonly int[] _cell; private readonly int[] _next; private const int Grid = 128; private const float CellSize = 3f;

    public StandIn(ulong seed, int bugs, int men, Func<double, double, float> ground, int dead = 2000)
    {
        _d = new Dice(seed); Seed = seed; _ground = ground; _bugs = bugs; _men = men; _dead = dead;
        _b = new BodyView[bugs + men + dead]; _hp = new float[bugs + men]; _speed = new float[bugs + men]; _reload = new float[bugs + men]; _post = new (double, double)[men];
        _cell = new int[Grid * Grid]; _next = new int[bugs];
        for (var i = 0; i < bugs; i++) Arrive(i, true);
        for (var m = 0; m < men; m++)
        {
            var i = bugs + m; _post[m] = (_d.Range(-1.5f, 4f), (m + _d.Unit() * 0.7f) * 160.0 / men - 80.0);
            _b[i] = new BodyView { Id = _id++, Kind = (ushort)(m % 8 == 0 ? Gunner : Rifleman), Side = Side.Humans, Act = Act.Aim, X = _post[m].X, Z = _post[m].Z, Yaw = -MathF.PI / 2, AimYaw = -MathF.PI / 2, Health = 1, Carrier = -1 };
            _reload[i] = _d.Range(0, 2);
        }
        _count = bugs + men;
    }

    public long Tick { get; private set; }
    public ulong Seed { get; }
    public double HalfSize => 300;
    public IReadOnlyList<string> Items { get; } = ["nothing"];
    public IReadOnlyList<KindInfo> Kinds { get; } =
    [
        new("bug_hurrier", Side.Bugs, false, 0.6f, 1.3f, Shells, BugParts), new("bug_shoveller", Side.Bugs, false, 1.6f, 2.4f, Shells, BugParts),
        new("bug_bier", Side.Bugs, false, 4.5f, 6f, Shells, BugParts),
        new("soldier_rifle", Side.Humans, false, 0.4f, 1.8f, ["standard"], []), new("soldier_gunner", Side.Humans, false, 0.4f, 1.8f, ["standard"], []),
    ];
    public ReadOnlySpan<BodyView> Bodies => _b.AsSpan(0, _count);
    public ReadOnlySpan<PlaceView> Places => [];
    public ReadOnlySpan<Happening> Happenings => System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_h);
    public float Ground(double x, double z) => _ground(x, z);

    private void Arrive(int i, bool first)
    {
        var r = _d.Unit(); var kind = r < 0.90f ? Hurrier : r < 0.99f ? Shoveller : Bier; var look = _d.Unit();
        _hp[i] = kind == Hurrier ? 1 : kind == Shoveller ? 12 : 80; _speed[i] = kind == Hurrier ? _d.Range(4f, 6f) : kind == Shoveller ? _d.Range(2f, 2.6f) : 1.4f;
        _b[i] = new BodyView
        {
            Id = _id++, Kind = (ushort)kind, Side = Side.Bugs, Act = kind == Hurrier ? Act.Run : Act.Walk, X = first ? -_d.Range(15, 170) : -_d.Range(150, 190), Z = _d.Range(-85, 85),
            Yaw = MathF.PI / 2, AimYaw = MathF.PI / 2, Health = 1, Look = (byte)(look < 0.7f ? 0 : look < 0.9f ? 1 : 3), Carrier = -1, ActTime = _d.Range(0, 2),
        };
    }

    public void Step()
    {
        const float dt = 1f / ISimView.TicksPerSecond; Tick++; _h.Clear(); Array.Fill(_cell, -1);
        for (var i = 0; i < _bugs; i++) { var c = CellOf(_b[i].X, _b[i].Z); _next[i] = _cell[c]; _cell[c] = i; }
        for (var i = 0; i < _bugs; i++)
        {
            ref var b = ref _b[i]; var info = Kinds[b.Kind]; float px = 0, pz = 0; var c = CellOf(b.X, b.Z);
            for (var oz = -1; oz <= 1; oz++) for (var ox = -1; ox <= 1; ox++)
            {
                var n = c + oz * Grid + ox; if ((uint)n >= _cell.Length) continue;
                for (int j = _cell[n], guard = 0; j >= 0 && guard < 24; j = _next[j], guard++)
                {
                    if (j == i) continue; var dx = (float)(b.X - _b[j].X); var dz = (float)(b.Z - _b[j].Z); var reach = info.Radius + Kinds[_b[j].Kind].Radius; var d2 = dx * dx + dz * dz;
                    if (d2 < reach * reach && d2 > 1e-5f) { var d = MathF.Sqrt(d2); var push = (reach - d) / d * 4f; px += dx * push; pz += dz * push; }
                }
            }
            var wave = MathF.Sin((float)b.X * 0.06f + b.Id) * 0.8f; var want = new Vector2(_speed[i] + px, wave + pz); var len = want.Length(); if (len > _speed[i] * 1.4f) want *= _speed[i] * 1.4f / len;
            if (b.X > -1.5 && b.Act != Act.Strike) { b.Act = Act.Strike; b.ActTime = 0; }
            if (b.Act == Act.Strike) { want *= 0.05f; if (b.ActTime > 4f) { Kill(i, new Vector3(-6, 2, 0), 0.3f); continue; } }
            b.Velocity += (want - b.Velocity) * 0.25f; b.X += b.Velocity.X * dt; b.Z += b.Velocity.Y * dt; b.ActTime += dt;
            if (b.Velocity.LengthSquared() > 0.04f) b.Yaw = Turn(b.Yaw, MathF.Atan2(b.Velocity.X, b.Velocity.Y), 5f * dt);
        }
        for (var m = 0; m < _men; m++)
        {
            var i = _bugs + m; ref var b = ref _b[i]; b.ActTime += dt; _reload[i] -= dt; if (_reload[i] > 0) { if (b.Act == Act.Fire && b.ActTime > 0.3f) { b.Act = Act.Aim; b.ActTime = 0; } continue; }
            var t = _d.Below(_bugs); for (var k = 0; k < 6; k++) { var u = _d.Below(_bugs); if (Score(u, b) < Score(t, b)) t = u; }
            _reload[i] = b.Kind == Gunner ? 0.1f : _d.Range(0.8f, 1.8f); ref var v = ref _b[t];
            b.Yaw = b.AimYaw = MathF.Atan2((float)(v.X - b.X), (float)(v.Z - b.Z)); b.Act = Act.Fire; b.ActTime = 0; var dir = Vector3.Normalize(new Vector3((float)(v.X - b.X), -0.5f, (float)(v.Z - b.Z)));
            var what = (ushort)(b.Kind == Gunner ? 1 : 0); var at = _d.Unit(); var far = MathF.Sqrt((float)((v.X - b.X) * (v.X - b.X) + (v.Z - b.Z) * (v.Z - b.Z))) / MathF.Max(0.1f, MathF.Sqrt(dir.X * dir.X + dir.Z * dir.Z)); var struck = _d.Chance(0.5f);
            _h.Add(new Happening(HappeningKind.Shot, at, b.Id, v.Id, what, b.X, b.Z, 1.5f, dir, b.Kind == Gunner ? 12.7f : 7.6f));
            _h.Add(new Happening(HappeningKind.Bolt, at, b.Id, struck ? v.Id : -1, what, b.X, b.Z, 1.5f, dir * (far + 1.5f), struck ? far : far + 1.5f)); // v0.1.2 (lasers W2): the bolt the picture flies
            if (struck) { _h.Add(new Happening(HappeningKind.Bolt, at, v.Id, b.Id, (ushort)(what | Battle.BattleSim.BoltLanded), v.X, v.Z, Kinds[v.Kind].Height * 0.5f, dir, 7)); Hurt(t, 0.6f, dir * 8f, 0.1f); }
        }
        if (Tick % 12 == 0)
        {
            double x = -_d.Range(20, 110), z = _d.Range(-60, 60); var kg = _d.Chance(0.25f) ? 40f : 8f; var r = MathF.Pow(kg, 1 / 3f) * 2.6f;
            _h.Add(new Happening(HappeningKind.Blast, 0, -1, -1, 0, x, z, 0, Vector3.UnitY, kg)); _h.Add(new Happening(HappeningKind.Ground, 0, -1, -1, (ushort)GroundShape.Crater, x, z, 0, default, r * 0.35f));
            for (var i = 0; i < _bugs; i++)
            {
                var dx = (float)(_b[i].X - x); var dz = (float)(_b[i].Z - z); var d = MathF.Sqrt(dx * dx + dz * dz);
                if (d < r * 1.6f) Hurt(i, 14f * (1 - d / (r * 1.6f)), new Vector3(dx, 3 + r, dz) * (6f / (d + 1)), d < r * 0.8f ? 1f : 0.5f);
            }
        }
    }

    private float Score(int i, in BodyView from) => (float)Math.Abs(_b[i].Z - from.Z) * 1.5f - (float)_b[i].X;
    private static int CellOf(double x, double z) => Math.Clamp((int)((z + Grid * CellSize / 2) / CellSize), 0, Grid - 1) * Grid + Math.Clamp((int)((x + 200) / CellSize), 0, Grid - 1);
    private static float Turn(float a, float b, float most) { var d = MathF.IEEERemainder(b - a, MathF.Tau); return a + Math.Clamp(d, -most, most); }

    private void Hurt(int i, float damage, Vector3 push, float torn)
    {
        ref var b = ref _b[i]; var full = b.Kind == Hurrier ? 1f : b.Kind == Shoveller ? 12f : 80f; _hp[i] -= damage; b.Health = Math.Max(0, _hp[i] / full); var part = _d.Below(BugParts.Length);
        _h.Add(new Happening(HappeningKind.Hit, _d.Unit(), b.Id, -1, (ushort)part, b.X, b.Z, Kinds[b.Kind].Height * _d.Range(0.3f, 0.9f), push, Math.Min(1, damage / full)));
        if ((b.PartsLost & 1 << part) == 0 && _d.Chance(0.2f + damage / full))
        {
            b.PartsLost |= (ushort)(1 << part); _h.Add(new Happening(HappeningKind.PartOff, _d.Unit(), b.Id, -1, (ushort)part, b.X, b.Z, Kinds[b.Kind].Height * 0.5f, push, 1));
        }
        if (_hp[i] <= 0) Kill(i, push, torn);
    }

    private void Kill(int i, Vector3 push, float torn)
    {
        ref var b = ref _b[i]; b.Act = Act.Dead; b.ActTime = 0; b.Health = 0; b.Velocity = default; _h.Add(new Happening(HappeningKind.Death, 0, b.Id, -1, 0, b.X, b.Z, 0, push, torn));
        _b[_bugs + _men + _deadNext] = b; _deadNext = (_deadNext + 1) % _dead; _count = Math.Min(_b.Length, _count + 1); Arrive(i, false);
    }
}
