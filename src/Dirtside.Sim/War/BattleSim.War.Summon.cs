using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.2 (v032-bugs, G05; E:/Dirtside-data/v032-prep/plan-v032-bugs.md 1): the Psybug's summons, the bug's call you can stop. A Psybug of a patrol that sees our men stops dead and
// rears up: comb fanned, feelers raised and quivering (Act.Summon). Nothing glows, nothing sounds, nothing is marked: the shape says it.
// - Kill it within summon.seconds and nothing comes (its household is shocked by its death as before).
// - Not killed, it is heard: the nearest household at rest within summon.reach answers from the colony's own stock (paid summon.food for the dig-up; nothing comes from nothing).
//   Its bodies run into their own burrow mouth and are underground (away, not dead: Inside, as a tunnel's), travelling at summon.speed through the colony's deep ways.
// - When the first is under the spot the ground heaves (summon.warn s) summon.near m from the Psybug, never within summon.clear of a man it saw (with the lesson "beneath": under one).
//   A bug hole stands there at once and can be shot, shelled, blown or filled: blown in, tunnel.crushed of those below die and the rest turn back; filled, they all turn back.
// - Otherwise the hole breaks open and they come up one after another (summon.pour a second) and go for the men the Psybug saw. The hole stays (a lone hole).
// - After the fight (no men seen for summon.calm s) the answer walks home over the ground (BattleSim.War.Patrol.cs Patrols).
// It carries no news: what the patrol saw still travels home on foot (BattleSim.War.HiveMail.cs). Every computer decision passes the Hive's seat; the bug player's summons doesn't.
// One thread: StepSummons once a second, StepAnswers every tick (only while one is under way). The bodies' own steps (SummonErrand): any thread, write only themselves.
// Nothing here allocates while it runs but the thoughts of rare events.
public sealed partial class BattleSim
{
    private static readonly BattleData.SummonData NoSummon = new();
    private BattleData.SummonData Smd => _d.Hive.Summon ?? NoSummon;

    /// <summary>By body: the tick a body underground for a summons may come up (at the spot, or back at its burrow). Sized lazily (SizePatrols).</summary>
    private int[] _upAt = [];

    private static int SummonTicks(float seconds) => (int)MathF.Round(MathF.Max(0, seconds) * ISimView.TicksPerSecond);

    // ---- Who may summon, who answers.

    /// <summary>Summons under way now.</summary>
    private int SummonsActive() { var n = 0; foreach (ref readonly var s in _hive.Summons.AsSpan()) if (s.State != Summon.None) n++; return n; }
    /// <summary>The summons a household's Psybug is making now (waiting for the seat or calling), or -1.</summary>
    private int SummonBy(int nest) { var m = _hive; for (var k = 0; k < HiveMind.SummonsMost; k++) if (m.Summons[k].State is Summon.Waiting or Summon.Calling && m.Summons[k].Nest == nest) return k; return -1; }
    /// <summary>The summons a household answers now (running in, underground or coming up), or -1.</summary>
    private int SummonOf(int nest) { var m = _hive; for (var k = 0; k < HiveMind.SummonsMost; k++) if (m.Summons[k].State >= Summon.Going && m.Summons[k].Answer == nest) return k; return -1; }

    /// <summary>Whether a household may summon now, and which Psybug of it (able, not riding, on no errand, not coming up). Why: the bug words' key when it may not.</summary>
    private bool CanSummon(Household h, out int psybug, out string why)
    {
        psybug = -1; why = ""; var m = _hive; var sd = Smd; SizePatrols();
        if (h.Used == 0 || h.Able == 0 || (uint)h.I >= (uint)m.PlaceOf.Length || m.PlaceOf[h.I] < 0) { why = "busy"; return false; } if (Wild(h)) { why = "wild"; return false; }
        if (SummonBy(h.I) >= 0 || SummonOf(h.I) >= 0) { why = "busy"; return false; }
        if (_tick - m.SummonedAt[h.I] < SummonTicks(sd.Again)) { why = "soon"; return false; }
        if (SummonsActive() >= Math.Min(Math.Max(0, sd.Most), HiveMind.SummonsMost)) { why = "busy"; return false; }
        for (var i = h.First; i < h.First + h.Used; i++) { ref readonly var b = ref _b[i]; if (b.Role == Role.Beadle && b.Able && !b.Riding && b.Climb <= 0 && b.Where != WhereIs.Room && Errand(i) == ErrandNone) { psybug = i; return true; } }
        why = "nobeadle"; return false;
    }

