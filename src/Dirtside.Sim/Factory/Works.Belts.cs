using System.Runtime.InteropServices;

namespace Dirtside.Sim.Factory;

/// <summary>An item riding a belt, for a picture that wants them one by one.</summary>
public readonly record struct Riding(ushort Item, float X, float Z, float Lift, byte Dir);
/// <summary>A straight stretch of one run of belt, for the picture's painted tiles (Build 4): its run, its first (upstream) and last tile, which way it runs (as <see cref="Thing.Dir"/>),
/// how many tiles, and the stretch of its run's lanes it covers (Lo..Hi, counted back from the run's end, 240 a tile).</summary>
public readonly record struct BeltStrip(int Run, int FromTile, int ToTile, byte Dir, int Tiles, int Lo, int Hi);

// Belts are cut into runs of up to 32 tiles. Each of a run's two lanes keeps the gaps between its items, not their places, so a run costs the same
// whether it carries one item or a hundred: only the first gap that is still open shrinks. A tile is 240 long, an item 60; a plain belt moves 12 a tick.
public sealed partial class Works
{
    public const int TileLong = 240, ItemLong = 60, MostTiles = 32, Lane = 256;
    private enum End : byte { None, Run, Side, Splitter, Store }
    private struct BeltTile { public int Thing, Tile, Run, EndAt, Long, Speed; public byte Dir; public Does Does; }
    /// <summary>Power: the share of its speed it may move at (a war yard's runs get it from the war's net, the colony's are always 1); Carry: what is left of a step over.
    /// X0..Z1: the tiles it covers (its box, made with the run, so a picture can skip runs it doesn't see).</summary>
    private struct Run { public int First, Tiles, Long, Speed, To, ToAt; public End End; public byte ToLane; public bool Free; public float Power, Carry; public int X0, Z0, X1, Z1; }
    private struct LaneState { public int Head, Count, Open, Tail; }
    /// <summary>Half 0 is the tile further north or west. Filter: that item always goes to half 1, everything else to half 0.</summary>
    private struct Splitter { public int Thing, Out0, Out1, Filter; public byte Turn0, Turn1; }

    private readonly List<BeltTile> _tiles = []; private readonly int[] _belt; private readonly List<Splitter> _splitters = [];
    private Run[] _runs = new Run[256]; private LaneState[] _lanes = new LaneState[512]; private ushort[] _gap = new ushort[512 * Lane], _item = new ushort[512 * Lane];
    private int[] _runTile = new int[256 * MostTiles]; private int _runCount; private readonly Stack<int> _freeRuns = new(); private readonly List<int> _loose = [];
    private readonly List<(int Key, int Dist, ushort Item)> _looseItems = [];
    public int BeltTiles => _tiles.Count;
    public int Runs => _runCount - _freeRuns.Count;

    public int Ahead(int tile, int dir) => dir switch { 0 => tile + 1, 1 => tile + Map.N, 2 => tile - 1, _ => tile - Map.N };

