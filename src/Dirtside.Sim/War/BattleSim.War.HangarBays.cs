using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

/// <summary>v0310-hangar: where an aircraft on the ground is on its way to its bay. Along: the strip, to where it leaves it. Cross: over to the lane. Lane: along that to its bay's line. Apron: onto the apron.
/// Back: turned nose out and drawn in by the winch. Aside: off the plate, as it has no bay or can't reach it.
/// And on its way out (BattleSim.War.StripQueue.cs). Out: from its bay to its apron; OutApron: it waits there for its turn; OutLane: along the lane to where its run begins; OutHold: it waits beside the strip to roll; OutOn: onto
/// the plate, and turned; ToBeside: over the strip to the place where one waits; Beside: it waits there, ready. Kept in saves: append only.</summary>
internal enum CraftGoes : byte { Nowhere, Along, Cross, Lane, Apron, Back, Aside, Out, OutApron, OutLane, OutHold, OutOn, ToBeside, Beside }

// v0.3.10 (v0310-hangar, issue 77; docs/v0310/20-aircraft-plan.md 4.5 and 4.6): a hangar's two bays. Aircraft are made in an empty one: they are rows of war.json "makes" that name the hangar in "also", so the hangar
// has a line as a Muster hall has (queue, price, repeat: StepLine), and a paid one holds its bay. An aircraft that has no bay, as its hangar fell, gets the first free one, and goes there by itself:
//   off the plate, along the lane, onto the apron, turned and drawn in backwards.
// BaySlot.Craft and CraftSlot.Hangar, Bay always name each other: GiveBay and LoseBay are the only places that write them (and FreeHangar and FreeCraft, which clear them). One thread; nothing is made.
public sealed partial class BattleSim
{
    private const string NoEmptyBay = "No empty bay", BayKept = "Kept for an aircraft outside", LaneCut = "Lane cut", OtherStrip = "On another strip";

    private static bool Downed(CraftDoing d) => d is CraftDoing.Falling or CraftDoing.Burning;
    /// <summary>Aircraft c stands in its bay in hangar g.</summary>
    private static bool InBay(in CraftSlot c, in HangarSlot g) { if (c.Number == 0 || c.Hangar != g.Number || c.Goes != CraftGoes.Nowhere || c.Doing is not (CraftDoing.Parked or CraftDoing.Readying)) return false; var p = BayPoint(g, c.Bay, ParkAt(c.Kind)); return Dist(c.X, c.Z, p.X, p.Y) < 1.5f; }
    /// <summary>The point v metres out along bay b's line.</summary>
    private static Vector2 BayPoint(in HangarSlot g, int b, float v) => HangarPoint(g, b == 0 ? -BayAside : BayAside, v);

    // ---- Who has which bay

    /// <summary>The first empty bay of hangar h, 0 or 1; -1: none, or it doesn't stand or is coming down.</summary>
    private int FreeBay(int h)
    {
        if (HangarOf(h) is not { Stands: true, Doomed: false }) return -1; for (var b = 0; b < 2; b++) if (_bays[h * 2 + b] is { Craft: 0, State: BayState.Empty } && BayPoint(_hangars[h], b, ParkAt(CraftKind.Sparrow)) is var at && !WreckAt(at.X, at.Y, 5)) return b; return -1;
    }
    /// <summary>Aircraft c could come to hangar g: in the air, or able to rise without a run, to any; one that needs a run and stands on the ground only beside the strip it stands at.</summary>
    private bool CouldCome(in CraftSlot c, in HangarSlot g) => c.Strip == g.Strip || Aloft(c) || !NeedsRun(CraftKindOf(c));

    /// <summary>The first free bay for aircraft c: at its own strip before any other. False: none.</summary>
    private bool BayFor(in CraftSlot c, out int h, out int b)
    {
        for (var pass = 0; pass < 2; pass++) for (h = 0; h < _hangars.Length; h++) { if (_hangars[h].Number == 0 || (pass == 0) != (_hangars[h].Strip == c.Strip) || !CouldCome(c, _hangars[h])) continue; b = FreeBay(h); if (b >= 0) return true; } h = b = -1; return false;
    }

