using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.10 (v0310-minds, issue 85; docs/v0310/20-aircraft-plan.md 6.8 and 4.8): the ship's computer player and its aircraft. Where no person plays the ship: against a person who plays the bugs, and when a far player has left.
// It is the commander of its side and goes by a person's rules: an order for everything (StripDraw, Build, Make, Call, CraftDo, Move), through its seat, its gate and the rules' own checks. It knows what its side sees.
// In order: one airstrip (a few places looked at each thought, the one that moves the least earth kept, rather not toward the bugs), hangars, aircraft, the Medic team aboard a lifter, one Sparrow kept up when there is coal to spare.
// Its calls (HumanCraftCall, from HumanCalls): a strike its sergeant asks for, a known Rocket bug, a crowd; a Billygoat for the squad in most trouble; one supply route to the furthest outpost. Never a strike with ours inside, asked again as the
// order lands; never a lifter into a known Rocket bug's ring.
// It lives first: nothing here is ordered unless so much stays in the stores (air.keep...) after what its outlines are owed, and it has its first squads. It can't stall on it: whatever is refused is tried again only after a while, an
// aircraft nobody can pay for is taken out of the line, and nothing else waits for any of this. The AI commander (Commander.cs) has no part in it.
// One thread (the step). Nothing is made per thought but the words in the war's log, when it decides something.
public sealed partial class BattleSim
{
    private const int KeyStrip = 13600, KeyHangar = 13601, KeyCraft = 13602, KeyCraftOff = 13603, KeyKeepUp = 13604, KeyMedicTeam = 13605, KeyRouteOver = 13606, KeyCoverOver = 13610; // KeyCoverOver: the aircraft's place added (64)
    private BattleData.HumanAirData Hr => _d.HumanAi.Air;
    /// <summary>Its list of aircraft as makes and as aircraft kinds, the hangar's row and the Medic team's make: looked up when first asked, and again when the numbers change.</summary>
    [Save.Made("looked up from the data when first asked")] private BattleData? _airNamesOf;
    [Save.Made("looked up from the data when first asked")] private int[] _airMakes = [], _airKinds = []; [Save.Made("looked up from the data when first asked")] private int _airHangar = -1, _airMedics = -1;

    private void AirNames()
    {
        if (ReferenceEquals(_airNamesOf, _d)) return; _airNamesOf = _d; var picks = Hr.Craft ?? []; _airMakes = new int[picks.Length]; _airKinds = new int[picks.Length];
        for (var n = 0; n < picks.Length; n++) { _airKinds[n] = CraftRow(picks[n].Name); _airMakes[n] = -1; for (var i = 0; i < _d.Makes.Length; i++) if (_d.Makes[i].Made == Made.Craft && _d.Makes[i].Name == picks[n].Name) _airMakes[n] = i; }
        _airHangar = -1; for (var k = 0; k < _d.Buildings.Length; k++) if (IsHangar(_d.Buildings[k])) { _airHangar = k; break; } _airMedics = -1; for (var i = 0; i < _d.Makes.Length; i++) if (_d.Makes[i].Made == Made.MedicTeam) { _airMedics = i; break; }
    }

    private bool HumanWaits(int until) => _tick + 1 < until;
    private int HumanAfter(float seconds) => (int)_tick + 1 + AirTicks(seconds);

    /// <summary>It can pay this and still has what it keeps back, after all its outlines are owed.</summary>
    private bool HumanSpares(in Cost c)
    {
        CountOwed(); var a = Hr; for (var g = 1; g < WarState.Goods; g++)
        {
            var need = c[(Good)g]; if (need <= 0) continue; var keep = (Good)g switch { Good.Iron => a.KeepIron, Good.Copper => a.KeepCopper, Good.Coal => a.KeepCoal, Good.Steel => a.KeepSteel, Good.Stone => a.KeepStone, Good.Food => a.KeepFood, _ => 0 };
            if (Stored(Side.Humans, (Good)g) - _humanOwed[g] - Math.Max(0, keep) < need) return false;
        }
        return true;
    }

    /// <summary>HumanPlan, last of all: one decision for each need at most.</summary>
    private void HumanAir()
    {
        if (StripKind < 0 || !_d.Buildings[StripKind].CanBuild || !Unlocked(_d.Buildings[StripKind].Needs)) return; AirNames(); HumanCoversOver(); HumanRouteOver(); var lives = RifleSquads() >= Hr.SquadsFirst; HumanKeepsUp(lives); if (!lives) return;
        if (!HumanHasStrip()) { HumanStrip(); return; } HumanHangars(); HumanCraftMade(); HumanMedicsFly();
    }

