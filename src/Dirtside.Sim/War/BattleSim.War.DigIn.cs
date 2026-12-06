using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// Build 5 (C0; item 33; made real by the builders track, wave 2). Units dig in by themselves, "to protect themselves without me having to micro manage that" (the owner).
// A rifle squad or Engineers team that reached an ordered spot (it holds there, war.json digIn.after seconds) with no cover where it stands and no trench within tactics selfCare.reach
// to step into scrapes foxholes: one for each digIn.perFoxhole men (two), digIn.foxhole metres (3) of trench line across the way the squad faces, at their posts; the men move into them.
// Each deepens as they dig (digIn.deepen seconds to full depth, the same pace a man for any length). If the squad is still there digIn.joinAfter seconds after its foxholes are done,
// one trench line is laid through them and the squad digs it; when it is done the foxholes are dropped (the trench covers them). Free: labour only.
// Never while moving, on a forced order (double right-click), inside cover, with bugs near, on flooded ground or on an outline already laid there (the commander's lines).
// Hold does not stop it: they dig where they stand. At most digIn.most foxholes in the war (the news says so once). A squad that leaves drops its unfinished foxholes
// (what was dug stays dug). Foxholes are trench lines (Structure.Fox: whose), so cover, posts and the picture know them already; only their own squad digs them.
// One thread (once a second, from the war's step), except FoxDig, which a man's own thinking asks (any thread, writes only his task).
public sealed partial class BattleSim
{
    private const int FoxMost = 8;
    /// <summary>By squad: its foxholes (Number and Slot, -1 none), and for each the two men (by slot) who dig it; where its posts stood when they were laid; the tick they were all
    /// done (-1: not yet); its joining trench (Number and Slot, -1 none).</summary>
    private int[] _foxN = [], _foxS = [], _foxMen = [], _foxDone = [], _joinN = [], _joinS = []; private float[] _foxMidX = [], _foxMidZ = [];
    /// <summary>The news that the war has its most foxholes was given (until there is room again).</summary>
    private bool _foxFull;
    [Save.Made("found from the numbers when first asked")] private int _trenchKind = -2;

    private int TrenchKind() => _trenchKind == -2 ? _trenchKind = BuildingKind("trench_line") : _trenchKind;

    private void FoxArrays()
    {
        if (_foxDone.Length >= Infantry) return; var n = Infantry;
        _foxN = new int[n * FoxMost]; _foxS = new int[n * FoxMost]; _foxMen = new int[n * FoxMost * 2]; _foxDone = new int[n]; _joinN = new int[n]; _joinS = new int[n]; _foxMidX = new float[n]; _foxMidZ = new float[n];
        Array.Fill(_foxN, -1); Array.Fill(_foxS, -1); Array.Fill(_foxMen, -1); Array.Fill(_foxDone, -1); Array.Fill(_joinN, -1); Array.Fill(_joinS, -1);
    }

    /// <summary>The building in that slot if it is still the one of that number. Any thread.</summary>
    private Structure? HeldBuilding(int number, int slot) { var all = _w!.Buildings; return number >= 0 && (uint)slot < (uint)all.Count && all[slot].Number == number && !all[slot].Ruin ? all[slot] : null; }
    private Structure? Hole(int g, int j) => HeldBuilding(_foxN[g * FoxMost + j], _foxS[g * FoxMost + j]);
    private Structure? JoinOf(int g) => HeldBuilding(_joinN[g], _joinS[g]);
    private bool HasFox(int g) { if (_joinN[g] >= 0) return true; for (var j = 0; j < FoxMost; j++) if (_foxN[g * FoxMost + j] >= 0) return true; return false; }

    /// <summary>How fast one man digs a foxhole or the trench that joins them, in the labour's team units: a foxhole's metres for digIn.perFoxhole men in digIn.deepen seconds.</summary>
    private float FoxRate(Structure s) { var di = _d.DigIn; return KindOf(s).Seconds * MathF.Max(0.5f, di.Foxhole) / MathF.Max(1, di.Deepen) / Math.Max(1, di.PerFoxhole) * 4; }

