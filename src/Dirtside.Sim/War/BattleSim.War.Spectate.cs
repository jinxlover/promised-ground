using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.1.5 (spectate): the staged battle of the main menu's "Spectate battle" (Spectate.cs, data/spectate.json). Stage lays it out once, at tick 0, with the war's own parts: trench
// lines (Place + Lay, dug at once), squads raised on them and sent into them, howitzer and mortar pits (built, crewed, full of shells), Ox tanks and howitzer tanks raised as a gun works
// raises them. Each step, before anything else (Staged): the waves of nests are put down and sent at the line, the howitzer tanks fire at the thickest bugs (the pits choose their own, v0.1.6) in
// front of the line every so often, the Ox tanks drive out once, and the tanks' shells are filled up (no trucks come to this battle). The script is the only voice: the door
// (SpectateStage) lets no order, cheat or changed number in from outside, so a watcher's hands never reach the battle. One thread, like everything between steps.
public sealed partial class BattleSim
{
    [Save.Made("the spectate battle's script; a spectate battle is never saved")] private SpectateStage? _stage;

    /// <summary>A spectate battle: only its own script gives orders.</summary>
    public bool Spectated => _stage is not null;

    /// <summary>Where a watcher's camera starts in a spectate battle: a point near the middle of the front line, the way to the bugs (a unit vector), the view's width and its pitch (degrees under the horizon). False: not one.</summary>
    public bool Watching(out Vector2 at, out Vector2 ahead, out float width, out float pitch)
    {
        if (_stage is not { } st) { at = ahead = default; width = pitch = 0; return false; }
        at = st.Mid - st.Ahead * st.Plan.Look.Back; ahead = st.Ahead; width = st.Plan.Look.Width; pitch = st.Plan.Look.Pitch; return true;
    }

    /// <summary>The script, and the door every order, cheat and changed number from outside must pass: only the script's own pass.</summary>
    private sealed class SpectateStage(SpectatePlan plan) : IDoor
    {
        public readonly SpectatePlan Plan = plan; public Vector2 Mid, Ahead, Across; public float Long; public int Wave; public long NextBarrage, NextShells; public bool Advanced;
        /// <summary>v0.3.11 (v0311-spectate): the fortress's places (BattleSim.War.SpectateFort.cs), the one looked at first next time and when; the Ox tanks' sallies so far, how far out this one goes, and the second of the next order.</summary>
        public FortSpot[] Fort = []; public int FortLook, Sally; public long NextFort; public float SallyFar, NextSally; public float[] OxDue = []; /* by squad: the tick its team may be led out again (SceneOut) */ public long[] TeamDue = []; /* by tunnel: the first hole of the one a nest was sent through (SceneTunnels) */ public int[] Through = [];
        public readonly List<int> Ox = [], Howitzers = []; public bool Speaking; public IDoor? Inner;
        /// <summary>v0.1.6 (item 10a): the waves' nests (house numbers; -1 gone) and what each is sent at: Aim 0 its spot on the line, 1 a man (Ref: his body), 2 a building (Ref: its number), 3 the ship.</summary>
        public int[] Nest = [], Ref = []; public byte[] Aim = []; public int Nests; public long NextPress;
        /// <summary>v0.1.6 (item 10b): by economy step, how many of it were given and what it names (a make, a research, a building kind) and the recipe a switch sets; the trench posts
        /// (where, the squad holding it or -1, the line it stands on or -1 for one laid out at the start) and the make that replaces losses.</summary>
        public int[] Given = [], What = [], Recipe = []; public long NextStep, NextReplace; public int SquadMake = -1;
        public float[] PostX = [], PostZ = []; public int[] PostSquad = [], PostId = [], PostLine = []; public int Posts;
        /// <summary>Living bugs by square (spectate.json barrage.cell) in front of the line, for the barrage (made once; at most 64 by 64 squares).</summary>
        public readonly int[] Count = new int[64 * 64];
        /// <summary>v0.3.10 (v0310-spectate): the aircraft's script (BattleSim.War.SpectateAir.cs), and how the battle goes on after its last wave (BattleSim.War.SpectateOn.cs).</summary>
        public SceneAir? Air; public readonly SceneOn On = new();
        public bool Pass(long tick, in Told order) => Speaking && (Inner?.Pass(tick, order) ?? true);
        public bool Pass(long tick, in Cheat cheat) => Speaking && (Inner?.Pass(tick, cheat) ?? true);
        public bool Pass(long tick, BattleData numbers) => false;
    }

