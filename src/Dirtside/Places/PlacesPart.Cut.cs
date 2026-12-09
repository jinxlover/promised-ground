using System.Diagnostics;
using System.Numerics;
using Dirtside.Live;
using Dirtside.Play;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Places;

/// <summary>v0.1.2 (cutaway W3, plan B17 3.5): the places' share of seeing inside buildings. Every building with a rooms file is kept in <see cref="CutAway.Table"/>;
/// its cut is decided and eased each frame (<see cref="CutAway"/>), and what stands in its rooms is drawn here: the eggs and young (whole, or broken once their bit is in
/// BuildingNow.EggsGone), our flag from a secured Warren's top or windows (BuildingNow.Flag), and the Hive's heart by the Hive's health. Until the rooms track fills
/// those members they are 0 and nothing special is drawn. Nothing here allocates per frame or per body: the table is made anew only when the places change.</summary>
public sealed partial class PlacesPart
{
    /// <summary>The models drawn in one rooms file's rooms: each egg point whole and broken, our flag, the heart's four (whole, hurt, torn, dead).</summary>
    private sealed class RoomPieces { public required KindDraw?[] Whole, Broken; public KindDraw? Flag; public KindDraw?[] Heart = []; }

    private CutTable _cut = CutTable.Empty; private RoomPieces?[] _piecesOf = []; private readonly Dictionary<RoomFile, RoomPieces> _pieceSets = []; private readonly List<KindDraw> _pieceKinds = [];
    private BuildingNow[]? _cutNow; private long _cutCopied = long.MinValue, _cutClock; private int _cutPiecesHash; private bool _cutStale = true;

    /// <summary>After each tick: the table made anew when the places changed; our men's highest floor in each; the rules' flag, eggs, fog and garrison each quarter second.</summary>
    private void CutTick(LiveContext c)
    {
        if (!_ordered || _cutStale) CutBuild(c);
        if (_cut.Count == 0) return;
        for (var i = 0; i < _cut.Count; i++) _cut.Items[i].OursLevel = -1; var me = (_war as ISideWar)?.PlayerSide ?? Side.Humans; // v0.2.1: "ours" is the player's side
        foreach (ref readonly var b in c.Sim.Bodies)
        {
            if (b.Side != me || b.Where != 6 || b.Within < 0 || b.Act == Act.Dead) continue; var i = _cut.Find(b.Within); if (i < 0) continue;
            ref var e = ref _cut.Items[i]; e.OursLevel = Math.Max(e.OursLevel, CutAway.LevelOf(e.Floors, b.Lift / e.Size));
        }
        if (_war is null || !CutAway.CopyDue(c.Sim.Tick, _cutCopied)) return; // review: was `Tick - _cutCopied < 5`, which wrapped on long.MinValue (copy now): the rules' flag, eggs and fog were never copied
        _cutCopied = c.Sim.Tick; _cutNow ??= new BuildingNow[IWar.MostBuildings + 64]; var n = _war.CopyBuildings(_cutNow);
        for (var j = 0; j < n; j++)
        {
            ref readonly var b = ref _cutNow[j]; var i = _cut.Find(b.Number); if (i < 0) continue; ref var e = ref _cut.Items[i];
            e.Ours = b.Side == me && b.Inside > 0; /* v0.2.1: the player's side */ e.Flag = b.Flag; e.EggsGone = b.EggsGone; e.Watched = b.Known && !b.LastSeen;
        }
    }

    /// <summary>The table of enterable buildings, made anew (keeping each one's cut, so a cut in progress goes on easing).</summary>
    private void CutBuild(LiveContext c)
    {
        _cutStale = false; var kinds = c.Sim.Kinds; var many = 0;
        for (var i = 0; i < _count; i++) if (RoomsOf(c, _view[i]) is not null) many++;
        var old = _cut; var table = many == 0 ? CutTable.Empty : new CutTable(many); var pieces = many == 0 ? [] : new RoomPieces?[many];
        for (var i = 0; i < _count; i++)
        {
            ref var v = ref _view[i]; if (RoomsOf(c, v) is not { } rooms) continue; var k = Pick(v.Kind < _ofSim.Count ? _ofSim[v.Kind] : null, v.Kind, v.Id); if (k?.Model is not { } m) continue;
            var size = v.Kind < _sizes.Count ? _sizes[v.Kind] : 1; var name = _test is { } t ? t.Kinds[v.Kind] : kinds[v.Kind].Name; var was = old.Find(v.Id);
            var e = new CutEntry
            {
                Id = v.Id, Side = v.Side, X = v.X, Z = v.Z, Foot = _held[i].Y, Top = m.Max.Y, Size = size, Radius = MathF.Max(MathF.Max(-m.Min.X, m.Max.X), MathF.Max(-m.Min.Z, m.Max.Z)) * size, Floors = rooms.Floors, Rooms = rooms,
                Open = name.EndsWith("_ruin", StringComparison.Ordinal), Cut = m.Max.Y, OursLevel = -1, Watched = v.Side == Side.Humans,
            };
            if (was >= 0) { ref readonly var o = ref old.Items[was]; e.Cut = Math.Clamp(o.Cut, 0, e.Top); e.Ours = o.Ours; e.Flag = o.Flag; e.EggsGone = o.EggsGone; e.Watched = o.Watched; }
            var slot = table.Count; if (table.Add(e)) pieces[slot] = PiecesOf(rooms);
        }
        _cut = table; _piecesOf = pieces; CutAway.Table = table; _cutCopied = long.MinValue;
    }

