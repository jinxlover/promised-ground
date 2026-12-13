using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.10 (v0310-spectate, issue 93; docs/v0310/20-aircraft-plan.md 6.8): the aircraft's part of the Spectate battle: the call and air steps of data/spectate.json air.steps.
// THE SCRIPT STANDS FOR THE COMMANDER: each line, circle and lift is one order of kind Call through the script's own door, as a player's click is. No aircraft decides to strike, and nothing here goes round the rules: what
// GuessCall would refuse a player is refused here too.
// - A step is tried each second from its second on, for its patience; then it is left out, and comes round again if it has an every. No step waits for another to be done, and none is tried for ever.
// - One step is looked at in a tick (SceneNext), and a strike that looks for a place tries one a tick (SceneSeeks): so the rules are asked (GuessCall) twice in a tick at the most. The bugs are counted once in a second, for all of them (SceneCounts).
// - A strike goes over the thickest bugs our men can see, never with one of ours inside or near (clear). While it is on its way our men may walk in under it: then it is called off (SceneGuard).
// - Later on a sergeant's request goes before the script's own strikes. It is sent as the window's Send does it (AskSend), once it has stood long enough to be read. Until v0310-asks is in, none is ever made.
// - A strike is done when its first thing has fallen, a lift when its men are there. A line that was called off first (bugs gone, nobody saw it, one of ours walked in), or a trip that turned back, is tried again while the step's patience lasts.
// - The Rocket bug: one at a time. It comes while a Billygoat is over the line and fires at that one until it is down. Nothing is done to the aircraft beforehand: its crew hold their place over the trench, throw the clinker they have and
//   then have none; the first missile that strikes it leaves it little (rocket.worn), and the next brings it down.
// One thread, at the start of a step (Staged). The little that is made is made with an order, never each tick.
public sealed partial class BattleSim
{
    private void SceneAirNow(SpectateStage st)
    {
        if (st.Air is not { } a) return; if (_tick % 5 == 0) { SceneGuard(st); SceneHunts(a, st.Plan.Air.Rocket); } if (_tick % ISimView.TicksPerSecond != 0) { SceneNext(st, a); return; }
        if (_tick >= a.NextFleet) { a.NextFleet = _tick + Ticks(st.Plan.Air.Again); SceneFleet(st); } SceneTurns(st); SceneRocket(st); SceneLifted(st); SceneTunnels(st); /* v0.3.11 (v0311-spectate) */
    }

    /// <summary>The steps' work for this tick: one more place for the strike that looks for one, or else the next step whose second has come. Each is looked at once a second; with many due at once it may be a little later.</summary>
    private void SceneNext(SpectateStage st, SceneAir a)
    {
        if (a.Seeks >= 0) { if (!SceneSeeks(st, a, a.Seeks)) return; var over = a.Seeks; a.Seeks = -1; SceneLooked(st, a, over, false); return; }
        for (var m = 0; m < a.Does.Length; m++)
        {
            var n = (a.First + m) % a.Does.Length; if (_tick < a.Due[n] || _tick < a.Look[n]) continue; a.First = n + 1; a.Look[n] = _tick + ISimView.TicksPerSecond; if (a.Since[n] < 0) a.Since[n] = _tick; var t = st.Plan.Air.Steps[n]; var done = a.Does[n] switch
            {
                SceneDoes.Strike => SceneStrike(st, a, t, n), SceneDoes.Cover => SceneCover(st, t), SceneDoes.Lift => SceneLift(st, t, n), SceneDoes.Medics => SceneMedics(a, t),
                SceneDoes.Answer => SceneAnswer(a, t), SceneDoes.RocketBug => SceneRocketComes(st, SceneWaited(a, n) > st.Plan.Air.Rocket.Alone), SceneDoes.Wounded => SceneWounded(st), SceneDoes.Orbit => SceneOrbit(st, a, t, n), SceneDoes.Nest => SceneNestComes(st, t), _ => true
            };
            if (a.Seeks < 0) SceneLooked(st, a, n, done); return;
        }
    }
    /// <summary>The seconds since this step was first tried, this time round.</summary>
    private float SceneWaited(SceneAir a, int n) => (_tick - a.Since[n]) * Dt;
    /// <summary>A step was looked at. Done, or its patience is over: the next time round it has another load, or comes down the other way.</summary>
    private void SceneLooked(SpectateStage st, SceneAir a, int n, bool done)
    {
        var t = st.Plan.Air.Steps[n]; if (!done && SceneWaited(a, n) < t.Patience) return; a.Since[n] = -1; a.Line[n] = 0; a.Turn[n] = (a.Turn[n] + 1) & 0xFFFF; a.Due[n] = t.Every > 0 ? _tick + Ticks(t.Every) : long.MaxValue;
    }

