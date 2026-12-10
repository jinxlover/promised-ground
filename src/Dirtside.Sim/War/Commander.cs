using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// The AI troop commander (Build 3, item 21; plan I-ai-commander.md). TRACK "aide" OWNS THIS FILE.
// It commands only what the player hands it (Ctrl+U: Advance or Defend), never makes troops and never spends: its only Build orders are trench lines and banks, which cost labour only.
// It plays fair: it is handed an IWar and reads nothing else, and every order it gives goes through its own Seat (BattleSim.War.Aide.cs) at the Hive's chosen delay and hand limit.
// Fixed arrays only: it allocates nothing while it thinks. Its state lives in AideState on the war, so it is saved; the brain is made again from it after a load.

/// <summary>What the commander is doing. Kept as a number in <see cref="WarNow.AideState"/>.</summary>
internal enum AideStage : byte { None, Gather, Man, Wait, Dig, Hold, Fall }

/// <summary>How a line of the commander stands. Kept as a number in <see cref="AideLineNow.State"/>.</summary>
internal enum AideLine : byte { Planned, Digging, Dug, Manned, Left }

/// <summary>What a squad under the commander was told last: where it stands in the plan.</summary>
internal enum AideRole : byte { None, Front, Keep, Reserve, Dig, Screen, Work, Park,
    /// <summary>Build 4: a lone squad sent into a bunker (commander.bunkerReach).</summary>
    Bunker,
    /// <summary>Build 5 (C0; commander W4): left at the base on Advance, a quarter of its squads (commander.garrisonShare, at least garrisonMin), in bunkers first, on the threatened side.</summary>
    Garrison,
    /// <summary>Build 5 (item 15): on a side of the base line; on a support line behind it; in a communication trench; in the base's reserve.</summary>
    Ring, Support, Link, BaseReserve }

/// <summary>Build 5 (item 15): where a squad stands in the base defence. Kept as a number in <see cref="AideState.BaseCat"/>.</summary>
internal enum BaseCat : byte { None, Front, Support, Reserve, Screen, Bunker }

/// <summary>The commander's whole state, plain numbers in fixed arrays, so it is saved with the war (WarState.Aide).</summary>
internal sealed class AideState
{
    public const int Lines = 48, Squads = BattleSim.MostEyes;
    /// <summary>0: it commands nobody; 1 Defend; 2 Advance. GoalSet: the player clicked a goal (else the Hive if found, or the orbit guess).</summary>
    public byte Mode; public bool GoalSet; public float GoalX, GoalZ;
    /// <summary>Stage: an <see cref="AideStage"/>. Front: the line it holds; Next: the line it digs ahead, or -1; Lost: a line that broke, to be taken again; Why: what it says (<see cref="Commander.WhyText"/>).</summary>
    public byte Stage; public int Front = -1, Next = -1, Lost = -1, LineN, StageAt, QuietSince = -1, LostAt, Why, NoGroundAt = -100000;
    /// <summary>Its lines: from A to B, the men facing left of A to B (towards the goal); the building dug there (its Number, -1 while the order waits); an <see cref="AideLine"/>; when the Build was decided.</summary>
    public readonly float[] AX = new float[Lines], AZ = new float[Lines], BX = new float[Lines], BZ = new float[Lines]; public readonly int[] Building = Minus(Lines), PlannedAt = new int[Lines]; public readonly byte[] State = new byte[Lines];
    /// <summary>By squad (group number): its <see cref="AideRole"/>, what it was told last (a short sum of role, line and place), when.</summary>
    public readonly byte[] Role = new byte[Squads]; public readonly int[] Told = new int[Squads], ToldAt = new int[Squads];
    /// <summary>v0.3.1 (v031-infantry, plan 05 H5 step 4): by squad, the tick until which it is not posted on a line: it fell back by itself (its sergeant judged it hopeless) and the
    /// commander sent just it back. 0: free.</summary>
    public readonly int[] BackUntil = new int[Squads];
    /// <summary>Its seat at the table: every order waits the Hive's delay and passes the hand limit, as the Hive's do.</summary>
    public readonly Seat Seat = new();

    // ---- Build 5 (item 15, plan Y as check-Y corrected it): the base defence. Its works are a table of their own; the Advance lines above are untouched by it.
    public const int Works = 64, Sides = 16, Bins = 16, NoSide = 255;
    /// <summary>The base works: from A to B, the men facing left of A to B (outward on the base line); the building dug there (-1 while none); an <see cref="AideLine"/>; when its Build was
    /// given (-1: it waits its turn, commander.outlinesAhead at a time); what it is for (<see cref="AideLinePart"/>); the side it belongs to (<see cref="NoSide"/>: the reserve's own).</summary>
    public int WorkN; public readonly float[] WAX = new float[Works], WAZ = new float[Works], WBX = new float[Works], WBZ = new float[Works];
    public readonly int[] WBuilding = Minus(Works), WPlannedAt = Minus(Works); public readonly byte[] WState = new byte[Works], WPart = new byte[Works], WSide = new byte[Works];
    /// <summary>The base line: how many sides; the influence version and tick it was planned at; the ship's place then; each corner's distance from the ship (corner k at bearing 2 pi k / SideN).</summary>
    public int SideN, RingVersion = -1, RingAt = -100000; public float ShipX, ShipZ; public readonly float[] CornerR = new float[Sides];
    /// <summary>By side: 1 when it broke (its men hold the support line behind it); since when; its able men when it was manned (a break is judged against them: no refills now);
    /// since when no bugs were on it (-1: some are); a sum of who holds it, so a change of men is manned and counted again.</summary>
    public readonly byte[] SideLost = new byte[Sides]; public readonly int[] SideLostAt = new int[Sides], SideMen = new int[Sides], SideQuiet = Minus(Sides), SideWho = new int[Sides];
    /// <summary>Threat in 16 compass bins round the ship (bugs seen there; halves every commander.threatHalfLife), and when it was last faded.</summary>
    public readonly float[] Threat = new float[Bins]; public int ThreatAt = -1;
    /// <summary>By squad: its place in the base defence (<see cref="BaseCat"/>) and its side (<see cref="NoSide"/>: none); when sides were last weighed again (commander.reassignEvery).</summary>
    public readonly byte[] BaseCat = new byte[Squads], BaseSide = Fill(Squads, NoSide); public int AssignedAt = -100000;
    /// <summary>The side the base's reserve hits back on (-1: none), and since when.</summary>
    public int CounterSide = -1, CounterAt;
    /// <summary>The alarm (bugs only, never our own shots): on at once, off only after commander.calmFor quiet. AlarmSeen: the last tick bugs were near.</summary>
    public bool Alarm; public int AlarmSeen = -100000, BaseAlarmSeen = -100000;
    /// <summary>By squad: when its Sower was last given a fire mission.</summary>
    public readonly int[] SowerAt = Minus(Squads);
    /// <summary>Depth tried once each (a Deconstructed one is never laid again): by side bit, a support line and its communication trench; the reserve trench and its communication trench.</summary>
    public int SupportTried, LinkTried; public bool ReserveTried, ReserveLinkTried;