    /// <summary>The script's own order or cheat, through its own door.</summary>
    private void Say(in Told order) { var st = _stage!; st.Speaking = true; try { GiveAny(order); } finally { st.Speaking = false; } }
    private string Say(in Cheat cheat) { var st = _stage!; st.Speaking = true; try { return Do(cheat); } finally { st.Speaking = false; } }

    /// <summary>Lays the battle out. Once, before the first step, on a war made for it (SpectatePlan.Make).</summary>
    internal void Stage(SpectatePlan p)
    {
        if (_w is null || _tick != 0 || _stage is not null) throw new InvalidOperationException("A spectate battle is staged once, on a new war.");
        var pl = _w.Planet; var ship = new Vector2(pl.ShipX, pl.ShipZ); var ahead = Vector2.Normalize(new Vector2(pl.HiveX, pl.HiveZ) - ship); var across = new Vector2(-ahead.Y, ahead.X);
        var st = new SpectateStage(p) { Ahead = ahead, Across = across, Long = p.Fort.Line, NextSally = p.Advance.At }; var step = MathF.Max(5, p.War.Step);
        var found = false; for (var k = 0; k < 80 && !found; k++) { st.Mid = ship + ahead * (p.War.Out + (k + 1) / 2 * step * (k % 2 == 0 ? 1 : -1)); found = Clear(st); }
        if (!found) throw new InvalidDataException($"spectate.json: no dry, free ground for the line near {p.War.Out} m from the ship on seed {p.Seed}");
        _stage = st; Door = Door; // whatever door there was stands behind the script's
        ShowAll = true; // a watcher sees the whole battle: every wave from where it is put down, at night too (the fog is the player's, and nobody plays here)
        float yawAhead = MathF.Atan2(ahead.X, ahead.Y), yawAcross = MathF.Atan2(across.X, across.Y);
        var posts = 0; foreach (var t in p.Trenches) posts += t.Squads; foreach (var i in p.Fort.Parts) posts += i.Squads * i.At.Length; /* v0.3.11 (v0311-spectate) */ foreach (var e in p.Economy.Steps) posts += e.Squads * e.Many;
        st.PostX = new float[posts]; st.PostZ = new float[posts]; st.PostSquad = new int[posts]; st.PostId = new int[posts]; st.PostLine = new int[posts];
        foreach (var name in p.HumansKnow) { if (MakeNamed(name) < 0 || _d.Makes[MakeNamed(name)].Made != Made.Research) throw new InvalidDataException($"spectate.json humansKnow: \"{name}\" is not a research in war.json"); _w.Known.Add(name); } // v0.3.3 (v033-ages): the age steps, known from the start; v0.3.11 (v0311-spectate): before anything is built, with all that the fortress is made of
        var nests = _houses.Length; /* v0.3.10 (v0310-spectate): as many as there can be; a dead one's entry is used again (SceneJoins) */
        st.Nest = new int[nests]; st.Ref = new int[nests]; st.Aim = new byte[nests]; Economy(st);
        foreach (var t in p.Trenches)
        {
            var c = st.Mid - ahead * t.Back + across * t.Across; var kits = FortKits(t.Kits); var line = Place(TrenchKind(), c.X, c.Y, yawAcross, 0f) ?? throw new InvalidOperationException("No room for a trench line"); line.Long = t.Long; line.Built = 1; Lay(line);
            var gap = t.Long / Math.Max(1, t.Squads);
            for (var i = 0; i < t.Squads; i++) { var at = c + across * (-t.Long / 2 + (i + 0.5f) * gap); var k = RaiseSquad(Trade.Soldiers, _d.Squads.Size, at.X, at.Y); if (k < 0) throw new InvalidOperationException("No room for another squad"); if (kits.Length > 0) SceneKit(_squads[k], kits[i % kits.Length]); Say(new Told(OrderKind.Move, k, at.X, at.Y)); Post(st, at, k, -1); }
        }
        void Row(string kind, int many, float back, float gap, Action<Structure> each)
        {
            var c = st.Mid - ahead * back; for (var i = 0; i < many; i++) { var at = c + across * ((i - (many - 1) / 2f) * gap); var s = Place(BuildingKind(kind), at.X, at.Y, yawAhead, 1) ?? throw new InvalidOperationException($"No room for a {kind}"); each(s); }
        }
        Row("howitzer_pit", p.Guns.Howitzers, p.Guns.HowitzersBack, p.Guns.Gap, s => { if (s.Tube >= 0) _tubes[s.Tube].Rounds = _d.Howitzer.Rounds; });
        Row("mortar_pit", p.Guns.Mortars, p.Guns.MortarsBack, p.Guns.Gap, s => { if (s.Tube >= 0) _tubes[s.Tube].Rounds = _d.Mortar.Rounds; });
        SceneFortLaid(st); /* v0.3.11 (v0311-spectate) */ Vehicles("ox", p.Tanks.Ox, p.Tanks.OxBack, p.Tanks.Gap); Vehicles("howitzer_tank", p.Tanks.HowitzerTanks, p.Tanks.HowitzerTanksBack, p.Tanks.Gap);
        foreach (var r in _w.Rides) if (r.Lift != Lift.None) { if (r.BattleTank) st.Ox.Add(r.Squad); else if (r.GunTank) st.Howitzers.Add(r.Squad); }
        foreach (var name in p.Switches) Say(new Cheat(Enum.Parse<CheatKind>(name), 1));
        // v0.1.7: the Hive starts this battle knowing what spectate.json hiveKnows names (every lesson in hive.json: all it can learn), as if each were learnt now. Only here; a war learns them from its losses.
        var lessons = _d.Hive.Lessons ?? []; var of = LessonOf();
        foreach (var name in p.HiveKnows) { var k = Array.FindIndex(lessons, l => string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase)); if (k < 0 || of[k] < 0) throw new InvalidDataException($"spectate.json hiveKnows: \"{name}\" is not a lesson in hive.json"); Learnt((Lesson)of[k], lessons[k].Shown); }
        st.NextBarrage = Ticks(p.Barrage.Every); st.NextShells = Ticks(p.TankShells); st.NextPress = Ticks(p.Press.Every); st.NextReplace = Ticks(p.Economy.Replace.From); SceneLays(st); /* v0.3.10 (v0310-spectate): the airfield, last, on what is left of the land */
    }

    /// <summary>v0.1.6 (item 10b): what each economy step names, found once (a name the rules don't know is an error that says which).</summary>
    private void Economy(SpectateStage st)
    {
        var e = st.Plan.Economy; var n = e.Steps.Length; st.Given = new int[n]; st.What = new int[n]; st.Recipe = new int[n]; var ship = KindOf(_w!.Ship).Name;
        int MakeOf(string name, bool research) => Array.FindIndex(_d.Makes, m => m.Name == name && m.At == ship && (m.Made == Made.Research) == research);
        for (var k = 0; k < n; k++)
        {
            var t = e.Steps[k]; st.Recipe[k] = -1;
            if (t.Research is { } r) st.What[k] = MakeOf(r, true); else if (t.Make is { } m) st.What[k] = MakeOf(m, false);
            else { var name = t.Build ?? t.Switch!; st.What[k] = BuildingKind(name); if (st.What[k] >= 0 && _d.Buildings[st.What[k]].Whose != Side.Humans) st.What[k] = -1; if (t.Switch is not null && st.What[k] >= 0) st.Recipe[k] = Array.FindIndex(_d.Recipes, x => x.Name == t.Recipe && x.At == name); }
            if (st.What[k] < 0 || t.Switch is not null && st.Recipe[k] < 0) throw new InvalidDataException($"spectate.json: the economy step at {t.At} s names something the game doesn't know ({t.Research ?? t.Make ?? t.Build ?? $"{t.Switch} making {t.Recipe}"})");
            if (t.Build is not null && Lined(_d.Buildings[st.What[k]]) != t.Long > 0) throw new InvalidDataException($"spectate.json: the economy step at {t.At} s: {t.Build} {(t.Long > 0 ? "is not a line: no long" : "is a line: give it long")}");
            if (t.Squads > 0 && _d.Buildings[st.What[k]].Does is not (Purpose.Trench or Purpose.Bunker)) throw new InvalidDataException($"spectate.json: the economy step at {t.At} s: posts only on a trench line or a bunker");
            if (t.Squads > 1 && _d.Buildings[st.What[k]].Does == Purpose.Bunker) throw new InvalidDataException($"spectate.json: the economy step at {t.At} s: a bunker holds one squad");
        }
        st.SquadMake = MakeOf(e.Replace.Make, false); if (st.SquadMake < 0) throw new InvalidDataException($"spectate.json: economy.replace makes {e.Replace.Make}, which the ship doesn't make");
    }

    /// <summary>A trench post: where a squad stands in a line, held by squad k (-1: nobody yet; its first man's Id kept, as a dead squad's place is given to the next one made),
    /// on the line numbered line (-1: laid out at the start).</summary>
    private void Post(SpectateStage st, Vector2 at, int k, int line) { if (st.Posts >= st.PostX.Length) return; st.PostX[st.Posts] = at.X; st.PostZ[st.Posts] = at.Y; st.PostSquad[st.Posts] = k; st.PostId[st.Posts] = k >= 0 ? _b[_squads[k].First].Id : -1; st.PostLine[st.Posts] = line; st.Posts++; }

    private static long Ticks(float seconds) => (long)MathF.Round(seconds * ISimView.TicksPerSecond);

    /// <summary>Every spot the layout uses is on dry ground nothing stands on, well inside the map.</summary>
    private bool Clear(SpectateStage st)
    {
        var p = st.Plan; var edge = _g.Half - 60;
        bool Free(Vector2 v) => MathF.Abs(v.X) < edge && MathF.Abs(v.Y) < edge && !_g.Stuck(v.X, v.Y) && _g.Water(v.X, v.Y) <= 0;
        bool Line(float back, float wide, float across = 0) { var c = st.Mid - st.Ahead * back + st.Across * across; for (var s = -wide / 2; s <= wide / 2; s += 4) if (!Free(c + st.Across * s)) return false; return true; }
        foreach (var t in p.Trenches) if (!Line(t.Back, t.Long + 8, t.Across)) return false; if (!Line(0, p.Fort.Line + 8) || !Line(-3, p.Fort.Line + 8)) return false; /* v0.3.11 (v0311-spectate): the wall and its ditch */
        return Line(p.Guns.HowitzersBack, p.Guns.Howitzers * p.Guns.Gap + 8) && Line(p.Guns.MortarsBack, p.Guns.Mortars * p.Guns.Gap + 8) && Line(p.Tanks.OxBack, p.Tanks.Ox * p.Tanks.Gap + 12) && Line(p.Tanks.HowitzerTanksBack, p.Tanks.HowitzerTanks * p.Tanks.Gap + 12);
    }

    /// <summary>A row of vehicles raised as a gun works raises them (RaiseVehicle), each standing where it is put, facing the bugs. No works is built: the battle begins with them.</summary>
    private void Vehicles(string raises, int many, float back, float gap)
    {
        var st = _stage!; var recipe = Array.FindIndex(_d.Recipes, r => r.Raises == raises); var works = BuildingKind("gun_works"); if (many == 0) return;
        if (recipe < 0 || works < 0) throw new InvalidDataException($"war.json has no recipe that raises {raises}, or no gun works");
        var yaw = MathF.Atan2(st.Ahead.X, st.Ahead.Y); var off = _d.Buildings[works].HalfDeep + 10; var c = st.Mid - st.Ahead * back;
        for (var i = 0; i < many; i++)
        {
            var at = raises == "ox" ? OxPlace(st, i, false) : c + st.Across * ((i - (many - 1) / 2f) * gap); var from = at - st.Ahead * off; // RaiseVehicle puts it so far ahead of the works
            var s = new Structure { Slot = -1, Number = -1, Kind = works, Side = Side.Humans, X = from.X, Z = from.Y, Yaw = yaw, Built = 1, Recipe = recipe, RallyX = at.X, RallyZ = at.Y };
            RaiseVehicle(s); if (s.Why != "") throw new InvalidOperationException($"spectate.json: {raises} {i + 1} of {many}: {s.Why}");
        }
    }

    /// <summary>The script's work for this step: waves, barrages, the Ox tanks' advance, the tanks' shells. At the start of the step, before the orders of this step are carried out.</summary>
    private void Staged()
    {
        var st = _stage!; var p = st.Plan; var now = _tick * Dt;
        if (_tick % ISimView.TicksPerSecond == 0) SceneGoesOn(st, now); /* v0.3.10 (v0310-spectate): lulls put the waves off, and more come after the last */ for (; st.Wave < p.Waves.Length && !st.On.Ebb && p.Waves[st.Wave].At + st.On.Late <= now; st.Wave++) PutWave(p.Waves[st.Wave]);
        if (_tick % ISimView.TicksPerSecond == 0) SceneSally(st, now); if (_tick >= st.NextFort) { st.NextFort = _tick + Ticks(p.Fort.Every); SceneFortKept(st); } // v0.3.11 (v0311-spectate)
        if (_tick >= st.NextShells) { st.NextShells = _tick + Ticks(p.TankShells); for (var i = 0; i < _w!.Rides.Length; i++) { ref var r = ref _w.Rides[i]; if (r.Lift == Lift.None) continue; if (r.BattleTank) r.Shells = Math.Max(r.Shells, _d.BattleTank.Shells); else if (r.GunTank) r.Shells = Math.Max(r.Shells, _d.GunTank.Shells); } }
        if (_tick >= st.NextBarrage) st.NextBarrage = _tick + Ticks(Barrage() ? p.Barrage.Every : p.Barrage.Retry);
        if (_tick >= st.NextPress) { st.NextPress = _tick + Ticks(p.Press.Every); Press(); } // v0.1.6 (item 10a)
        if (_tick >= st.NextStep) { st.NextStep = _tick + Math.Max(1, Ticks(p.Economy.Every)); Steps(now); } // v0.1.6 (item 10b)
        if (_tick >= st.NextReplace) { st.NextReplace = _tick + Ticks(p.Economy.Replace.Every); Replace(); }
        SceneAirNow(st); // v0.3.10 (v0310-spectate): the aircraft's steps
    }

    /// <summary>A wave's nests stand across the way in front of the line and are sent at the part of the line before them.</summary>
    private void PutWave(SpectatePlan.WavePart w)
    {
        var st = _stage!; SceneRoom(st, 0); var nests = Math.Min(w.Nests, (st.Plan.GoesOn.LivingMost - st.On.Living) / Math.Max(1, w.Size)); if (nests <= 0) return; /* v0.3.11 (v0311-spectate): as many as there is room for (goesOn.livingMost), spread over the whole width all the same */ var fires = Math.Min(w.Fire, nests); var every = fires > 0 ? Math.Max(1, nests / fires) : int.MaxValue; var edge = _g.Half - 30;
        for (var n = 0; n < nests; n++)
        {
            var side = nests == 1 ? 0 : w.Wide * ((n + 0.5f) / nests - 0.5f); var at = st.Mid + st.Ahead * w.Out + st.Across * side; at = Vector2.Clamp(at, new Vector2(-edge), new Vector2(edge));
            var fire = fires > 0 && n % every == every / 2; if (fire) fires--;
            if (!SceneRoom(st, w.Size)) return; var k = RaiseHouse(w.Size, SeamOf(_dice.Below(64)), at.X, at.Y, -1, fire ? NestFire : NestMixed); /* v0.3.3 (contract): a nest kind */ if (k < 0) return; /* the war is full of bugs: the rest of the wave stays away */ SceneRaised(k);
            var to = st.Mid + st.Across * Math.Clamp(side, -st.Long / 2, st.Long / 2); GiveHouse(_houses[k], new Told(OrderKind.Attack, 0, to.X, to.Y)); _houses[k].Because = Why.PlanOrdered; // v0.3.10 (issue 66): the script sent it
            SceneJoins(st, k); // v0.1.6 (item 10a): pressed on from here (Press); v0.3.10 (v0310-spectate): in the entry of one that is dead, if there is one
        }
    }

    /// <summary>The howitzer tanks are told to fire at the thickest living bugs in front of the line that each can reach, shared out (v0.1.6, item 4). True: somebody was told.
    /// v0.1.6 (item 4, review): the pits are no longer told. A battery takes one order for all its pits (12 howitzers, or 12 mortars) and puts every shell on one strip, so an
    /// order here made all twelve fire at one crowd. Left to themselves, as a player leaves them, each pit chooses its own target from what our squads report, shared out with the
    /// other guns (BattleSim.Squads.cs Aim, Shared), so the shells spread pit by pit.</summary>
    private bool Barrage()
    {
        var st = _stage!; SceneTankList(st); /* v0.3.10 (v0310-spectate) */ var b = st.Plan.Barrage; var Cell = b.Cell; var deep = Math.Clamp((int)MathF.Ceiling((b.To - b.From) / Cell), 1, 64); var wide = Math.Clamp((int)MathF.Ceiling((st.Long + 200) / Cell), 1, 64);
        var count = st.Count.AsSpan(0, deep * wide); count.Clear(); var all = st.Count; var any = false;
        foreach (ref readonly var v in _b.AsSpan())
        {
            if (v.Side != Side.Bugs || !v.Able) continue; var d = new Vector2(v.X, v.Z) - st.Mid; float fwd = Vector2.Dot(d, st.Ahead) - b.From, side = Vector2.Dot(d, st.Across) + wide * Cell / 2;
            if (fwd < 0 || side < 0) continue; int i = (int)(fwd / Cell), j = (int)(side / Cell); if (i >= deep || j >= wide) continue; count[i * wide + j]++; any = true;
        }
        if (!any) return false; var told = false;
        Vector2 Spot(int c) => st.Mid + st.Ahead * (b.From + (c / wide + 0.5f) * Cell) + st.Across * ((c % wide + 0.5f) * Cell - wide * Cell / 2);
        // v0.1.6 (item 4): each is told in turn, and each takes the square worth most once the guns already shelling near it (the pits on their own targets, and the tanks told
        // before it in this barrage) are counted (BattleSim.Squads.cs Shared): the shells spread over the thickest crowds instead of every gun on the one thickest.
        bool Fire(int group, Vector2 from, float least, float reach, int ride)
        {
            var best = -1; var bw = 0f; for (var c = 0; c < deep * wide; c++) { if (all[c] == 0 || all[c] <= bw) continue; var spot = Spot(c); var r = Vector2.Distance(spot, from); if (r <= least + 10 || r >= reach - 10) continue; var worth = Shared(all[c], spot.X, spot.Y, null, null, ride); if (worth > bw) { bw = worth; best = c; } }
            if (best < 0) return false; var at = Spot(best); var half = st.Across * (b.Wide / 2); Say(new Told(OrderKind.Fire, group, at.X - half.X, at.Y - half.Y, at.X + half.X, at.Y + half.Y, (int)FireSize.Full)); return true;
        }
        foreach (var k in st.Howitzers) { var q = _squads[k]; if (Standing(q) > 0) told |= Fire(k, new Vector2(q.X, q.Z), _d.GunTank.Least, _d.GunTank.Reach, q.Truck - FirstTruck); }
        return told;
    }

    // ---- v0.1.6 (item 10a, the owner: "the bugs seem to clump up in the sides And stop attacking even after they've basically beat us, they should continue pressing the attack to destroy
    // the ship"). The cause was the waves' order: each nest was sent once, at its own spot on the front line, and nothing more. A nest under an attack order goes to that spot and fights
    // only what comes within reach of its bugs (9 to 15 m); once its part of the line was beaten it stood there, and the nests that came in at the ends, where the line's fire is thinnest,
    // lived to stand there in heaps. Now the script presses them on, as the Hive presses its own parties on in a war (BattleSim.War.HiveWar.cs RunAttack): spectate nests are not the
    // Hive's to command (put down by the script), so nothing else did. A normal war's nests are the Hive's and were never left like this.

    /// <summary>Every press.every seconds: each living nest of the waves that reached where it was sent, or whose mark is dead, gone or moved off, is sent on: at the nearest of our people
    /// within press.near metres, else the nearest building of ours within press.near, else the ship (nearest of our people anywhere once the ship is gone).</summary>
    private void Press()
    {
        var st = _stage!; var pr = st.Plan.Press; var arrive = pr.Arrive * pr.Arrive;
        for (var n = 0; n < st.Nests; n++)
        {
            if (SceneNest(st, n) is not { Able: > 0 } h) continue;
            float gx = h.GoX - h.X, gz = h.GoZ - h.Z; var reached = gx * gx + gz * gz < arrive; bool again;
            switch (st.Aim[n])
            {
                case 1: { ref readonly var b = ref _b[st.Ref[n]]; float mx = b.X - h.GoX, mz = b.Z - h.GoZ; again = !b.Able || b.Gone || b.Side != Side.Humans || mx * mx + mz * mz > arrive; break; } // dead, or gone off: after whoever is nearest now
                case 2: again = Find(st.Ref[n]) is not { Stands: true, Side: Side.Humans }; break; // fallen: on to the next
                case 3: again = _w!.Ship.Ruin; break; // at the ship: it stays at the ship
                case SceneHill: again = _tick - st.Ref[n] > ISimView.TicksPerSecond && VergerOf(h) < 0; if (!again && h.Plan != Plan.Attack) { SceneAtLine(st, n); st.Aim[n] = SceneHill; st.Ref[n] = (int)_tick; } break; /* v0.3.11 (v0311-spectate): its Hill bug works along the wall; the rest go on once it is dead */
                case SceneOff: again = false; break; // v0.3.10 (v0310-spectate): it has drawn off, until the lull is over
                default: again = reached; break; // its spot on the line taken
            }
            if (again) PressOn(st, n, h);
        }
    }

    private void PressOn(SpectateStage st, int n, Household h)
    {
        var pr = st.Plan.Press; var w = _w!; var near = pr.Near * pr.Near; var man = -1; var md = near;
        for (var i = 0; i < FirstBug; i++) { ref readonly var b = ref _b[i]; if (b.Side != Side.Humans || !b.Able || b.Gone) continue; float dx = b.X - h.X, dz = b.Z - h.Z, d = dx * dx + dz * dz; if (d < md) { md = d; man = i; } }
        if (man < 0)
        {
            Structure? best = null; var bd = near; foreach (var s in w.Buildings) { if (s.Side != Side.Humans || !s.Stands || Lined(KindOf(s))) continue; float dx = s.X - h.X, dz = s.Z - h.Z, d = dx * dx + dz * dz; if (d < bd) { bd = d; best = s; } }
            if (best is not null) { st.Aim[n] = 2; st.Ref[n] = best.Number; GiveHouse(h, new Told(OrderKind.Attack, 0, best.X, best.Z)); h.Because = Why.Nearest; return; }
            if (!w.Ship.Ruin) { st.Aim[n] = 3; st.Ref[n] = w.Ship.Number; GiveHouse(h, new Told(OrderKind.Attack, 0, w.Ship.X, w.Ship.Z)); h.Because = Why.PlanOrdered; return; }
            md = float.MaxValue; for (var i = 0; i < FirstBug; i++) { ref readonly var b = ref _b[i]; if (b.Side != Side.Humans || !b.Able || b.Gone) continue; float dx = b.X - h.X, dz = b.Z - h.Z, d = dx * dx + dz * dz; if (d < md) { md = d; man = i; } }
            if (man < 0) return; // nobody of ours is left
        }
        st.Aim[n] = 1; st.Ref[n] = man; GiveHouse(h, new Told(OrderKind.Attack, 0, _b[man].X, _b[man].Z)); h.Because = Why.Nearest;
    }

    // ---- v0.1.6 (item 10b, the owner: "a human economy should be setup recruiting troops, making new defeneses etc, showing the player how a game could go"; the owner chose a scripted
    // plan). The steps of data/spectate.json economy are given at their second through the orders a player gives (Research, Make at the ship, Build, Switch), so the game's own rules
    // decide: what it costs, who builds it, how long it takes, and whether it can be done at all. One the rules refuse now is tried again each second for economy.patience seconds.

    private void Steps(float now)
    {
        var st = _stage!; var e = st.Plan.Economy; var w = _w!; var ship = w.Ship;
        for (var n = 0; n < e.Steps.Length; n++)
        {
            var t = e.Steps[n]; if (st.Given[n] >= t.Many || now < t.At) continue;
            if (t.Switch is null && now > t.At + e.Patience) { st.Given[n] = t.Many; continue; } // the rules never took it: given up, as a player gives up
            var what = st.What[n];
            if (t.Research is not null) { if (ship.Ruin) continue; if (!w.Known.Contains(_d.Makes[what].Name)) Say(new Told(OrderKind.Research, -1, 0, 0, What: what)); if (w.Known.Contains(_d.Makes[what].Name) || ship.Queue.Contains(what)) st.Given[n] = t.Many; }
            else if (t.Make is not null) { while (!ship.Ruin && st.Given[n] < t.Many) { var was = ship.Queue.Count; Say(new Told(OrderKind.Make, ship.Number, What: what)); if (ship.Queue.Count == was) break; st.Given[n]++; } }
            else if (t.Switch is not null) { for (var bi = 0; bi < w.Buildings.Count; bi++) { var s = w.Buildings[bi]; if (s.Kind == what && s.Side == Side.Humans && s.Stands && s.Recipe != st.Recipe[n]) Say(new Told(OrderKind.Switch, s.Number, What: st.Recipe[n])); } /* v0.3.6 (contract, D01): by index, as an order may place */ } // v0.1.6 (review): kept all battle, so a works finished late, or a new one, is switched once it stands
            else while (st.Given[n] < t.Many && BuildStep(st, n, t, st.Given[n])) st.Given[n]++;
        }
    }

    /// <summary>The i-th building of a build step, at its spot or, refused there, nudged economy.nudge metres at a time as a player moves a refused click (economy.tries tries). True: placed.</summary>
    private bool BuildStep(SpectateStage st, int n, SpectatePlan.StepPart t, int i)
    {
        var w = _w!; var kind = st.What[n]; var line = Lined(_d.Buildings[kind]); var from = t.From == "ship" ? new Vector2(w.Ship.X, w.Ship.Z) : st.Mid;
        var c = from + st.Ahead * t.Ahead + st.Across * (t.Across + (i - (t.Many - 1) / 2f) * t.Gap); var half = st.Across * (t.Long / 2);
        var e = st.Plan.Economy;
        for (var k = 0; k < e.Tries; k++)
        {
            var step = (k + 1) / 2 * e.Nudge * (k % 2 == 0 ? -1 : 1); var at = c + (line ? st.Ahead * step : st.Across * step); // a line moves back and forth, a building sideways
            var o = line ? new Told(OrderKind.Build, -1, at.X - half.X, at.Y - half.Y, at.X + half.X, at.Y + half.Y, What: kind) : new Told(OrderKind.Build, -1, at.X, at.Y, at.X + st.Ahead.X * 10, at.Y + st.Ahead.Y * 10, What: kind) /* the second point only says which way it faces: the bugs */;
            if (!CanBuild(o).Can) continue; var number = w.NextNumber; Say(o); if (w.NextNumber == number) continue;
            for (var p = 0; p < t.Squads; p++) Post(st, at + st.Across * (-t.Long / 2 + (p + 0.5f) * t.Long / t.Squads), -1, number); return true;
        }
        return false;
    }

    /// <summary>Every economy.replace.every seconds: a post whose squad is spent is empty; a free rifle squad goes to each empty post whose line is dug or whose bunker is finished
    /// (front line first; into a bunker as a player sends a squad onto it), and the ship is told to make a squad for each post still empty, at most economy.replace.queue waiting at once.</summary>
    private void Replace()
    {
        var st = _stage!; var r = st.Plan.Economy.Replace; var w = _w!; var empty = 0;
        for (var p = 0; p < st.Posts; p++) if (st.PostSquad[p] >= 0 && _squads[st.PostSquad[p]] is var q && (q.Used == 0 || q.Trade != Trade.Soldiers || q.Truck >= 0 /* v0.3.10 (v0310-spectate): one in an aircraft is on its way to it */ || q.Able < r.Least || _b[q.First].Id != st.PostId[p])) st.PostSquad[p] = -1; // spent, or its place given to a new squad
        for (var p = 0; p < st.Posts; p++)
        {
            if (st.PostSquad[p] >= 0 || st.PostLine[p] >= 0 && Find(st.PostLine[p]) is not { Stands: true }) continue; var k = FreeRifles(st, r.Least); if (k < 0) { empty++; continue; }
            var into = st.PostLine[p] >= 0 && Find(st.PostLine[p]) is { } on && KindOf(on).Does == Purpose.Bunker ? 2 : 0; // v0.1.6 (review): a bunker's post: the squad goes in (BattleSim.War.Garrison.cs Enter)
            st.PostSquad[p] = k; st.PostId[p] = _b[_squads[k].First].Id; Say(new Told(OrderKind.Move, k, st.PostX[p], st.PostZ[p], What: into));
        }
        if (empty == 0 || w.Ship.Ruin) return; var hall = SceneHall(); /* v0.3.11 (v0311-spectate): the muster hall behind the wall */ var waiting = 0; foreach (var m in hall.Queue) if (m == st.SquadMake) waiting++;
        for (; waiting < Math.Min(empty, r.Queue); waiting++) { var was = hall.Queue.Count; Say(new Told(OrderKind.Make, hall.Number, What: st.SquadMake)); if (hall.Queue.Count == was) break; }
    }

    /// <summary>A rifle squad nobody's post holds, with at least least men able (one made at the ship and come to its meeting point, or one whose post fell). -1: none.</summary>
    private int FreeRifles(SpectateStage st, int least)
    {
        for (var k = 0; k < Infantry; k++) if (FreeRifle(st, k, least)) return k; return -1;
    }
    private bool FreeRifle(SpectateStage st, int k, int least)
    {
        var q = _squads[k]; if (q.Used == 0 || q.Trade != Trade.Soldiers || q.Carried || q.Able < least || SceneBusy(st, k) /* v0.3.10 (v0310-spectate): it waits for a lift */) return false; for (var p = 0; p < st.Posts; p++) if (st.PostSquad[p] == k && st.PostId[p] == _b[q.First].Id) return false; return true;
    }
}
