using System.Numerics;
using Dirtside.Sim.Factory;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// Build 5 (C0; item 11). OWNER: the place-rules track (wave 3).
// Smart Deconstruct, as Factorio's deconstruction planner: the player drags a box, and WHERE THE DRAG STARTS DECIDES (the owner): started on a belt, only belts in the box go; on an
// inserter, only inserters; on a pole, only poles; on a wreck, only wrecks; on one of our buildings, only buildings of that kind (on a trench: only trench lines); on empty ground,
// everything of ours in the box (never the ship). A click is a box of nothing: it marks the one thing under it. Started on something already marked, the drag takes the marks off.
// Marking is free and at once. What never stood (an outline, a ghost) is cancelled at once, its price back in full (nothing, if it was never paid: item 9). What stood is Doomed:
// workers take it down (war.json deconstruct.perThing seconds of work, deconstruct.share of its price back): buildings and wrecks in gangs (BattleSim.War.Jobs.cs, builders W2),
// belts, inserters and poles one worker each (here). A work of the AI commander's that is deconstructed is never laid again (its line is left). It replaces "Take it down".
// v0.1.1 (track bugrules, A1.10): an open bug hole in the box (or one the drag starts on) is marked too; a team of Engineers fills it (BattleSim.War.BugRules.cs).
// One thread, except the readers marked "any thread". Nothing is made while the war runs.
public sealed partial class BattleSim
{
    /// <summary>Team codes for a worker taking up a marked belt or inserter (DoomBase + yard &lt;&lt; 20 | thing) or pole (PoleDoomBase + pole); above every other code (Stretches.cs).</summary>
    internal const int DoomBase = 1 << 26, PoleDoomBase = DoomBase + (1 << 23);
    /// <summary>What a drag started on (decided by the rules from its first point).</summary>
    private enum From : byte { Everything, Belts, Inserters, Poles, Wrecks, Building, Holes } // v0.1.1: Holes, the bugs' holes Engineers fill
    private enum MarkDo : byte { Count, Mark, Unmark }
    /// <summary>By worker place: seconds of work done on the belt, inserter or pole he takes up.</summary>
    private readonly float[] _oddWork = new float[WorkerSlots];

    /// <summary>By good: the parts of a price owed back that are not yet a whole piece (a belt's 2 iron times deconstruct.share 0.25 is half an iron): paid out once whole.</summary>
    [Save.Grows] private readonly float[] _owed = new float[WarState.Goods];

    /// <summary>A share of a price comes back to the ship; what is less than a whole piece waits in _owed for the next.</summary>
    private void PayShare(in Cost price, float share)
    {
        var w = _w!; for (var g = 1; g < WarState.Goods; g++) { _owed[g] += price[(Good)g] * share; var n = (int)_owed[g]; if (n <= 0) continue; _owed[g] -= n; w.Ship.Has[g] += n; w.Out[(int)Side.Humans, g] -= n; }
    }

    private static readonly string[] FromWords = ["things", "belts", "inserters", "poles", "wrecks", "", "bug holes"];

    /// <summary>The Deconstruct order. Group a building's number: marks (with Then: unmarks) that one building (its panel's button). Group -1: the box from X, Z (where the drag
    /// started) to ToX, ToZ; Then takes the marks off what the drag started on. One thread.</summary>
    private void DeconstructOrder(in Told o)
    {
        if (_w is not { } w) return;
        if (o.Group >= 0) { if (Find(o.Group) is { Side: Side.Humans, Ruin: false } s && s != w.Ship) { if (o.Then) Unmark(s); else Mark(s); } else if (Find(o.Group) is { } h && OpenHole(h)) { if (o.Then) Unmark(h); else MarkHole(h); } return; } // v0.1.1: a bug hole's too
        Walk(o.X, o.Z, o.ToX, o.ToZ, o.Then ? MarkDo.Unmark : MarkDo.Mark, default, out _);
    }

    /// <summary>Marks (or, started on something marked, unmarks) what lies in the box X, Z to ToX, ToZ: where it starts decides. One thread.</summary>
    internal void MarkDeconstruct(float x, float z, float toX, float toZ, byte startKind) => Walk(x, z, toX, toZ, MarkDo.Mark, default, out _);

    /// <summary>What a drag would do now, and where each thing it would mark stands (as many as fit). Any thread: reads only.</summary>
    public DeconstructGuess GuessDeconstruct(float x, float z, float toX, float toZ, Span<Vector2> at)
    {
        if (_w is null || !float.IsFinite(x + z + toX + toZ)) return default; var n = Walk(x, z, toX, toZ, MarkDo.Count, at, out var words); return new DeconstructGuess(n.Count, words, n.Unmark);
    }