    /// <summary>The first row of calls of this kind that may be called, or -1.</summary>
    private int SceneCall(CallKind kind) { for (var n = 0; n < _d.Calls.Length; n++) if (_d.Calls[n].Kind == kind && _d.Calls[n].CanCall) return n; return -1; }
    /// <summary>What the rules say to a call, asked as our side asks it.</summary>
    private CallGuess SceneAsks(in Told o) { var was = Through(Side.Humans); try { return GuessCall(o); } finally { _viewAs = was; } }
    /// <summary>The call is given. True: it was taken.</summary>
    private bool SceneCalls(in Told o) { _callWhy = CallUnknown; Say(o); return _callWhy == ""; }

    // ---- Strikes

    /// <summary>A strike step: its line is given, and the step waits until something has fallen on it (Line -1, by SceneGuard). Called off before that: a place is looked for anew (SceneSeeks, from the next tick on).</summary>
    private bool SceneStrike(SpectateStage st, SceneAir a, SpectatePlan.AirStep t, int n)
    {
        if (a.Line[n] < 0) return true; if (a.Line[n] > 0 && LineAt(a.Line[n]) is var j and >= 0 && _calls[j].Stage != (byte)CallStage.Off) return false; a.Line[n] = 0; var load = a.Loads[n][a.Turn[n] % a.Loads[n].Length];
        var row = SceneCall(CallKind.Strike); if (row < 0) return false; if (t.Every > 0 && _ask.Number != 0 && _ask.State == AskState.Asking) return false; /* the sergeant first */ if (ReadyWith(load) == 0 && HangsFor(load, false, out _) < 0) return false; // nobody could fly it: the land isn't looked at
        if (t.RocketBug)
        {
            var m = -1; for (var k = 0; k < _rocketMarks.Length && m < 0; k++) if (a.Rocket != 0 && _rocketMarks[k].Id == a.Rocket && MarkFresh(_rocketMarks[k])) m = k; if (m < 0) return false; var o = new Told(OrderKind.Call, -1, _rocketMarks[m].X, _rocketMarks[m].Z, _rocketMarks[m].X, _rocketMarks[m].Z, What: row, Dir: (byte)load);
            var g = SceneAsks(o); var was = _callSerial; if (g.Can && g.Ours == 0 && SceneCalls(o) && _callSerial != was) a.Line[n] = _callSerial; return false;
        }
        SceneCounts(st, a); a.Load = load; a.From = st.Mid; a.Near = SceneNear(t, load); a.Many = SceneCrowds(st, a, a.Near, t.To, t.Wide); a.Next = 0; a.Soon = -1; a.Through = false; a.Seeks = n; return false;
    }
    /// <summary>One tick of looking for a place for step n's line: over the thickest bugs before the line, one crowd after the other; with none there over those that broke through; with none at all, and a step that is sure, at its From.
    /// True: it is over, the line is given (Line) or there is no place for it now. A dozen ticks or so at the longest.</summary>
    private bool SceneSeeks(SpectateStage st, SceneAir a, int n)
    {
        var air = st.Plan.Air; var t = air.Steps[n]; var load = a.Load; var row = SceneCall(CallKind.Strike); if (row < 0) return true; var smoke = load == CraftLoad.Smoke;
        if (a.Next < a.Many)
        {
            if (a.Soon < 0) { a.Soon = SceneSoon(st, row, load, a.Spots[0]); return false; } var at = SceneLeads(st, a.From, a.Spots[a.Next++], a.Near, a.Soon);
            if (smoke) at -= st.Ahead * MathF.Min(air.Wall, MathF.Max(0, Vector2.Dot(at - a.From, st.Ahead) - a.Near)); return SceneGives(st, a, t, n, row, at); // a wall of smoke: nearer to us than they are
        }
        if (!smoke && !a.Through && a.Many == 0) // none before the line: those that broke through, between it and the ship
        {
            a.Through = true; var b = air.Through; var gap = Dist(_w!.Ship.X, _w.Ship.Z, st.Mid.X, st.Mid.Y) - b.Back; if (gap > b.Least && gap > b.From) { a.From = new Vector2(_w.Ship.X, _w.Ship.Z); a.Near = b.From; a.Many = SceneCrowds(st, a, b.From, gap, t.Wide); if (a.Many > 0) return false; }
        }
        if (t.Sure && (smoke || SceneWaited(a, n) > air.SureAfter)) SceneGives(st, a, t, n, row, st.Mid + st.Ahead * SceneNear(t, load)); return true;
    }
    /// <summary>The line of step n is given over this place, if it can be flown there. True: it was.</summary>
    private bool SceneGives(SpectateStage st, SceneAir a, SpectatePlan.AirStep t, int n, int row, Vector2 at) { var was = _callSerial; if (!SceneLine(st, a, t, row, a.Load, at)) return false; if (_callSerial != was) a.Line[n] = _callSerial; return true; }

