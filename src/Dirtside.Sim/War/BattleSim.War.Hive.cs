using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// The Hive: what it digs, grows and wants. It speaks to its households only through orders they obey anywhere on the map (GiveHouse: Move, Attack, Back). TRACK "hive" OWNS THIS FILE AND MAY SPLIT IT.
// Here: waking, the link and going wild, its thoughts, and the hooks the joint calls. Growing, places, workers and the dead: .HiveGrow.cs. Its eyes and its war: .HiveWar.cs. Its memory: HiveState.cs.
// Every second (StepHive, one thread): count, link, grow, work; every two: what its bodies see; every hive.think seconds, once awake: its war. Every tick: the orders it decided that are due (HiveHand).
public sealed partial class BattleSim
{
    private readonly HiveMind _hive = new();

    /// <summary>One of ours hurt one of this household. They answer at once, whoever they are. One thread.</summary>
    private void Stung(Household h, int by)
    {
        // v0.1.1 (A6): a watcher shot at runs home and wakes nothing; a colony's nest wakes its colony only; the Hive's own (or one no place owns) turns the Hive to war.
        var m = _hive; var k = (uint)h.I < (uint)m.PlaceOf.Length ? m.PlaceOf[h.I] : -1; if (k >= 0 && m.Doing[h.I] == HiveMind.Watching && _w!.WokenAt < 0) { h.StungAt = _tick; if (!SwarmLeaves(h)) GoHome(h, true); return; }
        if (_tick - h.StungAt > 30 * ISimView.TicksPerSecond) BugsLost(); // v0.2.1: in a war played as the bugs, fast time stops when a nest is stung (once in half a minute)
        if (!h.Awake) { h.Awake = true; h.AbleThen = h.Fighters; } h.StungAt = _tick; if (h.I < m.Deep.Length) m.Deep[h.I] = false; if ((k > 0 || PersonBugs && k == 0) && (uint)k < (uint)m.Places.Count) WakePlace(k, h.X, h.Z); else Turn(1, h.X, h.Z); if ((uint)by >= (uint)_b.Length || m.PlaceOf.Length == 0) return;
        // Where that came from: one who hurt it from within hive.hear is found there; from further off it knows only the way it came (a mark hive.hear metres along it), as a player sees an alert.
        ref var o = ref _b[by]; var hear = _d.Hive.Hear; float dx = o.X - h.X, dz = o.Z - h.Z, d = MathF.Sqrt(dx * dx + dz * dz); var near = d < hear; float ax = o.X, az = o.Z; if (!near && d > 0) { ax = h.X + dx / d * hear; az = h.Z + dz / d * hear; FarStung(h, ax, az, MathF.Atan2(dx, dz)); /* v0.3.3 (contract; v033-bomber): the mark and the way the shot came (never where the gun is) */ }
        var p = HomePlace(h); if (p is not null && (ax - p.X) * (ax - p.X) + (az - p.Z) * (az - p.Z) < _d.Hive.Guard * _d.Hive.Guard) { p.ThreatAt = _tick; p.ThreatX = ax; p.ThreatZ = az; } Spotted(ax, az, 1, false, StampOf(h)); if (o.Role != Role.Crew) RecordReach(ax, az, d); // how far our firing line reaches from there (Build 4: where its tunnels come up). Not the guns' crews: shells from kilometres back would leave no ground "outside our reach"
        if (near && _hive.Doing[h.I] is HiveMind.Home or HiveMind.Scouting or HiveMind.Patrolling or HiveMind.Answering /* v0.3.2 (v032-bugs): a patrol or an answer shot at from near turns on who shot it */ && h.Plan != Plan.Attack && !_hive.Wild[h.I] && !SwarmLeaves(h)) { DecideHere(h, new Told(OrderKind.Attack, 0, o.X, o.Z)); h.Because = Why.Stung; } // its answer waits hive.delay (v0.1.2: its own, no messenger)
        else if (near && PersonBugs && HeldByPlayer(h.I)) HeldStung(h, o.X, o.Z); // v0.3.9 (v039-hive, T17): a nest under the bug player's order answers too, then goes back to it (BattleSim.War.BugHand.cs)
    }

    /// <summary>The Hive turns to war (v0.1.1: by the three rules of the opening, BattleSim.War.HiveOpen.cs). From here on it is war for good.</summary>
    private void Woken(float x, float z) { var w = _w!; if (w.WokenAt >= 0) return; w.WokenAt = _tick; Lost(); Think("Waking every nest", x, z); }

    [Save.Made("when the bug player's places next look to their defence: at once after a load")] private int _personDefendAt;

