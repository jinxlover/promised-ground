using System.Numerics;

namespace Dirtside.Sim.Battle;

// v0.3.10 (v0310-strike, issue 78; docs/v0310/20-aircraft-plan.md 2.1, 3.3, 3.4 and 9): a Sparrow's pass over its part of a line, and what falls from it.
// The pass (StrikeFlies, called by FlyCraft in place of what it was told): down onto the line from behind its start, at craft.aircraft.work m/s, at its height for that load; what it carries is let go so that it falls on the line;
// then straight on and up. Off the line, or too early for the smoke: it goes round and comes again, three times at most.
// Every bomb leaves the aircraft itself, when it is its turn: one that is lost first takes the rest with it.
//   Cannon         two barrels, craftLoads.count rounds a second along a strip craftLoads.wide wide (CraftRound). Also a Billygoat's gun.
//   Bombs          craftLoads.count bombs, evenly along the line; each digs its hole and burns the ground round it.
//   Small bombs    the same, scattered over the whole width. No holes.
//   Fire bombs     a fire each, craftLoads.wide across, craftLoads.seconds long. It burns ours too.
//   Smoke          a cloud each.
//   Rockets        all at the greatest armoured bug beside the line (CraftRocketAway). Also a Billygoat's pods.
//   Big bomb       one. It buries itself, and goes off craftLoads.seconds later.
// "By" is a body's place, never an aircraft's: the man who pointed, or -1: nobody did (a Rocket bug known by its trail), and then the bugs learn nobody's place from it (CraftBurst). The aircraft's Number goes in Flying.Craft. One thread (StepWar). Nothing is made while the war runs.
public sealed partial class BattleSim
{
    // How a pass is flown: these go with the aircraft and its sight, not with the balance.
    private float CannonFrom => _d.Strike.CannonFrom; private float RocketsFrom => _d.Strike.RocketsFrom; private const float NoseOut = 5;
    /// <summary>True while a burst of an aircraft's is worked out: against a headquarters it does craft.vsHeart of its harm (BlastWalls). Its fires' too, while they burn one (BurnBugs, FlameWorks).</summary>
    [Save.Made("only while a burst is worked out")] private bool _fromCraft;
    /// <summary>True while a burst of an aircraft's is worked out that no man of ours pointed out: it stings and is counted as ours, but it points at nobody and is nobody's kill (Nobodys).</summary>
    [Save.Made("only while a burst is worked out")] private bool _unpointed;
    private float OnHeart(BattleData.BuildingData d) => _fromCraft && d.Does == Purpose.Headquarters ? Math.Clamp(_d.Craft.VsHeart, 0, 1) : 1;

    // ---- When and from where

    private static float PassHeight(CraftLoad load, BattleData.AircraftData a) => MathF.Max(10, load is CraftLoad.Cannon or CraftLoad.Rockets ? a.Low : a.High);
    private static float FallFor(float height) => MathF.Max(0.3f, MathF.Sqrt(2 * MathF.Max(0.5f, height) / global::Dirtside.Sim.Planet.Gravity));
    /// <summary>How far before the start of its part it lets the first thing go (m).</summary>
    private float LetAt(CraftLoad load, BattleData.AircraftData a) => load switch { CraftLoad.Cannon => CannonFrom, CraftLoad.Rockets => RocketsFrom, _ => a.Work * FallFor(PassHeight(load, a)) };
    /// <summary>How far before the start it still is when the first thing bursts there: a bomb bursts as it passes, rounds and rockets before that.</summary>
    private float Before(CraftLoad load) => load switch { CraftLoad.Cannon => CannonFrom - 20, CraftLoad.Rockets => RocketsFrom - 110, _ => 0 };