    /// <summary>The seconds until the first of this load would burst there, as the rules guess them.</summary>
    private float SceneSoon(SpectateStage st, int row, CraftLoad load, Vector2 at) { var half = st.Across * (load == CraftLoad.BigBomb ? 10 : PartLong(load) / 2); var g = SceneAsks(new Told(OrderKind.Call, -1, at.X - half.X, at.Y - half.Y, at.X + half.X, at.Y + half.Y, What: row, Dir: (byte)load)); return g.Seconds > 0 ? g.Seconds : st.Plan.Air.Soon; }
    /// <summary>Where a crowd that stands at at, ahead of mid, will be by then: it comes on at air.pace, no nearer than near metres. While the bugs draw off: where it stands.</summary>
    private Vector2 SceneLeads(SpectateStage st, Vector2 mid, Vector2 at, float near, float seconds) => st.On.Ebb ? at : at - st.Ahead * MathF.Min(seconds * st.Plan.Air.Pace, MathF.Max(0, Vector2.Dot(at - mid, st.Ahead) - near));

    /// <summary>From how far ahead of the line on this load may fall now: the step's From, less by night, as our men see no further than their share of it then, but never so near that they are in its danger.</summary>
    private float SceneNear(SpectatePlan.AirStep t, CraftLoad load) => Math.Clamp(t.From * _sightNow, MathF.Min(t.To, SceneLeast(t, load)), t.To);
    /// <summary>How far from our line the middle of a strike with this load is at the least (m).</summary>
    private float SceneLeast(SpectatePlan.AirStep t, CraftLoad load) => (LoadRow(load)?.Wide ?? 10) / 2 + StrikeDanger(load) + t.Clear;

    /// <summary>A line of so many Sparrows over this place, along our front; the other way if the map leaves no room. Not with one of ours in its danger and clear metres more, nor near a building of ours.</summary>
    private bool SceneLine(SpectateStage st, SceneAir a, SpectatePlan.AirStep t, int row, CraftLoad load, Vector2 at)
    {
        var half = load == CraftLoad.BigBomb ? 5 : PartLong(load) / 2 * t.Sparrows; Vector2 from = at - st.Across * half, to = at + st.Across * half; if (load != CraftLoad.Smoke && (Inside(StrikeMark(load, from.X, from.Y, to.X, to.Y), StrikeDanger(load) + t.Clear, Side.Humans) > 0 || SceneBuilt(a, from, to, SceneLeast(t, load)))) return false;
        for (var turn = 0; turn < 2; turn++)
        {
            var o = load == CraftLoad.BigBomb ? new Told(OrderKind.Call, -1, at.X, at.Y, at.X + st.Across.X * (turn == 0 ? 20 : -20), at.Y + st.Across.Y * (turn == 0 ? 20 : -20), What: row, Dir: (byte)load) : turn == 0 ? new Told(OrderKind.Call, -1, from.X, from.Y, to.X, to.Y, What: row, Dir: (byte)load) : new Told(OrderKind.Call, -1, to.X, to.Y, from.X, from.Y, What: row, Dir: (byte)load);
            var g = SceneAsks(o); if (g.Can && (load == CraftLoad.Smoke || g.Ours == 0)) return SceneCalls(o); if (g.Why != TooNearEdge) return false;
        }
        return false;
    }

    /// <summary>A building of ours that isn't a line (wire, trench) stands within r metres of the line from a to b, as they stood at the last count.</summary>
    private static bool SceneBuilt(SceneAir air, Vector2 a, Vector2 b, float r)
    {
        var way = b - a; var len = MathF.Max(1, way.Length()); way /= len; for (var n = 0; n < air.Builts; n++) { var s = air.Built[n]; var to = new Vector2(s.X, s.Y) - a; var at = Math.Clamp(Vector2.Dot(to, way), 0, len); if (Vector2.Distance(to, way * at) < r + s.Z) return true; } return false;
    }

    // ---- Where the bugs are: counted once in a second, for all the steps

    /// <summary>How many crowds a strike looks at, the thickest first; and the side of a square of the count (m).</summary>
    private const int SceneSpots = 5, SceneBin = 5;