    private void GiveBay(int k, int h, int b)
    {
        ref var c = ref _craft[k]; var had = LoseBay(k); _bays[h * 2 + b] = new BaySlot { Craft = c.Number, State = BayState.Out, Fixed = had }; c.Hangar = _hangars[h].Number; c.Bay = (byte)b; if (!Aloft(c) || c.Aim != CraftAim.Land) c.Strip = _hangars[h].Strip; // one that is coming down keeps the strip it booked
    }
    /// <summary>It has no bay any more. Gives the load the player fixed for it, which goes with it to its next one.</summary>
    private CraftLoad LoseBay(int k)
    {
        ref var c = ref _craft[k]; var had = CraftLoad.Crew; for (var j = 0; j < _bays.Length; j++) if (_bays[j].Craft == c.Number) { had = _bays[j].Fixed; JobStops(ref _bays[j], HangarOf(j / 2)); _bays[j] = default; } c.Hangar = 0; c.Bay = 0; return had;
    }

    /// <summary>Once a second: who has no bay gets the first free one; whose hangar is coming down, or stands at another strip than the one it landed on, changes if it can; and whoever stands outside with nothing
    /// to do (CraftSlot.Task None) goes in. So whoever keeps an aircraft outside (a trip, one that waits beside the strip) gives it its Task first.</summary>
    private void BaysGiven()
    {
        for (var k = 0; k < _craft.Length; k++)
        {
            ref var c = ref _craft[k]; if (c.Number == 0 || Downed(c.Doing) || c.Hp <= 0) continue; var h = HangarAt(c.Hangar); if (h >= 0 && InBay(c, _hangars[h])) continue;
            if (h >= 0 && HangarOf(h) is not { Stands: true, Doomed: false }) { LoseBay(k); h = -1; }
            if (h < 0 || !CouldCome(c, _hangars[h])) { if (BayFor(c, out var other, out var b)) { GiveBay(k, other, b); h = other; } }
            if (!Aloft(c) && c.Goes == CraftGoes.Nowhere && c.Aim == CraftAim.Stay && c.Task == CraftTask.None && !LaneTaken(c.Strip)) GoIn(k);
        }
    }

    /// <summary>One is on its way out over the lane or onto the plate of that strip: nobody goes in over them till it is off.</summary>
    private bool LaneTaken(int strip) { if (strip > 0) for (var k = 0; k < _craft.Length; k++) if (_craft[k].Number != 0 && _craft[k].Strip == strip && OnItsWayOut(_craft[k].Goes)) return true; return false; }

    // ---- Made here

    /// <summary>Why no aircraft can be begun at s now, "" when one can (WhyNot, for a building).</summary>
    private string CraftWhyNot(Structure s)
    {
        var h = HangarAt(s.Number); if (h < 0) return PutOnStrip; if (s.Doomed) return StripComesDown; var n = 0; for (var k = 0; k < _craft.Length; k++) if (_craft[k].Number != 0) n++; for (var j = 0; j < _bays.Length; j++) if (_bays[j].State == BayState.Building) n++;
        if (n >= Math.Min(_d.Craft.Most, MostCraft)) return StripNoRoom; if (FreeBay(h) < 0) return NoEmptyBay;
        for (var k = 0; k < _craft.Length; k++) { ref readonly var c = ref _craft[k]; if (c.Number != 0 && c.Hp > 0 && !Downed(c.Doing) && HangarAt(c.Hangar) < 0 && CouldCome(c, _hangars[h])) return BayKept; } return "";
    }