    private static int[] Minus(int n) { var a = new int[n]; Array.Fill(a, -1); return a; }
    private static byte[] Fill(int n, byte v) { var a = new byte[n]; Array.Fill(a, v); return a; }

    /// <summary>A work of ours was Deconstructed (or cancelled) by the player: whichever of its lines and base works it is, is left and never laid again (item 11).</summary>
    public void Leave(int number, float x, float z)
    {
        for (var i = 0; i < LineN; i++) { var mine = Building[i] == number; if (!mine && Building[i] < 0) { float mx = (AX[i] + BX[i]) / 2 - x, mz = (AZ[i] + BZ[i]) / 2 - z; mine = mx * mx + mz * mz < 25; } if (mine) State[i] = (byte)AideLine.Left; }
        for (var j = 0; j < WorkN; j++) { var mine = WBuilding[j] == number; if (!mine && WBuilding[j] < 0 && WPlannedAt[j] >= 0) { float mx = (WAX[j] + WBX[j]) / 2 - x, mz = (WAZ[j] + WBZ[j]) / 2 - z; mine = mx * mx + mz * mz < 25; } if (mine) WState[j] = (byte)AideLine.Left; }
    }

    /// <summary>It commands nobody now: everything is forgotten.</summary>
    public void Reset()
    {
        Mode = 0; GoalSet = false; Stage = 0; Front = Next = Lost = -1; LineN = 0; QuietSince = -1; Why = 0; NoGroundAt = -100000; Array.Fill(Building, -1); Array.Clear(State); Array.Clear(Role); Array.Clear(Told); Array.Clear(ToldAt); Seat.Clear();
        WorkN = 0; Array.Fill(WBuilding, -1); Array.Fill(WPlannedAt, -1); Array.Clear(WState); Array.Clear(WPart); Array.Clear(WSide); SideN = 0; RingVersion = -1; RingAt = -100000; Array.Clear(CornerR);
        Array.Clear(SideLost); Array.Clear(SideLostAt); Array.Clear(SideMen); Array.Fill(SideQuiet, -1); Array.Clear(SideWho); Array.Clear(Threat); ThreatAt = -1; Array.Clear(BaseCat); Array.Fill(BaseSide, (byte)NoSide);
        AssignedAt = -100000; CounterSide = -1; CounterAt = 0; Alarm = false; AlarmSeen = BaseAlarmSeen = -100000; Array.Fill(SowerAt, -1); SupportTried = LinkTried = 0; ReserveTried = ReserveLinkTried = false;
    }
}

/// <summary>How the commander's hand gives an order: Key names what the order is about (a squad and a kind of order, or a line), so a newer decision replaces an older one waiting.</summary>
internal delegate void AideHand(int key, in Told order);

/// <summary>The brain. Handed an <see cref="IWar"/> and reads nothing else: our groups, our buildings, the bugs our side knows of, the Hive's guess, depots. Thinks every few seconds.</summary>
internal sealed partial class Commander
{
    /// <summary>Keys of its orders: one waiting order of each kind for each squad, one Build for each line.</summary>
    public const int KeyMove = 0, KeyFire = 100000, KeyWork = 200000, KeyBuild = 300000, KeyBase = 301000, KeySower = 400000;

    private readonly IWar _eyes; private readonly AideState _s; private readonly AideHand _hand; private readonly BattleData.CommanderData _d; private readonly int _trench = -1, _bank = -1;
    /// <summary>Build 5: the Sower's numbers (its reach, its oval, how near our men it may not fall); which squads are Sowers; half the map's width.</summary>
    private readonly BattleData.RocketTruckData _rocket; private readonly Func<int, bool> _isSower; private readonly float _half, _lineStep, _longest;
    private readonly GroupInfo[] _groups = new GroupInfo[512]; private readonly KnownBugs[] _bugs = new KnownBugs[1024]; private readonly BuildingNow[] _bld = new BuildingNow[WarState.Most + 64];
    private readonly int[] _soldiers = new int[AideState.Squads], _engineers = new int[AideState.Squads], _ploughs = new int[AideState.Squads], _rank = new int[AideState.Squads], _perLine = new int[AideState.Lines], _onLine = new int[AideState.Lines];
    private int _gn, _bn, _kn, _sn, _en, _pn, _tick; private WarNow _war; private Vector2 _goal, _mid;
    /// <summary>Build 4 (item 13): which building kinds are bunkers (by kind number, found once); by place in <see cref="_rank"/>: picked for a bunker, and which (its place in _bld); scratch to reorder.</summary>
    private readonly bool[] _isBunker; private readonly bool[] _picked = new bool[AideState.Squads]; private readonly int[] _bunkerAt = new int[AideState.Squads], _sort = new int[AideState.Squads], _sortAt = new int[AideState.Squads];