    private void AddBelt(int thing)
    {
        ref var t = ref Things[thing]; var does = Of(thing).Does; var tile = Map.At(t.X, t.Z);
        if (does == Does.Splitter)
        {
            t.Slot = _splitters.Count; _splitters.Add(new Splitter { Thing = thing, Filter = t.Param, Out0 = -1, Out1 = -1 }); LoosenAround(tile); LoosenAround(Map.At(t.X + t.W - 1, t.Z + t.H - 1)); return;
        }
        t.Slot = _tiles.Count; _tiles.Add(new BeltTile { Thing = thing, Tile = tile, Run = -1, Dir = t.Dir, Does = does, Long = TileLong, Speed = Of(thing).Speed }); _belt[tile] = _tiles.Count; _loose.Add(t.Slot); LoosenAround(tile);
        if (t.Partner >= 0 && _things[t.Partner].Live) Loosen(_things[t.Partner].Slot);
    }
    private void LoosenAround(int tile) { for (var d = 0; d < 4; d++) Loosen(_belt[Ahead(tile, d)] - 1); }
    private void Loosen(int slot)
    {
        if (slot < 0) return; var r = _tiles[slot].Run; if (r < 0) return; ref var run = ref _runs[r]; var tiles = CollectionsMarshal.AsSpan(_tiles);
        for (var lane = 0; lane < 2; lane++)
        {
            ref var s = ref _lanes[r * 2 + lane]; var b = (r * 2 + lane) * Lane + s.Head; var at = 0; var k = run.Tiles - 1;
            for (var i = 0; i < s.Count; i++)
            {
                at += _gap[b + i]; while (k > 0 && at >= tiles[_runTile[r * MostTiles + k]].EndAt + tiles[_runTile[r * MostTiles + k]].Long) k--;
                var q = _runTile[r * MostTiles + k]; _looseItems.Add((q * 2 + lane, at - tiles[q].EndAt, _item[b + i])); at += ItemLong;
            }
            s = default;
        }
        for (var i = 0; i < run.Tiles; i++) { var q = _runTile[r * MostTiles + i]; tiles[q].Run = -1; _loose.Add(q); }
        run.Free = true; _freeRuns.Push(r);
    }

    private void DropBelt(int slot)
    {
        Loosen(slot); ref var t = ref CollectionsMarshal.AsSpan(_tiles)[slot]; t.Does = Does.Grave; _belt[t.Tile] = 0;
        for (var i = _looseItems.Count - 1; i >= 0; i--) if (_looseItems[i].Key >> 1 == slot) { Spare(_looseItems[i].Item, 1); _looseItems.RemoveAt(i); }
    }

    /// <summary>The tile a belt hands on to, or -1. A bridge hands on to its far end.</summary>
    private int NextTile(in BeltTile b)
    {
        if (b.Does != Does.BridgeIn) return Ahead(b.Tile, b.Dir);
        var p = _things[b.Thing].Partner; return p >= 0 && _things[p].Live ? Map.At(_things[p].X, _things[p].Z) : -1;
    }
    /// <summary>The belt that flows straight into this one (from behind, or the only one, round a corner), or -1. Others load from the side.</summary>
    private int Main(int slot)
    {
        var b = _tiles[slot]; if (b.Does == Does.BridgeOut) { var p = _things[b.Thing].Partner; return p >= 0 && _things[p].Live ? _things[p].Slot : -1; }
        int back = -1, side = -1, sides = 0;
        for (var d = 0; d < 4; d++)
        {
            if (d == ((b.Dir + 2) & 3)) continue; var from = b.Tile - (Ahead(b.Tile, d) - b.Tile); var top = Map.Top[from] - 1;   // a neighbour whose way d leads here
            if (top >= 0 && _things[top].Live && Of(top).Does == Does.Splitter && _things[top].Dir == d) { if (d == b.Dir) return -1; sides++; side = -1; continue; }
            var q = _belt[from] - 1; if (q < 0 || _tiles[q].Dir != d || _tiles[q].Does == Does.BridgeIn) continue; if (d == b.Dir) back = q; else { sides++; side = q; }
        }
        return back >= 0 ? back : sides == 1 ? side : -1;
    }

