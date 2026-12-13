using System.Numerics;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Net;

// v0.3 (mp-netwar): what the guest's window asks of its war, answered from the host's panel lists (Panel, docs/ONLINE.md 7.1), from the questions it sends (AskCache, 7.2),
// or here from what it holds (fog, circles, the time of day). Every member is the window thread's, between steps, as a BattleSim's.
public sealed partial class RemoteWar : ICommanded, IWar, IBugWar, IChanging
{
    private sealed record GroupMore(FireNow Fire, Order[] Queue, PostGuess[] Going, int[] Band);

    private bool _hasHead; private HeadNow _head;
    private KindInfo[] _kinds = []; private string[] _items = []; private string[] _goods = [];
    private BuildingInfo[] _buildingKinds = []; private RecipeInfo[] _recipes = []; private MakeInfo[] _makes = [];
    private BuildingNow[] _buildings = []; private readonly Dictionary<int, int> _buildingAt = []; private readonly Dictionary<int, (StoreNow[] Stores, QueueNow[] Queue)> _stores = [];
    private StockNow[] _stocks = []; private LineNow[] _lines = []; private Vector2[] _roads = []; private LinkNow[] _links = []; private PatchNow[] _patches = []; private KnownBugs[] _knownBugs = [];
    private AideLineNow[] _aide = []; private KitInfo[] _kitKinds = []; private TremorView[] _tremors = []; private int[] _research = []; private HeaveView[] _heaves = []; private WreckView[] _wrecks = [];
    private (float X, float Z, float R)[] _influence = []; private Vector3[] _doomed = []; private LiftNow[] _lifts = []; private LightView[] _lights = []; private PieceView[] _pieces = [];
    private GroundView[] _groundItems = []; private VehicleNow[] _vehicles = []; private HeardDot[] _heard = []; private GroupInfo[] _groups = []; private readonly Dictionary<int, GroupMore> _more = [];
    private NestNow[] _nests = []; private PlaceNow[] _bugPlaces = []; private LessonNow[] _lessons = []; private ShellPick[] _shells = [];
    private CallNow[] _calls = []; private CallInfo[] _callInfos = []; private readonly Dictionary<int, KitLeftNow[]> _crateKits = []; private FlareView[] _flares = []; // v0.3.2 (protocol 3; contract)
    private TremorView[] _cracks = []; // v0.3.3 (protocol 4; contract)
    private MountView[] _mounts = []; private SkyRingNow[] _skyRings = []; // v0.3.4 (protocol 5; contract)
    private StretcherView[] _stretchers = []; // v0.3.9 (protocol 8; contract two)
    private StripNow[] _strips = []; private HangarNow[] _hangars = []; private AskNow[] _asks = []; private BurntWood[] _burntWoods = []; private RocketMarkNow[] _rocketMarks = []; // v0.3.10 (protocol 9; contract)
    private string _bugWhy = "", _fetchWhy = "", _detachWhy = ""; private int[] _made = [], _joined = []; private int _answerVersion;
    private readonly Queue<Order> _outOrders = new(); private Steer? _steerWant; private uint _orderSeq, _steerSeq; private double _outTokens, _outAt, _lastSteer;

    // ---- Panels (window thread, under Gate)

    private void ReadPanels(PackR r)
    {
        while (r.More) { var id = (Panel)r.U8(); var len = (int)Math.Min(r.U32(), int.MaxValue); r.Section(_s2, len); ReadPanel(id, _s2); }
    }

    private static T[] Arr<T>(PackR r) { var n = r.Count(Wire.MostListItems); if (n == 0) return []; var a = new T[n]; for (var i = 0; i < n; i++) a[i] = Packer<T>.Read(r); return a; }

