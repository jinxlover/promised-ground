using Dirtside.Sim.Save;

namespace Dirtside.Sim.Battle;

// v0.3.1, v031-regroup (E:/Dirtside-data/v031-prep/02-psybug-regroup.md, with the owner's answers of 9 December 2026): weak households regroup around their Beadle.
// Once a second (StepRegroup, the Hive's step, second 19; one thread):
// - A household of the Hive with a Beadle with it that has hive.regroup.at (0.3) or less of the bugs it started with (Start, Beadles added later included) stops being a household of its own.
//   Everyone left goes, together and at once, to the nearest single household within hive.regroup.reach (500 m) that has room for all of them and is above the line with them (no splitting:
//   the owner's answer to Q9). They are copied into its places straight away (its bar fills) and run there (ErrandRegroup: they don't fight on the way, Q11); within bugPlayer.joinReach
//   of its middle they are with it. A lying corpse in the target counts as room: it is swapped into the place the bug left, where it lies, as it lies (SwapCorpse).
// - Bugs that can't move now (carrying, carried, in a kill move or a charge, climbing, in a room, at a Tunnel bug's work) stay in the old household, which keeps RegroupTo; their places
//   in the target are kept for them (Owed), so no other household takes them and the household is never split;
//   each second those come free follow, for hive.regroup.wait seconds. Then whatever is left is let go and goes home.
// - If no single household near can take them all, it goes home (unless the person holds it with an order: then it keeps the order) and joins the first one that can, on the way or there.
// - At most one new regroup a second (BugNow.Regroups, RegroupFrom, RegroupTo, RegroupX, RegroupZ). This PC's window hands over every one of them, even several in one picture of
//   fast time (RegroupPair: the last 16 by their number).
// A body copied to another place gets a new Id; its Born goes with it, and the move is noted (NoteMoved for the far side, and TakeMoved for this PC's window), so the picture keeps
// drawing the same body. Nothing here allocates while the war runs: plain loops over the households and fixed scratch arrays.
public sealed partial class BattleSim
{
    private static readonly BattleData.RegroupData NoRegroup = new();
    private BattleData.RegroupData Rgd => _d.Hive.Regroup ?? NoRegroup;

    /// <summary>The household this nest's bugs are joining, or -1 (an old save has no list yet: never).</summary>
    private int RegroupOf(int nest) => (uint)nest < (uint)_hive.RegroupTo.Length ? _hive.RegroupTo[nest] : -1;

    /// <summary>Scratch of the one thread: the bugs that move now, the places they go to, and the corpses swapped (from, to) for the carriers.</summary>
    [Made("scratch of one regroup")] private readonly int[] _rgMovers = new int[256], _rgPlaces = new int[256], _rgSwapFrom = new int[256], _rgSwapTo = new int[256];
    [Made("scratch of one regroup")] private int _rgSwaps;

    // ---- The moves for this PC's window: every move since the window last asked (several steps may run between two pictures in fast time, and CopyMoved holds only the last step's).
    [Made("the picture's, not the war's: moves since the window last asked")] private readonly Moved[] _movedAll = new Moved[4096];
    [Made("the picture's, not the war's: moves since the window last asked")] private int _movedAllN;

    /// <summary>A body moved from Id was to Id now: for the far side (NoteMoved, the last step's moves) and for this PC's window (TakeMoved). One thread.</summary>
    private void Shifted(int was, int now) { NoteMoved(was, now); if (_movedAllN < _movedAll.Length) _movedAll[_movedAllN++] = new Moved(was, now); }

    /// <summary>For this PC's window (Crowd/MovedNow.cs): the bodies that moved to another place since it last asked, oldest first. More than fit wait for the next call.
    /// Only between steps.</summary>
    public int TakeMoved(Span<Moved> into)
    {
        var n = Math.Min(_movedAllN, into.Length); _movedAll.AsSpan(0, n).CopyTo(into); if (n < _movedAllN) Array.Copy(_movedAll, n, _movedAll, 0, _movedAllN - n); _movedAllN -= n; return n;
    }