    /// <summary>The aircraft row of what is being made at s now (paid), or -1.</summary>
    private int CraftInHand(Structure s) => s.Paid && Head(s, false) is var at and >= 0 && _d.Makes[s.Queue[at]] is { Made: Made.Craft } m ? CraftRow(m.Name) : -1;
    /// <summary>The row of craft.json with this name: a make and its aircraft have the same.</summary>
    private int CraftRow(string name) { for (var k = 0; k < _d.Aircraft.Length; k++) if (_d.Aircraft[k].Name == name) return k; return -1; }
    private int BuildingBay(int h) { for (var b = 0; b < 2; b++) if (_bays[h * 2 + b].State == BayState.Building) return b; return -1; }

    /// <summary>Each tick, right after the lines: one that was paid for holds a bay until it is done; one taken back lets go of it.</summary>
    private void BayIsPaid(int h, Structure s)
    {
        var b = BuildingBay(h); var making = CraftInHand(s) >= 0; if (making && b < 0 && FreeBay(h) is var free and >= 0) _bays[h * 2 + free].State = BayState.Building; else if (!making && b >= 0) _bays[h * 2 + b].State = BayState.Empty;
    }

    /// <summary>StepLine: an aircraft is ready. It stands in its bay, nose out. No room after all: its price goes back.</summary>
    private void CraftMade(Structure s, BattleData.MakeData m)
    {
        var row = CraftRow(m.Name); var h = HangarAt(s.Number); var b = h < 0 ? -1 : BuildingBay(h); if (b < 0 && h >= 0) b = FreeBay(h); var k = -1; if (b >= 0) _bays[h * 2 + b].State = BayState.Empty;
        if (row >= 0 && b >= 0) { ref readonly var g = ref _hangars[h]; var kind = (CraftKind)row; var p = BayPoint(g, b, ParkAt(kind)); k = RaiseCraft(kind, p.X, p.Y, g.Yaw); if (k >= 0) { GiveBay(k, h, b); _bays[h * 2 + b].State = BayState.Waiting; /* coal, belts and its load come first: BayWorks */ } } if (k < 0) PayBack(s.Side, m.Cost, 1, s);
    }

    // ---- Its way there

    /// <summary>Aircraft k stands on the ground outside: its way in begins, or goes on from wherever it is. With no bay, or a hole in the lane, it at least clears the plate. One that rises straight up and stands
    /// far from its strip flies home, if it is fit to: one that set down hit stays where it is. Never one that has a task.</summary>
    private void GoIn(int k)
    {
        ref var c = ref _craft[k]; var a = CraftKindOf(c); var h = HangarAt(c.Hangar); var s = -1; var n = 0; var side = 0; if (h >= 0) HangarBeside(_hangars[h], out s, out n, out side);
        if (h >= 0 && s >= 0 && (_strips[s].Number == c.Strip || !NeedsRun(a)))
        {
            ref readonly var t = ref _strips[s]; ref readonly var g = ref _hangars[h]; HangarFrom(g, c.X, c.Z, out var u, out var v); if (MathF.Abs(u) < t.Piece / 2 && v > 0 && v < _d.Hangar.Deep / 2 + _d.Hangar.Apron) { c.Goes = v < _d.Hangar.Deep / 2 ? CraftGoes.Back : CraftGoes.Apron; return; } // on its own apron already, or half way in
            StripFrom(t, c.X, c.Z, out var at, out var aside, out var length); var near = at > -5 && at < length + 5 && MathF.Abs(aside) < HangarLot.Mid + HangarLot.Half;
            if (near && LeavesAt(s, side, n, at, aside, out _)) { c.Goes = CraftGoes.Along; return; } if (near) { GoesAside(ref c, s); return; }
            if (!NeedsRun(a) && c.EnginesOut == 0 && c.Hp >= a.Health * _d.Craft.HurtHome && SendCraft(k, g.X, g.Z)) HomeCraft(k, CraftWhy.None); return;
        }
        s = StripAt(c.Strip); if (s >= 0) GoesAside(ref c, s);
    }