    private void ReadPanel(Panel id, PackR r)
    {
        switch (id)
        {
            case Panel.Head: _head = Packer<HeadNow>.Read(r); _hasHead = true; break;
            case Panel.Names: _kinds = Arr<KindInfo>(r); _items = r.Strs() ?? []; { var n = r.Count(256); var g = new string[n]; for (var i = 0; i < n; i++) g[i] = r.Text(); _goods = g; } break;
            case Panel.BuildingKinds: _buildingKinds = Arr<BuildingInfo>(r); break;
            case Panel.Recipes: _recipes = Arr<RecipeInfo>(r); break;
            case Panel.Makes: _makes = Arr<MakeInfo>(r); break;
            case Panel.Buildings:
                {
                    var n = r.Count(IWar.MostBuildings + 64); var a = new BuildingNow[n]; for (var i = 0; i < n; i++) a[i] = Packer<BuildingNow>.Read(r);
                    _buildings = a; _buildingAt.Clear(); for (var i = 0; i < a.Length; i++) _buildingAt[a[i].Number] = i; break;
                }
            case Panel.Stores:
                {
                    int n = r.U16(); if (n > Wire.MostListItems) throw new BrokenFrame("stores"); _stores.Clear();
                    for (var i = 0; i < n; i++) { var num = r.VarI32(); var s = Arr<StoreNow>(r); var q = Arr<QueueNow>(r); _stores[num] = (s, q); }
                    break;
                }
            case Panel.Stocks: _stocks = Arr<StockNow>(r); break;
            case Panel.Lines: _lines = Arr<LineNow>(r); break;
            case Panel.Roads: _roads = Arr<Vector2>(r); break;
            case Panel.Links: _links = Arr<LinkNow>(r); break;
            case Panel.Patches: _patches = Arr<PatchNow>(r); break;
            case Panel.KnownBugs: _knownBugs = Arr<KnownBugs>(r); break;
            case Panel.AideLines: _aide = Arr<AideLineNow>(r); break;
            case Panel.Kits: _kitKinds = Arr<KitInfo>(r); break;
            case Panel.Tremors: _tremors = Arr<TremorView>(r); break;
            case Panel.Research: _research = r.IntList(); break;
            case Panel.Heaves: _heaves = Arr<HeaveView>(r); break;
            case Panel.Wrecks: _wrecks = Arr<WreckView>(r); break;
            case Panel.Influence: { var n = r.Count(Wire.MostListItems); var a = new (float, float, float)[n]; for (var i = 0; i < n; i++) a[i] = (r.Finite(), r.Finite(), r.Finite()); _influence = a; break; }
            case Panel.Doomed: _doomed = Arr<Vector3>(r); break;
            case Panel.Lifts: _lifts = Arr<LiftNow>(r); break;
            case Panel.Lights: _lights = Arr<LightView>(r); break;
            case Panel.Pieces: _pieces = Arr<PieceView>(r); break;
            case Panel.GroundItems: _groundItems = Arr<GroundView>(r); break;
            case Panel.Vehicles: _vehicles = Arr<VehicleNow>(r); break;
            case Panel.Heard: _heard = Arr<HeardDot>(r); break;
            case Panel.Groups: _groups = Arr<GroupInfo>(r); break;
            case Panel.GroupMore:
                {
                    int n = r.U16(); if (n > Wire.MostListItems) throw new BrokenFrame("groups"); _more.Clear();
                    for (var i = 0; i < n; i++)
                    {
                        var g = r.VarI32(); var fire = Packer<FireNow>.Read(r); var nq = r.Count(Wire.MostListItems); var q = new Order[nq]; for (var k = 0; k < nq; k++) q[k] = FrameReader.OrderBody(r);
                        var going = Arr<PostGuess>(r); var band = r.IntList(); _more[g] = new GroupMore(fire, q, going, band);
                    }
                    break;
                }
            case Panel.Nests: _nests = Arr<NestNow>(r); break;
            case Panel.BugPlaces: _bugPlaces = Arr<PlaceNow>(r); break;
            case Panel.Lessons: _lessons = Arr<LessonNow>(r); break;
            case Panel.NestShells: _shells = Arr<ShellPick>(r); break;
            case Panel.Calls: _calls = Arr<CallNow>(r); break; // v0.3.2 (protocol 3; contract)
            case Panel.CallInfos: _callInfos = Arr<CallInfo>(r); break;
            case Panel.CrateKits:
                {
                    int n = r.U16(); if (n > Wire.MostListItems) throw new BrokenFrame("crate kits"); _crateKits.Clear();
                    for (var i = 0; i < n; i++) { var num = r.VarI32(); _crateKits[num] = Arr<KitLeftNow>(r); }
                    break;
                }
            case Panel.Flares: _flares = Arr<FlareView>(r); break;
            case Panel.Cracks: _cracks = Arr<TremorView>(r); break; // v0.3.3 (protocol 4; contract; v033-pit)
            case Panel.Mounts: _mounts = Arr<MountView>(r); break; // v0.3.4 (protocol 5; contract)
            case Panel.SkyRings: _skyRings = Arr<SkyRingNow>(r); break;
            case Panel.Stretchers: _stretchers = Arr<StretcherView>(r); break; // v0.3.9 (protocol 8; contract two)
            case Panel.Strips: _strips = Arr<StripNow>(r); break; // v0.3.10 (protocol 9; contract)
            case Panel.Hangars: _hangars = Arr<HangarNow>(r); break;
            case Panel.Asks: _asks = Arr<AskNow>(r); break;
            case Panel.BurntWoods: _burntWoods = Arr<BurntWood>(r); break;
            case Panel.RocketMarks: _rocketMarks = Arr<RocketMarkNow>(r); break;
            default: break; // a panel this build doesn't know
        }
    }

