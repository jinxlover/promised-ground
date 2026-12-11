using System.Numerics;

namespace Dirtside.Sim.Battle;

/// <summary>v0.1.2 (rooms W4, plan B17 2.1): one building's rooms as the rules use them, made once per rooms file (RoomFile) and shared by every building of that model.
/// Slots are numbered across the whole building (First[r] .. First[r + 1] - 1 are room r's); Link[a * 32 + b] says how a and b are joined (a doorway's index, 1000 + a stair's, -1 none);
/// Next is the next room on the way (RoomFile.NextHop); Sees[r] the rooms seen from r through a doorway (and r itself). Model frame: X right, Z out of the front, turned by the building's yaw.</summary>
internal sealed class RoomPlan
{
    [Save.Made("read from the rooms files once")] private static readonly Dictionary<string, RoomPlan?> Made = [];
    public const int StairLink = 1000;
    public readonly RoomFile F; public readonly string Name; public readonly int N, Slots, Floors, HeartRoom;
    public readonly byte[] Next; public readonly short[] Link; public readonly uint[] Sees; public readonly int[] First;
    public readonly Vector2[] Spot; public readonly float[] SpotYaw; public readonly byte[] SpotKind, SpotRoom; public readonly short[] SpotWindow;
    public readonly float[] FloorY; public readonly int[] FloorOf; public readonly Vector2[] Mid;
    /// <summary>Doorways to the outside and the point just outside each (model frame).</summary>
    public readonly int[] Outer; public readonly Vector2[] OuterOut;
    /// <summary>Windows: where (x, sill height above the building's foot, z), the way out (unit), half the arc (radians), the slot a man stands in.</summary>
    public readonly Vector3[] WinAt; public readonly Vector2[] WinOut; public readonly float[] WinHalf; public readonly int[] WinSlot;
    public readonly uint Nursery, Ground, Top, Guards, Rest; public readonly float Radius, Height;

    public const byte Corner = 0, Door = 1, Window = 2, Egg = 3;

    public static RoomPlan? Of(string name)
    {
        lock (Made) { if (Made.TryGetValue(name, out var p)) return p; var f = RoomFile.Of(name); p = f is null || f.Problems().Count > 0 ? null : new RoomPlan(name, f); Made[name] = p; return p; }
    }

    private RoomPlan(string name, RoomFile f)
    {
        F = f; Name = name; N = f.Rooms.Length; Floors = Math.Max(1, f.Floors.Length); Next = f.NextHop(); Link = new short[RoomFile.MostRooms * RoomFile.MostRooms]; Array.Fill(Link, (short)-1);
        Sees = new uint[N]; First = new int[N + 1]; FloorY = new float[N]; FloorOf = new int[N]; Mid = new Vector2[N]; HeartRoom = f.Heart?.Room ?? -1;
        for (var r = 0; r < N; r++) { Sees[r] = 1u << r; First[r + 1] = First[r] + f.Rooms[r].Slots.Length; FloorY[r] = f.Rooms[r].At[1]; FloorOf[r] = f.Rooms[r].Floor; Mid[r] = new(f.Rooms[r].At[0], f.Rooms[r].At[2]); }
        for (var d = 0; d < f.Doors.Length; d++) { var o = f.Doors[d]; if (o.B < 0) continue; Link[o.A * 32 + o.B] = Link[o.B * 32 + o.A] = (short)d; Sees[o.A] |= 1u << o.B; Sees[o.B] |= 1u << o.A; }
        for (var s = 0; s < f.Stairs.Length; s++) { var o = f.Stairs[s]; Link[o.A * 32 + o.B] = Link[o.B * 32 + o.A] = (short)(StairLink + s); }
        Slots = First[N]; Spot = new Vector2[Slots]; SpotYaw = new float[Slots]; SpotKind = new byte[Slots]; SpotRoom = new byte[Slots]; SpotWindow = new short[Slots]; Array.Fill(SpotWindow, (short)-1);
        var top = 0; foreach (var r in f.Rooms) top = Math.Max(top, r.Floor);
        float far = 0, high = 0;
        for (var r = 0; r < N; r++)
        {
            var room = f.Rooms[r]; for (var k = 0; k < room.Slots.Length; k++) { var sl = room.Slots[k]; var g = First[r] + k; Spot[g] = new(sl.At[0], sl.At[2]); SpotYaw[g] = sl.Yaw; SpotRoom[g] = (byte)r; SpotKind[g] = sl.Kind switch { "door" => Door, "window" => Window, "egg" => Egg, _ => Corner }; }
            foreach (var p in room.Outline) far = MathF.Max(far, MathF.Sqrt(p[0] * p[0] + p[1] * p[1])); high = MathF.Max(high, FloorY[r] + 3.6f);
            var bit = 1u << r; if (room.Floor == 0) Ground |= bit; if (room.Floor == top) Top |= bit; if (room.Kind == "nursery") Nursery |= bit; if (room.Kind == "guard") Guards |= bit; if (room.Kind is "rest" or "store" or "larder" or "hall") Rest |= bit;
        }
        Radius = MathF.Max(far, 1); Height = high;
        var outer = new List<int>(); foreach (var (o, d) in f.Doors.Select((o, d) => (o, d))) if (o.B < 0) outer.Add(d); Outer = [.. outer]; OuterOut = new Vector2[Outer.Length];
        for (var k = 0; k < Outer.Length; k++) { var o = f.Doors[Outer[k]]; var at = new Vector2(o.At[0], o.At[2]); var from = Mid[o.A]; var way = at - from; if (way.LengthSquared() < 1e-4f) way = at; if (way.LengthSquared() < 1e-4f) way = Vector2.UnitY; OuterOut[k] = at + Vector2.Normalize(way) * 1.6f; }
        var nw = f.Windows.Length; WinAt = new Vector3[nw]; WinOut = new Vector2[nw]; WinHalf = new float[nw]; WinSlot = new int[nw];
        for (var w = 0; w < nw; w++)
        {
            var o = f.Windows[w]; var room = f.Rooms[o.Room]; WinAt[w] = new(o.At[0], room.At[1] + o.Sill, o.At[2]); var way = new Vector2(o.Out[0], o.Out[1]); WinOut[w] = way.LengthSquared() > 1e-6f ? Vector2.Normalize(way) : Vector2.UnitY;
            WinHalf[w] = Math.Clamp(o.Arc, 5, 170) * MathF.PI / 180; WinSlot[w] = First[o.Room] + Math.Clamp(o.Slot, 0, room.Slots.Length - 1); if (SpotWindow[WinSlot[w]] < 0) SpotWindow[WinSlot[w]] = (short)w;
        }
    }

    /// <summary>A doorway of the plan or -1 for a stair; the stair index when a stair, else -1.</summary>
    public int DoorOf(int a, int b) { var l = Link[a * 32 + b]; return l is >= 0 and < StairLink ? l : -1; }
    public int StairOf(int a, int b) { var l = Link[a * 32 + b]; return l >= StairLink ? l - StairLink : -1; }
}

/// <summary>v0.1.2 (rooms W4, B17 2.2): what is going on inside one building with rooms. Bits are rooms (bit r: room r). Occ holds the body in each slot (-1 free: two never share one);
/// In lists everybody inside (a slot each, so never more than the slots); Resin: by doorway, the tick until which Glue holds it shut. Breach*: a wall blown open into that room (model frame);
/// Heart: the Hive's heart's health (-1: none). Saved with the war.</summary>
internal sealed class RoomsNow
{
    public int Number, Slot; public string File = ""; public uint Cleared, Breach, Fallen, EggsGone, BugsIn, OursIn, Seen; public bool Stirred, Collapsed, Listed;
    public int[] Occ = [], In = [], Resin = []; public int InN; public readonly float[] BreachX = new float[32], BreachZ = new float[32]; public readonly int[] BreachAt = new int[32];
    public float Heart = -1, Foot; public int HeartHit, PourAt, StirredAt, Ours, Gnawed;
    /// <summary>Rooms a Flame bug inside burns this tick (bits; gathered from the bugs' threads, taken by the one thread).</summary>
    public int FlameAsk;
    [Save.Made("looked up again from File")] public RoomPlan? Plan;
}

// The rules of rooms (owner: rooms W4). One thread (StepRooms, from StepGarrison) decides who goes in, who comes out, what is cleared and seen; each body inside steps itself
// (RoomMan from Garrisoned, RoomBug from Bug: many threads, each writing only himself and deeds). Inside, nobody is in the table of neighbours: men and bugs meet through the
// building's own list (In), see only their room and rooms through a doorway, and walk straight lines from slot to doorway to slot. Clearing and holding: BattleSim.War.Clear.cs.
public sealed partial class BattleSim
{
    /// <summary>By building place: its rooms now, made when somebody first goes in (or a Warren is placed); null: none yet or no rooms.</summary>
    private RoomsNow?[] _rooms = new RoomsNow?[WarState.Most];
    /// <summary>Building places with somebody inside or climbing at them, stepped every tick; _busyN of them.</summary>
    private int[] _busy = new int[WarState.Most]; private int _busyN;
    /// <summary>By body: the building place + 1 he is inside (0: none); his floor's height above the building's foot; a stair he is on (stair + 1, way, stage); where he goes when leaving.</summary>
    private int[] _rmAt = [], _rmWay = [], _rmGo = [], _rmAim = []; private float[] _rmY = [];
    /// <summary>By body: a climb up a wall: the tick it began and ends, the height it climbs to, and building place + 1 and window (packed).</summary>
    private int[] _clFrom = [], _clTo = [], _clWin = []; private float[] _clUp = [];
    /// <summary>Bodies climbing now.</summary>
    private int[] _climbing = new int[512]; private int _climbingN;
    /// <summary>By nest: its bugs stay inside and never pour out (the Hive's guards).</summary>
    private bool[] _keeper = [];
    [Save.Made("a number found again from the bodies' list")] private int _guardKind = -2;

    private BattleData.StacksData St => _d.Stacks;

    // ---- Plans and state

    /// <summary>The rooms file of a building: its kind's (a Warren: one of two by its number). Null: no rooms.</summary>
    private RoomPlan? PlanOf(Structure s)
    {
        if ((uint)s.Slot >= (uint)_planNum.Length) return RoomPlan.Of(RoomFile.FileOf(KindOf(s).Name, s.Number)); if (_planNum[s.Slot] == s.Number + 1) return _planOf[s.Slot];
        var p = RoomPlan.Of(RoomFile.FileOf(KindOf(s).Name, s.Number)); _planOf[s.Slot] = p; _planNum[s.Slot] = s.Number + 1; return p; // once per building: the name is made only here
    }
    [Save.Made("looked up again from the building's kind")] private readonly RoomPlan?[] _planOf = new RoomPlan?[WarState.Most];
    [Save.Made("the building each plan above was looked up for")] private readonly int[] _planNum = new int[WarState.Most];