    /// <summary>The count's squares lie along the way from the ship to the bugs, as far as any strike step looks. Made once.</summary>
    private void SceneTable(SpectateStage st, SceneAir a)
    {
        float wide = 0, to = 0; for (var n = 0; n < a.Does.Length; n++) if (a.Does[n] == SceneDoes.Strike) { wide = MathF.Max(wide, st.Plan.Air.Steps[n].Wide); to = MathF.Max(to, st.Plan.Air.Steps[n].To); } if (wide <= 0) return; var cell = st.Plan.Barrage.Cell; a.Ship = new(_w!.Ship.X, _w.Ship.Z);
        a.Deep = (int)Math.Clamp((Vector2.Dot(st.Mid - a.Ship, st.Ahead) + to + cell) / SceneBin + 1, 1, 1024); a.Wide = (int)Math.Clamp((wide + cell) / SceneBin + 1, 2, 1024) & ~1; a.Bugs = new int[a.Deep * a.Wide]; a.Hard = new int[a.Deep * a.Wide]; a.Built = new Vector3[IWar.MostBuildings];
    }
    /// <summary>The living bugs by square, the great armoured ones among them once more, and where our buildings stand: for whichever strike looks for a place first; the others in the same second read what it found.</summary>
    private void SceneCounts(SpectateStage st, SceneAir a)
    {
        if (_tick < a.Counted) return; a.Counted = _tick + ISimView.TicksPerSecond; Array.Clear(a.Bugs); Array.Clear(a.Hard); var half = a.Wide * SceneBin / 2f; for (var i = FirstBug; i < _b.Length; i++)
        {
            ref readonly var v = ref _b[i]; if (v.Side != Side.Bugs || !v.Able || v.Gone) continue; var d = new Vector2(v.X, v.Z) - a.Ship; float fwd = Vector2.Dot(d, st.Ahead), side = Vector2.Dot(d, st.Across) + half; if (fwd < 0 || side < 0) continue;
            int r = (int)(fwd / SceneBin), c = (int)(side / SceneBin); if (r >= a.Deep || c >= a.Wide) continue; a.Bugs[r * a.Wide + c]++; if (HardBug(v)) a.Hard[r * a.Wide + c]++;
        }
        a.Builts = 0; var all = _w!.Buildings; for (var n = 0; n < all.Count && a.Builts < a.Built.Length; n++) { var s = all[n]; if (s.Side != Side.Humans || s.Ruin || s.Long > 0) continue; var d = KindOf(s); a.Built[a.Builts++] = new(s.X, s.Z, MathF.Max(d.HalfWide, d.HalfDeep)); }
    }

    /// <summary>The middles (Spots) of the thickest crowds between from and to metres ahead of a place (From) and wide metres across, the thickest first, from the last count, put together in the barrage's squares, three beside each other (a line
    /// is as long). For rockets a great armoured one counts for air.hard. How many there are.</summary>
    private int SceneCrowds(SpectateStage st, SceneAir a, float from, float to, float wide)
    {
        var cell = st.Plan.Barrage.Cell; var deep = Math.Clamp((int)MathF.Ceiling((to - from) / cell), 1, 64); var across = Math.Clamp((int)MathF.Ceiling(wide / cell), 1, 64); var count = st.Count.AsSpan(0, deep * across); count.Clear(); // the same table as the barrage's: both use it up in one call
        var mid = a.From; float ahead = Vector2.Dot(mid - a.Ship, st.Ahead) + from, left = Vector2.Dot(mid - a.Ship, st.Across) - across * cell / 2, half = a.Wide * SceneBin / 2f; var more = a.Load == CraftLoad.Rockets ? st.Plan.Air.Hard - 1 : 0;
        for (var y = Math.Max(0, (int)(ahead / SceneBin)); y < a.Deep; y++)
        {
            var fwd = (y + 0.5f) * SceneBin - ahead; if (fwd < 0) continue; var r = (int)(fwd / cell); if (r >= deep) break;
            for (var x = 0; x < a.Wide; x++) { var here = a.Bugs[y * a.Wide + x]; if (here == 0) continue; var side = (x + 0.5f) * SceneBin - half - left; if (side < 0) continue; var c = (int)(side / cell); if (c >= across) break; count[r * across + c] += here + more * a.Hard[y * a.Wide + x]; }
        }
        var into = a.Spots; var n = 0; for (; n < into.Length; n++)
        {
            int best = -1, most = 0; for (var r = 0; r < deep; r++) for (var c = 0; c < across; c++) { var here = count[r * across + c]; if (here <= 0) continue; var sum = here + (c > 0 ? Math.Max(0, count[r * across + c - 1]) : 0) + (c + 1 < across ? Math.Max(0, count[r * across + c + 1]) : 0); if (sum > most) { most = sum; best = r * across + c; } } if (best < 0) break;
            into[n] = mid + st.Ahead * (from + (best / across + 0.5f) * cell) + st.Across * ((best % across + 0.5f) * cell - across * cell / 2); for (var r = -1; r <= 1; r++) for (var c = -1; c <= 1; c++) { int y = best / across + r, x = best % across + c; if (y >= 0 && y < deep && x >= 0 && x < across) count[y * across + x] = 0; }
        }
        return n;
    }

