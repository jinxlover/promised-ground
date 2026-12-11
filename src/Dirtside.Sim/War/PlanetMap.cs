using System.Numerics;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim;

/// <summary>A field of ore as the planet was made. Ore: its place in planet.json. Start: it belongs to a headquarters' starting pool, so whoever lands there knows it.</summary>
public readonly record struct OreField(int Ore, Good Good, float X, float Z, float Radius, int Amount, bool Start);

/// <summary>
/// The whole planet, coarse: one point for every <see cref="Step"/> metres, row by row from the corner with the lowest x and z. For long ways, the minimap and the preview.
/// Cost: how many times as long crossing that square takes as open ground, 0 = it can't be crossed.
/// </summary>
public sealed class Overview
{
    public const float Step = 64; public readonly int N; public readonly float Half; public readonly float[] Height, Cost, Slope; public readonly GroundKind[] Ground; public readonly byte[] Look;
    /// <summary>Between which two rivers the middle of a square lies (<see cref="PlanetLand.BankOf"/>).</summary>
    public readonly int[] Bank;
    public int At(float x, float z) => Math.Clamp((int)((z + Half) / Step), 0, N - 1) * N + Math.Clamp((int)((x + Half) / Step), 0, N - 1);
    public Vector2 Middle(int at) => new((at % N + 0.5f) * Step - Half, (at / N + 0.5f) * Step - Half);

    internal Overview(PlanetLand land)
    {
        Half = (float)land.HalfSize; N = (int)MathF.Round(2 * Half / Step); Height = new float[N * N]; Cost = new float[N * N]; Slope = new float[N * N]; Ground = new GroundKind[N * N]; Look = new byte[N * N]; var bank = Bank = new int[N * N]; var river = new float[N * N];
        Parallel.For(0, N, j => { for (var i = 0; i < N; i++) { var c = j * N + i; var p = Middle(c); Ground[c] = land.Lie(p.X, p.Y, out Cost[c], out Height[c], out Slope[c], 12); Look[c] = (byte)land.Look(p.X, p.Y); bank[c] = land.BankOf(p.X, p.Y); river[c] = land.River(p.X, p.Y); } });
        // A river is narrower than a square, and still nobody steps over it: wherever two neighbours lie on different banks, the one nearer to it is river.
        var wet = new bool[N * N]; for (var j = 0; j < N; j++) for (var i = 0; i < N; i++) { var c = j * N + i; if (i + 1 < N) Part(c, c + 1); if (j + 1 < N) Part(c, c + N); if (i + 1 < N && j + 1 < N) Part(c, c + N + 1); if (i > 0 && j + 1 < N) Part(c, c + N - 1); }
        void Part(int a, int b) { if (bank[a] != bank[b]) wet[river[a] < river[b] ? a : b] = true; }
        for (var c = 0; c < wet.Length; c++) if (wet[c]) { Ground[c] = GroundKind.Water; Cost[c] = 0; }
        foreach (var f in land.Fords) for (var dz = -1; dz <= 1; dz++) for (var dx = -1; dx <= 1; dx++) { var p = f + new Vector2(dx, dz) * Step; if (MathF.Abs(p.X) >= Half || MathF.Abs(p.Y) >= Half) continue; var c = At(p.X, p.Y); if (Ground[c] == GroundKind.Water && Vector2.Distance(Middle(c), f) < Step * 1.5f) { Ground[c] = GroundKind.Ford; Cost[c] = land.FordCost; } }
    }

    /// <summary>Metres of open ground that the way from every square to this place is worth; infinity where there is none. Some tens of milliseconds: not for every tick.</summary>
    public float[] Ways(float x, float z)
    {
        var d = new float[N * N]; Array.Fill(d, float.PositiveInfinity); var todo = new PriorityQueue<int, float>(N * 8); var from = At(x, z); d[from] = 0; todo.Enqueue(from, 0);
        while (todo.TryDequeue(out var c, out var v))
        {
            if (v > d[c]) continue; int cx = c % N, cz = c / N; for (var oz = -1; oz <= 1; oz++) for (var ox = -1; ox <= 1; ox++)
            {
                if ((ox | oz) == 0 || (uint)(cx + ox) >= (uint)N || (uint)(cz + oz) >= (uint)N) continue; var o = c + oz * N + ox; if (Cost[o] <= 0) continue; var w = v + (ox != 0 && oz != 0 ? Step * 1.4142f : Step) * 0.5f * (Cost[o] + MathF.Max(1, Cost[c])); if (w < d[o]) { d[o] = w; todo.Enqueue(o, w); }
            }
        }
        return d;
    }
}

