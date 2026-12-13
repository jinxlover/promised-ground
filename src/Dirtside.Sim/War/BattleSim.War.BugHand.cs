using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.2.1 (playable bugs; E:/Dirtside-data/v021-prep/00-design.md, track v021-bugsim): the bug player's hand. In a war played as the bugs every order the person gives comes here
// (BattleSim.Orders.cs Give): the Hive's choices are the person's, its work stays automatic. Orders land at once (no seat, no messenger, no Noticed wait).
// - A nest with a Psybug with it takes orders anywhere; one without refuses them out of range: its middle, or the order's point, outside every circle (InNestRange: the standing Hive's
//   link, any standing psy tower's reach). Psybug, Learn and Auto are never refused for range. A wild nest refuses everything.
// - Every order to a nest but Auto wakes it and holds it (HiveMind.Held: the swarm's own reflexes leave it be); Auto gives it back to the swarm and wakes nothing.
//   v0.3.9 (v039-hive, the owner's Q5): but one reflex it keeps: stung from near it answers, then goes back to its order (HeldStung, HeldBack). A charge never stops for that.
// - Refusals are keys (BugWhy), worded by the window through data/bug_names.json: reach, wild, room, pay, place, field, far, kind, flame, known, busy, full; v0.3.1 (v031-regroup): gone
//   (an order to a household whose bugs have just joined another).
// One thread (orders come between steps; StepJoins, RaiseQueued, OpeningPlayed run in the war's step). Joins: a body's own step, any thread, writes only itself.
// Nothing here allocates while the war runs.
public sealed partial class BattleSim
{
    private BattleData.BugPlayerData Bp => _d.BugPlayer;

    /// <summary>Why the last bug order was refused, as a key ("": it was taken). Cleared at the start of every bug order.</summary>
    [Save.Made("the answer to the last bug order, read by the window at once")] private string _bugWhy = "";

    /// <summary>By body: 1 + the way map a new Psybug walks to its nest by (0 none yet). Sized in SizeMind.</summary>
    private int[] _joinWay = [];

    /// <summary>The swarm's own reflexes (a sting answered, a watcher's run home, going home when its place is lost) leave this nest alone: in a war played as the bugs while the
    /// person's order stands, and every nest under the developer's "Command the bugs too".</summary>
    private bool SwarmLeaves(Household h) => PersonBugs ? HeldByPlayer(h.I) : On(CheatKind.CommandBugs); // v0.3: a person here or far away
    private bool HeldByPlayer(int nest) => (uint)nest < (uint)_hive.Held.Length && _hive.Held[nest];

    /// <summary>The Psybugs with a nest (able, not running, not still walking to join it): what links it anywhere and lets it take orders anywhere.</summary>
    private int PsybugsWith(Household h) => HomeBeadles(h);
    /// <summary>Its new Psybugs (role Beadle) or Medbugs (role Chrism) still walking to join it. v0.3.1 (v031-medbug, plan 06 A.9): by role, so Medbugs walking in never block "Add a Beadle".</summary>
    private int ComingTo(Household h, Role role) { var n = 0; for (var i = h.First; i < h.First + h.Used; i++) if (_b[i].Able && _b[i].Role == role && Errand(i) == ErrandJoin) n++; return n; }

    // ---- The door.

    /// <summary>An order from the person in a war played as the bugs.</summary>
    private void BugGive(in Told order)
    {
        var o = order; if (!float.IsFinite(o.X + o.Z + o.ToX + o.ToZ) || o.Group < -1 || Door is { } door && !door.Pass(_tick, o)) return; _bugWhy = "";
        _told = Dice.Mix(_told ^ (ulong)_tick << 32 ^ (ulong)o.Kind << 24 ^ (ulong)(o.What & 255) << 16 ^ (ulong)(o.Group + 1)); _told = Dice.Mix(_told ^ BitConverter.SingleToUInt32Bits(o.X) ^ (ulong)BitConverter.SingleToUInt32Bits(o.Z) << 32); _told = Dice.Mix(_told ^ BitConverter.SingleToUInt32Bits(o.ToX) ^ (ulong)BitConverter.SingleToUInt32Bits(o.ToZ) << 32);
        if (o.Shape != Formation.Line || o.Then) _told = Dice.Mix(_told ^ (ulong)o.Shape << 8 ^ (o.Then ? 1UL : 0));
        if (_hive.PlaceOf.Length == 0) return; if (o.Kind == OrderKind.Attack && o.What >= FirstCraft) { SnufferAsked(o); return; } // v0.3.10 (v0310-rocket-bug): that aircraft first; nobody walks
        if (o.Group >= 0 && o.Kind is OrderKind.Move or OrderKind.Attack or OrderKind.Hold or OrderKind.Stop or OrderKind.Back or OrderKind.Auto or OrderKind.Psybug or OrderKind.Chrism or OrderKind.Summon or OrderKind.Found or OrderKind.Dig or OrderKind.Patrol or OrderKind.Lych or OrderKind.Pit
            && NestOf(o.Group) is { } fl && FlightHouse(fl)) { var refused = false; FlightOrder(fl, o, ref refused); if (refused) { if (_bugWhy.Length == 0) _bugWhy = "kind"; return; } } // v0.3.3 (contract; v033-bomber): a flight takes only what it can do
        switch (o.Kind)
        {
            case OrderKind.Move or OrderKind.Attack: { if (NestOrder(o, true) is { } h) { if (o.Kind == OrderKind.Attack) { SetDoing(h.I, HiveMind.Attacking); h.Because = Why.Ordered; /* v0.3.10 (issue 66): the person sent it, not the Hive */ } GiveNest(h, new Told(o.Kind, 0, o.X, o.Z, Force: o.Force)); KeepOrder(h, o.Kind, o.X, o.Z); /* v0.3.9 (v039-hive) */ } break; } // v0.3.1 (v031-medbug, plan 06 B.2): a double right-click carries its Force: a charge
            case OrderKind.Hold or OrderKind.Stop: { if (NestOrder(o, false) is { } h) { KeepOrder(h, OrderKind.Move, h.X, h.Z); /* v0.3.9 (v039-hive): back to this spot */ GiveNest(h, new Told(OrderKind.Hold, 0, h.X, h.Z)); } break; }
            case OrderKind.Back: { if (NestOrder(o, false) is { } h) { var (x, z) = HomeSpot(h); SetDoing(h.I, HiveMind.Home); GiveNest(h, new Told(OrderKind.Move, 0, x, z)); KeepOrder(h, OrderKind.Move, x, z); /* v0.3.9 (v039-hive) */ } break; }
            case OrderKind.Auto: { if (NestOf(o.Group) is not { } h) { _bugWhy = GoneWhy(o.Group); break; } if (h.Able == 0 && !Hides(h.I) || SummonOf(h.I) >= 0) { _bugWhy = "busy"; break; } /* v0.3.2: answering a summons */ if (Wild(h)) { _bugWhy = "wild"; break; } EndPatrol(h); BackToSwarm(h); break; } // never refused for range and wakes nothing: the swarm takes it back
            case OrderKind.Psybug: { if (NestOf(o.Group) is not { } h) { _bugWhy = GoneWhy(o.Group); break; } if (Wild(h)) { _bugWhy = "wild"; break; } var many = Math.Clamp(o.What <= 0 ? 1 : o.What, 1, Math.Max(1, Bp.PsybugsAtOnce)); for (var n = 0; n < many; n++) if (!GrowOne(h, Role.Beadle, Bp.Psybug.Cost, Math.Max(0, Bp.PsybugsMost))) break; break; }
            case OrderKind.Chrism: { if (NestOf(o.Group) is not { } h) { _bugWhy = GoneWhy(o.Group); break; } if (ChrismKind < 0) { _bugWhy = "kind"; break; } if (Wild(h)) { _bugWhy = "wild"; break; } var many = Math.Clamp(o.What <= 0 ? 1 : o.What, 1, Math.Max(1, Bp.ChrismsAtOnce)); for (var n = 0; n < many; n++) if (!GrowOne(h, Role.Chrism, Bp.Chrism?.Cost ?? default, Math.Max(0, Bp.ChrismsMost))) break; break; } // v0.3.1 (v031-medbug, plan 06 A.9): Add a Medbug
            case OrderKind.Found: BugFound(o); break;
            case OrderKind.Dig: BugDig(o); break;
            case OrderKind.Build: if (!RidgeBuild(o)) BugBuild(o); break; // v0.3.4 (v034-walls): a Ridge drawn by the person (BattleSim.War.Walls.cs)
            case OrderKind.Remove: BugRemove(o); break;
            case OrderKind.Make: BugMake(o); break;
            case OrderKind.Unmake: BugUnmake(o); break;
            case OrderKind.Learn: BugLearn(o.What); break;
            case OrderKind.Summon: BugSummon(o); break; // v0.3.2 (v032-bugs, G05): a Psybug of the nest summons (BattleSim.War.Patrol.cs)
            case OrderKind.Patrol: { if (NestOrder(o, true) is { } h) BugPatrol(h, o); break; } // v0.3.2 (v032-bugs, G08): to and fro, fighting what it meets
            case OrderKind.Lych or OrderKind.Pit: LychOrder(o); break; // v0.3.3 (contract; v033-pit, H06): grow a Lych; send one to lie in wait (BattleSim.V033.cs)
            case OrderKind.Grow: GrowOrder(o); break; // v0.3.3 (contract; v033-ages, H02): the Hive's next work (BattleSim.V033.cs)
            case OrderKind.Rally: BugRally(o); break; // v0.3.4 (contract; v034-hand, B22): the Great Comb's or a Burrow's meeting point
            default: break; // anything else (our squads, buildings, crates, vehicles, Fire, Steer...) is not the bugs' to give
        }
    }

