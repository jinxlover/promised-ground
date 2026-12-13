using System.Numerics;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

// v0.3.10 (comments-air, issue 91; docs/v0310/21-comments-plan.md 2.1, 4 and 7): what men say about aircraft, situations A1 to A7, and the sergeant who asks for one. In the same look, with the same limits and bubbles as
// the other comments: here are only situations, never a limit. It reads what the window is told (aircraft, calls, hangars, wrecks, the one request) and changes nothing there.
// - A2, Ask: the sergeant named in AskNow is always heard, once more after look.comments.askAgain, never a third time. "They're sending one." follows the player's own click.
// - Crews speak only while their aircraft is slow or still, and while it falls; never from a wreck, as nobody aboard lives. A Sparrow's crew never speak: it passes too fast to read.
// - Nothing unseen is told: bugs are counted from the list of bodies, a bug's death only where our side sees it, a missile only where somebody watches the place it is.
// An aircraft has no Born: it is its Number below nought here, which is never used again, and no Born is below nought.
public sealed partial class CommentPart
{
    /// <summary>One of our aircraft as it was at the last look. Look: that look (-9: nothing is known since, so nothing about it is news); BayLook: the same for its bay; BombsLook: the last look that saw bombs being hung
    /// under it. Over: the gunship has reached its circle; Reloads: it left LeftX, LeftZ to be filled and comes back. FiredAt: when its guns last fired. Hung: a load was hung since it last stood ready; Mends: its mending
    /// was seen since it landed.</summary>
    private struct Flier
    {
        public int Number, Look, BayLook, BombsLook, Wounded; public CraftKind Kind; public CraftDoing Doing; public CraftTask Task; public float X, Z, High, Health, Doors, FiredAt, LeftX, LeftZ; public bool Here, Over, Reloads, Hung, Mends;
        public BayState Bay; public Throw Fires, Boards, Hangs;
    }
    /// <summary>A strike on its way or just over, by its call's Serial. Begun: the first burst has fallen; Late: it had when we first looked; Seen: its ground was looked over before that, and Before bugs at most stood on it.
    /// Died, Ours: who died of it. SmokeSaid, SoonSaid, InSaid: what was said of it. Pointer: the Id of the man who points it out, who says nothing of his own. EndAt: when it was over.</summary>
    private struct Strike
    {
        public int Serial, Pointer, Before, Died, Ours; public CraftLoad Load; public CallStage Stage; public LandMark Mark; public float Lands, EndAt; public bool Here, Begun, Late, Seen, SmokeSaid, SoonSaid, InSaid;
    }
    private enum AskStep : byte { None, First, Again, Sent, More }
    private enum Whose : byte { Anyone, Sergeants, GroundCrew }

    private const int MostFliers = 64, MostStrikes = 16, MostSorties = 8, Four = 4; private const byte FlightBombBurst = 15, CraftShellBurst = 22, SmokeCanBurst = 26, BigBombBurst = 28; // BattleSim's munitions
    // Metres. LooksOver: a strike that lies within this of the middle of the view has all its bugs looked over (CommentWatch's squares). CrashReach: a wreck this near where one vanished is its own. InTheAir: higher than that it flew. FetchReach: a lifter this near where it was told to come down has come down there.
    // RoofFront: how far before its middle a hangar's roof ends (its model). Edge: a little past a strike's mark.
    private const float LooksOver = 250, CrashReach = 80, InTheAir = 5, FetchReach = 20, RoofFront = 4.3f, Edge = 4;
    private static readonly int Rocketeer = CommentLines.BugOf("bug_snuffer"); private static readonly float[] FirstTall = [3.8f, 3.4f, 4.2f]; private static readonly BattleData.AsksData FirstAsks = new();

    private readonly Flier[] _fliers = new Flier[MostFliers]; private readonly Strike[] _strikes = new Strike[MostStrikes]; private readonly CallNow[] _callsNow = new CallNow[MostStrikes]; private readonly WreckView[] _wrecksNow = new WreckView[256];
    private readonly int[] _sorties = new int[MostSorties], _sortieMen = new int[MostSorties * Four], _named = new int[8]; private int _sortie, _namedN, _farBorn, _airHand, _burst = -1, _burstHit = -1; private float _farFrom;
    private readonly AskNow[] _askOne = new AskNow[1]; private AskNow _ask; private AskStep _askStep; private int _askLook = -9, _askTimes, _askMan = -1; private float _askSaidAt = Never, _sentAt = Never; private bool _sentSaid, _moreSaid, _askMates, _askBombs;

    private static bool Flies(CraftDoing d) => d is CraftDoing.Climbing or CraftDoing.Flying or CraftDoing.Circling or CraftDoing.Attacking or CraftDoing.Hovering or CraftDoing.Ropes or CraftDoing.Landing or CraftDoing.Falling;
    private static bool Bombs(CraftLoad l) => l is CraftLoad.Bombs or CraftLoad.SmallBombs or CraftLoad.FireBombs or CraftLoad.BigBomb or CraftLoad.Ship;
    private static bool Within(float x, float z, float toX, float toZ, float reach) { float dx = x - toX, dz = z - toZ; return dx * dx + dz * dz <= reach * reach; }