    /// <summary>It stands on the plate of strip s: off it, to the shoulder.</summary>
    private void GoesAside(ref CraftSlot c, int s) { StripFrom(_strips[s], c.X, c.Z, out var at, out var aside, out var length); if (at > -10 && at < length + 10 && MathF.Abs(aside) < ClearOf(c) - 0.6f) c.Goes = CraftGoes.Aside; }
    /// <summary>How far from the strip's middle line an aircraft stands clear of its plate (PlateStands).</summary>
    private float ClearOf(in CraftSlot c) => _d.Airstrip.Wide / 2 + CraftKindOf(c).Long / 2 + 1;

    /// <summary>The metre at which an aircraft at metre at leaves the strip for the lane on that side, to come to piece n: the link at the home end when it stands on the plate near that and the plate is whole, else straight
    /// across, or at the end of the lane. False: the lane has a hole or isn't there.</summary>
    private bool LeavesAt(int s, int side, int n, float at, float aside, out float metre)
    {
        const float Link = 7.5f; ref readonly var t = ref _strips[s]; var piece = MathF.Max(1, t.Piece); var lane = side > 0 ? t.Right : t.Left; var long1 = BitOperations.TrailingZeroCount(~lane) * piece; metre = 0; if (long1 < piece) return false;
        if (MathF.Abs(aside) < _d.Airstrip.Wide / 2 && at > Link && at < piece * 1.5f && StripSound(s, Link, at) && LaneSound(s, side, 0, n)) { metre = Link; return true; }
        metre = Math.Clamp(at, Link, long1 - Link); return LaneSound(s, side, Math.Clamp((int)(metre / piece), 0, StripPieces - 1), n);
    }

    /// <summary>Each tick of an aircraft on its way over the ground: the next point when it has come to the last. It stops for another one before it.</summary>
    private void GoesIn(int k)
    {
        ref var c = ref _craft[k]; if (Aloft(c) || Downed(c.Doing) || c.Doing == CraftDoing.Rolling) { StopsHere(ref c); return; }
        if (c.Aim == CraftAim.Taxi) { if (InItsWay(k, c.AimX, c.AimZ)) { c.Aim = CraftAim.Stay; c.Speed = 0; } return; } if (c.Aim != CraftAim.Stay) return;
        c.Doing = CraftDoing.Taxiing; if (GoesOut(c.Goes)) { StepsOut(k, ref c); return; } if (c.Goes == CraftGoes.Aside) { StepsAside(k, ref c); return; } // between two points it is still on its way
        var h = HangarAt(c.Hangar); if (h < 0 || HangarOf(h) is not { Stands: true } || !HangarBeside(_hangars[h], out var s, out var n, out var side)) { StopsHere(ref c); return; }
        ref readonly var t = ref _strips[s]; ref readonly var g = ref _hangars[h]; StripFrom(t, c.X, c.Z, out var at, out var aside, out _); var apron = BayPoint(g, c.Bay, ApronOut); Vector2 to;
        switch (c.Goes)
        {
            case CraftGoes.Along: if (!LeavesAt(s, side, n, at, aside, out var leaves)) { StopsHere(ref c); return; } if (MathF.Abs(at - leaves) < 1) { c.Goes = CraftGoes.Cross; return; } StripPlace(t, leaves, aside, out to.X, out _, out to.Y); break;
            case CraftGoes.Cross:
                LanePlace(s, side, at, out to.X, out _, out to.Y); if (Dist(c.X, c.Z, to.X, to.Y) < 0.5f) { c.Goes = CraftGoes.Lane; return; }
                if (aside * side < -_d.Airstrip.Wide / 2 && !StripTaken(s, c.Number, false, _tick * Dt, at - 8, at + 8, _tick * Dt + (MathF.Abs(aside) + ClearOf(c)) / MathF.Max(0.5f, _d.Craft.Taxi) + 2)) return; break; // from the far shoulder it must have the strip to itself
            case CraftGoes.Lane:
            {
                StripFrom(t, apron.X, apron.Y, out var line, out _, out _); LanePlace(s, side, line, out to.X, out _, out to.Y); if (Dist(c.X, c.Z, to.X, to.Y) >= 0.5f) { if (!LaneSound(s, side, PieceAt(t, at), n)) return; break; }
                if (CraftAt(_bays[h * 2 + 1 - c.Bay].Craft) is var j and >= 0 && _craft[j].Goes is CraftGoes.Apron or CraftGoes.Back) return; c.Goes = CraftGoes.Apron; return; // one at a time turns on an apron
            }
            case CraftGoes.Apron: to = apron; if (Dist(c.X, c.Z, to.X, to.Y) < 0.5f) { c.Goes = CraftGoes.Back; return; } break;
            default:
                to = BayPoint(g, c.Bay, ParkAt(c.Kind)); if (Dist(c.X, c.Z, to.X, to.Y) < 0.3f && MathF.Abs(Angle(c.Yaw, g.Yaw)) < 0.05f) { StopsHere(ref c); return; }
                AimCraft(ref c, CraftAim.Winch, to.X, to.Y, g.Yaw); c.Doing = CraftDoing.Taxiing; return;
        }
        if (!InItsWay(k, to.X, to.Y)) TaxiCraft(k, to.X, to.Y);
    }
    /// <summary>It is not on its way any more: it stands where it is.</summary>
    private static void StopsHere(ref CraftSlot c) { c.Goes = CraftGoes.Nowhere; if (c.Doing == CraftDoing.Taxiing) c.Doing = CraftDoing.Parked; }
    private static int PieceAt(in StripSlot t, float metre) => Math.Clamp((int)(metre / MathF.Max(1, t.Piece)), 0, StripPieces - 1);

