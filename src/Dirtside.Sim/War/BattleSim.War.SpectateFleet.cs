using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.10 (v0310-spectate, issue 93; plan 20, 6.8): the Spectate battle's airfield, and how it is kept up.
// SceneLays, once, before the first tick: the research, a full strip with its hangars, crewed and filled, and an aircraft in each bay, or in the air. Laid, not built: by the rules' own ways (StripDrawOrder, the hangar's own places,
// RaiseCraft, GiveBay, the hangar's work), as F12's airfield is (BattleSim.War.AirfieldCheat.cs). Where it lies is looked for on the land as it is, with the starter kit standing on it.
// SceneFleet, every air.again seconds: a hangar that fell is ordered again, an aircraft that was lost is made again, with the player's own orders, so the rules decide what it takes.
// Anything that isn't there (no row, no ground that will do, no bay) is left out, and the battle goes on without it. One thread, between steps or at the start of one.
public sealed partial class BattleSim
{
    /// <summary>What the script of the aircraft keeps. Names nobody by place alone: aircraft and buildings by Number, men and squads by a man's Id, none of which is ever used again. It ends with the battle.</summary>
    private sealed class SceneAir(int steps, int squads)
    {
        /// <summary>The strip's Number, 0: none could be laid. Hangar: its row in war.json buildings, -1 none. Kinds: by air.craft, the aircraft's row in craft.json, -1 one the game doesn't know; Makes: its row in makes.</summary>
        public int Strip, Hangar = -1; public int[] Kinds = [], Makes = []; public long NextFleet;
        /// <summary>By step: what it does, the tick it is due (long.MaxValue: not again), the tick it was first tried (-1: not yet), how often it came round, and a strike's loads.</summary>
        public readonly SceneDoes[] Does = new SceneDoes[steps]; public readonly long[] Due = new long[steps], Since = new long[steps]; public readonly int[] Turn = new int[steps]; public readonly CraftLoad[][] Loads = new CraftLoad[steps][];
        /// <summary>By squad: the first man's Id + 1 of a squad kept for the lifts (Kept), and of one that a Lifter Mach 1 was told to bring (Lifted; To: its post's place in the list, + 1). 0: nothing. Another man there now: it counts as nothing.</summary>
        public readonly int[] Kept = new int[squads], Lifted = new int[squads], To = new int[squads];
        /// <summary>The Rocket bug: its Id (0: none), its nest's number, the tick its stay is over, whether it was sent home, when its missiles are filled up next. Worn: the aircraft it is to bring down (its Number, 0 none), since WornAt; Fell: one came down.</summary>
        public int Rocket, Nest = -1, Worn; public long Until, NextDarts, WornAt; public bool Home, Fell;
        /// <summary>The sergeant's request that stands (its Number) and since when the script has seen it. The Medic team's order to go aboard: the tick it may be given again.</summary>
        public int Ask; public long AskSince, BoardAgain;
        /// <summary>The guests: aircraft that came for one line each and leave by the map's edge (their Numbers, 0: gone, or it lives here now); Leaves: it is on its way out.</summary>
        public int[] Guest = []; public bool[] Leaves = [];
    }
    /// <summary>What a step of the aircraft's script does. Nothing: a name the game doesn't know, so the step is left out.</summary>
    private enum SceneDoes : byte { Nothing, Strike, Cover, Lift, Medics, Answer, RocketBug, Wounded }

    /// <summary>Stage's part for the aircraft.</summary>
    private void SceneLays(SpectateStage st)
    {
        var p = st.Plan.Air; var a = st.Air = new SceneAir(p.Steps.Length, _squads.Length); foreach (var name in p.Knows) if (MakeNamed(name) is var m and >= 0 && _d.Makes[m].Made == Made.Research) _w!.Known.Add(name);
        for (var n = 0; n < p.Steps.Length; n++)
        {
            var t = p.Steps[n]; a.Since[n] = -1; a.Does[n] = t.Call is { } call ? call switch { "strike" => SceneDoes.Strike, "cover" => SceneDoes.Cover, "lift" => SceneDoes.Lift, _ => SceneDoes.Nothing } : t.Air switch { "medics" => SceneDoes.Medics, "answer" => SceneDoes.Answer, "rocketBug" => SceneDoes.RocketBug, "wounded" => SceneDoes.Wounded, _ => SceneDoes.Nothing };
            a.Loads[n] = [.. t.Loads.Select(l => Enum.TryParse<CraftLoad>(l, true, out var load) && load is > CraftLoad.Crew and < CraftLoad.Ship ? load : CraftLoad.Crew).Where(l => l != CraftLoad.Crew)]; if (a.Does[n] == SceneDoes.Strike && a.Loads[n].Length == 0) a.Does[n] = SceneDoes.Nothing;
            a.Due[n] = a.Does[n] == SceneDoes.Nothing ? long.MaxValue : Ticks(t.At);
        }
        a.Kinds = [.. p.Craft.Select(c => CraftRow(c.Kind))]; a.Makes = [.. p.Craft.Select(c => Array.FindIndex(_d.Makes, m => m.Made == Made.Craft && m.Name == c.Kind))]; a.Hangar = Array.FindIndex(_d.Buildings, IsHangar); a.NextFleet = Ticks(p.Again);
        var k = SceneStrip(st); if (k < 0) return; a.Strip = _strips[k].Number; SceneHangars(st, k); SceneGuests(st); SceneSquads(st, k);
    }

