using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

/// <summary>A Billygoat's circle and its guns (v0310-cover), by the aircraft's place in the list. All of it nought: it has no circle. Kept in saves.</summary>
internal struct CoverSlot
{
    /// <summary>On: it has a circle, also while it is at home to reload. X, Z, Round: the circle; Squad1: the squad it goes with, + 1 (0: a place). Dares: the Id of the known Rocket bug in whose ring the player put it all the
    /// same (0 none). Went: it has flown for this circle. Over: the seconds over it since it last stood in its bay.</summary>
    public bool On, Went; public float X, Z, Round, Over; public int Squad1, Dares;
    /// <summary>Near: the circle is within its gun's reach. By1: the man of ours its hits go by, + 1 (0: nobody near). FiredAt: the tick + 1 it last fired.</summary>
    public bool Near; public int By1, FiredAt;
    /// <summary>The chin gun's bug, the door gun's and the rockets': its place + 1 and its Id.</summary>
    public int Mark1, MarkId, Door1, DoorId, Hard1, HardId;
    /// <summary>Seconds to the next round and burst, and rounds left in this one: the chin gun's, the door gun's. Wait: seconds to the next pair of rockets; Pair: one of the pair has left; Faces: the seconds it has hung still
    /// with its nose to an armoured bug (0: it doesn't).</summary>
    public float Cool, Pause, DoorCool, DoorPause, Wait, Faces; public int Burst, DoorBurst; public bool Pair, Right;
    /// <summary>The one door gunner: the side he is at (1 left, -1 right, 0 none yet), seconds until he is, where his gun points from the aircraft's nose (radians), and his rounds since the last that was counted.</summary>
    public int DoorSide, DoorShots; public float DoorSwap, DoorYaw, DoorPitch;
    /// <summary>Joined1: the squad its squad's men went to this second, + 1 (0: none did). Gone: its squad's place was used again and nobody took its men: the circle ends with the next step.</summary>
    public int Joined1; public bool Gone;
    /// <summary>Driven: that a Rocket bug sent it home this time has been counted (Dares emptied, once): what the player orders afterwards stays.</summary>
    public bool Driven;
}

// v0.3.10 (v0310-cover, issue 81; docs/v0310/20-aircraft-plan.md 2.2, 5.4, 6.4 and 9): a Billygoat over a place or a squad.
// - One click is one circle: the player's own Call of kind Cover. The crew pick bugs inside it and nowhere else; nobody else sends one.
// - It takes the one that is there soonest: out of its bay, round inside its circle at its low height, 120 s or until its gun is empty; home ("Reloading"), filled by the hangar's labourers, and back
//   (BackByItself, the one place of that rule) until the player stops it, moves it, or it is lost.
// - Over a squad the circle goes where the squad goes; a squad split up: with those who stay; its men gone to another squad (a remnant that joins, all of them split off): with them; squads joined as one: with their middle.
//   Only wounded left there: over them, until they are carried off. Nobody of it left there: the circle ends and it goes home ("Squad gone").
// - A known Rocket bug's ring: it circles beside the ring if its gun still reaches from there; else it goes home and waits there until the ring is gone. A circle the player puts into a known ring is flown all the same, until
//   it was driven off once.
// Its guns, its lamp and its wind: BattleSim.War.CraftCoverGuns.cs; its gun by hand: BattleSim.War.CraftCoverHand.cs. One thread (StepWar). Nothing is made while the war runs.
public sealed partial class BattleSim
{
    private const string CoverNone = "No Billygoat", CoverAllOut = "All Billygoats are out", CoverNoSquad = "Nobody left there";

    private readonly CoverSlot[] _cover = new CoverSlot[MostCraft];
    private BattleData.CoverData Cv => _d.Cover;
    /// <summary>A metre past a line that is asked for again later, so that rounding never puts it on the wrong side. No size of anything.</summary>
    private const float PastIt = 1;

    /// <summary>THE RULE, and the only place it stands: a Billygoat that went home (to reload, hit, or driven off by a Rocket bug) goes back to its circle by itself until the player stops it. If one click is to be one visit:
    /// false, and nothing else changes.</summary>
    private static bool BackByItself() => true;