    /// <summary>A man of a squad digging in, at his foxhole or his piece of the joining trench (his own thinking; any thread, writes only his task). False: nothing of the kind for him.</summary>
    private bool FoxDig(ref Body b, ref Task t, Squad q)
    {
        var g = q.I; if ((uint)g >= (uint)_foxDone.Length || q.Truck >= 0 || q.Near > 0 || q.Order != Order.Hold || !HasFox(g)) return false; Vector2 at; Structure? s;
        if ((s = JoinOf(g)) is not null) { if (s.Built >= 1) return false; at = LinePoint(s, (b.Slot + 0.5f) / Math.Max(1, q.Count) * s.Long, 0); }
        else
        {
            s = null; at = default; for (var j = 0; j < FoxMost && s is null; j++)
            {
                var m = (g * FoxMost + j) * 2; var which = _foxMen[m] == b.Slot ? 0 : _foxMen[m + 1] == b.Slot ? 1 : -1; if (which < 0 || Hole(g, j) is not { } h) continue; if (h.Built >= 1) return false;
                s = h; at = LinePoint(h, h.Long * (which + 0.5f) / 2, 0);
            }
            if (s is null) return false;
        }
        if (Vector2.DistanceSquared(at, new(b.X, b.Z)) > 90 * 90) return false; t.Duty = Duty.Build; t.Other = s.Slot; t.X = at.X; t.Z = at.Y; t.Node = -1; t.Way = 0; return true;
    }

    /// <summary>Once a second, one thread, from the war's step: squads that stopped in the open lay foxholes; those that stayed join them; those that left drop what is unfinished.</summary>
    internal void StepDigIn()
    {
        if (_w is null || TrenchKind() < 0) return; FoxArrays(); var di = _d.DigIn; var count = -1;
        for (var g = 0; g < Infantry; g++)
        {
            var q = _squads[g]; var have = HasFox(g); if (q.Able == 0) { if (have) Forget(g); continue; }
            var (mx, mz) = PostMiddle(q);
            if (have)
            {
                var gone = q.Order != Order.Hold || q.Truck >= 0 || q.Enter >= 0 || (mx - _foxMidX[g]) * (mx - _foxMidX[g]) + (mz - _foxMidZ[g]) * (mz - _foxMidZ[g]) > 4 * 4; // sent elsewhere
                if (gone) { Forget(g); continue; }
                if (JoinOf(g) is { } join) { if (join.Built >= 1) { join.Fox = -1; DropHoles(g); _joinN[g] = _joinS[g] = -1; } continue; } // joined: the trench covers the foxholes
                if (_joinN[g] >= 0) { _joinN[g] = _joinS[g] = -1; continue; } // its joining trench was lost
                if (_foxDone[g] < 0 && HolesDone(g)) _foxDone[g] = _tick;
                if (_foxDone[g] >= 0 && (_tick - _foxDone[g]) * Dt >= di.JoinAfter) Join(q, g);
                continue;
            }
            if (!MayDigIn(q)) continue;
            if (count < 0) count = CountFox(); if (count >= di.Most) { if (!_foxFull) { _foxFull = true; Tell(NewsKind.Told, $"No more foxholes: the most there may be is {di.Most}", q.X, q.Z); } continue; }
            _foxFull = false; count += LayHoles(q, g, di.Most - count);
        }
    }

