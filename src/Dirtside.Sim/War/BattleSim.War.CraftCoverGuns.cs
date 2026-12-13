using System.Numerics;

namespace Dirtside.Sim.Battle;

// v0.3.10 (v0310-cover, issue 81): what a Billygoat does over its circle. Only at bugs inside it, only while the circle is within the chin gun's reach, and nothing at all while it breaks away from a dart.
// - Its crew look round every cover.look s and choose for all three at once: the chin gun, the door gun, the rockets. From the air they see no bug under trees, in smoke, behind a hill or in a hole, and by night only as far as a
//   man does or where light falls. Nobody fires at a bug with one of ours within cover.ours metres of it (rockets: rocketClear, also where it will be when they arrive), standing or lying, or an aircraft of ours on the ground.
// - The chin gun turns and dips on its ball, with the aircraft's lean: 110 degrees to each side, 75 down. Its 30 mm rounds and its rockets are a Sparrow's: they leave by CraftRound and CraftRocketAway and land by CraftLands (strike's, BattleSim.War.CraftLoads.cs).
// - One man serves the door guns: he goes to the side where there is something, which takes him cover.doorSwap s. It is the squads' own machine gun; so many of its rounds take one of the chin gun's (doorShare).
// - Rockets only for armour (Shield, Tunnel, Hill and Rocket bugs). The tubes are fixed: it stops, turns its nose to the bug, and a pair leaves.
// - By night its lamp lights the ground where the chin gun points; by day its crew see the whole circle. Neither lifts any other fog.
// - Its wind: a cloud of smoke or gas under it is gone in cover.blows s.
// One thread (StepWar). Nothing is made while the war runs.
public sealed partial class BattleSim
{
    // The model's places (assets/models/billygoat.vehicle.json), metres from its middle: ahead, to its left, up; and how far its guns turn and lift there (moving: turret, gun, door_turn_l, door_gun_l; how high the door gun may: gun_limits,
    // with the fans tilted as they are on its rounds). They go with the model, so they are no settings.
    private const float ChinAhead = 3.72f, ChinUp = -1.0f, ChinLong = 1.44f, ChinSide = 110 * SkyDeg, ChinDown = -75 * SkyDeg, ChinLift = 12 * SkyDeg, DoorAhead = 0.78f, DoorAside = 0.56f, DoorUp = 0.1f, DoorLong = 1.12f,
        DoorFore = 30 * SkyDeg, DoorAft = 125 * SkyDeg, DoorDown = -60 * SkyDeg, DoorLift = -10 * SkyDeg, TubeAhead = 0.87f, TubeAside = 0.7f, TubeUp = 1.5f;
    // How the guns hang when there is nothing to aim at (radians up from level): a pose, as the model's "rest".
    private const float ChinRest = -0.1f, DoorRest = -0.2f;
    /// <summary>An aircraft's hull round its middle, as a share of its length: the same as BlastCraft measures from (BattleSim.War.Craft.cs).</summary>
    private const float HullShare = 0.4f;
    /// <summary>The places looked at between where a bug is and where it will be, at most: sums, nothing the player sees.</summary>
    private const int LooksAlong = 12;
    /// <summary>The way the gun wanders over its circle: so much faster one way than the other, so that it never draws the same line twice. A shape, no speed (that is cover.search).</summary>
    private const float Wanders = 1.31f;

    /// <summary>The aircraft's own axes as it lies in the air: ahead, to its left, up. As the picture turns it: it rolls to its right, then raises its nose, then turns.</summary>
    private static void CraftAxes(in CraftSlot c, out Vector3 ahead, out Vector3 left, out Vector3 up)
    {
        var (sy, cy) = MathF.SinCos(c.Yaw); var (sn, cn) = MathF.SinCos(c.Nose); var (sr, cr) = MathF.SinCos(c.Roll); ahead = new(sy * cn, sn, cy * cn); var l = new Vector3(cy, 0, -sy); var u = new Vector3(-sy * sn, cn, -cy * sn); left = l * cr + u * sr; up = u * cr - l * sr;
    }