    /// <summary>BuildersFree: a strip is twenty pieces and would hold every team it has until all of it lies. While another outline of its own waits for a team (HumanBuilders asks only then), one team on the strip is enough.</summary>
    private bool HumanStripSpares(Squad q, Structure s)
    {
        if (!IsStrip(s)) return false; for (var k = 0; k < Infantry; k++) { var o = _squads[k]; if (o != q && o.Used > 0 && o.Able > 0 && o.Trade == Trade.Engineers && o.Aide == 0 && o.Band < 0 && o.Site == s.Number) return true; } return false;
    }

    private bool HumanHasStrip() { for (var k = 0; k < _strips.Length; k++) if (_strips[k].Number != 0) return true; return false; }

    // ---- The strip

    /// <summary>A few places each thought: the home end on rings round the ship inside its influence, a full strip away from the ship or aslant. The least work wins, and one that points at the bugs counts as more. After a whole round the
    /// best is drawn, if two hangars fit beside it; none: again after a while, from other bearings, and every second time a short one.</summary>
    private void HumanStrip()
    {
        const int Bearings = 16, Rings = 3, Aslant = 3, All = Bearings * Rings * Aslant; var m = _humans; var a = _d.Airstrip; if (HumanWaits(m.StripNext) || HumanPending(KeyStrip)) return; var w = _w!; var d = Hr; var piece = MathF.Max(5, a.Piece);
        var pieces = (int)MathF.Ceiling((m.StripRound % 2 == 0 ? a.Full : a.Light) / piece); if (!HumanSpares(new Cost(a.Iron * pieces, 0, 0, 0, Stone: a.Stone * pieces))) return; Span<float> earth = stackalloc float[StripPieces]; var bugs = HumanThreatDir();
        for (var n = 0; n < Math.Max(1, d.Places) && m.StripLook < All; n++)
        {
            var at = m.StripLook++; var turn = (at % Bearings + 0.37f * m.StripRound) * MathF.Tau / Bearings; var from = new Vector2(w.Ship.X, w.Ship.Z) + new Vector2(MathF.Sin(turn), MathF.Cos(turn)) * (d.Out + d.OutStep * (at / Bearings % Rings));
            var way = turn + (at / (Bearings * Rings) - 1) * MathF.PI / 3; var dir = new Vector2(MathF.Sin(way), MathF.Cos(way)); var to = from + dir * (pieces * piece); if (!InInfluence(from.X, from.Y) || !HumanOnMap(from, 0) || !HumanOnMap(to, 0)) continue;
            var o = new Told(OrderKind.StripDraw, -1, from.X, from.Y, to.X, to.Y, What: -1); var g = StripLook(o, earth, sides: false, out _); if (!g.Can) continue; var bad = MathF.Max(1, g.Seconds) * (1 + MathF.Max(0, d.HiveSide) * MathF.Max(0, Vector2.Dot(dir, bugs))); if (m.StripBest > 0 && bad >= m.StripBest) continue;
            g = StripLook(o, earth, sides: true, out _); if (BitOperations.PopCount(g.Right) + BitOperations.PopCount(g.Left) < Math.Max(1, d.Hangars)) continue; m.StripBest = bad; m.StripX = from.X; m.StripZ = from.Y; m.StripToX = to.X; m.StripToZ = to.Y;
        }
        if (m.StripLook < All) return; m.StripLook = 0; m.StripRound++; m.StripNext = HumanAfter(d.LookAgain); if (m.StripBest <= 0) return; // drawn or not, it looks again only then: an order that is refused doesn't come back at once
        m.StripBest = 0; HumanDecide(KeyStrip, new Told(OrderKind.StripDraw, -1, m.StripX, m.StripZ, m.StripToX, m.StripToZ, What: -1)); Think("The ship's computer lays an airstrip", m.StripX, m.StripZ);
    }

    // ---- Hangars

