using System.Numerics;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

// v0.3.10 (comments-talk): who could say something true right now, situations 1 to 36 (docs/v0310/21-comments-plan.md 2.5), and whether a line's own conditions hold. Everything is asked of what
// our side sees, never of what is really there: "Nothing." may be wrong when a bug hides. Who is busy, down, afraid or in a bug's jaws says only what belongs to that.
public sealed partial class CommentPart
{
    private enum Whom : byte { Anyone, Mates, MatesNotMedic }
    private readonly RoundView[] _rounds = new RoundView[1024]; private readonly LightView[] _lights = new LightView[128];

    private Cue About(Talk talk, BattleData.CommentsLook k) { var t = _lines.Of(talk); return new Cue { Talk = talk, Class = t.Class, Importance = t.Importance, Man = -1, Bug = -1, Big = -1, Building = -1, Instead = Labels.Nobody, AnswerTo = Labels.Nobody, Text = "" }; }

    /// <summary>The nearest of those who may speak: the first (and, should he find no room, the second and third) within reach of x, z.</summary>
    private void Near(PlayContext c, in Cue about, float x, float z, float reach, Whom whom, BattleData.CommentsLook k, int most = 2, int not = 0)
    {
        Span<int> who = stackalloc int[3]; Span<float> far = stackalloc float[3]; var n = 0; most = Math.Min(most, 3); var r2 = reach * reach; var wait = ManWait(about.Class, k);
        for (var i = 0; i < _watch.N; i++)
        {
            ref var m = ref _watch.Men[i]; if (!m.Fit || m.Born == not || _now - _manSaid[i] < wait || whom != Whom.Anyone && (m.Squad != about.Squad || whom == Whom.MatesNotMedic && m.Role == RoleMedic)) continue; float dx = m.X - x, dz = m.Z - z, d = dx * dx + dz * dz; if (d > r2) continue;
            var at = n; while (at > 0 && far[at - 1] > d) at--; if (at >= most) continue; if (n < most) n++; for (var j = n - 1; j > at; j--) { who[j] = who[j - 1]; far[j] = far[j - 1]; } who[at] = i; far[at] = d;
        }
        for (var i = 0; i < n; i++) Want(about, who[i], i, c, k);
    }