/// <summary>
/// A planet made from its number and the settings of a new war: where the two headquarters stand, what lies in the ground, the ground itself and a coarse overview.
/// Same number, settings and planet.json, same planet, on any PC. Layouts that aren't fair are thrown away, and the next one for that number is tried.
/// </summary>
public sealed class PlanetMap
{
    /// <summary>Grows when the same number gives another planet than before. A saved war keeps the one it was made with beside <see cref="Number"/>.</summary>
    public const int Version = 1;
    /// <summary>From this half width on a war is on a real planet; below it on the small proving ground of the tests.</summary>
    public const float Least = 4000;

    public ulong Seed { get; private init; }
    public float Half { get; private init; }
    public Vector2 Ship { get; private init; } public Vector2 Hive { get; private init; }
    public PlanetLand Land { get; private init; } = null!;
    public Overview Overview { get; private set; } = null!;
    public IReadOnlyList<OreField> Fields { get; private init; } = [];
    /// <summary>v0.1.1 (A6.2): the fields (places in <see cref="Fields"/>) where a minor bug colony stands at the landing. Picked with the map's own dice, so the same planet has the same colonies:
    /// rich fields (hive.json colonies.fieldLeast), no starting field, far enough from the ship, the Hive and each other. v0.1.2 (maps W2, B3 4): as many as the new war asks for (WarSetup.Colonies),
    /// else as many as the planet's rich fields allow, never more than hive.json colonies.most.</summary>
    public IReadOnlyList<int> Colonies { get; private init; } = [];
    /// <summary>v0.1.2 (maps W2): how many colonies this planet has by its own rules (the New Game page's slider starts there), and how many the war asked for (-1: by the rules).
    /// When Asked is more than <see cref="Colonies"/> holds, the rest didn't fit.</summary>
    public int OwnColonies { get; private init; } public int Asked { get; private init; } = -1;
    /// <summary>How many layouts it took, and why the others were thrown away.</summary>
    public int Tries { get; private set; } public IReadOnlyDictionary<string, int> Refused { get; private set; } = new Dictionary<string, int>();
    /// <summary>Metres of open ground that the walk from the ship to the Hive is worth, round everything.</summary>
    public float Walk { get; private set; }
    public float Apart => Vector2.Distance(Ship, Hive);

    private BattleData.PlanetData _d = null!; private BattleData.PlanetSize _z = null!; private WarSetup _w = null!;

    /// <summary>One number for all of it: the layout and the coarse ground. To see whether a saved war would stand on the same planet.</summary>
    public ulong Number { get { var h = Dice.Mix(Seed); void In(float v) => h = Dice.Mix(h ^ BitConverter.SingleToUInt32Bits(v)); In(Half); In(Ship.X); In(Ship.Y); In(Hive.X); In(Hive.Y); foreach (var f in Fields) { In(f.Ore); In(f.X); In(f.Z); In(f.Amount); } foreach (var c in Colonies) In(c); for (var i = 0; i < Overview.Height.Length; i++) { In(Overview.Height[i]); In((float)Overview.Ground[i]); } return h; } }

    public static PlanetMap Make(ulong seed, WarSetup war, BattleData? data = null)
    {
        var all = data ?? BattleData.Load(); var d = all.Planet; var colonies = all.Hive.Colonies ?? new BattleData.ColoniesData(); var size = SizeFor(d, war.Half); var refused = new Dictionary<string, int>(); var layouts = 0; void No(string why) => refused[why] = refused.GetValueOrDefault(why) + 1;
        for (var k = 0; ; k++)
        {
            // After many layouts the rules give way little by little, so that odd settings have a planet too.
            var give = MathF.Pow(1.1f, MathF.Max(0, k - d.Fair.Patience) / 50f); var m = Attempt(seed, k, size, war, d, colonies); if (m is null) { No("no room for both sides"); if (k < 20000) continue; throw new InvalidOperationException("No planet can be made with these numbers (planet.json)."); }
            // v0.1.5: whole layouts are slow, and two refusals ("no way between the two sides", "ore that nobody can reach") never give way, so the layouts have an end too.
            // Without it numbers the Planet tab allows (ore chances near 1.5 on a small district) spun for ever on the New War page and at the start of the war.
            if (++layouts > MostLayouts) throw new InvalidOperationException("No planet can be made with these numbers (planet.json).");
            if (m.Judge(give) is { } why) { No(why); continue; } m.Overview = new Overview(m.Land); if (m.Reach(give) is { } far) { No(far); continue; } m.Tries = k + 1; m.Refused = refused; return m;
        }
    }

