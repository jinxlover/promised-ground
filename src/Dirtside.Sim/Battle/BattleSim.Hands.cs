using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// The orders of CONTROLS.md beyond the first battle's: a queue of 8 (Shift), Stop, Face, Post, Patrol, Follow, formations and lines drawn with the mouse. TRACK "hands" OWNS THIS FILE.
// Where men will stand is worked out in one place (Place). CopyPosts asks it and puts everything back as it was; an order carries it out, or takes the very places the player saw (Post).
// Nothing here acts unless such an order was given, so the old battle and its recordings stay as they were.
public sealed partial class BattleSim
{
    public const int QueueMost = 8;
    /// <summary>Places already given to other squads of the same CopyPosts, so no two men share a hole. Empty outside it.</summary>
    [Save.Made("scratch of CopyPosts, empty between steps")] private readonly Vector2[] _taken = new Vector2[2048]; [Save.Made("scratch of CopyPosts")] private int _takenN;
    [Save.Made("scratch of CopyPosts")] private float[] _keepX = [], _keepZ = [], _keepYaw = []; [Save.Made("scratch of CopyPosts")] private int[] _keepNode = [];

    /// <summary>Moving, or something waits: a Shift order goes in the queue.</summary>
    private static bool Busy(Squad q) => q.Order is Order.Reinforce or Order.Counter or Order.FallBack || q.QueueN > 0 || q.Patrols || q.Follows >= 0;
    private static bool Walks(OrderKind k) => k is OrderKind.Move or OrderKind.Attack or OrderKind.Hold or OrderKind.Back or OrderKind.Stop or OrderKind.Face or OrderKind.Patrol or OrderKind.Follow;
    /// <summary>Hold fire as it works now: an attack order suspends it (only in a war).</summary>
    private bool HoldsFire(Squad q) => q.HoldFire && !(_w is not null && q.Suspended);

    /// <summary>A squad's order from the player: now, or after what it does (Shift). False: not one of these.</summary>
    private bool GiveHands(Squad q, in Told o, float x, float z)
    {
        if (o.Kind == OrderKind.Post) { Posted(q, o); return true; }
        if (o.What == 2 && o.Kind is OrderKind.Move or OrderKind.Attack && _w is not null && Enter(q, o)) return true; // into a bunker or a truck (BattleSim.War.Garrison.cs); else an ordinary move
        if (!Walks(o.Kind)) return false;
        if (o.Then && Busy(q))
        {
            if (q.QueueN >= QueueMost) { Unpost(q); return true; } var k = q.QueueN++; q.Queue[k] = o; q.QHas[k] = 0; var size = q.PostX.Length;
            for (var i = 0; i < q.Count; i++) if (q.PendAt[i] == _tick) { q.QX[k * size + i] = q.PendX[i]; q.QZ[k * size + i] = q.PendZ[i]; q.QYaw[k * size + i] = q.PendYaw[i]; q.QHas[k] |= 1UL << i; }
            Unpost(q); return true;
        }
        if (o.Kind != OrderKind.Patrol) q.Patrols = false; if (o.Kind != OrderKind.Follow) q.Follows = -1; q.QueueN = 0; Obey(q, o, x, z); return true;
    }

    /// <summary>One man's place for the order that follows (What: his number among the squad's able men, as CopyPosts answered).</summary>
    private void Posted(Squad q, in Told o)
    {
        var n = 0; for (var i = 0; i < q.Count; i++)
        {
            if (!_b[q.First + i].Able) continue; if (n++ != o.What) continue; var edge = _g.Half - 5; q.PendX[i] = Math.Clamp(o.X, -edge, edge); q.PendZ[i] = Math.Clamp(o.Z, -edge, edge);
            float dx = o.ToX - o.X, dz = o.ToZ - o.Z; q.PendYaw[i] = dx * dx + dz * dz > 0.01f ? MathF.Atan2(dx, dz) : float.NaN; q.PendAt[i] = _tick; return;
        }
    }
    private void Unpost(Squad q) { for (var i = 0; i < q.Count; i++) q.PendAt[i] = -1; }

