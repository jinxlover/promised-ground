using System.Numerics;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

/// <summary>
/// For trying the picture only (--far in the scripts): the real small war, and round it a whole planet of things that are drawn and never happen: some three hundred buildings in every state, trucks on the road,
/// squads, households near and far, ore, lines of supply, alarms. So that far places can be looked at before the rules fill them. The real war goes on as ever; orders to what isn't there are dropped.
/// </summary>
public sealed class FarWar : IWar, IEarthed
{
    private const int FirstGroup = 300, FirstBody = 1 << 29, FirstBuilding = 100000; private readonly BattleSim _s; private readonly IWar _w; private readonly List<BuildingNow> _buildings = []; private readonly List<PlaceView> _placesFar = []; private readonly List<BodyView> _bodiesFar = []; private readonly List<GroupInfo> _groups = []; private readonly List<PatchNow> _patches = []; private readonly List<(LineNow Line, Vector2[] Way)> _lines = []; private readonly List<News> _news = [];
    private readonly List<(int Body, Vector2 A, Vector2 B, float Pace, float At)> _rides = []; private PlaceView[] _places = []; private BodyView[] _bodies = []; private int _placesN, _bodiesN;

    public FarWar(BattleSim sim)
    {
        _s = sim; _w = sim; var d = new Dice(sim.Seed + 4242); var kinds = _w.BuildingKinds; var land = sim.Earth.Land; var half = (float)land.HalfSize - 600; int Kind(string n) { for (var i = 0; i < sim.Kinds.Count; i++) if (sim.Kinds[i].Name == n) return i; return 0; } int Build(string n) { for (var i = 0; i < kinds.Count; i++) if (kinds[i].Name == n) return i; return 0; }
        string[] ours = ["mine", "mine", "depot", "ammo_works", "farm", "gun_works", "howitzer_pit", "mortar_pit", "depot", "mine", "farm"], theirs = ["hive_pit", "hive_garden", "bug_burrow", "bug_burrow", "psy_tower"]; string[] why = ["", "", "", "No workers", "No iron comes", "Its store is full", "Nobody guards the road"]; var camps = new List<(Vector2 At, bool Ours, int First)>();
        void Put(string name, Vector2 at, float yaw, Side side, float built, float health, float busy)
        {
            var k = Build(name); var number = FirstBuilding + _buildings.Count; var i = kinds[k]; var because = side == Side.Humans && built >= 1 && health > 0 ? why[d.Below(why.Length)] : ""; _buildings.Add(new BuildingNow(number, k, side, at.X, at.Y, yaw, built, health * 1000, 1000, busy, d.Below(i.Crew + 1), i.Crew, i.Does == Purpose.Works ? 0 : -1, false, health <= 0, at.X, at.Y, because));
            _placesFar.Add(new PlaceView { Id = number, Kind = (ushort)Kind(name), Side = side, X = at.X, Z = at.Y, Yaw = yaw, Built = built, Health = health, Busy = because == "" ? busy : 0, Full = d.Unit(), Holds = new Cargo((ushort)(1 + d.Below(6)), 20), Version = 1 });
        }
        void Body(string kind, Vector2 at, float yaw, Side side, Act act, int load = 0) => _bodiesFar.Add(new BodyView { Id = FirstBody + _bodiesFar.Count, Kind = (ushort)Kind(kind), Side = side, Act = act, X = at.X, Z = at.Y, Yaw = yaw, AimYaw = yaw, Health = 1, Carrier = -1, Load = new Cargo((ushort)load, (ushort)(load > 0 ? 12 : 0)) });
        void Group(GroupKind kind, Side side, Vector2 at, int many, string doing) => _groups.Add(new GroupInfo(FirstGroup + _groups.Count, side, kind, at.X, at.Y, at.X, at.Y, many, kind == GroupKind.Household ? 125 : 11, d.Unit(), 0.4f + 0.6f * d.Unit(), true, doing));
        for (var n = 0; n < 34; n++)
        {
            Vector2 at; var tries = 0; do at = new Vector2(d.Range(-half, half), d.Range(-half, half)); while (tries++ < 200 && (MathF.Abs(at.X) < 3500 && MathF.Abs(at.Y) < 3000 || camps.Any(c => Vector2.Distance(c.At, at) < 2300))); if (n == 0) at = new Vector2(half - 300, -half + 400); var mine = n % 3 != 2; camps.Add((at, mine, _buildings.Count)); var many = mine ? 8 + d.Below(6) : 5 + d.Below(4);
            for (var i = 0; i < many; i++) { var a = i * 2.4f; var r = 16 + 15 * MathF.Sqrt(i) * 1.9f; var p = at + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r; var state = d.Below(9); Put(mine ? ours[i % ours.Length] : theirs[i % theirs.Length], p, d.Range(0, 6.28f), mine ? Side.Humans : Side.Bugs, state == 0 ? d.Unit() : 1, state == 1 ? 0 : state == 2 ? d.Range(0.15f, 0.8f) : 1, d.Chance(0.6f) ? 1 : 0); }
            var good = (Good)(3 + d.Below(3)); _patches.Add(new PatchNow(1000 + n, good, at.X + 60, at.Y, 22, d.Below(90000) + 20000, 120000, true));
            if (mine) for (var q = 0; q < 2; q++) { var p = at + new Vector2(d.Range(-140, 140), 90 + q * 30); Group(q == 1 && n % 4 == 0 ? GroupKind.Engineers : GroupKind.Squad, Side.Humans, p, 11, q == 0 ? "On watch" : "Holding"); for (var m = 0; m < 11; m++) Body("soldier_rifle", p + new Vector2((m - 5) * 2.4f, (m & 1) * 1.6f), 0, Side.Humans, Act.Aim); if (d.Chance(0.5f)) { var b = p + new Vector2(d.Range(-100, 100), 230); Group(GroupKind.Household, Side.Bugs, b, 40, "Waiting"); for (var m = 0; m < 40; m++) Body(m % 8 == 0 ? "bug_shoveller" : "bug_hurrier", b + new Vector2(m % 8 * 2.6f, m / 8 * 2.6f), MathF.PI, Side.Bugs, Act.Idle); } }
        }
        // Our camps are joined by roads the trucks drive, bent as the ground bends them.
        var own = camps.Where(c => c.Ours).ToArray(); for (var i = 1; i < own.Length; i++)
        {
            var near = own.Take(i).MinBy(c => Vector2.Distance(c.At, own[i].At)); var way = new Vector2[24]; var across = Vector2.Normalize(new Vector2(-(own[i].At - near.At).Y, (own[i].At - near.At).X)); var bend = d.Range(-600, 600); for (var k = 0; k < way.Length; k++) { var t = k / (way.Length - 1f); way[k] = Vector2.Lerp(near.At, own[i].At, t) + across * (bend * MathF.Sin(t * MathF.PI) + 90 * MathF.Sin(t * 17 + i)); } way[0] = near.At; way[^1] = own[i].At;
            var state = (LineState)d.Below(4); _lines.Add((new LineNow(FirstBuilding + near.First, FirstBuilding + own[i].First, state, 2, way[12].X, way[12].Y, state switch { LineState.Cut => "A truck was lost here two minutes ago", LineState.Waiting => "No iron to bring", _ => "" }), way)); if (state == LineState.Cut) _news.Add(new News(1 << 20, NewsKind.Alarm, "A truck has been lost", way[12].X, way[12].Y));
            for (var t = 0; t < 2; t++) { _rides.Add((_bodiesFar.Count, way[11], way[12], 8, d.Unit() * 200)); Body("truck", way[11], 0, Side.Humans, Act.Run, t == 0 ? 3 + d.Below(3) : 0); }
        }
        Camps = camps.Select(c => (c.At, c.Ours)).ToArray(); Fill();
    }
    public (Vector2 At, bool Ours)[] Camps { get; }