    private void SettleBelts()
    {
        if (_loose.Count > 0)
        {
            _loose.Sort(); _looseItems.Sort(static (a, b) => a.Key != b.Key ? a.Key.CompareTo(b.Key) : a.Dist.CompareTo(b.Dist)); var chain = new List<int>(); var tiles = CollectionsMarshal.AsSpan(_tiles);
            foreach (var s in _loose)
            {
                if (tiles[s].Run >= 0 || tiles[s].Does == Does.Grave) continue; var start = s;
                for (var guard = 0; guard < 100000; guard++) { var m = Main(start); if (m < 0 || tiles[m].Run >= 0 || m == s) break; start = m; }
                for (var c = start; c >= 0 && tiles[c].Run < 0;)
                {
                    chain.Clear(); var len = 0; var n = c;
                    while (n >= 0 && tiles[n].Run < 0 && !chain.Contains(n))
                    {
                        var next = NextTile(tiles[n]); var l = TileLong;
                        if (tiles[n].Does == Does.BridgeIn && next >= 0) l = TileLong * (Math.Abs(next % Map.N - tiles[n].Tile % Map.N) + Math.Abs(next / Map.N - tiles[n].Tile / Map.N));
                        if (len + l > MostTiles * TileLong) break;
                        tiles[n].Long = l; len += l; chain.Add(n); var q = next >= 0 ? _belt[next] - 1 : -1; n = q >= 0 && Main(q) == n ? q : -1; if (n >= 0 && tiles[n].Speed != tiles[chain[0]].Speed) break;
                    }
                    MakeRun(chain, len); c = n;
                }
            }
            _loose.Clear(); _looseItems.Clear();
        }
        LinkRuns();
    }

    private void MakeRun(List<int> chain, int len)
    {
        if (!_freeRuns.TryPop(out var r))
        {
            r = _runCount++;
            if (r == _runs.Length) { Array.Resize(ref _runs, r * 2); Array.Resize(ref _lanes, r * 4); Array.Resize(ref _gap, r * 4 * Lane); Array.Resize(ref _item, r * 4 * Lane); Array.Resize(ref _runTile, r * 2 * MostTiles); }
        }
        _runs[r] = new Run { First = chain[0], Tiles = chain.Count, Long = len, Speed = _tiles[chain[0]].Speed, Power = Yard ? _runs[r].Power : 1, X0 = int.MaxValue, Z0 = int.MaxValue, X1 = int.MinValue, Z1 = int.MinValue };
        var tiles = CollectionsMarshal.AsSpan(_tiles); var end = 0; ref var made = ref _runs[r];
        for (var i = chain.Count - 1; i >= 0; i--)
        {
            ref var t = ref tiles[chain[i]]; t.Run = r; t.EndAt = end; end += t.Long; _runTile[r * MostTiles + i] = chain[i]; int x = t.Tile % Map.N, z = t.Tile / Map.N;
            made.X0 = Math.Min(made.X0, x); made.X1 = Math.Max(made.X1, x); made.Z0 = Math.Min(made.Z0, z); made.Z1 = Math.Max(made.Z1, z);
        }
        Span<int> at = stackalloc int[Lane]; Span<ushort> what = stackalloc ushort[Lane];
        for (var lane = 0; lane < 2; lane++)
        {
            var n = 0;
            for (var i = chain.Count - 1; i >= 0; i--)
            {
                var key = chain[i] * 2 + lane; int lo = 0, hi = _looseItems.Count; while (lo < hi) { var mid = (lo + hi) / 2; if (_looseItems[mid].Key < key) lo = mid + 1; else hi = mid; }
                for (; lo < _looseItems.Count && _looseItems[lo].Key == key; lo++)
                {
                    if ((n + 1) * ItemLong > len) { Ledger.Lost[_looseItems[lo].Item]++; continue; }
                    at[n] = tiles[chain[i]].EndAt + _looseItems[lo].Dist; what[n++] = _looseItems[lo].Item;
                }
            }
            for (int i = n - 1, most = len - ItemLong; i >= 0; i--, most -= ItemLong) { at[i] = Math.Min(at[i], most); most = at[i]; }
            var pos = 0; var b = (r * 2 + lane) * Lane;
            for (var i = 0; i < n; i++) { var p = Math.Max(pos, at[i]); _gap[b + i] = (ushort)(p - pos); _item[b + i] = what[i]; pos = p + ItemLong; }
            _lanes[r * 2 + lane] = new LaneState { Count = n, Tail = len - pos };
        }
    }