    /// <summary>Zoomed in, out, or the view jumped: what the next look sees is no news. Kept, as it names things that are never used again: which aircraft is away to be filled, who flew with whom, which Rocket bugs were called
    /// out, and how often this request was heard.</summary>
    partial void AirClear()
    {
        for (var i = 0; i < _fliers.Length; i++) { ref var f = ref _fliers[i]; f.Look = f.BayLook = f.BombsLook = -9; f.Fires = f.Boards = f.Hangs = default; } Array.Clear(_strikes); _askLook = -9; _burst = _burstHit = -1; _askStep = AskStep.None; _askMan = -1; _airHand = 0;
    }

    // ---- What changed

    partial void AirSee(PlayContext c, BattleData.CommentsLook k)
    {
        if (c.War is not { } war) return; var look = _watch.Look; var craft = AirBook.Of(c).Craft(war); _airHand = _direct ? c.Battle.Steering().Craft : 0; for (var i = 0; i < _fliers.Length; i++) _fliers[i].Here = false;
        foreach (ref readonly var a in craft)
        {
            var i = FlierOf(a.Number); if (i < 0) { i = FlierOf(0); if (i < 0) continue; _fliers[i] = new Flier { Number = a.Number, Look = -9, BayLook = -9, BombsLook = -9, FiredAt = Never }; }
            ref var f = ref _fliers[i]; f.Here = true; Changed(a, ref f, f.Look == look - 1, k);
            f.Look = look; f.Kind = a.Kind; f.Doing = a.Doing; f.Task = a.Task; f.X = a.ToX; f.Z = a.ToZ; f.High = a.ToY - c.Battle.Ground(a.ToX, a.ToZ); f.Health = a.Health; f.Doors = a.Doors; f.Wounded = a.Wounded;
        }
        for (var i = 0; i < _fliers.Length; i++)
        {
            ref var f = ref _fliers[i]; if (f.Number == 0 || f.Here) continue;
            // Lost. From the air: nobody aboard lives. While it stood: they got out. Whether a wreck lies there is looked up when somebody is to speak of it (online it is told a little later).
            if (f.Look == look - 1) Thinks(Talk.AircraftFalls, 0, -4, f.X, f.Z, Bit(TalkWhen.NearWreck) | (f.Doing == CraftDoing.Falling || f.High > InTheAir ? Bit(TalkWhen.NobodyOut) : 0), k, near: 0.01f, from: k.WreckAfter, lasts: StillTrue, other: (int)f.Kind); f = default;
        }
        foreach (ref readonly var h in StripBook.Of(c).Hangars(war)) { InBay(h.Left, look, k); InBay(h.Right, look, k); }
        Sorties(craft, k); Strikes(war, k); Asks(war, craft, look, k);
    }
    private int FlierOf(int number) { for (var i = 0; i < _fliers.Length; i++) if (_fliers[i].Number == number) return i; return -1; }

    /// <summary>One aircraft against the last look. news: there was one just before this; else it is only looked at.</summary>
    private void Changed(in CraftView a, ref Flier f, bool news, BattleData.CommentsLook k)
    {
        var flies = Flies(a.Doing) && a.Doing != CraftDoing.Falling; var who = -a.Number; if (flies) f.Mends = false;
        switch (a.Kind)
        {
            case CraftKind.Sparrow: // its crew never speak; the ground crew see it go
                if (news && (a.Doing == CraftDoing.Rolling && f.Doing != CraftDoing.Rolling || a.Doing == CraftDoing.Taxiing && f.Doing is CraftDoing.Parked or CraftDoing.Readying && (a.Call != 0 || a.Task != CraftTask.None))) Thinks(Talk.GroundCrew, who, -6, a.ToX, a.ToZ, Bit(TalkWhen.Leaving), k, lasts: StillTrue);
                break;
            case CraftKind.Billygoat:
            {
                var covers = a.Task is CraftTask.CircleAt or CraftTask.CircleOver; if (!covers) f.Reloads = false; if (a.Firing) f.FiredAt = _now;
                if (news && flies && f.Health - a.Health >= k.CrewHit) Thinks(Talk.GunshipCrew, who, who, a.ToX, a.ToZ, Bit(TalkWhen.CraftHit), k);
                if (f.Over && covers && flies && a.Why == CraftWhy.Reload)
                {
                    f.Reloads = true; f.LeftX = a.TaskX; f.LeftZ = a.TaskZ; if (news && a.Rounds == 0) Thinks(Talk.GunshipCrew, who, who, a.ToX, a.ToZ, Bit(TalkWhen.GoesToReload), k, lasts: StillTrue); // it also goes home with rounds left, when its time is up: that is not "Empty"
                }
                if (!covers || !flies || a.Why != CraftWhy.None) { f.Over = false; break; } // while it dodges a missile it is still at its work
                if (f.Over || a.Doing is not (CraftDoing.Circling or CraftDoing.Attacking or CraftDoing.Hovering) || !Within(a.ToX, a.ToZ, a.TaskX, a.TaskZ, a.TaskReach * 1.1f)) break;
                var back = f.Reloads && (a.Task == CraftTask.CircleOver || Within(a.TaskX, a.TaskZ, f.LeftX, f.LeftZ, a.TaskReach)); f.Over = true; f.Reloads = false; if (news) Thinks(Talk.GunshipCrew, who, who, a.ToX, a.ToZ, Bit(back ? TalkWhen.BackAgain : TalkWhen.Arrived), k, lasts: StillTrue);
                break;
            }
            default:
            {
                if (!news) break; var open = Open(a.Doing, a.Doors); var opens = open && !Open(f.Doing, f.Doors); UInt128 says = 0;
                if (open && (a.Wounded > f.Wounded || opens && a.Wounded > 0)) says = Bit(TalkWhen.WoundedAboard);
                else if (opens && (a.Task == CraftTask.Wounded || a.Task == CraftTask.Lift && !Fetches(a))) says = Bit(TalkWhen.SetDown); // the medics run out for them, or the men it brought get out
                else if (a.Doing == CraftDoing.Ropes && f.Doing != CraftDoing.Ropes && a.Task == CraftTask.Lift) says = Bit(TalkWhen.OnRopes); // a route's hook lowers crates, no men
                else if (f.Doing == CraftDoing.Landed && flies && f.Task is CraftTask.Lift or CraftTask.Route or CraftTask.Wounded) says = Bit(TalkWhen.Leaving);
                if (says != 0) Thinks(Talk.LifterCrew, who, who, a.ToX, a.ToZ, says, k, lasts: StillTrue);
                break;
            }
        }
    }
    private static bool Open(CraftDoing doing, float doors) => doing == CraftDoing.Landed && doors >= 0.5f;
    /// <summary>A lifter on a trip stands where it fetches the men, not where it brings them, and not at home with them.</summary>
    private static bool Fetches(in CraftView a) => Within(a.ToX, a.ToZ, a.TaskX, a.TaskZ, FetchReach) && Vector2.DistanceSquared(new(a.ToX, a.ToZ), new(a.TaskX, a.TaskZ)) < Vector2.DistanceSquared(new(a.ToX, a.ToZ), new(a.TaskToX, a.TaskToZ));