    /// <summary>The squad may dig in now: rifles or Engineers with nothing else to build, holding where it was sent for digIn.after seconds, not forced, bugs not near, nobody on a truck,
    /// in a bunker or asleep, its men at their posts, fewer than half of them in cover (a trench, a bank, beside a building) and no trench within selfCare.reach to step into.</summary>
    private bool MayDigIn(Squad q)
    {
        if (q.Trade is not (Trade.Soldiers or Trade.Engineers) || q.Order != Order.Hold || q.Forced || q.Near > 0 || q.Truck >= 0 || q.Enter >= 0 || (_tick - q.Since) * Dt < _d.DigIn.After) return false;
        if (q.Trade == Trade.Engineers && (q.Site != -1 || q.Hand == 1)) return false; // Engineers at work, or on their way, build that instead
        if (q.Trade == Trade.Soldiers && OutlineNear(q.X, q.Z, 40)) return false; // a line to dig near: its engineer and riflemen dig that (Squadwork)
        int able = 0, there = 0, covered = 0;
        for (var i = q.First; i < q.First + q.Count; i++)
        {
            ref var b = ref _b[i]; if (!b.Able) continue; if (b.Riding || b.Within >= 0 || b.Asleep) return false; able++; float dx = q.PostX[b.Slot] - b.X, dz = q.PostZ[b.Slot] - b.Z; if (dx * dx + dz * dz < 9) there++;
            if (b.Where != 0 || IsDug(b.X, b.Z) && !IsFlooded(b.X, b.Z)) covered++;
        }
        if (able == 0 || there * 5 < able * 4 || covered * 2 >= able) return false;
        return TrenchNear(q.X, q.Z, MathF.Max(1, _d.SelfCare.Reach), default, out _, out _) < 0; // a trench this near: self-care steps into it instead
    }

    /// <summary>One of our dug outlines (not a foxhole) still to dig lies within r of x, z.</summary>
    private bool OutlineNear(float x, float z, float r) { var p = new Vector2(x, z); foreach (var s in _w!.Buildings) if (s.Long > 0 && s.Built < 1 && !s.Ruin && s.Fox < 0 && s.Side == Side.Humans && Dug(KindOf(s)) && !s.Doomed && JobDistance(s, p) < r) return true; return false; }

    /// <summary>Foxholes of ours in the war now (not the trenches that join them).</summary>
    private int CountFox() { var n = 0; var len = _d.DigIn.Foxhole + 0.01f; foreach (var s in _w!.Buildings) if (s.Fox >= 0 && !s.Ruin && s.Long <= len) n++; return n; }

    /// <summary>An outline still to dig lies within r of p (the commander's lines, or any other): no foxhole there.</summary>
    private bool OnOutline(Vector2 p, float r) { foreach (var s in _w!.Buildings) if (s.Long > 0 && s.Built < 1 && !s.Ruin && s.Side == Side.Humans && JobDistance(s, p) < r) return true; return false; }

    /// <summary>The squad's foxholes are laid at its posts, two men each, across the way it faces; the men's posts move into them. How many were laid.</summary>
    private int LayHoles(Squad q, int g, int room)
    {
        var di = _d.DigIn; var len = MathF.Max(1, di.Foxhole); var per = Math.Max(1, di.PerFoxhole); var kind = TrenchKind(); var face = float.IsNaN(q.Face) ? q.Arc : q.Face;
        var fwd = new Vector2(MathF.Sin(face), MathF.Cos(face)); var across = new Vector2(fwd.Y, -fwd.X); var yaw = MathF.Atan2(across.X, across.Y);
        Span<int> men = stackalloc int[64]; var m = 0; for (var i = q.First; i < q.First + q.Count && m < men.Length; i++) if (_b[i].Able) men[m++] = _b[i].Slot;
        var laid = 0;
        for (var j = 0; j * per < m && j < FoxMost && laid < room; j++)
        {
            var c = Vector2.Zero; var n = Math.Min(per, m - j * per); for (var k = 0; k < n; k++) c += new Vector2(q.PostX[men[j * per + k]], q.PostZ[men[j * per + k]]); c /= n;
            var a = c - across * (len / 2); var e = c + across * (len / 2);
            if (IsFlooded(c.X, c.Y) || IsDug(c.X, c.Y) || OnOutline(c, 4) || !CanBuild(new Told(OrderKind.Build, -1, a.X, a.Y, e.X, e.Y, What: kind)).Can) continue;
            var s = Place(kind, c.X, c.Y, yaw, 0); if (s is null) break; s.Long = len; s.Fox = g; s.Why = ""; s.Asked = false; Pieces(s);
            var at = g * FoxMost + laid; _foxN[at] = s.Number; _foxS[at] = s.Slot; _foxMen[at * 2] = men[j * per]; _foxMen[at * 2 + 1] = n > 1 ? men[j * per + 1] : -1;
            for (var k = 0; k < Math.Min(n, 2); k++) { var p = LinePoint(s, len * (k + 0.5f) / 2, 0); var slot = men[j * per + k]; q.PostX[slot] = p.X; q.PostZ[slot] = p.Y; q.PostNode[slot] = -1; } // into it
            laid++;
        }
        if (laid > 0) { var (mx, mz) = PostMiddle(q); _foxMidX[g] = mx; _foxMidZ[g] = mz; _foxDone[g] = -1; }
        return laid;
    }