    /// <summary>A Psybug of this household begins to summon, facing the men it saw (menX, menZ). The computer's waits the Hive's seat first; the person's begins at once.</summary>
    private bool StartSummon(Household h, int psybug, float menX, float menZ, bool player)
    {
        var m = _hive; var slot = -1; for (var k = 0; k < HiveMind.SummonsMost; k++) if (m.Summons[k].State == Summon.None) { slot = k; break; } if (slot < 0) return false;
        ref readonly var b = ref _b[psybug]; m.SummonedAt[h.I] = _tick;
        m.Summons[slot] = new Summon { State = Summon.Waiting, Player = player, Caller = psybug, CallerId = b.Id, Nest = h.I, Answer = -1, AnswerId = -1, Place = -1, Since = _tick, Due = _tick + (player ? 0 : DelayTicks), FirstUnder = -1, Hole = -1, HoleSlot = -1, MenX = menX, MenZ = menZ, CallerX = b.X, CallerZ = b.Z };
        if (player) BeginCall(ref m.Summons[slot]); return true;
    }

    /// <summary>The Psybug stops dead and rears up: from now on it stands summoning (its own step: SummonErrand) until it is killed, heard, or nobody comes.</summary>
    private void BeginCall(ref Summon s)
    {
        ref var b = ref _b[s.Caller]; if (b.Carries >= 0) Put(s.Caller); if (b.InTrench) { b.InTrench = false; b.Node = -1; } b.Threat = -1; _errand[s.Caller] = ErrandSummon; ref var t = ref _task[s.Caller]; t.Duty = Duty.Rest; t.Other = -1;
        s.State = Summon.Calling; s.Since = _tick; s.Due = _tick + SummonTicks(Smd.Seconds); s.CallerX = b.X; s.CallerZ = b.Z; if ((uint)s.Nest < (uint)_hive.Deep.Length) _hive.Deep[s.Nest] = false;
        Think("A Psybug rears up and summons its colony", b.X, b.Z);
    }

    private bool CallerOk(in Summon s) => (uint)s.Caller < (uint)_b.Length && _b[s.Caller].Id == s.CallerId && _b[s.Caller].Able && (uint)s.Nest < (uint)_houses.Length && !Wild(_houses[s.Nest]);

    /// <summary>The Psybug is its household's again (killed, heard, or nobody came).</summary>
    private void EndCall(in Summon s)
    {
        if ((uint)s.Caller >= (uint)_b.Length || _b[s.Caller].Id != s.CallerId || Errand(s.Caller) != ErrandSummon) return; _errand[s.Caller] = ErrandNone; ref var b = ref _b[s.Caller]; if (b.Act == Act.Summon) Do(ref b, Act.Idle);
    }