    partial void CoverClears(KeptBy what, int at, int from)
    {
        if (what == KeptBy.Craft) _cover[at] = default; // lost, or its place used again
        else if (what == KeptBy.Squad) for (var k = 0; k < _cover.Length; k++) // never with the next squad in that place
        {
            ref var v = ref _cover[k]; if (v.Joined1 == at + 1) v.Joined1 = 0; if (v.Squad1 != at + 1) continue; v.Squad1 = v.Joined1; v.Joined1 = 0; v.Gone = v.Squad1 == 0;
        }
        else if (what == KeptBy.Body && (uint)from < (uint)FirstBug) for (var k = 0; k < _cover.Length; k++) // a man of its squad goes to another squad (NewSquad, MergeInto: his copy still names the old one)
        {
            ref var v = ref _cover[k]; if (v.Squad1 == 0 || _b[at].Group != v.Squad1 - 1) continue; for (var s = 0; s < Infantry; s++) if (at >= _squads[s].First && at < _squads[s].First + _squads[s].Count) { v.Joined1 = s + 1; break; }
        }
    }

    // ---- The order: strike's three hooks for cover (Overhead.cs), asked before its limit, the man who points, its list and its smoke. They give no row that isn't offered yet (canCall).

    /// <summary>GuessCall: whether it can, why not, the seconds until it is there, the bugs seen and ours inside, the circle. It only reads.</summary>
    partial void CoverGuess(in Told o, BattleData.CallData r, ref CallGuess g)
    {
        if (_w is null || BugEyes) return; var why = Unlocked(r.Needs) ? "" : CallNeedsResearch; if (!CoverPlace(o, out var x, out var z, out _, out var bad) && why == "") why = bad; var round = CoverRound(o); var mark = new LandMark(new Vector2(x, z), new Vector2(0, 1), 2 * round, 2 * round, 0, MarkShape.Disc);
        var k = CoverPick(x, z, out var seconds, out var none); if (k < 0 && why == "") why = none; g = new CallGuess(why == "", why, -1, k < 0 ? 0 : seconds, Inside(mark, 0, Side.Bugs), Inside(mark, 0, Side.Humans), mark);
    }

    /// <summary>CallGiven: it is on its way, or why not. It takes no place among the calls, no man points, no smoke falls. The squad it goes with is the person's from then on, as with any order he gives for one; the computer player
    /// only sends an escort, so its squads stay with its commander.</summary>
    partial void CoverGiven(in Told o, BattleData.CallData r, ref string why)
    {
        why = Unlocked(r.Needs) ? "" : CallNeedsResearch; if (why != "") return; if (!CoverPlace(o, out var x, out var z, out var squad, out why)) return; var k = CoverPick(x, z, out _, out why); if (k < 0) return; ref var c = ref _craft[k]; ref var v = ref _cover[k]; if (_byHand && o.Group >= 0) TakeBack(o.Group);
        v = new CoverSlot { On = true, X = x, Z = z, Round = CoverRound(o), Squad1 = squad + 1, Dares = RingId(x, z), Driven = c.Home, Over = v.Over, DoorSide = v.DoorSide }; if (CanTurnBack(k)) { TurnsBack(ref c); return; }
        if (c.Why is CraftWhy.Told or CraftWhy.SquadGone or CraftWhy.RocketBug) c.Why = CraftWhy.Reload; /* why the last circle ended says nothing about this one: it is filled first, then it comes */ if (CoverFit(k)) CoverLeaves(k, ref c, ref v);
    }

    /// <summary>CallWhyNot: why no Cover could be called anywhere now ("": one could): what its tile says. There is no price: what a flight uses was paid for when it was filled.</summary>
    partial void CoverWhy(ref string why) { if (CoverPick(_w!.Ship.X, _w.Ship.Z, out _, out var none) < 0) why = none; }

