using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

/// <summary>What a Sparrow kept for a line is at (v0310-strike). Hangs: in its bay, the load is being hung. Leaves: sent, still on the ground. Comes: in the air, on its way to where its run begins, or circling there.
/// RunsIn: along its run, before the line. Drops: over its part of it. Climbs: away, straight on. Kept in saves: append only.</summary>
internal enum StrikeLeg : byte { None, Hangs, Leaves, Comes, RunsIn, Drops, Climbs }

/// <summary>A Sparrow's part in a line (v0310-strike), kept by its place in the list of aircraft. Call: the line's Serial (0: none). X, Z to ToX, ToZ: the part of the line that is its own. Load: what it drops there. Let: how many of
/// this pass it has let go. Tries: how often it went round again. Owed: cannon rounds due, not a whole one yet. Since: the battle second the leg began. Target1: the bug its rockets go for, its Id + 1 (0: none, the line itself).
/// Why: what it comes home with, its line being over. Stuck: the seconds on end in which its load could not be hung, or the strip not be left (Grounded).</summary>
internal struct StrikeSlot { public int Call; public StrikeLeg Leg; public CraftLoad Load; public byte Let, Tries; public float X, Z, ToX, ToZ, Owed, Since; public int Target1; public CraftWhy Why; public float Stuck; }

// v0.3.10 (v0310-strike, issue 78; docs/v0310/20-aircraft-plan.md 2.1, 3 and 5.1): a Sparrow flies the line the player drew.
// ONE CLICK, ONE PASS EACH. StrikeGiven is the only place where a Sparrow is told to strike, and only an order of kind Call comes to it. Nothing here gives itself another: one that has a load left after its pass goes home with
// it, and flies the next line the player draws if that comes while it is in the air.
// The line: pressed and dragged, one Sparrow for each craft.each metres, as many as are ready; a plain click: one, and its crew choose the way. The crew choose how, never whether: the load too, if the player picked none.
// In time: the Sparrows are sent at once. When the first is about 14 s off, the man who sees the place stands up and points (until then he only watches), the ship's canister falls, the smoke stands, and never less than
// craft.smokeLeast seconds later the first thing bursts. A Sparrow that is there too early circles. A known Rocket bug needs no man: its own white trail shows where it stands.
// Nobody sees the place any more: it is called off, and those on their way come home and say why. One that can't leave, or whose load can't be hung, lets its line go and says why too (CraftSlot.Why; AirBook shows it there).
// How a pass is flown and what falls: BattleSim.War.CraftLoads.cs. The ship's own run is load 8: StrikeGuess and StrikeGiven hand it on to the Bombing run's row, which keeps its own wait and its own limit.
// One thread (StepWar). Nothing is made while the war runs.
public sealed partial class BattleSim
{
    private const string NoSparrow = "No Sparrow ready", TooNearEdge = "Too near the edge", StripBugs = "Bugs on the strip", StripPeopleWords = "People on the strip", StripIsShort = "Strip too short";
    /// <summary>The least run a Sparrow has before a line (m): the map must leave it that much.</summary>
    private float RunLeast => _d.Strike.RunIn;
    /// <summary>The seconds after the smoke is gone in which one may still come over a line that others have bombed already; later it goes home.</summary>
    private float LateMost => _d.Strike.Late;

    /// <summary>Kept by an aircraft's place in _craft. Emptied in StrikeClears when that place is freed or used again, and by itself when its part in the line is over.</summary>
    private readonly StrikeSlot[] _strike = new StrikeSlot[MostCraft];
    /// <summary>Our side had a Sparrow once: the Strike tile shows from then on.</summary>
    private bool _sparrowHad;
    // Worked out twice a second (StrikeCount), for whoever asks: how many are ready with each load and the seconds until one is (CallInfo.Ready, Hanging), why none can be had, a bit for each strip with bugs on its plate, and one for each hangar no labourer works at.
    [Save.Made("counted again twice a second")] private ulong _strikeReady, _strikeHangs;
    [Save.Made("counted again twice a second")] private string _strikeNone = NoSparrow;
    [Save.Made("looked at again twice a second")] private uint _stripBugs, _noHands;

    partial void StrikeClears(KeptBy what, int at, int from)
    {
        if (what == KeptBy.Body) { if ((uint)at < (uint)FirstBug) PointerMoves(at, from); return; }
        if (what == KeptBy.Craft && (uint)at < (uint)_strike.Length) _strike[at] = default; else if (what == KeptBy.Strip && (uint)at < 32) _stripBugs &= ~(1u << at); else if (what == KeptBy.Hangar && (uint)at < 32) _noHands &= ~(1u << at);
    }

    /// <summary>Lines, what falls, rockets and fires keep the place of the man who pointed them out. He has another place now (from, or below 0: his place is freed or somebody else's): they go with him, or nobody pointed. What isn't
    /// an aircraft's keeps the place when it is freed: its Blast wants a body (Stung looks whether he is gone).</summary>
    private void PointerMoves(int at, int from)
    {
        var moved = from >= 0; var was = moved ? from : at; var now = moved ? at : -1;
        for (var j = 0; j < _calls.Length; j++) { ref var c = ref _calls[j]; if (!c.On || !moved && !OurLine(c)) continue; if (c.By == was) c.By = now; if (c.Marker == was) c.Marker = now; }
        for (var n = 0; n < _flyN; n++) if (_fly[n].By == was && (moved || FromCraft(_fly[n].What))) _fly[n].By = now;
        for (var n = 0; n < _rocketN; n++) if (_rockets[n].By == was && _rockets[n].Kind == 2 /* a man's own rocket ends in the picture by the Id it was fired under, which his old place keeps */) _rockets[n].By = now;
        for (var n = 0; n < _fireN; n++) if (_fires[n].By == was && _fires[n].All && (moved || _fires[n].Ours)) _fires[n].By = now;
    }

    /// <summary>The place in _calls of the line with this Serial, or -1.</summary>
    private int LineAt(int serial) { if (serial > 0) for (var j = 0; j < _calls.Length; j++) if (_calls[j].On && _calls[j].Serial == serial && OurLine(_calls[j])) return j; return -1; }

    // ---- Who could fly

    /// <summary>It has this load on it, for one pass at least. Crew: anything.</summary>
    private static bool HasOn(in CraftSlot c, CraftLoad load) => load switch { CraftLoad.Crew => c.Belts > 0 || Laden(c) && c.Passes > 0, CraftLoad.Cannon => c.Belts > 0, _ => c.Load == load && c.Passes > 0 };