    /// <summary>What has happened in the last half second.</summary>
    private void FromThings(PlayContext c, BattleData.CommentsLook k)
    {
        for (var j = 0; j < _thingsN; j++)
        {
            ref var t = ref _things[j]; if (_now < t.From || !Allows(t.Talk, k)) continue; var q = About(t.Talk, k); q.Squad = t.Squad; q.True = t.Is; q.X = t.X; q.Z = t.Z; q.Thing = t.Serial; q.Began = t.Began; var he = t.Born != 0 ? _watch.ByBorn(t.Born) : -1; var fit = he >= 0 && _watch.Men[he].Fit;
            switch (t.Talk)
            {
                case Talk.MateDown: Near(c, q, t.X, t.Z, k.Mate, Whom.MatesNotMedic, k, not: t.Born); break;
                case Talk.MateKilled: case Talk.SergeantDown: Near(c, q, t.X, t.Z, k.Mate, Whom.Mates, k, not: t.Born); break;
                case Talk.OwnFire: if (_now - _hitAt > 1) q.True |= Bit(TalkWhen.NobodyHit); Near(c, q, t.X, t.Z, t.Near + k.OwnFire, Whom.Anyone, k); break;
                case Talk.Breaks: if (he >= 0 && _watch.Men[he] is { Broken: true, Down: false, Mute: false, Killer: < 0 }) Want(q, he, 0, c, k); break;
                case Talk.Grabbed: if (he >= 0 && _watch.Men[he].Killer >= 0) Near(c, q, t.X, t.Z, k.Mate, Whom.Anyone, k, not: t.Born); break;
                case Talk.BurnOrGas: Burns(c, q, t, k); break;
                case Talk.GroundMoves: Near(c, q, t.X, t.Z, t.Near + k.Heave, Whom.Anyone, k); break;
                case Talk.BigBug:
                    for (var i = 0; i < _watch.BigN; i++) if (_watch.Big[i].Born == t.Other) { q.Bug = _watch.Big[i].Bug; q.Big = _watch.Big[i].Kind; q.X = _watch.BugX[q.Bug]; q.Z = _watch.BugZ[q.Bug]; Near(c, q, q.X, q.Z, k.BigBug, Whom.Anyone, k, most: 3); break; } break;
                case Talk.Wounded: if (he >= 0 && _watch.Men[he] is { Down: true, Asleep: false, Mute: false } hurt && (hurt.Tended || hurt.Act == Act.OnStretcher)) Want(q, he, 0, c, k); break;
                case Talk.BugsSeen: q.Bug = _watch.Squads[t.Squad].Bug; if (q.Bug < 0) break; q.X = _watch.BugX[q.Bug]; q.Z = _watch.BugZ[q.Bug]; Near(c, q, q.X, q.Z, 1e4f, Whom.Mates, k, most: 3); break;
                case Talk.BugPlaceGone: q.Building = t.Other; Near(c, q, t.X, t.Z, k.Wrecked, Whom.Anyone, k, most: 3); break;
                case Talk.Clearing when t.Born == 0: for (var i = 0; i < _watch.N; i++) if (_watch.Men[i] is { Fit: true, Role: RoleLeader } s && s.Squad == t.Squad && Vector2.Distance(new(s.X, s.Z), new(t.X, t.Z)) < 8) Want(q, i, 0, c, k); break; // at the door: the sergeant, if he is there
                case Talk.FightOver: if (t.Began <= _overSaid || _watch.Squads[t.Squad].Bug >= 0) break; First(c, q, t.Squad, k); break; // once for a fight, by one man
                case Talk.OrderPassed: if (fit && t.Began != _orderSaid) Want(q with { Must = t.Is & Bit(TalkWhen.Dig) }, he, 0, c, k); break; // once for an order, whoever it was given to
                case Talk.DayOrBar when t.Born == 0: Near(c, q, _at.X, _at.Y, t.Near, Whom.Anyone, k, most: 3); break;
                case Talk.DayOrBar:
                    if (he < 0) break; for (var i = 0; i < _watch.N; i++) if (i != he && _watch.Men[i] is { Fit: true, Role: RoleLeader } s && s.Squad == t.Squad && Vector2.Distance(new(s.X, s.Z), new(_watch.Men[he].X, _watch.Men[he].Z)) < k.AnswerNear)
                    { Want(q with { True = Bit(TalkWhen.MateGotBar) }, i, 0, c, k); if (fit) Want(q with { True = Bit(TalkWhen.GotBar), Is = _watch.Men[he] is { Rank: 1, Level: 0 } ? Talker.Green : 0 }, he, 1, c, k); break; } break; // his sergeant says it; or he thanks him, green until this first bar
                case Talk.NewSergeant: if (fit && _watch.Men[he].Role == RoleLeader) Want(q, he, 0, c, k); break;
                case Talk.Digging: for (var i = 0; i < _watch.N; i++) if (_watch.Men[i] is { Fit: true, Role: RoleLeader } s && s.Squad == t.Squad) { Want(q with { Must = Bit(TalkWhen.JustDone) }, i, 0, c, k); break; } break; // it is dug: only his word that it will do, never that it must go deeper
                case Talk.Reload: if (fit && _watch.Men[he].Act == Act.Reload) Want(q, he, 0, c, k); break;
                case Talk.GunCrew: if (fit) { if (_watch.Men[he].Act == Act.Spot) q.Is = Talker.Sergeant; Want(q, he, 0, c, k); } break;
                default: if (fit) Want(q, he, 0, c, k); break; // he says it himself: hit, steady again, the medic at his man, a throw, one brought down, in the room, set down
            }
        }
    }

