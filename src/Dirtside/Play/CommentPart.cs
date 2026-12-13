using System.Numerics;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

// v0.3.10 (comments-talk; docs/v0310/21-comments-plan.md 2 and 5): our men say a few words about what is happening to them, only while one is zoomed in, and seldom. This file holds every limit
// (Allows, May, Say) and the choice of the line; what happened is in CommentPart.Happens.cs, who could say something true about it in CommentPart.Says.cs, what is seen in CommentWatch.cs, the
// words in CommentLines.cs, where they stand in Labels.Speech.cs. The aircraft's situations (A1 to A7) are the air track's: it fills the Air... hooks in a file of its own and has no limits there.
//
// Zoomed out: one comparison a frame. Zoomed in: look.comments.look times a second everything in view is looked over once; a few who have something true to say are offered to the labels,
// and the first who finds room speaks. Nothing waits in a queue. Nothing is made while playing. Only for who plays our side, and only of what our side sees.
public sealed partial class CommentPart : IPlayPart
{
    /// <summary>One man who could say something now. Who, Squad: him (Born) and his squad's place; Man: his place in view, -1: not a man (the air track). True: conditions known to hold, Must: what
    /// the line has to ask for. X, Z: where it is about (the line's direction is from him to there); Bug, Big: the bug it is about (its place in the look, its name), -1 none. Thing: the
    /// happening it comes from, 0 none; Began: the order or the fight it belongs to. Instead: whose words give way. AnswerTo: whom he answers. Far (comments-air): a big bug that is not close: only a line that says where it is.</summary>
    private struct Cue
    {
        public Talk Talk; public TalkClass Class; public int Importance, Who, Man, Squad, Bug, Big, Thing, Instead, AnswerTo, Building; public bool Answer, Hasty, Far; public Talker Is; public UInt128 True, Must; public float X, Z, Score, Began; public Vector2 Head;
        public TalkWay Way; public CommentLine? Line; public string Text;
    }
    /// <summary>One who speaks. Since: from when; Left: from when his words fade (0: they don't); then he counts for nothing any more and is only told on until they are gone.</summary>
    private struct Live { public int Who, Squad, Importance, Place; public float Since, Left; }
    private struct Said { public int Who, Squad; public Talk Talk; public bool Light; public float At; }

    private const int MostCues = 32; private const float Never = -1e9f, Cut = 1; // a bubble is never cut short in its first second
    private readonly CommentLines _lines = CommentLines.Now; private readonly CommentWatch _watch = new(); private readonly Random _dice = new();
    private readonly Cue[] _cues = new Cue[MostCues], _offers = new Cue[MostCues]; private int _cuesN, _offersN; private readonly Live[] _live = new Live[16]; private int _liveN;
    /// <summary>Everything said, the newest over the oldest: every "not again for so long" is read from it. <see cref="Forget"/> takes a squad out of it when its number is used again.</summary>
    private readonly Said[] _said = new Said[256]; private int _saidN;
    private readonly float[] _talkAt = new float[Enum.GetValues<Talk>().Length], _lineAt, _manSaid = new float[CommentWatch.MostMen], _squadSaid = new float[CommentWatch.MostSquads]; private readonly int[] _lastLine = new int[Enum.GetValues<Talk>().Length];
    /// <summary>Our own clock: seconds by the clock on the wall while the battle runs, never more than a tenth for one frame.</summary>
    private float _now, _dt, _from, _nextLook, _lastAt = Never, _quietAt = Never, _fightAt = Never, _stoppedAt = Never; private bool _on, _drawn, _direct, _first; private Vector2 _mouse, _at; private int _me, _inWindow, _lightInWindow, _most;
    // The second man who answers the first.
    private CommentLine? _asked; private int _asker, _askerSquad, _askedImportance; private TalkClass _askedClass; private float _answerAt;
    // What one man has in mind, asked when he is about to speak. Online the answer comes later: one man is asked at a look, and believed
    // when the answer to that question is here (_mindFrom: since when he is asked, by the link's clock).
    private int _mindWho, _mindLook = -9; private bool _mindKnown; private double _mindFrom; private ThoughtNow _mind; private ManInfo _man;