    /// <summary>Sparrow k could be sent over a line with this load now: ready in its bay or beside the strip, kept up (asks), or in the air on its way home with a load left. Not one that a line has already, nor one that goes
    /// home hit, or because of a Rocket bug.</summary>
    private bool CanFly(int k, CraftLoad load)
    {
        ref readonly var c = ref _craft[k]; if (c.Number == 0 || c.Kind != CraftKind.Sparrow || _strike[k].Call != 0 || Downed(c.Doing) || c.EnginesOut != 0 || c.Hp < CraftKindOf(c).Health * _d.Craft.HurtHome || !HasOn(c, load)) return false;
        if (Aloft(c)) return c.Breaks == 0 && (c.Task == CraftTask.KeptUp || c.Home && c.Task == CraftTask.None && c.Why is not (CraftWhy.Hit or CraftWhy.RocketBug)) && !(c.Aim == CraftAim.Land && c.Leg == 2) && c.Held < _d.Craft.Hold / 2;
        var keeps = LeavesToKeep(c); /* v0310-asks: on its way out only to be kept up */ if (c.Task != CraftTask.None && !keeps || !c.Coal || StripAt(c.Strip) is not (var s and >= 0) || (_stripBugs >> s & 1) != 0 || PeopleStay(s)) return false;
        if (c.Goes != CraftGoes.Beside && !(c.Beside && GoesOut(c.Goes)) && !keeps) { var h = HangarAt(c.Hangar); if (h < 0 || !InBay(c, _hangars[h]) || HangarOf(h) is not { Stands: true, Doomed: false, Alight: <= 0 } || _bays[h * 2 + c.Bay].State is not (BayState.Ready or BayState.Waiting)) return false; }
        return LeavesIn(k) < float.MaxValue;
    }
    private int ReadyWith(CraftLoad load) { var n = 0; for (var k = 0; k < _craft.Length; k++) if (_craft[k].Number != 0 && CanFly(k, load)) n++; return n; }

    /// <summary>Twice a second, from the first Sparrow on: what the tile and the loads beside it say.</summary>
    private void StrikeCount()
    {
        var any = 0; for (var k = 0; k < _craft.Length; k++) if (_craft[k].Number != 0 && _craft[k].Kind == CraftKind.Sparrow) any = k + 1; if (any > 0) _sparrowHad = true; _strikeReady = _strikeHangs = 0; _strikeNone = NoSparrow; _stripBugs = _noHands = 0; if (!_sparrowHad) return;
        for (var s = 0; s < _strips.Length && any > 0; s++) // bugs on a plate that somebody could leave from
        {
            if (_strips[s].Number == 0) continue; var number = 0; for (var k = 0; k < any && number == 0; k++) { ref readonly var c = ref _craft[k]; if (c.Number != 0 && c.Kind == CraftKind.Sparrow && !Aloft(c) && c.Strip == _strips[s].Number) number = c.Number; } if (number == 0) continue;
            StripRun(_strips[s], out var a, out var b); var says = b - a > 1 ? PlateHolds(s, number, a, MathF.Min(b, a + _d.Airstrip.Full)) : StripSays.Fine; if (says == StripSays.Bugs) _stripBugs |= 1u << s; StripStays(s, number, says);
        }
        if (any > 0) // hangars nobody works at
        {
            for (var h = 0; h < _hangars.Length; h++) if (_hangars[h].Number != 0) _noHands |= 1u << h; var w = _haul.WorksAt; for (var u = 0; u < w.Length && u < WorkerSlots && _noHands != 0; u++)
            {
                if (w[u] <= 0 || HangarAt(w[u]) is not (var h and >= 0)) continue; ref readonly var b = ref _b[FirstWorker + u]; if (b.Able && !b.Broken && b.Role == Role.Hand && !HandFleeing(u)) _noHands &= ~(1u << h); // as HangarWorks counts them, those still on their way there too
            }
        }
        var soonest = 255; var other = false; for (var l = CraftLoad.Crew; l <= CraftLoad.BigBomb; l++)
        {
            var n = any == 0 ? 0 : ReadyWith(l); _strikeReady |= (ulong)Math.Min(n, 255) << (int)l * 8; if (l == CraftLoad.Crew || n > 0) continue;
            var t = any == 0 ? -1 : HangsFor(l, false, out _); var wait = t < 0 ? 255 : Math.Clamp((int)MathF.Ceiling(t), 1, 254); if (l is not (CraftLoad.Smoke or CraftLoad.BigBomb)) soonest = Math.Min(soonest, wait); else other |= wait < 255; _strikeHangs |= (ulong)wait << (int)l * 8;
        }
        if ((_strikeReady & 255) != 0) { _strikeNone = ""; return; } _strikeHangs |= (uint)soonest; _strikeNone = soonest < 255 || other ? "" : WhyNone(any); // the crew never choose smoke or the big bomb, but the player can
    }

    /// <summary>Why nothing could leave strip s now (None: it can): the plate is cut, too short, shut at its ends, bugs are on it, or people who don't go when its lamps are red.</summary>
    private CraftWhy StripWhy(int s)
    {
        ref readonly var t = ref _strips[s]; StripRun(t, out var a, out var b); if (b - a < _d.Airstrip.Light - 0.5f) return (StripHoles(t) & t.Laid | t.Bare) != 0 ? CraftWhy.StripCut : CraftWhy.StripShort; // as StripAsk says it
        return (t.Open & 3) == 0 ? CraftWhy.StripShut : (_stripBugs >> s & 1) != 0 ? CraftWhy.StripBugs : PeopleStay(s) ? CraftWhy.StripPeople : CraftWhy.None;
    }

    /// <summary>Why Sparrow k, in its bay or beside the strip, could not be given this load now, or could not leave with it then (None: it could). What an order would begin and never end is refused for it, and a line
    /// that waits for it is given up. A load that hangs already, or is being hung, is paid for.</summary>
    private CraftWhy Grounded(int k, CraftLoad load)
    {
        ref readonly var c = ref _craft[k]; var s = StripAt(c.Strip); if (s < 0) return CraftWhy.NoStrip; if (StripWhy(s) is not CraftWhy.None and var strip) return strip;
        var h = HangarAt(c.Hangar); if (h < 0 || HangarOf(h) is not { Stands: true, Doomed: false } at) return CraftWhy.NoLoad; if (at.Alight > 0) return CraftWhy.OnFire; if (load > CraftLoad.Cannon && PassesFor(c, load) <= 0) return CraftWhy.StripShort; // the big bomb
        if ((_noHands >> h & 1) != 0 && ReadyIn(k, load) > 0) return CraftWhy.NoHands; ref readonly var y = ref _bays[h * 2 + c.Bay]; (int Shells, int Coal, int Rockets, int Iron) p = default;
        if (!HasOn(c, load) && !(y.Paid && (load == CraftLoad.Cannon ? y.Job == BayJob.Belts : y.Job == BayJob.Hang && y.Hangs == load))) p = JobPrice(load == CraftLoad.Cannon ? BayJob.Belts : BayJob.Hang, c, load);
        if (!c.Coal && !(y.Paid && y.Job == BayJob.Coal)) p.Coal += JobPrice(BayJob.Coal, c, load).Coal;
        return ShortOf(at, p) switch { BayWait.Shells => CraftWhy.NoShells, BayWait.Coal => CraftWhy.NoCoal, BayWait.Rockets => CraftWhy.NoRockets, BayWait.Iron => CraftWhy.NoIron, _ => CraftWhy.None };
    }

    /// <summary>Sparrow k stands in its bay or beside its strip, and no line has it. b: its bay's place in _bays.</summary>
    private bool AtHand(int k, out int b)
    {
        ref readonly var c = ref _craft[k]; b = -1; return c.Number != 0 && c.Kind == CraftKind.Sparrow && !Aloft(c) && !Downed(c.Doing) && c.Task == CraftTask.None && _strike[k].Call == 0 && (b = BayOf(k)) >= 0 && (InBay(c, _hangars[b / 2]) || c.Beside || c.Goes == CraftGoes.Beside);
    }