    // ---- The strip

    /// <summary>The strip is looked for (air.strip) and laid whole; its slot, or -1. First with both ends well inside the map, where an aircraft has room to come round; if there is no such place, anywhere it fits.</summary>
    private int SceneStrip(SpectateStage st)
    {
        var s = st.Plan.Air.Strip; if (StripKind < 0 || s.Long <= 0) return -1; var ship = new Vector2(_w!.Ship.X, _w.Ship.Z); Span<float> earth = stackalloc float[StripPieces]; Told best = default; var places = -1; var tries = 0; var wanted = Math.Max(1, s.Hangars); const int Far = 26;
        for (var pass = 0; pass < 2 && places < 0; pass++)
        {
            var inside = _g.Half - MathF.Max(60, pass == 0 ? s.Edge : 0); if (pass == 1) tries = 0;
            for (var ring = 0; ring <= Far && places < wanted && tries < s.Tries; ring++) for (var i = -ring; i <= ring; i++) for (var j = -ring; j <= ring; j++)
            {
                var home = ship + st.Ahead * (s.Ahead + i * s.Step) + st.Across * (s.Across + j * s.Step); if (MathF.Abs(home.X) > inside || MathF.Abs(home.Y) > inside || Vector2.Dot(home - ship, st.Ahead) > s.Front || !InInfluence(home.X, home.Y)) continue; var rim = Math.Max(Math.Abs(i), Math.Abs(j)) == ring;
                for (var n = -ring; n <= ring; n++)
                {
                    if (!rim && Math.Abs(n) != ring || Math.Abs(n) * s.Turns > 180 || places >= wanted || tries >= s.Tries) continue; var (sin, cos) = MathF.SinCos((s.Turn + n * s.Turns) * MathF.PI / 180); var way = st.Ahead * cos + st.Across * sin; var end = home + way * s.Long;
                    if (MathF.Abs(end.X) > inside || MathF.Abs(end.Y) > inside || Vector2.Dot(end - ship, st.Ahead) > s.Front || !SceneFlat(home, way, s.Long)) continue; tries++; var o = new Told(OrderKind.StripDraw, -1, home.X, home.Y, end.X, end.Y, What: -1); var g = StripLook(o, earth, sides: true, out _); if (!g.Can) continue;
                    var room = Math.Min(wanted, Math.Max(BitOperations.PopCount(g.Right), BitOperations.PopCount(g.Left))); if (room <= places) continue; places = room; best = o; // all on one side, so the other is free for the Sparrow that waits beside the strip's head
                }
            }
        }
        if (places < 0) return -1; _lastPlaced = -1; StripDrawOrder(best); var number = _lastPlaced; _lastPlaced = -1; var k = number < 0 ? -1 : StripAt(number); if (k < 0) return -1; StripWhole(number); return StripAt(number);
    }

    /// <summary>A quick look before the close one: the ground under a strip there isn't further from one slope than it may be cut and filled.</summary>
    private bool SceneFlat(Vector2 home, Vector2 way, float length)
    {
        const int Down = 16, Wide = 3; Span<float> h = stackalloc float[Down * Wide]; var right = new Vector2(way.Y, -way.X); var sum = 0f; for (var k = 0; k < h.Length; k++) { var at = home + way * ((k / Wide + 0.5f) / Down * length) + right * ((k % Wide - 1) * _d.Airstrip.Level * 0.45f); sum += h[k] = GroundNow(at.X, at.Y); }
        sum /= h.Length; float up = 0, over = 0; for (var k = 0; k < h.Length; k++) { var t = ((k / Wide + 0.5f) / Down - 0.5f) * length; up += t * (h[k] - sum); over += t * t; } var rise = Math.Clamp(up / MathF.Max(1, over), -_d.Airstrip.Slope, _d.Airstrip.Slope);
        float low = 1e9f, high = -1e9f; for (var k = 0; k < h.Length; k++) { var off = h[k] - sum - ((k / Wide + 0.5f) / Down - 0.5f) * length * rise; low = MathF.Min(low, off); high = MathF.Max(high, off); } return (high - low) / 2 <= _d.Airstrip.Cut + 0.3f;
    }