    /// <summary>The household that answers a summons at (x, z): of the Hive's households at rest (not the caller's own, not wild, not attacking or falling back, not regrouping, in no tunnel,
    /// no patrol), with at least summon.least bugs, whose place stands and has not answered within summon.every, whose burrow is within summon.reach: the nearest. The computer's: the Hive's own
    /// place only once the Hive has turned, never a household the person commands. The person's: never one of theirs they have put somewhere (held). False: nobody.</summary>
    private bool AnswerFor(float x, float z, int callerNest, bool player, out int nest)
    {
        var m = _hive; var sd = Smd; nest = -1; var bd = MathF.Max(0, sd.Reach); bd *= bd; var every = SummonTicks(sd.Every); var least = Math.Max(1, sd.Least);
        foreach (var h in _houses)
        {
            var i = h.I; if (h.Used == 0 || h.Able < least || i == callerNest || (uint)i >= (uint)m.PlaceOf.Length || Wild(h)) continue; var k = m.PlaceOf[i]; if ((uint)k >= (uint)m.Places.Count) continue;
            if (m.Doing[i] != HiveMind.Home || h.Plan is Plan.Attack or Plan.Back || RegroupOf(i) >= 0 || InTunnel(i) > 0 || i < m.RouteN.Length && m.RouteN[i] > 0 || PatrolHouse(h) || KeptOut(h) /* v0.3.3 (contract): a flight or a Verger household is never picked for this (KeptOut) */ || SummonOf(i) >= 0) continue;
            var p = m.Places[k]; if (p.State != HivePlace.Standing || k > 0 && p.Den is not { Stands: true } || _tick - p.AnsweredAt < every) continue;
            if (player) { if (i < m.Held.Length && m.Held[i]) continue; } else if (k == 0 && _w!.WokenAt < 0 || SwarmLeaves(h)) continue;
            var d = (h.HomeX - x) * (h.HomeX - x) + (h.HomeZ - z) * (h.HomeZ - z); if (d < bd) { bd = d; nest = i; }
        }
        return nest >= 0;
    }

    /// <summary>Where the ground opens for a summons: summon.near m from the Psybug on the side away from the men, off water and stuck ground, never within summon.clear of a man of ours.
    /// With the lesson "beneath", by tunnel.underChance: right under the nearest man (Under).</summary>
    private (float X, float Z, bool Under) SummonSpot(float cx, float cz, float mx, float mz)
    {
        var sd = Smd; var edge = _g.Half - 30;
        if (Knows(Lesson.Beneath) && _dice.Chance(Math.Clamp(Td.UnderChance, 0, 1)) && Footsteps(mx, mz, MathF.Max(1, sd.See), out var ux, out var uz)) return (Math.Clamp(ux, -edge, edge), Math.Clamp(uz, -edge, edge), true);
        float dx = cx - mx, dz = cz - mz, d = MathF.Sqrt(dx * dx + dz * dz); if (d < 1) { dx = 1; dz = 0; d = 1; } dx /= d; dz /= d; var near = MathF.Max(5, sd.Near); var clear = MathF.Max(0, sd.Clear);
        for (var n = 0; n < 11; n++)
        {
            var turn = (n % 2 == 0 ? 1 : -1) * ((n + 1) / 2) * 0.45f; float ox = dx, oz = dz; Rot(ref ox, ref oz, turn); float x = Math.Clamp(cx + ox * near, -edge, edge), z = Math.Clamp(cz + oz * near, -edge, edge);
            if (_g.Stuck(x, z) || _g.Water(x, z) > 0.6f || clear > 0 && Footsteps(x, z, clear, out _, out _)) continue; return (x, z, false);
        }
        return (Math.Clamp(cx + dx * near, -edge, edge), Math.Clamp(cz + dz * near, -edge, edge), false);
    }

    // ---- Once a second (StepHive).