    private void CoverGuns(int k, ref CraftSlot c, ref CoverSlot v)
    {
        v.Cool = MathF.Max(-Dt, v.Cool - Dt); v.Pause = MathF.Max(0, v.Pause - Dt); v.DoorCool = MathF.Max(-Dt, v.DoorCool - Dt); v.DoorPause = MathF.Max(0, v.DoorPause - Dt); v.Wait = MathF.Max(0, v.Wait - Dt); v.DoorSwap = MathF.Max(0, v.DoorSwap - Dt);
        var hand = InHand(c); var fires = v.Near && c.Breaks == 0; if (!v.Near) { v.Mark1 = v.Door1 = v.Hard1 = 0; v.Faces = 0; v.Burst = v.DoorBurst = 0; } else if ((_tick + k) % Math.Max(1, (int)(Cv.Look * ISimView.TicksPerSecond)) == 0) CoverLooks(c, ref v);
        CraftAxes(c, out var ahead, out var left, out var up); var by = (uint)(v.By1 - 1) < (uint)FirstBug && _b[v.By1 - 1] is { Alive: true, Gone: false, Side: Side.Humans } ? v.By1 - 1 : -1; // -1: no man stands behind it: it wakes the nest, and the bugs learn nobody's place from it (never 0: body 0 is a man)
        if (hand) HandGun(k, ref c, ref v, ahead, left, up, by); else ChinGun(k, ref c, ref v, ahead, left, up, by, fires);
        DoorGun(ref c, ref v, ahead, left, up, by, fires); if (v.Near) Pods(k, ref c, ref v, ahead, left, up, by, fires); c.Firing = v.FiredAt > 0 && _tick + 1 - v.FiredAt < MathF.Max(1, Cv.Shows * ISimView.TicksPerSecond); if (c.Doing is CraftDoing.Circling or CraftDoing.Attacking) c.Doing = c.Firing ? CraftDoing.Attacking : CraftDoing.Circling;
    }

    /// <summary>The bug chosen before is still that one, alive and in the open.</summary>
    private bool Marked(int at1, int id) => at1 > 0 && (uint)(at1 - 1) < (uint)_b.Length && _b[at1 - 1].Id == id && CoverSeesAt(at1 - 1);
    private bool CoverSeesAt(int i) { ref readonly var s = ref _s[i]; ref readonly var b = ref _b[i]; return s.Alive && !s.Gone && !s.Inside && b.Side == Side.Bugs && b.Act != Act.Dead && b.Where == 0 && !Rises(b) && !Flies(i); }

    /// <summary>One of ours is within so far of x, z: a man, standing or lying, a vehicle, or an aircraft on the ground or low over its ropes, men on them (no body: measured from its hull, as BlastCraft does).</summary>
    private bool OursAt(float x, float z, float reach)
    {
        if (Closest(x, z, reach, Side.Humans, false) >= 0) return true; for (var k = 0; k < _craft.Length; k++) { ref readonly var c = ref _craft[k]; if (c.Number != 0 && (!Aloft(c) || c.Doing == CraftDoing.Ropes) && Dist(c.X, c.Z, x, z) - CraftKindOf(c).Long * HullShare < reach) return true; } return false;
    }
    private float OursClear => MathF.Max(0.1f, Cv.Ours);
    /// <summary>A rocket that arrives at bug i in t seconds bursts nowhere near ours: not where the bug is now, not where it will be, nor between.</summary>
    private bool RocketMay(int i, float t)
    {
        ref readonly var s = ref _s[i]; var clear = MathF.Max(OursClear, Cv.RocketClear); float gx = s.VX * t, gz = s.VZ * t; var n = Math.Clamp(1 + (int)(MathF.Sqrt(gx * gx + gz * gz) / MathF.Max(2, clear / 2)), 1, LooksAlong); for (var j = 0; j <= n; j++) if (OursAt(s.X + gx * j / n, s.Z + gz * j / n, clear)) return false; return true;
    }

    // ---- What its crew choose