    public Commander(IWar eyes, AideState state, BattleData.CommanderData data, AideHand hand, BattleData.RocketTruckData? rocket = null, Func<int, bool>? isSower = null, float half = 1e5f, float lineStep = 10, float longest = 300)
    {
        _eyes = eyes; _s = state; _d = data; _hand = hand; _rocket = rocket ?? new BattleData.RocketTruckData(); _isSower = isSower ?? (_ => false); _half = half; _lineStep = lineStep; _longest = MathF.Min(longest, data.LineMost);
        // The two things it may build, found once: a trench line and an earth bank that cost nothing (labour only). If a price is ever put on them, it builds neither.
        var kinds = eyes.BuildingKinds; for (var i = 0; i < kinds.Count; i++) { var k = kinds[i]; if (k.Side != Side.Humans || !k.CanBuild || !Free(k.Cost)) continue; if (k.Does == Purpose.Trench && _trench < 0) _trench = k.Number; else if (k.Does == Purpose.Bank && _bank < 0) _bank = k.Number; }
        // The bunkers the player built: it may put its squads in them (it never builds one).
        var most = 0; for (var i = 0; i < kinds.Count; i++) most = Math.Max(most, kinds[i].Number + 1); _isBunker = new bool[most]; for (var i = 0; i < kinds.Count; i++) if (kinds[i].Does == Purpose.Bunker && kinds[i].Number >= 0) _isBunker[kinds[i].Number] = true;
        // Build 5: each kind's size and purpose, found once (asking for the kinds makes a new list)
        _size = new float[most]; _does = new Purpose[most]; for (var i = 0; i < kinds.Count; i++) if (kinds[i].Number >= 0) { _size[kinds[i].Number] = MathF.Max(kinds[i].HalfWide, kinds[i].HalfDeep); _does[kinds[i].Number] = kinds[i].Does; }
    }

    /// <summary>Nothing to pay at all.</summary>
    internal static bool Free(in Cost c) => c.Iron <= 0 && c.Copper <= 0 && c.Coal <= 0 && c.Food <= 0 && c.Howitzer <= 0 && c.Mortar <= 0;

    /// <summary>The numbers it was made with: a change of numbers makes a new brain.</summary>
    public BattleData.CommanderData Data => _d;

    /// <summary>One look and the orders that follow from it. Allocates nothing.</summary>
    public void Think()
    {
        _tick = (int)_eyes.Tick; if (_s.Mode == 0) return; Look(); if (_sn + _en + _pn + _wn == 0) return; Goal(); Lines();
        // Build 5 (item 15): at the HQ in Defend it entrenches the base all round; on Advance a garrison stays there (owner's answer 8). The rest goes on as in Build 4.
        _hasShip = _eyes.Building(_war.Ours, out _ship) && !_ship.Ruin; Works(); Threat(); AlarmBase();
        var atBase = _atBase = _hasShip && _s.Mode == 1 && Vector2.DistanceSquared(_mid, new(_ship.X, _ship.Z)) < _d.HqNear * _d.HqNear; _bq = 0;
        if (atBase) { for (var k = 0; k < _sn; k++) _baseSq[_bq++] = _soldiers[k]; _sn = 0; } else if (_s.Mode == 2) Garrison(); else ClearBase();
        if (_hasShip && (atBase || _bq > 0)) { Ring(); Depth(); DigOrder(); AssignBase(atBase ? AideRole.Ring : AideRole.Garrison); }
        if (atBase) { BaseWorkers(); Sowers(); return; }
        if (_sn + _en + _pn == 0) { Sowers(); return; }
        if (_s.LineN == 0) Start();
        if (_s.Front < 0) { _s.Why = Code(WhyNoGround, 0); Sowers(); return; }
        Decide(); Assign(); Sowers();
    }

    // ---- What it sees

    private void Look()
    {
        _gn = _eyes.CopyGroups(_groups); _sn = _en = _pn = _wn = 0; float x = 0, z = 0; var n = 0;
        for (var i = 0; i < _gn; i++)
        {
            ref var g = ref _groups[i]; if (g.Side != Side.Humans || g.Aide == 0 || g.Able == 0 || (uint)g.Number >= AideState.Squads) continue;
            if (g.Kind == GroupKind.Vehicle && _isSower(g.Number)) { _sowers[_wn++] = i; continue; } // Build 5: its Sowers are never posted on a line; they park behind the reserve
            switch (g.Kind) { case GroupKind.Squad or GroupKind.Vehicle: _soldiers[_sn++] = i; x += g.X; z += g.Z; n++; break; case GroupKind.Engineers: _engineers[_en++] = i; break; case GroupKind.Plough: _ploughs[_pn++] = i; break; }
        }
        if (n == 0) for (var k = 0; k < _en; k++) { x += _groups[_engineers[k]].X; z += _groups[_engineers[k]].Z; n++; }
        _mid = n > 0 ? new Vector2(x / n, z / n) : Vector2.Zero; _war = _eyes.War; _bn = _eyes.CopyBuildings(_bld); _kn = _eyes.CopyKnownBugs(_bugs);
    }

    /// <summary>Where it goes: the player's click; else the Hive if one of ours has seen it; else the middle of the circle orbit saw it in; else the nearest bugs known.</summary>
    private void Goal()
    {
        if (_s.GoalSet) { _goal = new Vector2(_s.GoalX, _s.GoalZ); return; }
        if (_war.HiveFound && _eyes.Building(_war.Theirs, out var h) && h.Known) { _goal = new Vector2(h.X, h.Z); return; }
        if (_war.GuessR > 0) { _goal = new Vector2(_war.GuessX, _war.GuessZ); return; }
        var bd = float.MaxValue; _goal = _mid + new Vector2(1000, 0); for (var k = 0; k < _kn; k++) { var d = Vector2.DistanceSquared(_mid, new(_bugs[k].X, _bugs[k].Z)); if (d < bd) { bd = d; _goal = new(_bugs[k].X, _bugs[k].Z); } }
    }

    private Vector2 Dir(Vector2 from) { var d = _goal - from; var l = d.Length(); return l < 1 ? new Vector2(1, 0) : d / l; }