    /// <summary>A nest of the Hive by its group number (GroupInfo.Number), or null.</summary>
    private Household? NestOf(int group)
    {
        var k = group - (Infantry + _batteries.Length); if ((uint)k >= (uint)_houses.Length) return null; var h = _houses[k];
        return h.Used > 0 && (h.Able > 0 || InTunnel(h.I) > 0) && (uint)h.I < (uint)_hive.PlaceOf.Length && _hive.PlaceOf[h.I] >= 0 ? h : null;
    }

    /// <summary>The nest an order is for, if it takes it: not wild, and with a Psybug or inside range (its middle, and with a point, the point). Taken: it wakes and is held. Null: refused.</summary>
    private Household? NestOrder(in Told o, bool point)
    {
        if (NestOf(o.Group) is not { } h) { _bugWhy = GoneWhy(o.Group); return null; } /* v0.3.1 (v031-regroup): its bugs joined another household */ if (h.Able == 0 && !Hides(h.I)) { _bugWhy = "busy"; return null; } /* all of it underground; v0.3.10 (v0310-minds): one that only hides comes up for an order (HideEnds) */ if (Wild(h)) { _bugWhy = "wild"; return null; }
        if (!Reaches(h, o.X, o.Z, point)) { _bugWhy = "reach"; return null; } if (SummonOf(h.I) >= 0) { _bugWhy = "busy"; return null; } /* v0.3.2 (v032-bugs): still answering a summons, some of it underground */
        Take(h); if (_hive.Doing[h.I] == HiveMind.Founding) CallOffFounding(h); if (o.Kind != OrderKind.Patrol) EndPatrol(h); if (_hive.Doing[h.I] == HiveMind.Answering) SetDoing(h.I, HiveMind.Home); return h; // v0.3.2: any other order ends its patrol round
    }

    /// <summary>v0.3.2 (v032-bugs, G08): the person's nest is given another order: it is no patrol any more (its round would override the order).</summary>
    private void EndPatrol(Household h) { var m = _hive; if ((uint)h.I < (uint)m.PatrolN.Length) m.PatrolN[h.I] = 0; if ((uint)h.I < (uint)m.Doing.Length && m.Doing[h.I] == HiveMind.Patrolling) SetDoing(h.I, HiveMind.Home); }

    /// <summary>A nest sent to found a colony is given another order: the colony is not founded (its place is given up, as one that could not be reached).</summary>
    private void CallOffFounding(Household h)
    {
        foreach (var p in _hive.Places) if (p.State == HivePlace.Going && p.Party == h.I) { p.State = HivePlace.Lost; Think("The nest sent to found a colony was called off", p.X, p.Z); }
        SetDoing(h.I, HiveMind.Home);
    }

    /// <summary>The Psybug rule: a nest with one takes orders anywhere; one without only inside range (its middle, and the order's point when it has one).</summary>
    private bool Reaches(Household h, float x, float z, bool point) => PsybugsWith(h) > 0 || InNestRange(h.X, h.Z) && (!point || InNestRange(x, z)) || HillLinks(h) || point && FlightReaches(h, x, z); /* v0.3.3 (v033-bomber): a flight in range flies to a point within mourner.raidReach */ // v0.3.3 (contract; v033-hill): a Verger carries its own circle
    private bool HillLinks(Household h) { var linked = false; HillLinked(h, ref linked); return linked; }