    /// <summary>Four times a second: a step whose line something has fallen on is done. And a Sparrow that is about to fly over one of ours, who walked in under its line and isn't out yet, is called home with its load. Only the script's battle needs it: a player looks for himself.</summary>
    private void SceneGuard(SpectateStage st)
    {
        var a = st.Air!; for (var n = 0; n < a.Line.Length; n++) if (a.Line[n] > 0 && a.Does[n] == SceneDoes.Strike && LineAt(a.Line[n]) is var i and >= 0 && _calls[i].Begun) a.Line[n] = -1;
        var guard = st.Plan.Air.Guard; for (var k = 0; k < _strike.Length; k++)
        {
            ref readonly var s = ref _strike[k]; if (s.Call == 0 || s.Let > 0 || s.Leg is not (StrikeLeg.Comes or StrikeLeg.RunsIn) || s.Load == CraftLoad.Smoke || LineAt(s.Call) is not (var j and >= 0) || _calls[j].Waits) continue; if (LineIn(k, _calls[j]) - Before(s.Load) / MathF.Max(20, _d.Aircraft[(int)CraftKind.Sparrow].Work) > guard) continue;
            if (Inside(StrikeMark(s.Load, s.X, s.Z, s.ToX, s.ToZ), StrikeDanger(s.Load), Side.Humans) > 0) Say(new Told(OrderKind.CraftDo, _craft[k].Number, What: (int)CraftJob.ComeHome));
        }
    }

    // ---- The circle

    /// <summary>One Billygoat over the line. It goes back there by itself after each reload; a new call is given only when none has a circle any more, as it was lost.</summary>
    private bool SceneCover(SpectateStage st, SpectatePlan.AirStep t)
    {
        for (var k = 0; k < _cover.Length; k++) if (_cover[k].On && _craft[k].Number != 0) return true; var row = SceneCall(CallKind.Cover); if (row < 0) return false; var at = st.Mid + st.Ahead * t.Ahead + st.Across * t.Across; var o = new Told(OrderKind.Call, -1, at.X, at.Y, at.X + t.Round, at.Y, What: row); return SceneAsks(o).Can && SceneCalls(o); // asked first: an order that is refused would stand in the recording each time
    }

    // ---- Lifts

    /// <summary>A rifle squad nobody's post needs where it stands is flown to an empty post of the line, or to the step's place: landed behind it, or down the ropes into it. Only when a lifter is free now, so no trips wait in a line.</summary>
    private bool SceneLift(SpectateStage st, SpectatePlan.AirStep t, int n)
    {
        var a = st.Air!; if (a.Line[n] != 0) return a.Line[n] < 0; /* its squad is on its way, or it is there (SceneLifted) */ var turn = a.Turn[n]; var row = SceneCall(CallKind.Lift); if (row < 0) return false; TripSize(); var ropes = t.Way == "ropes" || t.Way == "turns" && turn % 2 == 1; var place = st.Mid + st.Ahead * t.Ahead + st.Across * t.Across; int who = -1, post = -1; var kept = false;
        for (var k = 0; k < Infantry; k++)
        {
            var q = _squads[k]; if (q.Used == 0 || q.Trade != Trade.Soldiers || q.Carried || q.Enter >= 0 || q.Able < st.Plan.Economy.Replace.Least || SceneFlown(k) || a.Lifted[k] != 0 /* its last trip isn't cleared up yet (SceneLifted) */ || Vector2.Dot(new Vector2(q.X, q.Z) - st.Mid, st.Ahead) > -t.Behind) continue; var waits = SceneKept(a, k); if (who >= 0 && (kept || !waits)) continue;
            var has = -1; for (var p = 0; p < st.Posts && has < 0; p++) if (st.PostSquad[p] == k && st.PostId[p] == _b[q.First].Id) has = p; if (has >= 0 && st.PostLine[has] >= 0 && Find(st.PostLine[has]) is { } on && KindOf(on).Does == Purpose.Bunker) continue; who = k; post = has; kept = waits; // one on its way to a post it has goes there quicker; one for a bunker walks in
        }
        if (who < 0 || FreeLifter(_squads[who].X, _squads[who].Z, false) < 0) return false; for (var p = 0; p < st.Posts && post < 0; p++) if (st.PostSquad[p] < 0 && st.PostLine[p] < 0) post = p; // a place in the lines that were dug at the start
        var to = post >= 0 ? new Vector2(st.PostX[post], st.PostZ[post]) : place; var down = ropes ? to : to - st.Ahead * t.Back; if (!Flies(down)) { down = place; if (!Flies(down)) return false; } var first = _b[_squads[who].First].Id; a.Kept[who] = 0; a.Lifted[who] = first + 1; a.To[who] = post + 1; a.Goal[who] = down; a.Line[n] = who + 1; if (post >= 0) { st.PostSquad[post] = who; st.PostId[post] = first; } return false;
        bool Flies(Vector2 at) { if (RingAt(at.X, at.Y) >= 0 || RingAt(_squads[who].X, _squads[who].Z) >= 0) return false; /* not into a known Rocket bug's reach: everybody aboard would die */ var o = new Told(OrderKind.Call, who, at.X, at.Y, at.X, at.Y, What: row, Dir: (byte)(ropes ? 1 : 0)); return SceneAsks(o).Can && SceneCalls(o); }
    }
    /// <summary>It is on a Lifter Mach 1's trip, waiting for it or aboard.</summary>
    private bool SceneFlown(int k) => (uint)k < (uint)_tripOf.Length && TripAt(_tripOf[k]) >= 0;
    /// <summary>It still waits for its lift: the same men as when it was put there.</summary>
    private bool SceneKept(SceneAir a, int k) => a.Kept[k] != 0 && _b[_squads[k].First].Id + 1 == a.Kept[k];
    /// <summary>Replace: this squad isn't to be given a post: it waits for a lift, or is on one.</summary>
    private bool SceneBusy(SpectateStage st, int k) => SceneFlown(k) || st.Air is { } a && SceneKept(a, k);