    /// <summary>Carries out an order now.</summary>
    private void Obey(Squad q, in Told o, float x, float z)
    {
        switch (o.Kind)
        {
            case OrderKind.Move: Send(q, Order.Reinforce, x, z, o); q.Suspended = false; Log(q.I, true, Side.Humans, Choice.Reinforce, Why.Ordered, x, z, -1); break;
            case OrderKind.Attack: Send(q, Order.Counter, x, z, o); q.Suspended = q.HoldFire && _w is not null; Log(q.I, true, Side.Humans, Choice.CounterAttack, Why.Ordered, x, z, -1); break;
            case OrderKind.Hold: Send(q, Order.Hold, q.X, q.Z); q.Suspended = false; Log(q.I, true, Side.Humans, Choice.Hold, Why.Ordered, q.X, q.Z, -1); break;
            case OrderKind.Back: { var to = Behind(q); Send(q, Order.FallBack, to.X, to.Y); q.Suspended = false; Log(q.I, true, Side.Humans, Choice.FallBack, Why.Ordered, to.X, to.Y, -1); break; }
            case OrderKind.Stop: Halt(q); Log(q.I, true, Side.Humans, Choice.Hold, Why.Ordered, q.X, q.Z, -1); break;
            case OrderKind.Face: { float dx = o.X - q.X, dz = o.Z - q.Z; if (dx * dx + dz * dz < 0.25f) break; q.Face = MathF.Atan2(dx, dz); Array.Fill(q.PostYaw, q.Face); q.Arc = q.Face; q.Player = true; break; }
            case OrderKind.Patrol: q.Patrols = true; q.PatrolAX = q.X; q.PatrolAZ = q.Z; q.PatrolBX = x; q.PatrolBZ = z; Send(q, q.HoldFire ? Order.Reinforce : Order.Counter, x, z, o); Log(q.I, true, Side.Humans, Choice.Scout, Why.Ordered, x, z, -1); break;
            case OrderKind.Follow: if (o.What < 0 || o.What >= Infantry || o.What == q.I || Standing(_squads[o.What]) == 0) break; q.Follows = o.What; q.FollowAt = -100000; FollowOn(q); break;
        }
        Unpost(q);
    }

    /// <summary>Drop everything and halt where they stand. Automatic fire is back unless fire is held.</summary>
    private void Halt(Squad q)
    {
        q.QueueN = 0; q.Patrols = false; q.Follows = -1; q.Suspended = false; q.Player = true; q.Way = 0; Give(q, Order.Hold, -1); q.Anchor = -1; q.GoX = q.X; q.GoZ = q.Z;
        for (var i = 0; i < q.Count; i++) { ref var b = ref _b[q.First + i]; q.PostX[i] = b.X; q.PostZ[i] = b.Z; q.PostNode[i] = b.InTrench ? b.Node : -1; }
    }

    /// <summary>Goes with another squad: to its side, again whenever it has moved on. A sound squad of ours only.</summary>
    private void FollowOn(Squad q)
    {
        var o = _squads[q.Follows]; if (Standing(o) == 0) { q.Follows = -1; return; } q.FollowAt = _tick; var away = new Vector2(q.X - o.X, q.Z - o.Z); var l = away.Length(); var to = l < 1 ? new Vector2(o.X + 12, o.Z) : new Vector2(o.X, o.Z) + away / l * 12;
        if (q.Order is Order.Reinforce && Vector2.Distance(to, new Vector2(q.GoX, q.GoZ)) < 15 || l < 20 && q.Order is not (Order.Reinforce or Order.Counter or Order.FallBack)) return; Send(q, Order.Reinforce, to.X, to.Y);
    }

