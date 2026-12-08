using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

// v0.1.1 (A3.1, owed: Shift+order to one man replaced his orders instead of queueing; owed-window track): a man told alone queues with Shift as a squad does. The rules keep one
// order a man (BattleSim.Orders.cs GiveMan), so the queue is kept here, on the window side: an order with Shift waits while he is still on his way, and goes to him once he is there
// (within 3 m of his spot, or standing still for 2.5 s). Without Shift his queue is gone; an order to his whole squad takes him back into it, and his queue goes too.
// Patrol and Follow never end, as with squads. The queue isn't saved with the war (it is the hands', not the rules'). Times are the war's (its ticks), so a pause or
// a slower speed doesn't send the next order early (review: in window seconds, Shift-orders given while paused all went after 2.5 s each and he took only the last).
public sealed partial class Commands
{
    private const int QueueMen = 64, QueueEach = 8; private const float Arrived = 3, StillFor = 2.5f;
    private readonly int[] _qMan = new int[QueueMen], _qGroup = new int[QueueMen], _qLen = new int[QueueMen]; private int _qN;
    private readonly Order[] _qNow = new Order[QueueMen], _qWait = new Order[QueueMen * QueueEach];
    private readonly float[] _qSince = new float[QueueMen], _qStill = new float[QueueMen]; private readonly Vector2[] _qLast = new Vector2[QueueMen]; private readonly bool[] _qSeen = new bool[QueueMen];

    /// <summary>For the tests: orders waiting for this man (body Id) after the one he is on.</summary>
    public int QueuedFor(int body) => QueueAt(body) is >= 0 and var k ? _qLen[k] : 0;
    private int QueueAt(int body) => Array.IndexOf(_qMan, body, 0, _qN);
    private static bool Walks(OrderKind k) => k is OrderKind.Move or OrderKind.Attack or OrderKind.Back;
    private static bool Endless(OrderKind k) => k is OrderKind.Patrol or OrderKind.Follow;

    /// <summary>One order for one man (Order.Man set), from <see cref="GiveMen"/>: with Shift, after what he is doing; else instead of it.</summary>
    private void GiveOneMan(PlayContext c, in Order one)
    {
        var k = QueueAt(one.Man);
        if (one.Then && one.Kind != OrderKind.HoldFire && k >= 0 && Busy(k)) { if (_qLen[k] < QueueEach) _qWait[k * QueueEach + _qLen[k]++] = one; else Say("Queue full"); return; }
        if (one.Kind != OrderKind.HoldFire) Track(c, one with { Then = false }, k, WarNow(c)); c.Battle.Give(one with { Then = false }); // hold fire is his at once and changes no way
    }

    /// <summary>He is still on his way, or something waits after it.</summary>
    private bool Busy(int k) => _qLen[k] > 0 || Endless(_qNow[k].Kind) || Walks(_qNow[k].Kind);

    /// <summary>What he was told now: kept while he walks or patrols; an order done at once (Hold, Stop, Face) leaves nothing to wait on.</summary>
    private void Track(PlayContext c, in Order o, int k, float now)
    {
        if (k >= 0 && !o.Then) _qLen[k] = 0; // a new order without Shift: his queue is gone
        if (!Walks(o.Kind) && !Endless(o.Kind)) { if (k >= 0 && _qLen[k] == 0) DropQueueAt(k); else if (k >= 0) _qNow[k] = o; return; }
        if (k < 0) { if (_qN == QueueMen) return; k = _qN++; _qMan[k] = o.Man; _qLen[k] = 0; }
        _qNow[k] = o; _qGroup[k] = o.Group; _qSince[k] = now; _qStill[k] = 0; _qLast[k] = new Vector2(float.NaN);
    }

