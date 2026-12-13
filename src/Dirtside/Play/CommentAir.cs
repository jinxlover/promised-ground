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
    /// was seen since it landed. OverX, OverZ, OverGroup: the circle it reached, and whose (as TaskGroup); LeftGroup: whose the one was that it left to be filled.</summary>
    private struct Flier
    {
        public int Number, Look, BayLook, BombsLook, Wounded, OverGroup, LeftGroup; public CraftKind Kind; public CraftDoing Doing; public CraftTask Task; public float X, Z, High, Health, Doors, FiredAt, LeftX, LeftZ, OverX, OverZ; public bool Here, Over, Reloads, Hung, Mends;
        public BayState Bay; public Throw Fires, Boards, Hangs;
    }
    /// <summary>A strike on its way or just over, by its call's Serial. Begun: the first burst has fallen (its stage says so, or the burst itself: a short one can be over between two looks); Late: it had when we first looked; Seen: its ground was looked over before that, and Before bugs at most stood on it.
    /// Died, Ours: who died of it. Felled: a bug building came down on its ground. SmokeSaid, SoonSaid, InSaid: what was said of it. Pointer: the Id of the man who points it out, who says nothing of his own. EndAt: when it was over. Told: what
    /// it did is being told; it is kept until that is said or too late, as men are sought along its whole line. Danger: as far round it as ours run clear (m); High: how high it is flown over the ground (m).</summary>
    private struct Strike
    {
        public int Serial, Pointer, Before, Died, Ours; public CraftLoad Load; public CallStage Stage; public LandMark Mark; public float Lands, EndAt, Danger, High; public bool Here, Begun, Late, Seen, Told, Felled, SmokeSaid, SoonSaid, InSaid;
    }
    private enum AskStep : byte { None, First, Again, Sent, More }
    private enum Whose : byte { Anyone, Sergeants, GroundCrew }

    private const int MostFliers = 64, MostStrikes = 16, MostSorties = 8, Four = 4; private const byte FlightBombBurst = 15, CraftShellBurst = 22, BigBombBurst = 28; // BattleSim's munitions: an aircraft's in the order of CraftLoad
    // Metres. LooksOver: a strike that lies within this of the middle of the view has all its bugs looked over (CommentWatch's squares). CrashReach: a wreck this near where one vanished is its own. InTheAir: higher than that it flew. FetchReach: a lifter this near where it was told to come down has come down there.
    // RoofFront: how far before its middle a hangar's roof ends (its model). Edge: a little past a strike's mark.
    // LandsNow (s): a burst of its load on a strike's ground this short before it is to land is its first; before that it is a Billygoat's. LowBy: a Sparrow in its run flies no higher than its height for that load times this.
    private const float LooksOver = 250, CrashReach = 80, InTheAir = 5, FetchReach = 20, RoofFront = 4.3f, Edge = 4, LandsNow = 2, LowBy = 1.25f; private const int LongestWords = 5;
    private static readonly int Rocketeer = CommentLines.BugOf("bug_snuffer"); private static readonly float[] FirstTall = [3.8f, 3.4f, 4.2f]; private static readonly BattleData.AsksData FirstAsks = new();

    private readonly Flier[] _fliers = new Flier[MostFliers]; private readonly Strike[] _strikes = new Strike[MostStrikes]; private readonly CallNow[] _callsNow = new CallNow[MostStrikes]; private readonly WreckView[] _wrecksNow = new WreckView[256];
    private readonly int[] _sorties = new int[MostSorties], _sortieMen = new int[MostSorties * Four], _named = new int[8]; private int _sortie, _namedN, _farBorn, _farLook, _airHand, _burst = -1, _burstHit = -1; private float _farFrom, _burstFar; private Vector2 _burstAt; private bool _missed;
    private readonly AskNow[] _askOne = new AskNow[1]; private AskNow _ask; private AskStep _askStep; private int _askLook = -9, _askTimes, _askMan = -1; private float _askSaidAt = Never, _sentAt = Never, _sentTo = Never; private bool _sentSaid, _moreSaid, _askMates, _askBombs;

    private static bool Flies(CraftDoing d) => d is CraftDoing.Climbing or CraftDoing.Flying or CraftDoing.Circling or CraftDoing.Attacking or CraftDoing.Hovering or CraftDoing.Ropes or CraftDoing.Landing or CraftDoing.Falling;
    private static bool Bombs(CraftLoad l) => l is CraftLoad.Bombs or CraftLoad.SmallBombs or CraftLoad.FireBombs or CraftLoad.BigBomb or CraftLoad.Ship;
    private static bool Within(float x, float z, float toX, float toZ, float reach) { float dx = x - toX, dz = z - toZ; return dx * dx + dz * dz <= reach * reach; }

    /// <summary>Zoomed in, out, or the view jumped: what the next look sees is no news. Kept, as it names things that are never used again: which aircraft is away to be filled, who flew with whom, which Rocket bugs were called
    /// out, and how often this request was heard. Who flew with whom only while one of them is still on that line (Sorties).</summary>
    partial void AirClear()
    {
        for (var i = 0; i < _fliers.Length; i++) { ref var f = ref _fliers[i]; f.Look = f.BayLook = f.BombsLook = -9; f.Fires = f.Boards = f.Hangs = default; } Array.Clear(_strikes); _askLook = -9; _burst = _burstHit = -1; _askStep = AskStep.None; _askMan = -1; _airHand = _farBorn = 0; _missed = true;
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
        Sorties(craft, k); Strikes(c, war, k); Asks(war, craft, look, k);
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
                if (f.Over && covers) // sent to other men since it came: it has yet to arrive there. Over a squad the circle goes where they go
                {
                    if ((a.Task != CraftTask.CircleOver || a.TaskGroup != f.OverGroup) && !Within(a.TaskX, a.TaskZ, f.OverX, f.OverZ, a.TaskReach)) f.Over = false; else { f.OverGroup = a.TaskGroup; if (a.Task == CraftTask.CircleOver) { f.OverX = a.TaskX; f.OverZ = a.TaskZ; } }
                }
                if (news && flies && f.Health - a.Health >= k.CrewHit) Thinks(Talk.GunshipCrew, who, who, a.ToX, a.ToZ, Bit(TalkWhen.CraftHit), k);
                if (f.Over && covers && flies && a.Why == CraftWhy.Reload)
                {
                    f.Reloads = true; f.LeftX = a.TaskX; f.LeftZ = a.TaskZ; f.LeftGroup = a.TaskGroup; if (news && a.Rounds == 0) Thinks(Talk.GunshipCrew, who, who, a.ToX, a.ToZ, Bit(TalkWhen.GoesToReload), k, lasts: StillTrue); // it also goes home with rounds left, when its time is up: that is not "Empty"
                }
                if (!covers || !flies || a.Why != CraftWhy.None) { f.Over = false; break; } // while it dodges a missile it is still at its work
                if (f.Over || a.Doing is not (CraftDoing.Circling or CraftDoing.Attacking or CraftDoing.Hovering) || !Within(a.ToX, a.ToZ, a.TaskX, a.TaskZ, a.TaskReach * 1.1f)) break;
                var back = f.Reloads && (a.Task == CraftTask.CircleOver && a.TaskGroup == f.LeftGroup || Within(a.TaskX, a.TaskZ, f.LeftX, f.LeftZ, a.TaskReach)); f.Over = true; f.Reloads = false; f.OverX = a.TaskX; f.OverZ = a.TaskZ; f.OverGroup = a.TaskGroup; if (news) Thinks(Talk.GunshipCrew, who, who, a.ToX, a.ToZ, Bit(back ? TalkWhen.BackAgain : TalkWhen.Arrived), k, lasts: StillTrue);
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

    /// <summary>Four Sparrows that flew one line, and three of them stand again while the fourth is gone. Four that all came home, or of which one flies another line now, are forgotten. So are those
    /// nobody watched for a while, unless one of them is still on that line: else the fourth may have been lost on another.</summary>
    private void Sorties(ReadOnlySpan<CraftView> craft, BattleData.CommentsLook k)
    {
        for (var s = 0; s < MostSorties && _missed; s++) { if (_sorties[s] == 0) continue; var flown = false; foreach (ref readonly var a in craft) flown |= a.Call == _sorties[s]; if (!flown) Scatter(s); } _missed = false;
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
    private void Strikes(PlayContext c, IWar war, BattleData.CommentsLook k)
    {
        for (var i = 0; i < _strikes.Length; i++) _strikes[i].Here = false; var n = war.CopyCalls(_callsNow);
        for (var j = 0; j < n; j++)
        {
            ref readonly var call = ref _callsNow[j]; if (call.Kind is not (CallKind.Strike or CallKind.Bombing) || call.Load == CraftLoad.Smoke) continue;
            var i = StrikeOf(call.Serial); if (call.Stage == CallStage.Off) { if (i >= 0 && !_strikes[i].Begun) _strikes[i] = default; continue; } /* called off */ if (i < 0) { i = StrikeOf(0); if (i < 0) continue; _strikes[i] = new Strike { Serial = call.Serial, Pointer = -1, Late = call.Stage == CallStage.Landing }; }
            ref var s = ref _strikes[i]; s.Here = true; s.Load = call.Load; s.Stage = call.Stage; s.Mark = call.Mark; s.Lands = call.Lands; s.High = call.Height; s.Danger = Danger(c, call); if (call.Marker >= 0) s.Pointer = call.Marker; if (call.Stage == CallStage.Landing) s.Begun = true;
            if (!s.Begun && LooksAt(s.Mark)) { s.Seen = true; s.Before = Math.Max(s.Before, BugsOn(s.Mark)); }
        }
        for (var i = 0; i < _strikes.Length; i++)
        {
            ref var s = ref _strikes[i]; if (s.Serial == 0 || s.Here) continue; if (s.Told) { if (!Telling(s.Serial)) s = default; continue; }
            if (s.Late || !s.Seen) { s = default; continue; } /* not watched from the start */ if (s.EndAt == 0) s.EndAt = _now; if (_now - s.EndAt < k.StrikeAfter) continue; // online its call can be gone before its bursts are shown
            if (s.Begun && LooksAt(s.Mark))
            {
                // "It missed." only of a load that kills as it bursts, with nothing to show for it: fire takes its time, and who stands in it isn't dead yet; a building that fell was hit.
                var left = BugsOn(s.Mark); var says = s.Ours > 0 ? Bit(TalkWhen.OursDied) : s.Died > 0 ? Bit(TalkWhen.BugsDied) | Bit(left > 0 ? TalkWhen.SomeLeft : TalkWhen.NoneLeft) : s.Before > 0 && left > 0 ? (s.Load == CraftLoad.FireBombs || s.Felled ? 0 : Bit(TalkWhen.NoneDied)) | Bit(TalkWhen.SomeLeft) : 0;
                Thinks(Talk.AfterStrike, 0, -s.Serial /* its own: two on one place are two */, s.Mark.Mid.X, s.Mark.Mid.Y, says, k, near: 0.01f, lasts: StillTrue, other: s.Serial); s.Told = true; continue;
            }
            s = default;
        }
    }
    private int StrikeOf(int serial) { for (var i = 0; i < _strikes.Length; i++) if (_strikes[i].Serial == serial) return i; return -1; }
    /// <summary>What that strike did may still be said.</summary>
    private bool Telling(int serial) { for (var j = 0; j < _thingsN; j++) if (_things[j].Talk == Talk.AfterStrike && _things[j].Other == serial) return true; return false; }
    /// <summary>As far round it as ours run clear, as the rules have it (BattleSim.War.Overhead.cs CallDangers). The ship's own run has no row among the loads: its bombs' reach.</summary>
    private static float Danger(PlayContext c, in CallNow call)
    {
        if (c.Battle is not IChanging { Data: { } d }) return 0; var clear = MathF.Max(0, d.Overhead.Clear); if (call.Load == CraftLoad.Ship) return (uint)call.Number < (uint)d.Calls.Length ? clear + d.Burst.Far * MathF.Cbrt(MathF.Max(0.2f, d.Calls[call.Number].Kg)) : 0;
        var row = (int)call.Load - 1; return (uint)row < (uint)d.CraftLoads.Length ? clear + MathF.Max(0, d.CraftLoads[row].Danger) : 0;
    }
    private bool LooksAt(in LandMark m) { var half = (m.Wide + m.Deep) / 2; return MathF.Abs(m.Mid.X - _at.X) + half < LooksOver && MathF.Abs(m.Mid.Y - _at.Y) + half < LooksOver; }
    private int BugsOn(in LandMark m) { var n = 0; for (var b = 0; b < _watch.BugsN; b++) if (m.Holds(new(_watch.BugX[b], _watch.BugZ[b]), Edge)) n++; return n; }

    /// <summary>A new step: a burst's dead are told right after it, in the same one, so nobody who dies from here on is an older burst's.</summary>
    partial void AirStep() => _burst = _burstHit = -1;
    /// <summary>Who dies of a strike: the hit just before a death says who was struck, the burst before that by what, and he lies where it reached. Fire kills later, so whoever dies on ground set alight counts too; one of ours
    /// only if it was no bug that struck him.</summary>
    partial void AirTick(PlayContext c, in Happening h)
    {
        float x = (float)h.X, z = (float)h.Z; switch (h.Kind)
        {
            case HappeningKind.Blast:
                _burstHit = -1; _burst = StrikeBy(h, new(x, z)); if (_burst < 0) break; _strikes[_burst].Begun = true; _burstAt = new(x, z); _burstFar = Edge + (c.Battle is IChanging { Data.Burst: { } reach } ? reach.Far * MathF.Cbrt(MathF.Max(0, h.Size)) : 4 * Edge); break;
            case HappeningKind.Shot: case HappeningKind.Bolt: case HappeningKind.Cannon: _burst = -1; break; // whoever is hit next is hit by somebody else
            case HappeningKind.Wrecked: // Lift: only a floor of it came down
                if (h.Lift != 0 || c.Sight is not { } sight || h.What >= sight.Kinds.Count || sight.Kinds[h.What].Side != Side.Bugs || c.War!.Hides(h)) break;
                for (var i = 0; i < _strikes.Length; i++) if (_strikes[i] is { Serial: not 0, Begun: true, Told: false } && _strikes[i].Mark.Holds(new(x, z), 5 * Edge)) _strikes[i].Felled = true; break;
            case HappeningKind.Hit: _burstHit = h.Other < 0 ? h.Body : -1; break; // a burst names nobody who struck
            case HappeningKind.Death:
            {
                var by = _burst >= 0 && _burstHit == h.Body && Within(x, z, _burstAt.X, _burstAt.Y, _burstFar) ? _burst : -1; var burnt = by < 0; for (var i = 0; i < _strikes.Length && by < 0; i++) if (_strikes[i] is { Serial: not 0, Begun: true, Told: false, Load: CraftLoad.FireBombs } && _strikes[i].Mark.Holds(new(x, z), Edge)) by = i;
                if (by < 0) break; ref var s = ref _strikes[by]; if (Ours(c, h.Body)) { if (!burnt || _burstHit == h.Body) s.Ours++; } else if (!c.War!.Hides(h)) s.Died++; break;
            }
        }
    }
    /// <summary>Whose burst that is: of the strikes on whose ground it is and that drop such a thing, the newest one that lands now; -1: none's.</summary>
    private int StrikeBy(in Happening h, Vector2 at)
    {
        var load = h.What == FlightBombBurst ? CraftLoad.Ship : h.What is >= CraftShellBurst and <= BigBombBurst ? (CraftLoad)(h.What - CraftShellBurst + 1) : CraftLoad.Crew; if (load is CraftLoad.Crew or CraftLoad.Smoke) return -1;
        if (load == CraftLoad.Rockets && h.Body < 0 && FlierOf(-h.Body) is >= 0 and var f && _fliers[f].Kind != CraftKind.Sparrow) return -1; /* a Billygoat's: a rocket's burst carries its aircraft's Number */ var best = -1;
        for (var i = 0; i < _strikes.Length; i++) { ref var s = ref _strikes[i]; if (s.Serial != 0 && !s.Told && s.Load == load && (s.Begun || s.Lands <= LandsNow) && (best < 0 || s.Serial > _strikes[best].Serial) && s.Mark.Holds(at, 5 * Edge)) best = i; }
        return best;
    }
    /// <summary>Whether that body is one of ours.</summary>
    private bool Ours(PlayContext c, int id) { if (_watch.ById(id) >= 0) return true; foreach (ref readonly var b in c.Battle.Bodies) if (b.Id == id) return b.Side == Side.Humans; return false; }

    // ---- The sergeant who asks

    /// <summary>The one request (AskNow) at this look, and whether somebody should say something about it now. Its Number grows with each, so nothing of an old one is left.</summary>
    private void Asks(IWar war, ReadOnlySpan<CraftView> craft, int look, BattleData.CommentsLook k)
    {
        _askStep = AskStep.None; _askMan = -1; var a = war.CopyAsks(_askOne) > 0 ? _askOne[0] : default; var sent = a.State is AskState.Sent or AskState.Answered;
        if (a.Number != _ask.Number) { _askTimes = 0; _askSaidAt = _sentAt = _sentTo = Never; _sentSaid = _moreSaid = _askMates = false; } else if (sent && _ask.State == AskState.Asking && _askLook == look - 1) { _sentAt = _now; _sentTo = _now + k.AskSent; } // just now: the player's click, or a line of his own there
        _ask = a; _askLook = look; if (a.Number == 0 || !sent && a.State != AskState.Asking) return; // None, Over: nothing more is said
        var he = _watch.ByBorn(a.Who); if (he < 0) he = _watch.ById(a.Who); if (he < 0 || _watch.Men[he].Down || _watch.Men[he].Group != a.Squad) return; _askMan = he; var fit = _watch.Men[he].Fit; // not in view, down, or out of the squad: nothing
        if (!sent) { if (_askTimes == 0) { if (fit) _askStep = AskStep.First; } else if (_askTimes == 1 && _now - _askSaidAt >= k.AskAgain) _askStep = AskStep.Again; return; }
        if (!_sentSaid && _now <= _sentTo) // he, or a mate of his with something urgent, is still speaking: his answer waits for the end of that, for as long as the longest words show at most
        { if (Urgent(_watch.Men[he].Squad)) _sentTo = MathF.Max(_sentTo, MathF.Min(_now + 1, _sentAt + k.AskSent + k.Shows(LongestWords))); if (fit) _askStep = AskStep.Sent; }
        else if (!_moreSaid && Coming(war, craft)) _askStep = AskStep.More;
    }

    /// <summary>One of that squad speaks, and his words give way to nobody.</summary>
    private bool Urgent(int squad) { for (var i = 0; i < _liveN; i++) if (_live[i] is { Importance: > 0 and < 4, Left: <= 0 } l && l.Squad == squad) return true; return false; }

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
            if (_askStep == AskStep.Sent) AskEnds(he.Squad, he.Born); Want(q with { True = says, Must = says, Is = Talker.Sergeant /* also who has only just taken over */ }, _askMan, _askStep == AskStep.Again && _askMates ? 3 : 0, c, k);
        }
        if (_askStep == AskStep.Again) Men(c, q with { True = Bit(TalkWhen.Asking), Must = Bit(TalkWhen.Asking) }, at, k.AskNear, Whose.Anyone, k, not: he.Id, rank: _askMates ? 0 : 1);
        else if (_askStep == AskStep.More) Men(c, q with { True = Bit(TalkWhen.OnItsWay) | (_askBombs ? Bit(TalkWhen.SentBombs) : 0) }, at, k.AskNear, Whose.Anyone, k, not: he.Id);
    }

    /// <summary>The player sent it while the sergeant was still asking, or said something light: those words go (after their first second), or the answer would come too late to be said. The bubble goes in the next frame; he is
    /// offered again at the next look. A mate's light words give way by themselves (May), urgent ones are waited for (Asks).</summary>
    private void AskEnds(int squad, int born) { var n = 0; for (var i = 0; i < _liveN; i++) if (_live[i] is var l && l.Squad == squad && (l.Importance == 0 || l.Who == born && l.Importance >= 4) && _now - l.Since >= Cut) continue; else _live[n++] = _live[i]; Array.Clear(_live, n, _liveN - n); _liveN = n; }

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
                case Talk.AfterStrike: q.Must = t.Is & Bit(TalkWhen.OursDied); if (StrikeOf(t.Other) is >= 0 and var told) Men(c, q, _strikes[told].Mark, -1, k.StrikeSeen, Whose.Anyone, k, -1); break; // one of ours died of it: that, or nothing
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
        if (!Allows(Talk.StrikeComing, k)) return; var q = About(Talk.StrikeComing, k); q.Building = s.Serial; q.X = s.Mark.Mid.X; q.Z = s.Mark.Mid.Y; var inside = MathF.Max(k.OwnFire, s.Danger); var near = inside + k.StrikeNear;
        if (!s.InSaid) { var run = q with { True = Bit(TalkWhen.InStrike), Must = Bit(TalkWhen.InStrike) }; Men(c, run, s.Mark, -1, inside, Whose.Sergeants, k, s.Pointer); Men(c, run, s.Mark, -1, inside, Whose.Anyone, k, s.Pointer, rank: 3); }
        if (!s.SmokeSaid) Men(c, q, s.Mark, inside, near, Whose.Sergeants, k, s.Pointer); if (s.SoonSaid) return;
        bool soon = s.Lands <= k.StrikeSoon, low = ComesLow(c, craft, s, k); var first = soon && low && _dice.Next(2) == 0; // both are so: now the one, now the other is asked for first
        for (var n = 0; n < 2; n++) { var its = n == 0 == first; if (its ? !low : !soon) continue; var says = Bit(its ? TalkWhen.CraftSeen : TalkWhen.StrikeSoon); Men(c, q with { True = says, Must = says }, s.Mark, -1, near, Whose.Anyone, k, s.Pointer); }
    }
    /// <summary>One of its Sparrows is in its run, near and low: along the line, before anything has burst there.</summary>
    private static bool ComesLow(PlayContext c, ReadOnlySpan<CraftView> craft, in Strike s, BattleData.CommentsLook k)
    {
        foreach (ref readonly var a in craft)
        {
            if (a.Call != s.Serial || a.Doing is not (CraftDoing.Flying or CraftDoing.Attacking) || !s.Mark.Holds(new(a.ToX, a.ToZ), k.CraftSeen)) continue; var (sin, cos) = MathF.SinCos(a.Yaw);
            if (sin * s.Mark.Along.X + cos * s.Mark.Along.Y > 0.9f && a.ToY - c.Battle.Ground(a.ToX, a.ToZ) <= s.High * LowBy) return true;
        }
        return false;
    }

    /// <summary>A6: it falls. Its crew speak until it strikes (a Sparrow falls too fast); whoever stands where it comes down shouts a few seconds before.</summary>
    private void Falls(PlayContext c, Ui ui, Ui.Projection project, ReadOnlySpan<CraftView> craft, in CraftView a, BattleData.CommentsLook k)
    {
        if (!Allows(Talk.AircraftFalls, k)) return; var q = About(Talk.AircraftFalls, k); if (a.Kind != CraftKind.Sparrow) Crew(c, ui, project, craft, a.Number, q with { True = Bit(TalkWhen.Falling) }, k, slow: false);
        var sinks = a.Y - a.ToY; if (sinks <= 0.001f) return; var ticks = (a.ToY - c.Battle.Ground(a.ToX, a.ToZ)) / sinks; if (ticks > k.RoundFrom * ISimView.TicksPerSecond * MathF.Max(0.25f, c.Speed)) return;
        var at = new Vector2(a.ToX + (a.ToX - a.X) * ticks, a.ToZ + (a.ToZ - a.Z) * ticks); Men(c, q with { True = Bit(TalkWhen.UnderIt), X = at.X, Z = at.Y }, at, k.FallNear, Whose.Anyone, k);
    }

    /// <summary>A Rocket bug our side sees, further off than the other big ones are called out from: where it is, once for each. Offered for a few seconds on end and nobody steady by: it isn't said.
    /// Looks at which nobody might speak, or nobody looked, don't count: it wasn't offered then.</summary>
    private void RocketBugs(PlayContext c, BattleData.CommentsLook k)
    {
        if (!Allows(Talk.BigBug, k)) return; for (var i = 0; i < _watch.BigN; i++)
        {
            ref readonly var b = ref _watch.Big[i]; if (b.Kind != Rocketeer || b.Close || Array.IndexOf(_named, b.Born) >= 0) continue; float x = _watch.BugX[b.Bug], z = _watch.BugZ[b.Bug]; if (!MenBy(x, z, k.RocketSeen)) continue;
            if (_farBorn != b.Born || _farLook != _watch.Look - 1) { _farBorn = b.Born; _farFrom = _now; } else if (_now - _farFrom > StillTrue) { Named(b.Born); continue; } _farLook = _watch.Look;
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
        if (c.War is not { } war || c.Sight is not { } sight) return false; foreach (ref readonly var h in StripBook.Of(c).Hangars(war)) // the kinds as Sight keeps them: the war makes the whole list anew each time it is asked
        {
            if (!war.Building(h.Number, out var b) || b.Ruin || (uint)b.Kind >= (uint)sight.Kinds.Count || !Footprint.Holds(b, sight.Kinds[b.Kind], at, 0)) continue; var (sin, cos) = MathF.SinCos(b.Yaw); return (at.X - b.X) * sin + (at.Y - b.Z) * cos < RoofFront;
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