    /// <summary>What its hangar's men do to the aircraft of this bay.</summary>
    private void InBay(in BayNow b, int look, BattleData.CommentsLook k)
    {
        if (b.Craft <= 0 || FlierOf(b.Craft) is not (>= 0 and var i)) return; ref var f = ref _fliers[i]; var news = f.BayLook == look - 1; if (b.Job == BayJob.Hang) f.Hung = true;
        if (news && b.State == BayState.Mending && !f.Mends) Thinks(Talk.GroundCrew, -b.Craft, -6, f.X, f.Z, Bit(TalkWhen.CameHomeHit), k, lasts: StillTrue);
        else if (news && b.State == BayState.Ready && f.Bay != BayState.Ready && f.Hung) Thinks(Talk.GroundCrew, -b.Craft, -6, f.X, f.Z, Bit(TalkWhen.LoadHung), k, lasts: StillTrue);
        if (b.State == BayState.Mending) f.Mends = true; if (b.State is BayState.Ready or BayState.Out) f.Hung = false; if (b.Job == BayJob.Hang && Bombs(b.Hangs)) f.BombsLook = look; f.Bay = b.State; f.BayLook = look;
    }

    /// <summary>Four Sparrows that flew one line, and three of them stand again while the fourth is gone. Four that all came home, or of which one flies another line now, are forgotten.</summary>
    private void Sorties(ReadOnlySpan<CraftView> craft, BattleData.CommentsLook k)
    {
        foreach (ref readonly var a in craft)
        {
            if (a.Kind != CraftKind.Sparrow || a.Call <= 0 || !Flies(a.Doing)) continue; var at = -1; for (var s = 0; s < MostSorties; s++) { if (_sorties[s] == a.Call) at = s; else if (_sorties[s] != 0 && Flew(s, a.Number)) Scatter(s); }
            if (at < 0) { at = _sortie; _sortie = (_sortie + 1) % MostSorties; Scatter(at); _sorties[at] = a.Call; } if (!Flew(at, a.Number) && Array.IndexOf(_sortieMen, 0, at * Four, Four) is >= 0 and var free) _sortieMen[free] = a.Number;
        }
        for (var s = 0; s < MostSorties; s++)
        {
            if (_sorties[s] == 0 || Flew(s, 0)) continue; int there = 0, down = 0; float x = 0, z = 0; foreach (ref readonly var a in craft) if (Flew(s, a.Number)) { there++; if (!Flies(a.Doing)) { down++; x = a.ToX; z = a.ToZ; } }
            if (there == 3 && down == 3) Thinks(Talk.GroundCrew, 0, -7, x, z, Bit(TalkWhen.OneOfFourLost), k, near: 0.01f, lasts: k.QuietAfter + k.ViewQuiet); if (there < 3 || down == there) Scatter(s); // it stays true until it is quiet enough to say so
        }
    }
    /// <summary>That aircraft flew with this sortie; 0: it has an empty place, so fewer than four flew.</summary>
    private bool Flew(int sortie, int number) => Array.IndexOf(_sortieMen, number, sortie * Four, Four) >= 0;
    private void Scatter(int sortie) { _sorties[sortie] = 0; Array.Clear(_sortieMen, sortie * Four, Four); }

    // ---- Strikes