    /// <summary>Where its run to a line that starts at x, z and goes along ux, uz begins: far enough out to slow down from its full speed and to line up, or as far as the map allows.</summary>
    private Vector2 RunStart(float x, float z, float ux, float uz, CraftLoad load)
    {
        var a = _d.Aircraft[(int)CraftKind.Sparrow]; var far = SlowsIn(a.Speed, a) + LetAt(load, a) + 40 + TurnOf(a) * 1.5f; far = MathF.Min(far, WayIn(x, z, ux, uz)); return new(x - ux * far, z - uz * far);
    }
    /// <summary>The metres it needs to slow down from this speed to the one it works at.</summary>
    private float SlowsIn(float speed, BattleData.AircraftData a) => speed <= a.Work ? 0 : (speed * speed - a.Work * a.Work) / (2 * MathF.Max(0.5f, _d.Craft.Push));
    /// <summary>The seconds it needs for this many metres to the line, slowing down on the way.</summary>
    private float TimeIn(float metres, float speed, CraftLoad load, BattleData.AircraftData a)
    {
        var work = MathF.Max(20, a.Work); if (metres <= 0) return 0; if (speed <= work + 1) return metres / work; float slow = SlowsIn(speed, a), tail = LetAt(load, a) + 40; return metres >= slow + tail ? (metres - slow - tail) / speed + (speed - work) / MathF.Max(0.5f, _d.Craft.Push) + tail / work : metres / ((speed + work) / 2);
    }

    /// <summary>The seconds until Sparrow c is over start, if it is sent now: off the ground, to from, round into the line and along it, or straight in if it comes that way. What is still to be hung isn't counted
    /// (AsHung: the aircraft as it will be then). float.MaxValue: it has no way off the ground.</summary>
    private float GetsTo(in CraftSlot c, Vector2 from, Vector2 start, CraftLoad load)
    {
        var a = CraftKindOf(c); var turn = MathF.Max(0.1f, a.Turn); var t = 0f; float x = c.X, z = c.Z, yaw = c.Yaw; var line = MathF.Atan2(start.X - from.X, start.Y - from.Y); var (dx, dz) = MathF.SinCos(line);
        if (!Aloft(c)) { var roll = 0f; if (c.Doing == CraftDoing.Rolling) { var left = MathF.Max(0, 1 - c.Speed / LiftOff(c, a)); t = RollsFor(c, a) * left; roll = RunOf(c, a) * left; } else { t = LeavesIn(c); if (t == float.MaxValue) return t; LiftsFrom(c, a, ref x, ref z, ref yaw, ref roll); } t += 3; roll += 200; /* it climbs, straight on */ x += MathF.Sin(yaw) * roll; z += MathF.Cos(yaw) * roll; }
        var to = MathF.Atan2(from.X - x, from.Y - z); var round = MathF.Abs(Angle(yaw, to)) * 0.5f / turn + Dist(x, z, from.X, from.Y) / MathF.Max(20, a.Speed) + MathF.Abs(Angle(to, line)) * 0.5f / turn + TimeIn(Vector2.Distance(from, start), a.Speed, load, a);
        var ahead = (start.X - x) * dx + (start.Y - z) * dz; var aside = MathF.Abs((x - start.X) * dz - (z - start.Y) * dx); var off = MathF.Abs(Angle(yaw, line)); if (ahead > LetAt(load, a) + 150 && aside < ahead * 0.6f && off < 1.6f) round = MathF.Min(round, MathF.Sqrt(ahead * ahead + aside * aside) / 95 + off * 0.5f / turn); return t + round;
    }
    /// <summary>Sparrow k as it will be when this load hangs under it: so heavy, so long a run.</summary>
    private CraftSlot AsHung(int k, CraftLoad load) { var c = _craft[k]; var passes = PassesFor(c, load); c.Load = load > CraftLoad.Cannon ? load : CraftLoad.Crew; c.Passes = (byte)passes; return c; }
    /// <summary>Where the run of a Sparrow that still stands would begin now, which way, and how long it is.</summary>
    private void LiftsFrom(in CraftSlot c, BattleData.AircraftData a, ref float x, ref float z, ref float yaw, ref float roll)
    {
        var s = StripAt(c.Strip); if (s < 0) return; ref readonly var t = ref _strips[s]; StripFrom(t, x, z, out var at, out var aside, out _); if (!RunsFrom(c, a, s, aside >= 0 ? 1 : -1, at, out _, out var from, out var to)) return; StripPlace(t, from, 0, out x, out _, out z); yaw = MathF.Atan2(t.ToX - t.X, t.ToZ - t.Z) + (to < from ? MathF.PI : 0); roll = RunOf(c, a);
    }

