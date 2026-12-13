using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// Building, making people, research, hurting buildings, winning and losing. TRACK "build" OWNS THIS FILE AND MAY SPLIT IT.
// Engineers build everything. An outline rises only while somebody works on it: teams of Engineers (any building), or a squad's own engineer (banks and trench lines near his squad).
// Idle teams choose the nearest outline themselves (the one put first before all), ride when it is far, and mend what is hurt. Sent by hand, a team is the player's until it has stood a while.
// The ship has two lines: research, one thing at a time, and people and trucks, several queued. Research either unlocks names or raises one number by a share (war.json makes).
// Threads: Builds and Building run on many and write only their own body and deeds (FxKind.Labour); Laboured, StepBuilding and StepMaking run on one.
public sealed partial class BattleSim
{
    // ---- Orders of the war. Give has asked the door already and mixed the order into the battle's number.

    private void GiveWar(in Told o)
    {
        var w = _w!; var ours = Find(o.Group) is { Side: Side.Humans } f ? f : null; switch (o.Kind)
        {
            case OrderKind.Build:
            {
                if (!_aideGives) _lastPlaced = -1; // v0.3.2 (v032-workers, review): a refused placing sends nobody to the one before
                if (o.Force) { ImproveOrder(o); break; } // v0.1.2 (ui-build W4; B13 gap 47): Improve, the better kind built over one of ours in place (BattleSim.War.BuildUi.cs)
                if (!_onWallSnapped && OnWallOrder(o, out var onWall)) { _onWallSnapped = true; try { GiveWar(onWall); } finally { _onWallSnapped = false; } break; } // v0.3.4 (v034-walls): a gate (or a tower) is snapped onto our wall by the host (BattleSim.War.Walls.cs)
                var g = CanBuild(o); if (!g.Can || _d.Buildings[o.What].Whose != Side.Humans) return; if (_d.Buildings[o.What].Does == Purpose.Airstrip) { StripDrawOrder(new Told(OrderKind.StripDraw, -1, o.X, o.Z, o.ToX, o.ToZ, What: -1)); return; } /* v0310-strip: never a plain line */ if (HangarSnapped(o, g, out var beside)) { GiveWar(beside); return; } /* v0310-hangar: moved to the piece it snaps to */ /* Build 5 (item 9): placed before it can be paid; it waits for goods (PayWaiting) */ var d = _d.Buildings[o.What];
                var line = Lined(d); var len = line ? LineLength(o) : 0; var price = line ? LineCost(d, len) : d.Cost;
                if (!Room()) return; var s = line ? Place(o.What, (o.X + o.ToX) / 2, (o.Z + o.ToZ) / 2, LineYaw(o), 0) : Place(o.What, o.X, o.Z, Faces(o), 0); if (s is null) return; if (!_aideGives) _lastPlaced = s.Number; s.Long = len; HangarPlaced(s, g); /* v0310-hangar */ WallPlaced(s); /* v0.3.4 (v034-walls): a wall's inside; the cribs under a gate or tower a gap */ // v0.3.2 (v032-workers, G02): Labour Dir 2 sends the labourers in hand to it
                if (d.Does == Purpose.Works && s.Recipe >= 0 && (_d.Recipes[s.Recipe].Raises is not null || _d.Recipes[s.Recipe].Makes is Good.Howitzer or Good.Mortar)) s.Recipe = -1; // v0.1.2 (3-hour run issue 6): a new gun works starts on "Nothing to make"
                s.Waiting = !Free(price); s.Short = Good.None; // Build 5 (item 9): nothing is paid yet; the price is taken when builders start, in the order placed (PayWaiting)
                s.Long = len; s.Why = "Waiting for Engineers"; s.Asked = !_aideGives; if (line) Pieces(s); // Build 5: the player's own (a far one is still built), and its stretches
                if (TeamOf(o.Group) is { } q) { if (q.Trade == Trade.Plough) s.Why = WaitingForPlough; if (!(o.Then && QueueSite(q, s))) { if (!o.Then) q.QueueN = 0; /* a plain order replaces what waited (review) */ q.Site = s.Number; q.SiteAt = s.Slot; q.Hand = 0; SetAnchor(q, s.X, s.Z); JobTaken(q); } } /* v0.1.2 (the Engineers bug): with Shift it waits its turn, first to last (QueueSite) */ // owed-rules: given to a Construction Vehicle, it waits for that // assigned: the team's anchor moves there (items 3, 34)
                else if ((line && Dug(d) || SquadBuilds(d) || d.Does == Purpose.Wire) && SquadDigs(o.Group, s)) { } // v0.1.2 (defences W3): and barbed wire (a squad's engineer carries a coil and stakes) // Build 5 (item 4): a rifle squad's Trench button: its own engineer digs it (BattleSim.Squads.cs); v0.1.1 (A2): an ammo crate too
                else if ((line && (Dug(d) || d.Does == Purpose.Wall) || SquadBuilds(d)) && IsHands(o.Group) && _handLines.Count < WarState.Most) { _handLines.Add(s.Number); s.Why = WaitingDiggers; } /* v0.3.4 (v034-walls): labourers build walls too */ // Build 4: workers dig trench and bank lines they are given (never bunkers); v0.1.1 (A2): and put up ammo crates
                else if (s.Asked) SendFar(s); // Build 5 (items 3, 34): placed beyond every team's reach, the nearest idle team walks there (BattleSim.War.Jobs.cs)
                break;
            }
            case OrderKind.Remove:
            {
                if (ours is null || ours == w.Ship || ours.Ruin || StripHeld(ours) /* v0310-strip: a hangar stands beside it */) return; TakeDown(ours, _d.Builders.TakenDown); break; // BattleSim.War.Jobs.cs
            }
            case OrderKind.Make:
            {
                if (ours is not null && KindOf(ours).Does == Purpose.Fitting) { OrderKit(ours, o); return; } // kit for a squad (BattleSim.War.Kit.cs)
                if (o.Force) { RepeatOrder(ours, o.What); break; } // v0.1.2 (ui-build W4; B13 gap 45): keep making it, or stop repeating (BattleSim.War.BuildUi.cs)
                if (ours is null || !HasLine(KindOf(ours)) || (uint)o.What >= (uint)_d.Makes.Length || !MakesAt(_d.Makes[o.What], KindOf(ours)) || _d.Makes[o.What].Made == Made.Research && KindOf(ours).Does != Purpose.Headquarters || ours.Queue.Count >= MostQueued || !Unlocked(_d.Makes[o.What].Needs)) return; // v0.3.4 (contract; v034-garrison): a line building makes what names it; research only at a headquarters
                if (_d.Makes[o.What].Made == Made.Research && (w.Known.Contains(_d.Makes[o.What].Name) || ours.Queue.Contains(o.What))) return; ours.Queue.Add(o.What); ours.For.Add(-1); break;
            }
            case OrderKind.Research: ResearchOrder(o); break; // Build 4: the research queue (War/BattleSim.War.Research.cs)
            case OrderKind.Unmake:
            {
                if (ours is not null && KindOf(ours).Does == Purpose.Fitting) { UnorderKit(ours, o.What); return; }
                if (ours is null || (uint)o.What >= (uint)ours.Queue.Count) return; var research = _d.Makes[ours.Queue[o.What]].Made == Made.Research;
                if (research) ForgetResearch(ours.Queue[o.What]); // v0.3.2 (v032-workers, G20): a research taken out, wherever it waits, gives back what was paid and loses its progress (Research.cs)
                else if (o.What == Head(ours, false)) { if (ours.Paid) PayBack(Side.Humans, _d.Makes[ours.Queue[o.What]].Cost); /* v0.1.2: into the supply depots (the ship only gives) */ ours.Paid = false; ours.Part = 0; }
                var gone = ours.Queue[o.What]; ours.Queue.RemoveAt(o.What); if (o.What < ours.For.Count) ours.For.RemoveAt(o.What); if (!ours.Queue.Contains(gone)) ours.Repeats.Remove(gone); /* ui-build W4: the last one taken back ends its repeat */ break;
            }
            case OrderKind.Switch: { if (ours is null || o.What >= _d.Recipes.Length || o.What >= 0 && (_d.Recipes[o.What].At != KindOf(ours).Name || !Unlocked(_d.Recipes[o.What].Needs))) return; ours.Recipe = Math.Max(-1, o.What); ours.Work = 0; break; }
            case OrderKind.Rally: if (ours is not null) Rally(ours, o); break; // the meeting point: the ground, or one of our buildings (Muster)
            case OrderKind.Deconstruct: DeconstructOrder(o); break; // Build 5: smart Deconstruct (BattleSim.War.Deconstruct.cs)
            case OrderKind.Repair: RepairOrder(o); break; // Build 5: Engineers repair a vehicle (BattleSim.War.Jobs.cs)
            case OrderKind.FireMission: { if ((uint)o.Group < (uint)Infantry && _squads[o.Group] is { Trade: Trade.Armed } q) SowerOrder(q, o); break; } // Build 5: the Sower's fire mission (BattleSim.War.Armed.cs)
            case OrderKind.PackUp or OrderKind.SetUp or OrderKind.Tow: GunMoveOrder(o); break; // v0.1.2 (artillery W2): gun pits move (BattleSim.War.Tow.cs)
            case OrderKind.Point or OrderKind.Sweep: if (ours is not null) LightOrder(ours, o); break; // v0.1.2 (defences W3): a spotlight's Point and Sweep (BattleSim.War.Light.cs)
            case OrderKind.Turn: if (ours is not null) TurnOrder(ours, o.What); break; // v0.1.2 (ui-build W4): R over an outline not yet begun (BattleSim.War.BuildUi.cs)
            case OrderKind.Unmark: UnmarkOrder(o); break; // v0.1.2 (ui-build W4): Ctrl+Z takes back Deconstruct marks in a box (BattleSim.War.BuildUi.cs)
            case OrderKind.Mend: MendOrder(o); break; // Build 5: assigned (the hammer, CommandsIntent.cs): the anchor moves there (place-rules' MendOrder covers the sower branch's inline Mend)
            // ---- v0.3.2 (contract; BattleSim.V032.cs hooks): each track fills its own.
            case OrderKind.Labour: LabourOrder(o); break; // v032-workers (G02)
            case OrderKind.Crew: CrewOrder(o); break; // v032-workers (G02)
            case OrderKind.FallFlag: if (ours is not null) FallFlagOrder(ours, o); break; // v032-field (G15)
            case OrderKind.FireHold or OrderKind.FireWalk or OrderKind.Shell: GunsOrder(o); break; // v032-guns (G04, G21)
            case OrderKind.Call: CallOrder(o); break; // v032-orbit (G01)
            // ---- v0.3.5 (contract; BattleSim.V035.cs hooks): each track fills its own.
            case OrderKind.Recrew: RecrewOrder(o); break; // v035-orders (C11): Crew it again
            case OrderKind.TakeAlive: TakeAliveOrder(o); break; // v035-raid (C17): Take alive (a squad's war order, as the Sower's FireMission)
            case OrderKind.Tend: TendOrder(o); break; // v0.3.9 (contract two; v039-medics): a Medic team sent to a man
            // ---- v0.3.10 (contract; BattleSim.V0310.cs hooks): each track fills its own.
            case OrderKind.StripDraw: StripDrawOrder(o); break; // v0310-strip
            case OrderKind.CraftDo: CraftDoOrder(o); break; // v0310-craft
            case OrderKind.AskSend: AskSendOrder(o); break; // v0310-asks
        }
    }