    // ---- Its hangars, and what stands in them

    /// <summary>The next place for a hangar beside strip k, the side with more room first, from the home end on: the order that builds it there. False: none.</summary>
    private bool SceneHangarAt(int k, int row, out Told o, out BuildGuess g)
    {
        o = default; g = default; int right = 0, left = 0; for (var h = 0; h < _hangars.Length; h++) if (_hangars[h].Number != 0 && _hangars[h].Strip == _strips[k].Number && HangarBeside(_hangars[h], out _, out _, out var s)) { if (s > 0) right++; else left++; }
        if (right == 0 && left == 0) for (var n = 0; n < StripPieces; n++) { if (n * _strips[k].Piece >= _strips[k].Longest) break; if (HangarWhy(k, n, 1, out _, out _) == "") right++; if (HangarWhy(k, n, -1, out _, out _) == "") left++; }
        for (var turn = 0; turn < 2; turn++)
        {
            var side = right >= left == (turn == 0) ? 1 : -1; for (var n = 0; n < StripPieces; n++)
            {
                if ((_strips[k].Laid >> n & 1) == 0 || HangarWhy(k, n, side, out _, out _) != "") continue; HangarSpot(k, n, side, out var x, out var z, out var yaw); o = new Told(OrderKind.Build, -1, x, z, x + MathF.Sin(yaw) * 10, z + MathF.Cos(yaw) * 10, What: row); g = CanHangar(o, _d.Buildings[row]); if (g.Can) return true;
            }
        }
        return false;
    }

    private void SceneHangars(SpectateStage st, int k)
    {
        var p = st.Plan.Air; var a = st.Air!; if (a.Hangar < 0) return; var flying = 0; for (var n = 0; n < p.Strip.Hangars; n++)
        {
            if (!SceneHangarAt(k, a.Hangar, out _, out var g) || Place(a.Hangar, g.SnapX, g.SnapZ, g.SnapYaw, 0) is not { } s) return; HangarPlaced(s, g); Finish(s); if (HangarAt(s.Number) is not (var h and >= 0)) continue; s.Why = ""; SceneFills(s, 1);
            for (var m = 0; m < p.Strip.Hands; m++) { var at = HangarStand(s, m); if (RaiseHandAt(Trade.Workers, at.X, at.Y) is var i and >= 0) TieTo(i - FirstWorker, s, true); } // its own labourers stand there from the start
            for (var b = 0; b < 2 && n * 2 + b < a.Kinds.Length; b++)
            {
                var c = p.Craft[n * 2 + b]; if (a.Kinds[n * 2 + b] < 0 || !PlaneIn(h, b, (CraftKind)a.Kinds[n * 2 + b], s) || CraftAt(_bays[h * 2 + b].Craft) is not (var f and >= 0)) continue; ref var craft = ref _craft[f];
                SceneHangs(ref craft, c); if (c.Flies) SceneFlies(f, flying++);
            }
            SceneFills(s, 1);
        }
    }

    /// <summary>What air.craft names hangs under a Sparrow, for one pass; its cannon is full.</summary>
    private void SceneHangs(ref CraftSlot c, SpectatePlan.CraftPart p)
    {
        if (c.Kind != CraftKind.Sparrow) return; c.Belts = (byte)CannonPasses; if (p.Load is not { } name || !Enum.TryParse<CraftLoad>(name, true, out var load) || load is <= CraftLoad.Crew or >= CraftLoad.Ship || !LoadOpen(load)) return; c.Load = load == CraftLoad.Cannon ? CraftLoad.Crew : load; c.Passes = (byte)(load == CraftLoad.Cannon ? 0 : 1);
    }