    /// <summary>The lines on their way, our own and the ship's: what is seen on them before, and what is left after. Smoke harms nobody and nobody runs from it, so nobody speaks of it.</summary>
    private void Strikes(IWar war, BattleData.CommentsLook k)
    {
        for (var i = 0; i < _strikes.Length; i++) _strikes[i].Here = false; var n = war.CopyCalls(_callsNow);
        for (var j = 0; j < n; j++)
        {
            ref readonly var call = ref _callsNow[j]; if (call.Kind is not (CallKind.Strike or CallKind.Bombing) || call.Stage == CallStage.Off || call.Load == CraftLoad.Smoke) continue;
            var i = StrikeOf(call.Serial); if (i < 0) { i = StrikeOf(0); if (i < 0) continue; _strikes[i] = new Strike { Serial = call.Serial, Pointer = -1, Late = call.Stage == CallStage.Landing }; }
            ref var s = ref _strikes[i]; s.Here = true; s.Load = call.Load; s.Stage = call.Stage; s.Mark = call.Mark; s.Lands = call.Lands; if (call.Marker >= 0) s.Pointer = call.Marker; if (call.Stage == CallStage.Landing) s.Begun = true;
            if (!s.Begun && LooksAt(s.Mark)) { s.Seen = true; s.Before = Math.Max(s.Before, BugsOn(s.Mark)); }
        }
        for (var i = 0; i < _strikes.Length; i++)
        {
            ref var s = ref _strikes[i]; if (s.Serial == 0 || s.Here) continue; if (!s.Begun || s.Late || !s.Seen) { s = default; continue; } /* called off, or not watched from the start */ if (s.EndAt == 0) s.EndAt = _now; if (_now - s.EndAt < k.StrikeAfter) continue;
            if (LooksAt(s.Mark))
            {
                var left = BugsOn(s.Mark); var says = s.Ours > 0 ? Bit(TalkWhen.OursDied) : s.Died > 0 ? Bit(TalkWhen.BugsDied) | Bit(left > 0 ? TalkWhen.SomeLeft : TalkWhen.NoneLeft) : s.Before > 0 && left > 0 ? Bit(TalkWhen.NoneDied) | Bit(TalkWhen.SomeLeft) : 0;
                Thinks(Talk.AfterStrike, 0, -5, s.Mark.Mid.X, s.Mark.Mid.Y, says, k, near: 0.01f, lasts: StillTrue);
            }
            s = default;
        }
    }
    private int StrikeOf(int serial) { for (var i = 0; i < _strikes.Length; i++) if (_strikes[i].Serial == serial) return i; return -1; }
    private bool LooksAt(in LandMark m) { var half = (m.Wide + m.Deep) / 2; return MathF.Abs(m.Mid.X - _at.X) + half < LooksOver && MathF.Abs(m.Mid.Y - _at.Y) + half < LooksOver; }
    private int BugsOn(in LandMark m) { var n = 0; for (var b = 0; b < _watch.BugsN; b++) if (m.Holds(new(_watch.BugX[b], _watch.BugZ[b]), Edge)) n++; return n; }

    /// <summary>Who dies of a strike: the hit just before a death says who was struck, the burst before that by what. Fire kills later, so whoever dies on ground set alight counts too.</summary>
    partial void AirTick(PlayContext c, in Happening h)
    {
        switch (h.Kind)
        {
            case HappeningKind.Blast:
                _burst = _burstHit = -1; if (h.What != FlightBombBurst && (h.What is < CraftShellBurst or > BigBombBurst || h.What == SmokeCanBurst)) break;
                for (var i = 0; i < _strikes.Length && _burst < 0; i++) if (_strikes[i].Serial != 0 && _strikes[i].Mark.Holds(new((float)h.X, (float)h.Z), 5 * Edge)) _burst = i; break;
            case HappeningKind.Shot: case HappeningKind.Bolt: case HappeningKind.Cannon: _burst = -1; break; // whoever is hit next is hit by somebody else
            case HappeningKind.Hit: _burstHit = h.Other < 0 ? h.Body : -1; break; // a burst names nobody who struck
            case HappeningKind.Death:
            {
                var by = _burst >= 0 && _burstHit == h.Body ? _burst : -1; for (var i = 0; i < _strikes.Length && by < 0; i++) if (_strikes[i] is { Serial: not 0, Begun: true, Load: CraftLoad.FireBombs } && _strikes[i].Mark.Holds(new((float)h.X, (float)h.Z), Edge)) by = i;
                if (by < 0) break; ref var s = ref _strikes[by]; if (Ours(c, h.Body)) s.Ours++; else if (!c.War!.Hides(h)) s.Died++; break;
            }
        }
    }
    /// <summary>Whether that body is one of ours.</summary>
    private bool Ours(PlayContext c, int id) { if (_watch.ById(id) >= 0) return true; foreach (ref readonly var b in c.Battle.Bodies) if (b.Id == id) return b.Side == Side.Humans; return false; }

    // ---- The sergeant who asks

    /// <summary>The one request (AskNow) at this look, and whether somebody should say something about it now. Its Number grows with each, so nothing of an old one is left.</summary>
    private void Asks(IWar war, ReadOnlySpan<CraftView> craft, int look, BattleData.CommentsLook k)
    {
        _askStep = AskStep.None; _askMan = -1; var a = war.CopyAsks(_askOne) > 0 ? _askOne[0] : default; var sent = a.State is AskState.Sent or AskState.Answered;
        if (a.Number != _ask.Number) { _askTimes = 0; _askSaidAt = _sentAt = Never; _sentSaid = _moreSaid = _askMates = false; } else if (sent && _ask.State == AskState.Asking && _askLook == look - 1) _sentAt = _now; // just now: the player's click, or a line of his own there
        _ask = a; _askLook = look; if (a.Number == 0 || !sent && a.State != AskState.Asking) return; // None, Over: nothing more is said
        var he = _watch.ByBorn(a.Who); if (he < 0) he = _watch.ById(a.Who); if (he < 0 || _watch.Men[he].Down || _watch.Men[he].Group != a.Squad) return; _askMan = he; var fit = _watch.Men[he].Fit; // not in view, down, or out of the squad: nothing
        if (!sent) { if (_askTimes == 0) { if (fit) _askStep = AskStep.First; } else if (_askTimes == 1 && _now - _askSaidAt >= k.AskAgain) _askStep = AskStep.Again; return; }
        if (_sentAt == Never) return; if (!_sentSaid && _now - _sentAt <= k.AskSent) { if (fit) _askStep = AskStep.Sent; } else if (!_moreSaid && Coming(war, craft)) _askStep = AskStep.More;
    }