    /// <summary>The player's Mend (the hammer, CommandsIntent.cs; a Plough over an outline). Engineers or a Plough: What a building's number, or (-1) the work at X, Z: a building of ours
    /// there that wants work, else the hurt building nearest. Workers: a trench or bank line still to dig
    /// there is given to them (as the build bar's "Workers dig it"). Assigned, so no reach: the team's anchor moves there (items 3, 34).</summary>
    private void MendOrder(in Told o)
    {
        if (o.Dir == 1) { MendBox(o); return; } // v0.3.2 (v032-workers, G24): the Mend box: every hurt building of ours in it (BattleSim.War.HandJobs.cs)
        if (IsHands(o.Group)) { var l = o.What >= 0 ? Find(o.What) : WantsAt(o.X, o.Z); if (l is { Ruin: false, Side: Side.Humans, Doomed: false, Built: < 1, Long: > 0 } && (Dug(KindOf(l)) || KindOf(l).Does == Purpose.Wall) /* v0.3.4 (v034-walls): a wall outline too */ && !_handLines.Contains(l.Number) && _handLines.Count < WarState.Most) { _handLines.Add(l.Number); l.Why = WaitingDiggers; } return; }
        if (TeamOf(o.Group) is not { } q) return; var s = o.What >= 0 ? Find(o.What) : WantsAt(o.X, o.Z);
        if (s is null && o.What < 0) s = NearestHurt(o.X, o.Z); if (s is null || !Wants(s)) return; if (o.Then && QueueSite(q, s)) return; /* v0.1.2: Shift: after what they do */ if (!o.Then) q.QueueN = 0; /* a plain order replaces what waited (review) */ q.Site = s.Number; q.SiteAt = s.Slot; q.Hand = 0; SetAnchor(q, s.X, s.Z); JobTaken(q);
    }

    /// <summary>v0.1.2 (entrench W2; the owner, 6 Dec: "with Shift held, Engineers go to the last order given instead of working through the chain from the first"). The cause: a Build or
    /// Mend for a team set its Site at once, each one over the last, and any order to the squad (a Shift move too) cleared it. Now a Shift job for a team that is busy (walking,
    /// something queued, or at a job it was given) goes at the end of its order queue, with the moves, and is taken in its turn (TakeSite, from Hands.cs Queues). True: queued
    /// (or the queue is full: the outline waits for whoever is free).</summary>
    private bool QueueSite(Squad q, Structure s)
    {
        if (!(Busy(q) || BuildBusy(q))) return false; if (q.QueueN >= QueueMost) return true; var k = q.QueueN++; q.Queue[k] = new Told(OrderKind.Build, q.I, s.X, s.Z, What: s.Number); q.QHas[k] = 0; return true;
    }

    /// <summary>A job queued with Shift: its turn now (from the queue; one thread). A job gone or done meanwhile: nothing, the next waits.</summary>
    private void TakeSite(Squad q, int number)
    {
        if (_w is null || Find(number) is not { } s || !Wants(s) && !HoleToFill(s)) return; q.Site = s.Number; q.SiteAt = s.Slot; q.Hand = 0; SetAnchor(q, s.X, s.Z); JobTaken(q); if (q.Trade == Trade.Plough) s.Why = WaitingForPlough;
    }

    /// <summary>A building of ours at x, z that wants work (to be built or mended): a building before a line through it. Null: none.</summary>
    private Structure? WantsAt(float x, float z)
    {
        if (!float.IsFinite(x + z)) return null; foreach (var s in _w!.Buildings) if (s.Long <= 0 && Wants(s) && Over(s, x, z)) return s; foreach (var s in _w.Buildings) if (s.Long > 0 && Wants(s) && Over(s, x, z)) return s; return null;
    }

    private static float Faces(in Told o) => (o.ToX - o.X) * (o.ToX - o.X) + (o.ToZ - o.Z) * (o.ToZ - o.Z) > 1 ? MathF.Atan2(o.ToX - o.X, o.ToZ - o.Z) : -MathF.PI / 2;
    private static float LineYaw(in Told o) => MathF.Atan2(o.ToX - o.X, o.ToZ - o.Z);
    /// <summary>Drawn along a line: banks and trench lines. A squad's own engineer may build these.</summary>
    /// <summary>Built along a drawn line, priced by its length (<see cref="Purposes.IsLine"/>).</summary>
    private static bool Lined(BattleData.BuildingData d) => d.Does.IsLine();
    /// <summary>v0.1.1 (A2.4, the owner): not dug, but put up by any squad that logically could, as trenches are: an ammo crate (a rifle squad through its own engineer, workers, Engineers).</summary>
    private static bool SquadBuilds(BattleData.BuildingData d) => d.Does == Purpose.Crate;
    /// <summary>A squad's engineer works at it: dug lines, and what squads put up (<see cref="SquadBuilds"/>).</summary>
    private static bool SquadWork(BattleData.BuildingData d) => Dug(d) || SquadBuilds(d) || d.Does == Purpose.Wire; // v0.1.2 (defences W3): wire too
    /// <summary>Dug into the ground, labour only: what squads and Ploughs dig and the AI commander may lay (<see cref="Purposes.IsDug"/>).</summary>
    private static bool Dug(BattleData.BuildingData d) => d.Does.IsDug();
    private float LineLength(in Told o) => Math.Clamp(Vector2.Distance(new(o.X, o.Z), new(o.ToX, o.ToZ)), 2, MathF.Max(2, _d.Builders.Longest));
    private Cost LineCost(BattleData.BuildingData d, float length) { var n = Math.Max(1, (int)MathF.Ceiling(length / MathF.Max(1, _d.Builders.LineStep) - 0.001f)); return new Cost(d.Iron * n, d.Copper * n, d.Coal * n, d.Food * n, Steel: d.Steel * n, Stone: d.Stone * n); } // v0.3.4 (contract; v034-stores): walls are priced in stone per lineStep
    private Squad? TeamOf(int group) => (uint)group < (uint)Infantry && _squads[group] is { Trade: Trade.Engineers or Trade.Plough, Able: > 0 } q ? q : null; // a Plough takes Build and Mend as Engineers do

    private const string OnOreWords = "Not on ore", NoStoneWords = "No stone here", ClearRuinFirst = "Clear the ruin first"; // v0.3.4 (contract): v034-stores, v034-hive
    private const string OnRidgeWords = "On their ridge"; // v0.3.4 (v034-walls)
    [Save.Made("only within one GiveWar")] private bool _onWallSnapped;

    /// <summary>v0.3.4 (v034-walls): why a wall from a to b may not be put there: some of it (every 8 m and both ends) outside our influence, or over a kept landing spot. "": it may.</summary>
    private string WallLineWhy(Vector2 a, Vector2 b)
    {
        var len = Vector2.Distance(a, b); var n = Math.Max(1, (int)MathF.Ceiling(len / 8)); for (var k = 0; k <= n; k++) { var p = Vector2.Lerp(a, b, k / (float)n); if (!InInfluence(p.X, p.Y)) return OutsideWords; }
        var w = _w!; if (w.AgeStage is 1 or 2 && (uint)w.AgeKind < (uint)_d.Buildings.Length) { var s = _d.Buildings[w.AgeKind]; var m = (a + b) / 2; if (BoxesMeet(w.AgeX, w.AgeZ, w.AgeYaw, s.HalfWide, s.HalfDeep, m.X, m.Y, MathF.Atan2(b.X - a.X, b.Y - a.Y), Wl.DitchAt + 1.5f, len / 2, 1)) return LandingHere; }
        return "";
    }
    /// <summary>v0.3.4 (v034-walls): a line of ours from a to b would cross the band of a standing Ridge (every 2 m along it).</summary>
    private bool RidgeOnLine(Vector2 a, Vector2 b) { if (_def is not { Ready: true, N: > 0 }) return false; var len = Vector2.Distance(a, b); var n = Math.Max(1, (int)(len / 2)); for (var k = 0; k <= n; k++) { var p = Vector2.Lerp(a, b, k / (float)n); if (RidgeAt(p.X, p.Y)) return true; } return false; }
    public BuildGuess CanBuild(in Told o) => o.Force ? CanImprove(o) : BugWar && IsRidgeKind(o.What) ? CanRidge(o) /* v0.3.4 (v034-walls): the bug player's Ridge (BattleSim.War.Walls.cs) */ : BugWar && GrowKind(o.What) ? CanGrow(o) : BugWar && GrowthKind(o.What) ? CanGrowWork(o) /* v0.3.3 (v033-ages): the Hive's next work (BattleSim.War.HiveAges.cs) */ : CanBuild(o, -1); // v0.2.1: in a war played as the bugs their kinds follow the bug player's rules (War/BattleSim.War.BugHand.cs)
    /// <summary>ignore: one building (its Number) left out of the "too near" test: an outline being turned (Turn) or the one an improved kind replaces; -1: none.</summary>
    /// <summary>v0.3.4 (v034-walls): placed: the spot is decided (a gate already snapped onto its wall; a Ridge's own tests), so a kind that stands on a wall is not sent to CanGate again.</summary>
    private BuildGuess CanBuild(in Told o, int ignore, bool over = false, bool placed = false)
    {
        if (_w is null || (uint)o.What >= (uint)_d.Buildings.Length || !float.IsFinite(o.X + o.Z + o.ToX + o.ToZ)) return new BuildGuess(false, "Nothing like that", -1, 0, false); var d = _d.Buildings[o.What]; var line = Lined(d);
        if (!placed && d.OnWall > 0 && d.Whose == Side.Humans && d.CanBuild) return CanGate(o, ignore); // v0.3.4 (v034-walls): a gate onto a wall (a tower may) (BattleSim.War.Walls.cs)
        var pay = CanPay(d.Whose, line ? LineCost(d, LineLength(o)) : d.Cost); BuildGuess No(string why, int by = -1) => new(false, why, -1, d.Seconds, pay, Blocker: by); // Build 5 (join W3): by = the building in the way, outlined by ghosts
        if (!d.CanBuild) return No("That can't be built"); if (!Unlocked(d.Needs)) return No(NeedsResearch); if (d.Does == Purpose.Airstrip) return StripBuildGuess(o); /* v0310-strip (BattleSim.War.AirstripPlace.cs) */ if (d.Does == Purpose.Hangar) return CanHangar(o, d); /* v0310-hangar (BattleSim.War.Hangar.cs) */
        if (!line && NeedsInfluence(d) && !InInfluence(o.X, o.Z)) return new BuildGuess(false, OutsideWords, -1, d.Seconds, pay, Outside: true); // Build 5 (C6): after the lock, before grid and ground; lines skip it
        if (!Room()) return No("No more buildings fit"); { var on = d.Whose == Side.Humans ? StripUnder(o, d, line) : -1; if (on >= 0) return No(OnStripWords, on); } if (!over && CraftInBox(o, d, line)) return No(InTheWayWords); /* nor on an aircraft that stands there */ // v0310-strip: nothing of ours is built on an airstrip
        if (line)
        {
            var a = new Vector2(o.X, o.Z); var b = new Vector2(o.ToX, o.ToZ); var len = Vector2.Distance(a, b); if (len > _d.Builders.Longest) return No($"Too long: at most {_d.Builders.Longest:0} m");
            if (d.Does is Purpose.Wire or Purpose.Traps or Purpose.Mines or Purpose.Wall or Purpose.Ridge && PieceCount(d.Does, LineLength(o)) > PiecesFree()) return No(d.Does switch { Purpose.Wire => "Too much wire", Purpose.Mines => "Too many mines", Purpose.Wall => "Too much wall", Purpose.Ridge => WhyWords("room"), _ => "Too many tank traps" }); /* v0.3.4 (v034-walls) */
            if (d.Does == Purpose.Wall) { var why0 = WallLineWhy(a, b); if (why0.Length > 0) return why0 == OutsideWords ? new BuildGuess(false, OutsideWords, -1, d.Seconds, pay, Outside: true) : No(why0); } // v0.3.4 (v034-walls): inside our influence all along, clear of a landing spot
            if (d.Whose == Side.Humans && RidgeOnLine(a, b)) return No(OnRidgeWords); /* v0.3.4 (v034-walls): never across a standing Ridge of theirs */ /* v0.3.2 (v032-field): mines */ /* v0.1.2 (defences W3, B10 R5) */ var yaw = LineYaw(o); var n = Math.Max(1, (int)MathF.Ceiling(len / 8));
            var fa = a; var fb = b; var flen = len; if (d.Does == Purpose.Wall) { var u = len > 0.01f ? (b - a) / len : Vector2.Zero; flen = MathF.Max(0, len - 6); fa = a + u * 3; fb = b - u * 3; n = flen <= 0 ? 0 : Math.Max(1, (int)MathF.Ceiling(flen / 8)); } // v0.3.4 (v034-walls): a wall's ends (a crib's length) may meet another wall's standing cribs: a corner, a wall carried on
            for (var k = 0; k < n; k++) { var p = Vector2.Lerp(fa, fb, (k + 0.5f) / n); if (!_g.Fits(new Block(d.Name, p.X, p.Y, yaw, 1.2f, MathF.Min(4, flen / n / 2 + 0.5f), 1), _d.Builders.Steep * 2, out var why)) return No(why); }
            return new BuildGuess(true, "", -1, d.Seconds * LineLength(o), pay);
        }
        float px = o.X, pz = o.Z; var box = Box(d, o.X, o.Z, Faces(o));
        if (!over && !_g.Fits(box, _d.Builders.Steep, out var why2)) { var by = BlockerNear(d, px, pz); return No(Find(by) is { Ruin: true, Side: Side.Humans } ? ClearRuinFirst : why2, by); } // ui-build W4: built over one of ours, its own ground is taken already; v0.3.4 (v034-hive): on our ruin, clear it first
        foreach (var s in _w.Buildings)
        {
            if (s.Ruin && (!s.Lies || s.Side == Side.Bugs) || s.Number == ignore) continue; /* v0.3.4 (contract; v034-hive): our staying ruin is in the way until cleared; a bug husk blocks nobody's building beside it (only its own low block, through Fits) */ var k = KindOf(s); if (Lined(k) || k.Does == Purpose.Pile) continue; /* v0.1.2 (B1 2.5): a pile never blocks a building */ var r = MathF.Max(k.HalfWide, k.HalfDeep) + MathF.Max(d.HalfWide, d.HalfDeep) + 1.5f; var d2 = (s.X - o.X) * (s.X - o.X) + (s.Z - o.Z) * (s.Z - o.Z); if (d2 < r * r) return No(s.Ruin ? ClearRuinFirst : "Too near to another building", s.Number); if (s.Ruin) continue;
            if (d.Gap > 0 && s.Kind == o.What && d2 < d.Gap * d.Gap) return No($"Too near another {d.Shown.ToLowerInvariant()}: {d.Gap:0} m between them", s.Number);
        }
        { var kept = false; AgeSpot(d, o.X, o.Z, Faces(o), ref kept); if (kept) return No(LandingHere); } // v0.3.3 (contract; v033-ages): a section's landing spot is kept
        if (d.Does == Purpose.Gun) { var mortar = d.Mortar > 0; var used = 0; foreach (var t in _tubes) if (t.Mortar == mortar && !(t.Missing && Empty(t.First, t.Count))) used++; if (used >= _tubes.Length / 2) return No($"Most {(mortar ? "mortars" : "howitzers")}: {used} of {_tubes.Length / 2}"); }
        { var full = ""; PostsFull(d, ref full); if (full.Length > 0) return No(full); } // v0.3.4 (contract; v034-sky): every post taken
        if (!over && d.Does == Purpose.Home && d.Whose == Side.Humans && FootOnOre(d, px, pz, Faces(o))) return No(OnOreWords); // v0.1.8 (item 15): homes keep off the ore, so the fields stay free for mines (the starter kit asks here too)
        var patch = -1; if (d.Does is Purpose.Mine) { patch = PatchAt(px, pz, d.Whose == Side.Humans ? 0 : d.Reach, d); if (patch < 0) return No(Digs(d, Good.Stone) ? NoStoneWords : "No ore here"); } /* v0.3.4 (contract; v034-stores): only a field of what the row digs */ return new BuildGuess(true, "", patch, d.Seconds, pay); // v0.1.1 (item 12, the owner): our mine stands on its ore (its middle inside the field's ring), never beside it; the Hive's digs keep their reach
    }

