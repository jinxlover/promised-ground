using System.Numerics;

namespace Dirtside.Sim.Battle;

// v0.3.10 (v0310-craft, issue 75): how an aircraft moves: over the ground, its run, the air, circling, hanging still, and down again. One flight step an aircraft a tick, one thread; one that
// stands does nothing. The Mourner's Fly (BattleSim.War.Mourner.cs) is copied in spirit, not shared: turn rate, speed, look ahead, climb and sink.
// Heights come from the Earth itself (Footing.Drawn), never from Footing.Walk or Top: those make ground pages wherever they are asked, and an aircraft asks far ahead.
public sealed partial class BattleSim
{
    private const float CraftBank = 1.1f;

    private static bool Aloft(in CraftSlot c) => c.Doing is CraftDoing.Climbing or CraftDoing.Flying or CraftDoing.Circling or CraftDoing.Attacking or CraftDoing.Hovering or CraftDoing.Ropes or CraftDoing.Landing or CraftDoing.Falling;
    /// <summary>It carries something under its wings: it needs the longer run.</summary>
    private static bool Laden(in CraftSlot c) => c.Load > CraftLoad.Cannon && c.Load <= CraftLoad.BigBomb;
    private static float LiftOff(in CraftSlot c, BattleData.AircraftData a) => MathF.Max(5, Heavy(c) /* v0310-hangar: more than one pass */ ? a.Lift : a.LiftLight);
    private static float RunOf(in CraftSlot c, BattleData.AircraftData a) => MathF.Max(20, Heavy(c) ? a.Roll : a.RollLight);
    /// <summary>The run it needs to stop after touching down (craft.landRoll times its run up).</summary>
    private float LandRoll(in CraftSlot c, BattleData.AircraftData a) => RunOf(c, a) * _d.Craft.LandRoll;
    /// <summary>This speed with the engines it has left.</summary>
    private float WithEngines(in CraftSlot c, float speed) => c.EnginesOut != 0 && CraftKindOf(c).Engines <= 1 ? speed * _d.Craft.Relit /* v0.3.10 (v0310-down): its only engine, lit again at part power */ : speed * MathF.Max(_d.Craft.EngineLeast, 1 - _d.Craft.EngineLost * BitOperations.PopCount(c.EnginesOut));
    /// <summary>The tightest turn it flies at full speed (m, its radius).</summary>
    private static float TurnOf(BattleData.AircraftData a) => a.Speed / MathF.Max(0.1f, a.Turn);

    /// <summary>The longest run of pieces of a strip that are laid and whole: its two ends (from: the one nearer the strip's home end) and its length.</summary>
    private float SoundRun(in StripSlot s, out Vector2 from, out Vector2 to)
    {
        from = to = default; if (s.Number == 0) return 0; var a = new Vector2(s.X, s.Z); var d = new Vector2(s.ToX, s.ToZ) - a; var len = d.Length(); if (len < 1) return 0; d /= len; var piece = MathF.Max(1, s.Piece); var sound = s.Laid & ~s.Broken;
        int best = 0, at = 0, run = 0; for (var p = 0; p < 32; p++) { run = (sound >> p & 1) != 0 ? run + 1 : 0; if (run > best) { best = run; at = p - run + 1; } }
        if (best == 0) return 0; from = a + d * MathF.Min(len, at * piece); to = a + d * MathF.Min(len, (at + best) * piece); return Vector2.Distance(from, to);
    }

    // ---- What it is told

    /// <summary>Over the ground to x, z (craft.taxi m/s); there it stands.</summary>
    private void TaxiCraft(int k, float x, float z) { ref var c = ref _craft[k]; if (c.Number == 0 || Aloft(c)) return; AimCraft(ref c, CraftAim.Taxi, x, z); c.Doing = CraftDoing.Taxiing; }