    /// <summary>For the window (BuildingNow): who secured it, rooms cleared of its rooms standing, its floors, the eggs broken, the flag, our men inside.</summary>
    internal BuildingNow RoomsView(BuildingNow v, Structure s)
    {
        if (_w is null || KindOf(s).Does is Purpose.Bunker or Purpose.Hospital || PlanOf(s) is not { } p) return v; var rn = (uint)s.Slot < (uint)_rooms.Length && _rooms[s.Slot] is { } r && r.Number == s.Number ? r : null;
        var fallen = rn?.Fallen ?? 0; var cleared = s.Side == Side.Humans && rn is null ? AllRooms(p) : rn?.Cleared ?? 0;
        return v with { Secured = s.SecuredBy, RoomsCleared = System.Numerics.BitOperations.PopCount(cleared & ~fallen), RoomsAll = p.N - System.Numerics.BitOperations.PopCount(fallen), Floors = p.Floors, EggsGone = rn?.EggsGone ?? 0, Flag = s.SecuredBy >= 0 && s.Side == Side.Bugs, Inside = rn?.Ours ?? v.Inside };
    }
    private static RoomPlan? PlanOf(RoomsNow rn) => rn.Plan ??= RoomPlan.Of(rn.File);
    /// <summary>A building one may go into room by room: it stands and has a rooms file (bunkers and hospitals keep their ports and beds).</summary>
    private bool HasRooms(Structure s) => s.Stands && KindOf(s).Does is not (Purpose.Bunker or Purpose.Hospital) && PlanOf(s) is not null;

    /// <summary>Its rooms now, made the first time (one thread).</summary>
    private RoomsNow? RoomsOf(Structure s)
    {
        if ((uint)s.Slot >= (uint)_rooms.Length) return null; var rn = _rooms[s.Slot]; if (rn is not null && rn.Number == s.Number) return rn; var p = PlanOf(s); if (p is null) return null;
        rn = new RoomsNow { Number = s.Number, Slot = s.Slot, File = p.Name, Plan = p, Occ = new int[p.Slots], In = new int[p.Slots], Resin = new int[p.F.Doors.Length], Foot = _g.Walk(s.X, s.Z) };
        Array.Fill(rn.Occ, -1); if (s.Side == Side.Humans) rn.Cleared = AllRooms(p); if (p.HeartRoom >= 0 && s == _w!.Hive) rn.Heart = MathF.Max(1, St.HeartHealth); _rooms[s.Slot] = rn; return rn;
    }

    private static uint AllRooms(RoomPlan p) => p.N >= 32 ? uint.MaxValue : (1u << p.N) - 1;
    private void SizeRooms() { var n = _b.Length; if (_rmAt.Length == n) return; Array.Resize(ref _rmAt, n); Array.Resize(ref _rmWay, n); Array.Resize(ref _rmGo, n); Array.Resize(ref _rmY, n); Array.Resize(ref _rmAim, n); Array.Resize(ref _clFrom, n); Array.Resize(ref _clTo, n); Array.Resize(ref _clWin, n); Array.Resize(ref _clUp, n); }
    private void Busy(RoomsNow rn) { if (rn.Listed || _busyN >= _busy.Length) return; rn.Listed = true; _busy[_busyN++] = rn.Slot; }
    private int GuardKind => _guardKind != -2 ? _guardKind : _guardKind = Array.FindIndex(_d.Kinds, k => k.Name == "bug_guard");
    private bool Keeper(int house) => (uint)house < (uint)_keeper.Length && _keeper[house];

    // ---- Model frame and world

    private static Vector2 World(Structure s, float x, float z) { var (n, c) = MathF.SinCos(s.Yaw); return new(s.X + x * c + z * n, s.Z - x * n + z * c); }
    private static Vector2 Model(Structure s, float wx, float wz) { var (n, c) = MathF.SinCos(s.Yaw); float dx = wx - s.X, dz = wz - s.Z; return new(dx * c - dz * n, dx * n + dz * c); }
    /// <summary>The point just outside a way out: an outer doorway (k below the plan's Outer count) or a breach (32 + room).</summary>
    private Vector2 ExitOut(Structure s, RoomPlan p, RoomsNow rn, int k)
    {
        if (k < 32) return World(s, p.OuterOut[k].X, p.OuterOut[k].Y); var r = k - 32; var at = new Vector2(rn.BreachX[r], rn.BreachZ[r]); var way = at - p.Mid[r]; if (way.LengthSquared() < 1e-4f) way = at; return World(s, at.X + (way.LengthSquared() > 1e-6f ? Vector2.Normalize(way).X : 0) * 1.6f, at.Y + (way.LengthSquared() > 1e-6f ? Vector2.Normalize(way).Y : 0) * 1.6f);
    }
    /// <summary>The point just inside a way out (model frame) and the room it opens into.</summary>
    private static Vector2 ExitIn(RoomPlan p, RoomsNow rn, int k, out int room)
    {
        if (k < 32) { var d = p.F.Doors[p.Outer[k]]; room = d.A; return new(d.At[0], d.At[2]); } room = k - 32; return new(rn.BreachX[room], rn.BreachZ[room]);
    }
    /// <summary>Ways in and out now: the outer doorways (0..Outer-1), then every breached room (32 + room).</summary>
    private static int Exits(RoomPlan p, RoomsNow rn, Span<int> into)
    {
        var n = 0; for (var k = 0; k < p.Outer.Length && n < into.Length; k++) if ((rn.Fallen & 1u << p.F.Doors[p.Outer[k]].A) == 0) into[n++] = k;
        for (var r = 0; r < p.N && n < into.Length; r++) if ((rn.Breach & ~rn.Fallen & 1u << r) != 0) into[n++] = 32 + r; return n;
    }
    /// <summary>The way out nearest to a world point.</summary>
    private int NearestExit(Structure s, RoomPlan p, RoomsNow rn, float x, float z)
    {
        Span<int> e = stackalloc int[64]; var n = Exits(p, rn, e); var best = -1; var bd = float.MaxValue; for (var k = 0; k < n; k++) { var o = ExitOut(s, p, rn, e[k]); var d = (o.X - x) * (o.X - x) + (o.Y - z) * (o.Y - z); if (d < bd) { bd = d; best = e[k]; } } return best;
    }

    // ---- In and out (one thread)

    /// <summary>He steps in through a way in to his slot (he walks there from the doorway): in a room, out of the open.</summary>
    private void GoInRoom(int i, Structure s, RoomsNow rn, int exit, int slot)
    {
        SizeRooms(); var p = PlanOf(rn)!; ref var b = ref _b[i]; var at = ExitIn(p, rn, exit, out var room); if ((uint)slot >= (uint)p.Slots || rn.Occ[slot] >= 0 && rn.Occ[slot] != i || rn.InN >= rn.In.Length) return;
        if (b.Carries >= 0) Put(i); rn.Occ[slot] = i; rn.In[rn.InN++] = i; b.Port = slot; b.Within = s.Number; b.Where = WhereIs.Room; b.Room = room + 1; b.FloorX = at.X; b.FloorZ = at.Y; var w = World(s, at.X, at.Y); b.X = b.LastX = w.X; b.Z = b.LastZ = w.Y;
        b.VX = b.VZ = 0; b.InTrench = false; b.Node = -1; b.Climb = 0; b.Up = false; b.Riding = false; b.Target = b.Threat = -1; b.SinceMoved = b.Held = b.Stuck = 0; b.WayAt = 0; b.Air = 0; b.VY = 0;
        _rmAt[i] = s.Slot + 1; _rmY[i] = p.FloorY[room]; _rmWay[i] = 0; _rmGo[i] = -1; _s[i].Inside = true; Busy(rn);
        if (b.Side == Side.Humans) { b.Cool = MathF.Max(b.Cool, WeaponOf(b).AimIn); b.Act = Act.EnterRoom; b.ActTime = 0; b.Job = BodyJob.Clearing; } // the weapon comes up as he crosses (aimIn)
    }

    /// <summary>A body is put down in a slot where it lies, already inside (residents, guards, a bug that climbed in). False: the slot is taken.</summary>
    private bool PutInRoom(int i, Structure s, RoomsNow rn, int slot)
    {
        SizeRooms(); var p = PlanOf(rn)!; if ((uint)slot >= (uint)p.Slots || rn.Occ[slot] >= 0 || rn.InN >= rn.In.Length) return false; ref var b = ref _b[i]; var room = p.SpotRoom[slot]; var at = p.Spot[slot];
        rn.Occ[slot] = i; rn.In[rn.InN++] = i; b.Port = slot; b.Within = s.Number; b.Where = WhereIs.Room; b.Room = room + 1; b.FloorX = at.X; b.FloorZ = at.Y; var w = World(s, at.X, at.Y); b.X = b.LastX = w.X; b.Z = b.LastZ = w.Y;
        b.Yaw = b.AimYaw = p.SpotYaw[slot] + s.Yaw; b.VX = b.VZ = 0; b.InTrench = false; b.Node = -1; b.Riding = false; b.Air = 0; b.VY = 0; _rmAt[i] = s.Slot + 1; _rmY[i] = p.FloorY[room]; _rmWay[i] = 0; _rmGo[i] = -1; _s[i].Inside = true; Busy(rn); return true;
    }

    /// <summary>He is out at a world point, in the open again; his slot is free.</summary>
    private void OutOfRoom(int i, float x, float z)
    {
        ref var b = ref _b[i]; var at = _rmAt.Length > i ? _rmAt[i] - 1 : -1; if ((uint)at < (uint)_rooms.Length && _rooms[at] is { } rn && (uint)b.Port < (uint)rn.Occ.Length && rn.Occ[b.Port] == i) rn.Occ[b.Port] = -1;
        b.Within = -1; b.Port = -1; b.Where = 0; b.Room = 0; b.FloorX = b.FloorZ = 0; if (i < _rmAt.Length) { _rmAt[i] = 0; _rmWay[i] = 0; _rmGo[i] = -1; _rmY[i] = 0; } LayAt(ref b, x, z); _s[i].Inside = false;
        if (b.Act is Act.Stack or Act.EnterRoom or Act.WindowAim or Act.Ramp) Do(ref b, Act.Idle); if (b.Job is BodyJob.Clearing or BodyJob.HoldingWindow) b.Job = BodyJob.None;
    }

    /// <summary>Everyone inside a building that falls is put out round it, stunned and shaken; men above the ground floor are hurt by the fall. Nobody is left inside a ruin.</summary>
    private void EvictRooms(Structure s)
    {
        if ((uint)s.Slot >= (uint)_rooms.Length || _rooms[s.Slot] is not { } rn || rn.Number != s.Number) return; var p = PlanOf(rn); SizeRooms();
        for (var k = 0; k < rn.InN; k++)
        {
            var i = rn.In[k]; if ((uint)i >= (uint)_b.Length) continue; ref var b = ref _b[i]; if (b.Within != s.Number || b.Where != WhereIs.Room) continue; var high = i < _rmY.Length ? _rmY[i] : 0;
            var a = k * 2.39996f; var r = (p?.Radius ?? 6) + 1.5f + k % 5 * 0.9f; OutOfRoom(i, s.X + MathF.Cos(a) * r, s.Z + MathF.Sin(a) * r); if (!b.Alive || b.Gone) continue;
            if (b.Side == Side.Humans) { b.Climb = MathF.Max(b.Climb, 1); if (!b.Down) Do(ref b, Act.Idle); HurtPerson(i, b.Full * b.Dice.Range(0.05f, 0.3f) + (high > 1 ? St.CollapseHurt : 0), new Vector3(0, 2, 0), 0.1f, 0, _d.People.DownBlast, 0, LossCause.Collapse); }
            else if (high > 1) { b.Hp -= St.CollapseHurt; if (b.Hp <= 0) Kill(i, new Vector3(0, 2, 0), 0.2f, 0); }
        }
        rn.InN = 0; Array.Fill(rn.Occ, -1); rn.OursIn = rn.BugsIn = 0; rn.Ours = 0; s.SecuredBy = -1;
        for (var k = 0; k < Infantry; k++) { var q = _squads[k]; if (q.Enter != s.Number) continue; q.Enter = -1; if (q.I < _enterSlot.Length) _enterSlot[q.I] = -1; Unwalk(q); ClearReset(q.I); }
        for (var c = 0; c < _climbingN; c++) { var i = _climbing[c]; if ((_clWin[i] >> 8) - 1 == s.Slot) { ref var b = ref _b[i]; if (b.Act == Act.Climb) Do(ref b, Act.Idle); _clWin[i] = 0; } }
        _w!.CoverVersion++;
    }