    /// <summary>The person's order lands on a nest: it wakes, its order stands, and nothing the swarm decided for it before still waits in the seat.</summary>
    private void Take(Household h)
    {
        if (!h.Awake) { h.Awake = true; h.AbleThen = h.Fighters; } if (h.I < _hive.Deep.Length) _hive.Deep[h.I] = false; if (h.I < _hive.Held.Length) _hive.Held[h.I] = true; _hive.Seat.Forget(h.I);
        ForgetOrder(h.I); if (_hive.Doing[h.I] == HiveMind.Defending) SetDoing(h.I, HiveMind.Home); /* v039-think */ h.Because = Why.Ordered; // v0.3.9 (v039-hive): the last order is over, and so is its part in its place's defence (Defend would send it there again)
    }

    // ---- v0.3.9 (v039-hive, T17; the owner's Q5, Q12, Q11): a nest under the person's order answers a sting from near, then carries on with the order.

    /// <summary>The person's order, kept to go back to. Group 1 marks a kept one (an empty place in the list has 0). An attack that was a charge is kept as a plain one: it is gone back to only once the charge is over.</summary>
    private void KeepOrder(Household h, OrderKind kind, float x, float z)
    {
        var m = _hive; if (m.HeldOrder.Length != m.Held.Length || m.AnsweredAt.Length != m.Held.Length) { m.HeldOrder = new Told[m.Held.Length]; m.AnsweredAt = new int[m.Held.Length]; Array.Fill(m.AnsweredAt, -100000); } // a war saved before v0.3.9
        if ((uint)h.I < (uint)m.HeldOrder.Length) { m.HeldOrder[h.I] = new Told(kind, 1, x, z); m.AnsweredAt[h.I] = -100000; }
    }
    private void ForgetOrder(int nest) { var m = _hive; if ((uint)nest < (uint)m.HeldOrder.Length) m.HeldOrder[nest] = default; if ((uint)nest < (uint)m.AnsweredAt.Length) m.AnsweredAt[nest] = -100000; }

    /// <summary>A held nest was stung from near, from X, Z: it turns on who did it, unless it charges, attacks already, or is on an errand (a patrol fights what it meets; founding, a summons). One thread.</summary>
    private void HeldStung(Household h, float x, float z)
    {
        var m = _hive; if ((uint)h.I >= (uint)m.AnsweredAt.Length || m.Wild[h.I]) return; if (m.AnsweredAt[h.I] >= 0) m.AnsweredAt[h.I] = _tick; // still being stung: it stays on them
        var doing = m.Doing[h.I]; var kept = m.HeldOrder[h.I]; var past = doing == HiveMind.Attacking && kept is { Group: 1, Kind: OrderKind.Move }; // an attack of before: the order since is a move or a hold
        if (h.Forced || h.Plan == Plan.Attack || !(doing is HiveMind.Home or HiveMind.Scouting || past) || SummonOf(h.I) >= 0) return;
        m.AnsweredAt[h.I] = _tick; DecideHere(h, new Told(OrderKind.Attack, 0, x, z)); h.Because = Why.Stung;
    }

    /// <summary>Once a second, one thread: held nests that answered go back to their order after bugPlayer.answerCalm seconds without a sting. One with no kept order (a meeting point's) stays where the fight left it.</summary>
    private void HeldBack()
    {
        var m = _hive; if (!PersonBugs) return; var calm = MathF.Max(0, Bp.AnswerCalm) * ISimView.TicksPerSecond;
        for (var i = 0; i < m.AnsweredAt.Length && i < _houses.Length; i++)
        {
            if (m.AnsweredAt[i] < 0) continue; if (!HeldByPlayer(i)) { ForgetOrder(i); continue; } var h = _houses[i]; if (_tick - m.AnsweredAt[i] <= calm || h.Able == 0 || SummonOf(i) >= 0) continue; // all of it underground: once it is up
            m.AnsweredAt[i] = -100000; if (m.HeldOrder[i] is { Group: 1 } o) { m.Seat.Forget(i); GiveNest(h, o with { Group = 0 }); }
        }
    }

    /// <summary>Back to the swarm: it goes home and answers stings by itself again.</summary>
    private void BackToSwarm(Household h)
    {
        if (h.I < _hive.Held.Length) _hive.Held[h.I] = false; ForgetOrder(h.I); /* v0.3.9 (v039-hive) */ if ((uint)h.I >= (uint)_hive.Doing.Length) return; var (x, z) = HomeSpot(h); SetDoing(h.I, HiveMind.Home); _hive.Seat.Forget(h.I);
        EndRoute(h.I, false); GiveHouse(h, new Told(OrderKind.Move, 0, x, z));
    }

    // ---- Psybugs and Medbugs: grown at the nearest place and walking to their nest.

    /// <summary>Places of a nest nobody holds: never used, or dead and gone.</summary>
    private int FreePlaces(Household h) { var n = h.Count - h.Used; for (var s = 0; s < h.Used; s++) { ref readonly var d = ref _b[h.First + s]; if (d.Act == Act.Dead && d.Gone) n++; } return n; }