    /// <summary>Whoever was flown goes to its post once the trip is over, however it ended: from where it was let out, or on foot all the way. The step that sent it is done if it was let out there (air.there); else it is flown again, or another one.</summary>
    private void SceneLifted(SpectateStage st)
    {
        var a = st.Air!; if (_tick * Dt > st.Plan.Air.Keep && _tick * Dt <= st.Plan.Air.Keep + 1) Array.Clear(a.Kept); /* no lift came for them in all that time: they are free like any other */ for (var k = 0; k < Infantry && k < a.Lifted.Length; k++)
        {
            if (a.Lifted[k] == 0) continue; var same = _squads[k].Used > 0 && _b[_squads[k].First].Id + 1 == a.Lifted[k]; if (same && (SceneFlown(k) || _squads[k].Carried)) continue; var post = a.To[k] - 1; a.Lifted[k] = a.To[k] = 0;
            var came = same && Dist(_squads[k].X, _squads[k].Z, a.Goal[k].X, a.Goal[k].Y) < st.Plan.Air.There; for (var n = 0; n < a.Line.Length; n++) if (a.Does[n] == SceneDoes.Lift && a.Line[n] == k + 1) { a.Line[n] = came ? -1 : 0; if (same && !came && _tick * Dt < st.Plan.Air.Keep) a.Kept[k] = _b[_squads[k].First].Id + 1; }
            if (!same || post < 0 || post >= st.Posts || st.PostSquad[post] != k || Standing(_squads[k]) == 0) continue; Say(new Told(OrderKind.Move, k, st.PostX[post], st.PostZ[post]));
        }
    }

    // ---- The Medic team's own Lifter Mach 1

    /// <summary>A Medic team is sent aboard a lifter that stands in its bay, by the order that puts a squad in a truck; from then on that aircraft goes for the wounded by itself (v0310-medics-lifter).
    /// No team left: the ship makes one. True: one has a team.</summary>
    private bool SceneMedics(SceneAir a, SpectatePlan.AirStep t)
    {
        var lifter = -1; for (var k = 0; k < _craft.Length; k++) { ref readonly var c = ref _craft[k]; if (!IsLifter(c)) continue; if (c.Medics > 0 || LinkedTo(c.Number) is var has and >= 0 && _squads[has].Able > 0) return true; if (HangarAt(c.Hangar) is var h and >= 0 && InBay(c, _hangars[h]) && TripOfCraft(c.Number) < 0) lifter = k; } if (_tick < a.BoardAgain || lifter < 0) return false;
        var team = -1; for (var k = 0; k < Infantry && team < 0; k++) if (_squads[k] is { Trade: Trade.Medics, Used: > 0, Able: > 1, Carried: false, Band: < 0 } q && !LivesAboard(q)) team = k; if (team < 0) { SceneMakes(Made.MedicTeam); return false; }
        a.BoardAgain = _tick + Ticks(t.After); Say(new Told(OrderKind.Move, team, _craft[lifter].X, _craft[lifter].Z, What: 2)); return false; // looked at again in a second
    }