    private void CoverLooks(in CraftSlot c, ref CoverSlot v)
    {
        var man = v.Squad1 > 0 && _squads[v.Squad1 - 1] is { Leader: >= 0 } q && (uint)q.Leader < (uint)FirstBug && _b[q.Leader].Able && _b[q.Leader].Where != WhereIs.Aircraft /* v0310-lift: not one who flies: the bugs would look for them far off */ ? q.Leader : Closest(v.X, v.Z, v.Round + Cv.MenNear, Side.Humans, true); v.By1 = man + 1; // whose its hits are: the men under it
        if (!Marked(v.Mark1, v.MarkId) || Dist(_s[v.Mark1 - 1].X, _s[v.Mark1 - 1].Z, v.X, v.Z) > v.Round) v.Mark1 = 0; if (!Marked(v.Door1, v.DoorId) || Dist(_s[v.Door1 - 1].X, _s[v.Door1 - 1].Z, v.X, v.Z) > v.Round) v.Door1 = 0;
        int a1 = -1, a2 = -1, a3 = -1, d1 = -1, d2 = -1, h1 = -1, h2 = -1; float s1 = 1e9f, s2 = 1e9f, s3 = 1e9f, t1 = 1e9f, t2 = 1e9f, u1 = 1e9f, u2 = 1e9f;
        for (var n = 0; n < _houses.Length; n++)
        {
            var h = _houses[n]; if (h.Used == 0 || n < _box.Length && _box[n].Far(v.X, v.Z, v.Round)) continue;
            for (var i = h.First; i < h.First + h.Used; i++)
            {
                ref readonly var s = ref _s[i]; if (!s.Alive) continue; var mid = Dist(s.X, s.Z, v.X, v.Z); if (mid > v.Round || !CoverSeesAt(i) || OursAt(s.X, s.Z, OursClear) || InCloud(s.X, s.Z) || TreesHide(s.X, s.Z)) continue;
                var d = Dist(c.X, c.Z, s.X, s.Z); if (d > Cv.Reach || _dark >= Cv.Dark && !NightSees(d, _d.Kinds[Rifleman].Sight, s.X, s.Z)) continue; var turn = Angle(c.Yaw, MathF.Atan2(s.X - c.X, s.Z - c.Z)); var big = s.Kind is Shoveller or BierKind || s.Kind == VergerKind || s.Kind == SnufferKind;
                var score = mid + d * Cv.PickFar - (s.Kind == SnufferKind ? Cv.PickRocket : big ? Cv.PickBig : 0) - (i == v.Mark1 - 1 ? Cv.PickSame : 0) + MathF.Abs(turn) * Cv.PickTurn; // those that are nearest to the men under it first
                if (MathF.Abs(turn) < ChinSide) { if (score < s1) { s3 = s2; a3 = a2; s2 = s1; a2 = a1; s1 = score; a1 = i; } else if (score < s2) { s3 = s2; a3 = a2; s2 = score; a2 = i; } else if (score < s3) { s3 = score; a3 = i; } }
                if (d <= Cv.DoorReach && MathF.Abs(turn) is > DoorFore and < DoorAft && !big) { var at = mid + (v.DoorSide != 0 && (turn > 0 ? 1 : -1) != v.DoorSide ? Cv.PickSwap : 0) - (i == v.Door1 - 1 ? Cv.PickSame : 0); if (at < t1) { t2 = t1; d2 = d1; t1 = at; d1 = i; } else if (at < t2) { t2 = at; d2 = i; } }
                if (big && c.Rockets > 0 && d >= Cv.RocketLeast && RocketMay(i, SalvoMotor.TimeTo(d))) { var at = d - (s.Kind == SnufferKind ? Cv.PodsRocket : 0) - (i == v.Hard1 - 1 ? Cv.PodsSame : 0); if (at < u1) { u2 = u1; h2 = h1; u1 = at; h1 = i; } else if (at < u2) { u2 = at; h2 = i; } }
            }
        }
        var mark = InLine(c, a1) ? a1 : InLine(c, a2) ? a2 : InLine(c, a3) ? a3 : -1; v.Mark1 = mark + 1; v.MarkId = mark < 0 ? 0 : _b[mark].Id; var door = InLine(c, d1) ? d1 : InLine(c, d2) ? d2 : -1; v.Door1 = door + 1; v.DoorId = door < 0 ? 0 : _b[door].Id;
        var hard = InLine(c, h1) ? h1 : InLine(c, h2) ? h2 : -1; v.Hard1 = hard + 1; v.HardId = hard < 0 ? 0 : _b[hard].Id;
    }
    /// <summary>Nothing but air lies between the aircraft and bug i.</summary>
    private bool InLine(in CraftSlot c, int i) => i >= 0 && _g.Clear(c.X, c.Y + ChinUp, c.Z, _s[i].X, (_s[i].Foot + _s[i].Head) * 0.5f, _s[i].Z);
    /// <summary>x, z lies in a cloud of smoke: from above nobody sees in.</summary>
    private bool InCloud(float x, float z) { if (_cloudN == 0) return false; var now = _tick * Dt; for (var n = 0; n < _cloudN; n++) { ref readonly var q = ref _clouds[n]; if (q.Kind == 0 && q.Until > now && (q.X - x) * (q.X - x) + (q.Z - z) * (q.Z - z) < q.R * q.R) return true; } return false; }