    /// <summary>v0.1.5: the most whole layouts judged before the map maker gives up and says so. By then every refusal that can give way has given way many times over.</summary>
    public const int MostLayouts = 3000;

    internal static BattleData.PlanetSize SizeFor(BattleData.PlanetData d, float half) => d.Sizes.MinBy(s => MathF.Abs(s.Across / 2 - half)) ?? throw new InvalidDataException("planet.json has no sizes");

    // ---- One layout

    private static PlanetMap? Attempt(ulong seed, int k, BattleData.PlanetSize size, WarSetup war, BattleData.PlanetData d, BattleData.ColoniesData c)
    {
        var dice = new Dice(Dice.Mix(seed + 0x91A7) ^ (ulong)k * 0x9E3779B97F4A7C15UL); var half = size.Across / 2; var s = size.Scale; var edge = 2500 * s; var (near, far) = war.Apart > 0 ? (war.Apart * 0.98f, war.Apart * 1.02f) : (size.Near, size.Far); far = MathF.Max(far, near + 1);
        // We land near an edge, the Hive stands somewhere in the west of us: the camera and the first camp look that way.
        var out1 = half - dice.Range(edge, 2 * edge); var along = dice.Range(-half + 2 * edge, half - 2 * edge); var ship = dice.Below(3) switch { 0 => new Vector2(out1, along), 1 => new Vector2(MathF.Abs(along), out1), _ => new Vector2(MathF.Abs(along), -out1) }; var hive = Vector2.Zero; var found = false;
        for (var t = 0; t < 200 && !found; t++) { var a = dice.Range(-1.15f, 1.15f); var r = dice.Range(near, far); hive = ship - r * new Vector2(MathF.Cos(a), MathF.Sin(a)); found = MathF.Abs(hive.X) < half - 1.2f * edge && MathF.Abs(hive.Y) < half - 1.2f * edge; } if (!found) return null;
        // Rivers: the one family of lines, shifted until none runs through a start.
        PlanetLand? land = null; for (var t = 0; t < 12 && land is null; t++) { var l = new PlanetLand(seed + (ulong)k * 0x1F123BB5UL, half, ship, hive, size.RiverEvery, dice.Unit() * Math.Tau, dice.Unit() * size.RiverEvery, d.Land); if (l.River(ship.X, ship.Y) > 620 && l.River(hive.X, hive.Y) > 620) land = l; } if (land is null) return null;
        land.Regions = Regions(ref dice, half, size.Regions); land.Wooded = dice.Range(-1, 1); land.Rugged = dice.Range(-1, 1); var watery = dice.Range(0.3f, 1.8f); Ranges(land, ref dice, size, d.Land); land.Passes.RemoveAll(p => !Through(land, p)); Lakes(land, ref dice, size, d.Land, watery); Fords(land, ref dice, d.Land); var fields = Ores(land, ref dice, size, war, d); if (fields is null) return null; foreach (var f in fields) land.AddOre(f.X, f.Z, f.Radius);
        var colonies = PickColonies(fields, ship, hive, ref dice, war, c, out var own);
        return new PlanetMap { Seed = seed, Half = half, Ship = ship, Hive = hive, Land = land, Fields = fields, Colonies = colonies, OwnColonies = own, Asked = war.Colonies < 0 ? -1 : Math.Min(war.Colonies, MostColonies(c)), _d = d, _z = size, _w = war };
    }

