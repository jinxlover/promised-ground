using System.Numerics;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Net;

// v0.3 (mp-netwar): the questions the guest's window asks while aiming, and about one thing at a time (docs/ONLINE.md 7.2). The guest sends Ask (8) and keeps each answer
// (AskReply, 9) per identical question; it shows the last answer it has while a newer one is on its way, so the ghost of an order is one round trip behind the mouse.
// Kinds 0-14 are AskKind's. Kinds 15-23 (below) are this track's additions for the panels that ask about one body, building, layout or line.

/// <summary>The ask kinds after AskKind's own (docs/ONLINE.md 7.2).</summary>
public static class AskMore
{
    public const AskKind Unlocks = (AskKind)15, Modules = (AskKind)16, InspectBug = (AskKind)17, Kit = (AskKind)18, KitOf = (AskKind)19, Man = (AskKind)20, HoldsFire = (AskKind)21, LineWay = (AskKind)22, RoundsNear = (AskKind)23;
    /// <summary>v0.3.2 (protocol 3; contract; v032-orbit): GuessCall (an order) answered with a CallGuess through the guest's side (the ship's only).</summary>
    public const AskKind GuessCall = (AskKind)24;
    /// <summary>v0.3.9 (protocol 8; contract two; v039-think): what one of the guest's own bodies has in mind: u8 has, then a ThoughtNow.</summary>
    public const AskKind Thought = (AskKind)25;
    /// <summary>v0.3.10 (protocol 9; v0310-strip): GuessStrip (an order) answered with a StripGuess (the ship's guest only).</summary>
    public const AskKind GuessStrip = (AskKind)26;
    public const byte Last = 26;
}

/// <summary>The guest's answers, per question. Any thread; its own lock.</summary>
public sealed class AskCache
{
    private sealed class Entry { public byte[] Key = []; public int KeyLength; public byte[] Answer = []; public int AnswerLength; public bool Has; public double Asked = -1e9, Answered, Used; public uint Seq, SeqWas; } // SeqWas: the question before it, still without an answer: on a slow link that one is what comes
    private readonly object _gate = new(); private readonly IPipe _pipe; private readonly Side _side; private readonly double _keep; private readonly int _perSecond;
    private readonly PackW _key = new(512), _msg = new(1024); private readonly PackR _r = new();
    private readonly Dictionary<ulong, List<Entry>> _byKey = []; private readonly Dictionary<uint, Entry> _bySeq = []; private uint _seq; private int _count; private double _second; private int _sent; private readonly double _stripEvery; private double _stripAt = -1e9; // v0310-strip: GuessStrip is asked more seldom (match.stripsPerSecond)

    public AskCache(IPipe pipe, Side side, OnlineData.MatchData m) { _pipe = pipe; _side = side; _keep = Math.Clamp(m.AskCacheMs, 20, 10000) / 1000.0; _perSecond = PerSecond(m); _stripEvery = 1.0 / Math.Max(1, m.StripsPerSecond); }

    /// <summary>Questions a second, both ends: the guest asks no more, the host answers no more (review 5). The host answers each, so its messages stay under
    /// match.framesPerSecondMost: asksPerSecond, or less when frames, pages, orders' answers and LinkLimits.SpareMessages leave less.</summary>
    public static int PerSecond(OnlineData.MatchData m) => Math.Clamp(Math.Min(m.AsksPerSecond, m.FramesPerSecondMost - m.FramesPerSecond - m.PagesPerSecond - m.OrdersPerSecond - LinkLimits.SpareMessages), 1, 1000);

    /// <summary>Grows each time an answer comes.</summary>
    public int Version { get; private set; }

    /// <summary>When the answer that <see cref="Answer"/> last handed out came; long ago when there was none. It may be an old one: the answer to the question just sent isn't here yet.</summary>
    public double Came { get; private set; } = -1e9;

    /// <summary>Starts a question: write its arguments into the writer returned, then call <see cref="Answer"/>. Holds the cache's lock until Answer returns.</summary>
    public PackW Begin(AskKind kind) { Monitor.Enter(_gate); _key.Clear(); _key.U8((byte)kind); return _key; }