    // ---- For this PC's window: the last 16 regroups by their number (BugNow.Regroups), so a picture of fast time that covers several hands every one of them over.
    [Made("the picture's, not the war's: the last regroups by number")] private readonly (int No, int From, int To)[] _rgSaid = new (int, int, int)[16];

    /// <summary>Regroup number no (1 = the first; BugNow.Regroups counts them): from which nest group to which (group numbers, as GroupInfo.Number). False: not known (too old,
    /// or before the war was loaded). Only between steps.</summary>
    public bool RegroupPair(int no, out int from, out int to)
    {
        from = to = -1; var e = _rgSaid[no & (_rgSaid.Length - 1)]; if (no <= 0 || e.No != no) return false; var g0 = Infantry + _batteries.Length; from = g0 + e.From; to = g0 + e.To; return true;
    }

    // ---- Once a second.

    partial void StepRegroup()
    {
        if (_w is null || _hive.PlaceOf.Length == 0 || _errand.Length != _b.Length) return; var m = _hive; var n = _houses.Length;
        if (m.RegroupTo.Length != n || m.RegroupAt.Length != n) { m.RegroupTo = new int[n]; Array.Fill(m.RegroupTo, -1); m.RegroupAt = new int[n]; } // once (an old save lacks them)
        var rg = Rgd; var at = Math.Clamp(rg.At, 0, 1);
        for (var k = 0; k < n; k++) { var h = _houses[k]; if (m.RegroupTo[k] >= 0) Follow(h, rg); else if (k < m.Doing.Length && m.Doing[k] == HiveMind.Regrouping) HomeYet(h); }
        if (at <= 0) return;
        // Each second the search starts at another household, so one that finds no room never keeps the others waiting.
        var from = (int)(_tick / ISimView.TicksPerSecond % Math.Max(1, n));
        for (var j = 0; j < n; j++)
        {
            var h = _houses[(from + j) % n]; if (!MayRegroup(h)) continue; var all = Members(h, out var beadles); if (beadles == 0 || all == 0 || h.Start <= 0 || all > at * h.Start) continue;
            if (Begin(h, all, rg)) break; // one new regroup a second at most
        }
    }

    /// <summary>A household of the Hive that may be weighed for a regroup now: living, the Hive's, not wild, not underground or on a way through tunnels, not regrouping already,
    /// not the Great Comb's guards.</summary>
    private bool MayRegroup(Household h)
    {
        var m = _hive; var i = h.I; return h.Used > 0 && h.Able > 0 && (uint)i < (uint)m.PlaceOf.Length && m.PlaceOf[i] >= 0 && !m.Wild[i] && InTunnel(i) == 0 && ((uint)i >= (uint)m.RouteN.Length || m.RouteN[i] == 0)
            && RegroupOf(i) < 0 && !Keeper(i) && !KeptOut(h) /* v0.3.3 (contract): a flight or a Verger household is never picked for this (KeptOut) */;
    }

    /// <summary>Its members still living (busy, burrowed and walking in included: everyone left), and its Beadles with it (as HomeBeadles: not out running, not grown and still walking).</summary>
    private int Members(Household h, out int beadles)
    {
        var n = 0; beadles = 0; for (var i = h.First; i < h.First + h.Used; i++) { ref readonly var b = ref _b[i]; if (b.Act == Act.Dead) continue; n++; if (b.Role == Role.Beadle && b.Able && Errand(i) is not (ErrandRun or ErrandJoin)) beadles++; } return n;
    }

    /// <summary>Its living members that are its own: not walking in to join it.</summary>
    private int OwnMembers(Household h) { var n = 0; for (var i = h.First; i < h.First + h.Used; i++) if (_b[i].Act != Act.Dead && Errand(i) is not (ErrandJoin or ErrandRegroup)) n++; return n; }

