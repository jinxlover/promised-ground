using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

/// <summary>v0310-medics-lifter, by squad: a Medic team that lives aboard a Lifter Mach 1. On: that aircraft's Number (0: it belongs to none). Off: told to get out; it does the next time the aircraft stands at home.</summary>
internal struct TeamSlot { public int On; public bool Off; }

/// <summary>By man of ours. Trip: the Number of the medics' trip that has taken him, when he lies wounded (0 none): nobody else carries him then. Alone: the seconds he has lain without anybody on his way to carry him.
/// Out: one of a team that lives aboard a lifter, who got out of it on a flight and isn't back in. When it has gone without him he is a medic on foot where he is, until it fetches him. One who comes out of a bed isn't Out: he walks
/// to its bay.</summary>
internal struct MedMan { public int Trip; public float Alone; public bool Out; }

/// <summary>A place the medics' lifters leave alone until this battle second, and why. Ring: a Rocket bug that ours know of reaches it; once that is gone the place is free at once. Until 0: nothing here.</summary>
internal struct MedBan { public float X, Z, Until; public CraftWhy Why; public bool Ring; }

// v0.3.10 (v0310-medics-lifter, issue 83; docs/v0310/20-aircraft-plan.md 5.7): a Lifter Mach 1 with a Medic team aboard. The owner: "No only when crewed by medics".
// - The team goes aboard by the order that puts a squad in a truck (Move onto it, What 2) and lives there. Any order to it, or "Medics out" (CraftJob.MedicsOut), and it gets out the next time the aircraft stands at home.
// - With a team aboard, and only then, it goes by itself for wounded whom nobody on foot will bring in soon (SeeksWounded): the nearest group, one landing for all of it. It attacks nothing.
// - The player's Lift comes first, then his supply route, then this (FreeLifter in BattleSim.War.CraftLift.cs; MayStart here).
// What it does on such a flight: BattleSim.War.CraftMedicsTrip.cs. The stretchers on the ramp and at the racks: BattleSim.War.CraftMedicsRack.cs. The one list of wounded all medics share: BattleSim.War.Rescue.cs.
// Unlinks is the only place that lets go of a team, and LetsGoOf the only one that lets go of the wounded a trip had taken, whichever way the aircraft or the team goes (MedicLiftClears calls the first; a trip that sees its
// aircraft gone calls the second).
// One thread (StepWar), but TeamComes and WorkAt (they only read others). Nothing is made while the war runs.
public sealed partial class BattleSim
{
    private TeamSlot[] _team = []; private MedMan[] _medMen = [];
    private readonly MedBan[] _medBans = new MedBan[16]; private int _medBanAt, _medNext;
    /// <summary>By aircraft: why its team stays at home (CraftWhy), shown when it has nothing else to say.</summary>
    private readonly byte[] _medSay = new byte[MostCraft];
    private const string LifterOthers = "Use Lift", LifterTaken = "Has a Medic team", LifterIn = "They are aboard", LifterNobody = "Nobody left to go in";

    private void MedSize() { if (_team.Length != _squads.Length) Array.Resize(ref _team, _squads.Length); if (_medMen.Length != FirstBug) Array.Resize(ref _medMen, FirstBug); } // what is in them stays: a team keeps its aircraft

    /// <summary>This squad belongs to a Lifter Mach 1. Any thread.</summary>
    private bool LivesAboard(Squad q) => (uint)q.I < (uint)_team.Length && _team[q.I].On != 0;
    /// <summary>The team of the aircraft with this Number (aboard, or on its way to it), -1 none.</summary>
    private int LinkedTo(int number) { if (number > 0) for (var q = 0; q < _team.Length; q++) if (_team[q].On == number) return q; return -1; }
    /// <summary>How many of this team are aboard that aircraft and on their feet.</summary>
    private int TeamAboard(int team, int number)
    {
        if (team < 0) return 0; var q = _squads[team]; var n = 0; for (var i = q.First; i < q.First + q.Count; i++) if (_b[i].Able && _b[i].Where == WhereIs.Aircraft && _b[i].Within == number) n++; return n;
    }
    /// <summary>How many of this team are on their feet on the ground; r over nought: within so many metres of x, z. One in the player's hands isn't: nobody waits for him, and he has no part in the work.</summary>
    private int TeamAshore(int team, float x = 0, float z = 0, float r = 0)
    {
        if (team < 0) return 0; var q = _squads[team]; var n = 0; for (var i = q.First; i < q.First + q.Count; i++) if (_b[i].Able && _b[i].Where != WhereIs.Aircraft && i != _steerI && (r <= 0 || Dist(_b[i].X, _b[i].Z, x, z) < r)) n++; return n;
    }
    /// <summary>One of this team is out in the field: he got out of its aircraft on a flight and isn't back in (MedMan.Out).</summary>
    private bool AnyOut(int team) { if (team >= 0) { var q = _squads[team]; for (var i = q.First; i < q.First + q.Count && i < _medMen.Length; i++) if (_medMen[i].Out && i != _steerI && _b[i].Able && _b[i].Where != WhereIs.Aircraft) return true; } return false; }
    /// <summary>He is on the ground and near enough to this aircraft to work round it: twice as far as the wounded of one landing lie from it (medicLift.group).</summary>
    private bool RoundIt(in Body b, in CraftSlot c) => b.Where != WhereIs.Aircraft && Dist(b.X, b.Z, c.X, c.Z) < _d.MedicLift.Group * 2;
    /// <summary>The team is at it with its aircraft: some of it are aboard, or it works round it. An order waits then until they are home.</summary>
    private bool AtItsWork(Squad q) => AnyAboard(q, _team[q.I].On) || WorkOf(q) >= 0;
    /// <summary>It is aboard another aircraft or at work round one, or aboard this very one as a Lift's passengers, who get out at its end: it can't come and live in this one now.</summary>
    private bool InAnother(Squad q, int number) => (uint)q.I < (uint)_team.Length && _team[q.I].On == number ? AnyAboard(q) && !AnyAboard(q, number) : AnyAboard(q) || WorkOf(q) >= 0;
    /// <summary>How many living are aboard it who aren't its own team: passengers and wounded.</summary>
    private int OthersAboard(int number) { var n = 0; if (number > 0) for (var i = 0; i < FirstBug; i++) { ref readonly var b = ref _b[i]; if (b.Where == WhereIs.Aircraft && b.Within == number && b.Act != Act.Dead && !FliesHer(b)) n++; } return n; }

