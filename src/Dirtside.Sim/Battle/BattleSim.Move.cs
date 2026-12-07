using System.Numerics;

namespace Dirtside.Sim.Battle;

// Going somewhere without walking through each other.
public sealed partial class BattleSim
{
    /// <summary>
    /// Moves a body for one tick towards a wanted velocity. Neighbours push apart by weight, somebody slower ahead is passed on the freer side,
    /// slopes slow, walls stop. Small pushes on a body that wants to stand are ignored, so crowds stand still.
    /// </summary>
    private void Move(int i, ref Body b, float wx, float wz, bool face)
    {
        if (_w is not null && b.Role == Role.Driver && IsVehicle(i)) { DriveMove(i, ref b, wx, wz); return; } // v0.1.2 (drive W3): vehicles move only through the drive model
        var k = _d.Kinds[b.Kind]; float want = MathF.Sqrt(wx * wx + wz * wz), px = 0, pz = 0, side = 0, slow = 1; var half = _g.Half; var reach = k.Radius + 1.7f;
        float ux = want > 0.01f ? wx / want : 0, uz = want > 0.01f ? wz / want : 0; int x0 = HashAxis(b.X - reach, half), x1 = HashAxis(b.X + reach, half), z0 = HashAxis(b.Z - reach, half), z1 = HashAxis(b.Z + reach, half); var over = b.Over > 0; if (over) b.Over -= Dt;
        if (!over) for (var cz = z0; cz <= z1; cz++)
        {
            for (var cx = x0; cx <= x1;) { var from = Along(cz, ref cx, x1, out var to);
            for (var e = from; e < to; e++) { ref var n = ref _hashAt[e]; if (n.I != i && n.R <= 2 && !(_w is not null && IsVehicle(n.I))) Beside(ref b, k, n.X, n.Z, n.VX, n.VZ, n.R, n.Mass, n.Down, n.InTrench, i < n.I, ux, uz, want, ref px, ref pz, ref side, ref slow); } }
        }
        if (!over && _w is not null) for (var m = 0; m < _vliveN; m++) { var j = _vlive[m]; if (j != i && MathF.Abs(_vbox[j - FirstTruck].X - b.X) < reach + 5 && MathF.Abs(_vbox[j - FirstTruck].Z - b.Z) < reach + 5) BoxBeside(ref b, k, j, ref px, ref pz); } // v0.1.2 (drive W3): vehicles are boxes
        if (!over) for (var m = 0; m < _bigN; m++) { var j = _big[m]; if (j == i || _w is not null && IsVehicle(j)) continue; ref var s = ref _s[j]; var big = _d.Kinds[s.Kind]; if (MathF.Abs(s.X - b.X) < reach + big.Radius && MathF.Abs(s.Z - b.Z) < reach + big.Radius) Beside(ref b, k, s.X, s.Z, s.VX, s.VZ, big.Radius, big.Mass, false, false, i < j, ux, uz, want, ref px, ref pz, ref side, ref slow); }
        if (want > 0.01f)
        {
            // Uphill is slow; a bank or a hole's rim is climbed, not flown over.
            var rise = _g.Walk(b.X + ux * 1.2f, b.Z + uz * 1.2f) - _g.Walk(b.X, b.Z); var hill = b.InTrench ? 1 : 1 / (1 + 1.4f * Math.Clamp(rise, -0.2f, 1.6f)); var go = want * hill * slow; if (_w is not null && _g.Water(b.X, b.Z) is > 0 and var deep) go *= 1 - _d.March.Wading * deep; if (_field.Land is { } soaked && soaked.Liquid.Wade(b.X, b.Z, out var blood, out var juice)) go *= 1 - Wading(b, juice) * MathF.Min(1, blood / 1.2f); /* Build 5: blood and bug juice slow the feet (juice more: thick and sticky) */ go *= GroundSlow(i) * StancePace(i); /* v0.1.2 (C0 hooks): wire and traps (defences W3), the stance (entrench W2) */ side = Math.Clamp(side, -1, 1) * want * 0.75f; wx = ux * go - uz * side; wz = uz * go + ux * side;
        }
        var push = MathF.Sqrt(px * px + pz * pz); if (want < 0.05f && push < 0.35f) { px = pz = 0; } else { var most = k.Radius > 1 ? 3.6f : 2.4f; if (push > most) { px *= most / push; pz *= most / push; } }
        var a = MathF.Min(1, k.Accel * Dt / MathF.Max(0.5f, want) + 0.08f); b.VX += (wx - b.VX) * a; b.VZ += (wz - b.VZ) * a; if (want < 0.05f && MathF.Abs(b.VX) + MathF.Abs(b.VZ) < 0.05f) b.VX = b.VZ = 0;
        float nx = b.X + (b.VX + px) * Dt, nz = b.Z + (b.VZ + pz) * Dt; var edge = half - 2;
        if (b.InTrench) KeepInTrench(ref b, ref nx, ref nz); else if (_g.Stuck(nx, nz) && !_g.Stuck(b.X, b.Z)) { if (!_g.Stuck(nx, b.Z)) nz = b.Z; else if (!_g.Stuck(b.X, nz)) nx = b.X; else { nx = b.X; nz = b.Z; } }
        b.X = Math.Clamp(nx, -edge, edge); b.Z = Math.Clamp(nz, -edge, edge); if (face && b.VX * b.VX + b.VZ * b.VZ > 0.09f) { b.Yaw = Turn(b.Yaw, MathF.Atan2(b.VX, b.VZ), k.Turn * Dt); if (b.Side == Side.Bugs) b.AimYaw = b.Yaw; }
        // Nobody stays stuck: too little way for two seconds, and he tries another way round for a moment.
        if (want > 0.6f) { b.SinceMoved += Dt; b.Held += Dt; float dx = b.X - b.LastX, dz = b.Z - b.LastZ; if (dx * dx + dz * dz > 0.7f) { b.LastX = b.X; b.LastZ = b.Z; b.SinceMoved = b.Held = 0; } else if (b.SinceMoved > 2) { b.Stuck = 1.1f; b.Side2 = b.Dice.Chance(0.5f) ? 1.25f : -1.25f; b.SinceMoved = 0.6f; } } else { b.SinceMoved = b.Held = 0; b.LastX = b.X; b.LastZ = b.Z; }
    }