    /// <summary>If it turned into its run now: does it come onto the line in time to let go there, and in how many seconds does the first thing burst? Flown ahead in steps of a tenth of a second by the very rule StrikeFlies flies by.</summary>
    private bool LinesUp(in CraftSlot c, in StrikeSlot s, BattleData.AircraftData a, float dx, float dz, out float bursts)
    {
        const float Step = 0.1f; var letAt = LetAt(s.Load, a); var work = MathF.Max(20, a.Work); var push = MathF.Max(0.5f, _d.Craft.Push); var line = MathF.Atan2(dx, dz); bursts = 0; float along = (c.X - s.X) * dx + (c.Z - s.Z) * dz, aside = (c.X - s.X) * dz - (c.Z - s.Z) * dx, yaw = Angle(line, c.Yaw), v = c.Speed; if (along > -letAt - 50) return false;
        for (var n = 0; n < 400; n++)
        {
            v += Math.Clamp(MathF.Min(a.Speed, MathF.Sqrt(work * work + 2 * push * MathF.Max(0, -along - letAt - 40))) - v, -push * Step, push * Step); var want = MathF.Atan2(-aside, MathF.Max(90, MathF.Abs(aside) * 1.5f)); yaw += Math.Clamp(Angle(yaw, want) * 2, -a.Turn, a.Turn) * Step; aside += MathF.Sin(yaw) * v * Step; along += MathF.Cos(yaw) * v * Step;
            if (along >= -letAt) { bursts = (n + 1) * Step + (letAt - Before(s.Load)) / work; return MathF.Abs(aside) < 6 && MathF.Abs(Angle(0, yaw)) < 0.1f; }
        }
        return false;
    }

    /// <summary>The seconds until Sparrow k, kept for line c, is over the start of its own part.</summary>
    private float LineIn(int k, in CallSlot c)
    {
        ref readonly var s = ref _strike[k]; ref readonly var f = ref _craft[k]; var a = CraftKindOf(f); LineWay(c, out var dx, out var dz); var aside = Dist(c.X, c.Z, s.X, s.Z) / MathF.Max(20, a.Work);
        if (s.Leg >= StrikeLeg.RunsIn) return TimeIn((s.X - f.X) * dx + (s.Z - f.Z) * dz, f.Speed, s.Load, a); var t = MathF.Min(600, GetsTo(s.Leg == StrikeLeg.Hangs ? AsHung(k, s.Load) : f, RunStart(c.X, c.Z, dx, dz, c.Load), new(c.X, c.Z), c.Load)) + aside;
        if (s.Leg == StrikeLeg.Hangs) { t += MathF.Min(MathF.Max(600, _d.Strike.Loads), ReadyIn(k, s.Load)); if (HangarAt(f.Hangar) is var h and >= 0 && f.Goes != CraftGoes.Nowhere) t += WayBack(f, _hangars[h]); } return t;
    }

    /// <summary>How many seconds too early its first burst would come, for the smoke, if it ran in now (below 0: in time).</summary>
    private float LateBy(int k, in CallSlot c) { var may = MayBurst(c); return may == float.MaxValue ? 999 : may - (_tick * Dt + LineIn(k, c) - Before(c.Load) / MathF.Max(20, CraftKindOf(_craft[k]).Work)); }

    /// <summary>Another one runs in to the same line less than this many seconds before or after Sparrow k. ahead: only one before it.</summary>
    private bool TooClose(int k, in CallSlot c, float seconds, bool ahead = false)
    {
        var work = MathF.Max(20, CraftKindOf(_craft[k]).Work); var mine = LineIn(k, c) - Dist(c.X, c.Z, _strike[k].X, _strike[k].Z) / work;
        for (var j = 0; j < _strike.Length; j++) { if (j == k || _strike[j].Call != c.Serial || _strike[j].Leg is not (StrikeLeg.RunsIn or StrikeLeg.Drops)) continue; var d = mine - (LineIn(j, c) - Dist(c.X, c.Z, _strike[j].X, _strike[j].Z) / work); if (ahead ? d > 0 && d < seconds || d == 0 && j < k : MathF.Abs(d) < seconds) return true; } return false;
    }

    // ---- The pass