    private void LinkRuns()
    {
        for (var r = 0; r < _runCount; r++)
        {
            ref var run = ref _runs[r]; if (run.Free) continue; var lastSlot = _runTile[r * MostTiles + run.Tiles - 1]; var b = _tiles[lastSlot]; run.End = End.None; var next = NextTile(b); if (next < 0) continue;
            var q = _belt[next] - 1;
            if (q >= 0)
            {
                var d = _tiles[q].Dir; if (Main(q) == lastSlot) { run.End = End.Run; run.To = _tiles[q].Run; continue; }
                if (d == ((b.Dir + 2) & 3) || d == b.Dir || _tiles[q].Does == Does.BridgeOut) continue;
                run.End = End.Side; run.To = _tiles[q].Run; run.ToLane = (byte)(b.Dir == ((d + 1) & 3) ? 0 : 1); run.ToAt = _tiles[q].EndAt + _tiles[q].Long - TileLong / 2 - ItemLong / 2; continue;
            }
            var top = Map.Top[next] - 1; if (top < 0 || !_things[top].Live) continue; var does = Of(top).Does;
            if (does == Does.Splitter && _things[top].Dir == b.Dir) { run.End = End.Splitter; run.To = _things[top].Slot; }
            else if (does == Does.Store && Of(top).Name == "heap") { run.End = End.Store; run.To = _things[top].Slot; }
        }
        foreach (ref var s in CollectionsMarshal.AsSpan(_splitters))
        {
            var t = _things[s.Thing]; s.Out0 = Start(Ahead(Map.At(t.X, t.Z), t.Dir), t.Dir); s.Out1 = Start(Ahead(Map.At(t.X + t.W - 1, t.Z + t.H - 1), t.Dir), t.Dir);
        }
        int Start(int tile, int dir) { var q = _belt[tile] - 1; return q >= 0 && _tiles[q].Dir != ((dir + 2) & 3) && _runs[_tiles[q].Run].First == q ? _tiles[q].Run : -1; }
    }

    private void StepBelts()
    {
        for (var r = 0; r < _runCount; r++)
        {
            ref var run = ref _runs[r]; if (run.Free || run.Power <= 0) continue; run.Carry += run.Speed * run.Power; var step = (int)run.Carry; run.Carry -= step; if (step <= 0) continue;
            if (_lanes[r * 2].Count > 0) StepLane(ref run, r * 2, step);
            if (_lanes[r * 2 + 1].Count > 0) StepLane(ref run, r * 2 + 1, step);
        }
    }

    private void StepLane(ref Run run, int l, int step)
    {
        ref var s = ref _lanes[l]; var b = l * Lane + s.Head;
        if (_gap[b] == 0 && run.End != End.None && HandOn(ref run, l & 1, _item[b]))
        {
            s.Head++; s.Count--; s.Open = 0; if (s.Count == 0) { s.Head = 0; s.Tail = run.Long; return; }
            b++; _gap[b] += ItemLong;
        }
        var left = step; var i = s.Open;
        while (i < s.Count)
        {
            int g = _gap[b + i]; if (g == 0) { i++; continue; }
            if (g > left) { _gap[b + i] = (ushort)(g - left); s.Tail += left; break; }
            _gap[b + i] = 0; s.Tail += g; left -= g; i++; if (left == 0) break;
        }
        s.Open = i;
    }

    private bool HandOn(ref Run run, int lane, ushort item)
    {
        switch (run.End)
        {
            case End.Run: return Accept(run.To * 2 + lane, item);
            case End.Side: return Insert(run.To * 2 + run.ToLane, run.ToAt, item, ItemLong / 2);
            case End.Store: { var s = _stores[run.To]; if (!s.Wants(item)) return false; s.Put(item, 1); return true; }
            case End.Splitter:
            {
                ref var s = ref CollectionsMarshal.AsSpan(_splitters)[run.To];
                if (s.Filter > 0) { var to = s.Filter == item ? s.Out1 : s.Out0; return to >= 0 && Accept(to * 2 + lane, item); }
                ref var turn = ref s.Turn0; if (lane == 1) turn = ref s.Turn1; int first = turn == 0 ? s.Out0 : s.Out1, second = turn == 0 ? s.Out1 : s.Out0;
                if (first >= 0 && Accept(first * 2 + lane, item)) { turn ^= 1; return true; }
                return second >= 0 && Accept(second * 2 + lane, item);
            }
            default: return false;
        }
    }