    // ---- Aboard: the order, its question and its ghosts (from BattleSim.War.Garrison.cs)

    private const float ClickLate = 0.25f; // s: a click is this old when it gets here, and one that flies has gone on meanwhile
    /// <summary>The Lifter Mach 1 that stands over x, z (aloft: or flies there), the nearest: its place in the list, -1 none.</summary>
    private int LifterAt(float x, float z, bool aloft)
    {
        var best = -1; var bd = float.MaxValue; if (_w is null || !float.IsFinite(x) || !float.IsFinite(z)) return -1; for (var k = 0; k < _craft.Length; k++)
        {
            ref readonly var c = ref _craft[k]; if (!IsLifter(c)) continue; var half = CraftKindOf(c).Long / 2; var d = Dist(c.X, c.Z, x, z); if (Aloft(c)) { if (!aloft || d > half + c.Speed * ClickLate) continue; }
            else { InFrame(c, x, z, out var f, out var r); if (MathF.Abs(f) > half + 1 || MathF.Abs(r) > HullAside) continue; } if (d < bd) { bd = d; best = k; }
        }
        return best;
    }

    /// <summary>CanEnter, where no bunker, room or truck is: could this squad go aboard the Lifter Mach 1 there? EnterGuess.Craft names it whenever the answer is about one.</summary>
    private EnterGuess LifterGuess(Squad q, float x, float z)
    {
        var medics = q.Trade == Trade.Medics; var k = OnFoot(q) ? LifterAt(x, z, medics) : -1; if (k < 0) return new(false, 0, ""); var number = _craft[k].Number; if (!medics) return new(false, 0, LifterOthers, Craft: number);
        var other = LinkedTo(number); if (other >= 0 && other != q.I) return new(false, 0, LifterTaken, Craft: number); if (InAnother(q, number)) return new(false, 0, LiftGetOut, Craft: number);
        var able = Goers(q); if (able == 0) return new(false, 0, LifterNobody, Craft: number); if (other == q.I && !_team[q.I].Off && AllAboard(q)) return new(false, 0, LifterIn, Craft: number); return new(true, able, "", Craft: number);
    }

    /// <summary>EnterPosts, for the same: each of them in a seat.</summary>
    private bool LifterPosts(in Told o, Span<PostGuess> into, out int n)
    {
        n = 0; var q = _squads[o.Group]; if (!LifterGuess(q, o.X, o.Z).Can || LifterAt(o.X, o.Z, true) is not (var k and >= 0)) return false; ref readonly var c = ref _craft[k];
        for (var m = 0; m < q.Count && n < into.Length; m++) { ref readonly var b = ref _b[q.First + m]; if (!Goes(b)) continue; var s = SeatAt(n); var at = OnField(c, s.X, s.Z); into[n++] = new PostGuess(b.Id, at.X, at.Y, c.Yaw, 0, Act.Ride, false); }
        return true;
    }

    /// <summary>Enter, where no bunker, room or truck is: the team belongs to this aircraft from now on and walks to its bay, where it goes aboard (TeamLook). False: they can't; it is taken as an ordinary move.</summary>
    private bool BoardsLifter(Squad q, in Told o)
    {
        MedSize(); if (!OnFoot(q) || q.Trade != Trade.Medics || LifterAt(o.X, o.Z, true) is not (var k and >= 0)) return false; var number = _craft[k].Number; if (LinkedTo(number) is var other && other >= 0 && other != q.I || InAnother(q, number)) return false;
        if (_team[q.I].On == number && WorkOf(q) >= 0) { _team[q.I].Off = false; return true; } // they work round it just now: they go on, and stay with it
        if (q.Enter >= 0 && BunkerOf(q) is { } was) Leave(q, was); if (q.Truck >= 0) OffTruck(q); if ((uint)q.I < (uint)_tripOf.Length && _tripOf[q.I] != 0) { _tripOf[q.I] = 0; LetBe(q); } /* a Lift that was to fetch them */ if (_team[q.I].On != number) Unlinks(q.I); _team[q.I] = new TeamSlot { On = number }; if ((uint)q.I < (uint)_tendTo.Length) _tendTo[q.I] = 0; ToBay(q, k); return true;
    }

    /// <summary>The places in the hangar where a team waits for its aircraft: along the bay's outer wall, clear of the fans: so far aside, from so far out on, so far apart (m). They go with the model (assets/places/hangar.place).</summary>
    private const float WaitAside = 13.1f, WaitOut = 5, WaitStep = 1.2f;