    /// <summary>The rooms file a place's model was built with, or null (not enterable, or a line piece). Looked up once per kind and its second model.</summary>
    private RoomFile? RoomsOf(LiveContext c, in PlaceView v)
    {
        var names = _test?.Kinds; if (names is null && (v.Kind >= c.Sim.Kinds.Count || !c.Sim.Kinds[v.Kind].IsPlace)) return null; if (names is not null && v.Kind >= names.Length) return null;
        var slot = v.Kind * 2 + (v.Id & 1); if (_roomsKinds != (names?.Length ?? c.Sim.Kinds.Count) || _roomsTest != (names is not null)) { _roomsKinds = names?.Length ?? c.Sim.Kinds.Count; _roomsTest = names is not null; _roomsOf = new (bool, RoomFile?)[_roomsKinds * 2]; }
        ref var r = ref _roomsOf[slot]; if (!r.Looked) r = (true, RoomFile.Of(RoomFile.FileOf(names?[v.Kind] ?? c.Sim.Kinds[v.Kind].Name, v.Id))); return r.Rooms;
    }
    private (bool Looked, RoomFile? Rooms)[] _roomsOf = []; private int _roomsKinds = -1; private bool _roomsTest;

    /// <summary>Loads (once per rooms file) the pieces its rooms hold; a missing model is simply not drawn.</summary>
    private RoomPieces PiecesOf(RoomFile rooms)
    {
        if (_pieceSets.TryGetValue(rooms, out var set)) return set;
        KindDraw? Piece(string name) { if (!PlaceModel.Exists(name)) return null; var k = Load(name); if (!_pieceKinds.Contains(k)) _pieceKinds.Add(k); return k; }
        set = new RoomPieces { Whole = [.. rooms.Eggs.Select(e => Piece(e.Piece))], Broken = [.. rooms.Eggs.Select(e => Piece(e.Piece + "_broken"))], Flag = rooms.Flags.Length > 0 ? Piece("our_flag") : null, Heart = rooms.Heart is { } h ? [.. h.Pieces.Select(Piece)] : [] };
        return _pieceSets[rooms] = set;
    }

    /// <summary>Once a frame, before the places are drawn: each enterable building's cut, decided and eased.</summary>
    private void CutFrame(LiveContext c, Vector3 eye)
    {
        var now = Stopwatch.GetTimestamp(); var dt = _cutClock == 0 ? 0 : (float)((now - _cutClock) / (double)Stopwatch.Frequency); _cutClock = now; dt = MathF.Min(dt, 0.25f);
        if (_cut.Count == 0) return; var look = InterfaceData.Now.Cutaway;
        for (var i = 0; i < _cut.Count; i++)
        {
            ref var e = ref _cut.Items[i]; var floors = e.Floors.Length; var size = e.Size > 1e-4f ? e.Size : 1;
            var middle = new Vector3((float)(e.X - c.OriginX), e.Foot + e.Top * size * 0.5f, (float)(e.Z - c.OriginZ)); var metres = Vector3.Distance(eye, middle);
            // In sight: ours always; theirs only where somebody of ours watches now, and not as last seen (fog). Asked only when close.
            e.Near = metres < look.From; var watched = e.Near && (e.Side == Side.Humans || e.Watched && (_war?.WatchedAt((float)e.X, (float)e.Z) ?? true));
            var chosen = e.Id == CutAway.Chosen; var picked = chosen || e.Id == CutAway.Hover; var ours = e.OursLevel >= 0 || e.Ours;
            var want = e.Top;
            if (CutAway.Shows(metres, look.From, watched, ours, picked, e.Open))
            {
                var steps = 0; if (chosen) { CutAway.Steps = CutAway.ClampSteps(CutAway.Steps, e.OursLevel, floors); steps = CutAway.Steps; }
                want = CutAway.HeightOf(e.Floors, CutAway.LevelFor(e.OursLevel, steps, floors), look.Above / size, e.Top);
            }
            e.Cut = e.Open ? e.Top : CutAway.Ease(e.Cut, want, dt, look.Ease, e.Top);
        }
    }

