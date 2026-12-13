using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

// v0.3.9 (v039-think, N3): the developer panel's Thoughts. With its box ticked, the mouse on any man, bug or vehicle shows what it is thinking, beside it. It stays on when the panel is closed.
// The rules say why, as codes (ICommanded.CopyThought); here they are only made into words. Offline and Spectate only, as the panel is.
public sealed partial class DevPart
{
    private static bool _think; private int _mind = -1, _mindWas = -1; private long _mindAt; private readonly List<LabelLine> _mindLines = new(12);
    /// <summary>A readout is under the mouse now: the ordinary hover label keeps quiet.</summary>
    public static bool Reading { get; private set; }

    private void Point(PlayContext c, PlayInput input) { _pointing = _think && _tool == Tool.None && !input.OverPanel && !c.MapOpen && c.Direct == DirectView.None; /* v0.3.10 (v0310-hand, DevThink.Craft.cs) */ _mind = _think && _tool == Tool.None && !input.OverPanel && !c.MapOpen && c.Direct == DirectView.None ? c.Pick(input.Mouse, 18) : -1; Reading = _mind >= 0; }

    private void Think(PlayContext c, IUi paper)
    {
        if (paper is not Ui ui || ui.Project is not { } project || ThinkCraft(c, ui, project) || _mind < 0) return; BodyView b = default; var found = false; foreach (ref readonly var x in c.Battle.Bodies) if (x.Id == _mind) { b = x; found = true; break; }
        if (!found || b.Act == Act.Dead || !((ICommanded)_sim!).CopyThought(_mind, out var t)) { Reading = false; return; }
        if (_mind != _mindWas || Environment.TickCount64 - _mindAt > 250) { _mindWas = _mind; _mindAt = Environment.TickCount64; Words(b, t); } // four times a second is enough to read
        var kind = c.Battle.Kinds[b.Kind]; var on = new Vector2((float)b.X, (float)b.Z); if (!project(on, b.Lift, out var foot) || !project(on, b.Lift + kind.Height, out var head)) return; ui.Ring(on, MathF.Max(0.5f, kind.Radius) + 0.4f, Orange, 2);
        // Over it or beside it, never on it, through the labels as all words on the land are: first in the order, so the others make room, and off the panels, the strip, the signs and the bars.
        var mid = (foot + head) / 2; var half = new Vector2(MathF.Min(120, (kind.Radius + 0.4f) * ui.Size.X / MathF.Max(1, c.Camera.ViewWidthMetres)), MathF.Min(120, MathF.Abs(foot.Y - head.Y) / 2 + 4)); c.Labels.Keep(mid - half, half * 2);
        c.Labels.Say("thoughts", new Vector2(Math.Clamp(mid.X, 8, MathF.Max(8, ui.Size.X - 8)), Math.Clamp(mid.Y - half.Y - 2, UiStyle.PanelsY, MathF.Max(UiStyle.PanelsY, ui.Size.Y - 8))), Labels.Reading, CollectionsMarshal.AsSpan(_mindLines));
    }

    private void Words(in BodyView b, in ThoughtNow t)
    {
        var s = _sim!; var l = _mindLines; l.Clear(); var bug = b.Side == Side.Bugs; void Add(string words, Vector4? ink = null) => l.Add(new LabelLine(words, ink ?? Bone));
        var call = s.CallOf(b.Id); Add((call.Length > 0 ? char.ToUpperInvariant(call[0]) + call[1..] : "Somebody") + (t.Group >= 0 ? ", " + _feed!.Name(t.Group) : ""), Orange);
        var idle = b.Act == Act.Idle && t.Target < 0 && b.Velocity.LengthSquared() < 0.04f; var group = s.DoingOf(t.Group); Add($"Now: {ActWords(b.Act)}{(group != "" ? (bug ? ". Nest: " : ". Squad: ") + group.ToLowerInvariant() : "")}");
        Add(!t.HasOrder ? "Order: none" : $"Order: {BattleSim.Spaced(t.Told.ToString())}, from {(t.ByHand ? "you" : bug ? "the Hive" : _watch ? "the battle's plan" : "the AI commander")}");
        if (t.What != Choice.Nothing && !idle) Add("Chose: " + BattleSim.Spaced(t.What.ToString())); Add((idle ? "Idle because " : "Because ") + (t.Because == Why.Ordered && !t.ByHand ? "they were ordered to" : WhyWords(t.Because)));
        if (t.Target >= 0) Add("After: " + Other(b, t.Target)); if (float.IsFinite(t.X + t.Z)) Add(string.Create(CultureInfo.InvariantCulture, $"Going to: a place {Vector2.Distance(new((float)b.X, (float)b.Z), new(t.X, t.Z)):0} m away"));
        if (t.Follows >= 0) Add("Follows: " + Other(b, t.Follows)); Add(string.Create(CultureInfo.InvariantCulture, $"{(bug ? "Will" : "Nerve")}: {t.Nerve * 100:0}%"));
        if (bug) Add(t.Reached ? "A nest or a Psybug reaches it" : "No nest or Psybug reaches it", t.Reached ? Dim : Orange);
        if (bug) SnufferWords(b.Id); // v0.3.10 (v0310-bugs-touched, DevThink.Snuffer.cs)
    }

    /// <summary>"Blade bug, 23 m".</summary>
    private string Other(in BodyView b, int id)
    {
        foreach (ref readonly var o in _sim!.Bodies) if (o.Id == id) return string.Create(CultureInfo.InvariantCulture, $"{_sim.CallOf(id)}, {Math.Sqrt((o.X - b.X) * (o.X - b.X) + (o.Z - b.Z) * (o.Z - b.Z)):0} m"); return _sim.CallOf(id);
    }

    private static string ActWords(Act a) => a switch
    {
        Act.Idle => "standing still", Act.Walk => "walking", Act.Run => "running", Act.Crawl => "crawling", Act.TakeCover => "in cover", Act.Aim or Act.WindowAim => "aiming", Act.Fire => "firing", Act.Reload => "reloading", Act.Throw => "throwing",
        Act.Strike => "striking", Act.Work => "working", Act.Lift => "lifting", Act.Carry or Act.CrateCarry or Act.TeamCarry => "carrying", Act.Dig => "digging", Act.PinPlank => "pinning planks", Act.Fly => "flying", Act.Emerge => "coming up", Act.Flinch => "flinching", Act.Wounded => "down, wounded",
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
        Why.Looking => "the colony looks for us", Why.TooFewLeft => "too few are left, so they join another nest", Why.OnPatrol => "the nest is on patrol", Why.Summoned => "another nest called for help", Why.Stung => "somebody shot at the nest from near", Why.LinkCut => "no nest or Psybug reaches it any more", Why.GoneWild => "it lost every link and went wild", Why.ForPlanks => "the Hive sent the nest for the planks of our airstrip",
        _ => BattleSim.Spaced(w.ToString())
    };
}