    /// <summary>The one walk the order, the preview and the tests share, so the picture never says one thing while the rules do another. Count: how many things it marks, unmarks or
    /// cancels; Unmark: it takes marks off.</summary>
    private (int Count, bool Unmark) Walk(float x, float z, float toX, float toZ, MarkDo doing, Span<Vector2> at, out string words)
    {
        words = ""; if (_w is not { } w || !float.IsFinite(x + z + toX + toZ)) return (0, false);
        var from = StartAt(x, z, out var kind, out var marked); if (marked && doing == MarkDo.Mark) doing = MarkDo.Unmark; var unmark = doing == MarkDo.Unmark || doing == MarkDo.Count && marked;
        words = from == From.Building ? _d.Buildings[kind].Shown : FromWords[(int)from];
        float lx = MathF.Min(x, toX) - 0.25f, hx = MathF.Max(x, toX) + 0.25f, lz = MathF.Min(z, toZ) - 0.25f, hz = MathF.Max(z, toZ) + 0.25f; var n = 0;

        if (from is From.Everything or From.Building)
            for (var k = 0; k < w.Buildings.Count; k++)
            {
                var s = w.Buildings[k]; if (s.Side != Side.Humans || s.Ruin || s == w.Ship || from == From.Building && s.Kind != kind || (unmark ? !s.Doomed : s.Doomed)) continue;
                if (!Inside(s, lx, hx, lz, hz) && !(from == From.Building && Over(s, x, z))) continue; Put(at, ref n, s.X, s.Z);
                if (doing == MarkDo.Mark) Mark(s); else if (doing == MarkDo.Unmark) Unmark(s);
            }
        if (from is From.Everything or From.Belts or From.Inserters)
        {
            var y = Y; for (var k = 0; k < y.Count; k++)
            {
                ref var yd = ref y.Yards[k]; if (!yd.Used || y.Grids[k] is not { } g || yd.X + yd.Half < lx || yd.X - yd.Half > hx || yd.Z + yd.Half < lz || yd.Z - yd.Half > hz) continue;
                var (x0, z0) = Corner(k); int ax = Math.Max(0, (int)MathF.Floor((lx - x0) / YardCell)), bx = Math.Min(g.Map.N - 1, (int)MathF.Floor((hx - x0) / YardCell));
                int az = Math.Max(0, (int)MathF.Floor((lz - z0) / YardCell)), bz = Math.Min(g.Map.N - 1, (int)MathF.Floor((hz - z0) / YardCell));
                for (var cz = az; cz <= bz; cz++) for (var cx = ax; cx <= bx; cx++)
                {
                    var id = g.Map.Top[g.Map.At(cx, cz)] - 1; if (id < 0) continue; var name = g.Works.Of(id).Name; var belt = name == Catalog.Belt; if (!belt && name != Catalog.Arm) continue;
                    if (from == From.Belts && !belt || from == From.Inserters && belt || g.Works.Things[id].Gone) continue; var live = g.Works.Things[id].Live;
                    if (unmark ? !g.Doomed.Contains(id) : live && g.Doomed.Contains(id)) continue; var p = CellMid(k, cx, cz); if (p.X < lx || p.X > hx || p.Y < lz || p.Y > hz) continue; Put(at, ref n, p.X, p.Y);
                    if (doing == MarkDo.Mark) { if (live) g.Doomed.Add(id); else CancelGhost(k, g, id); } else if (doing == MarkDo.Unmark) g.Doomed.Remove(id);
                }
            }
        }
        if (from is From.Everything or From.Poles)
        {
            var p = P; for (var i = 0; i < p.PoleN; i++)
            {
                if (!p.PoleUsed[i] || p.PoleSide[i] != Side.Humans || (unmark ? !_poleDoomed[i] : _poleDoomed[i]) || p.PoleX[i] < lx || p.PoleX[i] > hx || p.PoleZ[i] < lz || p.PoleZ[i] > hz) continue; Put(at, ref n, p.PoleX[i], p.PoleZ[i]);
                if (doing == MarkDo.Mark) { if (p.PoleUp[i]) _poleDoomed[i] = true; else { if (!_poleUnpaid[i]) PayBack(Side.Humans, _d.Buildings[p.PoleKind[i]].Cost); CutPole(i); } }
                else if (doing == MarkDo.Unmark) _poleDoomed[i] = false;
            }
        }
        if (from is From.Everything or From.Holes) // v0.1.1 (A1.10): bug holes in the box (or the one the drag started on): Engineers fill them (BattleSim.War.BugRules.cs)
            for (var k = 0; k < w.Buildings.Count; k++)
            {
                var s = w.Buildings[k]; if (!OpenHole(s) || (unmark ? !s.Doomed : s.Doomed)) continue; var r = HoleRadius;
                if ((s.X + r < lx || s.X - r > hx || s.Z + r < lz || s.Z - r > hz) && !(from == From.Holes && OnHole(s, x, z))) continue; Put(at, ref n, s.X, s.Z);
                if (doing == MarkDo.Mark) MarkHole(s); else if (doing == MarkDo.Unmark) Unmark(s);
            }
        if (from is From.Everything or From.Wrecks)
            for (var r = 0; r < w.Wrecks.Length; r++)
            {
                ref var wr = ref w.Wrecks[r]; if (!wr.Used || wr.Doomed != unmark || wr.X < lx || wr.X > hx || wr.Z < lz || wr.Z > hz) continue; Put(at, ref n, wr.X, wr.Z);
                if (doing == MarkDo.Mark) wr.Doomed = true; else if (doing == MarkDo.Unmark) { wr.Doomed = false; wr.Work = 0; }
            }
        return (n, unmark);
    }