    /// <summary>Men lie bandaged beside the battle, too far from a bed for anybody on foot: once, near the start.</summary>
    private bool SceneWounded(SpectateStage st)
    {
        var w = st.Plan.Air.Wounded; for (var n = 0; n < 8; n++)
        {
            var at = st.Mid - st.Ahead * (w.Back + n / 2 * w.Step) + st.Across * (n % 2 == 0 ? w.Across : -w.Across); if (!SceneOpen(at, 60)) continue; if (RaiseSquad(Trade.Soldiers, w.Squad, at.X, at.Y) is not (var k and >= 0)) return false; var q = _squads[k]; var left = Math.Min(w.Many, q.Count);
            for (var pass = 0; pass < 2; pass++) for (var i = q.First; i < q.First + q.Count && left > 0; i++) // its medic first, or he would see to them
            {
                ref var b = ref _b[i]; if (!b.Able || b.Role == Role.Medic != (pass == 0)) continue; b.Heavy = true; b.Hp = w.Health; b.Bleed = 0; GoesDown(i, ref b); b.Stable = true; b.Marks |= BodyMarks.Bandaged; left--;
            }
            return true;
        }
        return true;
    }

    // ---- A sergeant's request

    /// <summary>The request that stands is sent as it was asked, once it could be read: what the window's Send does. Not with ours inside, and not when the rules say no.</summary>
    private bool SceneAnswer(SceneAir a, SpectatePlan.AirStep t)
    {
        if (_ask.Number == 0 || _ask.State != AskState.Asking) return false; if (a.Ask != _ask.Number) { a.Ask = _ask.Number; a.AskSince = _tick; } if ((_tick - a.AskSince) * Dt < t.After) return false;
        var o = new Told(OrderKind.AskSend, _ask.Number); /* Dir 0: his own load */ var g = SceneAsks(o); if (!g.Can || g.Ours > 0) return false; Say(o); return true;
    }

    // ---- The Rocket bug

    /// <summary>It is put down with its nest behind the bugs' front, or called back from home; the Billygoat over the line is the one it goes for. anyway: none is there, and it has been waited for long enough.</summary>
    private bool SceneRocketComes(SpectateStage st, bool anyway)
    {
        var a = st.Air!; var r = st.Plan.Air.Rocket; if (_craft.Length == 0 || SnufferKind < 0) return true; if (a.Rocket != 0 && SceneRocketAt(a) < 0) return false; /* the last one has just died: its nest goes to the waves first (SceneRocket, within a second) */ var goat = -1; for (var k = 0; k < _cover.Length; k++) if (_cover[k].On && _cover[k].Near && _craft[k].Number != 0 && !_craft[k].Home && _craft[k].EnginesOut == 0 && _craft[k].Breaks == 0 && _cover[k].Over < Cv.Over - r.Left) goat = k; if (goat < 0 && !anyway) return false;
        for (var n = 0; n < 9; n++)
        {
            var at = st.Mid + st.Ahead * r.Out + st.Across * (r.Across + (n + 1) / 2 * (n % 2 == 0 ? r.Step : -r.Step)); if (!SceneOpen(at, 60) || CountNear(at.X, at.Y, r.Clear, Side.Humans) > 0) continue;
            if (SceneRocketAt(a) is var i and >= 0) { if (_houses[_b[i].Group] is { } h) GiveHouse(h, new Told(OrderKind.Move, 0, at.X, at.Y)); }
            else
            {
                if (!SceneRoom(st, r.Size)) return false; var k = RaiseHouse(r.Size, SeamOf(_dice.Below(64)), at.X, at.Y, -1, NestSnuffer); if (k < 0) return false; SceneRaised(k); var h = _houses[k]; h.Awake = true; i = SnufferOf(h); if (i < 0) { if (SceneJoins(st, k) is var plain and >= 0) SceneAtLine(st, plain); return true; } a.Rocket = _b[i].Id; a.Nest = k; GiveHouse(h, new Told(OrderKind.Move, 0, at.X, at.Y)); h.Because = Why.PlanOrdered;
            }
            a.Home = a.Fell = false; a.Worn = 0; a.Until = _tick + Ticks(r.Stays); a.Grows = 0; a.WornAt = _tick; if (goat >= 0) SceneGoesFor(a, goat); return true;
        }
        return false;
    }

    /// <summary>The script's Rocket bug: its place in the list of bodies, -1 when it is dead.</summary>
    private int SceneRocketAt(SceneAir a) => a.Rocket != 0 && SlotOf(a.Rocket) is var i and >= 0 && SnufferLives(i) ? i : -1;

    /// <summary>It is to bring this one down. Nothing is done to the aircraft.</summary>
    private void SceneGoesFor(SceneAir a, int k) { ref readonly var c = ref _craft[k]; a.Worn = c.Number; a.WornAt = _tick; a.WornHp = c.Hp; if (_cover[k].On) _cover[k].Dares = a.Rocket; }

