using System.Numerics;

namespace Dirtside.Sim.Battle;

// v0.3.10 (the whole-release review, "ground"): room for aircraft on the ground: whose way is shut and by what, where one stands clear of a strip and its lanes, and people who leave the plate when the lamps go red.
// One measure for all of it: a hull as long and as wide as craft.json says, turned as it stands. So a place is only chosen if the way to it is free by the very test that would stop the aircraft on it (RollShut), and nobody is
// parked where another must pass: never beside a lane, as there is no room between plate and lane.
// One thread, except where it says "any thread". Nothing is made.
public sealed partial class BattleSim
{
    private const string InTheWayWords = "In the way";
    /// <summary>Metres. Flat: a hull's corners may lie so far off the strip's plane; LaneEnd: so far past a lane's end one stands, beyond its own half length, as others turn off there.</summary>
    private const float FlatWithin = 0.35f, PastLaneEnd = 8;

    // ---- What is in the way

    /// <summary>How far a wreck reaches from its middle: a big dead bug by its size, an aircraft by its length; 0 for the rest (who asks takes 2 m for those).</summary>
    private float LiesHalf(int r) => _w!.Wrecks[r].Kind is >= WreckKind.Sparrow and <= WreckKind.LifterMach1 and var kind ? _d.Aircraft[Math.Clamp(kind - WreckKind.Sparrow, 0, _d.Aircraft.Length - 1)].Long / 2 : CarcassHalf(r);

    /// <summary>Aircraft k can't go straight from x0, z0 to x, z: another aircraft on the ground or a wreck is in its way, at most look metres before its nose, or where it would stand. What lies further on than that is
    /// not. stays: only what won't go by itself counts (an aircraft with nowhere to go, one that waits beside the strip, a wreck); else all.</summary>
    private bool RollShut(int k, float x0, float z0, float x, float z, float look, bool stays)
    {
        ref readonly var c = ref _craft[k]; var a = CraftKindOf(c); float dx = x - x0, dz = z - z0, far = MathF.Sqrt(dx * dx + dz * dz), half = a.Long / 2, wing = a.Wide / 2; if (far < 0.5f) return false; dx /= far; dz /= far; far = MathF.Min(far, look);
        for (var j = 0; j < _craft.Length; j++)
        {
            ref readonly var o = ref _craft[j]; if (j == k || o.Number == 0 || Aloft(o)) continue; var waits = o.Goes is CraftGoes.Nowhere or CraftGoes.Beside; if (stays && (!waits || o.Aim != CraftAim.Stay)) continue;
            float ox = o.X - x0, oz = o.Z - z0, ahead = ox * dx + oz * dz, off = MathF.Abs(ox * dz - oz * dx); if (ahead <= 0 || ahead > far + half + 20 || off > wing + 20) continue; // plainly not
            var b = CraftKindOf(o); float n = MathF.Sin(o.Yaw), s = MathF.Cos(o.Yaw), with = MathF.Abs(n * dx + s * dz), across = MathF.Abs(n * dz - s * dx); // its box, turned as it stands
            if (ahead > far + half + (b.Long * with + b.Wide * across) / 2 + 3 || off > wing + (b.Long * across + b.Wide * with) / 2 + 0.5f) continue;
            if (!waits && j > k && -ox * n - oz * s > 0 && MathF.Abs(ox * s - oz * n) <= (b.Wide + a.Long * across + a.Wide * with) / 2 + 0.5f) continue; // each in the other's way: the one before in the list goes on
            return true;
        }
        if (_w!.WreckCount == 0) return false; var list = _w.Wrecks; for (var r = 0; r < list.Length; r++)
        {
            if (!list[r].Used) continue; var lies = MathF.Max(2, LiesHalf(r)); float ox = list[r].X - x0, oz = list[r].Z - z0, ahead = ox * dx + oz * dz; if (ahead > 0 && ahead < far + half + lies && MathF.Abs(ox * dz - oz * dx) < wing + lies) return true; // labourers clear it (YardWrecks, StripWrecks)
        }
        return false;
    }
    /// <summary>On its way to x, z something is close before it, in its path.</summary>
    private bool InItsWay(int k, float x, float z) => RollShut(k, _craft[k].X, _craft[k].Z, x, z, 12, false);
    /// <summary>The same for the whole of the way, and only what won't go by itself.</summary>
    private bool NeverThere(int k, float x, float z) => RollShut(k, _craft[k].X, _craft[k].Z, x, z, float.MaxValue, true);