    private void Fill()
    {
        foreach (var (body, a, b, pace, start) in _rides) { var l = Vector2.Distance(a, b); var gone = (start + _s.Tick * pace / ISimView.TicksPerSecond) % (2 * l); var back = gone > l; var t = back ? 2 - gone / l : gone / l; var p = Vector2.Lerp(a, b, t); var way = Vector2.Normalize(b - a) * (back ? -1 : 1); ref var v = ref System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_bodiesFar)[body]; v.X = p.X; v.Z = p.Y; v.Velocity = way * pace; v.Yaw = v.AimYaw = MathF.Atan2(way.X, way.Y); }
        Join(_s.Places, _placesFar, ref _places, out _placesN); Join(_s.Bodies, _bodiesFar, ref _bodies, out _bodiesN);
        static void Join<T>(ReadOnlySpan<T> a, List<T> b, ref T[] into, out int n) { n = a.Length + b.Count; if (into.Length < n) into = new T[n + 64]; a.CopyTo(into); b.CopyTo(into, a.Length); }
    }
    /// <summary>The real war has been stepped (by whoever steps it): what is shown follows.</summary>
    public void Follow() => Fill();

    public void Step() { _s.Step(); Fill(); }
    public long Tick => _s.Tick; public IReadOnlyList<KindInfo> Kinds => _s.Kinds; public IReadOnlyList<string> Items => _s.Items; public ReadOnlySpan<BodyView> Bodies => _bodies.AsSpan(0, _bodiesN); public ReadOnlySpan<PlaceView> Places => _places.AsSpan(0, _placesN); public ReadOnlySpan<Happening> Happenings => _s.Happenings; public float Ground(double x, double z) => _s.Ground(x, z); public double HalfSize => _s.Earth.Land.HalfSize; public ulong Seed => _s.Seed; public Earth Earth => _s.Earth;
    public void Give(in Order order) { if (order.Group < FirstGroup) _w.Give(order); }
    public int CopyGroups(Span<GroupInfo> into) { var n = _w.CopyGroups(into); foreach (var g in _groups) if (n < into.Length) into[n++] = g; return n; }
    public int GroupOf(int body) => body >= FirstBody ? -1 : _w.GroupOf(body); public FireGuess Guess(in Order fire) => _w.Guess(fire); public int CopyStakes(in Order fire, Span<Vector2> into, out FireNow block) => _w.CopyStakes(fire, into, out block); public FireNow Firing(int group) => group < FirstGroup ? _w.Firing(group) : default; public int CopyPosts(in Order go, Span<PostGuess> into) => _w.CopyPosts(go, into); public int CopyQueue(int group, Span<Order> into) => _w.CopyQueue(group, into);
    public bool AtWar => true; public WarNow War => _w.War; public IReadOnlyList<BuildingInfo> BuildingKinds => _w.BuildingKinds; public IReadOnlyList<RecipeInfo> Recipes => _w.Recipes; public IReadOnlyList<MakeInfo> Makes => _w.Makes; public string NameOf(Good good) => _w.NameOf(good);
    public int CopyBuildings(Span<BuildingNow> into) { var n = _w.CopyBuildings(into); foreach (var b in _buildings) if (n < into.Length) into[n++] = b; return n; }
    public bool Building(int number, out BuildingNow now) { if (number < FirstBuilding) return _w.Building(number, out now); now = number - FirstBuilding < _buildings.Count ? _buildings[number - FirstBuilding] : default; return number - FirstBuilding < _buildings.Count; }
    public int CopyStore(int building, Span<StoreNow> into) { if (building < FirstBuilding) return _w.CopyStore(building, into); into[0] = new StoreNow(Good.Rounds, building % 40, 5, 30, 80); into[1] = new StoreNow(Good.Iron, building % 23, 0, 30, 80); return 2; }
    public int CopyQueue(int building, Span<QueueNow> into) => _w.CopyQueue(building, into); public int CopyStocks(Side side, Span<StockNow> into) => _w.CopyStocks(side, into); public BuildGuess CanBuild(in Order build) => _w.CanBuild(build); public string WhyShort(int group, out bool cut) { cut = false; return group < FirstGroup ? _w.WhyShort(group, out cut) : ""; } public int DepotFor(float x, float z) => _w.DepotFor(x, z);
    public int CopyLines(Span<LineNow> into) { var n = _w.CopyLines(into); foreach (var l in _lines) if (n < into.Length) into[n++] = l.Line; return n; }
    public int CopyLineWay(in LineNow line, Span<Vector2> into) { foreach (var l in _lines) if (l.Line.From == line.From && l.Line.To == line.To) { l.Way.CopyTo(into); return l.Way.Length; } return _w.CopyLineWay(line, into); }
    public int CopyPatches(Span<PatchNow> into) { var n = _w.CopyPatches(into); foreach (var p in _patches) if (n < into.Length) into[n++] = p; return n; }
    public int CopyNews(Span<News> into) { var n = 0; foreach (var a in _news) if (n < into.Length) into[n++] = a with { Tick = (int)(_s.Tick - _s.Tick % 300) }; return n + _w.CopyNews(into[n..]); }
}