    private static void Put(Span<Vector2> into, ref int n, float x, float z) { if (n < into.Length) into[n] = new Vector2(x, z); n++; }

    /// <summary>v0.1.1: the point lies on a bug hole: in its mouth, a metre's grace.</summary>
    private bool OnHole(Structure s, float x, float z) { var r = HoleRadius + 1; return (s.X - x) * (s.X - x) + (s.Z - z) * (s.Z - z) <= r * r; }

    /// <summary>What lies where a drag starts: a belt or inserter (its yard cell), a wreck, a pole, one of our buildings (not the ship; a building before a line through it), or nothing
    /// (everything). Marked: that thing is marked already (then the drag takes marks off).</summary>
    private From StartAt(float x, float z, out int kind, out bool marked)
    {
        kind = -1; marked = false; var w = _w!;
        var k = YardAt(x, z); if (Grid(k) is { } g)
        {
            var (x0, z0) = Corner(k); int cx = (int)MathF.Floor((x - x0) / YardCell), cz = (int)MathF.Floor((z - z0) / YardCell);
            if (cx >= 0 && cz >= 0 && cx < g.Map.N && cz < g.Map.N && g.Map.Top[g.Map.At(cx, cz)] - 1 is >= 0 and var id && !g.Works.Things[id].Gone)
            {
                var name = g.Works.Of(id).Name; if (name == Catalog.Belt || name == Catalog.Arm) { marked = g.Doomed.Contains(id); return name == Catalog.Belt ? From.Belts : From.Inserters; }
            }
        }
        var wreck = WreckNear(x, z, 4); if (wreck >= 0) { foreach (ref readonly var r in w.Wrecks.AsSpan()) if (r.Used && r.Number == wreck) marked = r.Doomed; return From.Wrecks; }
        Span<int> near = stackalloc int[16]; var p = P; var pn = PolesNear(x, z, 2.5f, near, false); var best = -1; var bd = float.MaxValue;
        for (var j = 0; j < pn; j++) { var i = near[j]; var d2 = (p.PoleX[i] - x) * (p.PoleX[i] - x) + (p.PoleZ[i] - z) * (p.PoleZ[i] - z); if (p.PoleSide[i] == Side.Humans && d2 < bd) { bd = d2; best = i; } }
        if (best >= 0) { marked = _poleDoomed[best]; return From.Poles; }
        foreach (var s in w.Buildings) if (OpenHole(s) && OnHole(s, x, z)) { marked = s.Doomed; return From.Holes; } // v0.1.1: a bug hole
        foreach (var s in w.Buildings) if (s.Side == Side.Humans && !s.Ruin && s != w.Ship && s.Long <= 0 && Over(s, x, z)) { kind = s.Kind; marked = s.Doomed; return From.Building; }
        foreach (var s in w.Buildings) if (s.Side == Side.Humans && !s.Ruin && s != w.Ship && s.Long > 0 && Over(s, x, z)) { kind = s.Kind; marked = s.Doomed; return From.Building; }
        return From.Everything;
    }