    private static int Copy<T>(T[] from, Span<T> into) { var n = Math.Min(from.Length, into.Length); from.AsSpan(0, n).CopyTo(into); return n; }

    // ---- Questions (AskCache): the last answer, or the stand-in while the first is on its way

    private static T Read<T>(PackR? r, Func<PackR, T> read, T none)
    {
        if (r is null) return none; try { return read(r); } catch (BrokenFrame) { return none; }
    }

    private int ReadInto<T>(PackR? r, Span<T> into)
    {
        if (r is null) return 0; try { var n = r.Count(Wire.MostListItems); var k = 0; for (var i = 0; i < n; i++) { var v = Packer<T>.Read(r); if (k < into.Length) into[k++] = v; } return k; } catch (BrokenFrame) { return 0; }
    }

    // ---- ISimView

    public int CopyHeard(Span<HeardDot> into) => Copy(_heard, into);
    public int CopyRounds(Span<RoundView> into) { var n = Math.Min(_vrn, into.Length); _vr.AsSpan(0, n).CopyTo(into); return n; }
    /// <summary>v0.3.1 (protocol 2): the host's moves (Sec.Moved) of the frame shown on this step.</summary>
    public int CopyMoved(Span<Moved> into) { var n = Math.Min(_vmn, into.Length); _vm.AsSpan(0, n).CopyTo(into); return n; }

    // ---- IChanging: an online war goes by the game's own numbers only.

    public BattleData Data => _data;
    /// <summary>Changing numbers is not done in an online war (both PCs go by the game's own numbers): nothing happens.</summary>
    public void Change(BattleData to) { }

    // ---- ICommanded

    public void Give(in Order order)
    {
        lock (Gate)
        {
            if (IsOver || _outOrders.Count >= LinkLimits.OrdersQueued) return; _outOrders.Enqueue(order); _bugWhy = _fetchWhy = _detachWhy = ""; _made = _joined = []; SendOut();
        }
    }

    /// <summary>Orders first, then the driven body's hands (at most match.steerPerSecond, the keys held between them kept), together at most match.ordersPerSecond on
    /// average (a bucket holding a quarter second's worth). An order leaves the queue only once it was handed to the link (review 11); the host takes them in turn.</summary>
    private void SendOut()
    {
        var now = Clock; var rate = Math.Max(1, M.OrdersPerSecond); _outTokens = Math.Min(Math.Max(1, rate / 4.0), _outTokens + Math.Max(0, now - _outAt) * rate); _outAt = now;
        while (_outOrders.Count > 0 && _outTokens >= 1 && Pipe.State == PipeState.Open)
        {
            FrameWriter.Order(Small, new OrderFrame(_orderSeq + 1, _outOrders.Peek())); if (!SendSmall(Small)) break; _orderSeq++; _outOrders.Dequeue(); _outTokens--;
        }
        if (_steerWant is { } s && _outTokens >= 1 && now - _lastSteer >= 1.0 / Math.Clamp(M.SteerPerSecond, 1, 60) && Pipe.State == PipeState.Open)
        {
            FrameWriter.Steer(Small, new SteerFrame(++_steerSeq, s)); if (SendSmall(Small)) { _steerWant = null; _lastSteer = now; _outTokens--; }
        }
    }

    public int CopyGroups(Span<GroupInfo> into) => Copy(_groups, into);
    public int GroupOf(int body) { var i = BodyAt(body); return i < 0 ? -1 : _vg[i]; }
    private int BodyAt(int id) { int lo = 0, hi = _vn - 1; while (lo <= hi) { var mid = (lo + hi) >> 1; var x = _vb[mid].Id; if (x == id) return mid; if (x < id) lo = mid + 1; else hi = mid - 1; } return -1; }