    /// <summary>A weak household: to the nearest single household that can take all of it, or home. True: bugs moved (this second's one regroup).</summary>
    private bool Begin(Household h, int all, BattleData.RegroupData rg)
    {
        var m = _hive; var t = Target(h, all, rg); var movers = t >= 0 ? Movers(h) : 0;
        if (t < 0 || movers == 0)
        {
            // No single household near has room for all of them: home, once, unless the person holds it with an order (it keeps that order and keeps looking; SwarmLeaves). Nobody free to move
            // this second: it waits for the next.
            if (t < 0 && m.Doing[h.I] != HiveMind.Regrouping && !SwarmLeaves(h) && !NearHome(h, rg.Home))
            {
                if (m.Doing[h.I] == HiveMind.Founding) CallOffFounding(h); LeftAttack(h, null, h.Fighters); m.Seat.Forget(h.I); EndRoute(h.I, false); GoHome(h, true); SetDoing(h.I, HiveMind.Regrouping);
                Think("A weak household's Beadle finds no room near and leads it home", h.X, h.Z);
            }
            return false;
        }
        return JoinNow(h, t, movers, "A weak household's Beadle leads it to the nearest household with room");
    }

    /// <summary>The household's movers (Movers, just called) go into household t; the rest follow (Follow). True: bugs moved.</summary>
    private bool JoinNow(Household h, int t, int movers, string words)
    {
        var m = _hive; var dst = _houses[t]; if (m.Doing[h.I] == HiveMind.Founding) CallOffFounding(h);
        var moved = MoveAll(h, dst, movers); if (moved == 0) return false;
        m.Seat.Forget(h.I); EndRoute(h.I, false); SetDoing(h.I, HiveMind.Home);
        var left = Members(h, out _); m.RegroupTo[h.I] = left > 0 ? t : -1; m.RegroupAt[h.I] = _tick; if (left == 0) LeaveAttack(h.I);
        var r = (m.Regroups + 1) & (_rgSaid.Length - 1); _rgSaid[r] = (m.Regroups + 1, h.I, t); // the window's list first, then the count it watches
        m.Regroups++; m.RegroupFrom = h.I; m.RegroupTo1 = t; m.RegroupX = dst.X; m.RegroupZ = dst.Z;
        Think(words, dst.X, dst.Z); return true;
    }

    /// <summary>The nearest household (by its middle) within hive.regroup.reach that can take need bugs and is above the line with them: the Hive's, living, not wild, not underground,
    /// not regrouping, with some of its own, not a lookout on a job. In an attack, one of the same attack first (its books stay whole). -1: none.</summary>
    private int Target(Household h, int need, BattleData.RegroupData rg)
    {
        var a = _hive.Now; if (a is not null && a.Nests.Contains(h.I)) { var t = Nearest(h, need, rg, a); if (t >= 0) return t; }
        return Nearest(h, need, rg, null);
    }

    private int Nearest(Household h, int need, BattleData.RegroupData rg, HiveAttack? within)
    {
        var m = _hive; var reach = MathF.Max(0, rg.Reach); var bd = reach * reach; var best = -1; var at = Math.Clamp(rg.At, 0, 1);
        foreach (var t in _houses)
        {
            if (t == h || !MayRegroup(t) || within is not null && !within.Nests.Contains(t.I)) continue; var d = (t.X - h.X) * (t.X - h.X) + (t.Z - h.Z) * (t.Z - h.Z); if (d > bd) continue;
            if (m.Doing[t.I] is HiveMind.Watching or HiveMind.Looking or HiveMind.Patrolling or HiveMind.Answering /* v0.3.2 (v032-bugs) */ or HiveMind.Robbing /* v0.3.10 (v0310-minds) */ || OwnMembers(t) == 0) continue;
            var all = Members(t, out _); if (all + need <= at * Math.Min(t.Count, t.Start + need)) continue; // two weak ones may make a good one; a weak one never feeds another weak one
            if (Room(t) - Owed(t, h) < need) continue; bd = d; best = t.I;
        }
        return best;
    }