    /// <summary>Where man m of the team waits for this aircraft: in its hangar (h, its place in the list); with none (-1), at the ship's bay.</summary>
    private Vector2 WaitsAt(in CraftSlot c, int h, int m) { if (h >= 0) return HangarPoint(_hangars[h], c.Bay == 0 ? -WaitAside : WaitAside, WaitOut + WaitStep * m); var (x, z) = CareDoor(ShipBay); return new(x, z); }
    /// <summary>The team's posts are at its aircraft's bay from now on (WaitsAt). Those aboard don't move; one who comes out of hospital walks there; whoever was left out in the field keeps the post he has.</summary>
    private void ToBay(Squad q, int k)
    {
        ref readonly var c = ref _craft[k]; var h = HangarAt(c.Hangar); Span<PostKept> had = stackalloc PostKept[TeamMost]; had.Clear(); for (var m = 0; m < q.Count && m < TeamMost && q.First + m < _medMen.Length; m++) if (_medMen[q.First + m].Out) had[m] = KeepPost(q, m);
        var to = WaitsAt(c, h, 0); NothingElse(q); Send(q, Order.Reinforce, to.X, to.Y); if (h >= 0) for (var m = 0; m < q.Count; m++) { var at = WaitsAt(c, h, m); q.PostX[m] = at.X; q.PostZ[m] = at.Y; q.PostNode[m] = -1; q.PostYaw[m] = _hangars[h].Yaw; } GivePosts(q, had);
    }
    /// <summary>The team's posts are behind the ramp of its aircraft, for whoever is aboard or round it. One who is far off goes on to where he was going.</summary>
    private void ToRamp(Squad q, in CraftSlot c)
    {
        Span<PostKept> had = stackalloc PostKept[TeamMost]; had.Clear(); for (var m = 0; m < q.Count && m < TeamMost; m++) { ref readonly var b = ref _b[q.First + m]; if (b.Where != WhereIs.Aircraft && !RoundIt(b, c)) had[m] = KeepPost(q, m); }
        var at = OnField(c, RampEnd - _d.Lifting.HomeOut, 0); NothingElse(q); Send(q, Order.Hold, at.X, at.Y); GivePosts(q, had);
    }
    private const int TeamMost = 32; // a guard: more men than any squad of medics has
    /// <summary>One man's post, kept while the others of his squad are sent somewhere. Has: there is one.</summary>
    private struct PostKept { public bool Has; public float X, Z, Yaw; public int Node; }
    private static PostKept KeepPost(Squad q, int m) => new() { Has = true, X = q.PostX[m], Z = q.PostZ[m], Yaw = q.PostYaw[m], Node = q.PostNode[m] };
    private static void GivePosts(Squad q, ReadOnlySpan<PostKept> had) { for (var m = 0; m < q.Count && m < had.Length; m++) if (had[m].Has) { q.PostX[m] = had[m].X; q.PostZ[m] = had[m].Z; q.PostYaw[m] = had[m].Yaw; q.PostNode[m] = had[m].Node; } }
    /// <summary>Once a second, when the team has no work round its aircraft: whoever was left out in the field, but so near its bay that he can walk (medicLift.bedFar), isn't Out any more. True: one who should be at the bay has his post
    /// somewhere else: he was healed in a bed, or its aircraft has another bay now.</summary>
    private bool NotAtBay(Squad q, in CraftSlot c)
    {
        var h = HangarAt(c.Hangar); var off = false; var near = h >= 0 ? _d.MedicLift.Comes / 3 : MathF.Max(_d.MedicLift.Comes, _d.Lifting.Reach); /* at the ship's bay they stand in cover round it, as any squad does */ for (var m = 0; m < q.Count && q.First + m < _medMen.Length; m++)
        {
            ref readonly var b = ref _b[q.First + m]; if (!b.Able || b.Where == WhereIs.Aircraft) continue; var at = WaitsAt(c, h, m); ref var o = ref _medMen[q.First + m]; if (o.Out && Dist(b.X, b.Z, at.X, at.Y) < _d.MedicLift.BedFar) o.Out = false;
            off |= !o.Out && Dist(q.PostX[m], q.PostZ[m], at.X, at.Y) > near;
        }
        return off;
    }
    /// <summary>Whatever the squad had been told before is over.</summary>
    private static void NothingElse(Squad q) { q.QueueN = 0; q.Patrols = false; q.Follows = -1; q.Suspended = q.Forced = false; q.HasLast = false; q.LineState = 0; }

    // ---- Off again

    /// <summary>GiveSquad: a person's own order to the team. None of it aboard, nor at work round it: it is an ordinary Medic team again, at once. Else it goes home with its aircraft, gets out there, and does it then. Told onto the
    /// same aircraft again (Enter), it stays.</summary>
    private void TeamTold(Squad q, in Told o)
    {
        if (!LivesAboard(q) || o.Kind is OrderKind.HoldFire or OrderKind.Stance or OrderKind.Face or OrderKind.Post or OrderKind.FireAt) return; if (AtItsWork(q)) _team[q.I].Off = true; else Unlinks(q.I);
    }
    /// <summary>TendOrder: the team was sent to a wounded man. With its aircraft, that isn't an order to get out: it goes for him next, however light his wound (NextLonely). True: so they don't walk there.</summary>
    private bool TeamTends(Squad q) { if (!LivesAboard(q)) return false; if (AtItsWork(q)) return !_team[q.I].Off; Unlinks(q.I); return false; }

    /// <summary>CraftDo, medics out. An aircraft without a team: nothing.</summary>
    partial void CraftMedicsOut(int k)
    {
        if ((uint)k >= (uint)_craft.Length || _craft[k].Number == 0 || LinkedTo(_craft[k].Number) is not (var q and >= 0)) return; if (AtItsWork(_squads[q])) _team[q].Off = true; else Unlinks(q);
    }

    /// <summary>The team doesn't belong to its aircraft any more, whatever becomes of either. A trip of theirs goes on without it and lets go of whoever lies on the ground (RescueStep).</summary>
    private void Unlinks(int team)
    {
        if ((uint)team >= (uint)_team.Length) return; var number = _team[team].On; _team[team] = default; if (number == 0) return; for (var t = 0; t < _trips.Length; t++) if (_trips[t].Number != 0 && _trips[t].Team1 == team + 1) _trips[t].Team1 = 0;
        if (CraftAt(number) is var k and >= 0 && _craft[k].Medics == team + 1) _craft[k].Medics = 0; var q = _squads[team]; if (q.InCraft == number && !AnyAboard(q, number)) q.InCraft = 0; for (var i = q.First; i < q.First + q.Count && i < _medMen.Length; i++) _medMen[i].Out = false;
    }

    partial void MedicLiftClears(KeptBy what, int at, int from)
    {
        switch (what)
        {
            case KeptBy.Body: if ((uint)at < (uint)_medMen.Length) { _medMen[at] = (uint)from < (uint)_medMen.Length ? _medMen[from] : default; _medMen[at].Out = false; /* he is in another squad now */ } break;
            case KeptBy.Squad: if ((uint)at < (uint)_tendTo.Length) _tendTo[at] = 0; Unlinks(at); break;
            case KeptBy.Craft: _medSay[at] = 0; for (var q = 0; q < _team.Length; q++) if (_team[q].On != 0 && CraftAt(_team[q].On) < 0) Unlinks(q); break; // its trip sees that it is gone (RescueStep, TeamStep) and lets the wounded go
        }
    }

    // ---- Each tick