    private bool HolesDone(int g) { var any = false; for (var j = 0; j < FoxMost; j++) { if (_foxN[g * FoxMost + j] < 0) continue; if (Hole(g, j) is not { } h) continue; if (h.Built < 1) return false; any = true; } return any; }

    /// <summary>The squad stayed: one trench line through the middles of its foxholes, along them, a foxhole's half length beyond each end. Its men dig it (FoxDig).</summary>
    private void Join(Squad q, int g)
    {
        var di = _d.DigIn; Structure? first = null; var n = 0; Vector2 sum = default;
        for (var j = 0; j < FoxMost; j++) if (Hole(g, j) is { } h) { first ??= h; sum += new Vector2(h.X, h.Z); n++; }
        if (first is null || n < 2) { _foxDone[g] = int.MaxValue / 2; return; } // one foxhole: nothing to join; it stays as it is
        var axis = Along(first); var c = sum / n; float lo = float.MaxValue, hi = float.MinValue;
        for (var j = 0; j < FoxMost; j++) if (Hole(g, j) is { } h) { var t = Vector2.Dot(new Vector2(h.X, h.Z) - c, axis); lo = MathF.Min(lo, t); hi = MathF.Max(hi, t); }
        var half = di.Foxhole / 2; var a = c + axis * (lo - half); var e = c + axis * (hi + half); var len = Vector2.Distance(a, e); if (len > _d.Builders.Longest) { _foxDone[g] = int.MaxValue / 2; return; }
        if (!CanBuild(new Told(OrderKind.Build, -1, a.X, a.Y, e.X, e.Y, What: TrenchKind())).Can) { _foxDone[g] = int.MaxValue / 2; return; } // the ground won't take it: foxholes stay
        var s = Place(TrenchKind(), c.X, c.Y, MathF.Atan2(axis.X, axis.Y), 0); if (s is null) return; s.Long = len; s.Fox = g; s.Why = ""; s.Asked = false; Pieces(s); _joinN[g] = s.Number; _joinS[g] = s.Slot;
    }

    /// <summary>The squad left (or is gone): unfinished foxholes and an unfinished joining trench are dropped; finished ones stay as trenches. It digs nothing more here.</summary>
    private void Forget(int g)
    {
        for (var j = 0; j < FoxMost; j++) { var at = g * FoxMost + j; if (Hole(g, j) is { Built: < 1 } h) Wreck(h, quiet: true); _foxN[at] = _foxS[at] = -1; _foxMen[at * 2] = _foxMen[at * 2 + 1] = -1; }
        if (JoinOf(g) is { } join) { if (join.Built < 1) Wreck(join, quiet: true); else join.Fox = -1; }
        _joinN[g] = _joinS[g] = -1; _foxDone[g] = -1; _w!.CoverVersion++;
    }

    /// <summary>The trench that joins them is dug: the foxholes go as buildings (the ground stays dug).</summary>
    private void DropHoles(int g)
    {
        for (var j = 0; j < FoxMost; j++) { var at = g * FoxMost + j; if (Hole(g, j) is { } h) Wreck(h, quiet: true); _foxN[at] = _foxS[at] = -1; _foxMen[at * 2] = _foxMen[at * 2 + 1] = -1; }
        _foxDone[g] = -1; _w!.CoverVersion++;
    }
}