    /// <summary>Free places of a household: never used, dead and gone, or a corpse lying where it may be swapped; less, in a war played as the bugs, the empty places kept for the
    /// Beadles and Medbugs the person may still add (Kept).</summary>
    private int Room(Household t)
    {
        int open = 0, corpses = 0; for (var s = 0; s < t.Count; s++) { var i = t.First + s; if (s >= t.Used || _b[i].Act == Act.Dead && _b[i].Gone) open++; else if (Swappable(i)) corpses++; }
        return Math.Max(0, open - Kept(t)) + corpses;
    }

    /// <summary>In a war played as the bugs: the empty places of a household kept for the Beadles and the Medbugs the person may still add (bugPlayer.psybugsMost, chrismsMost, each
    /// less those with it and those walking in; plan 06 A.9), so "Add a Beadle" and "Add a Medbug" still have room. Otherwise none.</summary>
    private int Kept(Household t)
    {
        if (!PersonBugs) return 0; var beadles = 0; for (var i = t.First; i < t.First + t.Used; i++) if (_b[i].Able && _b[i].Role == Role.Beadle && Errand(i) == ErrandJoin) beadles++;
        int chrisms = 0, chrismsComing = 0; ChrismCount(t, ref chrisms, ref chrismsComing); var bp = Bp;
        return Math.Max(0, Math.Max(0, bp.PsybugsMost) - HomeBeadles(t) - beadles) + Math.Max(0, Math.Max(0, bp.ChrismsMost) - chrisms - chrismsComing);
    }

    /// <summary>The places of t owed to busy bugs still to follow: the living members of every other household joining t (not but).</summary>
    private int Owed(Household t, Household but)
    {
        var m = _hive; var n = 0; for (var k = 0; k < m.RegroupTo.Length && k < _houses.Length; k++) if (m.RegroupTo[k] == t.I && k != but.I) n += Members(_houses[k], out _); return n;
    }

    /// <summary>A corpse that may change places: lying on the ground, not carried, held, flying, in a kill move or inside a building, and not a Tunnel bug's body.</summary>
    private bool Swappable(int i)
    {
        ref readonly var b = ref _b[i]; if (b.Act != Act.Dead || b.Gone || b.Carrier >= 0 || b.Carries >= 0 || !OnTheGround(b) || b.Kind == BierKind || b.Kind == VergerKind /* v0.3.3 (contract; v033-hill): too big to carry, as the Tunnel bug */ || b.Move != 0 || b.Within >= 0 || b.Where == WhereIs.Room) return false;
        if ((uint)i < (uint)_rmAt.Length && _rmAt[i] != 0) return false; return !InKill(i);
    }

    /// <summary>In a kill move as the bug, the man, or a partner.</summary>
    private bool InKill(int i) { for (var k = 0; k < _killingN; k++) { ref readonly var q = ref _killing[k]; if (q.Bug == i || q.Man == i || q.Partner == i || q.Partner2 == i && i > 0) return true; } return false; }

    /// <summary>A living member that may be copied into another household now. Not: unable, burrowed or coming up, riding, carrying or carried, on an errand but walking in, a Tunnel
    /// bug at work, climbing, in a room, in a kill move or a charge, a worker with a basket. A clinging Medbug or its patient may (the link is let go first, contract 5.1).</summary>
    private bool Movable(int i)
    {
        ref readonly var b = ref _b[i]; if (!b.Able || b.Riding || b.Carries >= 0 || b.Carrier >= 0 || b.Climb > 0 || b.Under != 0 || b.Move != 0 || b.Act == Act.Climb || b.Where == WhereIs.Room) return false;
        if (Errand(i) is not (ErrandNone or ErrandJoin or ErrandRegroup)) return false; if (b.Role == Role.Bier && BierBusy(i)) return false; if (b.Role is Role.Verger or Role.Mourner or Role.Snuffer /* v0.3.10 (contract) */) return false; // v0.3.3 (contract): a Verger or a Mourner never changes household
        if ((uint)i < (uint)_rmAt.Length && _rmAt[i] != 0) return false; for (var k = 0; k < _climbingN; k++) if (_climbing[k] == i) return false;
        if ((uint)i < (uint)_killState.Length && _killState[i].Phase != (byte)ChargePhase.None) return false; if (InKill(i)) return false;
        return !(_task[i].Duty == Duty.Fetch && b.Load != 0);
    }