    // ---- Every tick, one thread: who is inside each busy building, eggs, resin, residents pouring out, collapse, climbs (from StepGarrison)

    private void StepRooms()
    {
        var w = _w!; SizeRooms(); var second = _tick % ISimView.TicksPerSecond == 7; var keep = 0;
        for (var k = 0; k < _busyN; k++)
        {
            var slot = _busy[k]; var rn = (uint)slot < (uint)_rooms.Length ? _rooms[slot] : null; if (rn is null || (uint)slot >= (uint)w.Buildings.Count || w.Buildings[slot].Number != rn.Number) { if (rn is not null) rn.Listed = false; continue; }
            var s = w.Buildings[slot]; if (s.Ruin) { EvictRooms(s); rn.Listed = false; continue; } var p = PlanOf(rn); if (p is null) { rn.Listed = false; continue; }
            Upkeep(s, rn, p, second); if (rn.InN > 0 || ToldIn(s.Number) || rn.Heart >= 0 && rn.HeartHit != 0) _busy[keep++] = slot; else rn.Listed = false;
        }
        _busyN = keep; StepClimbs(); if (second) { Infest(); Collapses(); }
    }

    /// <summary>A squad is told into this building.</summary>
    private bool ToldIn(int number) { for (var k = 0; k < Infantry; k++) if (_squads[k].Enter == number) return true; return false; }

    /// <summary>One busy building, every tick: the list kept to those inside, which rooms hold bugs and ours, what our men see, the dead out of their slots; once a second eggs,
    /// resin, gnawing and sealing; residents of a woken colony pour out while none of ours is inside.</summary>
    private void Upkeep(Structure s, RoomsNow rn, RoomPlan p, bool second)
    {
        uint bugs = 0, ours = 0; var n = 0; var men = 0; var ourSide = s.Side == Side.Humans;
        for (var k = 0; k < rn.InN; k++)
        {
            var i = rn.In[k]; if ((uint)i >= (uint)_b.Length) continue; ref var b = ref _b[i]; if (b.Within != s.Number || b.Where != WhereIs.Room) { if ((uint)b.Port < (uint)rn.Occ.Length && rn.Occ[b.Port] == i && b.Where != WhereIs.Room) rn.Occ[b.Port] = -1; continue; }
            if (b.Gone) { if ((uint)b.Port < (uint)rn.Occ.Length && rn.Occ[b.Port] == i) rn.Occ[b.Port] = -1; continue; }
            rn.In[n++] = i; if (b.Act == Act.Dead) { if ((uint)b.Port < (uint)rn.Occ.Length && rn.Occ[b.Port] == i) rn.Occ[b.Port] = -1; continue; } // the dead lie where they fell, out of their slots
            var bit = b.Room is > 0 and <= 32 ? 1u << (b.Room - 1) : 0;
            if (b.Side == Side.Bugs) bugs |= bit; else { ours |= bit; if (b.Able) men++; if ((uint)b.Group < (uint)Infantry && _squads[b.Group].Enter != s.Number && _rmGo[i] > -2) { var o = ExitOut(s, p, rn, NearestExit(s, p, rn, b.X, b.Z) is var e and >= 0 ? e : 0); OutOfRoom(i, o.X, o.Y); n--; } } // a man whose squad no longer goes in: out at once
        }
        rn.InN = n; rn.BugsIn = bugs; rn.OursIn = ours; rn.Ours = men; s.Held = men; rn.Cleared &= ~bugs; if (bugs != 0 && s.SecuredBy >= 0 && !ourSide) { s.SecuredBy = -1; s.Version++; }
        uint seen = 0; for (var r = 0; r < p.N; r++) if ((ours & 1u << r) != 0) seen |= p.Sees[r]; rn.Seen = seen | rn.Breach;
        if (ours != 0 && !rn.Stirred) { rn.Stirred = true; rn.StirredAt = _tick; } else if (ours == 0 && rn.Stirred && _tick - rn.StirredAt > 30 * ISimView.TicksPerSecond) rn.Stirred = false; if (ours != 0) rn.StirredAt = _tick;
        if (rn.HeartHit != 0) { var hit = Interlocked.Exchange(ref rn.HeartHit, 0) * 0.1f; HeartHurt(s, rn, hit); }
        if (rn.FlameAsk != 0) RoomBurn(s, rn, p, (uint)Interlocked.Exchange(ref rn.FlameAsk, 0));
        if (!rn.Stirred) Pour(s, rn, p);
        if (!second) return;
        Eggs(s, rn, p); if (!ourSide && rn.Breach != 0 && ours == 0) Seal(s, rn, p); if (ourSide && bugs != 0) Gnaw(s, rn, p); if (rn.Stirred && bugs != 0 && ours != 0) GlueDoors(rn, p);
    }

    /// <summary>Our men in a room with eggs and young and no living bug: one breaks a clutch a second (shown, never said).</summary>
    private void Eggs(Structure s, RoomsNow rn, RoomPlan p)
    {
        if (p.F.Eggs.Length == 0 || (rn.OursIn & p.Nursery & ~rn.BugsIn) == 0) return; var each = Math.Max(1, (int)(St.EggEach * ISimView.TicksPerSecond));
        foreach (var e in p.F.Eggs)
        {
            var bit = 1u << e.Bit; if ((rn.EggsGone & bit) != 0 || (rn.OursIn & ~rn.BugsIn & 1u << e.Room) == 0) continue; if (_tick % each > ISimView.TicksPerSecond) return;
            var took = false; TakeYoung(s, rn, p, e, ref took); if (took) return; // v0.3.5 (contract; v035-raid, C17): a man of a squad told Take alive takes the young instead (BattleSim.V035.cs)
            for (var k = 0; k < rn.InN; k++) { var i = rn.In[k]; ref var b = ref _b[i]; if (b.Side != Side.Humans || !b.Able || b.Room - 1 != e.Room) continue; b.Act = Act.Strike; b.ActTime = 0; var w = World(s, e.At[0], e.At[2]); b.Yaw = b.AimYaw = MathF.Atan2(w.X - b.X, w.Y - b.Z); rn.EggsGone |= bit; s.Version++; _h.Add(new Happening(HappeningKind.Hit, 0.3f, -1, b.Id, 0, w.X, w.Y, rn.Foot + e.At[1], Vector3.UnitY, 1)); return; }
        }
    }

    /// <summary>A breach heals over stacks.sealSeconds while its colony lives and none of ours is inside (the Builder bugs seal breaches).</summary>
    private void Seal(Structure s, RoomsNow rn, RoomPlan p)
    {
        var heal = Math.Max(1, (int)(St.SealSeconds * ISimView.TicksPerSecond)); if (_hive.Places.Count == 0 || PlaceOfWork(s) is not (>= 0 and var k) || _hive.Places[k].State != HivePlace.Standing) return;
        for (var r = 0; r < p.N; r++) if ((rn.Breach & 1u << r) != 0 && _tick - rn.BreachAt[r] > heal) { rn.Breach &= ~(1u << r); s.Version++; }
    }

    /// <summary>Bugs inside one of our buildings gnaw it from within: each a share of its blow a second, through armour as a blade would.</summary>
    private void Gnaw(Structure s, RoomsNow rn, RoomPlan p)
    {
        var hurt = 0f; for (var k = 0; k < rn.InN; k++) { ref var b = ref _b[rn.In[k]]; if (b.Side != Side.Bugs || !b.Able) continue; hurt += _d.Kinds[b.Kind].Strike * 0.5f; }
        if (hurt <= 0) return; var w = World(s, 0, 0); rn.Gnawed++; var by = -1; for (var k = 0; k < rn.InN && by < 0; k++) if (_b[rn.In[k]].Side == Side.Bugs && _b[rn.In[k]].Able) by = rn.In[k]; HurtWall(s.Slot, hurt, w.X, w.Y, 2, by, 0);
    }

    /// <summary>A Glue bug inside, woken, sprays a doorway between its room and a room of ours shut with resin (stacks.resinSeal seconds): our men can't pass it until it gives.</summary>
    private void GlueDoors(RoomsNow rn, RoomPlan p)
    {
        for (var k = 0; k < rn.InN; k++)
        {
            ref var b = ref _b[rn.In[k]]; if (b.Kind != CenserKind || !b.Able || b.Cool > 0 || b.Room is < 1 or > 32) continue; var room = b.Room - 1;
            for (var r = 0; r < p.N; r++) { if ((rn.OursIn & 1u << r) == 0 || r == room) continue; var d = p.DoorOf(room, r); if (d < 0 || rn.Resin[d] > _tick) continue; rn.Resin[d] = _tick + (int)(St.ResinSeal * ISimView.TicksPerSecond); b.Act = Act.Fire; b.ActTime = 0; b.Cool = 4; break; }
        }
    }

    // ---- Residents of a woken colony pour out (one thread)

    /// <summary>Residents whose nest is awake leave while none of ours is inside: one every stacks.pourEach seconds at each way out (throats and breaches; small bugs also at the air holes).</summary>
    private void Pour(Structure s, RoomsNow rn, RoomPlan p)
    {
        if (rn.InN == 0 || s.Side != Side.Bugs || _tick < rn.PourAt) return; Span<int> exits = stackalloc int[64]; var ne = Exits(p, rn, exits); var holes = p.WinAt.Length; var ways = ne + holes; if (ways == 0) return;
        var each = MathF.Max(Dt, St.PourEach); var budget = Math.Max(1, (int)(ways * Dt / each)); var out_ = 0; rn.PourAt = _tick + (budget * each / ways > Dt ? 0 : 0);
        for (var k = 0; k < rn.InN && out_ < budget; k++)
        {
            var i = rn.In[k]; ref var b = ref _b[i]; if (b.Side != Side.Bugs || !b.Able || b.Within != s.Number || Keeper(b.Group) || (uint)b.Group >= (uint)_houses.Length || !_houses[b.Group].Awake) continue;
            var way = (rn.PourAt + k) % ways; Vector2 o; var small = _d.Kinds[b.Kind].Radius <= 0.8f;
            if (way >= ne && small) { var h = way - ne; var at = World(s, p.WinAt[h].X + p.WinOut[h].X * 1.2f, p.WinAt[h].Z + p.WinOut[h].Y * 1.2f); o = at; }
            else o = ExitOut(s, p, rn, ne > 0 ? exits[way % ne] : 0);
            var a = (_tick + k) * 1.7f; OutOfRoom(i, o.X + MathF.Cos(a) * 0.8f, o.Y + MathF.Sin(a) * 0.8f); Do(ref b, Act.Emerge); out_++;
        }
        rn.PourAt = _tick + Math.Max(1, (int)(each * ISimView.TicksPerSecond * out_ / Math.Max(1, ways)));
    }