    /// <summary>What was sent is on its way and not there yet: a line near where it was asked for, or the aircraft that was told to go there.</summary>
    private bool Coming(IWar war, ReadOnlySpan<CraftView> craft)
    {
        var near = (war as IChanging)?.Data?.Asks.Apart ?? FirstAsks.Apart; float x = (_ask.X + _ask.ToX) / 2, z = (_ask.Z + _ask.ToZ) / 2; _askBombs = false;
        if (_ask.What is AskWhat.Bombs or AskWhat.Smoke)
        {
            var n = war.CopyCalls(_callsNow); for (var i = 0; i < n; i++)
            {
                ref readonly var call = ref _callsNow[i]; if (call.Kind is not (CallKind.Strike or CallKind.Bombing) || call.Stage is CallStage.Off or CallStage.Landing || !Within((call.X + call.ToX) / 2, (call.Z + call.ToZ) / 2, x, z, near)) continue; _askBombs = _ask.What == AskWhat.Bombs && Bombs(call.Load); return true;
            }
            return false;
        }
        foreach (ref readonly var a in craft)
        {
            if (a.Why != CraftWhy.None || a.Doing == CraftDoing.Falling) continue; var his = a.TaskGroup == _ask.Squad || Within(a.TaskX, a.TaskZ, x, z, near);
            if (_ask.What == AskWhat.Billygoat) { if (a.Kind == CraftKind.Billygoat && a.Task is CraftTask.CircleAt or CraftTask.CircleOver && his && !Within(a.ToX, a.ToZ, a.TaskX, a.TaskZ, a.TaskReach * 1.1f)) return true; }
            else if (a.Kind == CraftKind.LifterMach1 && a.Task is CraftTask.Lift or CraftTask.Route or CraftTask.Wounded && Flies(a.Doing) && a.Doing != CraftDoing.Landing && (his || Within(a.TaskToX, a.TaskToZ, x, z, near)) && !Within(a.ToX, a.ToZ, x, z, near / 2)) return true;
        }
        return false;
    }
    partial void AirOpen(ref bool ask) => ask = _askStep != AskStep.None;

    private void AskLook(PlayContext c, BattleData.CommentsLook k)
    {
        if (_askStep == AskStep.None || _askMan < 0) return; ref var he = ref _watch.Men[_askMan]; var at = new Vector2(he.X, he.Z); var q = About(Talk.AskAircraft, k); q.X = _ask.X; q.Z = _ask.Z; q.Building = _ask.Number;
        if (_askStep != AskStep.More && he.Fit)
        {
            var says = Bit(_askStep == AskStep.Sent ? TalkWhen.Sent : _ask.What switch { AskWhat.Smoke => TalkWhen.AskSmoke, AskWhat.Billygoat => TalkWhen.AskBillygoat, AskWhat.Wounded => TalkWhen.AskWounded, AskWhat.Rounds => TalkWhen.AskRounds, _ => TalkWhen.AskBombs });
            if (_askStep == AskStep.Sent) AskEnds(he.Squad); Want(q with { True = says, Must = says, Is = Talker.Sergeant /* also who has only just taken over */ }, _askMan, _askStep == AskStep.Again && _askMates ? 3 : 0, c, k);
        }
        if (_askStep == AskStep.Again) Men(c, q with { True = Bit(TalkWhen.Asking), Must = Bit(TalkWhen.Asking) }, at, k.AskNear, Whose.Anyone, k, not: he.Id, rank: _askMates ? 0 : 1);
        else if (_askStep == AskStep.More) Men(c, q with { True = Bit(TalkWhen.OnItsWay) | (_askBombs ? Bit(TalkWhen.SentBombs) : 0) }, at, k.AskNear, Whose.Anyone, k, not: he.Id);
    }

    /// <summary>The player sent it while the sergeant was still asking: those words go (after their first second), or the answer would come too late to be said. The bubble goes in the next frame; he is offered again at the next look.</summary>
    private void AskEnds(int squad) { var n = 0; for (var i = 0; i < _liveN; i++) if (_live[i] is { Importance: 0 } l && l.Squad == squad && _now - l.Since >= Cut) continue; else _live[n++] = _live[i]; Array.Clear(_live, n, _liveN - n); _liveN = n; }

    /// <summary>Somebody's words show: what may be said once is said.</summary>
    partial void AirSaid(in Cue q)
    {
        switch (q.Talk)
        {
            case Talk.AskAircraft when q.Building == _ask.Number: if ((q.True & Bit(TalkWhen.Sent)) != 0) _sentSaid = true; else if ((q.True & Bit(TalkWhen.OnItsWay)) != 0) _moreSaid = true; else { _askTimes++; _askSaidAt = _now; _askMates = _dice.Next(2) == 0; } break;
            case Talk.StrikeComing when StrikeOf(q.Building) is >= 0 and var i: { ref var s = ref _strikes[i]; if ((q.Must & Bit(TalkWhen.InStrike)) != 0) s.InSaid = true; else if (q.Must != 0) s.SoonSaid = true; else s.SmokeSaid = true; break; }
            case Talk.BigBug when q.Far: Named(q.Building); break;
        }
    }
    private void Named(int born) { _named[_namedN] = born; _namedN = (_namedN + 1) % _named.Length; }