    partial void StepMedicLifts()
    {
        MedSize(); var now = _tick * Dt; for (var t = 0; t < _trips.Length; t++) if (_trips[t].Number != 0) { if (_trips[t].Kind == TripKind.Medics) RescueStep(t, now); else if (_trips[t].Kind == TripKind.Team) TeamStep(t, now); }
        if (_tick % ISimView.TicksPerSecond != 8) return; // once a second, the tick after the medics' own look (StepMedics)
        LonelyLook(); for (var q = 0; q < _team.Length; q++) if (_team[q].On != 0) TeamLook(q, now); var first = _medNext; for (var n = 0; n < _craft.Length; n++)
        {
            var k = (first + n) % _craft.Length; ref var c = ref _craft[k]; if (!IsLifter(c) || LinkedTo(c.Number) < 0) { _medSay[k] = 0; continue; } if (!MayStart(k, now)) { if (Aloft(c) || TripOfCraft(c.Number) is var t and >= 0 && (_trips[t].Kind != TripKind.Route || _trips[t].Stage != TripStage.Waits)) _medSay[k] = 0; continue; }
            _medNext = k + 1; if (!SeeksWounded(k, now) && _medSay[k] == 0 && !Aloft(c) && c.Why is CraftWhy.TooFar or CraftWhy.BugsNearThem or CraftWhy.RocketNearThem or CraftWhy.OurFireThere) c.Why = CraftWhy.None; /* that ended its last flight; nothing keeps it from anybody now */ break; // one of them a second
        }
    }

    /// <summary>One team, once a second. Its aircraft gone, or nobody of it alive: it belongs to none. Else it goes aboard or gets out, when the aircraft stands with nothing else to do.</summary>
    private void TeamLook(int team, float now)
    {
        ref var s = ref _team[team]; var k = CraftAt(s.On); var q = _squads[team]; var alive = false; for (var i = q.First; i < q.First + q.Count && !alive; i++) alive = _b[i].Act != Act.Dead && !_b[i].Gone; if (k < 0 || !alive || q.Trade != Trade.Medics) { Unlinks(team); return; }
        ref var c = ref _craft[k]; c.Medics = AnyAboard(q, s.On) || WorkOf(q) >= 0 ? team + 1 : 0; /* what the panel and its sign show */ if (!s.Off && WorkOf(q) < 0 && NotAtBay(q, c) && q.Near == 0 /* a fight on their way first */) ToBay(q, k); if (!Idle(k, out var route)) return; if (s.Off && TeamAboard(team, s.On) == 0) { Unlinks(team); return; } if (!s.Off && (TeamAshore(team, c.X, c.Z, _d.MedicLift.Comes) == 0 || FreeSeat(s.On) < 0)) return;
        if (route >= 0) RouteLetsGo(route); var t = NewTrip(TripKind.Team, c.X, c.Z, false); if (t < 0) return; ref var p = ref _trips[t]; p.Craft = c.Number; p.Team1 = team + 1; p.FromX = c.X; p.FromZ = c.Z; TripGoes(ref p, s.Off ? TripStage.Puts : TripStage.Boards, now);
        if (!AtHomeBay(c)) MedTask(ref c, p); // in the open its Task keeps the hangar from drawing it in meanwhile
    }
    private bool AtHomeBay(in CraftSlot c) => HangarAt(c.Hangar) is var h and >= 0 && InBay(c, _hangars[h]);
    /// <summary>It stands still on the ground and no trip has it, or only a route that waits with nothing aboard and nothing to do (Spare; route: that trip, -1 none).</summary>
    private bool Idle(int k, out int route)
    {
        route = -1; ref readonly var c = ref _craft[k]; if (!IsLifter(c) || Aloft(c) || c.Goes != CraftGoes.Nowhere || c.Aim != CraftAim.Stay || c.Doing == CraftDoing.Rolling) return false; var t = TripOfCraft(c.Number); if (t < 0) return c.Task == CraftTask.None;
        if (_trips[t].Kind != TripKind.Route || _trips[t].Stage != TripStage.Waits || !_trips[t].Spare || _trips[t].Crates > 0 || _trips[t].Opened > 0 || !AtHomeBay(c)) return false; route = t; return true;
    }

    /// <summary>A trip of the team's own: the aircraft stands with its doors open and they come in by the ramp (Boards), or get out (Puts).</summary>
    private void TeamStep(int t, float now)
    {
        ref var p = ref _trips[t]; var k = CraftAt(p.Craft); if (k < 0 || !IsLifter(_craft[k]) || Aloft(_craft[k])) { p = default; return; } ref var c = ref _craft[k]; var team = p.Team1 - 1; TeamSettles(t, k); var moving = Settling(c.Number);
        if (!p.Second)
        {
            if (!DoorsOpen(ref p, ref c, now)) return; if (team < 0) { p.Second = true; return; }
            if (p.Stage == TripStage.Puts) { if (!_team[team].Off /* told aboard again */ || TeamOut(ref p, c, team, now)) p.Second = true; return; }
            if (TeamIn(ref p, k, team, now)) { p.Since = now; return; } if (_team[team].Off || FreeSeat(c.Number) < 0 || TeamAshore(team, c.X, c.Z, _d.MedicLift.Comes) == 0 || now - p.Since > _d.Lifting.Ground) p.Second = true; return;
        }
        if (moving || !DoorsShut(ref c)) return; if (team >= 0 && p.Stage == TripStage.Puts && TeamAboard(team, c.Number) == 0) Unlinks(team);
        if (c.Task == CraftTask.Wounded) NoTask(ref c); p = default;
    }

    /// <summary>One more of the team who stands at the foot of the ramp goes up to a seat. Not one who carries a man, at either end of the stretcher, or goes for one: the two step off the ramp with it right where those stand who go in.</summary>
    private bool TeamIn(ref TripSlot p, int k, int team, float now)
    {
        if (now < p.Way0 || FreeSeat(_craft[k].Number) is not (var seat and >= 0)) return false; ref var c = ref _craft[k]; var foot = OnField(c, RampEnd - RampFoot, 0); var q = _squads[team]; var best = -1; var bd = RampSteps;
        for (var i = q.First; i < q.First + q.Count; i++) { ref readonly var b = ref _b[i]; if (b.Carries < 0 && ((uint)i >= (uint)_medicJob.Length || _medicJob[i] < MedBear) && (CanBoard(i, b) || HandBoards(i, b)) && Dist(b.X, b.Z, foot.X, foot.Y) is var d && d < bd) { bd = d; best = i; } }
        if (best < 0 || !StepsIn(best, k, seat)) return false; HandSeated(best); c.Medics = team + 1; p.Way0 = now + MathF.Max(0.1f, _d.Lifting.InEach); return true;
    }