    /// <summary>Build 5: the share of speed liquid up to the hips takes. Men by the cell's mix of blood (liquid.wadeBlood) and bug juice (wadeJuice); vehicles times liquid.vehicleWade; bugs one number.</summary>
    private float Wading(in Body b, float juice)
    {
        var l = _d.Liquid; if (b.Side == Side.Bugs) return l.BugsWade; var w = l.WadeBlood + (l.WadeJuice - l.WadeBlood) * Math.Clamp(juice, 0, 1); return b.Role == Role.Driver ? w * l.VehicleWade : w;
    }

    private static void Beside(ref Body b, BattleData.KindData k, float x, float z, float vx, float vz, float r, float mass, bool down, bool inTrench, bool first, float ux, float uz, float want, ref float px, ref float pz, ref float side, ref float slow)
    {
        if (inTrench != b.InTrench && k.Radius < 1 && r < 1 || down && k.Radius < 1) return; float dx = b.X - x, dz = b.Z - z, d2 = dx * dx + dz * dz, reach = k.Radius + r; if (b.InTrench) reach *= 0.55f; if (d2 > (reach + 1.6f) * (reach + 1.6f)) return;
        var d = MathF.Sqrt(d2); if (d < 0.02f) { px += first ? 1 : -1; pz += 0.3f; return; } var share = mass / (mass + k.Mass); if (d < reach) { var p = (reach - d) / reach * 7 * share; if (b.InTrench) p *= want > 0.3f ? 0.25f : 0.5f; px += dx / d * p; pz += dz / d * p; }
        if (want < 0.3f || b.InTrench) return; var ahead = -(dx * ux + dz * uz); if (ahead <= 0.1f) return; var across = -dx * -uz + -dz * ux; var gap = MathF.Abs(across) - reach * 0.85f; if (gap > 0) return; var theirs = vx * ux + vz * uz; if (theirs > want * 0.85f) return;
        // Somebody slower is ahead: lean to the side he is not on, and ease off when close.
        var near = 1 - Math.Clamp((d - reach) / 1.6f, 0, 1); side += (across > 0.05f ? -1 : across < -0.05f ? 1 : first ? 1 : -1) * near * 0.9f * share * 1.6f; slow = MathF.Min(slow, 1 - MathF.Min(0.92f, (theirs < want * 0.4f ? 1.7f : 0.8f) * share) * near);
    }

    private void KeepInTrench(ref Body b, ref float x, ref float z)
    {
        if (b.Node < 0) { b.InTrench = false; return; } var p = new Vector2(x, z); var best = float.MaxValue; var bestAt = _g.Node[b.Node]; var bestNode = b.Node;
        for (var k = -1; k < 4; k++)
        {
            var o = k < 0 ? b.Node : _g.Links[b.Node * 4 + k]; if (o < 0) continue; var a = _g.Node[b.Node]; var ab = _g.Node[o] - a; var l = ab.LengthSquared(); var t = l < 1e-4f ? 0 : Math.Clamp(Vector2.Dot(p - a, ab) / l, 0, 1); var q = a + ab * t; var d = Vector2.DistanceSquared(p, q); if (d < best) { best = d; bestAt = q; bestNode = t > 0.5f ? o : b.Node; }
        }
        b.Node = bestNode; best = MathF.Sqrt(best); const float room = 0.5f; if (best > room) { var q = bestAt + (p - bestAt) * (room / best); x = q.X; z = q.Y; }
    }