    /// <summary>Off the plate: to the shoulder without a lane, if there is one, as the lane is for those who have a bay; a length further on while another stands there.</summary>
    private void StepsAside(int k, ref CraftSlot c)
    {
        var s = StripAt(c.Strip); if (s < 0) { StopsHere(ref c); return; } ref readonly var t = ref _strips[s]; StripFrom(t, c.X, c.Z, out var at, out var aside, out var length); if (MathF.Abs(aside) >= ClearOf(c) - 0.6f) { StopsHere(ref c); return; }
        var side = t.Right == 0 ? 1 : t.Left == 0 ? -1 : aside < 0 ? -1 : 1; var apart = CraftKindOf(c).Long + 4; at = Math.Clamp(at, 1, MathF.Max(1, length - 1)); Vector2 to = default;
        for (var m = 0; m < 8; m++) { StripPlace(t, MathF.Min(at + m * apart, MathF.Max(1, length - 1)), side * ClearOf(c), out to.X, out _, out to.Y); if (!CraftStands(k, to.X, to.Y, apart)) break; } TaxiCraft(k, to.X, to.Y);
    }

    /// <summary>Another aircraft on the ground stands or is about to stand within r metres of x, z.</summary>
    private bool CraftStands(int k, float x, float z, float r) { for (var j = 0; j < _craft.Length; j++) { ref readonly var o = ref _craft[j]; if (j != k && o.Number != 0 && (!Aloft(o) && Dist(o.X, o.Z, x, z) < r || o.Aim == CraftAim.Land && !NeedsRun(CraftKindOf(o)) && Dist(o.AimX, o.AimZ, x, z) < r)) return true; } return false; }