    /// <summary>Why no Sparrow can be sent now, whatever the load: what is wrong with the first that stands here.</summary>
    private string WhyNone(int any)
    {
        for (var k = 0; k < any; k++)
        {
            ref readonly var c = ref _craft[k]; if (c.Number == 0 || c.Kind != CraftKind.Sparrow || Aloft(c) || Downed(c.Doing) || _strike[k].Call != 0) continue; var s = StripAt(c.Strip); var why = s < 0 ? CraftWhy.NoStrip : StripWhy(s);
            if (why == CraftWhy.None && AtHand(k, out var b)) why = Grounded(k, _bays[b].Fixed != CraftLoad.Crew ? _bays[b].Fixed : Laden(c) ? c.Load : CraftLoad.Cannon); if (why != CraftWhy.None) return CraftWord(why);
        }
        return NoSparrow;
    }

    /// <summary>CallWhyNot, for the tile: why no line can be drawn now ("": one can, perhaps after a load is hung).</summary>
    private string StrikeWhy() => !_sparrowHad ? NoSparrow : LinesFlying() >= Math.Clamp(_d.Craft.Lines, 1, _calls.Length) ? CallTooMany : _strikeNone;
    private int LinesFlying() { var n = 0; foreach (ref readonly var c in _calls.AsSpan()) if (c.On && OurLine(c) && c.Stage != (byte)CallStage.Off) n++; return n; }

    // ---- Where it would land

    /// <summary>A line as it will be hit: its true width. The big bomb falls on one place: a short piece of line, so that its way shows.</summary>
    private LandMark StrikeMark(CraftLoad load, float x, float z, float toX, float toZ)
    {
        Vector2 a = new(x, z), b = new(toX, toZ); var line = b - a; var len = MathF.Max(1, line.Length()); return new LandMark((a + b) / 2, line / len, MathF.Max(1, LoadRow(load)?.Wide ?? 10), len, 0, MarkShape.Walk);
    }
    /// <summary>How far round it ours are in danger (m); smoke: nobody is.</summary>
    private float StrikeDanger(CraftLoad load) => load == CraftLoad.Smoke ? 0 : MathF.Max(0, LoadRow(load)?.Danger ?? 0);
    /// <summary>How long one Sparrow's part of a line is (m).</summary>
    private float PartLong(CraftLoad load) => load == CraftLoad.BigBomb ? 10 : MathF.Max(20, _d.Craft.Each);

    // ---- What an order would do: the ghost and the order ask the same

    /// <summary>A line as it would be flown. Why "": it can. Marker: the place in _b of the man who would point, -1 none. Known: a Rocket bug's own mark points. Bug: the Id of the one whose mark was clicked, 0 none. Click: the crew chose the way. Hang: no Sparrow has the load on it yet, it must be hung first.</summary>
    private struct StrikePlan { public string Why; public CraftLoad Load; public int Many, Marker, Bug; public bool Known, Hang, Click; public float X, Z, ToX, ToZ, SeeX, SeeZ, Seconds; }

    /// <summary>What the crew see on and near a line when they choose their load. Only what our side sees or knows. Wide: how far apart the bugs stand across it.</summary>
    private struct StrikeScene { public int Bugs, Hard, Wood, Ours; public float Wide; public bool Works; }

    private StrikePlan PlanStrike(in Told o)
    {
        var p = new StrikePlan { Why = "", Marker = -1, Load = (CraftLoad)o.Dir, X = o.X, Z = o.Z, ToX = o.ToX, ToZ = o.ToZ }; var edge = _g.Half - 2; float dx = o.ToX - o.X, dz = o.ToZ - o.Z, drag = MathF.Sqrt(dx * dx + dz * dz); var click = p.Click = drag < 10; if (click) { p.ToX = o.X; p.ToZ = o.Z + 1; }
        if (p.Load > CraftLoad.BigBomb || o.Group != -1) { p.Why = CallUnknown; p.Load = CraftLoad.Bombs; return p; } if (MathF.Abs(o.X) > edge || MathF.Abs(o.Z) > edge || MathF.Abs(o.ToX) > edge * 2 || MathF.Abs(o.ToZ) > edge * 2) { p.Why = CallOffMap; if (p.Load == CraftLoad.Crew) p.Load = CraftLoad.Bombs; return p; }
        float px = o.X, pz = o.Z; var each = MathF.Max(20, _d.Craft.Each); if (click && RocketMarkBy(px, pz, _d.Strike.Snap) is var m and >= 0) { px = _rocketMarks[m].X; pz = _rocketMarks[m].Z; p.Bug = _rocketMarks[m].Id; } // a click at a known Rocket bug: the line goes over it
        // The load: the crew look at what is there, and take the best of what is ready; if nothing is, the best that can be hung.
        if (p.Load == CraftLoad.Crew)
        {
            var mid = click ? new Vector2(px, pz) : new Vector2(px + dx / 2, pz + dz / 2); var scene = LooksAt(click ? new LandMark(mid, new(0, 1), 80, 80, 0, MarkShape.Disc) : new LandMark(mid, new Vector2(dx, dz) / drag, 40, drag, 0, MarkShape.Walk));
            p.Load = CrewLoad(scene, RocketMarkBy(mid.X, mid.Y, 40 + drag / 2) >= 0);
        }
        var ready = ReadyWith(p.Load); if (ready == 0) { p.Hang = true; if (!LoadOpen(p.Load)) p.Why = CallNeedsResearch; }
        // How long, and which way.
        p.Many = 1; if (click) { var way = CrewWay(px, pz, p.Load); dx = MathF.Sin(way); dz = MathF.Cos(way); }
        else { dx /= drag; dz /= drag; if (p.Load != CraftLoad.BigBomb) p.Many = Math.Clamp((int)MathF.Round(drag / each), 1, Math.Clamp(Math.Min(_d.Craft.LineMost, ready), 1, 8)); }
        var len = PartLong(p.Load) * p.Many; p.X = px; p.Z = pz; if (click || p.Load == CraftLoad.BigBomb) { p.X -= dx * len / 2; p.Z -= dz * len / 2; } p.ToX = p.X + dx * len; p.ToZ = p.Z + dz * len;
        if (p.Why == "" && (MathF.Abs(p.X) > edge || MathF.Abs(p.Z) > edge || MathF.Abs(p.ToX) > edge || MathF.Abs(p.ToZ) > edge)) p.Why = CallOffMap; if (p.Why == "" && WayIn(p.X, p.Z, dx, dz) < RunLeast) p.Why = TooNearEdge;
        p.Marker = WhoPoints(p.X, p.Z, p.ToX, p.ToZ, out p.SeeX, out p.SeeZ);
        if (p.Marker < 0) { p.Known = RocketMarkBy(p.SeeX, p.SeeZ, MathF.Max(40, len / 2)) >= 0; if (!p.Known && p.Why == "") p.Why = CallNobody; }
        // The seconds: the first one's way there, from where it stands now.
        var a = _d.Aircraft[(int)CraftKind.Sparrow]; var from = RunStart(p.X, p.Z, dx, dz, p.Load); var first = -1; var best = float.MaxValue;
        if (p.Hang) { var hangs = p.Why == "" ? HangsFor(p.Load, false, out first) : -1; if (hangs < 0 || first < 0) { if (p.Why == "") { p.Why = ShortFor(p.Load); if (p.Why == NoSparrow && _strikeNone != "") p.Why = _strikeNone; } return p; }
            best = GetsTo(AsHung(first, p.Load), from, new(p.X, p.Z), p.Load); if (best == float.MaxValue) { p.Why = CraftWord(CraftWhy.StripCut); return p; } best += hangs; }
        else { for (var k = 0; k < _craft.Length; k++) if (_craft[k].Number != 0 && CanFly(k, p.Load) && GetsTo(_craft[k], from, new(p.X, p.Z), p.Load) is var t && t < best) { best = t; first = k; } if (first < 0) { if (p.Why == "") p.Why = NoSparrow; return p; } }
        p.Seconds = MathF.Max(best - Before(p.Load) / MathF.Max(20, a.Work), WarnFor); return p;
    }