    /// <summary>v0.1.8 (item 15): some of d's footprint, put at x, z turned to yaw, lies on an ore field still holding ore (the nearest point of the whole rectangle to the field's
    /// middle is inside its ring; corners and long ends count).</summary>
    private bool FootOnOre(BattleData.BuildingData d, float x, float z, float yaw)
    {
        float c = MathF.Cos(yaw), n = MathF.Sin(yaw);
        foreach (var p in _w!.Planet.Patches)
        {
            if (p.Left <= 0) continue; float dx = p.X - x, dz = p.Z - z; float across = Math.Clamp(dx * c - dz * n, -d.HalfWide, d.HalfWide), along = Math.Clamp(dx * n + dz * c, -d.HalfDeep, d.HalfDeep);
            float ex = dx * c - dz * n - across, ez = dx * n + dz * c - along; if (ex * ex + ez * ez <= p.Radius * p.Radius) return true;
        }
        return false;
    }

    /// <summary>Build 5 (join W3): the nearest standing building whose room overlaps d put at x, z, or -1 (the ground's refusal doesn't say whose it is; ghosts outline it).</summary>
    private int BlockerNear(BattleData.BuildingData d, float x, float z)
    {
        var best = -1; var bd = float.MaxValue;
        foreach (var s in _w!.Buildings) { if (s.Ruin && !s.Lies) continue; /* v0.3.4 (v034-hive): a lying ruin or husk is a block that can be in the way */ var k = KindOf(s); if (Lined(k) || k.Does == Purpose.Pile) continue; var r = MathF.Max(k.HalfWide, k.HalfDeep) + MathF.Max(d.HalfWide, d.HalfDeep) + 1.5f; var d2 = (s.X - x) * (s.X - x) + (s.Z - z) * (s.Z - z); if (d2 < r * r && d2 < bd) { bd = d2; best = s.Number; } }
        return best;
    }

    // ---- The meeting point (item 8, the owner): the ground, or one of our buildings. Hands-ui sends Rally with What = that building's Number + 1.

    /// <summary>Where those made at s go from now on. A building of ours (not s, not a ruin) is kept by its Number; its middle is kept too, as the ground point if it is lost.</summary>
    private void Rally(Structure s, in Told o)
    {
        s.RallyOn = -1; s.RallyX = o.X; s.RallyZ = o.Z;
        if (o.What > 0 && Find(o.What - 1) is { Side: Side.Humans, Ruin: false } on && on != s) { s.RallyOn = on.Number; s.RallyX = on.X; s.RallyZ = on.Z; }
    }

    private const string RallyGone = "Meeting point lost";

    /// <summary>A new squad (or gun truck, or Engineers) made at from goes to its meeting point. Our standing bunker: soldiers are told to go in (Move, What 2: the bunkers track takes them in;
    /// the rest take cover round it). Our unfinished building: Engineers build it. Any other building of ours: cover round it, rally.around beyond its walls. The ground: as before.
    /// A target that has gone: its last spot, and the player is told once. One thread.</summary>
    private void Muster(Squad q, Structure from)
    {
        var on = from.RallyOn >= 0 ? Find(from.RallyOn) : null;
        if (from.RallyOn >= 0 && (on is null || on.Ruin || on.Side != Side.Humans)) { Lost(); from.RallyOn = -1; on = null; }
        if (on is null) { Send(q, Order.Reinforce, from.RallyX, from.RallyZ); return; }
        var d = KindOf(on);
        if (on.Stands && d.Does == Purpose.Bunker && q.Trade == Trade.Soldiers) { GiveSquad(q, new Told(OrderKind.Move, q.I, on.X, on.Z, What: 2)); return; }
        if (!on.Stands && q.Trade == Trade.Engineers) { q.Site = on.Number; q.SiteAt = on.Slot; q.Hand = 0; Send(q, Order.Reinforce, from.RallyX, from.RallyZ); return; } // Teams sends them to its work from here
        var r = MathF.Max(d.HalfWide, d.HalfDeep) + _d.Rally.Around; float dx = from.X - on.X, dz = from.Z - on.Z, l = MathF.Sqrt(dx * dx + dz * dz); if (l < 1) { dx = -1; dz = 0; l = 1; }
        Send(q, Order.Reinforce, on.X + dx / l * r, on.Z + dz / l * r);
    }

    // ---- Taking down: the price comes back, a gun whole to the nearest store

    /// <summary>The guns in a price go back whole: set down beside the pit as a pile, which labourers carry to a supply depot (v0.1.2, B1 2.1: never into the ship). That is how artillery moves.</summary>
    private void GunsBack(Structure s, in Cost price)
    {
        if (price.Howitzer <= 0 && price.Mortar <= 0) return; var k = KindOf(s); var off = MathF.Max(k.HalfWide, k.HalfDeep) + 2; float x = s.X + MathF.Sin(s.Yaw) * off, z = s.Z + MathF.Cos(s.Yaw) * off;
        if (price.Howitzer > 0) { SetDown(x, z, Good.Howitzer, price.Howitzer); _w!.Out[1, (int)Good.Howitzer] -= price.Howitzer; } if (price.Mortar > 0) { SetDown(x, z, Good.Mortar, price.Mortar); _w!.Out[1, (int)Good.Mortar] -= price.Mortar; }
    }

    /// <summary>A pit is taken down: its crew packs up with the gun, so the gun's place is free for the next pit.</summary>
    private void PackUp(int tube) { var t = _tubes[tube]; var q = _squads[Infantry + tube]; for (var m = 0; m < t.Count; m++) { var i = t.First + m; FreeBody0310(i); _b[i] = Nobody(_b[i].Id, q.I, m, Side.Humans) with { X = _b[i].X, Z = _b[i].Z }; } }

    // ---- Building and mending, one thread

    /// <summary>Outlines rise by the work done on them in the last second, and Engineers and squads choose their work.</summary>
    private void StepBuilding()
    {
        StepPloughs(); // Build 5 (item 35): the Ploughs' arms, scoop by scoop, every tick (BattleSim.War.Plough.cs)
        var w = _w!; var bd = _d.Builders; GrowBugWorks(); // v0.1.1 (A6.7): the Hive's own grow only while its builders work at them (BattleSim.War.HiveOpen.cs)
        if (_tick % ISimView.TicksPerSecond != 0) return; var any = EngineersLeft(); PayWaiting(); // Build 5 (item 9): ghosts that builders started on are paid now, in the order placed
        for (var bi = 0; bi < w.Buildings.Count; bi++) // v0.3.5 crash check: by index, as Finish can place a pile (Improved > TakeDown > PayShare > SetDown) while this walks the list
        {
            var s = w.Buildings[bi]; if (s.Ruin || s.Side != Side.Humans || s.Built >= 1) continue; Rise(s); // v0.3.9 (v039-small, N1): begun, it stops shots
            if (s.Long > 0) // Build 5 (item 6): a line grows stretch by stretch (BattleSim.War.Stretches.cs)
            {
                if (s.Machine > 0) { Pieces(s); var m0 = 0; while (m0 < StretchCount(s) - 1 && StretchDone(s, m0)) m0++; s.Mach![m0] += s.Machine; s.Machine = 0; } // a Plough's work not yet on a stretch
                if (IsStrip(s)) StripPay(s); // v0310-strip: each piece is paid when it is begun
                var share = GrowLine(s, out var tm); var ploughed = PloughOn(s); s.Hands = 0; s.Busy = MathF.Min(1, tm + (ploughed ? 1 : 0)); s.Teams = (int)MathF.Ceiling(tm - 0.05f) + (ploughed ? 1 : 0); s.GainNow = share; s.Why = share > 0 || ploughed ? "" : WhyWaits(s, any); // Build 5: a Plough's scoops land at its bites
                if (share > 0 || s.Built >= 1) Lay(s); if (s.Built >= 1) { s.Busy = 0; s.Teams = 0; s.GainNow = 0; Finish(s); w.CoverVersion++; } continue;
            }
            var teams = s.Hands / ISimView.TicksPerSecond / 4; s.Hands = 0; var gain = Gain(teams) + s.Machine; s.Machine = 0; s.Busy = MathF.Min(1, teams + gain - Gain(teams)); s.Teams = (int)MathF.Ceiling(teams - 0.05f); s.GainNow = gain / MathF.Max(0.1f, Seconds(s)); // Machine: a Plough's, on top (BattleSim.War.Plough.cs)
            s.Why = gain > 0 ? "" : WhyWaits(s, any); if (gain <= 0) continue;
            s.Built = MathF.Min(1, s.Built + ISimView.TicksPerSecond * Dt * gain / MathF.Max(0.1f, Seconds(s))); if (s.Long > 0) Lay(s); if (s.Built >= 1) { s.Busy = 0; s.Teams = 0; s.GainNow = 0; Finish(s); w.CoverVersion++; /* cover: idle squads look again */ }
        }
        Teams(); Squadwork(); HandsDig(); HandsUndo(); // Build 5 (item 11): what was marked for Deconstruct (BattleSim.War.Deconstruct.cs)
    }