    private void StepSummons()
    {
        var m = _hive; if (m.PlaceOf.Length == 0) return; SizePatrols(); var sd = Smd;
        for (var k = 0; k < HiveMind.SummonsMost; k++)
        {
            ref var s = ref m.Summons[k];
            switch (s.State)
            {
                case Summon.Waiting:
                    if (!CallerOk(s) || !s.Player && On(CheatKind.CommandBugs)) { s = default; continue; } // "Command the bugs too": the person has the bugs now, the computer's summons is dropped
                    if (_tick >= s.Due && (s.Player || SeatLand())) BeginCall(ref s); continue;
                case Summon.Calling:
                    if (!CallerOk(s) || Errand(s.Caller) != ErrandSummon) { Think("A Psybug was killed summoning: nothing comes", s.CallerX, s.CallerZ); EndCall(s); s = default; continue; }
                    if (!s.Player && On(CheatKind.CommandBugs)) { Think("The person has the bugs: the Psybug stops summoning", s.CallerX, s.CallerZ); EndCall(s); s = default; continue; } // its Psybug is the person's to move
                    if (_tick < s.Due || !s.Player && !SeatLand()) continue; // the computer's waits for its hand: the Psybug goes on summoning, still in the open
                    Heard(ref s); continue;
                case Summon.Going: Under(ref s); break;
                case Summon.Heaving: HeaveUp(ref s); break;
            }
            if (s.State is Summon.Going or Summon.Heaving or Summon.Pouring && _tick - s.HeardAt > SummonTicks(sd.Late)) Late(s); // bodies still running in (a mouth blocked, a crowd) give up and stay home
        }
    }

    /// <summary>Bodies of the answer still running into their burrow after summon.late stay home.</summary>
    private void Late(in Summon s)
    {
        if ((uint)s.Answer >= (uint)_houses.Length) return; var h = _houses[s.Answer]; for (var i = h.First; i < h.First + h.Used; i++) if (_errand[i] == ErrandDown) { _errand[i] = ErrandNone; ref var b = ref _b[i]; if (b.Act == Act.Run) Do(ref b, Act.Idle); }
    }

    /// <summary>The summons is heard: the answer is chosen and paid, its bodies run into their burrow. Nobody near enough, or not food enough: nothing comes.</summary>
    private void Heard(ref Summon s)
    {
        var m = _hive; var sd = Smd; EndCall(s);
        if (!AnswerFor(s.CallerX, s.CallerZ, s.Nest, s.Player, out var a)) { Think("A Psybug summoned, but no household at rest is near enough: nothing comes", s.CallerX, s.CallerZ); s = default; return; }
        var h = _houses[a]; var free = 0; for (var i = h.First; i < h.First + h.Used; i++) if (FreeToAnswer(i)) free++;
        if (free == 0) { Think("A Psybug summoned, but nobody of the household at rest is free to go: nothing comes", s.CallerX, s.CallerZ); s = default; return; } // counted before the food is paid
        var food = Math.Max(0, sd.Food); if (food > 0 && !Pay(Side.Bugs, new Cost(0, 0, 0, food))) { Think("A Psybug summoned, but there is not food enough to dig them up: nothing comes", s.CallerX, s.CallerZ); s = default; return; }
        var k = m.PlaceOf[a]; var (x, z, under) = SummonSpot(s.CallerX, s.CallerZ, s.MenX, s.MenZ);
        s.Paid = food; s.Answer = a; s.AnswerId = _b[h.First].Id; s.Place = k; s.FromX = h.HomeX; s.FromZ = h.HomeZ; s.X = x; s.Z = z; s.Under = under; s.FirstUnder = -1; s.State = Summon.Going; s.Since = s.HeardAt = _tick; s.Ordered = false;
        var far = MathF.Sqrt((x - s.FromX) * (x - s.FromX) + (z - s.FromZ) * (z - s.FromZ)); s.Travel = (int)MathF.Round(far / MathF.Max(1, sd.Speed) * ISimView.TicksPerSecond);
        SetDoing(a, HiveMind.Answering); if (!h.Awake) { h.Awake = true; h.AbleThen = h.Fighters; } m.Deep[a] = false; m.Seat.Forget(a); EndRoute(a, false); LeaveAttack(a); m.Places[k].AnsweredAt = _tick; m.SawAt[a] = _tick;
        if (s.Player && a < m.Held.Length) m.Held[a] = true; // the person's answer stays theirs: the swarm's reflexes leave it be
        var n = 0; for (var i = h.First; i < h.First + h.Used; i++) { if (!FreeToAnswer(i)) continue; _errand[i] = ErrandDown; n++; }
        Think($"A Psybug's summons is heard: a household of {n} runs into its burrow, {far:F0} m from where it is wanted ({food} food)", s.FromX, s.FromZ);
    }