    // ---- The chin gun

    private void ChinGun(int k, ref CraftSlot c, ref CoverSlot v, Vector3 ahead, Vector3 left, Vector3 up, int by, bool fires)
    {
        var pivot = new Vector3(c.X, c.Y, c.Z) + ahead * ChinAhead + up * ChinUp; Vector3 at; var has = v.Near && Marked(v.Mark1, v.MarkId);
        if (has) { ref readonly var s = ref _s[v.Mark1 - 1]; var y = (s.Foot + s.Head) * 0.5f; var t = Vector3.Distance(pivot, new(s.X, y, s.Z)) / MathF.Max(50, _d.Strike.CannonSpeed) /* as CraftRound flies it */; at = new(s.X + s.VX * t, y, s.Z + s.VZ * t); }
        else if (v.Near) { var t = _tick * Dt * Cv.Search + k; float x = v.X + MathF.Sin(t) * v.Round * Cv.SearchWide, z = v.Z + MathF.Cos(t * Wanders) * v.Round * Cv.SearchWide; at = new(x, _g.Drawn(x, z), z); } // nothing yet: it searches its circle, the lamp with it
        else { ChinTurns(ref c, 0, ChinRest); return; }
        var laid = ChinLays(ref c, at - pivot, ahead, left, up, out var dir); if (!has || !fires || !laid || c.Rounds <= 0 || v.Cool > 0.001f || v.Pause > 0) return; if (v.Burst <= 0) v.Burst = Math.Max(1, Cv.Burst);
        if (!ChinFires(k, ref c, ref v, pivot, dir, by)) { v.Mark1 = 0; v.Burst = 0; v.Pause = Cv.Held; return; } if (--v.Burst <= 0) v.Pause = MathF.Max(0, Cv.Pause);
    }

    /// <summary>The gun turns toward this way at its rate, as far as its ball lets it. True: it lies on it. dir: the way it lies now.</summary>
    private bool ChinLays(ref CraftSlot c, Vector3 way, Vector3 ahead, Vector3 left, Vector3 up, out Vector3 dir)
    {
        float f = Vector3.Dot(way, ahead), l = Vector3.Dot(way, left), u = Vector3.Dot(way, up); float yaw = MathF.Atan2(l, f), pitch = MathF.Atan2(u, MathF.Sqrt(f * f + l * l)); ChinTurns(ref c, yaw, pitch); dir = FromNose(c.GunYaw, c.GunPitch, ahead, left, up);
        return MathF.Abs(yaw - c.GunYaw) < Cv.Laid * SkyDeg && MathF.Abs(pitch - c.GunPitch) < Cv.Laid * SkyDeg;
    }
    private void ChinTurns(ref CraftSlot c, float yaw, float pitch)
    {
        var step = MathF.Max(1, Cv.GunTurn) * SkyDeg * Dt; c.GunYaw = Math.Clamp(c.GunYaw + Math.Clamp(Math.Clamp(yaw, -ChinSide, ChinSide) - c.GunYaw, -step, step), -ChinSide, ChinSide); c.GunPitch = Math.Clamp(c.GunPitch + Math.Clamp(Math.Clamp(pitch, ChinDown, ChinLift) - c.GunPitch, -step, step), ChinDown, ChinLift);
    }
    private static Vector3 FromNose(float yaw, float pitch, Vector3 ahead, Vector3 left, Vector3 up) { var (sy, cy) = MathF.SinCos(yaw); var (sp, cp) = MathF.SinCos(pitch); return ahead * (cp * cy) + left * (cp * sy) + up * sp; }

