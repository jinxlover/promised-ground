using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.1.5 (spectate): the staged battle of the main menu's "Spectate battle" (Spectate.cs, data/spectate.json). Stage lays it out once, at tick 0, with the war's own parts: trench
// lines (Place + Lay, dug at once), squads raised on them and sent into them, howitzer and mortar pits (built, crewed, full of shells), Ox tanks and howitzer tanks raised as a gun works
// raises them. Each step, before anything else (Staged): the waves of nests are put down and sent at the line, the batteries and the howitzer tanks fire at the thickest bugs in
// front of the line every so often, the Ox tanks drive out once, and the tanks' shells are filled up (no trucks come to this battle). The script is the only voice: the door
// (SpectateStage) lets no order, cheat or changed number in from outside, so a watcher's hands never reach the battle. One thread, like everything between steps.
public sealed partial class BattleSim
{
    [Save.Made("the spectate battle's script; a spectate battle is never saved")] private SpectateStage? _stage;

    /// <summary>A spectate battle: only its own script gives orders.</summary>
    public bool Spectated => _stage is not null;

    /// <summary>Where a watcher's camera starts in a spectate battle: a point behind the middle of the front line, the way to the bugs (a unit vector) and the view's width. False: not one.</summary>
    public bool Watching(out Vector2 at, out Vector2 ahead, out float width)
    {
        if (_stage is not { } st) { at = ahead = default; width = 0; return false; }
        at = st.Mid - st.Ahead * st.Plan.Look.Back; ahead = st.Ahead; width = st.Plan.Look.Width; return true;
    }

    /// <summary>The script, and the door every order, cheat and changed number from outside must pass: only the script's own pass.</summary>
    private sealed class SpectateStage(SpectatePlan plan) : IDoor
    {
        public readonly SpectatePlan Plan = plan; public Vector2 Mid, Ahead, Across; public float Long; public int Wave; public long NextBarrage, NextShells; public bool Advanced;
        public readonly List<int> Ox = [], Howitzers = []; public bool Speaking; public IDoor? Inner;
        /// <summary>Living bugs by square (spectate.json barrage.cell) in front of the line, for the barrage (made once; at most 64 by 64 squares).</summary>
        public readonly int[] Count = new int[64 * 64];
        public bool Pass(long tick, in Told order) => Speaking && (Inner?.Pass(tick, order) ?? true);
        public bool Pass(long tick, in Cheat cheat) => Speaking && (Inner?.Pass(tick, cheat) ?? true);
        public bool Pass(long tick, BattleData numbers) => false;
    }

    /// <summary>The script's own order or cheat, through its own door.</summary>
    private void Say(in Told order) { var st = _stage!; st.Speaking = true; try { Give(order); } finally { st.Speaking = false; } }
    private string Say(in Cheat cheat) { var st = _stage!; st.Speaking = true; try { return Do(cheat); } finally { st.Speaking = false; } }

