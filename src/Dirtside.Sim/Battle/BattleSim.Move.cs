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
        if (Resting(i) && !Steered(i)) { wx = wz = 0; } // v0.1.2 (squads W4): a body that gave up on a way stands until its rest is over
        var k = _d.Kinds[b.Kind]; float want = MathF.Sqrt(wx * wx + wz * wz), px = 0, pz = 0, side = 0, slow = 1; var half = _g.Half; var reach = k.Radius + 1.7f; var rising = 0f; /* v0.3.9 (v039-motions) */
        float ux = want > 0.01f ? wx / want : 0, uz = want > 0.01f ? wz / want : 0; int x0 = HashAxis(b.X - reach, half), x1 = HashAxis(b.X + reach, half), z0 = HashAxis(b.Z - reach, half), z1 = HashAxis(b.Z + reach, half); var over = b.Over > 0; if (over) b.Over -= Dt;
        if (!over) for (var cz = z0; cz <= z1; cz++)
        {
            for (var cx = x0; cx <= x1;) { var from = Along(cz, ref cx, x1, out var to);
            for (var e = from; e < to; e++) { ref var n = ref _hashAt[e]; if (n.I != i && n.R <= 2 && !n.OnBack /* v0.3.1 (v031-medbug): a Medbug on a back pushes nobody and is pushed by nobody */ && !n.Up /* v0.3.3 (contract; v033-bomber): nor a flyer */ && !(_w is not null && IsVehicle(n.I))) Beside(ref b, k, n.X, n.Z, n.VX, n.VZ, n.R, n.Mass, n.Down, n.InTrench, i < n.I, ux, uz, want, ref px, ref pz, ref side, ref slow); } }
        }
        if (!over && _w is not null) for (var m = 0; m < _vliveN; m++) { var j = _vlive[m]; if (j != i && MathF.Abs(_vbox[j - FirstTruck].X - b.X) < reach + 5 && MathF.Abs(_vbox[j - FirstTruck].Z - b.Z) < reach + 5) BoxBeside(ref b, k, j, ref px, ref pz); } // v0.1.2 (drive W3): vehicles are boxes
        if (!over) for (var m = 0; m < _bigN; m++) { var j = _big[m]; if (j == i || _w is not null && IsVehicle(j)) continue; ref var s = ref _s[j]; var big = _d.Kinds[s.Kind]; if (MathF.Abs(s.X - b.X) < reach + big.Radius && MathF.Abs(s.Z - b.Z) < reach + big.Radius) Beside(ref b, k, s.X, s.Z, s.VX, s.VZ, big.Radius, big.Mass, false, false, i < j, ux, uz, want, ref px, ref pz, ref side, ref slow); }
        if (want > 0.01f)
        {
            // Uphill is slow; a bank or a hole's rim is climbed, not flown over.
            var rise = _g.Walk(b.X + ux * 1.2f, b.Z + uz * 1.2f) - _g.Walk(b.X, b.Z); rising = rise; var hill = b.InTrench ? 1 : 1 / (1 + 1.4f * Math.Clamp(rise, -0.2f, 1.6f)); var go = want * hill * slow; if (_w is not null && _g.Water(b.X, b.Z) is > 0 and var deep) go *= 1 - _d.March.Wading * deep; if (_field.Land is { } soaked && soaked.Liquid.Wade(b.X, b.Z, out var blood, out var juice)) go *= 1 - Wading(b, juice) * MathF.Min(1, blood / 1.2f); /* Build 5: blood and bug juice slow the feet (juice more: thick and sticky) */ go *= GroundSlow(i) * StancePace(i); if (b.Leg != 0 && !b.Down) go = Limps(b, go); /* v0.3.9 (v039-medics): he limps */ /* v0.1.2 (C0 hooks): wire and traps (defences W3), the stance (entrench W2) */ side = Math.Clamp(side, -1, 1) * want * 0.75f; wx = ux * go - uz * side; wz = uz * go + ux * side;
        }
        var push = MathF.Sqrt(px * px + pz * pz); if (want < 0.05f && push < 0.35f) { px = pz = 0; }
        if (!over) Room(i, ref b, ref px, ref pz, ux, uz, want); // after the standing threshold: the room is kept by a man standing still too
        push = MathF.Sqrt(px * px + pz * pz); { var most = k.Radius > 1 ? 3.6f : 2.4f; if (push > most) { px *= most / push; pz *= most / push; } }
        var a = MathF.Min(1, k.Accel * Dt / MathF.Max(0.5f, want) + 0.08f); b.VX += (wx - b.VX) * a; b.VZ += (wz - b.VZ) * a; if (want < 0.05f && MathF.Abs(b.VX) + MathF.Abs(b.VZ) < 0.05f) b.VX = b.VZ = 0;
        float nx = b.X + (b.VX + px) * Dt, nz = b.Z + (b.VZ + pz) * Dt; var edge = half - 2;
        if (!over && !b.InTrench && _task[i].Node < 0) RoomEdge(i, in b, ref nx, ref nz, ux, uz, want); // v0.1.7 (fp): in the open nobody steps into the driven man's room; the push alone let a man walking to a post inside it stand 0.6 m from his face. v0.1.7 review: not for a man bound for a trench post, who must reach the trench line to drop in
        if (b.InTrench) KeepInTrench(ref b, ref nx, ref nz); else if (_g.Stuck(nx, nz) && !_g.Stuck(b.X, b.Z) && !LetIn(i, in b, nx, nz) /* v0.3.9: to a wounded man inside */) { if (!_g.Stuck(nx, b.Z)) nz = b.Z; else if (!_g.Stuck(b.X, nz)) nx = b.X; else { nx = b.X; nz = b.Z; } }
        float hx = b.X, hz = b.Z; b.X = Math.Clamp(nx, -edge, edge); b.Z = Math.Clamp(nz, -edge, edge); if (b.HopFor > 0 || b.Act == Act.Run) Hops(ref b, hx, hz, ux, uz, rising); /* v0.3.9 (v039-motions) */ if (face && b.VX * b.VX + b.VZ * b.VZ > 0.09f) { b.Yaw = Turn(b.Yaw, MathF.Atan2(b.VX, b.VZ), k.Turn * Dt); if (b.Side == Side.Bugs) b.AimYaw = b.Yaw; }
        // Nobody stays stuck: too little way for a while, and he goes round on the freer side (v0.1.2, squads W4: no longer a coin; walkers to a place are watched by GoTo, the rest here).
        if (want > 0.6f) { b.SinceMoved += Dt; b.Held += Dt; float dx = b.X - b.LastX, dz = b.Z - b.LastZ; if (dx * dx + dz * dz > 0.7f) { b.LastX = b.X; b.LastZ = b.Z; b.SinceMoved = b.Held = 0; } else if (b.SinceMoved > _d.Squads.StallAfter) { b.SinceMoved = 0.6f; if (!Watched(i) && !Steered(i)) HeldUp(i, ref b, ux, uz); /* review: never the man the player drives */ } } else if (!_strideStop) { b.SinceMoved = b.Held = 0; b.LastX = b.X; b.LastZ = b.Z; } /* v0.3.1 (03 risks): a bug's stride stop freezes the stall count, so one dashing into a wall still goes round */
    }

    /// <summary>
    /// v0.1.6 (fp, round 13; review of round 14): the man the player drives on foot is given room: his mates keep steer.room metres (middle to middle) from him, so no helmeted head
    /// stands in the corner of the first-person view. Its own push, outside Beside, so the trench's narrower reach and the standing threshold don't shrink it (they took 1.2 m to
    /// about 0.5 m in a trench). Not for a man working a fixed place (a gun's crew at its post, a vehicle's driver or hand): his post is where the work is, and he would walk in place.
    /// Only the driven man is looked at, so the others' neighbour reach is not widened.
    /// </summary>
    private void Room(int i, ref Body b, ref float px, ref float pz, float ux, float uz, float want)
    {
        var d0 = RoomOf(i, in b); if (d0 < 0) return; ref readonly var m = ref _s[d0];
        float dx = b.X - m.X, dz = b.Z - m.Z, d = MathF.Sqrt(dx * dx + dz * dz), room = RoomAt(in m, dx, dz, d);
        if (!b.InTrench && _task[i].Node < 0 && !Crossing(ux, uz, want) && InLane(i, dx, dz, out var sx, out var sz) is > 0 and var deep) { var w = deep / _d.Steer.LaneWide * _d.Steer.LanePush; px += sx * w; pz += sz * w; } // v0.1.8: out of his line of fire, sideways (not a man bound for a trench post: he must reach it; not a man crossing it: he would be held on its edge)
        if (d >= room) return;
        if (d < 0.02f) { dx = (i & 1) == 0 ? 1 : -1; dz = 0.3f; d = MathF.Sqrt(dx * dx + dz * dz); }
        var p = (room - d) / room * 7; px += dx / d * p; pz += dz / d * p;
    }

    /// <summary>v0.1.6 (fp): the driven man whose room body <paramref name="i"/> keeps, or -1 (not driven on foot, not a mate on foot, or a man at a fixed post).</summary>
    private int RoomOf(int i, in Body b)
    {
        var d0 = _steerI; if (d0 < 0 || d0 == i || _steerMode != SteerMode.Man || b.Side != Side.Humans || b.Job == BodyJob.Crew || b.Role is Role.Crew or Role.Hand or Role.Driver || b.Riding) return -1;
        ref readonly var m = ref _s[d0]; return !m.Alive || m.Gone || m.Riding ? -1 : d0; // the tick's snapshot, as Beside reads its neighbours (Move runs on many threads)
    }

    /// <summary>
    /// v0.1.7 (fp, round 14: a mate's helmet under the flamer's eye, another 0.6 m from the marksman's): the room's edge holds in the open. A step that would end closer to the driven
    /// man than the room (or, for a man already inside, closer than he was) is put back on that circle along the line from the driven man, so he slides round it instead of in.
    /// The push (Room) still carries a man who is inside out of it. Not in a trench: there a mate must be able to pass him. Not for a man walking to a trench post either (Move skips it).
    /// </summary>
    private void RoomEdge(int i, in Body b, ref float nx, ref float nz, float ux, float uz, float want)
    {
        var d0 = RoomOf(i, in b); if (d0 < 0) return; ref readonly var m = ref _s[d0];
        float ox = b.X - m.X, oz = b.Z - m.Z, was = MathF.Sqrt(ox * ox + oz * oz); if (MathF.Min(_d.Steer.Room, was) < 0.05f) return; // on top of him: the push sorts it out
        float dx = nx - m.X, dz = nz - m.Z, d = MathF.Sqrt(dx * dx + dz * dz);
        if (d < 1e-3f) { dx = ox; dz = oz; d = was; }
        var floor = MathF.Min(RoomAt(in m, dx, dz, d), was); // v0.1.7b: the room where he would step (wider in front of the driven man's look)
        if (d < floor) { float tx = m.X + dx / d * floor, tz = m.Z + dz / d * floor; if (!_g.Stuck(tx, tz)) { nx = tx; nz = tz; } }
        // v0.1.8 (fp, round 15: his squad walked single file down his line of fire): no step takes a mate deeper into the lane ahead of the driven man than he was; the push carries him out.
        // v0.1.8 review: not for a man crossing the lane (another squad moving up, a mate going to a post on the far side): held on its edge he walked in place until the player looked away.
        if (Crossing(ux, uz, want)) return; var deep = InLane(i, nx - m.X, nz - m.Z, out var sx, out var sz); if (deep <= 0) return; var had = MathF.Max(0, InLane(i, ox, oz, out _, out _)); if (deep <= had + 1e-3f) return;
        float lx = nx + sx * (deep - had), lz = nz + sz * (deep - had); if (!_g.Stuck(lx, lz)) { nx = lx; nz = lz; }
    }

    /// <summary>
    /// v0.1.8 (fp, round 15: the driven man's squad walked single file straight down his line of fire, and his rocket killed three of them): how far (m) a place
    /// (<paramref name="dx"/>, <paramref name="dz"/>) from the driven man lies inside his lane, steer.lane metres ahead along the way his room faces and steer.laneWide metres either side;
    /// 0 or less outside it. (<paramref name="sx"/>, <paramref name="sz"/>): the nearer way out, sideways. Changes nothing; no garbage.
    /// </summary>
    private float InLane(int i, float dx, float dz, out float sx, out float sz)
    {
        var st = _d.Steer; sx = sz = 0; var yaw = _steerRoomYaw; if (st.Lane <= 0 || st.LaneWide <= 0 || !float.IsFinite(yaw)) return 0;
        float fx = MathF.Sin(yaw), fz = MathF.Cos(yaw), ahead = dx * fx + dz * fz; if (ahead <= 0 || ahead > st.Lane) return 0;
        var side = dx * fz - dz * fx; var deep = st.LaneWide - MathF.Abs(side); if (deep <= 0) return 0; // side: metres to the right of his look
        var s = MathF.Abs(side) < 0.05f ? ((i & 1) == 0 ? 1f : -1f) : MathF.Sign(side); sx = fz * s; sz = -fx * s; return deep;
    }

    /// <summary>
    /// v0.1.8 review: a man walking (<paramref name="want"/> m/s) the way (<paramref name="ux"/>, <paramref name="uz"/>) crosses the driven man's lane rather than walks down it: his way is
    /// more than steer.lanePass degrees off the lane's. He passes through; only men walking along it, or standing in it, are kept out (the single file the lane is for).
    /// </summary>
    private bool Crossing(float ux, float uz, float want)
    {
        var yaw = _steerRoomYaw; if (want < 0.05f || !float.IsFinite(yaw)) return false; // the standing threshold of Move
        return MathF.Abs(ux * MathF.Sin(yaw) + uz * MathF.Cos(yaw)) < MathF.Cos(_d.Steer.LanePass * (MathF.PI / 180));
    }

    /// <summary>v0.1.7 (fp): his post lies inside the driven man's room and he stands at its edge: he is there, or he would walk in place against it.</summary>
    private bool AtRoomEdge(int i, in Body b, float tx, float tz)
    {
        var d0 = RoomOf(i, in b); if (d0 < 0) return false; ref readonly var m = ref _s[d0];
        float px = tx - m.X, pz = tz - m.Z, pd = MathF.Sqrt(px * px + pz * pz), dx = b.X - m.X, dz = b.Z - m.Z, d = MathF.Sqrt(dx * dx + dz * dz);
        if (pd < RoomAt(in m, px, pz, pd) && d < RoomAt(in m, dx, dz, d) + 0.5f) return true;
        // v0.1.8: a post in the open inside his line of fire: he is there at the lane's edge, beside it (else he would walk in place against the push).
        if (b.InTrench || InLane(i, px, pz, out _, out _) <= 0) return false; var st = _d.Steer; float fx = MathF.Sin(_steerRoomYaw), fz = MathF.Cos(_steerRoomYaw);
        return MathF.Abs((dx - px) * fx + (dz - pz) * fz) < st.LaneAlong && MathF.Abs(dx * fz - dz * fx) < st.LaneWide + st.LaneSlack;
    }

    /// <summary>
    /// v0.1.7b (fp, round 15: a kneeling mate's helmet filled the flamer's lower left, 1.5 m off, on the room's edge): the room the driven man <paramref name="m"/> is left at a place
    /// (<paramref name="dx"/>, <paramref name="dz"/>) from his middle, <paramref name="d"/> metres off. steer.room all round; in front of his look, within steer.roomCone degrees of it,
    /// steer.roomAhead, eased in over the cone's outer half, and its way follows his look at steer.roomTurn degrees a second, so nobody is thrown when he turns, slowly or fast. The room was a circle: a mate kept 1.6 m off in front, kneeling below the eye, still
    /// sat in the lower corner of a 70 degree view; one beside or behind him is out of sight at that distance.
    /// </summary>
    private float RoomAt(in Snap m, float dx, float dz, float d)
    {
        var st = _d.Steer; var yaw = _steerRoomYaw; if (st.RoomAhead <= st.Room || d < 1e-3f || !float.IsFinite(yaw)) return st.Room; // review: the way his look faced, turned at steer.roomTurn a second (StepSteer)
        const float Deg = MathF.PI / 180; float c = (dx * MathF.Sin(yaw) + dz * MathF.Cos(yaw)) / d, c0 = MathF.Cos(st.RoomCone * Deg), c1 = MathF.Cos(st.RoomCone * 0.5f * Deg);
        var t = Math.Clamp((c - c0) / MathF.Max(1e-3f, c1 - c0), 0, 1); return st.Room + (st.RoomAhead - st.Room) * t * t * (3 - 2 * t);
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
        // v0.1.2 (squads W4): one coming the other way: both keep to the same hand (each his own right), so two streams flow past each other instead of meeting head on.
        var near = 1 - Math.Clamp((d - reach) / 1.6f, 0, 1); var lean = theirs < -0.3f && MathF.Abs(across) < reach * 0.6f ? 1 : across > 0.05f ? -1 : across < -0.05f ? 1 : first ? 1 : -1; side += lean * near * 0.9f * share * 1.6f; slow = MathF.Min(slow, 1 - MathF.Min(0.92f, (theirs < want * 0.4f ? 1.7f : 0.8f) * share) * near);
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
        float tx = x, tz = z, dx = x - b.X, dz = z - b.Z, d = MathF.Sqrt(dx * dx + dz * dz); if (d < near && (node < 0 || b.InTrench)) { Arrived(i, ref b, x, z); Move(i, ref b, 0, 0, false); return true; }
        if (b.Climb > 0) { b.Climb -= Dt; Move(i, ref b, 0, 0, false); return false; }
        if (Headway(i, ref b, x, z, node, d)) { Move(i, ref b, 0, 0, false); return true; } // v0.1.2 (squads W4): he tried every way round and holds where he is (Job Stuck), or he is close enough in a crowd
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
        if (!b.InTrench && Over(ref b, x, z) < 1e8f) { tx = b.WayX; tz = b.WayZ; if (_w is not null && b.Side == Side.Humans && d > 60 && (!b.WayFine || tx == x && tz == z) /* v0.3.10: no lane beside a corner he is led round */) Lane(i, ref b, ref tx, ref tz); }
        var into = !b.InTrench && d < 24 && LetIn(i, in b, x, z) && (_g.Stuck(b.X, b.Z) || (tx - b.X) * (tx - b.X) + (tz - b.Z) * (tz - b.Z) < 1 || tx == x && tz == z); if (into) { tx = x; tz = z; } // v0.3.9: beside the wall the way led him to, and on in to the man who lies there
        dx = tx - b.X; dz = tz - b.Z; d = MathF.Sqrt(dx * dx + dz * dz); if (d < 1e-3f) { Move(i, ref b, 0, 0, false); return false; } var s = MathF.Min(speed, d * 4 + (tx == x && tz == z ? 0 : 2)); float ux = dx / d, uz = dz / d; if (_stripRed != 0 && WaitsAtStrip(i, b, ux, uz)) { WalkOf(i).Since = _tick; Move(i, ref b, 0, 0, false); return false; } /* v0310-strip: he waits at an airstrip whose lamps are red; that is no stall */ if (!b.InTrench && !into) Round2(ref b, ref ux, ref uz); Move(i, ref b, ux * s, uz * s, true); return false;
    }

    /// <summary>How far it is over the open, round what stands. Worked out again twice a second, when the goal moves, and on reaching a corner.</summary>
    private float Over(ref Body b, float x, float z)
    {
        if (_w is not null) return LongWay(ref b, x, z);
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

    // ---- v0.1.2 (squads W4): never stuck, never looping. ANALYSIS issue 5: a man with no headway for 2 s turned 72 degrees to a coin's side for a second and tried again, never
    // asking for a new way; in a crowd of a hundred many could never come within 1.4 m of their place, so they walked to and fro for ever, and fast time skipped the count.
    // Now: headway is measured towards the place (the way's length, not any step), counted by the tick (fast time too); a stall asks for a new way and goes round on the freer side,
    // more each try; held up near his place in a crowd he is close enough; after tactics squads.stallTries tries he holds where he is (Job Stuck) until he is sent somewhere else.
    // Bugs and others not walking to a place: the same tries by their steps; then a small bug climbs over the others, and at the end it rests (squads.stallRest) and tries again.

    /// <summary>One body's way to its place: the place (GX, GZ), the least way left so far (Best) and the tick it was last bettered (Since), the tick GoTo last looked (Last), the tries,
    /// how near counts as there in its crowd (Near), and Flags: <see cref="GaveUp"/>, <see cref="NearStall"/>.
    /// MarkX, MarkZ (v0.3.9): where a crate's carrier was when he had last walked a metre (Headway).</summary>
    private struct Trek { public int Since, Last, Rest; public float GX, GZ, Best, Near, TriedAt, MarkX, MarkZ; public byte Tries, Flags; }
    private const byte GaveUp = 1, NearStall = 2, Stepped = 4; // Stepped (v0.1.3 review, #34): he took a place on a trench's floor once for this post; not again, so a man held up twice can't swap places for ever
    /// <summary>Each body's <see cref="Trek"/>, by its place in the list. Saved: it remembers how often he has tried.</summary>
    private Trek[] _walk = [];
    /// <summary>Held up (a stall) so far: our people and bugs, and how many gave up (stood still for good, or a bug's rest). Counted on every tick, fast time too.</summary>
    private int _stallsMen, _stallsBugs, _gaveUpMen, _gaveUpBugs;
    public int StallsMen => _stallsMen; public int StallsBugs => _stallsBugs; public int GaveUpMen => _gaveUpMen; public int GaveUpBugs => _gaveUpBugs;

    /// <summary>The record of body i, made once for the whole list (any thread: one array wins, the rest are never used).</summary>
    private ref Trek WalkOf(int i)
    {
        var w = _walk; if (w.Length < _b.Length) { Interlocked.CompareExchange(ref _walk, new Trek[_b.Length], w); w = _walk; } return ref w[i];
    }

    /// <summary>For the way maps (WayMaps.cs): how far a smoothed way looks down, and what a trench adds to an 8 m square.</summary>
    internal int WayLookAhead => _d.Squads.LookAhead; internal byte WayTrenchCost => (byte)Math.Clamp(_d.Squads.TrenchCost, 0, 120);

    /// <summary>GoTo watches this body's headway this tick or the last few (so Move's own stall leaves it alone).</summary>
    private bool Watched(int i) => (uint)i < (uint)_walk.Length && _tick - _walk[i].Last <= 4 && _walk[i].Last > 0;

    /// <summary>A body that gave up on its way and rests (bugs and others not walking to a place).</summary>
    private bool Resting(int i) => (uint)i < (uint)_walk.Length && _walk[i].Rest > _tick;

    /// <summary>There: the next way starts afresh.</summary>
    private void Arrived(int i, ref Body b, float x, float z)
    {
        if (IsVehicle(i)) return; ref var w = ref WalkOf(i); if (w.Tries == 0 && w.Flags == 0) return; if ((w.Flags & GaveUp) != 0 && b.Job == BodyJob.Stuck) b.Job = BodyJob.None; w = new Trek { GX = x, GZ = z, Best = 0, Since = _tick, Last = _tick };
    }

    /// <summary>Headway towards a place, watched on every look. True: he stays where he is, because he gave up on it (Job Stuck) or is close enough in a crowd.</summary>
    private bool Headway(int i, ref Body b, float x, float z, int node, float d)
    {
        if (IsVehicle(i) || b.Role == Role.Driver) return false; ref var w = ref WalkOf(i); var s = _d.Squads;
        if (w.Last == 0 || (x - w.GX) * (x - w.GX) + (z - w.GZ) * (z - w.GZ) > 4) { if ((w.Flags & GaveUp) != 0 && b.Job == BodyJob.Stuck) b.Job = BodyJob.None; var stepped = w.Last == 0 ? (byte)(w.Flags & Stepped) : (byte)0; w = new Trek { GX = x, GZ = z, Best = Left(ref b, x, z, node, d), Since = _tick, Last = _tick, Flags = stepped }; return false; } // a new place: a new count
        if ((w.Flags & GaveUp) != 0) { w.Last = _tick; b.Job = BodyJob.Stuck; return true; }
        if (w.Rest > _tick) { w.Last = _tick; w.Since = w.Rest; return false; } // he stands a while (Move holds him), then tries again
        if (w.Rest > 0) { w.Rest = 0; if (b.Job == BodyJob.Stuck) b.Job = BodyJob.None; } // rested: on again
        var left = Left(ref b, x, z, node, d);
        if (_tick - w.Last > 12) { w.Since = Math.Max(w.Since, _tick); w.Best = left; } // stopped a while (to shoot, to climb): the clock starts again from here
        w.Last = _tick;
        if ((w.Flags & NearStall) != 0 && d < w.Near) return true; // close enough: GoTo says he is there
        if (left < w.Best - 0.5f) { w.Best = left; w.Since = Math.Max(w.Since, _tick); if (w.Tries > 0 && left < w.TriedAt - s.StallClear) w.Tries = 0; return false; } // real headway since the last stall (review): a long march through several crowds starts its tries again (Best only falls, so this can't loop)
        // v0.3.9: one of a team with a crate, on his way round a wall or a river, comes no nearer for a long while (over 60 m only the straight distance is known): each metre he really walks is headway, so he is
        // neither turned aside nor made to rest. How long a way round may be is the team's own count (supply.crateRound, War/BattleSim.War.Crates.cs GoingRound).
        if (IsCarrier(i)) { float mx = b.X - w.MarkX, mz = b.Z - w.MarkZ; if (mx * mx + mz * mz >= 1) { w.MarkX = b.X; w.MarkZ = b.Z; w.Since = Math.Max(w.Since, _tick); w.Tries = 0; return false; } }
        if (_tick < w.Since || (_tick - w.Since) * Dt < s.StallAfter) return false;
        // Held up. Close to his place in a crowd: that is as good as there.
        w.Best = left; w.TriedAt = left; w.Near = s.CloseEnough + s.CloseCrowd * Math.Clamp(CrowdOf(b) / (float)Math.Max(1, s.Most), 0, 1); Count(i, b, false);
        // Only a man walking to his post in the squad stops short of it: a man on an errand (a load, a crate, a building) must really get there, so he only stands a while.
        var post = AtPost(i, b, x, z); if (post && d < w.Near) { if ((w.Flags & Stepped) == 0 && IntoTrench(i, ref b, x, z)) { w = new Trek { Flags = Stepped }; return false; } w.Flags |= NearStall; return true; } // v0.1.3 (orders, #34): held up on a trench's rim, he steps down into it
        // Further off: a new way round what stands, and round the crowd on its freer side, further each try. After the last try he stays where he is.
        if (++w.Tries > s.StallTries)
        {
            Count(i, b, true); if (post) { if ((w.Flags & Stepped) == 0 && IntoTrench(i, ref b, x, z)) { w = new Trek { Flags = Stepped }; return false; } w.Flags |= GaveUp; b.Job = BodyJob.Stuck; return true; }
            w.Tries = 0; w.Rest = _tick + (int)(s.StallRest / Dt); w.Since = w.Rest; b.Job = BodyJob.Stuck; return false;
        }
        float ux = (x - b.X) / MathF.Max(0.1f, d), uz = (z - b.Z) / MathF.Max(0.1f, d); GoRound(i, ref b, ux, uz, w.Tries); b.WayAt = 0; /* Over and the long way are worked out again */ w.Since = _tick + (int)(b.Stuck / Dt); return false;
    }

    /// <summary>How far he still has to go: along the trench, round what stands, or straight.</summary>
    private float Left(ref Body b, float x, float z, int node, float d)
    {
        if (b.InTrench && node >= 0 && b.Node >= 0) { var way = _g.PathLength(b.Node, node); if (way < 1e5f) return way; }
        return !b.InTrench && b.WayAt > 0 && _tick - b.WayAt < 40 && b.WayLong < 1e8f && b.WayLong > d && MathF.Abs(b.WayGX - x) + MathF.Abs(b.WayGZ - z) < 2 ? b.WayLong : d;
    }

    /// <summary>Whether x, z is this man's post in his squad (the place an order gave him), so close enough there is as good as there.</summary>
    private bool AtPost(int i, in Body b, float x, float z)
    {
        if (b.Side != Side.Humans || (uint)b.Group >= (uint)Infantry || b.Role == Role.Hand) return false; var q = _squads[b.Group]; var k = i - q.First; if ((uint)k >= (uint)q.Count) return false;
        float dx = q.PostX[k] - x, dz = q.PostZ[k] - z; return dx * dx + dz * dz < 4;
    }

    /// <summary>v0.1.3 (orders, playtest #34; the owner: every man holding a trench stands in it): a man held up short of his post in a dug trench, still out of it (on its rim or bank),
    /// takes the nearest free place on the trench's floor within commands.formSnap of where he stands, clear of his mates' places, as his post. False: he is in it already, his post
    /// isn't in a trench, or there is no room. Only his own post and task change (Move runs men side by side).</summary>
    private bool IntoTrench(int i, ref Body b, float x, float z)
    {
        if (_w is null || b.InTrench || _g.Dug(b.X, b.Z) || !_g.Dug(x, z)) return false; var q = _squads[b.Group]; var k = i - q.First; if ((uint)k >= (uint)q.Count) return false;
        var reach = MathF.Max(3, _d.Commands.FormSnap); var edge = _g.Half - 5; var best = new Vector2(float.NaN); var bd = float.MaxValue; const float apart = 0.9f * 0.9f;
        for (var r = 0.5f; r <= reach && float.IsNaN(best.X); r += 0.5f)
        {
            var many = Math.Clamp((int)(r * MathF.Tau / 0.5f), 8, 64);
            for (var n = 0; n < many; n++)
            {
                var a = n * MathF.Tau / many; var t = new Vector2(b.X + MathF.Cos(a) * r, b.Z + MathF.Sin(a) * r); if (MathF.Abs(t.X) > edge || MathF.Abs(t.Y) > edge || !_g.Dug(t.X, t.Y) || _g.Flooded(t.X, t.Y)) continue;
                var free = true; for (var o = 0; o < q.Count && free; o++) if (o != k && _b[q.First + o].Able && Vector2.DistanceSquared(new Vector2(q.PostX[o], q.PostZ[o]), t) < apart) free = false;
                var dd = Vector2.DistanceSquared(t, new Vector2(x, z)); if (free && dd < bd) { bd = dd; best = t; } // on this ring, the one nearest the place he was given
            }
        }
        if (float.IsNaN(best.X)) return false; q.PostX[k] = best.X; q.PostZ[k] = best.Y; q.PostNode[k] = -1; ref var task = ref _task[i]; if (task.X == x && task.Z == z) { task.X = best.X; task.Z = best.Y; task.Node = -1; } return true;
    }

    /// <summary>Men in his squad (or band) able to walk: a full squad is crowded.</summary>
    private int CrowdOf(in Body b)
    {
        if (b.Side != Side.Humans || (uint)b.Group >= (uint)Infantry) return 0; var q = _squads[b.Group]; return q.Band < 0 ? q.Able : BandAble(q);
    }

    private void Count(int i, in Body b, bool gaveUp)
    {
        if (b.Side == Side.Bugs) Interlocked.Increment(ref gaveUp ? ref _gaveUpBugs : ref _stallsBugs); else Interlocked.Increment(ref gaveUp ? ref _gaveUpMen : ref _stallsMen);
        if (gaveUp) return; Tally.LastStuck = b.Id; if (b.Side == Side.Bugs) { Interlocked.Increment(ref Tally.StuckBugs); Interlocked.Increment(ref Tally.StuckBy[(int)_task[i].Duty & 15]); } else Interlocked.Increment(ref Tally.StuckMen); // the war's log reads these
    }

    /// <summary>Move's own stall, for bodies GoTo doesn't watch (bugs and their errands): round on the freer side; after the tries a small bug climbs over the others for a while,
    /// and after that the body rests (squads.stallRest) and starts counting again. A body that got well away from where it began stalling starts again too.</summary>
    private void HeldUp(int i, ref Body b, float ux, float uz)
    {
        if (IsVehicle(i)) return; ref var w = ref WalkOf(i); var s = _d.Squads;
        if (w.Tries == 0 || (b.X - w.GX) * (b.X - w.GX) + (b.Z - w.GZ) * (b.Z - w.GZ) > 36) { w.Tries = 0; w.Flags = 0; w.GX = b.X; w.GZ = b.Z; }
        Count(i, b, false); w.Tries++;
        if (w.Tries <= s.StallTries) { GoRound(i, ref b, ux, uz, w.Tries); return; }
        if (w.Tries == s.StallTries + 1 && b.Side == Side.Bugs && _d.Kinds[b.Kind].Radius < 1 && b.Over <= 0) { b.Over = 3; return; } // a small bug: over the others (the owner likes it)
        Count(i, b, true); w.Rest = _tick + (int)(s.StallRest / Dt); w.Tries = 0; b.Stuck = 0; b.SinceMoved = 0;
    }

    /// <summary>A turn round the crowd for a moment, to the side with fewer bodies and no wall, further and longer each try.</summary>
    private void GoRound(int i, ref Body b, float ux, float uz, int tries)
    {
        var a = _d.Squads.StallTurn * (1 + 0.25f * (tries - 1)); var side = FreerSide(i, b, ux, uz, a); b.Side2 = MathF.Min(1.5f, a) * side; b.Stuck = 0.8f + 0.4f * Math.Min(tries, 4);
    }

    /// <summary>+1 or -1: the side (as Round2 turns) with fewer bodies close ahead and no wall. Reads the hash only.</summary>
    private float FreerSide(int i, in Body b, float ux, float uz, float a)
    {
        const float r = 3.5f; var half = _g.Half; float plus = 0, minus = 0; int x0 = HashAxis(b.X - r, half), x1 = HashAxis(b.X + r, half), z0 = HashAxis(b.Z - r, half), z1 = HashAxis(b.Z + r, half);
        for (var cz = z0; cz <= z1; cz++) for (var cx = x0; cx <= x1;)
        {
            var from = Along(cz, ref cx, x1, out var to);
            for (var e = from; e < to; e++) { ref var n = ref _hashAt[e]; if (n.I == i || n.OnBack || n.Up) continue; /* v0.3.1: a Medbug on a back fills no lane; v0.3.3 (contract; v033-bomber): nor a flyer */ float dx = n.X - b.X, dz = n.Z - b.Z; if (dx * dx + dz * dz > r * r || dx * ux + dz * uz < -0.5f) continue; var across = -dx * uz + dz * ux; if (across > 0.1f) plus += 1 + n.R; else if (across < -0.1f) minus += 1 + n.R; }
        }
        float c = MathF.Cos(a), s = MathF.Sin(a);
        if (_g.Stuck(b.X + (ux * c - uz * s) * 1.8f, b.Z + (ux * s + uz * c) * 1.8f)) plus += 50; if (_g.Stuck(b.X + (ux * c + uz * s) * 1.8f, b.Z + (-ux * s + uz * c) * 1.8f)) minus += 50;
        return plus < minus ? 1 : minus < plus ? -1 : (b.Id & 1) == 0 ? 1 : -1;
    }

    /// <summary>Far from his place in a war, each man keeps his own lane beside the long way (by his place in the squad), so a squad doesn't file into one line and push through one gap.
    /// Only where the lane is open and dry.</summary>
    private void Lane(int i, ref Body b, ref float tx, ref float tz)
    {
        float dx = tx - b.X, dz = tz - b.Z, l = MathF.Sqrt(dx * dx + dz * dz); if (l < 4) return; var lane = ((b.Slot % 9) - 4) * 1.5f; float lx = tx - dz / l * lane, lz = tz + dx / l * lane; if (_g.Clear(b.X, b.Z, lx, lz)) { tx = lx; tz = lz; }
    }
}