    /// <summary>A box meets a building, an outline, or the whole length of a line of them. Not an airstrip: whoever asks looks at those himself (StripNear, the metres and lanes of its own).</summary>
    private bool BuiltOn(float x, float z, float yaw, float halfWide, float halfDeep)
    {
        var list = _w!.Buildings; var own = MathF.Sqrt(halfWide * halfWide + halfDeep * halfDeep) + 0.5f; for (var n = 0; n < list.Count; n++)
        {
            var s = list[n]; if (s.Ruin && !s.Lies) continue; var d = KindOf(s); if (d.Does == Purpose.Airstrip) continue; float hw = MathF.Max(1, d.HalfWide), hd = s.Long > 0 ? s.Long / 2 : MathF.Max(1, d.HalfDeep), dx = s.X - x, dz = s.Z - z, far = own + hw + hd;
            if (dx * dx + dz * dz < far * far && BoxesMeet(x, z, yaw, halfWide, halfDeep, s.X, s.Z, s.Yaw, hw, hd, 0.5f)) return true;
        }
        return false;
    }
    /// <summary>A strip of ours, its lanes (laid or not), the ground for a hangar beside a lane that is laid, or the apron before a hangar lies within r metres.</summary>
    private bool StripNear(float x, float z, float r)
    {
        var wide = HangarLane.Mid + HangarLane.Half + r; for (var s = 0; s < _strips.Length; s++) if (_strips[s].Number != 0) { StripFrom(_strips[s], x, z, out var at, out var aside, out var length); if (at > -r && at < length + r && (MathF.Abs(aside) < wide || MathF.Abs(aside) < HangarLot.Mid + HangarLot.Half + r && !NoLaneBy(aside > 0 ? _strips[s].Right : _strips[s].Left, _strips[s], at, r))) return true; } return ApronUnder(x, z, 0, r, r, -1, 0) >= 0;
    }

    /// <summary>An aircraft of ours stands in this box, or comes straight down there: nothing is built on it (CanBuild, LieWhy).</summary>
    private bool CraftInBox(float x, float z, float yaw, float halfWide, float halfDeep)
    {
        for (var k = 0; k < _craft.Length; k++)
        {
            ref readonly var c = ref _craft[k]; if (c.Number == 0 || Downed(c.Doing)) continue; var a = CraftKindOf(c); var comes = Aloft(c); if (comes && (c.Aim != CraftAim.Land || NeedsRun(a))) continue;
            if (BoxesMeet(x, z, yaw, halfWide, halfDeep, comes ? c.AimX : c.X, comes ? c.AimZ : c.Z, c.Yaw, a.Wide / 2, a.Long / 2, 0.5f)) return true;
        }
        return false;
    }
    /// <summary>The same for a building order of ours.</summary>
    private bool CraftInBox(in Dirtside.Sim.Order o, BattleData.BuildingData d, bool line) => d.Whose == Side.Humans && (line ? CraftInBox((o.X + o.ToX) / 2, (o.Z + o.ToZ) / 2, LineYaw(o), MathF.Max(1.2f, d.HalfWide), Vector2.Distance(new(o.X, o.Z), new(o.ToX, o.ToZ)) / 2) : CraftInBox(o.X, o.Z, Faces(o), d.HalfWide, d.HalfDeep));

    // ---- Clear of a strip and its lanes

    /// <summary>Aircraft c stands on the plate of strip t, or in a lane beside it. soft: or so near beside a lane, or its end, that others can't pass or turn off there. side: only that side's lane counts (0: both).</summary>
    private bool BlocksStrip(in StripSlot t, in CraftSlot c, bool soft = false, int side = 0)
    {
        if (t.Number == 0) return false; StripFrom(t, c.X, c.Z, out var at, out var aside, out var length); if (at <= -10 || at >= length + 10) return false; var off = MathF.Abs(aside); var clear = ClearOf(c); if (off < clear - 0.6f) return true;
        if (off >= HangarLane.Mid + HangarLane.Half || side != 0 && side > 0 != aside > 0) return false; var lane = aside > 0 ? t.Right : t.Left; return soft ? !NoLaneBy(lane, t, at, CraftKindOf(c).Long / 2 + PastLaneEnd - 1) : off > clear + 1.5f && (lane >> PieceAt(t, at) & 1) != 0; // a metre less than AsidePlace and BesidePlace keep
    }
    /// <summary>The slot of the strip it is in the way of where it stands, whichever it is, -1: none.</summary>
    private int BlocksWhich(in CraftSlot c, bool soft) { for (var s = 0; s < _strips.Length; s++) if (BlocksStrip(_strips[s], c, soft)) return s; return -1; }