    /// <summary>Fire, gas or glue: whoever stands in it, or at its edge. Never the man who works a flamer.</summary>
    private void Burns(PlayContext c, in Cue about, in Thing t, BattleData.CommentsLook k)
    {
        var glue = (t.Is & (Bit(TalkWhen.Fire) | Bit(TalkWhen.Gas))) == 0; int best = -1, next = -1; var least = (t.Near + 2) * (t.Near + 2);
        for (var i = 0; i < _watch.N; i++) { ref var m = ref _watch.Men[i]; if (!m.Fit || m.Role == RoleFlamer || _now - _manSaid[i] < k.ManUrgent) continue; float dx = m.X - t.X, dz = m.Z - t.Z, d = dx * dx + dz * dz; if (d < least) { least = d; next = best; best = i; } }
        for (var r = 0; r < 2; r++)
        {
            var i = r == 0 ? best : next; if (i < 0) continue; ref var m = ref _watch.Men[i]; var q = about; if (glue) q.True |= Vector2.DistanceSquared(new(m.X, m.Z), new(t.X, t.Z)) > t.Near * t.Near ? Bit(TalkWhen.GlueBeside) : m.Act is Act.Run or Act.Walk or Act.Crawl or Act.TakeCover && m.Speed < 1.5f ? Bit(TalkWhen.StuckInGlue) : 0; Want(q, i, r, c, k);
        }
    }

    /// <summary>A squad's word: its sergeant or medic first, else any of them.</summary>
    private void First(PlayContext c, in Cue q, int squad, BattleData.CommentsLook k) { var n = 0; for (var i = 0; i < _watch.N && n < 8; i++) if (_watch.Men[i].Squad == squad && _watch.Men[i].Fit) { n++; Want(q, i, _watch.Men[i].Role is RoleLeader or RoleMedic ? 0 : 1, c, k); } }

    /// <summary>What goes on: for each man in view what lasts, with dice thrown once for each spell of it. Orders and fights by what his squad's own words say it does (GroupInfo.Doing).</summary>
    private void FromWhatLasts(PlayContext c, BattleData.CommentsLook k)
    {
        var look = _watch.Look;
        for (var i = 0; i < _watch.N; i++)
        {
            ref var m = ref _watch.Men[i]; if (!m.Fit) continue; ref var q = ref _watch.Squads[m.Squad]; var since = _now - m.ActAt; var bug = q.Bug >= 0; var g = Group(c, m.Squad); var hand = m.Role == RoleHand; var boss = m.Role == RoleLeader ? 0 : 1;
            if (m.Crowded && Throws(ref q.Swarm, Talk.Swarmed, k)) Want(About(Talk.Swarmed, k), i, 0, c, k);
            if (m.Act is Act.TakeCover or Act.BlindFire && since >= k.Lasts && bug && Throws(ref m.Pinned, Talk.Pinned, k)) Want(About(Talk.Pinned, k), i, 0, c, k); // Knows: is he really?
            if (g is { } o && !hand)
            {
                if ((o.Ammo <= k.LowRounds || m.Charge == 0 && m.Act != Act.Reload && since >= k.Lasts) && Throws(ref m.Rounds, Talk.Rounds, k)) Want(About(Talk.Rounds, k), i, 0, c, k);
                if (bug && m.Act == Act.Aim && since >= k.Lasts && !o.HoldsFire && Throws(ref m.Way, Talk.MateInWay, k)) Want(About(Talk.MateInWay, k), i, 0, c, k);
                if (bug && o.HoldsFire && q.BugFar < MathF.Max(o.Opens, k.BugsNear) && Throws(ref q.Hold, Talk.HoldingFire, k)) Want(About(Talk.HoldingFire, k), i, boss, c, k);
                if (bug && m.Job == BodyJob.Flanking && boss == 0) { if (Throws(ref q.Turns, Talk.Turns, k)) Want(About(Talk.Turns, k) with { True = Bit(TalkWhen.RoundSide) }, i, 0, c, k); }
                else if (bug && o.Doing == "Bounding" && (m.Act == Act.Run || m.Shoots) && Throws(ref q.Turns, Talk.Turns, k)) Want(About(Talk.Turns, k) with { True = Bit(m.Shoots ? TalkWhen.HalfShoots : TalkWhen.HalfMoves) }, i, 0, c, k);
                if (o.Doing is "Falling back" or "Breaking away" && m.Speed > 0.5f && Throws(ref q.Back, Talk.FallBack, k)) Want(About(Talk.FallBack, k), i, boss, c, k);
            }
            if (m.Act == Act.Dig) { if (since >= k.Lasts && Throws(ref q.Dig, Talk.Digging, k)) Want(About(Talk.Digging, k) with { True = Bit(TalkWhen.NotDone) }, i, boss, c, k); }
            else if (Carries(m) || m.Act == Act.Work && (hand || m.Role == RoleEngineer)) { if (Throws(ref q.Haul, Talk.Hauling, k)) Want(About(Talk.Hauling, k), i, 0, c, k); }
            else if (!bug && m.Act is Act.Idle or Act.AtPost or Act.Fidget or Act.CheckWeapon && m.Speed < 0.3f && since >= k.Lasts && (hand ? m.Job is BodyJob.None or BodyJob.Idle or BodyJob.Waiting : g is { Idle: true }) && Throws(ref q.Quiet, Talk.Quiet, k)) Want(About(Talk.Quiet, k), i, 0, c, k);
        }
        for (var i = 0; i < _watch.N; i++) { ref var m = ref _watch.Men[i]; Ends(ref m.Pinned, look); Ends(ref m.Rounds, look); Ends(ref m.Way, look); }
        for (var s = 0; s < CommentWatch.MostSquads; s++) { ref var q = ref _watch.Squads[s]; if (q.Men == 0) continue; Ends(ref q.Swarm, look); Ends(ref q.Hold, look); Ends(ref q.Turns, look); Ends(ref q.Back, look); Ends(ref q.Dig, look); Ends(ref q.Haul, look); Ends(ref q.Quiet, look); }
    }
    private static bool Carries(in SeenMan m) => m.Loaded && m.Job is BodyJob.Carrying or BodyJob.CarryingCrate || m.Act is Act.CrateCarry or Act.TeamCarry;