    /// <summary>A building that fell: a ruin is open, nothing to cut.</summary>
    private void CutFallen(int id) { var i = _cut.Find(id); if (i >= 0) { ref var e = ref _cut.Items[i]; e.Open = true; e.Cut = e.Top; } }

    /// <summary>The cut of a place's instance this frame, and its index in the table (-1: not enterable).</summary>
    private Vector4 CutOf(int id, out int index)
    {
        index = _cut.Find(id); if (index < 0) return default; ref readonly var e = ref _cut.Items[index];
        return CutAway.Instance(e.Cut, e.Top, InterfaceData.Now.Cutaway.Band / (e.Size > 1e-4f ? e.Size : 1));
    }

    /// <summary>What stands in a standing building's rooms: the eggs and young, our flag, the Hive's heart, each cut with the building.</summary>
    private void RoomPiecesDraw(int index, in PlaceView v, Vector3 at, float seed, ref int hash)
    {
        if (index < 0 || index >= _piecesOf.Length || _piecesOf[index] is not { } set || v.Built < 1) return; ref readonly var e = ref _cut.Items[index]; var rooms = e.Rooms!;
        var size = e.Size > 1e-4f ? e.Size : 1; var band = InterfaceData.Now.Cutaway.Band / size; var (s, co) = MathF.SinCos(v.Yaw);
        Vector3 World(float[] p) { var x = p[0] * size; var z = p[2] * size; return at + new Vector3(x * co + z * s, p[1] * size, -x * s + z * co); }
        for (var j = 0; j < rooms.Eggs.Length && e.Near; j++) // review: what stands inside (eggs, young, the heart) only near the camera, where a cut can show it; the flag hangs outside, always
        {
            var egg = rooms.Eggs[j]; var gone = egg.Bit is >= 0 and < 32 && (e.EggsGone >> egg.Bit & 1) != 0; var k = gone ? set.Broken[j] : set.Whole[j]; if (k?.Model is not { } m) continue;
            Piece(k, m, World(egg.At), v.Yaw + egg.Yaw, size, seed + j * 0.137f, CutAway.Instance(e.Cut, e.Top, band, egg.At[1])); hash = hash * 31 + j * 2 + (gone ? 1 : 0);
        }
        if (e.Flag && set.Flag?.Model is { } fm)
            for (var j = 0; j < rooms.Flags.Length; j++)
            {
                var f = rooms.Flags[j]; var yaw = v.Yaw + (f.Out is { Length: >= 2 } o ? MathF.Atan2(o[0], o[1]) : 0);
                Piece(set.Flag, fm, World(f.At), yaw, size, seed + 0.5f + j * 0.21f, CutAway.Instance(e.Cut, e.Top, band, f.At[1])); hash = hash * 31 + 101 + j;
            }
        if (e.Near && rooms.Heart is { } heart && set.Heart.Length > 0)
        {
            var h = Math.Clamp(v.Health, 0, 1); var n = set.Heart.Length; var which = Math.Min(n - 1, h > 0.66f ? 0 : h > 0.33f ? 1 : h > 0.05f ? 2 : 3);
            if (set.Heart[which]?.Model is { } hm) { Piece(set.Heart[which]!, hm, World(heart.At), v.Yaw, size, seed + 0.9f, CutAway.Instance(e.Cut, e.Top, band, heart.At[1])); hash = hash * 31 + 211 + which; }
        }
        hash = hash * 31 + v.Id * 2 + (e.Near ? 1 : 0);
    }

    /// <summary>One piece standing in a room: grown pieces (eggs, young, the heart) drawn whole by growth order, ours (the flag) plain.</summary>
    private static void Piece(KindDraw k, PlaceModel m, Vector3 at, float yaw, float size, float seed, Vector4 cut)
    {
        var item = m.Grown ? GrownLook.Standing(at, yaw, 1, 1, seed % 1, size, 0) : new PlaceInstance { Place = new Vector4(at, yaw), State = new Vector4(1, 1, 0, 0), Move = new Vector4(0, 0, seed % 1, 0), Tint = new Vector4(0.9f, 0.8f, 0.7f, 0), Light = new Vector4(0, 0, size, 0) };
        item.Cut = cut; Add(k, item);
    }

    /// <summary>After the places are drawn: the room pieces' kept shadows are redrawn only when what stands in the rooms changed.</summary>
    private void PiecesSettle(int hash)
    {
        if (hash == _cutPiecesHash) return; _cutPiecesHash = hash; foreach (var k in _pieceKinds) k.StillChanged = true;
    }
}