    /// <summary>Who could point a line out: at its middle, else at its start, else at its end (seeX, seeZ: at which). -1: nobody sees it; then its middle.</summary>
    private int WhoPoints(float x, float z, float toX, float toZ, out float seeX, out float seeZ)
    {
        for (var n = 0; n < 3; n++) { var t = n == 0 ? 0.5f : n - 1; seeX = x + (toX - x) * t; seeZ = z + (toZ - z) * t; if (Signaller(seeX, seeZ, -1) is var i and >= 0) return i; } seeX = (x + toX) / 2; seeZ = (z + toZ) / 2; return -1;
    }

    /// <summary>No Sparrow can be given this load: what it wants that isn't there, or why none could leave with it.</summary>
    private string ShortFor(CraftLoad load)
    {
        for (var k = 0; k < _craft.Length; k++) if (AtHand(k, out var b) && (_bays[b].Fixed == CraftLoad.Crew || _bays[b].Fixed == load) && Grounded(k, load) is not CraftWhy.None and var why) return CraftWord(why); return NoSparrow;
    }

    private CallGuess StrikeGuess(in Told o, string why)
    {
        if (o.Dir == (byte)CraftLoad.Ship) { var n = ShipRow(); return n < 0 ? new CallGuess(false, CallUnknown, -1, 0, 0, 0) : GuessCall(o with { What = n, Dir = 0 }) with { Load = CraftLoad.Ship }; }
        var p = PlanStrike(o); if (p.Why == "") p.Why = why; var mark = StrikeMark(p.Load, p.X, p.Z, p.ToX, p.ToZ); var danger = StrikeDanger(p.Load);
        return new CallGuess(p.Why == "", p.Why, p.Marker >= 0 ? _b[p.Marker].Id : -1, p.Seconds, Inside(mark, 0, Side.Bugs), p.Load == CraftLoad.Smoke ? 0 : Inside(mark, danger, Side.Humans), mark, danger, p.Load, p.Many);
    }
    /// <summary>The place in war.json calls of the ship's own Bombing run, or -1.</summary>
    private int ShipRow() { for (var n = 0; n < _d.Calls.Length; n++) if (_d.Calls[n].Kind == CallKind.Bombing && _d.Calls[n].CanCall) return n; return -1; }

    // ---- The crew choose how

    /// <summary>The nearest Rocket bug our side knows of within near metres of x, z, or -1.</summary>
    private int RocketMarkBy(float x, float z, float near) { var best = -1; var bd = near; for (var k = 0; k < _rocketMarks.Length; k++) { ref readonly var m = ref _rocketMarks[k]; if (!MarkFresh(m)) continue; var d = Dist(x, z, m.X, m.Z); if (d <= bd) { bd = d; best = k; } } return best; }

    /// <summary>What rockets are for: the great armoured ones, and the Rocket bug.</summary>
    private bool HardBug(in Body b) => b.Side == Side.Bugs && (b.Role == Role.Snuffer || _d.Kinds[b.Kind].Front >= _d.Strike.Hard);

    private StrikeScene LooksAt(in LandMark at)
    {
        var v = new StrikeScene(); var near = StrikeDanger(CraftLoad.Bombs); var small = at with { Wide = MathF.Min(at.Wide, 12) }; for (var i = 0; i < FirstBug; i++) { ref readonly var b = ref _b[i]; if (b.Alive && !b.Gone && small.Holds(new(b.X, b.Z), near) && !FlyingOver(b)) v.Ours++; }
        var across = new Vector2(-at.Along.Y, at.Along.X); float lo = 0, hi = 0; for (var i = FirstBug; i < _b.Length; i++)
        {
            ref readonly var b = ref _b[i]; if (!b.Alive || b.Gone || !at.Holds(new(b.X, b.Z)) || !Watched(b.X, b.Z)) continue; var off = Vector2.Dot(new Vector2(b.X, b.Z) - at.Mid, across); if (v.Bugs == 0) lo = hi = off; lo = MathF.Min(lo, off); hi = MathF.Max(hi, off); v.Bugs++; if (HardBug(b)) v.Hard++; if (TreesHide(b.X, b.Z)) v.Wood++;
        }
        v.Wide = hi - lo; v.Works = BugWorksIn(small, 4); return v;
    }
    /// <summary>A building or a hole of the bugs' that our side knows stands there.</summary>
    private bool BugWorksIn(in LandMark at, float more)
    {
        var list = _w!.Buildings; for (var n = 0; n < list.Count; n++) { var s = list[n]; if (s.Side != Side.Bugs || s.Ruin || !s.Known) continue; var d = KindOf(s); if (at.Holds(new(s.X, s.Z), more + MathF.Max(d.HalfWide, d.HalfDeep))) return true; } return false;
    }

    /// <summary>Ours close by: the cannon, whatever else is there. An armoured bug: rockets. A building or a hole: bombs. Bugs among trees: fire. A wide swarm: small bombs. Never smoke, the big bomb or the ship. Of those that
    /// would do, the first that is ready; none is: the first that can be hung.</summary>
    private CraftLoad CrewLoad(in StrikeScene v, bool rocketBug)
    {
        const CraftLoad G = CraftLoad.Cannon, B = CraftLoad.Bombs, S = CraftLoad.SmallBombs, F = CraftLoad.FireBombs, R = CraftLoad.Rockets;
        if (v.Ours > 0) return FirstOf([G]); if (v.Hard > 0 || rocketBug) return FirstOf([R, B, G]); if (v.Works) return FirstOf([B, R, G]); if (v.Bugs > 0 && v.Wood * 2 > v.Bugs) return FirstOf([F, S, B, G]); return v.Bugs >= _d.Strike.Crowd && v.Wide >= _d.Strike.CrowdWide ? FirstOf([S, B, G]) : FirstOf([B, S, G, R]);
    }
    private CraftLoad FirstOf(ReadOnlySpan<CraftLoad> loads) { foreach (var l in loads) if (ReadyWith(l) > 0) return l; foreach (var l in loads) if (HangsFor(l, false, out _) >= 0) return l; foreach (var l in loads) if (LoadOpen(l)) return l; return loads[0]; /* none to be had: of what is learnt, so the reason is the true one */ }