    /// <summary>Said: what it was about is done with, and the dice for it lie still until the squad's wait is over.</summary>
    private void Spend(in Cue q, BattleData.CommentsLook k)
    {
        for (var i = 0; i < _thingsN; i++) if (q.Thing != 0 && _things[i].Serial == q.Thing) { _things[i] = _things[--_thingsN]; _things[_thingsN] = default; break; }
        if (q.Talk == Talk.FightOver) _overSaid = _now; if (q.Talk == Talk.OrderPassed) _orderSaid = q.Began; if (q.Man < 0 || q.Man >= _watch.N) return; ref var m = ref _watch.Men[q.Man]; ref var s = ref _watch.Squads[m.Squad]; var next = new Throw { Next = _now + SquadWait(q.Class, k) };
        switch (q.Talk) { case Talk.Pinned: m.Pinned = next; break; case Talk.Rounds: m.Rounds = next; break; case Talk.MateInWay: m.Way = next; break; case Talk.Swarmed: s.Swarm = next; break; case Talk.HoldingFire: s.Hold = next; break; case Talk.Turns: s.Turns = next; break; case Talk.FallBack: s.Back = next; break; case Talk.Digging: s.Dig = next; break; case Talk.Hauling: s.Haul = next; break; case Talk.Quiet: s.Quiet = next; break; }
    }