    private void StepHive()
    {
        var w = _w!; if (_hive.PlaceOf.Length == 0) BeginHive();
        var second = _tick % 20;
        if (second == 3) { CountHive(); LinkHive(); }
        else if (second == 9) { GrowHive(); StepGrowths(); } // v0.3.3 (contract; v033-ages): the Hive's works (BattleSim.V033.cs)
        else if (second == 14) FlightHive(); // v0.3.3 (contract; v033-bomber): raising flights, raids, the trade (BattleSim.V033.cs)
        else if (second == 15) { WorkHive(); MasonsHive(); HealCraters(); } // v0.1.1: builders (BattleSim.War.HiveOpen.cs). v0.3.5 (contract; v035-bugs, C16): then Masons heal craters (BattleSim.V035.cs)
        else if (second == 1) Opening(); // v0.1.1: how the war opens (BattleSim.War.HiveOpen.cs)
        else if (second == 17) WildHive();
        else if (second == 11) { MarkBodies(); if (_tick % 100 == 11) Lessons(); } // the owner's rule on bodies, and what it learns (BattleSim.War.HiveLearn.cs)
        else if (second == 5) StepTunnels(); // its tunnels and bug holes (BattleSim.War.HiveDig.cs)
        else if (second == 13) StepHive034(); // v0.3.4 (contract; v034-hive): housing room, the computer Hive's warrens, Cisterns and Listening floors, Biters stripping, husks fading (both hands)
        else if (second == 19) StepRegroup(); // v0.3.1 (contract; v031-regroup): weak households regroup (BattleSim.War.Regroup.cs)
        else if (second == 6) HeldBack(); // v0.3.9 (v039-hive, T17): nests that answered a sting go back to the bug player's order (BattleSim.War.BugHand.cs)
        else if (second == 8) { if (PersonBugs && _tick >= _personDefendAt) { _personDefendAt = _tick + (int)(MathF.Max(1, _d.Hive.Think) * ISimView.TicksPerSecond); Defend(); } } // v0.3.9 (v039-hive, T18): the bug player's places defend themselves, at the computer Hive's rate (BattleSim.War.HiveWar.cs)
        else if (second == 7) { StepMessengers(); StepJoins(); StepSummons(); } // v0.1.2 (bugs W1): Psybugs carry news and orders (BattleSim.War.HiveMail.cs); v0.2.1: new Psybugs walk to their nests (BattleSim.War.BugHand.cs)
        if (_tick % 40 == 13) { NestSpread(); HiveEyes(); HiveFinds(); }
        FlushHand(); StepPairs(); StepAnswers(); /* v0.3.2 (v032-bugs, G05): a summons' answer going under and coming up (BattleSim.War.Summon.cs) */ StepLychs(); /* v0.3.3 (contract; v033-pit): the Lychs (BattleSim.V033.cs) */ Listen(); // v0.1.1: the Listening Posts' red dots (BattleSim.War.Listen.cs)
        if (w.WokenAt >= 0 && !PersonBugs && _hive.AwakeAll < 0 && (_tick - w.WokenAt) * Dt >= _d.Hive.Wake) /* v0.2.1: never in a war played as the bugs: each nest sleeps at home until it is used */ { _hive.AwakeAll = _tick; Think("All of it is awake now, for good", w.Hive.X, w.Hive.Z); }
        if (_hive.AwakeAll >= 0 && second == 3) foreach (var h in _houses) if (h.Used > 0 && h.Able > 0) h.Awake = true; // and nests born later are awake too
        if (w.WokenAt >= 0 && !HiveMinded && _tick >= _hive.ThinkAt) { _hive.ThinkAt = _tick + (int)(MathF.Max(1, _d.Hive.Think) * ISimView.TicksPerSecond); MakeWar(); }
    }

    // ---- The link. Inside any circle a bug is linked to the whole hive: 2 km round the Hive, a psy tower's reach, a little round a Psybug. Outside every circle: they waver, turn back, and go wild.

    private readonly float[] _towerX = new float[256], _towerZ = new float[256], _towerR = new float[256]; private int _towerN;

    private bool Linked(Household h, bool hop = true)
    {
        var w = _w!; if (w.Hive.Ruin) return false; float dx = h.X - w.Hive.X, dz = h.Z - w.Hive.Z, l = _d.Hive.Link; if (dx * dx + dz * dz < l * l) return true;
        for (var k = 0; k < _towerN; k++) { dx = h.X - _towerX[k]; dz = h.Z - _towerZ[k]; if (dx * dx + dz * dz < _towerR[k] * _towerR[k]) return true; }
        if (HomeBeadles(h) > 0 && _d.Hive.LinkPsybug > 0) return true; // its Psybugs walk with it and carry the link (v0.1.2: not those out running)
        var linked = hop && RegroupOf(h.I) is var t and >= 0 && t < _houses.Length && Linked(_houses[t], false); // v0.3.1 (v031-regroup): those of a weak household still to follow are linked while the one they join is (one hop)
        if (!linked) { HillLinked(h, ref linked); if (!linked) FlightLinked(h, ref linked); } return linked; // v0.3.3 (contract): a Verger's own circle (v033-hill); a flight on its errand (v033-bomber)
    }