    /// <summary>Its first hangars, one at a time; one more when many live in the colony and every bay is taken.</summary>
    private void HumanHangars()
    {
        var m = _humans; var k = _airHangar; if (k < 0 || HumanWaits(m.HangarNext) || HumanPending(KeyHangar) || SeatBuilds(k)) return; var d = _d.Buildings[k]; if (!d.CanBuild || !Unlocked(d.Needs)) return; var have = Ours(k, out var rising); if (rising > 0) return;
        if (have >= Math.Max(1, Hr.Hangars)) { if (have >= Hr.HangarsMost || PopUsed() < Hr.HangarPeople) return; for (var h = 0; h < _hangars.Length; h++) if (_hangars[h].Number != 0 && FreeBay(h) >= 0) return; }
        if (!HumanSpares(d.Cost)) return; if (!HumanHangar(KeyHangar, k, d)) m.HangarNext = HumanAfter(Hr.RouteAgain); // no piece of the strip is laid yet, or nothing fits beside it: not asked every thought
    }

    // ---- Aircraft

    /// <summary>Of its list the one it has fewest of and wants more of, in a hangar with an empty bay and nothing in hand. One that waits there for goods too long is taken out of the line.</summary>
    private void HumanCraftMade()
    {
        var m = _humans; var now = (int)_tick + 1; var have = 0; for (var k = 0; k < _craft.Length; k++) if (_craft[k].Number != 0) have++; if (have < m.CraftHad) m.CraftNext = Math.Max(m.CraftNext, HumanAfter(Hr.AfterLoss)); m.CraftHad = have;
        for (var h = 0; h < _hangars.Length; h++)
        {
            if (HangarOf(h) is not { Queue.Count: > 0, Paid: false } s) continue; if (m.CraftWaits == 0) m.CraftWaits = now; else if (!AirLately(m.CraftWaits, Hr.GiveUp) && !HumanPending(KeyCraftOff)) { m.CraftWaits = 0; m.CraftNext = HumanAfter(Hr.GiveUp); HumanDecide(KeyCraftOff, new Told(OrderKind.Unmake, s.Number, What: 0)); } return;
        }
        m.CraftWaits = 0; if (HumanWaits(m.CraftNext) || HumanPending(KeyCraft)) return; var picks = Hr.Craft ?? [];
        var pick = -1; var few = int.MaxValue; for (var n = 0; n < _airMakes.Length && n < picks.Length; n++)
        {
            var make = _airMakes[n]; var kind = _airKinds[n]; if (make < 0 || kind < 0 || !Unlocked(_d.Makes[make].Needs)) continue; var many = 0; for (var k = 0; k < _craft.Length; k++) if (_craft[k].Number != 0 && (int)_craft[k].Kind == kind) many++;
            for (var h = 0; h < _hangars.Length; h++) if (HangarOf(h) is { } at) foreach (var q in at.Queue) if (q == make) many++; if (many < picks[n].Many && many < few) { few = many; pick = make; }
        }
        if (pick < 0 || !HumanSpares(_d.Makes[pick].Cost) || !PopRoom(_d.Makes[pick].Pop + Math.Max(0, _d.HumanAi.PopSpare))) return; // it waits, and nothing waits for it
        for (var h = 0; h < _hangars.Length; h++) if (HangarOf(h) is { Stands: true, Doomed: false, Queue.Count: 0 } s && WhyNot(pick, s) == "") { m.CraftNext = HumanAfter(Hr.MakeEvery); HumanDecide(KeyCraft, new Told(OrderKind.Make, s.Number, What: pick)); return; }
    }

    /// <summary>One Sparrow kept up over a strip it can leave from while there is coal to spare; none when there is too little, or when it has lost its first squads (lives false): then nothing burns coal up there (asks: CraftKeepUp).</summary>
    private void HumanKeepsUp(bool lives)
    {
        var m = _humans; if (HumanWaits(m.KeepNext)) return; m.KeepNext = HumanAfter(Hr.KeepUpLook); var coal = Stored(Side.Humans, Good.Coal); var sparrows = 0; for (var k = 0; k < _craft.Length; k++) if (_craft[k].Number != 0 && _craft[k].Kind == CraftKind.Sparrow) sparrows++;
        for (var s = 0; s < _strips.Length; s++)
        {
            ref readonly var t = ref _strips[s]; if (t.Number == 0) continue; var want = t.KeepUp > 0 ? coal * 2 >= Hr.KeepUpCoal : coal >= Hr.KeepUpCoal; want &= lives && sparrows > 1 && t.State is StripState.Light or StripState.Full; // the last one is kept for a strike
            if (want == t.KeepUp > 0) continue; HumanDecide(KeyKeepUp, new Told(OrderKind.CraftDo, t.Number, What: (int)CraftJob.KeepUp, Dir: (byte)(want ? 1 : 0))); return;
        }
    }

