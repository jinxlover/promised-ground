using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.10 (v0310-spectate, issue 93; plan 20, 6.8): the Spectate battle's airfield, and how it is kept up.
// SceneLays, once, before the first tick: the research, a full strip with its hangars, crewed and filled, and an aircraft for its bays, in them or in the air. Laid, not built: by the rules' own ways (StripDrawOrder, the hangar's own places,
// RaiseCraft, GiveBay, the hangar's work), as F12's airfield is (BattleSim.War.AirfieldCheat.cs). Where it lies is looked for on the land as it is, with the starter kit standing on it.
// SceneTurns, once a second: Sparrows that have flown their line come home one after another; whoever isn't next circles over the ship as one kept up does, with no clock running, instead of all of them waiting for one strip.
// SceneFleet, every air.again seconds: a hangar that fell is ordered again, an aircraft that was lost is made again, with the player's own orders, so the rules decide what it takes.
// Anything that isn't there (no row, no ground that will do, no bay) is left out, and the battle goes on without it. One thread, between steps or at the start of one.
public sealed partial class BattleSim
{
    /// <summary>What the script of the aircraft keeps. Names nobody by place alone: aircraft and buildings by Number, men and squads by a man's Id, none of which is ever used again. It ends with the battle.</summary>
    private sealed class SceneAir(int steps, int squads)
    {
        /// <summary>The strip's Number, 0: none could be laid. Hangar: its row in war.json buildings, -1 none. Kinds: by air.craft, the aircraft's row in craft.json, -1 one the game doesn't know; Makes: its row in makes.</summary>
        public int Strip, Hangar = -1; public int[] Kinds = [], Makes = []; public long NextFleet, NextHangar;
        /// <summary>How many hangars it had at the start: so many are kept up.</summary>
        public int Hangars;
        /// <summary>By step: what it does, the tick it is due (long.MaxValue: not again), the tick it was first tried (-1: not yet), how often it came round, and a strike's loads. Line: a strike's line (its Serial), a lift's squad (its place, + 1); -1: something fell there, they are there; 0: neither.</summary>
        public readonly SceneDoes[] Does = new SceneDoes[steps]; public readonly long[] Due = new long[steps], Since = new long[steps]; public readonly int[] Turn = new int[steps], Line = new int[steps]; public readonly CraftLoad[][] Loads = new CraftLoad[steps][];
        /// <summary>By squad: the first man's Id + 1 of a squad kept for the lifts (Kept), and of one that a Lifter Mach 1 was told to bring (Lifted; To: its post's place in the list, + 1; Goal: where it is let out). 0: nothing. Another man there now: it counts as nothing.</summary>
        public readonly int[] Kept = new int[squads], Lifted = new int[squads], To = new int[squads]; public readonly Vector2[] Goal = new Vector2[squads];
        /// <summary>The Rocket bug: its Id (0: none), its nest's number, the tick its stay is over, whether it was sent home, how long its next missile has grown (s). Worn: the aircraft it is to bring down (its Number, 0 none), last in its reach at WornAt; WornHp: its health at the last look; Fell: it came down.</summary>
        public int Rocket, Nest = -1, Worn; public long Until, WornAt; public float Grows, WornHp; public bool Home, Fell;
        /// <summary>The sergeant's request that stands (its Number) and since when the script has seen it. The Medic team's order to go aboard: the tick it may be given again.</summary>
        public int Ask; public long AskSince, BoardAgain;
        /// <summary>By step, the tick it is looked at again; First: the step whose turn is next. Seeks: the strike step that looks for a place for its line (-1: none), with this Load: the crowds (Spots, Many of them; Next: the one that is tried next) ahead of From,
        /// no nearer to it than Near; Soon: the seconds until a line there would be flown (-1: not asked yet); Through: those that broke through were looked for too. Only used while it looks.</summary>
        public readonly long[] Look = new long[steps]; public int First, Seeks = -1, Many, Next; public CraftLoad Load; public readonly Vector2[] Spots = new Vector2[SceneSpots]; public Vector2 From; public float Near, Soon; public bool Through;
        /// <summary>The count (SceneCounts), made anew each time, good until tick Counted: bugs, and the great armoured ones, by square, Deep rows of Wide, from Ship on towards the bugs; and our buildings (x, z, half their size), Builts of them.</summary>
        public int[] Bugs = [], Hard = []; public int Deep, Wide, Builts; public Vector2 Ship; public long Counted; public Vector3[] Built = [];
        /// <summary>By place in the list of aircraft: the Number of one that stands outside its bay with nothing to do, and the tick since when (0: it doesn't). Another Number there now: it counts as nothing.</summary>
        public readonly int[] Out = new int[MostCraft]; public readonly long[] OutAt = new long[MostCraft];
    }
    /// <summary>What a step of the aircraft's script does. Nothing: a name the game doesn't know, so the step is left out.</summary>
    private enum SceneDoes : byte { Nothing, Strike, Cover, Lift, Medics, Answer, RocketBug, Wounded, Orbit, Nest }