    /// <summary>Build 5 (item 35, check-AD a): a Plough's scoop on stretch k of line s, at the bite: up to <paramref name="metres"/> more of it dug, the line's share worked out again and
    /// the pieces passed laid at once (<see cref="Lay"/>), so the cut grows bucket by bucket; finished, it is finished here. Returns the metres dug. One thread.</summary>
    private float PloughDig(Structure s, int k, float metres)
    {
        Pieces(s); var n = StretchCount(s); if ((uint)k >= (uint)n || s.Built >= 1 || IsStrip(s) && metres > 0 && (StripShut(s, k) || !StripPays(s, k)) /* v0310-strip: each piece is paid when it is begun */) return 0; var add = MathF.Min(StretchLong(s, k) - s.Got![k], MathF.Max(0, metres)); if (add <= 1e-4f) return 0;
        s.Got[k] += add; var got = 0f; for (var j = 0; j < n; j++) got += s.Got[j]; s.Built = got >= s.Long - 1e-3f ? 1 : MathF.Min(0.9999f, got / MathF.Max(0.1f, s.Long));
        s.Why = ""; Lay(s); if (s.Built >= 1) { s.Busy = 0; s.Teams = 0; s.GainNow = 0; Finish(s); _w!.CoverVersion++; }
        return add;
    }

    /// <summary>Build 5: a Plough works line s now (its arm out on it), for the outline's words.</summary>
    private bool PloughOn(Structure s)
    {
        var w = _w!; for (var t = 0; t < TruckSlots; t++) { ref readonly var r = ref w.Rides[t]; if (r.Plough && r.Lift != Lift.None && float.IsFinite(r.AimPitch) && _squads[r.Squad].Site == s.Number) return true; } return false;
    }

    /// <summary>Item 12 (the owner): how many teams' worth some teams of Engineers on one building build. One team 100%, each more adds builders.teamAdds (50%), up to builders.teamsMost (4: 250%).
    /// Part teams (men lost) count by their share. A Plough's work comes on top of this (StepBuilding).</summary>
    /// <summary>Why an outline stands still: no Engineers at all; or (Build 5) one the player placed that no team has within its reach and nobody is on.</summary>
    private string WhyWaits(Structure s, bool any) => s.Waiting && KindOf(s).Pop > 0 && !PopRoom(KindOf(s).Pop) ? NeedsHomes : s.Waiting && s.Short != Good.None ? (s.ShortAll != 0 ? WaitingWords(s.ShortAll) : WaitingWords(1 << (int)s.Short)) /* Build 5 (item 9): the hover says what is short */ : StripStuck(s) ? StripShutWords /* v0310-strip */ : !any && !PloughsLeft() ? "No Engineers left" : !any || PloughComing(s) ? WaitingForPlough /* owed-rules: a Construction Vehicle will build it */ : s.Asked && s.Teams == 0 && !TeamReaches(s) ? NoneInReach : "Waiting for Engineers";
    /// <summary>v0.3.6 (v036-minds, D04): an outline whose crew can't get beds under the population cap now (the test WhyWaits shows as "Needs homes" and PayWaiting won't pay past).
    /// Choose passes it over and Teams lets a team go from it, as from one short of goods: a rule for both players.</summary>
    private bool NoBeds(Structure s) { var p = KindOf(s).Pop; return p > 0 && !PopRoom(p); }
    /// <summary>owed-rules: the words of an outline that a Construction Vehicle will build (it was given the job, or no Engineers are left but a vehicle is).</summary>
    internal const string WaitingForPlough = "Waiting for Construction Vehicle";
    /// <summary>owed-rules: a Construction Vehicle with its machine has s as its job (on its way or about to start). One thread, no allocation.</summary>
    private bool PloughComing(Structure s) { for (var k = 0; k < Infantry; k++) if (_squads[k] is { Trade: Trade.Plough, Able: > 0 } q && q.Truck >= 0 && q.Site == s.Number) return true; return false; }

    internal float Gain(float teams) { var bd = _d.Builders; return teams <= 1 ? MathF.Max(0, teams) : 1 + (MathF.Min(teams, MathF.Max(1, bd.TeamsMost)) - 1) * bd.TeamAdds; }

    private float Seconds(Structure s) => KindOf(s).Seconds * (s.Long > 0 ? s.Long : 1) + HangarEarth(s) /* v0310-hangar */;
    private bool EngineersLeft() { for (var k = 0; k < Infantry; k++) if (_squads[k] is { Trade: Trade.Engineers, Able: > 0 }) return true; return false; }
    /// <summary>Ours, still to be built, or hurt enough to mend.</summary>
    private bool Wants(Structure s) => s.Side == Side.Humans && !s.Ruin && !s.Doomed && s.Fox < 0 && (s.Built < 1 || s.Hp < FullHp(s) * _d.Builders.Hurt || LightWantsWiping(s) || WallWants(s) || s.Alight > 0 /* v0.3.5 (v035-siege, C13): a fire to beat out (BattleSim.War.Burning.cs) */); /* v0.3.4 (v034-walls): a filled ditch, a sealed gate */ /* v0.3.4 (contract; v034-garrison): FullHp */ // v0.1.2 (defences W3): a blinded spotlight wants wiping // Build 5: never what is marked for Deconstruct, never a squad's own foxhole
    private Structure? NearestHurt(float x, float z) { Structure? best = null; var bd = float.MaxValue; foreach (var s in _w!.Buildings) { if (!Wants(s) || s.Built < 1) continue; var d = (s.X - x) * (s.X - x) + (s.Z - z) * (s.Z - z); if (d < bd) { bd = d; best = s; } } return best; }
    private static Vector2 Along(Structure s) => new(MathF.Sin(s.Yaw), MathF.Cos(s.Yaw));
    private static Vector2 LineStart(Structure s) => new Vector2(s.X, s.Z) - Along(s) * (s.Long / 2);

    /// <summary>How many teams work at each building, by its place; filled each time it is used. Near: of those, how many are at it; Newest: the latest order among those (the one let go when too many);
    /// Ploughed: a Plough works it. Front: where bugs our squads see now stand (for Engineers at the front).</summary>
    [Save.Made("scratch, filled before each use")] private int[]? _crowd, _near, _newest; [Save.Made("scratch, filled before each use")] private bool[]? _ploughed;
    [Save.Made("scratch, filled before each use")] private Vector2[]? _front; [Save.Made("scratch, filled before each use")] private int _frontN;
    private const string TooMany = "Enough Engineers on it: one went to other work";

    /// <summary>Teams of Engineers that nobody holds take their next job in one order (Build 5, C7): an outline in reach (the one put first, else the nearest; a line by its free stretches),
    /// a far outline the player placed, mending in reach, then a hurt vehicle in reach (<see cref="ChooseVehicle"/>). Reach: war.json builders.reach of the team's anchor (items 3, 34).
    /// Buildings: at most builders.teamsMost to one; a line: one team a stretch, helpers when every stretch is taken. Far: they ride (Rides.cs). The AI commander's own (Aide) choose
    /// nothing here (Aide.cs); they only get their stretch.</summary>
    private void Teams()
    {
        var n = WarState.Most + 64; if (_crowd is null || _crowd.Length < n) { _crowd = new int[n]; _near = new int[n]; _newest = new int[n]; _ploughed = new bool[n]; }
        Array.Clear(_crowd); Array.Clear(_near!); Array.Fill(_newest!, int.MinValue); Array.Clear(_ploughed!); var most = Math.Max(1, _d.Builders.TeamsMost); RebuildClaims();
        for (var k = 0; k < Infantry; k++)
        {
            var q = _squads[k]; if (q.Able == 0 || Site(q) is not { } s) continue; if (q.Trade == Trade.Plough) { if (q.Truck >= 0 && ArmourGun(q.Truck - FirstTruck)) _ploughed![s.Slot] = true; continue; } /* v0.1.2 (armour W4): a broken arm or no operator builds nothing */ if (q.Trade != Trade.Engineers) continue; _crowd[s.Slot]++; // a crew whose machine is gone digs nothing
            if (AtWork(q, s)) { _near![s.Slot]++; if (q.Hand == 0) _newest![s.Slot] = Math.Max(_newest[s.Slot], q.Since); }
        }
        for (var k = 0; k < Infantry; k++) if (_squads[k] is { Trade: Trade.Engineers, Able: > 0, Aide: 0 } e) Anchor(e); // Review: every anchor first, so a team choosing sees where the others were just sent (TeamReaches)
        Front();
        for (var k = 0; k < Infantry; k++)
        {
            var q = _squads[k]; if (q.Trade != Trade.Engineers || q.Able == 0) continue;
            if (q.Aide > 0) { if (q.Hand == 0 && !(q.Site >= RepairBase && Righted(q.Site - RepairBase)) && ChooseTipped(q) is var ta and >= 0 && Vector2.DistanceSquared(VehicleAt(ta), new(q.X, q.Z)) < _d.Builders.Reach * _d.Builders.Reach) { if (Site(q) is { } was) _crowd[was.Slot]--; q.Site = RepairBase + ta; q.SiteAt = -1; GoWork(q, VehicleAt(ta)); continue; } /* v031-melee: a tipped vehicle near it is righted first */ if (q.Site >= RepairBase && Righted(q.Site - RepairBase)) { GoWork(q, VehicleAt(q.Site - RepairBase)); continue; } if (Site(q) is { Long: > 0, Built: < 1 } a) TeamStretch(q, a, true); continue; } // the commander's: its orders, no range; only a stretch on its line
            if (q.Hand == 2) continue; if (q.Hand == 1) { if (q.Order == Order.Hold && (_tick - q.Since) * Dt > _d.Builders.DigAfter && !WaitsForLift(q) /* v0310-fix-lift: told Lift, they take no job of their own accord till they are there */) q.Hand = 0; else continue; }
            if (q.QueueN == 0 && !(q.Site >= RepairBase && Righted(q.Site - RepairBase)) && ChooseTipped(q) is var tv and >= 0) { if (Site(q) is { } was) _crowd[was.Slot]--; q.Site = RepairBase + tv; q.SiteAt = -1; JobTaken(q); GoWork(q, VehicleAt(tv)); continue; } // v031-melee (N8): righting a tipped vehicle in reach comes before building and mending
            if (q.Site >= RepairBase) { if ((Righted(q.Site - RepairBase) || Choose(q) is null) && VehicleHurt(q.Site - RepairBase)) { GoWork(q, VehicleAt(q.Site - RepairBase)); continue; } q.Site = -1; } // repairing: until done, or a build job in reach comes first (never before a righting is done)
            var s = Site(q); if (s is not null && (!Wants(s) || s.Waiting && NoBeds(s)) && !HoleToFill(s)) { _crowd[s.Slot]--; s = null; } /* v0.1.1: a marked bug hole (BattleSim.War.BugRules.cs) */ /* v0.3.6 (v036-minds, D04): an outline that can't get beds is left, as one short of goods; the team comes back once a home stands */
            if (s is { Long: > 0, Built: < 1 }) { if (TeamStretch(q, s, false) < 0) { _crowd[s.Slot]--; s = null; } } // its stretch, or help; a full line: other work
            else if (s is not null && _near![s.Slot] > most && AtWork(q, s) && q.Since == _newest![s.Slot]) { _crowd[s.Slot]--; _near[s.Slot]--; _newest[s.Slot] = int.MaxValue; s = null; } // item 12: the last to come is let go
            if (s is null)
            {
                q.Site = -1; if (q.QueueN > 0) continue; /* v0.1.2: its queued orders come first, in order (Hands.cs Queues) */ s = Choose(q);
                if (s is null && ChooseVehicle(q) < 0) // v0.1.4 (orders, note 10): nothing left in reach: it looks again from where it stands (BattleSim.War.Jobs.cs), only for work inside our influence
                {
                    float ax = q.AnchorX, az = q.AnchorZ; if (Recentre(q)) { s = Choose(q); if (s is not null && !InInfluence(s.X, s.Z)) s = null; if (s is null) SetAnchor(q, ax, az); }
                }
                if (s is null) { var v = ChooseVehicle(q); if (v >= 0) { q.Site = RepairBase + v; q.SiteAt = -1; JobTaken(q); GoWork(q, VehicleAt(v)); } continue; } // nothing to build or mend in reach: a hurt vehicle
                q.Site = s.Number; q.SiteAt = s.Slot; _crowd[s.Slot]++; if (!InReach(q, s)) SetAnchor(q, s.X, s.Z); // a far one the player placed: the team's anchor goes with it
                if (s is { Long: > 0, Built: < 1 } && TeamStretch(q, s, false) < 0) { q.Site = -1; _crowd[s.Slot]--; continue; } JobTaken(q);
            }
            GoWork(q, s is { Long: > 0, Built: < 1 } ? TeamWorkAt(s, q) : WorkAt(s, q.X, q.Z));
        }
    }