    /// <summary>One Medic team in one Lifter Mach 1, once it has two of them (plan 20, 5.7): the one without a route. They go aboard as into a truck (medics' lifter). From then on it fetches wounded by itself.</summary>
    private void HumanMedicsFly()
    {
        var m = _humans; if (HumanWaits(m.MedicNext)) return; var lifter = -1; for (var k = 0; k < _craft.Length; k++) { ref readonly var c = ref _craft[k]; if (!IsLifter(c)) continue; if (c.Medics != 0) return; if (c.Task == CraftTask.None && Whole(c) && HangarAt(c.Hangar) is var h and >= 0 && InBay(c, _hangars[h])) lifter = k; }
        if (lifter < 0 || Lifters() < 2) return; var team = -1; var bd = float.MaxValue; for (var k = 0; k < Infantry; k++)
        {
            var q = _squads[k]; if (q.Trade != Trade.Medics || q.Used == 0 || q.Able == 0 || q.Band >= 0) continue; if (q.Carried || q.Enter >= 0) { team = k; bd = 0; continue; } var d = Dist(q.X, q.Z, _craft[lifter].X, _craft[lifter].Z); if (d < bd) { bd = d; team = k; }
        }
        if (team < 0) { m.MedicNext = HumanAfter(Hr.MedicEvery); if (_airMedics >= 0 && HumanSpares(_d.Makes[_airMedics].Cost)) HumanMake(KeyMedicTeam, _airMedics); return; } if (bd <= 0) return;
        m.MedicTries++; m.MedicNext = HumanAfter(m.MedicTries >= Math.Max(1, Hr.MedicTries) ? Hr.MedicRests : Hr.MedicEvery); if (m.MedicTries >= Math.Max(1, Hr.MedicTries)) m.MedicTries = 0; HumanDecide(team, new Told(OrderKind.Move, team, _craft[lifter].X, _craft[lifter].Z, What: 2));
    }

    // ---- Its calls

    /// <summary>HumanCalls, for a row our own aircraft fly. One question to the rules for each reason at most; with nothing to do it doesn't look again for a few seconds.</summary>
    partial void HumanCraftCall(int n, ref Told? o)
    {
        var m = _humans; switch (_d.Calls[n].Kind)
        {
            case CallKind.Strike: if (HumanWaits(m.StrikeNext)) return; o = HumanStrike(n); m.StrikeNext = HumanAfter(o is null ? Hr.CallLook : Hr.StrikeEvery); return;
            case CallKind.Cover: if (HumanWaits(m.CoverNext)) return; o = HumanCover(n); m.CoverNext = HumanAfter(o is null ? Hr.CallLook : Hr.CallLook * 2); return;
            case CallKind.Lift: if (HumanWaits(m.LiftNext)) return; o = HumanRoute(n); m.LiftNext = HumanAfter(Hr.RouteAgain); return;
        }
    }