    // ---- Falling floors (once a second, one thread)

    /// <summary>At stacks.collapseAt of its health a Warren's top floor (one of our works: its gallery) falls in: its rooms are gone, bugs on it die, our men on it are hurt and dropped to the floor below.</summary>
    private void Collapses()
    {
        var w = _w!; for (var k = 0; k < w.Buildings.Count; k++)
        {
            var s = w.Buildings[k]; var rn = _rooms[k]; if (rn is null || rn.Number != s.Number || rn.Collapsed || s.Ruin) continue; var d = KindOf(s); if (s.Hp > FullHp(s) * St.CollapseAt) continue; /* v0.3.4 (contract; v034-garrison): FullHp */ var p = PlanOf(rn); if (p is null || p.Floors < 2) continue;
            rn.Collapsed = true; rn.Fallen |= p.Top; s.Version++; _h.Add(new Happening(HappeningKind.Wrecked, 0, s.Number, -1, (ushort)s.Kind, s.X, s.Z, p.Height, default, p.Radius * 0.5f));
            for (var j = 0; j < rn.InN; j++)
            {
                var i = rn.In[j]; ref var b = ref _b[i]; if (b.Room is < 1 or > 32 || (p.Top & 1u << (b.Room - 1)) == 0 || !b.Alive) continue;
                if (b.Side == Side.Bugs) { Kill(i, new Vector3(0, -2, 0), 0.4f, 0); continue; } HurtPerson(i, St.CollapseHurt, new Vector3(0, -2, 0), 0.2f, 0, _d.People.DownBlast, 0, LossCause.Collapse);
                var to = FreeSlotBelow(p, rn, b.Room - 1); if (to < 0) { var o = ExitOut(s, p, rn, 0); OutOfRoom(i, o.X, o.Y); continue; } if ((uint)b.Port < (uint)rn.Occ.Length && rn.Occ[b.Port] == i) rn.Occ[b.Port] = -1;
                rn.Occ[to] = i; b.Port = to; var r = p.SpotRoom[to]; b.Room = r + 1; b.FloorX = p.Spot[to].X; b.FloorZ = p.Spot[to].Y; var at = World(s, b.FloorX, b.FloorZ); b.X = b.LastX = at.X; b.Z = b.LastZ = at.Y; _rmY[i] = p.FloorY[r]; _rmWay[i] = 0;
            }
        }
    }

    private static int FreeSlotBelow(RoomPlan p, RoomsNow rn, int room)
    {
        var floor = p.FloorOf[room] - 1; var best = -1; var bd = float.MaxValue; for (var g = 0; g < p.Slots; g++) { var r = p.SpotRoom[g]; if (p.FloorOf[r] != floor || rn.Occ[g] >= 0 || (rn.Fallen & 1u << r) != 0) continue; var d = Vector2.DistanceSquared(p.Spot[g], p.Mid[room]); if (d < bd) { bd = d; best = g; } } return best;
    }

    // ---- Breaches (from HurtWall: one thread)

    /// <summary>Explosives that did more than stacks.breachHit in one blow at a wall of a building with rooms blow a new doorway into the ground-floor room behind it (B17 1.6).</summary>
    private void Breached(Structure s, float damage, float x, float z, float at)
    {
        if (damage < St.BreachHit || !HasRooms(s) || RoomsOf(s) is not { } rn || PlanOf(rn) is not { } p) return; var m = Model(s, x, z); var best = -1; var bd = float.MaxValue; var bp = Vector2.Zero;
        for (var r = 0; r < p.N; r++)
        {
            var room = p.F.Rooms[r]; if (room.Floor != 0 || (rn.Fallen & 1u << r) != 0) continue; var o = room.Outline;
            for (int a = 0, b = o.Length - 1; a < o.Length; b = a++) { var q = Closest(new(o[b][0], o[b][1]), new(o[a][0], o[a][1]), m); var d = Vector2.DistanceSquared(q, m); if (d < bd) { bd = d; best = r; bp = q; } }
        }
        if (best < 0 || bd > 36) return; var bit = 1u << best; var fresh = (rn.Breach & bit) == 0; rn.Breach |= bit; rn.BreachAt[best] = _tick;
        var mid = p.Mid[best]; var inward = mid - bp; if (inward.LengthSquared() > 1e-4f) bp += Vector2.Normalize(inward) * 0.6f; rn.BreachX[best] = bp.X; rn.BreachZ[best] = bp.Y; if (!fresh) return;
        s.Version++; var wp = World(s, bp.X, bp.Y); _h.Add(new Happening(HappeningKind.Breach, at, s.Number, -1, (ushort)best, wp.X, wp.Y, rn.Foot + p.FloorY[best] + 1.2f, default, 1.2f)); Busy(rn); _w!.CoverVersion++;
    }

    private static Vector2 Closest(Vector2 a, Vector2 b, Vector2 p) { var d = b - a; var l = d.LengthSquared(); if (l < 1e-8f) return a; var t = Math.Clamp(Vector2.Dot(p - a, d) / l, 0, 1); return a + d * t; }

    // ---- Walking inside (each body itself, any thread)

    /// <summary>One tick of walking inside towards (gx, gz) in room goal (model frame): through the doorway the plan's next hop names, up or down a stair's three points. True: there.
    /// Writes only this body (its floor spot, room, world place, height and stair).</summary>
    private bool WalkIn(int i, ref Body b, Structure s, RoomPlan p, RoomsNow rn, int goal, float gx, float gz, float speed, float near = 0.25f)
    {
        var room = b.Room - 1; if ((uint)room >= (uint)p.N || (uint)goal >= (uint)p.N) return true; float tx, tz; var way = _rmWay[i];
        if (way != 0)
        {
            var st = (way & 0xFF) - 1; var up = (way >> 8 & 1) == 1; var stage = way >> 9; var o = p.F.Stairs[Math.Clamp(st, 0, p.F.Stairs.Length - 1)]; var pt = o.Path[up ? stage : 2 - stage];
            tx = pt[0]; tz = pt[2]; var from = p.FloorY[up ? o.A : o.B]; var to = p.FloorY[up ? o.B : o.A];
            if (Step(ref b, s, tx, tz, speed * 0.7f, 0.2f)) { stage++; if (stage >= 3) { _rmWay[i] = 0; b.Room = (up ? o.B : o.A) + 1; _rmY[i] = to; } else { _rmWay[i] = (way & 0x1FF) | stage << 9; _rmY[i] = from + (to - from) * stage / 2f; } }
            else _rmY[i] = from + (to - from) * MathF.Min(1, (stage + 0.5f) / 2.5f);
            if (b.Act != Act.Ramp) Do(ref b, Act.Ramp); return false;
        }
        if (room == goal) return Step(ref b, s, gx, gz, speed, near);
        var hop = p.Next[room * 32 + goal]; if (hop == 255 || hop == room) return Step(ref b, s, gx, gz, speed, near);
        var door = p.DoorOf(room, hop);
        if (door >= 0)
        {
            var d = p.F.Doors[door]; if ((uint)door < (uint)rn.Resin.Length && rn.Resin[door] > _tick && b.Side == Side.Humans) { b.VX = b.VZ = 0; return false; } // Glue holds the doorway shut
            if (b.Side == Side.Bugs && _d.Kinds[b.Kind].Radius > d.Width * 0.5f + 0.15f) return true; // too big for that throat
            if (Step(ref b, s, d.At[0], d.At[2], speed, 0.3f)) { b.Room = hop + 1; _rmY[i] = p.FloorY[hop]; } return false;
        }
        var sx = p.StairOf(room, hop); if (sx < 0) return true; var stair = p.F.Stairs[sx]; var goingUp = stair.A == room; var first = stair.Path[goingUp ? 0 : 2];
        if (Step(ref b, s, first[0], first[2], speed, 0.3f)) _rmWay[i] = (sx + 1) | (goingUp ? 1 << 8 : 0) | 1 << 9; return false;
    }

    /// <summary>A straight step on the floor towards (x, z), model frame. True: within near of it.</summary>
    private bool Step(ref Body b, Structure s, float x, float z, float speed, float near)
    {
        float dx = x - b.FloorX, dz = z - b.FloorZ, d = MathF.Sqrt(dx * dx + dz * dz); if (d <= near) { b.VX = b.VZ = 0; return true; }
        var m = MathF.Min(d, speed * Dt); b.FloorX += dx / d * m; b.FloorZ += dz / d * m; var w = World(s, b.FloorX, b.FloorZ); var wx = w.X - b.X; var wz = w.Y - b.Z; b.VX = wx / Dt; b.VZ = wz / Dt; b.X = w.X; b.Z = w.Y;
        if (b.Side == Side.Bugs || b.Target < 0) b.Yaw = b.AimYaw = Turn(b.Yaw, MathF.Atan2(wx, wz), 10 * Dt); b.SinceMoved = 0; return d - m <= near; // a man with a target keeps his muzzle on it as he moves
    }

    // ---- Seeing and meeting inside (any thread, reads only)

    /// <summary>Whether a can see t, both in this building: the same room, or the next room through the doorway between them (the line passes through its opening). Nobody sees through walls.</summary>
    private static bool SeesIn(RoomPlan p, in Body a, in Body t)
    {
        int ra = a.Room - 1, rt = t.Room - 1; if ((uint)ra >= (uint)p.N || (uint)rt >= (uint)p.N) return false; if (ra == rt) return true; if ((p.Sees[ra] & 1u << rt) == 0) return false;
        var door = p.DoorOf(ra, rt); if (door < 0) return false; var d = p.F.Doors[door]; return SegNear(a.FloorX, a.FloorZ, t.FloorX, t.FloorZ, d.At[0], d.At[2], d.Width * 0.5f + 0.2f);
    }

    private static bool SegNear(float ax, float az, float bx, float bz, float px, float pz, float r) { var q = Closest(new(ax, az), new(bx, bz), new(px, pz)); return (q.X - px) * (q.X - px) + (q.Y - pz) * (q.Y - pz) <= r * r; }