    /// <summary>Those of the team who sit in it get up and go out, each way one after another. True: none of them is aboard any more.</summary>
    private bool TeamOut(ref TripSlot p, in CraftSlot c, int team, float now)
    {
        var q = _squads[team]; var any = false; for (var i = q.First; i < q.First + q.Count && i < _tripMan.Length; i++)
        {
            ref readonly var b = ref _b[i]; if (!b.Able || b.Where != WhereIs.Aircraft || b.Within != c.Number) continue; any = true; ref var m = ref _tripMan[i]; if (m.Does != TripDoes.Sits) continue;
            ref var free = ref WayFree(ref p, WayOut(b.Port)); if (now < free) continue; free = now + MathF.Max(0.2f, _d.Lifting.OutEach); m.Does = TripDoes.WalksOut; m.T = 0;
        }
        return !any;
    }

    /// <summary>Each tick: those who have come to where they were walking inside: in their seats they sit, at the foot of the ramp or a door they are out. It goes by who is aboard, whether the team is still this trip's or not: nobody may be
    /// left half way, or its doors would never shut (Settling).</summary>
    private void TeamSettles(int t, int k)
    {
        ref var p = ref _trips[t]; ref readonly var c = ref _craft[k]; Span<Vector3> w = stackalloc Vector3[5]; for (var i = 0; i < FirstBug && i < _tripMan.Length; i++)
        {
            ref readonly var b = ref _b[i]; if (b.Where != WhereIs.Aircraft || b.Within != c.Number || b.Act == Act.Dead) continue; ref var m = ref _tripMan[i];
            if (m.Does is TripDoes.ToDoor or TripDoes.RopeOut or TripDoes.RopeDown /* it stands on the ground: nobody ropes */ || !b.Able && m.Does is TripDoes.ToSeat or TripDoes.ToRamp or TripDoes.WalksOut) { m.Does = TripDoes.Sits; continue; }
            if (m.Does == TripDoes.ToSeat) { var n = PathSeat(SeatAt(b.Port), m.FromF, m.FromR, w); if (m.T * InPace >= PathLong(w[..n])) m.Does = TripDoes.Sits; continue; }
            if (m.Does is not (TripDoes.WalksOut or TripDoes.ToRamp)) continue; var o = m.Does == TripDoes.ToRamp ? PathLeave(m.FromF, m.FromR, w) : PathOut(b.Port, w); if (m.T * OutPace < PathLong(w[..o])) continue; GetsOff(i, c); _tripMan[i] = default;
            if (p.Kind != TripKind.Medics || p.Team1 == 0 || b.Group != p.Team1 - 1) continue; _medMen[i].Out = true; if (p.Placed) continue; p.Placed = true; if (!_team[b.Group].Off /* else it has an order of its own */) ToRamp(_squads[b.Group], c); // the first is out: whoever has nothing to carry holds a place behind the ramp
        }
    }

    /// <summary>Man, with TripWalks: one of the team on the ground near its aircraft, which stands open for him: to his place behind its ramp. While they have an order for later (Off) whoever has nothing to carry waits there too, and
    /// doesn't walk off to do it. His own thread: he writes only himself.</summary>
    private bool TeamComes(int i, ref Body b, Squad q)
    {
        if (!LivesAboard(q) || TripOfCraft(_team[q.I].On) is not (var t and >= 0)) return false; ref readonly var p = ref _trips[t]; var k = CraftAt(p.Craft); if (k < 0 || Aloft(_craft[k]) || p.Second || !(p.Kind == TripKind.Team ? p.Stage == TripStage.Boards : p.Kind == TripKind.Medics && (p.Calls || _team[q.I].Off && WorkOf(q) >= 0 && _medicFor[i] < 0)) || !CanBoard(i, b)) return false;
        ref readonly var c = ref _craft[k]; var far = p.Kind == TripKind.Team ? _d.MedicLift.BayNear : _d.MedicLift.Group * 2; if (Dist(b.X, b.Z, c.X, c.Z) >= far) return false; var place = 0; for (var j = q.First; j < i; j++) if (CanBoard(j, _b[j]) && Dist(_b[j].X, _b[j].Z, c.X, c.Z) < far) place++; Queues(i, ref b, _craft[k], place, _d.Kinds[b.Kind].Run * b.Pace); return true;
    }
    /// <summary>KeepsClear: one of a team that works round its aircraft has no need to run out from under it.</summary>
    private bool AtItsLifter(Squad q) => LivesAboard(q) && TripOfCraft(_team[q.I].On) is var t and >= 0 && _trips[t].Kind is TripKind.Medics or TripKind.Team && CraftAt(_trips[t].Craft) is var k and >= 0 && !Aloft(_craft[k]);

    // ---- The one list of wounded (BattleSim.War.Rescue.cs)

    /// <summary>The trip of this squad's aircraft, while that stands open by the wounded or by the beds and the squad works round it; -1 none.</summary>
    private int WorkOf(Squad q) => LivesAboard(q) && TripOfCraft(_team[q.I].On) is var t and >= 0 && _trips[t].Kind == TripKind.Medics && _trips[t].Stage is TripStage.Boards or TripStage.Unloads ? t : -1;
    /// <summary>The same for one man of it: he is near enough to work there. One who was left somewhere else, or is on his way from a bed, has no part in it.</summary>
    private int WorkAt(int i) => (uint)_b[i].Group < (uint)_team.Length && WorkOf(_squads[_b[i].Group]) is var t and >= 0 && CraftAt(_trips[t].Craft) is var k and >= 0 && RoundIt(_b[i], _craft[k]) ? t : -1;
    /// <summary>FreeMedic, for a man of such a team: he takes jobs while he works round its aircraft, or where he was left behind. On his way to the aircraft, or called back in, he doesn't.</summary>
    private bool TeamWorks(int i) => WorkAt(i) is var t and >= 0 ? !_trips[t].Calls && !_trips[t].Second : (uint)i < (uint)_medMen.Length && _medMen[i].Out;
    /// <summary>Keeps and CallBearer: a medic who works round his aircraft doesn't drop a man for a few bugs far off (medics.danger, calm): when they go is decided for all of them (Loads, Puts down).</summary>
    private bool TeamStays(int i) => WorkAt(i) >= 0;