    /// <summary>It is in the air when the battle begins: kept up over the ship, the n-th of them, so a line can be flown at once (CanFly).</summary>
    private void SceneFlies(int k, int n)
    {
        ref var c = ref _craft[k]; var a = CraftKindOf(c); var ship = _w!.Ship; var edge = _g.Half - 60; var round = MathF.Max(30, TurnOf(a) * 1.3f); var at = n * MathF.Tau / 6; c.X = c.WasX = Math.Clamp(ship.X + MathF.Sin(at) * round, -edge, edge); c.Z = c.WasZ = Math.Clamp(ship.Z + MathF.Cos(at) * round, -edge, edge);
        c.Y = c.WasY = _g.Drawn(c.X, c.Z) + _d.Craft.Cruise + k % 4 * 5; c.Yaw = MathF.IEEERemainder(at + MathF.PI / 2, MathF.Tau); OffGround(ref c); c.Doing = CraftDoing.Flying; c.Speed = a.Speed; c.Wheels = 0; if (BayOf(k) is var b and >= 0) _bays[b].State = BayState.Out; SceneKeepsUp(k);
    }
    /// <summary>It circles over the ship until a line calls it.</summary>
    private void SceneKeepsUp(int k) { ref var c = ref _craft[k]; c.Home = false; c.Why = c.Wait = CraftWhy.None; CircleCraft(k, _w!.Ship.X, _w.Ship.Z); NoTask(ref c); c.Task = CraftTask.KeptUp; c.TaskX = c.TaskToX = _w.Ship.X; c.TaskZ = c.TaskToZ = _w.Ship.Z; c.TaskReach = c.Round; }

    /// <summary>The guests of air.guests: in the air over the ship, from a field that isn't on this map. They have no bay here.</summary>
    private void SceneGuests(SpectateStage st)
    {
        var p = st.Plan.Air; var a = st.Air!; a.Guest = new int[p.Guests.Length]; a.Leaves = new bool[p.Guests.Length]; var flying = 0; foreach (var c in p.Craft) if (c.Flies) flying++;
        for (var n = 0; n < p.Guests.Length; n++) { if (CraftRow(p.Guests[n].Kind) is not (var row and >= 0) || RaiseCraft((CraftKind)row, _w!.Ship.X, _w.Ship.Z, 0) is not (var k and >= 0)) continue; a.Guest[n] = _craft[k].Number; SceneHangs(ref _craft[k], p.Guests[n]); SceneFlies(k, flying++); }
    }

    /// <summary>Once a second. A guest whose line is flown leaves over the nearest edge of the map, where it is gone, as the ship's own craft are; with its load still on it waits on. One that was given a bay that came free stays here. And whoever
    /// still circles for a line at second air.keep is called home: no line came for it.</summary>
    private void SceneVisits(SpectateStage st)
    {
        var a = st.Air!; var late = _tick * Dt > st.Plan.Air.Keep; for (var n = 0; n < a.Guest.Length; n++)
        {
            if (a.Guest[n] == 0) continue; if (CraftAt(a.Guest[n]) is not (var k and >= 0)) { a.Guest[n] = 0; continue; } ref var c = ref _craft[k]; if (Downed(c.Doing) || c.Hp <= 0 || _strike[k].Call != 0) continue;
            if (c.Hangar != 0) { a.Guest[n] = 0; if (Aloft(c) && c.Task == CraftTask.None) HomeCraft(k, CraftWhy.None); continue; } if (!Aloft(c)) { a.Guest[n] = 0; continue; } // it is on the ground here, for whatever reason: the rules have it
            if (!a.Leaves[n]) { if (c.Task == CraftTask.KeptUp && !c.Home && !late) continue; if (!late && Laden(c) && c.Passes > 0 && c.Why is not (CraftWhy.Hit or CraftWhy.RocketBug)) { SceneKeepsUp(k); continue; } a.Leaves[n] = true; c.Aim = CraftAim.Stay; }
            var half = _g.Half; if (MathF.Abs(c.X) > half - 40 || MathF.Abs(c.Z) > half - 40) { a.Guest[n] = 0; FreeCraft(k); continue; } if (c.Aim == CraftAim.Go && !c.Home) continue;
            c.Home = false; c.Wait = CraftWhy.None; LetStripGo(c); NoTask(ref c); var out1 = half + 600; if (MathF.Abs(c.X) > MathF.Abs(c.Z)) SendCraft(k, c.X < 0 ? -out1 : out1, c.Z); else SendCraft(k, c.X, c.Z < 0 ? -out1 : out1); // past the edge, so that it doesn't turn before it
        }
        if (late && _tick * Dt <= st.Plan.Air.Keep + 1) for (var k = 0; k < _craft.Length; k++) if (_craft[k].Number != 0 && _craft[k].Hangar != 0 && _craft[k].Task == CraftTask.KeptUp && StripAt(_craft[k].Strip) is var s && (s < 0 || _strips[s].KeepUp == 0)) HomeCraft(k, CraftWhy.None);
    }