    /// <summary>One round of the chin gun leaves along dir, a little loose. It lands on the first thing it meets: a bug, a wall, the ground. False: it would land within cover.ours metres of one of ours, or past its reach.</summary>
    private bool ChinFires(int k, ref CraftSlot c, ref CoverSlot v, Vector3 pivot, Vector3 dir, int by)
    {
        var loose = MathF.Max(0, Cv.Loose) * SkyDeg; var aside = Vector3.Normalize(Vector3.Cross(dir, MathF.Abs(dir.Y) > 0.95f ? Vector3.UnitX : Vector3.UnitY)); dir = Vector3.Normalize(dir + aside * (Bell(ref _dice) * loose) + Vector3.Cross(aside, dir) * (Bell(ref _dice) * loose)); var muzzle = pivot + dir * ChinLong;
        if (!ChinLands(muzzle, dir, by, out var far)) return false;
        float x = muzzle.X + dir.X * far, z = muzzle.Z + dir.Z * far; CraftRound(k, muzzle, x, z, by); Fought(x, z); c.Rounds--; v.Cool += 1 / MathF.Max(0.5f, Cv.Rate); /* what is over a tick is kept, or it would fire slower than it says */ v.FiredAt = (int)_tick + 1; return true;
    }
    /// <summary>Its rounds fly on past its reach, so far (m).</summary>
    private float ChinMost => Cv.Reach * MathF.Max(1, Cv.Farther);
    /// <summary>How far a round along dir flies before it meets something. False: nothing within reach, or one of ours is too near there.</summary>
    private bool ChinLands(Vector3 muzzle, Vector3 dir, int by, out float far)
    {
        var most = ChinMost; far = _g.Strike(muzzle.X, muzzle.Y, muzzle.Z, dir, most); if (far >= most) return false; var hit = Meets(Math.Max(0, by), muzzle.X, muzzle.Y, muzzle.Z, dir, far, ref far, -1, 0); if (hit >= 0 && _s[hit].Side == Side.Humans) return false;
        return !OursAt(muzzle.X + dir.X * far, muzzle.Z + dir.Z * far, OursClear);
    }

    // ---- The door gun

    private void DoorGun(ref CraftSlot c, ref CoverSlot v, Vector3 ahead, Vector3 left, Vector3 up, int by, bool fires)
    {
        var rest = (v.DoorSide == 0 ? 1 : v.DoorSide) * MathF.PI / 2; var w = _d.Gun; if (!Marked(v.Door1, v.DoorId)) { DoorTurns(ref v, rest, DoorRest); return; } ref readonly var s = ref _s[v.Door1 - 1];
        var side = Angle(c.Yaw, MathF.Atan2(s.X - c.X, s.Z - c.Z)) > 0 ? 1 : -1; if (side != v.DoorSide) { if (v.DoorSide != 0) v.DoorSwap = MathF.Max(0.1f, Cv.DoorSwap); v.DoorSide = side; v.DoorYaw = side * MathF.PI / 2; v.DoorPitch = DoorRest; v.DoorBurst = 0; } if (v.DoorSwap > 0) return; // he takes the other gun
        var pivot = new Vector3(c.X, c.Y, c.Z) + ahead * DoorAhead + left * (DoorAside * side) + up * DoorUp; var y = (s.Foot + s.Head) * 0.5f; var speed = BoltSpeed(w); var t = Vector3.Distance(pivot, new(s.X, y, s.Z)) / speed; var way = new Vector3(s.X + s.VX * t, y, s.Z + s.VZ * t) - pivot;
        float f = Vector3.Dot(way, ahead), l = Vector3.Dot(way, left), u = Vector3.Dot(way, up), yaw = MathF.Atan2(l, f), pitch = MathF.Atan2(u, MathF.Sqrt(f * f + l * l)); DoorTurns(ref v, yaw, pitch); if (MathF.Abs(yaw - v.DoorYaw) > Cv.DoorLaid * SkyDeg || MathF.Abs(pitch - v.DoorPitch) > Cv.DoorLaid * SkyDeg) return;
        if (!fires || c.Rounds <= 0 || v.DoorCool > 0.001f || v.DoorPause > 0) return; if (v.DoorBurst <= 0) v.DoorBurst = Math.Max(1, w.Burst); v.DoorCool += 1 / Math.Clamp(w.Shots, 0.5f, ISimView.TicksPerSecond);
        if (!DoorFires(ref c, ref v, pivot, FromNose(v.DoorYaw, v.DoorPitch, ahead, left, up), w, speed, by)) { v.Door1 = 0; v.DoorBurst = 0; v.DoorPause = Cv.Held; return; } if (--v.DoorBurst <= 0) v.DoorPause = MathF.Max(0, w.Pause);
    }
    private void DoorTurns(ref CoverSlot v, float yaw, float pitch)
    {
        float step = MathF.Max(1, Cv.DoorTurn) * SkyDeg * Dt, s = v.DoorSide == 0 ? 1 : v.DoorSide; v.DoorYaw = s * Math.Clamp(MathF.Abs(v.DoorYaw) + Math.Clamp(Math.Clamp(yaw * s, DoorFore, DoorAft) - MathF.Abs(v.DoorYaw), -step, step), DoorFore, DoorAft); v.DoorPitch = Math.Clamp(v.DoorPitch + Math.Clamp(Math.Clamp(pitch, DoorDown, DoorLift) - v.DoorPitch, -step, step), DoorDown, DoorLift);
    }