    /// <summary>A plain click: the way over x, z, of twenty-four: along the most bugs (smoke: across the way to them), not over ours, with room to come in on the map, not in or out through a known Rocket bug's ring if it can be
    /// helped, and the shortest for the one that comes. who: which one comes, its place in _craft (-1: the nearest that could).</summary>
    private float CrewWay(float x, float z, CraftLoad load, int who = -1)
    {
        const int Ways = 24; Span<float> score = stackalloc float[Ways]; score.Clear(); var part = PartLong(load); var wide = MathF.Max(1, LoadRow(load)?.Wide ?? 10) / 2; var danger = wide + StrikeDanger(load); var reach = part / 2 + danger; float ux, uz, cx = _w!.Ship.X, cz = _w.Ship.Z, near = float.MaxValue;
        if (who >= 0) { cx = _craft[who].X; cz = _craft[who].Z; } else for (var k = 0; k < _craft.Length; k++) if (_craft[k].Number != 0 && Dist(_craft[k].X, _craft[k].Z, x, z) is var d && d < near && CanFly(k, load)) { near = d; cx = _craft[k].X; cz = _craft[k].Z; } var come = MathF.Atan2(x - cx, z - cz);
        if (load == CraftLoad.Smoke) // a wall of smoke stands between the bugs and ours, not along the way from one to the other
        {
            float bx = 0, bz = 0; for (var i = FirstBug; i < _b.Length; i++) { ref readonly var b = ref _b[i]; if (b.Alive && !b.Gone && Dist(b.X, b.Z, x, z) is > 1 and var off && off < _d.Strike.Wall && Watched(b.X, b.Z)) { bx += b.X - x; bz += b.Z - z; } }
            if (bx != 0 || bz != 0) { var to = MathF.Atan2(bx, bz); for (var n = 0; n < Ways; n++) score[n] += 10 * MathF.Abs(MathF.Sin(n * MathF.Tau / Ways - to)); }
        }
        for (var i = 0; i < _b.Length; i++)
        {
            ref readonly var b = ref _b[i]; float dx = b.X - x, dz = b.Z - z; if (dx * dx + dz * dz > reach * reach || !b.Alive || b.Gone || b.Side == Side.Nobody || FlyingOver(b)) continue; var bug = b.Side == Side.Bugs; if (load == CraftLoad.Smoke || bug && !Watched(b.X, b.Z)) continue;
            for (var n = 0; n < Ways; n++) { (ux, uz) = MathF.SinCos(n * MathF.Tau / Ways); var along = MathF.Abs(dx * ux + dz * uz); var off = MathF.Abs(dx * uz - dz * ux); if (bug) { if (along <= part / 2 && off <= wide + 1) score[n] += HardBug(b) ? 10 : 1; } else if (along <= part / 2 + danger && off <= danger) score[n] -= 40; }
        }
        var rings = RingAt(x, z) < 0; var best = 0; for (var n = 0; n < Ways; n++)
        {
            var yaw = n * MathF.Tau / Ways; (ux, uz) = MathF.SinCos(yaw); score[n] -= 2 * (1 - MathF.Cos(Angle(come, yaw))); float sx = x - ux * part / 2, sz = z - uz * part / 2; if (WayIn(sx, sz, ux, uz) < RunLeast) score[n] -= 1000;
            if (rings && (RunStart(sx, sz, ux, uz, load) is var a && RingAt(a.X, a.Y) >= 0 || RingAt(x + ux * 400, z + uz * 400) >= 0)) score[n] -= 60; if (score[n] > score[best]) best = n;
        }
        return best * MathF.Tau / Ways;
    }

    // ---- The order

    /// <summary>The click of whoever commands our side: one line, flown once.</summary>
    private void StrikeGiven(in Told o)
    {
        if (o.Dir == (byte)CraftLoad.Ship) { var n = ShipRow(); if (n < 0) _callWhy = CallUnknown; else CallGiven(o with { What = n, Dir = 0 }); return; }
        _callWhy = CallWhyNot(o.What, out _); if (_callWhy != "") return; var p = PlanStrike(o); _callWhy = p.Why; if (p.Why != "") return; SizeCalls(); var slot = -1; for (var j = 0; j < _calls.Length; j++) if (!_calls[j].On) { slot = j; break; } if (slot < 0) { _callWhy = CallTooMany; return; }
        var now = _tick * Dt; var mark = StrikeMark(p.Load, p.X, p.Z, p.ToX, p.ToZ);
        _calls[slot] = new CallSlot
        {
            On = true, Stage = (byte)CallStage.Marking, Serial = ++_callSerial, Number = o.What, Marker = p.Marker, By = p.Marker, X = p.X, Z = p.Z, ToX = p.ToX, ToZ = p.ToZ, StageAt = now, Asked = now, Lands = now + p.Seconds, Until = now + p.Seconds,
            Load = p.Load, Waits = true, Known = p.Known, SeeX = p.SeeX, SeeZ = p.SeeZ, Had = Inside(mark, 0, Side.Bugs) > 0 || BugWorksIn(mark, 0), Of = _d.Craft.SmokeLeast, CrewWay = p.Click, Bug = p.Bug,
        };
        _callSeen[slot] = -1; ref var c = ref _calls[slot]; float len = LineWay(c, out var dx, out var dz), part = len / p.Many; var from = RunStart(c.X, c.Z, dx, dz, c.Load);
        for (var n = 0; n < p.Many; n++)
        {
            var best = -1; var soonest = float.MaxValue; if (p.Hang) { if (HangsFor(p.Load, true, out best) < 0) best = -1; }
            else for (var k = 0; k < _craft.Length; k++) { if (_craft[k].Number == 0 || !CanFly(k, p.Load)) continue; var t = GetsTo(_craft[k], from, new(c.X, c.Z), c.Load) + (p.Load == CraftLoad.Cannon && Laden(_craft[k]) ? 5 : 0); /* rather one with nothing under its wings */ if (t < soonest) { soonest = t; best = k; } }
            if (best < 0) break; _strike[best] = new StrikeSlot { Call = c.Serial, Leg = StrikeLeg.Hangs, Load = c.Load, X = c.X + dx * part * n, Z = c.Z + dz * part * n, ToX = c.X + dx * part * (n + 1), ToZ = c.Z + dz * part * (n + 1), Since = now };
            if (p.Hang) ShowsLine(ref _craft[best], c); else if (!SentTo(best, c, from)) { _strike[best] = default; continue; } c.Many++;
        }
        if (c.Many == 0) { c = default; _callWhy = NoSparrow; return; } Log(LineBy(c) is var who and >= 0 ? _b[who].Id : -1, false, Side.Humans, Choice.FireForEffect, Why.Ordered, p.SeeX, p.SeeZ, o.What);
    }

    /// <summary>The length of a line and its way (a unit long).</summary>
    private static float LineWay(in CallSlot c, out float dx, out float dz) { dx = c.ToX - c.X; dz = c.ToZ - c.Z; var len = MathF.Max(1, MathF.Sqrt(dx * dx + dz * dz)); dx /= len; dz /= len; return len; }