    /// <summary>One step of a person's way to a place: along the trench where it helps, over the open where it doesn't, round what stands. True when there.</summary>
    private bool GoTo(int i, ref Body b, float x, float z, int node, float speed, float near, bool openOk = true)
    {
        float tx = x, tz = z, dx = x - b.X, dz = z - b.Z, d = MathF.Sqrt(dx * dx + dz * dz); if (d < near && (node < 0 || b.InTrench)) { Move(i, ref b, 0, 0, false); return true; }
        if (b.Climb > 0) { b.Climb -= Dt; Move(i, ref b, 0, 0, false); return false; }
        if (b.InTrench)
        {
            var goal = node >= 0 ? node : _g.NodeOn(x, z) is var q && q != Footing.Nowhere ? q : -1; if (goal < 0 && openOk) { Leave(ref b); }
            else if (goal >= 0)
            {
                // Over the top only when that is much shorter, counting the way round whatever stands between.
                var way = _g.PathLength(b.Node, goal); if (way > 1e5f || openOk && way > 14 + d * 2.2f && way > 14 + Over(ref b, x, z) * 2.2f) Leave(ref b);
                else if (way > 2) (tx, tz) = AlongTrench(ref b, goal);
            }
        }
        else if (node >= 0) { var here = _g.NodeOn(b.X, b.Z); if (here != Footing.Nowhere && _g.PathLength(here, node) is var way && (way < 14 + d * 1.6f || way < 1e5f && way < 14 + Over(ref b, x, z) * 1.6f)) Enter(ref b, here); }
        if (!b.InTrench && Over(ref b, x, z) < 1e8f) { tx = b.WayX; tz = b.WayZ; }
        dx = tx - b.X; dz = tz - b.Z; d = MathF.Sqrt(dx * dx + dz * dz); if (d < 1e-3f) { Move(i, ref b, 0, 0, false); return false; } var s = MathF.Min(speed, d * 4 + (tx == x && tz == z ? 0 : 2)); float ux = dx / d, uz = dz / d; if (!b.InTrench) Round2(ref b, ref ux, ref uz); Move(i, ref b, ux * s, uz * s, true); return false;
    }

    /// <summary>How far it is over the open, round what stands. Worked out again twice a second, when the goal moves, and on reaching a corner.</summary>
    private float Over(ref Body b, float x, float z)
    {
        if (_w is not null && LongWay(ref b, x, z) is > 0 and var far) return far;
        float gx = x - b.WayGX, gz = z - b.WayGZ, wx = b.WayX - b.X, wz = b.WayZ - b.Z; if (b.WayAt > 0 && _tick - b.WayAt < 10 && gx * gx + gz * gz < 1 && wx * wx + wz * wz > 0.5f) return b.WayLong;
        b.WayLong = _g.Way(b.X, b.Z, x, z, out b.WayX, out b.WayZ); b.WayAt = _tick; b.WayGX = x; b.WayGZ = z; return b.WayLong;
    }

    /// <summary>The next point of the way through the net. Reaching one counts as being at it, or joins of several lines would send him to and fro.</summary>
    private (float, float) AlongTrench(ref Body b, int goal)
    {
        var n = _g.StepTo(b.Node, goal); var p = new Vector2(b.X, b.Z); for (var k = 0; k < 2 && n != goal && Vector2.DistanceSquared(_g.Node[n], p) < 0.45f; k++) { b.Node = n; n = _g.StepTo(n, goal); } return (_g.Node[n].X, _g.Node[n].Y);
    }

    private bool Enter(ref Body b, int node) { if (_g.TrenchDistance(b.X, b.Z, out _) > 1.0f) return false; b.InTrench = true; b.Node = node; b.Climb = _d.People.Drop; b.Up = false; return true; }
    private void Leave(ref Body b) { if (!b.InTrench) return; b.InTrench = false; b.Climb = _d.People.Climb; b.Up = false; }

    /// <summary>Bends a way round walls, and sideways for a moment for one who was stuck.</summary>
    private void Round2(ref Body b, ref float ux, ref float uz)
    {
        if (b.Stuck > 0) { b.Stuck -= Dt; float c = MathF.Cos(b.Side2), s = MathF.Sin(b.Side2), x = ux * c - uz * s; uz = ux * s + uz * c; ux = x; return; }
        if (!_g.Stuck(b.X + ux * 1.6f, b.Z + uz * 1.6f)) return;
        for (var a = 0.5f; a < 2.2f; a += 0.45f) for (var k = -1; k <= 1; k += 2) { float c = MathF.Cos(a * k), s = MathF.Sin(a * k), x = ux * c - uz * s, z = ux * s + uz * c; if (_g.Stuck(b.X + x * 1.6f, b.Z + z * 1.6f)) continue; ux = x; uz = z; return; }
    }
}