    public string Name => "Comments";
    public CommentPart(PlayContext c) { _lineAt = new float[Math.Max(1, _lines.Count)]; Array.Fill(_lineAt, Never); Array.Fill(_talkAt, Never); Array.Fill(_lastLine, -1); }
    public void Dispose() { }

    private static BattleData.CommentsLook Numbers(PlayContext c) => ((c.Battle as IChanging)?.Data ?? null)?.Look.Comments ?? BattleData.GameLook.Comments;

    public void Update(PlayContext c, PlayInput input)
    {
        if (_on && !_drawn) Stop(); /* the interface is hidden (F10) */ _drawn = false; _dt = Math.Clamp(input.Dt, 0, 0.1f); if (c.Speed > 0) _now += _dt; _mouse = input.OverPanel ? new(float.NaN) : input.Mouse;
    }

    public void Draw(PlayContext c, IUi paper)
    {
        var k = Numbers(c); var direct = c.Direct is DirectView.First or DirectView.Shoulder; /* the aim view of a gun is the commander's own camera, from high up: the zoom decides there */ var width = c.Camera.ViewWidthMetres;
        if (!direct && width >= k.Far || c.Me != Side.Humans || c.MapOpen || c.Speed > k.Fastest || _lines.Count == 0 || c.War is null || c.Sight is null || paper is not Ui ui || ui.Project is not { } project) { if (_on) Stop(); return; }
        _drawn = true; var at = direct ? Mine(c) : c.At; var far = direct ? 25 : MathF.Max(20, width / 2); if (_on && (direct != _direct || Vector2.DistanceSquared(at, _at) > far * far)) Stop(); _at = at; _direct = direct; if (!_on) Start(k);
        var share = direct ? 1 : k.Share(width); var held = c.Speed == 0; c.Labels.Listen(k, share, _dt, held);
        if (_offersN > 0) { var who = c.Labels.Spoke; if (who != Labels.Nobody) for (var i = 0; i < _offersN; i++) if (_offers[i].Who == who) { Say(_offers[i], k); break; } Array.Clear(_offers, 0, _offersN); _offersN = 0; }
        Speaking(c, project, k); if (!held && _now >= _nextLook) { _nextLook = _now + 1 / k.Look; Look(c, ui, project, k, share, width); } if (_liveN + _offersN > 0) Clear(c, project);
    }

    private void Start(BattleData.CommentsLook k)
    {
        _on = _first = true; _from = _now + k.AfterZoom; _nextLook = _now; _night = -1; if (_now - _stoppedAt > k.SquadRest) Forget(-1); // a squad's number may have been used again meanwhile
        AirClear();
    }
    /// <summary>Nobody speaks and nothing about the men is kept. What was said, and when, stays: zooming out and in again gives nobody his turn back.</summary>
    private void Stop()
    {
        _on = false; _stoppedAt = _now; _watch.Clear(); Array.Clear(_things, 0, _thingsN); _thingsN = 0; Array.Clear(_cues, 0, _cuesN); Array.Clear(_offers, 0, _offersN); Array.Clear(_live, 0, _liveN); _cuesN = _offersN = _liveN = 0; _asked = null; _mindLook = -9; _hitAt = Never; AirClear();
    }
    /// <summary>A squad's place is used again (-1: perhaps any): what was said by whoever had it counts only for the man and the words.</summary>
    private void Forget(int squad) { for (var i = 0; i < Math.Min(_saidN, _said.Length); i++) if (squad < 0 || _said[i].Squad == squad) _said[i].Squad = int.MinValue; if (squad < 0 || _askerSquad == squad) _asked = null; for (var i = 0; i < _liveN; i++) if (_live[i].Squad == squad) _live[i].Squad = int.MinValue; }

    /// <summary>Where the man stands whom the player drives by hand.</summary>
    private Vector2 Mine(PlayContext c)
    {
        if (c.DirectBody < 0) { var gun = _at; AirMine(c, ref gun); return gun; } /* an aircraft's gun by hand: it has no body */ var bodies = c.Battle.Bodies; if ((uint)_me >= (uint)bodies.Length || bodies[_me].Id != c.DirectBody) { var found = -1; for (var i = 0; i < bodies.Length && found < 0; i++) if (bodies[i].Id == c.DirectBody) found = i; if (found < 0) return _at; _me = found; }
        return new((float)bodies[_me].X, (float)bodies[_me].Z);
    }