    /// <summary>One new Psybug (role Beadle) or Medbug (role Chrism) for this nest: paid, put at the nearest standing place of the Hive, and on its way. False (BugWhy says why): room, pay,
    /// place. v0.3.1 (v031-medbug, plan 06 A.9): each role's room is counted against its own most, and the places the other role may still fill are kept for it.
    /// v0.3.3 (contract; v033-pit): a third role, the Lych (role Lych): the same rules; the places of the other two roles are kept; a Lych is no fighter.</summary>
    private bool GrowOne(Household h, Role role, Cost cost, int most)
    {
        var w = _w!; var medbug = role == Role.Chrism; var lych = role == Role.Lych; var with = medbug ? ChrismsWith(h) : lych ? LychsWith(h) : PsybugsWith(h); if (with + ComingTo(h, role) >= most) { _bugWhy = "room"; return false; }
        var other = (role != Role.Beadle ? Math.Max(0, Bp.PsybugsMost - PsybugsWith(h) - ComingTo(h, Role.Beadle)) : 0) + (role != Role.Chrism && ChrismKind >= 0 ? Math.Max(0, Bp.ChrismsMost - ChrismsWith(h) - ComingTo(h, Role.Chrism)) : 0)
            + (role != Role.Lych && LychPlaces(true) > 0 ? Math.Max(0, Bp.LychsMost - LychsWith(h) - ComingTo(h, Role.Lych)) : 0); if (FreePlaces(h) - other <= 0) { _bugWhy = "room"; return false; }
        var slot = h.Used < h.Count ? h.Used : -1; if (slot < 0) for (var s = 0; s < h.Used; s++) { ref readonly var d = ref _b[h.First + s]; if (d.Act == Act.Dead && d.Gone) { slot = s; break; } } if (slot < 0) { _bugWhy = "room"; return false; }
        var k = NearestPlace(h.X, h.Z); if (k < 0 || k == 0 && w.Hive.Ruin) { _bugWhy = "place"; return false; } if (!CanPay(Side.Bugs, cost)) { _bugWhy = "pay"; return false; }
        var (px, pz) = PsybugBirth(k, h.X, h.Z); Pay(Side.Bugs, cost); var i = h.First + slot; if (slot >= h.Used) h.Used = slot + 1; h.Start++;
        _b[i] = Insect(NewId(i), h, slot, role, role == Role.Beadle ? 2 : 0, 0, 0); (px, pz) = FreeSpot(px, pz); Stand(ref _b[i], px, pz, -1); _task[i] = new Task { Duty = Duty.Rest, X = px, Z = pz, Node = -1, Other = -1 }; if ((uint)i < (uint)_tends.Length) _tends[i] = -1; if ((uint)i < (uint)_fill.Length) _fill[i] = -1;
        h.Able++; BugsRaised(1); /* v0.3.6 (v036-bughand, D24) */ if (!medbug && !lych) { h.Fighters++; _hive.Grown[2]++; } if ((uint)i < (uint)_errand.Length) _errand[i] = ErrandJoin; Stir(i); /* v0.3.7 (pace, S1) */ if ((uint)i < (uint)_joinWay.Length) _joinWay[i] = 1 + w.Ways.Ask(h.X, h.Z, _tick, px, pz); // Medbugs aren't fighters (plan 06 A.2)
        Think(medbug ? "A Medbug is grown and walks to its nest" : lych ? "A Lych is grown and walks to its nest" : "A Psybug is grown and walks to its nest", px, pz); return true;
    }

    /// <summary>Where a new Psybug stands at first: at a colony, its burrow's mouth; at the Hive, the mouth of the Hive's burrow nearest the nest.</summary>
    private (float, float) PsybugBirth(int place, float tx, float tz)
    {
        var w = _w!; var p = _hive.Places[place]; if (place > 0 && (uint)p.Burrow < (uint)_burrows.Length) return (_burrows[p.Burrow].MouthX, _burrows[p.Burrow].MouthZ);
        float bx = w.Hive.X, bz = w.Hive.Z; var bd = float.MaxValue; var mouths = MathF.Max(0, Bp.HiveMouths); foreach (var b in _burrows) { float hx = b.MouthX - w.Hive.X, hz = b.MouthZ - w.Hive.Z; if (hx * hx + hz * hz > mouths * mouths) continue; var d = (b.MouthX - tx) * (b.MouthX - tx) + (b.MouthZ - tz) * (b.MouthZ - tz); if (d < bd) { bd = d; bx = b.MouthX; bz = b.MouthZ; } }
        return (bx, bz);
    }

    /// <summary>Once a second: each new Psybug walks on by the way map; within bugPlayer.joinReach of its nest's middle it is with the nest. v0.3.1 (v031-regroup): the bugs of a weak
    /// household running to the one they joined (ErrandRegroup) the same way; and when the household they walk to has none of its own left, the walkers are it, there and then
    /// (they don't run on into the fight that killed it; if they are weak, they regroup again).</summary>
    private void StepJoins()
    {
        var w = _w!; if (_joinWay.Length == 0) return; var reach = MathF.Max(1, Bp.JoinReach);
        for (var i = FirstBug; i < _b.Length && i < _errand.Length; i++)
        {
            var e = _errand[i]; if (e is not (ErrandJoin or ErrandRegroup)) continue; ref var b = ref _b[i]; if (!b.Able || (uint)b.Group >= (uint)_houses.Length) { _errand[i] = ErrandNone; continue; }
            var h = _houses[b.Group]; float dx = h.X - b.X, dz = h.Z - b.Z;
            if (dx * dx + dz * dz < reach * reach || OwnNow(h) == 0) { _errand[i] = ErrandNone; ref var t = ref _task[i]; t.Duty = Duty.Rest; t.Other = -1; if (e == ErrandJoin) Think(b.Role == Role.Chrism ? "A Medbug has joined its nest" : "A Psybug has joined its nest", b.X, b.Z); /* v0.3.1 (v031-medbug): GrowOne sends Medbugs on the same walk */ continue; }
            _joinWay[i] = 1 + w.Ways.Ask(h.X, h.Z, _tick, b.X, b.Z);
        }
    }

    /// <summary>A new Psybug's own step: to its nest's middle. Any thread: writes only itself. True: that was its tick.</summary>
    private bool Joins(int i, ref Body b, BattleData.KindData k, float pace)
    {
        if ((uint)b.Group >= (uint)_houses.Length || b.Climb > 0) return false; var h = _houses[b.Group]; RunTo(i, ref b, h.X, h.Z, (uint)i < (uint)_joinWay.Length ? _joinWay[i] : 0, k.Run * pace, Act.Run); return true;
    }

    // ---- Founding.

    /// <summary>A nest walks to a field the bugs have found and founds a colony there (its burrow and psy tower rise when it arrives: BattleSim.War.HiveGrow.cs Found).</summary>
    private void BugFound(in Told o)
    {
        var w = _w!; var m = _hive; if (NestOf(o.Group) is not { } h) { _bugWhy = GoneWhy(o.Group); return; } if (h.Able == 0 && !Hides(h.I)) { _bugWhy = "busy"; return; } if (Wild(h)) { _bugWhy = "wild"; return; } if (!Reaches(h, o.X, o.Z, true)) { _bugWhy = "reach"; return; }
        if (m.Doing[h.I] == HiveMind.Founding) { _bugWhy = "busy"; return; }
        var f = -1; var fd = MathF.Max(0, Bp.FieldPick); var ps = w.Planet.Patches; for (var k = 0; k < ps.Length; k++) { var d = MathF.Sqrt((ps[k].X - o.X) * (ps[k].X - o.X) + (ps[k].Z - o.Z) * (ps[k].Z - o.Z)) - ps[k].Radius; if (d < fd) { fd = d; f = k; } }
        if (f < 0 || !ps[f].FoundBugs || ps[f].Left <= 0 || !ps[f].Eaten /* v0.3.4 (contract; v034-stores): never stone */) { _bugWhy = "field"; return; } var field = ps[f];
        foreach (var p in m.Places) if (p.State != HivePlace.Lost && (p.Field == f || (p.X - field.X) * (p.X - field.X) + (p.Z - field.Z) * (p.Z - field.Z) < 600 * 600)) { _bugWhy = "far"; return; }
        if (m.Places.Count >= PlacesOpen) { _bugWhy = "room"; return; }
        Take(h); var size = _d.Household.Size; var place = new HivePlace { Field = f, X = field.X, Z = field.Z, Room = NestsFor(field.Full) * size, State = HivePlace.Going, Party = h.I, Founded = _tick }; m.Places.Add(place);
        SetDoing(h.I, HiveMind.Founding); GiveNest(h, new Told(OrderKind.Move, 0, field.X, field.Z)); Think($"A nest is sent to found a colony on the {NameOf(field.Good).ToLowerInvariant()} field", field.X, field.Z);
    }