    /// <summary>At the very start of a lane.</summary>
    private bool Accept(int l, ushort item)
    {
        ref var s = ref _lanes[l]; if (s.Count == 0) s = new LaneState { Tail = _runs[l >> 1].Long };
        if (s.Tail < ItemLong) return false; if (s.Head + s.Count >= Lane) Pack(l, ref s);
        var b = l * Lane + s.Head + s.Count; _gap[b] = (ushort)(s.Tail - ItemLong); _item[b] = item; s.Tail = 0; s.Open = Math.Min(s.Open, s.Count); s.Count++; return true;
    }
    private void Pack(int l, ref LaneState s) { var b = l * Lane; Array.Copy(_gap, b + s.Head, _gap, b, s.Count); Array.Copy(_item, b + s.Head, _item, b, s.Count); s.Head = 0; }

    /// <summary>Into the middle of a lane, its front <paramref name="at"/> from the end, give or take.</summary>
    private bool Insert(int l, int at, ushort item, int give)
    {
        ref var s = ref _lanes[l]; if (s.Count == 0) s = new LaneState { Tail = _runs[l >> 1].Long };
        var b = l * Lane + s.Head; int pos = 0, i = 0, space;
        for (; ; i++)
        {
            space = i < s.Count ? _gap[b + i] : s.Tail; if (space >= ItemLong && pos + space - ItemLong >= at - give) break; if (i == s.Count) return false;
            pos += space + ItemLong; if (pos > at + give) return false;
        }
        var p = Math.Clamp(at, pos, pos + space - ItemLong); if (Math.Abs(p - at) > give) return false;
        if (s.Head + s.Count >= Lane) { Pack(l, ref s); b = l * Lane; }
        for (var k = s.Count; k > i; k--) { _gap[b + k] = _gap[b + k - 1]; _item[b + k] = _item[b + k - 1]; }
        _gap[b + i] = (ushort)(p - pos); _item[b + i] = item; var behind = space - (p - pos) - ItemLong; if (i < s.Count) _gap[b + i + 1] = (ushort)behind; else s.Tail = behind;
        s.Count++; s.Open = Math.Min(s.Open, i); return true;
    }

    /// <summary>Puts one item on a belt tile, on the lane given.</summary>
    private bool PutOnBelt(int slot, int lane, int item) { var t = _tiles[slot]; return t.Run >= 0 && Insert(t.Run * 2 + lane, t.EndAt + t.Long - TileLong / 2 - ItemLong / 2, (ushort)item, 90); }
    /// <summary>For tests: lays one item on a belt from nowhere, and books it as brought.</summary>
    public bool Load(int slot, int lane, int item) { if (!PutOnBelt(slot, lane, item)) return false; Ledger.Brought[item]++; return true; }
    /// <summary>The lane further from something that puts things on a belt while facing <paramref name="dir"/>.</summary>
    private int FarLane(int slot, int dir) { var d = _tiles[slot].Dir; return dir == ((d + 1) & 3) ? 1 : dir == ((d + 3) & 3) ? 0 : 1; }

    /// <summary>Takes the first item on a tile that the spot wants (and the filter allows). 0 = none.</summary>
    private int TakeFromBelt(int slot, int filter, Spot to)
    {
        var t = _tiles[slot]; if (t.Run < 0) return 0; int lo = t.EndAt, hi = t.EndAt + t.Long;
        for (var lane = 0; lane < 2; lane++)
        {
            var l = t.Run * 2 + lane; ref var s = ref _lanes[l]; var b = l * Lane + s.Head; int pos = 0, asked = 0;
            for (var i = 0; i < s.Count; i++)
            {
                pos += _gap[b + i]; if (pos >= hi) break; var item = _item[b + i];
                if (pos + ItemLong / 2 >= lo && item != asked)
                {
                    if ((filter <= 0 || filter == item) && Wants(to, item))
                    {
                        var freed = _gap[b + i] + ItemLong; for (var k = i; k < s.Count - 1; k++) { _gap[b + k] = _gap[b + k + 1]; _item[b + k] = _item[b + k + 1]; }
                        s.Count--; if (i < s.Count) _gap[b + i] += (ushort)freed; else s.Tail += freed;
                        s.Open = Math.Min(s.Open, i); return item;
                    }
                    asked = item;
                }
                pos += ItemLong;
            }
        }
        return 0;
    }