    /// <summary>v0.1.1 (A6.2): where colonies crop up. Every rich field that meets the rules may hold one; the richest first (a little luck in the order), each far enough from those taken.
    /// v0.1.2 (maps W2, B3 4): War.Colonies -1: by these rules; 0: none; more: exactly that many where the fields allow. Fewer keeps the richest. More eases apart down to colonies.apartLeast,
    /// then takes poorer fields down to colonies.fieldLeastFloor, then stops: the count is what fits. Never more than colonies.most. own: the count by the rules.</summary>
    private static int[] PickColonies(List<OreField> fields, Vector2 ship, Vector2 hive, ref Dice dice, WarSetup war, BattleData.ColoniesData c, out int own)
    {
        var floor = Math.Min(c.FieldLeast, c.FieldLeastFloor); var order = new List<(int Field, float Score)>();
        for (var f = 0; f < fields.Count; f++) { var o = fields[f]; var luck = dice.Range(0.8f, 1.2f); var at = new Vector2(o.X, o.Z); if (o.Start || o.Good == Good.Stone /* v0.3.4 (v034-stores, B11): bugs never found on stone */ || o.Amount < floor || Vector2.Distance(at, ship) < c.FromShip || Vector2.Distance(at, hive) < c.FromHive) continue; order.Add((f, o.Amount * luck)); }
        order.Sort((a, b) => b.Score.CompareTo(a.Score)); var most = MostColonies(c); var taken = new List<int>();
        void Take(float least, float apart, int upTo)
        {
            foreach (var (f, _) in order)
            {
                if (taken.Count >= upTo) return; if (fields[f].Amount < least || taken.Contains(f)) continue; var at = new Vector2(fields[f].X, fields[f].Z); var free = true; foreach (var t in taken) free &= Vector2.Distance(at, new(fields[t].X, fields[t].Z)) >= apart; if (free) taken.Add(f);
            }
        }
        Take(c.FieldLeast, c.Apart, most); own = taken.Count; var asked = war.Colonies < 0 ? own : Math.Min(war.Colonies, most); if (asked <= taken.Count) return [.. taken.GetRange(0, asked)];
        // More than the rich fields allow: first closer together, then on poorer fields, a little at a time.
        const int steps = 4; for (var k = 1; k <= steps && taken.Count < asked; k++) Take(c.FieldLeast, c.Apart + (c.ApartLeast - c.Apart) * k / steps, asked);
        for (var k = 1; k <= steps && taken.Count < asked; k++) Take(c.FieldLeast + (floor - c.FieldLeast) * (float)k / steps, Math.Min(c.Apart, c.ApartLeast), asked);
        return [.. taken];
    }

    /// <summary>v0.1.2 (maps W2 review): hive.json colonies.most, never more than the war's buildings hold (IWar.MostBuildings counts 4 places for each of 100 colonies).</summary>
    public static int MostColonies(BattleData.ColoniesData c) => Math.Clamp(c.Most, 0, ColoniesHeld);
    public const int ColoniesHeld = 100;
    /// <summary>v0.1.2 (C0; B9 critic): the most ore fields a planet has. The map maker stops there, and every view that copies fields (OreYard, WarBar, WarLabels, WarMap, the smoke) is sized from it.</summary>
    public const int MostFields = 2048;

    private static Vector3[] Regions(ref Dice dice, float half, int n)
    {
        // Each kind once, the larger planets some many times (v0.1.2, maps W2: planet.json sizes.regions, Small's spacing on every size).
        n = Math.Max(1, n); var kinds = Enumerable.Range(0, PlanetLand.Looks.Length).ToArray(); for (var i = kinds.Length - 1; i > 0; i--) { var j = dice.Below(i + 1); (kinds[i], kinds[j]) = (kinds[j], kinds[i]); } var r = new Vector3[n]; for (var i = 0; i < n; i++) r[i] = new Vector3(dice.Range(-half, half), dice.Range(-half, half), kinds[i % kinds.Length]); return r;
    }