    public FireGuess Guess(in Order fire) { var w = _ask.Begin(AskKind.Guess); FrameWriter.OrderBody(w, fire); return Read(_ask.Answer(Clock), static r => r.One<FireGuess>(), FireNotAnswered); }
    /// <summary>v0.3.2 (v032-orbit review): no answer yet: can't, with no words (never null words: the aim writes Why).</summary>
    private static readonly FireGuess FireNotAnswered = new(false, "", 0, 0, 0, 0, 0, 0, false, 0, 0);
    public int CopyStakes(in Order fire, Span<Vector2> into, out FireNow block)
    {
        var w = _ask.Begin(AskKind.Stakes); FrameWriter.OrderBody(w, fire); var r = _ask.Answer(Clock); block = default; if (r is null) return 0;
        try { var n = ReadInto(r, into); block = r.One<FireNow>(); return n; } catch (BrokenFrame) { return 0; }
    }
    public FireNow Firing(int group) => _more.TryGetValue(group, out var m) ? m.Fire : default;
    public int CopyPosts(in Order go, Span<PostGuess> into) => CopyPosts(new ReadOnlySpan<Order>(in go), into);
    public int CopyPosts(ReadOnlySpan<Order> go, Span<PostGuess> into)
    {
        var w = _ask.Begin(AskKind.Posts); var n = Math.Min(go.Length, Wire.MostListItems); w.VarU((ulong)n); for (var i = 0; i < n; i++) FrameWriter.OrderBody(w, go[i]); return ReadInto(_ask.Answer(Clock), into);
    }
    public int CopyQueue(int group, Span<Order> into) => _more.TryGetValue(group, out var m) ? Copy(m.Queue, into) : 0;
    public int CopyGoing(int group, Span<PostGuess> into) => _more.TryGetValue(group, out var m) ? Copy(m.Going, into) : 0;
    public EnterGuess CanEnter(int group, float x, float z)
    {
        if (CraftAt(x, z) is not (not 0 and var craft)) return EnterAsked(group, x, z, out var door) ? door : NoDoor;
        // v0.3.10: medics sent aboard an aircraft that flies. Its place is another one at each look, and a question about another place is another question: its answer would never be read. So one place is asked
        // about until its answer is here, then the next; meanwhile the last answer for this team and this aircraft stands. The order itself goes out with the aircraft's place at the click.
        var now = Clock; if (_aboardOf != (group, craft) || now - _aboardUsed > AboardWait) { _aboardOf = (group, craft); _aboardLast = NoDoor; (_aboardX, _aboardZ, _aboardSince) = (x, z, now); } _aboardUsed = now;
        if (EnterAsked(group, _aboardX, _aboardZ, out var said)) { _aboardLast = said; if (_aboardX != x || _aboardZ != z) { (_aboardX, _aboardZ, _aboardSince) = (x, z, now); EnterAsked(group, x, z, out _); } } // the next question goes out at once
        else if (now - _aboardSince > AboardWait) (_aboardX, _aboardZ, _aboardSince) = (x, z, now); // the host gave no answer to that one
        return _aboardLast;
    }
    private (int Group, int Craft) _aboardOf; private EnterGuess _aboardLast; private float _aboardX, _aboardZ; private double _aboardSince, _aboardUsed; private const double AboardWait = 1; // s
    private static readonly EnterGuess NoDoor = new(false, 0, "");
    private bool EnterAsked(int group, float x, float z, out EnterGuess said)
    {
        var w = _ask.Begin(AskKind.CanEnter); w.I32(group); w.F32(x); w.F32(z); var r = _ask.Answer(Clock); said = NoDoor; if (r is null) return false; try { said = r.One<EnterGuess>(); return true; } catch (BrokenFrame) { return false; }
    }
    /// <summary>The aircraft shown at exactly this place (the window asks with its ToX, ToZ): its Number, 0 none.</summary>
    private int CraftAt(float x, float z) { for (var i = 0; i < _vcn; i++) if (_vc[i].ToX == x && _vc[i].ToZ == z) return _vc[i].Number; return 0; }
    public int CopyBand(int group, Span<int> into) => _more.TryGetValue(group, out var m) ? Copy(m.Band, into) : 0;
    public int LineUp(ReadOnlySpan<int> groups, in Order click, Span<Order> into)
    {
        var w = _ask.Begin(AskKind.LineUp); var n = Math.Min(groups.Length, Wire.MostListItems); w.VarU((ulong)n); for (var i = 0; i < n; i++) w.I32(groups[i]); FrameWriter.OrderBody(w, click);
        var r = _ask.Answer(Clock);
        if (r is null) { var k = 0; foreach (var g in groups) if (k < into.Length) into[k++] = click with { Group = g }; return k; } // until the host's answer: each squad as clicked
        try { var m = r.Count(Wire.MostListItems); var k = 0; for (var i = 0; i < m; i++) { var o = FrameReader.OrderBody(r); if (k < into.Length) into[k++] = o; } return k; } catch (BrokenFrame) { return 0; }
    }
    public string? JoinRefused(ReadOnlySpan<int> groups)
    {
        var w = _ask.Begin(AskKind.JoinRefused); var n = Math.Min(groups.Length, Wire.MostListItems); w.VarU((ulong)n); for (var i = 0; i < n; i++) w.I32(groups[i]);
        return Read<string?>(_ask.Answer(Clock), static r => { var has = r.Bool(); var why = r.Text(); return has ? why : null; }, null);
    }
    public int CopyJoined(Span<int> into) { lock (Gate) return Copy(_joined, into); }
    public void Steer(in Steer steer)
    {
        lock (Gate)
        {
            if (IsOver) return; var s = steer; if (_steerWant is { } was && was.Body == s.Body && was.Craft == s.Craft /* v0.3.10 (v0310-hand) */) s = s with { Keys = s.Keys | was.Keys }; _steerWant = s; SendOut();
        }
    }
    public SteerNow Steering() => _steer;
    public bool CopyMan(int body, out ManInfo man)
    {
        var w = _ask.Begin(AskMore.Man); w.I32(body); var r = _ask.Answer(Clock); man = default; if (r is null) return false;
        try { if (!r.Bool()) return false; man = r.One<ManInfo>(); return true; } catch (BrokenFrame) { return false; }
    }
    /// <summary>v0.3.9 (protocol 8; contract two): asked only while somebody looks at him; the host answers about the guest's own.</summary>
    public bool CopyThought(int body, out ThoughtNow thought)
    {
        var w = _ask.Begin(AskMore.Thought); w.I32(body); var r = _ask.Answer(Clock); thought = default; if (r is null) return false;
        try { if (!r.Bool()) return false; thought = r.One<ThoughtNow>(); return true; } catch (BrokenFrame) { return false; }
    }
    /// <summary>v0.3.10 (comments-talk): the link's clock, and when the answer last read (a man, his thought) came, so a reader can tell an old one.</summary>
    public double LinkTime => Clock;
    public double AnsweredAt => _ask.Came;
    public int CopyMade(Span<int> into) { lock (Gate) return Copy(_made, into); }
    public string DetachWhy { get { lock (Gate) return _detachWhy; } }
    public bool ManHoldsFire(int body) { var w = _ask.Begin(AskMore.HoldsFire); w.I32(body); return Read(_ask.Answer(Clock), static r => r.Bool(), false); }