    /// <summary>The run along x, z (where it stands now) to toX, toZ; in the air it goes on to thenX, thenZ. False: too short for what it carries, or it needs no run. The caller holds the strip (StripSlot.Rolls).</summary>
    private bool RollCraft(int k, float x, float z, float toX, float toZ, float thenX, float thenZ)
    {
        ref var c = ref _craft[k]; if (c.Number == 0 || Aloft(c)) return false; var a = CraftKindOf(c); if (!NeedsRun(a) || Dist(x, z, toX, toZ) < RunOf(c, a)) return false;
        AimCraft(ref c, CraftAim.Roll, x, z, toX, toZ); c.ThenX = thenX; c.ThenZ = thenZ; c.X = x; c.Z = z; c.Yaw = MathF.Atan2(toX - x, toZ - z); c.Speed = 0; c.Doing = CraftDoing.Rolling; return true;
    }

    /// <summary>Through the air to x, z, high metres over the ground (0: craft.cruise). One that can goes straight up first. False: it stands, and needs a run.</summary>
    private bool SendCraft(int k, float x, float z, float high = 0)
    {
        ref var c = ref _craft[k]; if (c.Number == 0) return false; if (!Aloft(c)) { if (NeedsRun(CraftKindOf(c))) return false; OffGround(ref c); }
        AimCraft(ref c, CraftAim.Go, x, z); c.High = high; return true;
    }
    /// <summary>Round x, z at this distance (0: as close as it flies at full speed), until told otherwise.</summary>
    private void CircleCraft(int k, float x, float z, float round = 0, float high = 0) { ref var c = ref _craft[k]; if (c.Number == 0 || !Aloft(c)) return; AimCraft(ref c, CraftAim.Circle, x, z); c.Round = round > 0 ? round : MathF.Max(30, TurnOf(CraftKindOf(c)) * 1.3f); c.High = high; }
    /// <summary>It hangs over x, z (one that needs a run can't: it circles).</summary>
    private void HoverCraft(int k, float x, float z, float high) { ref var c = ref _craft[k]; if (c.Number == 0 || !Aloft(c)) return; if (NeedsRun(CraftKindOf(c))) { CircleCraft(k, x, z, 0, high); return; } AimCraft(ref c, CraftAim.Hover, x, z); c.High = high; }
    /// <summary>Down: one that rolls flies in over x, z and stops at toX, toZ; the others come straight down at x, z. The caller has seen that the run is long enough (LandRoll).</summary>
    private void LandCraft(int k, float x, float z, float toX, float toZ) { ref var c = ref _craft[k]; if (c.Number == 0 || !Aloft(c)) return; AimCraft(ref c, CraftAim.Land, x, z, toX, toZ); }

    private static void AimCraft(ref CraftSlot c, CraftAim aim, float x, float z, float toX = 0, float toZ = 0) { c.Aim = aim; c.AimX = x; c.AimZ = z; c.AimToX = toX; c.AimToZ = toZ; c.Leg = 0; }
    private static void OffGround(ref CraftSlot c) { c.Doing = CraftDoing.Climbing; c.Speed = c.Rise = c.Doors = c.Top = 0; c.Breaks = 0; c.Why = c.Wait = CraftWhy.None; c.Home = false; c.Coal = c.Called = c.Beside = false; c.Held = 0; /* v0310-hangar: the flight takes its coal */ }

    // ---- The step