    // ---- Who could say something about it now

    partial void AirLook(PlayContext c, Ui ui, Ui.Projection project, BattleData.CommentsLook k)
    {
        if (c.War is not { } war) return; AskLook(c, k); var craft = AirBook.Of(c).Craft(war); var look = _watch.Look;
        for (var j = 0; j < _thingsN; j++)
        {
            ref var t = ref _things[j]; if (t.Talk < Talk.StrikeComing || _now < t.From || !Allows(t.Talk, k)) continue; var q = About(t.Talk, k); q.True = t.Is; q.X = t.X; q.Z = t.Z; q.Thing = t.Serial; var at = new Vector2(t.X, t.Z);
            switch (t.Talk)
            {
                case Talk.AfterStrike: q.Must = t.Is & Bit(TalkWhen.OursDied); Men(c, q, at, k.StrikeSeen, Whose.Anyone, k); break; // one of ours died of it: that, or nothing
                case Talk.GunshipCrew: q.Must = t.Is; Crew(c, ui, project, craft, -t.Born, q, k, needsMen: (t.Is & (Bit(TalkWhen.Arrived) | Bit(TalkWhen.BackAgain))) != 0); break;
                case Talk.LifterCrew: Crew(c, ui, project, craft, -t.Born, q, k); break;
                case Talk.AircraftFalls: if (!WreckBy(war, at, (CraftKind)t.Other, out var lies)) break; q.X = lies.X; q.Z = lies.Y; Men(c, q, lies, k.WreckNear, Whose.Sergeants, k); if ((t.Is & Bit(TalkWhen.NobodyOut)) != 0) Men(c, q, lies, k.WreckNear, Whose.Anyone, k, rank: 1); break;
                case Talk.GroundCrew: Men(c, q, at, k.YardNear, (t.Is & Bit(TalkWhen.OneOfFourLost)) != 0 ? Whose.Anyone : Whose.GroundCrew, k); break; // an old hand counts them, whoever of ours stands by: labourers seldom get to be one
            }
        }
        foreach (ref readonly var a in craft)
        {
            if (a.Doing == CraftDoing.Falling) { Falls(c, ui, project, craft, a, k); continue; } if (FlierOf(a.Number) is not (>= 0 and var i)) continue; ref var f = ref _fliers[i];
            if (f.Over && _now - f.FiredAt < 1 && Throws(ref f.Fires, Talk.GunshipCrew, k)) Crew(c, ui, project, craft, a.Number, About(Talk.GunshipCrew, k) with { True = _watch.Nearest(a.TaskX, a.TaskZ, a.TaskReach, out _) >= 0 ? Bit(TalkWhen.SeesBugs) : 0 }, k, needsMen: true);
            if (a.Kind == CraftKind.LifterMach1 && Open(a.Doing, a.Doors) && (a.Task == CraftTask.Wounded || a.Task == CraftTask.Lift && Fetches(a)) && _watch.Nearest(a.ToX, a.ToZ, k.CraftBugs, out _) >= 0 && MenBy(a.ToX, a.ToZ, k.YardNear) && Throws(ref f.Boards, Talk.LifterCrew, k)) Crew(c, ui, project, craft, a.Number, About(Talk.LifterCrew, k) with { True = Bit(TalkWhen.BugsNear) }, k);
            if (f.BombsLook == look && Throws(ref f.Hangs, Talk.GroundCrew, k)) Men(c, About(Talk.GroundCrew, k) with { True = Bit(TalkWhen.HangsBombs), X = a.ToX, Z = a.ToZ }, new(a.ToX, a.ToZ), k.YardNear, Whose.GroundCrew, k);
            Ends(ref f.Fires, look); Ends(ref f.Boards, look); Ends(ref f.Hangs, look);
        }
        for (var i = 0; i < _strikes.Length; i++) if (_strikes[i] is { Serial: not 0, Here: true, Begun: false, Stage: CallStage.Coming }) UnderStrike(c, craft, ref _strikes[i], k);
        RocketBugs(c, k); Missiles(c, k);
    }

    /// <summary>A1: from the smoke on. Once each for a line: the sergeant near it, whoever is inside it, and somebody as it comes in.</summary>
    private void UnderStrike(PlayContext c, ReadOnlySpan<CraftView> craft, ref Strike s, BattleData.CommentsLook k)
    {
        if (!Allows(Talk.StrikeComing, k)) return; var q = About(Talk.StrikeComing, k); q.Building = s.Serial; q.X = s.Mark.Mid.X; q.Z = s.Mark.Mid.Y; var inside = MathF.Max(k.OwnFire, c.Battle is IChanging { Data: { } d } && (int)s.Load - 1 is >= 0 and var row && row < d.CraftLoads.Length ? d.CraftLoads[row].Danger : 0) /* as far as ours run clear of it */; var near = inside + k.StrikeNear;
        if (!s.InSaid) { var run = q with { True = Bit(TalkWhen.InStrike), Must = Bit(TalkWhen.InStrike) }; Men(c, run, s.Mark, -1, inside, Whose.Sergeants, k, s.Pointer); Men(c, run, s.Mark, -1, inside, Whose.Anyone, k, s.Pointer, rank: 3); }
        if (!s.SmokeSaid) Men(c, q, s.Mark, inside, near, Whose.Sergeants, k, s.Pointer); if (s.SoonSaid) return;
        if (s.Lands <= k.StrikeSoon) Men(c, q with { True = Bit(TalkWhen.StrikeSoon), Must = Bit(TalkWhen.StrikeSoon) }, s.Mark, -1, near, Whose.Anyone, k, s.Pointer);
        foreach (ref readonly var a in craft)
        {
            if (a.Call != s.Serial || a.Doing != CraftDoing.Attacking || !Within(a.ToX, a.ToZ, s.Mark.Mid.X, s.Mark.Mid.Y, k.CraftSeen)) continue; Men(c, q with { True = Bit(TalkWhen.CraftSeen), Must = Bit(TalkWhen.CraftSeen) }, s.Mark, -1, near, Whose.Anyone, k, s.Pointer, rank: 1); break; // in its run it is low
        }
    }