    private static void Ranges(PlanetLand land, ref Dice dice, BattleData.PlanetSize size, BattleData.LandData d)
    {
        var half = size.Across / 2; var s = size.Scale; var clear = MathF.Max(1500, 2300 * s); var length = d.RangeLength * MathF.Sqrt(s); var many = (int)MathF.Round((1 + 0.45f * land.Rugged) * d.Ranges * (size.Across / 32000) * (size.Across / 32000) / (s * MathF.Sqrt(s))); var axis = Vector2.Normalize(land.Hive - land.Ship); const float step = 100;
        // v0.1.2 (maps W2, B9 2): a longer way crosses as many ranges per km as Small's, and they lie as close to the line as on Small.
        var stretch = MathF.Max(1, size.Stretch); var between = (int)MathF.Round(d.Between * stretch);
        bool Free(Vector2 p) { if (MathF.Abs(p.X) > half + 400 || MathF.Abs(p.Y) > half + 400 || Vector2.Distance(p, land.Ship) < clear || Vector2.Distance(p, land.Hive) < clear) return false; foreach (var r in land.Ridges) for (var i = 0; i < r.Points.Length; i += 3) if (Vector2.DistanceSquared(r.Points[i], p) < 1300 * 1300) return false; return true; }
        for (int n = 0, t = 0; n < many && t < many * 8; t++)
        {
            // The first few lie across the way between the two sides, the rest anywhere.
            Vector2 p; float way; if (n < between) { p = Vector2.Lerp(land.Ship, land.Hive, (n + dice.Range(0.6f, 1.4f)) / (between + 1)) + new Vector2(-axis.Y, axis.X) * dice.Range(-0.22f, 0.22f) * size.Near / stretch; way = MathF.Atan2(axis.Y, axis.X) + MathF.PI / 2 + dice.Range(-0.5f, 0.5f); } else { p = new Vector2(dice.Range(-half, half), dice.Range(-half, half)); way = dice.Unit() * MathF.Tau; }
            if (!Free(p)) continue; var want = length * dice.Range(0.5f, 1.3f) / 2; var line = new List<Vector2> { p }; foreach (var sign in (ReadOnlySpan<int>)[1, -1])
            {
                var at = p; var dir = way; var bend = 0f; for (var l = 0f; l < want; l += step) { bend = bend * 0.93f + dice.Range(-0.03f, 0.03f); dir += bend; at += sign * step * new Vector2(MathF.Cos(dir), MathF.Sin(dir)); if (!Free(at)) break; if (sign > 0) line.Add(at); else line.Insert(0, at); }
            }
            var m = line.Count; if (m < 16) continue; var high = d.RangeHeight * dice.Range(0.75f, 1.25f); var h = new float[m]; var wave = dice.Range(0, 6.28f); for (var i = 0; i < m; i++) h[i] = high * Dirtside.Sim.Land.Smooth(0, 7, MathF.Min(i, m - 1 - i)) * (0.88f + 0.16f * MathF.Sin(i * 0.31f + wave) + 0.08f * MathF.Sin(i * 0.83f + wave));
            var gaps = new List<int>(); for (var at = d.PassEvery * dice.Range(0.45f, 0.9f); at < (m - 8) * step; at += d.PassEvery * dice.Range(0.7f, 1.35f)) { var c = (int)(at / step); if (c < 8) continue; gaps.Add(c); for (var i = Math.Max(0, c - 5); i <= Math.Min(m - 1, c + 5); i++) h[i] *= 0.06f + 0.94f * Dirtside.Sim.Land.Smooth(0.6f, 5, Math.Abs(i - c)); if (MathF.Abs(line[c].X) < half - 100 && MathF.Abs(line[c].Y) < half - 100) land.Passes.Add(line[c]); }
            var wide = d.RangeHalf * dice.Range(0.85f, 1.15f); land.Add(new Ridge(line.ToArray(), h, wide)); n++;
            // Spurs run down from it to both sides, never into a pass.
            for (var i = 5; i < m - 5; i += 3 + dice.Below(5))
            {
                var open = true; foreach (var g in gaps) open &= Math.Abs(g - i) > 6; if (!open) continue; var to = Vector2.Normalize(line[i + 1] - line[i - 1]); var dir = MathF.Atan2(to.Y, to.X) + (dice.Chance(0.5f) ? 1 : -1) * dice.Range(0.9f, 1.6f); var long1 = 6 + dice.Below(9); var points = new Vector2[long1]; var falls = new float[long1]; points[0] = line[i]; falls[0] = h[i] * 0.8f;
                for (var k = 1; k < long1; k++) { dir += dice.Range(-0.22f, 0.22f); points[k] = points[k - 1] + step * 1.1f * new Vector2(MathF.Cos(dir), MathF.Sin(dir)); falls[k] = h[i] * 0.8f * (1 - k / (long1 - 1f)) * dice.Range(0.85f, 1.1f); } if (Vector2.Distance(points[^1], land.Ship) > clear - 300 && Vector2.Distance(points[^1], land.Hive) > clear - 300) land.Add(new Ridge(points, falls, wide * 0.6f));
            }
        }
    }