    /// <summary>A body of the answer that may go: able, not riding, not in a room, not climbing, on no errand.</summary>
    private bool FreeToAnswer(int i) { ref readonly var b = ref _b[i]; return b.Able && !b.Riding && b.Where != WhereIs.Room && b.Act != Act.Climb && Errand(i) == ErrandNone; }

    /// <summary>Going: once the first of them has travelled under the spot, the ground heaves there and the hole stands (it can be shot, shelled, blown or filled). Nobody went under in
    /// summon.late: given up.</summary>
    private void Under(ref Summon s)
    {
        var m = _hive; var sd = Smd; if (!AnswerOk(s)) { s = default; return; }
        if (s.FirstUnder < 0) { if (_tick - s.HeardAt > SummonTicks(sd.Late)) { Late(s); if (s.Paid > 0) PayBack(Side.Bugs, new Cost(0, 0, 0, s.Paid)); Think("The answer never got into its burrow: it stays home (its food back)", s.FromX, s.FromZ); SetDoing(s.Answer, HiveMind.Home); s = default; } return; }
        if (_tick - s.FirstUnder < s.Travel) return;
        var kind = BuildingKind("bug_hole"); Structure? hole = null; var edge = _g.Half - 30; var yaw = MathF.Atan2(s.MenX - s.X, s.MenZ - s.Z);
        for (var n = 0; n < 6 && hole is null && kind >= 0; n++)
        {
            float x = s.X, z = s.Z; if (n > 0) { var a = n * 1.0472f; var step = 2 * MathF.Max(0.5f, Td.Hole) + 1; x = Math.Clamp(s.X + step * MathF.Sin(a), -edge, edge); z = Math.Clamp(s.Z + step * MathF.Cos(a), -edge, edge); if (_g.Stuck(x, z) || _g.Water(x, z) > 0.6f) continue; }
            hole = Place(kind, x, z, yaw, 1); if (hole is not null) { s.X = x; s.Z = z; }
        }
        if (hole is null) { TurnBack(ref s, false); Think("No room for the answer's hole: it turns back underground", s.X, s.Z); return; }
        var ring = m.SummonHoleN++ % HiveMind.SummonHolesMost; m.SummonHole[ring] = hole.Number; m.SummonHolePlace[ring] = s.Place;
        s.Hole = hole.Number; s.HoleSlot = hole.Slot; s.State = Summon.Heaving; s.Since = _tick; s.Due = _tick + Math.Max(s.Player ? 0 : DelayTicks, SummonTicks(sd.Warn));
        Think(s.Under ? "The answer is under their men: the ground heaves beneath them" : "The answer is under the spot: the ground heaves", s.X, s.Z);
    }

    /// <summary>The answer's household is still the one that answered (its slot was not raised again).</summary>
    private bool AnswerOk(in Summon s) => (uint)s.Answer < (uint)_houses.Length && _houses[s.Answer] is { Used: > 0 } h && _b[h.First].Id == s.AnswerId;

    /// <summary>The summons' hole is down (blown in, or filled: Shut). Its crater was dug when it was blown (Wreck, BattleSim.War.BugRules.cs BlownIn), so none is dug here.</summary>
    private bool HoleDown(in Summon s, out bool blown)
    {
        var hole = HoleAt(s.HoleSlot, s.Hole); blown = hole is not { Shut: true }; return hole is null || hole.Ruin;
    }

