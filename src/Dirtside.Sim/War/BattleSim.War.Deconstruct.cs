using System.Numerics;
using Dirtside.Sim.Factory;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// Build 5 (C0; item 11). OWNER: the place-rules track (wave 3).
// Smart Deconstruct: the player drags a box, and WHERE THE DRAG STARTS DECIDES (the owner): started on a wreck, only wrecks; on one of our buildings, only buildings of that kind (on a trench: only trench lines); on empty ground,
// everything of ours in the box (never the ship). A click is a box of nothing: it marks the one thing under it. Started on something already marked, the drag takes the marks off.
// Marking is free and at once. What never stood (an outline, a ghost) is cancelled at once, its price back in full (nothing, if it was never paid: item 9). What stood is Doomed:
// labourers take it down (war.json deconstruct.share of its price back): buildings and wrecks in gangs (BattleSim.War.Jobs.cs, builders W2). v0.1.2 (C0): belts, inserters and
// poles are gone, and with them the one-worker take-up. A work of the AI commander's that is deconstructed is never laid again (its line is left). It replaces "Take it down".
// v0.1.1 (track bugrules, A1.10): an open bug hole in the box (or one the drag starts on) is marked too; a team of Engineers fills it (BattleSim.War.BugRules.cs).
// One thread, except the readers marked "any thread". Nothing is made while the war runs.
public sealed partial class BattleSim
{
    /// <summary>What a drag started on (decided by the rules from its first point).</summary>
    private enum From : byte { Everything, Wrecks, Building, Holes } // v0.1.1: Holes, the bugs' holes Engineers fill; v0.1.2: belts, inserters and poles gone
    private enum MarkDo : byte { Count, Mark, Unmark }
    /// <summary>By good: the parts of a price owed back that are not yet a whole piece (a wire's 2 iron times deconstruct.share 0.25 is half an iron): paid out once whole.</summary>
    [Save.Grows] private readonly float[] _owed = new float[WarState.Goods];

    /// <summary>A share of a price comes back as a pile where it stood (v0.1.2, B1 2.1: never into the ship); what is less than a whole piece waits in _owed for the next.</summary>
    private void PayShare(in Cost price, float share, float x, float z)
    {
        var w = _w!; for (var g = 1; g < WarState.Goods; g++) { _owed[g] += price[(Good)g] * share; var n = (int)_owed[g]; if (n <= 0) continue; _owed[g] -= n; SetDown(x, z, (Good)g, n); w.Out[(int)Side.Humans, g] -= n; }
    }

    private static readonly string[] FromWords = ["things", "wrecks", "", "bug holes"];

    /// <summary>The Deconstruct order. Group a building's number: marks (with Then: unmarks) that one building (its panel's button). Group -1: the box from X, Z (where the drag
    /// started) to ToX, ToZ; Then takes the marks off what the drag started on. One thread.</summary>
    private void DeconstructOrder(in Told o)
    {
        if (_w is not { } w) return;
        if (o.Group >= 0) { if (Find(o.Group) is { Side: Side.Humans, Ruin: false } s && !Fixed(s) /* v0.3.3 (v033-ages): nor a section */) { if (o.Then) Unmark(s); else Mark(s); } else if (Find(o.Group) is { } h && OpenHole(h)) { if (o.Then) Unmark(h); else MarkHole(h); } else if (Find(o.Group) is { Side: Side.Humans, Ruin: true } r) DoomRuin(r, !o.Then); /* v0.3.4 (v034-hive, B15): our ruin, cleared by labourers */ return; } // v0.1.1: a bug hole's too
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
        words = from == From.Building ? _d.Buildings[kind].Shown : from == From.Wrecks && RuinShadowAt(x, z) >= 0 ? "ruins" /* v0.3.4 (v034-hive, B15) */ : FromWords[(int)from];
        float lx = MathF.Min(x, toX) - 0.25f, hx = MathF.Max(x, toX) + 0.25f, lz = MathF.Min(z, toZ) - 0.25f, hz = MathF.Max(z, toZ) + 0.25f; var n = 0;

        if (from is From.Everything or From.Building)
            for (var k = 0; k < w.Buildings.Count; k++)
            {
                var s = w.Buildings[k]; if (s.Side != Side.Humans || s.Ruin || Fixed(s) || Cradled(s) /* v0.3.5 (v035-raid): a young in its cradle is never taken down */ || StripHeld(s) /* v0310-strip: a hangar stands beside it */ || from == From.Building && s.Kind != kind || (unmark ? !s.Doomed : s.Doomed)) continue;
                if (!Inside(s, lx, hx, lz, hz) && !(from == From.Building && Over(s, x, z))) continue; Put(at, ref n, s.X, s.Z);
                if (doing == MarkDo.Mark) Mark(s); else if (doing == MarkDo.Unmark) Unmark(s);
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
                ref var wr = ref w.Wrecks[r]; if (!wr.Used || wr.Doomed != unmark || (wr.X < lx || wr.X > hx || wr.Z < lz || wr.Z > hz) && !ShadowIn(r, lx, hx, lz, hz, x, z) /* v0.3.4 (v034-hive, B15): a ruin's shadow: its ruin in the box or under the start */) continue; Put(at, ref n, wr.X, wr.Z);
                if (doing == MarkDo.Mark) wr.Doomed = true; else if (doing == MarkDo.Unmark) { wr.Doomed = false; wr.Work = 0; }
            }
        return (n, unmark);
    }