    /// <summary>The middle of the circle: the place, or where the squad stands. squad: who it goes with, -1 for a place.</summary>
    private bool CoverPlace(in Told o, out float x, out float z, out int squad, out string why)
    {
        x = o.X; z = o.Z; why = ""; squad = -1; if (o.Group >= 0) { squad = o.Group < Infantry ? StillThere(o.Group) : -1; if (squad < 0) { why = CoverNoSquad; return false; } x = _squads[squad].X; z = _squads[squad].Z; SquadMiddle(_squads[squad], ref x, ref z); } var edge = _g.Half - 2; if (float.IsFinite(x + z) && MathF.Abs(x) <= edge && MathF.Abs(z) <= edge) return true; why = CallOffMap; return false;
    }
    /// <summary>The circle's radius is how far the order was dragged, held to craft.cover's limits; under cover.drag metres: the first size.</summary>
    private float CoverRound(in Told o) { var d = Dist(o.X, o.Z, o.ToX, o.ToZ); var least = MathF.Max(5, MathF.Min(Cv.CircleLeast, Cv.CircleMost)); return Math.Clamp(d < Cv.Drag || !float.IsFinite(d) ? Cv.Circle : d, least, MathF.Max(least, Cv.CircleMost)); }
    /// <summary>Somebody of it is there: on his feet (also in a bunker, on a truck, in an aircraft), or, with up false, lying where he fell: not being carried, not in a bed, on a truck or in an aircraft.</summary>
    private bool SquadThere(Squad q, bool up)
    {
        if (q.Used <= 0) return false; for (var i = q.First; i < q.First + q.Count; i++) { ref readonly var b = ref _b[i]; if (b.Able || !up && b.Alive && !b.Gone && b.Carrier < 0 && !b.Riding && !InBay(i) && !InWard(b)) return true; } return false;
    }
    /// <summary>Squad s if somebody of it is there; else one it is joined with where somebody is (a band is one squad to the player); those on their feet first. -1: nobody.</summary>
    private int StillThere(int s) => ThereOf(s, true) is var t and >= 0 ? t : ThereOf(s, false);
    private int ThereOf(int s, bool up) { var q = _squads[s]; if (SquadThere(q, up)) return s; if (q.Band >= 0) for (var k = 0; k < Infantry; k++) if (_squads[k].Band == q.Band && SquadThere(_squads[k], up)) return k; return -1; }
    /// <summary>The middle of those of a squad (of all joined with it) who stand. All of them down, or in an aircraft: x, z stay as they are: over where they lie, or here until they are out.</summary>
    private void SquadMiddle(Squad q, ref float x, ref float z)
    {
        if (q.Band < 0) { if (q.Able > 0 && q.InCraft == 0) { x = q.X; z = q.Z; } return; }
        float sx = 0, sz = 0; var n = 0; for (var k = 0; k < Infantry; k++) { var m = _squads[k]; if (m.Band != q.Band || m.Able <= 0 || m.InCraft != 0) continue; sx += m.X * m.Able; sz += m.Z * m.Able; n += m.Able; } if (n > 0) { x = sx / n; z = sz / n; }
    }

    /// <summary>The free Billygoat that would be over x, z first, and in how many seconds; -1 and why none can.</summary>
    private int CoverPick(float x, float z, out float seconds, out string why)
    {
        var best = -1; seconds = float.MaxValue; var any = false; var wait = BayWait.None; for (var k = 0; k < _craft.Length; k++)
        {
            ref readonly var c = ref _craft[k]; if (c.Number == 0 || c.Kind != CraftKind.Billygoat || c.Hp <= 0 || Downed(c.Doing)) continue; any = true; if (_cover[k].On) continue; var a = CraftKindOf(c); var t = Dist(c.X, c.Z, x, z) / MathF.Max(1, WithEngines(c, a.Speed));
            if (Aloft(c)) { if (!CanTurnBack(k)) t += 2 * Dist(c.X, c.Z, _w!.Ship.X, _w.Ship.Z) / MathF.Max(1, a.Speed) + Cv.Reload; }
            else
            {
                var j = BayOf(k); if (j < 0 || _bays[j].State == BayState.Waiting && _bays[j].Wait is not (BayWait.None or BayWait.Hands) && !CoverFit(k)) { if (j >= 0) wait = _bays[j].Wait; continue; } // what it needs isn't there
                t += (CoverFit(k) ? 0 : ReadyIn(k)) + LeavesIn(k) + _d.Craft.Cruise / MathF.Max(1, _d.Craft.Climb);
            }
            if (t < seconds) { seconds = t; best = k; }
        }
        why = best >= 0 ? "" : wait != BayWait.None ? WaitWord(wait) : any ? CoverAllOut : CoverNone; return best;
    }