    /// <summary>A gap that other hills have closed again is no pass.</summary>
    private static bool Through(PlanetLand land, Vector2 p) { var steep = 0; for (var k = 0; k < 5; k++) { var q = p + (k == 4 ? Vector2.Zero : 60 * new Vector2(MathF.Cos(k * 1.5708f), MathF.Sin(k * 1.5708f))); if (land.Lie(q.X, q.Y, out _) == GroundKind.Steep) steep += k == 4 ? 2 : 1; } return steep < 2; }

    private static void Lakes(PlanetLand land, ref Dice dice, BattleData.PlanetSize size, BattleData.LandData d, float watery)
    {
        var half = size.Across / 2; var many = (int)MathF.Round(watery * d.Lakes * (size.Across / 32000) * (size.Across / 32000) / size.Scale); for (int n = 0, t = 0; n < many && t < many * 12; t++)
        {
            var p = new Vector2(dice.Range(-half, half), dice.Range(-half, half)); var r = d.LakeHalf * dice.Range(0.5f, 1.5f); var own = 1600 * size.Scale + r; if (Vector2.Distance(p, land.Ship) < own + 300 || Vector2.Distance(p, land.Hive) < own + 300 || land.River(p.X, p.Y) < r * 1.6f + 560) continue; var free = true;
            foreach (var l in land.Lakes) free &= Vector2.Distance(p, new Vector2(l.X, l.Z)) > r + l.Radius + 1200; foreach (var g in land.Ridges) for (var i = 0; i < g.Points.Length; i += 2) free &= Vector2.Distance(p, g.Points[i]) > r * 1.5f + 750; if (!free) continue; land.Add(new Lake(p.X, p.Y, r, land.Level(p.X, p.Y) + 2)); n++;
        }
    }

    /// <summary>Along every river that crosses the planet, a shallow every few kilometres, exactly on its middle.</summary>
    private static void Fords(PlanetLand land, ref Dice dice, BattleData.LandData d)
    {
        var half = land.HalfSize; var (ux, uz, every, shift) = land.Rivers; var most = half * 1.4143; for (var k = (int)Math.Floor((shift - most - 2500) / every); k <= (int)Math.Ceiling((shift + most + 2500) / every); k++)
            for (var v = -most + d.FordEvery * dice.Unit(); v < most; v += d.FordEvery * dice.Range(0.6f, 1.4f))
            {
                double lo = k * every - shift - 2500, hi = lo + 5000; for (var i = 0; i < 26; i++) { var m = (lo + hi) / 2; if (land.Across(ux * m - uz * v, uz * m + ux * v, out _) < k * every) lo = m; else hi = m; } var p = new Vector2((float)(ux * lo - uz * v), (float)(uz * lo + ux * v)); if (MathF.Abs(p.X) > half - 120 || MathF.Abs(p.Y) > half - 120) continue;
                var alone = true; foreach (var f in land.Fords) alone &= Vector2.Distance(f, p) > 700; if (alone) land.AddFord(p);
            }
    }