    /// <summary>The last answer to the question begun (a reader at its first byte; valid until the next Begin), or null when none came yet. Asks the host again when the answer
    /// is older than match.askCacheMs, within match.asksPerSecond.</summary>
    public PackR? Answer(double now)
    {
        try
        {
            var key = _key.Written; var h = Hash(key); if (!_byKey.TryGetValue(h, out var list)) _byKey[h] = list = new List<Entry>(1);
            Entry? e = null; foreach (var x in list) if (key.SequenceEqual(x.Key.AsSpan(0, x.KeyLength))) { e = x; break; }
            if (e is null) { if (_count >= LinkLimits.AsksKept) Prune(now); e = new Entry { Key = key.ToArray(), KeyLength = key.Length }; list.Add(e); _count++; }
            e.Used = now;
            if ((!e.Has || now - e.Answered > _keep) && now - e.Asked > Math.Max(_keep, 0.1) && (key[0] != (byte)AskMore.GuessStrip || now - _stripAt >= _stripEvery) && Budget(now) && _pipe.State == PipeState.Open)
            {
                if (e.SeqWas != 0) _bySeq.Remove(e.SeqWas); e.SeqWas = e.Seq; e.Seq = ++_seq == 0 ? ++_seq : _seq; _bySeq[e.Seq] = e; e.Asked = now; if (key[0] == (byte)AskMore.GuessStrip) _stripAt = now;
                FrameWriter.Head(_msg, FrameKind.Ask); _msg.U32(e.Seq); _msg.U8((byte)_side); _msg.Bytes(key); if (_pipe.Send(_msg.Written)) _sent++;
            }
            Came = e.Has ? e.Answered : -1e9; if (!e.Has) return null; _r.Reset(e.Answer, 0, e.AnswerLength); return _r;
        }
        finally { Monitor.Exit(_gate); }
    }

    /// <summary>An AskReply from the host (u32 seq, u8 kind, the answer).</summary>
    public void Took(PackR r, double now)
    {
        var seq = r.U32(); var kind = r.U8(); var answer = r.Bytes(r.Left);
        lock (_gate)
        {
            if (!_bySeq.Remove(seq, out var e) || e.Key[0] != kind) return; if (e.Answer.Length < answer.Length) e.Answer = new byte[Math.Max(16, answer.Length)];
            answer.CopyTo(e.Answer); e.AnswerLength = answer.Length; e.Has = true; e.Answered = now; Version++; if (seq == e.Seq) { if (e.SeqWas != 0) _bySeq.Remove(e.SeqWas); e.Seq = 0; } e.SeqWas = 0;
        }
    }

    /// <summary>Forgets every answer (a rejoin: the war went on meanwhile).</summary>
    public void Clear() { lock (_gate) { _byKey.Clear(); _bySeq.Clear(); _count = 0; } }

    private bool Budget(double now) { if (now - _second >= 1) { _second = now; _sent = 0; } return _sent < _perSecond; }

    private void Prune(double now)
    {
        foreach (var (k, list) in _byKey.ToArray()) { list.RemoveAll(e => now - e.Used > LinkLimits.AskUnusedSeconds); if (list.Count == 0) _byKey.Remove(k); }
        _count = 0; foreach (var l in _byKey.Values) _count += l.Count; if (_count >= LinkLimits.AsksKept) { _byKey.Clear(); _bySeq.Clear(); _count = 0; }
    }

    private static ulong Hash(ReadOnlySpan<byte> b) { var h = 14695981039346656037UL; foreach (var x in b) { h ^= x; h *= 1099511628211UL; } return h; }
}

/// <summary>The host's answers: one Ask in, one AskReply out, through the guest's eyes (the side overloads, and ViewFrom(far) around them, which NetHost holds).
/// Every argument is checked first: numbers finite and inside the map, groups the guest's own, bodies the guest sees now, buildings it knows. A question that fails a check, or
/// that the rules can't answer, gets no reply.</summary>
public sealed class AskHost
{
    private readonly BattleSim _war; private readonly Side _far; private readonly double _half;
    private readonly Vector2[] _points = new Vector2[Wire.MostListItems]; private readonly PostGuess[] _posts = new PostGuess[Wire.MostListItems]; private readonly Order[] _orders = new Order[Wire.MostListItems];
    private readonly int[] _ints = new int[Wire.MostListItems]; private readonly KitSlot[] _kit = new KitSlot[256]; private readonly ModuleInfo[] _modules = new ModuleInfo[256];

    public AskHost(BattleSim war, Side far) { _war = war; _far = far; _half = war.HalfSize; }