    /// <summary>The ground heaves over the answer (look only, as a tunnel's): each second a Heave happening. Then it opens, when the hand allows. The hole brought down first: they turn back.</summary>
    private void HeaveUp(ref Summon s)
    {
        if (!AnswerOk(s)) { s = default; return; }
        if (HoleDown(s, out var blown)) { TurnBack(ref s, blown); return; }
        var r = MathF.Max(0.5f, Td.Hole); var left = Math.Max(0, (s.Due - _tick) / ISimView.TicksPerSecond); _h.Add(new Happening(HappeningKind.Heave, 0, -1, -1, (ushort)left, s.X, s.Z, 0, default, r));
        if (_tick < s.Due || !s.Player && !On(CheatKind.CommandBugs) && !SeatLand()) return; // "Command the bugs too": already under way, it opens without the hand; the person has them once up
        // It breaks open (a crater: it obeys the ground's floor); they come up one after another from the next tick (StepAnswers).
        GroundCrater(s.X, s.Z, r, Side.Bugs); _h.Add(new Happening(HappeningKind.Ground, 0, -1, -1, (ushort)GroundShape.Crater, s.X, s.Z, 0, default, r));
        _h.Add(new Happening(HappeningKind.Heave, 0, -1, -1, 0, s.X, s.Z, 0, new System.Numerics.Vector3(0, 1, 0), r)); s.State = Summon.Pouring; s.Since = _tick; s.NextOut = _tick;
        Think("The ground opens: the answer comes up", s.X, s.Z);
        if (_w!.Sight.Watched(s.X, s.Z)) { Lost(); if (s.Under) Used(Lesson.Beneath, "The bugs come up beneath our men now", s.X, s.Z); } // fast time stops, as a tunnel's opening does
        if (!s.Player && (uint)s.Nest < (uint)_houses.Length && _houses[s.Nest] is { Able: > 0 } patrol && !Wild(patrol) && !SwarmLeaves(patrol)) { Send(patrol, s.MenX, s.MenZ, true); if (s.Nest < _hive.PatrolDo.Length && PatrolHouse(patrol)) _hive.PatrolDo[s.Nest] = 2; } // the patrol goes in with them
    }

    /// <summary>The hole was blown in (crater) or filled before it opened or while they were coming up, or there was no room for it: blown, tunnel.crushed of those underground die there; the
    /// rest turn back and come up at their own burrow. Those still running in stay home. Those already up fight on (Answered).</summary>
    private void TurnBack(ref Summon s, bool blown)
    {
        var m = _hive; var open = s.State == Summon.Pouring; var h = _houses[s.Answer]; var crushed = 0; var back = 0; var chance = Math.Clamp(Td.Crushed, 0, 1);
        for (var i = h.First; i < h.First + h.Used; i++)
        {
            var e = _errand[i]; if (e == ErrandDown) { _errand[i] = ErrandNone; continue; } if (e != ErrandBelow) continue; ref var b = ref _b[i];
            if (blown && _dice.Chance(chance)) { b.X = s.X; b.Z = s.Z; Tally.ByBlast++; Kill(i, default, 0, 0); b.Gone = true; Undead(i); Inside(i, -1); _errand[i] = ErrandNone; crushed++; continue; }
            _upAt[i] = _tick + s.Travel; back++;
        }
        if (crushed > 0) m.BreachLost += crushed; s.State = Summon.Returning; s.Since = _tick; s.NextOut = _tick;
        var when = open ? "while they came up" : "before it opened"; Think(blown ? $"The answer's hole was blown in {when}: {crushed} crushed, {back} turn back" : $"The answer's hole was closed {when}: {back} turn back", s.X, s.Z);
    }

    // ---- Every tick (StepHive), only while a summons is under way: bodies go under at their burrow mouth and come up one after another.