    /// <summary>Shells, pods and stones about to land: whoever is near where one will, 1 to 3 seconds before. One of the bugs' only where somebody watches the place it flies over now: the list
    /// holds those nobody has seen too.</summary>
    private void FromRounds(PlayContext c, BattleData.CommentsLook k)
    {
        if (!Allows(Talk.Incoming, k)) return; var n = c.Battle.CopyRounds(_rounds); var now = (float)(c.Battle.Tick / (double)ISimView.TicksPerSecond); var speed = MathF.Max(0.25f, c.Speed); var far = (_direct ? k.DirectMetres : c.Camera.ViewWidthMetres * 1.2f) + k.Round;
        for (var i = 0; i < n; i++)
        {
            ref readonly var r = ref _rounds[i]; var left = (r.Lands - now) / speed; if (left < k.RoundTo || left > k.RoundFrom || Vector2.DistanceSquared(new((float)r.ToX, (float)r.ToZ), _at) > far * far) continue;
            if (r.Kind is RoundKind.Pod or RoundKind.PodGas or RoundKind.PodCrude or RoundKind.PodResin or RoundKind.Stone)
            {
                var p = RoundPath.At(new Vector3(0, r.FromY, 0), new Vector3((float)(r.ToX - r.FromX), r.ToY, (float)(r.ToZ - r.FromZ)), r.Lands - r.Left, now - r.Left); if (!c.War!.WatchedAt((float)r.FromX + p.X, (float)r.FromZ + p.Z)) continue;
            }
            else if (r.Kind is not (RoundKind.Shell or RoundKind.Bomb or RoundKind.OrbitShell or RoundKind.FlightBomb or RoundKind.Plug or RoundKind.SmallBomb or RoundKind.FireCan or RoundKind.BigBomb)) continue; // nothing that does no harm
            Near(c, About(Talk.Incoming, k) with { X = (float)r.ToX, Z = (float)r.ToZ, True = r.Kind == RoundKind.Stone ? Bit(TalkWhen.Stone) : 0 }, (float)r.ToX, (float)r.ToZ, k.Round, Whom.Anyone, k);
        }
    }

    /// <summary>The second man, a second after the first. It counts as one of the few in the window: with none left, nobody answers.</summary>
    private void FromAnswer(PlayContext c, BattleData.CommentsLook k)
    {
        if (_asked is null || _now < _answerAt) return; var first = _watch.ByBorn(_asker); if (first < 0 || _now > _answerAt + k.Drop) { _asked = null; return; } ref var he = ref _watch.Men[first];
        var q = About(Talk.Answer, k); q.Answer = true; q.Importance = _askedImportance; q.Class = _askedClass; q.AnswerTo = _asker; q.X = he.X; q.Z = he.Z;
        for (var i = 0; i < _watch.N; i++) if (i != first && _watch.Men[i].Fit && Vector2.DistanceSquared(new(_watch.Men[i].X, _watch.Men[i].Z), new(he.X, he.Z)) < k.AnswerNear * k.AnswerNear && (_asked.Talk is Talk.MateDown or Talk.Reload or Talk.Rounds || _watch.Men[i].Squad == he.Squad)) Want(q, i, 0, c, k);
    }

    // ---- What is true

    /// <summary>What he knows himself: how afraid he sounds, and whether what he seems to do is what he does. False: he says nothing (this time).</summary>
    private bool Knows(PlayContext c, ref Cue q, BattleData.CommentsLook k)
    {
        ref var m = ref _watch.Men[q.Man]; var known = Mind(c, m);
        if (known) { int steady = _man.Temper == 0 ? 0 : (_man.Temper - 1) / 15 - 7, patient = _man.Temper == 0 ? 0 : (_man.Temper - 1) % 15 - 7; q.Is |= _mind.Nerve < (steady >= 3 ? k.ShakenSteady : steady <= -3 ? k.ShakenNervous : k.Shaken) ? Talker.Shaken : Talker.Steady; q.Hasty = patient <= -3; } // as the card's words have it (CommandPanel.TemperWords)
        switch (q.Talk)
        {
            case Talk.Pinned when !q.Answer: return known && (_mind.Because == Why.Pinned || Asks(ref m.Pinned));
            case Talk.MateInWay when !q.Answer: return known && (_mind.Because == Why.FriendsTooNear || Asks(ref m.Way));
            case Talk.Rounds when !q.Answer:
                if (!known) return false; if (_man.Rounds == 0 && _man.Mags == 0) q.True |= Bit(TalkWhen.NoRounds); else if (_man.Mags == 0 || _man.Mags == 1 && _man.Rounds == 0) q.True |= Bit(TalkWhen.LastMagazine); else if (_man.Ammo > k.LowRounds) return Asks(ref m.Rounds); return true;
            case Talk.HoldingFire: if (!known) return false; if (_mind.Because != Why.HoldingFire || _mind.Target < 0) return false; for (var i = 0; i < _watch.BugsN; i++) if (c.Battle.Bodies[_watch.BugPlace[i]].Id == _mind.Target) return true; return false; // he may only hear it
            case Talk.Throws when (q.True & Bit(TalkWhen.Rocket)) == 0:
                if (!known) return false; if (_mind.What == Choice.Drop) { q.True |= Bit(TalkWhen.Charge); return true; }
                if (_mind.What != Choice.Grenade || _mind.Because is not (Why.Dangerous or Why.Crowd or Why.HeardThem)) return false; // a smoke tin is thrown for other reasons (War/BattleSim.War.Kit.cs), and no line is about one
                q.True |= Bit(TalkWhen.Grenade); if (_mind.Because == Why.Dangerous && HoleAhead(c, m)) q.True |= Bit(TalkWhen.IntoHole); return true;
            default: return true;
        }
        // It isn't so: he is asked again in a few seconds.
        bool Asks(ref Throw t) { t.Passed = false; t.Next = _now + StillTrue; return false; }
    }