    /// <summary>The members that may move now, into _rgMovers. How many.</summary>
    private int Movers(Household h) { var n = 0; for (var i = h.First; i < h.First + h.Used && n < _rgMovers.Length; i++) if (_b[i].Act != Act.Dead && Movable(i)) _rgMovers[n++] = i; return n; }

    /// <summary>Copies the first many of _rgMovers into free places of dst: never-used and empty places first, then lying corpses (swapped). The empty places kept for the Beadles and
    /// Medbugs the person may still add (Kept), and those owed to another household's busy ones (Owed), stay empty. How many moved.</summary>
    private int MoveAll(Household src, Household dst, int many)
    {
        var opens = 0; for (var s = 0; s < dst.Count; s++) if (s >= dst.Used || _b[dst.First + s].Act == Act.Dead && _b[dst.First + s].Gone) opens++;
        opens -= Kept(dst) + Owed(dst, src); // the Beadle and Medbug places, and those owed to another household's busy ones
        var free = 0; for (var pass = 0; pass < 2 && free < many; pass++) for (var s = 0; s < dst.Count && free < many; s++)
        {
            var d = dst.First + s; var open = s >= dst.Used || _b[d].Act == Act.Dead && _b[d].Gone; if (pass == 0 ? !open || opens <= 0 : open || !Swappable(d)) continue; if (pass == 0) opens--; _rgPlaces[free++] = d;
        }
        many = Math.Min(many, free); if (many == 0) return 0; _rgSwaps = 0; int shields = 0, biers = 0, porters = 0, fighters = 0;
        for (var i = dst.First; i < dst.First + dst.Used; i++) { ref readonly var b = ref _b[i]; if (b.Act == Act.Dead) continue; if (b.Role == Role.Shield) shields++; else if (b.Role == Role.Bier) biers++; else if (b.Role == Role.Porter) porters++; }
        for (var k = 0; k < many; k++) { if (_b[_rgMovers[k]].Role is not (Role.Porter or Role.Chrism)) fighters++; MoveInto(src, dst, _rgMovers[k], _rgPlaces[k], ref shields, ref biers, ref porters); }
        if (_rgSwaps > 0) Carriers(); LeftAttack(src, dst, fighters);
        src.Able = Math.Max(0, src.Able - many); src.Fighters = Math.Max(0, src.Fighters - fighters); dst.Able += many; dst.Fighters += fighters; dst.Start = Math.Min(dst.Count, dst.Start + many);
        if (!dst.Awake) { dst.Awake = true; dst.AbleThen = dst.Fighters; } if ((uint)dst.I < (uint)_hive.Deep.Length) _hive.Deep[dst.I] = false; return many;
    }

    /// <summary>One living bug from place i of src into place d of dst (free, or a corpse that goes to i in its stead): a new number, its Born kept, its errand to walk there.
    /// It stands where it stood; its spot in the ranks is the place's (a place used before keeps the spot it had; a new one is ranked as RaiseHouse ranks).</summary>
    private void MoveInto(Household src, Household dst, int i, int d, ref int shields, ref int biers, ref int porters)
    {
        var w = _w!; var live = _b[i]; var was = live.Id; var snap = _s[i]; var aside = _aside[i]; var cool = (uint)i < (uint)_killState.Length ? _killState[i].Cool : 0; var errand = Errand(i) == ErrandJoin ? ErrandJoin : ErrandRegroup;
        var slot = d - dst.First; float ahead = _b[d].Ahead, side = _b[d].Aside;
        if (slot >= dst.Used) { var n = live.Role switch { Role.Shield => shields++, Role.Bier => biers++, Role.Porter => porters++, _ => slot }; (ahead, side) = Rank(live.Role, n, dst.Count, Math.Max(1, shields), Math.Max(1, biers)); }
        LetGo(src, i);
        if (_b[d].Act == Act.Dead && !_b[d].Gone) SwapCorpse(d, src, i); else Vacate(src, i);
        live.Id = NewId(d); live.Born = live.Born != 0 ? live.Born : was; live.Group = dst.I; live.Slot = slot; live.Ahead = ahead; live.Aside = side; live.Target = -1; live.Threat = -1; live.InTrench = false; live.Node = -1; live.Cock = 0;
        _b[d] = live; snap.Group = dst.I; snap.InTrench = false; snap.Node = -1; _s[d] = snap; _aside[d] = aside; _hashCell[d] = -1; _task[d] = new Task { Duty = Duty.Rest, X = live.X, Z = live.Z, Node = -1, Other = -1 }; Stir(d); /* v0.3.7 (pace, S1): a newcomer to a sleeping nest */
        if ((uint)d < (uint)_killState.Length) _killState[d] = new KillState { Cool = cool, Target = -1 }; Clean(d); _errand[d] = errand; if ((uint)d < (uint)_joinWay.Length) _joinWay[d] = 1 + w.Ways.Ask(dst.X, dst.Z, _tick, live.X, live.Z);
        if ((uint)d < (uint)_deadSeen.Length) _deadSeen[d] = false; if ((uint)d < (uint)_farDeadSeen.Length) _farDeadSeen[d] = false; if (slot >= dst.Used) dst.Used = slot + 1;
        Shifted(was, live.Id);
    }