    /// <summary>A6: it falls. Its crew speak until it strikes (a Sparrow falls too fast); whoever stands where it comes down shouts a few seconds before.</summary>
    private void Falls(PlayContext c, Ui ui, Ui.Projection project, ReadOnlySpan<CraftView> craft, in CraftView a, BattleData.CommentsLook k)
    {
        if (!Allows(Talk.AircraftFalls, k)) return; var q = About(Talk.AircraftFalls, k); if (a.Kind != CraftKind.Sparrow) Crew(c, ui, project, craft, a.Number, q with { True = Bit(TalkWhen.Falling) }, k, slow: false);
        var sinks = a.Y - a.ToY; if (sinks <= 0.001f) return; var ticks = (a.ToY - c.Battle.Ground(a.ToX, a.ToZ)) / sinks; if (ticks > k.RoundFrom * ISimView.TicksPerSecond * MathF.Max(0.25f, c.Speed)) return;
        var at = new Vector2(a.ToX + (a.ToX - a.X) * ticks, a.ToZ + (a.ToZ - a.Z) * ticks); Men(c, q with { True = Bit(TalkWhen.UnderIt), X = at.X, Z = at.Y }, at, k.FallNear, Whose.Anyone, k);
    }

    /// <summary>A Rocket bug our side sees, further off than the other big ones are called out from: where it is, once for each. Nobody steady by for a few seconds: it isn't said.</summary>
    private void RocketBugs(PlayContext c, BattleData.CommentsLook k)
    {
        if (!Allows(Talk.BigBug, k)) return; for (var i = 0; i < _watch.BigN; i++)
        {
            ref readonly var b = ref _watch.Big[i]; if (b.Kind != Rocketeer || b.Close || Array.IndexOf(_named, b.Born) >= 0) continue; float x = _watch.BugX[b.Bug], z = _watch.BugZ[b.Bug]; if (!MenBy(x, z, k.RocketSeen)) continue;
            if (_farBorn != b.Born) { _farBorn = b.Born; _farFrom = _now; } else if (_now - _farFrom > StillTrue) { Named(b.Born); continue; }
            Men(c, About(Talk.BigBug, k) with { Bug = b.Bug, Big = b.Kind, X = x, Z = z, Far = true, Building = b.Born }, new(x, z), k.RocketSeen, Whose.Anyone, k); return;
        }
    }

    /// <summary>A Rocket bug's missile that comes down among them (it lost its aircraft, or goes for a fire): where its way meets the ground, as with a shell. Only where somebody watches the place it is now.</summary>
    private void Missiles(PlayContext c, BattleData.CommentsLook k)
    {
        if (!Allows(Talk.Incoming, k)) return; var n = c.Battle.CopyRounds(_rounds); var speed = MathF.Max(0.25f, c.Speed);
        for (var i = 0; i < n; i++)
        {
            ref readonly var r = ref _rounds[i]; if (r.Kind != RoundKind.Dart || r.Lands <= r.Left || !Within((float)r.FromX, (float)r.FromZ, _at.X, _at.Y, LooksOver) || !c.War!.WatchedAt((float)r.FromX, (float)r.FromZ)) continue;
            var leg = r.Lands - r.Left; var sinks = (r.FromY - r.ToY) / leg; if (sinks < 1) continue; var left = (r.FromY - c.Battle.Ground(r.ToX, r.ToZ)) / sinks; if (left / speed < k.RoundTo || left / speed > k.RoundFrom) continue; // its leg is the quarter second it flies next
            float x = (float)(r.FromX + (r.ToX - r.FromX) * left / leg), z = (float)(r.FromZ + (r.ToZ - r.FromZ) * left / leg); Men(c, About(Talk.Incoming, k) with { X = x, Z = z }, new(x, z), k.Round, Whose.Anyone, k);
        }
    }

    // ---- Finding who

    private bool MenBy(float x, float z, float reach) { for (var i = 0; i < _watch.N; i++) if (!_watch.Men[i].Down && Within(_watch.Men[i].X, _watch.Men[i].Z, x, z, reach)) return true; return false; }