    /// <summary>A line its sergeant asks for; else a known Rocket bug, with two at least; else the thickest crowd a squad reports. Never with ours inside, and not where one is on its way already.</summary>
    private Told? HumanStrike(int n)
    {
        if (LinesFlying() >= Math.Max(1, Hr.StrikeLines)) return null; if (HumanAsked(out var ask) && ask.What is AskWhat.Bombs or AskWhat.Smoke) { var o = CallAt(n, ask.X, ask.Z, ask.ToX, ask.ToZ) with { Dir = (byte)(ask.What == AskWhat.Smoke ? CraftLoad.Smoke : CraftLoad.Crew) }; if (HumanMayStrike(o)) return o; }
        var two = ReadyWith(CraftLoad.Crew) > 1; var ship = new Vector2(_w!.Ship.X, _w.Ship.Z); if (two) for (var k = 0; k < _rocketMarks.Length; k++)
        {
            ref readonly var r = ref _rocketMarks[k]; if (!MarkFresh(r) || r.Rough || HumanLineNear(r.X, r.Z)) continue; var o = HumanDraws(n, new Vector2(r.X, r.Z), new Vector2(r.X, r.Z) - ship); if (HumanMayStrike(o)) return o; break;
        }
        var best = new Spot(); for (var k = 0; k < Infantry; k++) { var q = _squads[k]; for (var t = 0; t < q.ToldN; t++) { ref readonly var s = ref q.Told[t]; if (s.Bodies >= Math.Max(1, Hr.StrikeCrowd) && s.Bodies > best.Bodies && RingAt(s.X, s.Z) < 0 && !HumanLineNear(s.X, s.Z)) best = s; } } if (best.Bodies == 0) return null;
        var line = two && best.Bodies >= 2 * Hr.StrikeCrowd ? HumanDraws(n, new Vector2(best.X, best.Z), new Vector2(best.VX, best.VZ) is var v && v.LengthSquared() > 0.25f ? v : new Vector2(best.X, best.Z) - ship) : CallAt(n, best.X, best.Z, best.X, best.Z);
        var g = GuessCall(line); return g.Can && g.Ours == 0 && g.Enemies >= Math.Max(1, Hr.StrikeLeast) && g.Seconds <= Hr.StrikeSoon ? line : null;
    }
    /// <summary>HumanCalls, orbital shelling: a Rocket bug our people see now, with none of ours inside. One question at most.</summary>
    private Told? HumanMarkCall(int n)
    {
        for (var k = 0; k < _rocketMarks.Length; k++) { ref readonly var r = ref _rocketMarks[k]; if (!MarkFresh(r) || r.Rough || !OursWatch(r.X, r.Z) || HumanLineNear(r.X, r.Z)) continue; var o = CallAt(n, r.X, r.Z, r.X, r.Z); return HumanMayStrike(o) ? o : null; } return null;
    }
    /// <summary>A line for two Sparrows with its middle at that place.</summary>
    private Told HumanDraws(int n, Vector2 at, Vector2 way) { way = way.LengthSquared() < 0.01f ? Vector2.UnitY : Vector2.Normalize(way); var half = way * MathF.Max(20, _d.Craft.Each); return CallAt(n, at.X - half.X, at.Y - half.Y, at.X + half.X, at.Y + half.Y); }
    private bool HumanMayStrike(in Told o) { var g = GuessCall(o); return g.Can && g.Ours == 0; }
    private bool HumanLineNear(float x, float z) { foreach (ref readonly var c in _calls.AsSpan()) if (c.On && c.Stage != (byte)CallStage.Off && Dist((c.X + c.ToX) / 2, (c.Z + c.ToZ) / 2, x, z) < Hr.StrikeApart) return true; return false; }
    private bool HumanAsked(out AskSlot ask) { ask = _ask; return ask.Number != 0 && ask.State == AskState.Asking; }

    /// <summary>HumanMay, as its strike lands from the seat: ours may have walked there since it was decided. Asked through our side's eyes.</summary>
    private bool HumanStrikeClear(in Told o)
    {
        if (CallRow(o.What) is not { Kind: CallKind.Strike }) return true; var was = Through(Side.Humans); try { return HumanMayStrike(o); } finally { _viewAs = was; }
    }

    /// <summary>A Billygoat for the squad whose sergeant asks for one, else for the one with the most bugs near it for each man, if it has none yet. Not into a known Rocket bug's ring.</summary>
    private Told? HumanCover(int n)
    {
        var pick = HumanAsked(out var ask) && ask.What == AskWhat.Billygoat ? ask.Squad1 - 1 : -1; if (pick < 0 || !HumanNeedsCover(pick, out _))
        {
            pick = -1; var worst = 0f; for (var k = 0; k < Infantry; k++) { if (!HumanNeedsCover(k, out var bugs) || bugs < Math.Max(1, Hr.CoverCrowd)) continue; var bad = bugs / (1f + Standing(_squads[k])); if (bad > worst) { worst = bad; pick = k; } }
        }
        if (pick < 0) return null; var o = CallAt(n, _squads[pick].X, _squads[pick].Z, _squads[pick].X, _squads[pick].Z) with { Group = pick }; return GuessCall(o).Can ? o : null;
    }
    private bool HumanNeedsCover(int k, out int bugs)
    {
        bugs = 0; if (!OurSquad(k) || _squads[k] is not { Carried: false, Able: > 0 } q || q.Trade is not (Trade.Soldiers or Trade.Engineers or Trade.Medics) || RingAt(q.X, q.Z) >= 0) return false; for (var c = 0; c < _cover.Length; c++) if (_cover[c].On && Dist(_cover[c].X, _cover[c].Z, q.X, q.Z) < _cover[c].Round + Hr.CoverNear) return false;
        bugs = HumanBugsBy(q.X, q.Z, q); return true;
    }
    /// <summary>Bugs near x, z as this squad reports them.</summary>
    private int HumanBugsBy(float x, float z, Squad q) { var n = 0; for (var t = 0; t < q.ToldN; t++) if (Dist(q.Told[t].X, q.Told[t].Z, x, z) < Hr.CoverNear) n += q.Told[t].Bodies; return n; }

