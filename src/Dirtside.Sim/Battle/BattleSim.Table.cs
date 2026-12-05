using System.Numerics;

namespace Dirtside.Sim.Battle;

// Who is near whom, and what a round meets.
public sealed partial class BattleSim
{
    /// <summary>Squares along one side of the table: 256 were enough for 768 m, a larger field has more.</summary>
    private readonly int HashSide; private const float HashCell = 3; private readonly int[] _hashStart, _hashCell, _big; private readonly Near[] _hashAt; private int _bigN;

    private int HashAxis(float v, float half) => Math.Clamp((int)((v + half) / HashCell), 0, HashSide - 1);

    /// <summary>Copies everybody for the others to read, and sorts the living by 3 m square.</summary>
    private void BuildTable()
    {
        var half = _g.Half; Array.Clear(_hashStart); _bigN = 0;
        for (var i = 0; i < _b.Length; i++)
        {
            ref var b = ref _b[i]; ref var s = ref _s[i]; s.X = b.X; s.Z = b.Z; s.VX = b.VX; s.VZ = b.VZ; s.Yaw = b.Yaw; s.Hp = b.Hp; s.Group = b.Group; s.Node = b.Node; s.Kind = b.Kind; s.Side = b.Side; s.Alive = b.Act != Act.Dead && !b.Gone; s.Down = b.Down;
            s.InTrench = b.InTrench; s.Gone = b.Gone; s.Riding = b.Riding; s.Act = b.Act; s.State = b.State; _hashCell[i] = -1; if (!s.Alive) continue;
            s.Foot = _g.Walk(b.X, b.Z) - (b.InTrench ? b.Up ? 1.35f : _field.TrenchDepth : 0); s.Head = s.Foot + Tall(b); if (b.Riding) continue;
            var c = HashAxis(b.Z, half) * HashSide + HashAxis(b.X, half); _hashCell[i] = c; _hashStart[c + 2]++; if (_d.Kinds[b.Kind].Radius > 2) _big[_bigN++] = i;
        }
        for (var c = 2; c < _hashStart.Length; c++) _hashStart[c] += _hashStart[c - 1];
        for (var i = 0; i < _b.Length; i++)
        {
            var c = _hashCell[i]; if (c < 0) continue; ref var b = ref _b[i]; var k = _d.Kinds[b.Kind]; ref var e = ref _hashAt[_hashStart[c + 1]++];
            e.X = b.X; e.Z = b.Z; e.VX = b.VX; e.VZ = b.VZ; e.R = k.Radius; e.Mass = k.Mass; e.I = i; e.Side = b.Side; e.InTrench = b.InTrench; e.Down = b.Down;
        }
    }

    private float Tall(in Body b)
    {
        if (b.Side == Side.Bugs) return _d.Kinds[b.Kind].Height * (b.Act == Act.TakeCover ? 0.6f : 1);
        if (b.Down || b.Act == Act.Crawl) return 0.4f; if (b.InTrench) return b.Up ? 1.8f : 1.35f;
        return b.Act is Act.Run or Act.Walk or Act.Carry or Act.Strike or Act.Throw ? 1.75f : b.Act == Act.TakeCover ? 0.75f : 1.2f;
    }

    /// <summary>The closest living body of a side within reach (circle to circle), or -1.</summary>
    private int Closest(float x, float z, float reach, Side side, bool standingOnly, int not = -1)
    {
        var half = _g.Half; var best = -1; var bd = reach; int x0 = HashAxis(x - reach - 4, half), x1 = HashAxis(x + reach + 4, half), z0 = HashAxis(z - reach - 4, half), z1 = HashAxis(z + reach + 4, half);
        for (var cz = z0; cz <= z1; cz++)
        {
            int from = _hashStart[cz * HashSide + x0], to = _hashStart[cz * HashSide + x1 + 1];
            for (var e = from; e < to; e++)
            {
                ref var n = ref _hashAt[e]; if (n.Side != side || n.I == not || standingOnly && n.Down) continue; float dx = n.X - x, dz = n.Z - z, d = MathF.Sqrt(dx * dx + dz * dz) - n.R; if (d < bd) { bd = d; best = n.I; }
            }
        }
        return best;
    }

    private int CountNear(float x, float z, float reach, Side side)
    {
        var half = _g.Half; var count = 0; int x0 = HashAxis(x - reach, half), x1 = HashAxis(x + reach, half), z0 = HashAxis(z - reach, half), z1 = HashAxis(z + reach, half);
        for (var cz = z0; cz <= z1; cz++)
        {
            int from = _hashStart[cz * HashSide + x0], to = _hashStart[cz * HashSide + x1 + 1];
            for (var e = from; e < to; e++) { ref var n = ref _hashAt[e]; if (n.Side != side || n.Down) continue; float dx = n.X - x, dz = n.Z - z; if (dx * dx + dz * dz < reach * reach) count++; }
        }
        return count;
    }

    /// <summary>The first body a round meets on its way, as it was at the start of the tick. The shooter doesn't count, nor do friends shoulder to shoulder with him.</summary>
    private int Meets(int shooter, float x, float y, float z, Vector3 dir, float most, ref float at, int passed)
    {
        var best = -1; var bt = most; var half = _g.Half; var flat = MathF.Sqrt(dir.X * dir.X + dir.Z * dir.Z); if (flat < 1e-4f) return -1; var lastX = -9; var lastZ = -9; var mySide = _s[shooter].Side; var mine = _s[shooter].InTrench;
        for (var t = 0f; t < bt + HashCell; t += HashCell)
        {
            int cx = HashAxis(x + dir.X * t, half), cz = HashAxis(z + dir.Z * t, half); if (cx == lastX && cz == lastZ) continue; lastX = cx; lastZ = cz;
            int x0 = Math.Max(0, cx - 1), x1 = Math.Min(HashSide - 1, cx + 1);
            for (var gz = Math.Max(0, cz - 1); gz <= Math.Min(HashSide - 1, cz + 1); gz++)
            {
                int from = _hashStart[gz * HashSide + x0], to = _hashStart[gz * HashSide + x1 + 1]; for (var e = from; e < to; e++) if (_hashAt[e].R <= 2) Test(_hashAt[e].I);
            }
        }
        for (var k = 0; k < _bigN; k++) Test(_big[k]);
        at = bt; return best;

        void Test(int i)
        {
            if (i == shooter || i == passed) return; ref var s = ref _s[i]; float dx = s.X - x, dz = s.Z - z, along = (dx * dir.X + dz * dir.Z) / flat; if (along < 0.3f) return; var t = along / flat; if (t >= bt) return; var r = _d.Kinds[s.Kind].Radius * 0.8f;
            var off = MathF.Abs(dx * dir.Z - dz * dir.X) / flat; if (off > r || s.Side == mySide && along < 3.2f) return; if (s.InTrench && !mine && s.Head < _g.Walk(s.X, s.Z) && along > 7) return;
            var y0 = y + dir.Y * t; if (y0 < s.Foot || y0 > s.Head) return; bt = t; best = i;
        }
    }
}