    /// <summary>Its lines as they stand: an outline found for an order given, dug, or gone.</summary>
    private void Lines()
    {
        var s = _s; for (var i = 0; i < s.LineN; i++)
        {
            var state = (AideLine)s.State[i]; if (state == AideLine.Left && s.Building[i] < 0) continue; var mid = Mid(i);
            if (s.Building[i] < 0)
            {
                for (var b = 0; b < _bn; b++) { ref var x = ref _bld[b]; if (x.Side != Side.Humans || x.Ruin || x.Long <= 0 || x.Kind != _trench && x.Kind != _bank || Taken(x.Number) || MathF.Abs(x.Long - Vector2.Distance(A(i), B(i))) > 3) continue; if (Vector2.DistanceSquared(new(x.X, x.Z), mid) < 25) { s.Building[i] = x.Number; break; } } // the very line it ordered (its length too: never a Plough's spoil bank lying there)
                if (s.Building[i] < 0 && state <= AideLine.Digging && _tick - s.PlannedAt[i] > (int)((s.Seat.Delay + 20) * ISimView.TicksPerSecond)) Redo(i); // the order came to nothing: give it again
                continue;
            }
            var at = Find(s.Building[i]); if (at < 0 || _bld[at].Ruin) { s.Building[i] = -1; if (state != AideLine.Left) { s.State[i] = (byte)AideLine.Planned; Redo(i); } continue; }
            if (_bld[at].Built >= 1) { if (state < AideLine.Dug) s.State[i] = (byte)AideLine.Dug; } else if (state == AideLine.Planned) s.State[i] = (byte)AideLine.Digging;
        }
    }

    private bool Taken(int number) { for (var i = 0; i < _s.LineN; i++) if (_s.Building[i] == number) return true; for (var j = 0; j < _s.WorkN; j++) if (_s.WBuilding[j] == number) return true; return false; }
    private int Find(int number) { for (var b = 0; b < _bn; b++) if (_bld[b].Number == number) return b; return -1; }
    private Vector2 Mid(int i) => new((_s.AX[i] + _s.BX[i]) / 2, (_s.AZ[i] + _s.BZ[i]) / 2);
    private Vector2 A(int i) => new(_s.AX[i], _s.AZ[i]);
    private Vector2 B(int i) => new(_s.BX[i], _s.BZ[i]);
    private bool Dug(int i) => (uint)i < (uint)_s.LineN && _s.State[i] is (byte)AideLine.Dug or (byte)AideLine.Manned;

    /// <summary>The first line: one of our dug trench lines near its people that faces the goal (never a bank: a Plough's spoil bank is no line; never a flooded or doomed one), or a free
    /// trench planned where they stand. From the base this is the side of the base line facing the goal (Y 2.9).</summary>
    private void Start()
    {
        var s = _s; var dir = Dir(_mid); var best = -1; var bd = _d.StartReach * _d.StartReach;
        for (var b = 0; b < _bn; b++)
        {
            ref var x = ref _bld[b]; if (x.Side != Side.Humans || x.Ruin || x.Long <= 0 || x.Built < 1 || x.Kind != _trench || x.Flooded || x.Doomed) continue; var along = new Vector2(MathF.Sin(x.Yaw), MathF.Cos(x.Yaw));
            if (MathF.Abs(Vector2.Dot(along, dir)) > 0.7f) continue; var d = Vector2.DistanceSquared(new(x.X, x.Z), _mid); if (d < bd) { bd = d; best = b; }
        }
        if (best >= 0)
        {
            ref var x = ref _bld[best]; var along = new Vector2(MathF.Sin(x.Yaw), MathF.Cos(x.Yaw)); var mid = new Vector2(x.X, x.Z); Vector2 a = mid - along * x.Long / 2, b2 = mid + along * x.Long / 2; if (Vector2.Dot(new Vector2(-along.Y, along.X), dir) < 0) (a, b2) = (b2, a);
            Put(0, a, b2); s.Building[0] = x.Number; s.State[0] = (byte)AideLine.Dug; s.LineN = 1; s.Front = 0; Stage(AideStage.Gather); return;
        }
        if (Plan(0, _mid, dir)) { s.LineN = 1; s.Front = 0; Stage(AideStage.Gather); }
    }

    /// <summary>Line i through about this point, across the way to the goal, as long as its soldiers need. Slid up to 40 m forward or back until the ground takes it. False: nowhere.</summary>
    private bool Plan(int i, Vector2 mid, Vector2 dir)
    {
        if (i >= AideState.Lines || _trench < 0 && _bank < 0) return false; var len = Math.Clamp(Width() * _d.PerSquad, _d.LineMin, _d.LineMost); var along = new Vector2(dir.Y, -dir.X); // left of A to B is dir
        for (var pass = 0; pass < 2; pass++)
        {
            var kind = pass == 0 ? _trench : _bank; if (kind < 0) continue;
            for (var k = 0; k < 9; k++)
            {
                var off = (k + 1) / 2 * 10f * (k % 2 == 0 ? -1 : 1); var m = mid + dir * off; var a = m - along * len / 2; var b = m + along * len / 2; var o = new Told(OrderKind.Build, -1, a.X, a.Y, b.X, b.Y, What: kind);
                if (!_eyes.CanBuild(o).Can) continue; Put(i, a, b); _s.Building[i] = -1; _s.State[i] = (byte)AideLine.Planned; _s.PlannedAt[i] = _tick; _hand(KeyBuild + i, o); return true;
            }
        }
        _s.NoGroundAt = _tick; return false;
    }

    /// <summary>The Build for line i again, as it was planned.</summary>
    private void Redo(int i)
    {
        var o = new Told(OrderKind.Build, -1, _s.AX[i], _s.AZ[i], _s.BX[i], _s.BZ[i], What: _trench >= 0 ? _trench : _bank); if (!_eyes.CanBuild(o).Can && _bank >= 0) o = o with { What = _bank }; _s.PlannedAt[i] = _tick; _hand(KeyBuild + i, o);
    }

    private void Put(int i, Vector2 a, Vector2 b) { _s.AX[i] = a.X; _s.AZ[i] = a.Y; _s.BX[i] = b.X; _s.BZ[i] = b.Y; }

    /// <summary>How many squads its soldiers count for (a band counts its squads).</summary>
    private int Width() { var n = 0; for (var k = 0; k < _sn; k++) n += Math.Max(1, _groups[_soldiers[k]].Squads); return Math.Max(1, n); }

    // ---- What it does next