    private static List<OreField>? Ores(PlanetLand land, ref Dice dice, BattleData.PlanetSize size, WarSetup war, BattleData.PlanetData d)
    {
        var half = size.Across / 2; var s = size.Scale; var fields = new List<OreField>(); var f = d.Fields; float Radius(float amount) => f.Radius + MathF.Sqrt(amount) / f.RadiusRoot;
        bool Free(Vector2 p, float r, float gap, float steep)
        {
            if (MathF.Abs(p.X) > half - 200 || MathF.Abs(p.Y) > half - 200 || land.River(p.X, p.Y) < r + 80) return false; foreach (var o in fields) if (Vector2.Distance(new(o.X, o.Z), p) < o.Radius + r + gap) return false; foreach (var l in land.Lakes) if (Vector2.Distance(new(l.X, l.Z), p) < l.Radius * 1.5f + r + 60) return false;
            foreach (var g in land.Ridges) for (var i = 0; i < g.Points.Length; i += 2) if (Vector2.DistanceSquared(g.Points[i], p) < 380 * 380) return false; // the passes stay open
            float lo = 1e9f, hi = -1e9f; for (var i = 0; i < 7; i++) { var a = i * 1.0472f; var q = i == 6 ? p : p + r * 0.8f * new Vector2(MathF.Cos(a), MathF.Sin(a)); var h = land.Height(q.X, q.Y); lo = MathF.Min(lo, h); hi = MathF.Max(hi, h); } return hi - lo < steep * 1.6f * r;
        }
        // v0.1.5: the starter kit's small fields beside our ship come last, so the most fields keep room for them. When the ore numbers filled the planet to the most, they never fitted,
        // every layout was thrown away, and the New War page spun for about half an hour. With room kept, a planet that is not full is laid out exactly as before.
        var kept = 0; foreach (var ore in d.Ores) if (ore.Used && ore.Near > 0) kept++;
        bool Put(int ore, Vector2 p, float amount, bool start, float gap, float steep) { if (fields.Count >= MostFields - (start ? 0 : kept)) return false; var r = Radius(amount); if (!Free(p, r, gap, steep)) return false; fields.Add(new OreField(ore, d.Ores[ore].Good, p.X, p.Y, r, (int)amount, start)); return true; }
        // Beside each headquarters the same, so that the first mines and works stand as the rules expect: ore to both sides, what isn't needed at once further off.
        foreach (var (home, way) in (ReadOnlySpan<(Vector2, int)>)[(land.Ship, -1), (land.Hive, 1)])
        {
            var side = dice.Chance(0.5f) ? 1 : -1; var n = 0; for (var o = 0; o < d.Ores.Length; o++)
            {
                var ore = d.Ores[o]; if (!ore.Used || ore.Pool <= 0) continue; var much = ore.Pool * war.Pool * dice.Range(1 - f.PoolLuck, 1 + f.PoolLuck); var put = false;
                for (var t = 0; t < 60 && !put; t++) { var r = dice.Range(ore.PoolFrom, ore.PoolTo); var a = n < 2 ? (n == 0 ? side : -side) * dice.Range(1.15f, 1.45f) : dice.Unit() * MathF.Tau; put = Put(o, home + r * new Vector2(way * MathF.Cos(a), MathF.Sin(a)), much, true, 40, 0.5f); } if (!put) return null; n++;
            }
            // The first reason to go further.
            for (var o = 0; o < d.Ores.Length; o++) { var ore = d.Ores[o]; if (!ore.Used || ore.First <= 0) continue; var put = false; for (var t = 0; t < 80 && !put; t++) { var a = dice.Unit() * MathF.Tau; var r = dice.Range(f.FirstFrom, f.FirstTo) * s; put = Put(o, home + r * new Vector2(MathF.Cos(a), MathF.Sin(a)), ore.First * war.Rich * dice.Range(0.9f, 1.1f), false, 60, 0.3f); } if (!put) return null; }
        }
        // The rest by chance, district by district, richer with the distance from both. v0.1.2 (maps W2, B9 2 with its critic): the home ground is as on Small; beyond it the land is
        // stretched, so a field gets richer more slowly on the bigger planets and the middle of a long way is rich, not absurdly so.
        var ring = d.Fair.Reach * s; var stretch = MathF.Max(1, size.Stretch); float Far(float near) => near <= ring ? near : ring + (near - ring) / stretch;
        var many = (int)MathF.Round(size.Across / size.District); for (var j = 0; j < many; j++) for (var i = 0; i < many; i++) for (var o = 0; o < d.Ores.Length; o++)
        {
            var ore = d.Ores[o]; if (!ore.Used) continue; var chance = ore.Chance * war.Common; for (; chance > 0; chance -= 1)
            {
                if (!dice.Chance(chance)) continue; var luck = dice.Range(f.Least, f.Most); for (var t = 0; t < 10; t++)
                {
                    var p = new Vector2((i + dice.Range(0.05f, 0.95f)) * size.District - half, (j + dice.Range(0.05f, 0.95f)) * size.District - half); float us = Vector2.Distance(p, land.Ship), them = Vector2.Distance(p, land.Hive), near = MathF.Min(us, them); if ((ore.FromUs ? us : near) < ore.Clear * s || near < 2500 * s) break;
                    if (Put(o, p, ore.Amount * war.Rich * luck * MathF.Pow(1 + Far(near) / (f.Richer * s), f.Power), false, 60, 0.3f)) break;
                }
            }
        }
        // v0.1.4 (note 5, the owner: "a copper mine on a copper field placed near the ship"): a small field beside our ship only, for the starter kit's mine. Its own dice (from where the ship
        // stands), so the rest of the map is as it was; near enough that a mine on its side nearest the ship stands whole inside the ship's influence (BattleSim.KitOne). No room for it: this layout is thrown away.
        var nd = new Dice(Dice.Mix((ulong)(uint)BitConverter.SingleToInt32Bits(land.Ship.X) << 32 ^ (uint)BitConverter.SingleToInt32Bits(land.Ship.Y) ^ 0x4EA2C0FFEEUL)); for (var o = 0; o < d.Ores.Length; o++)
        {
            var ore = d.Ores[o]; if (!ore.Used || ore.Near <= 0) continue; var put = false;
            // East of the ship (away from the Hive, which lies westwards, and clear of the landing, which stands west of it: SettleWar), on flat ground: the flattest first, a little steeper after.
            for (var t = 0; t < 120 && !put; t++) { var r = nd.Range(ore.NearFrom, MathF.Max(ore.NearFrom, ore.NearTo)); var a = nd.Range(-1.1f, 1.1f); put = Put(o, land.Ship + r * new Vector2(MathF.Cos(a), MathF.Sin(a)), ore.Near * war.Pool, true, 40, 0.06f + 0.004f * t); } if (!put) return null;
        }
        return fields;
    }