    /// <summary>A team goes to its work: rides or walks there when far, holds when there.</summary>
    private void GoWork(Squad q, Vector2 at)
    {
        float dx = at.X - q.X, dz = at.Y - q.Z; var far = dx * dx + dz * dz > 45 * 45;
        if (far) { if (q.Order != Order.Reinforce || (q.GoX - at.X) * (q.GoX - at.X) + (q.GoZ - at.Y) * (q.GoZ - at.Y) > 20 * 20) Send(q, Order.Reinforce, at.X, at.Y); }
        else if (q.Order == Order.Reinforce && !q.Carried) Send(q, Order.Hold, at.X, at.Y);
    }
    /// <summary>A team is at its work: within reach of where it gathers.</summary>
    private bool AtWork(Squad q, Structure s) { var at = WorkAt(s, q.X, q.Z); float dx = at.X - q.X, dz = at.Y - q.Z; return dx * dx + dz * dz <= 45 * 45; }

    /// <summary>Where bugs that our squads see now stand (their own eyes, nothing more), at most as many as fit. Once a second, with Teams.</summary>
    private void Front()
    {
        _front ??= new Vector2[256]; _frontN = 0; if (_d.Builders.FrontBonus <= 0) return;
        for (var k = 0; k < Infantry && _frontN < _front.Length; k++) { var q = _squads[k]; if (q.Able == 0) continue; for (var j = 0; j < q.SeenN && _frontN < _front.Length; j++) { var i = q.Seen[j]; if ((uint)i < (uint)_b.Length && _b[i].Able && _b[i].Side == Side.Bugs) _front[_frontN++] = new Vector2(_b[i].X, _b[i].Z); } }
    }

    /// <summary>True: a bug our squads see stands within that many metres.</summary>
    private bool NearFront(Vector2 p, float within) { for (var j = 0; j < _frontN; j++) if (Vector2.DistanceSquared(_front![j], p) <= within * within) return true; return false; }

    /// <summary>The building a squad works at, if it is still there.</summary>
    private Structure? Site(Squad q) { if (q.Site < 0) return null; var all = _w!.Buildings; if ((uint)q.SiteAt < (uint)all.Count && all[q.SiteAt].Number == q.Site) return all[q.SiteAt]; return null; }

    /// <summary>A team's next work (Build 5, C7: build > mend; vehicles after, <see cref="ChooseVehicle"/>). Only jobs within builders.reach of its anchor, except an outline the player placed
    /// that nobody is on (taken when nothing is in reach). In reach: the one put first, else the nearest, mending after every outline. Full ones are skipped (builders.teamsMost; a line
    /// with no free stretch); when the nearest is full, work nobody is on comes first. Engineers are the front (the owner): work near bugs we see counts builders.frontBonus nearer,
    /// work a Plough is on builders.ploughPenalty further.</summary>
    private Structure? Choose(Squad q)
    {
        var bd = _d.Builders; var most = Math.Max(1, bd.TeamsMost); Structure? best = null, empty = null, nearest = null, far = null; float bdist = float.MaxValue, edist = float.MaxValue, ndist = float.MaxValue, fdist = float.MaxValue;
        var here = new Vector2(q.X, q.Z);
        foreach (var s in _w!.Buildings)
        {
            if (!Wants(s) || s.Waiting && (s.Short != Good.None || NoBeds(s))) continue; /* Build 5 (item 9): a ghost short of goods is not gone to; v0.3.6 (v036-minds, D04): nor one that can't get beds */ var line = s.Long > 0 && s.Built < 1; var at = line ? LineWorkAt(s, q.X, q.Z) : WorkAt(s, q.X, q.Z); var d = Vector2.Distance(at, here);
            if (!InReach(q, s)) { if (s.Asked && s.Built < 1 && _crowd![s.Slot] == 0 && (!line || HasFreeStretch(s)) && d < fdist && !TeamReaches(s)) { fdist = d; far = s; } continue; } // far: only the player's own, only one team, and only when no team has it in reach (that one takes it when free)
            if (s.Built >= 1) d += 1e5f; if (s.Alight > 0) d -= MathF.Max(0, Bu.First); // v0.3.5 (v035-siege, C13): a fire comes before every outline (burning.first)
            if (bd.FrontBonus > 0 && NearFront(at, bd.FrontBonus)) d -= bd.FrontBonus; if (_ploughed![s.Slot]) d += bd.PloughPenalty;
            if (d < ndist) { ndist = d; nearest = s; } if (line ? !HasFreeStretch(s) : _crowd![s.Slot] >= most) continue; if (d < bdist) { bdist = d; best = s; } if (_crowd![s.Slot] == 0 && d < edist) { edist = d; empty = s; }
        }
        var pick = nearest is not null && nearest != best && empty is not null ? empty : best;
        return pick is { Built: < 1 } or { Alight: > 0 } ? pick : far ?? pick; // outlines in reach, then a far one the player placed, then mending in reach; v0.3.5 (v035-siege, C13): a fire before a far outline
    }

    /// <summary>Where a team gathers to work: a line at the front of its nearest stretch still to dig, a building on the side towards them.</summary>
    private Vector2 WorkAt(Structure s, float fromX, float fromZ)
    {
        if (s.Long > 0) return LineWorkAt(s, fromX, fromZ); // Build 5: the nearest stretch still to dig (BattleSim.War.Stretches.cs)
        var d = KindOf(s); var c = new Vector2(s.X, s.Z); var to = new Vector2(fromX, fromZ) - c; var l = to.Length(); if (l < 1) to = new Vector2(-1, 0); else to /= l; return c + to * (MathF.Max(d.HalfWide, d.HalfDeep) + 6);
    }

    /// <summary>Where one man works: round a building's walls, or (Build 5) on his own piece of his team's stretch of a line (<see cref="LineSpot"/>).</summary>
    private Vector2 Spot(Structure s, int slot, Squad? q)
    {
        var near = _d.Builders.Near; if (s.Long > 0) { if (q is not null) return LineSpot(s, q, slot); return LinePoint(s, MathF.Min(s.Long, (slot % 8 + 0.5f) * s.Long / 8), (slot & 1) == 0 ? 1.6f : -1.6f); }
        var d = KindOf(s); var a = slot * 1.9f + (s.Number & 7); float u = (d.HalfWide + near * 0.5f + 0.6f) * MathF.Cos(a), v = (d.HalfDeep + near * 0.5f + 0.6f) * MathF.Sin(a); /* v0.3.9 (v039-small): the ring cut a big building's corners, so some stood inside it: those step straight out of its nearer wall */ float iu = d.HalfWide + 1.5f - MathF.Abs(u), iv = d.HalfDeep + 1.5f - MathF.Abs(v); if (iu > 0 && iv > 0) { if (iu < iv) u += u < 0 ? -iu : iu; else v += v < 0 ? -iv : iv; } float c = MathF.Cos(s.Yaw), n = MathF.Sin(s.Yaw); return new(s.X + u * c + v * n, s.Z - u * n + v * c);
    }

    /// <summary>Once a second for every squad: its engineer's kit is full again where it has moved on; field works near a squad that holds; what an attack may shoot at; the way for new men.</summary>
    private void Squadwork()
    {
        var w = _w!; var bd = _d.Builders; for (var k = 0; k < Infantry; k++)
        {
            var q = _squads[k]; if (q.Able == 0) continue;
            if (q.Trade == Trade.Soldiers)
            {
                if ((q.X - q.HeapX) * (q.X - q.HeapX) + (q.Z - q.HeapZ) * (q.Z - q.HeapZ) > 30 * 30) { q.Heaped = 0; q.HeapWork = 0; q.HeapX = q.X; q.HeapZ = q.Z; }
                // v0.1.2 (board q39, the owner: "riflemen don't help dig drawn lines"): a rifle squad no longer looks for outlines near it. It keeps only the line or crate its own
                // Trench button gave its engineer (SquadDigs), until that is done or the squad is sent elsewhere.
                if (Site(q) is not { } own || !Wants(own) || q.Order is Order.FallBack || (own.X - q.X) * (own.X - q.X) + (own.Z - q.Z) * (own.Z - q.Z) > 90 * 90 && q.Order != Order.Reinforce) q.Site = -1;
                else if (own.Long > 0 && q.Order == Order.Hold && q.Near == 0 && (_tick - q.Since) * Dt >= bd.DigAfter) TeamStretch(q, own, true); // its engineer's stretch
            }
            q.Wall = -1; if (q.Order == Order.Counter && q.Trade is Trade.Soldiers or Trade.Armed)
            {
                var best = 250f; foreach (var s in w.Buildings) { if (s.Ruin || s.Side == Side.Humans || !(s.Known || ShowAll)) continue; var e = Edge(s, q.X, q.Z, out _); if (e < best) { best = e; q.Wall = s.Slot; } }
            }
            if (q.JoinWay > 0 && _tick % 100 == 0)
            {
                var far = false; for (var i = q.First; i < q.First + q.Count && !far; i++) { ref var b = ref _b[i]; if (b.Able && (b.X - q.PostX[b.Slot]) * (b.X - q.PostX[b.Slot]) + (b.Z - q.PostZ[b.Slot]) * (b.Z - q.PostZ[b.Slot]) > 80 * 80) far = true; }
                if (!far) q.JoinWay = 0; else { var (mx, mz) = PostMiddle(q); q.JoinWay = 1 + w.Ways.Ask(mx, mz, _tick, w.Ship.X, w.Ship.Z); }
            }
        }
    }

    private static (float, float) PostMiddle(Squad q) { float x = 0, z = 0; for (var m = 0; m < q.Count; m++) { x += q.PostX[m]; z += q.PostZ[m]; } return (x / q.Count, z / q.Count); }