    /// <summary>Stage's part for the aircraft.</summary>
    private void SceneLays(SpectateStage st)
    {
        var p = st.Plan.Air; var a = st.Air = new SceneAir(p.Steps.Length, _squads.Length); foreach (var name in p.Knows) if (MakeNamed(name) is var m and >= 0 && _d.Makes[m].Made == Made.Research) _w!.Known.Add(name);
        for (var n = 0; n < p.Steps.Length; n++)
        {
            var t = p.Steps[n]; a.Since[n] = -1; a.Does[n] = t.Nest is { } nest ? nest is "hill" or "flight" or "tunnel" ? SceneDoes.Nest : SceneDoes.Nothing : t.Call is { } call ? SceneOrbitKind(call) is not null ? SceneDoes.Orbit : call switch { "strike" => SceneDoes.Strike, "cover" => SceneDoes.Cover, "lift" => SceneDoes.Lift, _ => SceneDoes.Nothing } : t.Air switch { "medics" => SceneDoes.Medics, "answer" => SceneDoes.Answer, "rocketBug" => SceneDoes.RocketBug, "wounded" => SceneDoes.Wounded, _ => SceneDoes.Nothing };
            a.Loads[n] = [.. t.Loads.Select(l => Enum.TryParse<CraftLoad>(l, true, out var load) && load is > CraftLoad.Crew and < CraftLoad.Ship ? load : CraftLoad.Crew).Where(l => l != CraftLoad.Crew)]; if (a.Does[n] == SceneDoes.Strike && a.Loads[n].Length == 0) a.Does[n] = SceneDoes.Nothing;
            a.Due[n] = a.Does[n] == SceneDoes.Nothing ? long.MaxValue : Ticks(t.At);
        }
        SceneTable(st, a); a.Kinds = [.. p.Craft.Select(c => CraftRow(c.Kind))]; a.Makes = [.. p.Craft.Select(c => Array.FindIndex(_d.Makes, m => m.Made == Made.Craft && m.Name == c.Kind))]; a.Hangar = Array.FindIndex(_d.Buildings, IsHangar); a.NextFleet = Ticks(p.Again);
        var k = SceneStrip(st); if (k < 0) return; a.Strip = _strips[k].Number; SceneHangars(st, k); SceneSquads(st, k);
    }

    // ---- The strip

    /// <summary>The strip is looked for (air.strip) and laid whole; its slot, or -1. First with both ends well inside the map, where an aircraft has room to come round; if there is no such place with room for all its hangars, anywhere it fits, the one with room for the most.</summary>
    private int SceneStrip(SpectateStage st)
    {
        var s = st.Plan.Air.Strip; if (StripKind < 0 || s.Long <= 0) return -1; var ship = new Vector2(_w!.Ship.X, _w.Ship.Z); Span<float> earth = stackalloc float[StripPieces]; Told best = default; var places = -1; var tries = 0; var wanted = Math.Max(1, s.Hangars); const int Far = 26;
        for (var pass = 0; pass < 2 && places < wanted; pass++)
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
        var p = st.Plan.Air; var a = st.Air!; if (a.Hangar < 0) return; var flying = 0; var fly = Math.Max(1, p.Craft.Count(c => c.Flies)); for (var n = 0; n < p.Strip.Hangars; n++)
        {
            if (!SceneHangarAt(k, a.Hangar, out _, out var g) || Place(a.Hangar, g.SnapX, g.SnapZ, g.SnapYaw, 0) is not { } s) return; HangarPlaced(s, g); Finish(s); a.Hangars++; if (HangarAt(s.Number) is not (var h and >= 0)) continue; s.Why = ""; SceneFills(s, 1);
            for (var m = 0; m < p.Strip.Hands; m++) { var at = HangarStand(s, m); if (RaiseHandAt(Trade.Workers, at.X, at.Y) is var i and >= 0) TieTo(i - FirstWorker, s, true); } // its own labourers stand there from the start
            for (var b = 0; b < 2 && n * 2 + b < a.Kinds.Length; b++)
            {
                var c = p.Craft[n * 2 + b]; if (a.Kinds[n * 2 + b] < 0 || !PlaneIn(h, b, (CraftKind)a.Kinds[n * 2 + b], s) || CraftAt(_bays[h * 2 + b].Craft) is not (var f and >= 0)) continue; ref var craft = ref _craft[f];
                SceneHangs(ref craft, c); if (c.Flies) SceneFlies(p.Flock, f, flying++, fly);
            }
            SceneFills(s, 1);
        }
    }