    private bool HoleAhead(PlayContext c, in SeenMan m)
    {
        var kinds = c.Sight!.Kinds; var yaw = c.Battle.Bodies[m.Place].Yaw; var ahead = new Vector2(MathF.Sin(yaw), MathF.Cos(yaw)); foreach (ref readonly var b in c.Sight.Buildings)
        { if (b.Side != Side.Bugs || b.Ruin || !b.Known || (uint)b.Kind >= (uint)kinds.Count || kinds[b.Kind].Does != Purpose.BugHole) continue; var d = new Vector2(b.X - m.X, b.Z - m.Z); var l = d.Length(); if (l < 40 && (l < 2 || Vector2.Dot(d / l, ahead) > 0.97f)) return true; } return false;
    }

    private bool DeathNear(in Cue q, BattleData.CommentsLook k)
    {
        float x = q.X, z = q.Z; if (q.Man >= 0) { x = _watch.Men[q.Man].X; z = _watch.Men[q.Man].Z; } for (var i = 0; i < Math.Min(_deathsN, _deaths.Length); i++) if (_now - _deaths[i].At < k.AfterDeath && Vector2.DistanceSquared(new(_deaths[i].X, _deaths[i].Z), new(x, z)) < k.DeathNear * k.DeathNear) return true; return false;
    }