    /// <summary>Sparrow k, kept for line c, is sent off now: from its bay or from beside the strip, or straight there if it is in the air. False: it can't leave.</summary>
    private bool SentTo(int k, in CallSlot c, Vector2 from)
    {
        ref var f = ref _craft[k]; ref var s = ref _strike[k]; if (Aloft(f)) { LetStripGo(f); f.Home = false; f.Why = f.Wait = CraftWhy.None; NoTask(ref f); SendCraft(k, from.X, from.Y); s.Leg = StrikeLeg.Comes; } // on its way home, or kept up
        else { f.Why = CraftWhy.None; if (!SendsOut(k, from.X, from.Y, true)) return false; s.Leg = StrikeLeg.Leaves; }
        s.Since = _tick * Dt; f.Task = CraftTask.Strike; f.TaskReach = 0; f.TaskSquad1 = 0; ShowsLine(ref f, c); return true;
    }
    /// <summary>The view is told which line it is kept for. While its load is being hung it has no Task yet: whoever has one isn't drawn into its bay (GoIn).</summary>
    private static void ShowsLine(ref CraftSlot f, in CallSlot c) { f.Call = c.Serial; f.TaskX = c.X; f.TaskZ = c.Z; f.TaskToX = c.ToX; f.TaskToZ = c.ToZ; }
    /// <summary>Sparrow k, whose load is being hung, isn't wanted for its line any more, or can't have it: why. Its bay is free to hang what it likes again.</summary>
    private void GivenUp(int k, CraftWhy why) { ref var c = ref _craft[k]; if (BayOf(k) is var b and >= 0 && _bays[b].Want == _strike[k].Load) _bays[b].Want = CraftLoad.Crew; _strike[k] = default; NoTask(ref c); c.Why = why; }

    /// <summary>The line of one Sparrow whose way was the crew's choice is laid anew, its middle over x, z: the way that is best now, from where that Sparrow is. Never once something was let go over it, nor with more of ours in
    /// danger than before, nor where the map leaves it no room. False: it stays as it was.</summary>
    private bool LaidAnew(ref CallSlot c, float x, float z)
    {
        if (!c.CrewWay || c.Begun) return false; var k = -1; for (var n = 0; n < _strike.Length; n++) if (_strike[n].Call == c.Serial) { if (k >= 0) return false; k = n; } if (k < 0 || _strike[k].Let > 0 || _strike[k].Leg >= StrikeLeg.RunsIn) return false;
        var (dx, dz) = MathF.SinCos(CrewWay(x, z, c.Load, k)); var half = PartLong(c.Load) / 2; float ax = x - dx * half, az = z - dz * half, bx = x + dx * half, bz = z + dz * half, edge = _g.Half - 2;
        if (MathF.Abs(ax) > edge || MathF.Abs(az) > edge || MathF.Abs(bx) > edge || MathF.Abs(bz) > edge || WayIn(ax, az, dx, dz) < RunLeast) return false; var danger = StrikeDanger(c.Load);
        if (c.Load != CraftLoad.Smoke && Inside(StrikeMark(c.Load, ax, az, bx, bz), danger, Side.Humans) > Inside(StrikeMark(c.Load, c.X, c.Z, c.ToX, c.ToZ), danger, Side.Humans)) return false;
        ref var s = ref _strike[k]; ref var f = ref _craft[k]; c.X = s.X = ax; c.Z = s.Z = az; c.ToX = s.ToX = bx; c.ToZ = s.ToZ = bz; if (f.Call == c.Serial) { f.TaskX = ax; f.TaskZ = az; f.TaskToX = bx; f.TaskToZ = bz; } return true;
    }

    /// <summary>Once a second, for a line the player laid over a Rocket bug's mark, until its run begins: the bug walks on after each missile it fires, so the line goes with it as our side sees or hears it anew. Where the smoke
    /// stands already only a long way counts: it must be pointed out again there. True: the mark is gone and nothing is left there: the line is over.</summary>
    private bool Follows(ref CallSlot c, float now)
    {
        var m = -1; for (var n = 0; n < _rocketMarks.Length && m < 0; n++) if (_rocketMarks[n].Id == c.Bug && MarkFresh(_rocketMarks[n])) m = n; if (m < 0) { if (!NothingLeft(c)) return false; LineOver(ref c, now, CraftWhy.BugsGone); return true; }
        float x = _rocketMarks[m].X, z = _rocketMarks[m].Z; if (Dist(x, z, (c.X + c.ToX) / 2, (c.Z + c.ToZ) / 2) < (c.Waits ? _d.Strike.Follows : _d.Strike.FollowsLate) || !LaidAnew(ref c, x, z)) return false;
        PointAnew(ref c); return false;
    }

    /// <summary>A line that lies elsewhere now, and nothing was let go over it: who points, and where, is looked for afresh, and the smoke comes again.</summary>
    private void PointAnew(ref CallSlot c) { c.Marker = c.By = WhoPoints(c.X, c.Z, c.ToX, c.ToZ, out c.SeeX, out c.SeeZ); c.Known = c.Marker < 0 && (c.Known || c.Bug != 0); if (!c.Waits) { c.Stage = (byte)CallStage.Marking; c.Waits = true; c.Mark = 0; } }
    /// <summary>How far x, z is from line c (m).</summary>
    private static float FromLine(in CallSlot c, float x, float z) { var len = LineWay(c, out var dx, out var dz); var at = Math.Clamp((x - c.X) * dx + (z - c.Z) * dz, 0, len); return Dist(x, z, c.X + dx * at, c.Z + dz * at); }

    /// <summary>It was sent and can't leave after all (StaysHere): the line has one fewer; its Task is emptied right after. Cover, lift and asks hear of theirs in a hook of their own.</summary>
    partial void CraftStays(int k, CraftWhy why) { if (_strike[k].Call != 0) { _strike[k] = default; if (why == CraftWhy.StripBusy) _craft[k].Why = CraftWhy.StripTaken; /* that word is for one that wants to land */ return; } CoverStays(k, why); LiftStays(k, why); KeptStays(k, why); }
    /// <summary>v0310-cover, v0310-lift (and its medics), v0310-asks (kept up): aircraft k, told to leave by one of them, can't: look at its Task. One implementation each.</summary>
    partial void CoverStays(int k, CraftWhy why);
    partial void LiftStays(int k, CraftWhy why);
    partial void KeptStays(int k, CraftWhy why);

    // ---- In time

    /// <summary>The seconds from the moment a man begins to point to the first burst, at the least.</summary>
    private float WarnFor => MathF.Max(0, Oh.Mark) + MathF.Max(0.1f, Oh.MarkerFall) + MathF.Max(1, _d.Craft.SmokeLeast);