    /// <summary>Those who speak: where their heads are now. One who is dead, or where one can't see him, isn't told on, and his words go at once.</summary>
    private void Speaking(PlayContext c, Ui.Projection project, BattleData.CommentsLook k)
    {
        var n = 0; var bodies = c.Battle.Bodies;
        for (var i = 0; i < _liveN; i++)
        {
            var l = _live[i]; var there = false; Vector2 head = default;
            if (l.Who < 0) AirHead(c, project, l.Who, ref head, ref there);
            else if (CommentWatch.BodyOf(bodies, l.Who, ref l.Place) is >= 0 and var at) { ref readonly var b = ref bodies[at]; there = b.Act != Act.Dead && _watch.Shown(c, b) && (!_direct || Vector2.Distance(new((float)b.X, (float)b.Z), _at) < k.DirectMetres) && CommentWatch.HeadOf(c, project, b, out head); }
            if (!there || l.Left > 0 && _now - l.Left > k.FadeOut) continue; if (!c.Labels.Tell(l.Who, head) && l.Left <= 0) l.Left = _now; _live[n++] = l;
        }
        Array.Clear(_live, n, _liveN - n); _liveN = n;
    }

    /// <summary>While anyone speaks: nothing over a man who is down or a medic at work; a new bubble looks for a place clear of the heads near by.</summary>
    private void Clear(PlayContext c, Ui.Projection project)
    {
        var bodies = c.Battle.Bodies;
        for (var i = 0; i < _watch.N; i++)
        {
            ref var m = ref _watch.Men[i]; var hush = m.Down || m.Cares; var mate = false; for (var j = 0; j < _offersN && !hush && !mate; j++) { float dx = _offers[j].Man >= 0 ? m.X - _watch.Men[_offers[j].Man].X : 1e6f, dz = _offers[j].Man >= 0 ? m.Z - _watch.Men[_offers[j].Man].Z : 1e6f; mate = dx * dx + dz * dz < 144; }
            if (!hush && !mate || CommentWatch.BodyOf(bodies, m.Born, ref m.Place) < 0) continue; ref readonly var b = ref bodies[m.Place];
            if (!CommentWatch.HeadOf(c, project, b, out var head) || !CommentWatch.HeadOf(c, project, b, out var foot, 0)) continue; var metre = Vector2.Distance(head, foot) / CommentWatch.Tall(b);
            if (hush) { var half = new Vector2(m.Down ? 0.9f : 0.5f, 0) * metre; c.Labels.Hush(new Vector2(MathF.Min(head.X, foot.X), MathF.Min(head.Y, foot.Y)) - half, new Vector2(MathF.Abs(head.X - foot.X), MathF.Abs(head.Y - foot.Y)) + 2 * half); } else c.Labels.Mate(head + new Vector2(-0.25f, 0.2f) * metre, new Vector2(0.5f, 0.4f) * metre);
        }
    }

    // ---- The look

    private void Look(PlayContext c, Ui ui, Ui.Projection project, BattleData.CommentsLook k, float share, float width)
    {
        var inView = _direct ? k.DirectMetres * 1.5f : width * 0.75f; _watch.Take(c, ui, project, k, _now, _at, _direct ? k.DirectMetres : width * 1.5f + 20, inView);
        if (_watch.GoneN > _watch.Gone.Length) Forget(-1); else for (var i = 0; i < _watch.GoneN; i++) Forget(_watch.Gone[i]);
        if (_watch.BugsInView || _first && FightsIn(c, inView)) _fightAt = _now; Happens(c, k); AirSee(c, k); _first = false; Late();
        if (_now < _from || share < k.StartShare || Over(c)) return; Limits(k); var ask = false; AirOpen(ref ask); var due = _asked is not null && _now >= _answerAt; if (!ask && !due && !Allows(1, TalkClass.Urgent, k)) return; // the limits let nobody speak: what changed is noted, nothing more is looked for
        _cuesN = 0; _mid = float.IsFinite(_mouse.X) && !_direct ? _mouse : ui.Size / 2; FromThings(c, k); FromWhatLasts(c, k); FromRounds(c, k); FromAnswer(c, k); AirLook(c, ui, project, k); Offers(c, ui, k); Array.Clear(_cues, 0, _cuesN); _cuesN = 0;
    }