    /// <summary>FlyCraft: a tick of a Sparrow's run, pass or climb away, in place of what it was told. False: it does none of these now.</summary>
    private bool StrikeFlies(int k, ref CraftSlot c, BattleData.AircraftData a)
    {
        ref var s = ref _strike[k]; if (s.Leg < StrikeLeg.RunsIn || c.Home) return false; var now = _tick * Dt; LookAheadOf(k, ref c); c.Wheels = MathF.Max(0, c.Wheels - Dt / 4);
        if (s.Leg == StrikeLeg.Climbs) { c.Doing = CraftDoing.Flying; c.Firing = false; c.Doors = MathF.Max(0, c.Doors - Dt); OnWings(ref c, a, c.X + MathF.Sin(c.Yaw) * 300, c.Z + MathF.Cos(c.Yaw) * 300, WithEngines(c, a.Speed)); ToHeight(ref c, OverLand(c, _d.Craft.Cruise), 4); return true; }
        var j = LineAt(s.Call); if (j < 0 || _calls[j].Stage == (byte)CallStage.Off) return false; ref var line = ref _calls[j]; LineWay(line, out var dx, out var dz); var work = MathF.Max(20, a.Work); var letAt = LetAt(s.Load, a); float along = (c.X - s.X) * dx + (c.Z - s.Z) * dz, aside = (c.X - s.X) * dz - (c.Z - s.Z) * dx;
        var speed = MathF.Min(WithEngines(c, a.Speed), MathF.Sqrt(work * work + 2 * MathF.Max(0.5f, _d.Craft.Push) * MathF.Max(0, -along - letAt - 40))); var runs = s.Leg == StrikeLeg.RunsIn; var late = runs && along > -700 ? LateBy(k, line) : 0; /* further out its turn onto the line isn't in that sum */ if (runs && (late > 0 || TooClose(k, line, _d.Strike.ApartRun, ahead: true))) speed = MathF.Min(speed, MathF.Max(work * 0.8f, a.LiftLight * 1.05f)); // a little slower, for the smoke or for the one before it
        var lead = along + MathF.Max(90, MathF.Abs(aside) * 1.5f); OnWings(ref c, a, s.X + dx * lead, s.Z + dz * lead, speed); ToHeight(ref c, OverLand(c, PassHeight(s.Load, a)), 4); if (s.Load == CraftLoad.BigBomb && along > -letAt - work * 3) c.Doors = MathF.Min(1, c.Doors + Dt); along = (c.X - s.X) * dx + (c.Z - s.Z) * dz;
        if (runs)
        {
            c.Doing = CraftDoing.Flying; if (late > 4) { RoundAgain(k); return true; } if (along < -letAt) return true; aside = (c.X - s.X) * dz - (c.Z - s.Z) * dx; // its moment has come: on the line, and not before the smoke has stood long enough
            if (MathF.Abs(aside) > 8 || MathF.Abs(Angle(c.Yaw, MathF.Atan2(dx, dz))) > 0.12f || now + MathF.Max(0, -along - Before(s.Load)) / MathF.Max(20, c.Speed) < MayBurst(line) - 0.1f) { RoundAgain(k); return true; }
            if (!line.Begun && NothingLeft(line)) { LineOver(ref line, now, CraftWhy.BugsGone); return true; } s.Leg = StrikeLeg.Drops; s.Since = now;
        }
        c.Doing = CraftDoing.Attacking; if (LetsGo(k, ref c, ref s, ref line, along, dx, dz, now) || along > Dist(s.X, s.Z, s.ToX, s.ToZ) + 100) { PassSpent(ref c, s.Load); s.Leg = StrikeLeg.Climbs; s.Since = now; c.Firing = false; } return true;
    }

    /// <summary>So high over the ground below, and as high as it may need over what is ahead. No levels apart, as on the way: those of one line fly behind each other.</summary>
    private float OverLand(in CraftSlot c, float over) => MathF.Max(_g.Drawn(c.X, c.Z) + over, c.Top + MathF.Min(over, _d.Craft.Clear));

    /// <summary>Bugs stood on the line when it was drawn, or a Rocket bug's mark, and now there is nothing of theirs on it. The crew look for themselves: that none of our men sees the place any more doesn't make it empty. Smoke
    /// and fire are for the ground: they fall all the same.</summary>
    private bool NothingLeft(in CallSlot c)
    {
        if (!c.Had && !c.Known && c.Bug == 0 || c.Load is CraftLoad.Smoke or CraftLoad.FireBombs) return false; var mark = StrikeMark(c.Load, c.X, c.Z, c.ToX, c.ToZ); if (BugWorksIn(mark, 4)) return false;
        for (var i = FirstBug; i < _b.Length; i++) { ref readonly var b = ref _b[i]; if (b.Alive && !b.Gone && !InBuilding(b) && mark.Holds(new(b.X, b.Z), 15)) return false; } return true;
    }