    private void FlyCraft(int k)
    {
        ref var c = ref _craft[k]; var a = CraftKindOf(c); var wings = NeedsRun(a); if (BreaksAway(k, ref c, a)) return; /* v0310-rocket-bug */
        if (StrikeFlies(k, ref c, a)) return; // v0310-strike: its run to a line, its pass, and away
        switch (c.Aim)
        {
            case CraftAim.Stay: if (Aloft(c)) CircleCraft(k, c.X, c.Z); else if ((_tick + k) % ISimView.TicksPerSecond == 0) OnGround(ref c); return; // a hole, or ground levelled under it: it stands on what is there now
            case CraftAim.Taxi: TaxiStep(ref c); return;
            case CraftAim.Winch: WinchStep(ref c); return; // v0310-hangar: backwards into its bay
            case CraftAim.Roll: RunStep(k, ref c, a); return;
            case CraftAim.Land: if (wings) ComesIn(k, ref c, a); else ComesDown(k, ref c, a); return;
        }
        LookAheadOf(k, ref c); c.Wheels = MathF.Max(0, c.Wheels - Dt / 4); var speed = WithEngines(c, a.Speed); var over = c.High > 0 ? c.High : c.Task == CraftTask.Wounded ? _d.MedicLift.High /* v0310-medics-lifter: low, to the wounded and to their beds */ : _d.Craft.Cruise; var high = FlyHeight(k, c, over);
        if (c.Doing == CraftDoing.Climbing) // up first: straight ahead if it rolled, straight up if not; then on its way
        {
            if (wings) OnWings(ref c, a, c.X + MathF.Sin(c.Yaw) * 200, c.Z + MathF.Cos(c.Yaw) * 200, speed); else OnFans(ref c, a, c.X, c.Z, 0); ToHeight(ref c, high, a.Tall / 2);
            if (c.Y - _g.Drawn(c.X, c.Z) > MathF.Min(_d.Craft.Clear, over * 0.6f)) c.Doing = CraftDoing.Flying; return;
        }
        if (c.Aim == CraftAim.Go)
        {
            c.Doing = CraftDoing.Flying; var left = Dist(c.X, c.Z, c.AimX, c.AimZ); float gx = c.AimX, gz = c.AimZ; Around(c, ref gx, ref gz); // v0310-rocket-bug: round the known rings
            if (wings) { OnWings(ref c, a, gx, gz, speed); if (left < TurnOf(a) * 1.3f) CircleCraft(k, c.AimX, c.AimZ, 0, c.High); } else { OnFans(ref c, a, gx, gz, speed); if (left < 2) c.Aim = CraftAim.Hover; }
        }
        else if (c.Aim == CraftAim.Hover && !wings) { OnFans(ref c, a, c.AimX, c.AimZ, speed); if (c.Doing != CraftDoing.Ropes) c.Doing = CraftDoing.Hovering; }
        else // round: it flies after a point that runs ahead of it on the circle
        {
            var round = MathF.Max(10, c.Round); var from = MathF.Atan2(c.X - c.AimX, c.Z - c.AimZ) + 0.5f; var pace = MathF.Min(speed, round * a.Turn * 0.85f); pace = wings ? MathF.Max(pace, a.Work) : Dist(c.X, c.Z, c.AimX, c.AimZ) > round * 2 ? speed : MathF.Min(pace, a.Work);
            float ox = c.AimX + MathF.Sin(from) * round, oz = c.AimZ + MathF.Cos(from) * round; if (Dist(c.X, c.Z, c.AimX, c.AimZ) > round * 2) Around(c, ref ox, ref oz); // on its way there
            OnWings(ref c, a, ox, oz, pace); if (c.Doing != CraftDoing.Attacking) c.Doing = CraftDoing.Circling;
        }
        ToHeight(ref c, high, 4);
    }

    /// <summary>Five times a second: the highest ground every 25 m ahead of it, and the tallest building beside that line (Top, above sea level).</summary>
    private void LookAheadOf(int k, ref CraftSlot c)
    {
        if ((_tick + k) % 4 != 0 && c.Top != 0) return; float sx = MathF.Sin(c.Yaw), sz = MathF.Cos(c.Yaw), edge = _g.Half - 5; var far = MathF.Min(_d.Craft.LookAhead, MathF.Max(40, c.Speed * 8)); var top = _g.Drawn(c.X, c.Z);
        for (var m = 25f; m <= far; m += 25) top = MathF.Max(top, _g.Drawn(Math.Clamp(c.X + sx * m, -edge, edge), Math.Clamp(c.Z + sz * m, -edge, edge)));
        var list = _w!.Buildings; for (var n = 0; n < list.Count; n++)
        {
            var s = list[n]; if (s.Ruin) continue; float dx = s.X - c.X, dz = s.Z - c.Z, ahead = dx * sx + dz * sz; if (ahead < -30 || ahead > far + 30) continue; var d = KindOf(s); if (d.Height < 6) continue;
            if (MathF.Abs(dx * sz - dz * sx) <= MathF.Max(d.HalfWide, d.HalfDeep) + 12) top = MathF.Max(top, _g.Drawn(s.X, s.Z) + d.Height);
        }
        c.Top = top;
    }