    private void DropQueueAt(int k)
    {
        var last = --_qN; if (k == last) return; _qMan[k] = _qMan[last]; _qGroup[k] = _qGroup[last]; _qLen[k] = _qLen[last]; _qNow[k] = _qNow[last]; _qSince[k] = _qSince[last]; _qStill[k] = _qStill[last]; _qLast[k] = _qLast[last];
        Array.Copy(_qWait, last * QueueEach, _qWait, k * QueueEach, QueueEach);
    }

    /// <summary>An order to a whole group: its men told alone are back in its order (the rules' Rejoin), so their queues go.</summary>
    private void DropQueuesOf(int group) { for (var k = _qN - 1; k >= 0; k--) if (_qGroup[k] == group) DropQueueAt(k); }

    /// <summary>Every frame: each man with a queue, there yet? Then the next order. The fallen, the running and those gone leave it.</summary>
    private void ManQueueTick(PlayContext c)
    {
        if (_qN == 0) return; Array.Clear(_qSeen, 0, _qN); var wn = WarNow(c); var dt = Math.Max(0, wn - _qTickAt); _qTickAt = wn;
        foreach (ref readonly var b in c.Battle.Bodies)
        {
            var k = QueueAt(b.Id); if (k < 0) continue; if (b.Act is Act.Dead or Act.Wounded || b.Broken || c.Battle.GroupOf(b.Id) is not (>= 0 and var g)) continue; _qSeen[k] = true; _qGroup[k] = g;
            var at = new Vector2((float)b.X, (float)b.Z); _qStill[k] = float.IsNaN(_qLast[k].X) || Vector2.Distance(at, _qLast[k]) > 0.05f ? 0 : _qStill[k] + dt; _qLast[k] = at;
            ref readonly var now = ref _qNow[k]; if (Endless(now.Kind)) continue;
            var there = !Walks(now.Kind) || now.Kind != OrderKind.Back && Vector2.Distance(at, new Vector2(now.X, now.Z)) < Arrived || _qStill[k] > StillFor && wn - _qSince[k] > StillFor;
            if (!there) continue; if (_qLen[k] == 0) { _qNow[k] = _qNow[k] with { Kind = OrderKind.Hold }; continue; } // there, nothing waits: dropped below
            var next = _qWait[k * QueueEach] with { Group = g, Then = false }; _qLen[k]--; Array.Copy(_qWait, k * QueueEach + 1, _qWait, k * QueueEach, _qLen[k]);
            c.Battle.Give(next); _qNow[k] = next; _qSince[k] = wn; _qStill[k] = 0;
        }
        for (var k = _qN - 1; k >= 0; k--) if (!_qSeen[k] || _qLen[k] == 0 && !Walks(_qNow[k].Kind) && !Endless(_qNow[k].Kind)) DropQueueAt(k);
    }
    private float _qTickAt;
    /// <summary>The war's own seconds (its ticks): stand still while paused, slower at slow speed.</summary>
    private static float WarNow(PlayContext c) => c.Battle.Tick / (float)ISimView.TicksPerSecond;

    /// <summary>The men in hand: what waits in their queue, numbered from where they go now, as a squad's.</summary>
    private void DrawManQueues(PlayContext c, IUi ui, int c0 = -1)
    {
        for (var k = 0; k < _qN; k++)
        {
            if (_qLen[k] == 0 || ManAt(_qMan[k]) < 0) continue; var from = new Vector2(_qNow[k].X, _qNow[k].Z);
            for (var q = 0; q < _qLen[k]; q++) { var o = _qWait[k * QueueEach + q]; if (!Walks(o.Kind) && o.Kind != OrderKind.Patrol || o.Kind == OrderKind.Back) continue; var to = new Vector2(o.X, o.Z); Lead(c, ui, from, to, (o.Kind == OrderKind.Attack ? Orange : White) with { W = 0.5f }, 2); /* v0.1.3 (#20) */ ui.Word(to, 2, Num(q + 2), White, 16); NoteWaypoint(c0, q, _qMan[k], to); from = to; }
        }
    }
}