    /// <summary>Metres from a point to the nearest wall of a building, and that point on it.</summary>
    private float Edge(Structure s, float x, float z, out Vector2 at)
    {
        var d = KindOf(s); if (s.Long > 0 && d.Does is Purpose.Wall or Purpose.Ridge) { var a0 = LineStart(s); var dir = Along(s); at = a0 + dir * Math.Clamp(Vector2.Dot(new Vector2(x, z) - a0, dir), 0, s.Long); return MathF.Max(0, Vector2.Distance(at, new(x, z)) - d.HalfDeep); } // v0.3.4 (v034-walls): a wall or a Ridge is reached along its whole length
        float c = MathF.Cos(s.Yaw), n = MathF.Sin(s.Yaw), dx = x - s.X, dz = z - s.Z, u = Math.Clamp(dx * c - dz * n, -d.HalfWide, d.HalfWide), v = Math.Clamp(dx * n + dz * c, -d.HalfDeep, d.HalfDeep);
        at = new(s.X + u * c + v * n, s.Z - u * n + v * c); return Vector2.Distance(at, new(x, z));
    }

    /// <summary>The place in front of a squad where its engineer heaps his k-th bank: a short line across the way it faces.</summary>
    private Vector2 HeapSpot(Squad q, int k) { var fwd = new Vector2(MathF.Sin(q.Arc), MathF.Cos(q.Arc)); var side = new Vector2(fwd.Y, -fwd.X); return new Vector2(q.HeapX, q.HeapZ) + fwd * 5 + side * ((k - (_d.Builders.Kit - 1) / 2f) * 2.6f); }

    /// <summary>What an engineer is asked to do instead of holding his place (his group's thinking, every 5 ticks; any thread, writes only his task). True: he has been given a <see cref="Duty.Build"/>.
    /// Also new men walking to a squad far away: they go down the way to it.</summary>
    private bool Builds(int i, ref Body b, ref Task t, Squad q)
    {
        if (q.JoinWay > 0 && q.Order is not (Order.Reinforce or Order.Counter or Order.FallBack)) { float jx = q.PostX[b.Slot] - b.X, jz = q.PostZ[b.Slot] - b.Z; if (jx * jx + jz * jz > 80 * 80) { t.Duty = Duty.Fast; t.Way = q.JoinWay; t.Node = -1; return true; } }
        if (FoxDig(ref b, ref t, q)) return true; // v0.1.2: digging in where they were told to (Entrench, BattleSim.War.DigIn.cs)
        if (b.Role == Role.Rifleman && q.Trade == Trade.Soldiers && q.Truck < 0) return MateDigs(ref b, ref t, q); // Build 4: riflemen heap beside their engineer (v0.1.2: never a drawn line)
        if (b.Role != Role.Engineer || q.Truck >= 0) return false; var bd = _d.Builders; Structure? s;
        if (q.Near > 0 && (q.Trade != Trade.Engineers || bd.UnderFire <= 0 || (b.Slot & 1) == 0)) return false; // bugs near: Engineers are the front, two of four keep working (Building), the rest fight
        if (q.Trade == Trade.Engineers) { if (q.Hand == 0 && q.Site >= RepairBase) return RepairWork(ref b, ref t, q); /* Build 5: a vehicle */ if (q.Hand != 0 || (s = Site(q)) is null) return false; }
        else if (q.Trade == Trade.Soldiers)
        {
            if (q.Order != Order.Hold || (_tick - q.Since) * Dt < bd.DigAfter) return false; s = Site(q);
            if (s is null) { if (q.Heaped >= bd.Kit) return false; var h = HeapSpot(q, q.Heaped); if (OnStrip(h.X, h.Y)) return false; /* v0310-strip: no earth on an airstrip */ t.Duty = Duty.Build; t.Other = -1; t.X = h.X; t.Z = h.Y; t.Node = -1; t.Way = 0; return true; }
            if (!SquadWork(KindOf(s))) return false; // he builds nothing else (v0.1.1: and ammo crates)
        }
        else return false;
        if (!Wants(s) && !HoleToFill(s)) return false; var at = Spot(s, b.Slot, q); /* v0.1.1: or a marked bug hole to fill */ if ((at.X - b.X) * (at.X - b.X) + (at.Y - b.Z) * (at.Y - b.Z) > 90 * 90) return false; // still on the way: with his squad
        t.Duty = Duty.Build; t.Other = s.Slot; t.X = at.X; t.Z = at.Y; t.Node = -1; t.Way = 0; return true;
    }

    /// <summary>A man with <see cref="Duty.Build"/> (his own thinking; writes only himself and his deeds). False: he does as ordinary.</summary>
    private bool Building(int i, ref Body b, Squad q, ref Task t, FxList fx)
    {
        float lx, lz; Structure? site = null; if (t.Other >= RepairBase) { if (!CodeAt(t.Other, out lx, out lz)) return false; } // Build 5: a vehicle being repaired, a wreck being cleared
        else if (t.Other >= 0)
        {
            var all = _w!.Buildings; if (t.Other >= all.Count) return false; var s = site = all[t.Other]; if (s.Ruin || !s.Doomed && s.Built >= 1 && s.Hp >= FullHp(s) && s.Alight <= 0 /* v0.3.5 (v035-siege, C13): whole but burning, he beats it out */) return false;
            if (s.Long > 0 && s.Fox >= 0) { var yaw = PostYawOf(i, q, b.Slot); if (float.IsNaN(yaw)) yaw = q.Arc; lx = t.X + MathF.Sin(yaw); lz = t.Z + MathF.Cos(yaw); } // dug in (v0.1.2): he digs facing his own place's way (the formation's; a ring outward; a lone man his own)
            else if (s.Long > 0) { var p = LinePoint(s, Metre(s, t.X, t.Z), 0); lx = p.X; lz = p.Y; } else { lx = s.X; lz = s.Z; } // a line: across it at his own piece (Build 5, item 6)
        }
        else { if (q.Heaped >= _d.Builders.Kit) return false; lx = t.X + MathF.Sin(q.Arc); lz = t.Z + MathF.Cos(q.Arc); }
        if (StripJob(t.Other)) { b.Job = BodyJob.LayingStrip; b.JobOf = 0; } else if (b.Job == BodyJob.LayingStrip) b.Job = BodyJob.None; // v0310-strip
        if (!GoTo(i, ref b, t.X, t.Z, -1, _d.Kinds[b.Kind].Run * b.Pace, 1.2f)) { Do(ref b, Act.Run); return true; }
        if ((lx - b.X) * (lx - b.X) + (lz - b.Z) * (lz - b.Z) > 0.01f) b.Yaw = b.AimYaw = Turn(b.Yaw, MathF.Atan2(lx - b.X, lz - b.Z), 4 * Dt); var digs = DigsAt(t.Other) && site is not { Doomed: true } || HoleToFill(site); /* v0.1.1: a bug hole is filled with shovels */ Do(ref b, digs ? Act.Dig : StripAct(site, b.X, b.Z) /* v0310-strip: earth and stone with a shovel, then planks pinned; any other work: Work */); // Build 4: lines and heaps are dug with a shovel (Act.Dig); the rest is Work
        if ((_tick + i) % ISimView.TicksPerSecond == 0)
        {
            // Engineers 1 a man (4 a team); a squad's engineer builders.squadEngineer of a team; a rifleman beside him works.mateShare of that, only while his engineer digs near; a worker builders.handDig of an Engineer.
            var rate = t.Other >= WreckBase || site is { Doomed: true } ? 1 : t.Other >= RepairBase ? (q.Trade == Trade.Engineers ? 1 : 0) : site is { Fox: >= 0 } ? FoxRate(site) // Build 5: clearing, taking down, repairing, digging in
                : q.Trade switch { Trade.Engineers => 1, Trade.Workers => site is { } st && !Dug(KindOf(st)) && !SquadBuilds(KindOf(st)) ? _d.Builders.HandBuild /* v0.3.2 (v032-workers, G02): an outline labourers were sent to by hand */ : _d.Builders.HandDig, _ => b.Role == Role.Engineer ? _d.Builders.SquadEngineer * 4 : MateNear(i, q) ? _d.Builders.SquadEngineer * 4 * _d.Works.MateShare : 0 };
            if (rate > 0) { ref var f = ref fx.Add(FxKind.Labour, i, t.Other); f.P = ISimView.TicksPerSecond * rate; if (q.Near > 0 && q.Trade == Trade.Engineers) f.P *= _d.Builders.UnderFire * 2; if (b.Press > (_d.SelfCare?.Crouch ?? 0.2f)) f.P *= Math.Clamp(_d.Builders.PressedRate, 0, 1); /* v0.3.1 (v031-infantry, plan 05 L1): pressed, he works slower (pinned, the base layer stops him) */ f.X = t.X; f.Z = t.Z; } // under fire: half of them work, at builders.underFire of the whole team's pace
        }
        return true;
    }

    // ---- Build 4 (items 11, 12, the owner): everyone digs for real. Engineers as before; a squad's riflemen beside their engineer when it holds; workers on the trench and bank lines they are given.

    /// <summary>Banks and trench lines are dug with a shovel (<see cref="Act.Dig"/>): a dug line (<see cref="Purposes.IsDug"/>) or a squad engineer's heap (slot -1). Anything else is built or mended (Work).</summary>
    private bool DigsAt(int slot) { if (slot <= -2 || slot >= RepairBase) return false; if (slot < 0) return true; var all = _w!.Buildings; return (uint)slot < (uint)all.Count && Dug(KindOf(all[slot])); }

    /// <summary>The squad's engineer who can work, or -1.</summary>
    private int EngineerOf(Squad q) { for (var i = q.First; i < q.First + q.Count; i++) { ref var e = ref _b[i]; if (e.Role == Role.Engineer && e.Able && !e.Broken) return i; } return -1; }

    /// <summary>A rifleman of a squad that holds, with nobody near, heaps earth beside his engineer's heap (war.json builders.kit; 0 today). v0.1.2 (board q39, the owner: "riflemen
    /// don't help dig drawn lines"): never on a drawn line; only Engineers, labourers and the Construction Vehicle dig those (and a squad's own engineer, his Trench button's line).
    /// False: he keeps his place.</summary>
    private bool MateDigs(ref Body b, ref Task t, Squad q)
    {
        var bd = _d.Builders; if (_d.Works.MateShare <= 0 || q.Order != Order.Hold || q.Near > 0 || (_tick - q.Since) * Dt < bd.DigAfter || EngineerOf(q) < 0 || Site(q) is not null || q.Heaped >= bd.Kit) return false;
        if (HeapSpot(q, q.Heaped) is var on && OnStrip(on.X, on.Y)) return false; /* v0310-strip */ var a = b.Slot * 2.1f; var h = HeapSpot(q, q.Heaped) + new Vector2(MathF.Sin(a), MathF.Cos(a)) * 1.6f; // round the heap
        t.Duty = Duty.Build; t.Other = -1; t.X = h.X; t.Z = h.Y; t.Node = -1; t.Way = 0; return true;
    }

    /// <summary>A rifleman's digging counts only while his engineer digs beside him (within twice builders.near).</summary>
    private bool MateNear(int i, Squad q)
    {
        var e = EngineerOf(q); if (e < 0 || _b[e].Act != Act.Dig) return false; float dx = _b[e].X - _b[i].X, dz = _b[e].Z - _b[i].Z, r = _d.Builders.Near * 2; return dx * dx + dz * dz <= r * r;
    }

    /// <summary>Lines given to the workers to dig (their Numbers), and by worker place the line he digs (Number) or -1.</summary>
    private readonly List<int> _handLines = new(64);
    private readonly int[] _handDigs = NoLines();
    private static int[] NoLines() { var a = new int[WorkerSlots]; Array.Fill(a, -1); return a; }

    /// <summary>The first gang of workers: a Build order of a bank or trench line given to it is dug by free workers (the build bar's "Workers dig it"). -1: no war.</summary>
    public int WorkersGroup { get { if (_w is null) return -1; for (var g = Infantry + _tubes.Length; g < _squads.Length; g++) if (_squads[g].Trade == Trade.Workers) return g; return -1; } }
    private bool IsHands(int group) => _w is not null && group >= Infantry && group < _squads.Length && _squads[group].Trade == Trade.Workers;
    /// <summary>How many workers dig a line now (for the tests and the panel).</summary>
    internal int HandsOn(int number) { var n = 0; foreach (var d in _handDigs) if (d == number) n++; return n; }