    /// <summary>On its way to x, z another aircraft on the ground is close before it, in its path.</summary>
    private bool InItsWay(int k, float x, float z)
    {
        ref readonly var c = ref _craft[k]; float dx = x - c.X, dz = z - c.Z, far = MathF.Sqrt(dx * dx + dz * dz); if (far < 0.5f) return false; dx /= far; dz /= far;
        for (var j = 0; j < _craft.Length; j++)
        {
            ref readonly var o = ref _craft[j]; if (j == k || o.Number == 0 || Aloft(o)) continue; float ox = o.X - c.X, oz = o.Z - c.Z, ahead = ox * dx + oz * dz, off = MathF.Abs(ox * dz - oz * dx), room = (CraftKindOf(c).Long + CraftKindOf(o).Long) / 2 + 3; if (ahead <= 0 || ahead > MathF.Min(far, 12) + room || off > 5.5f) continue;
            float n = MathF.Sin(o.Yaw), s = MathF.Cos(o.Yaw); if (j > k && o.Goes != CraftGoes.Nowhere && -ox * n - oz * s > 0 && MathF.Abs(ox * s - oz * n) <= 5.5f) continue; return true; // each in the other's way: the one before in the list goes on
        }
        if (_w!.WreckCount > 0) { var list = _w.Wrecks; for (var r = 0; r < list.Length; r++) { if (!list[r].Used) continue; var half = MathF.Max(2, CarcassHalf(r)); float ox = list[r].X - c.X, oz = list[r].Z - c.Z, ahead = ox * dx + oz * dz; if (ahead > 0 && ahead < MathF.Min(far, 12) + CraftKindOf(c).Long / 2 + half + 2 && MathF.Abs(ox * dz - oz * dx) < 5 + half) return true; } } // labourers clear it (YardWrecks)
        return false;
    }

    /// <summary>FlyCraft, CraftAim.Winch: it turns where it stands until its nose points to AimToX (a yaw), then is drawn backwards to its place, hangar.winch metres a second.</summary>
    private void WinchStep(ref CraftSlot c)
    {
        var off = Angle(c.Yaw, c.AimToX); c.Yaw = MathF.IEEERemainder(c.Yaw + Math.Clamp(off, -0.6f * Dt, 0.6f * Dt), MathF.Tau); if (MathF.Abs(off) > 0.04f) { c.Speed = 0; OnGround(ref c); return; }
        float dx = c.AimX - c.X, dz = c.AimZ - c.Z, d = MathF.Sqrt(dx * dx + dz * dz), pace = MathF.Max(0.1f, _d.Hangar.Winch); if (d <= pace * Dt) { c.X = c.AimX; c.Z = c.AimZ; c.Yaw = c.AimToX; c.Speed = 0; c.Aim = CraftAim.Stay; c.Doing = CraftDoing.Parked; }
        else { c.Speed = pace; c.X += dx / d * pace * Dt; c.Z += dz / d * pace * Dt; } OnGround(ref c);
    }

    // ---- The craft's hooks (BattleSim.War.Craft.cs)

    /// <summary>It stands again after landing, and nobody has work for it: off the plate and to its bay at once.</summary>
    partial void CraftCame(int k) { ref var c = ref _craft[k]; c.Goes = CraftGoes.Nowhere; if (c.Hp > 0 && c.Task == CraftTask.None) GoIn(k); }

    /// <summary>Where one that comes straight down lands: on the apron before its own bay; with no bay, on the first apron nobody stands on; with no hangar, beside the ship, each at a place of its own.</summary>
    partial void CraftPad(int k, ref float x, ref float z, ref bool free)
    {
        ref readonly var c = ref _craft[k]; var room = CraftKindOf(c).Long; var h = HangarAt(c.Hangar); if (h >= 0 && HangarOf(h) is { Stands: true }) { var p = BayPoint(_hangars[h], c.Bay, ApronOut); x = p.X; z = p.Y; free = !CraftStands(k, x, z, room) && !WreckAt(x, z, room / 2); if (free || c.Held < _d.Craft.Before) return; } // its own stays taken: any other, or beside the ship
        for (h = 0; h < _hangars.Length; h++) { if (HangarOf(h) is not { Stands: true }) continue; var p = HangarPoint(_hangars[h], 0, ApronOut); if (CraftStands(k, p.X, p.Y, room) || WreckAt(p.X, p.Y, room / 2)) continue; x = p.X; z = p.Y; free = true; return; }
        var ship = _w!.Ship; var yaw = ship.Yaw; var off = (k % 5 - 2) * 18f; var deep = KindOf(ship).HalfDeep + room; x = ship.X + MathF.Sin(yaw) * deep + MathF.Cos(yaw) * off; z = ship.Z + MathF.Cos(yaw) * deep - MathF.Sin(yaw) * off; free = !CraftStands(k, x, z, room);
        if (!free && c.Held >= _d.Craft.Before && (_tick + k) % ISimView.TicksPerSecond == 0 && OpenSpot(x, z, room, out var open) && !CraftStands(k, open.X, open.Y, room)) { x = open.X; z = open.Y; free = true; }
    }