    private static void Put(Span<Vector2> into, ref int n, float x, float z) { if (n < into.Length) into[n] = new Vector2(x, z); n++; }

    /// <summary>v0.1.1: the point lies on a bug hole: in its mouth, a metre's grace.</summary>
    private bool OnHole(Structure s, float x, float z) { var r = HoleRadius + 1; return (s.X - x) * (s.X - x) + (s.Z - z) * (s.Z - z) <= r * r; }

    /// <summary>What lies where a drag starts: a wreck, one of our buildings (not the ship; a building before a line through it), or nothing
    /// (everything). Marked: that thing is marked already (then the drag takes marks off).</summary>
    private From StartAt(float x, float z, out int kind, out bool marked)
    {
        kind = -1; marked = false; var w = _w!;
        var wreck = WreckNear(x, z, 4); if (wreck >= 0) { foreach (ref readonly var r in w.Wrecks.AsSpan()) if (r.Used && r.Number == wreck) marked = r.Doomed; return From.Wrecks; }
        { var shadow = RuinShadowAt(x, z); if (shadow >= 0) { marked = w.Wrecks[shadow].Doomed; return From.Wrecks; } } // v0.3.4 (v034-hive, B15): on one of our staying ruins: its shadow, a wreck to clear
        foreach (var s in w.Buildings) if (OpenHole(s) && OnHole(s, x, z)) { marked = s.Doomed; return From.Holes; } // v0.1.1: a bug hole
        foreach (var s in w.Buildings) if (s.Side == Side.Humans && !s.Ruin && !Fixed(s) && !Cradled(s) /* v0.3.5 (v035-raid): a young in its cradle is never taken down */ && s.Long <= 0 && Over(s, x, z)) { kind = s.Kind; marked = s.Doomed; return From.Building; }
        foreach (var s in w.Buildings) if (s.Side == Side.Humans && !s.Ruin && !Fixed(s) && s.Long > 0 && Over(s, x, z)) { kind = s.Kind; marked = s.Doomed; return From.Building; }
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
        if (s.Ruin || s.Side != Side.Humans || Fixed(s) || Cradled(s) /* v0.3.5 (v035-raid): a young in its cradle is never taken down */ /* v0.3.3 (v033-ages) */ || StripHeld(s) /* v0310-strip: a hangar stands beside it */) return; LeaveAideLine(s);
        if (s.Built < 1 && !StripStarted(s) /* v0310-strip: a strip with something laid (being made longer, or mended) is taken down as what stands */) { TakeDown(s, 1); return; }
        if (!s.Doomed) { s.Doomed = true; s.Undo = 0; s.Version++; }
    }

    private static void Unmark(Structure s) { if (!s.Doomed) return; s.Doomed = false; s.Undo = 0; s.Version++; }

    /// <summary>The AI commander's line that is s (by its number, or one not yet matched lying there) is left: it is never laid again.</summary>
    private void LeaveAideLine(Structure s)
    {
        _w!.Aide.Leave(s.Number, s.X, s.Z); // its lines and its base works (b5-commander: AideState.Leave)
    }

    /// <summary>Once a second, after the gangs (HandsDig): marked bug holes get a team of Engineers. One thread.</summary>
    private void HandsUndo() => HoleTeams(); // v0.1.1: BattleSim.War.BugRules.cs

    // ---- What the picture asks

    /// <summary>Everything of ours marked for Deconstruct: X, Z and a size in metres, for the red marks. Any thread (reads only).</summary>
    public int CopyDoomed(Span<Vector3> into)
    {
        if (_w is not { } w) return 0; var n = 0;
        foreach (var s in w.Buildings) { if (n >= into.Length) return n; if (s.Doomed && !s.Ruin && s.Side == Side.Humans) { var d = KindOf(s); into[n++] = new Vector3(s.X, s.Z, s.Long > 0 ? s.Long / 2 : MathF.Max(d.HalfWide, d.HalfDeep)); } else if (HoleToFill(s)) into[n++] = new Vector3(s.X, s.Z, HoleRadius); } // v0.1.1: a marked bug hole
        for (var k = 0; k < w.Wrecks.Length; k++) { ref readonly var r = ref w.Wrecks[k]; if (r.Used && r.Doomed && n < into.Length) into[n++] = new Vector3(r.X, r.Z, r.Kind == WreckKind.Ruin && RuinOfShadow(k) is { } ruin ? MathF.Max(KindOf(ruin).HalfWide, KindOf(ruin).HalfDeep) : r.Kind == WreckKind.Carcass ? MathF.Max(3, CarcassHalf(k)) /* v0.3.5 (v035-bugs review) */ : 3); } // v0.3.4 (v034-hive, B15): a ruin's mark is its size
        return n;
    }

}