    private void StepAnswers()
    {
        var m = _hive; var any = false; foreach (ref readonly var q in m.Summons.AsSpan()) if (q.State >= Summon.Going) { any = true; break; } if (!any || _upAt.Length != _b.Length) return;
        var mouth = MathF.Max(0.5f, Td.Hole) + 1.5f; var gap = Math.Max(1, (int)MathF.Round(ISimView.TicksPerSecond / MathF.Max(0.05f, Smd.Pour)));
        for (var k = 0; k < HiveMind.SummonsMost; k++)
        {
            ref var s = ref m.Summons[k]; if (s.State < Summon.Going) continue; if (!AnswerOk(s)) { s = default; continue; } var h = _houses[s.Answer]; int under = 0, running = 0;
            if (s.State == Summon.Pouring && HoleDown(s, out var blown)) TurnBack(ref s, blown); // blown or filled while they come up: the rest fall back, as a tunnel's (FallsIn)
            for (var i = h.First; i < h.First + h.Used; i++)
            {
                var e = _errand[i]; ref var b = ref _b[i];
                if (e == ErrandDown)
                {
                    if (!b.Able || s.State == Summon.Returning) { _errand[i] = ErrandNone; continue; } running++;
                    if (b.Climb > 0 || (b.X - s.FromX) * (b.X - s.FromX) + (b.Z - s.FromZ) * (b.Z - s.FromZ) > mouth * mouth) continue;
                    // In: underground, in the colony's own deep ways (away, not dead).
                    if (b.Carries >= 0) Put(i); b.Load = 0; b.Many = 0; b.InTrench = false; b.Threat = -1; b.VX = b.VZ = 0; b.Gone = true; b.Under = -1; b.Climb = 0; _errand[i] = ErrandBelow; Inside(i, 1);
                    ref var t = ref _task[i]; t.Duty = Duty.Rest; t.Other = -1; if (s.FirstUnder < 0) s.FirstUnder = _tick; _upAt[i] = _tick + s.Travel; running--; under++;
                }
                else if (e == ErrandBelow)
                {
                    under++; if (s.State is not (Summon.Pouring or Summon.Returning) || _upAt[i] > _tick || _tick < s.NextOut) continue;
                    ComeUp(i, ref b, ref s); s.NextOut = _tick + gap; under--;
                }
            }
            if (s.State is Summon.Pouring or Summon.Returning && under == 0 && running == 0) Answered(ref s);
        }
    }

    /// <summary>One body comes up: out of the summons' hole facing the men, or (turned back) out of its own burrow mouth.</summary>
    private void ComeUp(int i, ref Body b, ref Summon s)
    {
        Inside(i, -1); _errand[i] = ErrandNone; var pour = s.State == Summon.Pouring; float x = pour ? s.X : s.FromX, z = pour ? s.Z : s.FromZ;
        ComesOutAt(ref b, x, z, pour ? MathF.Atan2(s.MenX - s.X, s.MenZ - s.Z) : MathF.Atan2(s.FromX - s.X, s.FromZ - s.Z));
        if (pour) { var nest = b.Group; if ((uint)nest < (uint)_hive.CameOut.Length) _hive.CameOut[nest] = _tick; } // the lesson "beneath" counts those killed soon after coming up
        if (_w!.Sight.Watched(x, z)) _h.Add(new Happening(HappeningKind.Heave, 0, -1, -1, ushort.MaxValue, x, z, 0, default, MathF.Max(0.5f, Td.Hole) * 0.35f));
        if (!pour || s.Ordered) return; s.Ordered = true; var h = _houses[s.Answer]; // the first one up: the household has its word
        if (s.Player) GiveNest(h, new Told(OrderKind.Hold, 0, s.X, s.Z)); else if (!On(CheatKind.CommandBugs)) DecideHere(h, new Told(OrderKind.Attack, 0, s.MenX, s.MenZ)); // the cheat: the person orders them
    }

    /// <summary>Everyone is up (or turned back and home): the summons is over. The computer's answer fights on until it sees no men for summon.calm s (Patrols); turned back before any came
    /// up, it is home.</summary>
    private void Answered(ref Summon s)
    {
        var a = s.Answer; if (s.State == Summon.Returning && !s.Ordered || s.Player) { if ((uint)a < (uint)_hive.Doing.Length && _hive.Doing[a] == HiveMind.Answering) SetDoing(a, HiveMind.Home); }
        else if ((uint)a < (uint)_hive.SawAt.Length) _hive.SawAt[a] = _tick;
        Think(s.State == Summon.Returning ? "The answer is back home underground" : "The answer is all up", s.X, s.Z); s = default;
    }