    // ---- Tunnels.

    /// <summary>A Tunnel bug (the nest's free one, or the free one nearest the start) goes under at X, Z (or at the lone hole What) and comes up towards ToX, ToZ, at once.</summary>
    private void BugDig(in Told o)
    {
        var m = _hive; float sx = o.X, sz = o.Z; var from = -1; if (o.What >= 0) foreach (var s in _w!.Buildings) if (s.Number == o.What && LoneHole(s)) { from = s.Number; sx = s.X; sz = s.Z; break; }
        int bier; Household h;
        if (o.Group >= 0)
        {
            if (NestOf(o.Group) is not { } n) { _bugWhy = GoneWhy(o.Group); return; } if (n.Able == 0) { _bugWhy = "busy"; return; } h = n; if (Wild(h)) { _bugWhy = "wild"; return; } if (!Reaches(h, sx, sz, true)) { _bugWhy = "reach"; return; }
            bier = -1; for (var i = h.First; i < h.First + h.Used; i++) { ref var b = ref _b[i]; if (b.Role == Role.Bier && b.Able && !b.Riding && Errand(i) == ErrandNone && !BierBusy(i)) { bier = i; break; } } if (bier < 0) { _bugWhy = "busy"; return; }
        }
        else
        {
            bier = FreeBier(sx, sz); if (bier < 0) { _bugWhy = "busy"; return; } h = _houses[_b[bier].Group]; if (!Reaches(h, sx, sz, true)) { _bugWhy = "reach"; return; }
        }
        var td = Td; var len = MathF.Min(MathF.Max(50, td.Reach), MathF.Sqrt((sx - o.ToX) * (sx - o.ToX) + (sz - o.ToZ) * (sz - o.ToZ))); var food = (int)MathF.Ceiling(len / 100 * MathF.Max(0, td.DigFood));
        if (food > 0 && !CanPay(Side.Bugs, new Cost(0, 0, 0, food))) { _bugWhy = "pay"; return; }
        if (!DigTunnel(bier, sx, sz, o.ToX, o.ToZ, from)) { _bugWhy = "full"; return; }
        for (var k = 0; k < m.Tunnels.Length; k++) if (m.Tunnels[k].State == TunnelGoing && m.Tunnels[k].Bier == bier) { m.Tunnels[k].Ordered = true; m.Tunnels[k].Player = true; break; }
        Take(h);
    }

    // ---- Growing bug buildings.

    /// <summary>The bug kinds the person may grow: digs, sap gardens, burrows, psy towers; v0.3.4 (v034-hive): housing warrens (B06), the Cistern (B16), the Listening floor (B26).</summary>
    private bool GrowKind(int kind) => (uint)kind < (uint)_d.Buildings.Length && _d.Buildings[kind].Whose == Side.Bugs && _d.Buildings[kind].Name is "hive_pit" or "hive_garden" or "bug_burrow" or "psy_tower" or "warren_low" or "warren_tall" or "cistern" or "listening_floor";

    /// <summary>IWar.CanBuild for a bug kind in a war played as the bugs: the ordinary checks, then the bug player's own (the words are section 1.5's fallbacks; BugGive gives the keys).</summary>
    private BuildGuess CanGrow(in Told o)
    {
        // v0.3.4 (v034-hive, B15): within husk.snap of an unburnt husk of its kind the growing jumps onto it (its spot and facing, husk.share of the price); B22: the place it joins and the refusal's key
        var h = HuskFor(o); var at = h is null ? o : o with { X = h.X, Z = h.Z, ToX = h.X + MathF.Sin(h.Yaw), ToZ = h.Z + MathF.Cos(h.Yaw) };
        var g = h is null ? CanBuild(at, -1) : CanBuild(at, h.Number, over: true); if (!g.Can) return HuskInWay(g);
        var why = GrowWhy(at, g.Patch, out var k, out _); var place = (uint)k < (uint)_hive.Places.Count ? PlaceBuilding(k) : -1;
        if (h is not null) { var share = Math.Clamp(_d.Husk.Share, 0, 1); g = g with { Share = share, Snapped = true, SnapX = h.X, SnapZ = h.Z, SnapYaw = h.Yaw, CanPay = CanPay(Side.Bugs, Part(_d.Buildings[o.What].Cost, share)) }; }
        return why.Length == 0 ? g with { Place = place } : g with { Can = false, Why = WhyWords(why), Place = place, Key = why };
    }

    /// <summary>Section 1.5's words for a refusal key (the window words them from data/bug_names.json; these are what it falls back to).</summary>
    private static string WhyWords(string key) => key switch
    {
        "reach" => "Out of reach", "wild" => "Gone wild", "room" => "No room", "pay" => "Not enough", "place" => "No place to grow it", "field" => "Not a found field", "far" => "Too near another place",
        "kind" => "Can't be grown", "flame" => "Needs flame first", "known" => "Known already", "busy" => "Busy", "full" => "Queue full", "gone" => "Joined another",
        /* v0.3.3 (contract): v033-pit, v033-hill, v033-bomber, v033-ages */ "pits" => "Not learnt yet", "nolych" => "No Lych free", "ground" => "Not there", "hill" => "Needs Vergers first", "sky" => "Needs Mourners first",
        "growth" => "Grow the one before first", "dead" => "Not enough dead home", "growing" => "Growing already", "ring" => "Too far from the Great Comb",
        /* v0.3.4 (v034-hive, B06, B16, B22) */ "noplace" => "Too far from a place", "taken" => "This place has one", "tall" => "Needs more growth first", "circle" => "Outside a link circle", "husk" => "A husk lies there", _ => "",
    };

