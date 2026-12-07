using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.1.2 (artillery W2; B13 gap 14, the owner's board q44: "Crew drag it slowly, or a vehicle tows it"). A gun pit moves:
// - Pack up (OrderKind.PackUp; Group: the battery, What: one gun's place + 1, or 0 for every gun of it; Set up the same): its crew work guns.packSeconds, then the pit is gone and the gun stands on its
//   wheels, a towable gun. Its crew stays with it (they are still its crew and still count against the population). The stack of shells beside the pit is set down as a pile.
// - Drag: a Move to the battery: its packed guns are dragged by their crew, by the trail, at guns.dragPace (a crawl), side by side where the player clicked. At least guns.dragLeast
//   of its crew must be at the trail for it to move.
// - Tow (OrderKind.Tow, or a vehicle sent onto a packed gun): a vehicle whose kind is in guns.towBy, with no gun on its hitch, drives to the gun and hooks it on; from then the gun
//   follows its hitch point (behind it) at the vehicle's pace, and its crew run after it. Only the hitch is followed here; drive W3 makes the driving real. No fuel (the owner).
// - Set up (OrderKind.SetUp): the gun becomes a pit again where it stands, after guns.setSeconds, if a pit may be built there (ground, room; guns need no influence).
// Numbers: war.json "guns". Every tick, one thread (from Batteries, BattleSim.Fires.cs). Saved with the war (no save compatibility: v0.1.2 only).
public sealed partial class BattleSim
{
    /// <summary>One gun's move. Stage: 0 in its pit, 1 packing up, 2 packed and standing, 3 dragged by its crew to GoX, GoZ, 4 on a vehicle's hitch (By, its body place; ById its Id),
    /// 5 setting up, 6 waiting for the vehicle By to come and hook it on. Until: when packing or setting up ends (seconds of war). Pit: the pit's building kind, to dig it again.
    /// Yaw: the way the barrel points while it moves. Moved: metres since the picture was last told.</summary>
    internal struct GunMove { public byte Stage; public float Until, GoX, GoZ, Yaw, Moved; public int By, ById, Pit; }

    private GunMove[] _gunMoves = [];
    /// <summary>By battery (0 howitzers, 1 mortars): why the last Set up was refused, and until when it is said.</summary>
    private readonly string[] _gunSay = ["", ""]; private readonly float[] _gunSayUntil = new float[2];
    [Save.Made("only within one call of Place")] private int _settingUp = -1;

    /// <summary>The gun in this place is out of its pit (packing, packed, moving, setting up): it doesn't fire.</summary>
    private bool GunPacked(int k) => (uint)k < (uint)_gunMoves.Length && _gunMoves[k].Stage != 0;
    /// <summary>For the checks and the window: the stage of the gun in this place (0 in its pit .. 6, see <see cref="GunMove"/>).</summary>
    public int GunStage(int k) => (uint)k < (uint)_gunMoves.Length ? _gunMoves[k].Stage : 0;
    /// <summary>For the checks: where the gun in this place stands.</summary>
    public Vector2 GunAt(int k) => (uint)k < (uint)_tubes.Length ? new Vector2(_tubes[k].X, _tubes[k].Z) : default;

    private void SizeGunMoves() { if (_gunMoves.Length != _tubes.Length) { var was = _gunMoves; _gunMoves = new GunMove[_tubes.Length]; was.AsSpan(0, Math.Min(was.Length, _gunMoves.Length)).CopyTo(_gunMoves); } }

    /// <summary>The orders: Pack up, Set up, Tow, and Move to a battery (drag). True: it was one of them (taken or refused).</summary>
    private bool GunMoveOrder(in Told o)
    {
        if (_w is null) return false; SizeGunMoves(); var g = _d.Guns; var now = _tick * Dt;
        switch (o.Kind)
        {
            case OrderKind.PackUp:
            {
                if (BatteryOf(o.Group) is not { } y) return true;
                for (var k = y.First; k < y.First + y.Count; k++)
                {
                    if (o.What > 0 && k != o.What - 1) continue; var t = _tubes[k]; ref var m = ref _gunMoves[k]; if (t.Missing || m.Stage != 0 || Crewed(t, out _) == 0) continue;
                    m = new GunMove { Stage = 1, Until = now + MathF.Max(0, g.PackSeconds), Yaw = t.Yaw, By = -1, Pit = PitOf(k) }; t.Busy = false;
                }
                return true;
            }
            case OrderKind.SetUp:
            {
                if (BatteryOf(o.Group) is not { } y) return true;
                for (var k = y.First; k < y.First + y.Count; k++)
                {
                    if (o.What > 0 && k != o.What - 1) continue; ref var m = ref _gunMoves[k]; if (m.Stage is 0 or 1 or 5) continue; var t = _tubes[k];
                    var why = SetUpWhy(k, m.Pit, t.X, t.Z, t.Yaw); if (why.Length > 0) { Say(y, why); continue; }
                    m.Stage = 5; m.By = -1; m.Until = now + MathF.Max(0, g.SetSeconds);
                }
                return true;
            }
            case OrderKind.Move when o.Group >= Infantry && o.Group < Infantry + _batteries.Length:
            {
                var y = _batteries[o.Group - Infantry]; var go = new Vector2(o.X, o.Z); var n = 0; for (var k = y.First; k < y.First + y.Count; k++) if (_gunMoves[k].Stage is 2 or 3 or 4 or 6) n++; if (n == 0) return true;
                var mid = Vector2.Zero; for (var k = y.First; k < y.First + y.Count; k++) if (_gunMoves[k].Stage is 2 or 3 or 4 or 6) mid += new Vector2(_tubes[k].X, _tubes[k].Z); mid /= n;
                var way = go - mid; var side = way.LengthSquared() > 1 ? Vector2.Normalize(new Vector2(-way.Y, way.X)) : new Vector2(1, 0); var j = 0; var edge = _g.Half - 6;
                for (var k = y.First; k < y.First + y.Count; k++)
                {
                    ref var m = ref _gunMoves[k]; if (m.Stage is not (2 or 3 or 4 or 6)) continue; var at = Vector2.Clamp(go + side * ((j++ - (n - 1) / 2f) * MathF.Max(4, g.DragApart)), new Vector2(-edge), new Vector2(edge));
                    m.Stage = 3; m.By = -1; m.GoX = at.X; m.GoZ = at.Y; // off the hitch, if it was on one: the crew take it from here
                }
                return true;
            }
            case OrderKind.Tow: return TowOrder(o, o.What > 0 ? o.What - 1 : -1); // What: the gun's place + 1, or 0: the packed gun nearest X, Z
            case OrderKind.Move: return o.Group < Infantry && TowOrder(o, -2); // a vehicle sent right onto a packed gun hooks it on
        }
        return false;
    }

    /// <summary>A vehicle (Group: its squad; or Group -1 and Man: a transport's body Id) told to tow a packed gun: the gun in place What, or (-1) the packed gun nearest X, Z within
    /// guns.pick m; -2: only if X, Z lies on a packed gun (a plain Move onto it). True: taken or refused as a tow; false: it was no tow (a Move goes on as a Move).</summary>
    private bool TowOrder(in Told o, int what)
    {
        var plain = what == -2; var v = VehicleBody(o); if (v < 0 || !CanTow(v)) return !plain; SizeGunMoves(); var g = _d.Guns;
        var gun = -1; if (what >= 0) gun = what < _gunMoves.Length && _gunMoves[what].Stage is 2 or 3 ? what : -1;
        else { var best = (plain ? MathF.Max(1, g.Pick * 0.5f) : MathF.Max(1, g.Pick)); best *= best; for (var k = 0; k < _gunMoves.Length; k++) { if (_gunMoves[k].Stage is not (2 or 3)) continue; var d = Vector2.DistanceSquared(new Vector2(_tubes[k].X, _tubes[k].Z), new Vector2(o.X, o.Z)); if (d < best) { best = d; gun = k; } } }
        if (gun < 0) return !plain; for (var k = 0; k < _gunMoves.Length; k++) if (_gunMoves[k].Stage is 4 or 6 && _gunMoves[k].By == v) _gunMoves[k].Stage = 2; // one gun on a hitch: the old one is let go
        ref var m = ref _gunMoves[gun]; m.Stage = 6; m.By = v; m.ById = _b[v].Id; m.Until = _tick * Dt; /* review: Until is when the vehicle last moved */ var t = _tubes[gun];
        // It drives on past the gun and stops with its hitch beside it.
        var at = new Vector2(t.X, t.Z); var from = new Vector2(_b[v].X, _b[v].Z); var way = at - from; var far = way.Length(); way = far > 0.5f ? way / far : new Vector2(MathF.Sin(_b[v].Yaw), MathF.Cos(_b[v].Yaw));
        var stop = at + way * (_d.Kinds[_b[v].Kind].Radius + MathF.Max(0, g.HitchGap)); m.GoX = stop.X; m.GoZ = stop.Y; Drive(v, stop); return true;
    }

    /// <summary>The body place of the vehicle an order is for, or -1.</summary>
    private int VehicleBody(in Told o)
    {
        if (o.Group == -1 && o.Man >= 0) { var i = SlotOf(o.Man); return i >= FirstTruck && i < FirstTruck + TruckSlots ? i : -1; }
        return (uint)o.Group < (uint)Infantry && _squads[o.Group].Truck is >= 0 and var tr ? tr : -1;
    }
    /// <summary>Its kind can tow (guns.towBy), it is alive, nobody drives it by hand, and nothing is on its hitch yet.</summary>
    private bool CanTow(int v)
    {
        ref var b = ref _b[v]; if (!b.Able || b.Side != Side.Humans || Steered(v) || _d.Guns.TowBy is not { } by || Array.IndexOf(by, _d.Kinds[b.Kind].Name) < 0) return false;
        for (var k = 0; k < _gunMoves.Length; k++) if (_gunMoves[k].Stage == 4 && _gunMoves[k].By == v) return false; return true;
    }
    /// <summary>Sends a vehicle somewhere as the player would: its squad's Move, or a transport's.</summary>
    private void Drive(int v, Vector2 to)
    {
        if (v >= FirstTruck && v < FirstTruck + TruckSlots && _w!.Rides[v - FirstTruck] is { Lift: not Lift.None } r && (uint)r.Squad < (uint)Infantry && _squads[r.Squad].Truck == v) { GiveSquad(_squads[r.Squad], new Told(OrderKind.Move, r.Squad, to.X, to.Y)); return; }
        TruckOrder(new Told(OrderKind.Move, -1, to.X, to.Y, Man: _b[v].Id));
    }

    private Battery? BatteryOf(int group) => group >= Infantry && group < Infantry + _batteries.Length ? _batteries[group - Infantry] : null;
    /// <summary>The building kind of the pit the gun in place k stands in (or would): its pit, else the first gun pit kind of its sort.</summary>
    private int PitOf(int k)
    {
        foreach (var s in _w!.Buildings) if (!s.Ruin && s.Tube == k) return s.Kind; var mortar = _tubes[k].Mortar;
        for (var i = 0; i < _d.Buildings.Length; i++) if (_d.Buildings[i].Does == Purpose.Gun && _d.Buildings[i].Whose == Side.Humans && (_d.Buildings[i].Mortar > 0) == mortar) return i; return -1;
    }
    private void Say(Battery y, string why) { var k = y.Mortar ? 1 : 0; _gunSay[k] = why; _gunSayUntil[k] = _tick * Dt + 5; }

    /// <summary>"" when the gun in place k may become a pit of kind pit at x, z; else why not, in a few words (the ground, other buildings; a gun pit needs no influence).</summary>
    private string SetUpWhy(int k, int pit, float x, float z, float yaw)
    {
        if ((uint)pit >= (uint)_d.Buildings.Length) return "That can't be built"; var d = _d.Buildings[pit]; if (!Room()) return "No more buildings fit";
        if (!_g.Fits(Box(d, x, z, yaw), _d.Builders.Steep, out var why)) return why;
        foreach (var s in _w!.Buildings) { if (s.Ruin) continue; var o = KindOf(s); if (Lined(o) || o.Does == Purpose.Pile) continue; var r = MathF.Max(o.HalfWide, o.HalfDeep) + MathF.Max(d.HalfWide, d.HalfDeep) + 1.5f; if ((s.X - x) * (s.X - x) + (s.Z - z) * (s.Z - z) < r * r) return "Too near to another building"; }
        return "";
    }

    /// <summary>Called from SetGun (BattleSim.War.cs) as a pit is finished: the gun being set up there is its gun, with its own crew and shells. False: a new pit; SetGun goes on.</summary>
    private bool SetUpGun(Structure s)
    {
        if (_settingUp < 0) return false; var k = _settingUp; var t = _tubes[k]; s.Tube = k; t.X = s.X; t.Z = s.Z; var q = _squads[Infantry + k]; q.X = s.X; q.Z = s.Z; CrewPosts(k, s.X, s.Z);
        if (k < _places.Length) { ref var p = ref _places[k]; p.X = t.X; p.Z = t.Z; p.Yaw = t.Yaw; p.Version++; } return true;
    }

    /// <summary>The crew's places round a gun in its pit (as SetGun lays them).</summary>
    private void CrewPosts(int k, float x, float z)
    {
        var t = _tubes[k]; var q = _squads[Infantry + k]; var mortar = t.Mortar;
        for (var m = 0; m < q.Count; m++) { var a = m * 1.7f; q.PostX[m] = x + 1.2f + (mortar ? 0.8f : 1.8f) * MathF.Cos(a); q.PostZ[m] = z + (mortar ? 1.1f : 2.4f) * MathF.Sin(a); q.PostNode[m] = -1; }
    }

    /// <summary>Every tick, one thread: packing up and setting up run their time, dragged guns crawl, towed guns follow their hitch, and the crew's places go with the gun.</summary>
    private void StepGunMoves()
    {
        if (_w is null || _tubes.Length == 0) return; SizeGunMoves(); var g = _d.Guns; var now = _tick * Dt;
        for (var k = 0; k < _gunMoves.Length; k++)
        {
            ref var m = ref _gunMoves[k]; if (m.Stage == 0) continue; var t = _tubes[k]; var crew = Crewed(t, out _);
            if (t.Missing || crew == 0 && m.Stage != 4) { if (t.Missing) m = default; continue; } // the gun is lost, or nobody is left to move it (a towed gun still follows its hitch)
            switch (m.Stage)
            {
                case 1: if (CrewNear(k, 6) == 0) m.Until += Dt; else if (now >= m.Until) PackedUp(k, ref m); break; // they must be at the gun to pack it
                case 5:
                    if (CrewNear(k, 6) == 0) { m.Until += Dt; break; } if (now < m.Until) break;
                    if (SetUpWhy(k, m.Pit, t.X, t.Z, t.Yaw) is { Length: > 0 } why) { m.Stage = 2; Say(_batteries[t.Mortar ? 1 : 0], why); break; }
                    _settingUp = k; Structure? s; try { s = Place(m.Pit, t.X, t.Z, t.Yaw, 1); } finally { _settingUp = -1; } if (s is not null && s.Tube == k) m = default; else m.Stage = 2; break;
                case 3:
                {
                    var to = new Vector2(m.GoX, m.GoZ); var at = new Vector2(t.X, t.Z); var way = to - at; var left = way.Length(); if (left < 0.3f) { m.Stage = 2; break; }
                    var dir = way / left; m.Yaw = MathF.Atan2(-dir.X, -dir.Y); // the barrel trails; the crew pull the trail towards where it goes
                    if (crew < Math.Max(1, g.DragLeast)) { m.Stage = 2; Say(_batteries[t.Mortar ? 1 : 0], TooFewToDrag); break; } // review: too few left to pull it: say so, not "Dragging" for ever
                    if (Draggers(k, dir) < Math.Max(1, g.DragLeast)) break; MoveGun(k, ref m, at + dir * MathF.Min(left, MathF.Max(0, g.DragPace) * Dt)); break;
                }
                case 4 or 6:
                {
                    var v = m.By; if ((uint)v >= (uint)_b.Length || _b[v].Id != m.ById || !_b[v].Able) { m.Stage = 2; m.By = -1; break; } // the vehicle is lost: the gun stays where it is
                    ref var b = ref _b[v]; var fwd = new Vector2(MathF.Sin(b.Yaw), MathF.Cos(b.Yaw)); var hitch = new Vector2(b.X, b.Z) - fwd * (_d.Kinds[b.Kind].Radius + MathF.Max(0, g.HitchGap)); var at = new Vector2(t.X, t.Z);
                    if (m.Stage == 6)
                    {
                        if (Vector2.Distance(hitch, at) <= MathF.Max(0.5f, g.HitchReach)) { m.Stage = 4; m.Yaw = MathF.Atan2(at.X - hitch.X, at.Y - hitch.Y); break; }
                        // review: a vehicle that stopped elsewhere (sent away, or stuck) lets the gun go, so it is not hooked on later by a vehicle that only drives past it
                        if (b.VX * b.VX + b.VZ * b.VZ > 0.04f) m.Until = now; else if (now - m.Until > MathF.Max(1, g.TowWait)) { m.Stage = 2; m.By = -1; Say(_batteries[t.Mortar ? 1 : 0], NoTow); }
                        break;
                    }
                    // On the hitch: the gun's eye stays a trail's length behind the hitch, its barrel pointing away from the vehicle.
                    var back = at - hitch; var l = back.Length(); var trail = MathF.Max(0.5f, g.Trail); var dir = l > 0.01f ? back / l : -fwd; m.Yaw = MathF.Atan2(dir.X, dir.Y); if (l > trail) MoveGun(k, ref m, hitch + dir * trail); else Turned(k, ref m);
                    break;
                }
            }
            if (m.Stage is >= 2 and not 5) MovingPosts(k, ref m);
        }
    }

    /// <summary>Crew of the gun in place k within metres of it.</summary>
    private int CrewNear(int k, float metres) { var t = _tubes[k]; var n = 0; for (var i = t.First; i < t.First + t.Count; i++) { ref var b = ref _b[i]; if (b.Able && (b.X - t.X) * (b.X - t.X) + (b.Z - t.Z) * (b.Z - t.Z) <= metres * metres) n++; } return n; }
    /// <summary>Crew at their places on the trail, ready to pull the gun the way dir (the first able men; the trail is ahead of the gun).</summary>
    private int Draggers(int k, Vector2 dir)
    {
        var t = _tubes[k]; var q = _squads[Infantry + k]; var n = 0; for (var s = 0; s < t.Count; s++) { ref var b = ref _b[t.First + s]; if (!b.Able) continue; if ((b.X - q.PostX[s]) * (b.X - q.PostX[s]) + (b.Z - q.PostZ[s]) * (b.Z - q.PostZ[s]) <= 2.2f * 2.2f) n++; } return n;
    }

    /// <summary>The pit is gone; the gun stands on its wheels where it was, its stack of shells set down beside it.</summary>
    private void PackedUp(int k, ref GunMove m)
    {
        var t = _tubes[k]; foreach (var s in _w!.Buildings)
        {
            if (s.Ruin || s.Tube != k) continue; m.Pit = s.Kind; var shells = s.Has[(int)Good.Shells]; s.Has[(int)Good.Shells] = 0; s.Tube = -1; Wreck(s, quiet: true); _w.CoverVersion++;
            if (shells > 0) SetDown(s.X + MathF.Sin(s.Yaw) * 3, s.Z + MathF.Cos(s.Yaw) * 3, Good.Shells, shells); break;
        }
        m.Stage = 2; m.Yaw = t.Yaw;
    }

    /// <summary>The gun stands at a new place: the rules' gun and the picture's.</summary>
    private void MoveGun(int k, ref GunMove m, Vector2 to)
    {
        var t = _tubes[k]; var edge = _g.Half - 2; to = Vector2.Clamp(to, new Vector2(-edge), new Vector2(edge)); m.Moved += Vector2.Distance(to, new Vector2(t.X, t.Z)); t.X = to.X; t.Z = to.Y; Turned(k, ref m);
    }
    private void Turned(int k, ref GunMove m)
    {
        var t = _tubes[k]; var turn = MathF.Abs(Angle(t.Yaw, m.Yaw)); t.Yaw = m.Yaw; if (k >= _places.Length) return; ref var p = ref _places[k]; p.X = t.X; p.Z = t.Z; p.Yaw = t.Yaw;
        if (m.Moved >= 0.2f || turn > 0.02f) { p.Version++; m.Moved = 0; } // the picture redraws its shadow only when it has really moved
        var q = _squads[Infantry + k]; q.X = t.X; q.Z = t.Z;
    }

    /// <summary>The crew's places while the gun is out of its pit: dragging, at the trail ahead of it, two by two; towed, beside and behind it; else round it.</summary>
    private void MovingPosts(int k, ref GunMove m)
    {
        var t = _tubes[k]; var q = _squads[Infantry + k]; var back = new Vector2(MathF.Sin(m.Yaw), MathF.Cos(m.Yaw)); var side = new Vector2(-back.Y, back.X); var trail = MathF.Max(0.5f, _d.Guns.Trail);
        for (var s = 0; s < q.Count; s++)
        {
            Vector2 at; var lr = (s & 1) == 0 ? -1 : 1; var row = s / 2;
            if (m.Stage == 3) at = new Vector2(t.X, t.Z) - back * (trail + 0.4f + row * 0.9f) + side * (lr * 0.55f);
            else if (m.Stage == 4) at = new Vector2(t.X, t.Z) + back * (1.5f + row * 1.4f) + side * (lr * 1.6f);
            else at = new Vector2(t.X, t.Z) - back * 1.2f + side * (lr * (1.4f + row * 0.9f));
            q.PostX[s] = at.X; q.PostZ[s] = at.Y; q.PostNode[s] = -1;
        }
    }

    /// <summary>One of a gun's crew while the gun is out of its pit (from Served, BattleSim.Men.cs). False: the gun is in its pit; Served goes on.</summary>
    private bool GunCrewMoves(int i, ref Body b, Squad q)
    {
        var k = q.I - Infantry; if ((uint)k >= (uint)_gunMoves.Length || _gunMoves[k].Stage == 0) return false; ref var m = ref _gunMoves[k]; var t = _tubes[k]; float px = q.PostX[b.Slot], pz = q.PostZ[b.Slot];
        switch (m.Stage)
        {
            case 1 or 5: if (!GoTo(i, ref b, px, pz, -1, _d.Kinds[b.Kind].Walk, 0.8f)) { Do(ref b, Act.Walk); b.Job = BodyJob.Walking; return true; } Do(ref b, Act.Work); b.Job = BodyJob.Crew; b.Yaw = Turn(b.Yaw, MathF.Atan2(t.X - b.X, t.Z - b.Z), 3 * Dt); return true;
            case 3:
            {
                var pull = new Vector2(m.GoX - t.X, m.GoZ - t.Z); var on = GoTo(i, ref b, px, pz, -1, (b.X - px) * (b.X - px) + (b.Z - pz) * (b.Z - pz) > 4 ? _d.Kinds[b.Kind].Run : _d.Kinds[b.Kind].Walk, 0.25f);
                Do(ref b, Act.Drag); b.Job = BodyJob.Dragging; if (on && pull.LengthSquared() > 0.01f) b.Yaw = Turn(b.Yaw, MathF.Atan2(pull.X, pull.Y), 3 * Dt); return true;
            }
            case 4: { var far = (b.X - px) * (b.X - px) + (b.Z - pz) * (b.Z - pz) > 9; if (!GoTo(i, ref b, px, pz, -1, far ? _d.Kinds[b.Kind].Run : _d.Kinds[b.Kind].Walk, 0.8f)) { Do(ref b, far ? Act.Run : Act.Walk); } else Do(ref b, Act.Idle); b.Job = BodyJob.Towing; return true; }
            default: if (!GoTo(i, ref b, px, pz, -1, _d.Kinds[b.Kind].Walk, 0.8f)) Do(ref b, Act.Walk); else { Do(ref b, Act.Idle); b.Yaw = Turn(b.Yaw, MathF.Atan2(t.X - b.X, t.Z - b.Z), 3 * Dt); } b.Job = BodyJob.Crew; return true;
        }
    }

    /// <summary>What a battery's label says while its guns move, or "Short of crew" when it could fire; null: as before (BattleSim.Orders.cs Doing).</summary>
    private string? GunMoveDoing(Battery y, int rounds)
    {
        var k0 = y.Mortar ? 1 : 0; if (_gunSay[k0].Length > 0 && _tick * Dt < _gunSayUntil[k0]) return _gunSay[k0];
        int packing = 0, packed = 0, dragged = 0, towed = 0, setting = 0, waiting = 0, short_ = 0;
        for (var k = y.First; k < y.First + y.Count; k++)
        {
            var t = _tubes[k]; if (t.Missing) continue; switch (GunStage(k)) { case 1: packing++; break; case 2: packed++; break; case 3: dragged++; break; case 4: towed++; break; case 5: setting++; break; case 6: waiting++; break; default: { var c = Crewed(t, out _); if (c >= 2 && c < t.Count) short_++; break; } }
        }
        if (dragged > 0) return MovingDragged; if (towed > 0) return MovingTowed; if (waiting > 0) return WaitingTow; if (packing > 0) return PackingUp; if (setting > 0) return SettingUp; if (packed > 0) return PackedUpWords;
        return short_ > 0 && !y.Firing && rounds > 0 ? ShortOfCrew : null;
    }
    private const string MovingDragged = "Dragging the guns", MovingTowed = "Towed", WaitingTow = "Waiting for the tow", PackingUp = "Packing up", SettingUp = "Setting up", PackedUpWords = "Packed up", ShortOfCrew = "Short of crew", TooFewToDrag = "Too few to drag", NoTow = "No tow";

    /// <summary>For the window: guns of the battery out of their pits (to drag where the player clicks).</summary>
    private int PackedOf(Battery y) { var n = 0; for (var k = y.First; k < y.First + y.Count; k++) if (GunStage(k) is 2 or 3 or 4 or 6) n++; return n; }
}