    /// <summary>The ground heaving over each summons' answer, for MovingHeaves (BattleSim.War.HiveDig.cs): how it grows over the heave. False: none here.</summary>
    private bool SummonHeave(in Summon s, out HeaveView v)
    {
        v = default; if (s.State != Summon.Heaving) return false; var size = MathF.Max(0, Smd.Heave); if (size <= 0) return false; var warn = Math.Max(1, s.Due - s.Since);
        var grown = Math.Clamp((_tick - s.Since) / (float)warn, 0, 1); v = new HeaveView(s.X, s.Z, size, MathF.Atan2(s.CallerX - s.X, s.CallerZ - s.Z), 0.6f + 0.4f * grown); return true;
    }

    // ---- The bodies' own steps (any thread: each writes only itself).

    /// <summary>OnErrand for ErrandSummon (the Psybug stands summoning, facing the men), ErrandDown (a body of the answer runs to its burrow mouth), ErrandBelow (underground: nothing to step).</summary>
    partial void SummonErrand(int i, ref Body b, BattleData.KindData k, float pace, byte errand, ref bool took)
    {
        var m = _hive;
        switch (errand)
        {
            case ErrandSummon:
                for (var n = 0; n < HiveMind.SummonsMost; n++)
                {
                    ref readonly var s = ref m.Summons[n]; if (s.State != Summon.Calling || s.Caller != i) continue;
                    Move(i, ref b, 0, 0, false); if (b.Act != Act.Summon && b.Act != Act.Flinch) Do(ref b, Act.Summon); b.Yaw = b.AimYaw = MathF.Atan2(s.MenX - b.X, s.MenZ - b.Z); took = true; return;
                }
                return;
            case ErrandDown:
                if (b.Climb > 0) return;
                for (var n = 0; n < HiveMind.SummonsMost; n++) { ref readonly var s = ref m.Summons[n]; if (s.State < Summon.Going || s.Answer != b.Group) continue; RunTo(i, ref b, s.FromX, s.FromZ, 0, k.Run * pace, Act.Run); took = true; return; }
                return;
            case ErrandBelow: took = true; return;
        }
    }

    /// <summary>InspectBug: a summoning Psybug reads BugSummons, a body running into its burrow BugBurrows, a patrol's bug at rest BugPatrols.</summary>
    partial void SummonDoing(int i, byte errand, Household? h, ref byte doing)
    {
        if (errand == ErrandSummon) doing = BugSummons; else if (errand == ErrandDown) doing = BugBurrows;
        else if (doing == BugRests && h is not null && (uint)h.I < (uint)_hive.Doing.Length && _hive.Doing[h.I] == HiveMind.Patrolling) doing = BugPatrols;
    }

    /// <summary>A household's card word for the summons and the patrols (Doing, BattleSim.Cheats.cs): "Summoning" while one of its Psybugs summons, "Answering" while it answers one,
    /// "Patrolling" on its round. Null: none of these.</summary>
    partial void SummonWord(Household h, ref string? word)
    {
        var m = _hive; if ((uint)h.I >= (uint)m.Doing.Length) return; var by = SummonBy(h.I); if (by >= 0 && m.Summons[by].State == Summon.Calling) { word = "Summoning"; return; }
        if (m.Doing[h.I] == HiveMind.Answering || SummonOf(h.I) >= 0) { word = "Answering"; return; } if (m.Doing[h.I] == HiveMind.Patrolling) word = "Patrolling";
    }

    /// <summary>For tools: the summons under way now.</summary>
    internal int CopySummons(Span<Summon> into) { var n = 0; foreach (ref readonly var s in _hive.Summons.AsSpan()) if (s.State != Summon.None && n < into.Length) into[n++] = s; return n; }
}