    /// <summary>One bolt of the door gun, as a squad's machine gun fires it: it lands when it gets there. False: one of ours is on the line, or too near where it ends.</summary>
    private bool DoorFires(ref CraftSlot c, ref CoverSlot v, Vector3 pivot, Vector3 dir, BattleData.Weapon w, float speed, int by)
    {
        var loose = w.Spread * 0.001f; var aside = Vector3.Normalize(Vector3.Cross(dir, MathF.Abs(dir.Y) > 0.95f ? Vector3.UnitX : Vector3.UnitY)); dir = Vector3.Normalize(dir + aside * (Bell(ref _dice) * loose) + Vector3.Cross(aside, dir) * (Bell(ref _dice) * loose)); var m = pivot + dir * DoorLong; var reach = Cv.DoorReach * MathF.Max(1, Cv.DoorFarther);
        var most = _g.Strike(m.X, m.Y, m.Z, dir, reach); var far = most; var hit = Meets(Math.Max(0, by), m.X, m.Y, m.Z, dir, most, ref far, -1, 0, speed: speed); if (hit >= 0 && _s[hit].Side == Side.Humans || FriendOnLine(Math.Max(0, by), m.X, m.Y, m.Z, dir, most)) return false;
        if (OursAt(m.X + dir.X * far, m.Z + dir.Z * far, OursClear)) return false; var ground = _g.Walk(m.X, m.Z); var at = _dice.Unit() * 0.98f; const ushort what = 1; // the squads' machine gun (WeaponWhat)
        _h.Add(new Happening(HappeningKind.Shot, at, -c.Number, -1, what, m.X, m.Z, m.Y - ground, dir, w.Calibre)); Tally.Shots++; Fought(m.X, m.Z); _h.Add(new Happening(HappeningKind.Bolt, at, -c.Number, hit < 0 ? -1 : _b[hit].Id, what, m.X, m.Z, m.Y - ground, dir * most, far));
        if (++v.DoorShots >= Math.Max(1, Cv.DoorShare)) { v.DoorShots = 0; c.Rounds--; } v.FiredAt = (int)_tick + 1; if (hit < 0) return true; if (by < 0) Stung(_houses[_b[hit].Group], -1); /* nobody's: it wakes the nest and points at nobody */ float x = m.X + dir.X * far, z = m.Z + dir.Z * far; var when = at + far / speed / Dt; var ticks = (int)MathF.Floor(when);
        var r = new Fx { Kind = FxKind.Round, A = Math.Max(0, by), B = hit, X = x, Z = z, Y = Math.Clamp(m.Y + dir.Y * far - _s[hit].Foot, 0.1f, 6), DX = dir.X, DY = dir.Y, DZ = dir.Z, P = w.Pen * (1 - Cv.DoorWeakens * MathF.Min(1, far / MathF.Max(1, w.Most))), Q = w.Damage, At = when - ticks, W = what, V = 0x100 };
        if (_bolts.Length < Math.Max(16, _d.BoltsMost)) Size(Math.Max(16, _d.BoltsMost)); if (_boltN < _bolts.Length) _bolts[_boltN++] = new BoltFlight { Round = r, Due = (int)_tick + Math.Max(1, ticks), ShooterId = by < 0 ? -2 : _b[by].Id, TargetId = _b[hit].Id }; return true; // -2: nobody's, so it points at no man of ours
    }