    /// <summary>The hull of aircraft c is over the floor of a hangar that isn't there any more, beside a lane of a strip: no other can be built there while it is. to: straight out onto that one's apron.</summary>
    private bool OnOldFloor(in CraftSlot c, out Vector2 to)
    {
        var apron = _d.Airstrip.Level / 2 + _d.Hangar.Lane + _d.Hangar.Apron / 2; var half = CraftKindOf(c).Long / 2 + 1; to = default;
        for (var h = 0; h < _hangars.Length; h++) if (_hangars[h].Number != 0) { HangarFrom(_hangars[h], c.X, c.Z, out var u, out var v); if (MathF.Abs(u) < _d.Airstrip.Piece / 2 && v > -_d.Hangar.Deep / 2 && v < _d.Hangar.Deep / 2 + _d.Hangar.Apron) return false; } // it is at one that is there
        for (var s = 0; s < _strips.Length; s++)
        {
            ref readonly var t = ref _strips[s]; if (t.Number == 0) continue; StripFrom(t, c.X, c.Z, out var at, out var aside, out var length); var off = MathF.Abs(aside); if (at < 0 || at >= length || off <= apron + 1 || off + half <= apron + _d.Hangar.Apron / 2 || off >= HangarLot.Mid + HangarLot.Half) continue;
            if (((aside > 0 ? t.Right : t.Left) >> PieceAt(t, at) & 1) == 0) continue; StripPlace(t, at, (aside < 0 ? -1 : 1) * apron, out to.X, out _, out to.Y); return true;
        }
        return false;
    }

    /// <summary>It stands where others must pass, or a hangar may be built again, and can't go on: one that rises straight up and is fit to does so, and comes down at home or beside the ship; any other begins to clear the strip or the floor it is on (StepsAside).</summary>
    private void GoesAside(int k)
    {
        ref var c = ref _craft[k]; if (Aloft(c) || BlocksWhich(c, true) < 0 && !OnOldFloor(c, out _)) return; var a = CraftKindOf(c); if (!NeedsRun(a) && FitToFly(c, a) && SendCraft(k, c.X, c.Z)) { c.Goes = CraftGoes.Nowhere; HomeCraft(k, CraftWhy.None); return; } c.Goes = CraftGoes.Aside; c.Held = 0;
    }
    private bool FitToFly(in CraftSlot c, BattleData.AircraftData a) => c.EnginesOut == 0 && c.Hp >= a.Health * _d.Craft.HurtHome;

    /// <summary>GoesIn, for one that clears the strip, when it has come to its last point. It finds no way at all: it stands again, and BaysGiven has it look anew in a second, for its own way in first.</summary>
    private void StepsAside(int k, ref CraftSlot c)
    {
        if ((_tick + k) % 4 != 0) return; var s = BlocksWhich(c, true); if (s < 0 && OnOldFloor(c, out var apron)) { if (!InItsWay(k, apron.X, apron.Y)) TaxiCraft(k, apron.X, apron.Y); return; } if (s < 0 && TurnsSquare(ref c)) return; if (s < 0 || !AsidePlace(k, s, out var to, out var over)) { StopsHere(ref c); return; } var far = Dist(c.X, c.Z, to.X, to.Y); if (far < 1) { StopsHere(ref c); c.InAgain = (int)_tick + 10 * ISimView.TicksPerSecond; return; } // no better place than this one
        if (over) { StripFrom(_strips[s], c.X, c.Z, out var at, out _, out _); StripFrom(_strips[s], to.X, to.Y, out var end, out _, out _); var now = _tick * Dt; if (!StripTaken(s, c.Number, false, now, MathF.Min(at, end) - 8, MathF.Max(at, end) + 8, now + far / MathF.Max(0.5f, _d.Craft.Taxi) + 2)) return; } // out of a lane and over the plate: it must have the strip to itself
        if (!InItsWay(k, to.X, to.Y)) TaxiCraft(k, to.X, to.Y);
    }