    /// <summary>Whether a line's condition holds for this man now. What nobody here can tell is not true, and the line stays unsaid.</summary>
    private bool Holds(PlayContext c, TalkWhen w, ref Cue q, BattleData.CommentsLook k)
    {
        if (q.Man < 0) { var air = false; AirHolds(c, w, q, ref air); return air; } ref var m = ref _watch.Men[q.Man]; ref var s = ref _watch.Squads[m.Squad]; var bodies = c.Battle.Bodies;
        switch (w)
        {
            case TalkWhen.None: return true;
            case TalkWhen.BugsNear: return _watch.Nearest(m.X, m.Z, k.BugsNear, out _) >= 0;
            case TalkWhen.NoBugsNear: return _watch.Nearest(m.X, m.Z, k.BugsNear, out _) < 0;
            case TalkWhen.NoBugsSeen: return _watch.Nearest(m.X, m.Z, k.BugsSeen, out _) < 0;
            case TalkWhen.ManyBugs: return _watch.Count(m.X, m.Z, k.BugsSeen, k.ManyBugs) >= k.ManyBugs;
            case TalkWhen.FewFar: return _watch.Nearest(m.X, m.Z, k.BugsSeen, out var near) >= 0 && near >= k.FarBugs && _watch.Count(m.X, m.Z, k.BugsSeen, k.CrowdBugs) < k.CrowdBugs;
            case TalkWhen.ComesHere: { var b = q.Bug >= 0 ? q.Bug : _watch.Nearest(m.X, m.Z, k.BugsSeen, out _); if (b < 0) return false; var way = _watch.BugWay[b]; var to = new Vector2(m.X - _watch.BugX[b], m.Z - _watch.BugZ[b]); var l = way.Length() * to.Length(); return way.LengthSquared() > 0.25f && l > 0 && Vector2.Dot(way, to) / l > 0.7f; }
            case TalkWhen.OutOfRange: return Group(c, m.Squad) is { Opens: > 0 } g && _watch.Nearest(m.X, m.Z, k.BugsSeen, out var far) >= 0 && far > g.Opens;
            case TalkWhen.BothSides: return m.Both;
            case TalkWhen.RoundShield: return q.Big >= 0 && CommentLines.BigBugs[q.Big] == "bug_shoveller" && s.Flankers > 0;
            case TalkWhen.DeadNear: return _watch.DeadNear(m.X, m.Z, k.BodiesNear);
            case TalkWhen.Cut: { for (var i = 0; i < _thingsN; i++) if (_things[i].Serial == q.Thing && _things[i].Other >= 0) for (var b = 0; b < _watch.BugsN; b++) if (bodies[_watch.BugPlace[b]].Id == _things[i].Other) return Vector2.DistanceSquared(new(_watch.BugX[b], _watch.BugZ[b]), new(m.X, m.Z)) < 25; return false; }
            case TalkWhen.Limps: return (m.Marks & BodyMarks.Limping) != 0;
            case TalkWhen.BadlyHurt: return m.Health < k.BadlyHurt;
            case TalkWhen.OnStretcher: return m.Act == Act.OnStretcher;
            case TalkWhen.ShutIn: return m.Where is 1 or 3 or WhereIs.Room;
            case TalkWhen.InTrench: return m.Where == 1;
            case TalkWhen.Inside: return m.Where == WhereIs.Room;
            case TalkWhen.SquadLow: return Group(c, m.Squad) is { } low && low.Ammo <= k.LowRounds;
            case TalkWhen.AnotherNear: foreach (ref readonly var b in c.Sight!.Buildings) if (b.Side == Side.Bugs && !b.Ruin && b.Known && b.Number != q.Building && Vector2.DistanceSquared(new(b.X, b.Z), new(q.X, q.Z)) < k.Wrecked * k.Wrecked) return true; return false;
            case TalkWhen.Flamer: for (var i = 0; i < _watch.N; i++) if (_watch.Men[i] is { Role: RoleFlamer, Fit: true } f && f.Squad == m.Squad) return true; return false;
            case TalkWhen.Burns: return q.Building >= 0 && c.War!.Building(q.Building, out var burnt) && (burnt.Alight || burnt.Burnt);
            case TalkWhen.Engineers: for (var i = 0; i < _watch.N; i++) if (_watch.Men[i] is { Role: RoleEngineer, Fit: true } e && Vector2.DistanceSquared(new(e.X, e.Z), new(q.X, q.Z)) < k.Wrecked * k.Wrecked) return true; return false;
            case TalkWhen.Carrying: return Carries(m);
            case TalkWhen.MenNear: for (var i = 0; i < _watch.N; i++) if (i != q.Man && !_watch.Men[i].Down && Vector2.DistanceSquared(new(_watch.Men[i].X, _watch.Men[i].Z), new(m.X, m.Z)) < k.MenNear * k.MenNear) return true; return false;
            case TalkWhen.TwoCarry: if (m.Act is not (Act.CrateCarry or Act.TeamCarry or Act.CrateLift)) return false; for (var i = 0; i < _watch.N; i++) if (i != q.Man && _watch.Men[i].Act == m.Act && Vector2.DistanceSquared(new(_watch.Men[i].X, _watch.Men[i].Z), new(m.X, m.Z)) < 9) return true; return false;
            case TalkWhen.AlmostBuilt: if (m.Act != Act.Work) return false; foreach (ref readonly var b in c.Sight!.Buildings) if (b.Side == Side.Humans && !b.Ruin && b.Built < 1 && b.Built >= k.AlmostBuilt && (uint)b.Kind < (uint)c.Sight.Kinds.Count && c.Sight.Kinds[b.Kind] is var up && Vector2.Distance(new(b.X, b.Z), new(m.X, m.Z)) < MathF.Max(up.HalfWide, up.HalfDeep) + 4) return true; return false;
            case TalkWhen.Labourer: return m.Role == RoleHand;
            case TalkWhen.BurntGround: foreach (ref readonly var b in c.Sight!.Buildings) if (b.Side == Side.Bugs && b.Ruin && b.Burnt && b.Known && Vector2.DistanceSquared(new(b.X, b.Z), new(m.X, m.Z)) < k.BugsSeen * k.BugsSeen) return true; return false;
            case TalkWhen.Dark when (q.True & Bit(TalkWhen.Dark)) != 0: return !Lit(c, m);
            case TalkWhen.MedicSetOff: return m.Role == RoleMedic && m.Job is BodyJob.Rescuing or BodyJob.Treating && m.Speed > 0.5f;
            case TalkWhen.Shooting: return m.Shoots;
            case TalkWhen.HandingOut: return m.Act == Act.Hand || m.Job == BodyJob.Runner && m.Squad == _askerSquad && Vector2.DistanceSquared(new(m.X, m.Z), new(q.X, q.Z)) < 25;
            case TalkWhen.NoneLost: return s.Whole && s.Lost == 0 && Group(c, m.Squad) is { } all && all.Able >= s.Able;
            case TalkWhen.ManLost: return s.Lost > 0;
            default: var holds = false; AirHolds(c, w, q, ref holds); return holds;
        }
    }