    // ---- IWar

    public bool AtWar => _hasHead && _head.AtWar;
    public WarNow War => _head.War;
    public int WorkersGroup => _hasHead ? _head.WorkersGroup : -1;
    public IReadOnlyList<BuildingInfo> BuildingKinds => _buildingKinds;
    public IReadOnlyList<RecipeInfo> Recipes => _recipes;
    public IReadOnlyList<MakeInfo> Makes => _makes;
    public string NameOf(Good good) => (uint)good < (uint)_goods.Length ? _goods[(int)good] : "";
    public int CopyBuildings(Span<BuildingNow> into) => Copy(_buildings, into);
    public bool Building(int number, out BuildingNow now) { if (_buildingAt.TryGetValue(number, out var i) && i < _buildings.Length) { now = _buildings[i]; return true; } now = default; return false; }
    public int CopyStore(int building, Span<StoreNow> into) => _stores.TryGetValue(building, out var s) ? Copy(s.Stores, into) : 0;
    public int CopyQueue(int building, Span<QueueNow> into) => _stores.TryGetValue(building, out var s) ? Copy(s.Queue, into) : 0;
    /// <summary>This PC's side's goods (the other side's are never sent).</summary>
    public int CopyStocks(Side side, Span<StockNow> into) => side == Start.Side ? Copy(_stocks, into) : 0;
    public int CopyLines(Span<LineNow> into) => Copy(_lines, into);
    public int CopyLineWay(in LineNow line, Span<Vector2> into) { var w = _ask.Begin(AskMore.LineWay); w.One(line); return ReadInto(_ask.Answer(Clock), into); }
    public int CopyRoads(Span<Vector2> into) => Copy(_roads, into);
    public int CopyLinks(Span<LinkNow> into) => Copy(_links, into);
    /// <summary>The Hive's thoughts tell what this side can't know: never sent online.</summary>
    public int CopyThoughts(Span<Thought> into) => 0;
    public int CopyPatches(Span<PatchNow> into) => Copy(_patches, into);
    public PlanetMap? Map => _map;
    public ReadOnlySpan<byte> Seen => _seen; public int SeenVersion => _seenVersion;
    public bool SeenAt(float x, float z)
    {
        if (!AtWar) return true; const int side = IWar.SeenSide; var half = (float)HalfSize; int i = (int)((x / half + 1) * side / 2), j = (int)((z / half + 1) * side / 2); return (uint)i < side && (uint)j < side && _seen[j * side + i] > 100;
    }
    public bool WatchedAt(float x, float z)
    {
        if (!AtWar) return true; var n = _watchedSide; if (n <= 0 || _watched.Length != n * n) return false; var half = (float)HalfSize; var sq = _watchedSquare;
        int ix = Math.Clamp((int)((x + half) / sq), 0, n - 1), iz = Math.Clamp((int)((z + half) / sq), 0, n - 1); return _watched[iz * n + ix] != 0;
    }
    public int CopyKnownBugs(Span<KnownBugs> into) => Copy(_knownBugs, into);
    public BuildGuess CanBuild(in Order build) { var w = _ask.Begin(AskKind.CanBuild); FrameWriter.OrderBody(w, build); return Read(_ask.Answer(Clock), static r => r.One<BuildGuess>(), new BuildGuess(false, "", -1, 0, false)); }
    public string WhyShort(int group, out bool cut)
    {
        var w = _ask.Begin(AskKind.WhyShort); w.I32(group); var r = _ask.Answer(Clock); cut = false; if (r is null) return "";
        try { var why = r.Text(); cut = r.Bool(); return why; } catch (BrokenFrame) { return ""; }
    }
    public int DepotFor(float x, float z) { var w = _ask.Begin(AskKind.DepotFor); w.F32(x); w.F32(z); return Read(_ask.Answer(Clock), static r => r.VarI32(), -1); }
    public int RoundsNear(float x, float z, float reach) { var w = _ask.Begin(AskMore.RoundsNear); w.F32(x); w.F32(z); w.F32(reach); return Read(_ask.Answer(Clock), static r => r.VarI32(), 0); }
    public bool Quiet(out string why) { why = _head.QuietWhy ?? ""; return _head.Quiet; }
    public int CopyAideLines(Span<AideLineNow> into) => Copy(_aide, into);
    public int CopyKits(Span<KitInfo> into) => Copy(_kitKinds, into);
    public int CopyTremors(Span<TremorView> into) => Copy(_tremors, into);
    public int CopyResearch(Span<int> into) => Copy(_research, into);
    public string Unlocks(int make) { var w = _ask.Begin(AskMore.Unlocks); w.I32(make); return Read(_ask.Answer(Clock), static r => r.Text(), ""); }
    public int CopyHeaves(Span<HeaveView> into) => Copy(_heaves, into);
    /// <summary>The host already left out what this side may not see or hear.</summary>
    public bool Hides(in Happening h) => false;
    ReadOnlySpan<byte> IWar.Watched => _watched; public int WatchedSide => _watchedSide; public float WatchedSquare => _watchedSquare; public int WatchedVersion => _watchedVersion;
    public int CopyWrecks(Span<WreckView> into) => Copy(_wrecks, into);
    public bool InInfluence(float x, float z) => EdgeDepth(x, z) >= 0;
    /// <summary>From the influence circles the host sends, as the rules work it out: metres to the edge of the nearest circle (above 0 inside).</summary>
    public float EdgeDepth(float x, float z)
    {
        if (!AtWar || !float.IsFinite(x + z)) return -1e6f; var best = -1e6f; foreach (var (cx, cz, r) in _influence) { float dx = x - cx, dz = z - cz; var e = r - MathF.Sqrt(dx * dx + dz * dz); if (e > best) best = e; } return best;
    }
    /// <summary>From the humans' headquarters, as the rules work it out (the commander's base line; the window doesn't draw it).</summary>
    public float InfluenceEdge(float bearing)
    {
        if (!AtWar || !float.IsFinite(bearing)) return 0; BuildingNow? ship = null;
        foreach (var b in _buildings) if (b.Side == Side.Humans && !b.Ruin && (uint)b.Kind < (uint)_buildingKinds.Length && _buildingKinds[b.Kind].Does == Purpose.Headquarters) { ship = b; break; }
        if (ship is not { } s) return 0; var step = MathF.Max(0.5f, _data.Influence.EdgeStep); var (sin, cos) = MathF.SinCos(bearing); var most = (float)HalfSize * 2; float d = 0;
        while (d < most && InInfluence(s.X + sin * (d + step), s.Z + cos * (d + step))) d += step; return d;
    }
    public int InfluenceVersion => _head.InfluenceVersion;
    public int CopyInfluence(Span<(float X, float Z, float R)> into) => Copy(_influence, into);
    public DeconstructGuess GuessDeconstruct(float x, float z, float toX, float toZ, Span<Vector2> at)
    {
        var w = _ask.Begin(AskKind.Deconstruct); w.F32(x); w.F32(z); w.F32(toX); w.F32(toZ); var r = _ask.Answer(Clock); if (r is null) return default;
        try { var g = r.One<DeconstructGuess>(); ReadInto(r, at); return g; } catch (BrokenFrame) { return default; }
    }
    public int CopyDoomed(Span<Vector3> into) => Copy(_doomed, into);
    public float Night => AtWar ? DayTime.Night(Tick, _day) : 0;
    public (float Hour, float SunHeight) DayAt(double tick) => AtWar ? (DayTime.Hour(tick, _day), DayTime.SunHeight(tick, _day)) : (12, _day.NoonHeight);
    public (bool Can, string Why) CanEntrench(in Order entrench)
    {
        var w = _ask.Begin(AskKind.CanEntrench); FrameWriter.OrderBody(w, entrench); var r = _ask.Answer(Clock); if (r is null) return (false, "");
        try { var can = r.Bool(); return (can, r.Text()); } catch (BrokenFrame) { return (false, ""); }
    }
    public int CopyLifts(Span<LiftNow> into) => Copy(_lifts, into);
    public bool CrateStands(int squad, float x, float z) { var w = _ask.Begin(AskKind.CrateStands); w.I32(squad); w.F32(x); w.F32(z); return Read(_ask.Answer(Clock), static r => r.Bool(), true); }
    public string FetchWhy { get { lock (Gate) return _fetchWhy; } }
    public int CopyLights(Span<LightView> into) => Copy(_lights, into);
    public int CopyPieces(Span<PieceView> into) => Copy(_pieces, into);
    // ---- v0.3.2 (protocol 3; contract): the calls from orbit, the weapon drops' kits, the flares (panels); GuessCall (an ask). CallWhy is "": the aim shows the reason before the click.
    public int CopyCalls(Span<CallNow> into) => Copy(_calls, into);
    public int CopyCallInfos(Span<CallInfo> into) => Copy(_callInfos, into);
    public int CopyCrateKits(int building, Span<KitLeftNow> into) => _crateKits.TryGetValue(building, out var kits) ? Copy(kits, into) : 0;
    public int CopyFlares(Span<FlareView> into) => Copy(_flares, into);
    // ---- v0.3.3 (protocol 4; contract): the Lychs' cracked rings (a panel); the colony's age (the head).
    public int CopyCracks(Span<TremorView> into) => Copy(_cracks, into);
    public int CopyMounts(Span<MountView> into) => Copy(_mounts, into); // v0.3.4 (protocol 5; contract)
    public int CopySkyRings(Span<SkyRingNow> into) => Copy(_skyRings, into);
    public int CopyStretchers(Span<StretcherView> into) => Copy(_stretchers, into); // v0.3.9 (protocol 8; contract two)
    // v0.3.10 (protocol 9; contract)
    public int CopyCraft(Span<CraftView> into) { var n = Math.Min(_vcn, into.Length); _vc.AsSpan(0, n).CopyTo(into); return n; }
    public int CopyStrips(Span<StripNow> into) => Copy(_strips, into);
    /// <summary>v0310-strip: while the answer to this very line is on its way (Waiting), the last one for the same stroke, so the ghost trails the mouse and doesn't flicker; with none yet: can't, with no words.</summary>
    public StripGuess GuessStrip(in Order draw)
    {
        var w = _ask.Begin(AskMore.GuessStrip); FrameWriter.OrderBody(w, draw); var g = Read(_ask.Answer(Clock), static r => r.One<StripGuess>(), NoStripYet);
        if (!g.Waiting) { _stripLast = g; _stripFor = (draw.What, draw.X, draw.Z); return g; } return _stripFor == (draw.What, draw.X, draw.Z) ? _stripLast with { Waiting = true } : g;
    }
    private StripGuess _stripLast; private (int What, float X, float Z) _stripFor = (int.MinValue, 0, 0);
    private static readonly StripGuess NoStripYet = new(false, "", 0, 0, 0, 0, 0, false, false, 0, 0, 0, 0, 0, 0, 0, default, 0, false, Waiting: true);
    public int CopyHangars(Span<HangarNow> into) => Copy(_hangars, into);
    public int CopyAsks(Span<AskNow> into) => Copy(_asks, into);
    public int CopyBurntWoods(Span<BurntWood> into) => Copy(_burntWoods, into);
    public int CopyRocketMarks(Span<RocketMarkNow> into) => Copy(_rocketMarks, into);
    public AgeNow Ages => _head.Ages;
    public CallGuess GuessCall(in Order call) { var w = _ask.Begin(AskMore.GuessCall); FrameWriter.OrderBody(w, call); return Read(_ask.Answer(Clock), static r => r.One<CallGuess>(), NotAnswered); }
    /// <summary>No answer from the host yet for this stroke: can't, with no words (the hand gives the call to the host, which weighs it; the aim waits for the answer).</summary>
    private static readonly CallGuess NotAnswered = new(false, "", -1, 0, 0, 0);
    public string CallWhy => "";
    public int CopyGround(Span<GroundView> into) => Copy(_groundItems, into);
    public int CopyKit(int body, Span<KitSlot> into) { var w = _ask.Begin(AskMore.Kit); w.I32(body); return ReadInto(_ask.Answer(Clock), into); }
    public int CopyKitOf(int container, Span<KitSlot> into) { var w = _ask.Begin(AskMore.KitOf); w.I32(container); return ReadInto(_ask.Answer(Clock), into); }
    public int CopyVehicles(Span<VehicleNow> into) => Copy(_vehicles, into);
    public int CopyModules(int layout, Span<ModuleInfo> into) { var w = _ask.Begin(AskMore.Modules); w.I32(layout); return ReadInto(_ask.Answer(Clock), into); }
    public BugInfo InspectBug(int body) { var w = _ask.Begin(AskMore.InspectBug); w.I32(body); return Read(_ask.Answer(Clock), static r => r.One<BugInfo>(), default); }
    public float PostHears => _head.PostHears;

    // ---- IBugWar

    public BugNow BugSummary => _head.Bug;
    public int CopyNests(Span<NestNow> into) => Copy(_nests, into);
    public int CopyPlaces(Span<PlaceNow> into) => Copy(_bugPlaces, into);
    public int CopyLessons(Span<LessonNow> into) => Copy(_lessons, into);
    public int CopyNestShells(Span<ShellPick> into) => Copy(_shells, into);
    /// <summary>From the link circles the host sends (the standing Hive's link and the psy towers' reach), as the rules work it out.</summary>
    public bool InNestRange(float x, float z)
    {
        if (!AtWar) return true; foreach (var l in _links) { float dx = x - l.X, dz = z - l.Z; if (dx * dx + dz * dz < l.Reach * l.Reach) return true; } return false;
    }
    public string BugWhy { get { lock (Gate) return _bugWhy; } }
    public Cost PsybugCost => _head.PsybugCost;
    public Cost ChrismCost => _head.ChrismCost;
    public Cost LychCost => _head.LychCost; // v0.3.3 (protocol 4; contract; v033-pit)
}