    /// <summary>It stands in its bay and can go: nothing is left to do to it, or what is left can't be had now and it has rounds enough.</summary>
    private bool CoverFit(int k)
    {
        ref readonly var c = ref _craft[k]; var j = BayOf(k); if (j < 0 || Aloft(c) || !InBay(c, _hangars[j / 2]) || !c.Coal || !Whole(c)) return false; ref readonly var y = ref _bays[j];
        return AllDone(k) || y.Job == BayJob.None && y.Wait is BayWait.Shells or BayWait.Rockets && c.Rounds >= EnoughRounds;
    }
    private int EnoughRounds => Math.Max(1, (int)(Cv.Rounds * Math.Clamp(Cv.Enough, 0.01f, 1)));

    /// <summary>On its way home it can turn round for a new circle at once: not hit, rounds and clinker left, its time not over, and not coming down already.</summary>
    private bool CanTurnBack(int k) { ref readonly var c = ref _craft[k]; return c.Home && Aloft(c) && c.EnginesOut == 0 && c.Breaks == 0 && c.Aim != CraftAim.Land && c.Rounds >= EnoughRounds && c.Boxes > 0 && _cover[k].Over < Cv.Over * Cv.TurnBack && c.Hp >= CraftKindOf(c).Health * _d.Craft.HurtHome; }

    private static void TurnsBack(ref CraftSlot c) { c.Home = false; c.Why = c.Wait = CraftWhy.None; c.Held = 0; c.Aim = CraftAim.Stay; }

    // ---- Stopped, moved

    /// <summary>The circle is over, wherever its Billygoat is, also while it is being filled: the player called it home (CraftDo; HomeCraft, right after, brings it), or nobody of its squad is left.</summary>
    private void CoverStops(int k, CraftWhy why = CraftWhy.Told)
    {
        if ((uint)k >= (uint)_cover.Length) return; ref var c = ref _craft[k]; ref var v = ref _cover[k]; if (!v.On) return; CoverEnds(ref v); var again = c.Why is CraftWhy.RocketBug or CraftWhy.Reload; /* that said it would come back */ if (Aloft(c)) { if (c.Home && again) c.Why = why; return; }
        if (GoesOut(c.Goes)) StaysHere(k, why); else { NoTask(ref c); if (why != CraftWhy.Told) c.Why = why; /* whatever stood there, or the circle would go without a word */ else if (again) c.Why = CraftWhy.None; }
    }
    /// <summary>It has no circle any more. How long it has been out, and where its door gunner is, stay.</summary>
    private static void CoverEnds(ref CoverSlot v) => v = new CoverSlot { Over = v.Over, DoorSide = v.DoorSide, DoorSwap = v.DoorSwap, DoorShots = v.DoorShots, DoorYaw = v.DoorYaw, DoorPitch = v.DoorPitch, Cool = v.Cool, Pause = v.Pause, FiredAt = v.FiredAt };

    /// <summary>CraftDo, move its circle: to o.X, o.Z, as wide as it is dragged. One without a circle: refused. It is for a place from then on. One that a Rocket bug drove off turns round at once if it still can.</summary>
    partial void CraftMoveCircle(int k, in Told o)
    {
        if ((uint)k >= (uint)_cover.Length || !_cover[k].On) return; var edge = _g.Half - 2; if (!float.IsFinite(o.X + o.Z) || MathF.Abs(o.X) > edge || MathF.Abs(o.Z) > edge) return; ref var v = ref _cover[k]; v.X = o.X; v.Z = o.Z; v.Round = CoverRound(o); v.Squad1 = v.Joined1 = 0; v.Gone = false; v.Dares = RingId(o.X, o.Z); v.Driven = _craft[k].Home; v.Mark1 = v.Door1 = v.Hard1 = 0; v.Faces = 0; if (CanTurnBack(k)) TurnsBack(ref _craft[k]);
    }

    // ---- Each tick