    /// <summary>A Medbug that moves lets go of its patient; a patient that moves is let go by every Medbug of its household (contract 5.1: the Medbug leaps off where it is).</summary>
    private void LetGo(Household src, int i)
    {
        if ((uint)i >= (uint)_tends.Length) return; _tends[i] = -1; for (var j = src.First; j < src.First + src.Used && j < _tends.Length; j++) if (_tends[j] == i) _tends[j] = -1;
    }

    /// <summary>The per-body records of a place a body has just come into or left: its walk, the wire and traps it was caught on, its rush, its Medbug link.</summary>
    private void Clean(int i)
    {
        if ((uint)i < (uint)_walk.Length) _walk[i] = default; if ((uint)i < (uint)_onWire.Length) { _onWire[i] = 0; _onTrap[i] = 0; } if ((uint)i < (uint)_rush.Length) _rush[i] = 0; if ((uint)i < (uint)_tends.Length) _tends[i] = -1;
        if ((uint)i < (uint)_fill.Length) _fill[i] = -1; if ((uint)i < (uint)_salvage.Length) _salvage[i] = 0; if ((uint)i < (uint)_onMine.Length) _onMine[i] = 0; /* v0.3.2 (v032-field): a mine fetched is let go (MineErrands frees its claim) */ // v0.3.1 (join): a Medbug's filling place is its old household's; StepChrisms finds it a new one
    }

    /// <summary>The place a bug left, with no corpse to take it: nobody there.</summary>
    private void Vacate(Household src, int i)
    {
        FreeBody0310(i); /* v0.3.10 (contract) */ _b[i] = Nobody(_b[i].Id, src.I, i - src.First, Side.Bugs); _s[i].Alive = false; _s[i].Gone = true; _hashCell[i] = -1; _aside[i] = 0; _task[i] = new Task { Node = -1, Other = -1 }; _errand[i] = ErrandNone;
        if ((uint)i < (uint)_joinWay.Length) _joinWay[i] = 0; if ((uint)i < (uint)_killState.Length) _killState[i] = new KillState { Target = -1 }; Clean(i);
        if ((uint)i < (uint)_deadSeen.Length) _deadSeen[i] = false; if ((uint)i < (uint)_farDeadSeen.Length) _farDeadSeen[i] = false;
    }

