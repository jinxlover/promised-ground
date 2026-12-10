using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Net;

// v0.3 (mp-netwar): the ground between the two PCs (plan 2.4, 2.7; docs/ONLINE.md 7 "Ready", "Pages", 7.1 "ground", "check"). Heights only, never soil.
// The host sends the rules' ground record (GroundBook) in every frame, in order; a guest that missed some (a rejoin after the ring moved on) is mended by pages.
// Pages are only ever sent where the guest's side watches the whole page now (except at a fresh start, tick 0), so a page never shows a trench or burrow the fog hides:
// a change made where that side doesn't watch is held back by the rules until it does (GroundBook), and a page is only compared once all of it is watched.

/// <summary>The host's side of the ground stream. Every member is called on the stepping thread, between steps (it reads the host's Earth).</summary>
public sealed class GroundSender
{
    private readonly BattleSim _war; private readonly Earth _earth; private readonly OnlineData.MatchData _m;
    private long _from; private bool _missed;
    private readonly long[] _markTick = new long[4096], _markNext = new long[4096]; private int _markN, _markAt;
    private readonly Queue<(int X, int Z)> _send = new(); private readonly HashSet<(int X, int Z)> _queued = [];
    private double _second; private int _sentThisSecond; private double _lastCheck;
    private (int X, int Z)[] _keys = new (int, int)[1024]; private int _keyCursor;

    /// <summary>The host's page keys now (0 when the read failed: it is tried next time).</summary>
    private int Keys()
    {
        try { var n = _earth.CopyPageKeys(_keys); if (n > _keys.Length) { _keys = new (int, int)[n + 1024]; n = Math.Min(_earth.CopyPageKeys(_keys), _keys.Length); } return n; }
        catch (Exception e) when (Raced(e)) { return 0; }
    }

    /// <summary>The host's Earth is the rules' and the window's (WarGround paints soil on it in its OnTick). The window must never do that while the link reads it (the host's
    /// MayStep, BeforeStep, AfterStep and the step itself never overlap the parts' OnTick: mp-warwin's loop keeps it). Should a read still meet a page being added, it is given up
    /// and tried next time instead of ending the game (review 7).</summary>
    private static bool Raced(Exception e) => e is InvalidOperationException or IndexOutOfRangeException or NullReferenceException or ArgumentException or KeyNotFoundException;
    private readonly HashSet<(int X, int Z)> _touched = []; private readonly uint[] _heights = new uint[Earth.PageCells * Earth.PageCells];
    private readonly GroundOp[] _ops = new GroundOp[Wire.MostGroundOps];
    private readonly PackW _w = new(1 << 18); private readonly Squeeze _squeeze = new();

    public GroundSender(BattleSim war, OnlineData.MatchData m) { _war = war; _earth = war.Earth; _m = m; _from = war.GroundBook?.Next ?? 0; }

    /// <summary>Where the record stands, to go back to when a frame that was made is not sent after all.</summary>
    public readonly record struct Mark(long From, int MarkAt, int MarkN, bool Missed);
    public Mark Save() => new(_from, _markAt, _markN, _missed);
    public void Restore(in Mark m) { _from = m.From; _markAt = m.MarkAt; _markN = m.MarkN; _missed = m.Missed; }

    /// <summary>Pages wait to be sent (the guest shows "Catching up").</summary>
    public bool Sending => _send.Count > 0;

    /// <summary>A fresh war (tick 0) or a war just loaded: the record starts now.</summary>
    public void Begin() { _from = _war.GroundBook?.Next ?? 0; _markN = 0; _missed = false; ClearQueue(); }

    /// <summary>The guest came back holding every frame up to <paramref name="lastTick"/>: go on from the record as it stood then. A tick older than the kept marks, or a
    /// record that moved on too far: what was missed is mended by pages where the guest watches (the checksums find the rest when they are watched).</summary>
    public bool Rejoin(long lastTick)
    {
        ClearQueue(); var found = false;
        for (var i = 0; i < _markN; i++) { var k = (_markAt - 1 - i + _markTick.Length) % _markTick.Length; if (_markTick[k] <= lastTick) { _from = _markNext[k]; found = true; break; } }
        if (!found || lastTick < 0) { _from = _war.GroundBook?.Next ?? 0; _missed = true; return false; }
        return true;
    }