    /// <summary>One of our lamps shines on him.</summary>
    private bool Lit(PlayContext c, in SeenMan m) { var n = c.War!.CopyLights(_lights); for (var i = 0; i < n; i++) if (_lights[i].On && Vector2.Distance(new(_lights[i].PoolX, _lights[i].PoolZ), new(m.X, m.Z)) < _lights[i].Radius + 5) return true; return false; }

    /// <summary>In direct control: whether you can see him from where the camera stands. The ground at a few places on the way, and the buildings between. Asked only for who is about to speak.</summary>
    private bool Sees(PlayContext c, in SeenMan m) => Sees(c, new Vector3(m.X, c.Battle.Ground(m.X, m.Z) + 1.6f, m.Z), m.Within);
    private bool Sees(PlayContext c, Vector3 to, int within)
    {
        var eye = _watch.Eye; for (var i = 1; i < 12; i++) { var p = Vector3.Lerp(eye, to, i / 12f); if (c.Battle.Ground(p.X, p.Z) > p.Y + 0.1f) return false; }
        var kinds = c.Sight!.Kinds; var reach = Vector2.Distance(new(eye.X, eye.Z), new(to.X, to.Z)) + 20;
        foreach (ref readonly var b in c.Sight.Buildings)
        {
            if (b.Ruin || b.Built < 0.5f || b.Long > 0 || b.Number == within || (uint)b.Kind >= (uint)kinds.Count || Vector2.DistanceSquared(new(b.X, b.Z), new(eye.X, eye.Z)) > reach * reach) continue; var kind = kinds[b.Kind]; if (kind.Height < 1 || kind.HalfWide <= 0) continue; var (sin, cos) = MathF.SinCos(b.Yaw);
            var a = Turned(eye.X - b.X, eye.Z - b.Z, sin, cos); var d = Turned(to.X - b.X, to.Z - b.Z, sin, cos) - a; float t0 = 0.02f, t1 = 0.98f;
            if (!Slab(a.X, d.X, kind.HalfWide, ref t0, ref t1) || !Slab(a.Y, d.Y, kind.HalfDeep, ref t0, ref t1)) continue; if (MathF.Min(float.Lerp(eye.Y, to.Y, t0), float.Lerp(eye.Y, to.Y, t1)) < c.Battle.Ground(b.X, b.Z) + kind.Height) return false;
        }
        return true;
    }
    /// <summary>In the building's own frame: across its facing, and along it.</summary>
    private static Vector2 Turned(float dx, float dz, float sin, float cos) => new(dx * cos - dz * sin, dx * sin + dz * cos);
    private static bool Slab(float from, float way, float half, ref float t0, ref float t1)
    {
        if (MathF.Abs(way) < 1e-4f) return MathF.Abs(from) < half; float a = (-half - from) / way, b = (half - from) / way; if (a > b) (a, b) = (b, a); t0 = MathF.Max(t0, a); t1 = MathF.Min(t1, b); return t0 < t1;
    }
}