    /// <summary>LookOut (CraftDodge.cs): the crew of the one the script's Rocket bug is after hold their place: they throw their clinker, and don't dive away. Only in this battle.</summary>
    private bool SceneHolds(int number) => _stage?.Air is { Rocket: not 0, Fell: false, Home: false } a && a.Worn == number;

    /// <summary>Four times a second, until it has brought one down: it goes for that one first, stays where it stands between its missiles, and grows a new one every darts seconds (no Basket bug comes). That one has boxes of clinker to throw at the most, isn't sent home only because
    /// its time is over, and goes back over the line when it was mended. The moment a missile has struck it, it has no more than worn of its health left: the next one brings it down.</summary>
    private void SceneHunts(SceneAir a, SpectatePlan.RocketPart r)
    {
        if (a.Rocket == 0 || a.Home || a.Fell || SceneRocketAt(a) is not (var i and >= 0) || (uint)i >= (uint)_snuff.Length || _snuff[i].Id != _b[i].Id) return; ref var w = ref _snuff[i]; w.Fired = 0; w.Asked = a.Worn;
        if (w.Darts >= Sn.Darts) a.Grows = 0; else { a.Grows += 5 * Dt; var part = a.Grows / MathF.Max(1, r.Darts); w.Grow = part >= 1 ? Dt / 2 : MathF.Max(3 * Dt, MathF.Max(1, Sn.Regrow) * (1 - part)) + 5 * Dt; if (part >= 1) a.Grows = 0; } // GrowDart finishes it in this very tick
        if (a.Worn == 0 || CraftAt(a.Worn) is not (var k and >= 0)) return; ref var c = ref _craft[k]; if (c.Hp <= 0) return; if (a.WornHp - c.Hp >= Sn.Damage / 2) c.Hp = MathF.Min(c.Hp, MathF.Max(1, CraftKindOf(c).Health * r.Worn)); a.WornHp = c.Hp; if (Aloft(c)) c.Boxes = Math.Min(c.Boxes, r.Boxes);
        if (_cover[k].On) { _cover[k].Dares = a.Rocket; if (!c.Home) _cover[k].Over = MathF.Min(_cover[k].Over, MathF.Max(0, Cv.Over - 5)); }
    }

    /// <summary>Once a second while it is there: its missiles, the aircraft it is to bring down, and its way home when its time is over or its nest's way to the line when it is dead.</summary>
    private void SceneRocket(SpectateStage st)
    {
        var a = st.Air!; if (a.Rocket == 0) return; var r = st.Plan.Air.Rocket; if (a.Worn != 0 && !a.Fell && (CraftAt(a.Worn) is var w && (w < 0 || _craft[w].Hp <= 0 || Downed(_craft[w].Doing)))) a.Fell = true;
        if (SceneRocketAt(a) is not (var i and >= 0)) // dead: the rest of its nest goes at the line with the others
        {
            var k = a.Nest; a.Rocket = 0; a.Nest = -1; if ((uint)k >= (uint)_houses.Length || _houses[k] is not { Used: > 0 } || _houses[k].Able == 0 && !Held(k) /* nobody left, above the ground or below it */ || (uint)k < (uint)_hive.PlaceOf.Length && _hive.PlaceOf[k] >= 0 || Array.IndexOf(st.Nest, k, 0, st.Nests) >= 0) return; if (SceneJoins(st, k) is var n and >= 0) { if (st.On.Ebb) st.Aim[n] = SceneOff; else SceneAtLine(st, n); } return;
        }
        if (_tick >= a.Until) { if (a.Home) return; a.Home = true; GiveHouse(_houses[_b[i].Group], new Told(OrderKind.Move, 0, _w!.Hive.X, _w.Hive.Z)); return; }
        if (a.Fell) return; float x = _b[i].X, z = _b[i].Z; if (a.Worn != 0) { if (CraftAt(a.Worn) is var now and >= 0 && InReach(_craft[now])) { a.WornAt = _tick; return; } if ((_tick - a.WornAt) * Dt < r.WornEvery) return; } // it has been out of reach for long: another one, if there is one. Never one with people aboard
        var next = -1; for (var k = 0; k < _craft.Length; k++) { ref readonly var c = ref _craft[k]; if (c.Number == 0 || IsLifter(c) || c.Hp <= 0 || c.Home || c.Breaks != 0 || c.EnginesOut != 0 || !InReach(c) || next >= 0 && _cover[next].On) continue; next = k; } /* a Billygoat over its circle rather than a Sparrow that flies by */ if (next >= 0) SceneGoesFor(a, next);
        bool InReach(in CraftSlot c) => c.Doing is CraftDoing.Flying or CraftDoing.Circling or CraftDoing.Attacking or CraftDoing.Hovering && Dist(c.X, c.Z, x, z) is var d && d <= Sn.Reach * r.Within && d >= Sn.Least * r.Beyond;
    }
}