    partial void StepCovers()
    {
        if (_w is null) return; CraftHandEnds(); for (var k = 0; k < _craft.Length; k++)
        {
            ref var c = ref _craft[k]; if (c.Number == 0 || c.Kind != CraftKind.Billygoat) continue; ref var v = ref _cover[k]; if (c.Hp <= 0 || Downed(c.Doing)) { if (v.On) CoverEnds(ref v); v.Near = false; continue; } /* shot down: no circle is shown over its wreck */ if (v.On && !CoverFollows(k, ref v)) { CoverStops(k, CraftWhy.SquadGone); HomeCraft(k, CraftWhy.SquadGone); }
            if (!Aloft(c)) { c.Firing = false; v.Near = false; CoverWaits(k, ref c, ref v); continue; }
            v.Near = v.On && !c.Home && c.Doing != CraftDoing.Climbing && Dist(c.X, c.Z, v.X, v.Z) <= Cv.Reach; if (v.On && !c.Home) { v.Went = true; CoverFlies(k, ref c, ref v); } if (!c.Home) v.Driven = false; else if (!v.Driven) { v.Driven = true; if (c.Why == CraftWhy.RocketBug) v.Dares = 0; } // driven off: from now on it keeps out of that ring, unless the player orders it there again
            CoverGuns(k, ref c, ref v); if ((_tick + k) % ISimView.TicksPerSecond == 7) FanWind(c);
        }
    }

    /// <summary>The circle goes with its squad, smoothly, as the squad's middle does. Nobody of it on his feet: with the squad its men joined (a remnant leaves its wounded behind), else over its wounded. False: nobody is there any more.</summary>
    private bool CoverFollows(int k, ref CoverSlot v)
    {
        if (v.Squad1 == 0) return !v.Gone; var s = v.Squad1 - 1; var to = ThereOf(s, true); var up = to >= 0; if (!up && v.Joined1 > 0) to = ThereOf(v.Joined1 - 1, true); if (to < 0) to = ThereOf(s, false); if (to < 0 && v.Joined1 > 0) to = ThereOf(v.Joined1 - 1, false); if (to < 0) return false;
        if (to != s) { v.Squad1 = to + 1; v.Joined1 = 0; } else if (up && (_tick + k) % ISimView.TicksPerSecond == 11) v.Joined1 = 0; /* some of it split off: the circle stays with the rest */ SquadMiddle(_squads[to], ref v.X, ref v.Z); return true;
    }

    /// <summary>What the player is shown it does, while it is on its way there or over it. CraftSlot.Task says the same to whoever might give it something else to do.</summary>
    private static void CoverTask(ref CraftSlot c, in CoverSlot v)
    {
        c.Task = v.Squad1 > 0 ? CraftTask.CircleOver : CraftTask.CircleAt; c.TaskX = c.TaskToX = v.X; c.TaskZ = c.TaskToZ = v.Z; c.TaskReach = v.Round; c.TaskSquad1 = v.Squad1;
    }
    /// <summary>CraftOut: its circle is shown also while it flies home, is filled and comes back (its Task is empty then, so that it finds its bay), and its door gun as it points. Never to the bugs' eyes.</summary>
    private void CoverShown(int k, ref CraftView into)
    {
        ref readonly var v = ref _cover[k]; if (_craft[k].Kind != CraftKind.Billygoat) return; into = into with { DoorYaw = v.DoorYaw, DoorPitch = v.DoorPitch }; if (!v.On) return;
        into = into with { Task = v.Squad1 > 0 ? CraftTask.CircleOver : CraftTask.CircleAt, TaskX = v.X, TaskZ = v.Z, TaskToX = v.X, TaskToZ = v.Z, TaskReach = v.Round, TaskGroup = v.Squad1 == 0 ? -1 : _squads[v.Squad1 - 1] is { Band: >= 0 } q ? q.Band : v.Squad1 - 1 }; // squads joined as one go by their first
    }