    /// <summary>StepCalls, each tick, for a line of our Sparrows'.</summary>
    private void StrikeStage(int j, ref CallSlot c, float now)
    {
        var stage = (CallStage)c.Stage; if (stage == CallStage.Off) { if (now >= c.StageAt + MathF.Max(0, Oh.OffShown)) c = default; return; }
        var first = float.MaxValue; var last = 0f; var left = 0; var near = false; var there = false; LineWay(c, out var dx, out var dz); var from = RunStart(c.X, c.Z, dx, dz, c.Load); for (var k = 0; k < _strike.Length; k++)
        {
            ref readonly var s = ref _strike[k]; if (s.Call != c.Serial || s.Leg >= StrikeLeg.Climbs) continue; var t = LineIn(k, c); left++; near |= s.Leg >= StrikeLeg.RunsIn; there |= s.Leg == StrikeLeg.Comes && Dist(_craft[k].X, _craft[k].Z, from.X, from.Y) < TurnOf(CraftKindOf(_craft[k])) * 2; first = MathF.Min(first, t); last = MathF.Max(last, t);
        }
        if (left == 0 && !c.Begun) { LineOver(ref c, now, CraftWhy.None); return; } // every one of them is lost, hit or called home
        if (left > 0) { var pass = MathF.Max(20, _d.Aircraft[(int)CraftKind.Sparrow].Work); if (!c.Begun) c.Lands = now + MathF.Max(0, first - Before(c.Load) / pass); c.Until = MathF.Max(MathF.Max(c.Lands, c.Falls), now + last + PartLong(c.Load) / pass); }
        else c.Until = MathF.Max(c.Lands, c.Falls); // nobody comes any more: it is over with the last burst
        if (c.Bug != 0 && !c.Begun && !near && stage != CallStage.Falling && (_tick + j) % ISimView.TicksPerSecond == 0) { if (Follows(ref c, now)) return; stage = (CallStage)c.Stage; }
        switch (stage)
        {
            case CallStage.Marking: PointedOut(j, ref c, now, there); break;
            case CallStage.Falling:
                if (now < c.StageAt + MathF.Max(0.1f, Oh.MarkerFall)) break; c.Stage = (byte)CallStage.Coming; c.StageAt = c.SmokeAt = now; c.Of = MathF.Max(_d.Craft.SmokeLeast, c.Lands - now); // the smoke stands
                var stands = Math.Clamp(c.Until - now + MathF.Max(0, Oh.SmokeAfter), 1, 600); c.Gone = now + stands; _h.Add(new Happening(HappeningKind.Marker, 0.5f, -1, -1, (ushort)stands, c.SeeX, c.SeeZ, 0, default, MathF.Max(1, Oh.SmokeWide))); break;
            case CallStage.Coming or CallStage.Landing:
                if ((_tick + j) % ISimView.TicksPerSecond == 0 && now <= c.Until && CallRow(c.Number) is { } r) BugsBeware(c, r);
                if (!c.Begun) { if (!near && now > c.Gone) { c.Stage = (byte)CallStage.Marking; c.Waits = true; c.Mark = 0; } break; } // the smoke is gone and nobody came in time: it is pointed out again when one does
                if (now < c.Lands) break; if (stage == CallStage.Coming) { c.Stage = (byte)CallStage.Landing; c.StageAt = now; } if (left > 0 || now < c.Until) break;
                if (c.Load is CraftLoad.Bombs or CraftLoad.SmallBombs or CraftLoad.FireBombs or CraftLoad.BigBomb) AshRing(StrikeMark(c.Load, c.X, c.Z, c.ToX, c.ToZ)); c = default; break; // cannon, rockets and smoke leave the bugs their dead
        }
    }

    /// <summary>The man who points. While the first Sparrow is far off he only watches, and another takes over when he is gone. Then he stands and points; the seconds count only while he really does. Nobody sees the place for
    /// overhead.markHeld seconds, or it can't be pointed out in craft.smokeMost: the line is called off. there: a Sparrow is where its run begins, whatever its seconds say.</summary>
    private void PointedOut(int j, ref CallSlot c, float now, bool there)
    {
        if (c.Waits)
        {
            if ((_tick + j) % ISimView.TicksPerSecond == 0 && !c.Known && (c.Marker < 0 || !StillSignals(c.Marker, c.SeeX, c.SeeZ))) { c.Marker = Signaller(c.SeeX, c.SeeZ, -1); if (c.Marker >= 0) c.By = c.Marker; }
            if (c.Lands - now > WarnFor + 2.5f && !there) return; c.Waits = false; c.StageAt = c.DueAt = now; c.Mark = c.Unseen = 0; _callSeen[j] = -1;
        }
        if (now - c.DueAt > MathF.Max(WarnFor, _d.Craft.SmokeMost)) { LineOver(ref c, now, CraftWhy.Unseen); return; }
        if (c.Known) c.Mark += Dt; // its own mark shows where
        else if (c.Marker < 0 || !StillSignals(c.Marker, c.SeeX, c.SeeZ) || _callSeen[j] < _tick - 1 && now - c.StageAt > MathF.Max(1, Oh.MarkHeld))
        {
            var next = Signaller(c.SeeX, c.SeeZ, c.Marker); if (next < 0) { c.Marker = -1; c.Mark = 0; if ((c.Unseen += Dt) > MathF.Max(1, Oh.MarkHeld)) LineOver(ref c, now, CraftWhy.Unseen); return; } c.Marker = c.By = next; c.Mark = c.Unseen = 0; c.StageAt = now; _callSeen[j] = -1; return;
        }
        else if (_callSeen[j] >= _tick - 1) c.Mark += Dt;
        if (c.Mark < MathF.Max(0, Oh.Mark)) return; c.Stage = (byte)CallStage.Falling; c.StageAt = now; c.Marker = -1; var fall = MathF.Max(0.1f, Oh.MarkerFall); Launch(MarkerCan, c.SeeX, c.SeeZ, fall, LineBy(c), 0, SkyFrom(c.SeeX, c.SeeZ, now + fall, RoundKind.Marker));
    }

    /// <summary>The line is called off: that stands there a moment, and those still kept for it come home, or stay, and say why (StepStrikes).</summary>
    private static void LineOver(ref CallSlot c, float now, CraftWhy why) { c.Stage = (byte)CallStage.Off; c.StageAt = now; c.Marker = -1; c.Why = why; }
    /// <summary>Whose its rounds are: the man who pointed last; -1: nobody did. The aircraft's Number goes with the round (Flying.Craft).</summary>
    private int LineBy(in CallSlot c) => (uint)c.By < (uint)FirstBug ? c.By : -1;

    /// <summary>The battle second from which something may burst on line c: the smoke has stood long enough by then. Nobody points at it yet: never.</summary>
    private float MayBurst(in CallSlot c)
    {
        if (c.Begun) return 0; var least = MathF.Max(1, _d.Craft.SmokeLeast); var fall = MathF.Max(0.1f, Oh.MarkerFall);
        return (CallStage)c.Stage switch { CallStage.Coming or CallStage.Landing => c.SmokeAt + least, CallStage.Falling => c.StageAt + fall + least, CallStage.Marking when !c.Waits && c.Mark > 0 => _tick * Dt + MathF.Max(0, Oh.Mark - c.Mark) + fall + least, _ => float.MaxValue };
    }