    /// <summary>The point lies on s: inside its walls (a metre's grace), or within its width of a line.</summary>
    private bool Over(Structure s, float x, float z)
    {
        var d = KindOf(s); if (s.Long > 0) { var p = new Vector2(x, z); var t = Math.Clamp(Vector2.Dot(p - LineStart(s), Along(s)), 0, s.Long); return Vector2.Distance(LinePoint(s, t, 0), p) <= MathF.Max(1.5f, d.HalfWide); }
        float c = MathF.Cos(s.Yaw), n = MathF.Sin(s.Yaw), dx = x - s.X, dz = z - s.Z; return MathF.Abs(dx * c - dz * n) <= d.HalfWide + 1 && MathF.Abs(dx * n + dz * c) <= d.HalfDeep + 1;
    }

    /// <summary>Some of s lies in the box: its middle, or (a line) a point along it every 2 m.</summary>
    private bool Inside(Structure s, float lx, float hx, float lz, float hz)
    {
        if (s.X >= lx && s.X <= hx && s.Z >= lz && s.Z <= hz) return true; if (s.Long <= 0) return false;
        for (var t = 0f; t <= s.Long; t += 2) { var p = LinePoint(s, t, 0); if (p.X >= lx && p.X <= hx && p.Y >= lz && p.Y <= hz) return true; } return false;
    }

    /// <summary>One of our buildings is marked. Never built: cancelled at once (its price back in full, nothing if it was never paid). Built: workers will take it down.
    /// Either way the AI commander leaves the line it was (a deconstructed work is never laid again).</summary>
    private void Mark(Structure s)
    {
        if (s.Ruin || s.Side != Side.Humans || s == _w!.Ship) return; LeaveAideLine(s);
        if (s.Built < 1) { TakeDown(s, 1); return; }
        if (!s.Doomed) { s.Doomed = true; s.First = false; s.Undo = 0; s.Version++; }
    }

    private static void Unmark(Structure s) { if (!s.Doomed) return; s.Doomed = false; s.Undo = 0; s.Version++; }

    /// <summary>The AI commander's line that is s (by its number, or one not yet matched lying there) is left: it is never laid again.</summary>
    private void LeaveAideLine(Structure s)
    {
        _w!.Aide.Leave(s.Number, s.X, s.Z); // its lines and its base works (b5-commander: AideState.Leave)
    }

    /// <summary>A ghost of a belt or inserter is cancelled: its price back in full (a broken one, paid once already, as one that stood; nothing if never paid).</summary>
    private void CancelGhost(int yard, YardGrid g, int id)
    {
        var kind = BuildingKind(g.Works.Of(id).Name == Catalog.Belt ? "belt" : "arm"); var paid = !g.Unpaid.Contains(id); var share = IsWreck(yard, id) ? _d.Builders.TakenDown : 1;
        TakeUp(g, id); if (kind >= 0 && paid) PayBack(Side.Humans, _d.Buildings[kind].Cost, share);
    }

    // ---- Workers take up marked belts, inserters and poles, one worker each

    /// <summary>Where the marked belt, inserter or pole of this code stands, if it is still marked. Any thread (reads only).</summary>
    private bool OddAt(int code, out float x, out float z)
    {
        x = z = 0; if (_w is null || code < DoomBase) return false;
        if (code >= PoleDoomBase) { var i = code - PoleDoomBase; var p = P; if ((uint)i >= (uint)p.PoleN || !p.PoleUsed[i] || !_poleDoomed[i]) return false; x = p.PoleX[i]; z = p.PoleZ[i]; return true; }
        var v = code - DoomBase; var k = v >> 20; var id = v & 0xFFFFF; if (Grid(k) is not { } g || id >= g.Works.Count || g.Works.Things[id].Gone || !g.Doomed.Contains(id)) return false;
        ref var t = ref g.Works.Things[id]; var c = CellMid(k, t.X, t.Z); x = c.X; z = c.Y; return true;
    }

    /// <summary>Once a second, after the gangs (HandsDig): each marked belt, inserter and pole gets the nearest free worker, who walks to it and takes it up. One thread.</summary>
    private void HandsUndo()
    {
        HoleTeams(); // v0.1.1: marked bug holes get a team of Engineers (BattleSim.War.BugRules.cs)
        if (_haul.WorksAt.Length < WorkerSlots) return; var y = Y;
        for (var k = 0; k < y.Count; k++) { if (!y.Yards[k].Used || y.Grids[k] is not { } g) continue; foreach (var id in g.Doomed) SendHand(DoomBase + (k << 20 | id)); }
        var p = P; for (var i = 0; i < p.PoleN; i++) if (p.PoleUsed[i] && _poleDoomed[i]) SendHand(PoleDoomBase + i);
        for (var u = 0; u < WorkerSlots; u++) if (_handDigs[u] >= DoomBase && OddAt(_handDigs[u], out var x, out var z)) { var a = u * 2.4f; HandTo(u, new Vector2(x + 1.3f * MathF.Cos(a), z + 1.3f * MathF.Sin(a)), _handDigs[u]); }
    }