    private void CountBelts(long[] held)
    {
        foreach (var i in _looseItems) held[i.Item]++;   // between being loosened and laid again
        for (var r = 0; r < _runCount; r++)
        {
            if (_runs[r].Free) continue;
            for (var l = r * 2; l < r * 2 + 2; l++) { ref var s = ref _lanes[l]; for (var i = 0; i < s.Count; i++) held[_item[l * Lane + s.Head + i]]++; }
        }
    }
    public int BeltItems { get { var n = 0; for (var r = 0; r < _runCount; r++) if (!_runs[r].Free) n += _lanes[r * 2].Count + _lanes[r * 2 + 1].Count; return n; } }

    private void ShowBelt(ref Thing t, ref PlaceView p)
    {
        var q = _tiles[t.Slot]; if (q.Run < 0) return; int n = 0, what = 0; var moves = false;
        for (var lane = 0; lane < 2; lane++)
        {
            ref var s = ref _lanes[q.Run * 2 + lane]; var b = (q.Run * 2 + lane) * Lane + s.Head; var pos = 0;
            for (var i = 0; i < s.Count; i++)
            {
                pos += _gap[b + i]; if (pos >= q.EndAt + q.Long) break;
                if (pos >= q.EndAt) { n++; if (what == 0) what = _item[b + i]; if (i >= s.Open) moves = true; }
                pos += ItemLong;
            }
        }
        p.Full = n * (float)ItemLong / (q.Long * 2); p.Holds = new Cargo((ushort)what, (ushort)n); p.Busy = moves ? 1 : 0;
    }

    // ---- Runs for the war and the picture (Build 4)

    /// <summary>How many places for runs there are (some may be free: <see cref="RunUsed"/>).</summary>
    public int RunSlots => _runCount;
    public bool RunUsed(int r) => (uint)r < (uint)_runCount && !_runs[r].Free;
    public int RunTiles(int r) => _runs[r].Tiles;
    /// <summary>The run a belt tile (its slot) is in now, or -1.</summary>
    public int RunOf(int slot) => (uint)slot < (uint)_tiles.Count ? _tiles[slot].Run : -1;
    /// <summary>A run's box in tiles (both ends included).</summary>
    public (int X0, int Z0, int X1, int Z1) RunBox(int r) { ref var run = ref _runs[r]; return (run.X0, run.Z0, run.X1, run.Z1); }
    /// <summary>The share of its speed a run may move at (a war yard: its grid's share and the belts' speed; 0 stands still with its items on it).</summary>
    public void SetRunPower(int r, float power) => _runs[r].Power = MathF.Max(0, power);
    public float RunPower(int r) => _runs[r].Power;
    /// <summary>Items on a run now, both lanes.</summary>
    public int RunItems(int r) => _lanes[r * 2].Count + _lanes[r * 2 + 1].Count;