    /// <summary>Each tick, one thread, before the commander: an order that is over gives way to the next, a patrol turns, followers go on, a suspended hold fire comes back.</summary>
    private void Queues()
    {
        for (var k = 0; k < Infantry; k++)
        {
            var q = _squads[k]; if (q.QueueN == 0 && !q.Patrols && q.Follows < 0 && !q.Suspended) continue; if (q.Able == 0 && Standing(q) == 0) { q.QueueN = 0; q.Patrols = q.Suspended = false; q.Follows = -1; continue; }
            if (q.Follows >= 0) { if (_tick - q.FollowAt >= 40) FollowOn(q); if (q.Follows >= 0 || q.Order is Order.Reinforce) continue; }
            if (q.Order is Order.Reinforce or Order.Counter or Order.FallBack) continue; q.Suspended = false;
            if (q.QueueN > 0)
            {
                var o = q.Queue[0]; var has = q.QHas[0]; var size = q.PostX.Length; for (var i = 0; i < q.Count; i++) if ((has >> i & 1) != 0) { q.PendX[i] = q.QX[i]; q.PendZ[i] = q.QZ[i]; q.PendYaw[i] = q.QYaw[i]; q.PendAt[i] = _tick; }
                q.QueueN--; Array.Copy(q.Queue, 1, q.Queue, 0, q.QueueN); Array.Copy(q.QHas, 1, q.QHas, 0, q.QueueN); Array.Copy(q.QX, size, q.QX, 0, q.QueueN * size); Array.Copy(q.QZ, size, q.QZ, 0, q.QueueN * size); Array.Copy(q.QYaw, size, q.QYaw, 0, q.QueueN * size);
                q.Patrols = false; var edge = _g.Half - 6; Obey(q, o, Math.Clamp(o.X, -edge, edge), Math.Clamp(o.Z, -edge, edge)); continue;
            }
            if (q.Patrols) { (q.PatrolAX, q.PatrolBX) = (q.PatrolBX, q.PatrolAX); (q.PatrolAZ, q.PatrolBZ) = (q.PatrolBZ, q.PatrolAZ); Send(q, q.HoldFire ? Order.Reinforce : Order.Counter, q.PatrolBX, q.PatrolBZ); }
        }
    }

    // ---- Where men stand

    /// <summary>Where each man of the squad will stand for this order, written into its posts. Plain orders as always; formations and drawn lines by <see cref="Lay"/>.</summary>
    private void PostsFor(Squad q, Order order, float x, float z, in Told o)
    {
        Array.Fill(q.PostYaw, float.NaN);
        if (o.What == 0 && o.Shape is Formation.Line or Formation.Wedge || order == Order.FallBack || order == Order.Hold)
        {
            var node = NodeNear(-1, x, z); if (node >= 0 && Vector2.Distance(_g.Node[node], new Vector2(x, z)) < _d.Commands.TrenchNear) { PostsInTrench(q, node, 1); return; }
            var face = PostsInCover(q, x, z, order); if (_w is not null) { q.Face = MathF.Atan2(face.X, face.Y); Array.Fill(q.PostYaw, q.Face); }
            return;
        }
        Lay(q, order, x, z, o);
    }