    /// <summary>A new stage. Item 30: between digging, manning, waiting and holding it changes at most every commander.replanEvery seconds, so posts don't flip-flop; gathering and falling back
    /// change at once.</summary>
    private void Stage(AideStage stage)
    {
        if (_s.Stage == (byte)stage) return; var calm = stage is AideStage.Dig or AideStage.Man or AideStage.Wait or AideStage.Hold && (AideStage)_s.Stage is AideStage.Dig or AideStage.Man or AideStage.Wait or AideStage.Hold;
        if (calm && Since(_s.StageAt) < _d.ReplanEvery) return; _s.Stage = (byte)stage; _s.StageAt = _tick;
    }
    private float Since(int at) => (_tick - at) / (float)ISimView.TicksPerSecond;

    /// <summary>Known bugs seen now within so far of a point.</summary>
    private bool BugsNear(Vector2 p, float far) { for (var k = 0; k < _kn; k++) if (_bugs[k].Now && Vector2.DistanceSquared(p, new(_bugs[k].X, _bugs[k].Z)) < far * far) return true; return false; }

    /// <summary>Known bugs now on a line or just in front of it (within 25 m of the segment).</summary>
    private bool BugsOn(int i)
    {
        var a = A(i); var ab = B(i) - a; var l2 = MathF.Max(1, ab.LengthSquared()); for (var k = 0; k < _kn; k++)
        {
            if (!_bugs[k].Now) continue; var p = new Vector2(_bugs[k].X, _bugs[k].Z); var t = Math.Clamp(Vector2.Dot(p - a, ab) / l2, 0, 1); if (Vector2.DistanceSquared(p, a + ab * t) < 25 * 25) return true;
        }
        return false;
    }

    /// <summary>The alarm with its hysteresis (item 30): raw bugs near now turn it on at once; it goes off only once none were near for commander.calmFor seconds.</summary>
    private bool Calm(bool raw) { if (raw) { _s.AlarmSeen = _tick; _s.Alarm = true; } else if (_s.Alarm && Since(_s.AlarmSeen) >= _d.CalmFor) _s.Alarm = false; return _s.Alarm; }

    private void Decide()
    {
        // Item 30: the alarm comes from bugs our side sees, never from our own shots (a man driven by hand firing is no alarm); on at once, off only after commander.calmFor quiet.
        var s = _s; var front = s.Front; var fm = Mid(front); var raw = BugsNear(fm, _d.Alarm) || s.Next >= 0 && BugsNear(Mid(s.Next), _d.Alarm); var alarm = Calm(raw);
        if (alarm) s.QuietSince = -1; else if (s.QuietSince < 0) s.QuietSince = _tick;
        var stage = (AideStage)s.Stage; var n = Math.Min(front, AideState.Lines - 1);

        // Broken: the front squads are down to a third of their men, or bugs are in the line. The whole front goes back one line; the line is taken again after a quiet while.
        if (front > 0 && stage != AideStage.Fall && Dug(front - 1) && (BugsOn(front) || Broken()))
        {
            s.Lost = front; s.LostAt = _tick; s.Front = front - 1; if (s.Next >= 0) { s.State[s.Next] = (byte)AideLine.Planned; s.Next = -1; } Stage(AideStage.Fall); s.Why = Code(WhyFall, front); return;
        }
        if (stage == AideStage.Fall)
        {
            if (s.QuietSince >= 0 && Since(s.QuietSince) >= _d.Retake && s.Lost >= 0 && Dug(s.Lost)) { s.Front = s.Lost; s.Lost = -1; Stage(AideStage.Man); var last = s.LineN - 1; if (last > s.Front && s.State[last] != (byte)AideLine.Left) s.Next = last; } // the outline it was digging when the line broke is dug on, not planned twice else { s.Why = Code(WhyFall, s.Lost); return; }
        }
        if (s.State[front] is (byte)AideLine.Dug && Manned(front)) s.State[front] = (byte)AideLine.Manned;
        if (s.State[front] < (byte)AideLine.Dug) { Stage(AideStage.Gather); s.Why = Code(WhyGather, n); return; }
        if (stage == AideStage.Gather) Stage(AideStage.Man);

        if (s.Mode == 1) { Stage(AideStage.Hold); s.Why = Code(alarm ? WhyAttack : WhyHoldDefend, n); s.Next = -1; return; } // Defend: hold and strengthen, never a line ahead

        if (stage == AideStage.Dig && s.Next >= 0)
        {
            if (alarm) { Stage(AideStage.Man); s.Why = Code(WhyAttack, n); return; } // digging stops; the diggers go into the front line
            if (Dug(s.Next)) { s.Front = s.Next; s.Next = -1; LeaveOld(); Stage(AideStage.Man); s.Why = Code(WhyMan, s.Front); return; }
            s.Why = Code(WhyDig, s.Next); return;
        }
        if (s.Next >= 0 && !alarm) { Stage(AideStage.Dig); s.Why = Code(WhyDig, s.Next); return; } // an outline waits already: dig on

        // Stopped for good, and says why.
        if (Vector2.Distance(fm, _goal) < _d.StopShort + _d.Gap * 0.5f) { Stage(AideStage.Hold); s.Why = Code(WhyStopGoal, n); return; }
        if (Width() < _d.MinSquads) { Stage(AideStage.Hold); s.Why = Code(WhyStopFew, n); return; }
        if (_bn >= WarState.Most - 100) { Stage(AideStage.Hold); s.Why = Code(WhyStopRoom, n); return; }
        if (s.LineN >= AideState.Lines) { Stage(AideStage.Hold); s.Why = Code(WhyStopRoom, n); return; }
        if (alarm) { Stage(AideStage.Man); s.Why = Code(WhyAttack, n); return; }

        // Waiting: quiet for a while, ammunition at the front, and a stocked depot within reach of the next line.
        Stage(AideStage.Wait); var next = fm + Dir(fm) * _d.Gap;
        if (s.QuietSince < 0 || Since(s.QuietSince) < _d.Pause) { s.Why = Code(WhyQuiet, n); return; }
        for (var k = 0; k < _sn; k++) { ref var g = ref _groups[_soldiers[k]]; if (s.Role[g.Number] == (byte)AideRole.Front && g.Ammo < _d.AmmoGo) { s.Why = Code(WhyAmmo, n); return; } }
        var depot = _eyes.DepotFor(next.X, next.Y); if (depot < 0) { s.Why = Code(WhyDepot, n); return; }
        if (_eyes.RoundsNear(next.X, next.Y, DepotReach()) < _d.RoundsGo) { s.Why = Code(WhyRounds, n); return; } // v0.1.1 (A2): boxes of rounds near the next line, not minutes
        if (_tick - s.NoGroundAt < 10 * ISimView.TicksPerSecond) { s.Why = Code(WhyNoGround, n); return; }
        var i = s.LineN; if (!Plan(i, next, Dir(fm))) { s.Why = Code(WhyNoGround, n); return; }
        s.LineN++; s.Next = i; Stage(AideStage.Dig); s.Why = Code(WhyDig, i);
    }