    /// <summary>The bug player's rules for growing this kind here ("" it may be grown): inside range or near a nest carrying a Psybug, and a free slot of the nearest standing place within
    /// bugPlayer.placeReach: a dig on that place's field, a garden, a colony's lost burrow, a colony's psy tower; a psy tower with no slot free stands alone (it still links).
    /// Place: the place (-1 none); Slot: 1 dig, 2 garden, 3 second garden, 4 burrow, 5 tower, 0 a tower standing alone. v0.3.4 (v034-hive): 6 Listening floor, 7 Cistern (inside a link
    /// circle), 8 housing warren (warrens.most a place; a tall one after growth warrens.tallGrowth), 9 and 10 the third and fourth gardens (bugPlayer.gardensMost). B22: "noplace" when no
    /// standing place is within reach, "taken" when one is but its slot is full.</summary>
    private string GrowWhy(in Told o, int patch, out int place, out int slot)
    {
        place = -1; slot = 0; if (_w is null || !GrowKind(o.What)) return "kind"; var d = _d.Buildings[o.What]; var m = _hive;
        if (!InNestRange(o.X, o.Z) && !PsybugNear(o.X, o.Z, MathF.Max(0, Bp.GrowReach))) return "reach";
        if (d.Name == "warren_tall" && GrowthNow < _d.Warrens.TallGrowth) return "tall"; // v0.3.4 (v034-hive, B06): a tall warren after the Hive's growth warrens.tallGrowth
        if (d.Name == "cistern" && CircleAt(o.X, o.Z) < 0) return "circle"; // v0.3.4 (v034-hive, B16): a store inside a link circle
        var reach = MathF.Max(0, Bp.PlaceReach); var bd = reach * reach; var near = false; var gardens = Math.Clamp(Bp.GardensMost, 0, 4);
        for (var k = 0; k < m.Places.Count; k++)
        {
            var p = m.Places[k]; if (p.State != HivePlace.Standing) continue; var dd = (p.X - o.X) * (p.X - o.X) + (p.Z - o.Z) * (p.Z - o.Z); if (dd > reach * reach) continue; near = true; if (dd > bd) continue; var s = 0;
            switch (d.Name)
            {
                case "hive_pit": if (Gone(p.Pit) && (p.Field < 0 || p.Field == patch) && patch >= 0) s = 1; break;
                case "hive_garden": s = gardens > 0 && Gone(p.Garden) ? 2 : gardens > 1 && Gone(p.Garden2) ? 3 : gardens > 2 && Gone(p.Garden3) ? 9 : gardens > 3 && Gone(p.Garden4) ? 10 : 0; break;
                case "bug_burrow": if (k > 0 && Gone(p.Den)) s = 4; break;
                case "psy_tower": if (k > 0 && Gone(p.Tower)) s = 5; break;
                case "listening_floor": if (Gone(p.Feeler)) s = 6; break;
                case "cistern": if (Gone(p.Cistern)) s = 7; break;
                case "warren_low" or "warren_tall": if (HousingAt(k) < Math.Max(0, _d.Warrens.Most)) s = 8; break;
            }
            if (s == 0) continue; bd = dd; place = k; slot = s;
        }
        if (place < 0 && d.Name != "psy_tower") return near ? "taken" : "noplace"; return "";
        static bool Gone(Structure? s) => s is null || s.Ruin;
    }

    /// <summary>A nest of the Hive carrying a Psybug within so far.</summary>
    private bool PsybugNear(float x, float z, float far)
    {
        foreach (var h in _houses) { if (h.Used == 0 || h.Able == 0 || Wild(h) || (uint)h.I >= (uint)_hive.PlaceOf.Length || _hive.PlaceOf[h.I] < 0) continue; float dx = h.X - x, dz = h.Z - z; if (dx * dx + dz * dz > far * far) continue; if (PsybugsWith(h) > 0) return true; }
        return false;
    }

    /// <summary>The person grows a bug building: paid now, an outline its Builder bugs grow, set into its place's slot.</summary>
    private void BugBuild(in Told o)
    {
        if (!GrowKind(o.What)) { _bugWhy = "kind"; return; }
        var husk = HuskFor(o); var at = husk is null ? o : o with { X = husk.X, Z = husk.Z, ToX = husk.X + MathF.Sin(husk.Yaw), ToZ = husk.Z + MathF.Cos(husk.Yaw) }; // v0.3.4 (v034-hive, B15): onto an unburnt husk of its kind
        var g = husk is null ? CanBuild(at, -1) : CanBuild(at, husk.Number, over: true); if (!g.Can) { _bugWhy = "place"; return; } var why = GrowWhy(at, g.Patch, out var k, out var slot); if (why.Length > 0) { _bugWhy = why; return; }
        var d = _d.Buildings[o.What]; var share = husk is null ? 1f : Math.Clamp(_d.Husk.Share, 0, 1); var cost = Part(d.Cost, share); if (!CanPay(Side.Bugs, cost)) { _bugWhy = "pay"; return; } Pay(Side.Bugs, cost); var yaw = Faces(at); Structure? s; var m = _hive;
        if (slot == 4) { var burrow = DigDen(at.X, at.Z, yaw, out s); if (burrow < 0 || s is null) { PayBack(Side.Bugs, cost); _bugWhy = "place"; return; } var p = m.Places[k]; p.Burrow = burrow; p.Den = s; }
        else
        {
            if (husk is not null) RuinGoes034(husk); // the husk is grown over: it goes first (its block down, its slot free)
            s = Place(o.What, at.X, at.Z, yaw, husk is null ? 0 : Math.Clamp(_d.Husk.Start, 0, 0.99f)); if (s is null) { PayBack(Side.Bugs, cost); _bugWhy = "place"; return; }
            if (k >= 0) { var p = m.Places[k]; switch (slot) { case 1: p.Pit = s; if (p.Field < 0) p.Field = s.Patch; break; case 2: p.Garden = s; break; case 3: p.Garden2 = s; break; case 5: p.Tower = s; break; case 6: p.Feeler = s; break; case 7: p.Cistern = s; break; case 8: s.Housing = true; break; case 9: p.Garden3 = s; break; case 10: p.Garden4 = s; break; } }
        }
        s.Price = share; m.PaidPlaces++; Think($"The person grows a {d.Shown.ToLowerInvariant()}{(husk is null ? "" : " on its husk")}", at.X, at.Z);
    }