    /// <summary>CallBearer: may this medic carry this man? One whom a lifter has taken is its own team's, and nobody else's; that team carries nobody else meanwhile. first: he would be the one in front. They go two to a stretcher, so
    /// half of them at most are that, and an odd one drags.</summary>
    private bool TeamCarries(int i, int v, bool first)
    {
        if ((uint)v >= (uint)_medMen.Length) return true; var q = _squads[_b[i].Group]; var t = WorkAt(i); if (t < 0) return _medMen[v].Trip == 0; if (_medMen[v].Trip != _trips[t].Number) return false; if (!first) return true;
        int front = 0, able = 0; for (var j = q.First; j < q.First + q.Count; j++) { if (!_b[j].Able || WorkAt(j) < 0) continue; able++; if (_medicJob[j] == MedBear) front++; } return front < (able + 1) / 2;
    }

    /// <summary>CareTo, for this very man: one whom a lifter has taken goes up its ramp, and from there to the bed it landed for while that is free; anybody else as ever.</summary>
    private int CareToOf(int v, int now, bool team, float x, float z, bool beds)
    {
        if ((uint)v >= (uint)_medMen.Length || _medMen[v].Trip == 0 || TripAt(_medMen[v].Trip) is not (var t and >= 0)) return CareTo(now, team, x, z, beds); ref readonly var p = ref _trips[t]; var k = CraftAt(p.Craft);
        if (p.Stage == TripStage.Boards && k >= 0) return LifterRamp - k; if (p.Stage == TripStage.Unloads && BedHere(p)) return p.Ward > 0 && Find(p.Ward) is { } s ? s.Slot : ShipBay; return CareTo(now, team, x, z, beds);
    }

    /// <summary>He lies there until somebody carries him: asleep from gas, or with a heavy wound, bound or not. One with a light wound is bound by whoever is near, or by himself, and gets up.</summary>
    private bool NeedsBed(int v) { ref readonly var b = ref _b[v]; return b.Side == Side.Humans && b.Alive && !b.Gone && b.Within < 0 && !b.Riding && b.Killer == 0 && (b.Asleep || b.Down && b.Heavy) && !InBay(v); }
    /// <summary>Somebody is on his way to carry him, or has him. One who only binds him doesn't count.</summary>
    private bool BearerOn(int v) => _b[v].Carrier >= 0 || (uint)v < (uint)_carer.Length && (_bearer[v] >= 0 || _carer[v] >= 0 && _medicJob[_carer[v]] != MedBind);

    /// <summary>Once a second: how long each has lain with nobody on his way. And whoever is up, dead, in a bed or in somebody else's aircraft isn't a trip's any more; nor one with a light wound (the player sent them to him) once he is
    /// bound. A medic who is in an aircraft, in a bed or in another squad isn't out in the field any more.</summary>
    private void LonelyLook()
    {
        for (var v = 0; v < _medMen.Length; v++)
        {
            ref var m = ref _medMen[v]; ref readonly var b = ref _b[v]; if (m.Out && (b.Where == WhereIs.Aircraft || b.Within >= 0 || b.Act == Act.Dead || b.Gone || InBay(v) || (uint)b.Group >= (uint)_team.Length || _team[b.Group].On == 0)) m.Out = false;
            if (m.Trip == 0 && m.Alone == 0 && !b.Down && !b.Asleep) continue; var needs = NeedsBed(v); m.Alone = needs && !BearerOn(v) ? m.Alone + 1 : 0; if (m.Trip == 0) continue;
            var t = TripAt(m.Trip); if (t < 0 || !needs && !BleedsOut(b) && !(b.Where == WhereIs.Aircraft && b.Within == _trips[t].Craft && (b.Down || b.Asleep))) m.Trip = 0;
        }
    }
    /// <summary>The wounded this trip had taken and who aren't aboard are anybody's again, and call at once.</summary>
    private void LetsGoOf(int trip) { if (trip > 0) for (var v = 0; v < _medMen.Length; v++) if (_medMen[v].Trip == trip && _b[v].Where != WhereIs.Aircraft) { _medMen[v].Trip = 0; _medMen[v].Alone = 0; if ((uint)v < (uint)_careAsk.Length) _careAsk[v] = 0; } }

    // ---- Which wounded, and why not

    /// <summary>Metres from x, z to the nearest bed: a hospital with one free, or the ship's bay.</summary>
    private float BedAway(float x, float z) { var d = float.MaxValue; if (!_w!.Ship.Ruin) { var (sx, sz) = CareDoor(ShipBay); d = Dist(sx, sz, x, z); } if (WardFor(-1, x, z) is { } s) { var (wx, wz) = DoorOf(s); d = MathF.Min(d, Dist(wx, wz, x, z)); } return d; }

    /// <summary>Nobody on foot will bring him in soon: no bearer has been on his way to him for medicLift.alone seconds, and the nearest bed is farther than medicLift.bedFar.</summary>
    private bool Lonely(int v) => _medMen[v].Trip == 0 && _medMen[v].Alone > 0 && _medMen[v].Alone >= _d.MedicLift.Alone && NeedsBed(v) && !BearerOn(v) && BedAway(_b[v].X, _b[v].Z) > _d.MedicLift.BedFar;

    private MedBan BannedAt(float x, float z) { var now = _tick * Dt; foreach (ref readonly var b in _medBans.AsSpan()) if (b.Until > now && Dist(b.X, b.Z, x, z) < _d.MedicLift.Group && !(b.Ring && RingAt(b.X, b.Z) < 0)) return b; return default; }
    /// <summary>The medics' lifters leave this place alone for medicLift.again seconds; one that only a known Rocket bug kept them from, until that is gone.</summary>
    private void Bans(float x, float z, CraftWhy why) { _medBans[_medBanAt] = new MedBan { X = x, Z = z, Until = _tick * Dt + _d.MedicLift.Again, Why = why, Ring = why == CraftWhy.RocketNearThem && RingAt(x, z) >= 0 }; _medBanAt = (_medBanAt + 1) % _medBans.Length; }

