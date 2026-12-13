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
    [Save.Made("scratch of CopyPosts")] private float[] _keepX = [], _keepZ = [], _keepYaw = []; [Save.Made("scratch of CopyPosts")] private int[] _keepNode = []; [Save.Made("scratch of CopyPosts")] private int[] _keepAnchor = []; [Save.Made("scratch of CopyPosts")] private float[] _keepFace = []; [Save.Made("scratch of CopyPosts")] private FrameKept[] _keepFrame = [];
    /// <summary>v0.1.2 (entrench W2): a squad's formation frame, kept while CopyPosts asks (asking changes nothing).</summary>
    private struct FrameKept { public byte Shape; public float X, Z, AlongX, AlongZ, Face, Long; public int First, Men; }

    /// <summary>Moving, or something waits: a Shift order goes in the queue.</summary>
    private static bool Busy(Squad q) => q.Order is Order.Reinforce or Order.Counter or Order.FallBack || q.QueueN > 0 || q.Patrols || q.Follows >= 0;
    private static bool Walks(OrderKind k) => k is OrderKind.Move or OrderKind.Attack or OrderKind.Hold or OrderKind.Back or OrderKind.Stop or OrderKind.Face or OrderKind.Patrol or OrderKind.Follow or OrderKind.Entrench; // v0.1.2: Shift+E waits its turn
    /// <summary>v0.1.2 (entrench W2, the owner's Engineers bug): Engineers (or a Construction Vehicle) at a job they were given: a Shift order waits until it is done.</summary>
    private bool BuildBusy(Squad q) => _w is not null && q.Trade is Trade.Engineers or Trade.Plough && q.Hand == 0 && Site(q) is { } s && (Wants(s) || HoleToFill(s));
    /// <summary>This order will wait in the squad's queue (Shift, and it is busy).</summary>
    private bool Queued(Squad q, in Told o) => o.Then && Walks(o.Kind) && (Busy(q) || BuildBusy(q));
    /// <summary>Hold fire as it works now: v0.3.9 (v039-orders, Q12): once attacked they fight freely until it has been calm (only in a war; War/BattleSim.War.Intent.cs).</summary>
    private bool HoldsFire(Squad q) => q.HoldFire && !(_w is not null && Provoked(q));

    /// <summary>A squad's order from the player: now, or after what it does (Shift). False: not one of these.</summary>
    private bool GiveHands(Squad q, in Told o, float x, float z)
    {
        if (o.Kind is OrderKind.Move or OrderKind.Attack && _w is not null && !o.Then && (_byHand || q.LineState == 3)) { var took = false; MountAt(q, o, ref took); if (took) return true; } // v0.3.9 (contract; v039-posts): only a person's click, or orders' way back to the line, mans a defence
        if (o.Kind == OrderKind.Post) { Posted(q, o); return true; }
        if (o.What == 2 && o.Kind is OrderKind.Move or OrderKind.Attack && _w is not null && Enter(q, o)) { q.Holds = false; q.Forced = o.Force; NotFellBack(q); return true; } // into a bunker or a truck (BattleSim.War.Garrison.cs); else an ordinary move. A new order: Hold (H) is over
        if (!Walks(o.Kind)) return false;
        if (o.Then && (Busy(q) || BuildBusy(q)) && !KeptNow(q, o) /* v0310-fix-lift: into a building with Shift is done at once, in the air too */)
        {
            if (q.QueueN >= QueueMost) { Unpost(q); return true; } var k = q.QueueN++; q.Queue[k] = o; q.QHas[k] = 0; var size = q.PostX.Length;
            for (var i = 0; i < q.Count; i++) if (q.PendAt[i] == _tick) { q.QX[k * size + i] = q.PendX[i]; q.QZ[k * size + i] = q.PendZ[i]; q.QYaw[k * size + i] = q.PendYaw[i]; q.QHas[k] |= 1UL << i; }
            Unpost(q); return true;
        }
        if (o.Kind != OrderKind.Patrol) q.Patrols = false; if (o.Kind != OrderKind.Follow) q.Follows = -1; q.QueueN = 0; Obey(q, o, x, z); return true;
    }

    /// <summary>v0.1.2 (rtsui; B13 gap 17): the player moves a queued order (X, Z) or strikes it out (X NaN): What is its place in the queue, -1 the last. A band: each member's
    /// queue. The places laid for the men when it was queued are dropped, so the rules lay them anew at its turn.</summary>
    private void EditQueue(in Told o)
    {
        if (o.Group < 0 || o.Group >= Infantry) return; var head = _squads[o.Group];
        if (head.Band >= 0) { for (var k = 0; k < Infantry; k++) if (_squads[k].Band == head.Band) EditOne(_squads[k], o); return; }
        EditOne(head, o);
    }
    private static void EditOne(Squad q, in Told o)
    {
        if (q.QueueN == 0) return; var at = o.What < 0 ? q.QueueN - 1 : o.What; if (at >= q.QueueN) return; var size = q.PostX.Length;
        if (!float.IsFinite(o.X) || !float.IsFinite(o.Z))
        {
            var rest = q.QueueN - at - 1; Array.Copy(q.Queue, at + 1, q.Queue, at, rest); Array.Copy(q.QHas, at + 1, q.QHas, at, rest); Array.Copy(q.QX, (at + 1) * size, q.QX, at * size, rest * size);
            Array.Copy(q.QZ, (at + 1) * size, q.QZ, at * size, rest * size); Array.Copy(q.QYaw, (at + 1) * size, q.QYaw, at * size, rest * size); q.QueueN--; return;
        }
        ref var w = ref q.Queue[at]; var mid = w.What == 1 ? new System.Numerics.Vector2((w.X + w.ToX) / 2, (w.Z + w.ToZ) / 2) : new System.Numerics.Vector2(w.X, w.Z); float dx = o.X - mid.X, dz = o.Z - mid.Y;
        w = w with { X = w.X + dx, Z = w.Z + dz, ToX = w.What == 1 ? w.ToX + dx : w.ToX, ToZ = w.What == 1 ? w.ToZ + dz : w.ToZ }; q.QHas[at] = 0;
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
        DigLeave(q, o); // v0.1.2 (entrench W2): digging in, told something else: they leave it (BattleSim.War.DigIn.cs)
        FireHereObeyed(q, o); // v0.3.5 (v035-orders, C10): a move, stop or hold carried out now, a Shift-queued one too, ends Fire here (War/BattleSim.War.FireHere.cs)
        if (o.Kind is not (OrderKind.Face or OrderKind.Build)) { var still = o.Kind is OrderKind.Hold or OrderKind.Stop or OrderKind.Entrench; SergeantOrder(q, o.Kind == OrderKind.Back ? float.NaN : still ? q.X : x, o.Kind == OrderKind.Back ? float.NaN : still ? q.Z : z, o.Kind == OrderKind.Attack && o.What <= -10); } // v0.1.2 (sergeant W5): any order clears his plan
        if (o.Kind is not (OrderKind.Face or OrderKind.Entrench or OrderKind.Build)) { NotFellBack(q); q.Defending = false; /* v0.1.3 (orders, #9): an order ends going to the base's defence by itself */ q.Holds = o.Kind == OrderKind.Hold; q.Forced = o.Force && o.Kind is OrderKind.Move or OrderKind.Attack or OrderKind.Patrol; } // told Hold (H): they never go looking for cover by themselves (BattleSim.War.Cover.cs). Forced (double right-click, Build 5): nothing stops them until they arrive
        switch (o.Kind)
        {
            case OrderKind.Move: Send(q, Order.Reinforce, x, z, o); q.Suspended = false; Log(q.I, true, Side.Humans, Choice.Reinforce, Why.Ordered, x, z, -1); break;
            case OrderKind.Attack: if (o.What <= -10 && _w is not null && Engage(q, o.What, o.Force)) break; /* v0.1.2 (sergeant W5): a right click on a bug: they engage it from cover in reach (War/BattleSim.War.Sergeant.cs) */ Send(q, Order.Counter, x, z, o); q.Suspended = false; /* v0.1.2 (the owner): Hold fire lasts through moves, an attack-move too, until switched off */ Log(q.I, true, Side.Humans, Choice.CounterAttack, Why.Ordered, x, z, -1); break;
            case OrderKind.Hold: Send(q, Order.Hold, q.X, q.Z); DigPostsAgain(q); q.Suspended = false; Log(q.I, true, Side.Humans, Choice.Hold, Why.Ordered, q.X, q.Z, -1); break;
            case OrderKind.Back: { var to = Behind(q); Send(q, Order.FallBack, to.X, to.Y); q.Suspended = false; Log(q.I, true, Side.Humans, Choice.FallBack, Why.Ordered, to.X, to.Y, -1); break; }
            case OrderKind.Stop: Halt(q); Log(q.I, true, Side.Humans, Choice.Hold, Why.Ordered, q.X, q.Z, -1); break;
            case OrderKind.Face: { float dx = o.X - q.X, dz = o.Z - q.Z; if (dx * dx + dz * dz < 0.25f) break; q.Face = MathF.Atan2(dx, dz); Array.Fill(q.PostYaw, q.Face); q.Arc = q.Face; q.Player = true; break; }
            case OrderKind.Patrol: q.Patrols = true; q.PatrolAX = q.X; q.PatrolAZ = q.Z; q.PatrolBX = x; q.PatrolBZ = z; Send(q, q.HoldFire ? Order.Reinforce : Order.Counter, x, z, o); Log(q.I, true, Side.Humans, Choice.Scout, Why.Ordered, x, z, -1); break;
            case OrderKind.Follow when Walking(o.What): q.Follows = o.What; q.FollowAt = -100000; FollowOn(q); break; // v0.3.2 (v032-guns, G04): behind a walking barrage (War/BattleSim.War.Guns032.cs)
            case OrderKind.Follow: if (o.What < 0 || o.What >= Infantry || o.What == q.I || Standing(_squads[o.What]) == 0) break; q.Follows = o.What; q.FollowAt = -100000; FollowOn(q); break;
            case OrderKind.Entrench: Entrench(q); Log(q.I, true, Side.Humans, Choice.Hold, Why.Ordered, q.X, q.Z, -1); break; // v0.1.2 (entrench W2): dig in here, in this formation (BattleSim.War.DigIn.cs)
            case OrderKind.Build: TakeSite(q, o.What); break; // v0.1.2 (the Engineers bug): a job queued with Shift, its turn now (BattleSim.War.Build.cs)
        }
        Unpost(q);
    }

    /// <summary>Drop everything and halt where they stand. Automatic fire is back unless fire is held.</summary>
    private void Halt(Squad q)
    {
        q.QueueN = 0; q.Patrols = false; q.Follows = -1; q.Suspended = false; q.Forced = false; q.Player = true; q.Way = 0; Give(q, Order.Hold, -1); q.Anchor = -1; q.GoX = q.X; q.GoZ = q.Z;
        for (var i = 0; i < q.Count; i++) { ref var b = ref _b[q.First + i]; q.PostX[i] = b.X; q.PostZ[i] = b.Z; q.PostNode[i] = b.InTrench ? b.Node : -1; }
    }

    /// <summary>Goes with another squad: to its side, again whenever it has moved on. A sound squad of ours only.</summary>
    private void FollowOn(Squad q)
    {
        if (q.Follows >= Infantry) { FollowWalk(q); return; } // v0.3.2 (v032-guns, G04): a walking barrage, walk.follow metres behind it
        var o = _squads[q.Follows]; if (Standing(o) == 0) { q.Follows = -1; return; } q.FollowAt = _tick; if (_w is not null && Escorts(q, o)) return; /* v0.3.1 (plan 05 M-q): with a vehicle: round its hull */ var away = new Vector2(q.X - o.X, q.Z - o.Z); var l = away.Length(); var to = l < 1 ? new Vector2(o.X + 12, o.Z) : new Vector2(o.X, o.Z) + away / l * 12;
        if (q.Order is Order.Reinforce && Vector2.Distance(to, new Vector2(q.GoX, q.GoZ)) < 15 || l < 20 && q.Order is not (Order.Reinforce or Order.Counter or Order.FallBack)) return; Send(q, Order.Reinforce, to.X, to.Y);
    }

    /// <summary>v0.3.1 (plan 05 M-q steps 1, 2): a squad told to follow one of our fighting vehicles (the Ox, a gun truck, a Sower) stands in a ring of escort.ring round it: half level
    /// with the front of the hull, out to the sides (never ahead of it), half at its rear corners, each facing out. Sent again once the vehicle has moved escort.ring / 2. False: not a vehicle.</summary>
    private bool Escorts(Squad q, Squad o)
    {
        if (o.Truck < 0 || (uint)(o.Truck - FirstTruck) >= (uint)_w!.Rides.Length) return false; ref readonly var r = ref _w.Rides[o.Truck - FirstTruck]; if (!(r.BattleTank || r.Armed || r.GunTank || r.Thatch /* v0.3.4 (v034-thatch) */)) return false;
        ref var v = ref _b[o.Truck]; if (!v.Alive) return false; var ring = MathF.Max(2, _d.Escort.Ring); var share = Math.Clamp(_d.Escort.RingShare, 0.1f, 1);
        if (float.IsFinite(q.EscortX) && (v.X - q.EscortX) * (v.X - q.EscortX) + (v.Z - q.EscortZ) * (v.Z - q.EscortZ) < ring * ring / 4) return true;
        q.EscortX = v.X; q.EscortZ = v.Z; var f = new Vector2(MathF.Sin(v.Yaw), MathF.Cos(v.Yaw)); var side = new Vector2(f.Y, -f.X); var hull = MathF.Max(1, _d.Kinds[v.Kind].Radius); var c = new Vector2(v.X, v.Z); var edge = _g.Half - 5; var n = 0;
        for (var i = 0; i < q.Count; i++)
        {
            if (!_b[q.First + i].Able) continue; var corner = n % 4; var deep = n / 4; n++; var front = corner < 2; var s = corner % 2 == 0 ? -1 : 1; var out_ = ring * share + deep * _d.Squads.PostGap;
            var p = c + (front ? f * hull : -f * (ring * share + deep * _d.Squads.PostGap)) + side * (s * out_); p = Vector2.Clamp(p, new Vector2(-edge), new Vector2(edge)); var look = p - c; var l = look.Length(); look = l > 0.1f ? look / l : side * s;
            q.PendX[i] = p.X; q.PendZ[i] = p.Y; q.PendYaw[i] = MathF.Atan2(look.X, look.Y); q.PendAt[i] = (int)_tick;
        }
        Send(q, Order.Reinforce, v.X, v.Z); return true;
    }

    /// <summary>Each tick, one thread, before the commander: an order that is over gives way to the next, a patrol turns, followers go on, a suspended hold fire comes back.</summary>
    private void Queues()
    {
        PostGrid(); // v0.3.1 (plan 01 2B): where every man of ours stands or goes, for every squad (War/BattleSim.War.PostGrid.cs)
        SelfCareTick(); // Build 5: dangers, lanes of fire and hopeless spots (BattleSim.SelfCare.cs)
        if (_tick % 20 == 0) TidyBands(); // bands: the fallen leave, a new head is found (BattleSim.Bands.cs)
        if (_w is not null) IdleCovers(); // where men stand, and idle squads look for cover (BattleSim.War.Cover.cs)
        for (var k = 0; k < Infantry; k++)
        {
            var q = _squads[k]; if (q.QueueN == 0 && !q.Patrols && q.Follows < 0 && !q.Suspended) continue; if (q.Able == 0 && Standing(q) == 0) { q.QueueN = 0; q.Patrols = q.Suspended = false; q.Follows = -1; continue; }
            if (q.Follows >= 0) { if (_tick - q.FollowAt >= 40) FollowOn(q); if (q.Follows >= 0 || q.Order is Order.Reinforce) continue; }
            if (q.Order is Order.Reinforce or Order.Counter or Order.FallBack || BuildBusy(q) || KeptInto(k) /* v0310-fix-lift: into the building first, when all are out of the aircraft */) continue; q.Suspended = false; // v0.1.2: Engineers finish the job they are on first
            if (q.QueueN > 0)
            {
                var o = q.Queue[0]; var has = q.QHas[0]; var size = q.PostX.Length; for (var i = 0; i < q.Count; i++) if ((has >> i & 1) != 0) { q.PendX[i] = q.QX[i]; q.PendZ[i] = q.QZ[i]; q.PendYaw[i] = q.QYaw[i]; q.PendAt[i] = _tick; }
                q.QueueN--; Array.Copy(q.Queue, 1, q.Queue, 0, q.QueueN); Array.Copy(q.QHas, 1, q.QHas, 0, q.QueueN); Array.Copy(q.QX, size, q.QX, 0, q.QueueN * size); Array.Copy(q.QZ, size, q.QZ, 0, q.QueueN * size); Array.Copy(q.QYaw, size, q.QYaw, 0, q.QueueN * size);
                q.Patrols = false; var edge = _g.Half - 6; if (_w is not null && q.Trade is Trade.Engineers or Trade.Plough && o.Kind is not (OrderKind.Build or OrderKind.Face)) { q.Hand = o.Kind is OrderKind.Hold or OrderKind.Stop or OrderKind.Entrench ? 2 : 1; q.Site = -1; } /* as when given at once (BattleSim.Orders.cs GiveSquad) */ Obey(q, o, Math.Clamp(o.X, -edge, edge), Math.Clamp(o.Z, -edge, edge)); continue;
            }
            if (q.Patrols) { (q.PatrolAX, q.PatrolBX) = (q.PatrolBX, q.PatrolAX); (q.PatrolAZ, q.PatrolBZ) = (q.PatrolBZ, q.PatrolAZ); Send(q, q.HoldFire ? Order.Reinforce : Order.Counter, q.PatrolBX, q.PatrolBZ); }
        }
    }

    // ---- Where men stand

    /// <summary>Where each man of the squad will stand for this order, written into its posts. Plain orders as always; formations and drawn lines by <see cref="Lay"/>.</summary>
    private void PostsFor(Squad q, Order order, float x, float z, in Told o)
    {
        Array.Fill(q.PostYaw, float.NaN);
        if (_w is not null && o.What == 0 && o.Shape == Formation.Loose && order is not (Order.Hold or Order.FallBack) && TrenchPosts(q, x, z, _faceAs)) return; // a Loose squad clicked on or near a dug trench goes in it too (Column and Ring keep their shape)
        if (o.What == 0 && o.Shape is Formation.Line or Formation.Wedge || order == Order.FallBack || order == Order.Hold)
        {
            var node = NodeNear(-1, x, z); if (node >= 0 && Vector2.Distance(_g.Node[node], new Vector2(x, z)) < _d.Commands.TrenchNear) { PostsInTrench(q, node, 1); return; }
            if (_w is not null && order != Order.Hold && TrenchPosts(q, x, z, _faceAs)) return; // on or near a dug trench: in it (BattleSim.War.Cover.cs). Hold (H) stays where it is.
            var face = PostsInCover(q, x, z, order); if (_w is not null) { q.Face = MathF.Atan2(face.X, face.Y); Array.Fill(q.PostYaw, q.Face); }
            return;
        }
        Lay(q, order, x, z, o);
    }

    /// <summary>A formation round a point, or men along a line drawn with the mouse (What = 1: X, Z to ToX, ToZ; they face left of it as one looks along). Each takes the best cover near his place.</summary>
    private void Lay(Squad q, Order order, float x, float z, in Told o)
    {
        q.Anchor = -1; var f = FrameOf(q, q.X, q.Z, x, z, o, Standing(q));
        if (f.Line && f.Shape is not (Formation.Ring or Formation.Column) && _w is not null) { FillOne(q); if (FillTrench(f.A, f.B, f.Face, true)) return; } // drawn along a dug trench (v0.1.4: round its bends too): they fill it, facing the side the drag says
        var n = 0; LayInto(q, f, ref n); LayRest(q, x, z); KeepFrame(q, f, 0);
        q.Face = o.Shape == Formation.Ring ? float.NaN : MathF.Atan2(f.Face.X, f.Face.Y);
    }

    /// <summary>v0.1.2 (entrench W2, B6 3): the squad keeps the shape it was laid in (Squad.Frame*), so Entrench digs that shape. first: its first place in a band's shape.</summary>
    private void KeepFrame(Squad q, in Frame f, int first)
    {
        var c = _d.Commands; var st = _d.Steady; var men = f.Men;
        switch (f.Shape)
        {
            case Formation.Ring: { var r = f.Line ? RingRadius(f.Len, men) : MathF.Max(st.Ring, men * c.Space / (2 * MathF.PI)); SetFrame(q, Formation.Ring, f.Line ? f.A : f.At, new Vector2(1, 0), new Vector2(0, 1), r, men, first); break; }
            case Formation.Column: { var head = f.Line ? f.B : f.At; var on = f.Line ? f.Along : f.Face; SetFrame(q, Formation.Column, head, on, on, (men - 1) / 2 * c.Space, men, first); break; }
            default:
            {
                float least = MathF.Max(f.Line ? st.Tight : f.Shape == Formation.Loose ? st.Loose : st.Tight, f.Gap), /* v0.1.2 (squads W4): never closer than squads.postGap */ most = f.Line ? float.MaxValue : MathF.Max(st.Wide, least); var row = men; if (men > 1 && f.Len / (men - 1) < least) row = Math.Max(1, (int)(f.Len / least) + 1);
                var gap = row > 1 ? MathF.Min(f.Len / (row - 1), most) : 0; SetFrame(q, f.Shape, f.Mid, f.Along, f.Face, (row - 1) * gap, men, first); break; // as PlaceOf lays it
            }
        }
    }

    private static void SetFrame(Squad q, Formation shape, Vector2 at, Vector2 along, Vector2 face, float len, int men, int first)
    {
        q.FrameShape = (byte)(1 + (int)shape); q.FrameX = at.X; q.FrameZ = at.Y; q.AlongX = along.X; q.AlongZ = along.Y; q.FrameFace = MathF.Atan2(face.X, face.Y); q.FrameLong = len; q.FrameMen = men; q.FrameFirst = first;
    }

    /// <summary>A shape for Men men: from A to B (a drawn line, or a row across the way they face), facing Face, Along it; Mid its middle, At the point they were sent to.</summary>
    private struct Frame { public Vector2 A, B, Face, Along, Mid, At; public float Len; public bool Line; public int Men; public Formation Shape; /* v0.3.1 (plan 05 M-k): the least gap between its men (squads.postGap, squads.spacing while shelled) */ public float Gap; }

    /// <summary>The shape of an order for so many men, coming from (fromX, fromZ); q only says which way they face when nothing else does.</summary>
    private Frame FrameOf(Squad q, float fromX, float fromZ, float x, float z, in Told o, int men)
    {
        var c = _d.Commands; var st = _d.Steady; var f = new Frame { Men = Math.Max(1, men), Shape = o.Shape, Line = o.What == 1, At = new Vector2(x, z), Gap = _w is null ? _d.Squads.PostGap : OpenGap(q) };
        if (f.Line) { f.A = new(o.X, o.Z); f.B = new(o.ToX, o.ToZ); var along = f.B - f.A; var l = along.Length(); f.Along = l < 0.01f ? new Vector2(0, 1) : along / l; f.Face = new Vector2(-f.Along.Y, f.Along.X); }
        else
        {
            float dx = x - fromX, dz = z - fromZ, d = MathF.Sqrt(dx * dx + dz * dz); f.Face = d > 8 ? new Vector2(dx / d, dz / d) : FaceNow(q, x, z); f.Along = new Vector2(f.Face.Y, -f.Face.X);
            var w = (f.Men - 1) * (o.Shape == Formation.Loose ? st.Loose : c.Space); f.A = f.At - f.Along * w / 2; f.B = f.At + f.Along * w / 2;
        }
        f.Len = Vector2.Distance(f.A, f.B); f.Mid = (f.A + f.B) / 2; return f;
    }

    /// <summary>Where place k of the shape's Men is, and which way that man looks. Changes nothing.</summary>
    private Vector2 PlaceOf(in Frame f, int k, out Vector2 look)
    {
        var c = _d.Commands; var st = _d.Steady; var men = f.Men; var edge = _g.Half - 5; Vector2 p; look = f.Face;
        switch (f.Shape)
        {
            case Formation.Column: { var head = f.Line ? f.B : f.At; var on = f.Line ? f.Along : f.Face; look = on; var side = new Vector2(-on.Y, on.X); p = head - on * (k / 2 * c.Space) + side * (((k & 1) - 0.5f) * c.Space); break; }
            case Formation.Ring: { var r = f.Line ? RingRadius(f.Len, men) : MathF.Max(st.Ring, men * c.Space / (2 * MathF.PI)); var mid0 = f.Line ? f.A : f.At; /* a drag: the start is the middle and the drag sets the radius (item 28) */ var t = k * 2 * MathF.PI / men; look = new Vector2(MathF.Sin(t), MathF.Cos(t)); p = mid0 + look * r; break; }
            default:
            {
                // A drag is the shape (item 29): men spread evenly over the whole dragged line, in rows only when they would stand closer than steady.tight. A click: the formation's own widths.
                float least = MathF.Max(f.Line ? st.Tight : f.Shape == Formation.Loose ? st.Loose : st.Tight, f.Gap), /* v0.1.2 (squads W4): never closer than squads.postGap */ most = f.Line ? float.MaxValue : MathF.Max(st.Wide, least); var row = men; if (men > 1 && f.Len / (men - 1) < least) row = Math.Max(1, (int)(f.Len / least) + 1);
                var rows = (men + row - 1) / row; var gap = row > 1 ? MathF.Min(f.Len / (row - 1), most) : 0; var r = k / row; var inRow = r == rows - 1 ? men - r * row : row; p = f.Mid + f.Along * ((k % row - (inRow - 1) / 2f) * gap) - f.Face * (r * MathF.Max(2.5f, gap * 0.8f)); break;
            }
        }
        return Vector2.Clamp(p, new Vector2(-edge), new Vector2(edge));
    }

    /// <summary>A ring dragged to this length for so many men: commands.ringLeast (at least 1.2 m a man round it) to commands.ringMost (item 28).</summary>
    private float RingRadius(float len, int men) { var c = _d.Commands; var least = MathF.Max(c.RingLeast, men * 1.2f / (2 * MathF.PI)); return Math.Clamp(len, least, MathF.Max(least, c.RingMost)); }

    /// <summary>v0.1.4 (orders, note 1): how far a man of this shape may go from his own place for cover: commands.formLeash of the gap to his nearest neighbour in it (as
    /// <see cref="PlaceOf"/> spaces them), never more than commands.formSnap. A shape of one man: commands.formSnap.</summary>
    private float LeashOf(in Frame f)
    {
        var c = _d.Commands; var st = _d.Steady; var men = f.Men; var most = MathF.Max(0, c.FormSnap); if (men <= 1) return most; float gap;
        switch (f.Shape)
        {
            case Formation.Column: gap = c.Space; break;
            case Formation.Ring: { var r = f.Line ? RingRadius(f.Len, men) : MathF.Max(st.Ring, men * c.Space / (2 * MathF.PI)); gap = 2 * r * MathF.Sin(MathF.PI / men); break; }
            default:
            {
                float least = MathF.Max(f.Line ? st.Tight : f.Shape == Formation.Loose ? st.Loose : st.Tight, f.Gap), wide = f.Line ? float.MaxValue : MathF.Max(st.Wide, least); var row = men; if (f.Len / (men - 1) < least) row = Math.Max(1, (int)(f.Len / least) + 1);
                var along = row > 1 ? MathF.Min(f.Len / (row - 1), wide) : float.MaxValue; var back = row < men ? MathF.Max(2.5f, (row > 1 ? along : 0) * 0.8f) : float.MaxValue; gap = MathF.Min(along, back); if (!float.IsFinite(gap) || gap <= 0) gap = c.Space; break; // as PlaceOf: along the row, and between rows
            }
        }
        return Math.Clamp(gap * MathF.Max(0, c.FormLeash), 0, most);
    }

    /// <summary>Writes the squad's able men into the shape, from place n on (n counts on, so a band's members fill one shape), each in the best cover near his place: in a war, the nearest
    /// real cover within commands.formSnap (a dug trench, a bank or spoil bank, a wall) for every formation but Column (item 27), else the best within commands.cover.
    /// v0.1.4 (orders, note 1; the owner: dragged formations "create bunches of units"): never further from his own place than commands.formLeash of the gap to the next man
    /// (<see cref="LeashOf"/>), whatever the cover, so nobody leaves his stretch of the line for a neighbour's hole or rise, and a small hole takes one man.</summary>
    private void LayInto(Squad q, in Frame f, ref int n)
    {
        var leash = LeashOf(f);
        for (var i = 0; i < q.Count; i++)
        {
            if (!_b[q.First + i].Able) continue; var p = PlaceOf(f, n++, out var look); var own = f.Line || f.Shape != Formation.Line; var best = _w is not null && f.Shape != Formation.Column && Snap(q, p, look, i, own, leash) is { } snap ? snap : Best(q, p, look, i, own, leash); var node = _g.NodeOn(best.X, best.Y); q.PostNode[i] = node == Footing.Nowhere ? -1 : node; if (node != Footing.Nowhere) best = _g.Node[node];
            q.PostX[i] = best.X; q.PostZ[i] = best.Y; q.PostYaw[i] = MathF.Atan2(look.X, look.Y);
        }
    }

    /// <summary>The dead and the hurt keep a place too, so nothing reads an old one: where the last able man stands.</summary>
    private void LayRest(Squad q, float x, float z) { var lx = x; var lz = z; for (var i = 0; i < q.Count; i++) if (_b[q.First + i].Able) { lx = q.PostX[i]; lz = q.PostZ[i]; } else { q.PostX[i] = lx; q.PostZ[i] = lz; q.PostNode[i] = -1; } }

    /// <summary>The way a squad faces when nothing tells it: the bugs it sees, or in a war away from where it would run (towards the bugs it knows of); in the first battle, west.</summary>
    private Vector2 FaceNow(Squad q, float x, float z)
    {
        if (q.SeenN > 0) return new Vector2(MathF.Sin(q.Arc), MathF.Cos(q.Arc)); if (_w is null) return new Vector2(-1, 0);
        if (!float.IsNaN(q.Face)) return new Vector2(MathF.Sin(q.Face), MathF.Cos(q.Face)); var away = new Vector2(x - q.FleeX, z - q.FleeZ); var l = away.Length();
        return q.FleeX == 0 && q.FleeZ == 0 || l < 1 ? new Vector2(MathF.Sin(q.Arc), MathF.Cos(q.Arc)) : away / l;
    }

    /// <summary>The best hole or bank near a man's place, facing that way: the very search of <see cref="PostsInCover"/>, also kept clear of places other squads were given (<see cref="_taken"/>).</summary>
    private Vector2 Best(Squad q, Vector2 p, Vector2 face, int i, bool own, float leash = float.MaxValue)
    {
        var c = _d.Commands; var edge = _g.Half - 5; var best = p; var bs = -1e9f; var reach = MathF.Min(c.Cover, leash); // v0.1.4 (orders, note 1): never past his leash
        for (var k = 0; k < 17; k++)
        {
            if (k > 0 && reach <= 0.05f) break; var a = k * 0.785398f; var t = k == 0 ? p : p + new Vector2(MathF.Cos(a), MathF.Sin(a)) * (k <= 8 ? reach * 0.5f : reach); t = Vector2.Clamp(t, new Vector2(-edge), new Vector2(edge)); if (_g.Stuck(t.X, t.Y) || _g.Lip(t.X, t.Y)) continue; // v0.1.1 item 18: never on a trench's lip
            var score = Score(t.X, t.Y, face) - 0.14f * Vector2.Distance(t, p); // the one cover score (BattleSim.Score.cs), as PostsInCover
            // v0.1.2 (squads W4): a place nearer a mate's than squads.postGap is as good as taken (big squads crowded into the same holes and could never all arrive)
            var room = GapAt(t, q); var gap = room * room; for (var o = 0; o < i; o++) if (own && !_b[q.First + o].Able) continue; else if (Vector2.DistanceSquared(new Vector2(q.PostX[o], q.PostZ[o]), t) < gap) score -= 6;
            for (var o = 0; o < _takenN; o++) if (Vector2.DistanceSquared(_taken[o], t) < gap) score -= 6; if (PostNear(t, room, q.I, -1)) score -= 6; /* v0.3.1 (plan 01 2B): another squad's man stands or goes there */
            if (_w is not null && (InGas(t.X, t.Y) || InDanger(t.X, t.Y))) score -= 6; /* v0.3.1 (plan 05 H1 step 5): never into gas, fire or a shell's landing */ if (score > bs) { bs = score; best = t; }
        }
        return best;
    }

    /// <summary>The nearest place of real cover (the one cover score at least commands.lowCover) within commands.formSnap of p, facing that way: rings out from his place, the first ring
    /// with one wins, the best on it; never a flooded trench, never a place a mate or another squad was given. Null: none.</summary>
    private Vector2? Snap(Squad q, Vector2 p, Vector2 face, int i, bool own, float leash = float.MaxValue)
    {
        var c = _d.Commands; var reach = MathF.Min(c.FormSnap, leash); if (reach <= 0) return null; var edge = _g.Half - 5; var low = c.LowCover * 1.1f; // as CoverAt reads the score
        var step = Math.Clamp(reach / 2, 0.3f, 1.6f); // v0.1.4 (orders, note 1): rings out to his leash only, finer when it is short
        for (var ring = 0; ring * step <= reach + 1e-4f; ring++)
        {
            var r = ring * step; var many = ring == 0 ? 1 : Math.Clamp((int)(r * MathF.Tau / 1.6f), 6, 40); var best = p; var bs = float.MinValue;
            for (var k = 0; k < many; k++)
            {
                var a = k * MathF.Tau / many + ring * 0.29f; var t = p + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r; if (MathF.Abs(t.X) > edge || MathF.Abs(t.Y) > edge || _g.Stuck(t.X, t.Y) || _g.Lip(t.X, t.Y)) continue; // v0.1.1 item 18: never on a trench's lip
                var score = Score(t.X, t.Y, face); if (score < low || IsFlooded(t.X, t.Y)) continue; var held = false;
                var room = GapAt(t, q); var gap = room * room; /* v0.1.2 (squads W4): squads.postGap, not 1.2 m; v0.3.1 (plan 01 2B): a trench place's own gap */ for (var o = 0; o < i && !held; o++) if ((!own || _b[q.First + o].Able) && Vector2.DistanceSquared(new Vector2(q.PostX[o], q.PostZ[o]), t) < gap) held = true;
                for (var o = 0; o < _takenN && !held; o++) if (Vector2.DistanceSquared(_taken[o], t) < gap) held = true;
                if (!held && (PostNear(t, room, q.I, -1) || _w is not null && (InGas(t.X, t.Y) || InDanger(t.X, t.Y)))) held = true; // v0.3.1 (plans 01 2B, 05 H1): other squads' places; never gas, fire or a landing shell
                if (!held && score > bs) { bs = score; best = t; }
            }
            if (bs > float.MinValue) return best;
        }
        return null;
    }

    /// <summary>How hidden a man is there, looking that way: 0 in the open .. 1.</summary>
    private float CoverAt(float x, float z, float yaw)
    {
        if (float.IsNaN(yaw)) return 0; return Math.Clamp(Score(x, z, yaw) / 1.1f, 0, 1); // the one cover score: a dug trench is full cover
    }

    // ---- The question: where would they stand?

    public int CopyPosts(in Told go, Span<PostGuess> into) => CopyPosts(new ReadOnlySpan<Told>(in go), into);

    /// <summary>Side by side, never two in one hole: squads given one drag share ONE shape over all their men (item 29: the line or ring that was dragged, its full length), each taking the
    /// next run of places, in the order of the orders. Asking changes nothing: every squad's posts are put back.</summary>
    public int CopyPosts(ReadOnlySpan<Told> go, Span<PostGuess> into)
    {
        Told first = default; var shared = 0; foreach (var o in go) if (Asked(o) is not null && o.What == 1 && o.Kind is OrderKind.Move or OrderKind.Attack or OrderKind.Patrol) { if (shared == 0) first = o; if (SameDrag(o, first)) shared++; }
        Told click = default; var clicks = 0; foreach (var o in go) if (FillsTrench(o)) { if (clicks == 0) click = o; if (SameDrag(o, click)) clicks++; }
        var edge0 = _g.Half - 6; var trenchClick = clicks > 1 && TrenchNear(Math.Clamp(click.X, -edge0, edge0), Math.Clamp(click.Z, -edge0, edge0), _d.Commands.TrenchNear, default, out _, out _) >= 0; var filled = false; // v0.1.4 (note 11): several squads, one click on a dug trench: they fill it
        var n = 0; var laid = false; _takenN = 0;
        try
        {
            foreach (var o0 in go)
            {
                if (Asked(o0) is not { } q) continue; var band = q.Band; if (band >= 0) q = _squads[band]; // a band answers as one, whichever member was asked
                if (o0.What == 2 && o0.Kind is OrderKind.Move or OrderKind.Attack && _w is not null)
                {
                    if (band < 0) { if (EnterPosts(o0, into[n..], out var entered)) { n += entered; continue; } }
                    else { var any = false; for (var k = 0; k < Infantry; k++) if (_squads[k].Band == band && EnterPosts(o0 with { Group = k }, into[n..], out var e)) { n += e; any = true; } if (any) continue; }
                }
                if (trenchClick && FillsTrench(o0) && SameDrag(o0, click)) { if (!filled) { filled = true; LayTrenchShared(go, click, into, ref n); } continue; }
                var o = o0; if (shared > 1 && o.What == 1 && o.Kind is OrderKind.Move or OrderKind.Attack or OrderKind.Patrol && SameDrag(o, first)) { if (!laid) { laid = true; LayShared(go, first, into, ref n); } continue; } // many groups, one drag: one shape
                var edge = _g.Half - 6;
                if (band < 0) { GuessOne(q, o, into, ref n); continue; }
                if (o.Kind is not (OrderKind.Move or OrderKind.Attack or OrderKind.Patrol)) { for (var k = 0; k < Infantry; k++) if (_squads[k].Band == band) GuessOne(_squads[k], o with { Group = k }, into, ref n); continue; } // Hold, Back, Stop, Face, Follow: each member as it would alone
                // A band's move: one shape over all its men, as GiveToBand lays it.
                var size = 0; for (var k = 0; k < Infantry; k++) if (_squads[k].Band == band) size += _squads[k].Count; Keeping(size);
                var at = 0; for (var k = 0; k < Infantry; k++) { var m = _squads[k]; if (m.Band != band) continue; Keep(m, at, k); at += m.Count; }
                var (_, x, z) = Target(q, o, Math.Clamp(o.X, -edge, edge), Math.Clamp(o.Z, -edge, edge)); if (o.What == 1 && o.Shape != Formation.Ring) { x = Math.Clamp((o.X + o.ToX) / 2, -edge, edge); z = Math.Clamp((o.Z + o.ToZ) / 2, -edge, edge); }
                LayBand(q, x, z, o);
                for (var k = 0; k < Infantry; k++) if (_squads[k].Band == band) Tell(_squads[k], o, into, ref n);
                at = 0; for (var k = 0; k < Infantry; k++) { var m = _squads[k]; if (m.Band != band) continue; PutBack(m, at, k); at += m.Count; }
            }
        }
        finally { _takenN = 0; }
        return n;
    }

    /// <summary>v0.1.4 (note 11): an order that would put its squad into a dug trench clicked on: a plain click to walk there in a shape that goes in (not Column or Ring), in a war.</summary>
    private bool FillsTrench(in Told o) => _w is not null && Asked(o) is not null && o.What == 0 && o.Kind is OrderKind.Move or OrderKind.Attack or OrderKind.Patrol && o.Shape is not (Formation.Column or Formation.Ring) && float.IsFinite(o.X + o.Z) && _d.Commands.TrenchNear > 0;

    /// <summary>v0.1.4 (note 11): squads given one click on a dug trench fill it as one (<see cref="FillTrench"/>): every man a place along its whole joined length, squad after squad in the
    /// order they stand, the rest behind it; told, then put back. No free place at all: each as it would alone.</summary>
    private void LayTrenchShared(ReadOnlySpan<Told> go, in Told click, Span<PostGuess> into, ref int n)
    {
        FillClear(); foreach (var o in go) if (FillsTrench(o) && SameDrag(o, click) && Asked(o) is { } q) FillAdd(q); if (_fillN == 0) return;
        Span<int> set = stackalloc int[_fillN]; _fillSet.AsSpan(0, _fillN).CopyTo(set); var size = 0; foreach (var k in set) size += _squads[k].Count;
        Keeping(size); var at = 0; foreach (var k in set) { Keep(_squads[k], at, k); at += _squads[k].Count; }
        var edge = _g.Half - 6; var p = new Vector2(Math.Clamp(click.X, -edge, edge), Math.Clamp(click.Z, -edge, edge)); var ok = FillTrench(p, p, Vector2.Zero, false);
        if (ok) foreach (var k in set) Tell(_squads[k], click with { Group = k }, into, ref n);
        at = 0; foreach (var k in set) { PutBack(_squads[k], at, k); at += _squads[k].Count; }
        if (!ok) foreach (var k in set) GuessOne(_squads[k], click with { Group = k }, into, ref n);
    }

    /// <summary>The set of <see cref="FillTrench"/> is this squad alone (not its band).</summary>
    private void FillOne(Squad q) { FillClear(); _fillSet[_fillN++] = q.I; }

    private static bool SameDrag(in Told a, in Told b) => a.X == b.X && a.Z == b.Z && a.ToX == b.ToX && a.ToZ == b.ToZ && a.What == b.What;

    /// <summary>The squads (bands: every member) of the orders that share one drag, each once, in the order of the orders. Scratch made once.</summary>
    [Save.Made("scratch of CopyPosts")] private int[] _dragSquads = [];
    private int DragSquads(ReadOnlySpan<Told> go, in Told first)
    {
        if (_dragSquads.Length < Infantry) _dragSquads = new int[Infantry]; var m = 0;
        foreach (var o in go)
        {
            if (Asked(o) is not { } q || o.What != 1 || o.Kind is not (OrderKind.Move or OrderKind.Attack or OrderKind.Patrol) || !SameDrag(o, first)) continue;
            for (var k = q.Band < 0 ? q.I : 0; k < (q.Band < 0 ? q.I + 1 : Infantry); k++) { if (q.Band >= 0 && _squads[k].Band != q.Band || Standing(_squads[k]) == 0) continue; var seen = false; for (var j = 0; j < m; j++) seen |= _dragSquads[j] == k; if (!seen && m < _dragSquads.Length) _dragSquads[m++] = k; }
        }
        return m;
    }

    /// <summary>One shape over every man of the squads that share a drag, as <see cref="LayBand"/> lays a band: each squad takes the next run of places; told, then put back.
    /// Drawn along a dug trench (not Ring or Column): they fill it, one squad after the other.</summary>
    private void LayShared(ReadOnlySpan<Told> go, in Told first, Span<PostGuess> into, ref int n)
    {
        var m = DragSquads(go, first); if (m == 0) return; var size = 0; var men = 0; float mx = 0, mz = 0;
        for (var j = 0; j < m; j++) { var q = _squads[_dragSquads[j]]; size += q.Count; men += Standing(q); mx += q.X; mz += q.Z; }
        Keeping(size); var at = 0; for (var j = 0; j < m; j++) { var q = _squads[_dragSquads[j]]; Keep(q, at, q.I); at += q.Count; }
        var edge = _g.Half - 6; var o = first with { Group = _dragSquads[0] }; var f = FrameOf(_squads[_dragSquads[0]], mx / m, mz / m, Math.Clamp(first.X, -edge, edge), Math.Clamp(first.Z, -edge, edge), o, men);
        var along = false; if (f.Shape is not (Formation.Ring or Formation.Column) && _w is not null) { FillClear(); for (var j = 0; j < m; j++) { if (_fillN == _fillSet.Length) Array.Resize(ref _fillSet, _fillN * 2); _fillSet[_fillN++] = _dragSquads[j]; } along = FillTrench(f.A, f.B, f.Face, false); } // v0.1.4 (note 11): along a dug trench, round its bends: they fill it as one
        var place = 0;
        for (var j = 0; j < m; j++)
        {
            var q = _squads[_dragSquads[j]];
            var at0 = place; if (!along) { Array.Fill(q.PostYaw, float.NaN); q.Anchor = -1; LayInto(q, f, ref place); LayRest(q, f.Mid.X, f.Mid.Y); KeepFrame(q, f, at0); q.Face = f.Shape == Formation.Ring ? float.NaN : MathF.Atan2(f.Face.X, f.Face.Y); }
            Tell(q, o with { Group = q.I }, into, ref n); // each place is taken for the squads after
        }
        at = 0; for (var j = 0; j < m; j++) { var q = _squads[_dragSquads[j]]; PutBack(q, at, q.I); at += q.Count; }
    }

    /// <summary>One squad's answer: its posts worked out as the order would, told, and put back.</summary>
    private void GuessOne(Squad q, in Told o, Span<PostGuess> into, ref int n)
    {
        var size = q.Count; Keeping(size); Keep(q, 0, 0);
        var edge = _g.Half - 6; var (order, x, z) = Target(q, o, Math.Clamp(o.X, -edge, edge), Math.Clamp(o.Z, -edge, edge));
        if (o.Kind == OrderKind.Stop) { for (var i = 0; i < q.Count; i++) { ref var b = ref _b[q.First + i]; q.PostX[i] = b.X; q.PostZ[i] = b.Z; q.PostNode[i] = b.InTrench ? b.Node : -1; q.PostYaw[i] = float.NaN; } } else if (o.Kind != OrderKind.Face) PostsFor(q, order, x, z, o);
        Tell(q, o, into, ref n); PutBack(q, 0, 0);
    }

    /// <summary>The squad's able men at their posts as they stand now (the order's posts, worked out), into the answer; each place is taken for the squads after.</summary>
    private void Tell(Squad q, in Told o, Span<PostGuess> into, ref int n)
    {
        for (var i = 0; i < q.Count && n < into.Length; i++)
        {
            ref var b = ref _b[q.First + i]; if (!b.Able) continue; var yaw = o.Kind == OrderKind.Face ? MathF.Atan2(o.X - q.X, o.Z - q.Z) : float.IsNaN(q.PostYaw[i]) ? MathF.Atan2(q.PostX[i] - b.X, q.PostZ[i] - b.Z) : q.PostYaw[i];
            float px = o.Kind == OrderKind.Face ? b.X : q.PostX[i], pz = o.Kind == OrderKind.Face ? b.Z : q.PostZ[i]; into[n++] = GuessAt(b.Id, px, pz, yaw, o.Kind == OrderKind.Face ? b.InTrench : q.PostNode[i] >= 0);
            if (_takenN < _taken.Length) _taken[_takenN++] = new Vector2(px, pz);
        }
    }

    /// <summary>One man's ghost: at X, Z looking along yaw; in a trench if he stands on one of the battle's nodes or in a war's dug line.</summary>
    private PostGuess GuessAt(int id, float px, float pz, float yaw, bool node)
    {
        var trench = node || _w is not null && _g.DugIn(px, pz); var cover = trench ? 1 : CoverAt(px, pz, yaw); return new PostGuess(id, px, pz, yaw, cover, trench || cover >= _d.Commands.LowCover ? Act.TakeCover : Act.Aim, trench, LevelOf(cover, trench));
    }

    /// <summary>Room for the posts of so many places (a squad, or a whole band), made once and kept.</summary>
    private void Keeping(int size)
    {
        if (_keepX.Length < size) { _keepX = new float[size]; _keepZ = new float[size]; _keepYaw = new float[size]; _keepNode = new int[size]; }
        if (_keepAnchor.Length < Infantry) { _keepAnchor = new int[Math.Max(Infantry, MostEyes)]; _keepFace = new float[_keepAnchor.Length]; } if (_keepFrame.Length < _keepAnchor.Length) _keepFrame = new FrameKept[_keepAnchor.Length];
    }
    private void Keep(Squad q, int at, int k) { var size = q.Count; Array.Copy(q.PostX, 0, _keepX, at, size); Array.Copy(q.PostZ, 0, _keepZ, at, size); Array.Copy(q.PostYaw, 0, _keepYaw, at, size); Array.Copy(q.PostNode, 0, _keepNode, at, size); _keepAnchor[k] = q.Anchor; _keepFace[k] = q.Face; _keepFrame[k] = new FrameKept { Shape = q.FrameShape, X = q.FrameX, Z = q.FrameZ, AlongX = q.AlongX, AlongZ = q.AlongZ, Face = q.FrameFace, Long = q.FrameLong, First = q.FrameFirst, Men = q.FrameMen }; }
    private void PutBack(Squad q, int at, int k) { var size = q.Count; Array.Copy(_keepX, at, q.PostX, 0, size); Array.Copy(_keepZ, at, q.PostZ, 0, size); Array.Copy(_keepYaw, at, q.PostYaw, 0, size); Array.Copy(_keepNode, at, q.PostNode, 0, size); q.Anchor = _keepAnchor[k]; q.Face = _keepFace[k]; ref var f = ref _keepFrame[k]; q.FrameShape = f.Shape; q.FrameX = f.X; q.FrameZ = f.Z; q.AlongX = f.AlongX; q.AlongZ = f.AlongZ; q.FrameFace = f.Face; q.FrameLong = f.Long; q.FrameFirst = f.First; q.FrameMen = f.Men; }

    /// <summary>Where the men of a moving squad will stand when they get there (the ghosts of an order already given); a band's, all its members'. Changes nothing.</summary>
    public int CopyGoing(int group, Span<PostGuess> into)
    {
        if ((uint)group >= (uint)Infantry) return 0; var band = _squads[group].Band; var n = 0;
        for (var k = band < 0 ? group : 0; k < (band < 0 ? group + 1 : Infantry); k++)
        {
            var q = _squads[k]; if (band >= 0 && q.Band != band || q.Order is not (Order.Reinforce or Order.Counter or Order.FallBack)) continue;
            for (var i = 0; i < q.Count && n < into.Length; i++) { ref var b = ref _b[q.First + i]; if (!b.Able) continue; var yaw = float.IsNaN(q.PostYaw[i]) ? MathF.Atan2(q.PostX[i] - b.X, q.PostZ[i] - b.Z) : q.PostYaw[i]; into[n++] = GuessAt(b.Id, q.PostX[i], q.PostZ[i], yaw, q.PostNode[i] >= 0); }
        }
        return n;
    }

    private Squad? Asked(in Told o) => o.Group >= 0 && o.Group < Infantry && Walks(o.Kind) && BandAble(_squads[o.Group]) > 0 ? _squads[o.Group] : null;

    /// <summary>What an order means for where the squad goes, as <see cref="Obey"/> carries it out.</summary>
    private (Order, float, float) Target(Squad q, in Told o, float x, float z) => o.Kind switch
    {
        OrderKind.Attack => (Order.Counter, x, z), OrderKind.Patrol => (q.HoldFire ? Order.Reinforce : Order.Counter, x, z), OrderKind.Hold => (Order.Hold, q.X, q.Z),
        OrderKind.Back => Behind(q) is var b ? (Order.FallBack, b.X, b.Y) : default, OrderKind.Follow when o.What >= 0 && o.What < Infantry => (Order.Reinforce, _squads[o.What].X, _squads[o.What].Z), OrderKind.Follow when Walking(o.What) => WalkFollowAt(o.What - Infantry) is var w ? (Order.Counter, w.X, w.Y) : default, /* v0.3.2 (v032-guns) */ _ => (Order.Reinforce, x, z),
    };

    /// <summary>What a squad has been told to do after this, oldest first.</summary>
    public int CopyQueue(int group, Span<Told> into) { if (group < 0 || group >= Infantry) return 0; var q = _squads[group]; var n = Math.Min(q.QueueN, into.Length); q.Queue.AsSpan(0, n).CopyTo(into); return n; }
}