    /// <summary>The height to fly at, above sea level: so far over the ground below, and craft.clear over the highest thing ahead; four levels 5 m apart on the way and in a circle, so that they don't meet.</summary>
    private float FlyHeight(int k, in CraftSlot c, float over)
    {
        if (HangsLow(c)) return LiftHangs(c); // v0310-lift: over its ropes, its height is the ropes' length
        var level = c.Aim is CraftAim.Go or CraftAim.Circle ? k % 4 * 5 : 0; return MathF.Max(_g.Drawn(c.X, c.Z) + over + level, c.Top + (c.Task == CraftTask.Wounded ? over /* so low, the trees on a hill before it count */ : MathF.Min(over, _d.Craft.Clear)) + level);
    }

    /// <summary>Up or down towards y, at most craft.climb and craft.sink, gently in and out; never nearer the ground than least.</summary>
    private void ToHeight(ref CraftSlot c, float y, float least)
    {
        var want = Math.Clamp((y - c.Y) * 0.8f, -_d.Craft.Sink, _d.Craft.Climb); c.Rise += Math.Clamp(want - c.Rise, -8 * Dt, 8 * Dt); c.Y += c.Rise * Dt; NotUnder(ref c, least);
    }
    private void NotUnder(ref CraftSlot c, float least) { var floor = _g.Drawn(c.X, c.Z) + least; if (c.Y < floor) { c.Y = floor; c.Rise = MathF.Max(0, c.Rise); } }

    /// <summary>On wings: it always goes where its nose points, turns at most turn rad/s, and leans into it.</summary>
    private void OnWings(ref CraftSlot c, BattleData.AircraftData a, float gx, float gz, float speed)
    {
        var edge = _g.Half - 5; c.Speed += Math.Clamp(speed - c.Speed, -_d.Craft.Push * Dt, _d.Craft.Push * Dt); var turn = Math.Clamp(Angle(c.Yaw, MathF.Atan2(gx - c.X, gz - c.Z)) * 2, -a.Turn, a.Turn);
        c.Yaw = MathF.IEEERemainder(c.Yaw + turn * Dt, MathF.Tau); c.X = Math.Clamp(c.X + MathF.Sin(c.Yaw) * c.Speed * Dt, -edge, edge); c.Z = Math.Clamp(c.Z + MathF.Cos(c.Yaw) * c.Speed * Dt, -edge, edge);
        Leans(ref c, -MathF.Atan(c.Speed * turn / global::Dirtside.Sim.Planet.Gravity), MathF.Atan2(c.Rise, MathF.Max(10, c.Speed))); // a growing Yaw turns it left
    }