    private void Towers() { _towerN = 0; foreach (var s in _w!.Buildings) if (s.Side == Side.Bugs && s.Stands && KindOf(s).Does == Purpose.Tower && _towerN < _towerX.Length) { _towerX[_towerN] = s.X; _towerZ[_towerN] = s.Z; _towerR[_towerN++] = KindOf(s).Reach; } }

    /// <summary>Once a second: who is linked. The cut off waver for hive.waver seconds, turning back towards the last circle; then they are wild. A link calms them again.</summary>
    private void LinkHive()
    {
        var w = _w!; Towers(); var fallen = w.Hive.Ruin; foreach (var h in _houses)
        {
            if (h.Used == 0 || h.Able == 0 || _hive.PlaceOf[h.I] < 0) continue; var i = h.I; if (Linked(h)) { if (_hive.Wild[i]) { _hive.Wild[i] = false; Think("A wild nest is linked again and calms", h.X, h.Z); GoHome(h, true); } _hive.Cut[i] = -1; continue; }
            if (_hive.Wild[i]) continue; if (_hive.Cut[i] < 0) { _hive.Cut[i] = _tick; h.Because = Why.LinkCut; if (!fallen && !(_hive.Now?.Nests.Contains(i) ?? false)) { var (x, z) = NearestCircle(h.X, h.Z); DecideHere(h, new Told(OrderKind.Move, 0, x, z)); } } // v0.1.2 (the owner): a party whose Psybugs are dead keeps its last order, then goes wild
            if (fallen || (_tick - _hive.Cut[i]) * Dt >= _d.Hive.Waver) { _hive.Wild[i] = true; h.Because = Why.GoneWild; if (i < _hive.Held.Length) _hive.Held[i] = false; h.Awake = true; LeaveAttack(h.I); _hive.Doing[i] = HiveMind.Home; if (!fallen) Think("A nest lost every link and has gone wild", h.X, h.Z); }
        }
        if (fallen && !_hive.FallSaid) { _hive.FallSaid = true; Think("The Hive has fallen. Every link is gone: what is left runs wild", w.Hive.X, w.Hive.Z); }
    }

    private (float, float) NearestCircle(float x, float z)
    {
        var w = _w!; float bx = w.Hive.X, bz = w.Hive.Z, bd = (x - bx) * (x - bx) + (z - bz) * (z - bz); for (var k = 0; k < _towerN; k++) { var d = (x - _towerX[k]) * (x - _towerX[k]) + (z - _towerZ[k]) * (z - _towerZ[k]); if (d < bd) { bd = d; bx = _towerX[k]; bz = _towerZ[k]; } } return (bx, bz);
    }

    /// <summary>Gone wild: no link holds it. It fights any bug of another nest it meets (BattleSim.Bugs.cs, Sense). Any thread, reads only.</summary>
    private bool Wild(Household h) => (uint)h.I < (uint)_hive.Wild.Length && _hive.Wild[h.I];

    /// <summary>Every five seconds: wild nests go for whatever of ours is nearest within hive.eyes, else the nearest other nest, or anywhere. Nobody looks after anything; loads are dropped. One thread.</summary>
    private void WildHive()
    {
        if ((_tick / 20) % 5 != 0 || On(CheatKind.CommandBugs)) return; foreach (var h in _houses)
        {
            if (h.Used == 0 || h.Able == 0 || !_hive.Wild[h.I] || FlightHouse(h) /* v0.3.3 (v033-bomber): a wild flight lands and stays where it is */) continue; var best = -1; var bd = _d.Hive.Eyes * _d.Hive.Eyes; for (var i = 0; i < FirstBug; i++) { ref var b = ref _b[i]; if (!b.Able) continue; var d = (b.X - h.X) * (b.X - h.X) + (b.Z - h.Z) * (b.Z - h.Z); if (d < bd) { bd = d; best = i; } }
            if (best < 0) for (var o = 0; o < _houses.Length; o++) { var e = _houses[o]; if (e == h || e.Used == 0 || e.Able == 0) continue; var d = (e.X - h.X) * (e.X - h.X) + (e.Z - h.Z) * (e.Z - h.Z); if (d < bd) { bd = d; best = e.First; for (var i = e.First; i < e.First + e.Count; i++) if (_b[i].Able) { best = i; break; } } } // no people near: the nearest other nest, wild or not
            float x, z; if (best >= 0) { x = _b[best].X; z = _b[best].Z; } else { var a = _dice.Range(0, MathF.Tau); x = h.X + 250 * MathF.Cos(a); z = h.Z + 250 * MathF.Sin(a); }
            var edge = _g.Half - 50; for (var i = h.First; i < h.First + h.Count; i++) { ref var b = ref _b[i]; if (b.Act == Act.Dead) continue; b.Load = 0; b.Many = 0; ref var t = ref _task[i]; if (t.Duty is Duty.Fetch or Duty.Carry) { t.Duty = Duty.Attack; t.Other = -1; } }
            GiveHouse(h, new Told(OrderKind.Attack, 0, Math.Clamp(x, -edge, edge), Math.Clamp(z, -edge, edge)));
        }
    }