    /// <summary>The nearest of the other side inside that he sees (bugs: also hear, one room further), or -1.</summary>
    private int InsideFoe(int i, in Body b, RoomPlan p, RoomsNow rn, bool hears)
    {
        var best = -1; var bd = float.MaxValue; var room = b.Room - 1; if ((uint)room >= (uint)p.N) return -1;
        for (var k = 0; k < rn.InN; k++)
        {
            var j = rn.In[k]; if (j == i) continue; ref readonly var t = ref _b[j]; if (t.Side == b.Side || t.Act == Act.Dead || t.Gone || t.Where != WhereIs.Room || t.Within != b.Within) continue; var rt = t.Room - 1;
            if (!SeesIn(p, b, t) && !(hears && (uint)rt < (uint)p.N && (p.Next[room * 32 + rt] == rt || p.Link[room * 32 + rt] >= 0))) continue;
            var d = (t.FloorX - b.FloorX) * (t.FloorX - b.FloorX) + (t.FloorZ - b.FloorZ) * (t.FloorZ - b.FloorZ) + MathF.Abs(_rmY[j] - _rmY[i]) * 30; if (t.Down) d += 40; if (d < bd) { bd = d; best = j; }
        }
        return best;
    }

    /// <summary>The first body inside along a line on the floor from a man (model frame, unit way), beyond after metres, within most; -1 none. Bodies in rooms he does not see are behind walls.</summary>
    private int FirstOnLine(int i, in Body a, RoomPlan p, RoomsNow rn, Vector2 way, float after, float most, out float far)
    {
        far = most; var best = -1;
        for (var k = 0; k < rn.InN; k++)
        {
            var j = rn.In[k]; if (j == i) continue; ref readonly var t = ref _b[j]; if (t.Act == Act.Dead || t.Gone || t.Where != WhereIs.Room || t.Within != a.Within || MathF.Abs(_rmY[j] - _rmY[i]) > 1.5f || !SeesIn(p, a, t)) continue;
            float dx = t.FloorX - a.FloorX, dz = t.FloorZ - a.FloorZ, along = dx * way.X + dz * way.Y; if (along <= after || along >= far || t.Side == a.Side && along < 0.75f) continue; /* a mate at his shoulder is not on the line: the muzzle is past him */ var off = MathF.Abs(dx * way.Y - dz * way.X); if (off > _d.Kinds[t.Kind].Radius * 0.9f + (t.Down ? 0.2f : 0)) continue; // review: the side test had been swallowed by the comment, so anyone ahead was 'on the line'
            far = along; best = j;
        }
        return best;
    }

    // ---- Men inside (any thread: each writes only himself and deeds; from Garrisoned)

    private const float RoomEye = 1.35f;

    /// <summary>A man in a room: he walks to his slot (or out, when his squad leaves), stacks, enters, fights at a few metres, keeps a window, breaks eggs (the one thread does that).</summary>
    private void RoomMan(int i, ref Body b, Squad q, FxList fx)
    {
        var w = _w!; var at = i < _rmAt.Length ? _rmAt[i] - 1 : -1; if ((uint)at >= (uint)w.Buildings.Count || _rooms[at] is not { } rn || w.Buildings[at].Number != b.Within || PlanOf(rn) is not { } p) { Do(ref b, Act.Idle); return; }
        var s = w.Buildings[at]; b.Threat = -1; b.Held = 0; b.Stuck = 0; if (b.Down) { b.VX = b.VZ = 0; b.Target = -1; Do(ref b, Act.Wounded); return; }
        b.Broken = false; b.Cool -= Dt; b.Up = false; var gun = WeaponOf(b); var k = _d.Kinds[b.Kind]; var run = k.Run * b.Pace * 0.7f;
        var go = _rmGo[i]; if (go <= -2) { var e = -2 - go; var to = ExitIn(p, rn, e, out var er); WalkIn(i, ref b, s, p, rn, er, to.X, to.Y, run, 0.3f); if (_rmWay[i] == 0) Do(ref b, Act.Run); return; } // on his way out
        var slot = b.Port; if ((uint)slot >= (uint)p.Slots) { b.VX = b.VZ = 0; Do(ref b, Act.Idle); return; }
        b.Think -= Dt; if (b.Think <= 0) { b.Think = 0.15f + 0.1f * b.Dice.Unit(); b.Target = InsideFoe(i, b, p, rn, false); }
        if (b.Target >= 0 && (_b[b.Target].Act == Act.Dead || _b[b.Target].Where != WhereIs.Room)) b.Target = -1;
        var stand = b.Target >= 0 && _rmWay[i] == 0 && !(b.Act == Act.EnterRoom && b.ActTime < 1.2f) && Vector2.DistanceSquared(new(_b[b.Target].FloorX, _b[b.Target].FloorZ), new(b.FloorX, b.FloorZ)) < 1.6f * 1.6f; // a bug at arm's length: he stops and fights; further off he goes on to his corner, firing as he goes
        var there = stand ? Vector2.DistanceSquared(new(b.FloorX, b.FloorZ), p.Spot[slot]) < 0.1f : WalkIn(i, ref b, s, p, rn, p.SpotRoom[slot], p.Spot[slot].X, p.Spot[slot].Y, run); if (stand) b.VX = b.VZ = 0;
        if (b.Reload > 0) { b.Reload -= there ? Dt : Dt * 0.5f; if (b.Reload <= 0) Loaded(ref b); if (there) Do(ref b, Act.Reload); return; }
        if (b.Mags > 0 && (b.Rounds == 0 || b.Rounds < gun.Magazine * 0.4f && b.Target < 0 && there)) { b.Reload = gun.Reload * b.Dice.Range(0.85f, 1.25f) / b.Skill; fx.Decide(i, false, Choice.Reload, b.Rounds == 0 ? Why.Empty : Why.Quiet, b.X, b.Z); return; }
        if (b.Target >= 0)
        {
            ref readonly var t = ref _b[b.Target]; var d = MathF.Sqrt((t.FloorX - b.FloorX) * (t.FloorX - b.FloorX) + (t.FloorZ - b.FloorZ) * (t.FloorZ - b.FloorZ)) - _d.Kinds[t.Kind].Radius;
            if (d < 1.2f && (b.Rounds == 0 || b.Cool > 0.4f)) { Bayonet(i, ref b, fx); return; } b.Alert = b.Dice.Range(1.2f, 2.4f); RoomFire(i, ref b, gun, fx, s, p, rn); return;
        }
        if (!there) { if (_rmWay[i] == 0 && !(b.Act == Act.EnterRoom && b.ActTime < 1.0f)) Do(ref b, Act.Run); return; }
        b.Burst = 0; var win = p.SpotWindow[slot]; b.Job = win >= 0 ? BodyJob.HoldingWindow : BodyJob.Clearing;
        if (win >= 0 && WindowMan(i, ref b, q, gun, fx, s, p, rn, win)) return;
        if (rn.Heart > 0 && p.HeartRoom >= 0 && (p.Sees[b.Room - 1] & 1u << p.HeartRoom) != 0 && b.Rounds > 0 && !HoldsFire(q)) { HeartFire(i, ref b, gun, fx, s, p, rn); return; }
        var yaw = p.SpotYaw[slot] + s.Yaw; b.Yaw = b.AimYaw = Turn(b.Yaw, yaw, 3 * Dt); b.Alert -= Dt;
        Do(ref b, Stacking(q, i, p, slot) ? Act.Stack : win >= 0 ? Act.WindowAim : b.Alert > 0 || q.Near + q.Heard > 0 ? Act.Aim : Act.Idle);
    }

    /// <summary>At a window: a bug outside in its arc and the gun's reach that the squad sees and he has a clear line to; he fires through the opening, the shot starting outside the wall.
    /// Kneeling under the sill until there is one. False: nothing to shoot from here.</summary>
    private bool WindowMan(int i, ref Body b, Squad q, BattleData.Weapon gun, FxList fx, Structure s, RoomPlan p, RoomsNow rn, int win)
    {
        if (HoldsFire(q) || b.Rounds <= 0) return false; var wa = p.WinAt[win]; var o = World(s, wa.X + p.WinOut[win].X * PortOut, wa.Z + p.WinOut[win].Y * PortOut); var eye = rn.Foot + wa.Y + 0.25f;
        var c = MathF.Cos(s.Yaw); var n = MathF.Sin(s.Yaw); var face = MathF.Atan2(p.WinOut[win].X * c + p.WinOut[win].Y * n, -p.WinOut[win].X * n + p.WinOut[win].Y * c);
        if (b.Think <= 0.05f || b.Target < 0 && b.Alert <= 0 && _tick % 5 == i % 5)
        {
            var best = -1; var bs = float.MaxValue;
            for (var k = 0; k < q.SeenN; k++)
            {
                var t = q.Seen[k]; ref readonly var v = ref _s[t]; if (!v.Alive || v.Inside) continue; float dx = v.X - o.X, dz = v.Z - o.Y, d = MathF.Sqrt(dx * dx + dz * dz); if (d > gun.Most || MathF.Abs(Angle(face, MathF.Atan2(dx, dz))) > p.WinHalf[win]) continue;
                var score = d - (v.Kind == BeadleKind ? 30 : 0) - (_b[t].Act == Act.Climb ? 40 : 0); if (score < bs && (_cloudN == 0 || !Smoked(o.X, o.Y, v.X, v.Z)) && _g.Clear(o.X, eye, o.Y, v.X, (v.Foot + v.Head) * 0.5f + (_b[t].Act == Act.Climb ? ClimbLift(t) : 0), v.Z)) { bs = score; best = t; }
            }
            if (best >= 0) { b.AimAt = 0.5f; b.Alert = 2; } _rmAim[i] = best + 1; // his window target (a body's place + 1), kept between looks
        }
        var target = _rmAim[i] - 1; if (target < 0 || target >= _b.Length || !_s[target].Alive) { _rmAim[i] = 0; return false; }
        var was = b.Target; b.Target = target; ShootFrom(i, ref b, gun, fx, o.X, o.Y, eye); if (b.Target < 0) _rmAim[i] = 0; b.Target = was == target ? target : -1; b.Job = BodyJob.HoldingWindow; return true;
    }

    /// <summary>A man in a room fires at a body inside: turns onto it, then pulls (bursts as his gun does).</summary>
    private void RoomFire(int i, ref Body b, BattleData.Weapon gun, FxList fx, Structure s, RoomPlan p, RoomsNow rn)
    {
        ref readonly var t = ref _b[b.Target]; var to = MathF.Atan2(t.X - b.X, t.Z - b.Z); b.AimYaw = b.Yaw = Turn(b.Yaw, to, 9 * Dt);
        if (b.Cool > 0 || MathF.Abs(Angle(b.Yaw, to)) > 0.12f) { if (b.Act != Act.Fire || b.ActTime > 0.35f) Do(ref b, Act.Aim); return; } if (b.Rounds <= 0) { Do(ref b, Act.Aim); return; }
        if (b.Burst <= 0) { b.Burst = gun.Burst == 1 ? 1 : b.Dice.Below(gun.Burst) + gun.Burst / 2 + 1; b.Fire = 1; b.Act = Act.Fire; b.ActTime = 0; } else b.Fire += gun.Shots * Dt;
        while (b.Fire >= 1 && b.Burst > 0 && b.Rounds > 0) { b.Fire -= 1; b.Burst--; if (!RoomPull(i, ref b, gun, b.Dice.Unit(), fx, s, p, rn)) { b.Burst = 0; b.Cool = 0.3f; return; } }
        if (b.Burst <= 0) b.Cool = gun.Burst == 1 ? (1 / MathF.Max(0.1f, gun.Shots) + gun.Pause) * b.Dice.Range(0.7f, 1.5f) / b.Skill * 0.7f : gun.Pause * b.Dice.Range(0.6f, 1.6f); // as in the open at under 30 m
    }