    /// <summary>On fans: it slows down as it comes near, waits while it turns, and stands still over the spot.</summary>
    private void OnFans(ref CraftSlot c, BattleData.AircraftData a, float gx, float gz, float speed)
    {
        var edge = _g.Half - 5; var push = _d.Craft.Push; float dx = Math.Clamp(gx, -edge, edge) - c.X, dz = Math.Clamp(gz, -edge, edge) - c.Z, d = MathF.Sqrt(dx * dx + dz * dz), turn = 0, off = 0; var was = c.Speed;
        if (d < 0.3f || speed <= 0) c.Speed = MathF.Max(0, c.Speed - push * Dt);
        else
        {
            off = Angle(c.Yaw, MathF.Atan2(dx, dz)); turn = Math.Clamp(off * 2, -a.Turn, a.Turn); c.Yaw = MathF.IEEERemainder(c.Yaw + turn * Dt, MathF.Tau); // half its push is kept back for the stop; and it is never so fast that it would fly rings round the spot
            var want = MathF.Min(MathF.Min(speed, MathF.Sqrt(push * d)), MathF.Max(0.5f, d * a.Turn * 0.8f)) * MathF.Max(0.05f, MathF.Cos(off)); c.Speed += Math.Clamp(want - c.Speed, -push * Dt, push * Dt * 0.5f);
        }
        var go = c.Speed * Dt; if (d > 0.01f && MathF.Abs(off) < 0.4f) { go = MathF.Min(go, d); c.X += dx / d * go; c.Z += dz / d * go; } else { c.X = Math.Clamp(c.X + MathF.Sin(c.Yaw) * go, -edge, edge); c.Z = Math.Clamp(c.Z + MathF.Cos(c.Yaw) * go, -edge, edge); }
        Leans(ref c, -MathF.Atan(c.Speed * turn / global::Dirtside.Sim.Planet.Gravity), -Math.Clamp((c.Speed - was) / Dt, -push, push) / global::Dirtside.Sim.Planet.Gravity * 0.5f); // nose down to speed up
    }

    private static void Leans(ref CraftSlot c, float roll, float nose) { c.Roll += (Math.Clamp(roll, -CraftBank, CraftBank) - c.Roll) * MathF.Min(1, 3 * Dt); c.Nose += (Math.Clamp(nose, -0.5f, 0.5f) - c.Nose) * MathF.Min(1, 3 * Dt); }
    private void OnGround(ref CraftSlot c) { c.Y = _g.Drawn(c.X, c.Z) + CraftKindOf(c).Tall / 2; c.Nose *= 0.8f; c.Roll *= 0.8f; c.Rise = 0; c.Wheels = 1; }

    private void TaxiStep(ref CraftSlot c)
    {
        float dx = c.AimX - c.X, dz = c.AimZ - c.Z, d = MathF.Sqrt(dx * dx + dz * dz); var pace = MathF.Max(0.5f, _d.Craft.Taxi); if (d <= pace * Dt) { c.X = c.AimX; c.Z = c.AimZ; c.Speed = 0; c.Aim = CraftAim.Stay; c.Doing = CraftDoing.Parked; OnGround(ref c); return; }
        var off = Angle(c.Yaw, MathF.Atan2(dx, dz)); c.Yaw = MathF.IEEERemainder(c.Yaw + Math.Clamp(off, -1.2f * Dt, 1.2f * Dt), MathF.Tau); if (MathF.Abs(off) < 0.6f) { c.Speed = pace; c.X += dx / d * pace * Dt; c.Z += dz / d * pace * Dt; } else c.Speed = 0; /* it turns where it stands */ OnGround(ref c);
    }

    /// <summary>The run: it gathers speed so that it flies at the end of the run its weight needs.</summary>
    private void RunStep(int k, ref CraftSlot c, BattleData.AircraftData a)
    {
        var lift = LiftOff(c, a); c.Speed += lift * lift / (2 * RunOf(c, a)) * Dt; OnWheels(k, ref c, a); if (c.Hp <= 0 || c.Speed < lift) return;
        LetStripGo(c); float x = c.ThenX, z = c.ThenZ; OffGround(ref c); c.Speed = lift; AimCraft(ref c, CraftAim.Go, x, z); c.High = 0;
    }