    /// <summary>It leaves its run and comes again from where that begins. What it has let go it has let go: next time it goes on from there. Too often: home.</summary>
    private void RoundAgain(int k)
    {
        ref var c = ref _craft[k]; ref var s = ref _strike[k]; c.Firing = false; c.Doors = 0; if (s.Load == CraftLoad.Cannon && s.Let > 0) { LeavesLine(k); HomeCraft(k, HasOn(c, CraftLoad.Crew) ? CraftWhy.None : CraftWhy.Spent); return; } // half a belt fired is a belt gone
        if (c.Doing == CraftDoing.Attacking) c.Doing = CraftDoing.Flying; if (++s.Tries > _d.Strike.Tries || LineAt(s.Call) is not (var j and >= 0)) { LeavesLine(k); HomeCraft(k, CraftWhy.NoLine); return; }
        s.Leg = StrikeLeg.Comes; s.Since = _tick * Dt; ref readonly var line = ref _calls[j]; LineWay(line, out var dx, out var dz); var from = RunStart(line.X, line.Z, dx, dz, line.Load); SendCraft(k, from.X, from.Y);
    }

    /// <summary>It has shaken off a Rocket bug's dart, and a box of clinker is left: round once more, and from another side if the way was the crew's choice (that bug's ring may be known now). The way the player drew stays.</summary>
    partial void CraftShookOff(int k)
    {
        if (_strike[k].Call == 0) return; if (_strike[k].Leg is StrikeLeg.RunsIn or StrikeLeg.Drops) RoundAgain(k);
        if (_strike[k].Leg != StrikeLeg.Comes || LineAt(_strike[k].Call) is not (var j and >= 0)) return; ref var line = ref _calls[j]; if (line.Stage == (byte)CallStage.Off || !LaidAnew(ref line, (line.X + line.ToX) / 2, (line.Z + line.ToZ) / 2)) return;
        if (line.Stage == (byte)CallStage.Marking && !line.Known && WhoPoints(line.X, line.Z, line.ToX, line.ToZ, out var x, out var z) is var i and >= 0) { line.Marker = line.By = i; line.SeeX = x; line.SeeZ = z; } // not pointed out yet: a place on the line as it lies now
        else if (line.Stage is (byte)CallStage.Falling or (byte)CallStage.Coming && FromLine(line, line.SeeX, line.SeeZ) > _d.Strike.Aside) PointAnew(ref line); // the smoke stands aside of it now: pointed out again there
        else if (line.Stage == (byte)CallStage.Coming) { line.SmokeAt = _tick * Dt; line.Of = MathF.Max(_d.Craft.SmokeLeast, LineIn(k, line)); } // other ground lies under it now: the full craft.smokeLeast seconds again, for whoever stands there
    }

    /// <summary>One pass of this load is gone.</summary>
    private static void PassSpent(ref CraftSlot c, CraftLoad load)
    {
        if (load == CraftLoad.Cannon) { if (c.Belts > 0) c.Belts--; return; } if (c.Load != load || c.Passes == 0) return; c.Passes--; if (c.Passes == 0) c.Load = CraftLoad.Crew; // else its wreck would go up as a full one's
    }

    // ---- What it lets go