    /// <summary>The three nearest of them within reach who may speak. not: the Id of one who doesn't. rank: after whom they come.</summary>
    private void Men(PlayContext c, in Cue q, Vector2 at, float reach, Whose whose, BattleData.CommentsLook k, int not = -1, int rank = 0) => Men(c, q, new LandMark(at, default, 0, 0, 0, MarkShape.Disc), -1, reach, whose, k, not, rank);
    /// <summary>The same round a strike's mark: no further from its edge than most, and further than least (below 0: inside it too).</summary>
    private void Men(PlayContext c, in Cue q, in LandMark mark, float least, float most, Whose whose, BattleData.CommentsLook k, int not, int rank = 0)
    {
        Span<int> who = stackalloc int[3]; Span<float> far = stackalloc float[3]; var n = 0; var wait = ManWait(q.Class, k);
        for (var i = 0; i < _watch.N; i++)
        {
            ref var m = ref _watch.Men[i]; if (!m.Fit || m.Id == not || _now - _manSaid[i] < wait || whose == Whose.Sergeants && m.Role != RoleLeader || whose == Whose.GroundCrew && m.Role != RoleHand) continue; var at = new Vector2(m.X, m.Z); if (!mark.Holds(at, most) || least >= 0 && mark.Holds(at, least)) continue;
            var d = Vector2.DistanceSquared(at, mark.Mid); var p = n; while (p > 0 && far[p - 1] > d) p--; if (p >= who.Length || q.Talk == Talk.GroundCrew && Roofed(c, at)) continue;
            if (n < who.Length) n++; for (var j = n - 1; j > p; j--) { who[j] = who[j - 1]; far[j] = far[j - 1]; } who[p] = i; far[p] = d;
        }
        for (var i = 0; i < n; i++) Want(q, who[i], rank + i, c, k);
    }

    /// <summary>He stands under a hangar's roof, where nobody can see him: only its front is open.</summary>
    private static bool Roofed(PlayContext c, Vector2 at)
    {
        if (c.War is not { } war) return false; foreach (ref readonly var h in StripBook.Of(c).Hangars(war))
        {
            if (!war.Building(h.Number, out var b) || b.Ruin || (uint)b.Kind >= (uint)war.BuildingKinds.Count || !Footprint.Holds(b, war.BuildingKinds[b.Kind], at, 0)) continue; var (sin, cos) = MathF.SinCos(b.Yaw); return (at.X - b.X) * sin + (at.Y - b.Z) * cos < RoofFront;
        }
        return false;
    }

    /// <summary>The wreck of an aircraft of that kind nearest to where it was last, as the window knows it now.</summary>
    private bool WreckBy(IWar war, Vector2 at, CraftKind kind, out Vector2 lies)
    {
        lies = default; var best = CrashReach * CrashReach; var found = false; var n = war.CopyWrecks(_wrecksNow);
        for (var i = 0; i < n; i++) { ref readonly var w = ref _wrecksNow[i]; var d = Vector2.DistanceSquared(new(w.X, w.Z), at); if ((int)w.Kind != (int)WreckKind.Sparrow + (int)kind || d > best) continue; best = d; lies = new(w.X, w.Z); found = true; } return found;
    }

    /// <summary>An aircraft's crew would say this: only of one in view, slow enough to read, and not the one whose gun the player has by hand. needsMen: only over men of ours.</summary>
    private void Crew(PlayContext c, Ui ui, Ui.Projection project, ReadOnlySpan<CraftView> craft, int number, Cue q, BattleData.CommentsLook k, bool slow = true, bool needsMen = false)
    {
        foreach (ref readonly var a in craft)
        {
            if (a.Number != number) continue; if (a.Kind == CraftKind.Sparrow || slow && (a.Speed > k.CrewSlow || a.Doing == CraftDoing.Falling) || needsMen && !MenBy(a.TaskX, a.TaskZ, a.TaskReach)) return;
            if (!CraftHead(c, project, a, k, out var head) || head.X < 0 || head.Y < 0 || head.X > ui.Size.X || head.Y > ui.Size.Y || _direct && !Sees(c, new Vector3(a.ToX, a.ToY, a.ToZ), -1)) return;
            q.Who = q.Squad = -number; q.Man = -1; q.Head = head; q.X = a.ToX; q.Z = a.ToZ; q.Score = MathF.Min(9000, Vector2.Distance(head, _mid)); Want(q, k); return;
        }
    }
    /// <summary>Over its hull on the window, where it is drawn between two steps. False: it lies, its gun is in the player's hand, or in direct control it is too far off to be heard.</summary>
    private bool CraftHead(PlayContext c, Ui.Projection project, in CraftView a, BattleData.CommentsLook k, out Vector2 head)
    {
        head = default; if (a.Doing == CraftDoing.Burning || a.Number == _airHand || _direct && !Within(a.ToX, a.ToZ, _at.X, _at.Y, k.DirectMetres)) return false; var at = CraftHand.Drawn(a, c.Live.Blend);
        var tall = c.Battle is IChanging { Data: { } d } && (int)a.Kind < d.Aircraft.Length ? d.Aircraft[(int)a.Kind].Tall : FirstTall[Math.Min((int)a.Kind, FirstTall.Length - 1)]; return project(new(at.X, at.Z), at.Y + tall / 2 - c.Battle.Ground(at.X, at.Z), out head);
    }
    /// <summary>One that speaks. Gone from the list (it struck the ground): its words go at once.</summary>
    partial void AirHead(PlayContext c, Ui.Projection project, int who, ref Vector2 head, ref bool there) { if (who != Labels.Nobody && c.War is { } war && CraftHand.Find(c, war, -who, out var a)) there = CraftHead(c, project, a, Numbers(c), out head); }
    partial void AirMine(PlayContext c, ref Vector2 at) { if (c.War is { } war && CraftHand.Find(c, war, c.Battle.Steering().Craft, out var a)) at = new(a.ToX, a.ToZ); }
}