    /// <summary>What air.craft names hangs under a Sparrow, for one pass; its cannon is full.</summary>
    private void SceneHangs(ref CraftSlot c, SpectatePlan.CraftPart p)
    {
        if (c.Kind != CraftKind.Sparrow) return; c.Belts = (byte)CannonPasses; if (p.Load is not { } name || !Enum.TryParse<CraftLoad>(name, true, out var load) || load is <= CraftLoad.Crew or >= CraftLoad.Ship || !LoadOpen(load)) return; c.Load = load == CraftLoad.Cannon ? CraftLoad.Crew : load; c.Passes = (byte)(load == CraftLoad.Cannon ? 0 : 1);
    }

    /// <summary>It is in the air when the battle begins: kept up over the ship, the n-th of so many, so a line can be flown at once (CanFly).</summary>
    private void SceneFlies(SpectatePlan.FlockPart p, int k, int n, int many)
    {
        ref var c = ref _craft[k]; var a = CraftKindOf(c); var ship = _w!.Ship; var edge = _g.Half - 60; var round = MathF.Max(30, TurnOf(a) * p.Round); var at = n * MathF.Tau / many; c.X = c.WasX = Math.Clamp(ship.X + MathF.Sin(at) * round, -edge, edge); c.Z = c.WasZ = Math.Clamp(ship.Z + MathF.Cos(at) * round, -edge, edge);
        c.Y = c.WasY = _g.Drawn(c.X, c.Z) + _d.Craft.Cruise + k % 4 * p.Step; c.Yaw = MathF.IEEERemainder(at + MathF.PI / 2, MathF.Tau); OffGround(ref c); c.Doing = CraftDoing.Flying; c.Speed = a.Speed; c.Wheels = 0; if (BayOf(k) is var b and >= 0) _bays[b].State = BayState.Out; SceneKeepsUp(k);
    }
    /// <summary>It circles over the ship until a line calls it.</summary>
    private void SceneKeepsUp(int k) { ref var c = ref _craft[k]; LetStripGo(c); /* it may have booked it to land */ c.Home = false; c.Why = c.Wait = CraftWhy.None; CircleCraft(k, _w!.Ship.X, _w.Ship.Z); NoTask(ref c); c.Task = CraftTask.KeptUp; c.TaskX = c.TaskToX = _w.Ship.X; c.TaskZ = c.TaskToZ = _w.Ship.Z; c.TaskReach = c.Round; }

    /// <summary>Once a second: the Sparrows in the air that no line has. Until second air.keep one with its load still on circles on for its line. Of the others one at a time comes home, whoever is coming down already or has waited longest; the
    /// rest circle over the ship until it is their turn. One that is hurt, was driven off or has little coal left comes when it likes.</summary>
    private void SceneTurns(SpectateStage st)
    {
        var late = _tick * Dt > st.Plan.Air.Keep; var comes = -1; for (var k = 0; k < _craft.Length; k++)
        {
            ref readonly var c = ref _craft[k]; if (!Comes(k, c)) continue; if (c.Aim != CraftAim.Land && !Must(c) && Waits(c)) { SceneKeepsUp(k); continue; } if (comes < 0 || c.Aim == CraftAim.Land || _craft[comes].Aim != CraftAim.Land && c.Held > _craft[comes].Held) comes = k;
        }
        for (var k = 0; k < _craft.Length; k++) { ref readonly var c = ref _craft[k]; if (k != comes && Comes(k, c) && c.Aim != CraftAim.Land && !Must(c)) SceneKeepsUp(k); } if (comes >= 0) return;
        for (var k = 0; k < _craft.Length; k++) { ref readonly var c = ref _craft[k]; if (Free(k, c) && !c.Home && c.Task == CraftTask.KeptUp && _kept[k].Strip == 0 && !_kept[k].Raid && !Waits(c) && (comes < 0 || c.Held > _craft[comes].Held)) comes = k; } if (comes >= 0) HomeCraft(comes, CraftWhy.None);
        bool Free(int k, in CraftSlot c) => c.Number != 0 && c.Kind == CraftKind.Sparrow && c.Hp > 0 && Aloft(c) && !Downed(c.Doing) && _strike[k].Call == 0; bool Comes(int k, in CraftSlot c) => Free(k, c) && c.Home && c.Breaks == 0;
        bool Must(in CraftSlot c) => c.EnginesOut != 0 || c.Why is CraftWhy.Hit or CraftWhy.RocketBug || c.Hp < CraftKindOf(c).Health * _d.Craft.HurtHome || c.Held >= _d.Craft.Hold / 2; bool Waits(in CraftSlot c) => !late && Laden(c) && c.Passes > 0;
    }