    /// <summary>One pull inside: each bolt of it (the short gun's fan across fanDeg) meets the first body on its line in the rooms he sees, and on through soft bodies while it has pierce,
    /// never on into a mate. A mate first on any bolt's line holds the whole pull (the owner: soldiers never shoot through each other). False: held.</summary>
    private bool RoomPull(int i, ref Body b, BattleData.Weapon gun, float at, FxList fx, Structure s, RoomPlan p, RoomsNow rn)
    {
        ref readonly var t = ref _b[b.Target]; var y = rn.Foot + _rmY[i] + RoomEye; var ty = rn.Foot + _rmY[b.Target] + _d.Kinds[t.Kind].Height * 0.5f;
        float dx = t.FloorX - b.FloorX, dz = t.FloorZ - b.FloorZ, d = MathF.Max(0.3f, MathF.Sqrt(dx * dx + dz * dz)); var pp = _d.People;
        var spread = gun.Spread * 0.001f / b.Skill * (1 + 1.3f * b.Press) * (b.Nerve < pp.Shaken ? 1.8f : 1) * (d > gun.Good ? d / gun.Good : 1); var yaw0 = MathF.Atan2(dx, dz) + Bell(ref b.Dice) * spread; var pitch = MathF.Atan2(ty - y, d) + Bell(ref b.Dice) * spread * 0.8f;
        var n = gun.Bolt is { Bolts: > 1 } many ? many.Bolts : 1; var fan = n > 1 ? gun.FanDeg * MathF.PI / 180 / (n - 1) : 0; var most = MathF.Min(gun.Most * 1.4f, 40);
        for (var k = 0; k < n; k++) { var a = yaw0 + (k - (n - 1) * 0.5f) * fan; var h = FirstOnLine(i, b, p, rn, new(MathF.Sin(a), MathF.Cos(a)), 0.2f, most, out _); if (h >= 0 && _b[h].Side == Side.Humans) { if (_tick - b.LastDeed > 60) { b.LastDeed = _tick; fx.Decide(i, false, Choice.CheckFire, Why.FriendsTooNear, b.X, b.Z, h); } return false; } }
        var what = WeaponWhat(b.Role); b.Rounds--; var (sn, cs) = MathF.SinCos(s.Yaw); var ground = _g.Walk(b.X, b.Z);
        Vector3 Out(float a) { float mx = MathF.Sin(a), mz = MathF.Cos(a); var fl = MathF.Cos(pitch); return new((mx * cs + mz * sn) * fl, MathF.Sin(pitch), (-mx * sn + mz * cs) * fl); }
        var mid = Out(yaw0); ref var f = ref fx.Add(FxKind.Shot, i, -1); f.X = b.X + mid.X * 0.7f; f.Z = b.Z + mid.Z * 0.7f; f.Y = y - ground; f.DX = mid.X; f.DY = mid.Y; f.DZ = mid.Z; f.P = gun.Calibre; f.W = what; f.V = (ushort)_squads[b.Group].Lookout; f.At = at;
        float mx0 = f.X, mz0 = f.Z, lift = f.Y; var speed = BoltSpeed(gun); var pierce = gun.Bolt?.Pierce ?? 1; var keep = gun.Bolt?.PierceKeep ?? 0.6f; var reach = gun.Bolt?.PierceReach ?? 6; var share = 1f / n;
        for (var k = 0; k < n; k++)
        {
            var a = yaw0 + (k - (n - 1) * 0.5f) * fan; var way = new Vector2(MathF.Sin(a), MathF.Cos(a)); var dir = Out(a); var hit = FirstOnLine(i, b, p, rn, way, 0.2f, most, out var far); var first = far; var end = hit >= 0 ? far : MathF.Min(most, 6);
            var bi = fx.N; ref var bf = ref fx.Add(FxKind.Bolt, i, hit); bf.X = mx0; bf.Z = mz0; bf.Y = lift; bf.DX = dir.X; bf.DY = dir.Y; bf.DZ = dir.Z; bf.P = end; bf.Q = end; bf.W = what; bf.V = gun.Bolt is null ? (ushort)0 : (ushort)Math.Clamp(MathF.Round(speed), 1, ushort.MaxValue); bf.At = at;
            for (var h = 0; hit >= 0; h++)
            {
                ref readonly var v = ref _b[hit]; var kept = MathF.Pow(keep, h); var pen = gun.Pen * kept; var hp = World(s, b.FloorX + way.X * far, b.FloorZ + way.Y * far);
                ref var r = ref fx.Add(FxKind.Round, i, hit); r.X = hp.X; r.Z = hp.Y; r.Y = Math.Clamp(y + dir.Y * far - (rn.Foot + _rmY[hit]), 0.1f, 6); r.DX = dir.X; r.DY = dir.Y; r.DZ = dir.Z; r.P = pen; r.Q = gun.Damage * share * kept; r.At = at; r.W = what; r.V = (ushort)h; var ri = fx.N - 1;
                if (h >= pierce || v.Kind is Shoveller or BierKind || v.Kind == VergerKind /* v0.3.3 (v033-hill) */ || pen < _d.BoltPierceAt) { fx.A[ri].V |= 0x100; break; }
                var next = FirstOnLine(i, b, p, rn, way, far + 0.05f, most, out var nf); if (next < 0 || _b[next].Side == Side.Humans || nf - first > reach) { fx.A[ri].V |= 0x100; break; } hit = next; far = nf;
            }
            if (bi < fx.N && fx.A[bi].Kind == FxKind.Bolt) fx.A[bi].P = MathF.Max(0.3f, far);
        }
        return true;
    }

    /// <summary>The blade at arm's length inside.</summary>
    private void Bayonet(int i, ref Body b, FxList fx)
    {
        ref readonly var t = ref _b[b.Target]; var to = MathF.Atan2(t.X - b.X, t.Z - b.Z); b.Yaw = b.AimYaw = Turn(b.Yaw, to, 9 * Dt); b.VX = b.VZ = 0; if (b.Cool > 0 || MathF.Abs(Angle(b.Yaw, to)) > 0.5f) { if (b.Act != Act.Strike || b.ActTime > 0.6f) Do(ref b, Act.Aim); return; }
        ref var f = ref fx.Add(FxKind.Strike, i, b.Target); f.P = _d.Bayonet.Damage * b.Skill; f.Q = _d.Bayonet.Reach + 0.4f; f.At = 0.5f; f.X = b.X; f.Z = b.Z; b.Cool = _d.Bayonet.Pause * b.Dice.Range(0.8f, 1.3f); b.Act = Act.Strike; b.ActTime = 0;
    }

    /// <summary>The Hive's heart in sight and no bug to shoot: he pours fire into it (B17 owner: "or shoot it a lot"). The heart's hurt is gathered and taken by the one thread.</summary>
    private void HeartFire(int i, ref Body b, BattleData.Weapon gun, FxList fx, Structure s, RoomPlan p, RoomsNow rn)
    {
        var h = p.F.Heart!; var hw = World(s, h.At[0], h.At[2]); var to = MathF.Atan2(hw.X - b.X, hw.Y - b.Z); b.Yaw = b.AimYaw = Turn(b.Yaw, to, 6 * Dt); if (b.Cool > 0 || MathF.Abs(Angle(b.Yaw, to)) > 0.15f) { Do(ref b, Act.Aim); return; }
        var what = WeaponWhat(b.Role); b.Rounds--; b.Act = Act.Fire; b.ActTime = 0; b.Cool = (1 / MathF.Max(0.1f, gun.Shots) + gun.Pause) * b.Dice.Range(0.8f, 1.3f) / b.Skill; var y = rn.Foot + _rmY[i] + RoomEye; var ground = _g.Walk(b.X, b.Z);
        float dx = hw.X - b.X, dz = hw.Y - b.Z, d = MathF.Max(0.5f, MathF.Sqrt(dx * dx + dz * dz)); var dy = rn.Foot + h.At[1] + h.Height * 0.4f - y; var l = MathF.Sqrt(d * d + dy * dy); var dir = new Vector3(dx / l, dy / l, dz / l);
        ref var f = ref fx.Add(FxKind.Shot, i, -1); f.X = b.X + dir.X * 0.7f; f.Z = b.Z + dir.Z * 0.7f; f.Y = y - ground; f.DX = dir.X; f.DY = dir.Y; f.DZ = dir.Z; f.P = gun.Calibre; f.W = what; f.V = (ushort)_squads[b.Group].Lookout; f.At = 0.1f;
        ref var bf = ref fx.Add(FxKind.Bolt, i, -1); bf.X = f.X; bf.Z = f.Z; bf.Y = f.Y; bf.DX = dir.X; bf.DY = dir.Y; bf.DZ = dir.Z; bf.P = MathF.Max(0.3f, l - h.Radius); bf.Q = bf.P; bf.W = what; bf.V = gun.Bolt is null ? (ushort)0 : (ushort)Math.Clamp(MathF.Round(BoltSpeed(gun)), 1, ushort.MaxValue); bf.At = 0.1f;
        Interlocked.Add(ref rn.HeartHit, (int)MathF.Round(gun.Damage * 10));
    }

    // ---- Bugs inside (any thread: each writes only itself and deeds; from Bug)