    /// <summary>Bugs that our side sees are within r metres of x, z.</summary>
    private bool SeenNear(float x, float z, float r) => Inside(new LandMark(new Vector2(x, z), new Vector2(0, 1), r * 2, r * 2, 0, MarkShape.Disc), 0, Side.Bugs) > 0;
    /// <summary>A strike of ours, shells, fire or gas are on that landing square, or will be.</summary>
    private bool FireOver(float x, float z)
    {
        if (InDanger(x, z)) return true; foreach (ref readonly var c in _calls.AsSpan()) if (c.On && c.Stage != (byte)CallStage.Off && CallRow(c.Number) is { } r && MarkOf(c, r).Holds(new Vector2(x, z), DangerOf(c, r) + _d.Lifting.Square / 2)) return true; return false;
    }
    /// <summary>From x, z there is a way to toX, toZ that keeps out of the rings of the Rocket bugs we know (on the flight itself Around finds it).</summary>
    private bool WayRound(float x, float z, float toX, float toZ)
    {
        var left = Dist(x, z, toX, toZ); if (left < 1) return true; var yaw = MathF.Atan2(toX - x, toZ - z); var c = new CraftSlot { X = x, Z = z, Yaw = yaw }; if (!RingAhead(c, yaw, left, toX, toZ, out _, 1)) return true; float gx = toX, gz = toZ; Around(c, ref gx, ref gz); return gx != toX || gz != toZ;
    }
    /// <summary>The middle of its own strip, else its hangar, else the ship: from there medicLift.reach is measured, and back there it flies.</summary>
    private Vector2 HomeOf(in CraftSlot c)
    {
        if (StripAt(c.Strip) is var s and >= 0) return new((_strips[s].X + _strips[s].ToX) / 2, (_strips[s].Z + _strips[s].ToZ) / 2); if (HangarAt(c.Hangar) is var h and >= 0) return new(_hangars[h].X, _hangars[h].Z); return new(_w!.Ship.X, _w.Ship.Z);
    }

    /// <summary>It may look for wounded now: it stands in its bay, coaled, with nothing to do (a route that has no need of it lends it); or it is on its way home from a trip, unhurt and not called. The player's routes come first: one that has
    /// no lifter and would take this one gets it, and lends it when there is nothing to bring.</summary>
    private bool MayStart(int k, float now)
    {
        ref readonly var c = ref _craft[k]; if (!Aloft(c)) return Idle(k, out var route) && c.Coal && HangarAt(c.Hangar) is var h and >= 0 && InBay(c, _hangars[h]) && HangarOf(h) is { Alight: <= 0 } && (route >= 0 || !RouteIsNext(k));
        return c.Home && c.Breaks == 0 && c.Aim != CraftAim.Land && c.Why is not (CraftWhy.Told or CraftWhy.Hit or CraftWhy.RocketBug) && TripOfCraft(c.Number) < 0 && OthersAboard(c.Number) == 0 && !RouteWants(now);
    }
    /// <summary>A route without a lifter takes this one, in its bay, within the second (RouteStep).</summary>
    private bool RouteIsNext(int k) { for (var t = 0; t < _trips.Length; t++) if (_trips[t].Number != 0 && _trips[t].Kind == TripKind.Route && _trips[t].Craft == 0 && !_trips[t].Ends && FreeLifter(_trips[t].X, _trips[t].Z, true) == k) return true; return false; }
    /// <summary>A route has no lifter, and its place needs one now: ammunition is short there, or wounded lie there whom a medic there can bring (as AtHome asks). So one in the air goes home for it first, not on to the next wounded.</summary>
    private bool RouteWants(float now)
    {
        for (var t = 0; t < _trips.Length; t++)
        {
            ref readonly var p = ref _trips[t]; if (p.Number == 0 || p.Kind != TripKind.Route || p.Craft != 0 || p.Ends || now < p.NextAt || RingAt(p.X, p.Z) >= 0) continue; if (_d.Lifting.Crates > 0 && PlaceLacks(p.X, p.Z) || !p.Ropes && WoundedThere(p.X, p.Z) >= Math.Max(1, _d.Lifting.RouteWounded) && MedicThere(p.X, p.Z)) return true;
        }
        return false;
    }

    /// <summary>One of the team is on his way in: near its bay, and not told by hand to stand there.</summary>
    private bool OneComes(int team, in CraftSlot c) { var q = _squads[team]; for (var i = q.First; i < q.First + q.Count; i++) if (_b[i].Able && _b[i].Where != WhereIs.Aircraft && !IsAlone(i) && Dist(_b[i].X, _b[i].Z, c.X, c.Z) < _d.MedicLift.BayNear) return true; return false; }

    /// <summary>It looks for the nearest group that it can fetch, and goes. False: nobody, or it can't (_medSay tells the panel why).</summary>
    private bool SeeksWounded(int k, float now)
    {
        _medSay[k] = 0; ref var c = ref _craft[k]; var d = _d.MedicLift; var team = LinkedTo(c.Number); if (team < 0 || _team[team].Off || c.EnginesOut != 0 || c.Hp < CraftKindOf(c).Health * d.Health) return false; var aboard = TeamAboard(team, c.Number); var left = AnyOut(team);
        if (aboard == 0 && !left || !left && OneComes(team, c)) return false; /* nobody to carry them; or one of the team is just coming in */ var home = HomeOf(c); var flown = AtHomeBay(c) ? 0 : c.Flown; Span<Vector2> not = stackalloc Vector2[3]; for (var n = 0; n < not.Length; n++)
        {
            var v = NextLonely(c, team, aboard > 0, not[..n], out var own, out var why); if (v < 0) { if (_medSay[k] == 0) _medSay[k] = (byte)why; return false; } float x = _b[v].X, z = _b[v].Z; var there = Dist(c.X, c.Z, x, z); var back = Dist(x, z, home.X, home.Y);
            why = !own && back > d.Reach || flown + there + back > _d.Lifting.Range ? CraftWhy.TooFar : RingAt(x, z) >= 0 || !WayRound(c.X, c.Z, x, z) || !WayRound(x, z, home.X, home.Y) ? CraftWhy.RocketNearThem : SeenNear(x, z, d.Clear) ? CraftWhy.BugsNearThem : FireOver(x, z) ? CraftWhy.OurFireThere : CraftWhy.None;
            if (why == CraftWhy.None) { if (GoesFor(k, v, team, own, now)) return true; why = CraftWhy.NoRoom; } if (_medSay[k] == 0) _medSay[k] = (byte)why; not[n] = new(x, z);
        }
        return false;
    }