    /// <summary>The corpse at place d goes to place i of src, where a living bug was: it lies where it lay, as it lay; only whose it is changes (a new number, its Born kept). The Hive's
    /// list of its dead and both sides' memory of where it lies follow it; carriers already sent for it are put right after (Carriers).</summary>
    private void SwapCorpse(int d, Household src, int i)
    {
        var c = _b[d]; var was = c.Id; var kept = (uint)d < (uint)_snuff.Length ? _snuff[d] : default; c.Id = NewId(i); if (kept.Id == was && (uint)i < (uint)_snuff.Length) _snuff[i] = kept with { Id = c.Id }; /* v0310-fix-lift: a dead Rocket bug: its missiles, and how it lies */ c.Born = c.Born != 0 ? c.Born : was; c.Group = src.I; c.Slot = i - src.First;
        _b[i] = c; var snap = _s[d]; snap.Group = src.I; _s[i] = snap; _aside[i] = _aside[d]; _hashCell[i] = -1; _task[i] = new Task { Duty = Duty.Rest, X = c.X, Z = c.Z, Node = -1, Other = -1 }; _errand[i] = ErrandNone;
        if ((uint)i < (uint)_joinWay.Length) _joinWay[i] = 0; if ((uint)i < (uint)_killState.Length) _killState[i] = new KillState { Target = -1 }; Clean(i);
        Seen(_deadX, _deadZ, _deadSeen, d, i); Seen(_farDeadX, _farDeadZ, _farDeadSeen, d, i);
        var dead = _hive.Dead; for (var k = 0; k < dead.Count; k++) if (dead[k] == d) dead[k] = i;
        for (var k = 0; k < _carcass.Length; k++) if (_carcass[k] == d) _carcass[k] = i; // v0.3.1 (join): bugmove's ring of big carcasses bugs take cover by follows it
        if (_rgSwaps < _rgSwapFrom.Length) { _rgSwapFrom[_rgSwaps] = d; _rgSwapTo[_rgSwaps++] = i; }
        Shifted(was, c.Id);
        static void Seen(float[] x, float[] z, bool[] seen, int from, int to) { if ((uint)from >= (uint)seen.Length || (uint)to >= (uint)seen.Length || x.Length != seen.Length || z.Length != seen.Length) return; x[to] = x[from]; z[to] = z[from]; seen[to] = seen[from]; seen[from] = false; }
    }

    /// <summary>Carriers on their way to a corpse that was swapped walk to its new place (their task names it by place).</summary>
    private void Carriers()
    {
        for (var j = FirstBug; j < _b.Length; j++)
        {
            ref var t = ref _task[j]; if (t.Duty != Duty.Carry || t.Other < 0 || _b[j].Carries >= 0) continue; for (var k = 0; k < _rgSwaps; k++) if (t.Other == _rgSwapFrom[k]) { t.Other = _rgSwapTo[k]; break; }
        }
    }

    /// <summary>The attack's books when bugs leave a household of it (plan 02 2.6): into one outside it (or home: dst null) they no longer count as its strength, so it doesn't read them as lost;
    /// between its soak wave and its main body they change sides.</summary>
    private void LeftAttack(Household src, Household? dst, int fighters)
    {
        if (_hive.Now is not { } a || !a.Nests.Contains(src.I)) return; var inside = dst is not null && a.Nests.Contains(dst.I);
        if (dst is null) LeaveAttack(src.I); if (a.Phase == HiveAttack.Gathering || fighters <= 0) return;
        var fromSoak = a.Soak.Contains(src.I); var toSoak = inside && a.Soak.Contains(dst!.I);
        if (inside) { if (fromSoak == toSoak) return; if (fromSoak) { a.SoakStart = Math.Max(0, a.SoakStart - fighters); a.MainStart += fighters; } else { a.MainStart = Math.Max(0, a.MainStart - fighters); a.SoakStart += fighters; } return; }
        a.Start = Math.Max(0, a.Start - fighters); if (fromSoak) a.SoakStart = Math.Max(0, a.SoakStart - fighters); else a.MainStart = Math.Max(0, a.MainStart - fighters);
    }