    /// <summary>On its wheels along its line. A hole in the strip under them hurts it by its speed: a whole broken piece at full speed takes all it has.</summary>
    private void OnWheels(int k, ref CraftSlot c, BattleData.AircraftData a)
    {
        c.X += MathF.Sin(c.Yaw) * c.Speed * Dt; c.Z += MathF.Cos(c.Yaw) * c.Speed * Dt; OnGround(ref c); var s = StripAt(c.Strip); if (s < 0 || c.Speed < _d.Craft.Taxi * 2) return;
        ref readonly var t = ref _strips[s]; float dx = t.ToX - t.X, dz = t.ToZ - t.Z, len = MathF.Sqrt(dx * dx + dz * dz); if (len < 1) return; var piece = MathF.Max(1, t.Piece); var p = (int)MathF.Floor(((c.X - t.X) * dx + (c.Z - t.Z) * dz) / len / piece);
        if ((uint)p < 32 && (t.Broken >> p & 1) != 0) HurtCraft(k, a.Health * c.Speed * Dt / piece * c.Speed / LiftOff(c, a));
    }

    /// <summary>How far out from a place on a strip the map lets it start its way in, coming along ux, uz (m).</summary>
    private float WayIn(float x, float z, float ux, float uz)
    {
        var edge = _g.Half - 60; var room = float.MaxValue; if (MathF.Abs(ux) > 0.01f) room = MathF.Min(room, (edge + x * MathF.Sign(ux)) / MathF.Abs(ux)); if (MathF.Abs(uz) > 0.01f) room = MathF.Min(room, (edge + z * MathF.Sign(uz)) / MathF.Abs(uz)); return MathF.Max(0, room);
    }
    /// <summary>The least way in it can line up on: round into the line at its far end, on to the line, and straight for the last of it.</summary>
    private static float LeastWayIn(BattleData.AircraftData a) => TurnOf(a) * 4 + 100;
    /// <summary>It may land along x, z to toX, toZ: the map leaves it a way in.</summary>
    private bool CanComeIn(BattleData.AircraftData a, Vector2 over, Vector2 stop) { var d = stop - over; var len = d.Length(); return len >= 1 && WayIn(over.X, over.Y, d.X / len, d.Y / len) >= LeastWayIn(a); }