    /// <summary>What falls or flies now. along: metres from the start of its part (below 0: before it). True: all of this pass is gone.</summary>
    private bool LetsGo(int k, ref CraftSlot c, ref StrikeSlot s, ref CallSlot line, float along, float dx, float dz, float now)
    {
        if (LoadRow(s.Load) is not { } row) return true; var by = LineBy(line); var len = Dist(s.X, s.Z, s.ToX, s.ToZ); var count = Math.Clamp(row.Count, 1, 255); var wide = MathF.Max(0, row.Wide) / 2; var edge = _g.Half - 2;
        if (s.Load == CraftLoad.Cannon)
        {
            var at = along + CannonFrom; if (at >= len) return true; if (at < 0) return false; c.Firing = true; s.Let = 1; s.Owed += count * Dt; for (; s.Owed >= 1; s.Owed--)
            {
                var m = at + _dice.Range(-1.5f, 1.5f); var off = _dice.Range(-wide, wide) * 0.8f; float x = Math.Clamp(s.X + dx * m + dz * off, -edge, edge), z = Math.Clamp(s.Z + dz * m - dx * off, -edge, edge); Begins(ref line, CraftRound(k, new(c.X + dx * NoseOut, c.Y - 1.2f, c.Z + dz * NoseOut), x, z, by));
            }
            return false;
        }
        if (s.Load == CraftLoad.Rockets)
        {
            if (s.Let >= count) return true; if ((_tick + k) % 2 != 0) return false; var at = RocketsAt(ref s, c, wide, dx, dz, len); float gx = at.X - c.X, gz = at.Z - c.Z; if (gx * dx + gz * dz > RocketsFrom && along < len - RocketsFrom) return false; // not near enough yet
            var side = (s.Let % 2 == 0 ? 1 : -1) * (2.2f + s.Let / 2 * 0.6f); var from = new Vector3(c.X + dz * side, c.Y - 0.9f, c.Z - dx * side); CraftRocketAway(k, from, at, by); s.Let++; Begins(ref line, now + SalvoMotor.TimeTo(Vector3.Distance(from, at))); return s.Let >= count;
        }
        // All that falls: the next one goes when it would land on its place, as it flies on with the aircraft's own speed until then.
        var fall = FallFor(c.Y - 1 - _g.Drawn(Math.Clamp(c.X + dx * c.Speed * 3, -edge, edge), Math.Clamp(c.Z + dz * c.Speed * 3, -edge, edge))); var (what, kind, size, scatter) = s.Load switch
        {
            CraftLoad.SmallBombs => (CraftSmallBomb, RoundKind.SmallBomb, row.Kg, wide), CraftLoad.FireBombs => (CraftFireCan, RoundKind.FireCan, 0f, 1.5f), CraftLoad.Smoke => (CraftSmokeCan, RoundKind.SmokeCan, 0f, 1.5f), CraftLoad.BigBomb => (CraftBigBomb, RoundKind.BigBomb, row.Kg, 1f), _ => (CraftBomb, RoundKind.FlightBomb, row.Kg, 2f),
        };
        while (s.Let < count)
        {
            var m = (s.Let + 0.5f) / count * len; if (along < m - c.Speed * fall) return false; var off = _dice.Range(-scatter, scatter); m += s.Load == CraftLoad.BigBomb ? 0 : _dice.Range(-1, 1) * MathF.Min(2, len / count / 2); float x = Math.Clamp(s.X + dx * m + dz * off, -edge, edge), z = Math.Clamp(s.Z + dz * m - dx * off, -edge, edge);
            var hook = s.Load == CraftLoad.BigBomb ? 0 : (s.Let % 2 == 0 ? 1 : -1) * (1.4f + s.Let / 2 % 3); CraftDrop(k, (byte)what, kind, new(c.X + dz * hook, c.Y - 1, c.Z - dx * hook), x, z, fall, by, size); s.Let++; Begins(ref line, now + fall); if (s.Load == CraftLoad.BigBomb) Begins(ref line, now + fall + MathF.Max(0, row.Seconds) + 0.2f);
        }
        return true;
    }

    /// <summary>Something will burst on the line at battle second at: the first of all is when it lands, the last when it is over.</summary>
    private static void Begins(ref CallSlot c, float at) { if (!c.Begun) { c.Begun = true; c.Lands = at; } c.Falls = MathF.Max(c.Falls, at); c.Until = MathF.Max(c.Until, at); }

    /// <summary>Aircraft k lets something fall from there, to land at x, z in fall seconds.</summary>
    private void CraftDrop(int k, byte what, RoundKind kind, Vector3 from, float x, float z, float fall, int by, float size)
    {
        var was = _flyN; Launch(what, x, z, fall, by, MathF.Max(0, size), new RoundFrom(from.X, from.Y, from.Z, _tick * Dt, kind)); if (_flyN > was) _fly[was].Craft = _craft[k].Number;
    }