    /// <summary>A formation round a point, or men along a line drawn with the mouse (What = 1: X, Z to ToX, ToZ; they face left of it as one looks along). Each takes the best cover near his place.</summary>
    private void Lay(Squad q, Order order, float x, float z, in Told o)
    {
        var c = _d.Commands; var st = _d.Steady; var men = 0; for (var i = 0; i < q.Count; i++) if (_b[q.First + i].Able) men++; if (men == 0) men = 1; var edge = _g.Half - 5; q.Anchor = -1;
        Vector2 a, b, face, along; var line = o.What == 1;
        if (line) { a = new(o.X, o.Z); b = new(o.ToX, o.ToZ); along = b - a; var l = along.Length(); along = l < 0.01f ? new Vector2(0, 1) : along / l; face = new Vector2(-along.Y, along.X); }
        else
        {
            float dx = x - q.X, dz = z - q.Z, d = MathF.Sqrt(dx * dx + dz * dz); face = d > 8 ? new Vector2(dx / d, dz / d) : FaceNow(q, x, z); along = new Vector2(face.Y, -face.X);
            var w = (men - 1) * (o.Shape == Formation.Loose ? st.Loose : c.Space); a = new Vector2(x, z) - along * w / 2; b = new Vector2(x, z) + along * w / 2;
        }
        var len = Vector2.Distance(a, b); var mid = (a + b) / 2; var n = 0;
        for (var i = 0; i < q.Count; i++)
        {
            if (!_b[q.First + i].Able) continue; var k = n++; Vector2 p; var look = face;
            switch (o.Shape)
            {
                case Formation.Column: { var head = line ? b : new Vector2(x, z); var on = line ? along : face; look = on; var side = new Vector2(-on.Y, on.X); p = head - on * (k / 2 * c.Space) + side * (((k & 1) - 0.5f) * c.Space); break; }
                case Formation.Ring: { var r = MathF.Max(st.Ring, men * c.Space / (2 * MathF.PI)); if (line) r = MathF.Max(r, len); var mid0 = line ? a : new Vector2(x, z); var t = k * 2 * MathF.PI / men; look = new Vector2(MathF.Sin(t), MathF.Cos(t)); p = mid0 + look * r; break; }
                default:
                {
                    float least = o.Shape == Formation.Loose ? st.Loose : st.Tight, most = MathF.Max(st.Wide, least); var row = men; if (men > 1 && len / (men - 1) < least) row = Math.Max(1, (int)(len / least) + 1);
                    var rows = (men + row - 1) / row; var gap = row > 1 ? MathF.Min(len / (row - 1), most) : 0; var r = k / row; var inRow = r == rows - 1 ? men - r * row : row; p = mid + along * ((k % row - (inRow - 1) / 2f) * gap) - face * (r * MathF.Max(2.5f, gap * 0.8f)); break;
                }
            }
            p = Vector2.Clamp(p, new Vector2(-edge), new Vector2(edge)); var best = Best(q, p, look, i, line || o.Shape != Formation.Line); var node = _g.NodeOn(best.X, best.Y); q.PostNode[i] = node == Footing.Nowhere ? -1 : node; if (node != Footing.Nowhere) best = _g.Node[node];
            q.PostX[i] = best.X; q.PostZ[i] = best.Y; q.PostYaw[i] = MathF.Atan2(look.X, look.Y);
        }
        // The dead and the hurt keep a place too, so nothing reads an old one: where the last able man stands.
        var lx = x; var lz = z; for (var i = 0; i < q.Count; i++) if (_b[q.First + i].Able) { lx = q.PostX[i]; lz = q.PostZ[i]; } else { q.PostX[i] = lx; q.PostZ[i] = lz; q.PostNode[i] = -1; }
        q.Face = o.Shape == Formation.Ring ? float.NaN : MathF.Atan2(face.X, face.Y);
    }

    /// <summary>The way a squad faces when nothing tells it: the bugs it sees, or in a war away from where it would run (towards the bugs it knows of); in the first battle, west.</summary>
    private Vector2 FaceNow(Squad q, float x, float z)
    {
        if (q.SeenN > 0) return new Vector2(MathF.Sin(q.Arc), MathF.Cos(q.Arc)); if (_w is null) return new Vector2(-1, 0);
        if (!float.IsNaN(q.Face)) return new Vector2(MathF.Sin(q.Face), MathF.Cos(q.Face)); var away = new Vector2(x - q.FleeX, z - q.FleeZ); var l = away.Length();
        return q.FleeX == 0 && q.FleeZ == 0 || l < 1 ? new Vector2(MathF.Sin(q.Arc), MathF.Cos(q.Arc)) : away / l;
    }