    /// <summary>The guest's own groups now (Panel.Groups), the bodies it sees (the last frame) and the buildings it knows (Panel.Buildings): NetHost fills them.</summary>
    public Func<int, bool> OwnGroup = _ => false, SeenBody = _ => false, KnownBuilding = _ => false;
    /// <summary>v0310-strip: one more GuessStrip may be answered now (match.stripsPerSecond). One that comes too soon gets no reply; the guest asks again.</summary>
    public Func<bool> StripTurn = () => true;

    /// <summary>Answers one Ask (the reader at its seq) into <paramref name="reply"/>. False: no reply.</summary>
    public bool Answer(PackR r, PackW reply)
    {
        var seq = r.U32(); var side = (Side)r.U8(); var kind = (AskKind)r.U8(); if (side != _far || (byte)kind > AskMore.Last) return false;
        FrameWriter.Head(reply, FrameKind.AskReply); reply.U32(seq); reply.U8((byte)kind); IWar w = _war; ICommanded c = _war; IBugWar b = _war;
        try
        {
            switch (kind)
            {
                case AskKind.CanBuild: { if (!TakeOrder(r, out var o)) return false; reply.One(_war.CanBuild(_far, o)); return true; }
                case AskKind.Guess: { if (!TakeOrder(r, out var o)) return false; reply.One(_war.Guess(_far, o)); return true; }
                case AskKind.Stakes: { if (!TakeOrder(r, out var o)) return false; var n = Math.Clamp(_war.CopyStakes(_far, o, _points, out var block), 0, _points.Length); reply.List<Vector2>(_points.AsSpan(0, n)); reply.One(block); return true; }
                case AskKind.Posts:
                    {
                        var n = r.Count(Wire.MostListItems); for (var i = 0; i < n; i++) if (!TakeOrder(r, out _orders[i])) return false;
                        var m = Math.Clamp(_war.CopyPosts(_far, _orders.AsSpan(0, n), _posts), 0, _posts.Length); reply.List<PostGuess>(_posts.AsSpan(0, m)); return true;
                    }
                case AskKind.CanEnter: { var g = r.I32(); if (!Place(r, out var x, out var z) || !OwnGroup(g)) return false; reply.One(_war.CanEnter(_far, g, x, z)); return true; }
                case AskKind.LineUp:
                    {
                        var n = r.Count(Wire.MostListItems); for (var i = 0; i < n; i++) { _ints[i] = r.I32(); if (!OwnGroup(_ints[i])) return false; }
                        if (!TakeOrder(r, out var click)) return false; var m = Math.Clamp(_war.LineUp(_far, _ints.AsSpan(0, n), click, _orders), 0, _orders.Length);
                        reply.VarU((ulong)m); for (var i = 0; i < m; i++) FrameWriter.OrderBody(reply, _orders[i]); return true;
                    }
                case AskKind.CanEntrench: { if (!TakeOrder(r, out var o)) return false; var (can, why) = _war.CanEntrench(_far, o); reply.Bool(can); reply.Str(why); return true; }
                case AskKind.Deconstruct:
                    {
                        if (!Place(r, out var x, out var z) || !Place(r, out var tx, out var tz)) return false; var g = _war.GuessDeconstruct(_far, x, z, tx, tz, _points);
                        reply.One(g); reply.List<Vector2>(_points.AsSpan(0, Math.Clamp(g.Count, 0, _points.Length))); return true;
                    }
                case AskKind.CrateStands: { var q = r.I32(); if (!Place(r, out var x, out var z) || !OwnGroup(q)) return false; reply.Bool(_war.CrateStands(_far, q, x, z)); return true; }
                case AskKind.DepotFor: { if (!Place(r, out var x, out var z)) return false; reply.VarI32(_war.DepotFor(_far, x, z)); return true; }
                case AskKind.WhyShort: { var g = r.I32(); if (!OwnGroup(g)) return false; var why = _war.WhyShort(_far, g, out var cut); reply.Str(why); reply.Bool(cut); return true; }
                case AskKind.JoinRefused:
                    {
                        var n = r.Count(Wire.MostListItems); for (var i = 0; i < n; i++) { _ints[i] = r.I32(); if (!OwnGroup(_ints[i])) return false; }
                        var why = _war.JoinRefused(_far, _ints.AsSpan(0, n)); reply.Bool(why is not null); reply.Str(why ?? ""); return true;
                    }
                case AskKind.InNestRange: { if (!Place(r, out var x, out var z)) return false; reply.Bool(_war.InNestRange(_far, x, z)); return true; }
                case AskKind.InInfluence: { if (!Place(r, out var x, out var z)) return false; reply.Bool(_war.InInfluence(_far, x, z)); return true; }
                case AskKind.EdgeDepth: { if (!Place(r, out var x, out var z)) return false; reply.F32(_war.EdgeDepth(_far, x, z)); return true; }
                case AskMore.Unlocks: { var make = r.I32(); if (make < 0 || make >= 4096) return false; reply.Str(w.Unlocks(make)); return true; }
                case AskMore.Modules: { var layout = r.I32(); if (layout < 0 || layout >= 4096) return false; var n = Math.Clamp(w.CopyModules(layout, _modules), 0, _modules.Length); reply.List<ModuleInfo>(_modules.AsSpan(0, n)); return true; }
                case AskMore.InspectBug: { var body = r.I32(); if (!SeenBody(body)) return false; reply.One(w.InspectBug(body)); return true; }
                case AskMore.Kit: { var body = r.I32(); if (!SeenBody(body)) return false; var n = Math.Clamp(w.CopyKit(body, _kit), 0, _kit.Length); reply.List<KitSlot>(_kit.AsSpan(0, n)); return true; }
                case AskMore.KitOf: { var of = r.I32(); if (!SeenBody(of) && !KnownBuilding(of)) return false; var n = Math.Clamp(w.CopyKitOf(of, _kit), 0, _kit.Length); reply.List<KitSlot>(_kit.AsSpan(0, n)); return true; }
                case AskMore.Man: { var body = r.I32(); if (!SeenBody(body)) return false; var has = c.CopyMan(body, out var man); reply.Bool(has); if (has) reply.One(man); return true; }
                case AskMore.Thought: { var body = r.I32(); if (!SeenBody(body) || !OwnGroup(c.GroupOf(body))) return false; var has = c.CopyThought(body, out var mind); reply.Bool(has); if (has) reply.One(mind); return true; } // v0.3.9 (contract two)
                case AskMore.HoldsFire: { var body = r.I32(); if (!SeenBody(body)) return false; reply.Bool(c.ManHoldsFire(body)); return true; }
                case AskMore.LineWay:
                    {
                        var line = r.One<LineNow>(); if (!KnownBuilding(line.From) || !KnownBuilding(line.To) || !float.IsFinite(line.X + line.Z)) return false;
                        var n = Math.Clamp(w.CopyLineWay(line, _points), 0, _points.Length); reply.List<Vector2>(_points.AsSpan(0, n)); return true;
                    }
                case AskMore.GuessCall: { if (!TakeOrder(r, out var o)) return false; reply.One(_war.GuessCall(_far, o)); return true; } // v0.3.2 (contract; v032-orbit)
                case AskMore.GuessStrip: { if (!TakeOrder(r, out var o) || !StripTurn()) return false; reply.One(_war.GuessStrip(_far, o)); return true; } // v0310-strip
                case AskMore.RoundsNear: { if (!Place(r, out var x, out var z)) return false; var reach = r.F32(); if (!float.IsFinite(reach) || reach < 0 || reach > _half * 2) return false; reply.VarI32(w.RoundsNear(x, z, reach)); return true; }
                default: return false;
            }
        }
        catch (Exception e) when (e is IndexOutOfRangeException or ArgumentException or InvalidOperationException or NullReferenceException or KeyNotFoundException or OverflowException)
        {
            GameLog.Say(Area.Orders, $"An online question ({kind}) could not be answered: {e.Message}"); return false;
        }
    }

    /// <summary>An order inside a question: finite numbers inside the map, a known kind, the guest's own group (or none), a man it sees (or none).</summary>
    private bool TakeOrder(PackR r, out Order o)
    {
        o = FrameReader.OrderBody(r);
        return Enum.IsDefined(o.Kind) && In(o.X) && In(o.Z) && In(o.ToX) && In(o.ToZ) && (o.Group == -1 || OwnGroup(o.Group) || o.Kind == OrderKind.AskSend && o.Group > 0 /* v0.3.10 (v0310-hand): a request's Number */) && (o.Man == -1 || SeenBody(o.Man)) && Enum.IsDefined(o.Shape);
    }
    private bool Place(PackR r, out float x, out float z) { x = r.F32(); z = r.F32(); return In(x) && In(z); }
    private bool In(float v) => float.IsFinite(v) && Math.Abs(v) <= _half * 1.5 + 100;
}
