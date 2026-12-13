using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.1.2 (rooms W4, plan B17 3): a squad told into a building with rooms (right click: the enter order, What 2). Not secured: it CLEARS it room by room. The entry team (war.json
// clear.entryTeam: short guns first, then riflemen, the sergeant last, the machine gunner only if nobody else) stacks either side of the doorway, throws a grenade in if one of them has
// one and a bug is heard there, goes in one at a time (clear.entryGap) to the room's slots, each needing his weapon's aimIn before his first shot, fights at a few metres, and when no bug
// has been in the room for clear.clearHold it is cleared; up the ramps to the top. A team that loses half pulls back and the next stacks; under clear.clearLeast able men the squad holds
// what it has. Every room cleared and no bug inside: SECURED (a man hangs our flag on a Warren). Secured (or ours): it HOLDS the windows (clear.windowShare of the men, the rest in rooms
// beside them). Squads told in after the first follow it into cleared rooms. Breaching as a goal: a double right click on a wall with explosives in the squad blows a new doorway there
// and they go in through it. The Hive: a squad with charges told onto its heart throws them on it once it can see the heart's chamber. One thread (from StepGarrison).
public sealed partial class BattleSim
{
    private const byte CNone = 0, CStack = 1, CGrenade = 2, CEnter = 3, CFight = 4, CHold = 5, CLeave = 6, CStop = 7, CBreach = 8, CFlag = 9;
    /// <summary>The place given to a man who waits outside to go in (his walk to the doorway: Approach).</summary>
    private const int Outside = 30000;

    /// <summary>By squad: phase; the room being cleared; where the stack forms (a room, or -1 outside at way in _cExit); the tick the phase began; the next man's turn at the door; a grenade or
    /// charge bursting then (-1 none) and who threw it; the team's size when it went in; told onto the Hive's heart; a wall to breach (model frame); the tick a room has been free of bugs since.</summary>
    private byte[] _cPhase = []; private int[] _cFront = [], _cStage = [], _cExit = [], _cAt = [], _cNext = [], _cBlastAt = [], _cBy = [], _cTeamN = [], _cFree = []; private bool[] _cHeart = [], _cHeartBlast = []; private float[] _cBX = [], _cBZ = [];
    /// <summary>By body: one of his squad's entry team now.</summary>
    private bool[] _cTeam = [];
    [Save.Made("words made from numbers")] private string?[] _cWords = []; [Save.Made("the numbers those words were made for")] private int[] _cWordsOf = [];

    private void SizeClear()
    {
        var n = Infantry; if (_cPhase.Length != n) { Array.Resize(ref _cPhase, n); Array.Resize(ref _cFront, n); Array.Resize(ref _cStage, n); Array.Resize(ref _cExit, n); Array.Resize(ref _cAt, n); Array.Resize(ref _cNext, n); Array.Resize(ref _cBlastAt, n); Array.Resize(ref _cBy, n); Array.Resize(ref _cTeamN, n); Array.Resize(ref _cFree, n); Array.Resize(ref _cHeart, n); Array.Resize(ref _cHeartBlast, n); Array.Resize(ref _cBX, n); Array.Resize(ref _cBZ, n); }
        if (_cWords.Length != n) { _cWords = new string?[n]; _cWordsOf = new int[n]; } // v0310-fix-lift: by themselves: they aren't saved and the others are, so after a load only they are missing
        if (_cTeam.Length != _b.Length) Array.Resize(ref _cTeam, _b.Length);
    }

    private void ClearReset(int k) { if ((uint)k >= (uint)_cPhase.Length) return; _cPhase[k] = CNone; _cFront[k] = _cStage[k] = -1; _cBlastAt[k] = -1; _cHeart[k] = _cHeartBlast[k] = false; _cFree[k] = -1; }

    // ---- The order

    /// <summary>Into a building with rooms (from Enter): every able man waits outside its nearest way in and the squad clears it, or holds it when it is secured. Force (a double right click)
    /// on a wall: breach there first when the squad has explosives. A click on the Hive's heart: charges on it.</summary>
    private void EnterRooms(Squad q, Structure s, Order order, in Told o)
    {
        SizeClear(); SizeRooms(); var rn = RoomsOf(s); var p = rn is null ? null : PlanOf(rn); if (rn is null || p is null) return; var k = q.I;
        if (q.Enter == s.Number && InOrOutside(q, s)) { HeartOrBreach(q, s, rn, p, o); return; }
        if (q.Enter >= 0 && BunkerOf(q) is { } was) Leave(q, was); q.Enter = -1; if (q.Truck >= 0) OffTruck(q);
        var exit = NearestExit(s, p, rn, q.X, q.Z); if (exit < 0) return; var e = ExitOut(s, p, rn, exit);
        _faceAs = Vector2.Normalize(new Vector2(s.X - e.X, s.Z - e.Y) + new Vector2(1e-4f, 0)); try { Send(q, order, e.X, e.Y); } finally { _faceAs = default; }
        q.QueueN = 0; q.Patrols = false; q.Follows = -1; q.Suspended = false; Unpost(q); Log(q.I, true, Side.Humans, Choice.Reinforce, Why.Ordered, s.X, s.Z, -1);
        q.GoX = s.X; q.GoZ = s.Z; q.Enter = s.Number; if (q.I < _enterSlot.Length) _enterSlot[q.I] = s.Slot; Busy(rn); ClearReset(k); _cExit[k] = exit; _cAt[k] = _tick; _cNext[k] = _tick;
        for (var i = q.First; i < q.First + q.Count; i++) { ref var b = ref _b[i]; _cTeam[i] = false; if (!Goes(b) || b.Within >= 0 || _aloneStay && IsAlone(i) /* v0310-fix-lift */) continue; b.Port = Outside; WaitSpot(ref b, s, p, rn, exit, i - q.First, false); }
        _cPhase[k] = Secured(s, rn) || FollowsAnother(q, s) ? CHold : CStack; HeartOrBreach(q, s, rn, p, o);
    }

    /// <summary>One of the squad is inside, or waits outside to go in. Nobody: told in again, it is laid again.</summary>
    private bool InOrOutside(Squad q, Structure s) { for (var i = q.First; i < q.First + q.Count; i++) { ref readonly var b = ref _b[i]; if (b.Port == Outside || b.Where == WhereIs.Room && b.Within == s.Number) return true; } return false; }

    /// <summary>The order's point says more: on the Hive's heart (charges), or a double right click away from every doorway (breach the wall there).</summary>
    private void HeartOrBreach(Squad q, Structure s, RoomsNow rn, RoomPlan p, in Told o)
    {
        var k = q.I; if (p.F.Heart is { } h) { var hw = World(s, h.At[0], h.At[2]); if (Vector2.Distance(hw, new(o.X, o.Z)) < h.Radius + 4 && SquadCharges(q) >= 0) _cHeart[k] = true; }
        if (!o.Force || s.Side == Side.Humans) return; var m = Model(s, o.X, o.Z); Span<int> e = stackalloc int[64]; var n = Exits(p, rn, e); for (var j = 0; j < n; j++) { var at = ExitIn(p, rn, e[j], out _); if (Vector2.Distance(at, m) < 6) return; }
        if (Breacher(q) < 0) return; var len = m.Length(); if (len < 1e-3f) return; var wall = m / len * (p.Radius + 0.4f); _cBX[k] = wall.X; _cBZ[k] = wall.Y; _cPhase[k] = CBreach; _cAt[k] = _tick;
    }

    /// <summary>Squads already clearing it: those told in later follow into cleared rooms and hold their windows.</summary>
    private bool FollowsAnother(Squad q, Structure s) { for (var k = 0; k < Infantry; k++) { var o = _squads[k]; if (o != q && o.Enter == s.Number && (uint)k < (uint)_cPhase.Length && _cPhase[k] is CStack or CGrenade or CEnter or CFight) return true; } return false; }
    /// <summary>Nobody needs to clear it: ours with no bug inside, or a Warren our side secured and no bug has come back.</summary>
    private static bool Secured(Structure s, RoomsNow rn) => rn.BugsIn == 0 && (s.Side == Side.Humans || s.SecuredBy >= 0);

    /// <summary>Where a man who waits outside stands: the entry team either side of the way in, the rest kneeling a few metres out, facing out.</summary>
    private void WaitSpot(ref Body b, Structure s, RoomPlan p, RoomsNow rn, int exit, int n, bool team)
    {
        var e = ExitOut(s, p, rn, exit); var c = new Vector2(s.X, s.Z); var out_ = e - c; out_ = out_.LengthSquared() > 1e-4f ? Vector2.Normalize(out_) : Vector2.UnitY; var side = new Vector2(out_.Y, -out_.X);
        Vector2 at; if (team) at = e + side * ((n & 1) == 0 ? -1.3f : 1.3f) + out_ * (0.2f + n / 2 * 0.9f); else { var a = (n - 4) * 0.7f; at = e + out_ * (4 + n % 3 * 1.6f) + side * MathF.Sin(a) * (3 + n % 4); }
        b.GoX = at.X; b.GoZ = at.Y; b.Pose = team ? BodyPose.Crouch : BodyPose.Crouch;
    }

    // ---- Every tick (one thread, from StepGarrison)

    /// <summary>One squad told into a building with rooms, each tick.</summary>
    private void RoomSquad(Squad q, Structure s)
    {
        SizeClear(); SizeRooms(); var k = q.I; var rn = RoomsOf(s); var p = rn is null ? null : PlanOf(rn); if (rn is null || p is null) { LeaveNow(q, s); return; } Busy(rn);
        if (Standing(q) == 0) { LeaveNow(q, s); return; }
        if (q.GoX != s.X || q.GoZ != s.Z) { if (q.Order == Order.Hold) { q.GoX = s.X; q.GoZ = s.Z; if (_cPhase[k] != CLeave) { _cPhase[k] = CStop; ReleaseTeam(q); } } else if (_cPhase[k] != CLeave) { _cPhase[k] = CLeave; _cAt[k] = _tick; } }
        if (_cBlastAt[k] >= 0 && _tick >= _cBlastAt[k]) Bursts(q, s, rn, p);
        switch (_cPhase[k])
        {
            case CLeave: Leaving(q, s, rn, p); return;
            case CBreach: Breaching(q, s, rn, p); return;
            case CStack: Stacking(q, s, rn, p); break;
            case CGrenade: if (_cBlastAt[k] < 0 && _tick >= _cNext[k]) { _cPhase[k] = CEnter; _cNext[k] = _tick; } break;
            case CEnter: Entering(q, s, rn, p); break;
            case CFight: Fighting(q, s, rn, p); break;
            case CFlag: Flagging(q, s, rn, p); break;
            case CHold or CStop: if (_tick % ISimView.TicksPerSecond == k % ISimView.TicksPerSecond) Holding(q, s, rn, p); break;
            default: _cPhase[k] = Secured(s, rn) ? CHold : CStack; _cFront[k] = -1; break;
        }
        if (_cHeart[k] && rn.Heart > 0) Charges(q, s, rn, p);
    }

    /// <summary>Whether this man is stacked now: one of the entry team at his place beside the doorway, waiting (the picture: Act.Stack). Any thread, reads only.</summary>
    private bool Stacking(Squad q, int i, RoomPlan p, int slot) => (uint)q.I < (uint)_cPhase.Length && _cPhase[q.I] is CStack or CGrenade && (uint)i < (uint)_cTeam.Length && _cTeam[i] && p.SpotRoom[slot] == _cStage[q.I];

    /// <summary>The way into the next room: a room next to one cleared (or behind a way in), the lowest floor first, then the nearest; the stack forms in the cleared room or outside.
    /// None left: secured (a Warren gets its flag first). False: nowhere to go (it holds).</summary>
    private bool Pick(Squad q, Structure s, RoomsNow rn, RoomPlan p)
    {
        var k = q.I; var open = AllRooms(p) & ~rn.Fallen; var left = open & ~rn.Cleared;
        if (left == 0 && rn.BugsIn == 0) { if (s.Side == Side.Bugs && s.SecuredBy < 0) { _cPhase[k] = CFlag; _cAt[k] = _tick; _cFree[k] = -1; } else { _cPhase[k] = CHold; Holding(q, s, rn, p); } ReleaseTeam(q); return true; }
        if (left == 0) left = rn.BugsIn & open;
        int best = -1, stage = -1, exit = -1; var bs = float.MaxValue; var from = _cFront[k] >= 0 ? p.Mid[_cFront[k]] : Model(s, q.X, q.Z);
        for (var r = 0; r < p.N; r++)
        {
            if ((left & 1u << r) == 0) continue; var score = p.FloorOf[r] * 100 + Vector2.Distance(p.Mid[r], from);
            for (var c = 0; c < p.N; c++) if ((rn.Cleared & open & 1u << c) != 0 && p.Link[c * 32 + r] >= 0 && (rn.OursIn & 1u << c) != 0 && score < bs) { bs = score; best = r; stage = c; exit = -1; }
        }
        if (best < 0)
        {
            Span<int> e = stackalloc int[64]; var n = Exits(p, rn, e); var at = Model(s, q.X, q.Z);
            for (var j = 0; j < n; j++) { ExitIn(p, rn, e[j], out var r); if ((left & 1u << r) == 0) continue; var score = p.FloorOf[r] * 100 + Vector2.Distance(ExitIn(p, rn, e[j], out _), at); if (score < bs) { bs = score; best = r; stage = -1; exit = e[j]; } }
            if (best < 0) for (var r = 0; r < p.N && best < 0; r++) if ((left & 1u << r) != 0) for (var c = 0; c < p.N; c++) if ((rn.Cleared & open & 1u << c) != 0 && p.Link[c * 32 + r] >= 0) { best = r; stage = c; break; }
        }
        if (best < 0) { _cPhase[k] = CStop; ReleaseTeam(q); return false; }
        _cFront[k] = best; _cStage[k] = stage; if (exit >= 0) _cExit[k] = exit; _cPhase[k] = CStack; _cAt[k] = _tick; _cFree[k] = -1; PickTeam(q, s, rn, p); return true;
    }

    /// <summary>The entry team: short guns first, then riflemen and the rest, the sergeant last, the machine gunner only if nobody else; as many as clear.entryTeam and the room's free
    /// slots allow. Those inside take places beside the doorway in the stage room; those outside either side of the way in.</summary>
    private void PickTeam(Squad q, Structure s, RoomsNow rn, RoomPlan p)
    {
        var k = q.I; ReleaseTeam(q); var front = _cFront[k]; if (front < 0) return; var free = 0; for (var g = p.First[front]; g < p.First[front + 1]; g++) if (rn.Occ[g] < 0) free++;
        var want = Math.Max(1, Math.Min(Math.Max(1, _d.Clear.EntryTeam), free)); var got = 0; var stage = _cStage[k];
        for (var pass = 0; pass < 4 && got < want; pass++)
            for (var i = q.First; i < q.First + q.Count && got < want; i++)
            {
                ref var b = ref _b[i]; if (!Goes(b) || _cTeam[i]) continue; var inside = b.Where == WhereIs.Room && b.Within == s.Number; if (stage >= 0 ? !inside : inside || b.Port != Outside) continue;
                var rank = b.Role switch { Role.Shortgun => 0, Role.Gunner => 3, Role.Leader => 2, _ => 1 }; if (rank != pass) continue; _cTeam[i] = true; got++;
            }
        _cTeamN[k] = got; if (got == 0) return; var n = 0;
        for (var i = q.First; i < q.First + q.Count; i++)
        {
            if (!_cTeam[i]) continue; ref var b = ref _b[i];
            if (stage < 0) { WaitSpot(ref b, s, p, rn, _cExit[k], n++, true); continue; }
            var link = LinkPoint(p, stage, front); var g = FreeSlot(p, rn, stage, link, RoomPlan.Door, i); if (g >= 0) MoveTo(i, rn, g);
        }
    }

    private void ReleaseTeam(Squad q) { for (var i = q.First; i < q.First + q.Count && i < _cTeam.Length; i++) _cTeam[i] = false; }

    /// <summary>The point where room a meets room b: the doorway, or the foot of the stair on a's side.</summary>
    private static Vector2 LinkPoint(RoomPlan p, int a, int b)
    {
        var d = p.DoorOf(a, b); if (d >= 0) return new(p.F.Doors[d].At[0], p.F.Doors[d].At[2]); var st = p.StairOf(a, b); if (st < 0) return p.Mid[b]; var o = p.F.Stairs[st]; var pt = o.Path[o.A == a ? 0 : 2]; return new(pt[0], pt[2]);
    }

    /// <summary>A free slot of the room nearest to a point, that kind first (or the one he holds there already); -1 none.</summary>
    private static int FreeSlot(RoomPlan p, RoomsNow rn, int room, Vector2 near, byte kind, int who)
    {
        var best = -1; var bs = float.MaxValue; if ((uint)room >= (uint)p.N) return -1;
        for (var g = p.First[room]; g < p.First[room + 1]; g++) { if (rn.Occ[g] >= 0 && rn.Occ[g] != who) continue; var score = Vector2.Distance(p.Spot[g], near) + (p.SpotKind[g] == kind ? 0 : 3) + (p.SpotKind[g] == RoomPlan.Egg ? 4 : 0); if (score < bs) { bs = score; best = g; } }
        return best;
    }

    /// <summary>He is given slot g (his old one freed): he walks there.</summary>
    private void MoveTo(int i, RoomsNow rn, int g)
    {
        ref var b = ref _b[i]; if ((uint)g >= (uint)rn.Occ.Length || rn.Occ[g] >= 0 && rn.Occ[g] != i) return; if ((uint)b.Port < (uint)rn.Occ.Length && rn.Occ[b.Port] == i) rn.Occ[b.Port] = -1; rn.Occ[g] = i; b.Port = g;
    }

    /// <summary>The team gathers beside the doorway (inside: at their slots; outside: either side of the way in). Ready, or tired of waiting: a grenade if the room is heard, else in.</summary>
    private void Stacking(Squad q, Structure s, RoomsNow rn, RoomPlan p)
    {
        var k = q.I; if (_cFront[k] < 0 || (rn.Cleared & 1u << _cFront[k]) != 0 && (rn.BugsIn & 1u << _cFront[k]) == 0) { if (!Pick(q, s, rn, p)) return; }
        if (_cTeamN[k] == 0) { PickTeam(q, s, rn, p); if (_cTeamN[k] == 0) { if (_tick - _cAt[k] > 10 * ISimView.TicksPerSecond) { _cPhase[k] = CStop; } return; } }
        var ready = true; var thrower = -1;
        for (var i = q.First; i < q.First + q.Count; i++)
        {
            if (!_cTeam[i]) continue; ref var b = ref _b[i]; if (!b.Able) continue; if (b.Grenades > 0 && thrower < 0) thrower = i;
            if (_cStage[k] < 0) { if ((b.X - b.GoX) * (b.X - b.GoX) + (b.Z - b.GoZ) * (b.Z - b.GoZ) > 2.6f) ready = false; }
            else if ((uint)b.Port < (uint)p.Slots && Vector2.DistanceSquared(new(b.FloorX, b.FloorZ), p.Spot[b.Port]) > 0.25f) ready = false;
        }
        if (!ready && _tick - _cAt[k] < 14 * ISimView.TicksPerSecond) return;
        var heard = (rn.BugsIn & 1u << _cFront[k]) != 0;
        if (heard && thrower >= 0)
        {
            ref var t = ref _b[thrower]; t.Grenades--; t.Act = Act.Throw; t.ActTime = 0; var mid = World(s, p.Mid[_cFront[k]].X, p.Mid[_cFront[k]].Y); t.Yaw = t.AimYaw = MathF.Atan2(mid.X - t.X, mid.Y - t.Z); Log(thrower, false, Side.Humans, Choice.Grenade, Why.HeardThem, mid.X, mid.Y, -1);
            _cBlastAt[k] = _tick + Math.Max(1, (int)(_d.Grenade.Fuse * ISimView.TicksPerSecond)); _cBy[k] = thrower; _cHeartBlast[k] = false; _cNext[k] = _cBlastAt[k] + (int)(_d.Clear.GrenadeWait * ISimView.TicksPerSecond); _cPhase[k] = CGrenade; return;
        }
        _cPhase[k] = CEnter; _cNext[k] = _tick;
    }

    /// <summary>A grenade or charge thrown earlier bursts now: in the room being cleared, or on the Hive's heart.</summary>
    private void Bursts(Squad q, Structure s, RoomsNow rn, RoomPlan p)
    {
        var k = q.I; _cBlastAt[k] = -1; var by = _cBy[k];
        if (_cHeartBlast[k] && p.HeartRoom >= 0) { _cHeartBlast[k] = false; RoomBlast(s, rn, p.HeartRoom, by, Grenade, 0.2f); HeartHurt(s, rn, St.HeartCharge); return; }
        if (_cFront[k] >= 0) RoomBlast(s, rn, _cFront[k], by, Grenade, 0.2f);
    }

    /// <summary>One at a time, clear.entryGap apart, each team man goes through to a slot of the room (the far corners first), his weapon coming up as he crosses (its aimIn).</summary>
    private void Entering(Squad q, Structure s, RoomsNow rn, RoomPlan p)
    {
        var k = q.I; var front = _cFront[k]; if (front < 0) { Pick(q, s, rn, p); return; } var all = true;
        for (var i = q.First; i < q.First + q.Count; i++)
        {
            if (!_cTeam[i]) continue; ref var b = ref _b[i]; if (!b.Able) continue; var inFront = b.Where == WhereIs.Room && b.Within == s.Number && (uint)b.Port < (uint)p.Slots && p.SpotRoom[b.Port] == front; if (inFront) continue; all = false;
            if (_tick < _cNext[k]) break; var link = _cStage[k] >= 0 ? LinkPoint(p, _cStage[k], front) : ExitIn(p, rn, _cExit[k], out _); var far = p.Mid[front] * 2 - link;
            var g = FreeSlot(p, rn, front, far, RoomPlan.Corner, i); if (g < 0) { _cTeam[i] = false; continue; }
            if (b.Where == WhereIs.Room) { MoveTo(i, rn, g); b.Act = Act.EnterRoom; b.ActTime = 0; b.Cool = MathF.Max(b.Cool, WeaponOf(b).AimIn); }
            else { var e = ExitOut(s, p, rn, _cExit[k]); if ((b.X - e.X) * (b.X - e.X) + (b.Z - e.Y) * (b.Z - e.Y) > 16 && _tick - _cAt[k] < 20 * ISimView.TicksPerSecond) { b.GoX = e.X; b.GoZ = e.Y; break; } GoInRoom(i, s, rn, _cExit[k], g); }
            _cNext[k] = _tick + Math.Max(1, (int)(_d.Clear.EntryGap * ISimView.TicksPerSecond)); break;
        }
        if (all) { _cPhase[k] = CFight; _cAt[k] = _tick; _cFree[k] = -1; }
    }

    /// <summary>The fight in the room: once no bug has been in it for clear.clearHold it is cleared and the rest come up behind; a team that lost half pulls back and the next stacks.</summary>
    private void Fighting(Squad q, Structure s, RoomsNow rn, RoomPlan p)
    {
        var k = q.I; var front = _cFront[k]; if (front < 0) { Pick(q, s, rn, p); return; } int team = 0, able = 0; for (var i = q.First; i < q.First + q.Count; i++) { if (!_b[i].Able) continue; able++; if (_cTeam[i]) team++; }
        if (able < Math.Max(1, _d.Clear.ClearLeast)) { _cPhase[k] = CStop; ReleaseTeam(q); return; }
        if (team * 2 < _cTeamN[k] && (rn.BugsIn & 1u << front) != 0) { PullBack(q, s, rn, p); return; }
        if ((rn.BugsIn & 1u << front) != 0) { _cFree[k] = -1; return; }
        if (_cFree[k] < 0) _cFree[k] = _tick; if (_tick - _cFree[k] < (int)(_d.Clear.ClearHold * ISimView.TicksPerSecond)) return;
        rn.Cleared |= 1u << front; s.Version++; ReleaseTeam(q); ComeUp(q, s, rn, p); Pick(q, s, rn, p);
    }

    /// <summary>The team pulls back to the stage room (or out of the way in), and a new one stacks.</summary>
    private void PullBack(Squad q, Structure s, RoomsNow rn, RoomPlan p)
    {
        var k = q.I; var stage = _cStage[k];
        for (var i = q.First; i < q.First + q.Count; i++)
        {
            if (!_cTeam[i]) continue; ref var b = ref _b[i]; if (!b.Able || b.Where != WhereIs.Room) continue;
            if (stage >= 0) { var g = FreeSlot(p, rn, stage, p.Mid[stage], RoomPlan.Corner, i); if (g >= 0) MoveTo(i, rn, g); } else { var o = ExitOut(s, p, rn, _cExit[k]); OutOfRoom(i, o.X, o.Y); b.Port = Outside; }
        }
        Log(q.I, true, Side.Humans, Choice.PullBack, Why.Losses, s.X, s.Z, -1); ReleaseTeam(q); _cPhase[k] = CStack; _cAt[k] = _tick; _cTeamN[k] = 0;
    }

    /// <summary>The men behind come up into cleared rooms, nearest the front first (those outside in through the way in).</summary>
    private void ComeUp(Squad q, Structure s, RoomsNow rn, RoomPlan p)
    {
        var k = q.I; var front = _cFront[k]; var near = front >= 0 ? p.Mid[front] : Vector2.Zero; var cleared = rn.Cleared & ~rn.Fallen;
        for (var i = q.First; i < q.First + q.Count; i++)
        {
            ref var b = ref _b[i]; if (!Goes(b)) continue; var inside = b.Where == WhereIs.Room && b.Within == s.Number; if (inside && (uint)b.Port < (uint)p.Slots && (cleared & 1u << p.SpotRoom[b.Port]) != 0 && Vector2.Distance(p.Spot[b.Port], near) < 12) continue;
            var g = NearestFree(p, rn, cleared, near, i); if (g < 0) break;
            if (inside) MoveTo(i, rn, g); else if (b.Port == Outside && !RunnerAway(q, i)) { var e = NearestExit(s, p, rn, b.X, b.Z); if (e < 0) continue; ExitIn(p, rn, e, out var er); if ((cleared & 1u << er) == 0) continue; var o = ExitOut(s, p, rn, e); if ((b.X - o.X) * (b.X - o.X) + (b.Z - o.Y) * (b.Z - o.Y) > 16) { b.GoX = o.X; b.GoZ = o.Y; continue; } GoInRoom(i, s, rn, e, g); }
        }
    }

    /// <summary>The free slot in the given rooms nearest a point (not an egg's), or -1.</summary>
    private static int NearestFree(RoomPlan p, RoomsNow rn, uint rooms, Vector2 near, int who)
    {
        var best = -1; var bs = float.MaxValue; for (var g = 0; g < p.Slots; g++) { if (rn.Occ[g] >= 0 && rn.Occ[g] != who || (rooms & 1u << p.SpotRoom[g]) == 0 || p.SpotKind[g] == RoomPlan.Egg) continue; var d = Vector2.Distance(p.Spot[g], near) + p.FloorOf[p.SpotRoom[g]] * 2; if (d < bs) { bs = d; best = g; } } return best;
    }

    /// <summary>Every room clear: a man takes our flag up to the flag point (the top or a window) and hangs it; the Warren is secured (HappeningKind.Secured, BuildingNow.Flag).</summary>
    private void Flagging(Squad q, Structure s, RoomsNow rn, RoomPlan p)
    {
        var k = q.I; if (rn.BugsIn != 0) { Pick(q, s, rn, p); return; }
        if (_cFree[k] < 0)
        {
            var spot = p.F.Flags.Length > 0 ? new Vector2(p.F.Flags[0].At[0], p.F.Flags[0].At[2]) : Vector2.Zero; var best = -1; var bs = float.MaxValue;
            for (var i = q.First; i < q.First + q.Count; i++) { ref readonly var b = ref _b[i]; if (!b.Able || b.Where != WhereIs.Room || b.Within != s.Number) continue; var d = Vector2.Distance(new(b.FloorX, b.FloorZ), spot) + (b.Role == Role.Leader ? -5 : 0); if (d < bs) { bs = d; best = i; } }
            if (best < 0) { Secure(q, s, rn, -1); return; } var top = p.Top & ~rn.Fallen; var g = NearestFree(p, rn, top != 0 ? top : rn.Cleared, spot, best); if (g >= 0) MoveTo(best, rn, g); _cFree[k] = best; _cAt[k] = _tick; return;
        }
        ref var m = ref _b[_cFree[k]]; if (!m.Able || m.Where != WhereIs.Room) { _cFree[k] = -1; return; }
        var there = (uint)m.Port < (uint)p.Slots && Vector2.DistanceSquared(new(m.FloorX, m.FloorZ), p.Spot[m.Port]) < 0.3f; if (!there && _tick - _cAt[k] < 40 * ISimView.TicksPerSecond) { _cAt[k] = there ? _cAt[k] : _cAt[k]; return; }
        if (m.Act != Act.Work) { m.Act = Act.Work; m.ActTime = 0; _cNext[k] = _tick + (int)(2.5f * ISimView.TicksPerSecond); return; } if (_tick < _cNext[k]) return; Secure(q, s, rn, _cFree[k]);
    }

    private void Secure(Squad q, Structure s, RoomsNow rn, int by)
    {
        s.SecuredBy = q.I; s.Version++; rn.Cleared = AllRooms(PlanOf(rn)!) & ~rn.Fallen; _h.Add(new Happening(HappeningKind.Secured, 0, s.Number, q.I, (ushort)s.Kind, s.X, s.Z, 0, default, 0)); Log(q.I, true, Side.Humans, Choice.TakePost, Why.Reached, s.X, s.Z, -1);
        if (by >= 0) Do(ref _b[by], Act.Idle); _cPhase[q.I] = CHold; _cFree[q.I] = -1; Holding(q, s, rn, PlanOf(rn)!); if (s == _w!.Hive && rn.Heart > 0) _cHeart[q.I] |= SquadCharges(q) >= 0;
    }

    // ---- Holding

    /// <summary>Once a second while holding: clear.windowShare of the able men at the windows of cleared rooms, those facing the nearest bugs the squad sees first (else spread round the building
    /// and up its floors), the machine gunner at the widest; the rest wait in rooms beside a manned window and step up when a window man falls. Those still outside come in. A bug back inside:
    /// clear again.</summary>
    private void Holding(Squad q, Structure s, RoomsNow rn, RoomPlan p)
    {
        var k = q.I; if (_cPhase[k] == CHold && rn.BugsIn != 0 && (rn.BugsIn & ~rn.OursIn) != 0 && !FollowsAnother(q, s)) { _cFront[k] = -1; Pick(q, s, rn, p); return; }
        if (q.Fetcher >= 0) RunnerOutOfRooms(q, s, rn, p);
        var cleared = s.Side == Side.Humans ? AllRooms(p) & ~rn.Fallen & ~rn.BugsIn : rn.Cleared & ~rn.Fallen; if (cleared == 0) { if (_cPhase[k] == CHold && !FollowsAnother(q, s)) Pick(q, s, rn, p); return; }
        var able = 0; for (var i = q.First; i < q.First + q.Count; i++) if (Goes(_b[i])) able++; var want = Math.Max(1, (int)MathF.Round(able * Math.Clamp(_d.Clear.WindowShare, 0, 1)));
        // where the trouble is: the nearest bug the squad sees, from the building's middle
        var threat = float.NaN; var td = float.MaxValue; for (var n = 0; n < q.SeenN; n++) { ref readonly var t = ref _s[q.Seen[n]]; if (!t.Alive || t.Inside) continue; var d = (t.X - s.X) * (t.X - s.X) + (t.Z - s.Z) * (t.Z - s.Z); if (d < td) { td = d; threat = MathF.Atan2(t.X - s.X, t.Z - s.Z); } }
        var (sn, cs) = MathF.SinCos(s.Yaw); Span<int> pick = stackalloc int[Math.Min(64, Math.Max(1, p.WinAt.Length))]; var got = 0;
        // windows to man, best first
        Span<float> score = stackalloc float[Math.Min(256, p.WinAt.Length)];
        for (var w = 0; w < score.Length; w++)
        {
            var g = p.WinSlot[w]; var r = p.SpotRoom[g]; var held = rn.Occ[g]; if ((cleared & 1u << r) == 0 || held >= 0 && (held < q.First || held >= q.First + q.Count)) { score[w] = float.MaxValue; continue; }
            var o = p.WinOut[w]; var face = MathF.Atan2(o.X * cs + o.Y * sn, -o.X * sn + o.Y * cs); score[w] = float.IsNaN(threat) ? (w * 7919 % Math.Max(1, p.WinAt.Length)) - p.WinAt[w].Y * 0.3f : MathF.Abs(Angle(face, threat)) * 10 - p.WinAt[w].Y * 0.15f;
        }
        for (; got < pick.Length && got < want; got++) { var best = -1; var bs = float.MaxValue; for (var w = 0; w < score.Length; w++) if (score[w] < bs) { bs = score[w]; best = w; } if (best < 0) break; pick[got] = best; score[best] = float.MaxValue; }
        // the gunner first to the widest, then everyone: a man already at a picked window keeps it
        Span<bool> taken = stackalloc bool[got]; Span<bool> placed = stackalloc bool[q.Count];
        for (var m = 0; m < q.Count; m++) { var i = q.First + m; ref readonly var b = ref _b[i]; if (!Goes(b) || b.Where != WhereIs.Room || b.Within != s.Number || (uint)b.Port >= (uint)p.Slots) continue; for (var j = 0; j < got; j++) if (!taken[j] && p.WinSlot[pick[j]] == b.Port) { taken[j] = true; placed[m] = true; break; } }
        for (var pass = 0; pass < 2; pass++)
            for (var m = 0; m < q.Count; m++)
            {
                var i = q.First + m; ref var b = ref _b[i]; if (placed[m] || !Goes(b) || (pass == 0) != (b.Role == Role.Gunner)) continue; var j = -1; var wide = -1f;
                for (var c = 0; c < got; c++) if (!taken[c] && (j < 0 || pass == 0 && p.WinHalf[pick[c]] > wide)) { j = c; wide = p.WinHalf[pick[c]]; if (pass == 1) break; }
                if (j < 0) break; var g = p.WinSlot[pick[j]]; if (!InOrAt(i, q, s, rn, p, g)) continue; taken[j] = true; placed[m] = true;
            }
        // the rest: beside a manned window (a room next to one), else anywhere cleared
        uint beside = 0; for (var j = 0; j < got; j++) if (taken[j]) { var r = p.SpotRoom[p.WinSlot[pick[j]]]; beside |= p.Sees[r]; } beside &= cleared; if (beside == 0) beside = cleared;
        for (var m = 0; m < q.Count; m++)
        {
            var i = q.First + m; ref readonly var b = ref _b[i]; if (placed[m] || !Goes(b)) continue; var inside = b.Where == WhereIs.Room && b.Within == s.Number;
            if (inside && (uint)b.Port < (uint)p.Slots && (beside & 1u << p.SpotRoom[b.Port]) != 0 && p.SpotWindow[b.Port] < 0) continue; var g = NearestFree(p, rn, beside, p.Mid[Math.Max(0, Math.Min(p.N - 1, (int)BitOps(beside)))], i); if (g < 0) continue; InOrAt(i, q, s, rn, p, g);
        }
    }

    private static int BitOps(uint bits) => System.Numerics.BitOperations.TrailingZeroCount(bits);

    // ---- The runner (B17 3.3: the squad's runner works as for bunkers)

    /// <summary>The squad holds the building (not clearing it): its runner may go for a crate.</summary>
    private bool RoomsHeld(Squad q) => (uint)q.I < (uint)_cPhase.Length && _cPhase[q.I] is CHold or CStop;
    /// <summary>Who runs, lowest first: a man still outside, one waiting in a room, one at a window.</summary>
    private int RoomRunnerRank(in Body b, Structure s) => b.Port == Outside ? 0 : b.Where != WhereIs.Room || b.Within != s.Number || PlanOf(s) is not { } p || (uint)b.Port >= (uint)p.Slots ? 4 : p.SpotWindow[b.Port] < 0 ? 1 : 3;
    /// <summary>The runner, empty-handed with a store in reach: out by the nearest way out for a crate (his slot is given up; he comes back in as one waiting outside, and deals it out).</summary>
    private void RunnerOutOfRooms(Squad q, Structure s, RoomsNow rn, RoomPlan p)
    {
        var i = q.Fetcher; if (i < q.First || i >= q.First + q.Count) return; ref var b = ref _b[i]; if (b.Where != WhereIs.Room || b.Within != s.Number || b.Load != 0 || !b.Able || b.Broken || Besieged(s) || !CanFetch(q)) return;
        var e = NearestExit(s, p, rn, b.X, b.Z); if (e < 0) return; var o = ExitOut(s, p, rn, e); OutOfRoom(i, o.X, o.Y); b.Port = Outside; b.GoX = o.X; b.GoZ = o.Y; b.Reload = 0; Do(ref b, Act.Run);
    }
    /// <summary>The runner, just out without his crate: not back in yet.</summary>
    private bool RunnerAway(Squad q, int i) => i == q.Fetcher && _b[i].Load == 0 && CanFetch(q);

    /// <summary>He takes slot g: walks to it inside, or comes in through the nearest way in (one at a time, clear.entryGap apart). False: not yet.</summary>
    private bool InOrAt(int i, Squad q, Structure s, RoomsNow rn, RoomPlan p, int g)
    {
        ref var b = ref _b[i]; if (rn.Occ[g] >= 0 && rn.Occ[g] != i) return false; if (b.Where == WhereIs.Room && b.Within == s.Number) { if (b.Port != g) MoveTo(i, rn, g); return true; }
        if (b.Port != Outside || RunnerAway(q, i)) return false; var k = q.I; var e = NearestExit(s, p, rn, b.X, b.Z); if (e < 0) return false; var o = ExitOut(s, p, rn, e);
        if ((b.X - o.X) * (b.X - o.X) + (b.Z - o.Y) * (b.Z - o.Y) > 9) { b.GoX = o.X; b.GoZ = o.Y; return false; } if (_tick < _cNext[k]) return false; _cNext[k] = _tick + Math.Max(1, (int)(_d.Clear.EntryGap * ISimView.TicksPerSecond)); GoInRoom(i, s, rn, e, g); DealOut(i); return true; // back with a crate: it goes round inside
    }

    // ---- Leaving

    /// <summary>Any order elsewhere: each man walks out by the nearest way out; after stacks.leaveMost seconds those still inside are put out at once. Then the squad is free.</summary>
    private void Leaving(Squad q, Structure s, RoomsNow rn, RoomPlan p)
    {
        var k = q.I; var late = _tick - _cAt[k] > (int)(MathF.Max(1, St.LeaveMost) * ISimView.TicksPerSecond); var left = 0;
        for (var i = q.First; i < q.First + q.Count; i++)
        {
            ref var b = ref _b[i]; _cTeam[i] = false; if (b.Where != WhereIs.Room || b.Within != s.Number) { if (b.Port == Outside) b.Port = -1; continue; }
            if (!b.Alive) continue; if (b.Down) { var o0 = ExitOut(s, p, rn, NearestExit(s, p, rn, b.X, b.Z) is var e0 and >= 0 ? e0 : 0); OutOfRoom(i, o0.X, o0.Y); continue; } // the wounded are carried out with them
            var e = _rmGo[i] <= -2 ? -2 - _rmGo[i] : NearestExit(s, p, rn, b.X, b.Z); if (e < 0) e = 0; _rmGo[i] = -2 - e; var at = ExitIn(p, rn, e, out var er);
            if (late || b.Room - 1 == er && _rmWay[i] == 0 && Vector2.DistanceSquared(new(b.FloorX, b.FloorZ), at) < 0.5f) { var o = ExitOut(s, p, rn, e); OutOfRoom(i, o.X, o.Y); Do(ref b, Act.Run); continue; }
            left++;
        }
        if (left == 0) { q.Enter = -1; if (q.I < _enterSlot.Length) _enterSlot[q.I] = -1; Unwalk(q); ClearReset(k); }
    }

    /// <summary>Out at once: every man of the squad inside is put out at the nearest way out (another order took them, the squad is gone, the building fell).</summary>
    private void LeaveNow(Squad q, Structure s)
    {
        SizeClear(); var rn = (uint)s.Slot < (uint)_rooms.Length ? _rooms[s.Slot] : null; var p = rn is null ? null : PlanOf(rn);
        for (var i = q.First; i < q.First + q.Count; i++)
        {
            ref var b = ref _b[i]; if ((uint)i < (uint)_cTeam.Length) _cTeam[i] = false; if (b.Where == WhereIs.Room && b.Within == s.Number) { var o = rn is not null && p is not null ? ExitOut(s, p, rn, NearestExit(s, p, rn, b.X, b.Z) is var e and >= 0 ? e : 0) : new Vector2(s.X, s.Z); OutOfRoom(i, o.X, o.Y); if (b.Alive && !b.Down) Do(ref b, Act.Idle); }
            else if (b.Port == Outside) b.Port = -1;
        }
        q.Enter = -1; if (q.I < _enterSlot.Length) _enterSlot[q.I] = -1; Unwalk(q); ClearReset(q.I);
    }

    // ---- Breaching as a goal

    /// <summary>Who in the squad can blow a wall: the engineer with charges, else a launcher with rockets; -1 nobody.</summary>
    private int Breacher(Squad q)
    {
        var r = -1; for (var i = q.First; i < q.First + q.Count; i++) { ref readonly var b = ref _b[i]; if (!Goes(b) || b.Mounds <= 0) continue; if (b.Role == Role.Engineer) return i; if (b.Role == Role.Launcher && r < 0) r = i; } return r;
    }
    /// <summary>The engineer of the squad who carries charges, or -1.</summary>
    private int SquadCharges(Squad q) { for (var i = q.First; i < q.First + q.Count; i++) { ref readonly var b = ref _b[i]; if (Goes(b) && b.Role == Role.Engineer && b.Mounds > 0) return i; } return -1; }

    /// <summary>The breacher goes to the wall, sets his charge (or puts a rocket into it from close by) and it blows a doorway (stacks.chargeWall against the wall): then in through it.
    /// The rest wait well back. Nothing to blow it with: in by the nearest way in.</summary>
    private void Breaching(Squad q, Structure s, RoomsNow rn, RoomPlan p)
    {
        var k = q.I; var by = Breacher(q); if (by < 0 && _cBlastAt[k] < 0) { _cPhase[k] = CStack; _cFront[k] = -1; return; }
        var wall = World(s, _cBX[k], _cBZ[k]); var out_ = Vector2.Normalize(wall - new Vector2(s.X, s.Z) + new Vector2(1e-4f, 0)); var stand = wall + out_ * 1.2f;
        for (var i = q.First; i < q.First + q.Count; i++) { ref var b = ref _b[i]; if (!Goes(b) || b.Port != Outside) continue; if (i == by) { b.GoX = stand.X; b.GoZ = stand.Y; continue; } var a = (i - q.First) * 0.8f; var at = wall + out_ * (9 + (i - q.First) % 3 * 1.5f) + new Vector2(out_.Y, -out_.X) * MathF.Sin(a) * 4; b.GoX = at.X; b.GoZ = at.Y; }
        if (_cBlastAt[k] >= 0) { if (_tick < _cBlastAt[k]) return; _cBlastAt[k] = -1; var was = rn.Breach; HurtWall(s.Slot, MathF.Max(St.ChargeWall, St.BreachHit), wall.X, wall.Y, 99, _cBy[k], 0.1f); Breached(s, MathF.Max(St.ChargeWall, St.BreachHit), wall.X, wall.Y, 0.1f);
            _h.Add(new Happening(HappeningKind.Blast, 0.1f, (uint)_cBy[k] < (uint)_b.Length ? _b[_cBy[k]].Id : -1, -1, (ushort)Rocket, wall.X, wall.Y, rn.Foot + 1, Vector3.UnitY, 2)); Tally.Blasts++;
            var fresh = rn.Breach & ~was; if (fresh == 0) fresh = rn.Breach; if (fresh == 0 || !s.Stands) { _cPhase[k] = CStack; _cFront[k] = -1; return; } var room = BitOps(fresh); _cExit[k] = 32 + room; _cFront[k] = room; _cStage[k] = -1; _cPhase[k] = CStack; _cAt[k] = _tick; PickTeam(q, s, rn, p); return; }
        if (by < 0) return; ref var m = ref _b[by]; if ((m.X - stand.X) * (m.X - stand.X) + (m.Z - stand.Y) * (m.Z - stand.Y) > 4 && _tick - _cAt[k] < 60 * ISimView.TicksPerSecond) return;
        m.Mounds--; m.Act = Act.Throw; m.ActTime = 0; m.Yaw = m.AimYaw = MathF.Atan2(wall.X - m.X, wall.Y - m.Z); _cBy[k] = by; _cBlastAt[k] = _tick + (m.Role == Role.Engineer ? 3 : 1) * ISimView.TicksPerSecond; Log(by, false, Side.Humans, Choice.Drop, Why.Breach, wall.X, wall.Y, -1);
        // he steps back from his charge
        var back = wall + out_ * 7; m.GoX = back.X; m.GoZ = back.Y;
    }

    // ---- The Hive's heart

    /// <summary>Told onto the heart with charges: once one of ours sees its chamber, the engineer throws a charge on it (stacks.heartCharge each) every few seconds until he has none.</summary>
    private void Charges(Squad q, Structure s, RoomsNow rn, RoomPlan p)
    {
        var k = q.I; if (p.HeartRoom < 0 || _cBlastAt[k] >= 0 || (rn.Seen & 1u << p.HeartRoom) == 0) return; var by = SquadCharges(q); if (by < 0) { _cHeart[k] = false; return; } ref var m = ref _b[by];
        if (m.Where != WhereIs.Room || m.Within != s.Number || (uint)(m.Room - 1) >= (uint)p.N || (p.Sees[m.Room - 1] & 1u << p.HeartRoom) == 0) { var g = NearestFree(p, rn, rn.Cleared & p.Sees[p.HeartRoom] & ~(1u << p.HeartRoom), p.Mid[p.HeartRoom], by); if (g >= 0 && m.Where == WhereIs.Room && m.Within == s.Number) MoveTo(by, rn, g); return; }
        if (m.Act == Act.Throw && m.ActTime < 1.5f) return; var h = p.F.Heart!; var hw = World(s, h.At[0], h.At[2]); m.Mounds--; m.Act = Act.Throw; m.ActTime = 0; m.Yaw = m.AimYaw = MathF.Atan2(hw.X - m.X, hw.Y - m.Z);
        _cBy[k] = by; _cHeartBlast[k] = true; _cBlastAt[k] = _tick + (int)(1.5f * ISimView.TicksPerSecond); Log(by, false, Side.Humans, Choice.Drop, Why.Dangerous, hw.X, hw.Y, -1);
    }

    // ---- For the player

    /// <summary>The squad's state in words while told into a building with rooms ("Clearing 3 of 12", "Holding the windows", "Getting out"); null: not in one (a bunker says its own).
    /// The words are made only when the numbers change.</summary>
    private string? RoomsDoing(Squad q)
    {
        var k = q.I; if (_w is null || (uint)k >= (uint)_cPhase.Length || q.Enter < 0 || BunkerOf(q) is not { } s || (uint)s.Slot >= (uint)_rooms.Length || _rooms[s.Slot] is not { } rn || rn.Number != s.Number || PlanOf(rn) is not { } p) return null;
        var phase = _cPhase[k]; var all = p.N - System.Numerics.BitOperations.PopCount(rn.Fallen); var done = System.Numerics.BitOperations.PopCount(rn.Cleared & ~rn.Fallen);
        var key = phase is CHold or CStop or CLeave or CBreach or CFlag ? phase * 100000 : 1 + done * 100 + all; SizeClear(); /* the window may ask before the first tick */ if (_cWords[k] is { } said && _cWordsOf[k] == key) return said;
        _cWordsOf[k] = key; return _cWords[k] = phase switch { CHold => "Holding the windows", CStop => "Holding", CLeave => "Getting out", CBreach => "Breaching", CFlag => "Hanging the flag", _ => $"Clearing {done} of {all}" };
    }

    /// <summary>The squad's eye while in a building with rooms: at its highest manned window, pushed out past the wall (bugs keep masks of eyes; an eye inside solid walls sees nothing);
    /// with nobody at a window but men waiting outside, among them. False: as usual.</summary>
    private bool RoomEyeOf(Squad q, out Vector3 eye)
    {
        eye = default; if (q.Enter < 0 || BunkerOf(q) is not { } s || (uint)s.Slot >= (uint)_rooms.Length || _rooms[s.Slot] is not { } rn || rn.Number != s.Number || PlanOf(rn) is not { } p) return false;
        var best = -1; float x = 0, z = 0; var outside = 0;
        for (var i = q.First; i < q.First + q.Count; i++)
        {
            ref readonly var b = ref _b[i]; if (!b.Able) continue; if (b.Where != WhereIs.Room) { x += b.X; z += b.Z; outside++; continue; } if (b.Within != s.Number || (uint)b.Port >= (uint)p.Slots) continue;
            var w = p.SpotWindow[b.Port]; if (w >= 0 && (best < 0 || p.WinAt[w].Y > p.WinAt[best].Y)) best = w;
        }
        if (best >= 0) { var o = World(s, p.WinAt[best].X + p.WinOut[best].X * PortOut, p.WinAt[best].Z + p.WinOut[best].Y * PortOut); eye = new(o.X, rn.Foot + p.WinAt[best].Y + 0.4f, o.Y); return true; }
        if (outside > 0) { x /= outside; z /= outside; eye = new(x, _g.Walk(x, z) + 1.4f, z); return true; } return false;
    }

    /// <summary>What the cursor says about a building with rooms (CanEnter): how many fit (its free slots), its rooms and windows.</summary>
    private EnterGuess RoomGuess(Squad q, Structure s, int able)
    {
        var p = PlanOf(s); if (p is null) return new(false, 0, "No room inside"); if (s.Built < 1) return new(false, 0, "Being built"); var rn = (uint)s.Slot < (uint)_rooms.Length && _rooms[s.Slot] is { } r && r.Number == s.Number ? r : null;
        var free = 0; if (rn is null) free = p.Slots; else for (var g = 0; g < p.Slots; g++) if (rn.Occ[g] < 0 || Ours(q, rn.Occ[g])) free++;
        if (free == 0) return new(false, 0, "Full", false, p.N, p.WinAt.Length); return new(true, Math.Min(free, able), "", false, p.N, p.WinAt.Length);
    }

    /// <summary>The ghosts of the order: the men where they wait outside the nearest way in.</summary>
    private bool RoomPosts(Squad q, Structure s, Span<PostGuess> into, out int n)
    {
        n = 0; var p = PlanOf(s); if (p is null || p.Outer.Length == 0) return false; var e = World(s, p.OuterOut[0].X, p.OuterOut[0].Y); var bd = float.MaxValue;
        for (var k = 0; k < p.Outer.Length; k++) { var o = World(s, p.OuterOut[k].X, p.OuterOut[k].Y); var d = (o.X - q.X) * (o.X - q.X) + (o.Y - q.Z) * (o.Y - q.Z); if (d < bd) { bd = d; e = o; } }
        var c = new Vector2(s.X, s.Z); var out_ = e - c; out_ = out_.LengthSquared() > 1e-4f ? Vector2.Normalize(out_) : Vector2.UnitY; var side = new Vector2(out_.Y, -out_.X); var yaw = MathF.Atan2(-out_.X, -out_.Y);
        for (var m = 0; m < q.Count && n < into.Length; m++) { ref readonly var b = ref _b[q.First + m]; if (!b.Able) continue; var at = e + out_ * (1.5f + n / 4 * 1.2f) + side * ((n % 4) - 1.5f) * 1.1f; into[n++] = new PostGuess(b.Id, at.X, at.Y, yaw, 1, Act.Stack, false, CoverLevel.Low); }
        return true;
    }
}
