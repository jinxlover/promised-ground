using System.Globalization;
using System.Numerics;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

// v0.3.9 (v039-think, N3): the developer panel's Thoughts. With its box ticked, the mouse on any man, bug or vehicle shows what it is thinking, beside it. It stays on when the panel is closed.
// The rules say why, as codes (ICommanded.CopyThought); here they are only made into words. Offline and Spectate only, as the panel is.
public sealed partial class DevPart
{
    private static bool _think; private int _mind = -1, _mindWas = -1; private long _mindAt; private readonly List<(string Words, Vector4 Ink)> _mindLines = new(10); private readonly List<Vector4> _mindShut = [];
    /// <summary>A readout is under the mouse now: the ordinary hover label keeps quiet.</summary>
    public static bool Reading { get; private set; }

    private void Point(PlayContext c, PlayInput input) { _mind = _think && _tool == Tool.None && !input.OverPanel && !c.MapOpen && c.Direct == DirectView.None ? c.Pick(input.Mouse, 18) : -1; Reading = _mind >= 0; }

    private void Think(PlayContext c, IUi paper)
    {
        if (_mind < 0 || paper is not Ui ui || ui.Project is not { } project) return; BodyView b = default; var found = false; foreach (ref readonly var x in c.Battle.Bodies) if (x.Id == _mind) { b = x; found = true; break; }
        if (!found || b.Act == Act.Dead || !((ICommanded)_sim!).CopyThought(_mind, out var t)) { Reading = false; return; }
        if (_mind != _mindWas || Environment.TickCount64 - _mindAt > 250) { _mindWas = _mind; _mindAt = Environment.TickCount64; Words(b, t); } // four times a second is enough to read
        var kind = c.Battle.Kinds[b.Kind]; var on = new Vector2((float)b.X, (float)b.Z); if (!project(on, b.Lift, out var foot) || !project(on, b.Lift + kind.Height, out var head)) return; ui.Ring(on, MathF.Max(0.5f, kind.Radius) + 0.4f, Orange, 2);
        var wide = 0f; foreach (var (w, _) in _mindLines) wide = MathF.Max(wide, ui.Measure(w, 14)); const float line = 18; var size = new Vector2(wide + 20, _mindLines.Count * line + 10);
        // Beside it, never over it: right, left, under, over; the first place that is free of the window's edge and the panels.
        var mid = (foot + head) / 2; var off = Vector2.Distance(foot, head) / 2 + kind.Radius * ui.Size.X / MathF.Max(1, c.Camera.ViewWidthMetres) + 16; _mindShut.Clear(); ui.Panels(_mindShut); var at = Vector2.Zero; var free = false;
        for (var pass = 0; pass < 2 && !free; pass++) for (var k = 0; k < 4 && !free; k++)
        {
            var y = Math.Clamp(mid.Y - size.Y / 2, UiStyle.PanelsY, MathF.Max(UiStyle.PanelsY, ui.Size.Y - size.Y - 8)); var left = Math.Clamp(mid.X - size.X / 2, 8, MathF.Max(8, ui.Size.X - size.X - 8));
            at = k switch { 0 => new(mid.X + off, y), 1 => new(mid.X - off - size.X, y), 2 => new(left, mid.Y + off), _ => new(left, mid.Y - off - size.Y) };
            if (at.X < 8 || at.X + size.X > ui.Size.X - 8 || at.Y < UiStyle.PanelsY || at.Y + size.Y > ui.Size.Y - 8) continue; free = true;
            if (pass == 0) foreach (var p in _mindShut) if (at.X < p.Z && at.X + size.X > p.X && at.Y < p.W && at.Y + size.Y > p.Y) { free = false; break; } // a second look lets it lie over a panel
        }
        if (!free) return; ui.Box(at, size, UiStyle.Glass, UiStyle.Round); for (var i = 0; i < _mindLines.Count; i++) ui.TextAt(at + new Vector2(10, 5 + i * line), _mindLines[i].Words, _mindLines[i].Ink, 14); c.Labels.Keep(at, size);
    }