    /// <summary>It stands clear beside a strip, but askew: it turns where it stands until its nose points to the strip or away from it, as HullFits measured. False: it does so already, or stands somewhere else.</summary>
    private bool TurnsSquare(ref CraftSlot c)
    {
        for (var s = 0; s < _strips.Length; s++)
        {
            ref readonly var t = ref _strips[s]; if (t.Number == 0) continue; StripFrom(t, c.X, c.Z, out var at, out var aside, out var length); if (at < -70 || at > length + 70 || MathF.Abs(MathF.Abs(aside) - ClearOf(c)) > 1) continue;
            var yaw = MathF.Atan2(t.ToX - t.X, t.ToZ - t.Z) + MathF.PI / 2; if (MathF.Abs(Angle(c.Yaw, yaw)) > MathF.PI / 2) yaw += MathF.PI; if (MathF.Abs(Angle(c.Yaw, yaw)) < 0.06f) return false; AimCraft(ref c, CraftAim.Winch, c.X, c.Z, MathF.IEEERemainder(yaw, MathF.Tau)); return true;
        }
        return false;
    }

    /// <summary>Where aircraft k stands clear of strip s: the nearest place on a shoulder with no lane beside it, or past the strip's ends, with a free way to it: on level ground if there is any; then on a bank; then also past a hole.
    /// None: on the shoulder beside a lane, off the plate at least. over: the way there crosses the plate from outside it. False: no way at all.</summary>
    private bool AsidePlace(int k, int s, out Vector2 to, out bool over)
    {
        ref readonly var c = ref _craft[k]; ref readonly var t = ref _strips[s]; var a = CraftKindOf(c); StripFrom(t, c.X, c.Z, out var at, out var aside, out var length); var here = aside < 0 ? -1 : 1; var apart = a.Long + 4; var past = a.Long / 2 + 5; uint right = LaneToBe(t, 1), left = LaneToBe(t, -1); var most = (int)(length / apart) + 1;
        for (var pass = 0; pass < 3; pass++)
        {
            for (var m = 0; m <= most; m++) for (var way = m == 0 ? 1 : -1; way <= 1; way += 2) for (var n = 0; n < 2; n++)
            {
                var side = n == 0 ? here : -here; var metre = at + way * m * apart; if (metre < a.Wide / 2 || metre > length - a.Wide / 2 || !NoLaneBy(side > 0 ? right : left, t, metre, a.Long / 2 + PastLaneEnd)) continue; if (StandsAside(k, s, at, aside, metre, side, pass, out to, out over)) return true;
            }
            for (var m = 0; m < 3; m++) for (var end = 0; end < 2; end++) for (var n = 0; n < 2; n++) if (StandsAside(k, s, at, aside, (end == 0) == (at < length / 2) ? -past - m * apart : length + past + m * apart, n == 0 ? here : -here, pass, out to, out over)) return true;
        }
        StripRun(t, out var run, out _); var link = (t.Open & 2) != 0 ? MathF.Max(LinkAt, run) : run + _d.Airstrip.Full; // where the others go onto the plate: never there
        for (var m = 0; m < 10; m++) for (var way = m == 0 ? 1 : -1; way <= 1; way += 2) for (var n = 0; n < 2; n++) { var metre = at + way * m * apart; if (metre >= 1 && metre <= length - 1 && MathF.Abs(metre - link) >= apart && StandsAside(k, s, at, aside, metre, n == 0 ? here : -here, 2, out to, out over)) return true; }
        to = default; over = false; return false;
    }
    /// <summary>No lane lies, or will lie, beside metre within reach of it. lane: LaneToBe.</summary>
    private static bool NoLaneBy(uint lane, in StripSlot t, float metre, float reach) { if (lane == 0) return true; var from = PieceAt(t, metre - reach); for (var p = from; p <= PieceAt(t, metre + reach); p++) if ((lane >> p & 1) != 0) return false; return true; }

    /// <summary>AsidePlace: it may stand at that metre, so far aside as clears the plate, and its way there from metre at, aside metres to the side, is free.</summary>
    private bool StandsAside(int k, int s, float at, float aside, float metre, int side, int pass, out Vector2 to, out bool over)
    {
        ref readonly var c = ref _craft[k]; ref readonly var t = ref _strips[s]; var wide = _d.Airstrip.Wide / 2; var off = MathF.Abs(aside); over = off >= wide && side > 0 != aside > 0; StripPlace(t, metre, side * ClearOf(c), out to.X, out _, out to.Y);
        if (pass < 2) // not through a hole: in the plate it crosses, or in the lane it goes along
        {
            uint bits = 0, holes = over || off < wide ? t.Broken : (side > 0 ? t.RightHoles : t.LeftHoles); for (var p = PieceAt(t, MathF.Min(at, metre)); p <= PieceAt(t, MathF.Max(at, metre)); p++) bits |= 1u << p; if ((holes & bits) != 0) return false;
        }
        return !NeverThere(k, to.X, to.Y) && HullFits(k, t, metre, side, pass == 0 ? FlatWithin : _d.Airstrip.Cut);
    }