    /// <summary>One supply route to the furthest outpost, or where a sergeant asks for rounds or has wounded lying, as long as there is a lifter for it.</summary>
    private Told? HumanRoute(int n)
    {
        for (var t = 0; t < _trips.Length; t++) if (_trips[t].Number != 0 && _trips[t].Kind == TripKind.Route && !_trips[t].Ends) return null; Vector2 at; if (HumanAsked(out var ask) && ask.What is AskWhat.Rounds or AskWhat.Wounded) at = new Vector2(ask.X, ask.Z); else if (!HumanOutpost(out at)) return null;
        if (RingAt(at.X, at.Y) >= 0) return null; var home = new Vector2(_w!.Ship.X, _w.Ship.Z) - at; if (home.LengthSquared() > 1) at += Vector2.Normalize(home) * Hr.RouteTo; var o = CallAt(n, at.X, at.Y, at.X, at.Y); return RingAt(at.X, at.Y) < 0 && GuessCall(o).Can ? o : null;
    }
    /// <summary>Our supply depot furthest from the ship, if any lies far enough out.</summary>
    private bool HumanOutpost(out Vector2 at)
    {
        at = default; var far = MathF.Max(1, Hr.RouteFrom); foreach (var s in _w!.Buildings) { if (s.Side != Side.Humans || !s.Stands || s.Doomed || KindOf(s).Does != Purpose.Depot) continue; var d = Dist(s.X, s.Z, _w.Ship.X, _w.Ship.Z); if (d < far) continue; far = d; at = new Vector2(s.X, s.Z); } return far > MathF.Max(1, Hr.RouteFrom);
    }

    // ---- What is over

    /// <summary>A circle with no bugs near it for a while: the Billygoat is called home, or it would come back to it for ever, for nothing.</summary>
    private void HumanCoversOver()
    {
        var m = _humans; var now = (int)_tick + 1; for (var k = 0; k < _cover.Length && k < m.CalmAt.Length; k++)
        {
            if (!_cover[k].On || _craft[k].Number == 0) { m.CalmAt[k] = 0; continue; } var bugs = false; for (var j = 0; j < Infantry && !bugs; j++) { var q = _squads[j]; if (q.Used > 0 && q.Able > 0) bugs = HumanBugsBy(_cover[k].X, _cover[k].Z, q) > 0; }
            if (bugs) m.CalmAt[k] = 0; else if (m.CalmAt[k] == 0) m.CalmAt[k] = now; else if (!AirLately(m.CalmAt[k], Hr.CoverCalm)) { m.CalmAt[k] = 0; HumanDecide(KeyCoverOver + k, new Told(OrderKind.CraftDo, _craft[k].Number, What: (int)CraftJob.ComeHome)); }
        }
    }

    /// <summary>A route to an outpost that fell: its lifter is called home, so the route is over.</summary>
    private void HumanRouteOver()
    {
        if (HumanPending(KeyRouteOver)) return; for (var t = 0; t < _trips.Length; t++)
        {
            ref readonly var p = ref _trips[t]; if (p.Number == 0 || p.Kind != TripKind.Route || p.Ends || CraftAt(p.Craft) < 0) continue; var any = false; foreach (var s in _w!.Buildings) if (s.Side == Side.Humans && s.Stands && KindOf(s).Does is Purpose.Depot or Purpose.Crate or Purpose.Magazine && Dist(s.X, s.Z, p.X, p.Z) < _d.Lifting.RouteNear + Hr.RouteTo) { any = true; break; }
            for (var k = 0; k < Infantry && !any; k++) any = _squads[k].Able > 0 && Dist(_squads[k].X, _squads[k].Z, p.X, p.Z) < _d.Lifting.RouteNear; if (any) continue; HumanDecide(KeyRouteOver, new Told(OrderKind.CraftDo, p.Craft, What: (int)CraftJob.ComeHome)); return;
        }
    }
}