    private void Words(in BodyView b, in ThoughtNow t)
    {
        var s = _sim!; var l = _mindLines; l.Clear(); var bug = b.Side == Side.Bugs; void Add(string words, Vector4? ink = null) => l.Add((words, ink ?? Bone));
        var call = s.CallOf(b.Id); Add((call.Length > 0 ? char.ToUpperInvariant(call[0]) + call[1..] : "Somebody") + (t.Group >= 0 ? ", " + _feed!.Name(t.Group) : ""), Orange);
        var idle = b.Act == Act.Idle && t.Target < 0 && b.Velocity.LengthSquared() < 0.04f; var group = s.DoingOf(t.Group); Add($"Now: {ActWords(b.Act)}{(group != "" ? (bug ? ". Nest: " : ". Squad: ") + group.ToLowerInvariant() : "")}");
        Add(!t.HasOrder ? "Order: none" : $"Order: {BattleSim.Spaced(t.Told.ToString())}, from {(t.ByHand ? "you" : bug ? "the Hive" : _watch ? "the battle's plan" : "the AI commander")}");
        if (t.What != Choice.Nothing && !idle) Add("Chose: " + BattleSim.Spaced(t.What.ToString())); Add((idle ? "Idle because " : "Because ") + WhyWords(t.Because));
        if (t.Target >= 0) Add("After: " + Other(b, t.Target)); if (float.IsFinite(t.X + t.Z)) Add(string.Create(CultureInfo.InvariantCulture, $"Going to: a place {Vector2.Distance(new((float)b.X, (float)b.Z), new(t.X, t.Z)):0} m away"));
        if (t.Follows >= 0) Add("Follows: " + Other(b, t.Follows)); Add(string.Create(CultureInfo.InvariantCulture, $"{(bug ? "Will" : "Nerve")}: {t.Nerve * 100:0}%"));
        if (bug) Add(t.Reached ? "A nest or a Psybug reaches it" : "No nest or Psybug reaches it", t.Reached ? Dim : Orange);
    }

    /// <summary>"Blade bug, 23 m".</summary>
    private string Other(in BodyView b, int id)
    {
        foreach (ref readonly var o in _sim!.Bodies) if (o.Id == id) return string.Create(CultureInfo.InvariantCulture, $"{_sim.CallOf(id)}, {Math.Sqrt((o.X - b.X) * (o.X - b.X) + (o.Z - b.Z) * (o.Z - b.Z)):0} m"); return _sim.CallOf(id);
    }

    private static string ActWords(Act a) => a switch
    {
        Act.Idle => "standing still", Act.Walk => "walking", Act.Run => "running", Act.Crawl => "crawling", Act.TakeCover => "in cover", Act.Aim or Act.WindowAim => "aiming", Act.Fire => "firing", Act.Reload => "reloading", Act.Throw => "throwing",
        Act.Strike => "striking", Act.Work => "working", Act.Lift => "lifting", Act.Carry or Act.CrateCarry or Act.TeamCarry => "carrying", Act.Dig => "digging", Act.Fly => "flying", Act.Emerge => "coming up", Act.Flinch => "flinching", Act.Wounded => "down, wounded",
        Act.Ride => "riding", Act.Burrow => "burrowing", Act.Climb => "climbing", Act.Charge => "charging", _ => BattleSim.Spaced(a.ToString())
    };

    /// <summary>The rest of "Because ...". Codes not named here are plain enough spelt out.</summary>
    private static string WhyWords(Why w) => w switch
    {
        Why.None => "nothing is noted", Why.Nearest => "it is the nearest", Why.Leader => "it is a leader", Why.Dangerous => "it is dangerous", Why.OpenSide => "its side is open", Why.InMyArc => "it is in their arc", Why.Empty => "the weapon is empty", Why.Quiet => "it is quiet", Why.Pinned => "they are pinned down",
        Why.Afraid => "they are afraid", Why.Calm => "it is calm again", Why.Crowd => "there are many together", Why.BehindCover => "it is behind cover", Why.TooClose => "it is too close", Why.MateDown => "a mate is down", Why.Bleeding => "somebody is bleeding", Why.OutOfReach => "it is out of reach",
        Why.LowAmmunition => "ammunition is low", Why.LeaderDown => "the sergeant is gone", Why.Ordered => "you ordered it", Why.Crowded => "they are being overrun", Why.Losses => "they lost too many", Why.LineBroken => "the line broke", Why.MyTurn => "it is their turn", Why.TargetNear => "the enemy is near",
        Why.FriendsTooNear => "friends are in the way", Why.OutOfSight => "they can't see it", Why.KnowTooLittle => "they know too little", Why.FoundGuns => "they found guns", Why.FoundGap => "they found a gap", Why.WeakPlace => "that place looks weak", Why.OthersAgree => "the others agree", Why.OthersGo => "the others go",
        Why.Ready => "they are ready", Why.Waited => "they waited long enough", Why.Shelled => "shells are falling there", Why.CostTooMuch => "it cost too many", Why.UnderFire => "they are under fire", Why.NearEnough => "they are near enough", Why.InTheOpen => "they stood in the open", Why.ShieldAhead => "a Shield bug is ahead",
        Why.Unseen => "something is out there unseen", Why.BeadleDead => "their Psybug is dead", Why.OwnDead => "their own dead lie there", Why.TheirDead => "our dead lie there", Why.NobodyHere => "nobody is left here", Why.BattleOver => "the battle is over", Why.ManyDown => "many are down", Why.Reached => "they got there", Why.HeardThem => "they heard them",
        Why.CommanderOrdered => "the AI commander ordered it", Why.PlanOrdered => "the battle's plan says so", Why.SpotLost => "bugs hold the place they were sent to", Why.CalmAgain => "it is calm, so they go back", Why.BugsNear => "bugs came near", Why.DefenceEmpty => "that defence was empty", Why.Routed => "they broke, with no sergeant",
        Why.Healing => "they are healing", Why.NoSergeant => "no sergeant has room for them", Why.NoOrders => "nobody gave them an order", Why.Waiting => "their last order is done", Why.HoldingFire => "they hold fire", Why.NoWork => "there is no work", Why.NeedsHelp => "he waits for help",
        Why.NothingToDo => "the Hive has nothing for this nest", Why.Asleep => "the nest is asleep until something wakes it", Why.InAttack => "the Hive sent the nest to attack", Why.HomeThreatened => "its home is threatened", Why.Founding => "the nest goes to raise a colony", Why.Watching => "the nest watches our base",
        Why.Looking => "the colony looks for us", Why.TooFewLeft => "too few are left, so they join another nest", Why.OnPatrol => "the nest is on patrol", Why.Summoned => "another nest called for help", Why.Stung => "somebody shot at the nest from near", Why.LinkCut => "no nest or Psybug reaches it any more", Why.GoneWild => "it lost every link and went wild",
        _ => BattleSim.Spaced(w.ToString())
    };
}