    /// <summary>Aircraft k, nose to the strip or away from it, has room at that metre, as far aside as clears the plate: no other aircraft, nothing built, no water, and its ground no further off the strip's plane than uneven.</summary>
    private bool HullFits(int k, in StripSlot t, float metre, int side, float uneven)
    {
        var a = CraftKindOf(_craft[k]); var aside = side * ClearOf(_craft[k]); var edge = _g.Half - 20; StripPlace(t, metre, aside, out var x, out _, out var z); if (MathF.Abs(x) > edge || MathF.Abs(z) > edge || CraftStands(k, x, z, a.Long + 3)) return false; var yaw = MathF.Atan2(t.ToX - t.X, t.ToZ - t.Z) + MathF.PI / 2;
        for (var i = -1; i <= 1; i++) for (var j = -1; j <= 1; j++) { StripPlace(t, metre + i * a.Wide / 2, aside + j * a.Long / 2, out var px, out var plane, out var pz); if (MathF.Abs(_g.Drawn(px, pz) - plane) > uneven || _g.Water(px, pz) > 0) return false; }
        return !BuiltOn(x, z, yaw, a.Wide / 2, a.Long / 2);
    }

    /// <summary>An aircraft that stands at metre at, aside metres to the side, crosses to the lane on that side to come to piece n: where (LeavesAt), and if something that won't go by itself is in the way there, the nearest other metre
    /// where the way is free. False: the lane has a hole or isn't there.</summary>
    private bool CrossesAt(int k, int s, int side, int n, float at, float aside, out float metre)
    {
        if (!LeavesAt(s, side, n, at, aside, out metre)) return false; if (!CrossShut(k, s, side, metre, aside)) return true; var first = metre; var apart = CraftKindOf(_craft[k]).Long + 4; var plate = MathF.Abs(aside) < _d.Airstrip.Wide / 2;
        for (var m = 1; m <= 8; m++) for (var way = -1; way <= 1; way += 2) if (LaneRound(_strips[s], side, n, first + way * m * apart, out var next) && MathF.Abs(next - first) > 1 && LaneSound(s, side, PieceAt(_strips[s], next), n) && (!plate || StripSound(s, at, next)) && !CrossShut(k, s, side, next, aside)) { metre = next; return true; }
        metre = first; return true; // nowhere: it waits there, so long as it may (GivesUpIn)
    }
    private bool CrossShut(int k, int s, int side, float metre, float aside) { StripPlace(_strips[s], metre, aside, out var x0, out _, out var z0); LanePlace(s, side, metre, out var x, out _, out var z); return RollShut(k, x0, z0, x, z, float.MaxValue, true); }

    /// <summary>On its way in it stood still for craft.before seconds in all: it makes room for the others, and tries again as long after.</summary>
    private void GivesUpIn(int k) { ref var c = ref _craft[k]; c.Held = 0; c.Aim = CraftAim.Stay; c.Speed = 0; var aside = c.Goes == CraftGoes.Aside; LetStripGo(c); StopsHere(ref c); c.InAgain = (int)_tick + (int)(_d.Craft.Before * ISimView.TicksPerSecond); if (!aside) GoesAside(k); }

    /// <summary>A hole opened in the lane between it and where it goes along it.</summary>
    private bool LaneCutAhead(in CraftSlot c)
    {
        var s = c.Goes == CraftGoes.Lane && HangarAt(c.Hangar) is var h and >= 0 ? StripAt(_hangars[h].Strip) : StripAt(c.Strip); if (s < 0) return false; StripFrom(_strips[s], c.X, c.Z, out var at, out var aside, out _); StripFrom(_strips[s], c.AimX, c.AimZ, out var to, out _, out _); return !LaneSound(s, aside < 0 ? -1 : 1, PieceAt(_strips[s], at), PieceAt(_strips[s], to));
    }

    // ---- People leave the plate when its lamps go red