    /// <summary>The best hole or bank near a man's place, facing that way: the very search of <see cref="PostsInCover"/>, also kept clear of places other squads were given (<see cref="_taken"/>).</summary>
    private Vector2 Best(Squad q, Vector2 p, Vector2 face, int i, bool own)
    {
        var c = _d.Commands; var edge = _g.Half - 5; var best = p; var bs = -1e9f;
        for (var k = 0; k < 17; k++)
        {
            var a = k * 0.785398f; var t = k == 0 ? p : p + new Vector2(MathF.Cos(a), MathF.Sin(a)) * (k <= 8 ? c.Cover * 0.5f : c.Cover); t = Vector2.Clamp(t, new Vector2(-edge), new Vector2(edge)); if (_g.Stuck(t.X, t.Y)) continue;
            var here = _g.Walk(t.X, t.Y); var lip = MathF.Max(_g.Walk(t.X + face.X * 1.4f, t.Y + face.Y * 1.4f), _g.Walk(t.X + face.X * 2.6f, t.Y + face.Y * 2.6f)) - here; var score = MathF.Min(1.1f, lip) - 0.14f * Vector2.Distance(t, p); if (_g.NodeOn(t.X, t.Y) != Footing.Nowhere) score += 0.6f;
            for (var o = 0; o < i; o++) if (own && !_b[q.First + o].Able) continue; else if (Vector2.DistanceSquared(new Vector2(q.PostX[o], q.PostZ[o]), t) < 1.7f) score -= 1.5f;
            for (var o = 0; o < _takenN; o++) if (Vector2.DistanceSquared(_taken[o], t) < 1.7f) score -= 1.5f; if (score > bs) { bs = score; best = t; }
        }
        return best;
    }

    /// <summary>How hidden a man is there, looking that way: 0 in the open .. 1.</summary>
    private float CoverAt(float x, float z, float yaw)
    {
        if (float.IsNaN(yaw)) return 0; float fx = MathF.Sin(yaw), fz = MathF.Cos(yaw); var lip = MathF.Max(_g.Walk(x + fx * 1.4f, z + fz * 1.4f), _g.Walk(x + fx * 2.6f, z + fz * 2.6f)) - _g.Walk(x, z); return Math.Clamp(lip / 1.1f, 0, 1);
    }

    // ---- The question: where would they stand?

    public int CopyPosts(in Told go, Span<PostGuess> into) => CopyPosts(new ReadOnlySpan<Told>(in go), into);