    /// <summary>One round of an aircraft's 30 mm, from its muzzle to x, z: for a Sparrow's pass and a Billygoat's gun. by: a body's place (who pointed; -1: nobody). Gives the battle second it strikes.</summary>
    private float CraftRound(int k, Vector3 muzzle, float x, float z, int by)
    {
        var y = _g.Drawn(x, z); var way = new Vector3(x, y, z) - muzzle; var far = MathF.Max(1, way.Length()); var t = MathF.Max(0.05f, far / MathF.Max(50, _d.Strike.CannonSpeed)); _h.Add(new Happening(HappeningKind.Shot, _dice.Unit() * 0.98f, -_craft[k].Number, -1, CraftShell, muzzle.X, muzzle.Z, muzzle.Y - _g.Drawn(muzzle.X, muzzle.Z), way / far, 30)); Tally.Shots++;
        CraftDrop(k, CraftShell, RoundKind.CraftCannon, muzzle, x, z, t, by, 0); return _tick * Dt + t;
    }

    /// <summary>One rocket leaves aircraft k from there for at (a place, its height above sea level): a Sparrow's, or a Billygoat's. The Sower's motor; its own burst, and no fire (Burst). The Shot and the Blast both carry the
    /// aircraft's Number, below nought: that is how the picture knows whose rocket ended.</summary>
    private void CraftRocketAway(int k, Vector3 from, Vector3 at, int by)
    {
        float gx = at.X - from.X, gz = at.Z - from.Z; var flat = MathF.Max(1, MathF.Sqrt(gx * gx + gz * gz)); var pitch = RocketPath.Elevation(SalvoMotor, flat, at.Y - from.Y, -0.8f, 0.5f) + _dice.Range(-0.004f, 0.004f); var dir = RocketPath.Along(MathF.Atan2(gx, gz) + _dice.Range(-0.005f, 0.005f), pitch); var number = _craft[k].Number;
        _h.Add(new Happening(HappeningKind.Shot, 0, -number, -1, SalvoShot, from.X, from.Z, from.Y - _g.Drawn(from.X, from.Z), dir, 122)); Tally.Shots++; if (_rocketN == _rockets.Length) { RocketsLost++; return; }
        _rockets[_rocketN++] = new RocketFlight { X = from.X, Y = from.Y, Z = from.Z, DX = dir.X, DY = dir.Y, DZ = dir.Z, Age = 0, By = by, Id = number, Kind = 2 };
    }

    /// <summary>Where the next rocket goes: the greatest armoured bug within half the load's width of its part of the line that our side or its crew can see, where it will be when the rocket is there; none: the greatest bug; none: the
    /// line itself. It keeps to one until that is dead.</summary>
    private Vector3 RocketsAt(ref StrikeSlot s, in CraftSlot c, float wide, float dx, float dz, float len)
    {
        var i = s.Target1 > 0 ? SlotOf(s.Target1 - 1) : -1; if (i < 0 || !_b[i].Alive || _b[i].Gone)
        {
            i = -1; s.Target1 = 0; var best = 0f; var mark = new LandMark(new Vector2((s.X + s.ToX) / 2, (s.Z + s.ToZ) / 2), new Vector2(dx, dz), 2 * wide, len, 0, MarkShape.Walk); for (var n = FirstBug; n < _b.Length; n++)
            {
                ref readonly var b = ref _b[n]; if (!b.Alive || b.Gone || InBuilding(b) || !mark.Holds(new(b.X, b.Z))) continue; var much = _d.Kinds[b.Kind].Radius + (HardBug(b) ? 100 : 0); if (much <= best || !Watched(b.X, b.Z) && (TreesHide(b.X, b.Z) || HillBetween(c.X, c.Y, c.Z, b.X, _g.Drawn(b.X, b.Z) + 1, b.Z))) continue; best = much; i = n;
            }
            if (i >= 0) s.Target1 = _b[i].Id + 1;
        }
        var edge = _g.Half - 2; float x, z, up = 0.2f; if (i >= 0) { ref readonly var b = ref _b[i]; var t = SalvoMotor.TimeTo(Dist(c.X, c.Z, b.X, b.Z)); x = b.X + b.VX * t; z = b.Z + b.VZ * t; up = _d.Kinds[b.Kind].Height * 0.4f; } else { x = (s.X + s.ToX) / 2 + _dice.Range(-6, 6); z = (s.Z + s.ToZ) / 2 + _dice.Range(-6, 6); }
        x = Math.Clamp(x, -edge, edge); z = Math.Clamp(z, -edge, edge); return new(x, _g.Drawn(x, z) + up, z);
    }