    /// <summary>By strip: how many looks (two a second, only while its lamps were red) somebody of ours has been on the plate and didn't go. Somebody who can't walk, a truck nobody drives. From StaysMost on they stay, and it counts
    /// the looks since the lamps went off.</summary>
    [Save.Made("counted again")] private readonly int[] _stripStays = new int[MostStrips];
    /// <summary>StrikeCount, twice a second. says: what is on the plate now. Only the part an aircraft waits for counts: nobody leaves the rest.
    /// With the lamps off nobody can tell who would go at them, so craft.before seconds later it is tried again.</summary>
    private void StripStays(int s, int craft, StripSays says)
    {
        ref readonly var t = ref _strips[s]; if (says != StripSays.People) { _stripStays[s] = 0; return; } if (!StripDue(t, _tick * Dt)) { if (PeopleStay(s) && ++_stripStays[s] >= StaysMost + (int)(2 * _d.Craft.Before)) _stripStays[s] = 0; return; }
        _stripStays[s] = PlateHolds(s, craft, t.DueFrom, t.DueTo) != StripSays.People ? 0 : Math.Min(_stripStays[s] + 1, StaysMost);
    }
    /// <summary>They had all the time the lamps give (airstrip.lamp) and are there still. Never sooner than 5 s: a man walks over the plate in less.</summary>
    private bool PeopleStay(int s) => _stripStays[s] >= StaysMost;
    private int StaysMost => (int)(2 * Math.Clamp(_d.Airstrip.Lamp, 5, 60));

    /// <summary>x, z lies on the part of a strip that is needed now, or no further than within metres off its edge. beside: the place past that edge, beyond metres off it, on the side of fromX, fromZ. Any thread.</summary>
    private bool OnRedPlate(float x, float z, float fromX, float fromZ, float within, float beyond, out Vector2 beside)
    {
        beside = default; if (_stripRed == 0) return false; var wide = _d.Airstrip.Wide / 2; var now = _tick * Dt; for (var k = 0; k < _strips.Length; k++)
        {
            if ((_stripRed >> k & 1) == 0) continue; ref readonly var t = ref _strips[k]; if (t.Number == 0) continue; StripFrom(t, x, z, out var at, out var aside, out _); if (MathF.Abs(aside) > wide + within || !(StripDue(t, now) && at >= t.DueFrom && at <= t.DueTo || t.RedUntil > now && at >= t.RedFrom && at <= t.RedTo)) continue;
            StripFrom(t, fromX, fromZ, out _, out var side, out _); StripPlace(t, at, (side < 0 ? -1 : 1) * (wide + beyond), out beside.X, out _, out beside.Y); return true;
        }
        return false;
    }

    /// <summary>Man, for one on his feet on the ground: his place is on the plate, and its lamps are red: he runs off it to the nearer edge and waits there; his squad's next thought gives him his place again. Not one who only crosses (he is
    /// off it soon by himself), has bugs near, or works there. Any thread: he writes only himself.</summary>
    private bool LeavesPlate(int i, ref Body b, Squad q, ref Task t)
    {
        if (b.Side != Side.Humans || q.Trade is not (Trade.Soldiers or Trade.Engineers or Trade.Medics) || b.InTrench || q.Enter >= 0 || q.Near > 0 || Steered(i) || t.Duty is Duty.Fetch or Duty.Help or Duty.Build || !OnRedPlate(t.X, t.Z, b.X, b.Z, 0.6f, 2, out _)) return false;
        if (OnRedPlate(b.X, b.Z, b.X, b.Z, 0.6f, 2, out var edge)) { GoTo(i, ref b, edge.X, edge.Y, -1, _d.Kinds[b.Kind].Run * b.Pace, 0.5f); Do(ref b, b.Climb > 0 ? Act.Emerge : Act.Run); return true; }
        if (t.Duty == Duty.Hold && OnRedPlate(b.X, b.Z, b.X, b.Z, 4, 0, out _)) { t.X = b.X; t.Z = b.Z; t.Node = -1; } return false;
    }
    /// <summary>Drives: a vehicle of ours stands on the plate, or was sent to a place there, while its lamps are red. to: beside it, where it goes instead. Any thread.</summary>
    private bool DrivesOffPlate(int i, in Body b, in Task t, out Vector2 to)
    {
        to = default; if (_stripRed == 0 || b.Side != Side.Humans || Steered(i) || (uint)b.Group < (uint)_squads.Length && _squads[b.Group].Near > 0) return false; var goes = t.Duty == Duty.Go; var half = DK(b.Kind).Long / 2; return OnRedPlate(goes ? t.X : b.X, goes ? t.Z : b.Z, b.X, b.Z, half, half + DriveNear + 1, out to);
    }
    private const float DriveNear = 3; // a vehicle is there within so many metres (Drives)
}