    // ---- Thoughts: for the developer panel (F12), plain words with a place, newest first. They tell what our side can't know.

    private void Think(string words, float x, float z) { var m = _hive; m.Thoughts[m.ThoughtN++ % m.Thoughts.Length] = new Thought(_tick, words, x, z); }
    public int CopyThoughts(Span<Thought> into) { var m = _hive; var n = Math.Min(Math.Min(m.ThoughtN, m.Thoughts.Length), into.Length); for (var k = 0; k < n; k++) into[k] = m.Thoughts[(m.ThoughtN - 1 - k) % m.Thoughts.Length]; return n; }

    public int CopyLinks(Span<LinkNow> into) { if (_w is not { } w) return 0; var n = 0; foreach (var s in w.Buildings) { if (n == into.Length) break; if (s.Side != Side.Bugs || (Viewer == Side.Bugs ? !s.Stands : !StandsSeen(s) || !s.Known && !ShowAllNow)) continue; /* Build 5 (fog): as last seen; v0.2.1: the bugs' own player knows its own circles as they are */ var d = KindOf(s); if (d.Does is Purpose.Headquarters or Purpose.Tower) into[n++] = new LinkNow(s.Number, s.X, s.Z, d.Does == Purpose.Tower ? d.Reach : _d.Hive.Link); } return n; }

    /// <summary>Which way a waiting household looks: away from its home, the way trouble comes from.</summary>
    private Vector3 Facing(Household h) { if (WatchFacing(h, out var at)) return at; /* v0.1.1: a watcher looks at us */ var p = HomePlace(h); var w = _w!; float x = p?.X ?? w.Hive.X, z = p?.Z ?? w.Hive.Z, dx = h.X - x, dz = h.Z - z; if (dx * dx + dz * dz < 1) dx = 1; return new(h.X + dx * 4, 0, h.Z + dz * 4); }
    /// <summary>Where a household goes that is called back: home, to its own spot at its own place.</summary>
    private void RetreatWar(Household h) { var (x, z) = HomeSpot(h); h.GoX = x; h.GoZ = z; NewGoal(h, _g.CellAt(h.GoX, h.GoZ)); }

    /// <summary>v0.3.1 (v031-bugmove, 03 B.4): where a household that falls back inside its attack gathers: about tactics bugs.will.rallyBack metres back from its middle, away from the aim,
    /// scored as the battle's Retreat scores its squares (distance, seen by guns it knows of, where its own died), reading the Hive's danger maps for its heat. Any thread: reads only.</summary>
    private (float, float) RallySpot(Household h)
    {
        var back = MathF.Max(20, (_d.Bugs.Will ?? NoWill).RallyBack); float ax = h.X - h.GoX, az = h.Z - h.GoZ, al = MathF.Max(1, MathF.Sqrt(ax * ax + az * az)); ax /= al; az /= al; var edge = _g.Half - 30;
        float bx = Math.Clamp(h.X + ax * back, -edge, edge), bz = Math.Clamp(h.Z + az * back, -edge, edge), bs = float.MaxValue;
        for (var j = 0; j < 12; j++)
        {
            var off = (j - 5.5f) / 5.5f; var r = back * (j % 2 == 0 ? 1 : 0.75f); float ux = ax, uz = az; Rot(ref ux, ref uz, off); float x = Math.Clamp(h.X + ux * r, -edge, edge), z = Math.Clamp(h.Z + uz * r, -edge, edge);
            if (_g.Stuck(x, z) || _g.Water(x, z) > 0.6f) continue; var score = MathF.Abs(off) * 20 + MathF.Abs(r - back) * 0.1f + Exposed(h, _g.Seen(x, z)) * 30 + DangerAt(h, x, z) * 40;
            if (score < bs) { bs = score; bx = x; bz = z; }
        }
        return (bx, bz);
    }
}