    private static bool Over(PlayContext c) => c.Battle switch { BattleSim s => s.End != BattleEnd.None, Net.RemoteWar r => r.End != BattleEnd.None, _ => false };
    /// <summary>There was fighting here before anybody looked: the marks of the small map's fights, which hide what our side can't see.</summary>
    private bool FightsIn(PlayContext c, float reach) { foreach (ref readonly var f in c.Sight!.Fights) if (Vector2.Distance(new(f.X, f.Z), _at) < reach) return true; return false; }

    private void Offers(PlayContext c, Ui ui, BattleData.CommentsLook k)
    {
        // Online: who was asked and hasn't been answered yet is asked on, or the first man of each look would be a new question and a slow link would never answer one in time.
        if (!_mindKnown && _mindLook == _watch.Look - 1 && c.Battle is Net.RemoteWar far && far.LinkTime - _mindFrom < StillTrue) for (var i = 0; i < _cuesN; i++) if (_cues[i].Who == _mindWho && _cues[i].Man >= 0) { Mind(c, _watch.Men[_cues[i].Man]); break; }
        for (var i = 0; i < _cuesN && _offersN < Math.Min(k.Offers, _offers.Length); i++)
        {
            ref var q = ref _cues[i]; var twice = false; for (var j = 0; j < _offersN && !twice; j++) twice = _offers[j].Who == q.Who; if (twice || !Pick(c, ref q, k) || _direct && q.Man >= 0 && !Sees(c, _watch.Men[q.Man])) continue;
            _offers[_offersN++] = q; c.Labels.Offer(q.Who, q.Head, q.Text, k.Shows(q.Line!.Words), q.Instead);
        }
    }

    // ---- Every limit (the numbers: planet.json look.comments)

    private static bool Light(TalkClass t) => t is TalkClass.Fight or TalkClass.Quiet;
    private static float ManWait(TalkClass t, BattleData.CommentsLook k) => t switch { TalkClass.Ask => 0, TalkClass.Urgent => k.ManUrgent, TalkClass.Fight => k.ManFight, _ => k.ManQuiet };
    private static float SquadWait(TalkClass t, BattleData.CommentsLook k) => t switch { TalkClass.Ask => 0, TalkClass.Urgent => k.SquadUrgent, TalkClass.Fight => k.SquadFight, _ => k.SquadQuiet };
    private static float Chance(TalkClass t, BattleData.CommentsLook k) => t switch { TalkClass.Fight => k.ChanceFight, TalkClass.Quiet => k.ChanceQuiet, _ => 1 };

    /// <summary>What was said lately, once a look: how many in the window, and when each man in view and each squad last spoke.</summary>
    private void Limits(BattleData.CommentsLook k)
    {
        Array.Fill(_manSaid, Never, 0, _watch.N); Array.Fill(_squadSaid, Never); _inWindow = _lightInWindow = 0; _most = _direct ? k.MostDirect : k.Most;
        for (var i = 0; i < Math.Min(_saidN, _said.Length); i++)
        {
            ref var s = ref _said[i]; if (_now - s.At < k.Window) { _inWindow++; if (s.Light) _lightInWindow++; } var m = _watch.ByBorn(s.Who); if (m >= 0) _manSaid[m] = MathF.Max(_manSaid[m], s.At); if ((uint)s.Squad < CommentWatch.MostSquads) _squadSaid[s.Squad] = MathF.Max(_squadSaid[s.Squad], s.At);
        }
    }