    /// <summary>The load the player fixed for a Sparrow's bay (o.Dir; 0: the crew choose). The online gate lets any number up to 8 through: what no Sparrow hangs is refused here.</summary>
    partial void CraftFixLoad(int k, in Told o)
    {
        if ((uint)k >= (uint)_craft.Length || _craft[k].Kind != CraftKind.Sparrow || o.Dir > (int)CraftLoad.BigBomb || HangarAt(_craft[k].Hangar) is not (var h and >= 0)) return; ref var y = ref _bays[h * 2 + _craft[k].Bay]; y.Fixed = (CraftLoad)o.Dir; y.Want = CraftLoad.Crew; if (y.Fixed != CraftLoad.Crew && y.Job == BayJob.Hang && y.Hangs != y.Fixed) JobStops(ref y, HangarOf(h)); // the rest (what hangs comes off) follows by itself: NextJob
    }

    // ---- What its panel shows

    /// <summary>Once a second: what each bay of hangar h says.</summary>
    private void BaysNow(int h)
    {
        for (var b = 0; b < 2; b++)
        {
            ref var y = ref _bays[h * 2 + b]; if (y.Craft == 0) continue; var k = CraftAt(y.Craft); if (k < 0) { y = default; continue; } ref readonly var c = ref _craft[k]; y.Load = Laden(c) ? c.Load : c.Belts > 0 ? CraftLoad.Cannon : CraftLoad.Crew; if (InBay(c, _hangars[h])) continue; // BayWorks says it
            y.State = c.Goes == CraftGoes.Beside ? BayState.Ready : Aloft(c) || c.Goes != CraftGoes.Nowhere || c.Doing == CraftDoing.Rolling || c.Task != CraftTask.None ? BayState.Out : BayState.Waiting;
        }
    }
    private bool Whole(in CraftSlot c) => c.EnginesOut == 0 && c.Hp >= CraftKindOf(c).Health - 0.5f;

    partial void HangarsOut(Span<HangarNow> into, ref int n)
    {
        for (var h = 0; h < _hangars.Length && n < into.Length; h++) { ref readonly var g = ref _hangars[h]; if (HangarOf(h) is not { Ruin: false } s) continue; into[n++] = new HangarNow(g.Number, g.Strip > 0 ? g.Strip : -1, BayOut(h, 0, s), BayOut(h, 1, s)); }
    }
    private BayNow BayOut(int h, int b, Structure s)
    {
        ref readonly var y = ref _bays[h * 2 + b]; if (y.State == BayState.Building && CraftInHand(s) is var row and >= 0) return new BayNow(BayState.Building, (CraftKind)row, Seconds: MathF.Max(0, 1 - s.Part) * _d.Makes[s.Queue[Head(s, false)]].Seconds, Fixed: y.Fixed);
        var k = CraftAt(y.Craft); if (k < 0) return new BayNow(BayState.Empty, Fixed: y.Fixed); ref readonly var c = ref _craft[k];
        var why = c.Goes == CraftGoes.Beside ? BesideStrip : y.State != BayState.Waiting ? "" : InBay(c, _hangars[h]) ? WaitWord(y.Wait) : _hangars[h].Strip != c.Strip && NeedsRun(CraftKindOf(c)) ? OtherStrip : c.Strip > 0 && !Aloft(c) && NeedsRun(CraftKindOf(c)) ? LaneCut : CraftWord(c.Why);
        return new BayNow(y.State, c.Kind, c.Number, y.Load, y.Left, why, y.Fixed, y.Job, y.Job == BayJob.None ? 0 : Math.Clamp(y.Done / MathF.Max(0.1f, y.Time), 0, 1));
    }
}