    /// <summary>The straight stretches of every run, upstream first in each run, as many as fit. Nothing is allocated.</summary>
    public int Strips(Span<BeltStrip> into)
    {
        var n = 0; var tiles = CollectionsMarshal.AsSpan(_tiles);
        for (var r = 0; r < _runCount && n < into.Length; r++)
        {
            ref var run = ref _runs[r]; if (run.Free) continue; var a = 0;
            for (var i = 1; i <= run.Tiles && n < into.Length; i++)
            {
                if (i < run.Tiles && tiles[_runTile[r * MostTiles + i]].Dir == tiles[_runTile[r * MostTiles + a]].Dir) continue;
                ref var first = ref tiles[_runTile[r * MostTiles + a]]; ref var last = ref tiles[_runTile[r * MostTiles + i - 1]];
                into[n++] = new BeltStrip(r, first.Tile, last.Tile, first.Dir, i - a, last.EndAt, first.EndAt + first.Long); a = i;
            }
        }
        return n;
    }
    /// <summary>The items riding a stretch (both lanes), in the yard's own metres, as many as fit.</summary>
    public int StripRiders(in BeltStrip strip, Span<Riding> into)
    {
        var r = strip.Run; if (!RunUsed(r)) return 0; var n = 0;
        for (var lane = 0; lane < 2; lane++)
        {
            ref var s = ref _lanes[r * 2 + lane]; var b = (r * 2 + lane) * Lane + s.Head; var pos = 0;
            for (var i = 0; i < s.Count; i++)
            {
                pos += _gap[b + i]; var mid = pos + ItemLong / 2; pos += ItemLong; if (mid < strip.Lo) continue; if (mid >= strip.Hi) break; if (n == into.Length) return n; into[n++] = Rider(r, lane, mid, _item[b + i]);
            }
        }
        return n;
    }
    /// <summary>Where an item rides: the tile of its run that holds the place (counted back from the run's end) and its lane.</summary>
    private Riding Rider(int r, int lane, int mid, ushort item)
    {
        ref var run = ref _runs[r]; var tiles = CollectionsMarshal.AsSpan(_tiles); var k = run.Tiles - 1; while (k > 0 && mid >= tiles[_runTile[r * MostTiles + k]].EndAt + tiles[_runTile[r * MostTiles + k]].Long) k--;
        ref var t = ref tiles[_runTile[r * MostTiles + k]]; var f = (t.EndAt + t.Long - mid) / (float)TileLong; int dx = t.Dir == 0 ? 1 : t.Dir == 2 ? -1 : 0, dz = t.Dir == 1 ? 1 : t.Dir == 3 ? -1 : 0;
        var o = lane == 0 ? -0.24f : 0.24f; var x = Map.Wx(t.Tile % Map.N + 0.5 + dx * (f - 0.5) - dz * o); var z = Map.Wx(t.Tile / Map.N + 0.5 + dz * (f - 0.5) + dx * o);
        return new Riding(item, (float)x, (float)z, 0.8f, t.Dir);
    }

    /// <summary>Every item on the belts inside a square of the map (metres), for close pictures. Returns how many were written. Runs whose box lies outside are skipped whole (Build 4),
    /// so the cost is by the runs and items in view, not by all of them.</summary>
    public int Riders(double x0, double z0, double x1, double z1, Span<Riding> into)
    {
        var n = 0; var tiles = CollectionsMarshal.AsSpan(_tiles);
        for (var r = 0; r < _runCount; r++)
        {
            ref var run = ref _runs[r]; if (run.Free) continue; if (Map.Wx(run.X1 + 1) < x0 || Map.Wx(run.X0) > x1 || Map.Wx(run.Z1 + 1) < z0 || Map.Wx(run.Z0) > z1) continue;
            for (var lane = 0; lane < 2; lane++)
            {
                ref var s = ref _lanes[r * 2 + lane]; var b = (r * 2 + lane) * Lane + s.Head; var pos = 0; var k = run.Tiles - 1;
                for (var i = 0; i < s.Count; i++)
                {
                    pos += _gap[b + i]; var mid = pos + ItemLong / 2; while (k > 0 && mid >= tiles[_runTile[r * MostTiles + k]].EndAt + tiles[_runTile[r * MostTiles + k]].Long) k--;
                    ref var t = ref tiles[_runTile[r * MostTiles + k]]; var f = (t.EndAt + t.Long - mid) / (float)TileLong; int dx = t.Dir == 0 ? 1 : t.Dir == 2 ? -1 : 0, dz = t.Dir == 1 ? 1 : t.Dir == 3 ? -1 : 0;
                    var o = lane == 0 ? -0.24f : 0.24f; var x = Map.Wx(t.Tile % Map.N + 0.5 + dx * (f - 0.5) - dz * o); var z = Map.Wx(t.Tile / Map.N + 0.5 + dz * (f - 0.5) + dx * o); pos += ItemLong;
                    if (x < x0 || x > x1 || z < z0 || z > z1) continue; if (n == into.Length) return n;
                    var over = t.Does == Does.BridgeIn ? Math.Clamp(Math.Min(f, t.Long / (float)TileLong - f + 0.5f), 0, 1) : 0; into[n++] = new Riding(_item[b + i], (float)x, (float)z, 0.8f + (Of(t.Thing).Height > 2 ? 3.6f : -1.8f) * over, t.Dir);
                }
            }
        }
        return n;
    }