    /// <summary>The changes since the last frame into the frame (section "ground"): varint n, n x (u8 kind, f32 x, z, a..f, u8 flags). Then marks where the record stands at this tick.</summary>
    public void Ops(PackW w, long tick)
    {
        var n = 0; if (_war.GroundBook is { } book && !book.Copy(ref _from, _ops, out n)) _missed = true;
        w.VarU((ulong)n); for (var i = 0; i < n; i++)
        {
            ref readonly var o = ref _ops[i]; w.U8((byte)o.Kind); w.F32(o.X); w.F32(o.Z); w.F32(o.A); w.F32(o.B); w.F32(o.C); w.F32(o.D); w.F32(o.E); w.F32(o.F); w.U8(o.Flags);
            if (_touched.Count < 4096) _touched.Add(PageOf(o.X, o.Z));
        }
        _markTick[_markAt] = tick; _markNext[_markAt] = _from; _markAt = (_markAt + 1) % _markTick.Length; _markN = Math.Min(_markN + 1, _markTick.Length);
    }

    /// <summary>Every match.checksumSeconds (or at once after a miss): hashes of pages the guest watches whole, the lately changed first, then the rest in turn (section "check"):
    /// u16 n, n x (i32 x, i32 z, u64 hash). The guest answers with a Ready of the pages that differ. Call inside ViewFrom(far). False: nothing written (not due).</summary>
    public bool Check(PackW w, byte section, double now, IWar view)
    {
        if (now - _lastCheck < Math.Max(0.5f, _m.ChecksumSeconds) && !_missed) return false; _lastCheck = now; _missed = false;
        var all = Keys();
        var most = Math.Clamp(_m.CheckPages, 1, 4096); w.U8(section); var at = w.BeginLength(); var countAt = w.Length; w.U16(0); var n = 0;
        try
        {
            foreach (var p in _touched) { if (n == most) break; if (Watched(view, p.X, p.Z) && _earth.HeightHash(p.X, p.Z) is var h and not 0) { Entry(w, p.X, p.Z, h); n++; } }
            for (var tried = 0; tried < Math.Min(all, 4 * most) && n < most; tried++)
            {
                if (all == 0) break; _keyCursor %= all; var p = _keys[_keyCursor++]; if (Watched(view, p.X, p.Z)) { Entry(w, p.X, p.Z, _earth.HeightHash(p.X, p.Z)); n++; }
            }
        }
        catch (Exception e) when (Raced(e)) { } // the entries written so far stand (each is written only after its hash was read)
        _touched.Clear();
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(w.Buffer.AsSpan(countAt, 2), (ushort)n); w.EndLength(at); return true;
        static void Entry(PackW w, int x, int z, ulong h) { w.I32(x); w.I32(z); w.U64(h); }
    }

    /// <summary>The guest's whole ground (its first Ready after a start or rejoin): queue every page of ours whose heights differ (a page it didn't list counts as differing).
    /// <paramref name="fresh"/>: tick 0 of a new war, every such page goes; else only pages the guest watches whole (call inside ViewFrom(far)).</summary>
    public void First(IReadOnlyList<(int X, int Z, ulong Hash)> theirs, bool fresh, IWar view)
    {
        FirstReady = false; var known = new Dictionary<(int, int), ulong>(theirs.Count); foreach (var t in theirs) known[(t.X, t.Z)] = t.Hash;
        var n = Keys();
        try { for (var i = 0; i < n; i++) { var p = _keys[i]; if ((fresh || Watched(view, p.X, p.Z)) && known.GetValueOrDefault(p) != _earth.HeightHash(p.X, p.Z)) Queue(p); } }
        catch (Exception e) when (Raced(e)) { _missed = true; } // what wasn't compared is found by the next check
    }