    // ---- Its rockets

    /// <summary>An armoured bug in the circle and rockets left: it stops where it is, its nose turns and dips toward the bug, and two leave, one from each side. Then it waits cover.rocketPause and looks again, at most cover.faces s in all.</summary>
    private void Pods(int k, ref CraftSlot c, ref CoverSlot v, Vector3 ahead, Vector3 left, Vector3 up, int by, bool fires)
    {
        if (v.Faces <= 0) { if (!fires || v.Wait > 0 || c.Rockets <= 0 || c.Aim != CraftAim.Circle || !Marked(v.Hard1, v.HardId)) return; v.Faces = Dt; v.Pair = false; var (sn, cs) = MathF.SinCos(c.Yaw); var stop = c.Speed * c.Speed / MathF.Max(1, _d.Craft.Push) + PastIt; HoverCraft(k, c.X + sn * stop, c.Z + cs * stop, CraftKindOf(c).High); return; }
        v.Faces += Dt; if (!fires || c.Aim != CraftAim.Hover || c.Rockets <= 0 || v.Faces > Cv.Faces || !Marked(v.Hard1, v.HardId)) { v.Wait = MathF.Max(v.Wait, v.Faces > Cv.Faces ? Cv.GaveUp : MathF.Max(0.5f, Cv.RocketPause)); v.Faces = 0; return; } if (c.Speed > Cv.Stopped || Dist(c.X, c.Z, c.AimX, c.AimZ) >= Cv.StoppedNear) return; // it stops first
        ref readonly var s = ref _s[v.Hard1 - 1]; var tube = new Vector3(c.X, c.Y, c.Z) + ahead * TubeAhead + up * TubeUp; var y = (s.Foot + s.Head) * 0.5f; var motor = SalvoMotor; var t = motor.TimeTo(Vector3.Distance(tube, new(s.X, y, s.Z))); var way = new Vector3(s.X + s.VX * t, y, s.Z + s.VZ * t) - tube; var metres = way.Length(); var flat = MathF.Sqrt(way.X * way.X + way.Z * way.Z);
        var yaw = MathF.Atan2(way.X, way.Z); var pitch = MathF.Atan2(way.Y, MathF.Max(0.5f, flat)) + RocketPath.Raise(motor, metres); var turn = MathF.Max(0.1f, CraftKindOf(c).Turn) * Dt; var off = Angle(c.Yaw, yaw); c.Yaw = MathF.IEEERemainder(c.Yaw + Math.Clamp(off, -turn, turn), MathF.Tau); var dip = Math.Clamp(pitch, -MathF.Max(0, Cv.DipDown), MathF.Max(0, Cv.DipUp)) - c.Nose; var dips = MathF.Max(0.1f, Cv.DipRate) * Dt; c.Nose += Math.Clamp(dip, -dips, dips); // FlyCraft levels it again a little each tick
        if (MathF.Abs(off) > Cv.RocketLaid || MathF.Abs(dip) > Cv.RocketDip || v.Wait > 0 || metres > motor.MaxMetres || metres < Cv.RocketNear) return; if (!RocketMay(v.Hard1 - 1, t)) { v.Hard1 = 0; return; }
        CraftRocketAway(k, tube + left * (v.Right ? -TubeAside : TubeAside), tube + way, by); v.Right = !v.Right; c.Rockets--; v.FiredAt = (int)_tick + 1; v.Wait = v.Pair ? MathF.Max(0.5f, Cv.RocketPause) : Cv.RocketPair; v.Pair = !v.Pair;
    }

    // ---- Its lamp and its crew's eyes