    // ---- What bugs and blasts do to belts (Build 4, the belt-bugs track: "we burn, they recycle")

    /// <summary>The tile of a run, counted from its upstream end (for bugs looking for a loaded belt).</summary>
    public int RunTile(int r, int i) => _tiles[_runTile[r * MostTiles + Math.Clamp(i, 0, _runs[r].Tiles - 1)]].Tile;

    /// <summary>Takes one item whose middle is on a belt tile (its slot), from either lane: <paramref name="item"/> only, or any if 0. Returns it, 0 if none. Booked as lost to the factory.</summary>
    private int TakeOnTile(int slot, int item)
    {
        var t = _tiles[slot]; if (t.Run < 0) return 0; int lo = t.EndAt, hi = t.EndAt + t.Long;
        for (var lane = 0; lane < 2; lane++)
        {
            var l = t.Run * 2 + lane; ref var s = ref _lanes[l]; var b = l * Lane + s.Head; var pos = 0;
            for (var i = 0; i < s.Count; i++)
            {
                pos += _gap[b + i]; var mid = pos + ItemLong / 2; if (mid >= hi) break; var what = _item[b + i];
                if (mid >= lo && (item <= 0 || what == item))
                {
                    var freed = _gap[b + i] + ItemLong; for (var k = i; k < s.Count - 1; k++) { _gap[b + k] = _gap[b + k + 1]; _item[b + k] = _item[b + k + 1]; }
                    s.Count--; if (i < s.Count) _gap[b + i] += (ushort)freed; else s.Tail += freed; s.Open = Math.Min(s.Open, i); if (s.Count == 0) { s.Head = 0; s.Tail = _runs[t.Run].Long; }
                    Ledger.Lost[what]++; return what;
                }
                pos += ItemLong;
            }
        }
        return 0;
    }

    /// <summary>A Porter lifts what rides on a belt tile into its load: up to <paramref name="most"/> items of one kind (the first it finds). Returns the kind (0: nothing there) and how many.</summary>
    public (int Item, int Many) LiftFrom(int slot, int most)
    {
        if ((uint)slot >= (uint)_tiles.Count || most <= 0) return (0, 0); var first = TakeOnTile(slot, 0); if (first == 0) return (0, 0); var n = 1;
        while (n < most && TakeOnTile(slot, first) != 0) n++; return (first, n);
    }

    /// <summary>A blast: everything riding a belt tile falls off it, counted by kind into <paramref name="fell"/> (kinds beyond it are only lost). How many fell.</summary>
    public int Spill(int slot, Span<int> fell)
    {
        if ((uint)slot >= (uint)_tiles.Count) return 0; var n = 0;
        for (var guard = 0; guard < 4 * MostTiles; guard++) { var item = TakeOnTile(slot, 0); if (item == 0) break; if (item < fell.Length) fell[item]++; n++; }
        // A tile next to one broken a moment before has no run until the next step: what rode on it waits among the loose items.
        for (var i = _looseItems.Count - 1; i >= 0; i--) { if (_looseItems[i].Key >> 1 != slot) continue; var item = _looseItems[i].Item; if (item < fell.Length) fell[item]++; Ledger.Lost[item]++; _looseItems.RemoveAt(i); n++; }
        return n;
    }
}