    /// <summary>A bug inside a building or climbing its wall: rests while nobody stirs it (a woken colony's pour out, the one thread moves them), else fights in the rooms: the nearest man
    /// it sees or hears, through the doorways its body fits. The Hive's guards hold their rooms and throats until men come within a room of them. True: that was its tick.</summary>
    private bool RoomBug(int i, ref Body b, FxList fx)
    {
        if (b.Act == Act.Climb) { b.VX = b.VZ = 0; return true; } // on the wall: the one thread brings it in at the top (StepClimbs)
        if (b.Where != WhereIs.Room || _w is not { } w) return false; var at = i < _rmAt.Length ? _rmAt[i] - 1 : -1;
        if ((uint)at >= (uint)w.Buildings.Count || _rooms[at] is not { } rn || rn.Number != b.Within || PlanOf(rn) is not { } p) return true; // the one thread puts it out
        var s = w.Buildings[at]; b.VX = b.VZ = 0; b.Threat = -1; b.Held = 0; b.Stuck = 0; var keeper = Keeper(b.Group);
        if (!rn.Stirred) { b.Target = -1; if (b.Act != Act.Idle && b.Act != Act.Work) Do(ref b, Act.Idle); return true; } // resting, or waiting its turn at a throat
        var k = _d.Kinds[b.Kind]; b.Cool -= Dt; b.Think -= Dt;
        if (b.Think <= 0) { b.Think = 0.25f + 0.15f * b.Dice.Unit(); b.Target = InsideFoe(i, b, p, rn, true); if (b.Target >= 0 && keeper) { ref readonly var t0 = ref _b[b.Target]; var rt = t0.Room - 1; var rr = b.Room - 1; if (rt != rr && !((uint)rt < (uint)p.N && p.Link[rr * 32 + rt] >= 0)) b.Target = -1; } }
        if (b.Target >= 0 && (_b[b.Target].Act == Act.Dead || _b[b.Target].Where != WhereIs.Room || _b[b.Target].Within != b.Within)) b.Target = -1;
        if (b.Target < 0)
        {
            var slot = b.Port; if ((uint)slot < (uint)p.Slots && !WalkIn(i, ref b, s, p, rn, p.SpotRoom[slot], p.Spot[slot].X, p.Spot[slot].Y, k.Walk * b.Pace)) { if (_rmWay[i] == 0) Do(ref b, Act.Walk); return true; }
            if (b.Act != Act.Strike || b.ActTime > 0.8f) Do(ref b, Act.Idle); return true;
        }
        if (b.Kind == TaperKind && _b[b.Target].Room != b.Room && SeesIn(p, b, _b[b.Target])) // the Flame bug burns the next room through the doorway (B17 3.4)
        {
            ref readonly var tf = ref _b[b.Target]; var tw = MathF.Atan2(tf.X - b.X, tf.Z - b.Z); b.Yaw = b.AimYaw = Turn(b.Yaw, tw, k.Turn * Dt * 2);
            if (b.Cool <= 0 && MathF.Abs(Angle(b.Yaw, tw)) < 0.5f) { b.Cool = _d.Flame.Pause * b.Dice.Range(0.85f, 1.25f); b.Act = Act.Fire; b.ActTime = 0; Interlocked.Or(ref rn.FlameAsk, 1 << (tf.Room - 1)); }
            else if (b.Act != Act.Fire || b.ActTime > 1.1f) Do(ref b, Act.Idle);
            return true;
        }
        ref readonly var t = ref _b[b.Target]; var reach = k.Radius + _d.Kinds[t.Kind].Radius + k.Reach * 0.8f; var d = MathF.Sqrt((t.FloorX - b.FloorX) * (t.FloorX - b.FloorX) + (t.FloorZ - b.FloorZ) * (t.FloorZ - b.FloorZ));
        if (d > reach || t.Room != b.Room) { if (!WalkIn(i, ref b, s, p, rn, t.Room - 1, t.FloorX, t.FloorZ, k.Run * b.Pace * 0.8f, reach * 0.8f) && _rmWay[i] == 0) Do(ref b, Act.Run); return true; }
        var to = MathF.Atan2(t.X - b.X, t.Z - b.Z); b.Yaw = b.AimYaw = Turn(b.Yaw, to, k.Turn * Dt * 2); if (b.Cool > 0) { if (b.Act != Act.Strike || b.ActTime > 0.8f) Do(ref b, Act.Idle); return true; }
        b.Cool = k.Pause * b.Dice.Range(0.8f, 1.3f); b.Act = Act.Strike; b.ActTime = 0; var arms = System.Numerics.BitOperations.PopCount((uint)(b.PartsLost & 0x30)); ref var f = ref fx.Add(FxKind.Strike, i, b.Target); f.P = k.Strike * (1 - arms * 0.38f); f.Q = k.Reach + 0.4f; f.At = 0.4f; f.X = b.X; f.Z = b.Z; return true;
    }

    // ---- Climbing walls (B17 3.4, the owner: small bugs climb walls, so height matters)

    /// <summary>The height a climbing bug has reached (m above the ground), for the picture and for the window men's aim.</summary>
    private float ClimbLift(int i) { if (i >= _clTo.Length || _clTo[i] <= _clFrom[i]) return 0; return _clUp[i] * Math.Clamp((_tick - _clFrom[i]) / (float)(_clTo[i] - _clFrom[i]), 0, 1); }

    /// <summary>Once a second: small woken bugs attacking near one of our buildings with rooms (ours, or a Warren our men hold) start up its walls to a window, the higher the slower
    /// (stacks.holeClimb at the hole plus stacks.climbPerMetre a metre); big bugs never climb. No more than stacks.climbMost on one building at once.</summary>
    private void Infest()
    {
        var w = _w!; var st = St; if (st.ClimbMost <= 0) return; var reach = MathF.Max(2, st.ClimbReach);
        for (var k = 0; k < w.Buildings.Count; k++)
        {
            var s = w.Buildings[k]; if (!s.Stands) continue; var ours = s.Side == Side.Humans; var rn = _rooms[k]; if (!ours && (rn is null || rn.Number != s.Number || rn.Ours == 0)) continue; if (ours && !HasRooms(s)) continue;
            var p = PlanOf(s); if (p is null || p.WinAt.Length == 0) continue; var on = 0; for (var c = 0; c < _climbingN; c++) if ((_clWin[_climbing[c]] >> 8) - 1 == k) on++; if (on >= st.ClimbMost) continue;
            var r = p.Radius + reach; var half = _g.Half; int x0 = HashAxis(s.X - r, half), x1 = HashAxis(s.X + r, half), z0 = HashAxis(s.Z - r, half), z1 = HashAxis(s.Z + r, half);
            for (var cz = z0; cz <= z1 && on < st.ClimbMost; cz++)
                for (var cx = x0; cx <= x1 && on < st.ClimbMost;)
                {
                    var from = Along(cz, ref cx, x1, out var to);
                    for (var e = from; e < to && on < st.ClimbMost; e++)
                    {
                        ref var o = ref _hashAt[e]; if (o.Side != Side.Bugs || o.Down || o.Inside) continue; var i = o.I; ref var b = ref _b[i]; if (!b.Able || b.Act == Act.Climb || b.Role is Role.Beadle or Role.Chrism /* v0.3.1 (v031-medbug): Medbugs never climb walls */ || _d.Kinds[b.Kind].Radius > st.ClimbRadius || (uint)b.Group >= (uint)_houses.Length || !_houses[b.Group].Awake || Keeper(b.Group)) continue;
                        if (_climbingN >= _climbing.Length) return; if ((b.X - s.X) * (b.X - s.X) + (b.Z - s.Z) * (b.Z - s.Z) > r * r) continue; StartClimb(i, s, p); on++;
                    }
                }
        }
    }

    /// <summary>It goes up the wall below the window nearest to it (its man gets his shots first): it stands at the wall facing it, climbing.</summary>
    private void StartClimb(int i, Structure s, RoomPlan p)
    {
        ref var b = ref _b[i]; var m = Model(s, b.X, b.Z); var best = 0; var bd = float.MaxValue; for (var w = 0; w < p.WinAt.Length; w++) { var d = (p.WinAt[w].X - m.X) * (p.WinAt[w].X - m.X) + (p.WinAt[w].Z - m.Y) * (p.WinAt[w].Z - m.Y) + p.WinAt[w].Y * 4; if (d < bd) { bd = d; best = w; } }
        var wa = p.WinAt[best]; var rad = _d.Kinds[b.Kind].Radius; var foot = World(s, wa.X + p.WinOut[best].X * (rad + 0.3f), wa.Z + p.WinOut[best].Y * (rad + 0.3f)); var up = MathF.Max(0.5f, wa.Y);
        LayAt(ref b, foot.X, foot.Y); var inward = World(s, wa.X, wa.Z); b.Yaw = b.AimYaw = MathF.Atan2(inward.X - foot.X, inward.Y - foot.Y); b.Act = Act.Climb; b.ActTime = 0; b.Job = BodyJob.None;
        _clFrom[i] = _tick; _clTo[i] = _tick + Math.Max(1, (int)((St.HoleClimb + up * St.ClimbPerMetre) * ISimView.TicksPerSecond)); _clUp[i] = up; _clWin[i] = (s.Slot + 1) << 8 | best; _climbing[_climbingN++] = i;
    }

    /// <summary>Every tick: climbers shot off the wall fall; one at the top comes in at its window (into the room, beside the man holding it) and the room is no longer cleared.</summary>
    private void StepClimbs()
    {
        var w = _w!; var keep = 0;
        for (var c = 0; c < _climbingN; c++)
        {
            var i = _climbing[c]; ref var b = ref _b[i]; var slot = (_clWin[i] >> 8) - 1; var win = _clWin[i] & 0xFF;
            if (b.Act != Act.Climb || !b.Alive || b.Gone || (uint)slot >= (uint)w.Buildings.Count) { if (b.Act == Act.Climb) Do(ref b, Act.Idle); _clWin[i] = 0; _clTo[i] = 0; continue; }
            if (_tick < _clTo[i]) { _climbing[keep++] = i; continue; }
            var s = w.Buildings[slot]; _clWin[i] = 0; _clTo[i] = 0; if (!s.Stands || RoomsOf(s) is not { } rn || PlanOf(rn) is not { } p || (uint)win >= (uint)p.WinAt.Length) { Do(ref b, Act.Idle); continue; }
            var room = p.F.Windows[win].Room; if ((rn.Fallen & 1u << room) != 0) { Do(ref b, Act.Idle); continue; } var free = -1; var bd = float.MaxValue;
            for (var g = p.First[room]; g < p.First[room + 1]; g++) { if (rn.Occ[g] >= 0) continue; var d = Vector2.DistanceSquared(p.Spot[g], new(p.WinAt[win].X, p.WinAt[win].Z)); if (d < bd) { bd = d; free = g; } }
            if (free < 0) { Do(ref b, Act.Idle); continue; } // the room is full: it drops back down
            if (!PutInRoom(i, s, rn, free)) { Do(ref b, Act.Idle); continue; } b.FloorX = p.WinAt[win].X - p.WinOut[win].X * 0.5f; b.FloorZ = p.WinAt[win].Z - p.WinOut[win].Y * 0.5f; var at = World(s, b.FloorX, b.FloorZ); b.X = b.LastX = at.X; b.Z = b.LastZ = at.Y;
            Do(ref b, Act.Emerge); rn.Cleared &= ~(1u << room); rn.Stirred = true; rn.StirredAt = _tick; if (s.Side == Side.Bugs) { } else s.HurtAt = _tick;
        }
        _climbingN = keep;
    }

    // ---- Blasts inside (one thread, from Blast via BlastInside)

    /// <summary>A burst outside reaches everyone inside a building with rooms near it: a share (bunker.blast), the full port share (bunker.portBlast) at a window within bunker.portNear
    /// of it, half in a breached room; the higher floors less. A grenade or charge thrown into a room (RoomBlast) is handled there instead.</summary>
    private void BlastRooms(in BurstAt u, float r)
    {
        var bk = _d.Bunker; for (var k = 0; k < _busyN; k++)
        {
            var slot = _busy[k]; var rn = _rooms[slot]; if (rn is null || rn.InN == 0 || slot >= _w!.Buildings.Count) continue; var s = _w.Buildings[slot]; var p = PlanOf(rn); if (p is null) continue; var reach = r + p.Radius; if ((s.X - u.X) * (s.X - u.X) + (s.Z - u.Z) * (s.Z - u.Z) > reach * reach) continue;
            var m = Model(s, u.X, u.Z);
            for (var j = 0; j < rn.InN; j++)
            {
                var i = rn.In[j]; ref readonly var b = ref _b[i]; if (!b.Alive || b.Gone || b.Where != WhereIs.Room || b.Within != s.Number) continue; var room = b.Room - 1; if ((uint)room >= (uint)p.N) continue;
                var share = bk.Blast * (p.FloorOf[room] == 0 ? 1 : 0.5f); if ((rn.Breach & 1u << room) != 0) share = 0.5f;
                if ((uint)b.Port < (uint)p.Slots && p.SpotWindow[b.Port] is >= 0 and var win && Vector2.Distance(new(p.WinAt[win].X, p.WinAt[win].Z), m) < bk.PortNear + 1) share = bk.PortBlast * (1 - _d.Clear.WindowHide * 0.5f);
                BlastBody(i, u, share);
            }
        }
    }