    /// <summary>The front squads have fewer than breakShare of their men.</summary>
    private bool Broken() { int able = 0, full = 0; for (var k = 0; k < _sn; k++) { ref var g = ref _groups[_soldiers[k]]; if (_s.Role[g.Number] != (byte)AideRole.Front) continue; able += g.Able; full += g.Full; } return full > 0 && able < _d.BreakShare * full; }

    /// <summary>Most of its front squads stand within 30 m of the front line.</summary>
    private bool Manned(int i)
    {
        var a = A(i); var ab = B(i) - a; var l2 = MathF.Max(1, ab.LengthSquared()); int on = 0, all = 0; for (var k = 0; k < _sn; k++)
        {
            ref var g = ref _groups[_soldiers[k]]; if (_s.Role[g.Number] != (byte)AideRole.Front) continue; all++; var p = new Vector2(g.X, g.Z); var t = Math.Clamp(Vector2.Dot(p - a, ab) / l2, 0, 1); if (Vector2.DistanceSquared(p, a + ab * t) < 30 * 30) on++;
        }
        return all > 0 && on * 2 >= all;
    }

    /// <summary>Lines further back than keepLines behind the front are left: nobody holds them, but they stay standing as places to fall back to.</summary>
    private void LeaveOld() { for (var i = 0; i < _s.Front - _d.KeepLines; i++) if (_s.State[i] != (byte)AideLine.Left) _s.State[i] = (byte)AideLine.Left; }

    // ---- Who goes where

    /// <summary>Squads in order: full ones first (they go to the front), thin ones (under half) last (to the rear lines). Then by number, so the plan doesn't shuffle.</summary>
    private void Rank()
    {
        for (var k = 0; k < _sn; k++) _rank[k] = _soldiers[k];
        for (var k = 1; k < _sn; k++) { var v = _rank[k]; var j = k - 1; while (j >= 0 && Before(v, _rank[j])) { _rank[j + 1] = _rank[j]; j--; } _rank[j + 1] = v; }
    }
    private bool Before(int a, int b) { ref var x = ref _groups[a]; ref var y = ref _groups[b]; bool tx = x.Able * 2 < x.Full, ty = y.Able * 2 < y.Full; return tx != ty ? !tx : x.Number < y.Number; }

    private void Assign()
    {
        var s = _s; Rank(); _baseMode = false; var inBunkers = Bunkers(_sn); /* squads sent into bunkers stand at the end of _rank, out of the lines' count */ var n = _sn - inBunkers; var front = s.Front; var dir = Dir(Mid(front)); var digging = s.Stage == (byte)AideStage.Dig && s.Next >= 0; if (n == 0) { Workers(); return; } // only Engineers: nobody to place
        // Rear lines kept: keepPerLine squads on each of the keepLines lines behind the front that are dug.
        var keep = 0; Array.Clear(_perLine); if (s.Mode == 2) for (var i = front - 1; i >= 0 && i >= front - _d.KeepLines; i--) if (Dug(i) && s.State[i] != (byte)AideLine.Left) { _perLine[i] = _d.KeepPerLine; keep += _d.KeepPerLine; }
        var reserve = n >= 3 ? n / Math.Max(2, _d.ReserveEvery) : 0; var screen = digging && n >= 3 ? Math.Clamp(_d.Screen, 0, n - 2) : 0; reserve = Math.Min(reserve, n - 1 - screen); /* at least one squad stays for the front, whatever the numbers (else places past the last squad are read) */ if (keep > n - 1 - reserve - screen) { keep = 0; Array.Clear(_perLine); }
        var rest = n - keep - reserve - screen; var onFront = digging ? Math.Clamp((int)MathF.Ceiling(rest * _d.FrontShare), 1, rest) : rest; var onNext = rest - onFront; if (digging && onNext == 0 && reserve > 0) { reserve--; onNext = 1; }
        if (digging && onNext == 0 && onFront > 1) { onFront--; onNext = 1; }
        var k = 0; Array.Clear(_onLine);
        for (var j = 0; j < onFront; j++, k++) Line(_rank[k], AideRole.Front, front, j, onFront);
        for (var j = 0; j < onNext; j++, k++) Line(_rank[k], AideRole.Dig, s.Next, j, onNext);
        for (var j = 0; j < screen; j++, k++) Point(_rank[k], AideRole.Screen, Mid(s.Next) + dir * _d.ScreenAhead, s.Next, j);
        for (var j = 0; j < reserve; j++, k++) Point(_rank[k], AideRole.Reserve, Mid(front) - dir * _d.ReserveBack, front, j);
        for (var i = front - 1; i >= 0 && k < n; i--) for (var j = 0; j < _perLine[i] && k < n; j++, k++) Line(_rank[k], AideRole.Keep, i, j, _perLine[i]);
        for (; k < n; k++) Line(_rank[k], AideRole.Front, front, 0, 1);
        for (k = n; k < _sn; k++) InBunker(_rank[k], _bunkerAt[k]);
        Workers();
    }

    // ---- Bunkers (Build 4, item 13): it fills the bunkers the player built near the lines it holds, one lone squad each