    /// <summary>The guest's answer to a check: the pages that differed there, each once. Only pages it watches whole are compared (call inside ViewFrom(far)), before any hashing.</summary>
    public void Answered(IReadOnlyList<(int X, int Z, ulong Hash)> theirs, IWar view)
    {
        try { foreach (var t in theirs) { if (!Watched(view, t.X, t.Z)) continue; var mine = _earth.HeightHash(t.X, t.Z); if (mine != 0 && mine != t.Hash) Queue((t.X, t.Z)); } }
        catch (Exception e) when (Raced(e)) { _missed = true; }
    }

    /// <summary>True until the guest's first Ready after a start or rejoin has been taken: that one is its whole ground, later ones answer a check.</summary>
    public bool FirstReady { get; set; } = true;

    /// <summary>Sends waiting pages, at most match.pagesPerSecond messages a second, each at most match.pagesPerMessage pages (Pages: u8 last, u16 n, n x (i32 x, i32 z, 4096 x u32)), Brotli.
    /// Call right after a frame went (so a page holds exactly what the frames so far made of it). Returns how many messages went.</summary>
    public int SendPages(IPipe pipe, double now)
    {
        if (_send.Count == 0) return 0; if (now - _second >= 1) { _second = now; _sentThisSecond = 0; }
        var went = 0; var most = Math.Clamp(_m.PagesPerSecond, 1, 1000);
        while (_send.Count > 0 && _sentThisSecond < most)
        {
            _w.Clear(); _w.U8(0); _w.U16(0); var countAt = 1; var n = 0;
            while (_send.Count > 0 && n < Math.Clamp(_m.PagesPerMessage, 1, Wire.MostPagesPerMessage))
            {
                var p = _send.Dequeue(); _queued.Remove(p); bool got; try { got = _earth.CopyHeights(p.X, p.Z, _heights); } catch (Exception e) when (Raced(e)) { _missed = true; got = false; } if (!got) continue;
                _w.I32(p.X); _w.I32(p.Z); foreach (var h in _heights) _w.U32(h); n++;
            }
            if (n == 0) break; _w.Buffer[0] = _send.Count == 0 ? (byte)1 : (byte)0; System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(_w.Buffer.AsSpan(countAt, 2), (ushort)n);
            var packed = _squeeze.Pack(_w.Written); var msg = new byte[2 + packed.Length]; msg[0] = (byte)FrameKind.Pages; msg[1] = (byte)FrameFlags.Brotli; packed.CopyTo(msg.AsSpan(2));
            if (!pipe.Send(msg)) break; _sentThisSecond++; went++;
        }
        return went;
    }

    private void Queue((int X, int Z) p) { if (_queued.Add(p)) _send.Enqueue(p); }
    private void ClearQueue() { _send.Clear(); _queued.Clear(); FirstReady = true; }

    /// <summary>The page (16 m, Earth.PageMetres) a point lies in.</summary>
    public static (int X, int Z) PageOf(double x, double z) => ((int)Math.Floor(x / Earth.PageMetres), (int)Math.Floor(z / Earth.PageMetres));

    /// <summary>The guest's side watches all of this page now: its middle and its four corners.</summary>
    private static bool Watched(IWar view, int px, int pz)
    {
        float x0 = (float)(px * Earth.PageMetres), z0 = (float)(pz * Earth.PageMetres), s = (float)Earth.PageMetres;
        return view.WatchedAt(x0 + s / 2, z0 + s / 2) && view.WatchedAt(x0 + 0.1f, z0 + 0.1f) && view.WatchedAt(x0 + s - 0.1f, z0 + 0.1f) && view.WatchedAt(x0 + 0.1f, z0 + s - 0.1f) && view.WatchedAt(x0 + s - 0.1f, z0 + s - 0.1f);
    }
}