    /// <summary>A bug building taken back: unfinished, its price comes back; finished, bugPlayer.takeBack of it (v0.3.4; was half). Never the Hive or a bug hole.</summary>
    private void BugRemove(in Told o)
    {
        var w = _w!; if (Find(o.Group) is not { } s || s.Side != Side.Bugs || s.Ruin) { _bugWhy = "kind"; return; } if (s == w.Hive || KindOf(s).Does is Purpose.BugHole or Purpose.Headquarters or Purpose.Growth /* v0.3.3 (contract; v033-ages): a grown work is never taken back */) { _bugWhy = "kind"; return; }
        if (KindOf(s).Does == Purpose.Warren && !s.Housing) { _bugWhy = "kind"; return; } // v0.3.4 (v034-hive, B06): the land's warrens are never taken back, only those grown as housing
        BugTakenBack(s); /* v0.3.4 (contract; v034-walls): a Ridge laid back as turf */ PayBack(Side.Bugs, KindOf(s).Cost, Math.Clamp(s.Price, 0, 1) * (s.Built < 1 ? 1 : Math.Clamp(Bp.TakeBack, 0, 1))); /* v0.3.4 (v034-hive): of what was paid (a husk's regrowth paid less); grown: bugPlayer.takeBack */ Wreck(s, quiet: true); w.CoverVersion++;
    }

    // ---- Raising nests: each place's queue.

    /// <summary>The place a building raises nests for: the Hive (0), or the colony whose burrow it is. -1: none.</summary>
    private int PlaceOfNests(Structure s) { if (s == _w!.Hive) return 0; var m = _hive; for (var k = 1; k < m.Places.Count; k++) if (m.Places[k].Den == s) return k; return -1; }

    /// <summary>A nest is asked for at the Hive or a colony's burrow: X = its shell's number + 1 (0: mixed), ToX = 1 a fire nest (once flame is known), What the nest make.
    /// v0.3.3 (contract): ToX is the nest kind (<see cref="NestMixed"/> 0, <see cref="NestFire"/> 1, <see cref="NestHill"/> 2: What the make "verger", once "hill" is known (v033-hill);
    /// <see cref="NestFlight"/> 3: What the make "flight", once "sky" is known (v033-bomber); <see cref="NestSnuffer"/> 4: What the make "snuffer" (v0310-rocket-bug)). The queue entry is shell + 1000 x kind.</summary>
    private void BugMake(in Told o)
    {
        var m = _hive; if (Find(o.Group) is not { } s || s.Side != Side.Bugs || s.Ruin) { _bugWhy = "place"; return; } var k = PlaceOfNests(s); if (k < 0 || m.Places[k].State != HivePlace.Standing) { _bugWhy = "place"; return; }
        if ((uint)o.What >= (uint)_d.Makes.Length || _d.Makes[o.What].Made != Made.Nest) { _bugWhy = "kind"; return; }
        var shell = (int)MathF.Round(o.X); if (shell < 0 || shell > 0 && !ShellAsked(shell - 1)) { _bugWhy = "kind"; return; } var kind = (byte)Math.Clamp((int)MathF.Round(o.ToX), NestMixed, NestSnuffer); if (kind == NestFire && !Knows(Lesson.Flame)) { _bugWhy = "flame"; return; }
        var named = _d.Makes[o.What].Name; if (kind >= NestHill ? named != NestMakeName(kind) : named is "verger" or "flight" or "snuffer") { _bugWhy = "kind"; return; }
        if (kind == NestHill) { if (!Knows(Lesson.Hill)) { _bugWhy = "hill"; return; } var why = ""; HillMakeWhy(k, ref why); if (why.Length > 0) { _bugWhy = why; return; } } // v0.3.3 (contract; v033-hill): at the Great Comb only, at most hive.verger.most
        if (kind == NestFlight) { if (!Knows(Lesson.Sky)) { _bugWhy = "sky"; return; } var why = ""; FlightMakeWhy(k, ref why); if (why.Length > 0) { _bugWhy = why; return; } } // v0.3.3 (contract; v033-bomber): at a place whose dig stands
        if (kind == NestSnuffer && SnufferMakeWhy(k) is { Length: > 0 } noSnuffer) { _bugWhy = noSnuffer; return; } // v0.3.10 (v0310-rocket-bug): at the Great Comb only, while a Hearth stands, at most snuffer.most
        var p = m.Places[k]; if (p.QueueN >= Math.Clamp(Bp.QueueMost, 1, p.Queue.Length)) { _bugWhy = "full"; return; } p.Queue[p.QueueN++] = shell + 1000 * kind;
    }

    /// <summary>A nest waiting at a place is struck out (nothing was paid yet: nothing comes back).</summary>
    private void BugUnmake(in Told o)
    {
        var m = _hive; if (Find(o.Group) is not { } s || s.Side != Side.Bugs) { _bugWhy = "place"; return; } var k = PlaceOfNests(s); if (k < 0) { _bugWhy = "place"; return; } var p = m.Places[k]; if ((uint)o.What >= (uint)p.QueueN) { _bugWhy = "kind"; return; }
        for (var j = o.What; j < p.QueueN - 1; j++) p.Queue[j] = p.Queue[j + 1]; p.QueueN--;
    }

    /// <summary>Whether a shell may be asked for: one of tactics.json household.seams.</summary>
    private bool ShellAsked(int shell) { foreach (var name in _d.Household.Seams) if ((uint)shell < (uint)_d.Shells.Length && _d.Shells[shell].Name == name) return true; return false; }

    /// <summary>Once a second (GrowHive, a war played as the bugs): one nest at most, the places in turn: the head of a place's queue is raised the first second it can be (room, the
    /// nest's seconds since the last, the price), no seat. A colony raises only once its burrow and its psy tower stand.</summary>
    private void RaiseQueued(int total, int size, BattleData.MakeData nest)
    {
        var w = _w!; var m = _hive; var hd = _d.Hive; var n = m.Places.Count; var from = (int)(_tick / 20 % n);
        for (var j = 0; j < n; j++)
        {
            var k = (from + j) % n; var p = m.Places[k]; if (p.QueueN == 0) continue;
            var entry = p.Queue[0]; var kind = (byte)Math.Clamp(entry / 1000, NestMixed, NestSnuffer); var make = NestMakeOf(kind) ?? nest; var sz = kind == NestFlight ? Math.Max(1, Mo.FlightSize) : size; // v0.3.3 (contract): the entry's kind, its make, its size
            var can = p.State == HivePlace.Standing && (k == 0 ? !w.Hive.Ruin : p.Den is { Stands: true } && p.Tower is { Stands: true }) && p.Bugs + sz <= p.Room && total + sz <= hd.Most && (_tick - p.LastRaise) * Dt >= make.Seconds && CanPay(Side.Bugs, make.Cost);
            if (!can || kind == NestSnuffer && !HearthStands()) continue; // v0.3.10 (v0310-rocket-bug): its Hearth fell while it waited: it waits on
            var shell = entry % 1000; var at = FreeHouse(); if (at < 0) break; var spot = SpotFor(k, at); Pay(Side.Bugs, make.Cost); var seam = shell == 0 ? SeamFor() : shell - 1;
            var got = RaiseNest(sz, seam, spot.X, spot.Y, k == 0 ? -1 : p.Burrow, kind == NestFire && !Knows(Lesson.Flame) ? NestMixed : kind); if (got < 0) { PayBack(Side.Bugs, make.Cost); break; }
            for (var q = 0; q < p.QueueN - 1; q++) p.Queue[q] = p.Queue[q + 1]; p.QueueN--;
            var h = _houses[got]; m.Seat.Forget(got); m.PlaceOf[got] = k; SetDoing(got, HiveMind.Home); m.Wild[got] = false; m.Cut[got] = -1; if (PlaceAwake(got)) h.Awake = true;
            p.LastRaise = _tick; p.Bugs += h.Able; p.Nests++; m.Raised++; m.PaidNests++; for (var i = h.First; i < h.First + h.Used; i++) m.Grown[_b[i].Shell]++; NestRaisedAt(k, got); /* v0.3.4 (contract; v034-hand): to the place's meeting point */ break;
        }
    }