    /// <summary>For each finished bunker of ours within commander.bunkerReach of a line it holds, one lone squad (never a band, never a vehicle) that may go in: the one it sent there before, else
    /// one already inside it, else the nearest. At least one squad always stays for the lines. The chosen go to the end of <see cref="_rank"/> (their bunker in <see cref="_bunkerAt"/>). How many.</summary>
    private int Bunkers(int count)
    {
        var most = count - 1; if (most <= 0 || _d.BunkerReach <= 0) return 0; Array.Clear(_picked, 0, count); var taken = 0;
        for (var b = 0; b < _bn && taken < most; b++)
        {
            ref var x = ref _bld[b]; if (x.Side != Side.Humans || x.Ruin || x.Built < 1 || (uint)x.Kind >= (uint)_isBunker.Length || !_isBunker[x.Kind] || !NearHeld(new Vector2(x.X, x.Z))) continue;
            var told = BunkerSum(x.Number); var best = -1; var bs = float.MaxValue;
            for (var k = 0; k < count; k++)
            {
                if (_picked[k]) continue; ref var g = ref _groups[_rank[k]]; if (g.Kind != GroupKind.Squad || g.Squads != 1) continue;
                var score = Vector2.Distance(new(g.X, g.Z), new(x.X, x.Z)); if (_s.Role[g.Number] == (byte)AideRole.Bunker && _s.Told[g.Number] == told) score -= 1000; else if (score < 15 && g.Doing == "In the bunker") score -= 500;
                if (score < bs && _eyes.CanEnter(g.Number, x.X, x.Z).Can) { bs = score; best = k; }
            }
            if (best < 0) continue; _picked[best] = true; _bunkerAt[best] = b; taken++;
        }
        if (taken == 0) return 0; var n = 0; for (var k = 0; k < count; k++) if (!_picked[k]) { _sort[n] = _rank[k]; _sortAt[n++] = -1; } for (var k = 0; k < count; k++) if (_picked[k]) { _sort[n] = _rank[k]; _sortAt[n++] = _bunkerAt[k]; }
        Array.Copy(_sort, _rank, count); Array.Copy(_sortAt, _bunkerAt, count); return taken;
    }

    /// <summary>Within commander.bunkerReach of a line it holds: the front; in Advance the rear lines it keeps; while fallen back, the line that broke too (a squad in a bunker there stays in while it stands).</summary>
    private bool NearHeld(Vector2 p)
    {
        var s = _s; if (_baseMode) return NearBase(p); if (Near(s.Front, p)) return true; if (s.Stage == (byte)AideStage.Fall && Near(s.Lost, p)) return true;
        if (s.Mode == 2) for (var i = s.Front - 1; i >= 0 && i >= s.Front - _d.KeepLines; i--) if (Dug(i) && s.State[i] != (byte)AideLine.Left && Near(i, p)) return true;
        return false;
    }

    private bool Near(int i, Vector2 p)
    {
        if ((uint)i >= (uint)_s.LineN) return false; var a = A(i); var ab = B(i) - a; var t = Math.Clamp(Vector2.Dot(p - a, ab) / MathF.Max(1, ab.LengthSquared()), 0, 1); return Vector2.DistanceSquared(p, a + ab * t) <= _d.BunkerReach * _d.BunkerReach;
    }

    private static int BunkerSum(int number) => Sum(AideRole.Bunker, 0, 0, 0, 0) ^ s_building(number);

    /// <summary>The squad goes into bunker b (its place in _bld) by the very order a player gives (Move, What 2), told only when that changes or it has strayed.</summary>
    private void InBunker(int gi, int b)
    {
        if (b < 0) return; ref var g = ref _groups[gi]; ref var x = ref _bld[b]; var told = BunkerSum(x.Number); if (!Due(g, told, new(x.X, x.Z))) return;
        Tell(g.Number, AideRole.Bunker, told, new Told(OrderKind.Move, g.Number, x.X, x.Z, What: 2));
    }

    /// <summary>A squad on its share of line i (place j of many), told only when that changes or it has strayed.</summary>
    private void Line(int gi, AideRole role, int i, int j, int many)
    {
        ref var g = ref _groups[gi]; var a = A(i); var ab = B(i) - a; Vector2 p0 = a + ab * (j / (float)many), p1 = a + ab * ((j + 1) / (float)many);
        var told = Sticky(g.Number, Sum(role, i, j, many, Dug(i) ? 1 : 0)); var mid = (p0 + p1) / 2; if (!Due(g, told, mid)) return;
        Tell(g.Number, role, told, new Told(OrderKind.Move, g.Number, p0.X, p0.Y, p1.X, p1.Y, What: 1));
    }

    private void Point(int gi, AideRole role, Vector2 p, int i, int j)
    {
        ref var g = ref _groups[gi]; var told = Sum(role, i, j, 1, 0); if (!Due(g, told, p)) return; Tell(g.Number, role, told, new Told(OrderKind.Move, g.Number, p.X, p.Y));
    }

    private static int Sum(AideRole role, int i, int j, int many, int dug) => (int)role | (i & 255) << 4 | (j & 63) << 12 | (many & 63) << 18 | dug << 24;

    /// <summary>Item 30, sticky posts: a squad keeps what it was told while its role, line and dug mark are the same and the squads on that line changed by one or less (one taken back,
    /// one fallen): it isn't moved along the line for that. It is told again only if it strayed (<see cref="Due"/>).</summary>
    private int Sticky(int group, int told)
    {
        var was = _s.Told[group]; if (was == 0 || (was & 0xFFF) != (told & 0xFFF) || (was >> 24 & 1) != (told >> 24 & 1)) return told;
        var dm = Math.Abs((was >> 18 & 63) - (told >> 18 & 63)); return dm <= 1 ? was : told;
    }

    /// <summary>A new plan for this squad, or it has stood 60 m and more from its place for 45 s.</summary>
    private bool Due(in GroupInfo g, int told, Vector2 at) => _s.Told[g.Number] != told || _tick - _s.ToldAt[g.Number] > 45 * ISimView.TicksPerSecond && Vector2.DistanceSquared(new(g.X, g.Z), at) > 60 * 60;

    private void Tell(int group, AideRole role, int told, in Told o) { if ((uint)group < (uint)_s.BackUntil.Length && _tick < _s.BackUntil[group]) return; /* v0.3.1 (plan 05 H5): a squad that fell back by itself is left there a while */ _s.Role[group] = (byte)role; _s.Told[group] = told; _s.ToldAt[group] = _tick; _hand(KeyMove + group, o); }