    /// <summary>A hangar's store is filled up, once it holds less than this share of its room (1: whatever it holds).</summary>
    private void SceneFills(Structure s, float under) { foreach (var good in HangarGoods) { var room = HangarRoom(good); if (s.Has[(int)good] >= room * under && under < 1 || s.Has[(int)good] >= room) continue; s.Has[(int)good] = room; s.Version++; } }

    /// <summary>The squads that wait for a lift, on the strip's other side where a Lifter Mach 1 can come down for them, and the Medic team beside the hangars.</summary>
    private void SceneSquads(SpectateStage st, int k)
    {
        var a = st.Air!; TripSize(); var side = _strips[k].Right != 0 ? -1 : 1; var long1 = Dist(_strips[k].X, _strips[k].Z, _strips[k].ToX, _strips[k].ToZ); var left = st.Plan.Air.Squads;
        for (var aside = 60f; aside <= 180 && left > 0; aside += 40) for (var metre = 60f; metre < long1 - 30 && left > 0; metre += 60)
        {
            StripPlace(_strips[k], metre, side * aside, out var x, out _, out var z); if (!SceneOpen(new(x, z), 60) || SceneSquadsBy(x, z, 40) > 0) continue; var yaw = 0f; if (!TripPlace(x, z, false, -1, _d.Lifting.Square, out _, out _, ref yaw, out _)) continue; if (RaiseSquad(Trade.Soldiers, _d.Squads.Size, x, z) is not (var q and >= 0)) return; a.Kept[q] = _b[_squads[q].First].Id + 1; left--;
        }
        var lifter = -1; for (var c = 0; c < _craft.Length; c++) if (IsLifter(_craft[c]) && HangarAt(_craft[c].Hangar) >= 0) lifter = c; if (lifter < 0) return; var by = HangarPoint(_hangars[HangarAt(_craft[lifter].Hangar)], _craft[lifter].Bay == 0 ? -SceneTeamAside : SceneTeamAside, SceneTeamOut); RaiseSquad(Trade.Medics, MenOf(Made.MedicTeam), by.X, by.Y);
    }
    /// <summary>Where the Medic team stands in its hangar's frame: beside the bay, clear of the fans and of the way out (m).</summary>
    private const float SceneTeamAside = 13.1f, SceneTeamOut = 13;
    /// <summary>Squads of ours with somebody on his feet whose middle lies within r metres (for a place that is set up before the first tick, when the table of bodies isn't made yet).</summary>
    private int SceneSquadsBy(float x, float z, float r) { var n = 0; for (var q = 0; q < Infantry; q++) if (_squads[q].Used > 0 && Dist(_b[_squads[q].First].X, _b[_squads[q].First].Z, x, z) < r) n++; return n; }
    /// <summary>Dry ground nothing stands on, so far from the map's edge.</summary>
    private bool SceneOpen(Vector2 at, float edge) => MathF.Abs(at.X) < _g.Half - edge && MathF.Abs(at.Y) < _g.Half - edge && !_g.Stuck(at.X, at.Y) && _g.Water(at.X, at.Y) <= 0;

    // ---- Kept up

    /// <summary>Every air.again seconds: one hangar ordered for one that is missing, else one aircraft for one that is missing, at a hangar with an empty bay and nothing else to make. The rules build and pay for them as for a player.</summary>
    private void SceneFleet(SpectateStage st)
    {
        var a = st.Air!; if (StripAt(a.Strip) is not (var k and >= 0)) return; var hangars = 0; for (var h = 0; h < _hangars.Length; h++) if (_hangars[h].Number != 0 && _hangars[h].Strip == a.Strip) hangars++;
        if (hangars < st.Plan.Air.Strip.Hangars && a.Hangar >= 0) { if (SceneHangarAt(k, a.Hangar, out var o, out _) && CanBuild(o).Can) Say(o); return; }
        for (var n = 0; n < a.Kinds.Length; n++)
        {
            var kind = a.Kinds[n]; if (kind < 0 || a.Makes[n] < 0) continue; var want = 0; foreach (var other in a.Kinds) if (other == kind) want++; for (var j = 0; j < _craft.Length; j++) if (_craft[j].Number != 0 && (int)_craft[j].Kind == kind && _craft[j].Hp > 0 && !Downed(_craft[j].Doing)) want--;
            Structure? at = null; for (var h = 0; h < _hangars.Length; h++) { if (HangarOf(h) is not { Stands: true } s) continue; foreach (var make in s.Queue) if (make == a.Makes[n]) want--; if (at is null && s.Queue.Count == 0 && CraftWhyNot(s) == "") at = s; }
            if (want > 0 && at is not null) { Say(new Told(OrderKind.Make, at.Number, What: a.Makes[n])); return; }
        }
    }
}