    /// <summary>MakeLit, twice a second, among the pools that are eyes of their own: by day and dusk its crew see their whole circle (LitCrew: eyes, no light), by night only what the lamp lights, where the chin gun points.</summary>
    private void CoverLit(int most)
    {
        for (var k = 0; k < _cover.Length && _litN < most; k++)
        {
            ref readonly var v = ref _cover[k]; if (!v.Near) continue; ref readonly var c = ref _craft[k]; if (c.Number == 0 || !Aloft(c) || Downed(c.Doing)) continue; if (_dark < Cv.Dark) { Lit(v.X, v.Z, v.Round, LitCrew); continue; }
            CraftAxes(c, out var ahead, out var left, out var up); var dir = FromNose(c.GunYaw, c.GunPitch, ahead, left, up); if (dir.Y > -0.03f) continue; /* as good as level: it meets no ground, and nothing is divided by nought */ var far = MathF.Min(Cv.Reach, (c.Y - _g.Drawn(c.X, c.Z)) / -dir.Y); Lit(c.X + dir.X * far, c.Z + dir.Z * far, MathF.Max(1, Cv.Lamp), LitPool);
        }
    }

    private const byte LitCrew = 4;
    /// <summary>Circle c is what a crew sees from the air, and x, z in it is hidden from them: under trees, or in smoke (plan 6.6). Any thread: reads only.</summary>
    private bool CrewBlind(int c, float x, float z) => _litKind[c] == LitCrew && (TreesHide(x, z) || InCloud(x, z));
    /// <summary>StepSight: the squares of the watched land a crew sees: those in their circle that aren't all wood.</summary>
    private void CrewEyes(Sight s, float x, float z, float r)
    {
        s.See(x, z, r); const int wide = Sight.Square; const float part = wide * 0.3f; var half = _g.Half; var far = r + wide * 0.5f; int i0 = Math.Max(0, (int)((x - far + half) / wide)), i1 = (int)((x + far + half) / wide), j0 = Math.Max(0, (int)((z - far + half) / wide)), j1 = (int)((z + far + half) / wide);
        for (var j = j0; j <= j1; j++) for (var i = i0; i <= i1; i++)
        {
            float cx = (i + 0.5f) * wide - half, cz = (j + 0.5f) * wide - half; if (cx >= half || cz >= half || Dist(cx, cz, x, z) > far) continue;
            if (!TreesHide(cx, cz) || !TreesHide(cx - part, cz - part) || !TreesHide(cx + part, cz - part) || !TreesHide(cx - part, cz + part) || !TreesHide(cx + part, cz + part)) s.Eye(cx, cz, 0, 0);
        }
    }

    // ---- Its wind

    /// <summary>Once a second: what its fans blow down spreads over the ground, less the higher it is. Smoke (ours too) and gas there are gone in cover.blows s. The picture's cloud is told its new end by the same happening that
    /// made it, with Other <see cref="Blown"/>: nothing new has burst.</summary>
    private void FanWind(in CraftSlot c)
    {
        if (_cloudN == 0) return; var high = c.Y - _g.Drawn(c.X, c.Z); if (high > Cv.WindHigh) return; var now = _tick * Dt; var reach = MathF.Max(0, Cv.Wind) * Cv.WindSpread; var ends = now + MathF.Max(1, Cv.Blows);
        for (var n = 0; n < _cloudN; n++)
        {
            ref var q = ref _clouds[n]; if (q.Until <= ends + 0.5f || Dist(c.X, c.Z, q.X, q.Z) > reach + q.R) continue; q.Until = ends; var last = (ushort)Math.Clamp(MathF.Ceiling(ends - now), 1, 600);
            _h.Add(q.Kind == 0 ? new Happening(HappeningKind.Smoke, 0.5f, -1, Blown, last, q.X, q.Z, 0.3f, default, q.R / 0.6f) : new Happening(HappeningKind.Gas, 0.5f, -1, Blown, last, q.X, q.Z, 0.1f, default, q.R));
        }
    }
    /// <summary>A Smoke or Gas happening's Other when no cloud has burst there: one that stands there ends sooner. It tells of an aircraft low over the place: shown only where the viewer's side watches (Hides).</summary>
    public const int Blown = -2;
}