    /// <summary>Engineers dig its outlines (the next line first) and nothing else; Ploughs only its rear lines. With nothing to dig they wait behind the rearmost line it holds.</summary>
    private void Workers()
    {
        var s = _s; var front = s.Front; var dir = Dir(Mid(front)); var rear = front; for (var i = front - 1; i >= 0 && i >= front - _d.KeepLines; i--) if (Dug(i) && s.State[i] != (byte)AideLine.Left) rear = i;
        var park = Mid(rear) - dir * (_d.ReserveBack + 20); var work = -1;
        if (s.Next >= 0 && !Dug(s.Next) && s.Building[s.Next] >= 0) work = s.Next; else if (!Dug(front) && s.Building[front] >= 0) work = front; else for (var i = 0; i < s.LineN && work < 0; i++) if (!Dug(i) && s.State[i] != (byte)AideLine.Left && s.Building[i] >= 0) work = i;
        var rearWork = -1; for (var i = 0; i < s.LineN && rearWork < 0; i++) if (i != front && i != s.Next && !Dug(i) && s.State[i] != (byte)AideLine.Left && s.Building[i] >= 0) rearWork = i;
        if (work < 0 && rearWork < 0 && _s.WorkN > 0) { BaseWorkers(); return; } // nothing of its own to dig out there: they dig the base line the garrison holds (Build 5)
        for (var k = 0; k < _en; k++) Worker(_engineers[k], work, park, k);
        for (var k = 0; k < _pn; k++) Worker(_ploughs[k], rearWork, park, k);
    }

    private void Worker(int gi, int line, Vector2 park, int j)
    {
        ref var g = ref _groups[gi]; if (line >= 0) { var told = Sum(AideRole.Work, line, 0, 1, 0) ^ s_building(_s.Building[line]); if (!Due(g, told, new(g.X, g.Z))) return; _s.Role[g.Number] = (byte)AideRole.Work; _s.Told[g.Number] = told; _s.ToldAt[g.Number] = _tick; _hand(KeyWork + g.Number, new Told(OrderKind.Mend, g.Number, What: _s.Building[line])); return; }
        var p = park + new Vector2(j % 4 * 8 - 12, 0); var t = Sum(AideRole.Park, _s.Front, j, 1, 0); if (!Due(g, t, p)) return; Tell(g.Number, AideRole.Park, t, new Told(OrderKind.Move, g.Number, p.X, p.Y));
    }
    private static int s_building(int number) => number << 25;
    /// <summary>v0.1.1: how far a supply depot serves (war.json depot reach), the reach in which rounds count for the next line.</summary>
    private float DepotReach() { var kinds = _eyes.BuildingKinds; var r = 0f; for (var i = 0; i < kinds.Count; i++) if (kinds[i].Does == Purpose.Depot) r = MathF.Max(r, kinds[i].Reach); return r > 0 ? r : 250; }

    // ---- What it says: one sentence, made once for every line number, so a look allocates nothing.

    private const int WhyGather = 1, WhyMan = 2, WhyHoldDefend = 3, WhyQuiet = 4, WhyAmmo = 5, WhyDepot = 6, WhyRounds = 7, WhyDig = 8, WhyAttack = 9, WhyFall = 10, WhyStopGoal = 11, WhyStopFew = 12, WhyStopRoom = 13, WhyNoGround = 14;
    /// <summary>Build 5 (item 15): what it says at the base, a side named by the compass (players read "base line", never "ring": the Ring formation keeps that word).</summary>
    private const int WhyBaseDig = 15, WhyBaseDigHive = 16, WhyBaseDepth = 17, WhyBaseMan = 18, WhyBaseHold = 19, WhyBaseAttack = 20, WhyBaseBroke = 21, WhyBaseCounter = 22, WhyBaseNoFit = 23, WhyBaseFlood = 24, WhyBaseField = 25, WhyBaseDigFirst = 26, WhyBaseFirst = 15;
    private static int Code(int why, int line) => why * 64 + Math.Clamp(line, 0, AideState.Lines - 1);

    private static readonly string[] WhyFormats =
    [
        "", "Digging in at {0}", "Manning {0}", "Holding {0}", "Holding {0}. Waiting for a quiet while", "Holding {0}. Waiting for ammunition at the front",
        "Holding {0}. Waiting for a supply depot near the next line", "Holding {0}. Waiting for ammo near the next line", "Digging {0}", "Under attack: holding {0}",
        "{0} broke: holding the line behind it", "Stopped near the goal: holding {0}", "Stopped, too few squads: holding {0}", "Stopped, too many buildings: holding {0}", "Waiting for ground that takes a line",
        "Base: digging the base line, the {0} side first (bugs seen there)", "Base: digging the base line, the {0} side first (the Hive lies that way)", "Base: digging the base line in depth",
        "Base: manning the base line", "Base: holding the base line", "Base: under attack on the {0} side", "Base: the {0} side broke: holding the support line", "Base: the reserve goes to the {0} side",
        "Base: the base line won't fit at the {0} side", "Base: the {0} side is flooded: digging a new one a little further out", "Base: one of our buildings stands in the field of fire on the {0} side", "Base: digging the base line, the {0} side first",
    ];
    /// <summary>The 16 points of the compass, north (+Z) first, turning east (+X).</summary>
    internal static readonly string[] Compass = ["north", "north-north-east", "north-east", "east-north-east", "east", "east-south-east", "south-east", "south-south-east", "south", "south-south-west", "south-west", "west-south-west", "west", "west-north-west", "north-west", "north-north-west"];
    private static readonly string[] Whys = MakeWhys();
    private static string[] MakeWhys() { var a = new string[WhyFormats.Length * 64]; for (var w = 0; w < WhyFormats.Length; w++) for (var l = 0; l < 64; l++) a[w * 64 + l] = string.Format(WhyFormats[w], w >= WhyBaseFirst ? Compass[l % Compass.Length] : "L" + l); return a; }

    /// <summary>The sentence for a code kept in <see cref="AideState.Why"/>.</summary>
    public static string WhyText(int code) => (uint)code < (uint)Whys.Length ? Whys[code] : "";
}