    /// <summary>A household whose bugs are joining another: those that have come free follow. The target gone, full or regrouping itself, they go where it went (one hop) or to the nearest
    /// with room for all of them. After hive.regroup.wait seconds whatever is left is let go and goes home.</summary>
    private void Follow(Household h, BattleData.RegroupData rg)
    {
        var m = _hive; var left = Members(h, out _); if (left == 0 || h.Used == 0) { m.RegroupTo[h.I] = -1; return; }
        if ((_tick - m.RegroupAt[h.I]) * Dt > MathF.Max(0, rg.Wait)) { m.RegroupTo[h.I] = -1; if (!SwarmLeaves(h) && !Wild(h)) GoHome(h, true); Think("The last of a weak household are let go and go home", h.X, h.Z); return; }
        var movers = Movers(h); if (movers == 0) return; var t = m.RegroupTo[h.I];
        if ((uint)t >= (uint)_houses.Length || !Takes(_houses[t], left, h))
        {
            var next = RegroupOf(t); t = (uint)next < (uint)_houses.Length && next != h.I && Takes(_houses[next], left, h) ? next : Target(h, left, rg); if (t < 0) return; m.RegroupTo[h.I] = t;
        }
        MoveAll(h, _houses[t], movers); if (Members(h, out _) == 0) { m.RegroupTo[h.I] = -1; LeaveAttack(h.I); }
    }

    /// <summary>Whether a household is still one for who to join with so many: the Hive's, living, with its own, not regrouping, room for them besides the places owed to others.</summary>
    private bool Takes(Household t, int need, Household who) => (MayRegroup(t) || Astray(who) && Hosts(t) /* v0.3.9 (v039-households) */) && OwnMembers(t) > 0 && Room(t) - Owed(t, who) >= need;

    /// <summary>A household going home to regroup is home (within hive.regroup.home m of its spot), or the person has given it an order: it is a household at home again.</summary>
    private void HomeYet(Household h) { if (h.Used == 0 || h.Able == 0 || SwarmLeaves(h) || NearHome(h, MathF.Max(1, Rgd.Home))) SetDoing(h.I, HiveMind.Home); }
    private bool NearHome(Household h, float r) { var (x, z) = HomeSpot(h); return (h.X - x) * (h.X - x) + (h.Z - z) * (h.Z - z) < r * r; }

    // ---- What the window is told.

    /// <summary>The nest's label word while regrouping ("Regrouping", plan 02 2.7); null: nothing to say.</summary>
    partial void RegroupWord(Household h, ref string? word) { if (RegroupOf(h.I) >= 0 || (uint)h.I < (uint)_hive.Doing.Length && _hive.Doing[h.I] == HiveMind.Regrouping) word = "Regrouping"; }

    /// <summary>The nest panel's "Joining N" (plan 02 2.7): bugs of a weak household walking in to join it.</summary>
    partial void JoiningCount(Household h, ref int joining) { for (var i = h.First; i < h.First + h.Used; i++) if (_b[i].Able && Errand(i) == ErrandRegroup) joining++; }

    /// <summary>Why an order to a nest that isn't there was refused: "gone" if its bugs joined another household within hive.regroup.gone s (bug_names.json why.gone), else "kind".</summary>
    private string GoneWhy(int group)
    {
        var k = group - (Infantry + _batteries.Length); if ((uint)k >= (uint)_houses.Length || (uint)k >= (uint)_hive.RegroupAt.Length) return "kind"; var h = _houses[k];
        return h.Able == 0 && h.Used > 0 && _hive.RegroupAt[k] > 0 && (_tick - _hive.RegroupAt[k]) * Dt < MathF.Max(0, Rgd.Gone) ? "gone" : "kind";
    }

    // ---- The walk in (StepJoins, BattleSim.War.BugHand.cs).

    /// <summary>By nest: how many of its own (not walking in) it had when last counted, and the tick of that count. Counted at most once a second, for the walkers' stop.</summary>
    [Made("counted again every second")] private int[] _ownN = [], _ownAt = [];

    /// <summary>Its own members, counted once this tick.</summary>
    private int OwnNow(Household h)
    {
        if (_ownN.Length != _houses.Length) { _ownN = new int[_houses.Length]; _ownAt = new int[_houses.Length]; Array.Fill(_ownAt, -1); }
        if (_ownAt[h.I] != _tick) { _ownAt[h.I] = _tick; _ownN[h.I] = OwnMembers(h); } return _ownN[h.I];
    }
}