    /// <summary>A grenade or charge bursts in a room: everyone in it takes it in full, rooms that see it through a doorway take bunker.blast of it, nobody else (B17 2.4). Eggs in it break.</summary>
    private void RoomBlast(Structure s, RoomsNow rn, int room, int by, int what, float at)
    {
        var p = PlanOf(rn); if (p is null || (uint)room >= (uint)p.N) return; var mid = World(s, p.Mid[room].X, p.Mid[room].Y); var g = _d.Grenade; var root = MathF.Cbrt(g.Kg);
        _h.Add(new Happening(HappeningKind.Blast, at, (uint)by < (uint)_b.Length ? _b[by].Id : -1, -1, (ushort)what, mid.X, mid.Y, rn.Foot + p.FloorY[room] + 0.3f, Vector3.UnitY, g.Kg)); Tally.Blasts++; Fought(mid.X, mid.Y);
        var u = new BurstAt(mid.X, mid.Y, rn.Foot + p.FloorY[room] + 0.5f, _d.Burst.Near * root * 1.6f, _d.Burst.Far * root, /* v0.3.1 (v031-infantry, plan 05 H2): weapons.json burst */ g.Damage, g.Pen, root, at, -1, Math.Max(0, by), what, -1, false); _blasting = true;
        for (var j = 0; j < rn.InN; j++)
        {
            var i = rn.In[j]; ref readonly var b = ref _b[i]; if (!b.Alive || b.Gone || b.Where != WhereIs.Room) continue; var r = b.Room - 1; if ((uint)r >= (uint)p.N) continue;
            if (r == room) BlastBody(i, u, 1); else if ((p.Sees[room] & 1u << r) != 0 && p.FloorOf[r] == p.FloorOf[room]) BlastBody(i, u, _d.Bunker.Blast);
        }
        _blasting = false; foreach (var e in p.F.Eggs) if (e.Room == room) rn.EggsGone |= 1u << e.Bit; rn.Stirred = true; rn.StirredAt = _tick; s.Version++;
    }

    /// <summary>The heart is hurt (shots gathered, a charge): at nought the Hive falls and the war is won (BattleEnd.Won, as a ruined Hive).</summary>
    private void HeartHurt(Structure s, RoomsNow rn, float hurt)
    {
        if (rn.Heart <= 0 || hurt <= 0) return; var was = rn.Heart; rn.Heart = MathF.Max(0, rn.Heart - hurt); var full = MathF.Max(1, St.HeartHealth);
        if ((int)(was / full * 4) != (int)(rn.Heart / full * 4)) s.Version++; if (s == _w!.Hive && !s.Ruin) s.Hp = MathF.Min(s.Hp, MathF.Max(1, KindOf(s).Health * rn.Heart / full)); // its wounds show (the picture shows the heart by the Hive's health)
        if (rn.Heart <= 0 && !s.Ruin) { Think("The heart is dead", s.X, s.Z); Wreck(s); if (!s.Ruin) rn.Heart = 1; /* v0.3.6 (contract; v036-bore, D14): a fall refused (a bore's grace) leaves the heart alive, so it can be killed again */ }
    }

    /// <summary>Fire from a Flame bug inside fills rooms: every man in them burns as in a trench (flame.dugIn), pressed and frightened; the fire shows on the floor. One thread.</summary>
    private void RoomBurn(Structure s, RoomsNow rn, RoomPlan p, uint rooms)
    {
        var fl = _d.Flame; rooms &= ~rn.Fallen; if (rooms == 0) return;
        for (var r = 0; r < p.N; r++) if ((rooms & 1u << r) != 0) { var m = World(s, p.Mid[r].X, p.Mid[r].Y); _h.Add(new Happening(HappeningKind.Fire, 0.3f, -1, -1, (ushort)Math.Clamp(fl.Burn, 1, 600), m.X, m.Y, rn.Foot + p.FloorY[r], default, fl.Wide * 2)); }
        for (var k = 0; k < rn.InN; k++)
        {
            var i = rn.In[k]; ref var b = ref _b[i]; if (b.Side != Side.Humans || !b.Alive || b.Gone || b.Where != WhereIs.Room || b.Room is < 1 or > 32 || (rooms & 1u << (b.Room - 1)) == 0) continue;
            var dmg = fl.Damage * fl.DugIn * b.Dice.Range(0.7f, 1.3f); b.Press = MathF.Min(1.3f, b.Press + fl.Press); b.Nerve -= fl.Nerve;
            _h.Add(new Happening(HappeningKind.Hit, 0.3f, b.Id, -1, 255, b.X, b.Z, 1, new Vector3(0, 1, 0), MathF.Min(1, dmg / b.Full))); _burnKill = true; HurtPerson(i, dmg, new Vector3(0, 1, 0), 0.1f, 0.3f, 0.6f, 0, LossCause.BugFire); _burnKill = false;
        }
    }

    /// <summary>A man held in a bug's kill move in a room (BattleSim.Kills.cs Hold): his floor spot follows where the move holds him while that is in his room; else he stays where he stood.</summary>
    private void RoomHeld(int i)
    {
        if (_w is not { } w || (uint)i >= (uint)_b.Length || i >= _rmAt.Length) return; ref var b = ref _b[i]; if (b.Where != WhereIs.Room) return; var at = _rmAt[i] - 1;
        if ((uint)at >= (uint)w.Buildings.Count || _rooms[at] is not { } rn || PlanOf(rn) is not { } p || b.Room is < 1 or > 32 || b.Room > p.N) return; var s = w.Buildings[at]; var m = Model(s, b.X, b.Z);
        if (RoomFile.Inside(m.X, m.Y, p.F.Rooms[b.Room - 1].Outline, 0)) { b.FloorX = m.X; b.FloorZ = m.Y; return; } var o = World(s, b.FloorX, b.FloorZ); b.X = b.LastX = o.X; b.Z = b.LastZ = o.Y;
    }

    // ---- Hooks (BattleSim.Hooks.Rooms.cs calls these)

    /// <summary>The body a shot meets when the shooter stands in a room: the room list, so a mate between him and the bug holds his fire; from the open into a room only through a window
    /// or a breach, and then the body is mostly hidden (clear.windowHide). Otherwise what the open search found.</summary>
    private int InsideHit(int shooter, int target, int hit)
    {
        if (_w is null || (uint)shooter >= (uint)_b.Length) return hit; ref readonly var a = ref _b[shooter];
        if (a.Where == WhereIs.Room)
        {
            if ((uint)target >= (uint)_b.Length) return hit; ref readonly var t = ref _b[target]; if (t.Where != WhereIs.Room || t.Within != a.Within) return hit; var at = _rmAt[shooter] - 1; if ((uint)at >= (uint)_rooms.Length || _rooms[at] is not { } rn || PlanOf(rn) is not { } p) return -1;
            var dx = t.FloorX - a.FloorX; var dz = t.FloorZ - a.FloorZ; var l = MathF.Sqrt(dx * dx + dz * dz); if (l < 1e-3f) return target; var first = FirstOnLine(shooter, a, p, rn, new(dx / l, dz / l), 0.2f, l + 1, out _); return first >= 0 ? first : -1;
        }
        if ((uint)target < (uint)_b.Length && _b[target].Where == WhereIs.Room) { ref readonly var t = ref _b[target]; var at = target < _rmAt.Length ? _rmAt[target] - 1 : -1; if ((uint)at >= (uint)_rooms.Length || _rooms[at] is not { } rn || t.Room is < 1 or > 32 || (rn.Breach & 1u << (t.Room - 1)) == 0 && !AtWindow(t, rn)) return -1; return Dice.Mix((ulong)_tick * 2654435761UL + (ulong)target) % 100 < (ulong)(100 * (1 - _d.Clear.WindowHide)) ? target : -1; }
        return hit;
    }

    private static bool AtWindow(in Body t, RoomsNow rn) => PlanOf(rn) is { } p && (uint)t.Port < (uint)p.Slots && p.SpotWindow[t.Port] >= 0;

    /// <summary>A bug in a room is seen by our side only when one of ours inside sees its room (or it stands in a breach): nobody sees through walls.</summary>
    private bool RoomSeen(int i)
    {
        if ((uint)i >= (uint)_b.Length) return false; ref readonly var b = ref _b[i]; if (b.Where != WhereIs.Room) return true; var at = i < _rmAt.Length ? _rmAt[i] - 1 : -1;
        return (uint)at < (uint)_rooms.Length && _rooms[at] is { } rn && b.Room is >= 1 and <= 32 && (rn.Seen & 1u << (b.Room - 1)) != 0;
    }

    /// <summary>A short gun's hit knocks a small bug back (weapons.json shortgun.knock; bodies under mass 2): in the open where nothing stands, inside along the floor.</summary>
    private void Knocked(int i, Vector3 dir)
    {
        var kn = _d.Shortgun.Knock; if (kn <= 0 || (uint)i >= (uint)_b.Length) return; ref var b = ref _b[i]; if (b.Side != Side.Bugs || !b.Alive || _d.Kinds[b.Kind].Mass >= 2 || b.Act == Act.Climb) return;
        var flat = MathF.Sqrt(dir.X * dir.X + dir.Z * dir.Z); if (flat < 1e-3f) return; float ux = dir.X / flat, uz = dir.Z / flat;
        if (b.Where == WhereIs.Room) { var at = _rmAt[i] - 1; if ((uint)at >= (uint)_rooms.Length || _rooms[at] is not { } rn || _w is null || (uint)at >= (uint)_w.Buildings.Count) return; var s = _w.Buildings[at]; var (n, c) = MathF.SinCos(s.Yaw); float mx = ux * c - uz * n, mz = ux * n + uz * c; var p = PlanOf(rn); if (p is null || b.Room is < 1 or > 32) return; var o = p.F.Rooms[b.Room - 1].Outline; float nx = b.FloorX + mx * kn, nz = b.FloorZ + mz * kn; if (!RoomFile.Inside(nx, nz, o, 0)) return; b.FloorX = nx; b.FloorZ = nz; var wp = World(s, nx, nz); b.X = b.LastX = wp.X; b.Z = b.LastZ = wp.Y; }
        else { float nx = b.X + ux * kn, nz = b.Z + uz * kn; if (_g.OwnerAt(nx, nz) != 0 || MathF.Abs(nx) > _g.Half - 2 || MathF.Abs(nz) > _g.Half - 2) return; b.X = b.LastX = nx; b.Z = b.LastZ = nz; }
        b.Cool = MathF.Max(b.Cool, 0.4f); Do(ref b, Act.Flinch);
    }
}

/// <summary>v0.1.2 (rooms W4): the rooms' part of a building as the window sees it.</summary>
internal static class RoomsShown
{
    public static BuildingNow WithRooms(this BuildingNow v, BattleSim sim, Structure s) => sim.RoomsView(v, s);
}