    /// <summary>A hangar's store is filled up, once it holds less than this share of its room (1: whatever it holds).</summary>
    private void SceneFills(Structure s, float under) { foreach (var good in HangarGoods) { var room = HangarRoom(good); if (s.Has[(int)good] >= room * under && under < 1 || s.Has[(int)good] >= room) continue; s.Has[(int)good] = room; s.Version++; } }

    /// <summary>The squads that wait for a lift, on the strip's other side where a Lifter Mach 1 can come down for them, and the Medic team beside the hangars.</summary>
    private void SceneSquads(SpectateStage st, int k)
    {
        var a = st.Air!; var p = st.Plan.Air.Waits; TripSize(); var side = _strips[k].Right != 0 ? -1 : 1; var long1 = Dist(_strips[k].X, _strips[k].Z, _strips[k].ToX, _strips[k].ToZ); var left = st.Plan.Air.Squads;
        for (var aside = p.Aside; aside <= p.Most && left > 0; aside += p.Step) for (var metre = p.Along; metre < long1 - p.Along / 2 && left > 0; metre += p.Along)
        {
            StripPlace(_strips[k], metre, side * aside, out var x, out _, out var z); if (!SceneOpen(new(x, z), 60) || SceneSquadsBy(x, z, p.Apart) > 0) continue; var yaw = 0f; if (!TripPlace(x, z, false, -1, _d.Lifting.Square, out _, out _, ref yaw, out _)) continue; if (RaiseSquad(Trade.Soldiers, _d.Squads.Size, x, z) is not (var q and >= 0)) return; a.Kept[q] = _b[_squads[q].First].Id + 1; left--;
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

    /// <summary>Which aircraft stand outside their bay with nothing to do, and since when. After air.stuck seconds one isn't counted any more: another is made in its place if a bay is empty.</summary>
    private void SceneStands(SceneAir a)
    {
        for (var k = 0; k < _craft.Length; k++)
        {
            ref readonly var c = ref _craft[k]; var out1 = c.Number != 0 && c.Hp > 0 && !Aloft(c) && !Downed(c.Doing) && c.Doing != CraftDoing.Rolling && c.Goes != CraftGoes.Beside && TripOfCraft(c.Number) < 0 && !(HangarAt(c.Hangar) is var h and >= 0 && InBay(c, _hangars[h]));
            if (!out1) a.Out[k] = 0; else if (a.Out[k] != c.Number) { a.Out[k] = c.Number; a.OutAt[k] = _tick; }
        }
    }

    /// <summary>Every air.again seconds: one hangar ordered for one that fell, if there is a place for it (looked for every air.hangarAgain seconds), else one aircraft for one that is missing, at a hangar with an empty bay and nothing else to make. The rules build and pay for them as for a player.</summary>
    private void SceneFleet(SpectateStage st)
    {
        var a = st.Air!; SceneStands(a); if (StripAt(a.Strip) is not (var k and >= 0)) return; var hangars = 0; for (var h = 0; h < _hangars.Length; h++) if (_hangars[h].Number != 0 && _hangars[h].Strip == a.Strip) hangars++;
        if (hangars < a.Hangars && _tick >= a.NextHangar) { a.NextHangar = _tick + Ticks(st.Plan.Air.HangarAgain); /* its ruin is cleared first (SceneClears) */ if (SceneHangarAt(k, a.Hangar, out var o, out _) && CanBuild(o).Can) { Say(o); return; } }
        for (var n = 0; n < a.Kinds.Length; n++)
        {
            var kind = a.Kinds[n]; if (kind < 0 || a.Makes[n] < 0) continue; var want = 0; foreach (var other in a.Kinds) if (other == kind) want++; for (var j = 0; j < _craft.Length; j++) if (_craft[j].Number != 0 && (int)_craft[j].Kind == kind && _craft[j].Hp > 0 && !Downed(_craft[j].Doing) && !(a.Out[j] == _craft[j].Number && (_tick - a.OutAt[j]) * Dt > st.Plan.Air.Stuck)) want--;
            Structure? at = null; for (var h = 0; h < _hangars.Length; h++) { if (HangarOf(h) is not { Stands: true } s) continue; foreach (var make in s.Queue) if (make == a.Makes[n]) want--; if (at is null && s.Queue.Count == 0 && CraftWhyNot(s) == "") at = s; }
            if (want > 0 && at is not null) { Say(new Told(OrderKind.Make, at.Number, What: a.Makes[n])); return; }
        }
    }
}