    /// <summary>One that rolls comes in. Leg 0: to a point far out on the line of the strip. 1: along that line, and down it. 2: it has touched, and brakes to stop at AimTo. Off the line near the ground: round again.</summary>
    private void ComesIn(int k, ref CraftSlot c, BattleData.AircraftData a)
    {
        float ux = c.AimToX - c.AimX, uz = c.AimToZ - c.AimZ, len = MathF.Sqrt(ux * ux + uz * uz); if (len < 1) { CircleCraft(k, c.AimX, c.AimZ); return; } ux /= len; uz /= len;
        if (c.Leg == 2)
        {
            var left = (c.AimToX - c.X) * ux + (c.AimToZ - c.Z) * uz; var taxi = MathF.Max(0.5f, _d.Craft.Taxi); if (left <= 1) c.Speed = 0; else if (c.Speed > taxi) c.Speed = MathF.Max(taxi, c.Speed - c.Speed * c.Speed / (2 * left) * Dt);
            OnWheels(k, ref c, a); if (c.Hp > 0 && c.Speed <= 0) Stopped(k, ref c); return;
        }
        var run = MathF.Min(len, LandRoll(c, a)); float tx = c.AimToX - ux * run, tz = c.AimToZ - uz * run; var ground = _g.Drawn(tx, tz) + a.Tall / 2; var slope = Math.Clamp(_d.Craft.Approach, 0.03f, 0.15f); var tight = TurnOf(a); LookAheadOf(k, ref c); c.Doing = CraftDoing.Landing;
        // It starts its way down as far out as the map allows: near the edge of the map it comes in lower, not steeper.
        var room = LinesUpAt(a, tx, tz, ux, uz); // v0310-strip: the strip asks it too, for its lamps
        var far = MathF.Max(100, MathF.Min(_d.Craft.Cruise / slope, room - tight * 2)); var high = far * slope;
        if (c.Leg == 0)
        {
            float gx = tx - ux * room, gz = tz - uz * room; var left = Dist(c.X, c.Z, gx, gz); c.Wheels = MathF.Max(0, c.Wheels - Dt / 4); Around(c, ref gx, ref gz);
            OnWings(ref c, a, gx, gz, left < tight * 5 ? MathF.Max(a.Work, LiftOff(c, a) * 1.15f) : WithEngines(c, a.Speed)); ToHeight(ref c, FlyHeight(k, c, high), 4); if (left < tight) c.Leg = 1; return;
        }
        var s = (c.X - tx) * ux + (c.Z - tz) * uz; var aside = MathF.Abs((c.X - tx) * uz - (c.Z - tz) * ux); var lead = s + MathF.Max(90, aside * 1.5f); c.Wheels = MathF.Min(1, c.Wheels + Dt / 4);
        if (s > -MathF.Min(250, far * 0.8f) && (aside > _d.Airstrip.Wide * 0.35f || MathF.Abs(Angle(c.Yaw, MathF.Atan2(ux, uz))) > 0.12f) || s > run * 0.2f) { LetStripGo(c); if (c.Home) CircleCraft(k, c.AimX, c.AimZ); else c.Leg = 0; return; } // round again; going home it asks for a strip afresh (HomeStep), so one that can't come in never keeps the others out
        OnWings(ref c, a, tx + ux * lead, tz + uz * lead, LiftOff(c, a) * 1.15f); if (s < -far) { ToHeight(ref c, MathF.Max(ground + high, c.Top + _d.Craft.Clear), 4); return; }
        // Down the slope itself, not after it: a craft that trails its height would come in high and go round for ever.
        var step = Math.Clamp((s > -60 ? _g.Drawn(c.X, c.Z) + a.Tall / 2 : ground) /* the strip itself may fall away */ + MathF.Max(0, -s) * slope - c.Y, -_d.Craft.Sink * Dt, _d.Craft.Climb * Dt); c.Y += step; c.Rise = step / Dt; NotUnder(ref c, s > -60 ? a.Tall / 2 : 4);
        if (s > -60 && c.Y <= _g.Drawn(c.X, c.Z) + a.Tall / 2 + 0.3f) { c.Leg = 2; c.Yaw = MathF.Atan2(ux, uz); c.Doing = CraftDoing.Landed; }
    }

    /// <summary>Straight down: over the spot, then down at a third of craft.sink, slower at the end.</summary>
    private void ComesDown(int k, ref CraftSlot c, BattleData.AircraftData a)
    {
        LookAheadOf(k, ref c); c.Doing = CraftDoing.Landing; if (c.Leg == 0)
        {
            float gx = c.AimX, gz = c.AimZ; Around(c, ref gx, ref gz); OnFans(ref c, a, gx, gz, WithEngines(c, a.Speed)); ToHeight(ref c, FlyHeight(k, c, MathF.Min(_d.Craft.Cruise, MathF.Max(5, a.Low))), 4); if (Dist(c.X, c.Z, c.AimX, c.AimZ) < 1.5f && c.Speed < 2) c.Leg = 1; return;
        }
        OnFans(ref c, a, c.AimX, c.AimZ, 1); c.Wheels = MathF.Min(1, c.Wheels + Dt / 2); var up = c.Y - _g.Drawn(c.X, c.Z) - a.Tall / 2; c.Rise = -MathF.Min(_d.Craft.Sink / 3, 0.6f + MathF.Max(0, up) * 0.4f); c.Y += c.Rise * Dt; NotUnder(ref c, a.Tall / 2); if (up < 0.1f) Stopped(k, ref c);
    }

    /// <summary>It stands on the ground again. Why it came home stays to be read until it flies again.</summary>
    private void Stopped(int k, ref CraftSlot c) { c.Aim = CraftAim.Stay; c.Doing = CraftDoing.Landed; c.Speed = 0; c.Home = false; c.Wait = CraftWhy.None; c.Held = 0; /* v0310-hangar */ OnGround(ref c); LetStripGo(c); CraftCame(k); }
}