    /// <summary>On the ground with a circle: on its way out it keeps its Task and learns where the circle has gone; in its bay, once a second, it leaves as soon as it is fit and no Rocket bug keeps it in.</summary>
    private void CoverWaits(int k, ref CraftSlot c, ref CoverSlot v)
    {
        var out1 = GoesOut(c.Goes); if (out1 && v.On) { CoverTask(ref c, v); if (CoverStand(v, out var at, out _)) { c.ThenX = at.X; c.ThenZ = at.Y; } return; } if (out1 || (_tick + k) % ISimView.TicksPerSecond != 3) return;
        var j = BayOf(k); if (j < 0 || !InBay(c, _hangars[j / 2])) return; v.Over = 0; v.Faces = 0; if (!v.On) return; if (v.Went && !BackByItself()) { CoverEnds(ref v); return; } if (CoverFit(k)) CoverLeaves(k, ref c, ref v);
    }
    private void CoverLeaves(int k, ref CraftSlot c, ref CoverSlot v)
    {
        if (!CoverStand(v, out var at, out _)) { c.Why = CraftWhy.RocketBug; return; } if (SendsOut(k, at.X, at.Y, true)) CoverTask(ref c, v);
    }

    /// <summary>In the air with a circle: there, round inside it, and home when its time is over or its gun is empty.</summary>
    private void CoverFlies(int k, ref CraftSlot c, ref CoverSlot v)
    {
        CoverTask(ref c, v); if (c.Aim == CraftAim.Land || c.Doing == CraftDoing.Climbing || c.Breaks > 0) { v.Faces = 0; return; } if (v.Near) v.Over += Dt;
        if (v.Over >= Cv.Over || c.Rounds <= 0) { v.Faces = 0; HomeCraft(k, CraftWhy.Reload); return; } if (!CoverStand(v, out var at, out var round)) { v.Faces = 0; HomeCraft(k, CraftWhy.RocketBug); return; }
        if (v.Faces > 0) return; /* it hangs still, nose to an armoured bug (CoverGuns) */ if (Dist(c.X, c.Z, at.X, at.Y) > round + Cv.Joins) { if (c.Aim != CraftAim.Go) SendCraft(k, at.X, at.Y); else { c.AimX = at.X; c.AimZ = at.Y; } return; }
        if (c.Aim != CraftAim.Circle) CircleCraft(k, at.X, at.Y, round, CraftKindOf(c).High); else { c.AimX = at.X; c.AimZ = at.Y; c.Round = round; }
    }

    // ---- Known Rocket bugs

    /// <summary>The Id of the known Rocket bug in whose ring x, z lies, 0 none: the player puts a circle there knowing it.</summary>
    private int RingId(float x, float z) => RingAt(x, z) is var m and >= 0 ? _rocketMarks[m].Id : 0;

    /// <summary>How far from a known ring the middle of its rounds must lie: the rounds themselves outside it, and no nearer than the way there keeps (RingAhead leaves out a ring with the goal within its margin, and would fly through it).</summary>
    private float Beside(float round) => MathF.Max(round, Ck.Margin) + PastIt;

    /// <summary>Where it flies its rounds, and how wide: the middle of its circle; with a known ring over that, beside the ring, if the middle is within its gun's reach from all round there. False: it isn't, it can't go.</summary>
    private bool CoverStand(in CoverSlot v, out Vector2 at, out float round)
    {
        round = MathF.Max(MathF.Max(1, Cv.RoundLeast), v.Round * Math.Clamp(Cv.Orbit, 0.1f, 1)); at = new(v.X, v.Z); var m = RingAt(at.X, at.Y, Beside(round)); if (m < 0 || _rocketMarks[m].Id == v.Dares) return true; var bug = new Vector2(_rocketMarks[m].X, _rocketMarks[m].Z); var way = at - bug; var d = way.Length();
        if (d < 1) { way = new Vector2(_w!.Ship.X, _w.Ship.Z) - bug; d = MathF.Max(1, way.Length()); } var stand = bug + way / d * (Sn.Reach + Beside(round) + 2 * PastIt); var edge = _g.Half - Cv.Edge;
        if (Vector2.Distance(stand, at) + round > Cv.Reach || MathF.Abs(stand.X) > edge || MathF.Abs(stand.Y) > edge || RingAt(stand.X, stand.Y, Beside(round)) >= 0) return false; at = stand; return true;
    }
}