/// <summary>The guest's side of the ground stream: its Ready, the pages and changes it takes, the checks it compares. Called where the guest's ground may change (its Step, or
/// RemoteWar.Make before the window has the war).</summary>
public static class GroundTaker
{
    /// <summary>A Ready of the whole ground: u64 whole hash, u32 n, n x (i32 x, i32 z, u64 hash); n 0 when there are more than Wire.MostReadyPages.</summary>
    public static void Ready(PackW w, Earth earth)
    {
        FrameWriter.Head(w, FrameKind.Ready); w.U64(earth.HeightHash()); var keys = new (int X, int Z)[Math.Max(16, earth.PageCount + 64)]; var n = earth.CopyPageKeys(keys);
        if (n > Wire.MostReadyPages || n > keys.Length) { w.U32(0); return; } w.U32((uint)n); for (var i = 0; i < n; i++) { w.I32(keys[i].X); w.I32(keys[i].Z); w.U64(earth.HeightHash(keys[i].X, keys[i].Z)); }
    }

    /// <summary>A Ready answering a check: only the pages that differed, with our hashes (the whole hash 0).</summary>
    public static void Differ(PackW w, IReadOnlyList<(int X, int Z, ulong Hash)> differ)
    {
        FrameWriter.Head(w, FrameKind.Ready); w.U64(0); var n = Math.Min(differ.Count, Wire.MostReadyPages); w.U32((uint)n); for (var i = 0; i < n; i++) { w.I32(differ[i].X); w.I32(differ[i].Z); w.U64(differ[i].Hash); }
    }

    /// <summary>Reads a Ready (host side): the guest's pages (none: it had too many to list, so every page of ours is sent). Only the first <paramref name="most"/> are kept; the
    /// count is checked against the bytes that came before anything is made.</summary>
    public static List<(int X, int Z, ulong Hash)> ReadReady(PackR r, int most)
    {
        r.U64(); var n = (int)Math.Min(r.U32(), (uint)Wire.MostReadyPages + 1); if (n > Wire.MostReadyPages || (long)n * 16 > r.Left) throw new BrokenFrame("ready");
        var keep = Math.Clamp(most, 0, n); var list = new List<(int, int, ulong)>(keep); for (var i = 0; i < keep; i++) list.Add((r.I32(), r.I32(), r.U64())); return list;
    }

    /// <summary>One ground change from a frame, checked: a kind this build knows, every number finite and the place inside the map (else dropped: false).</summary>
    public static bool ReadOp(PackR r, double half, out GroundOp op)
    {
        var kind = r.U8(); float x = r.F32(), z = r.F32(), a = r.F32(), b = r.F32(), c = r.F32(), d = r.F32(), e = r.F32(), f = r.F32(); var flags = r.U8();
        op = new GroundOp((GroundOpKind)kind, x, z, a, b, c, d, e, f, flags);
        return GroundOps.Known(kind) && float.IsFinite(x + z + a + b + c + d + e + f) && Math.Abs(x) <= half + 64 && Math.Abs(z) <= half + 64;
    }

    /// <summary>Reads one Pages message into whole pages (x, z, heights) taken from <paramref name="spare"/> buffers.</summary>
    public static bool ReadPages(PackR r, double half, List<(int X, int Z, uint[] Heights)> into, Stack<uint[]> spare)
    {
        var last = r.Bool(); var n = r.U16(); if (n > Wire.MostPagesPerMessage) throw new BrokenFrame("pages"); var most = (int)(half / Earth.PageMetres) + 4;
        for (var i = 0; i < n; i++)
        {
            int x = r.I32(), z = r.I32(); if (Math.Abs(x) > most || Math.Abs(z) > most) throw new BrokenFrame("page place");
            var h = spare.Count > 0 ? spare.Pop() : new uint[Earth.PageCells * Earth.PageCells]; for (var k = 0; k < h.Length; k++) h[k] = r.U32(); into.Add((x, z, h));
        }
        return last;
    }
}