    // ---- Lessons by points.

    /// <summary>The person picks a lesson: its points are paid now, and it is learnt its settle seconds later.</summary>
    private void BugLearn(int k)
    {
        var m = _hive; var all = _d.Hive.Lessons ?? []; var of = LessonOf(); if ((uint)k >= (uint)all.Length || of[k] < 0) { _bugWhy = "kind"; return; } var why = LessonWhy(k, out _);
        switch (why) { case 1: _bugWhy = "known"; return; case 2 or 5: _bugWhy = "busy"; return; case 3: _bugWhy = "place"; return; case 4: _bugWhy = "pay"; return; case 6: _bugWhy = "growth"; return; /* v0.3.3 (contract; v033-ages) */ }
        if ((uint)of[k] >= (uint)m.LearnAt.Length) { _bugWhy = "kind"; return; } m.Points -= Math.Max(0, all[k].Points); m.Learning = k; m.LearnAt[of[k]] = _tick; Think($"Learning {all[k].Shown.ToLowerInvariant()} for {all[k].Points} points. It knows in {all[k].Settle:F0} s", _w!.Hive.X, _w.Hive.Z);
    }

    /// <summary>Whether lesson k may be picked now (LessonNow.Why): 0 yes, 1 known, 2 being learnt, 3 its After is not known yet, 4 not enough points (Short: how many more), 5 another is being learnt,
    /// v0.3.3 (contract; v033-ages): 6 the Hive has not grown enough for it (Short: the growth it needs).</summary>
    private byte LessonWhy(int k, out int short_)
    {
        short_ = 0; var m = _hive; var all = _d.Hive.Lessons ?? []; var of = LessonOf(); if ((uint)k >= (uint)all.Length || of[k] < 0) return 3; var l = of[k];
        if ((m.Known & 1UL << l) != 0) return 1; if (m.Learning == k) return 2; var after = AfterOf(k); if (after >= 0 && of[after] >= 0 && (m.Known & 1UL << of[after]) == 0) return 3;
        if (all[k].Growth > GrowthNow) { short_ = all[k].Growth; return 6; } // v0.3.3 (contract; v033-ages)
        if (m.Learning >= 0) return 5; var price = Math.Max(0, all[k].Points); if (m.Points < price) { short_ = price - m.Points; return 4; } return 0;
    }

    /// <summary>The lesson a lesson needs first (its place in hive.json "lessons"), -1 none.</summary>
    private int AfterOf(int k) { var all = _d.Hive.Lessons ?? []; if ((uint)k >= (uint)all.Length) return -1; var after = all[k].After; return after is { Length: > 0 } && Enum.TryParse<Lesson>(after, true, out var a) ? LessonIndex(a) : -1; }

    /// <summary>Every five seconds in a war played as the bugs: the picked lesson is learnt once its settle seconds have passed. Nothing else is learnt by itself.</summary>
    private void LearnPicked(BattleData.LessonData[] all, ReadOnlySpan<int> of)
    {
        var m = _hive; var k = m.Learning; if ((uint)k >= (uint)all.Length || (uint)of[k] >= (uint)m.LearnAt.Length) { m.Learning = -1; return; } var l = of[k]; if ((m.Known & 1UL << l) != 0) { m.Learning = -1; return; }
        if (m.LearnAt[l] < 0) m.LearnAt[l] = _tick; if ((_tick - m.LearnAt[l]) * Dt < all[k].Settle) return; Learnt((Lesson)l, all[k].Shown); m.Learning = -1;
    }

    // ---- The opening of a war played as the bugs.

    /// <summary>Once a second: the war is on from the landing. A place wakes (its nests near the trouble at once, a colony's others within opening.wakeLocal) when our men come near
    /// what it knows: opening.near of a colony, opening.hiveNear of the Hive.</summary>
    private void OpeningPlayed()
    {
        var m = _hive; var op = Op;
        for (var k = 0; k < m.Places.Count; k++)
        {
            var p = m.Places[k]; if (p.State != HivePlace.Standing) continue;
            if (MenNear(k == 0 ? TheHive : k, p.X, p.Z, k == 0 ? op.HiveNear : op.Near, Fresh, out var cx, out var cz) > 0) WakePlayed(k, cx, cz);
            if (k == 0 || p.AwakeAt < 0 || (_tick - p.AwakeAt) * Dt < op.WakeLocal) continue;
            foreach (var h in _houses) if (h.Used > 0 && h.Able > 0 && !h.Awake && m.PlaceOf[h.I] == k) { h.Awake = true; h.AbleThen = h.Fighters; m.Deep[h.I] = false; }
        }
    }

    /// <summary>A place of the Hive is stirred by us near (x, z): its nests within 250 m wake; the first time, fast time stops for the person.</summary>
    private void WakePlayed(int k, float x, float z)
    {
        var m = _hive; var p = m.Places[k]; if (p.State != HivePlace.Standing) return;
        if (p.AwakeAt < 0) { p.AwakeAt = _tick; BugsLost(); Think(k == 0 ? "They came near the Hive: its nests there wake" : "A colony is woken", p.X, p.Z); }
        p.ThreatAt = _tick; p.ThreatX = x; p.ThreatZ = z;
        foreach (var h in _houses) if (h.Used > 0 && h.Able > 0 && !h.Awake && m.PlaceOf[h.I] == k && (h.X - x) * (h.X - x) + (h.Z - z) * (h.Z - z) < 250 * 250) { h.Awake = true; h.AbleThen = h.Fighters; m.Deep[h.I] = false; }
    }
}