    /// <summary>A <see cref="FxKind.Labour"/> is carried out: the building grows or is mended, or a squad's engineer heaps earth. One thread.</summary>
    private void Laboured(in Fx f)
    {
        var w = _w!; var bd = _d.Builders;
        if (f.B >= WreckBase) { WreckLabour(f.B - WreckBase, f.P); return; } // Build 5: workers clearing a marked wreck (BattleSim.War.Jobs.cs)
        if (f.B >= RepairBase) { MendVehicle(f.B - RepairBase, f.P / 4 * Dt); return; } // Build 5: Engineers repairing a vehicle
        if (f.B < 0)
        {
            var q = _squads[_b[f.A].Group]; if (q.Heaped >= bd.Kit) return; q.HeapWork += f.P; if (q.HeapWork < bd.BankSeconds * ISimView.TicksPerSecond) return; q.HeapWork = 0; var p = HeapSpot(q, q.Heaped++);
            GroundMound(p.X, p.Y, bd.BankRadius, bd.BankHeight, Side.Humans); _h.Add(new Happening(HappeningKind.Ground, 0, -1, -1, (ushort)GroundShape.Mound, p.X, p.Y, bd.BankHeight, default, bd.BankRadius)); w.CoverVersion++; return; // cover: idle squads look again
        }
        if (f.B >= w.Buildings.Count) return; var s = w.Buildings[f.B]; if (s.Ruin) return; if (s.Doomed) { if (s.Side == Side.Bugs) FillLabour(s, f.P); else UndoLabour(s, f.P); return; } /* v0.1.1: Engineers filling a bug hole (BattleSim.War.BugRules.cs) */ // Build 5: workers taking down what is marked
        if (s.Built < 1) { s.Hands += f.P; if (s.Long > 0) { Pieces(s); s.Labour![StretchOfMetre(s, Metre(s, f.X, f.Z))] += f.P; } return; } // Build 5: a line's work counts on the stretch where it was done
        MendBy(s, f.P / 4 * Dt);
    }

    /// <summary>A built building is mended by so many team-seconds (men, or a Plough); every 10 team-seconds cost builders.mendIron. One thread.</summary>
    private void MendBy(Structure s, float team)
    {
        var beat = false; BeatOut(s, team, ref beat); if (beat) return; // v0.3.5 (contract; v035-siege, C13): a fire is beaten out first (BattleSim.V035.cs)
        if (WipeLight(s, team)) return; // v0.1.2 (defences W3): resin on a spotlight's glass is wiped first (BattleSim.War.Light.cs)
        if (WallMend(s, team)) return; // v0.3.4 (v034-walls): resin cleaned off a gate, a filled ditch dug again (BattleSim.War.Walls.cs)
        var bd = _d.Builders; var full = FullHp(s); if (s.Hp >= full) return; // v0.3.4 (contract; v034-garrison): FullHp
        if (s.Mended <= 0) { if (bd.MendIron > 0 && !Pay(Side.Humans, new Cost(bd.MendIron, 0, 0, 0))) { s.Why = MendWaits; return; } s.Mended = 10; if (ReferenceEquals(s.Why, MendWaits)) s.Why = ""; }
        s.Mended -= team; if (MendPieces(s, team)) return; /* v0.1.2 (defences W3): wire and traps piece by piece (BattleSim.War.Wire.cs) */ s.Hp = MathF.Min(full, s.Hp + bd.Mend * team);
    }
    private const string MendWaits = "Waiting for iron";

    // ---- Build 5 (item 9, the owner): waiting ghosts. An order is placed before it can be paid, as Factorio's blueprints: nothing is paid when it is put down, so a cancelled one
    // gives nothing back. When builders start on it (their work lands on it), it is paid, in the order placed: an older ghost short of a good holds that good back from newer ones.
    // While a ghost is short, Short says what of (the flashing icon, ghosts W3) and Why says it in words (the hover); teams don't go to it by themselves.

    [Save.Made("scratch, filled before each use")] private int[]? _waiting; [Save.Made("scratch, filled before each use")] private readonly int[] _stock = new int[WarState.Goods];

    /// <summary>A price of nothing at all (trench and bank lines): such an order is never waiting.</summary>
    private static bool Free(in Cost c) { for (var g = 1; g < WarState.Goods; g++) if (c[(Good)g] > 0) return false; return true; }
    /// <summary>What an ordered building costs: its row's price, a line by its length.</summary>
    private Cost PriceOf(Structure s) { var d = KindOf(s); if (d.Does == Purpose.Airstrip) return StripNextCost(s); /* v0310-strip: its next piece (what was paid for it: StripPaidFor) */ return Lined(d) ? s.Improves >= 0 && PlatingRow(d) ? PlatePrice(d, s.Long) : LineCost(d, s.Long) : d.Cost; } // v0.3.5 (v035-siege, C14): a plating outline costs the plated row's line less the wall's (BattleSim.War.Plating.cs)
    /// <summary>Builders' work landed on it since the last count (men, a Plough, on any stretch).</summary>
    private static bool Worked(Structure s)
    {
        if (s.Hands > 0 || s.Machine > 0) return true; if (s.Labour is { } l) foreach (var v in l) if (v > 0) return true; if (s.Mach is { } m) foreach (var v in m) if (v > 0) return true; return false;
    }
    /// <summary>Work on an unpaid ghost counts for nothing.</summary>
    private static void Unwork(Structure s) { s.Hands = 0; s.Machine = 0; if (s.Labour is { } l) Array.Clear(l); if (s.Mach is { } m) Array.Clear(m); }

    /// <summary>Once a second, before the building grows: every waiting ghost says what it is short of; those builders started on are paid, oldest first. One thread, nothing made.</summary>
    private void PayWaiting()
    {
        var w = _w!; _waiting ??= new int[WarState.Most]; var n = 0;
        foreach (var s in w.Buildings) if (s.Waiting && !s.Ruin && s.Side == Side.Humans && s.Built < 1 && n < _waiting.Length && !IsStrip(s) /* v0310-strip: StripPay */) _waiting[n++] = s.Slot;
        if (n == 0) return;
        for (var i = 1; i < n; i++) { var v = _waiting[i]; var key = w.Buildings[v].Number; var j = i - 1; while (j >= 0 && w.Buildings[_waiting[j]].Number > key) { _waiting[j + 1] = _waiting[j]; j--; } _waiting[j + 1] = v; } // in the order placed
        for (var g = 1; g < WarState.Goods; g++) _stock[g] = Stored(Side.Humans, (Good)g);
        var held = 0; // goods an older ghost that builders started on is short of: newer ones wait behind it for those
        for (var i = 0; i < n; i++)
        {
            var s = w.Buildings[_waiting[i]]; var price = PriceOf(s); s.Short = Good.None; s.ShortAll = 0;
            for (var g = 1; g < WarState.Goods; g++) if (price[(Good)g] > _stock[g]) { s.ShortAll |= 1 << g; if (s.Short == Good.None) s.Short = (Good)g; }
            for (var g = 1; g < WarState.Goods && s.Short == Good.None; g++) if (price[(Good)g] > 0 && (held & 1 << g) != 0) { s.Short = (Good)g; s.ShortAll |= 1 << g; }
            if (!Worked(s)) continue;
            if (KindOf(s).Pop > 0 && !PopRoom(KindOf(s).Pop)) { Unwork(s); continue; } // v0.1.2: a gun pit's crew needs room under the population cap, taken when it is paid
            if (s.Short == Good.None && Pay(Side.Humans, price)) { s.Waiting = false; s.Version++; for (var g = 1; g < WarState.Goods; g++) _stock[g] -= price[(Good)g]; continue; }
            Unwork(s); for (var g = 1; g < WarState.Goods; g++) if (price[(Good)g] > _stock[g]) held |= 1 << g;
        }
    }

    // ---- People, vehicles, research: two lines at the ship

    private static readonly string[] NotEnough = ["", "Not enough laser cartridges", "Not enough shells", "Not enough iron", "Not enough copper", "Not enough coal", "Not enough food", "Not enough howitzers", "Not enough mortars", "Not enough iron ore", "Not enough rockets", "Not enough steel", "Not enough stone"]; // v0.3.4 (contract): Good.Stone
    private static readonly string MostWorkers = $"Most labourers: {WorkerSlots} of {WorkerSlots}";
    [Save.Made("words made from a constant")] private string? _mostSquads;

    /// <summary>Why make can't be begun now, "" when it can. at: the building whose line would make it; null: in general (what only a place can say is left out).</summary>
    private string WhyNot(int make, Structure? at = null)
    {
        var m = _d.Makes[make]; var w = _w!; if (m.Hidden) return NeedsResearch; /* v0310-hangar */ if (m.Made == Made.Research && w.Known.Contains(m.Name)) return "Known"; if (!Unlocked(m.Needs)) return NeedsResearch;
        if (m.Made == Made.Transport && TrucksFull(out var full)) return full; /* the 80 vehicle places */ if (m.Made is Made.Squad or Made.Engineers or Made.MedicTeam or Made.ClearingSquad) { var want = 1 + SquadsPaid(); /* v0.3.4 (v034-garrison, review 4): a place for each squad paid at a line and still being made */ var free = 0; for (var k = 0; k < Infantry && free < want; k++) if (_squads[k].Used == 0 || Empty(_squads[k].First, _squads[k].Count)) free++; if (free < want) return _mostSquads ??= $"Most squads: {Infantry} of {Infantry}"; }
        if (m.Made == Made.Labourers && HandsAlive() >= WorkerSlots) return MostWorkers;
        if (m.Made == Made.Craft && at is not null && CraftWhyNot(at) is { Length: > 0 } bay) return bay; // v0310-hangar: an empty bay
        if (m.Pop > 0 && !PopRoom(m.Pop)) return NeedsHomes; // v0.1.2 (economy W1): population is a cap (BattleSim.War.Crews.cs)
        if (m.Made == Made.Officer && !OfficerWanted()) return "Every squad has an officer"; if (m.Made == Made.Plough && PloughWhyNot() is { Length: > 0 } plough) return plough; // BattleSim.War.Plough.cs // hands: refused before the price is taken
        var side = m.At == "hive" ? Side.Bugs : Side.Humans; for (var g = 1; g < WarState.Goods; g++) if (m.Cost[(Good)g] > Stored(side, (Good)g)) return NotEnough[g]; return "";
    }

    private int HandsAlive() { var n = 0; for (var g = Infantry + _tubes.Length; g < _squads.Length; g++) { var q = _squads[g]; if (q.Trade != Trade.Workers) continue; for (var i = q.First; i < q.First + q.Count; i++) if (_b[i].Act != Act.Dead || !_b[i].Gone) n++; } return n; }

    /// <summary>The first thing waiting in one line: research, or everything else. -1: none.</summary>
    private int Head(Structure s, bool research) { for (var k = 0; k < s.Queue.Count; k++) if ((_d.Makes[s.Queue[k]].Made == Made.Research) == research) return k; return -1; }

    private void StepMaking() { StepFitting(); /* kit at the fitting halls (BattleSim.War.Kit.cs) */ StepLines(); /* v0.3.4 (contract; v034-garrison): the Muster halls and the Quarters */ var s = _w!.Ship; if (s.Ruin) return; StepLine(s, false); StepLine(s, true); }