    // ---- Is it fair?

    /// <summary>Metres from a place to the nearest wild field of an ore.</summary>
    public float Nearest(Vector2 from, int ore) { var best = 1e9f; foreach (var f in Fields) if (f.Ore == ore && !f.Start && !IsFirst(f)) best = MathF.Min(best, Vector2.Distance(new(f.X, f.Z), from)); return best; }
    /// <summary>All the wild ore that a side can grow into first.</summary>
    public double Within(Vector2 from, float reach) { var sum = 0.0; foreach (var f in Fields) if (!f.Start && !_d.Ores[f.Ore].FromUs && f.Good != Good.Stone /* v0.3.4 (v034-stores, B11): stone is no ore to grow into (the bugs never take it) */ && Vector2.Distance(new(f.X, f.Z), from) <= reach) sum += f.Amount; return sum; }
    /// <summary>The field in the first hills isn't the "second" one that fairness asks for.</summary>
    private bool IsFirst(OreField f) => MathF.Min(Vector2.Distance(new(f.X, f.Z), Ship), Vector2.Distance(new(f.X, f.Z), Hive)) < 2400 * _z.Scale;

    private string? Judge(float give)
    {
        // With fewer fields on the planet the next one may be further, with poorer ones each side may have less.
        var fair = _d.Fair; var s = _z.Scale; var us = Within(Ship, fair.Reach * s); var them = Within(Hive, fair.Reach * s); var rare = MathF.Sqrt(MathF.Max(1, 1 / MathF.Max(0.05f, _w.Common))); if (Math.Min(us, them) < fair.Least * _w.Rich * _w.Common / give) return "too little to grow into"; if (Math.Max(us, them) > Math.Min(us, them) * fair.Even * give) return "one side could grow far more easily";
        for (var o = 0; o < _d.Ores.Length; o++) { var ore = _d.Ores[o]; if (!ore.Used) continue; var most = ore.Within * s * rare * give; if (Nearest(Ship, o) > most) return $"more {ore.Shown.ToLowerInvariant()} is too far from us"; if (!ore.FromUs && ore.Good != Good.Stone /* v0.3.4 (v034-stores): the Hive never takes stone */ && Nearest(Hive, o) > most) return $"more {ore.Shown.ToLowerInvariant()} is too far from the Hive"; } return null;
    }

    private string? Reach(float give)
    {
        var ways = Overview.Ways(Ship.X, Ship.Y); Walk = ways[Overview.At(Hive.X, Hive.Y)]; if (float.IsInfinity(Walk)) return "no way between the two sides"; if (Walk > Apart * _d.Fair.Walk * give) return "too long a way round"; foreach (var f in Fields) if (float.IsInfinity(ways[Overview.At(f.X, f.Z)])) return "ore that nobody can reach"; return null;
    }
}