    /// <summary>Whether anybody at all may say something of this importance now: the pause since the last one, so many in the window, so few of them light, the last kept for importance 1; no
    /// quiet talk beside or soon after a fight, and 40 s between any two. A squad asking for aircraft is only held by the pause. An answer is not: it has its own (answerFrom, answerTo).</summary>
    private bool Allows(int importance, TalkClass type, BattleData.CommentsLook k, bool answer = false)
    {
        if (!answer && _now - _lastAt < (type is TalkClass.Ask or TalkClass.Urgent ? k.GapUrgent : k.Gap)) return false; if (type == TalkClass.Ask) return true;
        if (_inWindow >= k.InWindow - (importance == 1 ? 0 : k.Kept) || Light(type) && _lightInWindow >= k.WindowFight) return false; return type != TalkClass.Quiet || _now - _fightAt >= k.QuietAfter;
    }
    private bool Allows(Talk talk, BattleData.CommentsLook k)
    {
        var t = _lines.Of(talk); if (t.Lines.Length == 0 || !Allows(t.Importance, t.Class, k)) return false;
        return t.Class switch { TalkClass.Urgent => _now - _talkAt[(int)talk] >= k.ViewUrgent, TalkClass.Fight => _now - _talkAt[(int)talk] >= k.ViewFight, TalkClass.Quiet => _now - _quietAt >= k.ViewQuiet, _ => true };
    }

    private float LastSaid(int who, int squad, Talk talk) { var at = Never; for (var i = 0; i < Math.Min(_saidN, _said.Length); i++) { ref var s = ref _said[i]; if ((who == int.MinValue || s.Who == who) && (squad == int.MinValue || s.Squad == squad) && (talk == Talk.None || s.Talk == talk)) at = MathF.Max(at, s.At); } return at; }

    /// <summary>Whether he may say it: himself, his squad, this situation, and the places on the screen. Sets whose words give way, if somebody's must.</summary>
    private bool May(ref Cue q, BattleData.CommentsLook k)
    {
        q.Instead = Labels.Nobody; if (!(q.Answer ? Allows(q.Importance, q.Class, k, true) : Allows(q.Talk, k))) return false; var ask = q.Class == TalkClass.Ask;
        if (!ask && _now - (q.Man >= 0 ? _manSaid[q.Man] : LastSaid(q.Who, int.MinValue, Talk.None)) < ManWait(q.Class, k)) return false;
        if (!ask && !q.Answer && (q.Importance != 1 && _now - ((uint)q.Squad < CommentWatch.MostSquads ? _squadSaid[q.Squad] : LastSaid(int.MinValue, q.Squad, Talk.None)) < k.SquadRest || _now - LastSaid(int.MinValue, q.Squad, q.Talk) < SquadWait(q.Class, k))) return false;
        int his = -1, mates = 0, least = -1, all = 0; for (var i = 0; i < _liveN; i++)
        {
            ref var l = ref _live[i]; if (l.Who == q.Who) return false; if (l.Left > 0) continue; all++; if (l.Squad == q.Squad) { mates++; his = i; }
            if (Gives(l, ask, q.Class) && (least < 0 || l.Importance > _live[least].Importance || l.Importance == _live[least].Importance && l.Since < _live[least].Since)) least = i;
        }
        if (mates > 0 && !(q.Answer && mates == 1 && _live[his].Who == q.AnswerTo)) { if (mates > 1 || !Gives(_live[his], ask, q.Class)) return false; q.Instead = _live[his].Who; return true; } // one to a squad
        if (all < _most) return true; if (least < 0) return false; q.Instead = _live[least].Who; return true;
    }
    /// <summary>Whether this one's words give way to more important ones: quiet talk and importance 6 to urgent ones, any light one to a squad asking for aircraft, and never in their first second.</summary>
    private bool Gives(in Live l, bool ask, TalkClass to) => _now - l.Since >= Cut && (ask ? l.Importance >= 4 : to == TalkClass.Urgent && l.Importance >= 6);

    /// <summary>The dice for what lasts: thrown when it begins and somebody may speak of it at all, then again only after the squad's wait. Passed, it holds until it is said or is over.</summary>
    private bool Throws(ref Throw t, Talk talk, BattleData.CommentsLook k)
    {
        t.Held = _watch.Look; if (t.Passed) return true; if (_now < t.Next || !Allows(talk, k)) return false; var type = _lines.Of(talk).Class; t.Next = _now + SquadWait(type, k); return t.Passed = _dice.NextSingle() < Chance(type, k);
    }
    private static void Ends(ref Throw t, int look) { if (t.Held != look) t.Passed = false; }