    private void StepLine(Structure s, bool research)
    {
        var at = Head(s, research); if (at < 0) return; var make = s.Queue[at]; var m = _d.Makes[make]; if (research) ResearchSized(); var w = _w!; // v0.3.2 (v032-workers, G20): each research keeps its own progress (Research.cs)
        ref var paid = ref research ? ref w.ResearchPaid[make] : ref s.Paid; ref var part = ref research ? ref w.ResearchPart[make] : ref s.Part;
        if (!paid) { if (_tick % 10 != 0 || WhyNot(make, s) != "" || !Pay(s.Side, m.Cost)) return; paid = true; part = 0; if (research && m.Wing is { Length: > 0 }) AgePaid(make); /* v0.3.3 (contract; v033-ages): an age step's landing spot is kept */ } // v0.1.2: its population room is held from now (PopReserved)
        part += Dt / MathF.Max(0.1f, m.Seconds); if (part < 1) return; s.Queue.RemoveAt(at); if (at < s.For.Count) s.For.RemoveAt(at); paid = false; part = 0; float x = s.X - 30, z = s.Z; if (s != w.Ship) MadeAt(s, ref x, ref z); /* v0.3.4 (contract; v034-garrison): in front of a hall's doors */
        if (!research && s.Repeats.Contains(make) && s.Queue.Count < MostQueued) { s.Queue.Add(make); s.For.Add(-1); } // v0.1.2 (ui-build W4; B13 gap 45): it goes round again, and waits at the head while goods are short
        switch (m.Made)
        {
            case Made.Squad or Made.Engineers or Made.MedicTeam or Made.ClearingSquad:
            {
                var k = RaiseSquad(m.Made == Made.Engineers ? Trade.Engineers : m.Made == Made.MedicTeam ? Trade.Medics : Trade.Soldiers, Math.Max(1, m.Makeup is { Length: > 0 } list ? list.Length : MenOf(m.Made)), x, z); /* crews.engineers, squads.size, or the makeup's men */
                if (k >= 0) { var q = _squads[k]; if (m.Makeup is { Length: > 0 }) MadeUp(q, m.Makeup); q.Site = -1; q.JoinWay = 0; q.Heaped = 0; q.Hand = m.Made == Made.Engineers ? 1 : 0; Muster(q, s); SquadMade(s, q); /* v0.3.4 (contract; v034-garrison) */ } else PayBack(s.Side, m.Cost, 1, s); /* v0.3.4 (v034-garrison, review 4): no place left after all: the price goes back */
                break;
            }
            case Made.Labourers: // v0.3.2 (v032-workers, G02): the ship's meeting point on a site, a store or an outline: new labourers go straight to that work (BattleSim.War.HandJobs.cs)
                for (var n = 0; n < Math.Max(1, _d.Population.LabourersPerMake); n++) { var raised = RaiseHandAt(Trade.Workers, x + n % 4, z - 8 - n / 4 * 1.5f); if (raised >= 0 && s.RallyOn >= 0 && Find(s.RallyOn) is { } on) TieTo(raised - FirstWorker, on, true); }
                break;
            case Made.Officer: Commission(x, z); break;
            case Made.Transport: RaiseHand(Trade.Trucks, x, z + 10); break;
            case Made.Research: _w!.Known.Add(m.Name); if (m.Wing is { Length: > 0 }) AgeLearnt(make); break; // v0.3.3 (contract; v033-ages): its section falls
            case Made.Plough: RaisePlough(s); break; // BattleSim.War.Plough.cs
            case Made.Craft: CraftMade(s, m); break; // v0310-hangar: in the bay it was paid for (BattleSim.War.HangarBays.cs)
            case Made.Kit: break; // kit is not made at the ship: a fitting hall fits it (BattleSim.War.Kit.cs)
        }
    }

    /// <summary>A number raised by research: 1, plus the share of every known entry that raises it ("supply.truckCarries", "mines.rate").</summary>
    private float Raised(string name) { var by = 0f; foreach (var m in _d.Makes) if (m.Raises == name && _w!.Known.Contains(m.Name)) by += m.By; return 1 + by; }

    // ---- Walls that can be hurt

    /// <summary>A building loses health. Pen against its armour decides how much of the damage counts. From: the body that did it, or -1. One thread.</summary>
    private void HurtWall(int slot, float damage, float x, float z, float pen, int from, float at)
    {
        var w = _w!; if ((uint)slot >= (uint)w.Buildings.Count) return; var s = w.Buildings[slot]; if (s.Ruin) return; var d = KindOf(s); var mine = from >= 0 ? _b[from].Side : Side.Nobody; if (mine == s.Side && d.Does != Purpose.Cradle /* v0.3.5 (v035-raid): our own shells kill the young too */) return; if (WallPieceHurt(s, damage, x, z, pen, from)) return; /* v0.3.4 (v034-walls): a wall's crib or a Ridge's piece takes it (BattleSim.War.Walls.cs) */ damage *= GateBite(s, from); /* Biters at a gate: gate.bite */ if (damage >= _d.Stacks.BreachHit) Breached(s, damage, x, z, at); /* v0.1.2 (rooms W4): explosives open a wall */ var hurt = damage * Math.Clamp(0.55f + (pen - d.Armour) * 0.25f, 0.02f, 1); s.Hp -= hurt; Caught(s, _flaming); /* v0.3.5 (contract; v035-siege, C13): a hit may leave it alight (BattleSim.V035.cs) */
        if (_tick - s.HurtAt > 600 && s.Side == Side.Humans) Lost(); if (_tick - s.HurtAt > 600 && s.Side == Side.Bugs) BugsLost(); /* v0.2.1 */ s.HurtAt = _tick; Fought(x, z); _w!.Squares.Heat(x, z, _tick + 200); if (s.Side == Side.Bugs && mine == Side.Humans) WorkHurt(s); /* v0.1.1: its place wakes (BattleSim.War.HiveOpen.cs) */ if (s.Hp <= 0) Wreck(s);
    }

    /// <summary>A round met something hard there: perhaps an enemy wall. Any thread: only a deed.</summary>
    private void WallHit(int i, float x, float z, float damage, float pen, float at, FxList fx)
    {
        if (MathF.Abs(x) >= _g.Half - 1 || MathF.Abs(z) >= _g.Half - 1) return; var o = _g.OwnerAt(x, z); if (o == 0 || _w!.Buildings[o - 1].Side == _b[i].Side) return; ref var f = ref fx.Add(FxKind.Wall, i); f.P = o - 1; f.Q = damage; f.Y = pen; f.X = x; f.Z = z; f.At = at;
    }

    /// <summary>A burst beside walls: the nearer the edge, the worse.</summary>
    /// <remarks>v0.1.2 (defences W3): the burst lights the night (night.flash); wire and traps take it piece by piece (wire.vsBlast, traps.vsBlast); a spotlight's shutters close (light.shut) and it
    /// takes light.shutBlast of it; trench and bank lines are not boxes round their middle (the crater reshapes them).</remarks>
    private void BlastWalls(float x, float z, float damage, float pen, float near, int by, float at)
    {
        Flash(x, z, near * 3); if (damage <= 0) return; /* v0.3.10: a burst that does buildings no harm (a missile's wet salt, a fire can's) sets none alight and wakes nobody */ BlastPieces(x, z, damage, near); var all = _w!.Buildings;
        for (var bi = 0; bi < all.Count; bi++) /* v0.3.6 (contract, D01): by index; the body can reach Place */
        {
            var s = all[bi]; if (s.Ruin || s.Long > 0) continue; var d = KindOf(s); var light = d.Does == Purpose.Light ? Shutters(s, x, z) : 1; if (d.Does == Purpose.BugHole) { var o = FromHole(s, x, z); if (o < near) HoleBlast(s, damage * (1 - 0.65f * o / near), by, at, x, z); continue; } /* v0.1.1: explosives close a bug hole (BattleSim.War.BugRules.cs) */ float c = MathF.Cos(s.Yaw), n = MathF.Sin(s.Yaw), dx = x - s.X, dz = z - s.Z, u = MathF.Max(0, MathF.Abs(dx * c - dz * n) - d.HalfWide), v = MathF.Max(0, MathF.Abs(dx * n + dz * c) - d.HalfDeep), e = MathF.Sqrt(u * u + v * v); if (e < near) HurtWall(s.Slot, damage * light * OnHeart(d) /* v0.3.10 (v0310-strike): an aircraft's against a headquarters */ * (1 - 0.65f * e / near), x, z, pen, by, at);
        }
    }

    /// <summary>A man whose squad was told to attack, with no bug to shoot at, fires at the enemy building in reach (<see cref="Squad.Wall"/>). Rifles and machine guns count only a share
    /// (builders.smallArms), and then the building's armour: they scratch the Hive and can bring down a burrow. Any thread: only himself and deeds.</summary>
    private void AimsAtWall(int i, ref Body b, Squad q, BattleData.Weapon w, FxList fx)
    {
        if (q.Wall < 0 || HoldsFire(q) || b.Rounds <= 0 || b.Reload > 0 || b.Cool > 0 || b.Role == Role.Launcher) return; var all = _w!.Buildings; if (q.Wall >= all.Count) return; var s = all[q.Wall]; if (s.Ruin || s.Side == b.Side) return;
        var e = Edge(s, b.X, b.Z, out var at); if (e > w.Most) return; var n = Math.Min(b.Rounds, w.Burst / 2 + 1); b.Rounds -= n; b.Yaw = b.AimYaw = MathF.Atan2(at.X - b.X, at.Y - b.Z); b.Cool = (n / MathF.Max(0.1f, w.Shots) + w.Pause) * b.Dice.Range(0.8f, 1.4f); b.Act = Act.Fire; b.ActTime = 0;
        ref var f = ref fx.Add(FxKind.Wall, i); f.P = q.Wall; f.Q = w.Damage * n * _d.Builders.SmallArms; f.Y = w.Pen; f.X = at.X; f.Z = at.Y; f.At = 0.3f;
    }

    /// <summary>A bug with no person near and an enemy wall before it cuts at that. True: that was its tick.</summary>
    private bool Gnaws(int i, ref Body b, Household h, ref Task t, BattleData.KindData k, FxList fx)
    {
        if (GnawsLine(i, ref b, h, ref t, k, fx)) return true; // v0.1.2 (defences W3): spotlights, wire, traps, our trenches and banks (BattleSim.War.Wire.cs)
        if (!h.Awake || t.Duty != Duty.Attack) return false; float s = MathF.Sin(b.Yaw), c = MathF.Cos(b.Yaw), r = k.Radius + k.Reach + 0.7f; var o = _g.OwnerAt(b.X + s * r, b.Z + c * r); if (o == 0 || _w!.Buildings[o - 1].Side == Side.Bugs || KindOf(_w.Buildings[o - 1]).Does == Purpose.Cradle /* v0.3.5 (v035-raid): never at their own young */) return false;
        Move(i, ref b, 0, 0, false); if (b.Cool > 0) { if (b.Act != Act.Strike || b.ActTime > 0.8f) Do(ref b, Act.Idle); return true; }
        b.Cool = k.Pause * b.Dice.Range(0.8f, 1.3f); b.Act = Act.Strike; b.ActTime = 0; ref var f = ref fx.Add(FxKind.Wall, i); f.P = o - 1; f.Q = k.Strike; f.Y = k.Front + 4; f.X = b.X + s * r; f.Z = b.Z + c * r; f.At = 0.4f; return true;
    }

    /// <summary>A war ends when a headquarters falls, and by nothing else.</summary>
    private BattleEnd EndOfWar => _w!.Hive.Ruin ? BattleEnd.Won : _w.Ship.Ruin ? BattleEnd.Lost : BattleEnd.None;

    /// <summary>Why a gun has no shells, in a few words (v0.1.1, A2): none in a store its crew walks to (supply.gunStackFrom), or the crew is fetching them.</summary>
    private string NoShells(float x, float z) => Draw(x, z, MathF.Max(0, _d.Supply.GunStackFrom), Good.Shells) is null ? NoShellsNear : WaitingShells;
    private string NoShells(Structure gun) => gun.Coming[(int)Good.Shells] > 0 ? WaitingShells : NoShells(gun.X, gun.Z);
    private const string NoShellsNear = "No shells near", WaitingShells = "Waiting for shells";

    /// <summary>Numbers changed while the war goes on: buildings keep their share of health. Goods in stores stay as they are.</summary>
    private void ChangeWar(BattleData was, BattleData to) { foreach (var s in _w!.Buildings) { float a = was.Buildings[s.Kind].Health, b = to.Buildings[s.Kind].Health; if (a != b) s.Hp *= b / MathF.Max(1, a); } }
}