    /// <summary>Lays the battle out. Once, before the first step, on a war made for it (SpectatePlan.Make).</summary>
    internal void Stage(SpectatePlan p)
    {
        if (_w is null || _tick != 0 || _stage is not null) throw new InvalidOperationException("A spectate battle is staged once, on a new war.");
        var pl = _w.Planet; var ship = new Vector2(pl.ShipX, pl.ShipZ); var ahead = Vector2.Normalize(new Vector2(pl.HiveX, pl.HiveZ) - ship); var across = new Vector2(-ahead.Y, ahead.X);
        var st = new SpectateStage(p) { Ahead = ahead, Across = across, Long = p.Trenches[0].Long }; var step = MathF.Max(5, p.War.Step);
        var found = false; for (var k = 0; k < 80 && !found; k++) { st.Mid = ship + ahead * (p.War.Out + (k + 1) / 2 * step * (k % 2 == 0 ? 1 : -1)); found = Clear(st); }
        if (!found) throw new InvalidDataException($"spectate.json: no dry, free ground for the line near {p.War.Out} m from the ship on seed {p.Seed}");
        _stage = st; Door = Door; // whatever door there was stands behind the script's
        ShowAll = true; // a watcher sees the whole battle: every wave from where it is put down, at night too (the fog is the player's, and nobody plays here)
        float yawAhead = MathF.Atan2(ahead.X, ahead.Y), yawAcross = MathF.Atan2(across.X, across.Y);
        foreach (var t in p.Trenches)
        {
            var c = st.Mid - ahead * t.Back; var line = Place(TrenchKind(), c.X, c.Y, yawAcross, 0f) ?? throw new InvalidOperationException("No room for a trench line"); line.Long = t.Long; line.Built = 1; Lay(line);
            var gap = t.Long / Math.Max(1, t.Squads);
            for (var i = 0; i < t.Squads; i++) { var at = c + across * (-t.Long / 2 + (i + 0.5f) * gap); var k = RaiseSquad(Trade.Soldiers, _d.Squads.Size, at.X, at.Y); if (k < 0) throw new InvalidOperationException("No room for another squad"); Say(new Told(OrderKind.Move, k, at.X, at.Y)); }
        }
        void Row(string kind, int many, float back, float gap, Action<Structure> each)
        {
            var c = st.Mid - ahead * back; for (var i = 0; i < many; i++) { var at = c + across * ((i - (many - 1) / 2f) * gap); var s = Place(BuildingKind(kind), at.X, at.Y, yawAhead, 1) ?? throw new InvalidOperationException($"No room for a {kind}"); each(s); }
        }
        Row("howitzer_pit", p.Guns.Howitzers, p.Guns.HowitzersBack, p.Guns.Gap, s => { if (s.Tube >= 0) _tubes[s.Tube].Rounds = _d.Howitzer.Rounds; });
        Row("mortar_pit", p.Guns.Mortars, p.Guns.MortarsBack, p.Guns.Gap, s => { if (s.Tube >= 0) _tubes[s.Tube].Rounds = _d.Mortar.Rounds; });
        Vehicles("ox", p.Tanks.Ox, p.Tanks.OxBack, p.Tanks.Gap); Vehicles("howitzer_tank", p.Tanks.HowitzerTanks, p.Tanks.HowitzerTanksBack, p.Tanks.Gap);
        foreach (var r in _w.Rides) if (r.Lift != Lift.None) { if (r.BattleTank) st.Ox.Add(r.Squad); else if (r.GunTank) st.Howitzers.Add(r.Squad); }
        foreach (var name in p.Switches) Say(new Cheat(Enum.Parse<CheatKind>(name), 1));
        st.NextBarrage = Ticks(p.Barrage.Every); st.NextShells = Ticks(p.TankShells);
    }

    private static long Ticks(float seconds) => (long)MathF.Round(seconds * ISimView.TicksPerSecond);