    /// <summary>Side by side, never two in one hole: squads given one line share it, each its stretch by the men it has, in the order of the orders. Asking changes nothing: every squad's posts are put back.</summary>
    public int CopyPosts(ReadOnlySpan<Told> go, Span<PostGuess> into)
    {
        var all = 0; Told first = default; var shared = 0; foreach (var o in go) if (Asked(o) is { } q && o.What == 1) { if (shared == 0) first = o; if (o.X == first.X && o.Z == first.Z && o.ToX == first.ToX && o.ToZ == first.ToZ) { shared++; all += Standing(q); } }
        var n = 0; var done = 0; _takenN = 0;
        try
        {
            foreach (var o0 in go)
            {
                if (Asked(o0) is not { } q) continue; if (o0.What == 2 && o0.Kind is OrderKind.Move or OrderKind.Attack && _w is not null && EnterPosts(o0, into[n..], out var entered)) { n += entered; continue; } var o = o0; var line = o.What == 1 && shared > 1 && o.X == first.X && o.Z == first.Z && o.ToX == first.ToX && o.ToZ == first.ToZ;
                if (line && o.Shape != Formation.Ring) { var from = done / (float)Math.Max(1, all); done += Standing(q); var to = done / (float)Math.Max(1, all); var a = new Vector2(o.X, o.Z); var b = new Vector2(o.ToX, o.ToZ); var p = Vector2.Lerp(a, b, from); var r = Vector2.Lerp(a, b, to); o = o with { X = p.X, Z = p.Y, ToX = r.X, ToZ = r.Y }; }
                var size = q.Count; if (_keepX.Length < size) { _keepX = new float[size]; _keepZ = new float[size]; _keepYaw = new float[size]; _keepNode = new int[size]; }
                Array.Copy(q.PostX, _keepX, size); Array.Copy(q.PostZ, _keepZ, size); Array.Copy(q.PostYaw, _keepYaw, size); Array.Copy(q.PostNode, _keepNode, size); var anchor = q.Anchor; var face = q.Face;
                var edge = _g.Half - 6; var (order, x, z) = Target(q, o, Math.Clamp(o.X, -edge, edge), Math.Clamp(o.Z, -edge, edge));
                if (o.Kind == OrderKind.Stop) { for (var i = 0; i < q.Count; i++) { ref var b = ref _b[q.First + i]; q.PostX[i] = b.X; q.PostZ[i] = b.Z; q.PostNode[i] = b.InTrench ? b.Node : -1; q.PostYaw[i] = float.NaN; } } else if (o.Kind != OrderKind.Face) PostsFor(q, order, x, z, o);
                for (var i = 0; i < q.Count && n < into.Length; i++)
                {
                    ref var b = ref _b[q.First + i]; if (!b.Able) continue; var yaw = o.Kind == OrderKind.Face ? MathF.Atan2(o.X - q.X, o.Z - q.Z) : float.IsNaN(q.PostYaw[i]) ? MathF.Atan2(q.PostX[i] - b.X, q.PostZ[i] - b.Z) : q.PostYaw[i];
                    float px = o.Kind == OrderKind.Face ? b.X : q.PostX[i], pz = o.Kind == OrderKind.Face ? b.Z : q.PostZ[i]; var trench = (o.Kind == OrderKind.Face ? b.InTrench : q.PostNode[i] >= 0) || _w is not null && _g.DugIn(px, pz); var cover = trench ? 1 : CoverAt(px, pz, yaw);
                    into[n++] = new PostGuess(b.Id, px, pz, yaw, cover, trench || cover > 0.35f ? Act.TakeCover : Act.Aim, trench, LevelOf(cover, trench)); if (_takenN < _taken.Length) _taken[_takenN++] = new Vector2(px, pz);
                }
                Array.Copy(_keepX, q.PostX, size); Array.Copy(_keepZ, q.PostZ, size); Array.Copy(_keepYaw, q.PostYaw, size); Array.Copy(_keepNode, q.PostNode, size); q.Anchor = anchor; q.Face = face;
            }
        }
        finally { _takenN = 0; }
        return n;
    }

    private Squad? Asked(in Told o) => o.Group >= 0 && o.Group < Infantry && Walks(o.Kind) && Standing(_squads[o.Group]) > 0 ? _squads[o.Group] : null;

    /// <summary>What an order means for where the squad goes, as <see cref="Obey"/> carries it out.</summary>
    private (Order, float, float) Target(Squad q, in Told o, float x, float z) => o.Kind switch
    {
        OrderKind.Attack => (Order.Counter, x, z), OrderKind.Patrol => (q.HoldFire ? Order.Reinforce : Order.Counter, x, z), OrderKind.Hold => (Order.Hold, q.X, q.Z),
        OrderKind.Back => Behind(q) is var b ? (Order.FallBack, b.X, b.Y) : default, OrderKind.Follow when o.What >= 0 && o.What < Infantry => (Order.Reinforce, _squads[o.What].X, _squads[o.What].Z), _ => (Order.Reinforce, x, z),
    };

    /// <summary>What a squad has been told to do after this, oldest first.</summary>
    public int CopyQueue(int group, Span<Told> into) { if (group < 0 || group >= Infantry) return 0; var q = _squads[group]; var n = Math.Min(q.QueueN, into.Length); q.Queue.AsSpan(0, n).CopyTo(into); return n; }
}