    /// <summary>He found room: his bubble shows. The only place where anything is counted as said.</summary>
    private void Say(in Cue q, BattleData.CommentsLook k)
    {
        for (var i = 0; i < _liveN; i++) if (_live[i].Who == q.Instead) _live[i].Left = _now;
        if (_liveN < _live.Length) _live[_liveN++] = new Live { Who = q.Who, Squad = q.Squad, Importance = q.Importance, Place = q.Man >= 0 && q.Man < _watch.N ? _watch.Men[q.Man].Place : -1, Since = _now };
        _said[_saidN++ % _said.Length] = new Said { Who = q.Who, Squad = q.Squad, Talk = q.Answer ? Talk.Answer : q.Talk, Light = Light(q.Class), At = _now }; if (_saidN >= 2 * _said.Length) _saidN -= _said.Length; // it stays full
        _lastAt = _now; var line = q.Line!; _lineAt[line.Id] = _now; _lastLine[(int)line.Talk] = line.Id; if (!q.Answer) { _talkAt[(int)q.Talk] = _now; if (q.Class == TalkClass.Quiet) _quietAt = _now; Spend(q, k); }
        _asked = !q.Answer && line.Answers.Length > 0 && q.Man >= 0 ? line : null; _asker = q.Who; _askerSquad = q.Squad; _askedImportance = q.Importance; _askedClass = q.Class; _answerAt = _now + float.Lerp(k.AnswerFrom, k.AnswerTo, _dice.NextSingle()); AirSaid(q);
    }

    // ---- Who is offered, and what he says

    /// <summary>Puts him on the list, if the limits let him: the lowest importance first; then a man of a squad in hand, the one at its far edge first (no ring lies over his head); then whoever
    /// is nearest to the mouse or the middle of the view. rank: the second or third who could say the same.</summary>
    private void Want(Cue q, int man, int rank, PlayContext c, BattleData.CommentsLook k)
    {
        ref var m = ref _watch.Men[man]; ref var s = ref _watch.Squads[m.Squad]; q.Man = man; q.Who = m.Born; q.Squad = m.Squad; q.Head = m.Head; q.Way = CommentLines.WayOf(q.X - m.X, q.Z - m.Z);
        q.Is |= (m.Role == RoleLeader ? Talker.Sergeant : 0) | (m.Role == RoleMedic ? Talker.Medic : 0) | (m.Rank >= 2 || m.Level >= 2 ? Talker.Old : m.Rank == 0 && m.Level == 0 ? Talker.Green : 0);
        var hand = s.Hand || m.Id == c.ChosenMan || m.Role == RoleHand && c.HandsN > 0 && Array.IndexOf(c.Hands, m.Id, 0, c.HandsN) >= 0; q.Score = rank * 300 + (hand ? -5e5f - MathF.Min(4000, 20 * Vector2.Distance(new(m.X, m.Z), new(s.X, s.Z))) : MathF.Min(9000, Vector2.Distance(m.Head, _mid))); Want(q, k);
    }
    /// <summary>The same for who is not a man in view: the caller has filled in Who (below 0), Squad, Head, Is and Score.</summary>
    private void Want(Cue q, BattleData.CommentsLook k)
    {
        if (!May(ref q, k)) return; q.Score += q.Importance * 1e6f; var at = _cuesN; while (at > 0 && _cues[at - 1].Score > q.Score) at--; if (at == _cues.Length) return; if (_cuesN < _cues.Length) _cuesN++; for (var i = _cuesN - 1; i > at; i--) _cues[i] = _cues[i - 1]; _cues[at] = q;
    }
    private Vector2 _mid;