    /// <summary>Every spot the layout uses is on dry ground nothing stands on, well inside the map.</summary>
    private bool Clear(SpectateStage st)
    {
        var p = st.Plan; var edge = _g.Half - 60;
        bool Free(Vector2 v) => MathF.Abs(v.X) < edge && MathF.Abs(v.Y) < edge && !_g.Stuck(v.X, v.Y) && _g.Water(v.X, v.Y) <= 0;
        bool Line(float back, float wide) { var c = st.Mid - st.Ahead * back; for (var s = -wide / 2; s <= wide / 2; s += 4) if (!Free(c + st.Across * s)) return false; return true; }
        foreach (var t in p.Trenches) if (!Line(t.Back, t.Long + 8)) return false;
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
            var at = c + st.Across * ((i - (many - 1) / 2f) * gap); var from = at - st.Ahead * off; // RaiseVehicle puts it so far ahead of the works
            var s = new Structure { Slot = -1, Number = -1, Kind = works, Side = Side.Humans, X = from.X, Z = from.Y, Yaw = yaw, Built = 1, Recipe = recipe, RallyX = at.X, RallyZ = at.Y };
            RaiseVehicle(s); if (s.Why != "") throw new InvalidOperationException($"spectate.json: {raises} {i + 1} of {many}: {s.Why}");
        }
    }

    /// <summary>The script's work for this step: waves, barrages, the Ox tanks' advance, the tanks' shells. At the start of the step, before the orders of this step are carried out.</summary>
    private void Staged()
    {
        var st = _stage!; var p = st.Plan; var now = _tick * Dt;
        for (; st.Wave < p.Waves.Length && p.Waves[st.Wave].At <= now; st.Wave++) PutWave(p.Waves[st.Wave]);
        if (!st.Advanced && now >= p.Advance.At) { st.Advanced = true; foreach (var k in st.Ox) { var q = _squads[k]; var to = new Vector2(q.X, q.Z) + st.Ahead * (p.Tanks.OxBack + p.Advance.Out); Say(new Told(OrderKind.Move, k, to.X, to.Y)); } }
        if (_tick >= st.NextShells) { st.NextShells = _tick + Ticks(p.TankShells); for (var i = 0; i < _w!.Rides.Length; i++) { ref var r = ref _w.Rides[i]; if (r.Lift == Lift.None) continue; if (r.BattleTank) r.Shells = Math.Max(r.Shells, _d.BattleTank.Shells); else if (r.GunTank) r.Shells = Math.Max(r.Shells, _d.GunTank.Shells); } }
        if (_tick >= st.NextBarrage) st.NextBarrage = _tick + Ticks(Barrage() ? p.Barrage.Every : p.Barrage.Retry);
    }

    /// <summary>A wave's nests stand across the way in front of the line and are sent at the part of the line before them.</summary>
    private void PutWave(SpectatePlan.WavePart w)
    {
        var st = _stage!; var fires = w.Fire; var every = w.Fire > 0 ? Math.Max(1, w.Nests / w.Fire) : int.MaxValue; var edge = _g.Half - 30;
        for (var n = 0; n < w.Nests; n++)
        {
            var side = w.Nests == 1 ? 0 : w.Wide * ((n + 0.5f) / w.Nests - 0.5f); var at = st.Mid + st.Ahead * w.Out + st.Across * side; at = Vector2.Clamp(at, new Vector2(-edge), new Vector2(edge));
            var fire = fires > 0 && n % every == every / 2; if (fire) fires--;
            var k = RaiseHouse(w.Size, SeamOf(_dice.Below(64)), at.X, at.Y, -1, fire); if (k < 0) return; // the war is full of bugs: the rest of the wave stays away
            var to = st.Mid + st.Across * Math.Clamp(side, -st.Long / 2, st.Long / 2); GiveHouse(_houses[k], new Told(OrderKind.Attack, 0, to.X, to.Y));
        }
    }

    /// <summary>Both batteries and the howitzer tanks are told to fire at the thickest living bugs in front of the line that each can reach, shared out (v0.1.6, item 4). True: somebody was told.</summary>
    private bool Barrage()
    {
        var st = _stage!; var b = st.Plan.Barrage; var Cell = b.Cell; var deep = Math.Clamp((int)MathF.Ceiling((b.To - b.From) / Cell), 1, 64); var wide = Math.Clamp((int)MathF.Ceiling((st.Long + 200) / Cell), 1, 64);
        var count = st.Count.AsSpan(0, deep * wide); count.Clear(); var all = st.Count; var any = false;
        foreach (ref readonly var v in _b.AsSpan())
        {
            if (v.Side != Side.Bugs || !v.Able) continue; var d = new Vector2(v.X, v.Z) - st.Mid; float fwd = Vector2.Dot(d, st.Ahead) - b.From, side = Vector2.Dot(d, st.Across) + wide * Cell / 2;
            if (fwd < 0 || side < 0) continue; int i = (int)(fwd / Cell), j = (int)(side / Cell); if (i >= deep || j >= wide) continue; count[i * wide + j]++; any = true;
        }
        if (!any) return false; var told = false;
        Vector2 Spot(int c) => st.Mid + st.Ahead * (b.From + (c / wide + 0.5f) * Cell) + st.Across * ((c % wide + 0.5f) * Cell - wide * Cell / 2);
        // v0.1.6 (item 4): each is told in turn, and each takes the square worth most once the guns already shelling near it (those told before it in this barrage too) are counted
        // (BattleSim.Squads.cs Shared): the shells spread over the thickest crowds instead of every gun on the one thickest.
        bool Fire(int group, Vector2 from, float least, float reach, Battery? self, int ride)
        {
            var best = -1; var bw = 0f; for (var c = 0; c < deep * wide; c++) { if (all[c] == 0 || all[c] <= bw) continue; var spot = Spot(c); var r = Vector2.Distance(spot, from); if (r <= least + 10 || r >= reach - 10) continue; var worth = Shared(all[c], spot.X, spot.Y, null, self, ride); if (worth > bw) { bw = worth; best = c; } }
            if (best < 0) return false; var at = Spot(best); var half = st.Across * (b.Wide / 2); Say(new Told(OrderKind.Fire, group, at.X - half.X, at.Y - half.Y, at.X + half.X, at.Y + half.Y, (int)FireSize.Full)); return true;
        }
        for (var k = 0; k < _batteries.Length; k++)
        {
            var y = _batteries[k]; var mid = Vector2.Zero; var guns = 0; for (var i = y.First; i < y.First + y.Count; i++) if (!_tubes[i].Missing) { mid += new Vector2(_tubes[i].X, _tubes[i].Z); guns++; }
            if (guns > 0) told |= Fire(Infantry + k, mid / guns, KindOf(y).Least, KindOf(y).Reach, y, -1);
        }
        foreach (var k in st.Howitzers) { var q = _squads[k]; if (Standing(q) > 0) told |= Fire(k, new Vector2(q.X, q.Z), _d.GunTank.Least, _d.GunTank.Reach, null, q.Truck - FirstTruck); }
        return told;
    }
}