    partial void StepStrikes()
    {
        if (_tick % 10 == 4) StrikeCount(); var now = _tick * Dt; for (var k = 0; k < _strike.Length; k++)
        {
            ref var s = ref _strike[k]; if (s.Call == 0) continue; ref var c = ref _craft[k]; if (c.Number == 0 || Downed(c.Doing)) { if (c.Number != 0 && s.Let > 0 && s.Leg < StrikeLeg.Climbs) PassSpent(ref c, s.Load); /* lost over its line: what it let go doesn't go up with its wreck */ s = default; continue; } var aloft = Aloft(c);
            if (aloft && c.Home) { LeavesLine(k); continue; } // hit, called home, or a Rocket bug: HomeCraft has its reason already
            if (s.Leg == StrikeLeg.Climbs) { if (now - s.Since >= 4) { s = default; HomeCraft(k, HasOn(c, CraftLoad.Crew) ? CraftWhy.None : CraftWhy.Spent); } continue; }
            var j = LineAt(s.Call); if (j < 0 || _calls[j].Stage == (byte)CallStage.Off)
            {
                if (j >= 0) s.Why = _calls[j].Why; var why = s.Why; if (aloft) { LeavesLine(k); HomeCraft(k, why); } else if (s.Leg == StrikeLeg.Hangs) GivenUp(k, why); else if (c.Doing != CraftDoing.Rolling) { s = default; StaysHere(k, why); } continue; // one that rolls can't stop: it comes round and home
            }
            ref var line = ref _calls[j]; LineWay(line, out var dx, out var dz); var from = RunStart(line.X, line.Z, dx, dz, line.Load);
            switch (s.Leg)
            {
                case StrikeLeg.Hangs:
                {
                    if ((_tick + k) % ISimView.TicksPerSecond != 0) break; s.Call = 0; var can = CanFly(k, s.Load); s.Call = line.Serial; if (can) { if (!SentTo(k, line, from)) GivenUp(k, CraftWhy.StripTaken); break; }
                    ShowsLine(ref c, line); var b = BayOf(k); var waited = now - s.Since; var stuck = b < 0 ? CraftWhy.NoLoad : Grounded(k, s.Load); s.Stuck = stuck == CraftWhy.None ? 0 : s.Stuck + 1;
                    if (b < 0 || waited > 5 && !HasOn(c, s.Load) && _bays[b].Want != s.Load) GivenUp(k, CraftWhy.NoLoad); // its hangar is gone, or the player fixed another load
                    else if (s.Stuck > MathF.Max(20, _d.Craft.Before)) GivenUp(k, stuck); else if (waited > (_bays[b].State is BayState.Loading or BayState.Mending ? _d.Strike.Loads : _d.Strike.Hangs)) GivenUp(k, HasOn(c, s.Load) ? CraftWhy.StripCut : CraftWhy.NoLoad); break;
                }
                case StrikeLeg.Leaves:
                {
                    if (aloft) { s.Leg = StrikeLeg.Comes; s.Since = now; break; } if (c.Doing == CraftDoing.Rolling || c.Goes == CraftGoes.OutOn) break; if (c.Goes == CraftGoes.Nowhere) { s = default; StaysHere(k, CraftWhy.StripCut); break; } // it stands there with no way to go: the line isn't kept waiting for it
                    var wait = 2 * MathF.Max(20, _d.Craft.Before); if (now - s.Since > (c.Goes == CraftGoes.OutApron ? wait : 2 * wait) || line.Begun && now + LineIn(k, line) > line.Gone + LateMost) { s = default; StaysHere(k, CraftWhy.StripTaken); } break; // its turn doesn't come; or the others were there already, and the smoke would be gone before it is
                }
                case StrikeLeg.Comes:
                    if (c.Doing == CraftDoing.Climbing || c.Breaks != 0) break; if (c.Aim is not (CraftAim.Go or CraftAim.Circle) || Dist(c.AimX, c.AimZ, from.X, from.Y) > 5) SendCraft(k, from.X, from.Y);
                    if (now - s.Since > MathF.Max(60, _d.Craft.Hold)) { var why = !line.Known && (line.Waits || line.Mark <= 0) ? CraftWhy.Unseen : CraftWhy.NoLine; LeavesLine(k); HomeCraft(k, why); break; }
                    if (line.Begun && s.Let == 0 && s.Tries == 0 && now > line.Gone + LateMost) { LeavesLine(k); HomeCraft(k, CraftWhy.NoLine); break; } // it came too late for the smoke the others bombed by
                    if ((_tick + k) % 4 != 0 || MayBurst(line) == float.MaxValue || Dist(c.X, c.Z, line.X, line.Z) > Dist(from.X, from.Y, line.X, line.Z) + TurnOf(CraftKindOf(c)) * 2) break; if (!LinesUp(c, s, CraftKindOf(c), dx, dz, out var bursts) || now + bursts < MayBurst(line) || TooClose(k, line, _d.Strike.Apart)) break; s.Leg = StrikeLeg.RunsIn; s.Since = now; break; // as soon as it would come onto the line from where it is, and not before the smoke
            }
        }
    }

    /// <summary>It has nothing to do with the line any more. A pass it had begun is spent: what it let go is gone, and the rest of it with it.</summary>
    private void LeavesLine(int k) { if (_strike[k].Let > 0 && _strike[k].Leg is >= StrikeLeg.Comes and < StrikeLeg.Climbs) PassSpent(ref _craft[k], _strike[k].Load); _strike[k] = default; ref var c = ref _craft[k]; c.Doors = 0; c.Firing = false; if (c.Doing == CraftDoing.Attacking) c.Doing = CraftDoing.Flying; }

    /// <summary>CraftDo, come home: a Sparrow that is still on the ground isn't sent after all. One that rolls can't stop: it lets its line go now, and turns for home in its first second in the air (StepStrikes: Call -1 is no
    /// line's). False: none of a line's, or it flies (HomeCraft).</summary>
    private bool StrikeCalledOff(int k)
    {
        if (_strike[k].Call == 0 || Aloft(_craft[k])) return false; if (_strike[k].Leg == StrikeLeg.Hangs) { GivenUp(k, CraftWhy.Told); return true; } if (_craft[k].Doing == CraftDoing.Rolling) { _strike[k].Call = -1; _strike[k].Why = CraftWhy.Told; NoTask(ref _craft[k]); return true; }
        _strike[k] = default; StaysHere(k, CraftWhy.Told); return true;
    }

    // ---- To the view

    /// <summary>CopyCalls, for a line of our Sparrows'. The bugs are told nothing of the load, not even by how wide or how short the line is.</summary>
    private CallNow StrikeNow(in CallSlot c, BattleData.CallData r, CallStage stage, bool bugs, float now)
    {
        float x = c.X, z = c.Z, tx = c.ToX, tz = c.ToZ; if (bugs && c.Load == CraftLoad.BigBomb) { LineWay(c, out var dx, out var dz); var half = MathF.Max(20, _d.Craft.Each) / 2; float mx = (x + tx) / 2, mz = (z + tz) / 2; x = mx - dx * half; z = mz - dz * half; tx = mx + dx * half; tz = mz + dz * half; }
        var over = stage == CallStage.Off; var lead = -1; if (!bugs) { var leg = StrikeLeg.None; for (var k = 0; k < _strike.Length; k++) if (_strike[k].Call == c.Serial && _strike[k].Leg > leg) { leg = _strike[k].Leg; lead = _craft[k].Number; } } var marker = !bugs && stage == CallStage.Marking && (uint)c.Marker < (uint)_b.Length ? _b[c.Marker].Id : -1; var a = _d.Aircraft[(int)CraftKind.Sparrow];
        var may = MayBurst(c); var lands = MathF.Max(c.Lands, may < float.MaxValue ? may : now + WarnFor); // never sooner than the smoke allows
        return new CallNow(c.Serial, c.Number, r.Kind, stage, x, z, tx, tz, over ? 0 : Math.Clamp(lands - now, 0, 999), MathF.Max(0.1f, c.Of), over ? 0 : Math.Clamp(MathF.Max(c.Until, lands) - now, 0, 999), marker, 0, a.Work, bugs ? a.High : PassHeight(c.Load, a), StrikeMark(bugs ? CraftLoad.Bombs : c.Load, x, z, tx, tz), bugs ? CraftLoad.Crew : c.Load, lead);
    }
}