    /// <summary>The line: of those that fit who he is and what is true, and weren't said lately. A sergeant's and a medic's own come first; what fits who he is counts double; a hasty man takes the
    /// shortest. The line last said in this situation only when no other fits, and after twice the wait. None: he says nothing. The words were made when the file was read.</summary>
    private bool Pick(PlayContext c, ref Cue q, BattleData.CommentsLook k)
    {
        if (q.Man >= 0 && !Knows(c, ref q, k)) return false; var lines = q.Answer ? _asked!.Answers : _lines.Of(q.Talk).Lines; var own = false; var all = 0f; CommentLine? best = null, last = null; var grief = DeathNear(q, k);
        foreach (var l in lines)
        {
            if (!l.Fits(q.Is) || l.Slot && grief && !l.AfterDeath || q.Class != TalkClass.Ask && _now - _lineAt[l.Id] < (l.Rare ? k.RareWords : k.SameWords) * (_lastLine[(int)l.Talk] == l.Id ? 2 : 1) || l.HasBug && q.Big < 0 || q.Far && !l.HasWay) continue;
            UInt128 asks = 0; var holds = true; foreach (var w in l.When) { asks |= Bit(w); if (!(holds = (q.True & Bit(w)) != 0 && w != TalkWhen.Dark /* and no lamp on him */ || Holds(c, w, ref q, k))) break; } if (!holds || (asks & q.Must) != q.Must) continue;
            var his = (l.Who & (Talker.Sergeant | Talker.Medic)) != 0; if (his && !own) { own = true; best = last = null; all = 0; } else if (own && !his) continue;
            if (q.Hasty && best is not null) { if (l.Words > best.Words) continue; if (l.Words < best.Words) { best = null; all = 0; } }
            if (_lastLine[(int)l.Talk] == l.Id) { last = l; continue; } var weight = l.Who == Talker.Anyone ? 1f : 2f; all += weight; if (_dice.NextSingle() * all < weight) best = l;
        }
        best ??= last; if (best is null) return false; q.Line = best; q.Text = best.Text(q.Way, q.Big); return q.Text != "";
    }
    private static UInt128 Bit(TalkWhen w) => UInt128.One << (int)w;

    /// <summary>What he has in mind and who he is inside, asked only of who is about to speak. Online: one man a look, and only what came after he was asked is believed: the link keeps older answers.</summary>
    private bool Mind(PlayContext c, in SeenMan m)
    {
        if (c.Battle is not Net.RemoteWar far) { if (_mindWho == m.Born && _mindLook == _watch.Look) return _mindKnown; _mindWho = m.Born; _mindLook = _watch.Look; _mindKnown = c.Battle.CopyThought(m.Id, out _mind) & c.Battle.CopyMan(m.Id, out _man); return _mindKnown; }
        if (_mindLook == _watch.Look) return _mindWho == m.Born && _mindKnown; if (_mindWho != m.Born || _mindLook != _watch.Look - 1) _mindFrom = far.LinkTime; _mindWho = m.Born; _mindLook = _watch.Look;
        var since = Math.Max(_mindFrom, far.LinkTime - 1); // nor one over a second old, should the link stall
        var thought = far.CopyThought(m.Id, out _mind) && far.AnsweredAt > since; var man = far.CopyMan(m.Id, out _man) && far.AnsweredAt > since; return _mindKnown = thought && man; // both are asked each time
    }

    // ---- The air track's (C4): situations only, the limits are above. A cue of what isn't a man has Who below 0 and Man -1.
    partial void AirClear();
    /// <summary>A squad asks for aircraft: it is looked at although the limits let nobody else speak.</summary>
    partial void AirOpen(ref bool ask);
    /// <summary>Wants its cues (<see cref="Want(Cue, int, int, PlayContext, BattleData.CommentsLook)"/>).</summary>
    partial void AirLook(PlayContext c, Ui ui, Ui.Projection project, BattleData.CommentsLook k);
    /// <summary>At each look, also while nobody may speak: what changed on the aircraft since the last one.</summary>
    partial void AirSee(PlayContext c, BattleData.CommentsLook k);
    /// <summary>Where the aircraft is whose gun the player has by hand.</summary>
    partial void AirMine(PlayContext c, ref Vector2 at);
    /// <summary>Each step, while comments show: before its happenings.</summary>
    partial void AirStep();
    /// <summary>Each step, while comments show: one happening.</summary>
    partial void AirTick(PlayContext c, in Happening h);
    /// <summary>Whether a line's condition about aircraft holds (what a cue's True doesn't say already).</summary>
    partial void AirHolds(PlayContext c, TalkWhen w, in Cue q, ref bool holds);
    partial void AirHead(PlayContext c, Ui.Projection project, int who, ref Vector2 head, ref bool there);
    partial void AirSaid(in Cue q);
}