    /// <summary>The nearest free worker goes to the marked thing of this code, unless one is on it already.</summary>
    private void SendHand(int code)
    {
        if (HandsOn(code) > 0 || !OddAt(code, out var x, out var z)) return; var u = NearestHand(new(x, z)); if (u < 0) return; _handDigs[u] = code; _handStretch[u] = -1; _oddWork[u] = 0;
    }

    /// <summary>A worker's labour on a marked belt, inserter or pole: deconstruct.perThing seconds of one worker takes it up, deconstruct.share of its price back. One thread.</summary>
    private void OddLabour(int body, int code, float p)
    {
        var u = body - FirstWorker; if ((uint)u >= WorkerSlots || !OddAt(code, out _, out _)) return; _oddWork[u] += p / ISimView.TicksPerSecond; if (_oddWork[u] < _d.Deconstruct.PerThing) return; _oddWork[u] = 0;
        var share = _d.Deconstruct.Share;
        if (code >= PoleDoomBase) { var i = code - PoleDoomBase; PayShare(_d.Buildings[P.PoleKind[i]].Cost, share); CutPole(i); return; }
        var v = code - DoomBase; var k = v >> 20; var id = v & 0xFFFFF; if (Grid(k) is not { } g) return; var kind = BuildingKind(g.Works.Of(id).Name == Catalog.Belt ? "belt" : "arm");
        TakeUp(g, id); if (kind >= 0) PayShare(_d.Buildings[kind].Cost, share);
    }

    // ---- What the picture asks

    /// <summary>Everything of ours marked for Deconstruct: X, Z and a size in metres, for the red marks. Any thread (reads only).</summary>
    public int CopyDoomed(Span<Vector3> into)
    {
        if (_w is not { } w) return 0; var n = 0;
        foreach (var s in w.Buildings) { if (n >= into.Length) return n; if (s.Doomed && !s.Ruin && s.Side == Side.Humans) { var d = KindOf(s); into[n++] = new Vector3(s.X, s.Z, s.Long > 0 ? s.Long / 2 : MathF.Max(d.HalfWide, d.HalfDeep)); } else if (HoleToFill(s)) into[n++] = new Vector3(s.X, s.Z, HoleRadius); } // v0.1.1: a marked bug hole
        var y = Y; for (var k = 0; k < y.Count; k++)
        {
            if (!y.Yards[k].Used || y.Grids[k] is not { } g) continue;
            foreach (var id in g.Doomed) { if (n >= into.Length) return n; ref var t = ref g.Works.Things[id]; var c = CellMid(k, t.X, t.Z); into[n++] = new Vector3(c.X, c.Y, YardCell * 0.45f); }
        }
        var p = P; for (var i = 0; i < p.PoleN && n < into.Length; i++) if (p.PoleUsed[i] && _poleDoomed[i]) into[n++] = new Vector3(p.PoleX[i], p.PoleZ[i], 0.8f);
        foreach (ref readonly var r in w.Wrecks.AsSpan()) if (r.Used && r.Doomed && n < into.Length) into[n++] = new Vector3(r.X, r.Z, 3);
        return n;
    }

    /// <summary>The code of a ghost of a belt or inserter (a broken one too) at x, z, or -1: for the hammer, Engineers build it. Any thread (reads only).</summary>
    private int GhostCodeAt(float x, float z)
    {
        if (_w is null || !float.IsFinite(x + z)) return -1; var k = YardAt(x, z); if (Grid(k) is not { } g) return -1; var (x0, z0) = Corner(k);
        int cx = (int)MathF.Floor((x - x0) / YardCell), cz = (int)MathF.Floor((z - z0) / YardCell); if (cx < 0 || cz < 0 || cx >= g.Map.N || cz >= g.Map.N) return -1;
        var id = g.Map.Top[g.Map.At(cx, cz)] - 1; return id >= 0 && Ghost(GhostCode(k, id), out _, out _) ? GhostCode(k, id) : -1;
    }

    /// <summary>A ghost of a belt or inserter waits at x, z (any thread: reads only).</summary>
    public bool GhostHere(float x, float z) => GhostCodeAt(x, z) <= -2;
}