    // ---- What it does where it lands

    partial void CraftBlast(int what, float size, ref (float Kg, float Damage, float Pen) r)
    {
        if (!FromCraft(what) || LoadRow((CraftLoad)(what - CraftShell + 1)) is not { } row) return; var kg = what == CraftRocket ? _d.Launcher.Kg : what is CraftFireCan or CraftSmokeCan ? 0.3f : MathF.Max(0.05f, row.Kg); r = (size > 0 ? size : kg, size > kg ? row.Damage * MathF.Sqrt(size / kg) : row.Damage, row.Pen); // a whole load going up in a wreck (Cooks) is more than one of it
    }
    partial void CraftVs(int what, ref float vs) { if (FromCraft(what) && LoadRow((CraftLoad)(what - CraftShell + 1)) is { } row) vs = MathF.Max(0, row.VsBuildings); }

    partial void CraftLands(in Flying f, float at, ref bool took)
    {
        if (!FromCraft(f.What) || f.What == CraftRocket) return; took = true; var row = LoadRow((CraftLoad)(f.What - CraftShell + 1)); if (row is null) return; switch (f.What)
        {
            case CraftSmokeCan: { var cloud = f; cloud.By = Math.Max(0, f.By); cloud.At = MathF.Max(1, row.Wide); Puff(cloud, at, MathF.Max(1, row.Seconds)); return; }
            case CraftFireCan: CraftBurst(f.X, f.Z, 0.1f, f.What, f.By, -1, at, 0, f.Craft); LeaveFire(f.X, f.Z, f.By, at, MathF.Max(0.5f, row.Wide / 2), row.Seconds, _d.Flame.Hot, ours: true); return;
            case CraftBigBomb when f.Round != RoundKind.None && row.Seconds > 0: // it has buried itself: a small hole, and then the seconds run
            {
                GroundCrater(f.X, f.Z, 0.8f, Side.Nobody); _h.Add(new Happening(HappeningKind.Ground, at, -1, -1, (ushort)GroundShape.Crater, f.X, f.Z, 0, default, 0.8f)); var was = _flyN; Launch(CraftBigBomb, f.X, f.Z, row.Seconds, f.By, f.At); if (_flyN > was) _fly[was].Craft = f.Craft; return;
            }
        }
        CraftBurst(f.X, f.Z, 0.1f, f.What, f.By, -1, at, f.At, f.Craft); if (f.What is not (CraftBomb or CraftBigBomb) || _field.Land is not { } earth || Oh.Scorch <= 0) return;
        var gr = _d.Ground; var hole = MathF.Min(gr.HoleMost, gr.HolePerRoot * MathF.Cbrt(MathF.Max(0.1f, f.At > 0 ? f.At : row.Kg)) + gr.HoleAdd); GroundScorch(earth, f.X, f.Z, MathF.Max(1, hole * Oh.Scorch), Side.Nobody);
    }

    /// <summary>Blast, for anything an aircraft dropped or fired. by below 0: nobody pointed it out (Blast wants a body: it gets 0, and _unpointed), so its happening names the aircraft (number), or body 0 would have its hits.</summary>
    private void CraftBurst(float x, float z, float up, int what, int by, int struck, float at, float size, int number)
    {
        var first = _h.Count; _fromCraft = true; _unpointed = by < 0; Blast(x, z, up, what, Math.Max(0, by), struck, at, size); _fromCraft = _unpointed = false; if (by < 0) NamesCraft(first, what, number);
    }
    /// <summary>The Blast of this munition told since happening first is an aircraft's, not a man's: its Number below nought (none known any more: the first there can be).</summary>
    private void NamesCraft(int first, int what, int number)
    {
        for (var n = first; n < _h.Count; n++) if (_h[n].Kind == HappeningKind.Blast && _h[n].What == what) { _h[n] = _h[n] with { Body = -Math.Max(FirstCraft, number) }; return; }
    }

    /// <summary>Burst (BattleSim.Rockets.cs), for a rocket of an aircraft's. number: the aircraft's, for the picture.</summary>
    private void CraftRocketBursts(float x, float z, float up, int by, int struck, float at, int number)
    {
        var first = _h.Count; CraftBurst(x, z, up, CraftRocket, by, struck, at, 0, number); NamesCraft(first, CraftRocket, number);
    }
}