    /// <summary>The nearest man it may go for: one the player sent the team to, however near a bed and however light his wound (then he is bound where he lies); one nobody on foot will bring in; one of the team who was left behind (own). Not one near those places, which were looked at already.
    /// why: what keeps it from one that it leaves alone for now.</summary>
    private int NextLonely(in CraftSlot c, int team, bool carries, ReadOnlySpan<Vector2> not, out bool own, out CraftWhy why)
    {
        own = false; why = CraftWhy.None; var best = -1; var bd = float.MaxValue; var told = (uint)team < (uint)_tendTo.Length ? _tendTo[team] - 1 : -1; var q = _squads[team]; var group = _d.MedicLift.Group; for (var v = 0; v < _medMen.Length; v++)
        {
            ref readonly var b = ref _b[v]; var mine = _medMen[v].Out && v != _steerI && v >= q.First && v < q.First + q.Count && b.Able && b.Where != WhereIs.Aircraft; var sent = told >= 0 && b.Id == told && _medMen[v].Trip == 0 && (NeedsBed(v) ? !BearerOn(v) : BleedsOut(b) && !Spoken(v)); if (!mine && !(carries && (sent || Lonely(v)))) continue;
            var d = sent ? -1 : Dist(b.X, b.Z, c.X, c.Z); if (d >= bd) continue; var seen = false; foreach (var n in not) seen |= Dist(n.X, n.Y, b.X, b.Z) < group; if (seen) continue; if (BannedAt(b.X, b.Z) is { Until: > 0 } ban) { if (why == CraftWhy.None) why = ban.Why; continue; } bd = d; best = v; own = mine;
        }
        return best;
    }

    /// <summary>A landing place by those who lie round man v is found, they are its own from now on, and it sets out. False: no room there (and the place is left alone for a while), or it can't leave.</summary>
    private bool GoesFor(int k, int v, int team, bool own, float now)
    {
        ref var c = ref _craft[k]; var d = _d.MedicLift; float sx = _b[v].X, sz = _b[v].Z; var n = 1; for (var o = 0; o < _medMen.Length; o++) if (o != v && (_b[o].Down || _b[o].Asleep) && Dist(_b[o].X, _b[o].Z, _b[v].X, _b[v].Z) < d.Group && Lonely(o)) { sx += _b[o].X; sz += _b[o].Z; n++; }
        Idle(k, out var route); var t = NewTrip(TripKind.Medics, sx / n, sz / n, false); if (t < 0) return false; _trips[t].Craft = c.Number; /* it isn't in its own way */ var yaw = 0f; if (!TripPlace(sx / n, sz / n, false, t, MathF.Min(_d.Lifting.Reach, d.Group), out var px, out var pz, ref yaw, out _)) { _trips[t] = default; Bans(_b[v].X, _b[v].Z, CraftWhy.NoRoom); return false; }
        if (route >= 0) RouteLetsGo(route); if (AtHomeBay(c) ? !SendsOut(k, px, pz, true) : !Sets(k, px, pz)) { _trips[t] = default; return false; }
        ref var p = ref _trips[t]; p.Team1 = team + 1; p.FromX = p.ToX = px; p.FromZ = p.ToZ = pz; TripGoes(ref p, TripStage.Comes, now); if (!own) _medMen[v].Trip = p.Number; TakesOver(t, k); MedTask(ref c, p); return true;
    }
    /// <summary>Through the air to x, z, from where it flies or stands in the open.</summary>
    private bool Sets(int k, float x, float z) { ref var c = ref _craft[k]; c.Home = false; c.Why = c.Wait = CraftWhy.None; return SendCraft(k, x, z); }

    /// <summary>The wounded near its landing place whom nobody on foot will bring in are this trip's, the nearest first, while it has racks and seats for them. Gives how many of its own lie on the ground.</summary>
    private int TakesOver(int t, int k)
    {
        ref readonly var p = ref _trips[t]; var have = StillOut(p.Number); if (TeamHands(p, _craft[k]) == 0) return have; for (var room = WoundedRoom(k) - have; room > 0; room--)
        {
            var best = -1; var bd = _d.MedicLift.Group; for (var v = 0; v < _medMen.Length; v++) if ((_b[v].Down || _b[v].Asleep) && Dist(_b[v].X, _b[v].Z, p.FromX, p.FromZ) is var d && d < bd && Lonely(v)) { bd = d; best = v; } if (best < 0) break; _medMen[best].Trip = p.Number; have++;
        }
        return have;
    }
    /// <summary>How many of this trip's wounded aren't aboard.</summary>
    private int StillOut(int trip) { var n = 0; for (var v = 0; v < _medMen.Length; v++) if (_medMen[v].Trip == trip && _b[v].Where != WhereIs.Aircraft) n++; return n; }
    /// <summary>How many of its team are on their feet, aboard or round it.</summary>
    private int TeamHands(in TripSlot p, in CraftSlot c) => p.Team1 == 0 ? 0 : TeamAboard(p.Team1 - 1, c.Number) + TeamAshore(p.Team1 - 1, c.X, c.Z, _d.MedicLift.Group * 2);

    /// <summary>CraftOut, for our own side: why a medics' lifter stays at home, if nothing else is said; and, with Task Wounded, how many wounded are still to be brought in (TaskReach).</summary>
    private void MedicShown(int k, ref CraftView v)
    {
        if (_medSay[k] != 0 && (v.Why == CraftWhy.None || _craft[k].Wait == CraftWhy.None && AtHomeBay(_craft[k]) /* what keeps it in now, not why its last flight ended */)) v = v with { Why = (CraftWhy)_medSay[k] }; if (v.Task == CraftTask.Wounded && TripOfCraft(v.Number) is var t and >= 0 && _trips[t].Kind == TripKind.Medics && _trips[t].Stage < TripStage.Brings) v = v with { TaskReach = StillOut(_trips[t].Number) };
    }
}
